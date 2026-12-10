using System.Collections;
using System.Collections.Generic;
using LanguageQuest.Client.NPC;
using LanguageQuest.Client.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LanguageQuest.Client.Tests
{
    /// <summary>Interaction detection in Play Mode with a scripted input and a fake conversation starter.</summary>
    public class InteractionPlayModeTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        private sealed class FakeStarter : IConversationStarter
        {
            public NpcCharacter Started;
            public bool IsInConversation { get; set; }

            public void StartConversation(NpcCharacter npc, Transform player)
            {
                Started = npc;
                IsInConversation = true;
            }
        }

        // NPCs register in a static list; wait a frame so destroyed ones are gone before the next test.
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in _created)
            {
                if (go != null) Object.Destroy(go);
            }
            _created.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Npc_in_front_becomes_the_target_and_interact_starts_the_conversation()
        {
            var (interactor, input, starter) = CreatePlayer();
            var npc = CreateNpc("BARISTA", new Vector3(0f, 0f, 1.5f));
            yield return null;

            Assert.AreSame(npc, interactor.CurrentTarget);
            Assert.IsNull(starter.Started);

            input.State = new PlayerInputState(Vector2.zero, Vector2.zero, false, true);
            yield return null;

            Assert.AreSame(npc, starter.Started);
        }

        [UnityTest]
        public IEnumerator Npc_behind_or_far_away_is_not_a_target()
        {
            var (interactor, _, _) = CreatePlayer();
            CreateNpc("BEHIND", new Vector3(0f, 0f, -1.5f));
            CreateNpc("FAR", new Vector3(0f, 0f, 6f));
            yield return null;

            Assert.IsNull(interactor.CurrentTarget);
        }

        [UnityTest]
        public IEnumerator Closest_npc_in_front_wins_and_no_target_while_talking()
        {
            var (interactor, _, starter) = CreatePlayer();
            CreateNpc("FAR_FRONT", new Vector3(0f, 0f, 2.3f));
            var near = CreateNpc("NEAR_FRONT", new Vector3(0.3f, 0f, 1.2f));
            yield return null;

            Assert.AreSame(near, interactor.CurrentTarget);

            starter.IsInConversation = true;
            yield return null;
            Assert.IsNull(interactor.CurrentTarget);
        }

        private (PlayerInteractor, ScriptedPlayerInput, FakeStarter) CreatePlayer()
        {
            var go = Track(new GameObject("TestPlayer"));
            var interactor = go.AddComponent<PlayerInteractor>();
            var input = new ScriptedPlayerInput();
            var starter = new FakeStarter();
            interactor.SetInput(input);
            interactor.SetConversationStarter(starter);
            return (interactor, input, starter);
        }

        private NpcCharacter CreateNpc(string code, Vector3 position)
        {
            var go = Track(new GameObject("TestNpc_" + code));
            go.transform.position = position;
            var npc = go.AddComponent<NpcCharacter>();
            npc.Configure(code, code);
            return npc;
        }

        private GameObject Track(GameObject go)
        {
            _created.Add(go);
            return go;
        }
    }
}
