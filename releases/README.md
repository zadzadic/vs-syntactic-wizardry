# Latest development build — 0.02

For Vintage Story 1.22.x; built and tested against 1.22.7 (.NET 10). Mod metadata version is 0.0.2.

- [Installable mod](vs_syntactic_wizardry_0.02-mod.zip): copy this ZIP into the Vintage Story Mods folder and restart the game. It is the exact archive installed and tested during development.
- [Development source](vs_syntactic_wizardry_0.02-development.zip): source, assets, build workflow and tests before compilation. Extract, set `VINTAGE_STORY` to your game installation, then run `bash build.sh` with the .NET 10 SDK.
- [SHA-256 checksums](SHA256SUMS): verify downloads with `sha256sum -c SHA256SUMS` after downloading both ZIPs.
- [Build manifest](build-manifest.json): archive and assembly hashes, component count and validation details.

The source archive excludes compiled outputs, these release downloads, local Git metadata, game assemblies, user configuration, logs and mod backups. The installable ZIP excludes test probes and development sources. The source snapshot is the tracked source in this commit, excluding the `releases/` directory.

Latest changes include the larger drag-and-drop editor, area wireframes, Restore/Move/Light, Siphon/Mark/Teleport, Protection/Flight/Dimensional Storage, Gravity, Duration, Missile/Touch, and Dig with tiered Standard/Feather drops. Touch reaches 2 metres, allowing downward Touch + Dig beneath a standing player.

Build and core checks pass. Native-server validation is recorded in `integration/validation.txt` in the source archive. In-game rendering and multiplayer presentation remain separate checks.
