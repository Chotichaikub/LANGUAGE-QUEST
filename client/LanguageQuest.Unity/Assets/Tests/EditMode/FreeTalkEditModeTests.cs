using LanguageQuest.Client.Ai;
using NUnit.Framework;
using UnityEngine;

namespace LanguageQuest.Client.Tests
{
    // JsonUtility smoke tests for Phase 7 DTOs (full contract in CI: Api.Tests FreeTalkClientContractTests).
    public class FreeTalkEditModeTests
    {
        [Test]
        public void JsonUtility_writes_the_start_request_with_empty_strings()
        {
            string json = JsonUtility.ToJson(FreeTalkFlow.StartRequest());
            Assert.AreEqual("{\"message\":\"\",\"nodeId\":\"\",\"dialogueCode\":\"\"}", json);
        }

        [Test]
        public void JsonUtility_reads_a_chat_reply_and_builds_the_hint()
        {
            const string json = "{\"npcCode\":\"BARISTA\",\"npcName\":\"Mia\",\"dialogueCode\":\"DLG-CITY-001-ORDER\"," +
                                "\"reply\":\"Sure! What size would you like? Small or large?\",\"replyTh\":null,\"nodeId\":\"size\"," +
                                "\"ended\":false,\"understood\":true,\"quality\":\"best\",\"feedbackTh\":\"สุภาพมาก\",\"hintTh\":\"เลือกขนาด\"," +
                                "\"suggestions\":[\"Small, please.\"],\"source\":\"offline\",\"fallback\":false,\"remainingToday\":199}";

            var reply = JsonUtility.FromJson<NpcChatResponseData>(json);

            Assert.AreEqual("size", reply.nodeId);
            Assert.AreEqual("best", FreeTalkFlow.Quality(reply));
            StringAssert.Contains("\"Small, please.\"", FreeTalkFlow.HintText(reply));
            StringAssert.Contains("เหลือ 199", FreeTalkFlow.Prompt(reply, null));
            Assert.AreEqual("size", FreeTalkFlow.AnswerRequest(reply, " small please ").nodeId);
        }

        [Test]
        public void Voice_buttons_are_hidden_until_the_server_offers_speech()
        {
            var offline = JsonUtility.FromJson<AiStatusData>("{\"chatProvider\":\"offline\",\"chatMode\":\"scripted\",\"speechToTextAvailable\":false,\"textToSpeechAvailable\":false,\"dailyChatLimit\":200,\"maxMessageLength\":200}");
            Assert.IsFalse(FreeTalkFlow.ShowMicButton(offline));
            Assert.IsFalse(FreeTalkFlow.ShowListenButton(offline));
            Assert.IsFalse(FreeTalkFlow.ShowMicButton(null));
        }
    }
}
