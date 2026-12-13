using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// In-game HUD: crosshair, hotbar (tappable), selected name,
    /// mine progress, help. Sizes honour the per-profile Interface
    /// settings (menu/hotbar/hotbar-text scales).
    /// </summary>
    public sealed class GrayboxHud : MonoBehaviour
    {
        public bool HudEnabled { get; set; }
        public bool SuppressClickOverlay { get; set; }

        private PlayerController _player;
        private BlockInteractor _interactor;
        private Texture2D _white;
        private Texture2D _atlas;

        public void Init(PlayerController player, BlockInteractor interactor)
        {
            _player = player;
            _interactor = interactor;
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
            _atlas = Resources.Load<Texture2D>("atlas");
        }

        private void OnDestroy()
        {
            if (_white != null) Destroy(_white);
        }

        private static float BaseScale =>
            Mathf.Clamp(Mathf.Min(Screen.height / 720f, Screen.width / 900f),
                        0.6f, 2.2f);

        private static float HotbarScale =>
            BaseScale * (InputPoller.Settings != null
                ? InputPoller.Settings.hotbarScale : 1f);

        public static Rect HotbarSlotRect(int index)
        {
            float scale = HotbarScale;
            float slot = 52 * scale;
            float totalW = slot * Blocks.Hotbar.Length;
            float x0 = Screen.width / 2f - totalW / 2;
            float y0 = Screen.height - slot - 14 * scale;
            return new Rect(x0 + index * slot, y0, slot - 4 * scale,
                            slot - 4 * scale);
        }

        /// <summary>Hotbar slot at a GUI-space point, or -1.</summary>
        public static int HotbarSlotAt(Vector2 guiPos)
        {
            for (int i = 0; i < Blocks.Hotbar.Length; i++)
                if (HotbarSlotRect(i).Contains(guiPos)) return i;
            return -1;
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
            if (!HudEnabled || _player == null || _interactor == null) return;
            GameSettings settings = InputPoller.Settings;
            float scale = BaseScale;
            float menuScale = scale * (settings != null
                ? settings.menuTextScale : 1f);
            float cx = Screen.width / 2f;
            float cy = Screen.height / 2f;

            if (!TouchState.Active)
            {
                Fill(new Rect(cx - 9 * scale, cy - 1 * scale, 18 * scale, 2 * scale),
                     new Color(0f, 0f, 0f, 0.7f));
                Fill(new Rect(cx - 1 * scale, cy - 9 * scale, 2 * scale, 18 * scale),
                     new Color(0f, 0f, 0f, 0.7f));
                Fill(new Rect(cx - 8 * scale, cy - 0.5f * scale, 16 * scale, 1 * scale),
                     Color.white);
                Fill(new Rect(cx - 0.5f * scale, cy - 8 * scale, 1 * scale, 16 * scale),
                     Color.white);
            }

            if (_interactor.MineProgress > 0f && !TouchState.Mining)
            {
                float w = 120 * scale;
                Fill(new Rect(cx - w / 2, cy + 18 * scale, w, 8 * scale),
                     new Color(0f, 0f, 0f, 0.6f));
                Fill(new Rect(cx - w / 2, cy + 18 * scale,
                              w * _interactor.MineProgress, 8 * scale),
                     new Color(1f, 0.85f, 0.3f, 0.95f));
            }

            // Hotbar.
            float hotbarText = HotbarScale * (settings != null
                ? settings.hotbarTextScale : 1f);
            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(13 * hotbarText),
                fontStyle = FontStyle.Bold,
            };
            for (int i = 0; i < Blocks.Hotbar.Length; i++)
            {
                Rect rect = HotbarSlotRect(i);
                Fill(rect, new Color(0f, 0f, 0f, 0.55f));
                Rect inner = new Rect(rect.x + 5 * scale, rect.y + 5 * scale,
                    rect.width - 10 * scale, rect.height - 10 * scale);
                if (_atlas != null)
                {
                    // Draw the block's side tile from the atlas.
                    Vector2Int tile = Blocks.Tile(Blocks.Hotbar[i], 0);
                    var texCoords = new Rect(
                        tile.x / (float)Blocks.AtlasCols,
                        1f - (tile.y + 1) / (float)Blocks.AtlasRows,
                        1f / Blocks.AtlasCols, 1f / Blocks.AtlasRows);
                    GUI.DrawTextureWithTexCoords(inner, _atlas, texCoords);
                }
                else
                    Fill(inner, Blocks.HudColor(Blocks.Hotbar[i]));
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
            labelStyle.fontSize = Mathf.RoundToInt(16 * hotbarText);
            Rect first = HotbarSlotRect(0);
            var nameRect = new Rect(cx - 150 * scale, first.y - 26 * scale,
                                    300 * scale, 22 * scale);
            labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(nameRect.x + 1.5f, nameRect.y + 1.5f,
                               nameRect.width, nameRect.height),
                      Blocks.Name(_interactor.SelectedBlock), labelStyle);
            labelStyle.normal.textColor = Color.white;
            GUI.Label(nameRect, Blocks.Name(_interactor.SelectedBlock),
                      labelStyle);

            // Help strip (desktop/gamepad only; touch has buttons).
            if (!TouchState.Active)
            {
                var helpStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(14 * menuScale),
                    fontStyle = FontStyle.Bold,
                };
                helpStyle.normal.textColor = Color.white;
                float helpW = Mathf.Min(700 * scale, Screen.width - 12 * scale);
                Fill(new Rect(6 * scale, 6 * scale, helpW, 76 * scale),
                     new Color(0f, 0f, 0f, 0.45f));
                string mode = _player.Flying ? "FLY" : "WALK";
                GUI.Label(new Rect(12 * scale, 10 * scale, 640 * scale, 24 * scale),
                          $"GoodEnoughCraft   [{mode}]", helpStyle);
                helpStyle.fontSize = Mathf.RoundToInt(12 * menuScale);
                GUI.Label(new Rect(12 * scale, 34 * scale, 760 * scale, 44 * scale),
                          "WASD move · mouse look · Space jump · Shift sprint · F fly · L flashlight\n" +
                          "Hold LMB mine · RMB place · 1-0 / wheel select · Esc pause",
                          helpStyle);

                if (!SuppressClickOverlay && !_player.PointerLocked &&
                    InputPoller.LastDevice ==
                        InputPoller.InputDevice.KeyboardMouse)
                {
                    Fill(new Rect(0, 0, Screen.width, Screen.height),
                         new Color(0f, 0f, 0f, 0.35f));
                    var big = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = Mathf.RoundToInt(30 * menuScale),
                        fontStyle = FontStyle.Bold,
                    };
                    big.normal.textColor = Color.white;
                    GUI.Label(new Rect(cx - 300 * scale, cy - 90 * scale,
                                       600 * scale, 44 * scale),
                              "Click to play", big);
                }
            }
        }
    }
}
