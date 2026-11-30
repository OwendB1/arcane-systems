# Building and verifying a Brayton plant

The construction guide, 47 public thermal blocks and 28 hidden pipe compatibility definitions and native models are
included in the local alpha package. Live SE validation of these instructions
remains pending. Construction verification is separate from server permission
to start the reactor.

## Use the guide

Select a thermal block in build mode to see its connection instructions and
placement arrows. Aim at an existing thermal block within 20 m to inspect its
connected assembly while welding or checking a finished build. Use the full HUD
for instructions and arrows. Minimal HUD retains socket markers; HUD off, chat
and menus hide the guide.
The guide also covers the Arcane Thrusters recovery charger. It resolves the
charger's duplex socket from the same propulsion bridge the circuit uses, so the
charger gets placement arrows and pipes ending at its flange read as connected.
Type **`/ap guide`** in chat to toggle all construction instructions and placement
highlights. This preference is saved locally between sessions and affects only
your client. Use the same command to restore the guide. The command is also
shown in the full instructions and the native fallback notification.
`tools/check_guide_preference.py` verifies saved on/off states, command matching,
ordinary-chat passthrough and storage failure handling. A live review on
2026-10-27 verified hiding, persistence after world reload, and restoration with
the same command in the separate HUD review world.
The full text panel uses Text HUD API; without it, the native notification shows
the current next step while placement rings remain available.
The vessel now shows a **reactor assembly guide in standalone and Brayton modes**.
It also stays available when aiming at its attached controllers or roof vent stack,
including while placing those hardware blocks. The panel leads with the current
operating warning, then shows controller, vent, tile, fuel and startup-power steps.
It lists the **5 / 50 / 250 GW fuel input** fuel ratings and the controller/mode
requirements; heat ratings are separate from electrical output.

Amber rings mark the two native lower controller sockets and the next roof vent
connection. Green means that controller is fully built and functional, or the
complete vent route is ready. Cyan rings identify side conveyor hatches for fuel
canisters and tile supplies. Face controller connectors inward; a standard pair
supports Aether, a mixed pair supports Helion, and two advanced controllers support
Empyrean. Helion/Empyrean also require Brayton, and Empyrean needs upgraded turbines.
The vent marker follows the straight stack to its first missing, unfinished or
misaligned section. These are advisory placement highlights, not startup permission.
`tools/check_reactor_guide.py` exercises the production marker code against the
shipped MWM sockets across all 24 grid orientations, including individual controller
readiness, vent progression, projections and hardware targeting. Assembly text and
warning priority are covered by `tools/check_appearance.py`. In-game captures on
2026-10-27 verified the full panel, empty controller sockets, roof vent target and
continued guidance while placing a controller. The review used a separate copy of
the prototype lab with Text HUD API enabled; the original world was preserved.

Pipe and machine inspections stop at the vessel and cover the selected circuit.
Inspect the vessel itself to check all four circuits. A mismatch prompt reports
the number of faulty connections and correction, rather than assuming red markers
are visible in the current view.

- Red arrow: current facing. Green arrow: a rotation that aligns more sockets.
  The curved arrow suggests the turn; the blue arrow marks the selected port's H
  side. Rotate the preview, or rebuild an incorrectly oriented placed block.
- Orange bore: H. Cyan bore: C. Both channels belong to the **same duplex socket**;
  align H with H and C with C, including through elbows, risers and roll adapters.
- **Riser reversed** puts the red/H channel on the outside of the curve and C
  on the inside. Its H/C socket orientation differs from the standard riser;
  use the socket markers to choose the bend that matches your route.
- **Elbow reversed** turns the opposite horizontal direction in its default
  placement, keeping the same H/C roll. Both reversed fittings are available
  in the Bare and Manifold pipe scroll groups. They retain the 1×1×1 size and
  standard pipe costs. Manifold versions remain airtight.
- **Roll adapter reversed** rolls the pair 90° in the opposite direction.
  **Crossover** rolls it 180° in one cell while keeping H and C separate.
  Together with the straight pipe and original roll adapter, these cover all
  four straight-through socket roll states.
- **Elbow roll clockwise/counterclockwise**, each with a **reversed** turn,
  combine a 90° bend with a quarter-turn of the duplex pair. These four fittings
  avoid a separate roll-adapter block at a corner. All six additional shapes
  have Bare and Manifold variants in their respective scroll groups.
