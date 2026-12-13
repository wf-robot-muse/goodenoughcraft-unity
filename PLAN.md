# GoodEnoughCraft (Unity) — Plan

Engine: Unity 6000.3.30f1 (6.3 LTS), URP · Platforms: Windows, Android (Fire HD 10), WebGL, Linux · Repo: wf-robot-muse/goodenoughcraft-unity
Review mode: human-only (default) · App ID: com.wf.robot.muse.goodenoughcraftunity
Port of the Godot original (wf-robot-muse/goodenoughcraft, v0.2.6). Version line starts at v0.1.0.

## Vision (Loop 1)

- Core loop: first-person voxel sandbox — explore · mine · place · build. Creative-style, unlimited blocks.
- Session length: open-ended sandbox sessions (same as Godot original).
- Dimension/look: 3D, textured blocks, saturated block-built title logo against fog (parity with Godot v0.2.6).
- Scope ceiling: full Godot v0.2.6 parity — 3 biomes (plains/desert/snow), caves, ores, water/swimming, trees/cacti, 17 block types, 10-slot hotbar, Minecraft-style mining (crack progression, per-material bare-hand times, hand swing, particles, per-material sounds, block pop-out), profiles/worlds/save slots with export/import + sync folder, categorized Settings (Interface, Controls, Audio & Music, Gameplay, Profile & Data) with high-contrast theme, remappable keyboard/mouse/gamepad, Minecraft-style touch controls (tap place / hold mine / drag look / joystick sprint) with left-handed mirror and auto-jump, flashlight, optional day/night cycle (off by default), 3 procedural music styles + My Music (mp3/ogg/wav) + Off.
- Out of scope: importing Godot saves/profiles (fresh saves), survival/inventory, multiplayer, iOS/macOS (initially). Survival and multiplayer stay future phases, as on the Godot line.
- Monetization: none.
- Technical note: Unity has no Voxel Tools equivalent; chunk meshing/streaming is custom C#. Loop 2 proves it before art/shell work.

## Status

| Loop | State | Gate evidence | Signoff |
|---|---|---|---|
| 1 Vision | signed off | Vision draft presented 2026-12-12; repo created, CI #1 all green (test/Linux/Windows/WebGL/Android, run 49061295980), WebGL live at https://wf-robot-muse.github.io/goodenoughcraft-unity/ (Pages run 49065792641) | Wade, 2026-12-12: "Approve the vision as written — create the repo" |
| 2 Graybox Feel | signed off | Graybox built (350b731 + review fixes a471ab9); EditMode 10/10 local; Unity CI #3 all green (run 49075421976: test/Linux/Windows/WebGL/Android); WebGL Pages deploy succeeded (run 49080285189, https://github.com/wf-robot-muse/goodenoughcraft-unity/actions/runs/49080285189); live URL https://wf-robot-muse.github.io/goodenoughcraft-unity/ verified 2026-12-13 serving the Loop 2 graybox (click-to-play HUD, hotbar, voxel terrain), not the foundation placeholder | Wade, 2026-12-13: "Loop 2 signed off — start Loop 3" |
| 3 Content + Game Shell | awaiting signoff | Built 2026-12-13 (10b1965) + code-review fix batch f9e4032 (flashlight/day-night shader globals, corrupt-file quarantine, touch/device-switch fixes, modal dialogs, rebind capture, import hardening, dead gamepad defaults fixed); EditMode 30/30 local, Linux build + headless smoke to title clean; Unity CI #4 all green (10b1965, run 49115943532, https://github.com/wf-robot-muse/goodenoughcraft-unity/actions/runs/49115943532) and CI #5 all green (f9e4032, run 49122605518, https://github.com/wf-robot-muse/goodenoughcraft-unity/actions/runs/49122605518: test/Linux/Windows/WebGL/Android); WebGL Pages #3 deploy succeeded (run 49128949008, https://github.com/wf-robot-muse/goodenoughcraft-unity/actions/runs/49128949008); live URL https://wf-robot-muse.github.io/goodenoughcraft-unity/ verified 2026-12-13 serving the Loop 3 shell (title front Start/Settings over preview world; Start opens Home with Continue Player / World / slot1), not Loop 2 click-to-play | |
| 4 Visuals | not started | | |
| 5 Juice + Audio | not started | | |
| 6 Broken-Check + Handoff | not started | | |

States: not started · in progress · awaiting signoff · signed off · skipped (reason required).

## Human-path items (Wade's call, never bot-certified)

- Control feel: Loop 2 signed off by Wade 2026-12-13; Loop 3 shell/gamepad/touch feel needs Wade's hands at gate
- Readability: Loop 3 menus/settings/HUD need Wade's eyes at gate
- Felt difficulty/pacing: n/a creative sandbox; mining times are parity values
- Fun: not yet testable

## Change list (collect first; build on Wade's confirmation)

(none yet)

## Open questions

- Android signing keystore for the Unity build (new keystore vs reuse Godot one; package ID differs, so installs side-by-side either way) — Wade decides before first Android release build.
- Windows code-signing: standing self-signed cert pattern applies when Windows builds are released — Robot wires per GoodEnoughCraft pattern.

## Decisions

- 2026-12-12 — Engine: Unity (Wade invoked the gamedev skillset and chose Unity for the port; Godot original continues to exist).
- 2026-12-12 — Repo: new public wf-robot-muse/goodenoughcraft-unity on the unity-foundation base; dedicated deploy key; app ID com.wf.robot.muse.goodenoughcraftunity; v0.1.0 start.
- 2026-12-12 — Platforms: Windows, Android (Fire HD 10), WebGL, Linux. iOS/macOS out initially.
- 2026-12-12 — No Godot save import; fresh saves.

## Signoff log

- 2026-12-12 — Loop 1 Vision: Wade approved as written ("Approve the vision as written — create the repo").
- 2026-12-13 — Loop 2 Graybox Feel: Wade signed off ("Loop 2 signed off — start Loop 3").

## Known issues / deferred

- Auto-jump setting now genuinely controls one-block step-up (Godot parity: default on for touch, off for desktop). Loop 2 graybox always auto-stepped on desktop; Wade to confirm at Loop 3 gate or toggle Auto-jump on in Settings > Controls.
- Portrait/narrow windows: fixed-width shell panels can clip; landscape assumed. Revisit in Loop 4 visuals.
- Desktop/Android profile import and My Music are path entry, not native pickers; sync folder unavailable on WebGL; audio settings stored, playback Loop 5.
