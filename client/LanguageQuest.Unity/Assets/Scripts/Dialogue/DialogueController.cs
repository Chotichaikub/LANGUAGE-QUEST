using System;
using System.Collections;
using System.Collections.Generic;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.NPC;
using LanguageQuest.Client.Player;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.Dialogue
{
    /// <summary>
    /// Lets another system (the quest engine) take over a conversation after the NPC's dialogue is loaded.
    /// </summary>
    public interface IConversationExtension
    {
        /// <summary>Return true to drive this conversation yourself (via RunDialogue / ShowScreen / EndConversation).</summary>
        bool TryTakeOver(NpcCharacter npc, DialogueData dialogue, DialogueController controller);
    }

    /// <summary>Callbacks of a custom screen shown with <see cref="DialogueController.ShowScreen"/>. Each fires at most once.</summary>
    public sealed class ScreenHandlers
    {
        public Action<int> OnChoice;
        public Action OnContinue;
        public Action<string> OnText;
    }

    /// <summary>
    /// Runs conversations: loads the NPC's dialogue from the backend (GET /api/v1/npcs, /dialogues/{code}),
    /// plays it with <see cref="DialogueRunner"/> and renders it through <see cref="DialoguePanel"/>.
    /// An <see cref="IConversationExtension"/> (quest engine) may take over and show its own screens.
    /// While open, gameplay input is muted and the cursor is free. If the backend is unreachable the NPC
    /// says a short fallback line instead (handoff §5: fallback dialogue).
    /// Keys: 1-4 choose, Space/Enter/E continue, T translation, H hint, Esc close. Gamepad: A continue, B close.
    /// While a text box is shown only Enter (submit) and Esc work, so typing is not hijacked.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DialogueController : MonoBehaviour, IConversationStarter
    {
        [SerializeField] private ApiClientSettings settings = null;
        [SerializeField] private DialoguePanel panel = null;

        [Tooltip("Player input (InputSystemPlayerInput): muted while a conversation is open.")]
        [SerializeField] private MonoBehaviour inputSource = null;

        [Tooltip("Used to show the [E] Talk prompt for the NPC in front of the player.")]
        [SerializeField] private PlayerInteractor interactor = null;

        [Tooltip("Optional IConversationExtension (normally QuestController).")]
        [SerializeField] private MonoBehaviour extensionSource = null;

        [SerializeField] private bool showTranslationByDefault = true;

        private readonly Dictionary<string, NpcData> _npcs = new Dictionary<string, NpcData>(StringComparer.Ordinal);
        private readonly Dictionary<string, DialogueData> _dialogues = new Dictionary<string, DialogueData>(StringComparer.Ordinal);
        private ApiClient _client;
        private IConversationExtension _extension;
        private bool _npcsLoaded;
        private bool _npcsLoading;
        private NpcCharacter _npc;
        private DialogueRunner _runner;
        private Action<DialogueRunner> _onDialogueFinished;
        private DialogueView _screenView;
        private ScreenHandlers _screen;
        private bool _fallback;
        private bool _showTranslation;
        private bool _showHint;
        private int _openedFrame = -1;
        private bool _active;

        /// <summary>True while the dialogue box is open (NPC conversation or a system screen such as review).</summary>
        public bool IsInConversation => _active;

        public NpcCharacter CurrentNpc => _npc;

        /// <summary>Whether Thai translations start shown in NPC dialogues (player setting, Phase 8). T still toggles.</summary>
        public bool ShowTranslationByDefault
        {
            get => showTranslationByDefault;
            set
            {
                showTranslationByDefault = value;
                _showTranslation = value;
            }
        }

        /// <summary>Raised when a conversation closes (finished or cancelled). Runner is null for fallback lines / screens.</summary>
        public event Action<NpcCharacter, DialogueRunner> ConversationEnded;

        private void Awake()
        {
            _showTranslation = showTranslationByDefault;
            _extension = extensionSource as IConversationExtension;
            if (settings != null) _client = new ApiClient(settings);
            else Debug.LogWarning("[Dialogue] ApiClientSettings not assigned: NPCs will use the offline fallback line.", this);
        }

        private void OnEnable()
        {
            if (panel == null) return;
            panel.ChoiceClicked += Choose;
            panel.ContinueClicked += Continue;
            panel.CloseClicked += Close;
            panel.TranslationToggled += ToggleTranslation;
            panel.HintToggled += ToggleHint;
        }

        private void OnDisable()
        {
            if (panel == null) return;
            panel.ChoiceClicked -= Choose;
            panel.ContinueClicked -= Continue;
            panel.CloseClicked -= Close;
            panel.TranslationToggled -= ToggleTranslation;
            panel.HintToggled -= ToggleHint;
        }

        private void Start()
        {
            if (_client != null) StartCoroutine(LoadNpcs());
        }

        public void StartConversation(NpcCharacter npc, Transform player)
        {
            if (npc == null || IsInConversation) return;

            _active = true;
            _npc = npc;
            _runner = null;
            _onDialogueFinished = null;
            _screen = null;
            _screenView = null;
            _fallback = false;
            _showHint = false;
            _openedFrame = Time.frameCount;
            if (player != null) npc.FaceTowards(player.position);
            SetGameplayInput(false);
            if (panel != null)
            {
                panel.SetPrompt(null);
                panel.ShowLoading(npc.DisplayName);
            }
            StartCoroutine(Load(npc));
        }

        /// <summary>
        /// Opens the dialogue box without an NPC (vocabulary review, progress). Returns false if something is already open.
        /// Drive it with <see cref="ShowScreen"/> and finish with <see cref="EndConversation"/>.
        /// </summary>
        public bool OpenSystemConversation(string title)
        {
            if (IsInConversation) return false;

            _active = true;
            _npc = null;
            _runner = null;
            _onDialogueFinished = null;
            _screen = null;
            _screenView = null;
            _fallback = false;
            _showHint = false;
            _openedFrame = Time.frameCount;
            SetGameplayInput(false);
            if (panel != null)
            {
                panel.SetPrompt(null);
                panel.ShowLoading(title);
            }
            return true;
        }

        /// <summary>Closes the conversation (player pressed Esc / Close).</summary>
        public void Close()
        {
            if (!IsInConversation) return;
            if (_runner != null && _runner.State != DialogueRunner.Phase.Finished) _runner.Cancel();
            End();
        }

        /// <summary>Ends the conversation normally (used by extensions when their flow is done).</summary>
        public void EndConversation() => End();

        /// <summary>Plays a guided dialogue inside the open conversation; <paramref name="onFinished"/> runs when it ends (not when closed).</summary>
        public void RunDialogue(DialogueData data, Action<DialogueRunner> onFinished)
        {
            if (!IsInConversation) return;
            try
            {
                _runner = new DialogueRunner(data);
                _runner.Start();
            }
            catch (ArgumentException ex)
            {
                Debug.LogError("[Dialogue] Invalid dialogue " + (data != null ? data.dialogueCode : "(null)") + ": " + ex.Message, this);
                _runner = null;
                ShowFallback(_npc);
                return;
            }

            _onDialogueFinished = onFinished;
            _screen = null;
            _screenView = null;
            if (_npc != null && data != null && !string.IsNullOrEmpty(data.npcName)) _npc.SetDisplayName(data.npcName);
            Render();
        }

        /// <summary>Shows a custom screen (quest offer, step, result). Handlers fire once; show a new screen to react again.</summary>
        public void ShowScreen(DialogueView view, ScreenHandlers handlers)
        {
            if (!IsInConversation || view == null) return;
            _runner = null;
            _onDialogueFinished = null;
            _fallback = false;
            _screenView = view;
            _screen = handlers;
            view.ShowHint = view.ShowHint || _showHint;
            if (panel != null) panel.Show(view);
        }

        /// <summary>0-based choice for keys 1-9 (top row or numpad), or -1. MVP2: boards and word tiles can have more than 4 choices.</summary>
        private static int PressedDigit(Keyboard keyboard)
        {
            var top = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key, keyboard.digit5Key, keyboard.digit6Key, keyboard.digit7Key, keyboard.digit8Key, keyboard.digit9Key };
            var pad = new[] { keyboard.numpad1Key, keyboard.numpad2Key, keyboard.numpad3Key, keyboard.numpad4Key, keyboard.numpad5Key, keyboard.numpad6Key, keyboard.numpad7Key, keyboard.numpad8Key, keyboard.numpad9Key };
            for (int i = 0; i < top.Length; i++)
            {
                if (top[i].wasPressedThisFrame || pad[i].wasPressedThisFrame) return i;
            }
            return -1;
        }

        private void Update()
        {
            if (!IsInConversation)
            {
                if (panel != null)
                {
                    var target = interactor != null ? interactor.CurrentTarget : null;
                    panel.SetPrompt(target != null ? "[E] คุยกับ " + target.DisplayName + "    [F] คุยอิสระ" : null);
                }
                return;
            }

            if (Time.frameCount == _openedFrame) return; // the key that opened the dialogue must not also answer it

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame))
            {
                Close();
                return;
            }

            if (panel != null && panel.TextInputVisible)
            {
                // Typing an answer: only Enter submits; every other key belongs to the text box.
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) Continue();
                return;
            }

            if (keyboard != null)
            {
                int digit = PressedDigit(keyboard);
                if (digit >= 0) Choose(digit);
                else if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame
                         || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame) Continue();
                else if (keyboard.tKey.wasPressedThisFrame) ToggleTranslation();
                else if (keyboard.hKey.wasPressedThisFrame) ToggleHint();
            }

            if (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame) Continue();
        }

        private IEnumerator LoadNpcs()
        {
            if (_npcsLoaded || _npcsLoading || _client == null) yield break;
            _npcsLoading = true;
            yield return _client.GetJsonArray<NpcListData>("api/v1/npcs", result =>
            {
                if (!result.Success || result.Data == null || result.Data.items == null)
                {
                    Debug.LogWarning("[Dialogue] Could not load NPCs: " + result.StatusCode + " " + result.Error, this);
                    return;
                }
                foreach (var npc in result.Data.items)
                {
                    if (npc != null && !string.IsNullOrEmpty(npc.npcCode)) _npcs[npc.npcCode] = npc;
                }
                _npcsLoaded = true;
            });
            _npcsLoading = false;

            foreach (var character in NpcCharacter.Active)
            {
                if (character != null && _npcs.TryGetValue(character.NpcCode, out var data)) character.SetDisplayName(data.displayName);
            }
        }

        private IEnumerator Load(NpcCharacter npc)
        {
            if (_client == null)
            {
                ShowFallback(npc);
                yield break;
            }

            if (!_npcsLoaded)
            {
                while (_npcsLoading) yield return null;
                if (!_npcsLoaded) yield return LoadNpcs();
            }

            string code = npc.DialogueCodeOverride;
            if (string.IsNullOrEmpty(code) && _npcs.TryGetValue(npc.NpcCode, out var npcData)) code = npcData.defaultDialogueCode;
            if (string.IsNullOrEmpty(code))
            {
                if (_npc == npc) ShowFallback(npc);
                yield break;
            }

            if (!_dialogues.TryGetValue(code, out var dialogue))
            {
                yield return _client.GetJson<DialogueData>("api/v1/dialogues/" + Uri.EscapeDataString(code), result =>
                {
                    if (result.Success && result.Data != null) dialogue = result.Data;
                    else Debug.LogWarning("[Dialogue] Could not load " + code + ": " + result.StatusCode + " " + result.Error, this);
                });
                if (dialogue != null) _dialogues[code] = dialogue;
            }

            if (_npc != npc) yield break; // closed while loading

            if (dialogue == null)
            {
                ShowFallback(npc);
                yield break;
            }

            if (_extension != null && _extension.TryTakeOver(npc, dialogue, this)) yield break;

            RunDialogue(dialogue, null);
        }

        private void ShowFallback(NpcCharacter npc)
        {
            _fallback = true;
            _runner = null;
            _screen = null;
            _screenView = null;
            if (panel == null) return;
            panel.Show(new DialogueView
            {
                Speaker = npc != null ? npc.DisplayName : "",
                Line = "Sorry, I can't talk right now.",
                Translation = "ขอโทษนะ ตอนนี้คุยไม่ได้ (เชื่อมต่อเซิร์ฟเวอร์ไม่ได้ ลองใหม่ภายหลัง)",
                ShowTranslation = true,
                ContinueLabel = "ปิด",
            });
        }

        private void Choose(int index)
        {
            if (_screenView != null)
            {
                if (_screen?.OnChoice == null || _screenView.Choices == null || index < 0 || index >= _screenView.Choices.Length) return;
                var handler = _screen.OnChoice;
                _screen = null;
                handler(index);
                return;
            }

            if (_runner == null || _runner.State != DialogueRunner.Phase.AwaitingChoice) return;
            if (index < 0 || index >= _runner.Current.choices.Length) return;
            _runner.ChooseIndex(index);
            Render();
        }

        private void Continue()
        {
            if (!IsInConversation) return;
            if (_fallback)
            {
                Close();
                return;
            }

            if (_screenView != null)
            {
                if (_screen == null) return;
                if (_screenView.TextInput)
                {
                    if (_screen.OnText == null) return;
                    string text = panel != null ? panel.TextValue : string.Empty;
                    if (string.IsNullOrWhiteSpace(text)) return; // nothing typed yet
                    var onText = _screen.OnText;
                    _screen = null;
                    onText(text.Trim());
                }
                else if (_screen.OnContinue != null && !string.IsNullOrEmpty(_screenView.ContinueLabel))
                {
                    var onContinue = _screen.OnContinue;
                    _screen = null;
                    onContinue();
                }
                return;
            }

            if (_runner == null) return; // still loading
            var state = _runner.State;
            if (state != DialogueRunner.Phase.ShowingFeedback && state != DialogueRunner.Phase.AwaitingContinue && state != DialogueRunner.Phase.AtEnd) return;

            _runner.Continue();
            if (_runner.State != DialogueRunner.Phase.Finished)
            {
                Render();
                return;
            }

            var finished = _runner;
            var callback = _onDialogueFinished;
            _onDialogueFinished = null;
            if (callback == null)
            {
                End();
                return;
            }

            _runner = null;
            if (panel != null) panel.ShowLoading(_npc != null ? _npc.DisplayName : "");
            callback(finished);
        }

        private void ToggleTranslation()
        {
            _showTranslation = !_showTranslation;
            if (_runner != null) Render();
        }

        private void ToggleHint()
        {
            _showHint = !_showHint;
            if (_runner != null)
            {
                Render();
            }
            else if (_screenView != null && panel != null)
            {
                _screenView.ShowHint = _showHint;
                panel.Show(_screenView);
            }
        }

        private void Render()
        {
            if (panel == null || _runner == null || _runner.Current == null) return;

            var node = _runner.Current;
            var view = new DialogueView
            {
                Speaker = !string.IsNullOrEmpty(_runner.Data.npcName) ? _runner.Data.npcName : _npc != null ? _npc.DisplayName : "",
                Line = node.text,
                Translation = node.translationTh,
                Hint = node.hintTh,
                ShowTranslation = _showTranslation,
                ShowHint = _showHint,
            };

            switch (_runner.State)
            {
                case DialogueRunner.Phase.AwaitingChoice:
                    view.Choices = new string[node.choices.Length];
                    view.ChoiceTranslations = new string[node.choices.Length];
                    for (int i = 0; i < node.choices.Length; i++)
                    {
                        view.Choices[i] = node.choices[i].text;
                        view.ChoiceTranslations[i] = node.choices[i].translationTh;
                    }
                    break;
                case DialogueRunner.Phase.ShowingFeedback:
                    var choice = _runner.LastChoice;
                    view.PlayerAnswer = choice.text;
                    view.FeedbackQuality = choice.quality;
                    view.FeedbackTitle = choice.quality == DialogueRunner.Best ? "ยอดเยี่ยม!"
                        : choice.quality == DialogueRunner.Ok ? "ใช้ได้" : "ลองอีกครั้งนะ";
                    view.FeedbackText = choice.feedbackTh;
                    view.ContinueLabel = _runner.LastChoiceIsRetry ? "ลองใหม่" : "ต่อไป";
                    break;
                case DialogueRunner.Phase.AwaitingContinue:
                    view.ContinueLabel = "ต่อไป";
                    break;
                case DialogueRunner.Phase.AtEnd:
                    view.ContinueLabel = _onDialogueFinished != null ? "ต่อไป" : "จบบทสนทนา";
                    break;
            }

            panel.Show(view);
        }

        private void End()
        {
            var npc = _npc;
            var runner = _runner;
            _active = false;
            _npc = null;
            _runner = null;
            _onDialogueFinished = null;
            _screen = null;
            _screenView = null;
            _fallback = false;
            if (panel != null) panel.Hide();
            SetGameplayInput(true);
            ConversationEnded?.Invoke(npc, runner);
        }

        private void SetGameplayInput(bool enabled)
        {
            if (inputSource is IInputModeSwitch modeSwitch) modeSwitch.SetUiMode(!enabled);
        }
    }
}
