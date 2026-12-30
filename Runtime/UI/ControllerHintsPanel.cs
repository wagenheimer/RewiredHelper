using System;
using System.Collections.Generic;

using Rewired;

using TMPro;

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Wagenheimer.RewiredHelper.UI
{
    /// <summary>
    /// The standard way to teach the gamepad: a small panel in a corner with the pictures of the buttons of the gamepad in use
    /// (Xbox, PlayStation, Switch...) and what each one does. It shows for some seconds when the player takes the gamepad and
    /// on every new scene or context, never stops the game and never catches a click. It replaces the old Controller Help dialog
    /// (<see cref="ControllerHelpRowBuilder"/>, <see cref="RewiredInputManager.OnShowControllerHelp"/>).
    ///
    /// Created by Tools > Wagenheimer > Rewired Helper > Setup > Create Controller Hints Panel. The object has its own overlay
    /// canvas and this component builds the lines at runtime from <see cref="Hints"/>, so there is no prefab or art to wire.
    /// <code>ControllerHintsPanel.SetContext("level"); // also show the hints whose context is "level"</code>
    /// </summary>
    [AddComponentMenu("Rewired Helper/Controller Hints Panel")]
    [RequireComponent(typeof(Canvas))]
    [DisallowMultipleComponent]
    public class ControllerHintsPanel : MonoBehaviour
    {
        private const float FadeSeconds = 0.3f;
        private const float MinFontScale = 0.5f; // a long translation shrinks down to half the size instead of being cut

        [Tooltip("Lines in the order they fill the panel, column by column. Lines whose action has no gamepad button stay hidden.")]
        [SerializeField] private List<ControllerHint> hints = new List<ControllerHint>();

        [Header("When")]
        [Tooltip("Seconds on the screen each time it appears. 0 = stays while the gamepad is in use.")]
        [SerializeField, Min(0f)] private float showSeconds = 7f;

        [Header("Where (units of the canvas, 1080 high)")]
        [SerializeField] private TextAnchor corner = TextAnchor.LowerLeft;
        [SerializeField] private Vector2 margin = Vector2.zero;
        [SerializeField, Min(1)] private int rows = 2;
        [SerializeField] private Vector2 cellSize = new Vector2(168f, 46f);
        [SerializeField] private float glyphSize = 40f;

        [Header("Look")]
        [SerializeField] private Color background = new Color(0.06f, 0.06f, 0.08f, 0.78f);
        [Tooltip("Optional panel art (sliced). Empty = plain colour.")]
        [SerializeField] private Sprite backgroundSprite;
        [SerializeField] private Color textColor = Color.white;
        [Tooltip("Empty = the default font of TextMesh Pro.")]
        [SerializeField] private TMP_FontAsset font;
        [Tooltip("I2 Localization term with the font of each language. Empty = the font above in every language.")]
        [SerializeField] private string fontTerm;
        [SerializeField] private float fontSize = 25f;

        /// <summary>
        /// Writes the text of a line: (label, hint, font term). The default writes the English label; the I2 integration
        /// assembly of this package replaces it. Set your own to use another localization system.
        /// </summary>
        public static Action<TMP_Text, ControllerHint, string> LabelBinder { get; set; } = WriteEnglish;

        /// <summary>The name given to <see cref="SetContext"/>, or null.</summary>
        public static string Context { get; private set; }

        private static ControllerHintsPanel _instance;

        /// <summary>What a built line needs to be refreshed.</summary>
        private sealed class Line
        {
            public ControllerHint Hint;
            public GameObject Root;
            public Image Glyph, SecondGlyph;
        }

        private readonly List<Line> _lines = new List<Line>();
        private CanvasGroup _group;
        private bool _isPending = true;  // waits for a moment when it may show
        private bool _isVisible;
        private bool _isBlocked;         // hidden for now: a window opened over the game, or the scene does not allow the help
        private float _hideAt;
        private int _controllerId = -1;  // the pictures on the panel belong to this gamepad
        private bool _hasWarned;

        /// <summary>The lines. After changing them at runtime call <see cref="Rebuild"/>.</summary>
        public List<ControllerHint> Hints => hints;

        public bool IsVisible => _isVisible && !_isBlocked;

        /// <summary>
        /// Says where the player is ("level", "map"...; null = nowhere special) and shows the panel again with the hints of that
        /// context. It stays until the next call, so call it on every screen that has hints of its own, and with null on leaving.
        /// </summary>
        public static void SetContext(string context)
        {
            if (string.Equals(Context, context, StringComparison.Ordinal)) return;
            Context = context;
            ShowAgain();
        }

        /// <summary>Shows the panel again, for example from a "Controls" button. Only appears while a gamepad is in use.</summary>
        public static void ShowAgain()
        {
            if (_instance != null) _instance._isPending = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() // they survive into the next Play session with the domain reload off
        {
            Context = null;
            _instance = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                // A second one, from a scene opened again while the first persisted: two panels would overlap.
                Destroy(gameObject);
                return;
            }

            _instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Rebuild();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _isPending = true;

        private void Update()
        {
            RewiredInputManager manager = RewiredInputManager.Instance;
            if (manager == null || !manager.IsGamepadInUse)
            {
                _isVisible = false;
                _isPending = true;
                Fade();
                return;
            }

            Controller gamepad = CurrentGamepad(manager);
            if (gamepad != null && gamepad.id != _controllerId)
            {
                _controllerId = gamepad.id; // the player took another gamepad: other pictures
                _isPending = true;
            }

            // The time keeps running while blocked, so closing a window does not bring back an old panel.
            _isBlocked = !manager.CanShowControllerHints;
            if (_isPending && !_isBlocked)
            {
                _isPending = false;
                Show(gamepad);
            }

            // Real time: the game may be paused or in slow motion.
            if (_isVisible && showSeconds > 0f && Time.unscaledTime > _hideAt) _isVisible = false;
            Fade();
        }

        private void Fade()
        {
            float goal = IsVisible ? 1f : 0f;
            if (_group.alpha != goal) _group.alpha = Mathf.MoveTowards(_group.alpha, goal, Time.unscaledDeltaTime / FadeSeconds);
        }

        private static Controller CurrentGamepad(RewiredInputManager manager)
        {
            Controller last = manager.LastActiveController;
            if (last != null && last.type == ControllerType.Joystick) return last;
            IList<Joystick> all = ReInput.controllers.Joysticks;
            return all.Count > 0 ? all[0] : null;
        }

        private void Show(Controller gamepad)
        {
            string scene = SceneManager.GetActiveScene().name;
            var shown = new HashSet<Sprite>();
            foreach (Line line in _lines)
            {
                Sprite glyph = line.Hint.AppliesTo(Context, scene) ? FindGlyph(gamepad, line.Hint.action) : null;
                // Two actions on the same button (menu navigation and pointer on the left stick) would be the same picture twice.
                bool isShown = glyph != null && shown.Add(glyph);
                line.Root.SetActive(isShown);
                if (!isShown) continue;

                line.Glyph.sprite = glyph;
                Sprite second = FindGlyph(gamepad, line.Hint.secondAction);
                line.SecondGlyph.sprite = second;
                line.SecondGlyph.gameObject.SetActive(second != null);
            }

            _isVisible = shown.Count > 0;
            _hideAt = Time.unscaledTime + showSeconds;
            if (_isVisible || _hasWarned || hints.Count == 0) return;
            _hasWarned = true;
            Debug.LogWarning("[RewiredHelper] Controller hints: no picture found for this gamepad. Install the glyphs (Window > Rewired > " +
                             "Extras > Glyphs > Install) and check that the actions of the panel are mapped to the gamepad.", this);
        }

        /// <summary>
        /// The picture of the gamepad element an action is mapped to, from Rewired's glyph provider. Asked for one gamepad only,
        /// so a key or mouse button of the same action can never appear here.
        /// </summary>
        private static Sprite FindGlyph(Controller gamepad, string action)
        {
            if (gamepad == null || string.IsNullOrEmpty(action) || !ReInput.isReady) return null;
            if (ReInput.mapping.GetAction(action) == null) return null; // asking the maps for an unknown name logs a warning
            ActionElementMap map = ReInput.players.GetPlayer(0).controllers.maps.GetFirstElementMapWithAction(gamepad, action, true);
            return map != null ? map.elementIdentifierGlyph as Sprite : null;
        }

        /// <summary>Builds the lines again from <see cref="Hints"/>.</summary>
        public void Rebuild()
        {
            if (_group != null) Destroy(_group.gameObject);
            _lines.Clear();

            Vector2 anchor = AnchorOf(corner);
            RectTransform panel = NewRect("Panel", transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = anchor;
            // The margin always points to the inside of the screen.
            panel.anchoredPosition = new Vector2(anchor.x > 0.5f ? -margin.x : margin.x, anchor.y > 0.5f ? -margin.y : margin.y);
            _group = panel.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = _group.interactable = false;

            var image = panel.gameObject.AddComponent<Image>();
            image.color = background;
            image.sprite = backgroundSprite;
            image.type = backgroundSprite != null ? Image.Type.Sliced : Image.Type.Simple;

            var grid = panel.gameObject.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(10, 6, 6, 6);
            grid.cellSize = cellSize;
            grid.spacing = new Vector2(10f, 0f); // keeps a long text away from the picture of the next column
            grid.startAxis = GridLayoutGroup.Axis.Vertical; // fills a column, then the next: fewer hints make a narrower panel
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = Mathf.Max(1, rows);
            var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            foreach (ControllerHint hint in hints)
                if (hint != null) _lines.Add(BuildLine(panel, hint));

            _isVisible = false;
            _isPending = true;
        }

        private Line BuildLine(Transform panel, ControllerHint hint)
        {
            RectTransform root = NewRect(hint.action, panel);
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            var line = new Line { Hint = hint, Root = root.gameObject, Glyph = BuildGlyph(root), SecondGlyph = BuildGlyph(root) };

            var label = NewRect("Label", root).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.color = textColor;
            label.alignment = TextAlignmentOptions.Left;
            label.enableAutoSizing = true;
            label.fontSizeMax = fontSize;
            label.fontSizeMin = fontSize * MinFontScale;
            label.raycastTarget = false;
            var room = label.gameObject.AddComponent<LayoutElement>();
            room.preferredWidth = 0f;
            room.flexibleWidth = 1f; // what the pictures leave
            room.preferredHeight = cellSize.y;
            LabelBinder(label, hint, fontTerm);
            return line;
        }

        private Image BuildGlyph(Transform parent)
        {
            var image = NewRect("Glyph", parent).gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            var size = image.gameObject.AddComponent<LayoutElement>();
            size.minWidth = size.preferredWidth = size.preferredHeight = glyphSize;
            return image;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>UpperLeft (0, 1) ... LowerRight (1, 0): TextAnchor goes left to right, top to bottom.</summary>
        public static Vector2 AnchorOf(TextAnchor corner) => new Vector2((int)corner % 3 * 0.5f, 1f - (int)corner / 3 * 0.5f);

        /// <summary>The English label, or the name of the action when it has none.</summary>
        public static void WriteEnglish(TMP_Text label, ControllerHint hint, string fontTerm) =>
            label.text = string.IsNullOrEmpty(hint.label) ? hint.action : hint.label;
    }
}
