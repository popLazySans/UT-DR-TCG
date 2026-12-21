// PlayerDecksView.cs — one player's piles on the left of the screen: main deck, item deck
// and the boss card, each a DeckBlock prefab instance (the DecksBot / DecksMe objects of
// the Game scene). The player draws by clicking one of their two decks in the Draw phase
// and summons the boss by clicking the boss card once it is face up.
// With the shop (Rules.ItemShop, the default) only the main deck is drawn from, and the block
// where the item deck was is the player's bag (กระเป๋า): how many items it holds. A click on the
// player's own bag opens the item menu (ItemMenuView), at any time, and the bag is orange while
// an item can be used.
// What the old side panel listed (hand size, Killed, Actived, boss condition) is in the
// tooltips of these blocks.
using System;
using NameFit;
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class PlayerDecksView : MonoBehaviour
    {
        [Tooltip("Index of the player these piles belong to: 0 = you, 1 = bot")]
        public int Player;

        public DeckBlockView Deck;
        public DeckBlockView ItemDeck;
        public DeckBlockView Boss;

        /// <summary>
        /// The deck that was clicked (only raised while it can be drawn from). With the shop
        /// (Rules.ItemShop) DrawSource.Item is the bag: the item menu is to be opened or closed.
        /// </summary>
        public event Action<DrawSource> DrawClicked;
        public event Action BossClicked;
        /// <summary>The pointer came onto or left the boss card.</summary>
        public event Action BossHoverChanged;

        public bool IsBossHovered => Boss.Hover.IsInside;

        private void Awake()
        {
            NameFitText.Fit(Boss.TitleText, breakAtSpaces: false);   // the name of the boss, on one line: too long, it gets a smaller font (the Name Fit Text package)
            Deck.Clicked += () => DrawClicked?.Invoke(DrawSource.Deck);
            ItemDeck.Clicked += () => DrawClicked?.Invoke(DrawSource.Item);
            Boss.Clicked += () => BossClicked?.Invoke();
            Boss.Hover.Changed += inside => BossHoverChanged?.Invoke();
        }

        private static string Tag(Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";

        /// <param name="itemMenuOpen">the item menu is open (only for the player's own piles)</param>
        public void Render(GameState st, Selection sel, bool isMyTurn, int me, bool itemMenuOpen = false)
        {
            int p = Player;
            var pl = st.Players[p];
            bool mine = p == me;
            bool canDraw = mine && isMyTurn && st.Phase == Phase.Draw;
            bool shop = st.Rules.ItemShop;
            string drawLine = "\n" + Tag(UiTheme.Button) + "กดเพื่อจั่ว 1 ใบ</color>";

            // with the shop the main deck is the only one to draw from: pink, there is no other way on
            RenderPile(Deck, pl.Deck.Count, canDraw, shop ? Urge.Forced : Urge.None,
                "<b>เด็คหลักของ" + pl.Name + "</b>\nเหลือ " + pl.Deck.Count + " ใบ\n" +
                Tag(UiTheme.Muted) + "มือ " + pl.Hand.Count + " ใบ · Killed " + pl.Killed.Count + " · Actived " + pl.Actived.Count + "</color>" +
                (canDraw && pl.Deck.Count > 0 ? drawLine : ""));
            ItemDeck.TitleText.text = shop ? BagTitle : ItemDeckTitle;
            if (shop) RenderBag(st, p, me, isMyTurn, itemMenuOpen && mine);
            else RenderPile(ItemDeck, pl.ItemDeck.Count, canDraw, Urge.None,
                "<b>ไอเทมเด็คของ" + pl.Name + "</b>\nเหลือ " + pl.ItemDeck.Count + " ใบ" +
                (canDraw && pl.ItemDeck.Count > 0 ? drawLine : ""));
            RenderBoss(st, pl, mine, sel, isMyTurn);
        }

        private static void RenderPile(DeckBlockView block, int count, bool canDraw, Urge urge, string tooltip)
        {
            bool ready = canDraw && count > 0;
            block.CountText.text = count.ToString();
            block.Stack.SetActive(count > 1);
            // orange like any button while a card has to be drawn but which of the two decks is the player's choice;
            // pink when it is the only deck that can be drawn from (with the shop)
            var colour = UiTheme.Of(urge);
            block.Set(ready ? "กดเพื่อจั่ว 1 ใบ" : count == 0 ? "หมดแล้ว" : "", ready ? colour : UiTheme.LineStrong, ready ? colour : UiTheme.Muted, ready, count == 0, ready);
            block.Tooltip.SetText(tooltip);
        }

        /// <summary>The title of the block where the item deck was, with the shop (Rules.ItemShop) and without it.</summary>
        public const string BagTitle = "กระเป๋า", ItemDeckTitle = "ไอเทมเด็ค";

        /// <summary>
        /// The bag (Rules.ItemShop): the items bought and not used or dropped yet. The player's own
        /// opens the item menu at any time; orange while an item can be used, the white frame while
        /// the menu is open. The other player's only says how many items it holds.
        /// </summary>
        private void RenderBag(GameState st, int p, int me, bool isMyTurn, bool open)
        {
            var block = ItemDeck;
            int count = st.Players[p].Bag.Count;
            bool mine = p == me;
            bool usable = mine && isMyTurn && GameEngine.CanUseAnyItem(st, p);
            block.CountText.text = count.ToString();
            block.Stack.SetActive(count > 1);
            string sub;
            Color border, subColor;
            if (!mine) { sub = count == 0 ? "ว่าง" : ""; border = UiTheme.LineStrong; subColor = UiTheme.Muted; }
            else if (open) { sub = "เมนูไอเทมเปิดอยู่"; border = UiTheme.Text; subColor = UiTheme.Button; }
            else if (usable) { sub = "กดเพื่อใช้ไอเทม"; border = UiTheme.Button; subColor = UiTheme.Button; }
            else if (count == 0) { sub = "ว่าง · ซื้อที่ SHOP"; border = UiTheme.LineStrong; subColor = UiTheme.Muted; }
            else { sub = "กดเพื่อดูไอเทม"; border = UiTheme.LineStrong; subColor = UiTheme.Muted; }
            // the player's own lights up under the pointer like any button: it can always be opened to look
            block.Set(sub, border, subColor, mine, count == 0 && !open, mine && !open);
            block.Tooltip.SetText(ItemText.BagTooltip(st, p, me, open));
        }

        private void RenderBoss(GameState st, PlayerState pl, bool mine, Selection sel, bool isMyTurn)
        {
            var boss = pl.Boss;
            var card = st.Cards[boss.Inst.Cid];
            var progress = GameEngine.BossProgress(st, pl.Idx);
            bool known = mine || boss.Revealed;   // you know your own face-down boss
            bool inZone = !boss.Summoned && !boss.Dead;
            bool ready = mine && boss.Revealed && inZone && isMyTurn && st.Phase == Phase.Act && pl.D >= card.Cost;
            bool selected = mine && sel.Kind == SelectionKind.Boss;
            // announced and paid for, not on the board yet: the card is on show (PlayedCardView)
            bool onItsWay = st.Pending != null && st.Pending.Inst == boss.Inst;

            string state;
            if (boss.Dead) state = "ถูกทำลายแล้ว";
            else if (onItsWay) state = "กำลังอัญเชิญ";
            else if (boss.Summoned) state = "อยู่บนสนาม";
            else if (boss.Revealed) state = !mine ? "หงายแล้ว พร้อมอัญเชิญ" : ready ? "กดเพื่ออัญเชิญ (D " + card.Cost + ")" : "หงายแล้ว · ใช้ D " + card.Cost;
            else state = mine ? "คว่ำอยู่ · " + Math.Min(progress.Have, progress.Need) + "/" + progress.Need : "คว่ำอยู่";

            // a known boss shows its art; an unknown one (or a card without art) the question mark
            Boss.IconText.text = "❓";
            Boss.SetArt(known ? card : null);
            Boss.TitleText.text = known ? card.cardName : "BOSS";
            Boss.BackPattern.SetActive(!boss.Revealed);
            Boss.Fill.color = boss.Revealed ? UiTheme.Panel : UiTheme.Panel2;
            // orange like any button, not the pink of a deck that has to be drawn from: summoning the boss is a choice.
            // Once it is selected the white frame stays, also under the pointer.
            Boss.Set(state, selected ? UiTheme.Text : ready ? UiTheme.Button : UiTheme.LineStrong, ready || selected ? UiTheme.Button : UiTheme.Muted, mine, !inZone && !onItsWay, ready && !selected);

            Boss.Tooltip.SetText(known
                ? "<b>" + card.cardName + "</b> · Boss ของ" + pl.Name + "\n" +
                  Tag(UiTheme.Dt) + "D " + card.Cost + "</color> · " + Tag(UiTheme.Warn) + "ATK " + card.atk + "</color> · " + Tag(UiTheme.Good) + "HP " + card.hp + "</color>\n" +
                  "เงื่อนไข: " + Tag(progress.Met ? UiTheme.Good : UiTheme.Muted) + progress.Text + "</color>\n" +
                  "สถานะ: " + state
                : "<b>Boss ของ" + pl.Name + "</b>\nคว่ำอยู่ · เงื่อนไขยังไม่เปิดเผย");
        }
    }
}
