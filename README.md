# Syntactic Wizardry — Vintage Story 0.03

Spellcasting development build for Vintage Story 1.22.x and .NET 10, tested against 1.22.7. Includes 25 components: delivery and area shapes, utility and combat effects, Dig with Standard/Feather drops, and Duration. Touch has a fixed 2-metre reach. Minecraft reference: Syntactic Wizardry v0.3.98. Archive version: 0.03; modinfo version: 0.0.3. Temporary Block is a development feature pending in-game validation.

For the previous 0.02 release, download the [installable mod ZIP](releases/vs_syntactic_wizardry_0.02-mod.zip) or the [development source ZIP](releases/vs_syntactic_wizardry_0.02-development.zip). Install only the mod ZIP in your Vintage Story Mods folder. See [build checksums and packaging details](releases/README.md).

## Build on Linux
Install the .NET 10 SDK and Vintage Story 1.22.x. Set `export VINTAGE_STORY=/absolute/path/to/vintagestory` (directory containing VintagestoryAPI.dll). Run `./build.sh`. Copy `dist/vs_syntactic_wizardry_0.03-mod.zip` to the game's Mods directory. Run core tests with `dotnet run --project tests/CoreTests.csproj`.

## Test workflow
In a creative test world, obtain Wizardry Wand from creative inventory. Hold it, press J, and drag Target or Damage from the component palette onto a grid cell. Click a grid cell to edit its settings. The starter plan is Target (Entities) → Damage (Physical, Potence 1). Save to the wand, close the dialog, aim at a creature, right-click. Confirm health changes, Mana cost, cooldown, misses and wall occlusion. Restart and confirm the wand retains its spell. Test two players and PvP disabled. Try malformed/invalid plans and low Mana. No survival crafting recipe yet.

## Scope and departures
- 5x5 grammar, stable sparse properties, registered definitions, generic execution context and shape resolution. Target, Missile, Touch, Sphere, Box, Cone, Circle, Triangle, Floating and Damage. Duration Modifier execution is supported. This first validator restricts one Shape per row and separates Shape/Effect rows; not full Minecraft grammar parity.
- Target range 64, entity/block/all modes, inward/outward; raycast adapter uses server-side Vintage Story selections. Entity impact currently uses entity position rather than exact intersection. Generic voxel overlap adapter is preliminary and intended for small sets.
- Damage Physical only, Potence 1–10; maps to blunt damage with native armor handling. Target costs 3, Damage costs 3 per Potence, wand multiplier .75, cooldown 1 second. Mana cap 50. Initial Mana 50 and passive regeneration .25/s are temporary testing defaults; Minecraft starts at zero and has progression-based regeneration. Casting experience, robe modifiers, damage kinds and research are deferred.
- One serialized Written Spell embedded in a wand, not yet a separate transferable Written Spell item or three-slot focus. Save/load/edit use the held wand; revision checks guard against stale edits on the same item but do not uniquely bind an editor session to a particular wand. Client feedback via chat; sound path and in-game behavior need verification. No particles yet. No hold/channel interruption needed for instant spells; death, active item and cooldown checked server-side.
- Player Mana stored in watched attributes; save/reconnect/death behavior requires engine testing. No explicit death persistence hook yet.
- No Luminal Bridge. No other phases implemented.

## Validation status
Release builds compile against the installed Vintage Story 1.22.7 assemblies with zero warnings and errors, and the core tests pass. Isolated native-server probes cover delivery, Duration, Dig tiers/drops/protection, movement collision, travel and support effects; evidence is recorded in [integration/validation.txt](integration/validation.txt). The latest Touch check confirms downward Touch + Dig at a standing eye height of 1.7 metres and rejection beyond 2 metres. GUI rendering and multiplayer presentation still require in-game checks. This is a development build.

## v0.02 changes
Sphere/hemisphere, Box and Cone port their v0.3.98 voxel rules and charge one Mana per canonical voxel. Circle (filled disk), Triangle (filled upright plane), and Floating (free point 1–32 blocks forward, radial force frame, cost 3) are provisional legacy components absent from the v0.3.98 registry. Floating does not stop at obstacles; area effects can reach through terrain. Root area Shapes originate one horizontal block forward of the eye. Box uses horizontal inherited facing unless a surface frame is available. Existing spells are compatible. One Shape per row remains. No new rendering or particles. Large Shapes may exceed the test Mana cap. In-game geometry and multiplayer behavior still require validation.

