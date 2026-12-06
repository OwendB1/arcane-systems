# Arcane Thrust

Arcane Thrust is the propulsion half of Arcane Power's gameplay loop for Space Engineers 1, in development. Rather than a standalone thruster pack, it gives the reactor's surplus heat somewhere to go: plasma boost for the hydrogen thrusters you already fly. The design uses ordinary hydrogen in two states. A ship can fly on cold hydrogen, or spend heat and electricity to charge it into plasma for higher thrust. A carrier can do the charging for a small craft. Charger throughput determines the thrust a ship can sustain. Stored plasma determines how long it can exceed that rate.

**Playable development build.** The mod has four plasma tanks, one large-grid recovery charger and the small-grid Arcane Shuttle Main in exposed and hull mounts. Every thruster that burns hydrogen boosts on plasma: vanilla, Industrial and Reskin hydrogen thrusters, other mods' hydrogen engines and the Shuttle Main. The recovery charger is the only connection to the reactor. A loaded small-grid miner has charged from a carrier, lifted on plasma boost and returned on hydrogen in offline survival and on a private dedicated server with an independent client. Enable the companion Arcane Power development build for recovery charging. [Flight measurements](#propulsion-acceptance)

### Grid roles

Install the reactor, Brayton circuit and recovery charger on a **large-grid carrier or station**. A **small-grid shuttle** carries a receiving tank, batteries for confinement, and a dual-mode thruster. It departs with a finite charge. A docked connector transfers propellant between the two vessels. Reactor heat stays on the carrier's circuit.

### Engines

Plasma boost needs no new engine blocks. Any thruster whose fuel is hydrogen spends plasma from connected Arcane plasma tanks, adding up to half its native thrust at 2,000 N·s per litre. Ratings below are at full effectiveness, before Ship Core Framework or other modifiers.

| Thruster | Hydrogen | With plasma | Plasma draw |
| --- | ---: | ---: | ---: |
| Large Hydrogen Thruster, large grid | 7.20 MN | 10.80 MN | 1,800 L/s |
| Small Hydrogen Thruster, large grid | 1.08 MN | 1.62 MN | 270 L/s |
| Large Hydrogen Thruster, small grid | 480 kN | 720 kN | 120 L/s |
| Small Hydrogen Thruster, small grid | 98.4 kN | 147.6 kN | 24.6 L/s |
| Arcane Shuttle Main, small grid | 480 kN | 720 kN | 120 L/s |

The Industrial and Reskin variants match their base thrusters. Other mods' hydrogen engines boost by the same rule from their own ratings. The **Arcane Shuttle Main** is the one engine block in the mod. Open **G → Arcane Systems** on a small grid and scroll its tile for the exposed rear mount or the airtight hull mount. Both occupy 3 × 3 × 5 small cells and use a separate tank. The recovery charger has its own entry, and the plasma storage tile scrolls through the four tanks.

The recovery charger occupies 3 × 1 × 1 large cells. Its duplex flange connects to Arcane Power and its conveyor end serves the hydrogen feed and separate plasma storage. [Recovery charger model](assets/arcane-recovery-charger.blend) · [In-game view](assets/recovery-charger-review.png)

### Reading the exhaust

Vanilla and modded hydrogen thrusters keep their native flame. While one spends plasma, a violet plume with a pale cyan core fades in over that flame, scaled to the share of boost, and disappears when boost ends or the tanks run dry. The Shuttle Main hides the native flame and draws its whole exhaust: ice blue on ordinary hydrogen, violet as it spends plasma.

