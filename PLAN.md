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
| 3 Content + Game Shell | signed off | Built 2026-12-13 (10b1965) + code-review fix batch f9e4032 (flashlight/day-night shader globals, corrupt-file quarantine, touch/device-switch fixes, modal dialogs, rebind capture, import hardening, dead gamepad defaults fixed); EditMode 30/30 local, Linux build + headless smoke to title clean; Unity CI #4 all green (10b1965, run 49115943532, https://github.com/wf-robot-muse/goodenoughcraft-unity/actions/runs/49115943532) and CI #5 all green (f9e4032, run 49122605518, https://github.com/wf-robot-muse/goodenoughcraft-unity/actions/runs/49122605518: test/Linux/Windows/WebGL/Android); WebGL Pages #3 deploy succeeded (run 49128949008, https://github.com/wf-robot-muse/goodenoughcraft-unity/actions/runs/49128949008); live URL https://wf-robot-muse.github.io/goodenoughcraft-unity/ verified 2026-12-13 serving the Loop 3 shell (title front Start/Settings over preview world; Start opens Home with Continue Player / World / slot1), not Loop 2 click-to-play; fix rounds 1-4 (a327e2a, b151341, 383b265, 4617442) | Wade, 2026-12-13 21:42 CT: "Better." then "Loop 3 signed off — start Loop 4" |
| 4 Visuals | signed off | URP lit voxel shader (cascaded soft sun shadows, hemisphere ambient, flashlight cone, water glint/fresnel, ore emissive, leaves cutout, glass transparency), gradient sky+sun disc+stars, ACES+grade+bloom+vignette, SSAO, per-form-factor quality tiers + Settings toggles, block-built logo. EditMode 45/45; harness 844x390 full pass (20 shots inspected, E2E save/quit/continue, class-wide button/selection audits) + 1280x720 front/noon/settings inspected (software-render timeout in touch proof at high tier). Snow noon still bright (snow biome) but textured/shadowed. | |
| 5 Juice + Audio | signed off | Built 2026-12-15 (see Loop 5 record below) | |
| 6 Broken-Check + Handoff | signed off | Broken-check 9 findings fixed (cc6bc6b); decisions a-f implemented (445518c); signing on runner job (e5977f1); CI 50196879842 green incl. signing proof (Windows AF:FA:...:62:B3, Android 7A:C9:...:EB:75); Pages 50205719417 live | Wade, 2026-12-18: "Loop 6 signed off — tag and publish v0.1.0" |

States: not started · in progress · awaiting signoff · signed off · skipped (reason required).

## Human-path items (Wade's call, never bot-certified)

- Control feel: Loop 2 signed off by Wade 2026-12-13; Loop 3 shell/gamepad/touch feel needs Wade's hands at gate
- Readability: Loop 3 menus/settings/HUD need Wade's eyes at gate
- Felt difficulty/pacing: n/a creative sandbox; mining times are parity values
- Fun: not yet testable

## Change list (collect first; build on Wade's confirmation)

Loop 3 gate FAILED — Wade's feedback verbatim (2026-12-13): "1. Poor. Bad formatting. Missing text. 2. No. 3. Not really. 4. Keep the default. 5. Not really. Flying physics is poor. 6. Formatting is bad. Additions: overall physics and shading and textures are very poor. Buttons don't engage correctly. Digging and placing blocks is clunky. This needs to be fixed."

1. Title/profile flow poor, bad formatting, missing text — fix UI layout/text at all resolutions, screenshot-verified — confirmed (fix round)
2. Settings not findable/legible — fix — confirmed
3. Pause/save confidence lacking — visible save confirmation, clearer Continue — confirmed
4. Auto-jump default: KEEP (desktop off, touch on) — no change
5. Day/night + flashlight + caves not working as expected; flying physics poor — fix — confirmed
6. Green bar on Home = bad formatting — identify and fix — confirmed
7. Overall physics, shading, textures very poor — textures pulled forward from Loop 4 (procedural atlas), shading + physics overhaul — confirmed
8. Buttons don't engage correctly — audit raycast blockers, first-click reliability, visible states — confirmed
9. Digging/placing clunky — responsiveness/feedback fix — confirmed

Fix round built 2026-12-13 (awaiting Wade re-test; Loop 4 NOT started).
Root causes found by before/after screenshots at 1920x1080, 1280x720,
720x1280 portrait, 1024x600 (ScreenshotHarness, -gec-shots):
- UI columns double-counted width (stretch anchors + sizeDelta), so
  every panel's content overflowed and text clipped off-panel — the
  "missing text"; the green bar was the Play button with its label
  pushed off-panel. Button tint was squared (image colour x
  ColorBlock) = near-black buttons. Fixed layout factory, responsive
  panels, auto-height dialogs, visible scrollbar, raycast audit
  (labels/toast no longer block), click proof Start->Home logged.
- Day/night + flashlight never applied: shader globals were declared
  in Properties, so material copies shadowed SetGlobal values (night
  terrain pixel-identical to noon). Removed from Properties; night
  and flashlight cone verified in screenshots.
- Textures pulled forward: Godot procedural atlas (tools/make_atlas.py)
  in Resources, per-face tiles, point filtering, atlas hotbar +
  held-block viewmodel with swing; directional shade x per-vertex AO
  in mesher (quad-flip), double diffuse removed.
- Physics: fly/walk/swim acceleration+damping (frame-rate independent),
  normalized diagonals, no step-snap while flying, jump buffer+coyote,
  sprint FOV kick, wall-velocity kill. Auto-jump default unchanged.
- Digging/placing: 10-stage procedural crack overlay, place repeat
  0.22s, thicker outline, interactor update order after player.
- Pause/save: Continue shows profile/world/slot + last saved time;
  Save now toast names the session; "Save & quit to title".
- Streaming: time-budgeted chunk builds (6ms/frame) + block-lookup
  cache. Headless frame times are Xvfb software rendering (no GPU),
  not representative of WebGL on real hardware.
- EditMode 32/32 (30 + atlas UV + AO tests); Linux build + screenshot
  runs exit 0 at all four resolutions.

Loop 3 re-test (Wade, 2026-12-13, fix-round build live): "1. Better 2. Better 3. Works 4. It does auto jump by default but the setting isn't selected to show that. 5. Fly feature doesn't change elevation correctly. Fly button doesn't enable and disable correctly. Down button doesn't work. Jump button doesn't work. 6. What green bar? 7. Better. Not where I want it to be. 8. Buttons need to be tested. Not working well overall. 9. Better. Extra: block bar at bottom during gameplay is way too small. I can't tell what my current selection is. Note changes and fixes."

