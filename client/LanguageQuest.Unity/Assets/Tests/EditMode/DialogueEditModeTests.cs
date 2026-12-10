using LanguageQuest.Client.Api;
using LanguageQuest.Client.Dialogue;
using LanguageQuest.Client.NPC;
using NUnit.Framework;
using UnityEngine;

namespace LanguageQuest.Client.Tests
{
    // Smoke tests inside Unity: JsonUtility must read the API's JSON into the client DTOs.
    // The full matrix runs under .NET in CI (Client.Tests and the Api.Tests contract test).
    public class DialogueEditModeTests
    {
        private const string DialogueJson =
            "{\"dialogueCode\":\"DLG-T\",\"npcName\":\"Mia\",\"startNodeId\":\"q\",\"nodes\":[" +
            "{\"id\":\"q\",\"text\":\"Hi!\",\"translationTh\":\"สวัสดี\",\"hintTh\":null,\"next\":null,\"end\":false,\"choices\":[" +
            "{\"id\":\"a\",\"text\":\"Hello!\",\"translationTh\":\"สวัสดี\",\"quality\":\"best\",\"feedbackTh\":\"ดีมาก\",\"next\":\"bye\"}]}," +
            "{\"id\":\"bye\",\"text\":\"Bye!\",\"translationTh\":null,\"hintTh\":null,\"next\":null,\"end\":true,\"choices\":[]}]}";

        [Test]
        public void JsonUtility_reads_dialogue_json_and_the_runner_plays_it()
        {
            var data = JsonUtility.FromJson<DialogueData>(DialogueJson);
            Assert.AreEqual("Mia", data.npcName);
            Assert.AreEqual("สวัสดี", data.nodes[0].translationTh);

            var runner = new DialogueRunner(data);
            runner.Start();
            runner.ChooseIndex(0);
            runner.Continue();
            Assert.AreEqual(DialogueRunner.Phase.AtEnd, runner.State);
            runner.Continue();
            Assert.AreEqual(DialogueRunner.Phase.Finished, runner.State);
        }

        [Test]
        public void JsonUtility_reads_the_npc_array_through_the_wrapper()
        {
            var body = "[{\"npcCode\":\"BARISTA\",\"displayName\":\"Mia\",\"role\":\"Shopkeeper\",\"locationCode\":\"CITY_COFFEE_SHOP\",\"defaultDialogueCode\":\"DLG-CITY-001-ORDER\"}]";
            var list = JsonUtility.FromJson<NpcListData>(ApiJson.WrapArray(body));
            Assert.AreEqual(1, list.items.Length);
            Assert.AreEqual("DLG-CITY-001-ORDER", list.items[0].defaultDialogueCode);
        }

        [Test]
        public void Npc_in_front_and_close_can_be_talked_to()
        {
            Assert.IsTrue(InteractionMath.TryScore(0f, 2f, 0f, 1f, 2.5f, 70f, out _));
            Assert.IsFalse(InteractionMath.TryScore(0f, -2f, 0f, 1f, 2.5f, 70f, out _));
        }
    }
}
