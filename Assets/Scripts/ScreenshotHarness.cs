using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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

        private IEnumerator Run()
        {
            // Let the title preview build.
            yield return new WaitForSecondsRealtime(2.5f);
            _app.Ui.Show(ShellUi.Screen.Front);
            yield return Shot("front");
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
            _app.Ui.Show(ShellUi.Screen.Manage);
            yield return Shot("manage");
            _app.Ui.OpenSettings(ShellUi.Screen.Front);
            yield return Shot("settings-root");
            foreach (string cat in new[]
                     { "interface", "controls", "audio", "gameplay", "profile" })
            {
                _app.Ui.OpenSettingsCategory(cat);
                yield return Shot("settings-" + cat);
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
            yield return Shot("game-noon");
            _app.PrepareShotView(night: true, flashlight: false);
            yield return Shot("game-night");
            _app.PrepareShotView(night: true, flashlight: true);
            yield return Shot("game-night-flashlight");
            _app.PrepareShotView(night: false, flashlight: false);
            _app.PauseGame();
            yield return Shot("pause");
            Debug.Log("GEC-SHOT done");
            Application.Quit();
        }
    }
}
