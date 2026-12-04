using System;

namespace ArcanePower
{
    // Advisory only: completed, paid production samples feed a four-second
    // window. Forecasting never edits stores, dispatch, core heat or the fuse.
    public sealed class ThermalForecast
    {
        private const int Window = 240;
        private readonly double[,] samples = new double[Window, 6];
        private readonly double[] sums = new double[6];
        private readonly double[] cooling = new double[5];
        private readonly HeatTarget[] targets = new HeatTarget[ThermalLoops.Count + 2];
        private int targetCount;
        private int cursor, forecastTick, riskTicks, safeTicks, previousConnections = -1;
        private bool previousGenerating, previousRunaway;
        public double PeakHeat, OverheatSeconds = -1, MeltdownSeconds = -1;
        public double CooldownSeconds = -1;
        public int Circuit;
        public bool Warning;

        public ThermalForecast(bool warning = false) { Warning = warning; }

        private void Sample(int column, double value)
        {
            sums[column] += value - samples[cursor, column];
            samples[cursor, column] = value;
        }

        // Called once per completed simulation interval, after circuit cooling.
        public void Update(double heat, double operatingTarget, bool runaway,
            ThermalReactorState state, double ratingMW, bool generating)
        {
            if (!ThermalMath.Finite(heat) || !ThermalMath.Finite(operatingTarget)
                || !ThermalMath.Finite(ratingMW) || ratingMW <= 0)
            { PeakHeat = 4; OverheatSeconds = MeltdownSeconds = 0; CooldownSeconds = -1; Circuit = 0; Warning = true; return; }
            int connections = 0;
            double housingWaste = state == null ? 0 : state.RequiredCoolingMW;
            for (int i = 1; i <= ThermalLoops.Count; i++)
            {
                var loop = state == null ? null : state.Loops[i - 1];
                double waste = loop == null ? 0 : loop.RequiredCoolingMW;
                housingWaste -= waste;
                Sample(i, waste);
                if (loop != null && loop.Connected) connections |= 1 << (i - 1);
                double capacity = loop == null ? 0 : loop.CoolingMW;
                if (cooling[i] != capacity) forecastTick = 0;
                cooling[i] = capacity;
            }
            Sample(0, Math.Max(0, housingWaste));
            Sample(5, state == null ? Math.Max(0, operatingTarget) : state.ProducedMW / ratingMW);
            cursor = (cursor + 1) % Window;
            double housingCooling = state != null && state.Mode == ThermalMode.Standalone ? state.CoolingMW : 0;
            if (cooling[0] != housingCooling || connections != previousConnections
                || generating != previousGenerating || runaway != previousRunaway) forecastTick = 0;
            cooling[0] = housingCooling;
            previousConnections = connections; previousGenerating = generating; previousRunaway = runaway;
            if (forecastTick-- <= 0)
            {
                forecastTick = 14;
                double target = runaway ? operatingTarget : generating ? sums[5] / Window : 0;
                var forecast = Project(heat, target, runaway, state, ratingMW, generating, false);
                PeakHeat = forecast.Peak; Circuit = forecast.Circuit;
                MeltdownSeconds = forecast.Critical; OverheatSeconds = forecast.Overheat;
                CooldownSeconds = !generating && !runaway
                    ? Project(heat, 0, false, state, ratingMW, false, true).Cooldown : -1;
            }
            bool risk = PeakHeat > Math.Max(1, heat) + .001;
            if (runaway || (risk && MeltdownSeconds >= 0))
            { Warning = true; riskTicks = safeTicks = 0; }
            else if (risk)
            { safeTicks = 0; riskTicks = Math.Min(120, riskTicks + 1); if (riskTicks == 120) Warning = true; }
            else
            { riskTicks = 0; safeTicks = Math.Min(300, safeTicks + 1); if (safeTicks == 300) Warning = false; }
        }

        // Time is measured in reporting intervals with midpoint targets at
        // 0.5, 1.5, etc. A store has a fixed net rate until the housing's
        // shared passive drain reaches it. The operating target also supplies the
        // zero floor, so an exhausted store can be extended below zero.
        private struct HeatTarget
        {
            internal double Initial, Rate, DrainFrom, DrainRate;
            internal int Circuit;
            internal double At(double time)
            { return Initial + Rate * time - DrainRate * Math.Max(0, time - DrainFrom); }
            internal double Slope(double time) { return time < DrainFrom ? Rate : Rate - DrainRate; }
        }