- Hot/cold alignment is enforced by the server. A joint must share a socket
  position, face in opposite directions and align H to H. A reversed or
  quarter-turned H/C pair stays closed and carries no flow; the placement guide
  reports the same mismatch. The crossover changes the pair's physical route,
  not this connection rule.
- Solid red pipe rings/status lamps mark a disconnected block or invalid circuit.
  Check open ends, H/C alignment and the rest of its circuit. A valid idle circuit keeps amber status; a pumping circuit shows green status.
  Each complete circuit clears its own warning, including capped ends and unused
  flow paths. You can start with one complete circuit at 25% capacity while the
  other three remain incomplete.
- Green socket outline: aligned and fully built at both ends. Amber: open or
  aligned but unfinished/unavailable. Red: wrong facing, H/C roll or
  overlapping sockets. The text gives the reason as well as the colour.
- The selected block shows its sockets. Other faulty sockets in the connected
  assembly are marked within 25 m. Walk around the equipment to inspect covered
  faces. The guide checks the selected preview; inspect line/mirror copies after
  placing them.

Text HUD API is optional. Without it, the guide uses a native HUD notification;
socket markers and arrows remain available. SCF is not required.

The reversed fittings derive from the accepted mains through
`assets/build_reversed_pipes.py`; bare versions use the existing bare-pipe builder.
The riser's socket axes, H/C labels, indicator materials and flow paths are changed
together. The elbow's reflection preserves readable markings and correct winding.
Live Blender inspection covered socket and side/top views at 1.8, 2.4 and 3.0 m,
then construction stages and LOD transitions. `tools/check_reversed_pipes.py`
checks channel endpoints, outer-hot routing, catalog assets and generated runtime
data. The compiled runtime suite also mates both sockets to real straight pipes
in all 24 grid orientations. The six additional routed shapes use
`routed_paths()` in `assets/thermal_model_contract.py` and the existing builder.
`tools/check_pipe_configurations.py` verifies the four straight roll states,
seven distinct bend states, full-bore channel clearance, flow endpoints and exact
scroll-group membership. The live geometry audit checks actual tube intersections,
clamp clearance and physical H/C mouths. Runtime regressions reject ±90°/180°
H/C roll and wrong facing at both mouths, keep both ends of the faulty joint
closed, stop server flow and restore it after correction. Live Blender review
covers all twelve additional variants and their derived models. In-game review
of these sixteen new bare/framed variants remains pending.

## Build four independent circuits

Place the **Arcane Reactor**, a Brayton turbine/compressor train and an atmospheric cooler or space radiator. The reactor has the standalone/Brayton switch and retracting pipe manifolds. **Standalone uses Aether only. Helion and Empyrean require Brayton**; the safety interlock blocks their reaction in standalone to prevent meltdown.

Burn Aether to recover **Aether Residuum**: 10 units per fully consumed canister,
in either mode. Fractional recovery and full-inventory backlogs survive saves;
conveyors can export the recovered material to connected accessible cargo.
Upgraded turbines require **20 units** each. Upgraded atmospheric coolers, space
radiators and extension panels require **10 units** each. **Empyrean requires
upgraded turbines**; a larger standard turbine bank cannot accept T3 heat.

The reactor supplies CO2 working fluid automatically. A complete circuit is
available immediately; there is no filling phase or full-pressure requirement.
Turbines need no separate compressor-startup power. Keep the reactor's containment
supply available for startup and active-cooler cooldown. Each circuit has a fixed
quarter allocation; actual power demand determines reaction heat linearly.
No separate generator, tank or filling conveyor is needed.

Build **one turbine and its own coolers per reactor manifold**. Use tees/crosses
inside that circuit; match opposing faces and H/C roll. Never connect two reactor
manifolds or share a cooler/turbine between circuits. Cap unused pipe mouths;
unconnected reactor manifolds remain closed automatically. The Arcane pipe rotor
provides a native subgrid connection; vanilla rotors, pistons and connectors still do
not transport Arcane heat.
Regular/mirrored turbines provide opposite-side sockets and both equipment tiers.

