using System.Collections;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LanguageQuest.Client.Settings
{
    /// <summary>
    /// Player settings (Phase 8, handoff §7): O opens the settings screen in the dialogue box.
    /// Text size scales every label of the dialogue panel; the Thai-translation default applies to NPC dialogues.
    /// Saved on this device with PlayerPrefs (no account data).
    /// M2.7 privacy: signed-in players can delete their account and all of its data (password required).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingsController : MonoBehaviour
    {
        [SerializeField] private DialogueController dialogue = null;
        [SerializeField] private DialoguePanel panel = null;
        [SerializeField] private ApiClientSettings settings = null;

        private readonly GameSettings _settings = new GameSettings();

        public GameSettings Current => _settings;

        private void Start()
        {
            _settings.TextSize = GameSettings.FromStored(PlayerPrefs.GetInt(GameSettings.TextSizeKey, (int)TextSize.Medium));
            _settings.ShowTranslationByDefault = PlayerPrefs.GetInt(GameSettings.TranslationKey, 1) == 1;
            Apply();
        }

        private void Update()
        {
            if (dialogue == null || dialogue.IsInConversation) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.oKey.wasPressedThisFrame) Open();
        }

        public void Open()
        {
            if (dialogue == null || !dialogue.OpenSystemConversation("ตั้งค่า")) return;
            Show();
        }

        private void Show()
        {
            dialogue.ShowScreen(new DialogueView
            {
                Speaker = "ตั้งค่า",
                Line = "Settings",
                Translation = "เลือกข้อที่ต้องการเปลี่ยน (กดเลขหรือคลิก) · บันทึกในเครื่องนี้ทันที\nโหมดพิมพ์ใช้ได้เสมอ ไม่ต้องเปิดไมโครโฟน",
                ShowTranslation = true,
                Choices = _settings.MenuChoices(AuthSession.IsLoggedIn && settings != null),
                ContinueLabel = "ปิด",
            }, new ScreenHandlers { OnChoice = Change, OnContinue = dialogue.EndConversation });
        }

        private void Change(int index)
        {
            if (index == 2)
            {
                ConfirmDelete();
                return;
            }

            if (index == 0) _settings.TextSize = GameSettings.Next(_settings.TextSize);
            else if (index == 1) _settings.ShowTranslationByDefault = !_settings.ShowTranslationByDefault;
            Save();
            Apply();
            if (dialogue.IsInConversation) Show();
        }

        private void ConfirmDelete()
        {
            dialogue.ShowScreen(new DialogueView
            {
                Speaker = GameSettings.DeleteAccountChoice,
                Line = "Delete your account?",
                Translation = GameSettings.DeleteAccountWarning,
                ShowTranslation = true,
                Choices = new[] { "ยกเลิก (ไม่ลบ)", "ลบถาวร" },
            }, new ScreenHandlers { OnChoice = i => { if (i == 1) AskPassword(null); else Show(); } });
        }

        private void AskPassword(string problem)
        {
            dialogue.ShowScreen(new DialogueView
            {
                Speaker = GameSettings.DeleteAccountChoice,
                Line = "Type your password to confirm.",
                Translation = (string.IsNullOrEmpty(problem) ? "" : problem + "\n") + "พิมพ์รหัสผ่านแล้วกด Enter · กด Esc เพื่อยกเลิก",
                ShowTranslation = true,
                TextInput = true,
                PasswordInput = true,
                TextPrompt = "รหัสผ่าน",
                ContinueLabel = "ลบถาวร",
            }, new ScreenHandlers { OnText = password => StartCoroutine(Delete(password)) });
        }

        private IEnumerator Delete(string password)
        {
            dialogue.ShowScreen(new DialogueView { Speaker = GameSettings.DeleteAccountChoice, Line = "...", Translation = "กำลังลบ", ShowTranslation = true }, null);
            var client = new ApiClient(settings);
            long status = 0;
            yield return client.PostJson<ProblemData>("api/v1/players/me/delete", new DeleteAccountRequestData { password = password }, r => status = r.StatusCode);
            if (status != 204)
            {
                AskPassword(GameSettings.DeleteResultTh(status));
                yield break;
            }

            AuthSession.SignOut();
            dialogue.ShowScreen(new DialogueView
            {
                Speaker = GameSettings.DeleteAccountChoice,
                Line = "Your account has been deleted.",
                Translation = GameSettings.DeleteResultTh(204) + "\nกด Space เพื่อกลับไปหน้าเริ่มต้น",
                ShowTranslation = true,
                ContinueLabel = "กลับหน้าเริ่มต้น",
            }, new ScreenHandlers { OnContinue = () => SceneManager.LoadScene(0) });
        }

        private void Save()
        {
            PlayerPrefs.SetInt(GameSettings.TextSizeKey, (int)_settings.TextSize);
            PlayerPrefs.SetInt(GameSettings.TranslationKey, _settings.ShowTranslationByDefault ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void Apply()
        {
            if (panel != null) panel.SetTextScale(GameSettings.Scale(_settings.TextSize));
            if (dialogue != null) dialogue.ShowTranslationByDefault = _settings.ShowTranslationByDefault;
        }
    }
}
