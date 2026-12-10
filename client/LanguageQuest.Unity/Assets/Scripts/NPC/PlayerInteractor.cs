using System;
using LanguageQuest.Client.Player;
using UnityEngine;

namespace LanguageQuest.Client.NPC
{
    /// <summary>
    /// Interaction detection: each frame picks the best NPC in front of the player (see <see cref="InteractionMath"/>)
    /// and, when the Interact input is pressed, asks the conversation starter to begin talking.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [Tooltip("Component implementing IPlayerInput (normally InputSystemPlayerInput).")]
        [SerializeField] private MonoBehaviour inputSource = null;

        [Tooltip("Component implementing IConversationStarter (normally DialogueController).")]
        [SerializeField] private MonoBehaviour conversationStarter = null;

        [Min(0.5f)] [SerializeField] private float maxDistance = 2.5f;
        [Range(10f, 180f)] [SerializeField] private float maxAngle = 70f;

        private IPlayerInput _input;
        private IConversationStarter _starter;

        /// <summary>NPC that would be talked to if Interact is pressed now (null if none).</summary>
        public NpcCharacter CurrentTarget { get; private set; }

        public event Action<NpcCharacter> TargetChanged;

        public void SetInput(IPlayerInput input) => _input = input;

        public void SetConversationStarter(IConversationStarter starter) => _starter = starter;

        private void Awake()
        {
            if (_input == null) _input = inputSource as IPlayerInput;
            if (_starter == null) _starter = conversationStarter as IConversationStarter;
        }

        private void Update()
        {
            bool busy = _starter != null && _starter.IsInConversation;
            SetTarget(busy ? null : FindBestTarget());

            if (busy || CurrentTarget == null || _input == null) return;
            if (_input.Read().InteractPressed) _starter?.StartConversation(CurrentTarget, transform);
        }

        public NpcCharacter FindBestTarget()
        {
            Vector3 position = transform.position;
            Vector3 forward = transform.forward;
            NpcCharacter best = null;
            float bestScore = float.PositiveInfinity;

            var npcs = NpcCharacter.Active;
            for (int i = 0; i < npcs.Count; i++)
            {
                var npc = npcs[i];
                if (npc == null) continue;
                Vector3 delta = npc.transform.position - position;
                if (InteractionMath.TryScore(delta.x, delta.z, forward.x, forward.z, maxDistance, maxAngle, out float score)
                    && score < bestScore)
                {
                    best = npc;
                    bestScore = score;
                }
            }
            return best;
        }

        private void SetTarget(NpcCharacter target)
        {
            if (target == CurrentTarget) return;
            CurrentTarget = target;
            TargetChanged?.Invoke(target);
        }
    }

    /// <summary>Something that can run a conversation with an NPC (the dialogue controller).</summary>
    public interface IConversationStarter
    {
        bool IsInConversation { get; }

        void StartConversation(NpcCharacter npc, Transform player);
    }
}