Fuel ratings are 5 / 50 / 250 GW for Aether / Helion / Empyrean.
Standalone Aether converts 10% for 500 MW with automatic integrated cooling.
Brayton converts 80% and requires cooling equal to delivered electricity.
Four circuits provide 4 GW with Aether, 14 GW with T1 Helion, 40 GW with T2 Helion,
or 200 GW with T2 Empyrean. T1 turbines export up to 3.5 GW each; T2 up to 50 GW.

Size each circuit independently: 1 / 3.5 / 10 / 50 GW cooling for those four setups.
One clear T1 atmospheric cooler per circuit handles Aether/T1 Helion at full density;
one T2 handles T2 Helion/Empyrean. Empyrean uses its entire 50 GW cooling rating.
In ideal shaded vacuum, radiator requirements per circuit are one T1 section,
two T1 sections, one T2 section, or three T2 sections respectively. Sunlight and
atmosphere reduce radiator capacity. A rotor base plus three separate panels is one full stack;
use additional bases within the same circuit when more sections are needed.

The **Hull radiator** is a fixed surface alternative, **1 block deep ×
2 high × 3 wide**. Its full backing seals the hull, and the panel face sits flush
with adjacent armor. Tile matching radiators on any of its four edges; feed the
array through a standard H/C socket in the lower rear cell. Unused edge unions
and rear sockets self-seal. Ordinary pipes connect only to the rear. One rear
feed serves a contiguous array; keep each array on one reactor manifold circuit.
A present damaged radiator still seals and passes coolant, but loses its cooling.
An incompatible connection still faults the circuit. Removing a radiator makes
its neighboring hull sockets self-seal, reducing available cooling without
breaching the remaining array. Any exposed ordinary pipe still needs a cap.

Keep the front face exposed to space. These panels do not track the sun, and
armor behind them does not obstruct cooling. Each has one radiating face, rated
at **1 GW standard / 10 GW upgraded** in shaded vacuum; front sunlight and
atmosphere reduce capacity. Upgraded hull radiators cost 10 Aether Residuum.
The existing panel and new hull radiator recipes contain **no Solar Cells**.
The native models and construction stages are included in the 0.3.0 local package.

All four trains occupy **2 blocks wide × 2 high × 5 long** (5×5×12.5 m). The socket
is in the lower side cell near the compressor. The shaft line sits 0.55 m lower.
Hot gas enters the first compressor casing, passes directly through its tapered
rear casing into the constant-diameter turbine and leaves at the turbine rear beside the
generator. The external runs sit close to the housing, with clearance pockets
in the supports. Dense blade stacks and inspection windows remain.

Existing two-socket trains need reconnecting to the single lower socket. Remove
or cap the abandoned branch. Replace older, larger blocks before reconnecting.
Equipment ratings, efficiency tiers and component costs are retained. Old HP/LP
pipe IDs still load and weld as hidden aliases of the unified fittings; their
socket geometry is preserved. Ordinary conveyors cannot carry thermal flow.

Mount the atmospheric cooler flush in a **3×3-cell hull opening, two cells deep**.
Its airtight casing meets surrounding armor on all four edges. Face the fans
outside the ship and connect the **rear duplex manifold** inside it.
The intake louvers stay recessed in the exterior face. Keep **2.5 m clear beyond
both fan guards**: half-clear exhaust leaves 25% cooling, fully blocked exhaust
leaves none. Armor, another grid or terrain in the exhaust path reduces capacity.
Select the cooler, radiator base or extension panel in the native terminal to
see its dedicated **Arcane Power** cooling readout. It shows cooling efficiency
and available/rated capacity using server measurements, including while stopped.
Radiator bases show the total for their attached panels; the base has no cooling
of its own. Each panel shows its own contribution. Percentages
are weighted by rated capacity, so mixed 2/20 GW panels are counted correctly.
All cooling blocks show measured air density. Radiators also show clear sky,
solar and ambient cooling factors; atmospheric coolers show exhaust clearance
and the resulting airflow factor. Active cooling scales from zero in vacuum to
full rating at one atmosphere. Radiator atmospheric losses scale smoothly with
density, so trace atmosphere no longer imposes the full atmospheric penalty. Zero
capacity explains missing atmosphere, obstructions, disabled/damaged blocks or
unattached panels. These are capacity readings; actual heat removal also depends
on current waste heat and retained circuit heat. Measurements refresh about once per second and
are sent to clients twice per second.
Check **Exhaust clearance** and **Available** in the cooler terminal.
Clearance is resampled about once per second during operation. Existing coolers
retain their block size, but their old side connection must be rerouted to the rear.

