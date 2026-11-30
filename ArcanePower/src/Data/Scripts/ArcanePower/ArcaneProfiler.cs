using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using ProtoBuf;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.Game.ModAPI;
using VRage.Utils;

namespace ArcanePower
{
    // Rows marked as children are already included in their parent's time.
    internal enum ProfileSection
    {
        ReactorTick, ReactorFuel, ReactorPower, ReactorMotion, ReactorVisuals, ReactorPublish,
        ThermalSession, ThermalPlant, ThermalCircuits, ThermalMachines, ThermalFlow,
        ThermalDraw, EnergyCores, Count
    }

    [ProtoContract]
    public sealed class ProfilePacket
    {
        [ProtoMember(1)] public int Seconds;
        [ProtoMember(2)] public string Report;
    }

    // Opt-in sampling for live multiplayer sessions. Disabled sections cost
    // one static bool test; nothing is timed, allocated or sent until an
    // admin asks for a capture with "/ap profile [seconds]".
    [MySessionComponentDescriptor(MyUpdateOrder.AfterSimulation)]
    public sealed class ArcaneProfiler : MySessionComponentBase
    {
        private const ushort ProfileChannel = 49376;
        private const string Command = "/ap profile";
        private const int Sections = (int)ProfileSection.Count;
        private static readonly string[] Labels = {
            "Reactor blocks (total)", "  fuel and inventory", "  containment power", "  motion and safety",
            "  client visuals and sound", "  state publish (in motion)",
            "Thermal session (total)", "  plant dispatch", "  circuit topology (in plant)", "  turbines and radiators", "  flow capture and send",
            "Thermal flow draw", "Energy cores"
        };
        private static readonly bool[] Child = { false, true, true, true, true, true, false, true, true, true, true, false, false };
        internal static bool Enabled;
        private static readonly long[] total = new long[Sections], peak = new long[Sections], frame = new long[Sections];
        private static readonly long[] calls = new long[Sections];
        private static readonly Dictionary<ushort, long[]> sent = new Dictionary<ushort, long[]>();
        private static int frameAt, frames, targetFrames;
        private static long startedAt;
        private static ulong requester;
        private static bool ready, chatSubscribed;

        internal static long Start() { return Enabled ? Stopwatch.GetTimestamp() : 0; }

        internal static void Stop(ProfileSection section, long started)
        {
            if (started == 0 || !Enabled) return;
            Roll();
            long elapsed = Stopwatch.GetTimestamp() - started;
            int index = (int)section;
            total[index] += elapsed; frame[index] += elapsed; calls[index]++;
        }

        private static void Sent(ushort channel, int bytes, int recipients)
        {
            if (!Enabled || recipients <= 0) return;
            long[] entry;
            if (!sent.TryGetValue(channel, out entry)) sent[channel] = entry = new long[2];
            entry[0] += (long)bytes * recipients; entry[1] += recipients;
        }

        // Peaks are per simulation frame, so several reactors share one sample.
        private static void Roll()
        {
            int now = MyAPIGateway.Session == null ? frameAt : MyAPIGateway.Session.GameplayFrameCounter;
            if (now == frameAt) return;
            frameAt = now;
            frames++;
            for (int i = 0; i < Sections; i++) { if (frame[i] > peak[i]) peak[i] = frame[i]; frame[i] = 0; }
        }

        public override void BeforeStart()
        {
            MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(ProfileChannel, Receive);
            if (!MyAPIGateway.Utilities.IsDedicated) { MyAPIGateway.Utilities.MessageEntered += Chat; chatSubscribed = true; }
            ready = true;
        }

        private void Chat(string message, ref bool sendToOthers)
        {
            string text = message.Trim();
            if (!text.StartsWith(Command, StringComparison.OrdinalIgnoreCase)) return;
            sendToOthers = false;
            int seconds = 30, parsed;
            string argument = text.Substring(Command.Length).Trim();
            if (argument.Length > 0 && int.TryParse(argument, out parsed)) seconds = parsed;
            seconds = Math.Max(5, Math.Min(600, seconds));
            if (MyAPIGateway.Session.GetUserPromoteLevel(MyAPIGateway.Multiplayer.MyId) < MyPromoteLevel.Admin
                && !MyAPIGateway.Multiplayer.IsServer)
            { MyAPIGateway.Utilities.ShowMessage("Arcane Power", "Profiling requires admin rights on this server."); return; }
            bool local = Begin(seconds, 0);
            if (!MyAPIGateway.Multiplayer.IsServer)
                PowerNetwork.Send(ProfileChannel, new ProfilePacket { Seconds = seconds }, 0);
            MyAPIGateway.Utilities.ShowMessage("Arcane Power", (local ? "Profiling " : "A local capture is already running; requested ")
                + (MyAPIGateway.Multiplayer.IsServer ? "this session" : "client and server") + " for " + seconds + " s.");
        }

