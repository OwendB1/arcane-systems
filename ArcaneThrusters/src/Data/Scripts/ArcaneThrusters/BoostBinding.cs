using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.Game;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Input;
using VRage.Utils;

namespace ArcaneThrusters
{
    // Per-player plasma boost binding, kept in this mod's local storage so it
    // follows the player across worlds and servers.
    //  - Keyboard defaults to the game's Sprint control; a recorded key replaces it.
    //  - Gamepads have no free in-ship control, so the first time a gamepad is used
    //    in a ship the player is asked to record a button or trigger.
    // "/at boost bind" records the next key, button or trigger; "/at boost reset" clears it.
    internal static class BoostBinding
    {
        internal const string Command = "/at boost";
        private const string File = "boost-binding.txt";
        private const int CaptureFrames = 600;
        private static readonly MyJoystickAxesEnum[] Triggers =
            { MyJoystickAxesEnum.ZLeft, MyJoystickAxesEnum.ZRight, MyJoystickAxesEnum.Zpos, MyJoystickAxesEnum.Zneg };
        private static readonly List<MyKeys> Pressed = new List<MyKeys>();
        private static MyKeys key = MyKeys.None;
        private static MyJoystickButtonsEnum button = MyJoystickButtonsEnum.None;
        private static MyJoystickAxesEnum axis = MyJoystickAxesEnum.None;
        private static bool prompted, capturing, armed, promptOpen;
        private static int captureEnds;

        internal static bool Capturing { get { return capturing; } }

