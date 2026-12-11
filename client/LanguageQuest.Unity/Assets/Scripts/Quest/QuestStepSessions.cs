// Unity code (no nullable annotations). Also compiled by the .NET test projects, which enable nullable.
#nullable disable

using System.Collections.Generic;
using System.Text;

namespace LanguageQuest.Client.Quest
{
    /// <summary>
    /// MatchVocabulary in the dialogue box (MVP2 M2.1): one left item at a time, the player picks its meaning
    /// from the meanings not used yet. Builds the "leftId:rightId" answer; the server decides what is right.
    /// Engine-independent (tested under .NET).
    /// </summary>
    public sealed class MatchSession
    {
        private readonly ChoiceOptionData[] _left;
        private readonly ChoiceOptionData[] _right;
        private readonly List<ChoiceOptionData> _remaining;
        private readonly List<string> _pairs = new List<string>();
        private readonly List<string> _summary = new List<string>();

        public MatchSession(QuestStepData step)
        {
            _left = step?.matchLeft ?? new ChoiceOptionData[0];
            _right = step?.matchRight ?? new ChoiceOptionData[0];
            _remaining = new List<ChoiceOptionData>(_right);
        }

        public int Total => _left.Length;

        public int Index => _pairs.Count;

        public bool IsComplete => Total > 0 && _pairs.Count == Total;

        /// <summary>The item to match now (null when done).</summary>
        public ChoiceOptionData Current => IsComplete || Index >= _left.Length ? null : _left[Index];

        /// <summary>Meanings still free (server's shuffled order), then the undo choice if something is matched.</summary>
        public string[] ChoiceTexts()
        {
            var texts = new List<string>();
            foreach (var r in _remaining) texts.Add(r.text);
            if (CanUndo) texts.Add(ArrangeSession.UndoLabel);
            return texts.ToArray();
        }

        /// <summary>Applies a choice from <see cref="ChoiceTexts"/>.</summary>
        public bool Choose(int choice)
        {
            if (CanUndo && choice == _remaining.Count) return Undo();
            return Pick(choice);
        }

        public bool Pick(int choice)
        {
            if (Current == null || choice < 0 || choice >= _remaining.Count) return false;
            var left = Current; // read before adding: Current moves to the next item
            var right = _remaining[choice];
            _pairs.Add(left.id + ":" + right.id);
            _summary.Add(left.text + "  =  " + right.text);
            _remaining.RemoveAt(choice);
            return true;
        }

        public bool CanUndo => _pairs.Count > 0;

        /// <summary>Undo the last pick (returns its meaning to the list).</summary>
        public bool Undo()
        {
            if (_pairs.Count == 0) return false;
            string last = _pairs[_pairs.Count - 1];
            string rightId = last.Substring(last.IndexOf(':') + 1);
            foreach (var r in _right)
            {
                if (r.id == rightId)
                {
                    _remaining.Add(r);
                    break;
                }
            }
            _pairs.RemoveAt(_pairs.Count - 1);
            _summary.RemoveAt(_summary.Count - 1);
            return true;
        }

        public string[] Answer() => _pairs.ToArray();


        /// <summary>What has been matched so far, one pair per line.</summary>
        public string SummaryText() => string.Join("\n", _summary);
    }

    /// <summary>
    /// ArrangeSentence in the dialogue box: tap tiles to build the sentence; the last choice can be undone.
    /// Builds the ordered tile ids; the server checks the order. Engine-independent (tested under .NET).
    /// </summary>
    public sealed class ArrangeSession
    {
        public const string UndoLabel = "<< ลบคำล่าสุด";

        private readonly List<ChoiceOptionData> _free;
        private readonly List<ChoiceOptionData> _picked = new List<ChoiceOptionData>();

        public ArrangeSession(QuestStepData step)
        {
            _free = new List<ChoiceOptionData>(step?.tiles ?? new ChoiceOptionData[0]);
        }

        public int Total => _free.Count + _picked.Count;

        public bool IsComplete => Total > 0 && _free.Count == 0;

        public bool CanUndo => _picked.Count > 0;

        /// <summary>Free tiles, then (if anything is picked) the undo choice as the last item.</summary>
        public string[] ChoiceTexts()
        {
            var texts = new List<string>();
            foreach (var t in _free) texts.Add(t.text);
            if (CanUndo) texts.Add(UndoLabel);
            return texts.ToArray();
        }

        /// <summary>Applies a choice from <see cref="ChoiceTexts"/>.</summary>
        public bool Choose(int choice)
        {
            if (choice >= 0 && choice < _free.Count)
            {
                _picked.Add(_free[choice]);
                _free.RemoveAt(choice);
                return true;
            }

            if (CanUndo && choice == _free.Count)
            {
                var last = _picked[_picked.Count - 1];
                _picked.RemoveAt(_picked.Count - 1);
                _free.Add(last);
                return true;
            }

            return false;
        }

