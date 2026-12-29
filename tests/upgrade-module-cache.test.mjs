import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";

const root = new URL("../ShipCoreFramework/src/Data/Scripts/ShipCoreFramework/Server/Components/", import.meta.url);
const read = path => readFile(new URL(path, root), "utf8");
const [upgrades, module, attachments, cleanup] = await Promise.all([
  read("GroupComponent.Upgrades.cs"),
  read("UpgradeModuleComponent.cs"),
  read("GridComponent.Attachments.cs"),
  read("GridComponent.Cleanup.cs"),
]);
const section = (source, start, end) => {
  const first = source.indexOf(start);
  const last = source.indexOf(end, first);
  assert.ok(first >= 0 && last > first, `Missing production section: ${start}`);
  return source.slice(first, last);
};

// Every way the module set can change has to mark it, after the change is visible.
assert.match(section(attachments, "private void TrackUpgradeModule(", "private bool UntrackUpgradeModule("),
  /TryAdd\(block, upgradeModuleComponent\)\)\s*groupComponent\.MarkUpgradeModuleSetChanged\(\);/);
assert.match(section(attachments, "private bool UntrackUpgradeModule(", "internal void SyncBeaconComponents("),
  /TryRemove\([\s\S]*moduleComponent\.Clean\(\);/);
assert.match(cleanup, /_upgradeModuleDictionary\.Clear\(\);\s*foreach \(var moduleComponent in moduleComponents\)\s*moduleComponent\.Clean\(\);/);
assert.match(section(module, "internal void Clean()", "internal void RefreshParentCore()"),
  /_groupComponent\.MarkUpgradeModuleSetChanged\(\);/);
assert.match(section(module, "internal void RefreshParentCore()", "internal bool IsFunctionalForEffects("),
  /ParentCoreComponent = parentCore;\s*_groupComponent\.MarkUpgradeModuleSetChanged\(\);/);

const production = `
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
namespace ShipCoreFramework {
  class ModConfig {
    public List<object> UpgradeModules = new List<object> { new object() };
    public bool AllowUnattachedUpgradeModules;
    public ShipCore Cored = new ShipCore(), NoCore = new ShipCore();
    public ShipCore GetShipCoreByTypeId(string id) { return id == "" ? NoCore : Cored; }
  }
  static class Session { public static ModConfig Config = new ModConfig(); }
  class ShipCore {
    public Dictionary<string, int> Allowed = new Dictionary<string, int> { { "A", 2 }, { "B", 1 }, { "C", 0 } };
    public string GetUpgradeModuleAllowanceKey(string unique, string type, string subtype) { return subtype; }
    public bool TryGetAllowedUpgradeModuleCount(string unique, string type, string subtype, out int max) {
      return Allowed.TryGetValue(subtype, out max);
    }
  }
  class CoreComponent { public string SubtypeId = "Core"; }
  class Block { public long EntityId; }
  class UpgradeModuleComponent {
    public Block ModuleBlock; public CoreComponent ParentCoreComponent; public bool Works = true;
    public string UniqueName = "", TypeId = "T", SubtypeId;
    public bool IsFunctionalForEffects(bool requireParentCore = true) {
      return (!requireParentCore || ParentCoreComponent != null) && Works;
    }
  }
  class MyCubeGrid { }
  class GridComponent {
    public List<UpgradeModuleComponent> Modules = new List<UpgradeModuleComponent>();
    public bool HasUpgradeModuleComponents { get { return Modules.Count > 0; } }
    public List<UpgradeModuleComponent> GetUpgradeModuleComponentsCopy() { return new List<UpgradeModuleComponent>(Modules); }
  }
  class GroupComponent {
    public Dictionary<MyCubeGrid, GridComponent> GridDictionary = new Dictionary<MyCubeGrid, GridComponent>();
    public CoreComponent MainCoreComponent; public bool Deactivated;
    private int _upgradeModuleSetVersion;
    private volatile AllowedUpgradeModules _allowedUpgradeModules;
    ${section(upgrades, "private IEnumerable<UpgradeModuleComponent> GetUpgradeModules()", "internal void OnUpgradeModulesChanged(")}

    // The rules without any remembering: at most N modules per definition, lowest entity id first.
    public List<UpgradeModuleComponent> Expected(bool functional) {
      var config = Session.Config;
      var main = MainCoreComponent;
      if (main == null && (Deactivated || !config.AllowUnattachedUpgradeModules)) return new List<UpgradeModuleComponent>();
      var allowed = config.GetShipCoreByTypeId(main == null ? "" : main.SubtypeId).Allowed;
      return GridDictionary.Values.SelectMany(g => g.Modules).Where(m => m.ParentCoreComponent == main)
        .GroupBy(m => m.SubtypeId).Where(g => allowed.ContainsKey(g.Key))
        .SelectMany(g => g.OrderBy(m => m.ModuleBlock.EntityId).Take(allowed[g.Key]))
        .Where(m => !functional || m.Works).ToList();
    }
  }
  static class Checks {
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Main() {
      var random = new Random(7);
      var cores = new[] { null, new CoreComponent(), new CoreComponent() };
      var group = new GroupComponent();
      for (var i = 0; i < 3; i++) group.GridDictionary[new MyCubeGrid()] = new GridComponent();
      var grids = group.GridDictionary.Values.ToArray();
      int filled = 0;
      for (var step = 0; step < 20000; step++) {
        var grid = grids[random.Next(grids.Length)];
        var any = grid.Modules.Count > 0 ? grid.Modules[random.Next(grid.Modules.Count)] : null;
        switch (random.Next(9)) {
          case 0: case 1:
            if (grid.Modules.Count > 4) break;
            grid.Modules.Add(new UpgradeModuleComponent { ModuleBlock = new Block { EntityId = random.Next() },
              SubtypeId = "ABCD".Substring(random.Next(4), 1), ParentCoreComponent = cores[random.Next(3)] });
            group.MarkUpgradeModuleSetChanged(); break;
          case 2: if (any != null) { grid.Modules.Remove(any); group.MarkUpgradeModuleSetChanged(); } break;
          case 3: if (any != null) { any.ParentCoreComponent = cores[random.Next(3)]; group.MarkUpgradeModuleSetChanged(); } break;
          // Nothing below tells the group about the change.
          case 4: if (any != null) any.Works = !any.Works; break;
          case 5: group.MainCoreComponent = cores[random.Next(3)]; break;
          case 6: group.Deactivated = !group.Deactivated; break;
          case 7: Session.Config.AllowUnattachedUpgradeModules = !Session.Config.AllowUnattachedUpgradeModules; break;
          case 8:
            Session.Config = new ModConfig { AllowUnattachedUpgradeModules = random.Next(2) == 0 };
            Session.Config.Cored.Allowed["A"] = random.Next(4); break;
        }
        foreach (var functional in new[] { true, false }) {
          var actual = group.GetEffectiveUpgradeModules(functional);
          Check(actual.SequenceEqual(group.Expected(functional)), "step " + step + " functional " + functional);
          filled += actual.Count;
        }
      }
      Check(filled > 1000, "the walk must exercise groups that have modules");

      group.MainCoreComponent = cores[1];
      foreach (var g in grids) g.Modules.Clear();
      grids[0].Modules.Add(new UpgradeModuleComponent { ModuleBlock = new Block { EntityId = 1 }, SubtypeId = "B", ParentCoreComponent = cores[1] });
      group.MarkUpgradeModuleSetChanged();
      var first = group.GetEffectiveUpgradeModules(true);
      Check(first.Count == 1 && ReferenceEquals(first, group.GetEffectiveUpgradeModules(true)), "remembered between calls");
      Session.Config.UpgradeModules.Clear();
      Check(group.GetEffectiveUpgradeModules(true).Count == 0, "no configured modules");
      Console.WriteLine("Upgrade module cache checks passed.");
    }
  }
}
`;
const work = await mkdtemp(join(tmpdir(), "scf-module-cache-"));
try {
  const path = join(work, "Production.cs");
  const executable = join(work, "checks.exe");
  await writeFile(path, production);
  execFileSync("mcs", ["-langversion:6", `-out:${executable}`, path], { stdio: "pipe" });
  process.stdout.write(execFileSync("mono", [executable], { encoding: "utf8" }));
} finally {
  await rm(work, { recursive: true, force: true });
}
