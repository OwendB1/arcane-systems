# Arcane Power multiplayer compatibility

Implementation checklist from the multiplayer audit, 3 November 2026. Work in
order; mark each item complete with its verification, then reread the next item.
The server owns gameplay, persistence and physical hazards. Clients consume
measurements and animate presentation. Listen hosts run both roles.

- [x] 1. Fix hazard removal synchronization. Use a nonempty snapshot envelope
  which explicitly clears the client when the final hazard disappears.
- [x] 2. Replicate complete reactor display telemetry: fuel, tiles, Residuum,
  controller count/capacity and advanced-controller readiness. HUD/LCD/tablet
  reads must not depend on inventory UI context or local attachment discovery.
- [x] 3. Prevent clients from overwriting authoritative power telemetry. Keep
  necessary local native sink mirroring separate from server measurements.
- [x] 4. Remove dedicated-server cosmetic work: radiator subpart transforms and
  flow smoothing/scrolling. Preserve tracking/exposure and collision suppression.
- [x] 5. Separate authoritative mechanism timing and model contracts from client
  animation, preserving startup, maintenance, cooldown and physical ejection.
- [x] 6. Replicate energy-bank membership, policy/allocation and emergency results;
  clients consume server decisions instead of independently calculating them.
- [x] 7. Add recipient relevance filtering and consistent request throttling;
  avoid repeatedly sending immutable hazard shell geometry.
- [x] 8. Harden snapshot lifecycle and transport: sequences, bounded validation,
  game-thread handling, freshness, retry and send-failure handling.
- [x] 9. Fix listen-server command identity handling for host input versus native
  timer/PB actions, retaining authenticated remote-player authorization.
- [x] 10. Add multiplayer acceptance coverage, then run the complete available
  test suite. Cover server/client roles, late join/reconnect/streaming, ownership,
  automation, save/reload during venting and final-hazard removal. Record which
  checks use engine doubles and which have been exercised in a live world.

## Verification log

1. Hazard snapshots now use a versioned envelope, preserving explicit empty state.
   Focused meltdown/ejection suite: 2,383 checks passed.

2. Added validated reactor telemetry to motion snapshots and routed client supply,
   controller and readiness displays through it. Appearance/status checks passed.

3. Client sinks mirror confirmed demand without rewriting input, demand or reserve.
   Focused client power/replicated supply regression passed.

4. Dedicated servers skip radiator transforms and flow smoothing/scrolling.
   Radiator collision suppression remains active, including recreated subparts.
   Focused role/collision regression passed.

5. Visual transforms now live in Reactor.Visuals.cs. Heat simulation is server-only;
   shared scalar clocks and physical pose sampling preserve gameplay/ejection.
   Manifold readiness caches native model metadata without rendered subpart checks.
   Focused meltdown/ejection suite: 2,383 checks passed.

6. Energy snapshots now carry membership, active modules, native allocations,
   policy, emergency state and aggregate flow. Clients no longer rediscover bank
   policy or allocations. Energy policy suite passed; allocation regression added.

7. Shared PowerNetwork transport filters recipients by SyncDistance and throttles
   per-player/channel/entity snapshot requests. Hazard snapshots are batched,
   atomically assembled, and send shell geometry only on first observation or
   explicit resync. A normal compiled build is the focused verification.

8. Added bounded/validated sequenced snapshots, atomic hazard batch assembly,
   game-thread exception handling and transport send diagnostics. Stale reactor,
   energy, thermal and hazard replicas pause/clear presentation and request resync.
   Compiled build and focused energy checks passed; full packet tests follow in 10.

9. Native action callbacks have a server-local trusted path; host UI input keeps
   its access check and remote packets always validate sender identity. The flag
   is absent from wire contracts. Game-compatible MDK analyzer build passed.

