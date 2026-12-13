using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>Minimal graybox HUD: crosshair, hotbar, help, mine progress.</summary>
    public sealed class GrayboxHud : MonoBehaviour
    {
        private PlayerController _player;
        private BlockInteractor _interactor;
        private Texture2D _white;

        public void Init(PlayerController player, BlockInteractor interactor)
        {
            _player = player;
            _interactor = interactor;
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }

        private void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _white);
            GUI.color = old;
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(0.6f, Mathf.Min(Screen.height / 720f, Screen.width / 900f));
            float cx = Screen.width / 2f;
            float cy = Screen.height / 2f;

            // Crosshair.
            Fill(new Rect(cx - 9 * scale, cy - 1 * scale, 18 * scale, 2 * scale),
                 new Color(0f, 0f, 0f, 0.7f));
            Fill(new Rect(cx - 1 * scale, cy - 9 * scale, 2 * scale, 18 * scale),
                 new Color(0f, 0f, 0f, 0.7f));
            Fill(new Rect(cx - 8 * scale, cy - 0.5f * scale, 16 * scale, 1 * scale),
                 Color.white);
            Fill(new Rect(cx - 0.5f * scale, cy - 8 * scale, 1 * scale, 16 * scale),
                 Color.white);

            // Mine progress bar under the crosshair.
            if (_interactor.MineProgress > 0f)
            {
                float w = 120 * scale;
                Fill(new Rect(cx - w / 2, cy + 18 * scale, w, 8 * scale),
                     new Color(0f, 0f, 0f, 0.6f));
                Fill(new Rect(cx - w / 2, cy + 18 * scale,
                              w * _interactor.MineProgress, 8 * scale),
                     new Color(1f, 0.85f, 0.3f, 0.95f));
            }

            // Hotbar.
            float slot = 52 * scale;
            float totalW = slot * Blocks.Hotbar.Length;
            float x0 = cx - totalW / 2;
            float y0 = Screen.height - slot - 14 * scale;
            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(13 * scale),
                fontStyle = FontStyle.Bold,
            };
            for (int i = 0; i < Blocks.Hotbar.Length; i++)
            {
                var rect = new Rect(x0 + i * slot, y0, slot - 4 * scale, slot - 4 * scale);
                Fill(rect, new Color(0f, 0f, 0f, 0.55f));
                Color c = Blocks.HudColor(Blocks.Hotbar[i]);
                Fill(new Rect(rect.x + 5 * scale, rect.y + 5 * scale,
                              rect.width - 10 * scale, rect.height - 10 * scale), c);
                if (i == _interactor.SelectedSlot)
                {
                    float b = 3 * scale;
                    Fill(new Rect(rect.x - b, rect.y - b, rect.width + 2 * b, b), Color.white);
                    Fill(new Rect(rect.x - b, rect.y + rect.height, rect.width + 2 * b, b), Color.white);
                    Fill(new Rect(rect.x - b, rect.y - b, b, rect.height + 2 * b), Color.white);
                    Fill(new Rect(rect.x + rect.width, rect.y - b, b, rect.height + 2 * b), Color.white);
                }
                labelStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(rect.x, rect.y + 1 * scale, rect.width, 16 * scale),
                          ((i + 1) % 10).ToString(), labelStyle);
            }
            labelStyle.fontSize = Mathf.RoundToInt(16 * scale);
            GUI.Label(new Rect(cx - 150 * scale, y0 - 26 * scale, 300 * scale, 22 * scale),
                      Blocks.Name(_interactor.SelectedBlock), labelStyle);

            // Help / click-to-play.
            var helpStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14 * scale),
                fontStyle = FontStyle.Bold,
            };
            helpStyle.normal.textColor = Color.white;
            Fill(new Rect(6 * scale, 6 * scale, 700 * scale, 76 * scale),
                 new Color(0f, 0f, 0f, 0.45f));
            string mode = _player.Flying ? "FLY" : "WALK";
            GUI.Label(new Rect(12 * scale, 10 * scale, 640 * scale, 24 * scale),
                      $"GoodEnoughCraft — Loop 2 graybox   [{mode}]", helpStyle);
            helpStyle.fontSize = Mathf.RoundToInt(12 * scale);
            GUI.Label(new Rect(12 * scale, 34 * scale, 760 * scale, 44 * scale),
                      "WASD move · mouse look · Space jump · Shift sprint · F fly (Space/C up/down)\n" +
                      "Hold LMB mine · RMB place · 1-0 / wheel select block · R respawn · Esc release mouse",
                      helpStyle);

            if (!_player.PointerLocked)
            {
                Fill(new Rect(0, 0, Screen.width, Screen.height),
                     new Color(0f, 0f, 0f, 0.35f));
                var big = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(30 * scale),
                    fontStyle = FontStyle.Bold,
                };
                big.normal.textColor = Color.white;
                GUI.Label(new Rect(cx - 300 * scale, cy - 90 * scale, 600 * scale, 44 * scale),
                          "Click to play", big);
            }
        }
    }
}
