// KeywordText.cs — the words the screens use for the keywords of a card (CardKeyword.cs):
// the keyword names in front of a card's effect text ("Famous, Killed: ..."), the tags on a
// board cell of a unit that may not use its skill, and the section of the
// rules dialog. The names and the sentences themselves come from KeywordDefinition, so a
// keyword that is reworded there is reworded everywhere. A card does not explain its
// keywords: what each of them means is in the rules dialog (and the manual), not on the card.
using System.Collections.Generic;
using System.Text;
using UTCG.Core;

namespace UTCG.Presentation
{
    public static class KeywordText
    {
        /// <summary>The tag on a board cell of a unit that may not use its skill (Silence).</summary>
        public const string SilencedTag = "ใบ้";
        /// <summary>The tag on a board cell of a unit that may neither move nor use its skill (Stun: Root and Silence).</summary>
        public const string StunnedTag = "มึน";

        /// <summary>The title over a trap that is put down, after the name of the side: "บอทวางกับดัก".</summary>
        public const string TrapSetTitle = "วางกับดัก";
        /// <summary>The title over a trap that is turned face up and takes effect, after the name of the side.</summary>
        public const string TrapSprungTitle = "เปิดกับดัก";
        /// <summary>What stands for the name of a trap that lies face down.</summary>
        public const string HiddenTrapName = "กับดัก";
        /// <summary>Said when the choice of a target is cut down to the units with Famous. One line of the hint box.</summary>
        public const string FamousOnlyHint = GameEngine.FamousTargetReason;

        /// <summary>The hint while the box of a Choose one is on show. One line of the hint box.</summary>
        public const string ChooseOneHint = "เลือกเอฟเฟกต์ของ Show off ในกล่อง";
        /// <summary>Before what was picked for a Choose one, in the hint of the card on show: "เลือก ATK +2".</summary>
        public const string ChosenPrefix = "เลือก ";
        /// <summary>The hint while the box of an Action with a Choose one is open (To the Toriel's home).</summary>
        public const string PlayChoiceHint = "เลือกเอฟเฟกต์ของการ์ดในกล่อง";
        /// <summary>The line under the title of that box.</summary>
        public const string PlayChoiceBody = "เลือก 1 อย่าง";
        /// <summary>The hint while an Action that puts a unit on the board is selected and its cell is to be picked: "เลือกช่องสีเขียวในฝั่งของคุณเพื่อวาง Dummy".</summary>
        public static string TokenCellHint(CardDefinition card) => "เลือกช่องสีเขียวในฝั่งของคุณเพื่อวาง " + (card.effectCard != null ? card.effectCard.cardName : card.cardName);

        /// <summary>The title of the box of a Choose one: "Show off: Moldessa".</summary>
        public static string ChooseOneTitle(CardDefinition card) => "Show off: " + card.cardName;
        /// <summary>The line under it: what is asked, and where the unit lands.</summary>
        public static string ChooseOneBody(string cell) => "เลือก 1 อย่าง · อัญเชิญลงช่อง " + cell;

        /// <summary>
        /// The line of a unit's card preview about its ATK: "ATK 2 → 0" when it is not what the card
        /// says, "โจมตีไม่ได้ตอนนี้" when its card does not let it attack; null when there is nothing to say.
        /// </summary>
        /// <param name="printed">the ATK of its card</param>
        /// <param name="atk">the ATK it attacks with right now</param>
        public static string AtkLine(int printed, int atk, bool cannotAttack)
        {
            string changed = atk != printed ? "ATK " + printed + " → " + atk : null;
            if (!cannotAttack) return changed;
            return changed == null ? CannotAttackNow : changed + " · " + CannotAttackNow;
        }
        public const string CannotAttackNow = "โจมตีไม่ได้ตอนนี้";

        /// <summary>Between two keyword names on a card: "Famous, Killed".</summary>
        public const string NameSeparator = ", ";