        private void Receive(ushort channel, byte[] bytes, ulong sender, bool fromServer)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > PowerNetwork.MaxPacketBytes) return;
            try
            {
                var packet = MyAPIGateway.Utilities.SerializeFromBinary<ProfilePacket>(bytes);
                if (packet == null) return;
                PowerNetwork.OnGameThread(() =>
                {
                    if (!ready) return;
                    if (MyAPIGateway.Multiplayer.IsServer)
                    {
                        if (fromServer || packet.Report != null || !PowerNetwork.CanRequest(ProfileChannel, sender, 0, true)) return;
                        if (MyAPIGateway.Session.GetUserPromoteLevel(sender) < MyPromoteLevel.Admin) return;
                        if (!Begin(Math.Max(5, Math.Min(600, packet.Seconds)), sender))
                            PowerNetwork.Send(ProfileChannel, new ProfilePacket { Report = "Server capture already running." }, sender);
                    }
                    else if (fromServer && packet.Report != null) Show("server", packet.Report);
                });
            }
            catch (Exception error) { MyLog.Default.WriteLine("ArcanePower: ignored invalid profile packet: " + error.Message); }
        }

        private static bool Begin(int seconds, ulong recipient)
        {
            if (Enabled) return false;
            Array.Clear(total, 0, Sections); Array.Clear(peak, 0, Sections);
            Array.Clear(frame, 0, Sections); Array.Clear(calls, 0, Sections);
            sent.Clear();
            frames = 0;
            frameAt = MyAPIGateway.Session.GameplayFrameCounter;
            targetFrames = seconds * 60;
            startedAt = Stopwatch.GetTimestamp();
            requester = recipient;
            Enabled = true;
            PowerNetwork.Sent = Sent;
            return true;
        }

        public override void UpdateAfterSimulation()
        {
            if (!Enabled) return;
            Roll();
            if (frames < targetFrames) return;
            Enabled = false;
            PowerNetwork.Sent = null;
            string report = Report();
            MyLog.Default.WriteLineAndConsole("ArcanePower: profile\n" + report);
            string role = MyAPIGateway.Multiplayer.IsServer ? "server" : "client";
            Write(role, report);
            if (requester != 0) PowerNetwork.Send(ProfileChannel, new ProfilePacket { Report = report }, requester);
            else if (!MyAPIGateway.Utilities.IsDedicated)
                MyAPIGateway.Utilities.ShowMissionScreen("Arcane Power profile", role, "", report, null, "Close");
            requester = 0;
        }

        private static void Show(string role, string report)
        {
            Write(role, report);
            MyAPIGateway.Utilities.ShowMissionScreen("Arcane Power profile", role, "", report, null, "Close");
        }

        // Local storage: %AppData%/SpaceEngineers/Storage/<mod>/ (or the server's instance folder).
        private static void Write(string role, string report)
        {
            try
            {
                using (var writer = MyAPIGateway.Utilities.WriteFileInLocalStorage("ArcanePower-profile-" + role + ".txt", typeof(ArcaneProfiler)))
                    writer.Write(report);
            }
            catch (Exception error) { MyLog.Default.WriteLine("ArcanePower: profile file not written: " + error.Message); }
        }

        private static string Report()
        {
            double frequency = Stopwatch.Frequency;
            double wall = (Stopwatch.GetTimestamp() - startedAt) / frequency;
            int sampled = Math.Max(1, frames);
            var text = new StringBuilder();
            text.Append(MyAPIGateway.Multiplayer.IsServer ? (MyAPIGateway.Utilities.IsDedicated ? "Dedicated server" : "Host/singleplayer") : "Client")
                .Append(", ").Append(sampled).Append(" frames over ").Append(wall.ToString("0.0")).Append(" s wall time (sim speed ")
                .Append((sampled / 60.0 / Math.Max(.001, wall)).ToString("0.00")).Append(")\n");
            text.Append(ThermalSession.Census()).Append(", reactors ").Append(VentSession.Count)
                .Append(", remote players ").Append(MyAPIGateway.Multiplayer.IsServer ? PowerNetwork.RemotePlayers.Count : 0).Append("\n\n");
            text.Append(string.Format("{0,-32}{1,12}{2,10}{3,12}\n", "Section", "avg ms/frame", "peak ms", "calls/frame"));
            double sum = 0;
            for (int i = 0; i < Sections; i++)
            {
                double average = total[i] * 1000.0 / frequency / sampled;
                if (!Child[i]) sum += average;
                text.Append(string.Format("{0,-32}{1,12:0.0000}{2,10:0.000}{3,12:0.0}\n", Labels[i], average,
                    peak[i] * 1000.0 / frequency, calls[i] / (double)sampled));
            }
            text.Append(string.Format("{0,-32}{1,12:0.0000}   ({2:0.0}% of a 16.7 ms frame)\n", "Arcane Power total", sum, sum / 16.667 * 100));
            if (sent.Count > 0)
            {
                text.Append("\nSent (all recipients)            KB/s    packets/s\n");
                var channels = new List<ushort>(sent.Keys);
                channels.Sort();
                foreach (ushort channel in channels)
                    text.Append(string.Format("{0,-28}{1,10:0.00}{2,13:0.0}\n", ChannelName(channel),
                        sent[channel][0] / 1024.0 / (sampled / 60.0), sent[channel][1] / (sampled / 60.0)));
            }
            return text.ToString();
        }

        private static string ChannelName(ushort channel)
        {
            switch (channel)
            {
                case 49371: return "reactor state";
                case 49372: return "core hazards";
                case 49373: return "thermal flow";
                case 49374: return "energy banks";
                case 49375: return "turbines/cooling";
                case ProfileChannel: return "profiler";
                default: return channel.ToString();
            }
        }

        protected override void UnloadData()
        {
            if (ready) MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(ProfileChannel, Receive);
            if (chatSubscribed) MyAPIGateway.Utilities.MessageEntered -= Chat;
            ready = chatSubscribed = Enabled = false;
            sent.Clear();
        }
    }
}
