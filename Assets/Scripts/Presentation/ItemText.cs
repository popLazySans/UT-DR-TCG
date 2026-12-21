// ItemText.cs — what the item menu and the shop say (Rules.ItemShop): the items of a player's
// bag, the words ข้อมูล shows for an item, the lines under the lists, and the tooltips of the
// bag and of the shop block beside the board, and the item list of the deck builder (the Item
// button of its card pool). An item has no picture anywhere in the menus: it is its name and its words.
using System.Collections.Generic;
using System.Text;
using UTCG.Core;

namespace UTCG.Presentation
{
    public static class ItemText
    {
        /// <summary>One line of the item menu: one item of the bag.</summary>
        public struct Entry
        {
            public CardDefinition Card;
            /// <summary>The item itself: the one ใช้ uses and ทิ้ง throws away.</summary>
            public CardInstance Inst;
            public int Iid => Inst.Iid;
            public float Cid => Inst.Cid;
        }

        /// <summary>What the menu says under its list while an item can be used: the price of using one.</summary>
        public const string Rule = "ใช้ได้เทิร์นละ 1 ชิ้นใน Act phase\nใช้แล้วเทิร์นนี้จะไม่มี Fight phase";
        public const string Title = "ไอเทม";
        public const string Empty = "กระเป๋ายังว่าง\nซื้อไอเทมได้ที่ร้านค้า\n(SHOP ข้างกระดาน)";
        public const string UseLabel = "ใช้";
        public const string InfoLabel = "ข้อมูล";
        public const string DropLabel = "ทิ้ง";
        /// <summary>The cursor in front of the line the pointer is on: a heart, as in the menus of the games this is a fan work of.</summary>
        public const string Heart = "♥";

        public const string ShopTitle = "ร้านค้า";
        public const string BuyLabel = "ซื้อ";
        /// <summary>
        /// In place of the price of an item that is sold: who bought it, "บอทซื้อ" / "คุณซื้อ", so
        /// the player can see what the other side has bought from this shop.
        /// </summary>
        public static string SoldBy(GameState s, ShopSlot slot) =>
            slot.SoldTo >= 0 && slot.SoldTo < s.Players.Length ? s.Players[slot.SoldTo].Name + "ซื้อ" : "ขายแล้ว";
        /// <summary>What floats up beside the SHOP block when an item is bought, on the buyer's side: "+Pie".</summary>
        public static string BoughtFloat(string item) => "+" + item;
        public const string ShopEmpty = "ร้านนี้ไม่มีของขาย";
        /// <summary>What the shop says under its list while the picked item can be bought.</summary>
        public const string ShopRule = "ซื้อแล้วของเข้ากระเป๋าของคุณ\nชิ้นที่ขายแล้วหมดไป จนร้านใหม่มา";

        /// <summary>"4 G".</summary>
        public static string Gold(int g) => g + " G";

        /// <summary>The title of the item menu: "ไอเทม 2/8", the items in the bag and how many it holds.</summary>
        public static string BagTitle(GameState s, int p) => Title + " " + s.Players[p].Bag.Count + "/" + s.Rules.BagSize;

        /// <summary>The line under the shop's title: "มี 3 G · กระเป๋า 2/8".</summary>
        public static string ShopHeader(GameState s, int p)
        {
            var pl = s.Players[p];
            return "มี " + UiTheme.Tag(UiTheme.Gold) + Gold(pl.Gold) + "</color> · กระเป๋า " + pl.Bag.Count + "/" + s.Rules.BagSize;
        }

        /// <summary>The items of player p's bag, one entry each, in the order they were bought.</summary>
        public static List<Entry> Entries(GameState s, int p)
        {
            var list = new List<Entry>();
            foreach (var inst in s.Players[p].Bag) list.Add(new Entry { Card = s.Cards[inst.Cid], Inst = inst });
            return list;
        }

        /// <summary>
        /// What ข้อมูล shows for an item, in place of the list: its name and what it does, the line of
        /// a card only one Soul can use, its card description, and what it costs in the shop.
        /// </summary>
        public static string Info(CardDefinition card)
        {
            var sb = new StringBuilder();
            string effect = string.IsNullOrEmpty(card.effect) ? "ไม่มีเอฟเฟกต์พิเศษ" : card.effect.Trim();
            sb.Append("* \"").Append(card.cardName).Append("\" - ").Append(effect);
            if (card.tribe != CardTribe.None)
            {
                var soul = SoulDefinition.ColorOf(card.tribe);
                sb.Append('\n').Append(UiTheme.Tag(UiTheme.OfSoul(soul))).Append("เฉพาะ ").Append(SoulDefinition.Get(soul).Name).Append("</color>");
            }
            if (!string.IsNullOrEmpty(card.cardDescription))
                sb.Append('\n').Append(UiTheme.Tag(UiTheme.Muted)).Append(card.cardDescription.Trim()).Append("</color>");
            sb.Append('\n').Append(UiTheme.Tag(UiTheme.Muted)).Append(PriceNote(card)).Append("</color>");
            return sb.ToString();
        }

        /// <summary>"ราคาในร้าน 4 G": what an item costs in the shop (under ข้อมูล).</summary>
        public static string PriceNote(CardDefinition card) => "ราคาในร้าน " + Gold(card.Price);

        // ---- the deck builder's item list (the Item button of the card pool): every item there is, to look at ----

        /// <summary>"ราคา 4 G": on the type line of the deck builder's preview, after "Item", where "ในเด็ค 3" stands for a card (short: the line is beside the picture frame).</summary>
        public static string PreviewPrice(CardDefinition card) => "ราคา " + Gold(card.Price);

