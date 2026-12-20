// ZoneText.cs — the card zones of the game screen that can be looked into: the Killed zone
// and the Actived zone of each player (the piles beside the board) and the Field zone (the
// Field deck and the current Field card, on the left). What their tooltips and the zone
// viewer say, and which cards the viewer shows, in which order:
//   Killed / Actived   every card of the zone, the one that came in last first
//   Field              the current Field card first (marked), then the cards of the Field
//                      deck by name: which cards lie in the deck is known, their order is not
using System.Collections.Generic;
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public enum ZoneKind { None = 0, Killed = 1, Actived = 2, Field = 3 }

    /// <summary>One card as the zone viewer shows it.</summary>
    public sealed class ZoneCard
    {
        public CardInstance Inst;
        public CardDefinition Card;
        /// <summary>The current Field card: drawn with the yellow frame.</summary>
        public bool Marked;
        /// <summary>Added to the type line of the card preview while the pointer is on the card.</summary>
        public string Note;
    }

    public static class ZoneText
    {
        /// <summary>The Field zone belongs to nobody: its "player" is this.</summary>
        public const int NoPlayer = -1;

        public static string Name(ZoneKind kind)
        {
            switch (kind)
            {
                case ZoneKind.Killed: return "Killed zone";
                case ZoneKind.Actived: return "Actived zone";
                case ZoneKind.Field: return "Field zone";
                default: return "";
            }
        }

        /// <summary>The word on the pile.</summary>
        public static string Label(ZoneKind kind)
        {
            switch (kind)
            {
                case ZoneKind.Killed: return "KILLED";
                case ZoneKind.Actived: return "ACTIVED";
                case ZoneKind.Field: return "FIELD";
                default: return "";
            }
        }

        /// <summary>"Killed zone ของบอท", "Field zone".</summary>
        public static string Title(GameState st, ZoneKind kind, int player)
        {
            bool owned = kind != ZoneKind.Field && player >= 0 && player < st.Players.Length;
            return owned ? Name(kind) + " ของ" + st.Players[player].Name : Name(kind);
        }

        private static List<CardInstance> ListOf(GameState st, ZoneKind kind, int player)
        {
            if (player < 0 || player >= st.Players.Length) return null;
            return kind == ZoneKind.Killed ? st.Players[player].Killed : kind == ZoneKind.Actived ? st.Players[player].Actived : null;
        }

        /// <summary>How many cards the zone holds. The Field zone: the current Field card and the Field deck.</summary>
        public static int Count(GameState st, ZoneKind kind, int player)
        {
            if (kind == ZoneKind.Field) return (st.FieldCard != null ? 1 : 0) + st.FieldDeck.Count;
            var list = ListOf(st, kind, player);
            return list != null ? list.Count : 0;
        }

        /// <summary>The cards of the zone in the order the viewer shows them.</summary>
        public static List<ZoneCard> Cards(GameState st, ZoneKind kind, int player)
        {
            var cards = new List<ZoneCard>();
            if (kind == ZoneKind.Field)
            {
                if (st.FieldCard != null)
                    cards.Add(new ZoneCard { Inst = st.FieldCard, Card = st.Cards[st.FieldCard.Cid], Marked = true, Note = "ปัจจุบัน" });
                // by name (then by card and by copy, so the order never changes between two redraws):
                // it says nothing about the order the cards lie in
                var deck = new List<CardInstance>(st.FieldDeck);
                deck.Sort((a, b) =>
                {
                    int byName = string.CompareOrdinal(st.Cards[a.Cid].cardName, st.Cards[b.Cid].cardName);
                    if (byName != 0) return byName;
                    int byCard = a.Cid.CompareTo(b.Cid);
                    return byCard != 0 ? byCard : a.Iid.CompareTo(b.Iid);
                });
                foreach (var inst in deck) cards.Add(new ZoneCard { Inst = inst, Card = st.Cards[inst.Cid], Note = "คว่ำอยู่" });
                return cards;
            }
            var list = ListOf(st, kind, player);
            if (list == null) return cards;
            string owner = "ของ" + st.Players[player].Name;
            for (int i = list.Count - 1; i >= 0; i--)
                cards.Add(new ZoneCard { Inst = list[i], Card = st.Cards[list[i].Cid], Note = owner });
            return cards;
        }

        /// <summary>The line under the viewer's title: how many cards, and how they are ordered.</summary>
        public static string Order(GameState st, ZoneKind kind, int player)
        {
            if (kind == ZoneKind.Field)
                return (st.FieldCard != null ? "ใบแรกหงายอยู่ · " : "") + "คว่ำ " + st.FieldDeck.Count + " ใบ เรียงตามชื่อ";   // about 460 of the 508 units of its box
            int count = Count(st, kind, player);
            return count == 0 ? "ยังไม่มีการ์ด" : count + " ใบ · ใบล่าสุดอยู่ซ้ายบน";
        }

        /// <summary>What lies in the zone, in a few words (one line, or two when the purple Soul discards into it).</summary>
        public static string What(GameState st, ZoneKind kind)
        {
            // what the purple Soul throws away, on a line of its own: together the two are wider than a tooltip
            string discard;
            if (st.Rules.DiscardZone == DiscardZone.ByCardType)
                discard = kind == ZoneKind.Killed ? "\nและมอนสเตอร์ที่ Soul สีม่วงทิ้ง" : "\nและการ์ดอื่นที่ Soul สีม่วงทิ้ง";
            else
                discard = st.Rules.DiscardZone == (kind == ZoneKind.Killed ? DiscardZone.Killed : DiscardZone.Actived) ? "\nและการ์ดที่ Soul สีม่วงทิ้ง" : "";
            switch (kind)
            {
                case ZoneKind.Killed: return "มอนสเตอร์และ Boss ที่ถูกทำลาย" + discard;
                case ZoneKind.Actived: return "Action และไอเทมที่ใช้แล้ว" + discard;
                default: return "";
            }
        }

        private static string Tag(Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";

        // the last line of a zone's tooltip: what a click does
        private static string PressLine(bool open)
        {
            return "\n" + Tag(UiTheme.Button) + (open ? "กดอีกครั้งเพื่อปิด" : "กดเพื่อดูการ์ดทั้งหมด") + "</color>";
        }

        /// <summary>
        /// The traps a player has put down, for the tooltip of that player's Actived pile (where they go
        /// once they have taken effect): how many, and for their owner which and what each waits for;
        /// "" when there are none.
        /// </summary>
        /// <param name="viewer">the player who reads the tooltip: the traps of the other side lie face down</param>
        public static string TrapLines(GameState st, int player, int viewer)
        {
            if (player < 0 || player >= st.Players.Length || st.Players[player].Traps.Count == 0) return "";
            var traps = st.Players[player].Traps;
            string text = Tag(UiTheme.Emphasis) + "กับดักที่วางไว้ " + traps.Count + " ใบ" + (viewer == player ? ":" : " (คว่ำอยู่)") + "</color>\n";
            if (viewer == player)
                foreach (var inst in traps)
                {
                    var card = st.Cards[inst.Cid];
                    text += card.cardName + Tag(UiTheme.Muted) + " · เมื่อ" + KeywordDefinition.TrapWhen(card.trapCondition, st.Players[1 - player].Name) + "</color>\n";
                }
            return text;
        }

        /// <summary>Tooltip of a Killed / Actived pile: whose zone, how many cards, what a click does.</summary>
        /// <param name="open">the viewer shows this zone right now</param>
        /// <param name="viewer">the player who reads it (for the traps the Actived pile mentions); NoPlayer: nobody's traps are named</param>
        public static string PileTooltip(GameState st, ZoneKind kind, int player, bool open, int viewer = NoPlayer)
        {
            int count = Count(st, kind, player);
            return "<b>" + Title(st, kind, player) + "</b>\n" +
                (count > 0 ? "มี " + count + " ใบ" : "ยังไม่มีการ์ด") + "\n" +
                (kind == ZoneKind.Actived ? TrapLines(st, player, viewer) : "") +
                Tag(UiTheme.Muted) + What(st, kind) + "</color>" +
                (count > 0 || open ? PressLine(open) : "");
        }

        /// <summary>Tooltip of the Field deck: how many cards lie face down, how many the Field zone holds in all.</summary>
        public static string FieldDeckTooltip(GameState st, bool open)
        {
            // every line is short enough for the tooltip (492 units inside), so none is broken in the middle
            string text = "<b>Field deck</b>\nคว่ำอยู่ " + st.FieldDeck.Count + " ใบ\nField zone มีทั้งหมด " + Count(st, ZoneKind.Field, NoPlayer) + " ใบ";
            if (st.Rules.RotateFieldEachRound)
                text += "\n" + Tag(UiTheme.Muted) + "Field เปลี่ยนทุกต้นรอบ ตั้งแต่รอบ 2</color>";
            return text + PressLine(open);
        }

        /// <summary>
        /// What the current Field card will do to a unit of this card as it is summoned, in one
        /// line for the hint: "Ruins: ลงสนามแล้วเสียหาย 1", with "(จะถูกทำลาย)" when the unit
        /// would not live through it whatever its Show off gives; "" for a field that does nothing then.
        /// </summary>
        public static string FieldEnterHint(GameState st, CardDefinition card)
        {
            int damage = GameEngine.FieldEnterDamage(st);
            if (damage <= 0 || card == null || !card.IsUnitCard) return "";
            return st.Cards[st.FieldCard.Cid].cardName + ": ลงสนามแล้วเสียหาย " + damage + (GameEngine.DiesEntering(st, card.cardId) ? " (จะถูกทำลาย)" : "");
        }

        /// <summary>Tooltip of the current Field card: its effect, and how many cards the Field zone holds.</summary>
        public static string FieldCardTooltip(GameState st, bool open)
        {
            var field = st.Cards[st.FieldCard.Cid];
            return "<b>" + field.cardName + "</b> · Field ปัจจุบัน\n" + field.effect + "\n" +
                Tag(UiTheme.Muted) + "Field zone มี " + Count(st, ZoneKind.Field, NoPlayer) + " ใบ (คว่ำอยู่ " + st.FieldDeck.Count + ")</color>" + PressLine(open);
        }
    }
}
