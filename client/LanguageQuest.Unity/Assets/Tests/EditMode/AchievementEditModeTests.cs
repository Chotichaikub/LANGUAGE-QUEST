using LanguageQuest.Client.Achievements;
using LanguageQuest.Client.Quest;
using LanguageQuest.Client.Settings;
using NUnit.Framework;
using UnityEngine;

namespace LanguageQuest.Client.Tests
{
    // JsonUtility smoke tests for Phase 8 DTOs (full contract in CI: Api.Tests AchievementClientContractTests).
    public class AchievementEditModeTests
    {
        [Test]
        public void JsonUtility_reads_new_achievements_in_a_quest_result()
        {
            const string json = "{\"questCode\":\"A1-CITY-001\",\"status\":\"Completed\",\"score\":100,\"rewardExp\":50,\"rewardCoins\":10," +
                                "\"alreadyCompleted\":false,\"leveledUp\":false,\"player\":{\"playerLevel\":1,\"totalExp\":80,\"coins\":10,\"expForNextLevel\":100}," +
                                "\"newAchievements\":[{\"code\":\"FIRST_QUEST\",\"name\":\"First Quest\",\"nameTh\":\"เควสต์แรก\",\"descriptionTh\":\"x\",\"rewardExp\":20}]}";

            var result = JsonUtility.FromJson<QuestCompletionData>(json);

            StringAssert.Contains("ปลดล็อกความสำเร็จ: เควสต์แรก (+20 EXP)", QuestFlow.ResultText(result));
        }

        [Test]
        public void JsonUtility_reads_the_dashboard()
        {
            const string json = "{\"characterName\":\"Oum\",\"player\":{\"playerLevel\":2,\"totalExp\":130,\"coins\":10,\"expForNextLevel\":250}," +
                                "\"questsCompleted\":1,\"questsAvailable\":2,\"wordsLearned\":5,\"wordsMastered\":0,\"reviewsAnswered\":10," +
                                "\"freeTalksCompleted\":1,\"achievementsEarned\":5,\"achievementsTotal\":6}";

            var text = AchievementFlow.DashboardText(JsonUtility.FromJson<DashboardData>(json));

            StringAssert.Contains("Lv 2", text);
            StringAssert.Contains("ความสำเร็จ 5/6", text);
        }

        [Test]
        public void Text_size_cycles_and_scales()
        {
            Assert.AreEqual(TextSize.Large, GameSettings.Next(TextSize.Medium));
            Assert.AreEqual(TextSize.Small, GameSettings.Next(TextSize.ExtraLarge));
            Assert.AreEqual(1.2f, GameSettings.Scale(TextSize.Large), 0.001f);
        }
    }
}
