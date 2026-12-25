# GoodEnoughCraft — Unity

A first-person voxel sandbox game, ported to **Unity 6.3 LTS
(6000.3.30f1, URP)** from the Godot original
([goodenoughcraft](https://github.com/wf-robot-muse/goodenoughcraft),
Godot 4.7 + Voxel Tools). Original code, art, and audio throughout —
no assets from any other game.

App ID `com.wf.robot.muse.goodenoughcraftunity`. Current version
v0.2.0 (Round A — Minecraft feel: creative inventory with
categories/search and per-profile 10-slot hotbar assignments,
pick-block, sneak with edge protection, third-person back/front
camera with blocky avatar, hold-repeat placing, toggleable
coordinates/seed HUD, pause-menu time buttons). Target platforms: Windows, Android (Fire HD 10), WebGL,
Linux. Scope and process state live in [PLAN.md](PLAN.md) — the port
runs as six gated loops (vision, graybox feel, content + shell,
visuals, juice + audio, broken-check) with owner signoff at each
gate. Loop 1 (vision: full Godot v0.2.6 parity) was signed off
2026-12-12; Loop 2 (graybox feel) signed off 2026-12-13.

**Loop 3 (content + game shell):** title flow (Start/Settings front
screen, home card with Continue, profile chips, Play per world),
manage profiles/worlds/slots (create/rename/delete, numeric or text
seeds, no caps), versioned saves under `persistentDataPath`
(`users/<id>/worlds/<world>/slots/<slot>/` with `manifest.json`,
edits + player state, autosave 30 s / pause / quit), profile
export/import as a single `.zip` (import always lands as a new
profile; WebGL downloads/uploads via the browser, desktop/Android
use the `exports/` folder + path entry), sync folder refresh after
each save (desktop), categorized Settings (Interface, Controls,
Audio & Music, Gameplay, Profile & Data) with per-profile values,
fully remappable keyboard/mouse/gamepad bindings with
strip-protection, pause menu, gamepad menu navigation, Minecraft-
style touch controls with left-handed mirror, caves, flashlight,
swimming, and optional day/night (off by default). Placeholder
colours remain until Loop 4; audio playback arrives in Loop 5
(settings are stored now).

Unity has no equivalent of Godot's Voxel Tools, so chunk
meshing/streaming here is custom C#.

## CI

GitHub Actions, free Personal license, built on the
[unity-foundation](https://github.com/wf-robot-muse/unity-foundation)
pattern. GameCI's actions cannot activate a new Personal license (no
`.ulf` is issued anymore), so CI runs inside the GameCI editor image
and activates directly with Unity's Licensing Client:

```
Unity.Licensing.Client --activate-all --include-personal \
  --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD"
```

Required repo secrets: `UNITY_EMAIL`, `UNITY_PASSWORD` (entered by
the owner, per repo). Each job returns its seat with
`--deactivate-all` (`if: always()`); a cancelled run can still leak a
seat until it expires. The build matrix runs `max-parallel: 1` so
jobs never contend for the seat. EditMode tests gate the builds
(Linux, Windows Mono, WebGL, Android).

## Conventions

- Force Text serialization; every asset committed with its `.meta`.
- User input is untrusted: validate format/range, cap length, encode
  on output, re-validate persisted values on load.
- Batch builds go through `Assets/Editor/BuildScript.cs`
  (`-buildTarget`, `-buildOutput`); it exits non-zero on failure.
- One MonoBehaviour per .cs file, named after its class.

## License

MIT — see [LICENSE](LICENSE).