To circulate around the reactor room, route each independent manifold circuit
along its own perimeter path, branching to its one turbine and cooling equipment.
Every pipe carries H supply and C return. Cap all unused junction mouths.
The historical starter/room examples in `review_thermal_models.py` retain shared
routing for geometry and migration checks; they need separate circuits before use.
The reactor's internal distributor, pump heads and chamber injectors are
integrated housing details; they require no separately placed pump block.

1. Finish the reactor's containment, two fully built functional controllers (at
   least one advanced to unlock Brayton), vent route,
   fuel/tile supplies and containment power. Keep the reactor off while building.
2. If changing an operating reactor from standalone, stop and let it cool. Select
   Brayton mode. Delivered power or the paid reserve moves the manifolds only
   after the shutdown/drain interlocks clear. Wait until deployment is complete.
3. Fit a **reactor adapter** between the housing's native-height PRIMARY manifold
   and the regular pipe lattice. It resolves the 170 mm socket offset. A rotated
   straight pipe cannot replace it. The offset end connects only to the reactor
   vessel; use the opposite end for normal pipes. This applies to both bare and
   manifold adapters, and the guide rejects a wrong peer.
4. Build independent manifold circuits, with one turbine and cooling in each. Use the placement arrows to
   align the socket faces and H/C bores. Preserve the native 2.5 m grid spacing.
5. Every connected socket needs exactly one correctly oriented, healthy peer.
   Unused reactor outlets close automatically; cap every unused pipe mouth.
   A pipe crossing another pipe is not a connection.
6. Fully weld and repair the connected blocks. Obtain access to the source and
   machinery, and enable completed thermal machines before operation.

## Circuit damage and recovery

The reactor manifolds carry the automatic butterfly shut-offs. Pipe/turbine
damage, a missing pipe/machine, open junction outlet, H/C fault or grid split makes that entire
circuit unavailable immediately. Both reactor bores close together over 0.35 s;
other circuits keep their own efficiency and heat-flow allocation.
Damaged, unfinished or disabled coolers and radiators remain physically sealed
while present, but provide no cooling. Losing too much cooling therefore keeps
the pressure valve open while heat accumulates and can cause thermal runaway.
A damaged middle stack panel still carries coolant to healthy panels above it.
Removing an installed tracking panel breaches its stack; replace it to restore
the seal. Stack connection history survives saves and is replicated to clients.
Hull-radiator arrays are the exception: neighboring hull sockets self-seal when
a radiator disappears, so the remaining fed array can keep running with less
cooling. Ordinary pipes exposed by removal still breach their circuit.
Once a complete circuit passes its checks, its reactor valve opens even while
the reactor is off and the circuit is cold. Paid native output determines reaction heat; circuit cooling is independent of load. Unused or invalid
circuits stay closed; moving/retracted manifolds stay closed too.
Do not rely on junction auto-capping: fit physical end caps on unused pipe mouths.

Loss of all four valid circuits while running disables the reactor for shutdown.
The circuit-loss latch is checked only on an explicit manual Start while Off,
and only if all four circuits are defective. One to three valid circuits allow
startup at their normal quarter allocations.
Normal Stop and cooldown never create this latch. The dashboard then shows normal
cooldown rather than a circuit-loss alarm.
Existing heat remains assigned to its circuit; containment, tiles, critical-core fuse
and ejection keep their existing authority. There is no standalone fallback.
Repair the affected circuit and keep reactor auxiliary power supplied. Healthy circuits can
keep running; a repaired circuit resumes without a refill delay. After a full
shutdown, restart manually. Repaired circuits can also provide powered cooldown
while the core stays off.

