using System;
using System.Collections;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.NPC;
using LanguageQuest.Client.UI;
using UnityEngine;

namespace LanguageQuest.Client.Quest
{
    /// <summary>
    /// Quest engine client (Phase 5). When the player talks to an NPC whose dialogue belongs to a quest
    /// (dialogue.questCode) and is signed in, this takes over the conversation:
    /// offer/resume → steps (dialogue, vocabulary, multiple choice, typed speaking) → complete → result.
    /// Every answer is checked and every reward decided by the server; the client only shows results.
    /// Progress is saved by the server after each step, so closing the window and talking again resumes.
    /// Not signed in or offline: the NPC conversation is plain practice (handled by DialogueController).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestController : MonoBehaviour, IConversationExtension
    {
        [SerializeField] private ApiClientSettings settings = null;
        [SerializeField] private DialogueController dialogue = null;
        [SerializeField] private DialoguePanel panel = null;

        private ApiClient _client;
        private int _conversation;

        /// <summary>Raised after a quest is completed (result from the server).</summary>
        public event Action<QuestCompletionData> QuestCompleted;

        private void Awake()
        {
            if (settings != null) _client = new ApiClient(settings);
        }

        private void OnEnable()
        {
            if (dialogue != null) dialogue.ConversationEnded += OnConversationEnded;
        }

        private void OnDisable()
        {
            if (dialogue != null) dialogue.ConversationEnded -= OnConversationEnded;
        }

        private void Start() => StartCoroutine(RefreshStats());

        public bool TryTakeOver(NpcCharacter npc, DialogueData data, DialogueController controller)
        {
            if (_client == null || data == null || string.IsNullOrEmpty(data.questCode) || !AuthSession.IsLoggedIn) return false;
            _conversation++;
            StartCoroutine(Run(_conversation, npc, data));
            return true;
        }

        private void OnConversationEnded(NpcCharacter npc, DialogueRunner runner)
        {
            _conversation++;
            // Reviews and free talk can grant achievement EXP (Phase 8): keep the HUD badge current.
            if (isActiveAndEnabled) StartCoroutine(RefreshStats());
        }

        private bool Alive(int id) => id == _conversation && dialogue != null && dialogue.IsInConversation;

        private IEnumerator Run(int id, NpcCharacter npc, DialogueData data)
        {
            string name = npc.DisplayName;
            ShowView(new DialogueView { Speaker = name, Line = "...", Translation = "กำลังโหลดเควสต์", ShowTranslation = true }, null);

            QuestDetailData quest = null;
            long failStatus = 0;
            string questPath = "api/v1/quests/" + Uri.EscapeDataString(data.questCode);
            yield return _client.GetJson<QuestDetailData>(questPath, r =>
            {
                if (r.Success) quest = r.Data;
                else failStatus = r.StatusCode;
            });
            if (!Alive(id)) yield break;

            if (quest == null)
            {
                if (failStatus == 401) AuthSession.SignOut();
                Debug.LogWarning("[Quest] Could not load " + data.questCode + " (" + failStatus + "); talking without the quest.", this);
                dialogue.RunDialogue(data, _ => dialogue.EndConversation());
                yield break;
            }

            switch (QuestFlow.Entry(quest))
            {
                case QuestEntry.Offer:
                case QuestEntry.Resume:
                    bool resume = quest.status == "InProgress";
                    var offer = new ScreenWait();
                    ShowView(new DialogueView
                    {
                        Speaker = resume ? "เควสต์ค้างอยู่: " + quest.title : "เควสต์ใหม่: " + quest.title,
                        Line = quest.description,
                        Translation = "ระดับ " + quest.levelCode + " · " + QuestFlow.RewardText(quest.rewardExp, quest.rewardCoins)
                                      + (resume ? "\nทำต่อจาก" + QuestFlow.StepLabel(quest, quest.currentStepOrder) : ""),
                        ShowTranslation = true,
                        Choices = new[] { resume ? "ทำเควสต์ต่อ" : "รับเควสต์", "แค่คุยเล่น (ไม่ทำเควสต์)" },
                    }, offer.Handlers());
                    yield return offer.Until(() => !Alive(id));
                    if (!Alive(id)) yield break;
                    if (offer.Choice != 0)
                    {
                        dialogue.RunDialogue(data, _ => dialogue.EndConversation());
                        yield break;
                    }
                    break;

                default:
                    // Completed / locked / unavailable: the conversation is practice only.
                    dialogue.RunDialogue(data, _ => dialogue.EndConversation());
                    yield break;
            }

            if (quest.status != "InProgress")
            {
                QuestDetailData started = null;
                yield return Retrying(id, name, "เริ่มเควสต์ไม่สำเร็จ", done => _client.PostJson<QuestDetailData>(questPath + "/start", null, r =>
                {
                    if (r.Success) started = r.Data;
                    done(r.Success, r.StatusCode, r.RawBody);
                }));
                if (!Alive(id) || started == null) yield break;
                quest = started;
            }

            int current = Math.Max(1, quest.currentStepOrder);
            while (current <= QuestFlow.StepCount(quest))
            {
                var step = QuestFlow.Step(quest, current);
                if (!QuestFlow.IsSupported(step))
                {
                    ShowView(new DialogueView { Speaker = quest.title, Line = "This step is not available yet.", Translation = "ขั้นนี้ยังไม่พร้อมใช้งาน", ShowTranslation = true, ContinueLabel = "ปิด" },
                        new ScreenHandlers { OnContinue = dialogue.EndConversation });
                    yield break;
                }

                StepResultData result = null;
                yield return PlayStep(id, quest, step, data, r => result = r);
                if (!Alive(id) || result == null) yield break;
                current = result.currentStepOrder;
            }

            QuestCompletionData completion = null;
            yield return Retrying(id, name, "บันทึกผลเควสต์ไม่สำเร็จ", done => _client.PostJson<QuestCompletionData>(questPath + "/complete", null, r =>
            {
                if (r.Success) completion = r.Data;
                done(r.Success, r.StatusCode, r.RawBody);
            }));
            if (!Alive(id) || completion == null) yield break;

            if (completion.player != null) ShowStats(completion.player.playerLevel, completion.player.totalExp, completion.player.expForNextLevel, completion.player.coins);
            QuestCompleted?.Invoke(completion);

            ShowView(new DialogueView
            {
                Speaker = "เควสต์สำเร็จ! " + quest.title,
                Line = "Quest complete! Great job.",
                Translation = QuestFlow.ResultText(completion),
                ShowTranslation = true,
                FeedbackQuality = completion.score >= 80 ? "best" : completion.score >= 50 ? "ok" : "poor",
                FeedbackTitle = "คะแนน " + completion.score + "/100",
                ContinueLabel = "ปิด",
            }, new ScreenHandlers { OnContinue = dialogue.EndConversation });
        }

        /// <summary>Plays one step until it is passed (retrying wrong answers). Reports the passing step result.</summary>
        private IEnumerator PlayStep(int id, QuestDetailData quest, QuestStepData step, DialogueData data, Action<StepResultData> onPassed)
        {
            string label = quest.title + " · " + QuestFlow.StepLabel(quest, step.stepOrder);
            string submitPath = "api/v1/quests/" + Uri.EscapeDataString(quest.questCode) + "/steps/" + step.stepOrder + "/submit";

            while (Alive(id))
            {
                var answer = new SubmitStepData();
                string playerAnswer = null;

                switch (step.stepType)
                {
                    case QuestFlow.Dialogue:
                    {
                        bool finished = false;
                        dialogue.RunDialogue(data, _ => finished = true);
                        while (!finished && Alive(id)) yield return null;
                        answer.completed = true;
                        break;
                    }
                    case QuestFlow.Vocabulary:
                    {
                        var wait = new ScreenWait();
                        ShowView(new DialogueView
                        {
                            Speaker = label,
                            Line = step.instruction,
                            Translation = QuestFlow.VocabularyText(step),
                            ShowTranslation = true,
                            ContinueLabel = "จำแล้ว ไปต่อ",
                        }, wait.Handlers());
                        yield return wait.Until(() => !Alive(id));
                        answer.completed = true;
                        break;
                    }
                    case QuestFlow.MultipleChoice:
                    {
                        var options = step.options ?? new ChoiceOptionData[0];
                        var texts = new string[options.Length];
                        for (int i = 0; i < options.Length; i++) texts[i] = options[i].text;
                        var wait = new ScreenWait();
                        ShowView(new DialogueView
                        {
                            Speaker = label,
                            Line = step.question,
                            Translation = step.instruction,
                            Hint = step.hintTh,
                            ShowTranslation = true,
                            Choices = texts,
                        }, wait.Handlers());
                        yield return wait.Until(() => !Alive(id));
                        if (wait.Choice < 0 || wait.Choice >= options.Length) yield break;
                        answer.optionId = options[wait.Choice].id;
                        playerAnswer = options[wait.Choice].text;
                        break;
                    }
                    default: // Speaking (typed fallback) / Writing
                    {
                        var wait = new ScreenWait();
                        ShowView(new DialogueView
                        {
                            Speaker = label,
                            Line = step.prompt,
                            Translation = step.instruction,
                            Hint = step.hintTh,
                            ShowTranslation = true,
                            TextInput = true,
                            TextPrompt = step.stepType == QuestFlow.Speaking
                                ? "พิมพ์สิ่งที่จะพูด (โหมดพิมพ์: ไมโครโฟนจะใช้ได้เมื่อเปิดบริการเสียงที่เซิร์ฟเวอร์)"
                                : "พิมพ์คำตอบเป็นภาษาอังกฤษ",
                            ContinueLabel = "ส่งคำตอบ",
                        }, wait.Handlers());
                        yield return wait.Until(() => !Alive(id));
                        answer.text = wait.Text;
                        playerAnswer = wait.Text;
                        break;
                    }
                }

                if (!Alive(id)) yield break;

                StepResultData result = null;
                yield return Retrying(id, label, "ส่งคำตอบไม่สำเร็จ", done => _client.PostJson<StepResultData>(submitPath, answer, r =>
                {
                    if (r.Success) result = r.Data;
                    done(r.Success, r.StatusCode, r.RawBody);
                }));
                if (!Alive(id) || result == null) yield break;

                bool learningStep = step.stepType == QuestFlow.Dialogue || step.stepType == QuestFlow.Vocabulary;
                if (result.passed && learningStep)
                {
                    onPassed(result);
                    yield break;
                }

                var feedback = new ScreenWait();
                ShowView(new DialogueView
                {
                    Speaker = label,
                    Line = result.passed && !string.IsNullOrEmpty(result.sampleAnswer) ? "Model answer: " + result.sampleAnswer : (!string.IsNullOrEmpty(step.question) ? step.question : step.prompt),
                    PlayerAnswer = playerAnswer,
                    FeedbackQuality = result.passed ? "best" : "poor",
                    FeedbackTitle = result.passed ? "ถูกต้อง!" : "ยังไม่ถูก ลองอีกครั้งนะ",
                    FeedbackText = result.feedbackTh,
                    ContinueLabel = result.passed ? "ต่อไป" : "ลองใหม่",
                }, feedback.Handlers());
                yield return feedback.Until(() => !Alive(id));

                if (result.passed)
                {
                    onPassed(result);
                    yield break;
                }
            }
        }

        /// <summary>
        /// Runs a request; on failure shows the reason with Retry / Close. Retrying is safe: the server ignores
        /// duplicates (passed steps, completed quests). Sign-in problems end the quest flow.
        /// </summary>
        private IEnumerator Retrying(int id, string title, string failedText, Func<Action<bool, long, string>, IEnumerator> request)
        {
            while (Alive(id))
            {
                bool ok = false;
                long status = 0;
                string body = null;
                yield return request((success, code, raw) =>
                {
                    ok = success;
                    status = code;
                    body = raw;
                });
                if (ok || !Alive(id)) yield break;

                var problem = ApiClient.ReadProblem(body);
                if (status == 401) AuthSession.SignOut();
                bool canRetry = status == 0 || status >= 500 || (problem != null && problem.code == "concurrent_update");

                var wait = new ScreenWait();
                ShowView(new DialogueView
                {
                    Speaker = title,
                    Line = failedText,
                    Translation = AuthMessages.ForProblem(status, problem != null ? problem.code : null)
                                  + (problem != null && !string.IsNullOrEmpty(problem.title) ? "\n(" + problem.title + ")" : ""),
                    ShowTranslation = true,
                    Choices = canRetry ? new[] { "ลองอีกครั้ง", "ปิด (ความคืบหน้าถูกบันทึกไว้แล้ว)" } : new[] { "ปิด" },
                }, wait.Handlers());
                yield return wait.Until(() => !Alive(id));
                if (!Alive(id)) yield break;
                if (!canRetry || wait.Choice != 0)
                {
                    dialogue.EndConversation();
                    yield break;
                }
            }
        }

        private IEnumerator RefreshStats()
        {
            if (_client == null || !AuthSession.IsLoggedIn)
            {
                if (panel != null) panel.SetStats("ยังไม่ได้เข้าสู่ระบบ (เริ่มจากฉาก Boot เพื่อทำเควสต์)");
                yield break;
            }

            yield return _client.GetJson<PlayerProfileData>("api/v1/players/me", r =>
            {
                if (r.Success && r.Data != null) ShowStats(r.Data.playerLevel, r.Data.totalExp, r.Data.expForNextLevel, r.Data.coins);
                else if (r.StatusCode == 401) AuthSession.SignOut();
            });
        }

        private void ShowStats(int level, long exp, long next, long coins)
        {
            if (panel != null) panel.SetStats((AuthSession.DisplayName ?? "") + "   " + QuestFlow.StatsText(level, exp, next, coins));
        }

        private void ShowView(DialogueView view, ScreenHandlers handlers)
        {
            if (dialogue != null) dialogue.ShowScreen(view, handlers);
        }

        /// <summary>Waits for one answer on a custom screen.</summary>
        private sealed class ScreenWait
        {
            public int Choice = -1;
            public string Text;
            public bool Done;

            public ScreenHandlers Handlers() => new ScreenHandlers
            {
                OnChoice = i => { Choice = i; Done = true; },
                OnContinue = () => Done = true,
                OnText = t => { Text = t; Done = true; },
            };

            public IEnumerator Until(Func<bool> cancelled)
            {
                while (!Done && !cancelled()) yield return null;
            }
        }
    }
}