10. Added `tools/check_multiplayer.py` and `tests/power-multiplayer.cs`, compiling
    the production transport, receiver and command bodies against recording
    engine doubles and the installed game's protobuf/math libraries. Also
    extended client telemetry, allocation, timeout and dedicated-render tests.
    Updated older fixtures to include their current runtime dependencies.

## PR #98 review follow-up

- [x] R1. Preserve distant antenna terminal commands and telemetry. Request
  throttling no longer applies a player-distance gate. Command ownership checks
  still use the authenticated sender. Authorized sync requests register interest
  in the queried grid for 600 simulation frames; loaded distant reactors, energy
  banks and thermal machines renew it every 120 frames, including reactor
  initialization. Broadcasts recheck access, the grid and expiry. Unrelated grids
  remain filtered, and interest expires when renewal stops. Commands and sync
  queries have independent rate budgets and cooldowns.
- [x] R2. Restore cooldown estimates on fresh energy-bank clients. The existing
  validated `UpkeepTier` is also the controller's stabilization/cooldown tier;
  `ReceiveBank` now restores both fields without adding another wire field.

The packet suite now covers owner commands at 10 km with a 3 km SyncDistance,
continuous remote telemetry beyond the original interest lifetime, ownership
revocation, expiry, grid changes and unload. The production energy-policy harness
round-trips all three tiers to fresh clients and compares single/batch recovery
estimates, including the advanced bank's 60-second recovery.

## Final test results

The final implementation passed all 23 runtime/contract suites, all 45 JavaScript
tests, the game-compatible MDK analyzer build (zero warnings/errors), native
model-motion checks and the rebuilt release delivery check. The broader Python
pass also exercised definition, audio, asset, construction and native collision
checks. Two pre-existing failures remain in unchanged inputs, listed below.

| Check | Result |
| --- | --- |
| New multiplayer transport/handler acceptance | 161 checks passed |
| Thermal runtime/topology/conservation | 1,407,974 checks passed |
| Reactor fuel/mode/controller integration | 152,405 checks passed |
| Cooling integrity and isolation | 3,715 checks passed |
| Meltdown, ejection, save/reload and shield testing | 2,383 checks passed |
| Radiator client/server motion and collision ownership | 192 checks passed |
| Exported native mesh motion | 1,820 checks; 60 meshes; no failures |
| Energy bank policies, allocation, surge, reload and stale-state recovery | Passed (`--policy-only`) |
| Remaining runtime, telemetry, sound, tablet and lifecycle suites | Passed |
| Repository JavaScript/configurator suites | 45 tests passed |
| Native Havok reactor contacts | Passed offline under the existing Wine setup |
| Shared menu coverage (`tests/check_arcane_categories.py`) | Existing failure: expects every public variant to appear directly in the category |
| Full Energy Core asset check (`tools/check_energy_core.py`) | Existing failure: delivered ring MWM differs from its canonical native-baseline file; runtime policy checks pass |

The category test/definitions and Energy Core model/baseline inputs were unchanged
by this work. No geometry or definitions were edited to hide these failures.

Reproducible primary commands, from the repository root:

```sh
python3 ArcanePower/tools/check_multiplayer.py
python3 ArcanePower/tools/check_energy_core.py --policy-only
python3 ArcanePower/tools/check_thermal_runtime.py
python3 ArcanePower/tools/check_reactor_fuel_modes.py
python3 ArcanePower/tools/check_meltdown.py
python3 ArcanePower/tools/check_radiator_physics.py
python3 ArcanePower/tools/compile_mod.py
node --test tests/*.test.mjs docs/scf-configurator/*.test.mjs
python3 ArcanePower/tools/check_thermal_delivery.py
git diff --check
```

## Package and compatibility

The unpublished local `ArcanePower/.cache/release/ArcanePower-0.3.0.zip` was
rebuilt with all new runtime sources: 697 files, 444,418,013 bytes. Native
dependencies, archive CRCs/checksums and the runtime dependency closure passed
the delivery gate. Release and native-motion fingerprints were refreshed.
Workshop publishing was not performed. The local package remains unpublished.