        public string Sentence()
        {
            var sb = new StringBuilder();
            foreach (var t in _picked)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(t.text);
            }
            return sb.ToString();
        }

        public string[] Answer()
        {
            var ids = new string[_picked.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = _picked[i].id;
            return ids;
        }
    }
}

namespace LanguageQuest.Client.Quest
{
    /// <summary>
    /// RolePlay in the dialogue box (MVP2 M2.5): texts and choices of one NPC turn. The player picks a reply or
    /// chooses "type my own"; the server scores every reply and decides when the conversation moves on.
    /// Engine-independent (tested under .NET).
    /// </summary>
    public static class RolePlayFlow
    {
        public const string TypeOwn = "✍ พิมพ์คำตอบเอง";

        /// <summary>Buttons for a turn: the server's choices (if any) plus "type my own".</summary>
        public static string[] ChoiceTexts(ConversationTurnData turn)
        {
            var list = new List<string>();
            if (turn?.choices != null)
            {
                foreach (var c in turn.choices)
                {
                    if (!string.IsNullOrEmpty(c)) list.Add(c);
                }
            }
            list.Add(TypeOwn);
            return list.ToArray();
        }

        /// <summary>True when the turn has no choices to show: the player types straight away (free mode).</summary>
        public static bool TypeOnly(ConversationTurnData turn) => turn == null || turn.choices == null || turn.choices.Length == 0;

        public static string ModeTh(string mode)
        {
            switch (mode)
            {
                case "guided": return "เลือกคำตอบหรือพิมพ์เอง";
                case "mixed": return "พิมพ์เอง (มีตัวเลือกช่วยเมื่อตอบไม่ผ่าน)";
                default: return "พิมพ์โต้ตอบอิสระตามสถานการณ์";
            }
        }

        public static string Title(string speaker, ConversationTurnData turn) =>
            speaker + "  (ประโยค " + (turn != null ? turn.turn : 0) + "/" + (turn != null ? turn.turnCount : 0) + ")";

        /// <summary>Thai line under the NPC text: translation, mode and what to do.</summary>
        public static string HelpText(ConversationTurnData turn)
        {
            if (turn == null) return "";
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(turn.npcTextTh)) sb.Append(turn.npcTextTh);
            if (sb.Length > 0) sb.Append('\n');
            sb.Append("[").Append(ModeTh(turn.mode)).Append("]");
            return sb.ToString();
        }

        /// <summary>Feedback after a reply; null when there is nothing to show (passed with no correction).</summary>
        public static string FeedbackText(ConversationTurnData turn)
        {
            if (turn == null) return null;
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(turn.correctionTh)) sb.Append(turn.correctionTh);
            if (!string.IsNullOrEmpty(turn.modelAnswer))
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("ตัวอย่างคำตอบ: ").Append(turn.modelAnswer);
            }
            if (turn.safetyFlags != null && Contains(turn.safetyFlags, "off_topic"))
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("ลองตอบให้ตรงกับสิ่งที่ NPC ถาม");
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }

        public static string FeedbackTitle(ConversationTurnData turn)
        {
            switch (turn?.outcome)
            {
                case "passed": return "ผ่าน! ไปประโยคถัดไป";
                case "retry": return "ยังไม่ผ่าน ลองอีกครั้ง";
                case "missed": return "ครบ 3 ครั้งแล้ว ดูตัวอย่างแล้วไปต่อ";
                case "flagged": return "เพื่อความปลอดภัย";
                default: return "";
            }
        }

        public static string FeedbackQuality(ConversationTurnData turn) =>
            turn?.outcome == "passed" ? "best" : turn?.outcome == "flagged" ? "ok" : "poor";

        /// <summary>Whether to stop on a feedback screen after this reply (a clean pass goes straight on).</summary>
        public static bool ShowFeedback(ConversationTurnData turn) =>
            turn != null && turn.outcome != "start" && (turn.outcome != "passed" || !string.IsNullOrEmpty(FeedbackText(turn)));

        public static string EndText(ConversationTurnData turn)
        {
            if (turn == null) return "";
            return (turn.passed ? "คุยจบแล้ว ผ่านทุกประโยค!" : "คุยจบแล้ว แต่ยังมีประโยคที่ไม่ผ่าน (ส่งผลแล้วลองคุยใหม่ได้)")
                   + (string.IsNullOrEmpty(turn.nextStepTh) ? "" : "\n" + turn.nextStepTh);
        }

        private static bool Contains(string[] items, string value)
        {
            foreach (var i in items)
            {
                if (i == value) return true;
            }
            return false;
        }
    }
}
