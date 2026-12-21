// ItemMenuView.cs — the item menu (Rules.ItemShop): the items of the player's bag in a box in
// front of the board, words only, as in the menus of the games this is a fan work of. A black
// box with a white frame, the items listed by name (one line each, in the order they were
// bought), a red heart in front of the line the cursor is on, and at the bottom ใช้ (use),
// ข้อมูล (info) and ทิ้ง (drop). No item has a picture here.
// The player opens it by clicking their bag (GameController.OnDeck). A click on an item picks
// it (the heart stays on it); ใช้ uses the picked item, ข้อมูล shows what it does in place of
// the list (pressed again, or the words clicked, the list is back), ทิ้ง throws it away. Using
// an item is the one item of the turn and costs the turn its Fight phase: the line under the
// list says so, or why the picked item cannot be used. Dropping can be done in the player's
// own turn, as often as they like. GameController fills the menu again after every action, so
// it follows the game while it is open; it is closed by its own button, a second click on the
// bag, the shop, or the player's next move elsewhere.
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
    public sealed class ItemMenuView : MonoBehaviour
    {
        [Tooltip("The box with title, list and options; hidden while the menu is closed")]
        public GameObject Panel;
        [Tooltip("The white frame of the box")]
        public Image Border;
        [Tooltip("\"ไอเทม 2/8\": the items in the bag and how many it holds")]
        public TextMeshProUGUI TitleText;
        public Button CloseButton;
        [Tooltip("Parent of the rows (a vertical layout): one row per item")]
        public RectTransform List;
        [Tooltip("The row that is copied for each item; a hidden child of List")]
        public ItemMenuLine RowTemplate;
        [Tooltip("Shown in place of the list while the bag is empty")]
        public TextMeshProUGUI EmptyText;
        [Tooltip("What the picked item does, shown in place of the list after ข้อมูล; a click on it brings the list back")]
        public Button InfoButton;
        public TextMeshProUGUI InfoText;
        [Tooltip("The line under the list: the price of using an item, or why the picked one cannot be used")]
        public TextMeshProUGUI NoteText;
        [Tooltip("ใช้: uses the picked item")]
        public ItemMenuLine UseOption;
        [Tooltip("ข้อมูล: shows what the picked item does")]
        public ItemMenuLine InfoOption;
        [Tooltip("ทิ้ง: throws the picked item out of the bag")]
        public ItemMenuLine DropOption;

        /// <summary>The close button was pressed.</summary>
        public event Action CloseClicked;
        /// <summary>ใช้ was pressed while the picked item can be used: the item to use.</summary>
        public event Action<CardInstance> UseClicked;
        /// <summary>ทิ้ง was pressed while the picked item can be dropped: the item to drop.</summary>
        public event Action<CardInstance> DropClicked;

        private readonly List<ItemMenuLine> _rows = new List<ItemMenuLine>();
        private List<ItemText.Entry> _entries = new List<ItemText.Entry>();
        private GameState _state;
        private int _me;
        private int? _picked;   // the iid of the item the heart stays on
        private bool _info;
        private bool _init;

        public bool IsOpen => Panel.activeSelf;
        /// <summary>ข้อมูล is on: the words of the picked item are shown in place of the list.</summary>
        public bool InfoShown => IsOpen && _info;
        /// <summary>The item the heart stays on, by its iid, or null.</summary>
        public int? PickedIid => _picked;
        /// <summary>The Card ID of the item the heart stays on, or null.</summary>
        public float? PickedCid { get { int i = PickedIndex; return i >= 0 ? _entries[i].Cid : (float?)null; } }
        /// <summary>The items listed, in order.</summary>
        public IReadOnlyList<ItemText.Entry> Entries => _entries;

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            CloseButton.onClick.AddListener(() => CloseClicked?.Invoke());
            InfoButton.onClick.AddListener(ToggleInfo);
            foreach (var option in new[] { UseOption, InfoOption, DropOption })
            {
                option.Init();
                option.Hover.Changed += inside => Paint();
            }
            UseOption.Clicked += Use;
            InfoOption.Clicked += ToggleInfo;
            DropOption.Clicked += Drop;
            RowTemplate.gameObject.SetActive(false);
        }

        /// <summary>The row that shows the i-th item, or null.</summary>
        public ItemMenuLine RowAt(int index) => index >= 0 && index < _entries.Count && index < _rows.Count ? _rows[index] : null;

        /// <param name="me">the player whose bag is listed</param>
        /// <param name="reset">opened just now: the first item is picked and the list is shown</param>
        public void Show(GameState s, int me, bool reset)
        {
            Init();
            _state = s;
            _me = me;
            Panel.SetActive(true);
            _entries = ItemText.Entries(s, me);
            if (reset) { _picked = null; _info = false; }
            // the picked item has left the bag (used, dropped): the heart goes back to the first item that can be used
            if (_picked.HasValue && PickedIndex < 0) { _picked = null; _info = false; }
            if (!_picked.HasValue && _entries.Count > 0) _picked = FirstToPick(s, me);

            while (_rows.Count < _entries.Count)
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
                _rows[i].gameObject.SetActive(i < _entries.Count);
                _rows[i].transform.SetSiblingIndex(i + 1);   // after the hidden template
            }
            Paint();
        }

        public void Hide()
        {
            Panel.SetActive(false);
            _info = false;
        }

        /// <summary>The first item that can be used right now, otherwise the first one listed.</summary>
        private int FirstToPick(GameState s, int me)
        {
            foreach (var e in _entries)
                if (GameEngine.WhyCannotUseItem(s, me, e.Cid) == null) return e.Iid;
            return _entries[0].Iid;
        }

        /// <summary>Puts the heart on the i-th item (a click on its row).</summary>
        public void Pick(int index)
        {
            if (index < 0 || index >= _entries.Count) return;
            _picked = _entries[index].Iid;
            _info = false;
            Paint();
        }

        /// <summary>ข้อมูล: the words of the picked item in place of the list, or the list again.</summary>
        public void ToggleInfo()
        {
            if (PickedIndex < 0) return;
            _info = !_info;
            Paint();
        }

        /// <summary>ใช้: passes the picked item on, if it can be used.</summary>
        public void Use()
        {
            int i = PickedIndex;
            if (i < 0 || _state == null) return;
            if (GameEngine.WhyCannotUseItem(_state, _me, _entries[i].Cid) != null) return;
            UseClicked?.Invoke(_entries[i].Inst);
        }

        /// <summary>ทิ้ง: passes the picked item on to be thrown away, if it can be.</summary>
        public void Drop()
        {
            int i = PickedIndex;
            if (i < 0 || _state == null) return;
            if (GameEngine.WhyCannotShop(_state, _me) != null) return;
            DropClicked?.Invoke(_entries[i].Inst);
        }

        private int PickedIndex => _picked.HasValue ? _entries.FindIndex(e => e.Iid == _picked.Value) : -1;

        private void Paint()
        {
            if (_state == null || !IsOpen) return;
            var s = _state;
            int picked = PickedIndex;
            if (picked >= _rows.Count) return;   // rows still being made (Show paints once they are)
            TitleText.text = ItemText.BagTitle(s, _me);
            // why nothing can be used right now (not this player's Act phase, the item of the turn is used)
            string general = GameEngine.WhyCannotUseItem(s, _me);
            string why = picked >= 0 ? GameEngine.WhyCannotUseItem(s, _me, _entries[picked].Cid) : general;

            // the heart: on the line the pointer is on, otherwise on the picked item (on ข้อมูล while its words are shown)
            ItemMenuLine hovered = null;
            foreach (var option in new[] { UseOption, InfoOption, DropOption })
                if (option.IsHovered) { hovered = option; break; }
            if (hovered == null && !_info)
                for (int i = 0; i < _entries.Count && i < _rows.Count; i++)
                    if (_rows[i].IsHovered) { hovered = _rows[i]; break; }
            ItemMenuLine cursor = hovered ?? (_info ? InfoOption : picked >= 0 ? _rows[picked] : null);

            for (int i = 0; i < _entries.Count && i < _rows.Count; i++)
            {
                var e = _entries[i];
                var row = _rows[i];
                // yellow: picked, or under the pointer; grey: this item can never be used now (another Soul's, nothing to aim at)
                bool lit = i == picked || row == hovered;
                bool cannot = general == null && GameEngine.WhyCannotUseItem(s, _me, e.Cid) != null;
                row.Set(e.Card.cardName, null, lit ? UiTheme.ButtonLit : cannot ? UiTheme.Muted : UiTheme.Text, row == cursor);
            }

            List.gameObject.SetActive(!_info);
            EmptyText.gameObject.SetActive(!_info && _entries.Count == 0);
            InfoButton.gameObject.SetActive(_info && picked >= 0);
            if (_info && picked >= 0) InfoText.text = UiTheme.Emphasise(ItemText.Info(_entries[picked].Card));

            bool warning = why != null;
            NoteText.text = _entries.Count == 0 ? "" : why ?? ItemText.Rule;
            NoteText.color = warning ? UiTheme.Warn : UiTheme.Muted;

            // the words at the bottom: orange like any button, yellow under the pointer (ข้อมูล also while its words are shown), grey when one cannot be pressed
            bool canUse = picked >= 0 && why == null;
            UseOption.Set(ItemText.UseLabel, null, Colour(canUse, UseOption == hovered), UseOption == cursor, canUse);
            bool canInfo = picked >= 0;
            InfoOption.Set(ItemText.InfoLabel, null, Colour(canInfo, InfoOption == hovered || _info), InfoOption == cursor, canInfo);
            bool canDrop = picked >= 0 && GameEngine.WhyCannotShop(s, _me) == null;
            DropOption.Set(ItemText.DropLabel, null, Colour(canDrop, DropOption == hovered), DropOption == cursor, canDrop);
        }

        private static Color Colour(bool can, bool lit) => !can ? UiTheme.LineStrong : lit ? UiTheme.ButtonLit : UiTheme.Button;
    }
}