        /// <summary>Under the deck builder's item list: items are no part of a deck, where they come from and what using one costs. One line each.</summary>
        public const string PoolNote =
            "ไอเทมไม่ได้อยู่ในเด็ค · ทุกคนเริ่มเกมโดยไม่มีไอเทม\n" +
            "ซื้อได้ที่ร้านค้า (SHOP) ที่มาพร้อม Field ทุกใบ\n" +
            "ได้ G เมื่อฆ่ามอนสเตอร์ฝ่ายตรงข้าม เท่ากับค่า D ของมัน\n" +
            "ใช้ได้เทิร์นละ 1 ชิ้นใน Act phase\n" +
            "ใช้แล้วเทิร์นนั้นจะไม่มี Fight phase";
        /// <summary>Shown in place of the item list while no item matches the search.</summary>
        public const string PoolEmpty = "ไม่มีไอเทมที่ตรงกับการค้นหา";
        /// <summary>"2/2 ชิ้น": the items the search leaves, of all there are.</summary>
        public static string PoolCount(int shown, int all) => shown + "/" + all + " ชิ้น";

        /// <summary>The order of the deck builder's item list: the cheapest first, as in the shop; the same price by name.</summary>
        public static int ComparePrice(CardDefinition a, CardDefinition b)
        {
            if (a.Price != b.Price) return a.Price.CompareTo(b.Price);
            int byName = string.CompareOrdinal(a.cardName, b.cardName);
            return byName != 0 ? byName : a.cardId.CompareTo(b.cardId);
        }

        /// <summary>
        /// The line under the item menu's list: the price of using an item while the picked one can be
        /// used, otherwise why it cannot (in the colour of a warning). <paramref name="pickedCid"/> null = nothing picked.
        /// </summary>
        public static string Note(GameState s, int p, float? pickedCid, out bool warning)
        {
            string why = pickedCid.HasValue ? GameEngine.WhyCannotUseItem(s, p, pickedCid.Value) : GameEngine.WhyCannotUseItem(s, p);
            warning = why != null;
            return why ?? Rule;
        }

        /// <summary>
        /// The line under the shop's list: what buying does while the picked item can be bought,
        /// otherwise why it cannot (in the colour of a warning). <paramref name="slot"/> -1 = nothing picked.
        /// </summary>
        public static string ShopNote(GameState s, int p, int slot, out bool warning)
        {
            string why = slot >= 0 ? GameEngine.WhyCannotBuy(s, p, slot) : GameEngine.WhyCannotShop(s, p);
            warning = why != null;
            return why ?? ShopRule;
        }

        /// <summary>The tooltip of a player's bag (the pile on the left of the screen).</summary>
        /// <param name="me">the player at the screen: their own bag lists its items and says how to open the menu</param>
        public static string BagTooltip(GameState s, int p, int me, bool open)
        {
            var pl = s.Players[p];
            var sb = new StringBuilder();
            sb.Append("<b>กระเป๋าของ").Append(pl.Name).Append("</b>\n").Append(pl.Bag.Count).Append('/').Append(s.Rules.BagSize).Append(" ชิ้น · มี ")
              .Append(UiTheme.Tag(UiTheme.Gold)).Append(Gold(pl.Gold)).Append("</color>");
            if (p != me) return sb.ToString();
            if (pl.Bag.Count > 0)
            {
                sb.Append('\n').Append(UiTheme.Tag(UiTheme.Muted));
                for (int i = 0; i < pl.Bag.Count; i++) sb.Append(i > 0 ? " · " : "").Append(s.Cards[pl.Bag[i].Cid].cardName);
                sb.Append("</color>");
            }
            else sb.Append('\n').Append(UiTheme.Tag(UiTheme.Muted)).Append("ซื้อไอเทมได้ที่ร้านค้า (SHOP)</color>");
            sb.Append('\n').Append("ใช้ได้เทิร์นละ 1 ชิ้นใน Act phase\nใช้แล้วเทิร์นนี้ไม่มี Fight phase");
            sb.Append('\n').Append(UiTheme.Tag(UiTheme.Button)).Append(open ? "กดเพื่อปิดเมนูไอเทม" : "กดเพื่อเปิดเมนูไอเทม").Append("</color>");
            return sb.ToString();
        }

        /// <summary>The tooltip of the shop block beside the board: what is on sale, the G of both players, how to get G.</summary>
        public static string ShopTooltip(GameState s, int me, bool open)
        {
            var sb = new StringBuilder();
            sb.Append("<b>ร้านค้า</b> · มาพร้อม Field ทุกใบ");
            foreach (var sl in s.Shop)
            {
                sb.Append('\n').Append(UiTheme.Tag(sl.Sold ? UiTheme.LineStrong : UiTheme.Text)).Append(s.Cards[sl.Item.Cid].cardName).Append(' ')
                  .Append(sl.Sold ? SoldBy(s, sl) : Gold(sl.Price)).Append("</color>");
            }
            if (s.Shop.Count == 0) sb.Append('\n').Append(UiTheme.Tag(UiTheme.Muted)).Append(ShopEmpty).Append("</color>");
            sb.Append('\n').Append(UiTheme.Tag(UiTheme.Muted)).Append("ได้ G เมื่อฆ่ามอนสเตอร์ฝ่ายตรงข้าม\nเท่ากับค่า D ของมัน</color>");
            sb.Append('\n').Append(UiTheme.Tag(UiTheme.Button)).Append(open ? "กดเพื่อปิดร้านค้า" : "กดเพื่อเปิดร้านค้า").Append("</color>");
            return sb.ToString();
        }

        /// <summary>A player's G on the shop block: "คุณ 3 G", "บอท 12 G".</summary>
        public static string GoldLine(string who, int gold) => who + " " + Gold(gold);
    }
}