## Editor UI update
The editor is now 1000 × 650 GUI units, with dividers separating the spell grid, component palette, settings, and footer. Drag palette components into grid cells to place or replace them. Drag an existing grid component to move it; dropping onto an occupied cell swaps the two components and preserves their settings. Dropping outside the grid cancels the drag. Click a cell to inspect its settings, and use Clear selected cell to remove it. Target selection and Impact direction are named explicitly in the settings panel.

In-game UI checks: open with J; drag every palette component to an empty cell; confirm a palette click alone does not replace a cell; move a configured Sphere and verify its settings; swap occupied cells; release outside the grid and confirm no change; close during a drag and reopen; save and reopen the wand. Check cursor preview and drop marker at your normal GUI scale, and verify the larger window fits your display.

## Area wireframes
While holding a saved wand, area spells display a cyan wireframe at the aimed location. It refreshes ten times per second and reuses the GPU mesh when the occupied voxels are unchanged. Casting displays the server-resolved area in gold for four seconds (only to the caster). The mesh outlines exposed voxel faces, omitting internal faces, and follows the exact occupancy used for damage. Aiming performs shape resolution only and never applies damage or spends Mana. Ordinary direct Target → Damage spells have no area outline. Meshes are released when the area changes, expires, or the renderer is disposed.

Validation: compiled against the installed 1.22.7 API; core checks cover boundary edges, omitted interior edges, empty areas, missed targets, and preview resolution without damage. In-game rendering still needs verification: aim at blocks and creatures, switch wands, cast and walk around the gold outline, check all area shapes and large dimensions, then change worlds. Occluded lines use the game's normal depth testing.

## Restore, Move and Light
- Restore: potence 1–10, cost 3 × potence before the wand multiplier. Heals living targets by 0.5 + 0.5 × potence, without requiring permission to attack them. Also repairs `game:crackedstonebricks-*` to the corresponding stone bricks in the resolved occupancy. Block repairs respect claims.
- Move: potence 1–10, Blocks / Entities / All, Push / Pull; cost 3 × potence. Uses the inherited forward, radial, or surface-normal vector. Creatures use native collision physics, with assistance for 1.5 blocks per potence; assistance ending does not cancel momentum. Full solid block voxels launch as a rigid group, with native falling-block rendering and serialization, gravity and drag, per-member terrain contact, and swept creature contact throughout launch, coasting and falling. Terrain-stopped members obstruct following layers and fall separately after the main group settles. Potence 1 moves soil, sand, gravel and snow; higher potence respects the block's mining tier (capped at 5). Impact damage starts at potence 6. Claims and attack/PvP privileges are respected. Partial and multipart blocks are excluded. Limits: 512 blocks per cast, 2048 simultaneously airborne; an oversized cast reports the limit and moves no blocks. Block-entity data is retained. Settlement requires support and empty, accessible cells; unloaded/incomplete groups pause until their members are available, and offline owners' groups pause until the owner returns.
- Light: cost 3, duration 1–60 seconds (default 30). Creates one warm light at the resolved point or attaches it to a directly targeted creature. Uses a synchronized native entity and the client's point-light API; no terrain is replaced. Recasting renews a nearby matching light. Remaining lifetime is saved with the entity.

The component palette uses three columns to fit all twenty-two components without covering the settings. Aiming previews never execute these effects. Core tests include selection, serialization, healing permissions, preview safety, force directions and continuous airborne collision queries. The optional `integration/` probe checks native entity loading and rigid movement in a throwaway server world. Client visuals and multiplayer movement require in-game verification.