Adding or removing pipes or machinery refreshes circuit validity while the reactor
is off or running. Damage, welding, access, grid and alignment changes also refresh
it; Start uses the current result. World reloads revalidate all circuits without
refilling and retain existing heat and fuel accounting.
Functional-state and on/off events invalidate the changed block's circuit snapshot,
including damage and repair completed between simulation ticks. Rechecks run on
the next server update after output accounting; ordinary power loss is not a
repair event. Ownership and placement checks remain active. Full welding and
functionality govern cooling output; pipes and turbines still require them to
join a circuit.
These updates also recheck retained runtime faults on the changed circuit once
its layout is complete. Radiator extension changes count as updates to their base.
Valid inventories and zero native output allow a retry; invalid saved inventories,
invalid native generator settings and critical reactor state remain isolated.
Unchanged circuits do not repeatedly reset their faults. Rechecking preserves all
heat and fuel credit and never starts a stopped reactor. A recovered circuit opens
its valve and restores normal pipe emissives even before startup.
The HUD distinguishes a verified layout from server operating readiness; retained
runtime faults appear as faults, rather than misleading unsealed-pipe warnings.
Old shared-network builds migrate disabled with all heat retained;
separate their plumbing and restart. Blocked fans or sun-loaded radiators reduce
rejection without pretending that pressure was lost: insufficient cooling can
still raise retained waste to the existing 125% critical threshold.

## Verify construction, then operation

Once running, green lamps and moving wisps show circuit activity. Speed follows
electrical load; cooldown has a slow cosmetic flow while heat is removed. Amber
means connected but idle. Capped spurs and unavailable circuits stay still. Internal
coolant visuals work in standalone; external room routes operate in Brayton mode.

Aim at a block in the assembly and resolve the guide's next instruction:

1. **Connections:** resolve mismatched connections and cap unused pipe mouths. Check facing
   and H/C roll; use adapters at the reactor. Unfinished blocks stay in the inspection
   graph, so a bad joint or missing weld cannot hide the rest of the build.
2. **Functions:** one turbine and cooling per manifold circuit; keep manifold circuits separate. Detached unfinished assemblies are
   checked separately. A projection is a reference, never a verified real build.
3. **Welding/access:** pipes and turbines must be complete and functional, and all
   blocks must be accessible. Present failed coolers retain their pipe path. The guide
   then reports **Construction verified**. This confirms the observed topology
   and build state; it does not certify thermal capacity or enable startup.
4. **Cooling:** use an atmospheric cooler in atmosphere with reactor auxiliary power
   and clear fan exhausts,
   or give a space radiator unobstructed exposure to a cold sink. Enough cooling
   must match the circuit's electrical output. Welding a cooler does not
   establish that it can reject heat at its location. Compare **Cooling capacity**
   with **Cooling load** on the reactor Power page. Insufficient rejection
   stores waste in the reactor; 100% heat warns and 125% starts irreversible failure.
5. **Power and supplies:** supply containment startup power, fuel, tiles and compatible
   controllers. There is no turbine pump-startup demand or circulation gate. Keep
   containment power available during cooldown so active coolers can operate.
6. **Startup:** start manually once the mode is settled. Circuit diagnostics show
   readiness, valve state and cooling margin. Both turbine shafts scale smoothly
   with electrical load. Compare **Cooling load** at current load against
   **Cooling capacity**; size for the maximum output shown. Monitor
   **Cooling margin**, **Cooldown backlog** and **Cooling rate** during recovery and shutdown.

Brayton conversion is a flat 80% with every fuel.
Both turbine tiers accept Aether/Helion; Empyrean needs upgraded turbines. Circuit count changes capacity rather than
conversion efficiency: 25%, 50%, 75% or 100% of nominal reactor allocation.
There is exactly one turbine per circuit. Standalone remains a separate 10% mode.
Restore cooling or shut down early when waste accumulates; keep cooldown power.

Space radiators connect within their own manifold circuit through the bottom socket.
The fully enclosed rotor base occupies **1×1×1 large-grid cell** and is airtight
on all six faces, so it can seal a hull opening. Stack up to **three separate
3×2×3 Radiator Panel blocks** directly above it on the same physical grid. Match
the vertical Up axis; all four placed yaw orientations work. The moving panel and
its H/C pipes automatically align with the base after welding and enabling.
Aim at the top axial coupling to place the next section. The guide highlights
that dock and shows RED/GREEN tilt arrows when Up is wrong; BLUE marks panel Up.
Both panel faces and the main frame have collision that turns with the section,
so you can aim a grinder from either side to remove it.
Centres must remain on the same shaft, with every preceding panel present.
The first panel centre is 3.75 m above the base centre; subsequent centres are
5 m apart. Weld and enable all sections;
access is checked against the base owner. Connected panels turn together at
3°/s, edge-on to the sun. Their 25 cm frame gaps leave the sealed couplings clear.
Cooling follows inverse solar exposure: 0% sun gives 100% cooling, 50% sun
gives 75%, and 100% sun on either face gives 50%. Each panel samples its own
angle, partial shade, planetary shadow and weather. The terminal shows
**Solar exposure** and **Cooling after solar load**. Keep both faces clear to
space; shade alone does not compensate for enclosing the panels.
Three equally exposed standard panels dissipate up to 6 GW, or 60 GW with all
three upgraded. Mixed stacks add each section's own 2/20 GW rating.

