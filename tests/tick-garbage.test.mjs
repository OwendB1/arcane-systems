import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";

const root = new URL("../ShipCoreFramework/src/Data/Scripts/ShipCoreFramework/", import.meta.url);
const read = path => readFile(new URL(path, root), "utf8");
const [enforcement, utils] = await Promise.all([
  read("Server/Enforcement/SpeedEnforcement.cs"),
  read("Shared/Utilities/Utils.Grid.cs"),
]);
const section = (source, start, end) => {
  const first = source.indexOf(start);
  const last = source.indexOf(end, first);
  assert.ok(first >= 0 && last > first, `Missing production section: ${start}`);
  return source.slice(first, last);
};

const production = `
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
namespace ShipCoreFramework {
  enum FrictionSpeedValueMode { Absolute, Modifier }
  class ModConfig { public float MaxPossibleSpeedMetersPerSecond = 300; public FrictionSpeedValueMode FrictionSpeedValueMode; }
  static class Session { public static ModConfig Config = new ModConfig(); public static bool IsServer = true; }
  class FrictionCurveSegment { public float StartSpeed, EndSpeed, StartDeceleration, EndDeceleration; }
  class FrictionCurve { public FrictionCurveSegment[] Segments; public volatile SpeedEnforcement.ResolvedFrictionCurve Resolved; }
  class MyCubeGrid { public List<long> BigOwners; }
  class GridComponent { }
  class GroupComponent { public Dictionary<MyCubeGrid, GridComponent> GridDictionary = new Dictionary<MyCubeGrid, GridComponent>(); }
  static class MyAPIGateway {
    public static class Utilities {
      public static Queue<Action> Pending = new Queue<Action>();
      public static void InvokeOnGameThread(Action action) { Pending.Enqueue(action); }
    }
  }
  static class Linq { public static T MaxBy<T>(this IEnumerable<T> items, Func<T, float> key) { return items.OrderByDescending(key).First(); } }
  static class Utils { ${section(utils, "internal static long GetMajorityOwnerId(", "internal static bool TryFindByGridId(")} }
  static class SpeedEnforcement {
    internal struct SpeedLimitContext { public int Id; }
    public static List<int> Enforced = new List<int>();
    static void EnforceContextOnGameThread(SpeedLimitContext context) {
      if (context.Id < 0) throw new Exception("one bad grid");
      Enforced.Add(context.Id);
    }
    ${section(enforcement, "private static readonly ConcurrentQueue<EnforcementBatch> IdleBatches", "internal struct SpeedLimitContext")}
    ${section(enforcement, "internal struct FrictionCurveSegmentRuntime", "private struct SpeedSample")}
    ${section(enforcement, "internal static EnforcementBatch CreateBatch()", "internal static void CacheSpeedRampDownStep(")}
    ${section(enforcement, "internal static void DispatchBatch(", "internal static void RefreshSpeedState(")}
    ${section(enforcement, "private static bool TryCreateRuntimeCurveSegments(", "private static FrictionCurveSegmentRuntime[] CreateLegacyLinearFrictionSegments(")}
    public static FrictionCurveSegmentRuntime[] Resolve(FrictionCurve curve) {
      FrictionCurveSegmentRuntime[] result;
      Checks.Check(TryCreateRuntimeCurveSegments(curve, out result) == result.Length > 0, "resolved flag");
      return result;
    }
  }
  static class Checks {
    public static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Main() {
      // Batches: nothing is lost, repeated or shared while an earlier batch still waits.
      var pending = MyAPIGateway.Utilities.Pending;
      Action<SpeedEnforcement.EnforcementBatch, int> add = (b, id) => b.Enqueue(new SpeedEnforcement.SpeedLimitContext { Id = id });
      var first = SpeedEnforcement.CreateBatch(); add(first, 1); add(first, -1); add(first, 2);
      SpeedEnforcement.DispatchBatch(first);
      var second = SpeedEnforcement.CreateBatch(); add(second, 3);
      Check(!ReferenceEquals(first, second), "a waiting batch must not be reused");
      SpeedEnforcement.DispatchBatch(second);
      while (pending.Count > 0) pending.Dequeue()();
      Check(SpeedEnforcement.Enforced.SequenceEqual(new[] { 1, 2, 3 }), "every context once, and one failure does not stop the rest");
      var third = SpeedEnforcement.CreateBatch();
      Check(ReferenceEquals(first, third) && third.Count == 0, "reused empty");
      SpeedEnforcement.DispatchBatch(third);
      Check(pending.Count == 0, "empty batches skip the game thread");

      // Curves: remembered until the segments or the world speed settings change.
      var curve = new FrictionCurve { Segments = new[] { null, new FrictionCurveSegment { StartSpeed = 0.5f, EndSpeed = 0.25f, StartDeceleration = -1f, EndDeceleration = 4f } } };
      Session.Config.FrictionSpeedValueMode = FrictionSpeedValueMode.Modifier;
      var resolved = SpeedEnforcement.Resolve(curve);
      Check(resolved.Length == 1 && resolved[0].StartSpeed == 75f && resolved[0].EndSpeed == 150f &&
        resolved[0].StartDeceleration == 4f && resolved[0].EndDeceleration == 0f, "resolved values");
      Check(ReferenceEquals(resolved, SpeedEnforcement.Resolve(curve)), "remembered");
      Session.Config.MaxPossibleSpeedMetersPerSecond = 100;
      Check(SpeedEnforcement.Resolve(curve)[0].EndSpeed == 50f, "new world speed");
      Session.Config.FrictionSpeedValueMode = FrictionSpeedValueMode.Absolute;
      Check(SpeedEnforcement.Resolve(curve)[0].EndSpeed == 0.5f, "new speed mode");
      curve.Segments = new[] { new FrictionCurveSegment { EndSpeed = 7f } };
      Check(SpeedEnforcement.Resolve(curve)[0].EndSpeed == 7f, "new segments");
      Check(SpeedEnforcement.Resolve(null).Length == 0 && SpeedEnforcement.Resolve(new FrictionCurve { Segments = new FrictionCurveSegment[1] }).Length == 0, "no segments");

      // Owners: same answer as counting every grid's owners.
      var random = new Random(3);
      int several = 0;
      for (var round = 0; round < 5000; round++) {
        var group = new GroupComponent();
        for (var g = random.Next(4); g > 0; g--)
          group.GridDictionary[new MyCubeGrid { BigOwners = random.Next(5) == 0 ? null : Enumerable.Range(0, random.Next(3)).Select(_ => (long)random.Next(3)).ToList() }] = null;
        var counts = new Dictionary<long, int>();
        foreach (var grid in group.GridDictionary.Keys)
          foreach (var owner in grid.BigOwners ?? new List<long>()) { int n; counts.TryGetValue(owner, out n); counts[owner] = n + 1; }
        if (counts.Count > 1) several++;
        Check(group.GetMajorityOwnerId() == (counts.Count == 0 ? 0 : counts.MaxBy(p => p.Value).Key), "owner round " + round);
      }
      Check(several > 500, "rounds must include shared ownership");
      Console.WriteLine("Tick garbage checks passed.");
    }
  }
}
`;
const work = await mkdtemp(join(tmpdir(), "scf-tick-garbage-"));
try {
  const path = join(work, "Production.cs");
  const executable = join(work, "checks.exe");
  await writeFile(path, production);
  execFileSync("mcs", ["-langversion:6", `-out:${executable}`, path], { stdio: "pipe" });
  process.stdout.write(execFileSync("mono", [executable], { encoding: "utf8" }));
} finally {
  await rm(work, { recursive: true, force: true });
}