## Siphon, Mark and Teleport
- Siphon: potence 1–10, Health / Mana, Drain / Send; cost 3 × potence. The victim takes 1 + potence physical damage through native damage handling. Drain damages the selected target and replenishes the caster; Send damages the caster and replenishes the selected target. Conversion uses actual health lost, after armor and immunity: 50% becomes Health, or 25% becomes Mana. Blocked damage creates nothing. Healing and Mana respect their caps. Drain respects attack and PvP privileges; Send does not require permission to attack its recipient.
- Mark: cost 3, no settings. Saves one location per caster, immediately above the nearest selected non-air block surface. A direct entity target or empty air cannot create a mark. Marks include the dimension and are stored in the current world's save data, independently of wands. A new Mark replaces the caster's previous Mark.
- Teleport: potence 1–10 and Directional / Blink / Home / Recall; cost 3 × potence. Without an earlier Target component in its chain, it moves the caster. A single Teleport cell in the first row is valid. With Target, it moves the resolved living entities; a missed Target stops the chain and does not fall back to the caster. Directional tries the farthest clear destination along the inherited direction, up to one block per potence. Blink samples within a radius of 10 blocks per potence. Home uses a player's native respawn location, then world spawn if no clear supported landing is available near it. Recall uses the caster's saved Mark. Destinations load before validation, must fit the entity's full body, and must not overlap another living entity or deny claim traversal. Home additionally requires ground support. Directional and Blink can land in open air. Native teleport synchronization preserves facing, clears momentum and resets the fall origin; active Move assistance is canceled.

Examples: `Target (Blocks) → Mark`, then a separate single-cell `Teleport (Recall)` spell to return yourself. `Target (Entities) → Teleport` moves the targeted creature instead. `Target (Entities) → Siphon (Drain, Health)` drains health into the caster.

Core checks cover transfer ratios, permissions, preview safety, mark resolution/serialization, directional and Blink bounds, caster defaults and Target misses. The optional `/swtravel` server probe checks actual Siphon health and Mana changes, immunity, world mark persistence, full-body landing clearance, Recall and Directional travel. Player Home and client/multiplayer synchronization still need in-game checks.

Directional correction: Potence 8 moves eight cells ahead. Teleport checks a claim's traversal permission directly instead of passing Traverse to VS 1.22's block-edit permission path. Blocked casts report whether terrain, another creature, claim access, or loading prevented the landing.

Null-claim correction: VS may return null for unclaimed locations. That result now grants ordinary traversal instead of throwing during destination validation. Unexpected validation failures also release the pending request immediately and report a validation error, rather than producing a misleading loading timeout. The Directional integration probe now invokes the production traversal helper with a null claims result and verifies that the complete eight-cell self teleport finishes.


## Protection, Flight and Dimensional Storage
All three default to the caster without an earlier Target component and can occupy the first cell alone. An explicit Target selects other recipients; misses stop the spell. Flight accepts players; Storage requires a directly targeted player rather than an area of players.

- Protection: potence 1–10, duration 1–60 seconds (default 30), cost 3 × potence. All reduces incoming damage by 10% per potence. Fire, Frost, Force, Physical and Entropic reduce matching damage by 20% per potence, capped at immunity. Healing is unaffected. Fire includes heat; Force includes explosions/electricity; Physical includes attacks, falls and crushing; Entropic includes poison, hunger, acid and suffocation. Arcane and Holy options are omitted because this VS port currently has no corresponding incoming damage categories. Recasting replaces the previous ward. Remaining duration is saved on the entity.
- Flight: potence 1–8, duration 1–60 seconds (default 30), cost 3 × potence. Potence 1/2/3 reduces fall damage by 60%/72%/80%. Potence 4 slows falling. Potence 5–7 allows gliding: press Jump while falling to start; Sneak stops it. Potence 6 halves crushing impacts while gliding; Potence 7 grants fall and glide-impact immunity. Potence 8 enables native free flight with terrain collision and fall protection. It does not change game mode, noclip or role privileges. Existing free-flight state is retained and restored on expiry, tier change or disconnect. Spell-started gliding ends when the effect ends.
- Storage: potence 1–10, cost 3 × potence; 10 slots per potence, maximum 100. Stores belong to the targeted player, or yourself without Target. The native item-slot grid uses the game's inventory transfer/sync system, with 50-slot pages and a capacity limit enforced by the server inventory. Opening with lower potence keeps all items in the higher slots; those slots are inaccessible until sufficient capacity is opened again. Stores are saved with the world and retained on death. One viewer may open a particular store at a time. Each opening has a fresh inventory/session ID so stale close packets cannot close a new view. Open stores close on death or disconnect.

The palette fits all 24 components, and selected Flight cells explain the current tier. Core tests cover defaults, targeting, previews, reduction rules and capacities. The optional `/swsupport` probe checks native health hooks, expiry, flight state restoration, saved item resolution, high-slot retention, death retention and low-capacity index rejection. Client flight controls and storage GUI transfers still require an in-game check.


