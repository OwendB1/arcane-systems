import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";

const root = new URL("../ShipCoreFramework/src/Data/Scripts/ShipCoreFramework/", import.meta.url);
const read = path => readFile(new URL(path, root), "utf8");
const [models, loading, support, blocks, gridLimits, groupLimits, lifecycle, connectors] = await Promise.all([
  read("Config/ModConfig.XmlModels.cs"),
  read("Config/ModConfig.Loading.cs"),
  read("Shared/Limits/LimitSupport.cs"),
  read("Server/Components/GridComponent.Blocks.cs"),
  read("Server/Components/GridComponent.Limits.cs"),
  read("Server/Components/GroupComponent.Limits.cs"),
  read("Shared/Components/GroupComponent.Lifecycle.cs"),
  read("Server/Components/GroupComponent.Connectors.cs"),
]);
const section = (source, start, end) => {
  const first = source.indexOf(start);
  const last = source.indexOf(end, first);
  assert.ok(first >= 0 && last > first, `Missing production section: ${start}`);
  return source.slice(first, last);
};

// A pasted ship adds thousands of blocks in one tick, so per-block work has to stay cheap.
assert.doesNotMatch(blocks, /Block Added/);
assert.match(section(blocks, "private bool IsBuiltByLimitBypassingAdmin(", "private bool AddBlockAuthoritative("),
  /_adminBypassTick == tick && _adminBypassBuilderId == builderId\) return _adminBypass;[\s\S]*GetPlayers/);
assert.doesNotMatch(section(blocks, "private bool AddBlockAuthoritative(", "private void RemoveBlockAuthoritative("),
  /GetPlayers/);
assert.match(gridLimits, /ShipCore\.GetBlockLimitMatches\(blockKey\)/);
assert.match(section(connectors, "private void UpdateConnectedLimitContributions(", "private void UpdateConnectorLimitContribution("),
  /_connectedCoreGroups\.Count == 0 && _connectedNoCoreGroups\.Count == 0\) return;[\s\S]*new HashSet/);

// Totals still move per block; the follow-up work runs once, while punishment is still deferred.
assert.match(section(groupLimits, "internal void OnBlockAddedToGroup(", "internal void OnBlockRemovedFromGroup("),
  /ApplyGroupContribution\(contribution, 1\);\s*IncrementLimitGeneration\(\);\s*if \(IsInitializingGrids\)[\s\S]*_blocksAddedDuringGridInitialization = true;[\s\S]*UpdateConnectedLimitContributions\(block, true\);\s*return;/);
assert.match(section(lifecycle, "private void EndGridInitialization()", "private void InitializeGridComponent("),
  /_gridInitializationDepth == 1 && Session\.IsServer\)\s*FinishBlocksAddedDuringGridInitialization\(\);[\s\S]*finally[\s\S]*_gridInitializationDepth--/);
assert.match(section(loading, "private void ResolveBlockGroups(ShipCore core)", "private List<BlockGroup> ResolveBlockGroupReferences("),
  /limit\.ExcludedBlockGroups = [\s\S]*core\.ResetBlockLimitMatches\(\);/);

const production = `
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;
namespace ShipCoreFramework {
  public enum DirectionType { Forward, Backward, Up, Down, Left, Right, Any }
  public enum LimitVisibility { Always, NearLimit, Hidden }
  public enum PunishmentType { ShutOff }
  ${section(models, '[XmlRoot("BlockLimit")]', '[XmlRoot("GridDefenseModifiers")]')}
  ${section(support, "internal struct BlockKey", "internal sealed class LimitBucket")}
  public class ShipCore {
    public BlockLimit[] BlockLimits;
    ${section(models, "[XmlIgnore]\n        private readonly ConcurrentDictionary<BlockKey, BlockLimitMatch[]>", "[XmlIgnore]\n        internal string ConfigSource")}
  }
  static class Checks {
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static BlockGroup Group(string name, params BlockType[] types) {
      return new BlockGroup { Name = name, BlockTypes = types.ToList() };
    }
    static void Main() {
      var guns = Group("Guns", new BlockType("Gun", "Small", 1f), new BlockType(" Gun ", "any", 2.5f));
      var free = Group("Free", new BlockType("Gun", "Large", 0f));
      var skip = Group("Skip", new BlockType("Gun", "Large"));
      var up = new List<DirectionType> { DirectionType.Up };
      var forward = new List<DirectionType> { DirectionType.Forward };
      var a = new BlockLimit { Name = "a", BlockGroups = { guns }, AllowedDirections = forward,
        BlockGroupReferences = new[] { new BlockGroupReference { Name = "guns", Directions = "2", AllowedDirections = up } } };
      var b = new BlockLimit { Name = "b", BlockGroups = { guns }, ExcludedBlockGroups = { skip }, AllowedDirections = forward };
      var c = new BlockLimit { Name = "c", BlockGroups = { free }, AllowedDirections = forward };
      var limits = new[] { c, null, a, b };
      var keys = new[] { new BlockKey("Gun", "Small"), new BlockKey("Gun", "Large"), new BlockKey("Gun", ""),
        new BlockKey("gun", "Small"), new BlockKey("Door", "Large"), new BlockKey(null, null) };

      // What each limit answers on its own, before a core owns it, is the reference.
      var types = limits.Select(l => keys.Select(k => l == null ? null : l.GetMatchingBlockType(k)).ToArray()).ToArray();
      var directions = limits.Select(l => keys.Select(k => l == null ? null : l.GetAllowedDirections(k)).ToArray()).ToArray();
      var core = new ShipCore { BlockLimits = limits };
      core.ResetBlockLimitMatches();
      for (var round = 0; round < 2; round++)
        for (var k = 0; k < keys.Length; k++) {
          var expected = limits.Where((l, i) => types[i][k] != null).ToArray();
          Check(core.GetBlockLimitMatches(keys[k]).Select(m => m.Limit).SequenceEqual(expected), "limits or order " + k);
          for (var i = 0; i < limits.Length; i++) {
            if (limits[i] == null) continue;
            Check(ReferenceEquals(limits[i].GetMatchingBlockType(keys[k]), types[i][k]), "type " + i + "/" + k);
            Check(ReferenceEquals(limits[i].GetAllowedDirections(keys[k]), directions[i][k]), "directions " + i + "/" + k);
          }
        }
      Check(a.GetWeight(keys[0]) == 1d && a.GetWeight(keys[1]) == 2.5d, "weights");
      Check(ReferenceEquals(a.GetAllowedDirections(keys[0]), up), "group direction override");
      Check(b.GetMatchingBlockType(keys[1]) == null, "exclusion wins");
      Check(c.GetMatchingBlockType(keys[1]) != null && c.GetWeight(keys[1]) == 0d, "zero weight still matches");
      Check(ReferenceEquals(core.GetBlockLimitMatches(keys[0]), core.GetBlockLimitMatches(keys[0])), "cached");

      b.ExcludedBlockGroups = new List<BlockGroup>();
      core.ResetBlockLimitMatches();
      Check(b.GetMatchingBlockType(keys[1]) != null, "reset picks up new groups");
      Console.WriteLine("Block-add batching and limit match cache checks passed.");
    }
  }
}
`;
const work = await mkdtemp(join(tmpdir(), "scf-block-add-"));
try {
  const path = join(work, "Production.cs");
  const executable = join(work, "checks.exe");
  await writeFile(path, production);
  execFileSync("mcs", ["-langversion:6", `-out:${executable}`, path], { stdio: "pipe" });
  process.stdout.write(execFileSync("mono", [executable], { encoding: "utf8" }));
} finally {
  await rm(work, { recursive: true, force: true });
}
