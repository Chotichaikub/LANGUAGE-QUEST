using System;
using UnityEngine;
using UnityEngine.UIElements;
using Unity.Scripting.LifecycleManagement;

namespace LanguageQuest.Client.UI
{
    /// <summary>What the dialogue box shows. Built by the dialogue controller; the panel only renders it.</summary>
    public sealed class DialogueView
    {
        public string Speaker;
        public string Line;
        public string Translation;
        public string Hint;
        public bool ShowTranslation;
        public bool ShowHint;

        /// <summary>Choice texts (null/empty = no choices).</summary>
        public string[] Choices;

        /// <summary>Thai translations of the choices, same order (optional).</summary>
        public string[] ChoiceTranslations;

        /// <summary>The player's picked answer while feedback is shown.</summary>
        public string PlayerAnswer;

        /// <summary>best | ok | poor while feedback is shown, otherwise null.</summary>
        public string FeedbackQuality;
        public string FeedbackTitle;
        public string FeedbackText;

        /// <summary>Label of the continue button (null = hidden).</summary>
        public string ContinueLabel;

        /// <summary>Show a one-line text box (typed answers); Continue/Enter submits it.</summary>
        public bool TextInput;

        /// <summary>Placeholder shown above the text box.</summary>
        public string TextPrompt;

        /// <summary>Hide what is typed (passwords).</summary>
        public bool PasswordInput;
    }