## Gravity
Gravity has potence 1–10, Attract / Repel, and Block interaction Off / On (default Off); cost is 3 × potence. The resolved origin is the field center. Like the reference implementation, a cast applies the creature movement rule once; it is not a lasting area aura. Without an earlier Target it affects the caster; with Target it affects the selected creature or creatures overlapping the area's exact voxels. Missed Targets never fall back to the caster. Aiming has no side effects.

Effective potence is adjusted by body height: potence + 2 − ceiling(height), bounded to 0–10. Each effective level suppresses 20% of opposed and sideways velocity. Effective potence 5 stops a living target; 6–10 adds radial force in increasing 20% steps. Attract pulls toward the origin; Repel pushes away. Native creature terrain collision remains active, and player casts publish the same instantaneous rule to the client.

Block interaction detaches eligible full solid voxels into independent bodies using the existing collision controller, preserving block-entity data and claim permissions. Mining-tier eligibility and limits match Move: at most 512 eligible blocks per cast and 2048 airborne bodies. Bodies collide with terrain, other detached bodies and creatures while airborne, without impact damage. Attract breaks a block through native block-breaking/drop handling only when its hull contains the center. Repel keeps blocks intact. The saved field center, mode, force and elapsed ticks survive unloading/reloading. After 60 seconds bodies leave the field and fall until they can settle safely; they retain their no-impact-damage flag. Offline owners' bodies pause. Partial/multipart blocks are excluded.

Try `Target (Blocks) → Sphere → Gravity (Repel, Potence 10)` to push creatures away from the target point. Enable Block interaction to detach terrain as well. Gravity is instantaneous without an attached Duration Modifier; Duration sustains the resolved field. Core checks cover force thresholds, body-size adjustment, opposing and aligned motion, caster defaults, misses and preview safety. The `/swgravity` probe checks native actor motion units, Attract center consumption, Repel terrain clipping, airborne contacts without damage, and persisted body settings. Player client synchronization and visuals require an in-game check.


## Duration Modifier
Duration is a spell component of kind Modifier, labelled `Duration [M]` in the palette. Drag it into a cell to the right of a Shape or Effect in the same row. Its setting is 1–60 seconds (default 30). Empty cells between the owner and Modifier are allowed; another component starts a new attachment. An orphan Modifier, a duplicate attached Duration, or a modifier-only row is invalid. Existing spell layout, shape and effect rows remain compatible.

Example, with each line a grid row:
```
Target (Blocks)
Sphere
Gravity (Repel, Potence 10) | Duration (10 seconds)
```
Alternatively, put `Sphere | Duration` in the shape row: its duration is inherited by the effects below it. A Duration attached directly to an effect overrides that inherited value for that effect alone. It does not modify neighboring effects.

The cast resolves Target and Shape once, then retains that exact origin, orientation and voxel occupancy. Supported effects run again every 50 ms until the deadline, selecting the creatures currently inside that fixed field. Creatures entering an initially empty field are affected; those leaving it stop receiving further applications. Direct entity targets retain that entity ID. The field does not follow the caster's aim. The server owns a copy of the spell and occupancy, so wand edits cannot change an active cast. Aiming only previews and never registers a field. The gold cast wireframe uses the selected Duration, while ordinary casts retain their four-second outline. The current renderer shows the latest cast outline.

Supported effects: Gravity, Damage, Restore, Move, Siphon, Light, Protection and Flight. Light and wards receive only the remaining field lifetime on each application, so they expire with the field rather than restarting their full duration. Existing embedded Light/Protection/Flight duration settings remain compatible; an attached Modifier takes precedence. Move assistance ends at the deadline, retaining existing physical momentum. Detached Gravity bodies use the field's remaining lifetime, then fall and settle with collision and no impact damage. Teleport, Mark and Storage reject Duration because they are one-time actions.

Duration adds no separate Mana charge; the existing spell cost is paid once when cast. Repeated damage and healing use ordinary native armor, immunity and permission checks. Lag skips missed applications instead of delivering a catch-up burst. Server fields end on expiry, caster death/disconnect, dimension change or loss of their loaded chunks. Fields are temporary and do not resume after restarting the world. The server allows 16 repeated effect invocations per caster and 128 total; exceeding the limit reports a notification. Existing native ward and detached-block persistence remains in place.