        /// <summary>
        /// The order keywords are named in on a card: first what the unit is (Famous, Swift, ...),
        /// last what sets its effect off (Show off, Killed), so that the effect text follows the
        /// keyword it belongs to: "Famous, Killed: ...".
        /// </summary>
        public static readonly CardKeyword[] NameOrder =
        {
            CardKeyword.Famous, CardKeyword.Fear, CardKeyword.Root, CardKeyword.Silence, CardKeyword.Stun, CardKeyword.Swift,
            CardKeyword.Fast, CardKeyword.Trap, CardKeyword.ShowOff, CardKeyword.Killed,
        };

        /// <summary>
        /// The effect text of a card with its keywords, as it stands on the card face; the keyword
        /// names (and the colon after them) in the emphasis colour. "" for a card with neither.
        ///   keywords only                      "Famous"
        ///   the text is headed by a keyword    "Famous, Killed: นำการ์ดใบนี้กลับเข้าเด็ค"   (Effect: "Killed: นำ...")
        ///   the text has another heading       "Show off, Choose one: ATK +2 หรือ HP +2"     (Effect: "Choose one: ATK +2 ...")
        ///   the text has no heading            "Swift" and the text on the line under it
        /// A later line of the text headed by a keyword of the card keeps that keyword for itself.
        /// </summary>
        /// <param name="keywords">the keywords shown: those of the card, or those the unit was summoned with</param>
        /// <param name="effect">the Effect text of the card</param>
        /// <summary>
        /// The number a card text shows where it has CardDatabase.HealCountMark ("{heal}": Paw sweep):
        /// the times HP has been given back in the game on screen (GameState.HealCount). The Game
        /// scene sets it every time it draws; 0 outside a game (the deck builder).
        /// </summary>
        public static int ShownHealCount;

        /// <summary>The Effect text of a card with the numbers of the game on screen put in (ShownHealCount).</summary>
        public static string Live(string effect)
        {
            return string.IsNullOrEmpty(effect) ? effect : effect.Replace(CardDatabase.HealCountMark, ShownHealCount.ToString());
        }

        public static string CardText(CardKeyword keywords, string effect)
        {
            effect = Live(effect);
            var names = new List<string>();
            foreach (var keyword in NameOrder)
                if ((keywords & keyword) != 0) names.Add(KeywordDefinition.Get(keyword).Name);
            if (string.IsNullOrEmpty(effect)) return names.Count == 0 ? "" : Emphasis(Join(names));
            if (names.Count == 0) return effect;

            string[] lines = effect.Split('\n');
            // a keyword that heads a line of the text is named there, not in front
            var heads = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                foreach (var name in names)
                    if (lines[i].StartsWith(name + ":", System.StringComparison.OrdinalIgnoreCase)) heads[i] = name;
            foreach (var head in heads) if (head != null) names.Remove(head);

            var sb = new StringBuilder();
            string first = heads[0] ?? HeadingOf(lines[0]);
            if (first != null)
            {
                names.Add(first);
                string rest = After(lines[0], first);   // a heading with nothing after it is a name like the others
                sb.Append(Emphasis(Join(names) + (rest.Length > 0 ? ":" : ""))).Append(rest);
            }
            else
            {
                if (names.Count > 0) sb.Append(Emphasis(Join(names))).Append('\n');
                sb.Append(lines[0]);
            }
            for (int i = 1; i < lines.Length; i++)
            {
                sb.Append('\n');
                if (heads[i] == null) { sb.Append(lines[i]); continue; }
                string rest = After(lines[i], heads[i]);
                sb.Append(Emphasis(NoBreak(heads[i]) + (rest.Length > 0 ? ":" : ""))).Append(rest);
            }
            return sb.ToString();
        }

        private static string Emphasis(string text) => UiTheme.Tag(UiTheme.Emphasis) + text + "</color>";

        // a name of two words ("Show off") is never broken over two lines
        private static string NoBreak(string name) => name.IndexOf(' ') < 0 ? name : "<nobr>" + name + "</nobr>";

        private static string Join(List<string> names)
        {
            var sb = new StringBuilder();
            foreach (var name in names)
            {
                if (sb.Length > 0) sb.Append(NameSeparator);
                sb.Append(NoBreak(name));
            }
            return sb.ToString();
        }

