# GoodEnoughCraft — Unity

A first-person voxel sandbox game, ported to **Unity 6.3 LTS
(6000.3.30f1, URP)** from the Godot original
([goodenoughcraft](https://github.com/wf-robot-muse/goodenoughcraft),
Godot 4.7 + Voxel Tools). Original code, art, and audio throughout —
no assets from any other game.

App ID `com.wf.robot.muse.goodenoughcraftunity`. Version line starts
at v0.1.0. Target platforms: Windows, Android (Fire HD 10), WebGL,
Linux. Scope and process state live in [PLAN.md](PLAN.md) — the port
runs as six gated loops (vision, graybox feel, content + shell,
visuals, juice + audio, broken-check) with owner signoff at each
gate. Loop 1 (vision: full Godot v0.2.6 parity) was signed off
2026-12-12.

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