Core tests cover attachment, shape inheritance, local overrides, validation, snapshots, empty fields, entry/exit, exact expiry, missed targets, preview safety, legacy lifetime overrides, cancellation and lag. The optional `/swduration` native probe checks the production WorldAdapter and Duration runtime with a creature entering, leaving and reentering a Gravity field, wand edits after casting, expiry and disconnect cleanup. GUI layout and client/multiplayer controls still need an in-game check.


## Missile and Touch delivery shapes
Both are Shape components and deliver the rows below them to a contact. Costs are 3 Mana before the wand multiplier. The palette fits all 24 components.

- Touch has Blocks / Entities selection and no range setting. It resolves a contact in front of the caster with a fixed reach of 2 metres from the caster's eyes, independently of the held item's attack reach. The distance is measured to the contacted hull, not the target's center. It uses the caster's current eye position even after an earlier remote Shape. Creatures behind a solid block or beyond 2 metres are not selected, and a miss stops the chain. Block contacts preserve the hit voxel, exact surface point and casting direction.
- Missile launches a small cyan projectile, with no gravity or intrinsic impact damage. It flies at 30 blocks/second, up to 16 blocks, and carries a frozen copy of the remaining spell. Effects execute only on its first block or living-entity collision. Each server movement segment is swept, including after lag, so thin obstacles cannot be skipped between frames. Inward (default) resolves inside the struck block; Outward resolves in the adjacent cell. Living-entity impacts retain the hit entity and incoming direction. Armor, attack privileges and PvP checks still belong to the delivered effects. An unaffectable creature still physically stops the projectile.

Examples, with each arrow advancing one row: `Touch (Entities) → Damage`; `Missile → Damage`; `Missile → Sphere → Gravity | Duration (10 seconds)`. Duration starts when the projectile impacts, retaining the impact area's exact occupancy. Touch and Missile count as explicit delivery when choosing recipients for Gravity, Protection, Flight, Storage and Teleport; a missed delivery never falls back to the caster.

Missile aiming previews resolve a prospective collision without spawning a projectile or applying effects. The actual area outline appears on impact, using the delivered Duration. Moving targets may change the actual contact from the aiming preview. Travel stops at range/world bounds, unloaded terrain, caster death/disconnect/dimension change or a five-second timeout. There are limits of 16 projectiles per caster and 128 per server. In-flight projectiles are temporary and do not resume after reloading the world; orphaned saved entities remove themselves.

Core checks cover deferred execution, frozen plans, impact frames, swept hull intersection, recipient defaults, missed Touch contact, preview safety and Duration inheritance. The optional `/swdelivery` server probe checks Touch selection/block occlusion, native healing delivered on contact, real delayed Missile collision, wall occlusion, range expiry, impact-delivered Sphere/Gravity/Duration and disconnect cleanup. Its synthetic player is not network-registered, so native health checks use healing; player-caused damage remains covered by the existing game behavior and core delivery tests. Client projectile rendering, interpolation and multiplayer presentation require an in-game check.


## Dig
Dig is an Effect with Potence 1–10 and Drops: Standard / Feather. Standard is the default; cost is 3 × potence before the wand multiplier. It operates on the exact selected voxels and cannot damage a directly targeted creature.

| Potence | Newly available blocks |
| --- | --- |
| 1 | Untiered blocks such as dirt, sand and gravel |
| 2 | Wood |
| 3 | Rock and the first ore tier |
| 4 | Ore tier 2 |
| 5–10 | One further ore tier per potence |

Internally, VS's first pickaxe/ore tier is numbered 2: required spell potence is native mining tier + 1, with minimums of 2 for wood and 3 for stone/ore/brick. Higher potence also breaks lower tiers. Air, liquids, mantle, administrative/meta blocks and unbreakable blocks are excluded. Claims/build access are checked per block, and unloaded terrain is skipped.

Standard uses native block-breaking hooks and ordinary randomized mining drops: supported granite produces stone fragments, grown logs produce normal placeable logs, and ores produce their usual mined items. Native special rules (including quarrying unsupported rock) remain in effect. Creative spell casts still receive normal mining drops. Feather bypasses mining-drop generation and drops exactly one item of the original block variant instead—for example, granite rock or the exact ore block. Common subtype attributes (`type`, `wood`, `rock`) are preserved from the native pick-block representation. Container contents spill separately through native block-entity cleanup, once; inventories are not packed into the dropped block. Feather respects the native reinforcement veto and claim/build access.

