namespace ArcaneThrusters
{
    // The one exchange rate between Brayton circuit heat and thrust. Reactor heat
    // reaches every engine as plasma: the recovery charger stores 1 MJ of circuit
    // heat per litre, and the nozzle returns it at 2 MN per GW (2,000 N.s per litre).
    internal static class PropulsionRates
    {
        internal const double NewtonsPerHeatMW = 2000;
        internal const double PlasmaHeatMJPerLitre = 1;
        internal const double PlasmaImpulsePerLitre = NewtonsPerHeatMW * PlasmaHeatMJPerLitre;
    }
}