        internal static void Load()
        {
            key = MyKeys.None; button = MyJoystickButtonsEnum.None; axis = MyJoystickAxesEnum.None;
            prompted = capturing = promptOpen = false;
            try
            {
                if (!MyAPIGateway.Utilities.FileExistsInLocalStorage(File, typeof(BoostBinding))) return;
                using (var reader = MyAPIGateway.Utilities.ReadFileInLocalStorage(File, typeof(BoostBinding)))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int split = line.IndexOf('=');
                        if (split <= 0) continue;
                        string name = line.Substring(0, split).Trim(), value = line.Substring(split + 1).Trim();
                        if (name == "key") Enum.TryParse(value, out key);
                        else if (name == "button") Enum.TryParse(value, out button);
                        else if (name == "axis") Enum.TryParse(value, out axis);
                        else if (name == "gamepadPrompted") bool.TryParse(value, out prompted);
                    }
                }
                if (Array.IndexOf(Triggers, axis) < 0) axis = MyJoystickAxesEnum.None;
            }
            catch (Exception error) { MyLog.Default.WriteLine("ArcaneThrusters: boost binding not loaded: " + error.Message); }
        }

        private static bool Save()
        {
            try
            {
                using (var writer = MyAPIGateway.Utilities.WriteFileInLocalStorage(File, typeof(BoostBinding)))
                {
                    writer.WriteLine("key=" + key);
                    writer.WriteLine("button=" + button);
                    writer.WriteLine("axis=" + axis);
                    writer.WriteLine("gamepadPrompted=" + prompted);
                }
                return true;
            }
            catch (Exception error)
            {
                MyLog.Default.WriteLine("ArcaneThrusters: boost binding not saved: " + error.Message);
                return false;
            }
        }

        internal static bool IsHeld()
        {
            if (capturing) return false;
            var input = MyAPIGateway.Input;
            bool keyboard = key != MyKeys.None ? input.IsKeyPress(key) : input.IsGameControlPressed(MyControlsSpace.SPRINT);
            return keyboard
                || button != MyJoystickButtonsEnum.None && input.IsJoystickButtonPressed(button)
                || axis != MyJoystickAxesEnum.None && input.IsJoystickAxisPressed(axis);
        }

        internal static string Describe()
        {
            var input = MyAPIGateway.Input;
            var text = new StringBuilder(key != MyKeys.None ? input.GetKeyName(key) : "Sprint control");
            if (button != MyJoystickButtonsEnum.None) text.Append(" / gamepad ").Append(input.GetName(button));
            else if (axis != MyJoystickAxesEnum.None) text.Append(" / gamepad ").Append(input.GetName(axis));
            else text.Append(" / no gamepad binding");
            return text.ToString();
        }

        // Called every frame on clients while piloting a ship controller.
        internal static void Update(bool piloting)
        {
            var input = MyAPIGateway.Input;
            if (!capturing && !promptOpen && piloting && !prompted && button == MyJoystickButtonsEnum.None
                && axis == MyJoystickAxesEnum.None && input.IsJoystickConnected() && input.IsJoystickLastUsed)
            {
                prompted = true;
                promptOpen = true;
                Save();
                MyAPIGateway.Utilities.ShowMissionScreen("Arcane Thrusters", "", "Gamepad detected",
                    "Plasma boost needs a gamepad button. Choose Bind, then press the button or trigger you want "
                    + "within 10 seconds. That input keeps its normal game action, so pick one you do not use in ships, "
                    + "such as a D-pad direction or a stick press.\n\nChange it later with " + Command + " bind, "
                    + "or clear it with " + Command + " reset. Keyboard boost uses Sprint (Shift) unless you record another key.",
                    result => { promptOpen = false; StartCapture(); }, "Bind");
            }
            if (capturing) Capture(input);
        }

        private static void StartCapture()
        {
            capturing = true;
            armed = false;
            captureEnds = MyAPIGateway.Session.GameplayFrameCounter + CaptureFrames;
            MyAPIGateway.Utilities.ShowNotification("Plasma boost: press a key, gamepad button or trigger (Escape cancels)",
                CaptureFrames * 1000 / 60, MyFontEnum.White);
        }

        private static void Capture(VRage.ModAPI.IMyInput input)
        {
            if (MyAPIGateway.Session.GameplayFrameCounter > captureEnds) { Finish("Plasma boost binding unchanged: no input recorded."); return; }
            Pressed.Clear();
            input.GetPressedKeys(Pressed);
            bool anyTrigger = false;
            foreach (var trigger in Triggers) if (input.IsJoystickAxisValid(trigger) && input.IsJoystickAxisPressed(trigger)) anyTrigger = true;
            if (!armed)
            {
                // Ignore whatever closed the prompt or sent the chat command.
                armed = Pressed.Count == 0 && !anyTrigger && !input.IsAnyMouseOrJoystickPressed();
                return;
            }
            if (input.IsNewKeyPressed(MyKeys.Escape)) { Finish("Plasma boost binding unchanged."); return; }
            foreach (var pressed in Pressed)
            {
                if (pressed == MyKeys.Escape || pressed == MyKeys.LeftButton || pressed == MyKeys.RightButton
                    || pressed == MyKeys.MiddleButton || pressed == MyKeys.Enter) continue;
                key = pressed;
                Finish("Plasma boost keyboard key: " + input.GetKeyName(key) + ".");
                return;
            }
            foreach (MyJoystickButtonsEnum candidate in Enum.GetValues(typeof(MyJoystickButtonsEnum)))
            {
                if (candidate == MyJoystickButtonsEnum.None || candidate == MyJoystickButtonsEnum.J08
                    || !input.IsJoystickButtonValid(candidate) || !input.IsJoystickButtonNewPressed(candidate)) continue;
                button = candidate;
                axis = MyJoystickAxesEnum.None;
                Finish("Plasma boost gamepad button: " + input.GetName(button) + ".");
                return;
            }
            foreach (var trigger in Triggers)
            {
                if (!input.IsJoystickAxisValid(trigger) || !input.IsJoystickAxisNewPressed(trigger)) continue;
                axis = trigger;
                button = MyJoystickButtonsEnum.None;
                Finish("Plasma boost gamepad trigger: " + input.GetName(axis) + ".");
                return;
            }
        }

        private static void Finish(string message)
        {
            capturing = false;
            string saved = Save() ? "" : " Could not save; it applies only this session.";
            MyAPIGateway.Utilities.ShowMessage("Arcane Thrusters", message + saved + " Current: " + Describe() + ".");
        }

        internal static void Chat(string message, ref bool sendToOthers)
        {
            string text = message.Trim();
            if (!text.StartsWith(Command, StringComparison.OrdinalIgnoreCase)) return;
            sendToOthers = false;
            string argument = text.Substring(Command.Length).Trim().ToLowerInvariant();
            if (argument == "bind") StartCapture();
            else if (argument == "reset")
            {
                key = MyKeys.None; button = MyJoystickButtonsEnum.None; axis = MyJoystickAxesEnum.None;
                Finish("Plasma boost binding reset.");
            }
            else MyAPIGateway.Utilities.ShowMessage("Arcane Thrusters", "Plasma boost: " + Describe()
                + ". " + Command + " bind records a key, gamepad button or trigger; " + Command + " reset restores Sprint.");
        }
    }
}