Examples: `Touch (Blocks) → Dig`; `Target (Blocks) → Sphere → Dig (Standard)`; `Missile (Inward) → Dig (Feather)`. Attaching Duration keeps digging eligible blocks subsequently placed in the fixed area until expiry. Empty cells do not generate repeated drops, aiming never digs, and higher-tier/protected blocks remain in place. The editor now fits 24 components above its settings divider.

Core checks cover potence gates, mode defaults and persistence, exact voxel delivery, no creature damage, preview safety, Missile impact and Duration replay. The `/swdig` probe checks actual native dirt, wood, granite, copper, iron, nickel and chromium ores, ordinary versus intact drops, exact ore variants, chest subtype/contents without duplication, Creative drops, denied build access and reinforcement vetoes. GUI placement still requires an in-game check.

Touch reach update: the fixed 2-metre reach permits `Touch (Blocks) → Dig` to dig the ground beneath a standing player looking down. `/swtouchreach` checks this complete native cast from a 1.7-metre eye height and rejects ground more than 2 metres away.


## Rune shape
Rune is a Shape component costing 3 Mana before the wand multiplier. Casting aims at the top face of a block within 30 metres and places a single glowing rune decal (a placeholder `rune.png` entity) in the empty cell above that surface. Aiming previews the placement cell without creating a rune; walls, misses and surfaces beyond 30 metres place nothing.

The frozen spell rows below the Rune are stored on the rune, so later wand edits cannot change it. The first living creature or player whose collision bounds overlap the rune cell triggers those rows with that entity as the direct target, then consumes the rune. Explicit delivery targeting applies, so `Rune → Damage`, `Rune → Restore`, `Rune → Protection` and stored effects fire on the walker rather than falling back to the caster. Runes persist with the world, pause while their owner is offline or in another dimension, and are limited to 16 per caster and 128 per server. An attached Duration starts when the rune triggers. Core tests cover definition, validation, preview safety, deferred placement, frozen continuation and overlap detection; the placeholder decal and in-game trigger behavior still need a client check.


## Chain shape
Chain is a Shape delivery costing 3 Mana per Potence (Potence 1–10, default 1). It begins like Missile: a 16-block, 30 blocks/second cyan projectile with Outward/Inward impact direction, applying the frozen rows below on its first block or living-entity collision. After striking a living target it flies on to the next eligible creature within 5 metres; Potence sets the number of extra targets (Potence 1 reaches two creatures in total). Selection chooses the nearest creature, prioritising any creature the chain has not struck yet and only returning to a struck creature when no fresh one is in range. Each hop resets the five-second timeout, stops if the chosen target disappears, and uses the same native collision checks. Explicit delivery targeting applies to every struck target. Core tests cover definition, validation, preview safety, frozen continuation, 5-metre range, nearest selection and un-struck priority; projectile homing and multiplayer presentation still need an in-game check.


## Temporary Block (0.03)
An Effect that generates solid, translucent cubes using the material of the block
actually struck by its delivery Shape. A block contact is required; creature-only
delivery and free-floating points do not supply a material. Target, Touch, projectile
block impacts and ground-triggered Runes preserve the relevant contact. Area Shapes
following a block contact retain that contact.

- Form: Box (Height, Width, Length) or Dome (Radius), all integer ranges 1–10.
  Box length projects outward from the touched face, width/height span that face.
  Dome is an upright hemisphere centered on the first adjacent cell.
- Fill: Full or Hollow. A hollow Box has six one-block-thick sides. A hollow Dome
  has only the curved shell, not a solid floor.
- Only loaded air cells with build permission are placed. Existing solids and
  fluids are not replaced. Each generated cube has no mining drops, no inherited
  block behaviors and cannot be moved through the normal Move/Gravity logic.
- Lifetime: 10 real-time seconds plus attached/inherited Duration (up to 70 total).
  Duration does not regenerate the volume. Expired blocks in unloaded chunks are
  removed on reload. Recasting does not overwrite existing temporary blocks.
- Provisional effect cost: 3 mana plus 1 per started 64 proposed cubes, before
  the normal wand multiplier. The cost uses the configured geometry.
- Visuals: 45% alpha copies of composed source textures in a transparent chunk
  pass. Irregular source blocks produce full cubes, not copies of inventories
  or interactive geometry. Texture selection prefers face-specific/side/all keys.
- Validation: Core geometry and duration regression tests are included. Client
  texture rendering, native collisions, placement and expiry require game testing.
