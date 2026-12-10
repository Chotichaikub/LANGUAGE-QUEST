using System;
using LanguageQuest.Client.Api;
using UnityEngine;
using UnityEngine.UIElements;
using Unity.Scripting.LifecycleManagement;

namespace LanguageQuest.Client.UI
{
    /// <summary>
    /// Login / Register screen (handoff §7 Account &amp; Onboarding), UI Toolkit built in code.
    /// On success the token is kept in memory only (<see cref="AuthSession"/>); only the e-mail is remembered
    /// (PlayerPrefs) to save typing. "Play offline" skips sign-in (quests need sign-in).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class LoginPanel : MonoBehaviour
    {
        private const string EmailPref = "lq.lastEmail";

        [SerializeField] private ApiClientSettings settings = null;
        [SerializeField] private Font font = null;

        [NoAutoStaticsCleanup] private static readonly Color BoxColor = new Color(0.07f, 0.09f, 0.15f, 0.95f);
        [NoAutoStaticsCleanup] private static readonly Color TextColor = new Color(0.97f, 0.97f, 0.97f);
        [NoAutoStaticsCleanup] private static readonly Color MutedColor = new Color(0.74f, 0.78f, 0.86f);
        [NoAutoStaticsCleanup] private static readonly Color AccentColor = new Color(1f, 0.72f, 0.3f);
        [NoAutoStaticsCleanup] private static readonly Color ErrorColor = new Color(1f, 0.5f, 0.45f);

        private ApiClient _client;
        private VisualElement _box;
        private Label _title;
        private TextField _email;
        private TextField _password;
        private TextField _displayName;
        private Label _status;
        private Button _submit;
        private Button _switchMode;
        private bool _registerMode;
        private bool _busy;
        private Action _onDone;

        public bool IsVisible { get; private set; }

        private void Awake()
        {
            if (settings != null) _client = new ApiClient(settings);
        }

        /// <summary>Shows the screen; <paramref name="onDone"/> runs after sign-in or "Play offline".</summary>
        public void Show(Action onDone)
        {
            _onDone = onDone;
            if (!EnsureBuilt()) return;
            IsVisible = true;
            _box.style.display = DisplayStyle.Flex;
            SetMode(false);
            _email.value = PlayerPrefs.GetString(EmailPref, "");
            _password.value = "";
            SetStatus("", false);
            _email.schedule.Execute(() => (_email.value.Length > 0 ? _password : _email).Focus());
        }

        public void Hide()
        {
            IsVisible = false;
            if (_box != null) _box.style.display = DisplayStyle.None;
        }

        private void Update()
        {
            if (!IsVisible || _busy) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) Submit();
        }

        private void SetMode(bool register)
        {
            _registerMode = register;
            _title.text = register ? "สมัครสมาชิก" : "เข้าสู่ระบบ";
            _displayName.style.display = register ? DisplayStyle.Flex : DisplayStyle.None;
            _submit.text = register ? "สมัครและเริ่มเล่น" : "เข้าสู่ระบบ";
            _switchMode.text = register ? "มีบัญชีแล้ว? เข้าสู่ระบบ" : "ยังไม่มีบัญชี? สมัครสมาชิก";
            SetStatus(register ? "รหัสผ่าน 8–128 ตัว มีทั้งตัวอักษรและตัวเลข" : "", false);
        }

        private void Submit()
        {
            if (_busy) return;
            if (_client == null)
            {
                SetStatus("ไม่ได้ตั้งค่า ApiClientSettings", true);
                return;
            }

            string email = _email.value.Trim();
            string password = _password.value;
            if (email.Length == 0 || password.Length == 0 || (_registerMode && _displayName.value.Trim().Length == 0))
            {
                SetStatus("กรุณากรอกข้อมูลให้ครบ", true);
                return;
            }

            _busy = true;
            _submit.SetEnabled(false);
            SetStatus("กำลังเชื่อมต่อ...", false);

            object body = _registerMode
                ? new RegisterRequestData { email = email, password = password, displayName = _displayName.value.Trim(), characterName = _displayName.value.Trim() }
                : (object)new LoginRequestData { email = email, password = password };
            string path = _registerMode ? "api/v1/auth/register" : "api/v1/auth/login";

            StartCoroutine(_client.PostJson<AuthResponseData>(path, body, r =>
            {
                _busy = false;
                _submit.SetEnabled(true);
                if (r.Success && AuthSession.SignIn(r.Data))
                {
                    PlayerPrefs.SetString(EmailPref, email);
                    PlayerPrefs.Save();
                    _password.value = "";
                    Finish();
                    return;
                }

                var problem = ApiClient.ReadProblem(r.RawBody);
                SetStatus(AuthMessages.ForProblem(r.StatusCode, problem != null ? problem.code : null), true);
            }));
        }

