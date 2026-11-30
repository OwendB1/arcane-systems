using Sandbox.ModAPI;
using VRage.Game.Entity;
using VRageMath;

namespace ArcanePower
{
    public sealed partial class Reactor
    {
        private static readonly string[] FloorNames = { "Floor1", "Floor2", "Floor3", "Floor4" };
        private static readonly string[] RingNames = { "Ring1", "Ring2", "Ring3", "Ring4" };
        private static readonly string[] ShieldNames = { "BlastShield1", "BlastShield2", "BlastShield3", "BlastShield4", "BlastShield5", "BlastShield6" };
        private static readonly string[] VentHatchNames = { "VentHatch1", "VentHatch2", "VentHatch3", "VentHatch4" };
        private static readonly string[] CeilingHatchNames = { "CeilingHatch1", "CeilingHatch2", "CeilingHatch3", "CeilingHatch4" };
        private int visualCheckedAt = -1;
        private bool visualDue;

        // Subpart poses are pure functions of replicated state, so skipping a
        // frame only delays presentation. Full rate within 150 m, every 4th
        // frame to 600 m, every 30th beyond; staggered across reactors.
        private bool VisualDue
        {
            get
            {
                if (MyAPIGateway.Utilities.IsDedicated) return false;
                int now = MyAPIGateway.Session.GameplayFrameCounter;
                if (now == visualCheckedAt) return visualDue;
                visualCheckedAt = now;
                var camera = MyAPIGateway.Session.Camera;
                if (camera == null) return visualDue = true;
                double distance = Vector3D.DistanceSquared(camera.Position, Entity.GetPosition());
                int every = distance < 150 * 150 ? 1 : distance < 600 * 600 ? 4 : 30;
                return visualDue = every == 1 || (now + (int)(Id & 63)) % every == 0;
            }
        }

        private void Part(string name, Matrix pose, bool visible = true)
        {
            if (MyAPIGateway.Utilities.IsDedicated) return;
            MyEntitySubpart part;
            if (!restPoses.ContainsKey(name) || !((MyEntity)Entity).Subparts.TryGetValue(name, out part)) return;
            part.PositionComp.SetLocalMatrix(ref pose);
            if (part.Render.Visible != visible) part.Render.Visible = visible;
        }

        private void DrawMotion()
        {
            if (!VisualDue) return;
            float age = Motion.Core == CorePhase.Off ? 0 : Motion.CoreTick + Motion.CoreSubtick;
            float alive = Motion.PayloadReleased ? 0 : 1;
            Matrix fieldRotation = ContainmentRotation(age);
            for (int i = 0; i < 4; i++)
            {
                string name = FloorNames[i];
                Matrix floor = Rest(name);
                float drop = Span(age, 0, 24) - Span(age, 274, 298);
                float slide = Span(age, 26, 76) - Span(age, 220, 270);
                floor.Translation += new Vector3(0, -.32f * drop, 0) + AnimationGeometry.FloorSlides[i] * slide;
                Part(name, floor);
                name = RingNames[i];
                Matrix ring = PayloadRingPose(i, age);
                Part(name, ring, i < Motion.RingCount && alive > 0);
            }
            foreach (var tile in AnimationGeometry.Tiles)
            {
                float t = age - (320 + 36 * tile.Batch);
                Matrix pose = PayloadTilePose(tile, age, fieldRotation);
                Part(tile.Name, pose, t >= 0 && alive > 0);
            }
            Matrix plasma = PayloadPlasmaPose(age);
            Part("Plasma", plasma, PlasmaScale(age) > 0);
            for (int i = 0; i < 6; i++)
            {
                string name = ShieldNames[i];
                Matrix pose = Rest(name);
                pose.Translation -= new Vector3(0, AnimationGeometry.ShieldTravel[i] * Ease(Motion.Shield), 0);
                Part(name, pose);
            }
            for (int i = 0; i < 4; i++)
            {
                string name = VentHatchNames[i];
                Matrix pose = Rest(name);
                pose.Translation += Vector3.Down * AnimationGeometry.HatchDrop * Span(Motion.Intake, 0, .3f)
                    + AnimationGeometry.HatchSlides[i] * Span(Motion.Intake, .3f, 1);
                Part(name, pose);
                name = CeilingHatchNames[i];
                pose = Rest(name);
                pose.Translation += Vector3.Up * AnimationGeometry.CeilingHatchLift * Span(Motion.Intake, 0, .3f)
                    + AnimationGeometry.CeilingHatchSlides[i] * Span(Motion.Intake, .3f, 1);
                Part(name, pose);
            }
        }
    }
}