    /// <summary>
    /// Dialogue box + interaction prompt, built with UI Toolkit in code (no UXML) on this GameObject's UIDocument.
    /// Uses a Thai-capable font (Sarabun) for every text element. Raises events; holds no dialogue logic.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class DialoguePanel : MonoBehaviour
    {
        [Tooltip("Font with Thai + Latin glyphs (Assets/Art/Fonts/Sarabun-Regular.ttf).")]
        [SerializeField] private Font font = null;

        [NoAutoStaticsCleanup] private static readonly Color BoxColor = new Color(0.07f, 0.09f, 0.15f, 0.93f);
        [NoAutoStaticsCleanup] private static readonly Color TextColor = new Color(0.97f, 0.97f, 0.97f);
        [NoAutoStaticsCleanup] private static readonly Color MutedColor = new Color(0.74f, 0.78f, 0.86f);
        [NoAutoStaticsCleanup] private static readonly Color AccentColor = new Color(1f, 0.72f, 0.3f);
        [NoAutoStaticsCleanup] private static readonly Color HintColor = new Color(1f, 0.9f, 0.55f);
        [NoAutoStaticsCleanup] private static readonly Color BestColor = new Color(0.45f, 0.85f, 0.45f);
        [NoAutoStaticsCleanup] private static readonly Color OkColor = new Color(0.98f, 0.8f, 0.35f);
        [NoAutoStaticsCleanup] private static readonly Color PoorColor = new Color(1f, 0.5f, 0.45f);

        private VisualElement _root;
        private Label _prompt;
        private VisualElement _box;
        private Label _speaker;
        private Button _translationToggle;
        private Button _hintToggle;
        private Label _line;
        private Label _translation;
        private Label _hint;
        private VisualElement _feedback;
        private Label _answer;
        private Label _feedbackTitle;
        private Label _feedbackText;
        private VisualElement _choices;
        private Button _continue;
        private Label _inputPrompt;
        private TextField _input;
        private Label _stats;

        public event Action<int> ChoiceClicked;
        public event Action ContinueClicked;
        public event Action CloseClicked;
        public event Action TranslationToggled;
        public event Action HintToggled;

        public bool IsBuilt => _root != null;

        /// <summary>Current content of the answer text box.</summary>
        public string TextValue => _input != null ? _input.value : string.Empty;

        /// <summary>True while the answer text box is visible (keyboard shortcuts are then disabled).</summary>
        public bool TextInputVisible { get; private set; }

        /// <summary>Top-right badge with level / EXP / coins (null or empty hides it).</summary>
        private readonly System.Collections.Generic.Dictionary<VisualElement, int> _baseFontSizes =
            new System.Collections.Generic.Dictionary<VisualElement, int>();
        private float _textScale = 1f;

        /// <summary>Text size multiplier from the player's settings (Phase 8); applies to every label and button.</summary>
        public void SetTextScale(float scale)
        {
            _textScale = Mathf.Clamp(scale, 0.5f, 2f);
            foreach (var pair in _baseFontSizes) pair.Key.style.fontSize = Mathf.RoundToInt(pair.Value * _textScale);
        }

        private void SetFontSize(VisualElement element, int size)
        {
            _baseFontSizes[element] = size;
            element.style.fontSize = Mathf.RoundToInt(size * _textScale);
        }

        public void SetStats(string text)
        {
            if (!EnsureBuilt()) return;
            _stats.text = text ?? "";
            _stats.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void OnEnable() => EnsureBuilt();

        public void SetPrompt(string text)
        {
            if (!EnsureBuilt()) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show && _prompt.text != text) _prompt.text = text;
            _prompt.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void ShowLoading(string speaker)
        {
            if (!EnsureBuilt()) return;
            Show(new DialogueView { Speaker = speaker, Line = "...", Translation = "กำลังโหลดบทสนทนา", ShowTranslation = true });
            _continue.style.display = DisplayStyle.None;
        }

        public void Show(DialogueView view)
        {
            if (!EnsureBuilt() || view == null) return;

            _box.style.display = DisplayStyle.Flex;
            _speaker.text = view.Speaker ?? "";
            _line.text = view.Line ?? "";
            SetText(_translation, view.ShowTranslation ? view.Translation : null);
            SetText(_hint, view.ShowHint && !string.IsNullOrEmpty(view.Hint) ? "คำใบ้: " + view.Hint : null);

            _translationToggle.text = view.ShowTranslation ? "ซ่อนคำแปล (T)" : "แสดงคำแปล (T)";
            _hintToggle.style.display = string.IsNullOrEmpty(view.Hint) ? DisplayStyle.None : DisplayStyle.Flex;
            _hintToggle.text = view.ShowHint ? "ซ่อนคำใบ้ (H)" : "คำใบ้ (H)";

            bool feedback = !string.IsNullOrEmpty(view.FeedbackQuality);
            _feedback.style.display = feedback ? DisplayStyle.Flex : DisplayStyle.None;
            if (feedback)
            {
                Color color = view.FeedbackQuality == "best" ? BestColor : view.FeedbackQuality == "ok" ? OkColor : PoorColor;
                _feedback.style.borderLeftColor = color;
                _feedbackTitle.style.color = color;
                _answer.text = string.IsNullOrEmpty(view.PlayerAnswer) ? "" : "คุณตอบ: \"" + view.PlayerAnswer + "\"";
                _feedbackTitle.text = view.FeedbackTitle ?? "";
                SetText(_feedbackText, view.FeedbackText);
            }

            foreach (var old in _choices.Children()) _baseFontSizes.Remove(old);
            _choices.Clear();
            if (view.Choices != null)
            {
                for (int i = 0; i < view.Choices.Length; i++)
                {
                    int index = i;
                    string text = (i + 1) + ".  " + view.Choices[i];
                    if (view.ShowTranslation && view.ChoiceTranslations != null && i < view.ChoiceTranslations.Length
                        && !string.IsNullOrEmpty(view.ChoiceTranslations[i]))
                    {
                        text += "\n      " + view.ChoiceTranslations[i];
                    }
                    var button = MakeButton(text, () => ChoiceClicked?.Invoke(index));
                    button.style.unityTextAlign = TextAnchor.MiddleLeft;
                    button.style.marginTop = 6;
                    button.style.paddingTop = 8;
                    button.style.paddingBottom = 8;
                    SetFontSize(button, 22);
                    _choices.Add(button);
                }
            }
            _choices.style.display = _choices.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            TextInputVisible = view.TextInput;
            _input.isPasswordField = view.TextInput && view.PasswordInput;
            _input.style.display = view.TextInput ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(_inputPrompt, view.TextInput ? view.TextPrompt : null);
            if (view.TextInput)
            {
                _input.value = string.Empty;
                // Focus a moment later: the number key that opened this box (e.g. "type my own") must not land in it.
                _input.schedule.Execute(() =>
                {
                    _input.value = string.Empty;
                    _input.Focus();
                }).ExecuteLater(120);
            }

            bool canContinue = !string.IsNullOrEmpty(view.ContinueLabel);
            _continue.style.display = canContinue ? DisplayStyle.Flex : DisplayStyle.None;
            if (canContinue) _continue.text = view.ContinueLabel + (view.TextInput ? "  (Enter)" : "  (Space)");
        }

        public void Hide()
        {
            if (!EnsureBuilt()) return;
            _box.style.display = DisplayStyle.None;
            TextInputVisible = false;
        }

        private bool EnsureBuilt()
        {
            if (_root != null) return true;
            var document = GetComponent<UIDocument>();
            var root = document != null ? document.rootVisualElement : null;
            if (root == null) return false;

            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1;
            ApplyFont(root);

            _prompt = MakeLabel("", 24, AccentColor);
            _prompt.style.position = Position.Absolute;
            _prompt.style.bottom = 40;
            _prompt.style.left = new Length(30, LengthUnit.Percent);
            _prompt.style.right = new Length(30, LengthUnit.Percent);
            _prompt.style.unityTextAlign = TextAnchor.MiddleCenter;
            _prompt.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            SetRadius(_prompt, 10);
            _prompt.style.paddingTop = 8;
            _prompt.style.paddingBottom = 8;
            _prompt.style.display = DisplayStyle.None;
            _prompt.pickingMode = PickingMode.Ignore;
            root.Add(_prompt);

            _box = new VisualElement();
            _box.style.position = Position.Absolute;
            _box.style.bottom = 24;
            _box.style.left = new Length(12, LengthUnit.Percent);
            _box.style.right = new Length(12, LengthUnit.Percent);
            _box.style.backgroundColor = BoxColor;
            SetRadius(_box, 14);
            _box.style.paddingLeft = 24;
            _box.style.paddingRight = 24;
            _box.style.paddingTop = 18;
            _box.style.paddingBottom = 18;
            _box.style.display = DisplayStyle.None;
            root.Add(_box);

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            _box.Add(header);

            _speaker = MakeLabel("", 24, AccentColor);
            _speaker.style.unityFontStyleAndWeight = FontStyle.Bold;
            _speaker.style.flexGrow = 1;
            header.Add(_speaker);

            _translationToggle = MakeButton("", () => TranslationToggled?.Invoke());
            _hintToggle = MakeButton("", () => HintToggled?.Invoke());
            var close = MakeButton("ปิด (Esc)", () => CloseClicked?.Invoke());
            header.Add(_translationToggle);
            header.Add(_hintToggle);
            header.Add(close);

            _line = MakeLabel("", 28, TextColor);
            _line.style.marginTop = 8;
            _box.Add(_line);

            _translation = MakeLabel("", 22, MutedColor);
            _box.Add(_translation);

            _hint = MakeLabel("", 20, HintColor);
            _hint.style.marginTop = 4;
            _box.Add(_hint);

            _feedback = new VisualElement();
            _feedback.style.marginTop = 10;
            _feedback.style.paddingLeft = 12;
            _feedback.style.borderLeftWidth = 4;
            _box.Add(_feedback);
            _answer = MakeLabel("", 20, MutedColor);
            _feedbackTitle = MakeLabel("", 24, BestColor);
            _feedbackTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _feedbackText = MakeLabel("", 22, TextColor);
            _feedback.Add(_answer);
            _feedback.Add(_feedbackTitle);
            _feedback.Add(_feedbackText);

            _choices = new VisualElement();
            _choices.style.marginTop = 10;
            _box.Add(_choices);

            _inputPrompt = MakeLabel("", 20, MutedColor);
            _inputPrompt.style.marginTop = 10;
            _box.Add(_inputPrompt);
            _input = new TextField { maxLength = 300 };
            ApplyFont(_input);
            SetFontSize(_input, 22);
            _input.style.marginTop = 4;
            _input.style.display = DisplayStyle.None;
            _box.Add(_input);

            _continue = MakeButton("", () => ContinueClicked?.Invoke());
            _continue.style.marginTop = 12;
            _continue.style.alignSelf = Align.FlexEnd;
            SetFontSize(_continue, 22);
            _continue.style.paddingLeft = 18;
            _continue.style.paddingRight = 18;
            _box.Add(_continue);

            _stats = MakeLabel("", 20, TextColor);
            _stats.style.position = Position.Absolute;
            _stats.style.top = 16;
            _stats.style.right = 16;
            _stats.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            SetRadius(_stats, 10);
            _stats.style.paddingLeft = 14;
            _stats.style.paddingRight = 14;
            _stats.style.paddingTop = 6;
            _stats.style.paddingBottom = 6;
            _stats.style.display = DisplayStyle.None;
            _stats.pickingMode = PickingMode.Ignore;
            root.Add(_stats);

            _root = root;
            return true;
        }

        private Label MakeLabel(string text, int size, Color color)
        {
            var label = new Label(text);
            ApplyFont(label);
            SetFontSize(label, size);
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private Button MakeButton(string text, Action onClick)
        {
            var button = new Button(onClick) { text = text };
            ApplyFont(button);
            SetFontSize(button, 18);
            button.style.whiteSpace = WhiteSpace.Normal;
            return button;
        }

        private void ApplyFont(VisualElement element)
        {
            if (font != null) element.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(font));
        }

        private static void SetText(Label label, string text)
        {
            label.text = text ?? "";
            label.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static void SetRadius(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }
    }
}