Fix round 2 list (recorded 2026-12-13; build on Wade's confirmation):
1. Auto-jump behaves ON by default but the Settings toggle does not show it selected — setting display/state mismatch; make toggle reflect actual behavior (touch default on must show on).
2. Fly does not change elevation correctly (touch controls).
3. FLY button does not enable/disable correctly (toggle state unreliable).
4. DOWN button does not work.
5. JUMP button does not work.
6. Buttons overall not working well — full button audit with interaction proof for every button (menu + touch HUD), not just Start.
7. Hotbar (block bar) during gameplay way too small; current selection not identifiable — enlarge, clear selection highlight, screenshot-verified at phone/tablet/desktop sizes.
8. Render: better, not where Wade wants it — Loop 4 criterion stands (noticeably better than Godot); no change to Loop 4 timing.
Resolved at re-test: 1 formatting better, 2 settings better, 3 save works, 6 green bar gone, 9 digging/placing better.

Fix round 2 built 2026-12-13 (Wade confirmed; awaiting re-test; Loop 4 NOT started).
Root causes (Wade tests from iOS touch):
- Touch targets shrank on phones: touch scale floor 0.6 made FLY/LAMP ~36px,
  JUMP ~58px, hotbar slots ~31px; menu canvas scaler (1280x720 reference)
  shrank menu buttons to ~31px. Buttons read as dead because fingers missed.
- Held state (JUMP/DOWN) only registered on Moved/Stationary phases, not
  from Began; one-frame press flags (FLY/LAMP/pause/hotbar/place) were
  cleared by the producer and raced reader Update order.
- Auto-jump toggle read TouchState.Active, which is false while Settings
  is open, so it showed OFF while touch play used the ON default.
Fixes: latched press counters consumed by readers; held state tracked by
touch id Began->Ended; phone-sized targets (JUMP 86px, FLY/LAMP 65px at
844x390, expanded hit rects, pressed highlight, FLY ON/OFF indicator,
JUMP reads UP while flying); menu canvas scale floor (buttons >=45px on
phone, audited every button down/up through EventSystem); hotbar slots
76px landscape / 70px portrait two-row, raised yellow selection frame,
block-name pill; single TouchDefaultForAutoJump predicate shared by
player + Settings toggle/summary, toggles show ON/OFF text.
Evidence: EditMode 38/38 (6 new touch tests); harness interaction proof
at 844x390, 390x844, 1280x720: FLY toggles on/off/on, UP held raises
elevation, DOWN held lowers it, multi-touch joystick+JUMP, hotbar tap
selects, LAMP toggles; menu button audit all screens (min height 45px
phone); screenshots inspected (touch HUD, hotbar, settings, home).
Headless frame times are software rendering, not device performance.

Loop 3 fix round 2 re-test (Wade, 2026-12-13, iOS phone browser): "1 and 2 formatting is bad and text is too small to read on the phone in the browser. 5. Flying is better but I want the right hand direction control to point the flying direction. Not just the fly up and down button. 6. What is the green bar? 7. Better. Weird highlighting of certain blocks that are dug and placed. Fix it. 8. Lamp button is not working. All buttons and selections need to be tested. 9. Digging is good. Placing needs to mimic closely how Minecraft game works. Same for digging. 10. Hot bar still too small."

Fix round 3 list (recorded 2026-12-13; build on Wade's confirmation):
1. Phone-browser formatting bad, text too small to read (title/settings/menus on iPhone) — phone-first type scale/layout, screenshot-verified at iPhone sizes portrait+landscape.
2. Fly direction follows look direction (right-hand direction control points the flying direction, incl. pitch) — not only UP/DOWN buttons. UP/DOWN remain as vertical trim.
3. Green bar: explained to Wade (was the Play button with label clipped off-panel in the first Loop 3 build; gone since fix round 1) — drop from questionnaire.
4. Weird highlighting on certain dug/placed blocks — diagnose (outline/AO/crack/shader) and fix; screenshot evidence.
5. LAMP button not working on iOS; ALL buttons and selections need testing — full audit again incl. lamp effect visible, selections (hotbar/profile/world/settings toggles/sliders).
6. Placing (and digging) mimic Minecraft closely — touch semantics: tap place / hold dig against crosshair target, placement against face, repeat behavior; compare Godot/Minecraft reference and state deltas fixed.
7. Hotbar still too small on phone — enlarge further for phone browser; selection clarity.
Carried findings from live verification: Home Back button partly cut off at some window size; snow near blown-out white (Loop 4 tonemapping, note only).

Fix round 3 built 2026-12-13 (Wade confirmed; awaiting re-test; Loop 4 NOT started).
Root causes / fixes:
- Phone text: canvas scale floor 0.75 rendered 20-unit text at ~15px.
  Scale now keyed to short side, 0.95 floor (~19px body, ~57px buttons
  on 390px phone); narrow rows stack (sliders, manage profile name),
  button labels shrink-to-fit + auto-height for wrapped lines, titles
  shrink on narrow. Screenshot-inspected 390x844/844x390/1280x720.
- Fly follows look pitch (FlyWish: forward = camera forward incl.
  pitch, strafe horizontal; UP/DOWN vertical trim; desktop W too).
  Harness proof: pitch +45 forward y 47.9->28.1, pitch -45 y 34.1->83.0.
- Weird highlighting: touch-auto target marking was a translucent
  white cube (alpha 0.28) whitening the whole targeted block; auto is
  now Minecraft-style outline only, explicit highlight alpha 0.08.
  AO corners softened 0.42->0.55 floor; crack overlay scale 1.012.
- LAMP: no ON indicator and subtle daylight effect read as dead.
  LAMP ON green indicator like FLY, flashlight intensity 1.6->2.2.
  Audit extended: every toggle clicked twice + every slider
  nudged/restored through EventSystem, logged; all menu/touch
  buttons audited; lamp on/off proof logged.
- Minecraft dig/place deltas fixed: mine hold threshold 0.28->0.18s
  (cracking starts promptly), every tap places (chain-tap count
  fully consumed, was one/frame), desktop place immediate on press
  edge then 0.22s repeat. Tap=place at tap point / hold=dig under
  finger / crack stages / face placement / no place inside player
  already matched Godot/Minecraft.
- Hotbar near-maximum fit: 82px slots 844 landscape, 73px portrait
  two-row, 3px gaps, yellow selection + name pill.
Evidence: EditMode 40/40 (fly pitch, phone text/hotbar tests);
Linux build clean; harness screenshots + interaction proof at
390x844/844x390/1280x720 inspected. Headless frame times are
software rendering, not device performance; iOS feel/readability
needs Wade's hands. Snow blown-white remains Loop 4.

Loop 3 fix round 3 re-test (Wade, 2026-12-13): "1/2. Doesn't have to formatted to just meet the phone. It needs to match all platforms accordingly. 7. Is still clunky. Liked the old highlight look but how this currently operates. 8. Button selection isn't working correctly. Lamp and fly selections flicker when trying to press them. 9. Is still clunky. 10. Hot bar is still small so is text overlay."

Fix round 4 list (recorded 2026-12-13; build on Wade's confirmation):
1. Formatting must match ALL platforms accordingly (responsive per platform/form factor), not just meet the phone — verify phone portrait/landscape, tablet, desktop; no platform compromised for another.
2. Item 7 still clunky; Wade liked the OLD highlight look — restore that appearance while keeping current targeting operation (interpretation to confirm in packet; record his words verbatim above).
3. Button selection not working correctly: LAMP and FLY selections flicker when pressed — diagnose touch press flicker (repeated toggle/highlight oscillation), fix, proof with sustained press harness.
4. Digging/placing still clunky — deeper Minecraft-parity pass (input latency, tap/hold thresholds, targeting, feedback timing) with measured timings.
5. Hotbar still small; text overlay (block name/HUD text) also small — enlarge both on phone without breaking other platforms.

Steering (Wade, 2026-12-13 19:18-19:19 CT): "I'm still looking for basic normal functionality before moving to loop 4." "The iteration is too small. I expected the look and gameplay to be much better by now." "The function at the basic level needs to mimic the Minecraft program." Fix round 4 is therefore a substantial basic-functionality round (NOT Loop 4 render pull-forward): every basic function normal/reliable on phone/tablet/desktop, Minecraft-mimic standard (movement/jump/sprint/fly incl. look-directed + double-tap jump toggle, dig hold/crack/break times, place tap/face/repeat, hotbar, touch layout, target outline/highlight), end-to-end session proof in harness, basic-functionality checklist + Minecraft-parity table in gate packet. Class-wide UI audit directive (Wade, 2026-12-13 19:20 CT): "When there is an interface change such as a button, I need all UI components in that object class to be thoroughly tested for the same issues that necessitated the original fix request." Applied: flicker fix tested on every button; hotbar/text size on all HUD text/selection; formatting on all panels/text; class-wide audit results in gate packet.

Fix round 4 built 2026-12-13 (basic-functionality round; awaiting Wade re-test; Loop 4 NOT started):
- Root causes: canvas scale short-side/540 gave phone 19px body but tablet/desktop 30-32px (oversized there, smallest where fingers are); touch scale phone 0.9 vs tablet/desktop 1.47-1.5; LAMP/FLY flicker = re-reported Began phases for held touches re-incrementing press counters (toggle flips per frame) — dedupe by tracked touch id; dig/place dead times (break delay 0.25s, place repeat 0.22s, mine-hold threshold 0.18s); hotbar width-capped with 3px gaps, name pill 20px.
- Fixes: form-factor scales phone 1.05/tablet 1.15/desktop 1.25 (body 21/23/25px, buttons 63/69/75px; touch JUMP 96/110/120px); old highlight look restored (fill alpha 0.16 + outline, was whitening 0.28 then outline-only); double-tap JUMP/Space fly toggle (Minecraft creative) alongside FLY button; break delay 0.05s, place repeat 0.18s, mine threshold 0.12s; hotbar edge-to-edge (phone 76 portrait/84 landscape, tablet/desktop 100px), name pill 27px, toast 24px; title wrap + LAMP label clip + portrait DOWN-behind-pill found in screenshot inspection and fixed.
- Evidence: EditMode 44/44; Linux build clean; harness at 390x844/844x390/1180x820/1920x1080/1280x720 (90 screenshots inspected): flicker sustained-60 pressDelta=1 both FLY/LAMP all sizes; class-wide audit per size = 80 menu buttons, 13 touch/hotbar class checks, toggles/sliders; E2E pause->resume->save ok->quit Home->continue same session/position all sizes. Headless frame times software rendering, not device performance; iOS feel/readability needs Wade's hands.

Loop 4 gate re-test (Wade, 2026-12-14): "1. Better but could still improve with smoother movement. 2. Not really natural. 3. Better, but why 'a voxel sandbox' on the main menu. 4. Could be better. 5. Buttons better. Digging and placing still clunky and also confined to a small portion of the screen. I don't like this. I want the digging and placing to mimic as closely as possible to how Minecraft does it. Watch videos of gameplay if necessary to figure it out."

Loop 4 fix round list (recorded 2026-12-14; build on Wade's confirmation):
1. Smoother movement (frame pacing, interpolation, input smoothing, streaming hitch reduction).
2. Lighting not really natural — retune sun/ambient/sky/tonemapping toward natural; screenshot evidence noon/dawn/dusk/night.
3. Remove/replace "a voxel sandbox" subtitle on main menu (Wade questioned it).
4. Phone performance could be better — profile/optimize, quality tier defaults.
5. Digging/placing still clunky AND confined to a small portion of the screen — research Minecraft mobile gameplay (videos/docs: touch dig/place anywhere on screen vs crosshair, split controls, tap/hold semantics, block targeting highlight, placement) and mimic as closely as possible. Buttons better (no regression; class-wide audit).

Loop 4 fix round built 2026-12-14 (Wade confirmed; awaiting re-test, Loop 5 NOT started).
Minecraft touch research (sources: Minecraft Education touch controls
https://edusupport.minecraft.net/hc/en-us/articles/360055370012-Touch-Controls-for-Minecraft-Education ;
Bedrock updated touch controls feedback
https://feedback.minecraft.net/hc/en-us/community/posts/4681918652045-Updated-Touch-Controls-Feedback-Bedrock-Beta ;
Pocket Edition wiki https://minecraft.wiki/w/Pocket ): Bedrock "Joystick & tap to
interact" is the default touch model — tap target location = place/use, tap and
hold target = mine, drag = look, double-tap jump = fly. Actions happen wherever
the screen is tapped (full-screen targeting at the finger); split/crosshair mode
is the optional alternative (center crosshair + action buttons). Our bug: the
joystick claimed the whole left 42% of the screen, confining dig/place to the
right side — exactly Wade's report.
Fixes: joystick claim zone is now the bottom-corner thumb area only; every other
touch is look/tap-place/hold-mine at the finger (incl. upper-left), highlight
shows under the finger from touch-down, tap-place tolerance window 0.28s,
drag-look threshold 14px. Smoother movement: 60fps cap + vsync frame pacing,
camera look smoothing (exp damp), chunk build budget 6->4ms/max 4 per frame.
Lighting natural retune: noon sun 1.30->1.05, warmer-neutral sun color, brighter
neutral hemisphere ambient, less saturated sky/dusk, grade contrast 8->4,
saturation 12->6, exposure -0.05, bloom 0.28->0.18, vignette 0.16->0.10,
shadow strength 0.92->0.85. "A voxel sandbox" subtitle removed. Phone perf:
balanced tier renderScale 0.95->0.85, MSAA 2->1, shadow distance 80->70;
low renderScale 0.75. EditMode 46/46 (new full-screen dig/place zone test).

REGRESSION 2026-12-14 (Wade, live 12af796): "I can't move or pan at all now. This is a major problem. Stop introducing bugs."
Root cause: Loop 4 fix camera-smoothing blend was inserted into
PlayerController.RestoreState instead of Update — look input accumulated into
_targetYaw/_targetPitch but _yaw/_pitch never followed, so pan was dead on
every input path (touch/mouse/gamepad). Harness proof missed it because it
asserted axes/state, never actual yaw/position change from look drag.
Contributing: joystick claim zone shrunk to 120px tall was too small in
portrait (natural thumb start became look/mine, movement never engaged).
Second pan bug found by harness GEC-MOVEPAN (yaw unchanged): hold-to-mine
engaged at 0.12s before a slow/low-fps drag crossed the 14px threshold,
and _lookMining blocked look-dragging forever. Drag now cancels mining.
Fix: SmoothLook step runs every frame in Update; joystick zone reaches 55%
of height; regression tests (look smoothing follows target, joystick+look
simultaneous, portrait thumb zone) + harness GEC-MOVEPAN proof asserting
real position/yaw/pitch deltas. Movement/pan correctness outranks
full-screen interact.
Evidence: EditMode 48/48; Linux build clean; harness 844x390 AND 390x844
GEC-MOVEPAN posDelta~91.8 yaw 180->211.9 pitch 35->51 (before fix:
yaw/pitch unchanged), fly/UP/DOWN/lamp/hotbar/flicker/class-audit/E2E
pause-save-quit-continue pass both orientations; screenshots inspected.
Mouse/gamepad look share the same SmoothLook target path. Headless frame
times are software rendering; iOS feel needs Wade's hands.

Loop 4 round 2 (Wade, 2026-12-14 evening): "I don't like the lower left joystick zone. I want to be able to tap or hold anywhere in my immediate vicinity in front of me to place or dig. I want the joystick controls intuitive. I still want the left joystick to be able to move my character. The right joystick doesn't have problems discerning what I'm trying to do. Placing a block should also come with a buffer like digging a block. It's too abrupt. I need more animation of actions like the Minecraft gameplay. Ask questions." Answers: 5 place buffer slightly shorter than dig buffer; 6 animations stay in Loop 5; 7 held block visible at all times, mimic Minecraft. Then: "Continue with build and deploy of agreed changes in this current loop." Design (defaults confirmed by proceed): floating joystick where thumb lands; tap=place / hold=dig / drag=move anywhere incl. lower-left (no dead zone except hotbar/buttons); small drag threshold; second-finger dig/place while moving; left-handed mirrored; place buffer slightly shorter than dig hold threshold; held block always visible. Pre-push full-test gate + unit testing at all levels (Wade 2026-12-14).

Loop 4 round 2 built 2026-12-14 (awaiting Wade re-test; Loop 5 NOT
started; animations stay Loop 5 per Wade):
1. No joystick dead zone: every non-button/hotbar touch starts
   pending — tap=place, hold still=dig, drag=floating joystick
   (move side) or look (look side), 14px drag threshold, joystick
   base+knob circles at thumb landing, rim-forward sprint,
   second-finger dig/place while moving, left-handed mirrored.
2. Place buffer 0.08s from touch-down (dig hold 0.12s; slightly
   shorter per Wade); tap still places reliably.
3. Held block always visible in game, tracks selection
   immediately, aspect-aware offset/scale. ROOT CAUSE found by
   screenshot inspection: held block local z was -0.85 (BEHIND
   camera, +Z is forward) — it had never rendered; also off-screen
   in portrait at old x. Fixed + regression test (z>0, frustum).
Evidence (pre-push full-test gate): EditMode 55/55 (7 new:
tap/hold/drag state machine, place-buffer timing, joystick
vector/sprint, second-finger, left-handed mirror, held-block
frustum); Linux build clean; harness 390x844 + 844x390 full pass
20 screenshots each inspected (front/no-subtitle, touch HUD with
joystick circle + held grass block, noon), GEC-R2 lower-left
tap bufferedDelta=1 immediateDelta=0, hold mining=True (earlier
run maxProgress=0.92; later runs 0.00 as harness world edits
persisted), drag-to-joystick axes 0.86, second-finger place=1
while moving, MOVEPAN posDelta 80.88 yaw 180->211.1, class-wide
button/hotbar audit, E2E pause-save-quit-continue; 1280x720
MOVEPAN+R2 passed, harness timed out in llvmpipe software
rendering after 10 screenshots (not device performance).

Loop 4 round 2 re-test (Wade, 2026-12-15): "1. Better 2. Want the place buffer a little longer 3. The block helps but I need it a bit more opaque so I can see through it and it isn't as distracting." Interpretation to confirm: item 3 = more TRANSPARENT (see through it, less distracting). Fix list: 1 joystick/dig-place better (no change); 2 place buffer a little longer (0.08s -> ~0.10s, still shorter than dig 0.12s unless Wade says otherwise); 3 held block more transparent. Wade confirmed interpretation + build/deploy 2026-12-15 ("You are correct. More transparency for the block. Confirmed. Go forward with the next build and deploy.")

Loop 4 round 3 (built 2026-12-15): place buffer 0.08 -> 0.10s (still shorter than dig hold 0.12s); held block alpha 0.60 transparent (SrcAlpha blend, ZWrite off, renderQueue 3002 after water 3000 / highlight+crack 3001), see-through, still readable. Evidence pre-push: EditMode 56/56 (updated buffer timing test, new held-alpha test); Linux build clean; harness 844x390 + 390x844 full pass 20 screenshots each inspected before/after (held block translucent, world visible through, no sorting artifacts), GEC-R2 lower-left tap immediateDelta=0 bufferedDelta=1, hold mining, drag-to-joystick, second-finger place, heldblock alpha=0.6, MOVEPAN posDelta 80.88 yaw 180->211.1, class-wide audit, E2E pause-save-quit-continue; 1280x720 MOVEPAN+R2+alpha passed, 10 screenshots, harness timed out in llvmpipe software rendering (not device performance).

Loop 4 SIGNED OFF (Wade, 2026-12-15): "Loop 4 signed off — start Loop 5." Loop 5 Juice + Audio started same day.

Loop 5 Juice + Audio built 2026-12-15 (awaiting Wade gate; Loop 6 NOT started):
- Juice: held-block swing polish (0.28s mining chop with hit tick at landing, 0.22s place one-shot, walk bob, alpha 0.60 preserved), crack stages + highlight pulse while mining, pooled block-colored burst particles (break 26 / hit 4 / place 5), block pop-out mini-cube on break, place settle ghost (1.12->1.0, 0.16s), landing dip + dust, splash droplets, screen fade-in + non-blocking fade-through-black on play/pause/quit, button press scale punch on every shell button (class-wide audit pressFx=count).
- Audio (all procedural synthesis, no assets, deterministic seeds): per-material hit/break/place/step for earth/sand/stone/wood/plant/glass (Godot MATERIAL_FAMILIES parity), splash, UI click, pop; 3 music loops Meadow Light / Deep Pines / Open Shore (Godot style keys/labels, seamless wrapped tails, shore wave wash) + My Music playlist (mp3/ogg/wav path entry, desktop/Android file load, playlist advance; WebGL cannot read local files -> Meadow Light fallback stated in Settings) + Off; music/SFX volume + mute toggles live-applied; audio unlock on first interaction (WebGL/iOS autoplay); app-pause pauses music. Settings Audio page shows now-playing state.
- Evidence pre-push: EditMode 65/65 (9 new Loop5Tests: families, SFX determinism/bounds/family difference, music determinism/distinct/seamless, mute wiring + hook counters, My Music extension validation, ring pool, swing curve, juice counters); Linux build clean; harness 844x390 (23 shots, exit 0) + 390x844 full pass (MOVEPAN/R2/E2E pause-save-quit-continue regression green, GEC-AUDIO Meadow Light playing starts=1, GEC-JUICE swingPhase=0.50 heldAlpha=0.6 particles active=40, GEC-MINE sfxDelta=4 burstDelta=3 lastSfx=pop_earth, GEC-PLACE lastSfx=place_earth sfxDelta=1 settleDelta=1, settings-audio toggles=2 sliders=2 pressFx=7/7); 1280x720 desktop partial (13 shots, MOVEPAN/AUDIO/JUICE logged, then llvmpipe 1fps timeout in touch proof — software rendering, as prior rounds); screenshots inspected (front, swing, particles/pop/settle, transition fade, settings-audio, placed, both phone orientations + desktop). Screenshot inspection caught and fixed: manual-Emit particles on a stopped ParticleSystem never rendered (now Play() in Init). Headless cannot hear audio and frame times are software rendering; feel/audio quality/phone performance are Wade's call.

Loop 5 gate FAILED — no audio (Wade, 2026-12-15): "I'm not hearing any sound at all. Neither music nor sfx. What is the problem? And why would you pass this without testing?" Root causes found 2026-12-15: (1) all clips were runtime AudioClip.Create + SetData, which Unity 6000.3 WebGL docs list as only partially supported (SetData only on compressed clips with Load Type Decompress on Load) — buffers silent in browser while Editor/Linux fine; (2) our "unlock" only flipped a C# flag and called Play, never resumed the browser AudioContext inside a real gesture (iOS Safari strict, incl. interrupted state); (3) GameAudio.Update polled legacy UnityEngine.Input while activeInputHandler=1 (Input System only). Process lesson: hook counters/state strings proved calls fired, not audible output; platform API-support check + output-path proof (shipped-format clip data RMS, source playing with gain, context resume on gesture) required before gate; Wade's ears remain final check. Fix: bake synth to WAV assets in Resources/Audio (browser decodeAudioData path), WebGL resume-on-gesture jslib, Input System polling, RMS/listener/playing tests + harness audio-output log.

Loop 5 audio re-test (Wade, 2026-12-15): "Problem was phone on silent. I also don't like the walking footsteps sound. I don't mind the jumping and landing sound." Fix list: remove walking footstep sounds; keep jump/landing sounds. (Silent switch was the immediate cause; baked-WAV + gesture-resume fixes remain correct hardening.)

Loop 5 item added (Wade, 2026-12-15): "My phone also got a little hot testing in both safari and chrome." Performance/thermal optimization item (both iOS browsers — WebGL GPU/CPU load): profile render scale, shadows, SSAO/post, chunk streaming/meshing, particle counts, frame cap; auto tier defaults for phone.

Loop 5 fix round built 2026-12-15 (Wade confirmed footsteps + phone heat; awaiting re-test, Loop 6 NOT started):
1. Walking footsteps removed entirely (OnStep/PlayStep deleted; landing thud step_earth, splash, dig/place, UI kept). Proof: NoFootstepHooksLandingKept test; harness GEC-STEP sfxDeltaDuringMove=0 both orientations.
2. Phone heat root cause: auto-tier detection classified landscape iPhone WebGL as desktop (device-pixel resolution fails portrait/min<600 checks) -> HIGH tier on phone (renderScale 1.0, MSAA 4, 2048 shadows x4 cascades, full SSAO, bloom). Fix: physical short-side via dpi (phone ~2.6in vs tablet/touch-desktop 5+in), pure TierFor/IsPhoneFormFactor unit-tested incl. 2556x1179@460dpi landscape.
3. Balanced (phone) trims: renderScale 0.85->0.80, shadow distance 70->60 (1024/2 cascades kept), MSAA 1 kept, SSAO downsampled kept, bloom off (ACES/grade/vignette kept), streaming budget 4ms/4 -> 2.5ms/2 chunks, particle scale 0.6 (max 384), SFX voices 12->8, streaming work lists reused (no per-frame alloc). 60fps cap kept for smoothness (30fps considered, rejected: Wade asked smoother movement; pixel/shadow/post cuts target load instead). Expected load: vs accidental HIGH, ~36% fewer shaded pixels (0.8^2) before MSAA/shadow/bloom savings; vs prior balanced ~11% fewer pixels + no bloom passes. Fact: values; opinion: heat improvement — Wade judges on device, headless frame times are software rendering.
Evidence: EditMode 70/70 (3 new); Linux build clean 0 errors; harness 844x390 + 390x844 exit 0, 23 screenshots each inspected (front/noon/settings-gameplay auto/settings-audio/touch HUD; noon visually unchanged), MOVEPAN/R2/E2E pause-save-quit-continue + button class audit pass; portrait mine/place deltas 0 = known persisted-world harness artifact, landscape mine/place SFX deltas pass.

CI recovery 2026-12-15: Unity CI run 49672324337 (90eafa9) test/Linux/Windows/WebGL green, Android failed resolving Gradle plugin com.android.application:9.1.1 — no workflow/Gradle/plugin config changed in 90eafa9 and same plugin resolved in all prior runs; judged transient repository resolution failure. Full CI retriggered via this PLAN push (re-run-failed-jobs needs signed-in browser/admin API).

Loop 5 fix re-test (Wade, 2026-12-16): "Better. One item in particular, movement is too fast and too sensitive. Both movement and panning." Item: reduce movement speed + joystick sensitivity and look/pan sensitivity (touch; check desktop mouse sensitivity parity). Current Godot-parity constants walk 6 / sprint 10 / fly 22.

BENCHMARK CHANGE (Wade, 2026-12-16): "Make it match Minecraft. Stop with the Godot parity. The benchmark is Minecraft itself." Godot parity is no longer the target for feel/constants; Minecraft behavior is. Movement/pan round: walk 4.3, sprint 5.6, fly ~11, touch pan ~0.09 deg/px, mouse default 0.09, joystick low-end curve softened.

Movement/pan Minecraft-match round (2026-12-16, verified vs Minecraft Wiki player/transportation): walk 6→4.317, sprint 10→5.612 (130%), fly 22→10.79, sprint-fly 1.6x→2x (21.58), touch pan 0.14→0.09 deg/px, mouse default 0.12→0.09 (old saves migrate unless slider-set, new mouseSensitivitySet flag), joystick curve magnitude^1.4 (rim full, sprint on raw deflection >0.92). Audit: jump 8.6→8.37 (height 1.32→1.25 blocks, Minecraft 1.2522, gravity 28 kept); swim 0.55x→0.51x (surface ~2.2); reach 8 KEPT and flagged (Java creative 5, Bedrock touch creative 11.5 — touch dig/place anywhere relies on it, Wade decides); eye height 1.62 = Minecraft; accel damp lambda 16 grounded kept (near-instant like Minecraft friction model); max fall 45 kept (Minecraft terminal ~78, lower is safer for streaming). Evidence pre-push: EditMode 76/76 (6 new MovementTests), Linux build clean, harness 844x390+390x844 exit 0, 23 screenshots each inspected, MOVEPAN posDelta 57.71/11.27 (was 80.9), yaw 180→200 pitch 35→45 (222px*0.09), settings-controls screenshot slider 0.09, button class audit pressFx=count, E2E pause/save/quit/continue pass.

Loop 5 re-test (Wade, 2026-12-17): "Better but I have a playability issue. On a touch screen in the browser for either a pad or phone, when digging a block that requires me to hold on that block, my finger will sometimes slightly move which the game registers as either moving or panning. My finger did not lift off the screen, it just registered movement. This is especially frustrating when digging a hard material block such as stone or cobblestone. Also, it takes a long time to dig hard material blocks. The movement is better as well panning, but both are still too sensitive."
Items: (1) hold-to-dig finger drift must not cancel mining into move/pan — mining hysteresis/deadzone, target lock while mining; (2) hard-block dig time too long — Minecraft creative benchmark is instant break; (3) movement + panning still too sensitive despite Minecraft speeds — lower touch pan sensitivity further, stronger joystick curve/deadzone, consider touch sensitivity slider.

Dig-drift + instant break + sensitivity round (built 2026-12-17; Wade confirmed 0.12s threshold "Let's try this, but be open to make future adjustments if necessary", sensitivity default+slider confirmed; awaiting re-test, Loop 6 NOT started):
1. Mining drift protection: once hold-to-dig engages, finger drift up to 48px (scaled) is ignored — no pan/move, mining continues; only a deliberate drag beyond 48px cancels into look/joystick. Second-finger dig while moving protected the same. Mining only engages after the finger stays within 6px for the 0.12s threshold, so a slow pan start cannot engage mining/instant-break before crossing the 14px drag threshold (harness caught this: breaks during MOVEPAN, GEC-STEP delta 10 -> 0 after fix).
2. Creative instant break (Minecraft benchmark): hold past 0.12s breaks ANY block instantly incl. stone (was 7.5s) / cobblestone (was 10s); tap still places (0.10s buffer unchanged); hold+sweep within drift radius breaks newly targeted blocks continuously, 0.05s per-block cooldown (max 20/s, no absurd tunneling); desktop hold-LMB/key and pad (one press = one block) same; crack overlay skipped (instant), burst/pop/sfx juice + swing kept.
3. Sensitivity: touch pan default 0.09 -> 0.06 deg/px; NEW Touch sensitivity slider in Settings > Controls (0.02-0.30, persisted/validated, old saves migrate to 0.06 unless slider-set; mouse slider unchanged); joystick deadzone 0.12 + curve exponent 1.4 -> 1.8 (half deflection ~0.38 -> ~0.22 speed, quarter ~0.03, rim full, sprint on raw deflection unchanged).
Evidence pre-push: EditMode 86/86 (10 new DigDriftTests: drift 20/47px keeps mining no pan/move both sides, 60px cancels to look, second-finger drift, pre-engage drag, slow-pan no-mine, instant-break decision/cooldown/bedrock/pad gate, tap places, sweep breaks 4, touch-sensitivity migration/clamp); Linux build clean; harness 844x390 + 390x844 exit 0, 23 screenshots each inspected (settings-controls Touch sensitivity 0.06 slider visible both orientations, sliders=2 class audit, buttons pressFx=count), GEC-DRIFT drift20/drift47 mining=True axes=0 lookDelta=0 both orientations, drag 70px cancels to joystick, MOVEPAN posDelta 56.38/12.60 yaw 180->193.3, GEC-STEP delta 0, landscape GEC-MINE broken sfxDelta=4 burstDelta=2 / GEC-PLACE delta=1, E2E pause/save/quit/continue pass; portrait mine/place deltas 0 = known persisted-world harness artifact. Local Unity license had lapsed, reactivated Personal. Feel/threshold/sensitivity are Wade's call — not certified. Reach 8 still open (Java creative 5 vs Bedrock touch 11.5).

Loop 5 re-test (Wade, 2026-12-17): "Digging is way too fast and way too aggressive. I'm accidentally digging more than one block at a time. I want it to be more intentional what I'm doing." Instant break + sweep overshot; needs intentional digging: longer engage threshold, one block per hold (no sweep multi-break), possibly short per-material dig times instead of instant.

Intentional digging round (Wade chose Option B 2026-12-17: short dig times, crack progress, no sweep; built, awaiting re-test, Loop 6 NOT started):
- Instant break + hold-sweep removed entirely (touch, desktop LMB/key, pad). DigSession state machine: hold (touch 0.12s stillness threshold unchanged, tap=place 0.10s buffer unchanged) digs ONE locked block; after break hold is spent until release + re-hold; release or deliberate >48px drag cancels (progress resets); drift <=48px keeps digging locked target; desktop/pad retarget restarts progress; bedrock layer (y=0) unbreakable and consumes the hold.
- Dig time table (Blocks.DigSeconds): glass 0.15s; grass/dirt/sand/leaves/snowy grass/cactus 0.25s; log/planks 0.4s; stone/cobblestone/brick/coal/iron/gold ore 0.8s; water/air unmineable. Crack overlay stages 0-9 over progress, hit ticks at dig start + every 0.28s chop (OnMineHit sfx/burst), burst/pop/sfx on break.
Evidence pre-push: EditMode 93/93 (7 net new: dig times per class, stone progress/crack stages/break, crack-stage mapping, one-per-hold sweep=0 extra + re-hold, release cancels/resets, drift locked target, desktop retarget restart, bedrock consumes hold; instant-break/sweep tests replaced); Linux build clean; harness 844x390 exit 0, 24 screenshots inspected incl mid-dig game-digging (progress 0.27, crackStage 2, maxCrackStage 7, progress ring + outline visible), GEC-DIG brokenDelta=1 sweepExtraBreaks=0, GEC-DRIFT 20/47px mining=True no pan/move, GEC-MINE sfxDelta=5 burstDelta=4, GEC-PLACE delta=1, MOVEPAN yaw 180->193.3 pitch 35->41.7, GEC-STEP delta 0, E2E pause/save/quit/continue pass, button audits pressFx=count; 390x844 exit 0, 23 screenshots inspected, drift/E2E pass, mine/place deltas 0 = known persisted-world harness artifact; 1280x720 partial 13 screenshots, MOVEPAN posDelta 21.23, then software-render timeout (not device perf). Local license lapsed, reactivated Personal. Dig feel/times are Wade's call — not certified.

Loop 5 SIGNED OFF (Wade, 2026-12-17): "Better." then "Loop 5 signed off — start Loop 6" after intentional-digging build. Loop 6 Broken-Check + Handoff started.

Loop 6 broken-check pass (2026-12-17, adversarial audit of persistence/input/bindings/audio/player; awaiting Wade gate):
FIXED (each with BrokenCheckTests regression):
1. [med] Export included quarantined .corrupt-* files that import then rejected — own export unimportable. Export now writes only import-allowlisted paths.
2. [med] Player yaw/pitch/timeOfDay Infinity (1e999 in JSON) survived load validation — now finite-checked, yaw wrapped.
3. [med] Rebind allowed one input on two actions (both fire; could strand pause) — conflicting rebinds rejected with toast; intentional Space jump/fly-up sharing exempt.
4. [low] Duplicate profile/world IDs in index files listed twice — deduped first-wins.
5. [low] Name/settings caps could split surrogate pairs (emoji at boundary) — surrogate-safe caps.
6. [low] Future-format profile import accepted blindly — version > current rejected with clear error.
7. [low] My Music: no file-size cap (multi-GB = OOM), paths with #/? broke file:// URL — 200 MB cap + proper file URI.
8. [low] On-screen keyboard Space bypassed character limit — class-wide limit check.
9. [low] Unbounded fly-up lost world/float precision — soft ceiling WorldHeight+32.
Verified already-sound (existing tests + audit): corrupt save quarantine, zip traversal/oversize caps, settings NaN/huge clamps, slot reserved-name/case handling, fall-out-of-world respawn, pause/background/quit autosave, streaming budget + chunk unload radius, particle/voice caps, fresh-install defaults.
DEFERRED — need Wade signoff: (a) Windows code-signing not wired in CI (standing self-signed cert pattern; SmartScreen warnings until wired); (b) Android uses Unity debug keystore — release keystore decision (new vs reuse Godot); (c) reach 8 vs Minecraft (Java creative 5 / Bedrock touch 11.5); (d) horizontal travel unbounded (float precision past ~100k blocks; save validation caps at 1M); (e) desktop/Android import + My Music are typed paths, not native pickers; WebGL My Music falls back to Meadow Light; (f) flashlight casts no shadow; spawn biome snow bright at noon.
Handoff prep: version 0.1.0 consistent (bundleVersion, ProfileStore.GameVersion, README); CI matrix Linux/Windows/WebGL/Android artifacts; NO release tag/publish until Wade gate signoff.
Evidence pre-push: EditMode 102/102 (9 new BrokenCheckTests); Linux build clean 0 errors; harness 844x390 exit 0, 24 screenshots inspected (front/settings-controls sliders 0.09+0.06/game-touch), MOVEPAN posDelta 12.61, DRIFT protected, DIG brokenDelta=1 sweepExtra=0, E2E pause/save/quit/continue pass; 390x844 exit 0, 23 screenshots, front inspected, DRIFT/E2E pass, dig delta 0 = known persisted-world artifact. Headless frame times software rendering, not device perf.

Loop 6 decisions (Wade, 2026-12-17): (b) Android release keystore = NEW keystore (not reuse Godot). (a) Windows signing = wire self-signed cert (CN=Wade Feltman) into CI. (c) Reach = keep 8. (d) Minecraft-style world border at +/-30,000 (striped wall, movement blocked). (e) Native file pickers for import/My Music on desktop/Android (WebGL limits remain). (f) Fix both: flashlight shadow + snow noon brightness. ALL Loop 6 deferrals decided 2026-12-17; implement a,b,d,e,f (c = keep), then release gate. to be decided individually with Wade.

Loop 6 decisions build (2026-12-17; Wade: signing like Godot, he never handles secrets — Robot adds repo secrets via signed-in browser):
- (a) Windows: encrypted PFX in signing/ (same cert CN=Wade Feltman, fingerprint AF:FA:...:B3, CODE_SIGNING_POLICY.md), CI osslsigncode + fingerprint verify, WINDOWS_CERT_PASSWORD secret.
- (b) Android: NEW keystore generated (CN=Wade Feltman, 10000-day, alias goodenoughcraft-unity, cert SHA-256 7A:C9:CB:91:65:3B:E6:C2:FA:AF:5E:A0:BF:08:E9:9C:E8:EE:17:25:FC:DC:85:73:73:2B:4C:F1:41:56:EB:75); backup outside repo ~/workspace/goodenoughcraft-unity-signing/; CI secrets ANDROID_KEYSTORE_BASE64/ALIAS/PASSWORD, BuildScript env signing, apksigner cert print. Until secrets land CI warns and debug-signs/unsigned rather than failing.
- (c) Reach kept 8 (no change).
- (d) World border +/-30,000: striped translucent wall visual near border, movement clamp walk/fly/swim, dig/place beyond rejected, respawn/teleport/save-load clamp.
- (e) Native pickers: desktop OS dialogs (PowerShell/zenity/kdialog/osascript), Android SAF ACTION_OPEN_DOCUMENT Java fragment plugin (tools/android-filepicker, jar in Assets/Plugins/Android) copying to cache; typed path fallback; WebGL unchanged. Picker device proof still needed (Fire).
- (f) Flashlight shadow-casting spotlight (URP additional-light shadow attenuation in voxel shader; high 1024/balanced 512/low off) + snow albedo darkened (208->172 base) so noon not blown.
Evidence pre-push: EditMode 107/107 (5 new Loop6DecisionsTests); Linux build clean.

Signing secrets added to repo by Robot 2026-12-17 (WINDOWS_CERT_PASSWORD, ANDROID_KEYSTORE_BASE64, ANDROID_KEY_ALIAS, ANDROID_KEY_PASSWORD) — Wade handled no secrets, same as Godot. CI retriggered to prove signing.

Signing CI fix (2026-12-17): CI 50172653539 failed — Windows signing ran inside GameCI container (no sudo/osslsigncode, exit 127), Android apksigner printed no cert (java not on PATH). Fix: signing/verify moved to a separate runner job (no container, no Unity license) downloading Windows/Android artifacts; Windows osslsigncode sign + RFC3161 timestamp + fingerprint AF:FA:...:B3 assert, signed artifact re-uploaded as GoodEnoughCraft-StandaloneWindows64-signed; Android apksigner (setup-java + runner SDK) asserts cert SHA-256 7A:C9:...:EB:75, failing on debug/mismatch; absent signing secrets now hard-fail (no silent unsigned/debug). License serialization unchanged (max-parallel 1, deactivate always).

CI e5977f1 (run 50188130828) failed Android Gradle plugin 9.1.1 resolution — same transient as 2026-12-15, no Gradle config changed; signing job skipped, signing unproven. Retriggering CI.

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
- 2026-12-13 — Loop 3 gate FAILED (see change list); fix round ordered, Loop 4 not started. Auto-jump default kept per Wade.
- 2026-12-13 21:42 CT — Loop 3 SIGNED OFF after fix rounds 1-4 (Wade: "Better." / "Loop 3 signed off — start Loop 4"). Basic normal functionality mimicking Minecraft accepted as gate basis; Loop 4 Visuals started.
- 2026-12-15 — Loop 4 SIGNED OFF (Wade: "Loop 4 signed off — start Loop 5"). Loop 5 Juice + Audio started.
- 2026-12-13 — Render upgrade (cascaded soft shadows, gradient sky + sun disc, ACES tonemapping/grading, SSAO, water tint/glint) stays in Loop 4, NOT pulled forward into the Loop 3 fix round (Wade: "Leave in loop 4"). Loop 4 gate criterion: noticeably better render than the Godot app, side-by-side baseline; lighting naturalness checked at every gate.

## Known issues / deferred

- Auto-jump setting now genuinely controls one-block step-up (Godot parity: default on for touch, off for desktop). Loop 2 graybox always auto-stepped on desktop; Wade to confirm at Loop 3 gate or toggle Auto-jump on in Settings > Controls.
- Portrait/narrow windows: fixed-width shell panels can clip; landscape assumed. Revisit in Loop 4 visuals.
- Desktop/Android profile import and My Music are path entry, not native pickers; sync folder unavailable on WebGL; audio settings stored, playback Loop 5.


## v0.1.0 release (2026-12-18)

Loop 6 signed off by Wade 2026-12-18; v0.1.0 tagged and published as Latest.
Shipped: first-person creative voxel sandbox (Unity 6000.3.30f1 URP) — 3 biomes,
caves, ores, water/swimming, trees/cacti, 10-slot hotbar, intentional digging
(one locked block per hold, crack progress, per-material dig times, 48px drift
lock), Minecraft-matched movement (walk 4.317 / sprint 5.612 / fly 10.79),
touch controls (tap place / hold dig / drag look / floating joystick,
left-handed mirror, touch sensitivity slider), profiles/worlds/save slots with
export/import + sync folder, native file pickers (desktop/Android) with
typed-path fallback, categorized Settings, remappable keyboard/mouse/gamepad,
flashlight (shadow-casting, tier-gated), optional day/night (off by default),
3 procedural music styles + My Music + Off, world border at ±30,000,
reach 8. Windows EXE signed with self-signed cert CN=Wade Feltman
(fingerprint AF:FA:FC:91:08:15:72:F0:81:C9:F0:78:3A:59:59:5E:61:F4:BE:00:D8:F3:77:CA:55:82:DD:3D:52:CE:62:B3);
Android APK release-signed with new keystore (cert SHA-256
7A:C9:CB:91:65:3B:E6:C2:FA:AF:5E:A0:BF:08:E9:9C:E8:EE:17:25:FC:DC:85:73:73:2B:4C:F1:41:56:EB:75).
Live WebGL: https://wf-robot-muse.github.io/goodenoughcraft-unity/

Known issues / follow-ups:
- Android native file picker: Fire device proof pending.
- Flashlight shadow look/heat: device proof pending.
- WebGL My Music falls back to Meadow Light (browsers cannot read local files).
- WebGL import capped at 36 MB; no sync folder on WebGL.
- No Godot save/profile import (fresh saves).
- Survival/inventory, multiplayer, iOS/macOS native: out of scope initially.
- Windows self-signed cert is tamper evidence only; SmartScreen may warn.

## Round A — Minecraft feel (started 2026-12-24; questions pending, no build yet)

Wade: "Start round A following directives. Ask questions."
Scope proposed by Robot, accepted as Round A start:
1. Creative inventory/block picker (categories + search), assign blocks to hotbar.
2. Pick-block (desktop middle-click; touch method to decide).
3. Sneak/crouch with edge protection.
4. Third-person camera toggle.
5. Block-placement orientation/repeat behavior closer to Minecraft.
6. Coordinates, seed display, and time controls (weather does not exist yet).
Locked defaults not relitigated: intentional one-block digging (no instant-break/sweep), reach 8, touch pan default 0.06 with slider, auto-jump desktop off / touch on, left-handed mirror.
Platform reassessment (directive, new build): incumbent Unity 6000.3.30f1 URP vs Godot + Voxel Tools vs web. Fact: existing engine, CI, signing, WebGL/Android/Windows/Linux delivery all proven in Unity; switching engines would discard the custom voxel engine and repeat Loops 2-6. Opinion/recommendation: stay on Unity for Round A. Wade decides before build.
Gate: human-only; full unit testing at all levels + pre-push gate; screenshots all form factors; class-wide UI audit; live WebGL gate packet; no release/tag without Wade go.
Open questions asked 2026-12-24: platform stay/switch; inventory style + hotbar size/persistence; pick-block touch method; sneak controls/defaults; third-person views/avatar; placement repeat; coordinates/time UI placement; version target.
Round A decisions (Wade, 2026-12-24): 1 stay Unity ("Why would I not?"); 2 creative inventory categories+search; 3 keep 10-slot hotbar; 4 hotbar assignments per profile; 5 pick-block dedicated touch button + desktop middle-click; 6 Minecraft desktop defaults (Shift sneak, Ctrl/double-tap W sprint), touch hold-to-sneak button, remappable; 7 third-person back+front cycle, simple blocky avatar; 8 hold-repeat placing, digging stays intentional one-block; 9 toggleable HUD coordinates, time buttons in pause, seed display; 10 version v0.2.0. Build authorized.
Round A build (2026-12-24, v0.2.0): creative inventory (categories All/Building/Nature/Ores/Decor + capped search, assign to chosen slot, per-profile hotbarBlocks validated on load, 10 slots kept); pick-block (middle-click/pad DpadUp/touch PICK, selects existing slot or assigns); sneak (Shift desktop, touch hold SNEAK, pad East; Ctrl/double-tap-W sprint, legacy Shift-sprint bindings migrated once; sneak speed 1.31, eye 1.27, edge guard); third-person back/front cycle (F5/pad DpadDown/touch CAM, blocky avatar + held block, voxel camera pull-in, targeting from player eyes); hold-repeat placing 0.18s mouse/key/pad (digging unchanged intentional); toggleable coordinates+seed HUD (Settings > Interface), pause seed + Sunrise/Noon/Sunset/Night buttons; new touch BAG/PICK/CAM/SNEAK mirrored left-handed. Version 0.2.0 (bundleVersion, GameVersion, README verified by grep). Evidence pre-push: EditMode 122/122 (15 RoundATests); Linux build clean; harness 844x390 + 390x844 exit 0 (inventory assign Gold Ore, pick, sneak held, avatar back/front, pause Night, E2E save/quit/continue, MOVEPAN/DIG regression); 1280x720 partial 13 shots then llvmpipe timeout (known). Screenshot inspection fixes: seed HUD truncation, avatar vertex colours, SNEAK label wrap, portrait inventory row overflow, pause panel scroll. Device proof pending: touch feel/buttons, third-person/sneak feel (Wade).
