// PlayerDecksView.cs — one player's piles on the left of the screen: main deck, item deck
// and the boss card, each a DeckBlock prefab instance (the DecksBot / DecksMe objects of
// the Game scene). The player draws by clicking one of their two decks in the Draw phase
// and summons the boss by clicking the boss card once it is face up.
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

        /// <summary>The deck that was clicked (only raised while it can be drawn from).</summary>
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

        public void Render(GameState st, Selection sel, bool isMyTurn, int me)
        {
            int p = Player;
            var pl = st.Players[p];
            bool mine = p == me;
            bool canDraw = mine && isMyTurn && st.Phase == Phase.Draw;
            string drawLine = "\n" + Tag(UiTheme.Button) + "กดเพื่อจั่ว 1 ใบ</color>";

            RenderPile(Deck, pl.Deck.Count, canDraw,
                "<b>เด็คหลักของ" + pl.Name + "</b>\nเหลือ " + pl.Deck.Count + " ใบ\n" +
                Tag(UiTheme.Muted) + "มือ " + pl.Hand.Count + " ใบ · Killed " + pl.Killed.Count + " · Actived " + pl.Actived.Count + "</color>" +
                (canDraw && pl.Deck.Count > 0 ? drawLine : ""));
            RenderPile(ItemDeck, pl.ItemDeck.Count, canDraw,
                "<b>ไอเทมเด็คของ" + pl.Name + "</b>\nเหลือ " + pl.ItemDeck.Count + " ใบ" +
                (canDraw && pl.ItemDeck.Count > 0 ? drawLine : ""));
            RenderBoss(st, pl, mine, sel, isMyTurn);
        }

        private static void RenderPile(DeckBlockView block, int count, bool canDraw, string tooltip)
        {
            bool ready = canDraw && count > 0;
            block.CountText.text = count.ToString();
            block.Stack.SetActive(count > 1);
            // orange like any button: a card has to be drawn, but which of the two decks is the player's choice
            block.Set(ready ? "กดเพื่อจั่ว 1 ใบ" : count == 0 ? "หมดแล้ว" : "", ready ? UiTheme.Button : UiTheme.LineStrong, ready ? UiTheme.Button : UiTheme.Muted, ready, count == 0, ready);
            block.Tooltip.SetText(tooltip);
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
