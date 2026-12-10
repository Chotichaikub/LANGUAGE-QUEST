using System;
using System.Collections;
using LanguageQuest.Client.Achievements;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.Learning
{
    /// <summary>
    /// Learning engine screens (Phase 6), shown in the dialogue box:
    /// R = vocabulary review (spaced repetition, meanings checked by the server),
    /// P = progress (5 skills, vocabulary, recent mistakes, recommendations).
    /// Needs a signed-in player (start from the Boot scene).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LearningController : MonoBehaviour
    {
        [SerializeField] private ApiClientSettings settings = null;
        [SerializeField] private DialogueController dialogue = null;

        [Range(1, 30)] [SerializeField] private int wordsPerReview = 10;

        private ApiClient _client;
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

        private void OnEnded(NPC.NpcCharacter npc, DialogueRunner runner) => _session++;

        private void Update()
        {
            if (dialogue == null || dialogue.IsInConversation) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.rKey.wasPressedThisFrame) OpenReview();
            else if (keyboard.pKey.wasPressedThisFrame) OpenProgress();
        }

        public void OpenReview() => Open("ทบทวนคำศัพท์", ReviewFlow);

        public void OpenProgress() => Open("ความก้าวหน้า", ProgressFlow);

        private void Open(string title, Func<int, IEnumerator> flow)
        {
            if (dialogue == null || !dialogue.OpenSystemConversation(title)) return;
            _session++;
            int id = _session;
            if (_client == null || !AuthSession.IsLoggedIn)
            {
                ShowMessage(title, "Please sign in first.", "ต้องเข้าสู่ระบบก่อน: เริ่มเกมจากฉาก Boot แล้วเข้าสู่ระบบ");
                return;
            }
            StartCoroutine(flow(id));
        }

        private bool Alive(int id) => id == _session && dialogue != null && dialogue.IsInConversation;

        private IEnumerator ReviewFlow(int id)
        {
            const string title = "ทบทวนคำศัพท์";
            ReviewQueueData queue = null;
            long status = 0;
            string body = null;
            yield return _client.GetJson<ReviewQueueData>("api/v1/learning/review?limit=" + wordsPerReview, r =>
            {
                queue = r.Success ? r.Data : null;
                status = r.StatusCode;
                body = r.RawBody;
            });
            if (!Alive(id)) yield break;
            if (queue == null)
            {
                ShowError(title, status, body);
                yield break;
            }

            if (queue.items == null || queue.items.Length == 0)
            {
                ShowMessage(title, "No words to review right now.",
                    string.IsNullOrEmpty(queue.nextDueAt)
                        ? "ยังไม่มีคำศัพท์ในคลัง: ทำเควสต์ที่มีขั้นคำศัพท์ก่อน (เช่น Order Coffee กับ Mia)"
                        : "ยังไม่มีคำที่ถึงเวลาทบทวน · ครั้งถัดไป " + LearningFlow.LocalTime(queue.nextDueAt));
                yield break;
            }

            int correct = 0;
            for (int i = 0; i < queue.items.Length && Alive(id); i++)
            {
                var item = queue.items[i];
                var options = item.options ?? new ReviewOptionData[0];
                var meanings = new string[options.Length];
                for (int o = 0; o < options.Length; o++) meanings[o] = options[o].meaningTh;

                int choice = -1;
                bool answered = false;
                dialogue.ShowScreen(new DialogueView
                {
                    Speaker = title + "  (" + (i + 1) + "/" + queue.items.Length + ")",
                    Line = item.word + (string.IsNullOrEmpty(item.pronunciation) ? "" : "   " + item.pronunciation),
                    Translation = "เลือกความหมายที่ถูกต้อง",
                    ShowTranslation = true,
                    Hint = string.IsNullOrEmpty(item.exampleSentence) ? null : "\"" + item.exampleSentence + "\"",
                    Choices = meanings,
                }, new ScreenHandlers { OnChoice = c => { choice = c; answered = true; } });
                while (!answered && Alive(id)) yield return null;
                if (!Alive(id)) yield break;

                ReviewResultData result = null;
                yield return _client.PostJson<ReviewResultData>("api/v1/learning/review",
                    new ReviewAnswerData { vocabularyId = item.vocabularyId, chosenVocabularyId = options[choice].vocabularyId },
                    r =>
                    {
                        result = r.Success ? r.Data : null;
                        status = r.StatusCode;
                        body = r.RawBody;
                    });
                if (!Alive(id)) yield break;
                if (result == null)
                {
                    ShowError(title, status, body);
                    yield break;
                }
                if (result.correct) correct++;

                bool next = false;
                dialogue.ShowScreen(new DialogueView
                {
                    Speaker = title + "  (" + (i + 1) + "/" + queue.items.Length + ")",
                    Line = item.word,
                    PlayerAnswer = meanings[choice],
                    FeedbackQuality = result.correct ? "best" : "poor",
                    FeedbackTitle = result.correct ? "ถูกต้อง!" : "ยังไม่ถูก",
                    FeedbackText = LearningFlow.ReviewFeedback(result),
                    ContinueLabel = i + 1 < queue.items.Length ? "คำต่อไป" : "ดูสรุป",
                }, new ScreenHandlers { OnContinue = () => next = true });
                while (!next && Alive(id)) yield return null;
            }

            if (!Alive(id)) yield break;
            ShowMessage(title, "Review finished!",
                "ตอบถูก " + correct + "/" + queue.items.Length + " คำ" +
                (queue.dueCount > queue.items.Length ? "\nยังเหลือคำที่ถึงเวลาทบทวนอีก " + (queue.dueCount - queue.items.Length) + " คำ (กด R อีกครั้ง)" : ""));
        }

        private IEnumerator ProgressFlow(int id)
        {
            const string title = "ความก้าวหน้า";
            while (Alive(id))
            {
                LearningProgressData progress = null;
                RecommendationData[] recommendations = null;
                DashboardData dashboard = null;
                long status = 0;
                string body = null;

                yield return _client.GetJson<LearningProgressData>("api/v1/learning/progress", r =>
                {
                    progress = r.Success ? r.Data : null;
                    status = r.StatusCode;
                    body = r.RawBody;
                });
                if (!Alive(id)) yield break;
                if (progress == null)
                {
                    ShowError(title, status, body);
                    yield break;
                }

                yield return _client.GetJsonArray<RecommendationListData>("api/v1/learning/recommendations", r =>
                {
                    if (r.Success && r.Data != null) recommendations = r.Data.items;
                });
                yield return _client.GetJson<DashboardData>("api/v1/players/me/dashboard", r =>
                {
                    if (r.Success) dashboard = r.Data;
                });
                if (!Alive(id)) yield break;

                bool reviewDue = progress.vocabulary != null && progress.vocabulary.due > 0;
                var choices = new System.Collections.Generic.List<string> { "ดูความสำเร็จ" + (dashboard != null ? " (" + dashboard.achievementsEarned + "/" + dashboard.achievementsTotal + ")" : "") };
                if (reviewDue) choices.Add("ทบทวนคำศัพท์ตอนนี้");

                string summary = LearningFlow.SummaryText(progress, recommendations);
                string head = AchievementFlow.DashboardText(dashboard);
                int choice = -1;
                bool done = false;
                dialogue.ShowScreen(new DialogueView
                {
                    Speaker = title + (string.IsNullOrEmpty(AuthSession.DisplayName) ? "" : " · " + AuthSession.DisplayName),
                    Line = LearningFlow.SkillsText(progress),
                    Translation = string.IsNullOrEmpty(head) ? summary : head + "\n" + summary,
                    ShowTranslation = true,
                    Choices = choices.ToArray(),
                    ContinueLabel = "ปิด",
                }, new ScreenHandlers { OnChoice = c => { choice = c; done = true; }, OnContinue = () => done = true });
                while (!done && Alive(id)) yield return null;
                if (!Alive(id)) yield break;

                if (choice == 0)
                {
                    bool back = false;
                    yield return AchievementsScreen(id, () => back = true);
                    if (back && Alive(id)) continue; // back to the progress screen
                    yield break;
                }

                dialogue.EndConversation();
                if (choice == 1) OpenReview();
                yield break;
            }
        }

        /// <summary>List of achievements; <paramref name="onBack"/> runs when the player picks "back".</summary>
        private IEnumerator AchievementsScreen(int id, Action onBack)
        {
            const string title = "ความสำเร็จ";
            AchievementData[] items = null;
            long status = 0;
            string body = null;
            yield return _client.GetJsonArray<AchievementListData>("api/v1/achievements", r =>
            {
                items = r.Success && r.Data != null ? r.Data.items : null;
                status = r.StatusCode;
                body = r.RawBody;
            });
            if (!Alive(id)) yield break;
            if (items == null)
            {
                ShowError(title, status, body);
                yield break;
            }

            bool done = false;
            bool back = false;
            dialogue.ShowScreen(new DialogueView
            {
                Speaker = title + "  " + AchievementFlow.EarnedCount(items) + "/" + items.Length,
                Line = "Achievements",
                Translation = AchievementFlow.ListText(items),
                ShowTranslation = true,
                Choices = new[] { "กลับไปหน้าความก้าวหน้า" },
                ContinueLabel = "ปิด",
            }, new ScreenHandlers { OnChoice = _ => { back = true; done = true; }, OnContinue = () => done = true });
            while (!done && Alive(id)) yield return null;
            if (!Alive(id)) yield break;

            if (back) onBack();
            else dialogue.EndConversation();
        }

        private void ShowMessage(string title, string line, string thai)
        {
            dialogue.ShowScreen(new DialogueView
            {
                Speaker = title,
                Line = line,
                Translation = thai,
                ShowTranslation = true,
                ContinueLabel = "ปิด",
            }, new ScreenHandlers { OnContinue = dialogue.EndConversation });
        }

        private void ShowError(string title, long status, string body)
        {
            var problem = ApiClient.ReadProblem(body);
            if (status == 401) AuthSession.SignOut();
            ShowMessage(title, "Something went wrong.", AuthMessages.ForProblem(status, problem != null ? problem.code : null));
        }
    }
}
