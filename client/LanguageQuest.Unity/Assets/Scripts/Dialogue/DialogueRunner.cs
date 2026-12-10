// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System;
using System.Collections.Generic;

namespace LanguageQuest.Client.Dialogue
{
    /// <summary>
    /// Plays a guided conversation (node graph from the API) one step at a time. No UI and no UnityEngine:
    /// the dialogue UI only renders <see cref="Current"/> / <see cref="LastChoice"/> and calls
    /// <see cref="Choose"/> and <see cref="Continue"/>. Tested under .NET in CI.
    /// </summary>
    public sealed class DialogueRunner
    {
        public enum Phase
        {
            NotStarted,

            /// <summary>Current node has choices; waiting for the player to pick one.</summary>
            AwaitingChoice,

            /// <summary>A choice was made; its feedback is shown until Continue.</summary>
            ShowingFeedback,

            /// <summary>Current node is a plain line with a next node; Continue advances.</summary>
            AwaitingContinue,

            /// <summary>Current node is the closing line; Continue finishes.</summary>
            AtEnd,

            Finished,
        }

        public const string Best = "best";
        public const string Ok = "ok";
        public const string Poor = "poor";

        private readonly Dictionary<string, DialogueNodeData> _nodes = new Dictionary<string, DialogueNodeData>(StringComparer.Ordinal);

        /// <summary>
        /// JsonUtility turns JSON null strings into "" — so "no next node" may arrive as null or empty.
        /// </summary>
        private static bool HasValue(string value) => !string.IsNullOrEmpty(value);

        public DialogueRunner(DialogueData data)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            if (data.nodes == null || data.nodes.Length == 0) throw new ArgumentException("Dialogue has no nodes.", nameof(data));

            foreach (var node in data.nodes)
            {
                if (node == null || string.IsNullOrEmpty(node.id) || _nodes.ContainsKey(node.id))
                    throw new ArgumentException("Dialogue has a missing or duplicate node id.", nameof(data));
                _nodes.Add(node.id, node);
            }

            if (string.IsNullOrEmpty(data.startNodeId) || !_nodes.ContainsKey(data.startNodeId))
                throw new ArgumentException("startNodeId does not match a node.", nameof(data));

            foreach (var node in data.nodes)
            {
                if (HasValue(node.next) && !_nodes.ContainsKey(node.next))
                    throw new ArgumentException("Node '" + node.id + "' points to unknown node '" + node.next + "'.", nameof(data));
                if (!node.HasChoices) continue;
                foreach (var choice in node.choices)
                {
                    if (choice == null || !HasValue(choice.next) || !_nodes.ContainsKey(choice.next))
                        throw new ArgumentException("A choice of node '" + node.id + "' points to an unknown node.", nameof(data));
                }
            }
        }

        public DialogueData Data { get; }

        public Phase State { get; private set; } = Phase.NotStarted;

        public DialogueNodeData Current { get; private set; }

        /// <summary>The choice whose feedback is being shown (null otherwise).</summary>
        public DialogueChoiceData LastChoice { get; private set; }

        /// <summary>True while showing feedback for a choice that loops back to the same question.</summary>
        public bool LastChoiceIsRetry => State == Phase.ShowingFeedback && LastChoice != null && Current != null && LastChoice.next == Current.id;

        public int BestCount { get; private set; }
        public int OkCount { get; private set; }
        public int PoorCount { get; private set; }

        public void Start()
        {
            if (State != Phase.NotStarted) throw new InvalidOperationException("Dialogue already started.");
            GoTo(Data.startNodeId);
        }

        /// <summary>Picks a choice of the current node by its index (0-based). Returns the choice.</summary>
        public DialogueChoiceData ChooseIndex(int index)
        {
            if (State != Phase.AwaitingChoice) throw new InvalidOperationException("Not waiting for a choice (state " + State + ").");
            if (index < 0 || index >= Current.choices.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return Choose(Current.choices[index].id);
        }

        /// <summary>Picks a choice of the current node by id. Returns the choice.</summary>
        public DialogueChoiceData Choose(string choiceId)
        {
            if (State != Phase.AwaitingChoice) throw new InvalidOperationException("Not waiting for a choice (state " + State + ").");

            DialogueChoiceData chosen = null;
            foreach (var choice in Current.choices)
            {
                if (choice.id == choiceId)
                {
                    chosen = choice;
                    break;
                }
            }
            if (chosen == null) throw new ArgumentException("Unknown choice '" + choiceId + "'.", nameof(choiceId));

            if (chosen.quality == Best) BestCount++;
            else if (chosen.quality == Ok) OkCount++;
            else PoorCount++;

            LastChoice = chosen;
            State = Phase.ShowingFeedback;
            return chosen;
        }

        /// <summary>Advances after feedback, after a plain line, or finishes after the closing line.</summary>
        public void Continue()
        {
            switch (State)
            {
                case Phase.ShowingFeedback:
                    string next = LastChoice.next;
                    LastChoice = null;
                    GoTo(next);
                    break;
                case Phase.AwaitingContinue:
                    GoTo(Current.next);
                    break;
                case Phase.AtEnd:
                    State = Phase.Finished;
                    break;
                default:
                    throw new InvalidOperationException("Nothing to continue (state " + State + ").");
            }
        }

        /// <summary>Ends the conversation early (player closed it).</summary>
        public void Cancel() => State = Phase.Finished;

        private void GoTo(string nodeId)
        {
            Current = _nodes[nodeId];
            if (Current.HasChoices) State = Phase.AwaitingChoice;
            else if (Current.end) State = Phase.AtEnd;
            else if (HasValue(Current.next)) State = Phase.AwaitingContinue;
            else State = Phase.AtEnd; // malformed leaf: treat as the end rather than getting stuck
        }
    }
}
