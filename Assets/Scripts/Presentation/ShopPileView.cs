// ShopPileView.cs — the SHOP block beside the board (Rules.ItemShop), between the two Actived
// piles: how many items the shop of the current Field card still has on sale, and the G of both
// players (the bot's at the top, the player's at the bottom, as on the board). A click opens
// the shop (ShopView, GameController), a second click closes it.
// It is a button that can always be pressed, to look: its frame is orange while the player can
// buy something right now, grey otherwise, white while the shop is open, and yellow under the
// pointer (the ButtonSkin on the same object watches the pointer; this view sets the colour at rest).
// What is bought floats up beside it, "+Pie" in the colour of the side that bought it: the bot's
// in the gap above the block (between it and the bot's Actived pile), the player's in the gap
// under it. The card preview on the right is kept for what is used, so the two are not mixed up.
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class ShopPileView : MonoBehaviour
    {
        public Button Button;
        [Tooltip("Paints the frame: orange / grey / white at rest, yellow under the pointer")]
        public ButtonSkin Skin;
        [Tooltip("How many items the shop still has on sale")]
        public TextMeshProUGUI CountText;
        [Tooltip("The G of the bot, at the top of the block")]
        public TextMeshProUGUI BotGoldText;
        [Tooltip("The G of the player, at the bottom of the block")]
        public TextMeshProUGUI MyGoldText;
        public TooltipTrigger Tooltip;

        [Header("What is bought floats up beside the block")]
        [Tooltip("In the gap above the block: \"+Pie\" when the bot buys, in the bot's colour. Hidden at rest; it starts where it is saved")]
        public TextMeshProUGUI BotBoughtText;
        [Tooltip("In the gap under the block: \"+Pie\" when the player buys, in the player's colour. Hidden at rest; it starts where it is saved")]
        public TextMeshProUGUI MyBoughtText;
        [Tooltip("How far the name floats upwards, in canvas units")]
        public float BoughtRise = 32f;
        [Tooltip("How long the name floats, in seconds; it fades in the second half. The bot waits this long after each buy")]
        public float BoughtTime = 1.6f;

        /// <summary>The block was clicked.</summary>
        public event Action Clicked;

        // [0] the player's float, [1] the bot's: the running coroutine and where the text starts
        private readonly Coroutine[] _floats = new Coroutine[2];
        private readonly Vector2[] _starts = new Vector2[2];

        private void Awake()
        {
            Button.onClick.AddListener(() => Clicked?.Invoke());
            for (int side = 0; side < 2; side++)
            {
                var t = side == 0 ? MyBoughtText : BotBoughtText;
                if (t == null) continue;
                _starts[side] = t.rectTransform.anchoredPosition;
                t.enabled = false;
            }
        }

        /// <param name="me">the player at the screen</param>
        /// <param name="canBuy">the player can buy something right now: the orange of a button that is worth pressing</param>
        /// <param name="open">the shop is open: the white frame</param>
        public void Render(GameState s, int me, bool canBuy, bool open)
        {
            int left = 0;
            foreach (var sl in s.Shop) if (!sl.Sold) left++;
            CountText.text = left.ToString();
            CountText.color = left > 0 ? UiTheme.Text : UiTheme.Muted;
            MyGoldText.text = ItemText.GoldLine("คุณ", s.Players[me].Gold);
            BotGoldText.text = ItemText.GoldLine("บอท", s.Players[1 - me].Gold);
            Button.interactable = true;
            Skin.SetNormal(open ? UiTheme.Text : canBuy ? UiTheme.Button : UiTheme.LineStrong);
            Tooltip.SetText(ItemText.ShopTooltip(s, me, open));
        }

        /// <summary>The events of the last action: each item bought floats up on the side of its buyer. The caller clears the list afterwards.</summary>
        public void PlayEvents(List<GameEvent> events, GameState s, int me)
        {
            foreach (var ev in events)
                if (ev.Type == GameEventType.Bought && s.Cards.TryGet(ev.Cid, out var card))
                    ShowBought(ev.Player == me, ItemText.BoughtFloat(card.cardName));
        }

        /// <summary>
        /// Floats this text up in the gap of that side: under the block for the player (mine), above
        /// it for the bot. A float still going on that side gives way to it.
        /// </summary>
        public void ShowBought(bool mine, string text)
        {
            int side = mine ? 0 : 1;
            var t = mine ? MyBoughtText : BotBoughtText;
            if (t == null || !isActiveAndEnabled) return;
            if (_floats[side] != null) StopCoroutine(_floats[side]);
            t.text = text;
            t.color = mine ? UiTheme.Me : UiTheme.Bot;
            t.rectTransform.anchoredPosition = _starts[side];
            t.enabled = true;
            _floats[side] = StartCoroutine(Float(t, side));
        }

        /// <summary>Is the name of something bought floating on this side right now?</summary>
        public bool IsFloating(bool mine) => _floats[mine ? 0 : 1] != null;

        /// <summary>Both floats away at once (a new game).</summary>
        public void HideBought()
        {
            for (int side = 0; side < 2; side++)
            {
                if (_floats[side] == null) continue;   // nothing floating: the text is hidden where it starts
                StopCoroutine(_floats[side]);
                _floats[side] = null;
                var t = side == 0 ? MyBoughtText : BotBoughtText;
                t.enabled = false;
                t.rectTransform.anchoredPosition = _starts[side];
            }
        }

        private IEnumerator Float(TextMeshProUGUI t, int side)
        {
            var rt = t.rectTransform;
            var c = t.color;
            for (float time = 0f; time < BoughtTime; time += Time.deltaTime)
            {
                float k = Mathf.Clamp01(time / BoughtTime);
                rt.anchoredPosition = _starts[side] + new Vector2(0f, Mathf.Round(BoughtRise * k * 0.5f) * 2f);   // in whole font pixels
                t.color = new Color(c.r, c.g, c.b, k < 0.5f ? 1f : 2f - 2f * k);
                yield return null;
            }
            t.enabled = false;
            rt.anchoredPosition = _starts[side];
            t.color = c;
            _floats[side] = null;
        }
    }
}