Existing entity-bound gameplay saves retain their storage keys and field tags.
Hazard save files remain XML lists; the versioned/batched envelope is a network
format. Reload the world and run matching mod sources on server and clients;
mixed old/new hazard wire formats are unsupported.

## Live multiplayer validation still required

Packet tests simulate a dedicated server and two clients, plus listen-host
automation, queued game-thread delivery, ownership changes, late join, reconnect,
relevance changes, stale state and reordered batches. They are not live SE
network sessions. Native mesh and Havok checks are offline too.

Before claiming live multiplayer certification, exercise this matrix on a real
dedicated server and repeat the automation rows on a listen host:

| Scenario | Expected result |
| --- | --- |
| Two clients observe startup, load changes, maintenance and cooldown | Matching confirmed status; local visuals/audio; no dedicated-server visual transforms |
| Join a running plant without opening its inventory | Correct fuel, tile, controller, bank and cooling readouts |
| Open an owned reactor/bank through antennas beyond SyncDistance | Commands work; telemetry and recovery estimates stay current |
| Disconnect/reconnect rapidly and leave/re-enter replication range | State and shell geometry recover; distant entries clear |
| Change ownership, use a foreign block, trigger owner timers/PBs | Unauthorized remote actions fail; native authorized automation works independently of the host identity |
| Save/reload during venting or with an armed/ejected core | Consumables, paid energy, physical handoff and fuse remain conserved |
| Remove/detonate the final core | Both clients remove warnings, sound, light and shell visuals |
| Interrupt state delivery and restore it | Prediction pauses, stale state is explicit, retries recover the current baseline |

The 3 November audit used engine doubles. The first live dedicated-server result follows.

### 20 November 2026 — tier I reactor on Magnetar

**On released 0.5.0, dedicated startup and shutdown passed. Client reactor telemetry failed.** One
SE 1.211.017 client joined a Quasar-managed Magnetar server running Arcane Power
0.5.0 (Workshop item 3819727962). The server and client copies matched the 56 C#
scripts and 25 definition files at commit `aab13436`. The test used a copy of
`Arcane Power - Prototype Lab` with the reactor's fuel stack changed to tier I.

| Check | Live result |
| --- | --- |
| Join and inspect the reactor on Build Platform | SE Remote read 19.517291 units of Aether from the client inventory. The dashboard stayed on `WAITING FOR REACTOR STATE`, reporting zero fuel and zero circuits. The server save recorded the same inventory, two controllers and four ready circuits. |
| Switch the reactor on from the client | Server saves recorded `Starting`, then `Running` with 1,786.66 MW net Brayton output. The client dashboard still reported zero output. |
| Switch the reactor off from the client | The server saved `Off`, zero output and 19.490770 units of Aether remaining. |

Round-tripping the running server's saved motion state inside a `VentPacket`
with the game's protobuf library reproduced the failure. Field 20 of
`ThermalReactorState` appends four received loops to the four created by its
field initializer. The resulting eight loops fail validation and the receiver
discards the reactor state. Setting that field to overwrite its array in the
offline serializer preserved four loops and passed validation.

**The patched client passed the live retest against the same 0.5.0 server.**
Before opening inventory, SE Remote read 19.491 Aether canisters, 80/80 tiles,
advanced controller access and four ready Brayton circuits on the dashboard.
On tier I Aether the dashboard showed containment deploying, then the reactor
running at 246.67 MW output (246.57 MW net). After shutdown it showed zero
output and still listed all four circuits. The saved running packet remains
731 bytes. An automated regression now sends a four-circuit snapshot through
the multiplayer receiver and checks circuit count, output and fuel.

The two-client and listen-host rows above still need live coverage.

### Lab load times on 20 November 2026

The Linux client spent most of the original load in the script compiler. A
singleplayer stack sample showed Roslyn binding nested collection, array and
object initializers. The Arcane flow-path generator now emits a separate
assignment for each path and reuses matching geometry across block variants.