Existing combined radiator blocks now use the one-cell rotor base. Remove and
rebuild their panels in the new positions; existing thermal piping may also need
repositioning to meet the base's bottom socket. No legacy combined variant is retained.

**Manifold pipe variants** have fully enclosed casings and are airtight on every
face, including the duplex socket faces. Bare pipe variants remain open and do
not seal a hull. The atmospheric cooler retains its airtight casing. Native
construction-stage rules determine when these blocks become airtight while welding.
A detached, misaligned, unfinished, disabled or fourth panel adds no cooling.
Keep both faces open to space and the entire rotation envelope clear. The faint
red-orange panel glow follows actual heat rejection, not requested power.

For shutdown or conversion back to standalone, stop the source and retain
containment power while stored heat drains. Wait for the mode transition
and manifold retraction to finish before restarting with Aether. Higher-tier fuel
can remain in storage but will not be selected or automatically replenished in
standalone. Losing the last intact advanced controller stops Brayton generation
and pauses further deployment. Existing heat and deployed cooling connections
remain; keep cooldown power supplied, repair the controller and restart manually.
A local green connection marker never overrides the server's safeguards.

## Verification available in the repository

`python3 ArcanePower/tools/check_reactor_fuel_modes.py` exercises the production
fuel, controller, mode-switch and terminal predicates: survival/creative,
mixed inventories, conveyor supply, unavailable controllers, restored unsafe
states, retained heat, pending fuel charges and powered shutdown/retraction.
It also checks Residuum recovery across tiny debits, full inventories, failed
item insertion, save/load, copied identities, conveyors and creative/client guards.
The offline suites cover fuel/recovery/shutdown and thermal behavior,
including T3 hardware eligibility, 5/50 GW atmospheric coolers, 2/20 GW
radiator panels, vacuum/thin-atmosphere boundaries and inverse
solar exposure with shade, weather and planetary-shadow boundaries. Native
motion validation passes all 1,730 existing comparisons; isolation valves pass
48 native mesh/pose comparisons across all four reactor valve mounts. Live SE commissioning
and multiplayer verification remain pending.

Startup regressions cover normal shutdown in every core phase with zero to four
valid circuits, manual rejection/retry, immediate circuit availability, saved false latches,
server authority, and validation before tile debit or deployment. Dashboard
checks distinguish ordinary cooldown from an explicitly rejected manual start.

The radiator pass checked mixed placed yaw through full rotation, H/C joint
positions and shared solar frames. Face/cooling ray checks passed for both moving
collision models; live Blender reviews covered both faces and stack joints at
1.8, 2.4 and 3.0 m. Native imports verified the new collision bytes and the local
release package. Grinder interaction still needs a live SE check.

`python3 ArcanePower/tools/check_thermal_runtime.py` checks rejection of the old shared starter/room
layouts, independent circuits, incomplete and detached builds, wrong/open/crowded joints, all 24 grid
orientations, reactor offsets, missing turbine/cooling and the existing runtime
accounting, four-circuit damage/repair, immediate availability, legacy save fields and preserved heat.
`python3 ArcanePower/tools/check_reactor_fuel_modes.py` also executes the production
circuit dispatcher for unpowered/partially powered cold startup, repair, running
auxiliaries and hot/cold shutdown.
`python3 ArcanePower/tools/compile_mod.py` checks native SE imports and
the Mod API whitelist. Live HUD rendering, commissioning and multiplayer gameplay
remain unverified until tested in a live SE world.

Valve rebuild instructions and the 48-sample reactor mount contract are in
[the native authoring contract](THERMAL-RUNTIME.md#native-authoring-contract).