        // what follows "Heading:" in a line, with one space in front; "" when nothing follows
        private static string After(string line, string heading)
        {
            string rest = line.Substring(heading.Length + 1).Trim();
            return rest.Length == 0 ? "" : " " + rest;
        }

        // "Choose one" for "Choose one: ATK +2 ...": a heading of Latin words in front of a colon; null without one
        private static string HeadingOf(string line)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0 || colon > 24) return null;
            for (int i = 0; i < colon; i++)
            {
                char c = line[i];
                bool letter = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
                if (!letter && !(c == ' ' && i > 0)) return null;
            }
            return line.Substring(0, colon).TrimEnd();
        }

        /// <summary>
        /// The text of a trap of the other side that is put down: what is known about a card that
        /// lies face down. What it waits for is not said: that is on the card.
        /// </summary>
        public static string HiddenTrapText(string opponentOfOwner)
        {
            return "การ์ดใบนี้คว่ำอยู่ จะเปิดและแสดงผล ในเทิร์นของ" + opponentOfOwner + " เมื่อถึงเงื่อนไขของมัน";
        }

        /// <summary>When a trap of this card takes effect, said to the player who put it down: "จะแสดงผลเมื่อบอทอัญเชิญ". One line of the hint box.</summary>
        public static string TrapWaits(CardDefinition card, string opponentOfOwner)
        {
            return "จะแสดงผลเมื่อ" + KeywordDefinition.TrapWhen(card.trapCondition, opponentOfOwner);
        }

        /// <summary>The same for a trap that lies face down: only whose turn it waits for.</summary>
        public static string HiddenTrapWaits(string opponentOfOwner)
        {
            return "จะแสดงผลในเทิร์นของ" + opponentOfOwner;
        }

        /// <summary>The section of the rules dialog about keywords: every keyword in the words of its definition, then how the game applies them.</summary>
        public static string Rules()
        {
            var sb = new StringBuilder();
            sb.Append("<b>Keyword ของการ์ด</b>\n");
            foreach (var d in KeywordDefinition.All)
                sb.Append("• <b>" + d.Name + "</b>: " + d.Text + (d.OnActions ? " (เฉพาะการ์ด Action)" : "") + "\n");
            sb.Append("• Show off ที่ต้องมีเป้าหมาย: เลือกช่องที่จะอัญเชิญลงก่อน แล้วเลือกเป้าหมาย (กรอบสีเหลือง)\n");
            sb.Append("• Killed และ Trap ไม่มีใครเลือกเป้า: เป้าหมายกำหนดไว้ที่การ์ดแต่ละใบ (สุ่ม, ตัวที่ทำให้เกิด, Soul ของศัตรู, Soul ของตัวเอง หรือทุกตัว)\n");
            sb.Append("• Famous และ Fear มีผลกับทุกอย่างที่ผู้เล่นเลือกเป้าเอง: การ์ดเอฟเฟกต์ (Action, ไอเทม, <nobr>Show off</nobr>) และสกิล Soul สีม่วง (ห้ามยูนิตเคลื่อนที่) · ไม่มีผลกับการโจมตี การยิงของ Soul สีเหลือง และเป้าที่ไม่มีใครเลือก\n");
            sb.Append("• Root, Silence, Stun เป็นได้ทั้ง keyword ติดตัวการ์ด และสถานะชั่วคราวจากการ์ดเอฟเฟกต์ (หมดเมื่อจบเทิร์นถัดไป) · ป้ายบนยูนิต: " +
                SoulText.RootedTag + " = Root · " + SilencedTag + " = Silence · " + StunnedTag + " = Stun\n");
            sb.Append("• Silence: Soul ใช้สกิลไม่ได้ · มอนสเตอร์ที่ติด Silence ถูกปิดเอฟเฟกต์ข้อความทั้งหมด (keyword, ATK ตามเงื่อนไข, ข้อห้ามโจมตี, Killed) · สิ่งที่ <nobr>Show off</nobr> ให้ไปแล้วยังอยู่\n");
            sb.Append("• Swift: ในเทิร์นที่ลงสนาม ทำได้ 1 อย่างเหมือนยูนิตอื่น คือโจมตีหรือเคลื่อนที่\n");
            sb.Append("• Choose one: <nobr>Show off</nobr> ที่ให้เลือก 1 อย่าง · เลือกช่องที่จะอัญเชิญลงก่อน แล้วเลือกในกล่องที่ขึ้นมา (ยกเลิกได้)\n");
            sb.Append("• Killed หลายตัวในครั้งเดียว: แสดงผลทีละตัว หลังสิ่งที่ทำให้ตายจบลง · ยูนิตของผู้เล่นเจ้าของเทิร์นก่อน · ตัวที่ติด Silence ตอนตาย ไม่แสดงผล\n");
            sb.Append("• \"มอนสเตอร์ตัวอื่นบนสนามเรา\" = มอนสเตอร์ฝ่ายเดียวกันบนกระดาน (รวม Boss) ไม่นับตัวเอง ไม่นับ Soul\n");
            sb.Append("• Trap: วางแบบคว่ำ (จ่าย D ตอนวาง) แล้วรอในเทิร์นของอีกฝ่าย จนถึงเงื่อนไขของการ์ดใบนั้น จึงเปิดและแสดงผล จากนั้นลง Actived zone · เงื่อนไข: " + TrapConditionList() + "\n");
            sb.Append("• Trap ที่รอการโจมตี แสดงผลก่อนดาเมจของการโจมตี: ถ้าผู้โจมตีหรือเป้าของมันไม่อยู่แล้ว การโจมตีนั้นไม่เกิดขึ้น\n");
            sb.Append("• เหตุการณ์ครั้งเดียว เปิด Trap ได้ใบเดียว: ใบที่วางก่อนทำงานก่อน ใบอื่นที่รออยู่ยังคว่ำต่อ · วางชื่อซ้ำกันได้ ไม่จำกัดจำนวน · อีกฝ่ายเห็นแค่จำนวนที่กอง TRAP\n");
            sb.Append("• Trap ที่ขัดจังหวะ: Protect from killing (โดนดาเมจ → ยกเลิกดาเมจ ฟื้นฟูเต็ม) · ช่วยมอนสเตอร์ (รวม Boss) เท่านั้น ไม่ช่วย Soul\n");
            sb.Append("• You idiot. (ไม่ใช่ Trap): เลือกมอนสเตอร์ 1 ตัว (รวม Boss) ฝ่ายใดก็ได้ ที่ HP มากกว่า 1 → รับดาเมจจน HP เหลือ 1 · ใช้กับ Soul ไม่ได้ · ไม่บวกโบนัสดาเมจของ Field\n");
            sb.Append("• Wrong switch: ยูนิตของเรา ตกเป็นเป้าของการโจมตี การยิงของ Soul สีเหลือง สกิล Soul สีม่วง หรือการ์ดเอฟเฟกต์ (Action, ไอเทม, <nobr>Show off</nobr>) → สุ่มเป้าใหม่จากยูนิตอื่นทั้งกระดาน ไม่ใช่เป้าเดิม ไม่ใช่ตัวที่ทำ · Famous และ Fear ไม่มีผลกับการสุ่ม · การโจมตีทุกตัวของ Toriel และเป้าที่ไม่มีใครเลือก ไม่นับ\n");
            sb.Append("• การ์ดเซ็ต 1 ที่มี keyword: Napstablook, Rock (Famous) · Vegetoid, Parsnik, Napstablook (Killed) · Moldessa (<nobr>Show off</nobr>, Choose one) · keyword และเอฟเฟกต์ตั้งได้ที่ Inspector ของการ์ดแต่ละใบ\n\n");
            return sb.ToString();
        }

        // "เริ่มเทิร์นของศัตรู, ศัตรูอัญเชิญ, ..." : every trap condition, as the cards say it
        private static string TrapConditionList()
        {
            var sb = new StringBuilder();
            foreach (var condition in KeywordDefinition.TrapConditions)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(KeywordDefinition.TrapWhen(condition));
            }
            return sb.ToString();
        }
    }
}