| Live measurement | Before | After |
| --- | ---: | ---: |
| Singleplayer loading screen | 287.7 s | 28.0 s |
| Singleplayer mod scripts | 280.2 s | 20.1 s |
| Multiplayer join to loading screen closing | 303.7 s | 32.8 s |
| Multiplayer client mod scripts | 289.8 s | 19.4 s |

Each run used a fresh headless Pulsar client with the lab's nine Workshop
mods already installed. Singleplayer used an offline copy of the lab save.
Multiplayer joined the running local Magnetar server on released 0.5.0.
SE Remote confirmed both optimized sessions were ready.

## Multi-reactor performance pass — 29 November 2026

Static audit of the per-frame paths with several players each running reactors.
No live measurement yet; use the profiler below to capture one.

### Profiling

`/ap profile [seconds]` (5–600, default 30). Server admins only, on a client;
anyone in singleplayer or on a listen host. A client capture also asks the
server to profile the same window. Sampling is off until requested. Each run
reports average and peak ms per simulation frame for reactor and thermal
subsystems, the thermal block census, reactor and remote player counts, and
bytes sent per network channel. The report opens in a mission screen and is
written to `ArcanePower-profile-<server|client|session>.txt` in the mod's
local storage, plus the game/server log.

### What scaled badly, and the change

| Hot path | Before | After |
| --- | --- | --- |
| Brayton circuit inputs (`AdvanceLoops`) | Every reactor scanned every thermal block in the world each frame and allocated a new endpoint (plus port arrays) for each one on its grids | Per-frame grid index; each reactor visits only its connected grids. A block reuses its endpoint until grid, health, revision or placement changes. Rotary joint snapshots are shared per owner per frame |
| Attached heat sum (`AdvancePlant`) | Reactors × machines × circuit nodes, with a lambda per test | Housing-grid list plus circuit nodes; same members, same order |
| Plant scratch | New sorted list of every thermal block each frame | Sorted once per add/remove; reused scratch collections |
| Thermal block storage | XML for every thermal block (pipes included) every second | `IsSerialized` hook writes when SE serializes the block (save, streaming, blueprint, transfer). Session save flush unchanged |
| Reactor publish (2 Hz) | XML save of the full motion state on every broadcast | Broadcast only; storage via `IsSerialized`, session save and lifecycle points |
| Energy controller storage | XML every second | `IsSerialized` |
| Terminal detailed info | Full reactor status text 2 Hz per reactor on server and clients; energy cells 6 Hz | Full rate only while a terminal screen is open; otherwise at most every 2 s per block (programmable blocks still see fresh text) |
| Broadcast recipient checks | Player list rescanned per recipient per entity (O(players²)) | Recipient position passed through |
| Thermal flow sync | Every observable flow state to every player every 30 frames | Changed states every 30 frames, everything every 120. Client freshness window 90 → 210 frames |
| Client flow emissives | 6 render calls per thermal block every 15 frames, any distance | Only when the result changes, re-asserted every 2 s, skipped beyond 1 km |
| Client reactor subparts | ~130 subpart transforms per reactor every frame, any distance | Full rate within 150 m, every 4th frame to 600 m, every 30th beyond |

If another mod attaches game logic to the same block, SE wraps it in a
composite component that does not forward `IsSerialized`. Those blocks fall back
to a save every 5 seconds.

Verification: whitelist analyzer build, solution build, 20 ArcanePower runtime
suites, energy policy checks and 46 repository node tests all passed. The
harnesses gained no-op profiler/terminal doubles and the grid-indexed loop
signature.

Not changed yet; check these against a profile first: the per-frame pulse
emissives on incomplete/precharging reactors (`UpdateAppearance`), per-frame
manifold poses (`UpdateThermalMode`), and the 2 Hz reactor state broadcast
(~730 bytes per reactor per observer).
