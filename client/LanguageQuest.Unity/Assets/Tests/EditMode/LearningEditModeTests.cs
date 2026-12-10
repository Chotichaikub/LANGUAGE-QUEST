using LanguageQuest.Client.Learning;
using NUnit.Framework;
using UnityEngine;

namespace LanguageQuest.Client.Tests
{
    // JsonUtility smoke tests for Phase 6 DTOs (full contract in CI: Api.Tests LearningClientContractTests).
    public class LearningEditModeTests
    {
        [Test]
        public void JsonUtility_reads_progress_and_builds_the_screen_text()
        {
            const string json = "{\"skills\":[{\"skill\":\"Listening\",\"score\":100,\"attempts\":1},{\"skill\":\"Writing\",\"score\":0,\"attempts\":0}]," +
                                "\"vocabulary\":{\"learned\":5,\"mastered\":0,\"due\":5},\"recentMistakes\":[{\"mistakeType\":\"Politeness\",\"count\":1}]}";

            var progress = JsonUtility.FromJson<LearningProgressData>(json);

            StringAssert.Contains("การฟัง", LearningFlow.SkillsText(progress));
            StringAssert.Contains("ถึงเวลาทบทวน 5", LearningFlow.SummaryText(progress, null));
        }

        [Test]
        public void JsonUtility_reads_a_review_queue()
        {
            const string json = "{\"dueCount\":1,\"nextDueAt\":\"2026-12-10T10:00:00Z\",\"items\":[{\"vocabularyId\":4,\"word\":\"to go\"," +
                                "\"pronunciation\":\"/tə ɡoʊ/\",\"exampleSentence\":null,\"box\":1,\"nextReviewAt\":\"2026-12-10T10:00:00Z\"," +
                                "\"options\":[{\"vocabularyId\":4,\"meaningTh\":\"ใส่แก้วกลับบ้าน\"},{\"vocabularyId\":2,\"meaningTh\":\"เล็ก\"}]}]}";

            var queue = JsonUtility.FromJson<ReviewQueueData>(json);

            Assert.AreEqual("to go", queue.items[0].word);
            Assert.AreEqual(2, queue.items[0].options.Length);
            Assert.IsTrue(string.IsNullOrEmpty(queue.items[0].exampleSentence));
        }
    }
}
