using System;
using System.Collections;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.NPC;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.Ai
{
    /// <summary>
    /// Free talk (Phase 7): press F near an NPC and type anything in English. The backend AI gateway
    /// (POST /api/v1/npcs/{code}/chat) answers inside the NPC's scenario: offline it matches your message to the
    /// expected replies; with a provider configured on the server the NPC phrases it with AI. No keys in Unity.
    /// Mic / listen buttons stay hidden while GET /api/v1/ai/status reports speech as unavailable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FreeTalkController : MonoBehaviour
    {
        [SerializeField] private ApiClientSettings settings = null;
        [SerializeField] private DialogueController dialogue = null;

        [Tooltip("Provides the NPC in front of the player (PlayerInteractor).")]
        [SerializeField] private PlayerInteractor interactor = null;

        private ApiClient _client;
        private AiStatusData _status;
        private int _session;

        private void Awake()
        {
            if (settings != null) _client = new ApiClient(settings);
        }

        private void OnEnable()
        {
            if (dialogue != null) dialogue.ConversationEnded += OnEnded;
        }

        private void OnDisable()
        {
            if (dialogue != null) dialogue.ConversationEnded -= OnEnded;
        }

        private void OnEnded(NpcCharacter npc, DialogueRunner runner) => _session++;

        private void Update()
        {
            if (dialogue == null || dialogue.IsInConversation || interactor == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.fKey.wasPressedThisFrame && interactor.CurrentTarget != null) Open(interactor.CurrentTarget);
        }

        public void Open(NpcCharacter npc)
        {
            if (npc == null || dialogue == null) return;
            string title = npc.DisplayName + " · คุยอิสระ";
            if (!dialogue.OpenSystemConversation(title)) return;
            if (interactor != null) npc.FaceTowards(interactor.transform.position);
            _session++;
            int id = _session;
            if (_client == null || !AuthSession.IsLoggedIn)
            {
                Show(id, title, null, "Please sign in first.", "ต้องเข้าสู่ระบบก่อน: เริ่มเกมจากฉาก Boot แล้วเข้าสู่ระบบ");
                return;
            }
            StartCoroutine(Talk(id, npc, title));
        }

        private bool Alive(int id) => id == _session && dialogue != null && dialogue.IsInConversation;

        private IEnumerator Talk(int id, NpcCharacter npc, string title)
        {
            if (_status == null)
            {
                yield return _client.GetJson<AiStatusData>("api/v1/ai/status", r => { if (r.Success) _status = r.Data; });
                if (!Alive(id)) yield break;
            }

            string path = "api/v1/npcs/" + Uri.EscapeDataString(npc.NpcCode) + "/chat";
            NpcChatResponseData current = null;
            string said = null;
            NpcChatRequestData request = FreeTalkFlow.StartRequest();

            while (Alive(id))
            {
                NpcChatResponseData response = null;
                long status = 0;
                string body = null;
                yield return _client.PostJson<NpcChatResponseData>(path, request, r =>
                {
                    response = r.Success ? r.Data : null;
                    status = r.StatusCode;
                    body = r.RawBody;
                });
                if (!Alive(id)) yield break;

                if (response == null)
                {
                    var problem = ApiClient.ReadProblem(body);
                    if (status == 401) AuthSession.SignOut();
                    Show(id, title, said, "Sorry, I can't talk right now.", FreeTalkFlow.ErrorText(status, problem != null ? problem.code : null));
                    yield break;
                }

                current = response;
                if (!string.IsNullOrEmpty(current.npcName)) npc.SetDisplayName(current.npcName);

                string typed = null;
                bool done = false;
                var view = new DialogueView
                {
                    Speaker = title,
                    Line = current.reply,
                    Translation = current.replyTh,
                    ShowTranslation = true,
                    Hint = FreeTalkFlow.HintText(current),
                    ShowHint = !current.ended,
                };
                if (said != null)
                {
                    view.PlayerAnswer = said;
                    view.FeedbackQuality = FreeTalkFlow.Quality(current);
                    view.FeedbackTitle = FreeTalkFlow.FeedbackTitle(current);
                    var earned = LanguageQuest.Client.Achievements.AchievementFlow.EarnedText(current.newAchievements);
                    view.FeedbackText = earned == null ? current.feedbackTh
                        : string.IsNullOrEmpty(current.feedbackTh) ? earned : current.feedbackTh + "\n" + earned;
                }
                if (current.ended)
                {
                    view.ContinueLabel = "จบบทสนทนา";
                }
                else
                {
                    view.TextInput = true;
                    view.TextPrompt = FreeTalkFlow.Prompt(current, _status);
                    view.ContinueLabel = "ส่ง";
                }

                dialogue.ShowScreen(view, new ScreenHandlers
                {
                    OnText = t => { typed = t; done = true; },
                    OnContinue = () => done = true,
                });
                while (!done && Alive(id)) yield return null;
                if (!Alive(id)) yield break;

                if (typed == null)
                {
                    dialogue.EndConversation();
                    yield break;
                }

                int max = FreeTalkFlow.MaxMessageLength(_status);
                said = typed.Length > max ? typed.Substring(0, max) : typed;
                request = FreeTalkFlow.AnswerRequest(current, said);
            }
        }

        private void Show(int id, string title, string said, string line, string thai)
        {
            if (!Alive(id)) return;
            dialogue.ShowScreen(new DialogueView
            {
                Speaker = title,
                Line = line,
                Translation = thai,
                ShowTranslation = true,
                PlayerAnswer = said,
                ContinueLabel = "ปิด",
            }, new ScreenHandlers { OnContinue = dialogue.EndConversation });
        }
    }
}