        // Active cooling is applied before the shared passive budget on each
        // half interval. Pass unused capacity from the final half interval on to
        // the next store, in housing / paid credit / circuit order.
        private static double NextDrainStart(double energy, double active, double passive, double start, int horizon)
        {
            if (start >= horizon || energy <= active * start) return start;
            double end = Math.Ceiling(start + (energy - active * start) / (active + passive));
            if (end > horizon) return horizon;
            double before = Math.Max(0, energy - active * (end - 1) - passive * Math.Max(0, end - 1 - start));
            double available = passive * Math.Min(1, end - start);
            double unused = Math.Max(0, available - Math.Max(0, before - active));
            return end - unused / passive;
        }

        private bool PrepareTargets(double heat, double operating, bool runaway, ThermalReactorState state,
            double rating, bool generating, double seconds, int steps)
        {
            targets[0] = new HeatTarget { Initial = Math.Max(0, operating) };
            targetCount = 1;
            bool canRise = runaway || operating > heat;
            double passive = !generating && state != null && state.Mode == ThermalMode.Brayton ? rating * .02 : 0;
            double start = 0, half = seconds * .5;
            for (int i = 0; i < cooling.Length; i++)
            {
                double energy = state == null ? 0 : i == 0 ? state.Store.WasteMJ : state.Loops[i - 1].ExcessMJ;
                bool connected = i == 0 || state == null || state.Loops[i - 1].Connected;
                double net = (generating && connected ? Math.Max(0, sums[i] / Window) : 0) - cooling[i];
                double scale = rating * (i == 0 ? 2 : .5);
                if (energy > 0 || net > 0)
                {
                    targets[targetCount++] = new HeatTarget { Initial = energy / scale, Rate = net * seconds / scale,
                        DrainFrom = start * .5, DrainRate = passive * seconds / scale, Circuit = i };
                    if (energy / scale > heat || net > 0) canRise = true;
                }
                if (passive > 0)
                {
                    start = NextDrainStart(energy, cooling[i] * half, passive * half, start, 2 * steps);
                    if (i == 0) start = NextDrainStart(state.Store.HotMJ, 0, passive * half, start, 2 * steps);
                }
            }
            return canRise;
        }

        // Find the upper envelope of the operating target and the five stores.
        // On this interval its driver, slope and cap stay the same. Split at
        // equality so the original first-circuit tie rule still applies.
        private int TargetInterval(double at, int remaining, out double target, out double slope, out int circuit)
        {
            int driver = 0;
            target = targets[0].Initial;
            for (int i = 1; i < targetCount; i++)
            {
                double value = targets[i].At(at);
                if (value > target) { target = value; driver = i; }
                if (targets[i].DrainFrom > at)
                    remaining = BeforeChange(remaining, targets[i].DrainFrom - at);
            }
            slope = targets[driver].Slope(at);
            circuit = targets[driver].Circuit;
            for (int i = 0; i < targetCount; i++)
            {
                double gain = targets[i].Slope(at) - slope;
                if (gain > 0) remaining = BeforeChange(remaining, (target - targets[i].At(at)) / gain);
            }
            if (target > 4 || (target == 4 && slope >= 0))
            {
                if (slope < 0) remaining = BeforeChange(remaining, (4 - target) / slope);
                target = 4; slope = 0;
            }
            else if (slope > 0) remaining = BeforeChange(remaining, (4 - target) / slope);
            return remaining;
        }

        private static int BeforeChange(int remaining, double offset)
        { return offset < remaining ? Math.Max(1, (int)Math.Ceiling(offset)) : remaining; }

