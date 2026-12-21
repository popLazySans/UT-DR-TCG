// ShopView.cs — the shop (Rules.ItemShop): what the shop of the current Field card sells, in a
// box in front of the board, words only, in the style of the item menu (ItemMenuView) and of
// the shops of the games this is a fan work of. A black box with a white frame: the title,
// the player's G and room in the bag, the items on sale (the cheapest first) with their price
// on the right, a red heart in front of the line the cursor is on, and at the bottom ซื้อ (buy)
// and ข้อมูล (info). An item sold stays on its line, grey, with who bought it (บอทซื้อ / คุณซื้อ)
// in place of its price: neither player can buy it again from this shop. No item has a picture here.
// The player opens it with the SHOP block beside the board (ShopPileView, GameController). A
// click on an item picks it; ซื้อ buys the picked item (in the player's own turn, with G enough
// and room in the bag), ข้อมูล shows what it does in place of the list. The line under the list
// says what buying does, or why the picked item cannot be bought. GameController fills the box
// again after every action, so it follows the game while it is open (a new shop comes with a
// new Field card); it is closed by its own button, a second click on the SHOP block, the item
// menu, or the player's next move elsewhere.
// This component sits on the always-active root; Panel is the box that is shown and hidden
// (saved hidden). The rows are copies of RowTemplate (saved hidden) made when they are needed.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class ShopView : MonoBehaviour
    {
        [Tooltip("The box with title, list and options; hidden while the shop is closed")]
        public GameObject Panel;
        [Tooltip("The white frame of the box")]
        public Image Border;
        public TextMeshProUGUI TitleText;
        public Button CloseButton;
        [Tooltip("\"มี 3 G · กระเป๋า 2/8\": what the player can pay and the room left in their bag")]
        public TextMeshProUGUI GoldText;
        [Tooltip("Parent of the rows (a vertical layout): one row per item on sale")]
        public RectTransform List;
        [Tooltip("The row that is copied for each item; a hidden child of List")]
        public ItemMenuLine RowTemplate;
        [Tooltip("Shown in place of the list while the shop has nothing")]
        public TextMeshProUGUI EmptyText;
        [Tooltip("What the picked item does, shown in place of the list after ข้อมูล; a click on it brings the list back")]
        public Button InfoButton;
        public TextMeshProUGUI InfoText;
        [Tooltip("The line under the list: what buying does, or why the picked item cannot be bought")]
        public TextMeshProUGUI NoteText;
        [Tooltip("ซื้อ: buys the picked item")]
        public ItemMenuLine BuyOption;
        [Tooltip("ข้อมูล: shows what the picked item does")]
        public ItemMenuLine InfoOption;

        /// <summary>The close button was pressed.</summary>
        public event Action CloseClicked;
        /// <summary>ซื้อ was pressed while the picked item can be bought: its place in the shop (GameState.Shop).</summary>
        public event Action<int> BuyClicked;

        private readonly List<ItemMenuLine> _rows = new List<ItemMenuLine>();
        private GameState _state;
        private int _me;
        private int _picked = -1;
        private int _round;
        private bool _info;
        private bool _init;

        public bool IsOpen => Panel.activeSelf;
        /// <summary>ข้อมูล is on: the words of the picked item are shown in place of the list.</summary>
        public bool InfoShown => IsOpen && _info;
        /// <summary>The place in the shop the heart stays on; -1 = none.</summary>
        public int PickedSlot => _state != null && _picked < _state.Shop.Count ? _picked : -1;
        /// <summary>How many lines are shown: one per item on sale.</summary>
        public int RowCount => _state != null ? Math.Min(_state.Shop.Count, _rows.Count) : 0;

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            CloseButton.onClick.AddListener(() => CloseClicked?.Invoke());
            InfoButton.onClick.AddListener(ToggleInfo);
            foreach (var option in new[] { BuyOption, InfoOption })
            {
                option.Init();
                option.Hover.Changed += inside => Paint();
            }
            BuyOption.Clicked += Buy;
            InfoOption.Clicked += ToggleInfo;
            RowTemplate.gameObject.SetActive(false);
        }

        /// <summary>The row that shows the item in this place of the shop, or null.</summary>
        public ItemMenuLine RowAt(int slot) => slot >= 0 && slot < RowCount ? _rows[slot] : null;

        /// <param name="me">the player who buys</param>
        /// <param name="reset">opened just now: the first item that can be bought is picked and the list is shown</param>
        public void Show(GameState s, int me, bool reset)
        {
            Init();
            _state = s;
            _me = me;
            Panel.SetActive(true);
            // a new shop (the Field card changed): the heart starts again
            if (reset || _round != s.ShopRound || _picked >= s.Shop.Count) { _picked = -1; _info = false; }
            _round = s.ShopRound;
            if (_picked < 0 && s.Shop.Count > 0) _picked = FirstToPick(s, me);

            while (_rows.Count < s.Shop.Count)
            {
                var row = Instantiate(RowTemplate, List);
                row.Init();
                int index = _rows.Count;
                row.Clicked += () => Pick(index);
                row.Hover.Changed += inside => Paint();
                _rows.Add(row);
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(i < s.Shop.Count);
                _rows[i].transform.SetSiblingIndex(i + 1);   // after the hidden template
            }
            Paint();
        }

        public void Hide()
        {
            Panel.SetActive(false);
            _info = false;
        }

        /// <summary>The first item the player can buy right now, otherwise the first one not sold, otherwise the first.</summary>
        private static int FirstToPick(GameState s, int me)
        {
            for (int i = 0; i < s.Shop.Count; i++) if (GameEngine.WhyCannotBuy(s, me, i) == null) return i;
            for (int i = 0; i < s.Shop.Count; i++) if (!s.Shop[i].Sold) return i;
            return 0;
        }

        /// <summary>Puts the heart on the item in this place of the shop (a click on its row).</summary>
        public void Pick(int slot)
        {
            if (_state == null || slot < 0 || slot >= _state.Shop.Count) return;
            _picked = slot;
            _info = false;
            Paint();
        }

        /// <summary>
        /// After a buy: the heart leaves the line just sold for the first item that can still be
        /// bought (otherwise the first one not sold), so the box does not greet a buy with why that
        /// line cannot be bought any more.
        /// </summary>
        public void PickAfterBuy()
        {
            if (_state == null) return;
            _picked = FirstToPick(_state, _me);
            _info = false;
            Paint();
        }

        /// <summary>ข้อมูล: the words of the picked item in place of the list, or the list again.</summary>
        public void ToggleInfo()
        {
            if (PickedSlot < 0) return;
            _info = !_info;
            Paint();
        }

        /// <summary>ซื้อ: passes the picked place on, if its item can be bought.</summary>
        public void Buy()
        {
            int slot = PickedSlot;
            if (slot < 0 || GameEngine.WhyCannotBuy(_state, _me, slot) != null) return;
            BuyClicked?.Invoke(slot);
        }

        private void Paint()
        {
            if (_state == null || !IsOpen) return;
            var s = _state;
            int picked = PickedSlot;
            int count = RowCount;
            if (count < s.Shop.Count) return;   // rows still being made (Show paints once they are)
            TitleText.text = ItemText.ShopTitle;
            GoldText.text = ItemText.ShopHeader(s, _me);

            // the heart: on the line the pointer is on, otherwise on the picked item (on ข้อมูล while its words are shown)
            ItemMenuLine hovered = null;
            foreach (var option in new[] { BuyOption, InfoOption })
                if (option.IsHovered) { hovered = option; break; }
            if (hovered == null && !_info)
                for (int i = 0; i < count; i++)
                    if (_rows[i].IsHovered) { hovered = _rows[i]; break; }
            ItemMenuLine cursor = hovered ?? (_info ? InfoOption : picked >= 0 ? _rows[picked] : null);

            for (int i = 0; i < count; i++)
            {
                var sl = s.Shop[i];
                var row = _rows[i];
                var card = s.Cards[sl.Item.Cid];
                // yellow: picked, or under the pointer; grey: sold; muted: not for this player now (G short, another Soul's)
                bool lit = i == picked || row == hovered;
                bool cannot = GameEngine.WhyCannotShop(s, _me) == null && GameEngine.WhyCannotBuy(s, _me, i) != null;
                var colour = lit ? UiTheme.ButtonLit : sl.Sold ? UiTheme.LineStrong : cannot ? UiTheme.Muted : UiTheme.Text;
                row.Set(card.cardName, sl.Sold ? ItemText.SoldBy(s, sl) : ItemText.Gold(sl.Price), colour, row == cursor);
            }

            List.gameObject.SetActive(!_info);
            EmptyText.gameObject.SetActive(!_info && s.Shop.Count == 0);
            InfoButton.gameObject.SetActive(_info && picked >= 0);
            if (_info && picked >= 0) InfoText.text = UiTheme.Emphasise(ItemText.Info(s.Cards[s.Shop[picked].Item.Cid]));

            bool warning = false;
            NoteText.text = s.Shop.Count == 0 ? "" : ItemText.ShopNote(s, _me, picked, out warning);
            NoteText.color = warning ? UiTheme.Warn : UiTheme.Muted;

            // the words at the bottom: orange like any button, yellow under the pointer (ข้อมูล also while its words are shown), grey when one cannot be pressed
            bool canBuy = picked >= 0 && GameEngine.WhyCannotBuy(s, _me, picked) == null;
            BuyOption.Set(ItemText.BuyLabel, null, Colour(canBuy, BuyOption == hovered), BuyOption == cursor, canBuy);
            bool canInfo = picked >= 0;
            InfoOption.Set(ItemText.InfoLabel, null, Colour(canInfo, InfoOption == hovered || _info), InfoOption == cursor, canInfo);
        }

        private static Color Colour(bool can, bool lit) => !can ? UiTheme.LineStrong : lit ? UiTheme.ButtonLit : UiTheme.Button;
    }
}
