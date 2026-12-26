# Name Tag Hang Guard 1.0.0

Client-only workaround for the observed Vintage Story 1.22.7 / The Basics 5.9.0
name-tag LOS hang: a 104,412-block ray caused a cubic vanilla entity search.

Drop the ZIP into your client Mods folder and restart the game. No server changes
or extra downloaded dependencies required; uses the game's Harmony library.
Does nothing without The Basics. `.nametagguard` reports activation and block count.

Rejects name-tag targets in another dimension, invalid positions, or farther than
128 blocks (3D distance). Within name-tag checks it also bounds every actual LOS
ray, including eye/body sample points. Rejection hides that name tag rather than
bypassing wall occlusion. Nearby LOS, chat hearing, trains, and other raycasts are
unchanged. Servers configured for name tags beyond 128 blocks will have those
far tags hidden while LOS checking is enabled. No on-screen HUD.

Logs activation and rate-limited rejected checks (count, thread, entity ID; no
player names/coordinates). Unsupported upstream signatures log an explicit error
and remain inactive. Check status after updating The Basics. Disable/remove this
ZIP after an upstream fix is verified; no save data or configuration is modified.

This bounds the confirmed hang path, not the still-unknown producer of the distant
entity. It cannot rescue a client already stuck in a scan or fix unrelated hangs.
Build/regression tests are not an in-game multiplayer test.

The affected player reports no further lockups after installing this build.
That is encouraging field feedback, not proof that every possible hang is fixed.

## Download

[Download Name Tag Hang Guard 1.0.0](https://github.com/ProsperCraft/NameTagHangGuard/releases/download/v1.0.0/nametaghangguard_1.0.0.zip)

Use the mod ZIP above, not GitHub's source-code ZIP. Install on each affected
client, not the server. Keep only one version in Mods.

## Building and tests

Requires .NET 10 SDK and a legally installed Vintage Story 1.22.7. Set
`VINTAGE_STORY` to the game installation directory, then run:

```sh
dotnet publish -c Release
dotnet run --project tests/GuardTests.csproj -c Release -- /absolute/path/to/thebasics.dll
```

Extract `thebasics.dll` from The Basics 5.9.0 for the regression suite. Game and
third-party assemblies are not redistributed. Tests patch the actual The Basics
methods with Harmony, using a mocked world so no real enormous scan runs.

The release ZIP was rebuilt without debug symbols on September 23, 2026 to remove
an embedded local build path. Runtime code and mod version are unchanged; the
regression suite was rerun. Its checksum differs from the original September 19
build. No account settings, game logs, saves or crash dumps are distributed.

**For the Vintage Story developers** — Anego Studios and the original game authors may [reuse any of our own code in the game](UPSTREAM-PERMISSION.md), including in commercial releases.
