using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.Settings
{
    /// <summary>
    /// Player settings (Phase 8, handoff §7): O opens the settings screen in the dialogue box.
    /// Text size scales every label of the dialogue panel; the Thai-translation default applies to NPC dialogues.
    /// Saved on this device with PlayerPrefs (no account data).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingsController : MonoBehaviour
    {
        [SerializeField] private DialogueController dialogue = null;
        [SerializeField] private DialoguePanel panel = null;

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
                Choices = _settings.MenuChoices(),
                ContinueLabel = "ปิด",
            }, new ScreenHandlers { OnChoice = Change, OnContinue = dialogue.EndConversation });
        }

        private void Change(int index)
        {
            if (index == 0) _settings.TextSize = GameSettings.Next(_settings.TextSize);
            else if (index == 1) _settings.ShowTranslationByDefault = !_settings.ShowTranslationByDefault;
            Save();
            Apply();
            if (dialogue.IsInConversation) Show();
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