        // Closed form of H[n] = q H[n-1] + (1-q) (target + (n-1) slope).
        // On a linear target the gap changes sign at most once. Split there
        // because the mod uses distinct heating and cooling response times.
        private struct HeatCurve
        {
            internal double Heat, Target, Slope, Decay;
            internal double At(int n)
            {
                if (n == 1) return Heat + (Target - Heat) * (1 - Decay);
                double change = 1 - Math.Pow(Decay, n);
                return ThermalMath.Clamp(Heat + (Target - Heat) * change + Slope * (n - change / (1 - Decay)), 0, 4);
            }
            internal int MonotoneCount(int count)
            {
                double gap = Target - Heat;
                if (gap * Slope >= 0) return count;
                double turn = -Math.Log(1 - (1 - Decay) * gap / Slope) / Math.Log(Decay);
                return BeforeChange(count, turn);
            }
            // Search values of the equation only after its endpoints bracket
            // a threshold. Return the first reporting interval that crosses it.
            internal int Crossing(int count, double threshold, bool rising, bool inclusive)
            {
                int lo = 1, hi = count;
                while (lo < hi)
                {
                    int mid = lo + (hi - lo) / 2;
                    double value = At(mid);
                    if (rising ? value > threshold || (inclusive && value == threshold) : value <= threshold) hi = mid;
                    else lo = mid + 1;
                }
                return lo;
            }
        }

        private struct Projection
        {
            internal double Peak, Overheat, Critical, Cooldown;
            internal int Circuit;
        }

        private Projection Project(double heat, double operating, bool runaway, ThermalReactorState state,
            double rating, bool generating, bool cooldown)
        {
            double intervalsPerSecond = cooldown ? 2 : 10;
            double seconds = 1 / intervalsPerSecond;
            int steps = cooldown ? 7200 : 600;
            var result = new Projection { Peak = heat, Overheat = heat > 1.001 ? 0 : -1,
                Critical = heat >= 1.25 ? 0 : -1, Cooldown = -1 };
            if (cooldown && heat <= ThermalMath.CooldownHeat) { result.Cooldown = 0; return result; }
            bool canRise = PrepareTargets(heat, operating, runaway, state, rating, generating, seconds, steps);
            if (!cooldown && !canRise && heat < 1.25) return result;
            // Jump between changes in the heat equation. A constant target can
            // cover the entire minute (or hour) in a single evaluation.
            int done = 0;
            while (done < steps)
            {
                if (heat >= 1.25)
                {
                    if (!cooldown)
                    {
                        double decay = 1 - 1 / ThermalMath.CoreHeatResponse(heat, 4, true);
                        result.Peak = 4 - (4 - heat) * Math.Pow(decay, (steps - done) * seconds * 60);
                    }
                    break;
                }
                double target, slope;
                int driver;
                int count = TargetInterval(done + .5, steps - done, out target, out slope, out driver);
                if (cooldown && target == 0)
                {
                    // Once the last store drains, report the remaining time
                    // in frames. If it drained during this interval, finish that
                    // half-second on the normal cooldown reporting clock first.
                    bool empty = true;
                    for (int i = 1; i < targetCount; i++) if (targets[i].At(done) > 0) empty = false;
                    if (empty)
                    {
                        double decay = 1 - 1 / ThermalMath.CoreHeatResponse(heat, 0, false);
                        double eta = done * seconds + Math.Ceiling(Math.Log(ThermalMath.CooldownHeat / heat) / Math.Log(decay)) / 60;
                        if (eta <= steps * seconds) result.Cooldown = eta;
                        break;
                    }
                    count = 1;
                }
                // At exact equality the first step adds zero, so the slope
                // already determines the response for the rest of the interval.
                double response = ThermalMath.CoreHeatResponse(heat, target, runaway);
                if (target == heat && slope > 0) response = ThermalMath.CoreHeatResponse(0, 1, runaway);
                var curve = new HeatCurve { Heat = heat, Target = target, Slope = slope,
                    Decay = Math.Pow(1 - 1 / response, seconds * 60) };
                count = curve.MonotoneCount(count);
                double end = curve.At(count);
                if (result.Overheat < 0 && end > 1.001)
                    result.Overheat = (done + curve.Crossing(count, 1.001, rising: true, inclusive: false)) / intervalsPerSecond;
                if (end >= 1.25)
                {
                    count = curve.Crossing(count, 1.25, rising: true, inclusive: true);
                    end = curve.At(count);
                    result.Critical = (done + count) / intervalsPerSecond;
                }
                if (end > result.Peak) { result.Peak = end; result.Circuit = driver; }
                if (cooldown && end <= ThermalMath.CooldownHeat)
                {
                    result.Cooldown = (done + curve.Crossing(count, ThermalMath.CooldownHeat, rising: false, inclusive: true)) * seconds;
                    break;
                }
                done += count;
                heat = end;
            }
            return result;
        }
    }
}