        private void Finish()
        {
            Hide();
            var done = _onDone;
            _onDone = null;
            done?.Invoke();
        }

        private void SetStatus(string text, bool error)
        {
            _status.text = text ?? "";
            _status.style.color = error ? ErrorColor : MutedColor;
            _status.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private bool EnsureBuilt()
        {
            if (_box != null) return true;
            var document = GetComponent<UIDocument>();
            var root = document != null ? document.rootVisualElement : null;
            if (root == null) return false;

            root.Clear();
            root.style.flexGrow = 1;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            root.pickingMode = PickingMode.Ignore;

            _box = new VisualElement();
            _box.style.width = 560;
            _box.style.backgroundColor = BoxColor;
            _box.style.borderTopLeftRadius = 16;
            _box.style.borderTopRightRadius = 16;
            _box.style.borderBottomLeftRadius = 16;
            _box.style.borderBottomRightRadius = 16;
            _box.style.paddingLeft = 32;
            _box.style.paddingRight = 32;
            _box.style.paddingTop = 28;
            _box.style.paddingBottom = 28;
            _box.style.display = DisplayStyle.None;
            root.Add(_box);

            var brand = MakeLabel("Language Quest", 34, AccentColor);
            brand.style.unityFontStyleAndWeight = FontStyle.Bold;
            _box.Add(brand);
            _title = MakeLabel("", 24, TextColor);
            _title.style.marginBottom = 12;
            _box.Add(_title);

            _email = MakeField("อีเมล", false);
            _password = MakeField("รหัสผ่าน", true);
            _displayName = MakeField("ชื่อที่แสดงในเกม", false);
            _box.Add(_email);
            _box.Add(_password);
            _box.Add(_displayName);

            _status = MakeLabel("", 18, MutedColor);
            _status.style.marginTop = 8;
            _box.Add(_status);

            _submit = MakeButton("", Submit);
            _submit.style.marginTop = 14;
            _submit.style.fontSize = 22;
            _submit.style.paddingTop = 8;
            _submit.style.paddingBottom = 8;
            _box.Add(_submit);

            _switchMode = MakeButton("", () => SetMode(!_registerMode));
            _box.Add(_switchMode);

            var offline = MakeButton("เล่นแบบออฟไลน์ (ทำเควสต์ไม่ได้)", Finish);
            offline.style.marginTop = 10;
            _box.Add(offline);

            var note = MakeLabel("ข้อมูลเข้าสู่ระบบเก็บในหน่วยความจำเท่านั้น ปิดเกมแล้วต้องเข้าสู่ระบบใหม่", 15, MutedColor);
            note.style.marginTop = 10;
            _box.Add(note);
            return true;
        }

        private Label MakeLabel(string text, int size, Color color)
        {
            var label = new Label(text);
            ApplyFont(label);
            label.style.fontSize = size;
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private TextField MakeField(string label, bool password)
        {
            var field = new TextField(label) { isPasswordField = password, maxLength = 256 };
            ApplyFont(field);
            field.style.fontSize = 20;
            field.style.marginTop = 6;
            return field;
        }

        private Button MakeButton(string text, Action onClick)
        {
            var button = new Button(onClick) { text = text };
            ApplyFont(button);
            button.style.fontSize = 18;
            button.style.marginTop = 6;
            return button;
        }

        private void ApplyFont(VisualElement element)
        {
            if (font != null) element.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(font));
        }
    }
}
