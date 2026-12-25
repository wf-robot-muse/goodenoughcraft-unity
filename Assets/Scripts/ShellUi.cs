using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Code-built uGUI shell: front screen, home card, manage
    /// profiles/worlds/slots, categorized settings with remapping,
    /// pause menu, dialogs, on-screen keyboard. Opaque panels,
    /// scrollable lists, high-contrast controls (Godot issues
    /// #9/#12/#13/#16). Gamepad/touch/mouse all navigate via
    /// EventSystem + InputSystemUIInputModule; focus is set on open
    /// and safety-refocused if lost.
    /// </summary>
    public sealed class ShellUi : MonoBehaviour
    {
        public enum Screen { None, Front, Home, Manage, Settings, Pause, Inventory }

        public Screen Current { get; private set; } = Screen.None;
        public bool DialogOpen => _dialogRoot != null && _dialogRoot.activeSelf;
        public bool RebindCapturing => _rebindAction != null;

        private GameApp _app;
        private Canvas _canvas;
        private CanvasScaler _scaler;
        private Vector2Int _lastScreenSize;
        private Font _font;
        private readonly Dictionary<Screen, GameObject> _screens =
            new Dictionary<Screen, GameObject>();
        private GameObject _dialogRoot;
        private Text _toastText;
        private float _toastUntil;
        private string _settingsCategory; // null = root page
        private string _invCategory = "All";
        private string _invSearch = "";
        private int _invSlot; // hotbar slot being assigned
        private Screen _settingsReturn = Screen.Front;
        private string _rebindAction;
        private float _rebindReadyAt;
        private Text _rebindLabel;
        private InputField _oskTarget;
        private GameObject _oskRoot;
        private Text _lastPadLabel;
        private GameObject _lastSelected;
        // Loop 5 transitions: screen fade-in + full fade overlay.
        private Image _fadeOverlay;
        private float _fadeFlash; // 0..1 progress, -1 idle
        private float _screenFade;
        private float _heldFade = -1f; // harness screenshot hold

        // Project is Gamma colour space: authored values display
        // as-is. (Verified by screenshot pixel check — converting
        // to linear rendered panels near-black.)
        private static Color Srgb(float r, float g, float b, float a = 1f) =>
            new Color(r, g, b, a);
        private static readonly Color PanelColor = Srgb(0.14f, 0.16f, 0.20f);
        private static readonly Color ButtonColor = Srgb(0.30f, 0.34f, 0.42f);
        private static readonly Color ButtonHover = Srgb(0.40f, 0.47f, 0.57f);
        private static readonly Color ButtonPressed = Srgb(0.52f, 0.60f, 0.70f);
        private static readonly Color AccentColor = Srgb(0.32f, 0.62f, 0.30f);
        private static readonly Color AccentHover = Srgb(0.40f, 0.72f, 0.36f);
        private static readonly Color TextColor = Color.white;
        private static readonly Color DimColor = Srgb(0.80f, 0.84f, 0.90f);

        public void Init(GameApp app)
        {
            _app = app;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("ShellCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            _scaler = canvasGo.AddComponent<CanvasScaler>();
            // Fix round 2: ScaleWithScreenSize 1280x720 shrank menu
            // buttons to ~31 px on a phone (Wade: buttons not
            // working well). Constant pixel size with a floor keeps
            // targets >= ~45 px on phones, ~current size on desktop.
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            ApplyCanvasScale();
            canvasGo.AddComponent<GraphicRaycaster>();

            var eventGo = new GameObject("EventSystem");
            eventGo.transform.SetParent(transform, false);
            eventGo.AddComponent<EventSystem>();
            eventGo.AddComponent<InputSystemUIInputModule>();

            foreach (Screen screen in Enum.GetValues(typeof(Screen)))
            {
                if (screen == Screen.None) continue;
                var root = new GameObject(screen + "Screen");
                root.transform.SetParent(canvasGo.transform, false);
                Stretch(root.AddComponent<RectTransform>());
                root.AddComponent<CanvasGroup>();
                root.SetActive(false);
                _screens[screen] = root;
            }
            BuildDialog(canvasGo.transform);
            BuildToast(canvasGo.transform);
            BuildOsk(canvasGo.transform);
            // Fade overlay last = on top; never blocks raycasts
            // (transitions must not eat input — regression rule).
            var fadeGo = new GameObject("FadeOverlay");
            fadeGo.transform.SetParent(canvasGo.transform, false);
            Stretch(fadeGo.AddComponent<RectTransform>());
            _fadeOverlay = fadeGo.AddComponent<Image>();
            _fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            _fadeOverlay.raycastTarget = false;
            _fadeFlash = -1f;
        }

        /// <summary>Loop 5 transition: brief fade through black
        /// on play/pause/quit. Non-blocking, action is immediate.</summary>
        public void FlashFade()
        {
            _fadeFlash = 0f;
        }

        /// <summary>Harness: hold the fade at an alpha for a shot.</summary>
        public void DebugHoldFade(float alpha)
        {
            _heldFade = alpha;
            if (_fadeOverlay != null)
                _fadeOverlay.color = new Color(0f, 0f, 0f,
                    Mathf.Max(0f, alpha));
        }

        public float FadeAlpha =>
            _fadeOverlay != null ? _fadeOverlay.color.a : -1f;

        /// <summary>Form factor by short side (fix round 4, Wade:
        /// formatting must match ALL platforms accordingly, not
        /// just meet the phone). The old short-side/540 scale gave
        /// phone 0.95 (19px body) but tablet 1.52 / desktop 1.6
        /// (30-32px body, 91-96px buttons) — oversized there,
        /// smallest where fingers are. Now each form factor gets
        /// its own scale: phone 1.05 (21px body, 63px buttons),
        /// tablet 1.15 (23px, 69px), desktop 1.25 (25px, 75px).</summary>
        public enum FormFactor { Phone, Tablet, Desktop }

        public static FormFactor FormFactorFor(int w, int h)
        {
            int shortSide = Mathf.Min(w, h);
            return shortSide <= 500 ? FormFactor.Phone
                 : shortSide <= 900 ? FormFactor.Tablet
                 : FormFactor.Desktop;
        }

        public static float CanvasScaleFor(int w, int h) =>
            FormFactorFor(w, h) switch
            {
                FormFactor.Phone => 1.05f,
                FormFactor.Tablet => 1.15f,
                _ => 1.25f,
            };

        /// <summary>True when the canvas is phone-narrow; rows
        /// stack instead of squeezing (slider rows, manage rows).</summary>
        private bool NarrowCanvas => CanvasSize.x < 640f;

        private void ApplyCanvasScale()
        {
            if (_scaler == null) return;
            _lastScreenSize = new Vector2Int(
                UnityEngine.Screen.width, UnityEngine.Screen.height);
            _scaler.scaleFactor = CanvasScaleFor(
                UnityEngine.Screen.width, UnityEngine.Screen.height);
        }

        // ---------------------------------------------------------- factory

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private GameObject Panel(Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            return go;
        }

        private float MenuScale =>
            _app != null && _app.Settings != null
                ? _app.Settings.menuTextScale : 1f;

        private Text Label(Transform parent, string text, int size = 20,
                           TextAnchor anchor = TextAnchor.MiddleLeft,
                           Color? color = null, bool bold = false)
        {
            int scaled = Mathf.Max(10, Mathf.RoundToInt(size * MenuScale));
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(200, scaled + 12);
            var label = go.AddComponent<Text>();
            label.font = _font;
            label.fontSize = scaled;
            label.alignment = anchor;
            label.color = color ?? TextColor;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false; // never block buttons/scroll
            var layout = go.AddComponent<LayoutElement>();
            layout.minWidth = 0;
            layout.preferredWidth = 0;
            layout.flexibleWidth = 1;
            layout.minHeight = scaled + 12;
            return label;
        }

        private Button MakeButton(Transform parent, string text, Action onClick,
                                  int fontSize = 20, float height = 60,
                                  bool accent = false)
        {
            height = Mathf.Max(height, 60f); // phone touch floor
            // Long/multiline labels (Continue + last saved) need
            // room for wrapped lines or text overflows the button
            // (fix round 3 portrait inspection).
            {
                float avail = Mathf.Max(160f, CanvasSize.x - 110f);
                int lines = 0;
                foreach (string line in (text ?? "").Split('\n'))
                    lines += Mathf.Max(1, Mathf.CeilToInt(
                        line.Length * fontSize * 0.62f / avail));
                height = Mathf.Max(height,
                    lines * (fontSize + 9f) + 18f);
            }
            var go = new GameObject("Button");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(420, height);
            var image = go.AddComponent<Image>();
            // ColorBlock drives the tint; image stays white or the
            // colour gets squared (near-black buttons, gate item 6).
            image.color = Color.white;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = accent ? AccentColor : ButtonColor;
            colors.highlightedColor = accent ? AccentHover : ButtonHover;
            colors.selectedColor = accent ? AccentHover : ButtonHover;
            colors.pressedColor = ButtonPressed;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = height;
            layout.preferredHeight = height;
            // In a Row, buttons take their text width; in a Column the
            // layout group force-expands them to full width. Equal
            // flexible widths squeezed row buttons and pushed labels
            // off-panel (Loop 3 gate: missing text, unlabeled bars).
            string longest = "";
            foreach (string line in (text ?? "").Split('\n'))
                if (line.Length > longest.Length) longest = line;
            float textWidth = longest.Length * fontSize * 0.62f + 36f;
            layout.preferredWidth = Mathf.Clamp(textWidth, 104f, 340f);
            layout.minWidth = 72f;
            layout.flexibleWidth = 0;
            Text label = Label(go.transform, text, fontSize,
                               TextAnchor.MiddleCenter, TextColor, bold: true);
            Stretch(label.rectTransform);
            // Shrink-to-fit instead of mid-word wraps in squeezed
            // rows (marking/style choice rows on phone).
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 13;
            label.resizeTextMaxSize = label.fontSize;
            go.AddComponent<ButtonFx>(); // Loop 5 press punch
            if (onClick != null) button.onClick.AddListener(() =>
            {
                if (_app != null && _app.Audio != null)
                {
                    _app.Audio.Unlock();
                    _app.Audio.PlayUiClick();
                }
                onClick();
            });
            return button;
        }

        private GameObject Column(Transform parent, float width, float spacing = 10)
        {
            var go = new GameObject("Column");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            // Anchors stretch across the parent; sizeDelta.x must be
            // 0 or the column becomes parentWidth+width and every
            // child overflows the panel (Loop 3 gate root cause).
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.sizeDelta = new Vector2(0, 100);
            rect.anchoredPosition = Vector2.zero;
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.padding = new RectOffset(18, 18, 18, 18);
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return go;
        }

        private GameObject Row(Transform parent, float spacing = 8)
        {
            var go = new GameObject("Row");
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
            var element = go.AddComponent<LayoutElement>();
            element.minHeight = 60;
            element.flexibleWidth = 1;
            return go;
        }

        private Vector2 CanvasSize =>
            _canvas != null
                ? _canvas.GetComponent<RectTransform>().rect.size
                : new Vector2(1280, 720);

        /// <summary>Scrollable column inside a sized panel; returns content.</summary>
        private Transform ScrollColumn(Transform parent, Vector2 panelSize,
                                       string title)
        {
            // Never larger than the canvas (portrait/narrow windows).
            Vector2 canvas = CanvasSize;
            panelSize = new Vector2(
                Mathf.Min(panelSize.x, canvas.x - 24f),
                Mathf.Min(panelSize.y, canvas.y - 24f));
            GameObject panel = Panel(parent, panelSize, PanelColor);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;

            var titleGo = new GameObject("Title");
            titleGo.transform.SetParent(panel.transform, false);
            var titleRect = titleGo.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0, 1);
            titleRect.anchorMax = new Vector2(1, 1);
            titleRect.pivot = new Vector2(0.5f, 1);
            titleRect.sizeDelta = new Vector2(0, 56);
            titleRect.anchoredPosition = Vector2.zero;
            var titleText = titleGo.AddComponent<Text>();
            titleText.font = _font;
            titleText.fontSize = Mathf.RoundToInt(
                (NarrowCanvas ? 23 : 28) * MenuScale);
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 16;
            titleText.resizeTextMaxSize = titleText.fontSize;
            titleText.fontStyle = FontStyle.Bold;
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.color = TextColor;
            titleText.text = title;

            var scrollGo = new GameObject("Scroll");
            scrollGo.transform.SetParent(panel.transform, false);
            var scrollRectTransform = scrollGo.AddComponent<RectTransform>();
            scrollRectTransform.anchorMin = Vector2.zero;
            scrollRectTransform.anchorMax = Vector2.one;
            scrollRectTransform.offsetMin = new Vector2(8, 8);
            scrollRectTransform.offsetMax = new Vector2(-22, -60);
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollGo.transform, false);
            Stretch(viewport.AddComponent<RectTransform>());
            viewport.AddComponent<Image>().color = new Color(0, 0, 0, 0.01f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            scroll.viewport = viewport.GetComponent<RectTransform>();

            GameObject content = Column(viewport.transform, panelSize.x - 40);
            scroll.content = content.GetComponent<RectTransform>();
            // Visible scrollbar so long pages read as scrollable.
            var barGo = new GameObject("Scrollbar");
            barGo.transform.SetParent(panel.transform, false);
            var barRect = barGo.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(1, 0);
            barRect.anchorMax = new Vector2(1, 1);
            barRect.pivot = new Vector2(1, 0.5f);
            barRect.sizeDelta = new Vector2(14, 0);
            barRect.offsetMin = new Vector2(-14, 8);
            barRect.offsetMax = new Vector2(0, -60);
            barGo.AddComponent<Image>().color = Srgb(0.20f, 0.23f, 0.28f);
            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(barGo.transform, false);
            Stretch(handleGo.AddComponent<RectTransform>());
            handleGo.AddComponent<Image>().color = Srgb(0.55f, 0.62f, 0.70f);
            var scrollbar = barGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleGo.GetComponent<RectTransform>();
            scrollbar.targetGraphic = handleGo.GetComponent<Image>();
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility =
                ScrollRect.ScrollbarVisibility.AutoHide;
            return content.transform;
        }

        private InputField MakeInput(Transform parent, string placeholder,
                                     string initial = "", int maxLength = 64)
        {
            var go = new GameObject("Input");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(420, 60);
            var image = go.AddComponent<Image>();
            image.color = Srgb(0.20f, 0.23f, 0.28f);
            var field = go.AddComponent<InputField>();
            field.characterLimit = maxLength;
            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = 60;
            layout.minWidth = 0;
            layout.preferredWidth = 240;
            layout.flexibleWidth = 1;

            Text text = Label(go.transform, "", 20);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(12, 4);
            text.rectTransform.offsetMax = new Vector2(-12, -4);
            text.supportRichText = false;
            Text hint = Label(go.transform, placeholder, 20,
                              TextAnchor.MiddleLeft, DimColor);
            Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(12, 4);
            hint.rectTransform.offsetMax = new Vector2(-12, -4);
            field.textComponent = text;
            field.placeholder = hint;
            field.text = initial ?? "";
            // Gamepad/touch users get the on-screen keyboard.
            var trigger = go.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.Select,
            };
            entry.callback.AddListener(_ =>
            {
                if (InputPoller.LastInputWasGamepad || TouchState.Active)
                    ShowOsk(field);
            });
            trigger.triggers.Add(entry);
            return field;
        }

        private Toggle MakeToggle(Transform parent, string label, bool value,
                                  Action<bool> onChanged)
        {
            GameObject row = Row(parent);
            Label(row.transform, label, 20);
            var go = new GameObject("Toggle");
            go.transform.SetParent(row.transform, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(72, 60);
            var bg = go.AddComponent<Image>();
            bg.color = Srgb(0.38f, 0.42f, 0.50f); // visible unchecked
            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = bg;
            var checkGo = new GameObject("Check");
            checkGo.transform.SetParent(go.transform, false);
            var checkRect = checkGo.AddComponent<RectTransform>();
            checkRect.anchorMin = new Vector2(0.2f, 0.2f);
            checkRect.anchorMax = new Vector2(0.8f, 0.8f);
            checkRect.offsetMin = checkRect.offsetMax = Vector2.zero;
            var check = checkGo.AddComponent<Image>();
            check.color = Srgb(0.45f, 0.85f, 0.40f); // high contrast
            toggle.graphic = check;
            var layout = go.AddComponent<LayoutElement>();
            layout.minWidth = 72;
            layout.preferredWidth = 72;
            layout.minHeight = 56;
            layout.preferredHeight = 56;
            layout.flexibleWidth = 0;
            layout.flexibleHeight = 0;
            ColorBlock toggleColors = toggle.colors;
            toggleColors.normalColor = Color.white;
            toggleColors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
            toggleColors.selectedColor = new Color(1.25f, 1.25f, 1.25f);
            toggle.colors = toggleColors;
            // ON/OFF text inside the toggle: state must be readable
            // without guessing what a filled box means.
            Text state = Label(go.transform, value ? "ON" : "OFF", 16,
                               TextAnchor.MiddleCenter, TextColor,
                               bold: true);
            Stretch(state.rectTransform);
            toggle.isOn = value;
            toggle.onValueChanged.AddListener(v =>
            {
                state.text = v ? "ON" : "OFF";
                if (onChanged != null) onChanged(v);
            });
            return toggle;
        }

        private Slider MakeSlider(Transform parent, string label, float value,
                                  float min, float max,
                                  Action<float> onChanged,
                                  Func<float, string> format = null)
        {
            // Narrow (phone portrait): label on its own line, slider
            // full width below — the one-line row needs 460 units
            // and squeezed/clipped at ~410 canvas units.
            GameObject row = Row(parent);
            Text name = Label(row.transform, label, 20);
            LayoutElement nameLayout =
                name.gameObject.GetComponent<LayoutElement>();
            if (NarrowCanvas)
            {
                nameLayout.minWidth = 0;
                nameLayout.preferredWidth = 0;
                nameLayout.flexibleWidth = 1;
                row = Row(parent);
            }
            else
            {
                nameLayout.minWidth = 230;
                nameLayout.preferredWidth = 230;
                nameLayout.flexibleWidth = 0;
            }
            var go = new GameObject("Slider");
            go.transform.SetParent(row.transform, false);
            go.AddComponent<RectTransform>();
            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = 52;
            layout.minWidth = 140;
            layout.preferredWidth = 260;
            layout.flexibleWidth = 1;
            var slider = go.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            // Track + bright fill + big handle (issue #13).
            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(go.transform, false);
            var trackRect = trackGo.AddComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0, 0.35f);
            trackRect.anchorMax = new Vector2(1, 0.65f);
            trackRect.offsetMin = trackRect.offsetMax = Vector2.zero;
            trackGo.AddComponent<Image>().color = Srgb(0.24f, 0.27f, 0.33f);
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(trackGo.transform, false);
            var fillRect = fillGo.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0, 1);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            fillGo.AddComponent<Image>().color = Srgb(0.45f, 0.85f, 0.40f);
            slider.fillRect = fillRect;
            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(go.transform, false);
            var handleRect = handleGo.AddComponent<RectTransform>();
            // Slider stretches handle anchors vertically; sizeDelta.y
            // adds to that, so keep it 0 (was a 90px white slab).
            handleRect.sizeDelta = new Vector2(24, 0);
            var handleImage = handleGo.AddComponent<Image>();
            handleImage.color = Color.white;
            trackGo.GetComponent<Image>().raycastTarget = false;
            fillGo.GetComponent<Image>().raycastTarget = false;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;

            Text valueLabel = Label(row.transform, "", 20,
                                    TextAnchor.MiddleRight);
            var valueLayout = valueLabel.gameObject.GetComponent<LayoutElement>();
            valueLayout.minWidth = 90;
            valueLayout.preferredWidth = 90;
            valueLayout.flexibleWidth = 0;
            void Refresh(float v) =>
                valueLabel.text = format != null
                    ? format(v) : Mathf.RoundToInt(v * 100) + "%";
            slider.value = value;
            Refresh(value);
            slider.onValueChanged.AddListener(v =>
            {
                Refresh(v);
                onChanged?.Invoke(v);
            });
            return slider;
        }

        private static void Clear(Transform parent)
        {
            // SetActive(false) first: Destroy is deferred, and
            // GetComponentInChildren would otherwise find (and
            // FocusFirst select) a pending-destroy control.
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        // ------------------------------------------------------------ screens

        /// <summary>
        /// Dialogs/OSK are modal: underlying screens (and the dialog
        /// under the OSK) stop receiving raycasts and navigation, so
        /// gamepad focus cannot escape into controls behind them.
        /// </summary>
        private void SetModalState()
        {
            bool oskOpen = _oskRoot != null && _oskRoot.activeSelf;
            bool dialogOpen = DialogOpen;
            foreach (GameObject root in _screens.Values)
            {
                CanvasGroup group = root.GetComponent<CanvasGroup>();
                if (group != null)
                {
                    group.interactable = !dialogOpen && !oskOpen;
                    group.blocksRaycasts = !dialogOpen && !oskOpen;
                }
            }
            if (_dialogRoot != null)
            {
                CanvasGroup group = _dialogRoot.GetComponent<CanvasGroup>();
                if (group != null)
                {
                    group.interactable = !oskOpen;
                    group.blocksRaycasts = !oskOpen;
                }
            }
        }

        public void Show(Screen screen)
        {
            // A screen change closes any dialog/OSK (they must not
            // outlive their target field or the pause menu).
            if (_dialogRoot != null) _dialogRoot.SetActive(false);
            if (_oskRoot != null) _oskRoot.SetActive(false);
            _oskTarget = null;
            _rebindAction = null;
            if (EventSystem.current != null) EventSystem.current.enabled = true;
            Current = screen;
            foreach (KeyValuePair<Screen, GameObject> pair in _screens)
                pair.Value.SetActive(pair.Key == screen);
            if (screen == Screen.None) return;
            switch (screen)
            {
                case Screen.Front: BuildFront(); break;
                case Screen.Home: BuildHome(); break;
                case Screen.Manage: BuildManage(); break;
                case Screen.Settings: BuildSettings(); break;
                case Screen.Pause: BuildPause(); break;
                case Screen.Inventory: BuildInventory(); break;
            }
            SetModalState();
            FocusFirst(_screens[screen]);
            // Loop 5: screen fade-in (alpha only; interactable
            // state is SetModalState's, untouched by the fade).
            _screenFade = 0f;
            CanvasGroup group = _screens[screen]
                .GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 0f;
        }

        public void HideAll() => Show(Screen.None);

        private void FocusFirst(GameObject root)
        {
            if (root == null || EventSystem.current == null) return;
            foreach (Selectable selectable in
                     root.GetComponentsInChildren<Selectable>(false))
            {
                if (!selectable.IsInteractable()) continue;
                EventSystem.current.SetSelectedGameObject(
                    selectable.gameObject);
                return;
            }
        }

        private Transform CenteredColumn(Screen screen, float width)
        {
            Transform root = _screens[screen].transform;
            Clear(root);
            return AutoPanel(root, width, 14);
        }

        /// <summary>
        /// Centred panel that sizes its height to its content (no
        /// fixed 620px slab with a void under the buttons) and never
        /// exceeds the canvas width.
        /// </summary>
        private Transform AutoPanel(Transform parent, float width,
                                    float spacing)
        {
            float panelWidth = Mathf.Min(width + 40f, CanvasSize.x - 24f);
            GameObject panel = Panel(parent, new Vector2(panelWidth, 100),
                                     PanelColor);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.padding = new RectOffset(20, 20, 20, 20);
            var fitter = panel.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return panel.transform;
        }

        private void BuildFront()
        {
            Transform col = CenteredColumn(Screen.Front, 460);
            // Loop 4: block-built logo (tools/make_logo.py, atlas-
            // filled 5x7 glyphs) over the lit preview world.
            Texture2D logoTex = Resources.Load<Texture2D>("logo");
            if (logoTex != null)
            {
                var logoGo = new GameObject("Logo");
                logoGo.transform.SetParent(col, false);
                var logoImg = logoGo.AddComponent<Image>();
                logoImg.sprite = Sprite.Create(logoTex,
                    new Rect(0, 0, logoTex.width, logoTex.height),
                    new Vector2(0.5f, 0.5f));
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
                var logoLayout = logoGo.AddComponent<LayoutElement>();
                logoLayout.minHeight = NarrowCanvas ? 92f : 118f;
                logoLayout.preferredHeight = logoLayout.minHeight;
                logoLayout.flexibleWidth = 1f;
            }
            else
            {
                Label(col, "GoodEnoughCraft", NarrowCanvas ? 27 : 44,
                      TextAnchor.MiddleCenter,
                      TextColor, bold: true);
            }
            Label(col, "Explore · mine · place · build", 18,
                  TextAnchor.MiddleCenter, DimColor);
            MakeButton(col, "Start", () => Show(Screen.Home), 26, 64, accent: true);
            MakeButton(col, "Settings", () =>
            {
                _settingsReturn = Screen.Front;
                _settingsCategory = null;
                Show(Screen.Settings);
            }, 26, 64);
        }

        private void BuildHome()
        {
            Transform root = _screens[Screen.Home].transform;
            Clear(root);
            Transform col = ScrollColumn(root, new Vector2(720, 640), "Home");

            if (_app.Store.TryGetLastContext(out ProfileInfo lp,
                    out WorldInfo lw, out string ls))
            {
                string savedAt = _app.Store.SlotSavedAt(lp.id, lw.id, ls);
                string when = "";
                if (DateTime.TryParse(savedAt, null,
                        System.Globalization.DateTimeStyles.RoundtripKind,
                        out DateTime parsed))
                    when = "\nLast saved " +
                           parsed.ToLocalTime().ToString("MMM d, h:mm tt");
                MakeButton(col,
                    $"Continue — {lp.name} / {lw.name} / {ls}{when}",
                    () => _app.Play(lp, lw, ls), 22, 72, accent: true);
            }

            Label(col, "Profiles", 22, TextAnchor.MiddleLeft, TextColor, true);
            GameObject chips = Row(col);
            foreach (ProfileInfo profile in _app.Store.ListProfiles())
            {
                ProfileInfo captured = profile;
                bool selected = profile.id == _app.SelectedProfileId;
                MakeButton(chips.transform,
                    (selected ? "● " : "") + profile.name,
                    () =>
                    {
                        _app.SelectProfile(captured.id);
                        Show(Screen.Home);
                    }, 18, 56, accent: selected);
            }

            ProfileInfo current = _app.SelectedProfile;
            if (current != null)
            {
                Label(col, $"Worlds — {current.name}", 22,
                      TextAnchor.MiddleLeft, TextColor, true);
                List<WorldInfo> worlds = _app.Store.ListWorlds(current.id);
                if (worlds.Count == 0)
                    Label(col, "No worlds yet. Create one in Manage.", 18,
                          TextAnchor.MiddleLeft, DimColor);
                foreach (WorldInfo world in worlds)
                {
                    WorldInfo captured = world;
                    string slot = _app.Store.PreferredSlot(current.id, world.id);
                    GameObject row = Row(col);
                    Label(row.transform,
                        $"{world.name}  (seed {world.seedText})", 20);
                    MakeButton(row.transform, "Play", () =>
                    {
                        string useSlot = slot.Length > 0
                            ? slot
                            : _app.Store.EnsureSlot(current.id, captured.id, "slot1");
                        _app.Play(current, captured, useSlot);
                    }, 20, 52, accent: true);
                }
            }

            MakeButton(col, "Manage profiles & worlds…",
                       () => Show(Screen.Manage));
            MakeButton(col, "Settings", () =>
            {
                _settingsReturn = Screen.Home;
                _settingsCategory = null;
                Show(Screen.Settings);
            });
            MakeButton(col, "Back", () => Show(Screen.Front));
        }

        private void BuildManage()
        {
            Transform root = _screens[Screen.Manage].transform;
            Clear(root);
            Transform col = ScrollColumn(root, new Vector2(760, 650),
                                         "Manage profiles & worlds");

            Label(col, "Profiles", 22, TextAnchor.MiddleLeft, TextColor, true);
            foreach (ProfileInfo profile in _app.Store.ListProfiles())
            {
                ProfileInfo captured = profile;
                bool selected = profile.id == _app.SelectedProfileId;
                // Narrow: name on its own line; in-row it squeezed
                // to one letter per line beside 4 buttons.
                if (NarrowCanvas)
                    Label(col, (selected ? "● " : "") + profile.name, 20,
                          TextAnchor.MiddleLeft, TextColor, true);
                GameObject row = Row(col);
                if (!NarrowCanvas)
                    Label(row.transform,
                          (selected ? "● " : "") + profile.name, 20);
                MakeButton(row.transform, "Select", () =>
                {
                    _app.SelectProfile(captured.id);
                    Show(Screen.Manage);
                }, 18, 56);
                MakeButton(row.transform, "Rename", () =>
                    ShowPrompt("Rename profile", captured.name, name =>
                    {
                        _app.Store.RenameProfile(captured.id, name);
                        _app.AfterDataChange();
                        Show(Screen.Manage);
                    }), 18, 56);
                MakeButton(row.transform, "Export", () =>
                    _app.ExportProfile(captured), 18, 56);
                MakeButton(row.transform, "Delete", () =>
                    ShowConfirm(
                        $"Delete profile '{captured.name}' and all its worlds?",
                        () =>
                        {
                            _app.Store.DeleteProfile(captured.id);
                            _app.AfterDataChange();
                            Show(Screen.Manage);
                        }), 18, 56);
            }
            GameObject newProfileRow = Row(col);
            InputField newProfileName = MakeInput(newProfileRow.transform,
                                                  "New profile name");
            MakeButton(newProfileRow.transform, "Create profile", () =>
            {
                ProfileInfo created =
                    _app.Store.CreateProfile(newProfileName.text);
                _app.SelectProfile(created.id);
                _app.AfterDataChange();
                Show(Screen.Manage);
            }, 18, 52, accent: true);
            MakeButton(col, "Import profile (.zip)…", () => _app.ImportProfile());

            ProfileInfo current = _app.SelectedProfile;
            if (current != null)
            {
                Label(col, $"Worlds — {current.name}", 22,
                      TextAnchor.MiddleLeft, TextColor, true);
                foreach (WorldInfo world in _app.Store.ListWorlds(current.id))
                {
                    WorldInfo captured = world;
                    Label(col, $"{world.name}  (seed {world.seedText})", 20,
                          TextAnchor.MiddleLeft, TextColor, true);
                    foreach (string slotName in
                             _app.Store.ListSlots(current.id, world.id))
                    {
                        string capturedSlot = slotName;
                        GameObject slotRow = Row(col);
                        Text slotLabel = Label(slotRow.transform,
                            "Slot: " + slotName, 18);
                        slotLabel.gameObject.GetComponent<LayoutElement>()
                            .minWidth = 104;
                        MakeButton(slotRow.transform, "Play", () =>
                            _app.Play(current, captured, capturedSlot), 18, 48,
                            accent: true);
                        MakeButton(slotRow.transform, "Delete slot", () =>
                            ShowConfirm($"Delete slot '{capturedSlot}'?", () =>
                            {
                                _app.Store.DeleteSlot(current.id, captured.id,
                                                      capturedSlot);
                                _app.AfterDataChange();
                                Show(Screen.Manage);
                            }), 18, 56);
                    }
                    GameObject slotCreate = Row(col);
                    InputField slotNameInput = MakeInput(slotCreate.transform,
                                                         "New slot name");
                    MakeButton(slotCreate.transform, "Create slot", () =>
                    {
                        _app.Store.EnsureSlot(current.id, captured.id,
                                              slotNameInput.text);
                        _app.AfterDataChange();
                        Show(Screen.Manage);
                    }, 18, 52);
                    MakeButton(col, $"Delete world '{world.name}'", () =>
                        ShowConfirm(
                            $"Delete world '{captured.name}' and its slots?",
                            () =>
                            {
                                _app.Store.DeleteWorld(current.id, captured.id);
                                _app.AfterDataChange();
                                Show(Screen.Manage);
                            }), 18, 56);
                }
                Label(col, "New world", 20, TextAnchor.MiddleLeft, TextColor, true);
                InputField worldName = MakeInput(col, "World name");
                InputField worldSeed = MakeInput(col,
                    "Seed (number or text, blank = default)");
                MakeButton(col, "Create world", () =>
                {
                    WorldInfo created = _app.Store.CreateWorld(
                        current.id, worldName.text, worldSeed.text);
                    if (created != null)
                        _app.Store.EnsureSlot(current.id, created.id, "slot1");
                    _app.AfterDataChange();
                    Show(Screen.Manage);
                }, 20, 52, accent: true);
            }
            MakeButton(col, "Back", () => Show(Screen.Home));
        }

        // ----------------------------------------------------------- settings

        public void OpenSettings(Screen returnTo)
        {
            _settingsReturn = returnTo;
            _settingsCategory = null;
            Show(Screen.Settings);
        }

        /// <summary>Open a settings category page directly (harness).</summary>
        public void OpenSettingsCategory(string category)
        {
            _settingsCategory = category;
            Show(Screen.Settings);
        }

        private string CategorySummary(string category)
        {
            GameSettings s = _app.Settings;
            switch (category)
            {
                case "interface":
                    return $"Text {Pct(s.menuTextScale)} · Hotbar {Pct(s.hotbarScale)} · Target: {s.targetMarking}";
                case "controls":
                    return $"Left-handed: {OnOff(s.leftHanded)} · Auto-jump: {OnOff(s.AutoJumpEffective(TouchState.TouchDefaultForAutoJump))} · Mouse {s.mouseSensitivity:0.00} · Touch {s.touchSensitivity:0.00}";
                case "audio":
                    return $"Music: {AudioSynth.StyleLabel(s.musicStyle)} · Music {Pct(s.musicVolume)} · Effects {Pct(s.sfxVolume)}";
                case "gameplay":
                    return $"Day/night: {OnOff(s.dayNightCycle)} · Graphics: {s.graphicsQuality} · Shadows: {OnOff(s.shadowsEnabled)}";
                case "profile":
                    return WebFileBridge.IsWebGl
                        ? "Sync folder: not available on WebGL"
                        : "Sync folder: " + (string.IsNullOrEmpty(s.syncFolder)
                            ? "(none)" : s.syncFolder);
                default:
                    return "";
            }
        }

        private static string Pct(float v) => Mathf.RoundToInt(v * 100) + "%";
        private static string OnOff(bool v) => v ? "On" : "Off";

        private void BuildSettings()
        {
            Transform root = _screens[Screen.Settings].transform;
            Clear(root);
            GameSettings s = _app.Settings;
            string profileName = _app.SelectedProfile != null
                ? _app.SelectedProfile.name : "(no profile)";

            if (_settingsCategory == null)
            {
                Transform col = ScrollColumn(root, new Vector2(720, 640),
                                             "Settings — " + profileName);
                (string Id, string Title)[] categories =
                {
                    ("interface", "Interface"),
                    ("controls", "Controls"),
                    ("audio", "Audio & Music"),
                    ("gameplay", "Gameplay"),
                    ("profile", "Profile & Data"),
                };
                foreach ((string id, string title) in categories)
                {
                    string captured = id;
                    MakeButton(col, title + "\n" + CategorySummary(id), () =>
                    {
                        _settingsCategory = captured;
                        Show(Screen.Settings);
                    }, 20, 72);
                }
                MakeButton(col, "Back", () => Show(_settingsReturn));
                return;
            }

            Transform page = ScrollColumn(root, new Vector2(760, 650),
                                          "Settings — " + _settingsCategory);
            switch (_settingsCategory)
            {
                case "interface":
                    MakeSlider(page, "Menu text size", s.menuTextScale, 0.7f, 1.6f,
                        v => { s.menuTextScale = v; _app.SaveSettings(); });
                    Label(page, "Menu text size applies when you leave " +
                                "this page.", 15, TextAnchor.MiddleLeft,
                          DimColor);
                    MakeSlider(page, "Hotbar size", s.hotbarScale, 0.7f, 1.6f,
                        v => { s.hotbarScale = v; _app.SaveSettings(); });
                    MakeSlider(page, "Hotbar text size", s.hotbarTextScale, 0.7f, 1.6f,
                        v => { s.hotbarTextScale = v; _app.SaveSettings(); });
                    MakeToggle(page, "Show coordinates + seed",
                        s.showCoordinates, v =>
                        {
                            s.showCoordinates = v;
                            _app.SaveSettings();
                        });
                    Label(page, "Target marking", 20, TextAnchor.MiddleLeft,
                          TextColor, true);
                    GameObject markingRow = Row(page);
                    foreach (string mode in new[] { "auto", "outline", "highlight", "off" })
                    {
                        string captured = mode;
                        MakeButton(markingRow.transform,
                            (s.targetMarking == mode ? "● " : "") + mode, () =>
                            {
                                s.targetMarking = captured;
                                _app.SaveSettings();
                                Show(Screen.Settings);
                            }, 18, 56, accent: s.targetMarking == mode);
                    }
                    break;

                case "controls":
                    MakeToggle(page, "Left-handed touch controls", s.leftHanded,
                        v => { s.leftHanded = v; _app.SaveSettings(); });
                    MakeToggle(page, "Auto-jump (step up one block)",
                        s.AutoJumpEffective(TouchState.TouchDefaultForAutoJump), v =>
                        {
                            s.autoJumpSet = true;
                            s.autoJump = v;
                            _app.SaveSettings();
                        });
                    MakeSlider(page, "Mouse sensitivity", s.mouseSensitivity,
                        0.03f, 0.4f,
                        v => { s.mouseSensitivitySet = true; s.mouseSensitivity = v; _app.SaveSettings(); },
                        v => v.ToString("0.00"));
                    // Touch pan sensitivity (Wade 2026-12-17:
                    // default lowered 0.09 -> 0.06, slider added).
                    MakeSlider(page, "Touch sensitivity", s.touchSensitivity,
                        0.02f, 0.3f,
                        v => { s.touchSensitivitySet = true; s.touchSensitivity = v; _app.SaveSettings(); },
                        v => v.ToString("0.00"));
                    _lastPadLabel = Label(page,
                        "Last gamepad input: " + InputPoller.LastGamepadInput,
                        18, TextAnchor.MiddleLeft, DimColor);
                    Label(page, "Bindings (select to rebind)", 20,
                          TextAnchor.MiddleLeft, TextColor, true);
                    foreach ((string id, string label) in Bindings.Actions)
                    {
                        string captured = id;
                        GameObject row = Row(page);
                        Label(row.transform, label, 18);
                        MakeButton(row.transform,
                            Bindings.Summary(s, id), () =>
                            {
                                _rebindAction = captured;
                                _rebindReadyAt = Time.time + 0.35f;
                                ShowRebindDialog(label);
                            }, 16, 56);
                    }
                    MakeButton(page, "Reset all bindings to defaults", () =>
                        ShowConfirm("Reset all bindings?", () =>
                        {
                            Bindings.ResetAll(s);
                            InputPoller.InvalidateCache();
                            _app.SaveSettings();
                            Show(Screen.Settings);
                        }));
                    break;

                case "audio":
                    Label(page,
                        _app.Audio != null
                            ? "Now: " + _app.Audio.MusicState
                            : "Music starts after your first tap or click.",
                        16, TextAnchor.MiddleLeft, DimColor);
                    MakeSlider(page, "Music volume", s.musicVolume, 0f, 1f,
                        v =>
                        {
                            s.musicVolume = v;
                            _app.SaveSettings();
                            _app.ApplyAudioSettings();
                        });
                    MakeToggle(page, "Mute music", s.musicMuted, v =>
                    {
                        s.musicMuted = v;
                        _app.SaveSettings();
                        _app.ApplyAudioSettings();
                    });
                    MakeSlider(page, "Sound effects volume", s.sfxVolume, 0f, 1f,
                        v =>
                        {
                            s.sfxVolume = v;
                            _app.SaveSettings();
                            _app.ApplyAudioSettings();
                        });
                    MakeToggle(page, "Mute sound effects", s.sfxMuted, v =>
                    {
                        s.sfxMuted = v;
                        _app.SaveSettings();
                        _app.ApplyAudioSettings();
                    });
                    Label(page, "Music style", 20, TextAnchor.MiddleLeft,
                          TextColor, true);
                    GameObject styleRow = Row(page);
                    foreach (string style in
                             new[] { "meadow", "pines", "shore", "custom", "off" })
                    {
                        string captured = style;
                        MakeButton(styleRow.transform,
                            (s.musicStyle == style ? "● " : "") +
                            AudioSynth.StyleLabel(style), () =>
                            {
                                s.musicStyle = captured;
                                _app.SaveSettings();
                                _app.ApplyAudioSettings();
                                Show(Screen.Settings);
                            }, 16, 56, accent: s.musicStyle == style);
                    }
                    Label(page, "My Music files (mp3/ogg/wav)", 20,
                          TextAnchor.MiddleLeft, TextColor, true);
                    Label(page,
                        "Files play in order as a playlist on desktop " +
                        "and Android. The web build cannot read local " +
                        "files, so Meadow Light plays there instead.",
                        16, TextAnchor.MiddleLeft, DimColor);
                    for (int i = 0; i < s.musicFiles.Count; i++)
                    {
                        int captured = i;
                        GameObject row = Row(page);
                        Label(row.transform, s.musicFiles[i], 16);
                        MakeButton(row.transform, "Remove", () =>
                        {
                            s.musicFiles.RemoveAt(captured);
                            _app.SaveSettings();
                            _app.ApplyAudioSettings();
                            Show(Screen.Settings);
                        }, 16, 44);
                    }
                    GameObject addRow = Row(page);
                    InputField musicPath = MakeInput(addRow.transform,
                        "Path to music file", "", 1024);
                    // Native picker (Wade (e)); typed path remains
                    // as fallback. Hidden on WebGL (no local files).
                    if (!WebFileBridge.IsWebGl)
                        MakeButton(addRow.transform, "Browse…", () =>
                        {
                            _app.PickMusicFile(picked =>
                            {
                                if (picked == null ||
                                    s.musicFiles.Count >= 100) return;
                                s.musicFiles.Add(picked);
                                s.musicStyle = "custom";
                                _app.SaveSettings();
                                _app.ApplyAudioSettings();
                                Show(Screen.Settings);
                            });
                        }, 18, 52);
                    MakeButton(addRow.transform, "Add file", () =>
                    {
                        string path = (musicPath.text ?? "").Trim();
                        if (path.Length > 0 && s.musicFiles.Count < 100)
                        {
                            s.musicFiles.Add(path);
                            s.musicStyle = "custom";
                            _app.SaveSettings();
                            _app.ApplyAudioSettings();
                            Show(Screen.Settings);
                        }
                    }, 18, 52);
                    break;

                case "gameplay":
                    MakeToggle(page, "Day/night cycle (10 minutes)",
                        s.dayNightCycle, v =>
                        {
                            s.dayNightCycle = v;
                            _app.SaveSettings();
                            _app.ApplyDayNight();
                        });
                    Label(page,
                        "Off = permanent noon. On resumes the cycle from " +
                        "the world's saved time.", 16,
                        TextAnchor.MiddleLeft, DimColor);
                    Label(page, "Graphics quality", 20,
                          TextAnchor.MiddleLeft, TextColor, true);
                    GameObject qualityRow = Row(page);
                    foreach (string q in new[]
                             { "auto", "high", "balanced", "low" })
                    {
                        string captured = q;
                        MakeButton(qualityRow.transform,
                            (s.graphicsQuality == q ? "● " : "") + q,
                            () =>
                            {
                                s.graphicsQuality = captured;
                                _app.SaveSettings();
                                RenderQuality.Apply(s, _app.Sun);
                                Show(Screen.Settings);
                            }, 16, 56, accent: s.graphicsQuality == q);
                    }
                    MakeToggle(page, "Sun shadows", s.shadowsEnabled, v =>
                    {
                        s.shadowsEnabled = v;
                        _app.SaveSettings();
                        RenderQuality.Apply(s, _app.Sun);
                    });
                    Label(page,
                        "Auto picks by device (phone = balanced, " +
                        "desktop = high). Lower quality if the frame " +
                        "rate drops.", 16,
                        TextAnchor.MiddleLeft, DimColor);
                    break;

                case "profile":
                    if (WebFileBridge.IsWebGl)
                    {
                        Label(page,
                            "Sync folder is not available in the browser " +
                            "build. Use Export/Import in Manage instead.",
                            18, TextAnchor.MiddleLeft, DimColor);
                    }
                    else
                    {
                        Label(page, "Sync folder", 20,
                              TextAnchor.MiddleLeft, TextColor, true);
                        Label(page,
                            "After every save, GoodEnoughCraft-<profile>.zip " +
                            "is refreshed in this folder.", 16,
                            TextAnchor.MiddleLeft, DimColor);
                        InputField folder = MakeInput(page,
                            "Folder path (blank = off)", s.syncFolder, 1024);
                        MakeButton(page, "Save sync folder", () =>
                        {
                            s.syncFolder = (folder.text ?? "").Trim();
                            _app.SaveSettings();
                            Toast(s.syncFolder.Length == 0
                                ? "Sync folder off."
                                : "Sync folder saved.");
                            Show(Screen.Settings);
                        }, 18, 52, accent: true);
                    }
                    MakeButton(page, "Export this profile (.zip)",
                        () =>
                        {
                            if (_app.SelectedProfile != null)
                                _app.ExportProfile(_app.SelectedProfile);
                        });
                    MakeButton(page, "Import profile (.zip)…",
                        () => _app.ImportProfile());
                    break;
            }
            MakeButton(page, "Back", () =>
            {
                _settingsCategory = null;
                Show(Screen.Settings);
            });
        }

        public void OpenInventory()
        {
            _invSlot = _app.Interactor != null
                ? _app.Interactor.SelectedSlot : 0;
            _invSearch = "";
            _invCategory = "All";
            Show(Screen.Inventory);
        }

        /// <summary>Creative inventory (Round A): categories +
        /// search, tap a block to assign it to the chosen hotbar
        /// slot. Assignments persist per profile.</summary>
        private void BuildInventory()
        {
            Transform root = _screens[Screen.Inventory].transform;
            Clear(root);
            Transform col = ScrollColumn(root, new Vector2(780, 680),
                                         "Creative Inventory");
            // Hotbar slot rows: five across, three on narrow
            // (five squeezed slots 5/0 off-panel in portrait).
            int slotsPerRow = NarrowCanvas ? 3 : 5;
            for (int rowStart = 0; rowStart < Blocks.HotbarSlots;
                 rowStart += slotsPerRow)
            {
                GameObject slotRow = Row(col);
                for (int i = rowStart;
                     i < Mathf.Min(rowStart + slotsPerRow,
                                   Blocks.HotbarSlots); i++)
                {
                    int captured = i;
                    byte assigned = Blocks.HotbarBlock(
                        _app.Settings, i);
                    MakeButton(slotRow.transform,
                        (i == _invSlot ? "● " : "") + ((i + 1) % 10) +
                        " " + Blocks.Name(assigned), () =>
                        {
                            _invSlot = captured;
                            Show(Screen.Inventory);
                        }, 15, 56, accent: i == _invSlot);
                }
            }
            int catsPerRow = NarrowCanvas ? 3 : Blocks.Categories.Length;
            for (int catStart = 0; catStart < Blocks.Categories.Length;
                 catStart += catsPerRow)
            {
                GameObject catRow = Row(col);
                for (int ci = catStart;
                     ci < Mathf.Min(catStart + catsPerRow,
                                    Blocks.Categories.Length); ci++)
                {
                string cat = Blocks.Categories[ci];
                string captured = cat;
                MakeButton(catRow.transform,
                    (cat == _invCategory ? "● " : "") + cat, () =>
                    {
                        _invCategory = captured;
                        Show(Screen.Inventory);
                    }, 16, 52, accent: cat == _invCategory);
                }
            }
            GameObject searchRow = Row(col);
            InputField search = MakeInput(searchRow.transform,
                "Search blocks", _invSearch, 32);
            MakeButton(searchRow.transform, "Search", () =>
            {
                _invSearch = (search.text ?? "").Trim();
                if (_invSearch.Length > 32)
                    _invSearch = _invSearch.Substring(0, 32);
                Show(Screen.Inventory);
            }, 17, 52);
            MakeButton(searchRow.transform, "Clear", () =>
            {
                _invSearch = "";
                Show(Screen.Inventory);
            }, 17, 52);
            var blocks = Blocks.Filter(_invCategory, _invSearch);
            if (blocks.Count == 0)
                Label(col, "No blocks match.", 18,
                      TextAnchor.MiddleCenter, DimColor);
            int perRow = NarrowCanvas ? 2 : 4;
            for (int start = 0; start < blocks.Count; start += perRow)
            {
                GameObject blockRow = Row(col);
                for (int i = start;
                     i < Mathf.Min(start + perRow, blocks.Count); i++)
                {
                    byte id = blocks[i];
                    bool inSlot = Blocks.HotbarBlock(
                        _app.Settings, _invSlot) == id;
                    MakeButton(blockRow.transform,
                        (inSlot ? "● " : "") + Blocks.Name(id) +
                        "\n" + Blocks.Category(id), () =>
                        {
                            if (_app.Interactor != null &&
                                _app.Interactor.AssignHotbar(_invSlot, id))
                            {
                                _app.Interactor.SetSelectedSlot(_invSlot);
                                _app.SaveSettings();
                                Toast(Blocks.Name(id) +
                                      " → slot " +
                                      ((_invSlot + 1) % 10));
                            }
                            Show(Screen.Inventory);
                        }, 17, 64, accent: inSlot);
                }
            }
            MakeButton(col, "Done", () => _app.CloseInventory(),
                       22, 60, accent: true);
        }

        private void BuildPause()
        {
            // Scrollable: Round A seed/time rows made the pause
            // panel taller than a 390px phone landscape screen.
            Transform root = _screens[Screen.Pause].transform;
            Clear(root);
            Transform col = ScrollColumn(root, new Vector2(520, 640),
                                         "Paused");
            Label(col, _app.SessionLabel, 18, TextAnchor.MiddleCenter, DimColor);
            Label(col, "Seed: " + _app.SessionSeedText +
                       "  (" + _app.SessionSeed + ")",
                  16, TextAnchor.MiddleCenter, DimColor);
            Label(col, "Time of day", 18, TextAnchor.MiddleCenter,
                  TextColor, true);
            GameObject timeRow = Row(col);
            foreach ((string label, float t) in new[]
                     { ("Sunrise", 0.25f), ("Noon", 0.5f),
                       ("Sunset", 0.75f), ("Night", 0.0f) })
            {
                float captured = t;
                MakeButton(timeRow.transform, label, () =>
                {
                    _app.SetTimeOfDay(captured);
                    Toast("Time set: " + label);
                }, 17, 52);
            }
            MakeButton(col, "Resume", () => _app.ResumeGame(), 24, 60,
                       accent: true);
            MakeButton(col, "Settings", () => OpenSettings(Screen.Pause), 24, 60);
            MakeButton(col, "Save now", () =>
            {
                bool ok = _app.SaveSession(showToast: true, force: true);
                if (ok) Toast("Saved ✓  " + _app.SessionLabel);
            }, 24, 60);
            MakeButton(col, "Save & quit to title", () => _app.QuitToTitle(), 24, 60);
        }

        // ------------------------------------------------------------ dialogs

        private void BuildDialog(Transform canvas)
        {
            _dialogRoot = new GameObject("Dialog");
            _dialogRoot.transform.SetParent(canvas, false);
            Stretch(_dialogRoot.AddComponent<RectTransform>());
            var dim = _dialogRoot.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.55f);
            _dialogRoot.AddComponent<CanvasGroup>();
            _dialogRoot.SetActive(false);
        }

        private Transform DialogColumn(string title)
        {
            Clear(_dialogRoot.transform);
            _dialogRoot.SetActive(true);
            SetModalState();
            Transform column = AutoPanel(_dialogRoot.transform, 520, 14);
            Label(column, title, 24, TextAnchor.MiddleCenter,
                  TextColor, true);
            return column;
        }

        public void CloseDialog()
        {
            _dialogRoot.SetActive(false);
            _rebindAction = null;
            if (EventSystem.current != null) EventSystem.current.enabled = true;
            SetModalState();
            if (Current != Screen.None && !_oskRoot.activeSelf)
                FocusFirst(_screens[Current]);
        }

        public void ShowMessage(string title, string message)
        {
            Transform col = DialogColumn(title);
            Label(col, message, 19, TextAnchor.MiddleCenter);
            MakeButton(col, "OK", CloseDialog, 20, 56, accent: true);
            FocusFirst(_dialogRoot);
        }

        public void ShowConfirm(string message, Action onConfirm)
        {
            Transform col = DialogColumn("Confirm");
            Label(col, message, 20, TextAnchor.MiddleCenter);
            GameObject row = Row(col);
            MakeButton(row.transform, "Cancel", CloseDialog, 20, 56);
            MakeButton(row.transform, "Confirm", () =>
            {
                CloseDialog();
                onConfirm?.Invoke();
            }, 20, 56, accent: true);
            FocusFirst(_dialogRoot);
        }

        public void ShowPrompt(string title, string initial,
                               Action<string> onSubmit)
        {
            Transform col = DialogColumn(title);
            InputField field = MakeInput(col, title, initial);
            GameObject row = Row(col);
            MakeButton(row.transform, "Cancel", CloseDialog, 20, 56);
            MakeButton(row.transform, "Keyboard", () => ShowOsk(field), 20, 56);
            MakeButton(row.transform, "OK", () =>
            {
                string value = field.text;
                CloseDialog();
                onSubmit?.Invoke(value);
            }, 20, 56, accent: true);
            FocusFirst(_dialogRoot);
        }

        private void ShowRebindDialog(string actionLabel)
        {
            Transform col = DialogColumn("Rebind: " + actionLabel);
            // Capture must not race UI submit/cancel: with the
            // EventSystem disabled, Space/Enter/ButtonSouth/clicks
            // are captured as bindings instead of activating Cancel.
            // Esc (keyboard) cancels.
            if (EventSystem.current != null) EventSystem.current.enabled = false;
            _rebindLabel = Label(col,
                "Press a key, mouse button, or gamepad control…\n" +
                "Esc cancels. The other device category keeps its defaults.",
                19, TextAnchor.MiddleCenter);
            MakeButton(col, "Cancel", CloseDialog, 20, 56);
            FocusFirst(_dialogRoot);
        }

        // ---------------------------------------------------------------- OSK

        private void BuildOsk(Transform canvas)
        {
            _oskRoot = new GameObject("OnScreenKeyboard");
            _oskRoot.transform.SetParent(canvas, false);
            var rect = _oskRoot.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0);
            rect.anchorMax = new Vector2(0.5f, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.sizeDelta = new Vector2(760, 320);
            rect.anchoredPosition = new Vector2(0, 10);
            var image = _oskRoot.AddComponent<Image>();
            image.color = PanelColor;
            _oskRoot.AddComponent<CanvasGroup>();
            _oskRoot.SetActive(false);
        }

        public void ShowOsk(InputField target)
        {
            _oskTarget = target;
            Clear(_oskRoot.transform);
            _oskRoot.SetActive(true);
            SetModalState();
            GameObject column = Column(_oskRoot.transform, 720, 6);
            string[] rows =
            {
                "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM-_",
            };
            foreach (string rowText in rows)
            {
                GameObject row = Row(column.transform, 4);
                foreach (char c in rowText)
                {
                    char captured = c;
                    MakeButton(row.transform, c.ToString(), () =>
                    {
                        if (_oskTarget != null &&
                            _oskTarget.text.Length < _oskTarget.characterLimit)
                            _oskTarget.text += captured;
                    }, 20, 56);
                }
            }
            GameObject bottom = Row(column.transform, 4);
            MakeButton(bottom.transform, "Space", () =>
            {
                if (_oskTarget != null &&
                    _oskTarget.text.Length < _oskTarget.characterLimit)
                    _oskTarget.text += " ";
            }, 18, 56);
            MakeButton(bottom.transform, "Backspace", () =>
            {
                if (_oskTarget != null && _oskTarget.text.Length > 0)
                    _oskTarget.text =
                        _oskTarget.text.Substring(0, _oskTarget.text.Length - 1);
            }, 18, 56);
            MakeButton(bottom.transform, "Done", () =>
            {
                _oskRoot.SetActive(false);
                InputField target = _oskTarget;
                _oskTarget = null;
                SetModalState();
                if (target != null && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(
                        target.gameObject);
            }, 18, 56, accent: true);
            FocusFirst(_oskRoot);
        }

        // --------------------------------------------------------------- toast

        private void BuildToast(Transform canvas)
        {
            var go = new GameObject("Toast");
            go.transform.SetParent(canvas, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0);
            rect.anchorMax = new Vector2(0.5f, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.sizeDelta = new Vector2(900, 64);
            rect.anchoredPosition = new Vector2(0, 18);
            var image = go.AddComponent<Image>();
            image.color = new Color(0, 0, 0, 0.85f);
            image.raycastTarget = false;
            var textGo = new GameObject("ToastText");
            textGo.transform.SetParent(go.transform, false);
            Stretch(textGo.AddComponent<RectTransform>());
            _toastText = textGo.AddComponent<Text>();
            _toastText.font = _font;
            _toastText.fontSize = 24;
            _toastText.alignment = TextAnchor.MiddleCenter;
            _toastText.color = TextColor;
            _toastText.raycastTarget = false;
            _toastText.transform.parent.gameObject.SetActive(false);
        }

        public void Toast(string message)
        {
            _toastText.text = message;
            _toastText.transform.parent.gameObject.SetActive(true);
            _toastUntil = Time.time + 4f;
        }

        // -------------------------------------------------------------- update

        /// <summary>Keep the focused control inside its ScrollRect.</summary>
        private void EnsureSelectedVisible(GameObject selected)
        {
            if (selected == null) return;
            ScrollRect scroll = selected.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null ||
                scroll.viewport == null)
                return;
            RectTransform content = scroll.content;
            float contentHeight = content.rect.height;
            float viewHeight = scroll.viewport.rect.height;
            if (contentHeight <= viewHeight + 1f) return;
            var rect = selected.GetComponent<RectTransform>();
            if (rect == null) return;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (Vector3 corner in corners)
            {
                float y = content.InverseTransformPoint(corner).y;
                top = Mathf.Max(top, y);
                bottom = Mathf.Min(bottom, y);
            }
            // Content pivot is top-centre: y <= 0 going down.
            float itemTop = -top;
            float itemBottom = -bottom;
            float maxOffset = contentHeight - viewHeight;
            float offset = (1f - scroll.verticalNormalizedPosition) * maxOffset;
            if (itemTop < offset) offset = itemTop;
            else if (itemBottom > offset + viewHeight)
                offset = itemBottom - viewHeight;
            else return;
            scroll.verticalNormalizedPosition =
                1f - Mathf.Clamp(offset, 0f, maxOffset) / maxOffset;
        }

        private void Update()
        {
            // Loop 5 transitions.
            if (_heldFade < 0f)
            {
                if (_screenFade < 1f && Current != Screen.None)
                {
                    _screenFade = Mathf.Min(1f,
                        _screenFade + Time.deltaTime / 0.18f);
                    CanvasGroup group = _screens[Current]
                        .GetComponent<CanvasGroup>();
                    if (group != null) group.alpha = _screenFade;
                }
                if (_fadeFlash >= 0f && _fadeOverlay != null)
                {
                    _fadeFlash += Time.deltaTime / 0.35f;
                    float a = _fadeFlash >= 1f ? 0f
                        : Mathf.Sin(Mathf.Clamp01(_fadeFlash) *
                                    Mathf.PI) * 0.85f;
                    _fadeOverlay.color = new Color(0f, 0f, 0f, a);
                    if (_fadeFlash >= 1f) _fadeFlash = -1f;
                }
            }
            if (UnityEngine.Screen.width != _lastScreenSize.x ||
                UnityEngine.Screen.height != _lastScreenSize.y)
            {
                ApplyCanvasScale();
                if (Current != Screen.None && !DialogOpen)
                    Show(Current);
            }
            // Real mouse/keyboard use in menus marks the device, so
            // click-to-lock and prompts unstuck after pad/touch use.
            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame ||
                                  mouse.rightButton.wasPressedThisFrame))
                InputPoller.NoteKeyboardMouse();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame &&
                _rebindAction == null)
                InputPoller.NoteKeyboardMouse();

            if (_toastText != null &&
                _toastText.transform.parent.gameObject.activeSelf &&
                Time.time > _toastUntil)
                _toastText.transform.parent.gameObject.SetActive(false);

            if (_lastPadLabel != null && Current == Screen.Settings)
                _lastPadLabel.text =
                    "Last gamepad input: " + InputPoller.LastGamepadInput;

            if (_rebindAction != null)
            {
                if (Time.time < _rebindReadyAt) return;
                string spec = InputPoller.CaptureNextInput();
                if (spec != null)
                {
                    if (spec != "key:Escape")
                    {
                        if (Bindings.Rebind(_app.Settings,
                                            _rebindAction, spec))
                        {
                            InputPoller.InvalidateCache();
                            _app.SaveSettings();
                        }
                        else
                            Toast("That input is already used by " +
                                  "another action.");
                    }
                    _rebindAction = null;
                    CloseDialog();
                    Show(Screen.Settings);
                }
                return;
            }

            // Safety re-focus: gamepad users must never lose the cursor.
            if (Current != Screen.None && EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == null &&
                (InputPoller.LastInputWasGamepad || Gamepad.current != null))
            {
                GameObject root = DialogOpen ? _dialogRoot
                    : _oskRoot.activeSelf ? _oskRoot
                    : _screens[Current];
                FocusFirst(root);
            }

            if (EventSystem.current != null)
            {
                GameObject selected =
                    EventSystem.current.currentSelectedGameObject;
                if (selected != _lastSelected)
                {
                    _lastSelected = selected;
                    EnsureSelectedVisible(selected);
                }
            }
        }
    }
}
