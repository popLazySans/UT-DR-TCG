// SoulText.cs — the words the screens use for the five Souls: what each skill does in full
// (the one-line version is SoulDefinition.Skill), the text of a Soul's card in the preview,
// and the temporary states a Soul skill leaves on a unit. The numbers in the sentences come
// from SoulDefinition, so a rebalanced Soul is described with its new numbers.
using System.Collections.Generic;
using UTCG.Core;

namespace UTCG.Presentation
{
    /// <summary>The bot's Soul as it is chosen: one colour, or another one each game. The numbers of the colours are those of SoulColor.</summary>
    public enum SoulPick { Random = -1, Red = 0, Yellow = 1, Purple = 2, Green = 3, Cyan = 4 }

    public static class SoulText
    {
        /// <summary>The tag on a board cell of a unit that may not move (purple Soul).</summary>
        public const string RootedTag = "ตรึง";
        /// <summary>The tag on a Soul that holds its position after its shield is used up (green Soul).</summary>
        public const string AnchoredTag = "ยึด";
        /// <summary>The tag on a Soul with a shield; the damage it still takes follows.</summary>
        public const string ShieldTag = "โล่";

        /// <summary>
        /// What the skill of this Soul does, in full sentences. Thai is written without spaces between
        /// words, and a text box can only end a line at a space: the spaces here stand where a line
        /// may end, none of the pieces between them is wider than the narrowest box that shows the
        /// text (a tile of the Soul page).
        /// </summary>
        public static string Detail(SoulColor color)
        {
            var d = SoulDefinition.Get(color);
            switch (color)
            {
                case SoulColor.Yellow:
                    return "เลือก 1 อย่าง: ยิงศัตรูตัวแรก ในแนวหน้า " + d.Damage + " ดาเมจ (ยิงได้ แม้ถูกห้ามเคลื่อนที่) หรือเดิน 1 ช่อง บน/ล่าง/ซ้าย/ขวา";
                case SoulColor.Purple:
                    return "ทิ้งการ์ดในมือ " + d.CostDiscard + " ใบ แล้วเดินแนวตรง กี่ช่องก็ได้ (ไม่ข้ามยูนิต) และ/หรือ ห้ามยูนิต 1 ตัว เคลื่อนที่ จนจบเทิร์นของอีกฝ่าย";
                case SoulColor.Green:
                    return "กันดาเมจ " + d.Block + " แต้ม และยึดตำแหน่ง (ไม่ถูกย้าย) จนจบเทิร์นของอีกฝ่าย";
                case SoulColor.Cyan:
                    return "เสีย " + d.CostHp + " HP (ใช้ไม่ได้ ถ้า HP เหลือไม่เกิน " + d.CostHp + ") จั่ว 1 ใบ จากเด็คหลัก แล้ววาร์ปไป ช่องว่างสุ่ม ในฝั่งตัวเอง";   // the items are not drawn: they come from the shop (Rules.ItemShop)
                default:
                    return "เดินไปช่องว่าง 1 ช่อง รอบตัว (8 ทิศ) ในฝั่งตัวเอง";
            }
        }

        /// <summary>The text of a Soul's card in the preview: how a Soul loses, and its skill.</summary>
        public static string CardText(SoulColor color)
        {
            var d = SoulDefinition.Get(color);
            return "HP ถึง 0 แพ้ทันที\nสกิล (" + d.CostText + " · เทิร์นละ 1 ครั้ง):\n" + Detail(color);
        }

        /// <summary>The tooltip of a Soul: its name on the first line, then the skill and what it costs.</summary>
        public static string Tooltip(SoulColor color)
        {
            var d = SoulDefinition.Get(color);
            return "<b>" + d.Name + "</b>\n" + Detail(color) + "\nค่าใช้: " + d.CostText + " · 1 ครั้งต่อเทิร์น ใน Fight phase";
        }

        /// <summary>"สุ่ม", or the colour: how the bot's Soul is named on a label.</summary>
        public static string PickName(SoulPick pick)
        {
            return pick == SoulPick.Random ? "สุ่ม" : "สี" + SoulDefinition.Get((SoulColor)(int)pick).ColorName;
        }

        /// <summary>
        /// The temporary states of a unit in words, "ถูกห้ามเคลื่อนที่ · โล่ 2", with the turn at whose
        /// end they are over; null when it has none. Only what is on the unit for a while: Root,
        /// Silence or Stun as a keyword of its card is said by the card (KeywordText).
        /// </summary>
        public static string StatusLine(GameState s, Unit u)
        {
            if (s == null || u == null) return null;
            var parts = new List<string>();
            int until = 0;
            if (GameEngine.IsRootedForNow(s, u)) { parts.Add(GameEngine.RootedReason); until = System.Math.Max(until, u.RootedUntil); }
            if (GameEngine.IsSilencedForNow(s, u)) { parts.Add(GameEngine.SilencedReason); until = System.Math.Max(until, u.SilencedUntil); }
            int shield = GameEngine.ShieldOf(s, u);
            if (shield > 0) { parts.Add(ShieldTag + " " + shield); until = System.Math.Max(until, u.ShieldUntil); }
            if (GameEngine.IsAnchored(s, u)) { parts.Add("ยึดตำแหน่ง"); until = System.Math.Max(until, u.AnchoredUntil); }
            if (parts.Count == 0) return null;
            return string.Join(" · ", parts) + " (ถึงจบเทิร์น " + until + ")";
        }
    }
}
