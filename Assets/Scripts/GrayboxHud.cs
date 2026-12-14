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
            TouchControls.ScaleFor(Screen.width, Screen.height);

        /// <summary>
        /// Hotbar layout (fix round 2: "way too small, can't tell
        /// my selection"). Slot size targets 56-76 px: one row of
        /// 10 when width allows, two rows of 5 in portrait so slots
        /// stay finger-sized instead of shrinking to ~31 px.
        /// </summary>
        public static bool HotbarTwoRows(int w, int h) => w < 700;

        public static float HotbarSlotSize(int w, int h)
        {
            float userScale = InputPoller.Settings != null
                ? InputPoller.Settings.hotbarScale : 1f;
            // Fix round 4: still too small. Edge-to-edge fit,
            // 2px gaps: 844 landscape -> 83px slots (width-capped
            // by 10 across), 390 portrait -> 76px (two rows of 5),
            // tablet/desktop cap raised to 100px.
            float fit = HotbarTwoRows(w, h) ? (w - 10f) / 5f
                                            : (w - 8f) / 10f;
            return Mathf.Clamp(Mathf.Min(fit, 100f) * userScale, 44f, 112f);
        }

        /// <summary>Distance from screen bottom to hotbar top edge
        /// (incl. name label), for touch-zone exclusion.</summary>
        public static float HotbarTopFromBottom(int w, int h)
        {
            float slot = HotbarSlotSize(w, h);
            int rows = HotbarTwoRows(w, h) ? 2 : 1;
            return 10f + rows * (slot + 2f) + 52f;
        }

        public static Rect HotbarSlotRect(int index) =>
            HotbarSlotRect(index, Screen.width, Screen.height);

        public static Rect HotbarSlotRect(int index, int w, int h)
        {
            float slot = HotbarSlotSize(w, h);
            int perRow = HotbarTwoRows(w, h) ? 5 : Blocks.Hotbar.Length;
            int rows = HotbarTwoRows(w, h) ? 2 : 1;
            int col = index % perRow;
            int row = index / perRow; // 0 = bottom row
            float totalW = perRow * slot + (perRow - 1) * 2f;
            float x0 = w / 2f - totalW / 2f;
            float bottomY = h - 10f - slot; // GUI top-left origin
            float y = bottomY - row * (slot + 2f);
            return new Rect(x0 + col * (slot + 2f), y, slot, slot);
        }

        /// <summary>Hotbar slot at a GUI-space point, or -1.</summary>
        public static int HotbarSlotAt(Vector2 guiPos) =>
            HotbarSlotAt(guiPos, Screen.width, Screen.height);

        public static int HotbarSlotAt(Vector2 guiPos, int w, int h)
        {
            for (int i = 0; i < Blocks.Hotbar.Length; i++)
            {
                Rect r = HotbarSlotRect(i, w, h);
                r.xMin -= 3f; r.xMax += 3f; r.yMin -= 3f; r.yMax += 3f;
                if (r.Contains(guiPos)) return i;
            }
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
            float hotbarText = (settings != null
                ? settings.hotbarTextScale : 1f);
            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(18 * hotbarText),
                fontStyle = FontStyle.Bold,
            };
            for (int i = 0; i < Blocks.Hotbar.Length; i++)
            {
                Rect rect = HotbarSlotRect(i);
                bool selected = i == _interactor.SelectedSlot;
                if (selected)
                {
                    // Raised, thick yellow frame: selection must be
                    // identifiable at a glance on a phone.
                    rect = new Rect(rect.x - 4f, rect.y - 8f,
                                    rect.width + 8f, rect.height + 8f);
                    Fill(rect, new Color(1f, 0.85f, 0.20f, 0.95f));
                    Rect innerBg = new Rect(rect.x + 5f, rect.y + 5f,
                        rect.width - 10f, rect.height - 10f);
                    Fill(innerBg, new Color(0.12f, 0.14f, 0.18f, 0.92f));
                }
                else
                    Fill(rect, new Color(0f, 0f, 0f, 0.55f));
                float pad = selected ? 10f : 6f;
                Rect inner = new Rect(rect.x + pad, rect.y + pad,
                    rect.width - 2 * pad, rect.height - 2 * pad);
                if (_atlas != null)
                {
                    Vector2Int tile = Blocks.Tile(Blocks.Hotbar[i], 0);
                    var texCoords = new Rect(
                        tile.x / (float)Blocks.AtlasCols,
                        1f - (tile.y + 1) / (float)Blocks.AtlasRows,
                        1f / Blocks.AtlasCols, 1f / Blocks.AtlasRows);
                    GUI.DrawTextureWithTexCoords(inner, _atlas, texCoords);
                }
                else
                    Fill(inner, Blocks.HudColor(Blocks.Hotbar[i]));
                if (!TouchState.Active)
                {
                    labelStyle.normal.textColor = Color.white;
                    GUI.Label(new Rect(rect.x, rect.y + 1f, rect.width, 18f),
                              ((i + 1) % 10).ToString(), labelStyle);
                }
            }
            // Selected block name on a dark pill above the bar.
            // Fix round 4: text overlay too small — name pill
            // 20px -> 27px, taller pill.
            labelStyle.fontSize = Mathf.RoundToInt(27 * hotbarText);
            string selName = Blocks.Name(_interactor.SelectedBlock);
            float nameW = Mathf.Max(230f, selName.Length * 17f * hotbarText);
            float nameY = Screen.height -
                HotbarTopFromBottom(Screen.width, Screen.height) + 4f;
            var nameRect = new Rect(cx - nameW / 2f, nameY, nameW, 42f);
            Fill(nameRect, new Color(0f, 0f, 0f, 0.62f));
            labelStyle.normal.textColor = new Color(1f, 0.90f, 0.45f);
            GUI.Label(nameRect, selName, labelStyle);

            // Help strip (desktop/gamepad only; touch has buttons).
            if (!TouchState.Active)
            {
                var helpStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(14 * menuScale),
                    fontStyle = FontStyle.Bold,
                };
                helpStyle.normal.textColor = Color.white;
                float helpW = Mathf.Min(700 * scale, Screen.width - 12f);
                Fill(new Rect(6 * scale, 6 * scale, helpW, 76 * scale),
                     new Color(0f, 0f, 0f, 0.45f));
                string mode = _player.Flying ? "FLY" : "WALK";
                GUI.Label(new Rect(12 * scale, 10 * scale, helpW - 12 * scale, 24 * scale),
                          $"GoodEnoughCraft   [{mode}]", helpStyle);
                helpStyle.fontSize = Mathf.RoundToInt(12 * menuScale);
                GUI.Label(new Rect(12 * scale, 34 * scale, helpW - 12 * scale, 44 * scale),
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
