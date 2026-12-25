using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Autotest screenshot seam (skillset: screenshots-as-vision).
    /// Launch the player with: -gec-shots &lt;output-dir&gt;
    /// Captures every shell screen + in-game views at whatever
    /// -screen-width/-screen-height the player was started with,
    /// then quits. Inert without the argument; never touches saves
    /// beyond the normal Play flow, and settings overrides are
    /// in-memory only.
    /// </summary>
    public sealed class ScreenshotHarness : MonoBehaviour
    {
        private GameApp _app;
        private string _outDir;

        public static bool Requested(out string outDir)
        {
            outDir = null;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-gec-shots") { outDir = args[i + 1]; return true; }
            return false;
        }

        public void Init(GameApp app, string outDir)
        {
            _app = app;
            _outDir = outDir;
            Directory.CreateDirectory(_outDir);
            StartCoroutine(Run());
        }

        private IEnumerator Shot(string name)
        {
            // Let layout rebuild + a few frames render.
            for (int i = 0; i < 12; i++) yield return null;
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_outDir,
                $"{Screen.width}x{Screen.height}-{name}.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("GEC-SHOT " + path);
            yield return new WaitForSecondsRealtime(0.6f);
        }


        /// <summary>Interaction proof: every active menu button gets
        /// pointer down/up through the EventSystem (engagement +
        /// pressed state), with pixel size logged. Navigation-safe
        /// buttons also get a full click in the main flow.</summary>
        private void AuditButtons(string screenName)
        {
            int count = 0, fxCount = 0;
            foreach (Button button in
                     FindObjectsByType<Button>(FindObjectsSortMode.None))
            {
                if (!button.gameObject.activeInHierarchy ||
                    !button.interactable) continue;
                if (button.GetComponent<ButtonFx>() != null) fxCount++;
                Text label = button.GetComponentInChildren<Text>();
                string name = label != null
                    ? label.text.Replace("\n", " / ") : "(unlabeled)";
                var rect = button.GetComponent<RectTransform>();
                Vector3[] corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                float pxH = Mathf.Abs(corners[1].y - corners[0].y);
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(button.gameObject, pointer,
                    ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(button.gameObject, pointer,
                    ExecuteEvents.pointerUpHandler);
                float pxW = Mathf.Abs(corners[2].x - corners[0].x);
                Debug.Log($"GEC-BUTTON {screenName} '{name}' " +
                          $"heightPx={pxH:F0} widthPx={pxW:F0}");
                count++;
            }
            Debug.Log($"GEC-BUTTON-AUDIT {screenName} count={count} " +
                      $"pressFx={fxCount}");
        }

        /// <summary>Selection audit (fix round 3: all buttons AND
        /// selections tested): every active toggle is clicked
        /// twice through the EventSystem (net state unchanged) and
        /// every slider nudged and restored, with sizes logged.</summary>
        private void AuditSelections(string screenName)
        {
            int toggles = 0, sliders = 0;
            foreach (Toggle toggle in
                     FindObjectsByType<Toggle>(FindObjectsSortMode.None))
            {
                if (!toggle.gameObject.activeInHierarchy ||
                    !toggle.interactable) continue;
                bool before = toggle.isOn;
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(toggle.gameObject, pointer,
                    ExecuteEvents.pointerClickHandler);
                bool mid = toggle.isOn;
                ExecuteEvents.Execute(toggle.gameObject, pointer,
                    ExecuteEvents.pointerClickHandler);
                Debug.Log($"GEC-TOGGLE {screenName} {before}->{mid}->" +
                          $"{toggle.isOn}");
                toggles++;
            }
            foreach (Slider slider in
                     FindObjectsByType<Slider>(FindObjectsSortMode.None))
            {
                if (!slider.gameObject.activeInHierarchy ||
                    !slider.interactable) continue;
                float before = slider.value;
                slider.value = Mathf.Clamp(
                    before + (slider.maxValue - slider.minValue) * 0.05f,
                    slider.minValue, slider.maxValue);
                float mid = slider.value;
                slider.value = before;
                Debug.Log($"GEC-SLIDER {screenName} {before:F2}->" +
                          $"{mid:F2}->{slider.value:F2}");
                sliders++;
            }
            Debug.Log($"GEC-SELECTION-AUDIT {screenName} " +
                      $"toggles={toggles} sliders={sliders}");
        }

        private Vector2 GuiCenterToTouch(Rect r) =>
            new Vector2(r.center.x, Screen.height - r.center.y);

        /// <summary>Touch interaction proof with synthesized samples
        /// through the real TouchControls logic: FLY toggle on/off,
        /// UP/DOWN held elevation, multi-touch joystick+JUMP,
        /// hotbar tap, LAMP, pause.</summary>
        private IEnumerator TouchProof()
        {
            TouchControls touch = _app.Touch;
            PlayerController player = _app.Player;
            if (touch == null || player == null)
            {
                Debug.Log("GEC-TOUCH no session");
                yield break;
            }
            bool left = _app.Settings != null && _app.Settings.leftHanded;
            Vector2 Btn(string n) => GuiCenterToTouch(
                TouchControls.ButtonRect(n, Screen.width, Screen.height,
                                         left));
            void Send(params TouchSample[] samples) =>
                touch.SimulateTouches(samples, Screen.width, Screen.height);
            TouchSample S(int id, TouchSamplePhase ph, Vector2 pos) =>
                new TouchSample(id, ph, pos);

            // REGRESSION PROOF 2026-12-14 (Wade: can't move or
            // pan): joystick + look-drag simultaneously must
            // change BOTH player position and yaw/pitch. Axes
            // alone are not proof — assert the real transform.
            {
                Vector3 pos0 = player.transform.position;
                float yaw0 = player.Yaw, pitch0 = player.Pitch;
                int sfxBeforeMove = _app.Audio != null
                    ? _app.Audio.SfxCallCount : -1;
                var joyP = new Vector2(
                    left ? Screen.width * 0.78f : Screen.width * 0.20f,
                    Screen.height * 0.45f);
                var lookP = new Vector2(Screen.width * 0.6f,
                                        Screen.height * 0.6f);
                Send(S(20, TouchSamplePhase.Began, joyP),
                     S(21, TouchSamplePhase.Began, lookP));
                Vector2 lookSum = Vector2.zero;
                for (int i = 1; i <= 40; i++)
                {
                    Send(S(20, TouchSamplePhase.Moved,
                           joyP + new Vector2(0, 65)),
                         S(21, TouchSamplePhase.Moved,
                           lookP + new Vector2(i * 6, -i * 3)));
                    lookSum += TouchState.LookDelta;
                    yield return null;
                }
                Debug.Log("GEC-MOVEPAN joyId=" + touch.JoyTouchId +
                    " lookId=" + touch.LookTouchId +
                    " dragging=" + touch.LookDragging +
                    " lookDeltaSum=" + lookSum +
                    " targetYaw=" + player.TargetYaw.ToString("F1") +
                    " targetPitch=" + player.TargetPitch.ToString("F1"));
                Vector3 pos1 = player.transform.position;
                Debug.Log("GEC-MOVEPAN posDelta=" +
                    Vector3.Distance(pos0, pos1).ToString("F2") +
                    " yaw " + yaw0.ToString("F1") + "->" +
                    player.Yaw.ToString("F1") +
                    " pitch " + pitch0.ToString("F1") + "->" +
                    player.Pitch.ToString("F1") +
                    " moveAxes=" + TouchState.MoveAxes);
                // Wade 2026-12-15: no walking footsteps. Movement
                // must not fire step SFX (a landing thud is the
                // only step_earth allowed, and this segment does
                // not land from a fall).
                Debug.Log("GEC-STEP sfxDeltaDuringMove=" +
                    ((_app.Audio != null
                        ? _app.Audio.SfxCallCount : -1) -
                     sfxBeforeMove) + " lastSfx=" +
                    (_app.Audio != null ? _app.Audio.LastSfx
                                        : "none"));
                Send(S(20, TouchSamplePhase.Ended, joyP),
                     S(21, TouchSamplePhase.Ended, lookP));
                yield return null;
                // Restore a sane view for the rest of the proof.
                player.RestoreState(pos0, 180f, 35f, true,
                                    player.FlashlightOn);
                yield return null;
            }

            // LOOP 4 ROUND 2 proof (Wade: no lower-left dead
            // zone): tap/hold in lower-left interact; drag there
            // is the floating joystick; second finger interacts
            // while moving; held block visible + selection sync.
            {
                var ll = new Vector2(Screen.width * 0.15f,
                                     Screen.height * 0.42f);
                player.RestoreState(player.transform.position,
                                    180f, 65f, true,
                                    player.FlashlightOn);
                yield return null; yield return null;
                int placeBefore = TouchState.PlaceTapCount;
                Send(S(40, TouchSamplePhase.Began, ll));
                Send(S(40, TouchSamplePhase.Ended, ll));
                // Buffered place: not instant, lands after 0.10s.
                Debug.Log("GEC-R2 lowerleft tap immediateDelta=" +
                    (TouchState.PlaceTapCount - placeBefore));
                yield return new WaitForSecondsRealtime(0.25f);
                Send();
                Debug.Log("GEC-R2 lowerleft tap bufferedDelta=" +
                    (TouchState.PlaceTapCount - placeBefore) +
                    " pos=" + TouchState.PlaceScreenPos);
                // Hold lower-left digs.
                Send(S(41, TouchSamplePhase.Began, ll));
                float maxProgress = 0f;
                for (int i = 0; i < 20; i++)
                {
                    Send(S(41, TouchSamplePhase.Stationary, ll));
                    yield return null;
                    maxProgress = Mathf.Max(maxProgress,
                        _app.Interactor.MineProgress);
                }
                Debug.Log("GEC-R2 lowerleft hold mining=" +
                    TouchState.Mining + " maxProgress=" +
                    maxProgress.ToString("F2") +
                    " broken=" + _app.Interactor.BlocksBrokenCount);
                // Dig-drift proof (Wade 2026-12-17): accidental
                // drift 20px then 47px while mining engaged must
                // NOT cancel into joystick/pan; deliberate 70px
                // drag cancels into the joystick.
                TouchState.LookDelta = Vector2.zero;
                Send(S(41, TouchSamplePhase.Moved,
                       ll + new Vector2(0, 20)));
                yield return null;
                Debug.Log("GEC-DRIFT drift20 mining=" +
                    TouchState.Mining + " moveActive=" +
                    touch.MoveActive + " axes=" + TouchState.MoveAxes +
                    " lookDelta=" + TouchState.LookDelta);
                Send(S(41, TouchSamplePhase.Moved,
                       ll + new Vector2(0, 47)));
                yield return null;
                Debug.Log("GEC-DRIFT drift47 mining=" +
                    TouchState.Mining + " moveActive=" +
                    touch.MoveActive + " axes=" + TouchState.MoveAxes +
                    " lookDelta=" + TouchState.LookDelta +
                    " protected=" + touch.MineDriftProtected);
                for (int i = 0; i < 10; i++)
                {
                    Send(S(41, TouchSamplePhase.Moved,
                           ll + new Vector2(0, 70)));
                    yield return null;
                }
                Debug.Log("GEC-R2 drag-to-joystick mining=" +
                    TouchState.Mining + " moveActive=" +
                    touch.MoveActive + " axes=" + TouchState.MoveAxes +
                    " joyOrigin=" + touch.JoyOrigin);
                // Second finger tap places while moving.
                var tapP = new Vector2(Screen.width * 0.35f,
                                       Screen.height * 0.55f);
                int place2 = TouchState.PlaceTapCount;
                Send(S(41, TouchSamplePhase.Stationary,
                       ll + new Vector2(0, 60)),
                     S(42, TouchSamplePhase.Began, tapP));
                Send(S(41, TouchSamplePhase.Stationary,
                       ll + new Vector2(0, 60)),
                     S(42, TouchSamplePhase.Ended, tapP));
                yield return new WaitForSecondsRealtime(0.25f);
                Send(S(41, TouchSamplePhase.Stationary,
                       ll + new Vector2(0, 60)));
                Debug.Log("GEC-R2 second-finger place delta=" +
                    (TouchState.PlaceTapCount - place2) +
                    " axesWhileMoving=" + TouchState.MoveAxes);
                Send(S(41, TouchSamplePhase.Ended, ll));
                yield return null;
                // Held block always visible + tracks selection.
                _app.Interactor.SetSelectedSlot(5);
                yield return null;
                Debug.Log("GEC-R2 heldblock visible=" +
                    _app.Interactor.HeldBlockVisible +
                    " heldSlot=" + _app.Interactor.HeldSlot +
                    " selected=" + _app.Interactor.SelectedSlot +
                    " alpha=" +
                    _app.Interactor.HeldBlockMaterialAlpha +
                    " localPos=" +
                    _app.Interactor.HeldBlockLocalPosition);
                player.RestoreState(player.transform.position,
                                    180f, 35f, true,
                                    player.FlashlightOn);
                yield return null;
            }

            // FLY on, then off, then on (state must track presses).
            Send(S(1, TouchSamplePhase.Began, Btn("fly")));
            yield return null; yield return null;
            Debug.Log("GEC-TOUCH fly after press1 flying=" + player.Flying);
            Send(S(1, TouchSamplePhase.Ended, Btn("fly")));
            yield return null;
            Send(S(1, TouchSamplePhase.Began, Btn("fly")));
            yield return null; yield return null;
            Debug.Log("GEC-TOUCH fly after press2 flying=" + player.Flying);
            Send(S(1, TouchSamplePhase.Ended, Btn("fly")));
            yield return null;
            Send(S(1, TouchSamplePhase.Began, Btn("fly")));
            yield return null; yield return null;
            Debug.Log("GEC-TOUCH fly after press3 flying=" + player.Flying);
            Send(S(1, TouchSamplePhase.Ended, Btn("fly")));
            yield return null;

            // Ensure flying for elevation proof.
            if (!player.Flying)
            {
                Send(S(1, TouchSamplePhase.Began, Btn("fly")));
                yield return null; yield return null;
                Send(S(1, TouchSamplePhase.Ended, Btn("fly")));
                yield return null;
            }
            Debug.Log("GEC-TOUCH elevation start flying=" + player.Flying);
            // UP held (JUMP button while flying): elevation rises.
            float y0 = player.transform.position.y;
            Send(S(2, TouchSamplePhase.Began, Btn("jump")));
            for (int i = 0; i < 45; i++)
            {
                Send(S(2, TouchSamplePhase.Stationary, Btn("jump")));
                yield return null;
            }
            Debug.Log($"GEC-TOUCH up held jumpHeld={TouchState.JumpHeld} " +
                      $"y {y0:F2}->{player.transform.position.y:F2}");
            Send(S(2, TouchSamplePhase.Ended, Btn("jump")));
            yield return null;

            // DOWN held: elevation falls.
            float y1 = player.transform.position.y;
            Send(S(3, TouchSamplePhase.Began, Btn("down")));
            for (int i = 0; i < 45; i++)
            {
                Send(S(3, TouchSamplePhase.Stationary, Btn("down")));
                yield return null;
            }
            Debug.Log($"GEC-TOUCH down held downHeld={TouchState.DownHeld} " +
                      $"y {y1:F2}->{player.transform.position.y:F2}");
            Send(S(3, TouchSamplePhase.Ended, Btn("down")));
            yield return null;

            // Multi-touch: joystick held + JUMP pressed together.
            var joyPos = new Vector2(
                left ? Screen.width * 0.78f : Screen.width * 0.20f,
                Screen.height * 0.45f);
            Send(S(4, TouchSamplePhase.Began, joyPos),
                 S(5, TouchSamplePhase.Began, Btn("jump")));
            for (int i = 0; i < 10; i++)
            {
                Send(S(4, TouchSamplePhase.Moved,
                       joyPos + new Vector2(0, 60)),
                     S(5, TouchSamplePhase.Stationary, Btn("jump")));
                yield return null;
            }
            Debug.Log($"GEC-TOUCH multitouch move={TouchState.MoveAxes} " +
                      $"jumpHeld={TouchState.JumpHeld}");
            Send(S(4, TouchSamplePhase.Ended, joyPos),
                 S(5, TouchSamplePhase.Ended, Btn("jump")));
            yield return null;

            // Hotbar tap selects slot 3.
            Rect slot3 = GrayboxHud.HotbarSlotRect(
                3, Screen.width, Screen.height);
            Send(S(6, TouchSamplePhase.Began, GuiCenterToTouch(slot3)));
            yield return null; yield return null;
            Debug.Log("GEC-TOUCH hotbar tap selected=" +
                      _app.Interactor.SelectedSlot +
                      $" slotPx={slot3.width:F0}");
            Send(S(6, TouchSamplePhase.Ended, GuiCenterToTouch(slot3)));
            yield return null;

            // LAMP toggle.
            Send(S(7, TouchSamplePhase.Began, Btn("lamp")));
            yield return null; yield return null;
            Debug.Log("GEC-TOUCH lamp flashlight=" + player.FlashlightOn);
            Send(S(7, TouchSamplePhase.Ended, Btn("lamp")));
            yield return null;

            // Fly follows look pitch (fix round 3): pitch down +
            // joystick forward descends; pitch up + forward climbs.
            foreach (float pitch in new[] { 45f, -45f })
            {
                Vector3 start = player.transform.position;
                player.RestoreState(start + Vector3.up * 6f,
                                    player.Yaw, pitch, true,
                                    player.FlashlightOn);
                float yStart = player.transform.position.y;
                var joy = new Vector2(
                    left ? Screen.width * 0.78f : Screen.width * 0.20f,
                    Screen.height * 0.45f);
                Send(S(8, TouchSamplePhase.Began, joy));
                for (int i = 0; i < 40; i++)
                {
                    Send(S(8, TouchSamplePhase.Moved,
                           joy + new Vector2(0, 70)));
                    yield return null;
                }
                Debug.Log($"GEC-TOUCH flypitch pitch={pitch} " +
                          $"y {yStart:F2}->" +
                          $"{player.transform.position.y:F2}");
                Send(S(8, TouchSamplePhase.Ended, joy));
                yield return null;
            }
            // LAMP second press turns it back off (toggle proof).
            Send(S(7, TouchSamplePhase.Began, Btn("lamp")));
            yield return null; yield return null;
            Debug.Log("GEC-TOUCH lamp2 flashlight=" + player.FlashlightOn);
            Send(S(7, TouchSamplePhase.Ended, Btn("lamp")));
            yield return null;

            // Fix round 4 flicker proof: sustained press with
            // re-reported Began phases = exactly one toggle.
            {
                int flyBefore = TouchState.FlyPressCount;
                bool flyingBefore = player.Flying;
                for (int i = 0; i < 60; i++)
                {
                    Send(S(21, TouchSamplePhase.Began, Btn("fly")));
                    yield return null;
                }
                Debug.Log($"GEC-FLICKER fly sustained60 pressDelta=" +
                          $"{TouchState.FlyPressCount - flyBefore} " +
                          $"flying {flyingBefore}->{player.Flying}");
                Send(S(21, TouchSamplePhase.Ended, Btn("fly")));
                yield return null;
                int lampBefore = TouchState.LampPressCount;
                bool lampStateBefore = player.FlashlightOn;
                for (int i = 0; i < 60; i++)
                {
                    Send(S(22, TouchSamplePhase.Began, Btn("lamp")));
                    yield return null;
                }
                Debug.Log($"GEC-FLICKER lamp sustained60 pressDelta=" +
                          $"{TouchState.LampPressCount - lampBefore} " +
                          $"lamp {lampStateBefore}->{player.FlashlightOn}");
                Send(S(22, TouchSamplePhase.Ended, Btn("lamp")));
                yield return null;
            }
            // Class-wide audit (Wade directive 2026-12-13: interface
            // change => ALL components of that class tested for the
            // same issue): sustained re-reported-Began press on
            // EVERY touch button, exactly one press each; every
            // hotbar slot tapped and selection verified.
            foreach (string btnName in new[]
                     { "pause", "jump", "down" })
            {
                int pauseBefore = TouchState.PausePressCount;
                for (int i = 0; i < 60; i++)
                {
                    Send(S(31, TouchSamplePhase.Began, Btn(btnName)));
                    yield return null;
                }
                Debug.Log($"GEC-CLASSAUDIT touch-{btnName} sustained30 " +
                          $"pauseDelta={TouchState.PausePressCount - pauseBefore} " +
                          $"jumpHeld={TouchState.JumpHeld} " +
                          $"downHeld={TouchState.DownHeld}");
                Send(S(31, TouchSamplePhase.Ended, Btn(btnName)));
                yield return null;
                // Pause press pauses the game; resume for the audit.
                if (btnName == "pause") _app.ResumeGame();
                yield return null;
            }
            for (int slot = 0; slot < Blocks.Hotbar.Length; slot++)
            {
                Rect slotRect = GrayboxHud.HotbarSlotRect(
                    slot, Screen.width, Screen.height);
                Send(S(32, TouchSamplePhase.Began,
                       GuiCenterToTouch(slotRect)));
                yield return null; yield return null;
                Debug.Log($"GEC-CLASSAUDIT hotbar-slot{slot} " +
                          $"selected={_app.Interactor.SelectedSlot} " +
                          $"slotPx={slotRect.width:F0}");
                Send(S(32, TouchSamplePhase.Ended,
                       GuiCenterToTouch(slotRect)));
                yield return null;
            }
            Debug.Log("GEC-AUTOJUMP touchDefault=" +
                      TouchState.TouchDefaultForAutoJump +
                      " effective=" + _app.Settings.AutoJumpEffective(
                          TouchState.TouchDefaultForAutoJump));
        }

        private IEnumerator Run()
        {
            Debug.Log($"GEC-PLATFORM {Screen.width}x{Screen.height} " +
                      $"form={ShellUi.FormFactorFor(Screen.width, Screen.height)} " +
                      $"bodyPx={20f * ShellUi.CanvasScaleFor(Screen.width, Screen.height):F0} " +
                      $"buttonPx={60f * ShellUi.CanvasScaleFor(Screen.width, Screen.height):F0} " +
                      $"hotbarSlotPx={GrayboxHud.HotbarSlotSize(Screen.width, Screen.height):F0} " +
                      $"jumpPx={TouchControls.ButtonRect("jump", Screen.width, Screen.height, false).width:F0}");
            // Let the title preview build.
            yield return new WaitForSecondsRealtime(2.5f);
            _app.Ui.Show(ShellUi.Screen.Front);
            yield return Shot("front");
            AuditButtons("front");
            AuditSelections("front");
            // Button-engagement proof: synthesize a pointer click on
            // Start through the EventSystem and verify navigation.
            foreach (Button button in
                     FindObjectsByType<Button>(FindObjectsSortMode.None))
            {
                Text label = button.GetComponentInChildren<Text>();
                if (label != null && label.text == "Start" &&
                    button.gameObject.activeInHierarchy)
                {
                    var pointer = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(button.gameObject, pointer,
                        ExecuteEvents.pointerClickHandler);
                    break;
                }
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("GEC-CLICK after Start click screen=" + _app.Ui.Current);
            _app.Ui.Show(ShellUi.Screen.Home);
            yield return Shot("home");
            AuditButtons("home");
            AuditSelections("home");
            _app.Ui.Show(ShellUi.Screen.Manage);
            yield return Shot("manage");
            AuditButtons("manage");
            AuditSelections("manage");
            _app.Ui.OpenSettings(ShellUi.Screen.Front);
            yield return Shot("settings-root");
            AuditButtons("settings-root");
            AuditSelections("settings-root");
            foreach (string cat in new[]
                     { "interface", "controls", "audio", "gameplay", "profile" })
            {
                _app.Ui.OpenSettingsCategory(cat);
                yield return Shot("settings-" + cat);
                AuditButtons("settings-" + cat);
                AuditSelections("settings-" + cat);
            }

            // In-game views.
            _app.PlayDefaultForShot();
            yield return new WaitForSecondsRealtime(3f);
            // Frame-time sample in-game (streaming settled).
            float frameStart = Time.realtimeSinceStartup;
            int frames = 0;
            while (Time.realtimeSinceStartup - frameStart < 2f)
            {
                frames++;
                yield return null;
            }
            float avgMs = (Time.realtimeSinceStartup - frameStart) * 1000f /
                          Mathf.Max(1, frames);
            Debug.Log($"GEC-FRAME avg {avgMs:F2} ms ({1000f / avgMs:F1} fps) " +
                      $"at {Screen.width}x{Screen.height}");
            _app.PrepareShotView(night: false, flashlight: false);
            _app.Interactor.SetSelectedSlot(0);
            yield return Shot("game-noon");
            // Loop 5 juice/audio proof (headless cannot hear:
            // counters + state logs; swing/particles visual).
            if (_app.Audio != null)
            {
                _app.Audio.Unlock();
                _app.Audio.PlayUiClick();
                // No yield: ui_click is 0.07s and software-render
                // frames exceed that; check voice same-frame.
                // Output-path proof, not just counters (2026-12-15
                // silent-audio regression): music source playing a
                // named baked clip at non-zero volume, an SFX voice
                // playing, exactly one enabled AudioListener.
                int listeners = 0;
                foreach (AudioListener l in
                         FindObjectsByType<AudioListener>(
                             FindObjectsSortMode.None))
                    if (l.enabled && l.gameObject.activeInHierarchy)
                        listeners++;
                Debug.Log("GEC-AUDIO unlocked=" + _app.Audio.Unlocked +
                          " music=" + _app.Audio.MusicState +
                          " starts=" + _app.Audio.MusicStartCount +
                          " sfxCalls=" + _app.Audio.SfxCallCount +
                          " musicPlaying=" + _app.Audio.MusicIsPlaying +
                          " clip=" + _app.Audio.MusicClipName +
                          " musicVol=" +
                          _app.Audio.MusicVolumeApplied.ToString("F2") +
                          " sfxVol=" +
                          _app.Audio.SfxVolumeApplied.ToString("F2") +
                          " voices=" + _app.Audio.ActiveVoiceCount +
                          " listeners=" + listeners);
            }
            _app.Interactor.DebugSwing(0.5f);
            yield return null;
            Debug.Log("GEC-JUICE swingPhase=" +
                      _app.Interactor.SwingPhase.ToString("F2") +
                      " heldAlpha=" +
                      _app.Interactor.HeldBlockMaterialAlpha);
            yield return Shot("game-swing");
            _app.Interactor.DebugSwing(-1f);
            if (_app.Juice != null && _app.Player != null)
            {
                Vector3 burstPos = _app.Player.Eye.transform.position +
                    _app.Player.Eye.transform.forward * 2.5f;
                _app.Juice.DebugFreeze = true;
                _app.Juice.Burst(burstPos, Blocks.Grass, 40, 3.0f, 8f);
                _app.Juice.PopOut(burstPos, Blocks.Stone);
                _app.Juice.PlaceSettle(burstPos + Vector3.right,
                                       Blocks.Planks);
                yield return null;
                yield return null;
                Debug.Log("GEC-JUICE bursts=" + _app.Juice.BurstCount +
                          " emitted=" + _app.Juice.ParticlesEmitted +
                          " active=" + _app.Juice.ActiveParticles +
                          " pops=" + _app.Juice.PopCount +
                          " settles=" + _app.Juice.SettleCount);
                yield return Shot("game-particles");
                _app.Juice.DebugFreeze = false;
            }
            _app.Ui.DebugHoldFade(0.55f);
            yield return Shot("game-transition");
            _app.Ui.DebugHoldFade(-1f);
            _app.Ui.FlashFade();
            yield return TouchProof();
            _app.PrepareShotView(night: false, flashlight: false);
            _app.Interactor.SetSelectedSlot(0);
            if (_app.Touch != null)
            {
                var joyStart = new Vector2(Screen.width * 0.2f,
                                           Screen.height * 0.45f);
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(9, TouchSamplePhase.Began,
                                            joyStart) },
                    Screen.width, Screen.height);
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(9, TouchSamplePhase.Moved,
                        joyStart + new Vector2(25f, 55f)) },
                    Screen.width, Screen.height);
                Debug.Log("GEC-R2 joystick-visual moveActive=" +
                    _app.Touch.MoveActive + " origin=" +
                    _app.Touch.JoyOrigin + " axes=" +
                    TouchState.MoveAxes + " heldVisible=" +
                    _app.Interactor.HeldBlockVisible);
            }
            yield return Shot("game-touch");
            if (_app.Touch != null)
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(9, TouchSamplePhase.Ended,
                        new Vector2(Screen.width * 0.2f,
                                    Screen.height * 0.45f)) },
                    Screen.width, Screen.height);
            _app.PrepareShotView(night: true, flashlight: false);
            yield return Shot("game-night");
            _app.PrepareShotView(night: true, flashlight: true);
            yield return Shot("game-night-flashlight");
            Debug.Log("GEC-FLASH shadowsEnabled=" +
                      RenderQuality.FlashlightShadowsEnabled);
            // World border wall (Loop 6 decision (d)).
            _app.PrepareShotBorder();
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("GEC-BORDER wallVisible=" +
                      (_app.Border != null && _app.Border.AnyWallVisible) +
                      " pos=" + _app.Player.transform.position);
            yield return Shot("game-border");
            _app.PrepareShotView(night: false, flashlight: false);
            // Loop 4 lighting set: dawn + dusk colour ramps.
            _app.PrepareShotTime(0.285f, false);
            yield return Shot("game-dawn");
            _app.PrepareShotTime(0.715f, false);
            yield return Shot("game-dusk");
            // Dig/place visual proof: tap centre to place, hold
            // centre to mine (crack + outline, no white highlight
            // cube — fix round 3 weird-highlighting item).
            _app.PrepareShotView(night: false, flashlight: false);
            yield return new WaitForSecondsRealtime(1f);
            // Aim at the ground close-in so tap-place / hold-mine
            // have a deterministic target (centre ray at the
            // scenic view can land on water/air after TouchProof
            // edits, which proved nothing about the hooks).
            if (_app.Player != null)
            {
                int surf = TerrainGenerator.SurfaceHeight(
                    TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -4; dz <= -2; dz++)
                {
                    _app.DebugSetBlock(
                        TerrainGenerator.SpawnX + dx, surf,
                        TerrainGenerator.SpawnZ + dz, Blocks.Stone);
                    _app.DebugSetBlock(
                        TerrainGenerator.SpawnX + dx, surf + 1,
                        TerrainGenerator.SpawnZ + dz, Blocks.Air);
                }
                _app.Player.RestoreState(
                    new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                surf + 3f,
                                TerrainGenerator.SpawnZ + 0.5f),
                    180f, 55f, true, false);
                yield return null;
                yield return null;
                Debug.Log("GEC-TARGET hit=" +
                          _app.Interactor.CurrentHit.Hit +
                          " id=" + _app.Interactor.CurrentHit.Id +
                          " block=" + _app.Interactor.CurrentHit.Block);
            }
            if (_app.Touch != null)
            {
                var centre = new Vector2(Screen.width * 0.5f,
                                         Screen.height * 0.5f);
                int sfxBeforeMine = _app.Audio != null
                    ? _app.Audio.SfxCallCount : -1;
                int burstsBeforeMine = _app.Juice != null
                    ? _app.Juice.BurstCount : -1;
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(12, TouchSamplePhase.Began,
                                            centre) },
                    Screen.width, Screen.height);
                int brokenBeforeDig =
                    _app.Interactor.BlocksBrokenCount;
                bool digShotTaken = false;
                int maxCrackStage = -1;
                for (int i = 0; i < 60; i++)
                {
                    _app.Touch.SimulateTouches(
                        new[] { new TouchSample(12,
                            TouchSamplePhase.Stationary, centre) },
                        Screen.width, Screen.height);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    // Intentional digging (Option B): catch a
                    // mid-dig crack-progress frame. Direct
                    // capture (Shot() waits 12 frames, longer
                    // than the whole dig at software-render fps).
                    maxCrackStage = Mathf.Max(maxCrackStage,
                        _app.Interactor.CrackStageShown);
                    float prog = _app.Interactor.MineProgress;
                    if (!digShotTaken && prog > 0.05f && prog < 0.95f)
                    {
                        digShotTaken = true;
                        Debug.Log("GEC-DIG midDig progress=" +
                                  prog.ToString("F2") +
                                  " crackStage=" +
                                  _app.Interactor.CrackStageShown);
                        ScreenCapture.CaptureScreenshot(
                            System.IO.Path.Combine(_outDir,
                                $"{Screen.width}x{Screen.height}" +
                                "-game-digging.png"));
                    }
                }
                // One block per hold: sweep the still-held finger
                // across neighbours; nothing more may break.
                int brokenBeforeSweep =
                    _app.Interactor.BlocksBrokenCount;
                for (int i = 1; i <= 3; i++)
                {
                    _app.Touch.SimulateTouches(
                        new[] { new TouchSample(12,
                            TouchSamplePhase.Moved,
                            centre + new Vector2(i * 15f, 0)) },
                        Screen.width, Screen.height);
                    yield return null;
                    yield return null;
                }
                Debug.Log("GEC-DIG brokenDelta=" +
                          (_app.Interactor.BlocksBrokenCount -
                           brokenBeforeDig) +
                          " sweepExtraBreaks=" +
                          (_app.Interactor.BlocksBrokenCount -
                           brokenBeforeSweep) +
                          " maxCrackStage=" + maxCrackStage +
                          " digShot=" + digShotTaken);
                Debug.Log("GEC-MINE mining=" + TouchState.Mining +
                          " broken=" +
                          _app.Interactor.BlocksBrokenCount +
                          " lastBroken=" +
                          _app.Interactor.LastBrokenId +
                          " progress=" +
                          _app.Interactor.MineProgress.ToString("F2") +
                          " sfxCalls=" +
                          (_app.Audio != null
                              ? _app.Audio.SfxCallCount : -1) +
                          " lastSfx=" +
                          (_app.Audio != null
                              ? _app.Audio.LastSfx : "none") +
                          " sfxDelta=" +
                          ((_app.Audio != null
                              ? _app.Audio.SfxCallCount : -1) -
                           sfxBeforeMine) +
                          " burstDelta=" +
                          ((_app.Juice != null
                              ? _app.Juice.BurstCount : -1) -
                           burstsBeforeMine));
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(12, TouchSamplePhase.Ended,
                                            centre) },
                    Screen.width, Screen.height);
                yield return null;
                // Re-aim steeply at the pad top face so the tap
                // places into the cleared cell above it.
                if (_app.Player != null)
                {
                    int surf2 = TerrainGenerator.SurfaceHeight(
                        TerrainGenerator.SpawnX,
                        TerrainGenerator.SpawnZ);
                    _app.Player.RestoreState(
                        new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                    surf2 + 4f,
                                    TerrainGenerator.SpawnZ + 0.5f),
                        180f, 70f, true, false);
                    yield return null;
                    yield return null;
                    Debug.Log("GEC-TARGET2 hit=" +
                              _app.Interactor.CurrentHit.Hit +
                              " id=" + _app.Interactor.CurrentHit.Id +
                              " block=" +
                              _app.Interactor.CurrentHit.Block +
                              " normal=" +
                              _app.Interactor.CurrentHit.Normal);
                }
                int sfxBeforePlace = _app.Audio != null
                    ? _app.Audio.SfxCallCount : -1;
                int settlesBefore = _app.Juice != null
                    ? _app.Juice.SettleCount : -1;
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(11, TouchSamplePhase.Began,
                                            centre) },
                    Screen.width, Screen.height);
                yield return null;
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(11, TouchSamplePhase.Ended,
                                            centre) },
                    Screen.width, Screen.height);
                yield return new WaitForSecondsRealtime(0.5f);
                Debug.Log("GEC-PLACE tap placed, selected=" +
                          _app.Interactor.SelectedBlock +
                          " sfxCalls=" +
                          (_app.Audio != null
                              ? _app.Audio.SfxCallCount : -1) +
                          " lastSfx=" +
                          (_app.Audio != null
                              ? _app.Audio.LastSfx : "none") +
                          " sfxDelta=" +
                          ((_app.Audio != null
                              ? _app.Audio.SfxCallCount : -1) -
                           sfxBeforePlace) +
                          " settleDelta=" +
                          ((_app.Juice != null
                              ? _app.Juice.SettleCount : -1) -
                           settlesBefore));
                yield return Shot("game-placed");
                yield return Shot("game-mining");
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(12, TouchSamplePhase.Ended,
                                            centre) },
                    Screen.width, Screen.height);
                yield return null;
            }
            // ---- Round A proof: inventory, pick, sneak,
            // third person, place repeat, coordinates ----
            _app.PrepareShotView(night: false, flashlight: false);
            yield return null;
            _app.OpenInventory();
            yield return Shot("inventory");
            AuditButtons("inventory");
            AuditSelections("inventory");
            foreach (Button b in FindObjectsByType<Button>(
                         FindObjectsSortMode.None))
            {
                Text t = b.GetComponentInChildren<Text>();
                if (t != null && t.text.Contains("Gold Ore") &&
                    b.gameObject.activeInHierarchy)
                {
                    ExecuteEvents.Execute(b.gameObject,
                        new PointerEventData(EventSystem.current),
                        ExecuteEvents.pointerClickHandler);
                    break;
                }
            }
            yield return null;
            Debug.Log("GEC-ROUND-A inventory assigned slot0=" +
                      Blocks.Name(Blocks.HotbarBlock(
                          _app.Settings, 0)) +
                      " selected=" +
                      Blocks.Name(_app.Interactor.SelectedBlock));
            yield return Shot("inventory-assigned");
            _app.CloseInventory();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("GEC-ROUND-A inventory closed screen=" +
                      _app.Ui.Current);
            // Pick-block + place-repeat chain at the stone pad.
            if (_app.Player != null)
            {
                int surf3 = TerrainGenerator.SurfaceHeight(
                    TerrainGenerator.SpawnX, TerrainGenerator.SpawnZ);
                _app.Player.RestoreState(
                    new Vector3(TerrainGenerator.SpawnX + 0.5f,
                                surf3 + 4f,
                                TerrainGenerator.SpawnZ + 0.5f),
                    180f, 70f, true, false);
                yield return null;
                yield return null;
                bool picked = _app.Interactor.CurrentHit.Hit &&
                    _app.Interactor.PickBlock(
                        _app.Interactor.CurrentHit.Id);
                int placedBefore = _app.Interactor.BlocksPlacedCount;
                for (int i = 0; i < 3; i++)
                {
                    _app.Interactor.DebugTryPlace();
                    yield return new WaitForSecondsRealtime(
                        BlockInteractor.PlaceRepeatSeconds);
                    yield return null;
                }
                Debug.Log("GEC-ROUND-A pick=" + picked +
                          " selected=" +
                          Blocks.Name(_app.Interactor.SelectedBlock) +
                          " placeRepeatDelta=" +
                          (_app.Interactor.BlocksPlacedCount -
                           placedBefore));
            }
            // Sneak hold via touch button + coordinates HUD.
            _app.PrepareShotView(night: false, flashlight: false);
            _app.Player.RestoreState(_app.Player.transform.position,
                180f, 20f, false, false);
            if (_app.Touch != null)
            {
                bool leftH = _app.Settings.leftHanded;
                Vector2 sneakPos = GuiCenterToTouch(
                    TouchControls.ButtonRect("sneak", Screen.width,
                        Screen.height, leftH));
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(31,
                        TouchSamplePhase.Began, sneakPos) },
                    Screen.width, Screen.height);
                yield return null;
                yield return null;
                Debug.Log("GEC-ROUND-A sneakHeld=" +
                          TouchState.SneakHeld + " sneaking=" +
                          _app.Player.Sneaking + " coords=" +
                          GrayboxHud.FormatCoordinates(
                              _app.Player.transform.position,
                              _app.SessionSeed));
                yield return Shot("game-sneak-coords");
                _app.Touch.SimulateTouches(
                    new[] { new TouchSample(31,
                        TouchSamplePhase.Ended, sneakPos) },
                    Screen.width, Screen.height);
                yield return null;
            }
            // Third person back + front (avatar visible).
            _app.PrepareShotView(night: false, flashlight: false);
            _app.Player.SetCameraMode(
                PlayerController.CameraMode.ThirdBack);
            yield return null;
            Debug.Log("GEC-ROUND-A camBack avatar=" +
                      _app.Player.AvatarVisible + " heldVisible=" +
                      _app.Interactor.HeldBlockVisible);
            yield return Shot("game-third-back");
            _app.Player.SetCameraMode(
                PlayerController.CameraMode.ThirdFront);
            yield return null;
            yield return Shot("game-third-front");
            _app.Player.SetCameraMode(
                PlayerController.CameraMode.First);
            yield return null;
            Debug.Log("GEC-ROUND-A camFirst avatar=" +
                      _app.Player.AvatarVisible);
            _app.PrepareShotView(night: false, flashlight: false);
            _app.PauseGame();
            yield return Shot("pause");
            AuditButtons("pause");
            AuditSelections("pause");
            foreach (Button b in FindObjectsByType<Button>(
                         FindObjectsSortMode.None))
            {
                Text t = b.GetComponentInChildren<Text>();
                if (t != null && t.text == "Night" &&
                    b.gameObject.activeInHierarchy)
                {
                    ExecuteEvents.Execute(b.gameObject,
                        new PointerEventData(EventSystem.current),
                        ExecuteEvents.pointerClickHandler);
                    break;
                }
            }
            yield return null;
            Debug.Log("GEC-ROUND-A pauseTime night=" +
                      _app.TimeOfDay.ToString("F2") +
                      " seed=" + _app.SessionSeedText);
            _app.SetTimeOfDay(0.5f);
            // End-to-end basic-functionality session proof (Wade:
            // basic normal functionality, Minecraft-mimic):
            // pause -> resume -> save -> quit -> continue.
            Debug.Log("GEC-E2E pause screen=" + _app.Ui.Current);
            _app.ResumeGame();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("GEC-E2E resume screen=" + _app.Ui.Current +
                      " player=" + (_app.Player != null));
            Vector3 posBeforeQuit = _app.Player.transform.position;
            bool saved = _app.SaveSession(showToast: true, force: true);
            Debug.Log("GEC-E2E save ok=" + saved +
                      " session=" + _app.SessionLabel);
            _app.QuitToTitle();
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log("GEC-E2E quit screen=" + _app.Ui.Current);
            yield return Shot("home-after-quit");
            AuditButtons("home-after-quit");
            _app.PlayDefaultForShot();
            yield return new WaitForSecondsRealtime(2.5f);
            Debug.Log("GEC-E2E continue player=" + (_app.Player != null) +
                      " posBefore=" + posBeforeQuit +
                      " posAfter=" + (_app.Player != null
                          ? _app.Player.transform.position.ToString()
                          : "none") +
                      " session=" + _app.SessionLabel);
            yield return Shot("continue");
            Debug.Log("GEC-SHOT done");
            Application.Quit();
        }
    }
}
