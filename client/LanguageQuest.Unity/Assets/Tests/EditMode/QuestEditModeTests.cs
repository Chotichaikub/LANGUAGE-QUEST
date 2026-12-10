using LanguageQuest.Client.Api;
using LanguageQuest.Client.Quest;
using NUnit.Framework;
using UnityEngine;

namespace LanguageQuest.Client.Tests
{
    // JsonUtility round trips for the Phase 5 DTOs (the full contract runs in CI: Api.Tests QuestClientContractTests).
    public class QuestEditModeTests
    {
        [Test]
        public void JsonUtility_reads_a_quest_detail()
        {
            const string json = "{\"questId\":5,\"questCode\":\"A1-CITY-001\",\"title\":\"Order Coffee\",\"status\":\"Available\"," +
                                "\"rewardExp\":50,\"rewardCoins\":10,\"currentStepOrder\":0,\"steps\":[" +
                                "{\"stepOrder\":1,\"stepType\":\"Dialogue\",\"dialogueCode\":\"DLG-CITY-001-ORDER\",\"words\":[],\"options\":[],\"allowTextFallback\":false}," +
                                "{\"stepOrder\":3,\"stepType\":\"MultipleChoice\",\"question\":\"Q?\",\"options\":[{\"id\":\"a\",\"text\":\"A\"},{\"id\":\"b\",\"text\":\"B\"}],\"hintTh\":null,\"words\":[]}]}";

            var quest = JsonUtility.FromJson<QuestDetailData>(json);

            Assert.AreEqual(QuestEntry.Offer, QuestFlow.Entry(quest));
            Assert.AreEqual("b", QuestFlow.Step(quest, 3).options[1].id);
            Assert.IsTrue(string.IsNullOrEmpty(QuestFlow.Step(quest, 3).hintTh));
        }

        [Test]
        public void JsonUtility_writes_every_submit_field()
        {
            var json = JsonUtility.ToJson(new SubmitStepData { optionId = "b" });

            StringAssert.Contains("\"completed\":false", json);
            StringAssert.Contains("\"optionId\":\"b\"", json);
            StringAssert.Contains("\"text\":", json);
        }

        [Test]
        public void JsonUtility_reads_mvp2_step_fields_and_the_path()
        {
            const string step = "{\"stepOrder\":3,\"stepType\":\"MatchVocabulary\",\"stepKey\":\"match-greetings\",\"transcript\":null," +
                                "\"matchLeft\":[{\"id\":\"p1\",\"text\":\"Hi\"},{\"id\":\"p2\",\"text\":\"Bye\"}]," +
                                "\"matchRight\":[{\"id\":\"r1\",\"text\":\"ลาก่อน\"},{\"id\":\"r2\",\"text\":\"สวัสดี\"}],\"tiles\":[]}";
            var data = JsonUtility.FromJson<QuestStepData>(step);
            Assert.AreEqual("match-greetings", data.stepKey);
            Assert.IsTrue(QuestFlow.IsSupported(data));
            Assert.AreEqual("ลาก่อน", new MatchSession(data).ChoiceTexts()[0]);

            const string path = "{\"levels\":[{\"levelCode\":\"A1\",\"completed\":0,\"total\":1,\"quests\":[" +
                                "{\"questCode\":\"A1-HOME-001\",\"title\":\"Hello\",\"status\":\"Available\",\"playable\":true,\"score\":null," +
                                "\"estimatedMinutes\":5,\"skills\":[\"Speaking\"],\"missingPrerequisites\":[]}]}]}";
            var board = JsonUtility.FromJson<QuestPathData>(path);
            Assert.AreEqual("[พร้อม] Hello  · 5 นาที", QuestBoardFlow.ItemChoice(board.levels[0].quests[0]));

            var result = JsonUtility.FromJson<StepResultData>("{\"passed\":true,\"score\":100,\"dimensions\":[{\"name\":\"meaning\",\"score\":100}]}");
            Assert.AreEqual("คะแนน 100 · ความหมาย 100", QuestFlow.ScoreText(result));

            var body = JsonUtility.ToJson(new SubmitStepData { matches = new[] { "p1:r2" } });
            StringAssert.Contains("\"matches\":[\"p1:r2\"]", body);
        }

        [Test]
        public void JsonUtility_reads_a_failed_result_with_its_assessment()
        {
            const string json = "{\"questCode\":\"A1-CITY-001\",\"status\":\"Failed\",\"score\":60,\"passed\":false,\"passScore\":70," +
                                "\"attemptNumber\":1,\"dimensions\":[{\"name\":\"reading\",\"score\":0}],\"strengthsTh\":[],\"tipsTh\":[\"x\"]," +
                                "\"review\":[{\"stepOrder\":3,\"instruction\":\"Order\",\"modelAnswer\":\"Can I have a latte, please?\"}]}";

            var result = JsonUtility.FromJson<QuestCompletionData>(json);

            Assert.IsTrue(QuestFlow.IsFailed(result));
            Assert.AreEqual(70, result.passScore);
            StringAssert.Contains("Can I have a latte, please?", QuestFlow.ReviewText(result));
        }

        [Test]
        public void Login_response_signs_in_and_out()
        {
            try
            {
                Assert.IsTrue(AuthSession.SignIn(new AuthResponseData { accessToken = "t", expiresAtUtc = System.DateTime.UtcNow.AddHours(1).ToString("o"), displayName = "Oum" }));
                Assert.IsTrue(AuthSession.IsLoggedIn);
            }
            finally
            {
                AuthSession.SignOut();
            }
            Assert.IsFalse(AuthSession.IsLoggedIn);
        }
    }
}
