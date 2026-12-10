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
            const string json = "{\"questId\":5,\"questCode\":\"CITY-001\",\"title\":\"Order Coffee\",\"status\":\"Available\"," +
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
