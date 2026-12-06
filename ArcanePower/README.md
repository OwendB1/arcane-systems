# Arcane Power prototype

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3819727962)
· [Publishing workflow and gallery sources](RELEASE.md)

Version **0.8.1** organizes large-grid models into named folders and removes
392 MiB of padding from the native model files.

Version **0.8.0** reduces multiplayer work on grids with multiple reactors.
Reactors share conveyor discovery and check up to four inventory slots or skipped
blocks per tick. Grid and inventory events keep cached data current. Thermal
warnings and cooldown estimates now come directly from the heat equations at
the observed load and cooling rates. Reactor and turbine telemetry snapshots are
built only when a player can receive them.

Version **0.7.0** makes several reactors and players share a server far more
cheaply. Each Brayton circuit now works from its own grids instead of scanning
every thermal block in the world, blocks save when the game serializes them
instead of every second, and pipe flow sync sends only changes plus a 2 s
refresh. Distant reactors animate at a reduced rate, and terminal text rebuilds
at full rate only while a terminal is open (programmable blocks see it at most
2 s old). Admins can run **`/ap profile [seconds]`** to capture per-system
timings and network use; see [the performance pass](../docs/arcane-power-multiplayer.md#multi-reactor-performance-pass--29-november-2026).
The construction guide also places and checks Arcane Thrust recovery
chargers, and an expired core in a world with damage disabled now disperses
harmlessly instead of waiting at zero forever.

Version **0.6.1** makes the vent duct and vent outlet paintable on their main grey
metal; the reactor's roof hatch keeps its finish. Containment controllers now
mirror onto the opposite reactor socket instead of floating off the grid.
Every other public block now mirrors correctly in symmetry mode as well:
pipes, turbines, coolers, radiators, vents, the Energy Core and its modules.
Mirrored pipes keep their hot and cold channels aligned. Handed blocks swap to
their mirrored partner: turbines, roll adapters and rolled elbows. Turbines
are two cells thick, so a mirrored copy can land one cell off the mirror plane;
a crossover's mirrored copy twists the other way, but its sockets still line up.
Brayton circuits can also supply Arcane Thrust recovery chargers, which
store circuit heat as plasma for any hydrogen thruster; see [the Arcane Thrust integration](THERMAL-RUNTIME.md#arcane-thrust-integration).

Version **0.6.0** fixes the multiplayer reactor dashboard getting stuck on
`WAITING FOR REACTOR STATE` and speeds up world loading in singleplayer and
multiplayer. [Lab measurements](../docs/arcane-power-multiplayer.md#lab-load-times-on-20-november-2026)

Version **0.5.0** added eight pipe configurations in bare and manifold forms:
reversed elbows and risers, a reversed roll adapter, a 180° crossover and four
rolled elbows. All are available in the pipe scroll groups, with server-enforced
hot/cold alignment. See the [construction guide](THERMAL-CONSTRUCTION.md).
Live game validation of the new fittings remains pending.

Version **0.4.0** added server-owned reactor telemetry and energy-bank
synchronization, supported distant antenna terminals, and kept cosmetic
animation work off dedicated servers. See the
[multiplayer checklist and validation](../docs/arcane-power-multiplayer.md).
Live multiplayer validation remains pending.

Version **0.3.0** added sealed 1×1×1 pipe rotors with a real rotating cuff,
native Advanced Rotor mechanics and a 10–30 cm adjustable casing gap. The head
carries a real subgrid and a duplex thermal connection. The radiator tracking
base remains a separate same-grid mechanism with up to three panels. See
[rotor details](THERMAL-RUNTIME.md#sealed-pipe-rotor).

Fixed hull radiators are **1 deep × 2 high × 3 wide**, with airtight full-block
backing, four self-sealing radiator edge unions and a lower rear H/C pipe socket.
They provide 1/10 GW standard/upgraded cooling in shaded vacuum and use no Solar
Cells. See [hull radiator details](THERMAL-RUNTIME.md#hull-radiator).

Manifold pipes, tracking bases, atmospheric coolers and top vent outlets seal
against adjacent hull blocks. Existing combined radiators become the new base;
rebuild their panels. Failed cooling blocks retain their physical circuit while
rejecting no heat, allowing thermal runaway. Removed blocks can breach ordinary
pipes; hull-radiator neighbors close their sockets automatically.

Cleanup is required after every completed modelling pass; follow
[the asset workflow](assets/AGENTS.md#cleanup-after-every-modelling-pass).
Scratch scripts, renders, recordings, logs, export staging and obsolete validation
reports are disposable. Historical descriptions below retain past findings;
references marked "report pruned" no longer have a stored report.
Validation retains only required tool inputs, preservation baselines and the latest
delivery summary; see [retention rules](validation/README.md). Generated reports
are ignored by default to prevent them accumulating in Git.

Production blends, named checkpoints, texture/icon sources, current runtime assets,
Workshop artwork and the current release ZIP are preserved. Accepted physics live
in `assets/collisions/`; native comparison inputs live in `assets/native-baselines/`.
The source export ledger remains in `validation/thermal-models/`.
`src/Models/Cubes/large` contains current runtime models in shallow family
folders. Thermal mains, subparts, weld stages and LODs are together in
`Thermal`. `Energy` and `EnergyLegacy` keep the pillar and compact storage
meshes separate for existing saves. `Reactor` holds the shared reactor models.
The native export tools strip MWM buffer padding and retain content hashes in
individually versioned filenames such as LODs. Restart the game after replacing
models at an existing path during local development so it reloads cached meshes.
Regenerate FBX/XML staging from production blends before another native build.
Successful packaging prunes unused exports after preserving rebuild inputs.

The reactor has dedicated blue control keypads on opposite sides of its lower
housing. Both sit clear of the conveyor frames, with at least 15 cm keypad clearance.
The Energy Core has a matching keypad on an exposed lower docking-frame side,
clear of installed modules. Each keypad highlights independently and opens its
own block's native control panel; inventory and upgrade access remain separate.
The Energy Core's original roof console and all six module consoles also use
panel-only contour highlights. Their terminal bodies export as mesh sections,
and each detector points to its own section instead of showing the old yellow
detector-volume overlay. Native export validation checks every terminal link.
The module contour was verified in the live prototype lab after reload; all
eight energy-family terminal links passed native mesh-section checks.
The original reactor/core keypads were checked in the existing Prototype Lab: their separate yellow
highlights resolve, and pressing K selects the owning core/reactor in Control Panel.
The relocated reactor pair retains that native detector/mesh-section setup.

The current authoring sources are `assets/arcane-power-prototype.blend` (archived reactor design),
`assets/arcane-energy-core.blend` (battery), `assets/arcane-power-fuels.blend` and
`assets/arcane-thermal-models.blend` (Brayton family). Shared thermal geometry is
in [thermal_parts.py](assets/thermal_parts.py); current scene construction and
review are owned by [build_thermal_models.py](assets/build_thermal_models.py) and
[review_thermal_models.py](assets/review_thermal_models.py). The retired concept
builders/checks, intake-vane builder and old four-hatch prototype check were
removed. Current builders, exporters, icon tools and refinement/audit tools remain
rebuild sources even when they are run manually.

Arcane Power is an SE1 reactor, fuel-processing and energy-storage mod in development. The current large-grid reactor fits **5×5×3 cells** (SE `Size=(5,3,5)`). Its rounded housing has three native-size conveyor access hatches plus a centered top conveyor connection behind the vent hatch, two base upgrade sockets and curved chamber glass. This is an engineering slice of the [mod plan](../docs/arcane-power-plan.md), not the finished progression.

White painted panels accept the game's normal block colors and compatible armor
skins. While holding a block, open the paint menu (default **P**), select a color
and skin, then paint the installed block (default middle mouse button). Clean,
Battered, Carbon Fibre and camouflage skins target the native painted materials;
the game carries the finish onto moving subparts and matching LOD surfaces.
The vent duct, vent outlet and the outlet's hatch leaves paint the same way on
their main grey metal; darker trim, hazard markings and lights keep their
finishes. The outlet uses its own `ArcanePower_VentOutletHatch` model, so the
reactor's roof hatch (`ArcanePower_VentHatch`) stays unpainted.
Bare silver metal, glass, seals and indicator materials retain their own finishes.
Some vanilla skins only define replacements for armor-block materials, so their
coverage on machinery can differ. No separate Arcane texture setting is needed.

Reactor hardware now has explicit construction recipes instead of inherited small-reactor, productivity-module and conveyor costs. The quantities below are per block, with repeated structural layers summed. Advanced controllers have ten times the standard controller's superconductors; the vent outlet adds more actuation and control hardware than a plain duct.

| Component | Reactor | Standard controller | Advanced controller | Vent duct | Vent outlet |
| --- | ---: | ---: | ---: | ---: | ---: |
| Steel plate | 3,000 | 300 | 600 | 240 | 360 |
| Interior plate | — | — | — | 80 | 120 |
| Construction | 1,000 | 150 | 300 | 120 | 180 |
| Metal grid | 600 | 40 | 80 | 40 | 80 |
| Large steel tube | 240 | — | — | 40 | 60 |
| Small steel tube | — | 80 | 160 | 40 | 80 |
| Reactor component | 2,000 | — | — | — | — |
| Motor | 200 | 40 | 80 | 16 | 64 |
| Computer | 400 | 150 | 500 | 16 | 64 |
| Superconductor | 1,500 | 300 | 3,000 | — | — |
| Bulletproof glass | 160 | — | — | — | — |

`tools/prepare_lab.py::hardware_components` owns these recipes for both the shipped definitions and future generation, including the archived reactor template. Component IDs, critical components and package contents have been checked; survival balance remains provisional.

The pipe catalog has one shared duplex family: straight, elbow, riser, tee,
cross, roll adapter, reactor adapter and end cap. Each has bare and manifold
styles, kept in separate eight-block scrolling groups. Both styles share socket
geometry, H/C orientation and animated flow. Old HP/LP IDs remain as 28 hidden
compatibility aliases, reusing the current models and icons.

The Arcane Systems build tab shows one scrollable entry each for battery upgrade
modules, radiators/coolers/extension panels, vents, turbines and controllers.
Each group includes its standard and advanced versions; the turbine group also
includes mirrored versions. The two pipe groups remain separate. The reactor and
Energy Core retain their own entries. Individual variants remain buildable by
scrolling through their group. The definition generators preserve this layout.

The current thermal catalog has 31 public blocks plus the hidden pipe aliases.
Each reactor manifold supplies an independent circuit with one turbine and its
own cooling. Four circuits provide full capacity; a breach isolates the affected
circuit, and losing all valid circuits stops generation. Only an explicit manual
startup with all four circuits defective sets the circuit-loss latch; normal
shutdown and unfilled circuits do not.
See [construction and recovery](THERMAL-CONSTRUCTION.md) for setup, commissioning,
migration and cooling placement, and [power balance](THERMAL-POWER.md) for ratings
and efficiency. Existing shared plants migrate disabled with their heat retained.

The saved Blender file opens on the compact turbine comparison with scale guides;
cooler hull fit, three-panel radiator stack and pipe comparisons remain available.
Rerun the [model audit](assets/audit_thermal_models.py) and
[LOD audit](assets/audit_pipe_lods.py) after geometry changes. The latest
[delivery summary](validation/thermal-models/delivery-check.json) records offline
verification; an in-game reload and visual check remain pending.

`build_thermal_models.py` creates bare variants from finished framed mains.
Use `build_base(name)` for a new scene or `rebuild_base(name)` to refresh it.
Export additions with `export_thermal_models.py -- --isolated MODEL`, then use
`tools/prepare_thermal_release.py --additions` to install those exports while
preserving existing block definitions. `assets/audit_pipe_lods.py` checks closed
collars, UV coverage, decreasing distance budgets and unchanged main geometry.

Thermal art delivery, 17 October 2026: all 31 blocks, 24 moving subparts,
93 construction models and 186 LODs are installed locally and packaged in the
unpublished 0.1.0 ZIP. Custom glass uses uniform textures. External pressure pipes have continuous,
reflective glass walls with separate metal rings and end fittings. Internal
reactor plumbing retains its previous materials and geometry. Socket inserts and
seals have separate seats, and pipe ends stop behind them. Icons are refreshed. All 334 native meshes and the installed package pass their
[delivery checks](validation/thermal-models/delivery-check.json); this art pass
still needs an in-game reload and visual check.

The thermal design is the sole playable **Arcane Reactor**, with standalone and
Brayton modes. Standalone accepts Aether only; Brayton needs at least one advanced
controller. The [construction guide](THERMAL-CONSTRUCTION.md) covers mode changes
and controller-loss recovery. Complete circuits are available immediately, without
filling, pressure or circulation gates. Reaction heat and turbine motion follow
electrical load linearly; cooling capacity depends on equipment and environment.
Containment startup and active-cooler cooldown still need auxiliary power. Circuit validity updates as blocks and connections change, even
while the reactor is off; startup uses the current result. [Runtime ownership](THERMAL-RUNTIME.md) describes
server interlocks and retained heat. Its subtype remains
`ArcanePower_Thermal_ReactorHousing`. The original `ArcanePower_ReactorPrototype`
definition is archived in `assets/definitions/`, outside the mod, with its blends
and native validation baselines retained. Grids using that removed prototype
subtype need the current reactor placed in its stead.

Native motion repair, 17 October: thermal moving meshes now use the same native
axes as their identity-oriented dummies and runtime poses. This fixes reversed
manifold travel and connector tails stretching far outside the housing; both train
rotor variants receive the same export correction. The native motion gate applies
compiled runtime matrices to actual MWM vertices and LODs, comparing 1,376 results
against independently sampled authoring motion. All pass within 6 mm of native
vertex packing precision. [Motion evidence](validation/thermal-models/native-motion.json).
Regenerate the source contract with `assets/build_native_motion_contract.py` in
the production Blender scene after intentional rig changes. Native installation
runs `tools/check_native_thermal_motion.py`; delivery verifies its model and pose
fingerprints. The repaired motion still needs an SE world reload and in-game check.

The compressor-to-turbine rotor joint now has 20 mm of engagement across all
four turbine variants, closing the former 200 mm axial gap. The tapered turbine
nose retains the existing drum surfaces, blade seating and separate rotor pivots.
Live Blender checks covered 1.8, 2.4 and 3.0 m views, a cutaway and four relative
rotation poses; the main geometry audit passed for all four variants.
All four are installed as `thermal_f0a29e82270f`, with refreshed weld stages and
LODs. The exported-motion gate passed 1,730 samples across 30 moving parts with
no failures (maximum native vertex-packing error 5.94 mm). After reloading the
existing lab, the repaired joint was also inspected on its mirrored upgraded
turbine. The native checks cover all four variants; the live check sampled one.

## Construction and Energy Core delivery — updated 15 October 2026

All twelve public blocks now have **three native construction stages**, 36 models
for welding/grinding. The existing collisions remain as accepted. Native imports,
stage bounds, construction materials, embedded collisions and reactor model
transitions pass their focused checks.

The latest art refresh adds native SE exterior seams, restrained wear and service
markings to the reactor. Reactor/controller construction stages now use the current
assemblies, including supported cartridge rails. Battery stages already matched
their mains and retain their validated bytes. Fifty distance meshes now follow the
current main models, with immutable native LOD references included in packaging.
The actual Blender UI was reviewed at 1.8, 2.4 and 3.0 m; the finished reactor is
left open. Delivery checks (report pruned) ·
Live UI view.
This art refresh has not been reloaded in-game or published to Workshop.

The controller receiver apertures now clear their inner walls by 10 mm while
retaining supported lips. The turbine compressor-motor terminals sit 12 mm inside
both motor end faces. These clearances remove coincident surfaces on both
controller tiers and all four turbine variants, with matching native LODs and
construction stages. Front, side and chamber-facing Blender views were checked
at 1.8, 2.4 and 3.0 m; accepted collision inputs remain unchanged.

The **3×3×3 Energy Core** uses full-block **1×3×1 upgrade pillars**. All four
upgrade bays accept any capacity, transfer or stabilizer module in either tier.
The strongest stabilizer and transfer tiers apply without stacking. Pillars face the
core and share its Up direction. Existing compact banks retain their geometry and charge. Standard/advanced expansions provide
fixed native storage, 4/40/200 GW bank charging and 10/100/1,000 GW discharge tiers. It includes native
charge modes, emergency reserve controls, charge-dependent glow, slow rotation,
icons and construction models. [Setup, ratings and validation](ENERGY-STORAGE.md)
· Stage sheet.

The isolated survival test verified native output allocation, stabilizer
disconnect/reconnect and copied-charge reset. Updated charge and identity markers
were saved; the 14 October reload confirmed that all three cells retained their charge.
The dedicated launch was blocked by its missing C++ runtime before mod loading.
The compatibility build and focused checks pass. Multiplayer, high-load balance
and the other [release gates](../docs/arcane-power-remaining-work.md) remain open.
An [unpublished alpha package](RELEASE.md) is prepared.

The reactor retains the user's selected **original dark static texture**, without
reactive plasma. Earlier dated notes below describe their respective revisions.

The user approved moving all animation from Animation Engine into the mod and adding normal shutdown. **Direct C# now owns every animated transform and visibility state.** The saved [Blender model](assets/arcane-power-prototype.blend) has **103 subparts**: four rings, four floor leaves, 80 field tiles, one plasma, six blast-shield sleeves, four outer ejection-hatch leaves and four inner ceiling-door leaves.

## Latest Blender fit revision

A width comparison now shows 1.6 m and 2.0 m packs at the same 1.0 m height, with 2.3 m and 3.0 m socket surrounds. The 2.0 m version is a rough, non-exported comparison in `AP pack width comparison (not exported)`; the user selected the **1.6 m pack with its 2.3 m socket surround**. Native upgrade empties were compared before/after and retain their transforms.

The saved reactor scene now includes both controllers at their native adjacent-cell centres, plus a roof duct/outlet stack, in `AP mounted hardware (not exported)`. Controllers are compact piggyback power packs, 1.60 m wide × 1.00 m high around the native 0.68 m socket. Their backs follow the drum with a 12 mm seam and a recessed connector cavity. The packs are 12 cm shallower than the initial cartridge revision, with twin cell covers, retaining clips and one/two fuel status bars. A curved base manifold forms an open socket surround whose lip ends 25 mm behind the pack face. Packs and native ports are raised 17 cm to center on the white panels, with 9 cm above/below each socket surround. Native occupied cells and block anchors are unchanged; only the visual mating skirt enters the unused space beside the curved drum. Vent service details have actual recesses, and the reactor roof backing has clearance behind its liner and panel seats. See [fit_hardware_assembly.py](assets/fit_hardware_assembly.py). **This revision has now been exported to MWM; local deployment is recorded in `local-deployment.json` (report pruned). The recordings below still show the preceding revision.**

## Required reactor vent tube

Install **1–15 Arcane Vent Duct blocks followed by one Arcane Vent Outlet**, centered
above the reactor roof hatch. Each section occupies 3×1×3 large-grid cells; the
first tube's center is two cells (5 m) along reactor Up, and subsequent sections
are one cell (2.5 m) apart. Use the same grid, match each section's Up orientation,
and fully weld every section. The existing native conveyor ports connect through
the stack. Keep the outlet and its ejection path clear.

The server checks the route before fuel, precharge and startup tile work. Missing,
unfinished, nonfunctional, offset or reversed sections block startup and switch
off a running reactor, preserving powered cooldown. Repair the route and restart
manually. **Existing reactors without this stack will switch off after world
connections initialize.** A roof outlet alone no longer satisfies the interlock.
During the existing 120-frame initialization window, route checks update readiness
without disabling the saved reactor; missing routes still block generation.
Older saves with `Profile` migrate to the selected fuel tier and adopt the attached
controllers' ring capacity once their native connections settle. Current saves
retain their explicit ring count and still shut down on a real hardware mismatch.
The unresolved legacy snapshot stays intact until migration completes.
Terminal, toolbar, LCD and tablet readiness use the replicated route state.

Every vent tube and outlet uses a red native fallback, so an orphan conveyor
cannot advertise readiness. Green requires a functional reactor and a complete,
fully built, aligned tube-and-outlet stack; the same route validator serves the
startup interlock and the lamps. Venting/critical alarms pulse red. Local checks
refresh all section lamps, including disconnected pieces, every ten frames.

The outlet's four leaves open with the reactor hatch. Breaking a committed route
before physical payload release pauses its mechanisms; heat and any critical
countdown continue. Rebuild the original stack height to resume. A replacement
outlet at the same position is accepted; shortening an active trajectory is not.
There is no direct-roof release fallback. After payload release, closure can finish
even if the route breaks.

The existing fitted tube/outlet art is finalized in
[prepare_vent_tube.py](assets/prepare_vent_tube.py), with eight baked convex wall
sectors per block. The duct, outlet and shared hatch are exported together.
Model checks (report pruned) cover ports, leaf links, open bores
and platform contacts; `python3 ArcanePower/tools/check_vent_route.py` exercises
the actual route/interlock methods offline. The compatibility build also passed.
Export evidence is in `vent-tube-export.json` (report pruned).
The local mod symlink picks up these files; reload the world to load new models.
No live game or multiplayer validation has run. Moving hatch collision remains
unfinished; transit through the reactor and tube is scripted until outlet release.

## Startup, normal shutdown and vent mechanism

[Reactor.Motion.cs](src/Data/Scripts/ArcanePower/Reactor.Motion.cs) implements `Off → Starting → Running → Cooling → Stopping`. The base startup spans 1,170 authored simulation ticks: annular leaves open around the fixed solid island, rings rise, dispensers assemble twenty four-tile batches, the plasma grows from zero over ticks 1038–1170 (2.2 seconds after the final quartet latches), and rings enter armillary motion. For a hot running reactor, normal shutdown first holds the assembled shell in Cooling, slowing the rings until heat falls to 15% or lower (about 57 seconds from full heat with the 30-second cooling response). It then brakes both ring axes over 90 ticks while the plasma shrinks and fades to nothing over the same 90 ticks, and reverses deployment at its original 1× pace. Passive cooling continues if damage pauses the mechanisms. An interrupted startup reverses from its current age, including its fractional position.

Venting is a committed, finite **core-ejection cycle**, running at 1.5× the original speed: shield closes for about 2.67 seconds, intake/hatch opens for 1, the core and deployed rings eject upward for 1.33, intake closes for 1, and shield retracts for 2.67 (about 8.7 seconds total). Once clear of the outlet, the physical core receives at least 22.5 m/s along the tube axis relative to the ship, or half the scripted exit velocity for a long duct, whichever is greater. Native power is cut only once the shield is fully closed. The cycle ends automatically and leaves the reactor Off; a manual restart builds a fresh containment field. Another toolbar click does not reverse an active ejection.

Healthy heat approaches actual load with the existing heating/cooling response. Tile starvation now cuts output to 10% of the captured operating load while burning fuel at 10× its normal rate and accelerating heat. At 125% heat, an irreversible saved detonation timer starts. Tier I/II/III cores use 5×/20×/100× large-warhead damage with cube-root radius scaling. Ejection transfers that hazard to the physical core; subcritical ejected cores decay. Details, provisional values and limits are in [THERMAL-FAILURE.md](THERMAL-FAILURE.md).

While a core remains contained, heat at or above 125% damages the vessel and attached controllers once per simulation second. With heat expressed as a fraction, damage is `0.135% × (heat − 1)` of vessel integrity and `6% × (heat − 1)` of controller integrity per second: at 125%, 0.03375%/1.5%. With full integrity at supercriticality and the normal heat ramp toward 400%, the current housing crosses its roughly 86% functional cutoff at 45 seconds, leaving about 15 seconds before detonation. Prior damage, repairs and damage modifiers can change this timing; controllers retain their separate damage rate and can fail sooner. Ejection ends this damage and has no separate vent penalty. Vent ejections keep the assembled rings and tiles attached to the plasma ball. Subcritical balls and their shells decay after 20 seconds; critical balls stay protected until detonation. Venting before plasma forms still releases assembled parts as spent debris. If the housing becomes nonfunctional, its core becomes a physical ball inside the vessel without an ejection impulse, retaining its assembled tiles and rings; destroying the vessel can free it. The existing core heat gauge drives contained overheating damage. Moving shutter collision remains unfinished.

Damage at **60% reactor integrity remaining or lower** automatically requests core ejection once a payload is deployed. Working controllers or enough stored containment reserve can initiate ejection. Every vent tube and the outlet must be fully built, functional and aligned; blocked ejection retries when the route is repaired. While the housing remains functional, damage does not disable emergency vent actuation while containment power or reserve remains available, even after both controllers fail. A nonfunctional housing instead releases a trapped physical ball, without requiring controllers or vents. Controller failure does not block ejection while the reserve can pay for actuation. Losing the vent route or exhausting input/reserve before physical release pauses ejection without stopping heat or critical timers. The same reserve-backed eligibility is used by the terminal button, toolbar action and automatic request.

The terminal **Security mode** switch defaults to **On**: losing the vent route while running causes controlled shutdown. **Off** allows an already-running reactor to keep generating with a visible vent-fault warning. Both modes require a complete route for initial startup and shut down an interrupted startup if that route breaks. Automatic damage ejection remains active in both modes. Security mode is saved, synchronized and changed through the existing access-checked server command path.

[VentSession.cs](src/Data/Scripts/ArcanePower/VentSession.cs) provides **Vent reactor** (`ArcanePower_StartVent`) and **Test vent shields** (`ArcanePower_TestVentShields`) in both the control panel and toolbar action list. The shield test is a dry run: lower all six shields fully, then retract them, keeping the hatch closed and retaining the core and tiles. It uses containment power/reserve and requires a functional reactor and working controllers, but no vent route. Real ejection can take over mid-test. Test phase and position survive save/reload and synchronize to clients. Toolbar slots using the former `ArcanePower_ToggleVent` action must be reassigned to **Test vent shields**. Commands use secure messages with server-side ownership/access validation. The server owns motion state, sends snapshots every 30 ticks and persists state in mod storage. These paths are implemented, not yet confirmed in a live multiplayer/save-load session.

## Fuel selection and controllers

[Reactor.cs](src/Data/Scripts/ArcanePower/Reactor.cs) enforces two functional controllers and available ring capacity. [Reactor.Fuel.cs](src/Data/Scripts/ArcanePower/Reactor.Fuel.cs) now selects and consumes actual fuel tiers:

| Fuel | Minimum controller ring capacity | Colour | Rated reactor heat |
| --- | --- | --- | --- |
| Aether | 2 | Cyan | 5 GW |
| Helion | 3 | Amber | 50 GW |
| Empyrean | 4 | Violet | 250 GW |

The highest mode- and controller-compatible fuel present is selected only while Off, vent Idle, output zero and thermally cold, after outstanding heat charges are accounted. Fuel stays locked through operation/shutdown. Standalone selection and automatic conveyor replenishment are limited to Aether; higher-tier canisters may remain stored for later Brayton use. Each filled canister holds 10 fuel units. Aether lasts **2.5 ideal full-load minutes**, or **2/2.25/2.475 minutes** with controller tiers 1/2/3. Helion and Empyrean retain 10 ideal minutes, scaled by their compatible controllers' 90%/99% efficiency. Consumption divides by controller efficiency and falls with demand. Native inventory amounts include the remaining fraction of a canister; telemetry labels stock and burn in canisters. Refineries retain base yields of 0.1%/0.01%/0.001% for Aether/Helion/Empyrean concentrates.

Craft an **Aether Containment Canister (Empty)** in a full assembler, then fill
or upgrade it through the existing fuel chain:

| Recipe | Ingredients | Output | Base time |
| --- | --- | --- | --- |
| Empty canister | 100 iron, 40 cobalt, 10 silver, 5 platinum ingots; 10 superconductors, 4 computers, 4 metal grids | 1 empty canister | 60 s |
| Fill Aether | 1 empty canister + 10 kg Aether concentrate | 1 Aether fuel canister | 100 s |
| Upgrade Helion | 1 Aether canister + 10 kg Helion concentrate | 1 Helion fuel canister | 300 s |
| Upgrade Empyrean | 1 Helion canister + 10 kg Empyrean concentrate | 1 Empyrean fuel canister | 900 s |

These are base costs/times; filling and upgrade recipes ignore assembler
material-efficiency multipliers to consume exactly one whole container and
preserve payload accounting. Production speed multipliers still apply. Empty
canister crafting uses normal assembler efficiency. Upgrades retain the paid
container. Burning fuel does not return empty containers. All canisters occupy
24 L; filled mass includes the shell and cumulative 10 kg concentrate charges.
The empty item's model/icon reuse the Aether shell with a dark unpowered chamber.

Four **Standard Containment Tiles** now cost 20 iron, 8 cobalt, 4 silver and
2 platinum ingots, plus 4 superconductors, 4 computers, 1 detector component and
4 metal grids. Reinforced and Advanced multiply every ingredient, crafting time
and lifetime by 10 and 100 respectively. Normal assembler efficiency applies.
A Standard 80-tile shell costs 40 platinum ingots and 80 superconductors before
assembler efficiency, alongside the other materials. All grades support all fuels.

**Aether Residuum** is recovered directly from paid T1 fuel consumption in either
mode: **10 one-kilogram units per canister**. Fractional recovery survives saves;
full inventories retain pending credit. The reactor exports it to accessible,
connected inventories when conveyors are enabled. It has no assembler recipe.
Upgraded turbines require **20 units** each; upgraded atmospheric coolers,
space radiator bases and extension panels require **10 units** each. This material
is their critical construction component. Empyrean heat requires upgraded turbines;
adding standard turbines cannot bypass that requirement.

Aether burns four times faster at the same heat demand, producing Residuum four
times faster. At 90% controller efficiency, one fully utilized circuit recovers
**66.67 units/hour**: 9 minutes for an upgraded cooler/panel or 18 minutes for a
turbine. Four fully utilized circuits recover **266.67 units/hour**: 27 minutes
for the 120 units needed by four turbines and four coolers. Lower loads take
longer. Canister and concentrate demand also increase fourfold; with doubled
mining yield, the required excavation volume doubles. Power and heat ratings,
crafting recipes, and higher-tier fuel endurance are unchanged.

Atmospheric coolers reject **5 GW per T1 unit** or **50 GW per T2 unit** at full
air density with clear exhausts; vacuum provides no active cooling. Radiator
sections retain **2 GW per T1 panel** or **20 GW per T2 panel**.
Three-panel radiator stacks provide **6 GW / 60 GW** under ideal exposure;
mixed stacks sum each panel's rating. Atmospheric radiator losses scale smoothly
with measured density; blockage and solar exposure also reduce rejection.
Reactor fuel input ratings are **5 / 50 / 250 GW**. Standalone Aether converts
10% into **500 MW** with integrated cooling. Brayton converts a flat **80%**.
T1 turbines export up to **3.5 GW each / 14 GW across four**; T2 turbines export
up to **50 GW each / 200 GW across four** and unlock Empyrean.

| Setup | Electrical output |
| --- | ---: |
| Standalone Aether | 500 MW |
| T1 Brayton Aether | 4 GW |
| T1 Brayton Helion | 14 GW |
| T2 Brayton Helion | 40 GW |
| T2 Brayton Empyrean | 200 GW |

Regular and mirrored turbine limits match.
Each circuit requires **1 GW cooling per GW electricity actually delivered**.
Capacity-limited turbines reduce fuel consumption; unused output potential is not
turned into extra heat. Cooling deficits accumulate a backlog in that circuit,
which still drains after shutdown. Main diagnostics show cooling load, capacity,
weakest-circuit margin and cooldown backlog instead of duplicate heat/output rows.

Native `FuelInfos` is empty because multiple native entries represent concurrent inputs rather than alternative fuels. The mod allows all three fuels in its inventory, maintains native energy capacity for the selected fuel and consumes it explicitly. Conveyor replenishment uses public inventory transfers with conveyor reachability and access checks.

Controllers determine active rings and tile deployment independently of fuel. Only sphere assembly (authored ages 320–1038) accelerates with controller hardware: two rings use 1×, three use 1.5×, four use 2×. Assembly takes 718/479/359 real ticks and complete startup takes 1,170/931/811 ticks respectively (about 19.5/15.52/13.52 seconds at 60 ticks/s). Mechanical deployment and normal shutdown retain their original speed.

| Controller installation | Rings | Tile deployment/maintenance rate | Fuel efficiency | Full-load canisters/min |
| --- | --- | --- | --- | --- |
| Tier 1: two standard | 2 | 1× | 80% | 0.125 |
| Tier 2: standard + advanced | 3 | 1.5× | 90% | 0.11111… |
| Tier 3: two advanced | 4 | 2× | 99% | 0.10101… |

Every supported fuel uses all installed controller rings and the same hardware-dependent tile rate. Aether with two advanced controllers therefore deploys four rings at 2× speed with 99% efficiency. Fuel still determines output, colour, tile wear and containment power demand. Fuel-limited electrical capacity uses the same efficiency as normal and starvation fuel accounting. Deployed ring count is saved/synchronized and held through cooldown, dismantling and ejection; hardware changes require a fresh startup.

Controller count and ring capacity are separate values; one advanced controller cannot satisfy the two-controller interlock. Capacity changes force a shutdown/restart. Tile inventory and startup/containment energy accounting are implemented below. The native reactor remains demand-driven. Available electrical output ramps from zero to the selected rating over 600 ticks after Core reaches Running; the tier MaxOutput rating stays unchanged. Startup itself produces no output.

## Status colours and load-driven motion

Emissives pulse red/black over 120 ticks when construction is incomplete, the block is nonfunctional or fewer than two controllers are attached. A complete reactor is steady red when off, white when out of fuel, and uses its selected fuel colour during healthy operation. Yellow pulses indicate a confirmed 60-second overheating forecast, using four seconds of paid production, current circuit cooling capacity and retained heat. Ordinary risk confirms for two seconds and clears after five safe seconds; failed containment and predicted critical heat warn immediately. The thermal outlook identifies the circuit and estimated time to danger. Stable heat and safe cooldown do not initiate a warning; critical cores and active ejection retain red priority. Idle coolant status and closed reactor valves use cyan. Fuel-starvation status remains visible through automatic shutdown without a yellow alarm. Parent emissives can update before Ring1 renders. Emissives now use twelve-times intensity (up from four), and an active vent pulses bright red. The reactor and terminal vent outlet share that intensity. One client-only, shadowless light with a 4.5 m range follows the visible plasma to illuminate nearby chamber surfaces in the current fuel/alarm colour. Its strength follows the core emission and growth/shrink envelope; it turns off with the hidden core and is released when the reactor closes. Surface bloom depends on the player's graphics settings; the mod does not alter them.

The server derives load from native `CurrentOutput / MaxOutput`, smoothed with a 60-tick response. Running ring speed ranges from three times the original speed at zero load to nine times at full load. Both primary and secondary phase/rate are saved and synchronized. Each ring has a perpendicular second rotation axis with distinct alternating signed rates (magnitudes 0.07/0.09/0.11/0.13), driven by smooth phase modulation; shutdown brakes both axes from their captured speeds. Tiles and plasma share a smooth irregular drift and gentle vertical bob that grows with load, stays below 6 cm, starts near the end of startup and settles during shutdown. The plasma keeps its rest orientation relative to the reactor while sharing the field's drift/bob and ejection translation. The containment shell tumbles around multiple axes: slow continuous yaw/roll spin is combined with unequal broad sweeps that reverse direction and carry the shell through half-turns, plus the smaller 6°–9.25° irregular tilt. The saved load-driven spin phase drives this motion without per-frame randomness or jumps at phase wrapping. Shutdown brakes the tumbling, then aligns the intact shell before reverse assembly releases its first quartet. Translational wiggle/bob and ring movement are unchanged. This motion is presentation; the separate normalized heat state drives vent purging/damage.

## Geometry and authoring

[build_deployable_chamber.py](assets/build_deployable_chamber.py) authors the original 89 startup parts and [deployment.json](assets/deployment.json). The field has nominal radius 0.88 m with 0.045 m tile thickness; four ring radii are 1.09/1.29/1.49/1.69 m. Two tile shapes are reused by 60 and 20 congruent instances. The solid central island stays fixed while four surrounding leaves retract.

[build_vent_bell.py](assets/build_vent_bell.py) and [vent.json](assets/vent.json) describe the recessed upper bell, ceiling pocket and six sleeves. Their smallest inner radius is 1.924 m, sitting 4 mm outside the floor fuel trace. The earlier 32 intake vanes were removed because they conflicted with the lined passage; the Intake state now times the doors without a vane loop. Native emissive strips on the bell, shield and doors follow the selected fuel.

[build_ejection_hatch.py](assets/build_ejection_hatch.py) removes the visible top conveyor skin while retaining its centered conveyor dummy. Four leaves sharing one MWM open a 3.72 m visual bore by dropping 0.3 m and sliding 1.95 m diagonally; the later passage revision removes the former intake vanes. The hatch is render-only and static roof collision is unchanged.

[build_ceiling_hatch.py](assets/build_ceiling_hatch.py) adds four inner doors sharing the VentHatch mesh and its underside trims/emissives. From Z=2.365 m they lift 0.32 m, then slide 1.98 m between the dispensers, rotated 45 degrees relative to the outer doors. A radius-1.86 m lined bore and retraction pockets connect the inner and outer openings; overlapping central tube geometry was removed.

[highlight_inventory_hatches.py](assets/highlight_inventory_hatches.py) assigns each conveyor detector to its access-hatch mesh, with the intended frame left unselected. The reported failure was traced to zero mesh sections in the compiled MWM despite correct detector targets. The helper now gives all four hatch meshes the `_section` suffix required by MwmBuilder and updates their detector links. At the earlier four-hatch stage, the compiled MWM contained four matching sections, each with 1,146 indices; revision `lab_3ed994c27b1f` was deployed. That evidence predates replacement of the top hatch. In-game highlighting remains unverified. The current custom glass uses uniform CA/NG textures with native reflections; the earlier dirt-based tuning and first-load emissive retry are recorded in [LEARNINGS.md](LEARNINGS.md).

Iterate geometry in Blender using Blender MCP and SEUT. **Do not run regression suites unless the user asks.** Review static poses in Blender; do not create a substitute timeline animation. Continue from the maintained blends and authoring scripts; the original mockups and superseded bootstrap/migration scripts have been retired.

### Reactor sound and feedback

The original procedural sound bank uses resonant tones, beating harmonics and
distortion, with upper harmonics adding definition to the deep field tones.
Listen to the palette: assembly
at 0s, ignition/running at 8s, increasing load from 13s, instability from 23s,
vent at 30s, explosion at 34s and shutdown at 40s. This is an abbreviated listening
demo, not an in-game recording or the actual startup timing.

[Reactor.Sound.cs](src/Data/Scripts/ArcanePower/Reactor.Sound.cs) mixes field and actuator
3D loops from the replicated motion, load and heat. Assembly follows progress and
actuator pauses. Assembly, resonance, load and instability beds use low tones and
rumble with the sustained upper harmonics and hiss removed. Assembly stays at
0.65× pitch. Resonance and load hum blend five native pitch levels from 0.65× at
idle to 0.68× at full utilization: a 4.6% rise, less than one semitone, following
the saved/synchronized one-second load response. Pitch falls as demand falls;
reaction loops fade with residual heat during cooldown and reach silence at the
15% dismantling threshold, even if maintenance or actuator power delays teardown.
Ignition fires
when plasma appears, while shutdown and payload ejection have separate cues.
First snapshots/reloads restore loops without replaying historical one-shots.
Emitters stop on removal and outside 160m; dedicated servers do not create them.
Ejected cores retain a fading resonance or critical distortion at their physical
carrier. Native realistic-sound hearing rules still apply.

The core uses the original dark, static filament material, selected again after
reviewing the reactive and sunspot variants. Its surface does not change brightness
with load or heat and has no animated texture swaps. Steady fuel-coloured chamber
lighting follows only core growth/shrink; ejected-core lighting fades on decay.
Startup growth, shutdown shrink, bobbing, sounds and reactor behavior remain.

The core retains its own orientation while sharing the field bob. Critical detonation uses the custom energy-fracture sound with the native
large-warhead particles scaled by the same cube-root tier factor as the blast
radius. Native explosion replication carries both sound and effect, including
detonations after carrier removal. Damage, fuse and safety checks are unchanged.
Ordinary block damage/destruction retains its native sounds/effects.

Tile placement uses the approved low magnetic pull and damped housing lock,
once per simultaneous quartet. The 0.48 s travel and 0.26 s contact cues share
one gain balance, with softened attacks and an upper-frequency rolloff that
removes the old bright clicks and pitch sweeps. Initial assembly follows the authored release/contact
points at 320 + 36×batch and 34 ticks later. Replacement releases at maintenance
tick 24 and latches at completion (90); both follow the controller installation’s tile deployment rate.
The local observer suppresses replay after first snapshots, approaching from
outside earshot and prediction corrections. Separate emitters let release and
latch tails overlap without interrupting ignition/ejection sounds.
Normal disassembly has a rounded magnetic release/pull as each quartet leaves
the field and a separate, deeper `TileStore` catch at its dispenser. These follow the reverse tile timeline,
including interrupted startup, with silent reload/approach baselines and no replay
after prediction corrections. Ejected tiles do not play retraction cues.

Deck and vent-hatch motor loops combine low motor body with brighter gear harmonics
and dry tooth chatter. They follow opening/closing, including reverse deck
motion during teardown. They stop on actuator pauses; the roof hatch and terminal
outlet have separate spatial emitters. Interior field/ignition/shutdown sounds reach
24 m and tile/deck/hatch sounds reach 18 m. Native `Poly2` attenuation gives
25% gain at half range, 6.25% at three-quarter range, and silence at the boundary.
The external vent discharge reaches 60 m; the explosion reaches 1500 m.
Listen to the mechanism palette: deck
at 0–2 s, three tile releases/latches at 3–5 s, hatch motion at 6–7.5 and
9–10.5 s, and retraction/catches at 12–14.2 s. This is a palette preview, not a game recording. Focused acceptance
checks in `tools/check_mechanism_feedback.py` and the mod compatibility build
passed; in-game levels, realistic-sound hearing and multiplayer audition remain
unverified.

Regenerate the fourteen mono 44.1kHz/16-bit PCM assets and twenty-two SBC cue
definitions (pitch variants reuse their source WAVs) with
`python3 ArcanePower/assets/build_audio.py` (NumPy required). No third-party sound
recordings are used. `python3 ArcanePower/tools/check_audio.py` checks asset paths,
format, headroom, DC offset, loop seams and low-frequency content. Temporary
listening previews go in `.cache/audio/` and are removed after the pass. Audio,
pitch-mixing, cooldown and package checks passed for the low-hum update; the local
mod and release ZIP include it. In-game audition remains pending.
Spatial falloff, realistic mode, overlapping reactors, multiplayer
transitions and blast size still need in-game review.

`python3 ArcanePower/tools/check_reload_retraction.py` exercises the actual changed
C# methods for legacy/current save restoration, initialization interlocks, and
reverse tile cue timing using engine doubles. It does not reload a game world.
`python3 ArcanePower/tools/check_core_feedback.py` checks the actual core emission,
growth/shrink and pose methods, plus the delivered sound ranges and falloff.
`python3 ArcanePower/tools/check_hum_pitch.py` checks adjacent pitch blends,
voice fade behavior and native semitone definitions.
Build and focused checks passed; in-game visual/audio review remains pending.

[build_animation_geometry.py](tools/build_animation_geometry.py) generates [AnimationGeometry.cs](src/Data/Scripts/ArcanePower/AnimationGeometry.cs) from the geometry manifests. `tools/build_animation.py` remains a compatibility entry point for that generator; it no longer produces BSL. Build the solution with `dotnet build arcane-systems.sln` when compilation is needed, respecting the separate restriction on regression suites.

## Lab deployment and current evidence

[prepare_lab.py](tools/prepare_lab.py) deploys to `~/.config/SpaceEngineers/Mods/ArcanePower-Prototype` and creates **Arcane Power - Prototype Lab** only if absent. Existing worlds are preserved. Model families are deployed together under a content-versioned directory so relative subpart references resolve. Deployment removes the old `Data/Animation/main.bsl`; newly created worlds omit the Animation Engine dependency. The current running world's mod list is unchanged.

Two spectator recordings (report pruned) capture the preceding reactor revision `lab_c05a1c7be62e`: startup and shutdown, and vent ejection. GPU Screen Recorder captured the primary DP-4 monitor at 3440×1440/60 fps. These show low-load visual operation, not rated electrical output or hot cooldown. Existing ceiling blocks obscure the roof hatch. Repair evidence (report pruned) confirms the reactor and both controllers returned to full integrity/build after reload and resave.

The earlier hardware/tile pass compiled with zero warnings/errors. On 15 September the selected pack/socket and vent refinements were exported and five icons refreshed. That asset pass deployed 45 files under `lab_06d121e6bcac`; the subsequent power/inventory/maintenance script pass adds three files. Neither new pass has been loaded in-game. No regression suites or new C# build were run during the asset export. `local-deployment.json` (report pruned) distinguishes deployment from live evidence. New hardware, inventory behavior and synchronization still need in-game review.

## External hardware and consumable tiles

[build_external_hardware.py](assets/build_external_hardware.py) and [external-hardware.json](assets/external-hardware.json) define the new parts. The saved Blender file includes a static **Arcane Power external hardware review** lineup.

- Vent duct and outlet each occupy **3×1×3 SE cells**: a 3×3 cross-section, one cell deep for stacking. Their lined 3.72 m bore matches the reactor passage. Eight convex collision wedges leave the duct aperture open. The outlet has four shared hatch subparts, recessed pockets and emissive trim; its leaves drop 0.30 m and slide 1.40 m per axis inside the housing.
- Standard and advanced controllers each occupy one grid cell. Their selected 1.6 m × 1.0 m piggyback packs follow the reactor base, with a recessed native connector, twin cell covers and one/two status bars. The curved visual mating skirt extends into the unused space beside the reactor drum; occupied cells and native upgrade empty transforms are unchanged by the width revision.
- The containment component uses an actual thick, framed triangle from the shell, approximately 0.535×0.390×0.045 m. [render_hardware_icons.py](assets/render_hardware_icons.py) produces the five new icons from the models.

[Reactor.VentRoute.cs](src/Data/Scripts/ArcanePower/Reactor.VentRoute.cs) follows up to 16 contiguous, functional, aligned duct/outlet sections on the same grid. The terminal outlet shares the reactor Intake clock; all route lamps show connection readiness and vent alarms; ejection travel grows with route length. The required installation is 1–15 fully built tubes plus an outlet. Missing or broken routes block startup, shut down generation and pause a committed launch until repaired; direct roof ejection is removed. Elbows, arbitrary obstacle checks beyond the outlet and moving shutter collision remain unfinished. Physical discharge now begins beyond the outlet plane.

[Reactor.Tiles.cs](src/Data/Scripts/ArcanePower/Reactor.Tiles.cs) reserves **80 tiles before initial startup** in survival. Assembly still animates twenty quartets; inventory is reserved upfront, not during each flight. Normal shutdown retains installed stock and wear. Running maintenance consumes four tiles per batch, initially 1/2/4 batches per minute at full tier load before heat adjustment; idle wear is 20%, and the quadratic heat factor reaches 4× at 100% heat. An unreplaceable worn quartet now causes 10% output, 10× fuel burn and runaway heating, with an incomplete alarm. Resupplying four tiles can arrest the runaway before supercriticality. Conveyor replenishment targets 80 loose tiles of each supplied grade (480 L total) within the 2,000 L reactor inventory. Venting discards installed tiles; a subsequent manual restart needs another shell. Creative mode supplies tiles without consumption.

All three tile grades work with Aether, Helion and Empyrean. New installation and maintenance choose the highest available grade in same-grade quartets; a shell can contain quartets of different grades. Installed grades and wear survive shutdown and save/reload; loading better stock does not upgrade installed tiles without paid replacement; venting or detonation discards all grades.

| Tile grade | Lifetime | Ingredients per four tiles | Base crafting time |
| --- | --- | --- | --- |
| Standard | 1× | 20 iron, 8 cobalt, 4 silver, 2 platinum; 4 superconductors, 4 computers, 1 detector, 4 metal grids | 10 s |
| Reinforced | 10× | 10× every Standard ingredient | 100 s |
| Advanced | 100× | 100× every Standard ingredient | 1,000 s |

Recipes mix ingots with self-control components. Higher grades reduce delivery and replacement frequency while maintaining the same material cost per wear budget. Wear remains dependent on fuel, load and heat; it pauses during quartet replacement. Telemetry shows available complete quartets by grade and forecasts reserve endurance across the installed grades. Component geometry and icons are shared. Regenerate these definitions with `prepare_lab.containment_tiles()`, without running the full lab generator. Installed quantity, wear and starvation are persisted/synchronized; copied entity IDs cannot inherit another reactor's installed reserve. Maintenance replacement now cycles through the twenty quartets, retiring each worn group and launching four replacements from fixed pillar dispensers into the moving shell. The 90-tick sequence follows the controller installation’s 1×/1.5×/2× rates, is saved/synchronized, and completes before normal dismantling. Terminal information includes loose stock, restart shortages and maintenance endurance at current load/heat. Balance, flight clearance and lifecycle validation remain outstanding.

See the [remaining-work overview](../docs/arcane-power-remaining-work.md) for the implementation sequence and evidence gaps.

## Grid power and inventory UI — 15 September 2026

[ContainmentController.cs](src/Data/Scripts/ArcanePower/ContainmentController.cs) places native electrical sinks on the two external controllers. SE pairs a generator and electrical sink in the same component container as storage, so the reactor remains a normal source while controllers draw the operating energy. The new `ArcaneContainment` sink group has priority 2 (after vanilla safe zones, before defense) and accepts partial supply. Native grid behavior and split/merge handling still require game review.

[Reactor.Power.cs](src/Data/Scripts/ArcanePower/Reactor.Power.cs) uses provisional containment demand **0.1/1/10 MW**, a **90-second** internal shutdown reserve (**2.5/25/250 kWh**), and up to three times operating demand for charging. Full precharge therefore requests **0.4/4/40 MW** and takes approximately **30 seconds** with sufficient grid supply, before the existing assembly and output ramp. Startup requires grid input and a full reserve; the reserve cannot start the reactor or export electricity. Creative also requires electrical supply. Reserve charging uses actual distributed input, and persisted energy remains tied to the original entity ID.

Before assembly, the housing and subpart emissives **blink white once per second** while delivered surplus power charges the reserve. Waiting for power uses a **slow, two-second white fade**. These signals are distinct from the running fuel colours; critical and vent alarms keep priority. Terminal information and the LCD/tablet Overview and Power pages show startup charge percentage, stored energy, delivered/requested input, net charging power and a remaining-time estimate. LCD and tablet progress bars follow the replicated reserve. No surplus means an explicit waiting state without a countdown; a full reserve still requires containment input before startup. `tools/check_appearance.py` exercises actual power, status and emissive methods, and `tools/check_tablet_screen.py` checks the display layouts. In-game appearance and multiplayer review remain pending.

A containment-input shortfall triggers controlled shutdown and manual restart lockout. Grid input or the reserve powers cooldown, dismantling and vent actuation even after the reactor is disabled. An exhausted reserve pauses mechanisms until input returns; passive cooling continues. A destructive breach is not implemented. Older saved prototypes start with no reserve unless they have saved this version's charged state. Terminal information shows input/request, gross generation and net contribution after containment/charging, reserve seconds, and supply/shutdown reasons.

The reactor inventory now receives an explicit six-item whitelist and matching empty-slot tooltip on server and clients: Aether, Helion, Empyrean and Standard/Reinforced/Advanced Containment Tiles. The reactor-specific definition uses the same filter for native conveyor pull information. This replaces the stale generic tooltip derived from empty native `FuelInfos`; alternative-fuel consumption remains scripted to avoid native simultaneous-fuel requirements.

This script pass is compiled and locally deployed; the model revision remains `lab_06d121e6bcac`. No regression suites or game reload were performed. Supply accounting, UI appearance, late joins and maintenance flight clearance are implemented but not yet game-validated. See build log.

## Knowledge graph

The scoped JSON graph, interactive view and audit report index these documents and selected small runtime/authoring tools. Heavy binary assets and generated per-part coordinate arrays are excluded. The repository-wide graph is separate.

## Thermal failure and plasma delivery — 16 September 2026

The local mod now contains `lab_64ff9a73f168`: updated smooth plasma, open thick containment frames, seven embedded collision models, generated CM/NG/ADD textures, spent-part definitions and direct-script thermal/physical ejection. The native upgrade empties and housing retain the selected fit. The final script build passed with zero warnings/errors; 54 delivery files were copied. Static fuel-colour preview, [behavior and remaining limits](THERMAL-FAILURE.md), deployment record (report pruned). No game reload, destructive test or regression suite was run.

## Reactor platform collision repair — 27 October 2026

The added pillar collision used one list containing fourteen convex hulls. SE's
collector expanded those hulls but recorded only one shape for the grid, dropping
the platform and most of the housing collision. The repair uses ten flat hulls:
unchanged deck/roof and four pillars, plus four merged glass quadrants. Native
checks now cover grid shape counts, 1,664 platform/roof contacts, 128 glass
contacts, 64 pillar contacts, eight blocked character sweeps and four clear
walkway sweeps. All three construction stages embed the same repaired collision.

The native collision tags were replaced without changing render geometry,
materials, sockets, subpart poses or animation. The new content-hashed model path
requires a world reload to replace the cached broken collision. An in-game
walk/landing check is still pending.

## Reactor housing collision repair — 9 October 2026

[build_reactor_collision.py](assets/build_reactor_collision.py) replaces the old
thin bottom plate, four rectangular base blocks and quarter-pane hulls with a
full round base/platform, a roof platform and eight narrower glass hulls. All ten
convex bodies have their placement baked into mesh vertices. The old exported
base/roof shapes were centred at the origin and relied on separate rigid-body
transforms; the new Havok shapes directly occupy the intended model coordinates.
The base supports the deck at Z=-1.26m, the roof supports Z=3.75m, and glass follows
the visible 4.944m radius without blocking the outer ledge.

[Focused geometry probes](assets/check_reactor_collision.py) passed 768 base,
768 roof and 128 glass contacts plus 384 clear-ledge probes. Native exported
shape bounds match within 5mm, and the game model importer verified all 110
dummies and the visible bounds are unchanged, with the new HKT embedded exactly
in the MWM. Source evidence (report pruned),
compiled evidence (report pruned).

The native Havok world additionally passed **1,664** base-side, deck and roof
ray contacts using the installed game's physics library
([repeatable check](tools/check_reactor_havok.py)). The running game had loaded
the previous model before this corrected export; ordinary world reloads can
retain that model in SE's cache. That delivery used a content-hashed copy to
give the corrected model a fresh cache key.
This supersedes the main reactor collision in the earlier delivery above. The
local mod is a symlink to `src`; reload the world to load the new definition.
No in-game walk/jetpack check or regression suite was run. Moving hatch
collision remains unimplemented: the base/roof platforms are static, including
across the visual hatch openings. MwmBuilder still reports degenerate triangles
in the visual mesh; export succeeded after bypassing a Wine/.NET trace-listener
failure in a temporary copy of the compiler.

## Reactor exterior review — 15 October 2026

The saved [prototype](assets/arcane-power-prototype.blend) now has varied lower
service bays, a continuous upper cooling belt and detailed chamfered pillars.
Accepted pillar proportions and roof seats are retained. Lower feet use stepped
shoes inset within the perimeter collar. Status emitters sit in real recesses,
with separate backing and lamp depths. Fixed dispensers have pitched cheeks and
curved retainers joining them to the ceiling and glass surround.

[Live review](assets/review_reactor_exterior.py) records 1.8, 2.4 and 3.0 m views
at a fixed focal length and lighting. Feet,
status lamps,
upper band/seats and
chamber/dispenser mounts
were inspected. The geometry audit (report pruned)
checks solid winding, native materials/UVs, lamp separation, supported screws,
feet and mounts, and clear dispensing paths. Original dispensers, native
interfaces, chamber, moving parts, collision and derived art remain unchanged.
This exterior art is saved in Blender and exported into the local mod family
`reactor_787f4951767a`. Native export proof (report pruned)
covers the reactor, both controllers, vents, moving subparts, containment tile
and tablet: 23 models, evaluated triangle counts, texture dependencies, exact
accepted collision and unchanged native detector/subpart poses. In-game review
is pending. LOD and reactor/controller construction redesign remain deferred.

## Controller detail review — 15 October 2026

The shared [native texture pass](assets/detail_native_textures.py) now covers
reactor, controllers, battery and all six battery modules. It uses metric UVs,
different texture origins per panel, restrained wear on narrow edges, native
weld/pressed seams and supported isolation/lift markings. Standard module
warnings use yellow; advanced module warnings use white. Broad panels stay clean.
The existing game materials provide paint masks, normal/gloss maps and decals;
no custom replacement game textures are needed. Battery construction copies
inherit the finished surfaces when their backing is installed.
Texture audit (report pruned) preserves
geometry, dummies, collision, LODs and powered materials while checking decal
backing and visibility. Close view.

The standard controller now has a broad removable service cassette, release
handle, side latches and passive cooling bank. The advanced version has paired
power cartridges, seated heat spreaders, connected bus hardware and extra side
cooling. Both use native SEUT materials and atlas fasteners, chamfered receivers,
recessed tier lamps and detailed top/side surfaces. Their curved backs, native
mating anchors, collision and construction stages are preserved.
Receiver lips now stand 6 mm clear of casing faces, with at least 4.5 mm cover
clearance. Narrower status carriers avoid their receiver shoulders. All 14 rims
have solid backing; fan/vent supports and native anchors are unchanged.

Front comparison and
installed review
cover 1.8, 2.4 and 3.0 m. The [focused audit](assets/audit_controller_details.py)
checks solids, UVs, bounds, visible/seated fasteners, cooling and bus support,
and protected geometry. [Refinement source](assets/refine_controller_details.py)
is called by the hardware generator. Both repaired controllers are exported and
connected through fresh model paths in the local mod. In-game inspection and
derived-model redesign remain deferred.

## Construction stages — 9 October 2026

**Battery update, 15 October:** all 21 storage stages now follow the current main
models, with three mating stations, current equipment and static fan blades.
Partial armor installs whole sides/decks and their fittings. Glazing and powered
visuals wait until completion. Native import, bounds, materials, texture paths,
exact collision and definition checks pass. The active family is
`energy_87c3644f9849`. Export proof (report pruned).
Further LOD work and reactor/controller construction redesign remain deferred.

**Art revision, 12 October:** all 36 stages now follow the vanilla large battery's
construction language: broad open channel steel, diagonal webs and corner knees,
exposed mounted components, then grouped armor sheets with open service bays.
Capacity cells, transfer transformers and stabilizer coils are visible before
completion. The Energy Core's last stage includes its unpowered central assembly.
The reactor and vent frames retain their round chamber/exhaust openings. Finished
models, accepted collisions and build thresholds are unchanged.
Reactor/hardware sheet ·
Energy Core family sheet.

The reactor, standard/advanced controllers, vent tube and vent outlet now each
have three native build-progress models: exposed construction-steel framework,
installed internals, then partial housing. Glazing, powered trim and animated
subparts appear with the completed model. Preview.
The vent stages retain an open central bore. Each stage embeds its finished
block's static collision, matching SEUT's normal fallback behavior.

`BuildProgressModels` uses bounds `0.33`, `0.67`, `1.00`. SE scales these against
the block's critical (functional) integrity threshold, as with vanilla blocks;
the final model appears at that threshold. Grinding reverses the same stages.
Reactor motion now refreshes dummy rest poses when the native model changes,
without resetting saved motion, fuel or installed tiles.

To regenerate, run [build_construction_stages.py](assets/build_construction_stages.py)
and [export_construction_stages.py](assets/export_construction_stages.py) in the
prototype Blender project, then `python ArcanePower/tools/compile_construction_stages.py`.
Compilation uses the installed SEUT toolchain and updates the five definitions
with content-hashed stage references. Definition generation and local deployment
also preserve this hookup. [render_construction_stages.py](assets/render_construction_stages.py)
renders matched stage views for inspection.

The same stage author/export scripts also run in `assets/arcane-energy-core.blend`;
compile that family with `python3 ArcanePower/tools/compile_construction_stages.py --energy`.
`build_energy_core.py` reuses the shared stage author when regenerating its whole
family. After rendering both files, `tools/construction_contact_sheets.py` updates
the review sheets. Stage changes receive fresh native model paths automatically.

The [focused acceptance check](tools/check_construction_stages.py) passed all 15
delivered models through the native importer: nonempty geometry, construction
material, bounds inside the finished envelope and exact embedded HKT. It also
checked animation-cache transitions through completion, grinding and repair.
`dotnet build arcane-systems.sln` passed with zero warnings/errors.
[Evidence](validation/construction-stages.json). Live welding/grinding and
character collision still need in-game verification; no regression suite ran.

## Reactor LCD and handheld tablet

Select the **Arcane Reactor** LCD script, or craft/equip **Arcane Reactor Tablet**.
The tablet's left click selects a reachable reactor; right click changes pages.
It requires an enabled suit antenna and an accessible bidirectional grid antenna
link, and is read-only. Text HUD API enables the full SCF-style card dashboard;
without it the held tool provides a live native text readout. Setup, asset sources
and validation limits: [STATUS-DISPLAYS.md](STATUS-DISPLAYS.md).

World saves/save-and-exit now snapshot current reactor state before grid
serialization and restore it after native module reconnection. Running reactors
resume; manual and completed-vent shutdowns remain off. See
[restart persistence](REACTOR-PERSISTENCE.md) for behavior and validation limits.

## Compiling scripts before deployment

Run `python ArcanePower/tools/compile_mod.py` from the repository root. It applies
SE's compatibility imports before compiling with the existing MDK analyzers, so
namespace collisions introduced by the game are caught. A plain SDK build misses
that import step. [Compiler setup and evidence](COMPILATION.md).

## Live local mod directory

`~/.config/SpaceEngineers/Mods/ArcanePower-Prototype` is now a symlink to this
repository's `ArcanePower/src`. Edit/export into `src`; no copy/deploy step is
needed. The prior copied deployment is preserved under SpaceEngineers/ModBackups.
`prepare_lab.deploy()` recognizes the link and does not rewrite source definitions
with deployment-only model paths. File edits still need the relevant game reload;
a filesystem link does not hot-reload definitions already held in memory.


## Containment tile grades and inventory — 9 October 2026

Standard/Reinforced/Advanced tile lifetimes and crafting costs are 1×/10×/100×;
all grades support all fuels. Grade state is initialized explicitly for every quartet.
The reactor inventory is now 2,000 L at the normal inventory multiplier.
`python3 ArcanePower/tools/check_tile_tiers.py` checks actual tile accounting
with recording stand-ins, explicit grade state, mixed grades, starvation recovery, forecasts,
XML and protobuf roundtrips, conveyor selection, recipes and inventory size.
The focused check and SE compatibility build passed. No game reload or existing
regression suite was run; crafting, native inventory behavior and multiplayer
operation still need game review.


## Asteroid ore and dense fuel progression — 9 October 2026

| Ore | Deposit weight | Mined-ore ratio | Base refining yield | Concentrate/fuel volume |
| --- | --- | --- | --- | --- |
| Aetherite | 20 | 0.2 | 0.1% | 0.01 L/kg |
| Helionite | 2 | 0.03 | 0.01% | 0.005 L/kg |
| Empyrite | 1 | 0.01 | 0.001% | 0.001 L/kg |

All three are rare, detector-visible asteroid materials, with successively lower
mining and refining yields. Vanilla asteroid deposit weights are scaled uniformly
by 100, retaining their relative weights, mining yields, textures and other
properties; each vanilla deposit has weight at least 100. These are relative
selection weights, not percentages or guaranteed counts per asteroid. Native
selection/removal of materials still controls each procedural deposit. This uses
native definitions for generator versions 3 and later; no voxel-scanning script
runs, and planetary ore maps and meteorites do not supply these materials.
Other mods overriding the same vanilla materials can change the final weights.
Aether's weight is four times its original value and its mining yield is doubled.
The weight change affects newly generated deposits; existing ore layouts remain
in place. The mining-yield change applies when mining existing deposits too.

Raw ore occupies 0.37 L/kg. Refining removes its bulk matrix and concentrates the
active material: densities are 100/200/1,000 kg/L. Volumes are at least the native
inventory quantum per kg. Batches of 100 kg produce 0.1/0.01/0.001 kg of concentrate
in 10/20/40 base seconds. Standard refinery effectiveness and speed upgrades still
apply. Assemblers use 1 kg concentrate per 1 kg fuel, adding 1 kg of the preceding
fuel for Helion and Empyrean, at 10/30/90 base seconds; native assembler/world
multipliers apply. Higher fuels therefore require mining their own rare ores.

The mod is in alpha; definition and state changes do not include migration support
for older test saves. Refining and preparation recipes have explicit names/IDs.
The native asteroid provider rebuilds from its stored seeds and current material
definitions, so regenerated procedural asteroids can change deposits. No world
was loaded, terrain edited or save rewritten in this pass.

Regenerate only these assets with `prepare_lab.fuel_definitions()`.
`python3 ArcanePower/tools/check_fuel_progression.py` passed: definitions/references,
rarity ordering and unchanged vanilla properties, yields below platinum/uranium,
finite dense volumes and cumulative recipe ingredients.
Actual discovery frequency, drilling, refinery throughput and fuel preparation
still need in-game balance review.

### Fuel artwork

All nine ore/concentrate/fuel items and the empty containment canister have original models and rendered inventory
icons, with matching recipe icons. Aether uses cyan, Helion amber and Empyrean
violet. Fractured mineral rocks, hexagonal concentrate slugs and armored fuel
cartridges distinguish processing stages; one/two/three assay marks and cartridge
bands also identify tiers. The three deposits have original seamless near/far
colour-metal, normal-gloss and AO/emission textures. Vanilla ore materials and
all production/balance values are unchanged.

Fuel cartridges are now 1.5× their original model size (0.261 × 0.438 × 0.261 m
in SE axes), with correspondingly larger native item collision. Their emission
mask is reduced from 0.85 to 0.25 to retain the tier hues under bloom.
Packed material textures convert through PNG: the installed converter treats
entirely zero legacy TGA alpha as opaque. That previously made the fuel surfaces
paintable and the plasma fully metallic, suppressing its diffuse-based emission.
The plasma material experiments were subsequently reverted at the user's request:
the delivered CM/NG/ADD DDS files are restored byte-for-byte to the original dark
version. Corrected PNG sources remain as authoring references; they are not
reconverted during cache refresh. `python3 ArcanePower/tools/compile_plasma_material.py`
versions the existing DDS maps, recompiles their material bindings and refreshes
reactor/ejected-core models. Add `--refresh-cache` for fresh texture paths even
when the DDS maps are unchanged. Restart the game to review the rebuilt model.

Visual sheet · [Blender source](assets/arcane-power-fuels.blend)

Rebuild with `blender -b --factory-startup --python assets/build_fuel_assets.py`
from this directory, then `python3 tools/compile_fuel_assets.py`. The compiler
uses the installed Wine/MwmBuilder/texconv setup and refreshes only fuel
definitions through `prepare_lab.fuel_definitions()`. The separate fuel blend
does not modify the reactor's authoring file.

Ore items explicitly use a one-entry `Models` list: the native floating-object
code otherwise replaces `Model` with vanilla amount-based debris. Dropped ore
uses its deposit's voxel shader, while concentrates and cartridges use their
own packed model materials. Native floating-object sphere/box collision is
derived from model bounds; these items do not need block-style Havok exports.

`python3 tools/check_fuel_assets.py` checks compiled MWM bounds/material paths,
all definition links and BC7 formats/full mip chains. Export evidence is in
`fuel-assets.json` (report pruned). The local mod symlink exposes
the assets on the next world load. Inventory, dropped objects and voxel
near/far appearance still need in-game review; no live game or regression suite
was run for this art pass.
