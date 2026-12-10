using System;
using System.Collections;
using System.Collections.Generic;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LanguageQuest.Client.Quest
{
    /// <summary>
    /// Quest Board (MVP2 M2.1, key Q): the main way into quests. Shows the learning path from the server
    /// (GET /quests/path): level → quest list → details (scenario, objectives, time, reward, why locked) → play.
    /// Playing is handed to <see cref="QuestController"/> in the same dialogue box, without an NPC.
    /// Locks, statuses and rewards all come from the server.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestBoardController : MonoBehaviour
    {
        private const string Title = "กระดานเควสต์";

        [SerializeField] private ApiClientSettings settings = null;
        [SerializeField] private DialogueController dialogue = null;
        [SerializeField] private QuestController quests = null;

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
            if (keyboard != null && keyboard.qKey.wasPressedThisFrame) Open();
        }

        public void Open()
        {
            if (dialogue == null || !dialogue.OpenSystemConversation(Title)) return;
            _session++;
            int id = _session;
            if (_client == null || !AuthSession.IsLoggedIn)
            {
                Show(new DialogueView
                {
                    Speaker = Title,
                    Line = "Please sign in first.",
                    Translation = "ต้องเข้าสู่ระบบก่อน: เริ่มเกมจากฉาก Boot แล้วเข้าสู่ระบบ",
                    ShowTranslation = true,
                    ContinueLabel = "ปิด",
                }, new ScreenHandlers { OnContinue = dialogue.EndConversation });
                return;
            }
            StartCoroutine(Board(id));
        }

        private bool Alive(int id) => id == _session && dialogue != null && dialogue.IsInConversation;

        private IEnumerator Board(int id)
        {
            string levelCode = null;
            while (Alive(id))
            {
                // Reload each time we come back to the board: statuses change after playing.
                QuestPathData path = null;
                yield return Load<QuestPathData>(id, "api/v1/quests/path", d => path = d);
                if (!Alive(id) || path == null) yield break;

                var levels = path.levels ?? new QuestPathLevelData[0];
                if (levelCode == null)
                {
                    var labels = new List<string>();
                    foreach (var level in levels) labels.Add(QuestBoardFlow.LevelChoice(level));
                    labels.Add("ปิด");
                    int choice = -1;
                    yield return Choose(id, new DialogueView
                    {
                        Speaker = Title,
                        Line = "Choose your level.",
                        Translation = "เลือกระดับ (CEFR ใช้เป็นแนวทาง ไม่ใช่ใบรับรอง) · กด 1-9 หรือคลิก",
                        ShowTranslation = true,
                        Choices = labels.ToArray(),
                    }, c => choice = c);
                    if (!Alive(id)) yield break;
                    if (choice < 0 || choice >= levels.Length)
                    {
                        dialogue.EndConversation();
                        yield break;
                    }
                    levelCode = levels[choice].levelCode;
                }

                QuestPathLevelData selected = null;
                foreach (var level in levels) if (level != null && level.levelCode == levelCode) selected = level;
                if (selected == null)
                {
                    levelCode = null;
                    continue;
                }

                string questCode = null;
                bool backToLevels = false;
                yield return PickQuest(id, selected, code => questCode = code, () => backToLevels = true);
                if (!Alive(id)) yield break;
                if (backToLevels)
                {
                    levelCode = null;
                    continue;
                }
                if (questCode == null) continue;

                bool played = false;
                yield return Detail(id, questCode, () => played = true);
                if (played) yield break; // QuestController owns the dialogue box now
            }
        }

        private IEnumerator PickQuest(int id, QuestPathLevelData level, Action<string> picked, Action back)
        {
            var items = level.quests ?? new QuestPathItemData[0];
            int pages = QuestBoardFlow.PageCount(items);
            int page = 0;
            while (Alive(id))
            {
                var shown = QuestBoardFlow.Page(items, page);
                var labels = new List<string>();
                foreach (var item in shown) labels.Add(QuestBoardFlow.ItemChoice(item));
                int next = -1, previous = -1;
                if (page + 1 < pages)
                {
                    next = labels.Count;
                    labels.Add(QuestBoardFlow.NextPage);
                }
                if (page > 0)
                {
                    previous = labels.Count;
                    labels.Add(QuestBoardFlow.PreviousPage);
                }
                int backIndex = labels.Count;
                labels.Add(QuestBoardFlow.Back);

                int choice = -1;
                yield return Choose(id, new DialogueView
                {
                    Speaker = Title + " · " + level.levelCode + (pages > 1 ? "  (หน้า " + (page + 1) + "/" + pages + ")" : ""),
                    Line = items.Length == 0 ? "No quests at this level yet." : "Choose a quest.",
                    Translation = QuestBoardFlow.LevelChoice(level),
                    ShowTranslation = true,
                    Choices = labels.ToArray(),
                }, c => choice = c);
                if (!Alive(id)) yield break;

                if (choice >= 0 && choice < shown.Length)
                {
                    picked(shown[choice].questCode);
                    yield break;
                }
                if (choice == next) page++;
                else if (choice == previous) page--;
                else if (choice == backIndex || choice < 0)
                {
                    back();
                    yield break;
                }
            }
        }

        private IEnumerator Detail(int id, string questCode, Action played)
        {
            QuestDetailData quest = null;
            yield return Load<QuestDetailData>(id, "api/v1/quests/" + Uri.EscapeDataString(questCode), d => quest = d);
            if (!Alive(id) || quest == null) yield break;

            int choice = -1;
            yield return Choose(id, new DialogueView
            {
                Speaker = quest.title + (quest.isCheckpoint ? "  (ด่านทดสอบ)" : ""),
                Line = quest.description,
                Translation = QuestBoardFlow.DetailText(quest),
                ShowTranslation = true,
                Choices = QuestBoardFlow.DetailChoices(quest),
            }, c => choice = c);
            if (!Alive(id)) yield break;

            if (choice == 0 && QuestBoardFlow.CanPlay(quest) && quests != null && quests.PlayFromBoard(quest))
            {
                _session++; // hand over: this board flow stops, the conversation stays open
                played();
            }
        }

        private IEnumerator Choose(int id, DialogueView view, Action<int> onChoice)
        {
            bool done = false;
            Show(view, new ScreenHandlers { OnChoice = c => { onChoice(c); done = true; } });
            while (!done && Alive(id)) yield return null;
        }

        private IEnumerator Load<T>(int id, string path, Action<T> onLoaded) where T : class
        {
            while (Alive(id))
            {
                T data = null;
                long status = 0;
                string body = null;
                Show(new DialogueView { Speaker = Title, Line = "...", Translation = "กำลังโหลด", ShowTranslation = true }, null);
                yield return _client.GetJson<T>(path, r =>
                {
                    data = r.Success ? r.Data : null;
                    status = r.StatusCode;
                    body = r.RawBody;
                });
                if (!Alive(id)) yield break;
                if (data != null)
                {
                    onLoaded(data);
                    yield break;
                }

                if (status == 401) AuthSession.SignOut();
                var problem = ApiClient.ReadProblem(body);
                bool canRetry = status == 0 || status >= 500;
                int choice = -1;
                yield return Choose(id, new DialogueView
                {
                    Speaker = Title,
                    Line = "Could not load the quest board.",
                    Translation = AuthMessages.ForProblem(status, problem != null ? problem.code : null),
                    ShowTranslation = true,
                    Choices = canRetry ? new[] { "ลองอีกครั้ง", "ปิด" } : new[] { "ปิด" },
                }, c => choice = c);
                if (!Alive(id)) yield break;
                if (!canRetry || choice != 0)
                {
                    dialogue.EndConversation();
                    yield break;
                }
            }
        }

        private void Show(DialogueView view, ScreenHandlers handlers)
        {
            if (dialogue != null) dialogue.ShowScreen(view, handlers);
        }
    }
}
