using System;
using System.Collections;
using System.Collections.Generic;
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
    /// MVP2 (M2.1): quests can also be started from the Quest Board (key Q, no NPC), and each step type is
    /// played by a renderer from a registry (add a type = add one renderer), submitted by its stable step key.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestController : MonoBehaviour, IConversationExtension
    {
        [SerializeField] private ApiClientSettings settings = null;
        [SerializeField] private DialogueController dialogue = null;
        [SerializeField] private DialoguePanel panel = null;

        private ApiClient _client;
        private int _conversation;

        /// <summary>Plays one step on screen and fills <see cref="StepContext.Answer"/> (or sets Cancelled).</summary>
        private delegate IEnumerator StepRenderer(StepContext context);

        private readonly Dictionary<string, StepRenderer> _renderers = new Dictionary<string, StepRenderer>(StringComparer.Ordinal);

        private sealed class StepContext
        {
            public int Id;
            public QuestDetailData Quest;
            public QuestStepData Step;
            public string Label;
            public DialogueData NpcDialogue;
            public SubmitStepData Answer = new SubmitStepData();
            public string PlayerAnswer;
            public bool Cancelled;
        }

        /// <summary>Raised after a quest is completed (result from the server).</summary>
        public event Action<QuestCompletionData> QuestCompleted;

        private void Awake()
        {
            if (settings != null) _client = new ApiClient(settings);

            _renderers[QuestFlow.Dialogue] = PlayDialogue;
            _renderers[QuestFlow.Vocabulary] = PlayVocabulary;
            _renderers[QuestFlow.MultipleChoice] = PlayChoice;
            _renderers[QuestFlow.Listening] = PlayChoice;
            _renderers[QuestFlow.Speaking] = PlayFreeText;
            _renderers[QuestFlow.Writing] = PlayFreeText;
            _renderers[QuestFlow.MatchVocabulary] = PlayMatch;
            _renderers[QuestFlow.ArrangeSentence] = PlayArrange;
            _renderers[QuestFlow.RolePlay] = PlayRolePlay;
        }

        /// <summary>
        /// Quest Board entry (no NPC): plays <paramref name="quest"/> inside the already open system conversation.
        /// The board showed the details, so there is no offer screen.
        /// </summary>
        public bool PlayFromBoard(QuestDetailData quest)
        {
            if (_client == null || quest == null || dialogue == null || !dialogue.IsInConversation || !AuthSession.IsLoggedIn) return false;
            _conversation++;
            StartCoroutine(Run(_conversation, null, null, quest));
            return true;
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
            StartCoroutine(Run(_conversation, npc, data, null));
            return true;
        }

        private void OnConversationEnded(NpcCharacter npc, DialogueRunner runner)
        {
            _conversation++;
            // Reviews and free talk can grant achievement EXP (Phase 8): keep the HUD badge current.
            if (isActiveAndEnabled) StartCoroutine(RefreshStats());
        }

        private bool Alive(int id) => id == _conversation && dialogue != null && dialogue.IsInConversation;

        private IEnumerator Run(int id, NpcCharacter npc, DialogueData data, QuestDetailData fromBoard)
        {
            bool board = fromBoard != null;
            string name = npc != null ? npc.DisplayName : fromBoard.title;
            string questPath = "api/v1/quests/" + Uri.EscapeDataString(board ? fromBoard.questCode : data.questCode);
            QuestDetailData quest = fromBoard;
            long failStatus = 0;

            if (!board)
            {
                ShowView(new DialogueView { Speaker = name, Line = "...", Translation = "กำลังโหลดเควสต์", ShowTranslation = true }, null);
                yield return _client.GetJson<QuestDetailData>(questPath, r =>
                {
                    if (r.Success) quest = r.Data;
                    else failStatus = r.StatusCode;
                });
                if (!Alive(id)) yield break;
            }

            if (quest == null)
            {
                if (failStatus == 401) AuthSession.SignOut();
                Debug.LogWarning("[Quest] Could not load " + data.questCode + " (" + failStatus + "); talking without the quest.", this);
                dialogue.RunDialogue(data, _ => dialogue.EndConversation());
                yield break;
            }

            // From the board the details were shown already and the player chose to play: no offer screen.
            if (!board) switch (QuestFlow.Entry(quest))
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
                if (!QuestFlow.IsSupported(step) || !_renderers.ContainsKey(step.stepType))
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
            bool failed = QuestFlow.IsFailed(completion);
            if (!failed) QuestCompleted?.Invoke(completion);

            // M2.3 result screen: pass/fail, dimension scores, strengths, tips; model answers and retry on request.
            string review = QuestFlow.ReviewText(completion);
            while (Alive(id))
            {
                var choices = new System.Collections.Generic.List<string>();
                if (failed) choices.Add("ลองใหม่ตั้งแต่ขั้นแรก");
                if (review.Length > 0) choices.Add("ดูคำตอบตัวอย่าง");
                choices.Add("ปิด");
                var wait = new ScreenWait();
                ShowView(new DialogueView
                {
                    Speaker = (failed ? "ยังไม่ผ่าน: " : completion.isCheckpoint ? "ผ่านด่านทดสอบ! " : "เควสต์สำเร็จ! ") + quest.title,
                    Line = failed ? "Not quite yet. You can try again!" : "Quest complete! Great job.",
                    Translation = QuestFlow.ResultText(completion),
                    ShowTranslation = true,
                    FeedbackQuality = failed ? "poor" : completion.score >= 80 ? "best" : "ok",
                    FeedbackTitle = "คะแนน " + completion.score + "/100" + (completion.passScore > 0 ? " (ผ่านที่ " + completion.passScore + ")" : ""),
                    Choices = choices.ToArray(),
                }, wait.Handlers());
                yield return wait.Until(() => !Alive(id));
                if (!Alive(id) || wait.Choice < 0) yield break;

                string picked = choices[wait.Choice];
                if (picked == "ปิด")
                {
                    dialogue.EndConversation();
                    yield break;
                }

                if (picked == "ดูคำตอบตัวอย่าง")
                {
                    var back = new ScreenWait();
                    ShowView(new DialogueView
                    {
                        Speaker = "คำตอบตัวอย่าง · " + quest.title,
                        Line = "Study these answers.",
                        Translation = review,
                        ShowTranslation = true,
                        ContinueLabel = "กลับ",
                    }, back.Handlers());
                    yield return back.Until(() => !Alive(id));
                    continue;
                }

                // Retry: a new try from step 1 (the server restarts a failed quest on start).
                quest.status = "Failed";
                StartCoroutine(Run(id, npc, data, quest));
                yield break;
            }
        }

        /// <summary>Plays one step until it is passed (retrying wrong answers). Reports the passing step result.</summary>
        private IEnumerator PlayStep(int id, QuestDetailData quest, QuestStepData step, DialogueData data, Action<StepResultData> onPassed)
        {
            string label = quest.title + " · " + QuestFlow.StepLabel(quest, step.stepOrder);
            // MVP2: submit by the stable step key; the order is the MVP1 fallback.
            string stepRef = !string.IsNullOrEmpty(step.stepKey) ? Uri.EscapeDataString(step.stepKey) : step.stepOrder.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string submitPath = "api/v1/quests/" + Uri.EscapeDataString(quest.questCode) + "/steps/" + stepRef + "/submit";

            while (Alive(id))
            {
                var context = new StepContext { Id = id, Quest = quest, Step = step, Label = label, NpcDialogue = data };
                yield return _renderers[step.stepType](context);
                if (!Alive(id) || context.Cancelled) yield break;

                StepResultData result = null;
                yield return Retrying(id, label, "ส่งคำตอบไม่สำเร็จ", done => _client.PostJson<StepResultData>(submitPath, context.Answer, r =>
                {
                    if (r.Success) result = r.Data;
                    done(r.Success, r.StatusCode, r.RawBody);
                }));
                if (!Alive(id) || result == null) yield break;

                if (result.passed && QuestFlow.IsLearningStep(step))
                {
                    onPassed(result);
                    yield break;
                }

                string scores = QuestFlow.ScoreText(result);
                var feedback = new ScreenWait();
                ShowView(new DialogueView
                {
                    Speaker = label,
                    Line = result.passed && !string.IsNullOrEmpty(result.sampleAnswer)
                        ? "Model answer: " + result.sampleAnswer
                        : (!string.IsNullOrEmpty(step.question) ? step.question : !string.IsNullOrEmpty(step.prompt) ? step.prompt : step.instruction),
                    PlayerAnswer = context.PlayerAnswer,
                    FeedbackQuality = result.passed ? "best" : "poor",
                    FeedbackTitle = result.passed ? "ถูกต้อง!" : "ยังไม่ถูก ลองอีกครั้งนะ",
                    FeedbackText = string.IsNullOrEmpty(scores) ? result.feedbackTh : result.feedbackTh + "\n" + scores,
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

        // ---------------- step renderers (registry: one per step type) ----------------

        private IEnumerator PlayDialogue(StepContext c)
        {
            var data = c.NpcDialogue;
            if (data == null || data.dialogueCode != c.Step.dialogueCode)
            {
                // From the Quest Board (or another NPC's quest): load the step's own dialogue.
                data = null;
                yield return Retrying(c.Id, c.Label, "โหลดบทสนทนาไม่สำเร็จ", done => _client.GetJson<DialogueData>(
                    "api/v1/dialogues/" + Uri.EscapeDataString(c.Step.dialogueCode ?? string.Empty), r =>
                    {
                        if (r.Success) data = r.Data;
                        done(r.Success, r.StatusCode, r.RawBody);
                    }));
                if (data == null)
                {
                    c.Cancelled = true;
                    yield break;
                }
            }

            bool finished = false;
            dialogue.RunDialogue(data, _ => finished = true);
            while (!finished && Alive(c.Id)) yield return null;
            c.Answer.completed = true;
        }

        private IEnumerator PlayVocabulary(StepContext c)
        {
            var wait = new ScreenWait();
            ShowView(new DialogueView
            {
                Speaker = c.Label,
                Line = c.Step.instruction,
                Translation = QuestFlow.VocabularyText(c.Step),
                ShowTranslation = true,
                ContinueLabel = "จำแล้ว ไปต่อ",
            }, wait.Handlers());
            yield return wait.Until(() => !Alive(c.Id));
            c.Answer.completed = true;
        }

        /// <summary>MultipleChoice and Listening (Listening shows the transcript until audio exists).</summary>
        private IEnumerator PlayChoice(StepContext c)
        {
            var options = c.Step.options ?? new ChoiceOptionData[0];
            var texts = new string[options.Length];
            for (int i = 0; i < options.Length; i++) texts[i] = options[i].text;
            bool listening = c.Step.stepType == QuestFlow.Listening;
            var wait = new ScreenWait();
            ShowView(new DialogueView
            {
                Speaker = c.Label,
                Line = listening ? QuestFlow.ListeningText(c.Step) + "\n\n" + c.Step.question : c.Step.question,
                Translation = c.Step.instruction,
                Hint = c.Step.hintTh,
                ShowTranslation = true,
                Choices = texts,
            }, wait.Handlers());
            yield return wait.Until(() => !Alive(c.Id));
            if (wait.Choice < 0 || wait.Choice >= options.Length)
            {
                c.Cancelled = true;
                yield break;
            }
            c.Answer.optionId = options[wait.Choice].id;
            c.PlayerAnswer = options[wait.Choice].text;
        }

        /// <summary>Speaking (typed fallback) and Writing.</summary>
        private IEnumerator PlayFreeText(StepContext c)
        {
            var wait = new ScreenWait();
            ShowView(new DialogueView
            {
                Speaker = c.Label,
                Line = c.Step.prompt,
                Translation = c.Step.instruction,
                Hint = c.Step.hintTh,
                ShowTranslation = true,
                TextInput = true,
                TextPrompt = c.Step.stepType == QuestFlow.Speaking
                    ? "พิมพ์สิ่งที่จะพูดเป็นภาษาอังกฤษ"
                    : "พิมพ์คำตอบเป็นภาษาอังกฤษ",
                ContinueLabel = "ส่งคำตอบ",
            }, wait.Handlers());
            yield return wait.Until(() => !Alive(c.Id));
            c.Answer.text = wait.Text;
            c.PlayerAnswer = wait.Text;
        }

        /// <summary>
        /// RolePlay (M2.5): a conversation with the NPC, one line at a time. The player picks a reply or types one;
        /// the server scores it and answers as the NPC. When the conversation ends the step is submitted with it.
        /// </summary>
        private IEnumerator PlayRolePlay(StepContext c)
        {
            // Intro: scenario and goal.
            var intro = new ScreenWait();
            ShowView(new DialogueView
            {
                Speaker = c.Label,
                Line = c.Step.prompt,
                Translation = "เป้าหมาย: " + c.Step.hintTh + "\n" + c.Step.instruction,
                ShowTranslation = true,
                ContinueLabel = "เริ่มคุย",
            }, intro.Handlers());
            yield return intro.Until(() => !Alive(c.Id));
            if (!Alive(c.Id)) yield break;

            ConversationTurnData turn = null;
            var start = new StartConversationData { questCode = c.Quest.questCode, stepKey = c.Step.stepKey };
            yield return Retrying(c.Id, c.Label, "เริ่มบทสนทนาไม่สำเร็จ", done => _client.PostJson<ConversationTurnData>("api/v1/ai/conversations", start, r =>
            {
                if (r.Success) turn = r.Data;
                done(r.Success, r.StatusCode, r.RawBody);
            }));
            if (!Alive(c.Id) || turn == null)
            {
                c.Cancelled = true;
                yield break;
            }

            string path = "api/v1/ai/conversations/" + Uri.EscapeDataString(turn.conversationId) + "/messages";
            string speaker = string.IsNullOrEmpty(turn.npcName) ? c.Label : turn.npcName;
            int sent = 0;
            while (!turn.ended && Alive(c.Id))
            {
                // Choose a reply (or "type my own"); free mode without choices goes straight to typing.
                string reply = null;
                if (!RolePlayFlow.TypeOnly(turn))
                {
                    var options = RolePlayFlow.ChoiceTexts(turn);
                    var pick = new ScreenWait();
                    ShowView(new DialogueView
                    {
                        Speaker = RolePlayFlow.Title(speaker, turn),
                        Line = turn.npcText,
                        Translation = RolePlayFlow.HelpText(turn),
                        ShowTranslation = true,
                        Hint = turn.hintTh,
                        Choices = options,
                    }, pick.Handlers());
                    yield return pick.Until(() => !Alive(c.Id));
                    if (!Alive(c.Id) || pick.Choice < 0) yield break;
                    if (pick.Choice < options.Length - 1) reply = options[pick.Choice];
                }

                if (reply == null)
                {
                    var typed = new ScreenWait();
                    ShowView(new DialogueView
                    {
                        Speaker = RolePlayFlow.Title(speaker, turn),
                        Line = turn.npcText,
                        Translation = RolePlayFlow.HelpText(turn),
                        ShowTranslation = true,
                        Hint = turn.hintTh,
                        TextInput = true,
                        TextPrompt = "พิมพ์คำตอบเป็นภาษาอังกฤษ",
                        ContinueLabel = "ส่ง",
                    }, typed.Handlers());
                    yield return typed.Until(() => !Alive(c.Id));
                    if (!Alive(c.Id) || string.IsNullOrEmpty(typed.Text)) yield break;
                    reply = typed.Text;
                }

                sent++;
                var message = new ConversationMessageData { text = reply, clientMessageId = turn.conversationId + "-" + sent };
                ConversationTurnData next = null;
                yield return Retrying(c.Id, c.Label, "ส่งข้อความไม่สำเร็จ", done => _client.PostJson<ConversationTurnData>(path, message, r =>
                {
                    if (r.Success) next = r.Data;
                    done(r.Success, r.StatusCode, r.RawBody);
                }));
                if (!Alive(c.Id) || next == null)
                {
                    c.Cancelled = true;
                    yield break;
                }

                if (RolePlayFlow.ShowFeedback(next))
                {
                    var seen = new ScreenWait();
                    ShowView(new DialogueView
                    {
                        Speaker = RolePlayFlow.Title(speaker, turn),
                        Line = turn.npcText,
                        PlayerAnswer = reply,
                        FeedbackQuality = RolePlayFlow.FeedbackQuality(next),
                        FeedbackTitle = RolePlayFlow.FeedbackTitle(next),
                        FeedbackText = RolePlayFlow.FeedbackText(next),
                        ContinueLabel = "ต่อไป",
                    }, seen.Handlers());
                    yield return seen.Until(() => !Alive(c.Id));
                    if (!Alive(c.Id)) yield break;
                }

                turn = next;
            }

            // The NPC's closing line, then the step is submitted with the conversation.
            var end = new ScreenWait();
            ShowView(new DialogueView
            {
                Speaker = speaker,
                Line = turn.npcText,
                Translation = (string.IsNullOrEmpty(turn.npcTextTh) ? "" : turn.npcTextTh + "\n") + RolePlayFlow.EndText(turn),
                ShowTranslation = true,
                ContinueLabel = "ส่งผล",
            }, end.Handlers());
            yield return end.Until(() => !Alive(c.Id));
            c.Answer.conversationId = turn.conversationId;
            c.PlayerAnswer = "(บทสนทนากับ " + speaker + ")";
        }

        private IEnumerator PlayMatch(StepContext c)
        {
            var session = new MatchSession(c.Step);
            while (!session.IsComplete && Alive(c.Id))
            {
                string done = session.SummaryText();
                var wait = new ScreenWait();
                ShowView(new DialogueView
                {
                    Speaker = c.Label + "  (" + (session.Index + 1) + "/" + session.Total + ")",
                    Line = session.Current.text,
                    Translation = c.Step.instruction + (done.Length > 0 ? "\n" + done : ""),
                    ShowTranslation = true,
                    Hint = c.Step.hintTh,
                    Choices = session.ChoiceTexts(),
                }, wait.Handlers());
                yield return wait.Until(() => !Alive(c.Id));
                if (!Alive(c.Id)) yield break;
                session.Choose(wait.Choice);
            }

            c.Answer.matches = session.Answer();
            c.PlayerAnswer = session.SummaryText();
        }

        private IEnumerator PlayArrange(StepContext c)
        {
            var session = new ArrangeSession(c.Step);
            while (!session.IsComplete && Alive(c.Id))
            {
                string sentence = session.Sentence();
                var wait = new ScreenWait();
                ShowView(new DialogueView
                {
                    Speaker = c.Label,
                    Line = sentence.Length > 0 ? sentence + " ..." : "...",
                    Translation = c.Step.instruction,
                    ShowTranslation = true,
                    Hint = c.Step.hintTh,
                    Choices = session.ChoiceTexts(),
                }, wait.Handlers());
                yield return wait.Until(() => !Alive(c.Id));
                if (!Alive(c.Id)) yield break;
                session.Choose(wait.Choice);
            }

            c.Answer.order = session.Answer();
            c.PlayerAnswer = session.Sentence();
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