The plume fills the nozzle opening. Its glow sits four percent of a nozzle diameter behind the lip and narrows into the first compression cell downstream. At low throttle the jet is short and diffuse. At full throttle it extends about eight nozzle diameters past the lip. A translucent jet surrounds a row of bright compression points that fade downstream into a broader, gently wavering tail. The shape draws on the close-up of ESA’s variable-thrust engine test. In dense air the jet stays narrow and its diamonds are bright. As local atmospheric density falls, the downstream envelope widens and the diamonds soften. [Hot-fire footage](https://www.esa.int/ESA_Multimedia/Videos/2024/08/New_variable_engine_undergoes_dynamic_testing)

The plume's size comes from each model's native exhaust dummy, so it matches vanilla and modded nozzles. The visible tip does not measure the native exhaust damage range. The effect draws within 700 m of the engine. Remote clients use the existing access-filtered, once-per-second drive readings for boost color. Engines that are not boosting send no readings.

## Propulsion design

| Part | Player behavior |
| --- | --- |
| Recovery charger | Fit one large-grid charger to a duplex Brayton circuit. It charges by itself whenever that circuit has heat: while the reactor runs, or from retained heat after shutdown. It draws hydrogen from its own buffer and its own ship's hydrogen tanks, never from docked craft, and draws grid electricity to ionize it. It fills every connected plasma tank, docked craft first, with no Stockpile needed. When tanks are full or an input runs short, charging falls to what the tanks accept and the inputs support. The terminal shows the charger's state: charging, waiting for circuit heat, no hydrogen, storage full or waiting for power. |
| Plasma charge tank | Large- and small-grid tanks draw standby power plus a holding load that grows with stored plasma. A docked craft can use shore power. After undocking, its battery or generator must sustain the field. A power shortfall starts a visible hold timer. Once it expires, plasma gradually cools back into hydrogen. Restoring field power preserves the remaining charge. |
| Any hydrogen thruster | Hydrogen supplies native thrust. Plasma supplies up to half again from the same nozzle. The drive draws from live production and stored charge. When charge runs out, available hydrogen supports baseline thrust, including dampener braking. The cockpit shows plasma burn time at current throttle, accounting for ongoing production. |
| Docked transfer | A carrier or station charges its own tanks and supplies connected shuttles. A shuttle needs a local tank, propellant path, and field power to leave port. It can fly its mission without an onboard reactor. |

### Integration with Arcane Power

Reactor heat reaches the engines one way: a recovery charger stores Brayton circuit heat as plasma, and any hydrogen thruster spends it. A carrier with chargers and tanks sustains boost for as long as its circuit supplies heat; a shuttle carries a finite charge away. Arcane Power owns four independent circuit heat balances, and every charger on a circuit follows one rule each simulation frame:

1. **Backlog first.** Heat the circuit's coolers could not remove this frame, including heat retained during cooldown, is offered first. It costs nothing and relieves an overloaded or cooling-down circuit.
2. **Then live circuit heat.** The rest comes from the circuit's paid heat ahead of the turbine. That heat no longer becomes electricity: at 80% Brayton conversion, 1 GW to charging costs up to 0.8 GW of electrical output, and the turbine's cooling load falls with it.

One exchange rate turns that heat into thrust: **circuit heat gives 2 MN per GW at the nozzle.** A charger stores 1 MJ per litre and an engine returns 2,000 N·s per litre. Each charger takes up to 1 GW, which makes 1,000 L/s; two chargers sustain the full 3.6 MN boost of one large-grid Large Hydrogen Thruster. Chargers share a circuit in a fixed order. Charging is limited to what the circuit's turbine accepts from its quarter of reactor heat, so fuel tier and turbine tier set how much a circuit can charge. The reactor status display lists backlog and live charging heat per circuit, with the electricity forgone. Standalone Aether uses integrated cooling and cannot charge. The Brayton loop's CO₂ and the reactor's paid fuel reserve stay inside Arcane Power. [Power balance](../ArcanePower/THERMAL-POWER.md) · [Runtime accounting](../ArcanePower/THERMAL-RUNTIME.md#arcane-thrust-integration)

### Flying a charged ship

1. Fit the charger’s duplex end to a complete carrier Brayton circuit. Connect the opposite conveyor end to the ship's hydrogen tanks and a plasma tank. The charger starts as soon as the circuit has heat; no Stockpile is needed. One charger can convert 1,000 L/s at 20 MW of ionizer power and 1 GW of circuit heat, backlog first and then live heat; a full 50,000 L shuttle tank takes 50 seconds. A hot shutdown circuit can continue charging from its retained heat.
2. Lock the shuttle connector. The charger fills docked plasma tanks before the carrier's own, so the shuttle tank needs no Stockpile. Stockpile on a plasma tank still pulls from other plasma tanks, for example from carrier storage while the reactor is off; turn it off before flight. Carry ordinary hydrogen and battery power. A full 50,000 L shuttle tank needs 100 kW of field power plus its native tank load.
3. Fly on hydrogen as usual. To boost, hold the boost input while piloting a cockpit or remote control. By default this is the game's **Sprint** control (Shift; cockpits otherwise ignore it). Type `/at boost bind` in chat and press a key, gamepad button or trigger to record your own; `/at boost reset` restores Sprint and `/at boost` shows the current binding. The first time a gamepad is used in a ship, a prompt asks you to record a gamepad button, because no free in-ship control exists by default. A recorded input keeps its normal game action, so choose one you do not use in ships. Bindings are saved per player in the mod's local storage and follow you across worlds and servers. Keyboard flight fires engines at 0 or 100%, so throttle cannot request boost. While the key is held, every engine on that construct firing at full demand blends in plasma; engines firing in other directions and partial dampener corrections stay on hydrogen. The client reports the hold to the server, which checks that the sender is that controller's pilot and drops a hold that stops refreshing for one second. At full thrust a Shuttle Main or small-grid Large Hydrogen Thruster adds 240 kN at 120 L/s. A large-grid Large Hydrogen Thruster adds 3.6 MN at 1,800 L/s. Every hydrogen thruster adds up to half its current thrust at the same 2,000 N·s per litre, so atmospheric effectiveness and modifiers carry through. With one full shuttle tank, one unmodified shuttle main has about 417 seconds of full boost. The engine's native burn draws about 386 L/s of ordinary hydrogen at stock settings, so that burn also needs about 161,000 L of hydrogen; with smaller hydrogen tanks, hydrogen runs out first. A single 15,000 L hydrogen tank sustained 38.9 seconds on the offline bench. At lower throttle the engine can brake on hydrogen alone.
4. On a cockpit screen or LCD, select **Scripts → Arcane Plasma Endurance**. It shows added thrust, draw and time remaining at the measured net withdrawal rate. Other engines and simultaneous charging affect the estimate. The terminal and blue bell ring follow the same server readings. The server samples once per simulation second. [In-game endurance display](assets/plasma-endurance-review.png)

## Delivery checklist

- [x] **Foundation.** Create the mod folder, define the plasma resource, and package validated mod data with the same command locally and in CI.
- [x] **First tank modeling pass.** Build SEUT mains for the carrier tank (3 × 1 × 1 large cells) and shuttle tank (5 × 3 × 3 small cells). Use Arcane Power's native materials and grid-specific conveyor faces. Review both service and conveyor faces at 1.8, 2.4 and 3.0 m. Each conveyor empty has a 90° roll around its outward local Z axis. [Tank mains](assets/arcane-plasma-tanks.blend) · [Procedural source](assets/build_plasma_tanks.py)
- [x] **Prepare tank prototypes for the game.** Each tank has a native main, six collision hulls, two distance LODs and three weld stages. Both conveyor empties retain the quarter-turn in the compiled MWM. Both ends support two-way transfer, with small conveyor ports on the shuttle.
- [x] **Prove storage and transfer in SE.** Load both tanks in offline survival, transfer plasma through locked connectors, disconnect mid-fill, then save and reload. The measured balances are recorded below.
- [x] **Implement powered confinement.** Verified shore power, battery handoff, an outage shorter than the hold time, sustained cooling, hydrogen overflow and a mid-outage save/reload in offline survival. [Confinement test](#powered-confinement)
- [x] **Model the standalone shuttle engine.** Review the castings, mount hardware, conveyor, bell interior, packed textures and two distance models. [Model and review](#standalone-shuttle-engine)
- [x] **Package both shuttle mounts.** Compile collision, two LODs and three weld stages for each. Install the hydrogen definitions and verify the hull seal against exposed and partial-weld controls. [Hull pressure test](#hull-mounted-shuttle-engine)
- [x] **Large-grid engines (retired).** The Ship Main, Vacuum Triple, Atmospheric Lander, their hull mounts and nozzle steering were removed in favour of boosting the vanilla hydrogen thrusters.
- [ ] **Vanilla integration.** In game, boost vanilla, Industrial and Reskin hydrogen thrusters on both grids, check the violet overlay on their native flames and confirm ion and atmospheric thrusters stay untouched.
- [x] **Recovery charging.** Exercise running and shutdown circuits, competing chargers, exhausted heat, a cold circuit and a full destination.
- [x] **Dual-mode flight.** Verify both grids and mounts, hydrogen fallback, dampeners, override, conveyor isolation and Ship Core Framework modifiers.
- [x] **Loaded multiplayer flight.** Charge through the connector, undock on battery power, lift the ore load and redock on hydrogen with an independent client observing.
- [x] **Drive Priority (retired).** The dedicated thermal main was removed. Carriers now sustain boost on any engine through recovery chargers.
- [x] **Shuttle construction and exhaust.** Exercise native weld stages and compare in-line and lateral exhaust damage.
- [x] **Survival sortie and plume checks.** Charge an ore-loaded shuttle from empty, fly and redock. Check each engine mount at two throttle settings.
- [x] **Distance models.** Inspect both Shuttle Main mounts on either side of both authored LOD distances.

### Propulsion acceptance

> The measurements below predate the unified heat economy and the vanilla integration. The charger then drew pre-rejection cooling load for free at up to 250 MW, plasma returned 480 N·s per litre, only Arcane engines boosted, and the since-retired Drive Priority block reached 12 MN on 1 GW. Rows for the retired large-grid engines were removed. The rule and rates above are covered by `ArcanePower/tools/check_propulsion_allocation.py`; repeat the recovery, boost, endurance and Drive Priority rows in game before relying on their numbers.

| Test | Observed in SE1 |
| --- | --- |
| Recovery and cooling | On a hot shutdown circuit two chargers each reached 250 L/s at 5 MW. Together they converted 825 L of hydrogen into 825 L of plasma before production stopped. On a running plant a charger reduced the required cooling from 200 GW to 199.75 GW. Disabling it restored the full load. A full 500,000 L destination left the charger’s feed untouched. On a cold circuit, two powered chargers each retained their 8,000 L feed and produced zero plasma over ten seconds. |
| Plasma boost | Both shuttle mounts and the since-retired ship main burned on hydrogen and plasma. A disconnected tank kept its charge. With Ship Core Framework applying 1.25× force and 1.1× efficiency, the shuttle produced 600 kN native thrust plus 300 kN boost at 625 L/s. Depletion preserved the native modifiers. |
| Loaded miner | A full iron ore hold brought the miner to 18,299 kg in 9.81 m/s² gravity. The dedicated server charged the shuttle from zero at about 250 L/s. Its 483.33 L departure charge took about two seconds of active charging, required 0.968 kW of confinement power at departure and supplied roughly 0.97 s of full boost. The independent client saw confinement, boost, depletion and the return connector lock. The server recorded a 50.14 m climb and a hydrogen-powered return. The fixture supplied retained heat in the saved reactor and used a scripted flight controller. |
| Full-tank offline sortie | One recovery charger on a running Helion carrier filled the docked shuttle from zero to 50,000 L in 200 seconds of active charging at 250 L/s and 5 MW. The 18,299 kg ore-loaded miner launched with 15,000 L of hydrogen, climbed 50.15 m in Earthlike gravity, braked and relocked after 29.0 seconds. At lock it had 9,639 L of hydrogen and 48,150 L of plasma. This short, scripted lift used 3.7% of the plasma tank. On the same planetary stand an earlier Empyrean run stopped charging at 10,883 L and lost its dock. Carrier cooling and a stockpiling charger with a replenishable hydrogen feed matter for sustained charging. |
| Sustained full boost | Two unmodified small-grid mains started at full override with 50,000 L of plasma each. The 15,000 L hydrogen supply emptied after 38.9 s. Thrust stopped with 30,558 L of plasma still aboard. The 500,000 L hydrogen supply sustained boost for 100.0 s, consuming 38,560 L of hydrogen and all the plasma. Native 480 kN thrust continued after depletion. |
| Endurance display | A separate, longer multiplayer burn drew about 500 L/s. The client showed 3, 2 and 1 seconds remaining before hydrogen fallback. The LCD rendered 240 kN and 500 L/s at full boost offline. An independent client displayed 124 kN and 258 L/s across a partially boosted sampling interval, then returned to hydrogen. The terminal reports the previous sampling interval, so boost can still appear briefly after the native tank reaches zero. |
| Shuttle construction and exhaust | Both mounts advanced through all three construction meshes. In a burn test, armor in the plume fell from 100 to 50 integrity while the lateral sample stayed at 100. Exact clearance depends on the installation. |
| Camera distance | In offline survival, both Shuttle Main mounts retained their silhouettes at 5, 30, 40, 80 and 100 m around the native 35 and 90 m LOD settings. The bell ring becomes faint at the farthest distances. |

The multiplayer replay used the extracted development ZIPs and a loopback dedicated server running SE 1.211.18. Pulsar and Magnetar loaded the unpublished mods through private test profiles. For the LCD replay the fixture refreshed the game’s text-surface script registry after the private profile loaded its scripts. Normal world-mod loading performs that discovery itself.

## Development pipeline

The packaging command uses the checked-in game assets. To rebuild the three exhaust sprites, run `python3 ArcaneThrusters/assets/build_plume_textures.py` on the Arcane Power texture workstation. To rebuild the native models on the Arcane Power authoring workstation, run `python3 ArcaneThrusters/tools/build_tank_models.py` for the tanks, add `--charger` for the recovery charger, or run `python3 ArcaneThrusters/tools/build_engine_models.py` for both Shuttle Main models. Each build opens disposable Blender processes, uses Power's weld-mesh and LOD helpers, and compiles with SEUT, Havok and MWMBuilder. The game's model importer checks triangle counts, embedded collision, LOD paths, texture references, conveyor transforms and each engine’s exhaust transforms before installation into `src/`. MWMBuilder flags degenerate render triangles on some meshes, principally the distance LODs. The acceptance table records the models sampled in the game camera.

With MDK pointed at the installed SE1 binaries, run these commands from the repository root.

```sh
dotnet build arcane-systems.sln
python3 ArcaneThrusters/tools/package_mod.py
python3 ArcanePower/tools/package_release.py --preview
```

The Power preview command writes the matching companion ZIP under `ArcanePower/.cache/release/`. The packager checks mod metadata, SBC XML, the plasma gas ID, all seven block definitions, their main, weld and distance models, the Shuttle Main's grid dimensions and airtight flags, seven dedicated build-menu icons, seven model textures, three exhaust sprites and their transparent materials, and the propulsion scripts. The runtime includes 42 native MWM files. It writes `ArcaneThrusters/artifacts/ArcaneThrusters.zip` with the contents of `src/` at the archive root. For a local test, extract that ZIP into a local mod folder named `ArcaneThrusters` and enable it in the test world.

To regenerate the seven build-menu icons, run `python3 ArcaneThrusters/tools/build_block_icons.py`. The renderer frames each block’s authored main meshes, and Arcane Power’s texture converter produces transparent premultiplied BC7 sRGB icons with a complete mip chain. [Block icon sheet](assets/block-icons-review.png)

The GitHub Actions workflow runs the packaging check on relevant pull requests and pushes to `main`, and supports manual runs. It retains the ZIP as a development artifact. [Packaging workflow](../.github/workflows/arcane-thrusters.yml)

## Standalone shuttle engine

The shuttle carries a separate plasma tank and feeds the engine through one native small conveyor on its mounting face. The engine occupies **3 wide × 3 high × 5 long small-grid cells** (1.5 × 1.5 × 2.5 m). Four mounting pads surround the inlet. The smooth flared bell and offset curved duct follow the supplied Raptor 3 silhouette. The pump cover, valve manifold and cable runs stay exposed for inspection.

The close model includes tapered suspension links with pin bores, a scroll housing with raised cover webs, a stepped valve casting, a clamp latch and seven recessed injector wells. A dedicated emissive material forms the blue ring inside the bell. The drive controller brightens it during plasma boost. [Blender model](assets/arcane-shuttle-nozzle.blend) · [Detail views](assets/shuttle-engine-review.png)

| Native mesh | Switch distance | Triangles |
| --- | ---: | ---: |
| Main | Close view | 37,898 |
| LOD1 | 35 m | 16,528 |
| LOD2 | 90 m | 6,876 |

The bell uses a cylindrical UV unwrap with separate regions for the exterior and liner. A 2048 × 1024 color/metal and normal/gloss pair carries the stencil, brushed exterior, heat-tinted lip and fluted bore. The cast housings use a separate 512 × 512 pair. The blue emitter reuses the tank field textures. The LODs rebuild the bell with 40 and 24 evenly spaced sectors, respectively, preserving the liner, stencil and emitter as small hardware drops out.

**Verification.** Reviewed the model in Blender at 1.8, 2.4 and 3.0 m and compared the three detail levels from the same angle. Compiled all three meshes in a disposable SEUT/MWMBuilder export and read them back with the game's model importer. The importer confirmed the triangle counts, LOD distances, material references, mount-side conveyor and outward flame dummy. The final compile reported zero degenerate triangles. The packaged models now include collision and three weld stages. Flight measurements appear in the acceptance table.

**Rebuild.** The Blender generator uses Arcane Power's mesh and LOD helpers and the installed SEUT material libraries. The checked-in DDS maps are the inputs for a normal model rebuild. To regenerate those maps as well, run the first command before the second from the repository root.

```sh
python3 ArcaneThrusters/assets/build_nozzle_textures.py
blender -b --python-exit-code 1 -P ArcaneThrusters/assets/build_shuttle_nozzle.py
```

## Hull-mounted shuttle engine

Choose **Arcane Shuttle Main (Hull Mount)** for a pressure wall. Its square casing fills the same 1.5 × 1.5 × 2.5 m envelope as the exposed engine. The bell lip sits inside the exhaust face. A closed pocket at the opposite end surrounds the small conveyor port. Four sides and the rear accept adjacent blocks. The casing costs 30 extra steel plates. Choose **Arcane Shuttle Main (Exposed)** for external mounting on its four rear pads. Both retain the blue emitter inside the bell. [Hull model](assets/arcane-shuttle-hull.blend) · [Nozzle, conveyor and hull-fit views](assets/shuttle-hull-review.png)

**Pressure test, 21 November 2026.** Three powered small-grid armor chambers in offline SE1 each had one 3 × 3 opening. A vent and the room query sampled the chamber behind each engine. Results held across repeated simulation updates.

| Engine across the opening | Weld level | Room airtight | Vent can pressurize |
| --- | ---: | --- | --- |
| Hull mount | 100% | Yes | Yes |
| Exposed mount | 100% | No | No |
| Hull mount | 75% | No | No |

The flight measurements above use the same shuttle definitions.

To regenerate the hull after changing the exposed engine, then compile and validate both shuttle variants, run from the repository root.

```sh
blender -b ArcaneThrusters/assets/arcane-shuttle-nozzle.blend --python-exit-code 1 -P ArcaneThrusters/assets/build_hull_engine.py
python3 ArcaneThrusters/tools/build_engine_models.py --family shuttle
```

## Docked transfer test

On 20 November 2026, an offline SE1 survival fixture used a battery on each grid, a standard large-grid connector and a medium connector on the shuttle. The prototype capacities are **500,000 L** on large grid and **50,000 L** on small grid. The fixture seeded the carrier at 40% charge and enabled shuttle stockpiling after lock. It disconnected during transfer and disabled the carrier connector to prevent a second lock.

| Checkpoint | Carrier | Shuttle |
| --- | ---: | ---: |
| Before docking | 200,000 L | 0 L |
| Disconnected mid-fill | 199,000 L | 1,000 L |
| After save and reload, still disconnected | 199,000 L | 1,000 L |

The table rounds to the nearest litre. The largest per-tank change across reload was under 0.003 L. This exercise covers native storage, two-grid transfer and save persistence. This early fixture seeded the charge. The later miner flight used the recovery charger.

## Plasma reservoir

The **Arcane Plasma Reservoir** is bulk storage for carriers and stations. It fills 3 × 3 × 3 large cells like the vanilla hydrogen tank, with the same build cost and a large conveyor port at the centre of all six faces. An upright field-wound vessel sits in a frame of four side posts, cross-shaped end frames, edge rails and corner columns. It holds **7,500,000 L**, half the vanilla tank's hydrogen capacity, the same ratio as the carrier tank to its vanilla counterpart. One recovery charger fills it in about two hours. It uses the same confinement script as the other tanks. Collision is one box over its cells, because SE allows ten collision shapes and the frame closes every face. [Model](assets/arcane-plasma-tanks.blend) · [Generator](assets/build_plasma_tanks.py)

Rebuild only the reservoir's models with `python3 ArcaneThrusters/tools/build_tank_models.py --only ArcaneThrusters_PlasmaReservoirLG`. The compiler checks its six port positions.

## Small plasma tank

The **Arcane Small Plasma Tank** is the carrier tank scaled to 3 × 1 × 1 small cells, with a small conveyor port at each end. It holds **7,500 L**, half the vanilla small hydrogen tank's capacity, and costs the same. That is about a minute of full boost for one Shuttle Main or small-grid large hydrogen thruster. Rebuild it with `python3 ArcaneThrusters/tools/build_tank_models.py --only ArcaneThrusters_PlasmaTankSmallSG`.

## Conveyor port highlights

Each conveyor detector names its own port mesh in a `highlight` property, and that mesh's name ends in `_section`. The export hangs each main model from a single root, because MwmBuilder reads mesh sections only from the children of the first top-level node. Without both, SE draws a fallback box from the dummy instead of highlighting the port. The model compiler runs the probe's `--highlights` check on every main model and fails when a detector's section is missing.

## Powered confinement

The prototype draws **2 W per litre of stored plasma**, plus the native tank load of 1 W at rest or 1 kW during transfer. At full charge the holding field alone takes **1 MW** for the carrier tank, **15 MW** for the reservoir, **100 kW** for the shuttle tank or **15 kW** for the small tank. A 20,000 L shuttle needs 40.001 kW at rest. The tank terminal shows field state, hold time during an outage, actual and requested power, and the recovered and vented litres from the latest cooling event.

An underpowered, switched-off or nonfunctional tank has **10 simulation seconds** of hold. After that, each additional second cools 1% of nominal capacity, capped at the plasma remaining. This gives 5,000 L/s on the carrier tank, 75,000 L/s on the reservoir, 500 L/s on the shuttle tank and 75 L/s on the small tank. Each litre removed yields one litre of ordinary hydrogen. Accessible, working hydrogen tanks on a connected conveyor path receive what fits. The rest vents in the same tick. A grid-wide blackout can therefore lose all cooled gas even with spare tank capacity. Returning power freezes the loss at the remaining plasma level. These values are tuning choices for the first flight.

### Survival acceptance run

The carrier held 200,000 L and the shuttle held 20,000 L. Both started in Stockpile. A 15,000 L ordinary hydrogen tank on the shuttle started at 14,100 L. All values below are rounded to the nearest litre.

| Action | Shuttle plasma | Ordinary hydrogen | Observed result |
| --- | ---: | ---: | --- |
| Lock connectors and switch off the shuttle battery | 20,000 L | 14,100 L | Shore power supplied 40.001 kW to the shuttle tank. |
| Enable the battery and disconnect | 20,000 L | 14,100 L | The shuttle carried its own field load. |
| Switch the battery off for four seconds, then restore it | 20,000 L | 14,100 L | The hold countdown cleared with the charge intact. |
| Disable only the plasma tank, save six seconds into the outage, then reload | 20,000 L | 14,100 L | Four seconds of hold remained. |
| Keep the field off for three cooling ticks | 18,500 L | 15,000 L | The first 500 L fit. On the next tick 400 L fit and 100 L vented. The third tick vented all 500 L. |
| Restore the field, then cut power to the whole shuttle for a second outage | 17,500 L | 15,000 L | The restored field first held 18,500 L at 37.001 kW. After the next hold expired, 1,000 L vented while the hydrogen tank was offline. Battery power stabilized the remaining charge. |

After redocking, the carrier released 32,500 L to fill the shuttle to 50,000 L. Both tanks reported confinement throughout the 15-second observation. Their combined plasma balance before and after transfer agreed within 0.004 L.

The carrier and shuttle use the same confinement script. Native tanks own gas balances and the server debits plasma before crediting hydrogen. The tank saves its outage progress alongside the native fill level. The dedicated-server flight above checked the same field readings on an independent client.
