# Temporary server integration checks

Use only an isolated throwaway world. `/swphysics` deliberately replaces a small arena near spawn and injects test-only permission and owner-presence policies to exercise the server movement code without a connected client. This probe is not part of the installable mod ZIP.

Build `Probe.csproj` with `VINTAGE_STORY` set. Package `Probe.dll`, this folder's `modinfo.json`, and `assets/` in a separate probe ZIP. Put it and the main mod ZIP in an isolated server data directory's Mods folder. Start the server bound to localhost with `PassTimeWhenEmpty` enabled.

- `/swtouchreach`: confirms downward Touch + Dig from a 1.7-metre eye height and rejects ground more than 2 metres away.
- `/swdig`: checks native material/ore tier gates, Standard versus Feather drops, container contents/subtypes, Creative drops, claims and reinforcement.
- `/swdelivery`: checks Touch contacts and wall occlusion, delayed Missile collision, range expiry, impact-delivered area/Duration effects and disconnect cleanup. Uses healing for native health changes because its synthetic player is not network-registered.
- `/swduration`: checks initially empty fields, entry/exit/reentry, frozen shape/settings, expiry and disconnect cleanup. Pins its test column against empty-server unloading.
- `/swgravity`: checks native force units, center consumption, Repel terrain clipping, airborne contacts without damage, persistence attributes and timed block release.
- `/swsmoke`: checks registration and initialization of the light and moved-block entities, falling-block serialization, and light expiration.
- `/swsupport`: checks Protection through native damage handling, expiry and healing; Flight native movement-state grant/restore on tier change, expiry and disconnect; Storage item serialization, persistence, lower-capacity high-slot preservation and death retention.
- `/swdirectional`: reproduces the old false block-edit rejection using a native server player record, then verifies a potence-eight self teleport moves exactly eight cells through a null-claims result while block editing remains denied. It also checks the production traversal helper against null, public and restricted claims.
- `/swtravel`: checks native Siphon Drain/Send/Mana and immunity, persisted Mark data, blocked body clearance, Recall, Directional range, and momentum reset.
- `/swphysics`: launches two blocks as a rigid group toward a wall that obstructs one member. After four seconds, checks that both blocks were conserved and that the unobstructed member passed the wall and settled. A tall stationary test creature beyond the nominal assistance distance must also have been pushed and damaged while the block was airborne.

Stop the server after testing. Client lighting, player movement synchronization, mobile lights and contact behavior with live creatures need in-game checks in addition to these server probes and the core tests.
