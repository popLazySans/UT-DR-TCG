// CardPoolView.cs — the middle of the deck builder's edit page: every card of the Card
// Library that can go into a deck, as PoolCard prefab instances in a scrolling grid, with
// a search box and one button per card type over it. The chosen type button is white.
// A left click on a card looks at it, a right click puts it into the deck (PoolCardView).
// The Item button shows the items instead, to look at: no deck holds an item (they are bought
// in the shop during the game, Rules.ItemShop), so in place of the grid there is a list of
// words in the style of the game's shop (ShopView), with no pictures: a red heart in front of
// the item it is on, the name, the price in the shop on the right, and under the list where
// items come from. The pointer on an item, or a click, puts the heart on it (ItemPicked: the
// deck builder shows it in the card preview); nothing goes into the deck.
// The search matches the card name, the effect text, the card description, or a cost
// written as "D2". Part of the DeckBuilder scene (EditPage/Pool).
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class CardPoolView : MonoBehaviour
    {
        public enum Filter { All = 0, Monster = 1, Action = 2, Item = 3, Field = 4, Boss = 5 }
        public const int FilterCount = 6;

        public TMP_InputField SearchInput;
        [Tooltip("One button per filter, in the order: all, Monster, Action, Item, Field, Boss")]
        public Button[] FilterButtons = new Button[FilterCount];
        [Tooltip("\"7 of 7 cards\"")]
        public TextMeshProUGUI ResultText;
        [Tooltip("Parent of the spawned cards (the grid inside the scroll view)")]
        public RectTransform Content;
        [Tooltip("Shown while no card matches")]
        public TextMeshProUGUI EmptyText;
        public PoolCardView CardPrefab;
        [Tooltip("The card grid (its scroll view); hidden while the Item button is chosen")]
        public GameObject CardsRoot;

        [Header("Items (the Item button): words only, none goes into a deck")]
        [Tooltip("Shown in place of the card grid while the Item button is chosen")]
        public GameObject ItemsRoot;
        [Tooltip("Parent of the item lines (a vertical layout)")]
        public RectTransform ItemList;
        [Tooltip("The line that is copied for each item: heart, name, price; a hidden child of Item List")]
        public ItemMenuLine ItemRowTemplate;
        [Tooltip("Shown while no item matches the search")]
        public TextMeshProUGUI ItemEmptyText;
        [Tooltip("Under the list: items are no part of a deck, where they come from")]
        public TextMeshProUGUI ItemNoteText;

        public Filter Current { get; private set; }
        public string Search => SearchInput.text;
        /// <summary>The Item button is chosen: the list of items is shown in place of the cards.</summary>
        public bool ShowsItems => Current == Filter.Item;

        /// <summary>The filter or the search text changed: the pool has to be drawn again.</summary>
        public event Action Changed;
        /// <summary>The pointer came onto or left a card.</summary>
        public event Action HoverChanged;
        /// <summary>The heart went onto an item of the list (the pointer came onto it, or it was clicked).</summary>
        public event Action<CardDefinition> ItemPicked;

        private readonly List<PoolCardView> _pool = new List<PoolCardView>();
        private readonly List<CardDefinition> _visible = new List<CardDefinition>();
        private readonly List<ItemMenuLine> _rows = new List<ItemMenuLine>();
        private readonly List<CardDefinition> _items = new List<CardDefinition>();
        private SavedDeck _deck;
        private bool _init;

        /// <summary>The cards shown, in order (none while the items are shown).</summary>
        public IReadOnlyList<CardDefinition> Visible => _visible;
        /// <summary>The items listed, in order (none while the cards are shown).</summary>
        public IReadOnlyList<CardDefinition> VisibleItems => _items;
        /// <summary>The item the heart is on; it stays when the pointer leaves the list, and while the cards are shown. Null while the search leaves no item.</summary>
        public CardDefinition PickedItem { get; private set; }

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            for (int i = 0; i < FilterButtons.Length; i++)
            {
                var f = (Filter)i;
                FilterButtons[i].onClick.AddListener(() => SetFilter(f));
            }
            SearchInput.onValueChanged.AddListener(_ => Changed?.Invoke());
            ItemRowTemplate.gameObject.SetActive(false);
            PaintFilters();
        }

        public void SetFilter(Filter filter)
        {
            Init();
            Current = filter;
            PaintFilters();
            Changed?.Invoke();
        }

        /// <summary>The spawned card that shows this card, or null.</summary>
        public PoolCardView ViewOf(CardDefinition card)
        {
            foreach (var v in _pool) if (v.gameObject.activeSelf && v.Shown == card) return v;
            return null;
        }

        /// <summary>The card the pointer is on, or null.</summary>
        public CardDefinition HoveredCard
        {
            get
            {
                foreach (var v in _pool)
                    if (v.gameObject.activeInHierarchy && v.Hover.IsInside) return v.Shown;
                return null;
            }
        }

        private void PaintFilters()
        {
            for (int i = 0; i < FilterButtons.Length; i++)
            {
                var skin = FilterButtons[i] != null ? FilterButtons[i].GetComponent<ButtonSkin>() : null;
                if (skin != null) skin.SetNormal(i == (int)Current ? UiTheme.Text : UiTheme.Button);
            }
        }

        public static bool Matches(CardDefinition card, Filter filter, string search)
        {
            if (card == null) return false;
            if (filter != Filter.All && (int)card.cardType != (int)filter) return false;
            if (string.IsNullOrWhiteSpace(search)) return true;
            string s = search.Trim();
            if (Contains(card.cardName, s) || Contains(card.effect, s) || Contains(card.cardDescription, s)) return true;
            // "D2" / "d 2": the cost
            string compact = s.Replace(" ", "");
            return card.HasCost && compact.Length > 1 && (compact[0] == 'D' || compact[0] == 'd')
                && int.TryParse(compact.Substring(1), out int cost) && cost == card.Cost;
        }

        private static bool Contains(string text, string part)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>The line of the item list that shows this item, or null.</summary>
        public ItemMenuLine RowOf(CardDefinition item)
        {
            int i = _items.IndexOf(item);
            return i >= 0 && i < _rows.Count ? _rows[i] : null;
        }

        /// <summary>Puts the heart on this item of the list (the pointer on its line, or a click).</summary>
        public void PickItem(CardDefinition item)
        {
            if (item == null || !_items.Contains(item)) return;
            bool changed = item != PickedItem;
            PickedItem = item;
            PaintItems();
            if (changed) ItemPicked?.Invoke(item);
        }

        /// <param name="cards">every card that can go into a deck, in the order to show them</param>
        /// <param name="items">every item, in the order to list them (the Item button)</param>
        /// <param name="onAdd">a card was clicked with the right mouse button: into the deck</param>
        /// <param name="onView">a card was clicked with the left mouse button: look at it</param>
        public void Render(IList<CardDefinition> cards, IList<CardDefinition> items, SavedDeck deck, Action<CardDefinition> onAdd, Action<CardDefinition> onView = null)
        {
            Init();
            _deck = deck;
            bool showItems = ShowsItems;
            CardsRoot.SetActive(!showItems);
            ItemsRoot.SetActive(showItems);
            RenderItems(showItems ? items : null);

            _visible.Clear();
            if (!showItems)
                foreach (var card in cards)
                    if (Matches(card, Current, Search)) _visible.Add(card);

            while (_pool.Count < _visible.Count)
            {
                var spawned = Instantiate(CardPrefab, Content);
                spawned.Hover.Changed += inside => HoverChanged?.Invoke();
                _pool.Add(spawned);
            }
            for (int i = 0; i < _pool.Count; i++)
            {
                var view = _pool[i];
                if (i >= _visible.Count) { view.gameObject.SetActive(false); continue; }
                var card = _visible[i];
                view.gameObject.SetActive(true);
                view.transform.SetSiblingIndex(i);
                string otherSoul = deck.Allows(card) ? null : "ของสี" + SoulDefinition.Get(SoulDefinition.ColorOf(card.tribe)).ColorName;
                view.Render(card, deck.CountOf(card.cardId), deck.CanAdd(card), () => onAdd(card), otherSoul, () => onView?.Invoke(card));
            }
            EmptyText.gameObject.SetActive(_visible.Count == 0);
            ResultText.text = showItems ? ItemText.PoolCount(_items.Count, items.Count) : _visible.Count + "/" + cards.Count + " ใบ";
        }

        // the item list: one line per item the search leaves; null = the cards are shown, no item is listed
        private void RenderItems(IList<CardDefinition> items)
        {
            _items.Clear();
            if (items != null)
                foreach (var item in items)
                    if (Matches(item, Filter.Item, Search)) _items.Add(item);
            // the heart stays on its item while the search leaves it (and while the cards are shown); otherwise it goes to the first one
            if (items != null && !_items.Contains(PickedItem)) PickedItem = _items.Count > 0 ? _items[0] : null;

            while (_rows.Count < _items.Count)
            {
                var row = Instantiate(ItemRowTemplate, ItemList);
                row.Init();
                int index = _rows.Count;
                row.Clicked += () => PickAt(index);
                row.Hover.Changed += inside => { if (inside) PickAt(index); };
                _rows.Add(row);
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(i < _items.Count);
                _rows[i].transform.SetSiblingIndex(i + 1);   // after the hidden template
            }
            ItemEmptyText.gameObject.SetActive(items != null && _items.Count == 0);
            ItemEmptyText.text = ItemText.PoolEmpty;
            ItemNoteText.text = ItemText.PoolNote;
            PaintItems();
        }

        private void PickAt(int index)
        {
            if (index >= 0 && index < _items.Count) PickItem(_items[index]);
        }

        // yellow with the heart: the item the heart is on; muted: an item the deck's Soul cannot use (another Soul's)
        private void PaintItems()
        {
            for (int i = 0; i < _items.Count && i < _rows.Count; i++)
            {
                var item = _items[i];
                bool picked = item == PickedItem;
                bool otherSoul = _deck != null && !_deck.Allows(item);
                var colour = picked ? UiTheme.ButtonLit : otherSoul ? UiTheme.Muted : UiTheme.Text;
                _rows[i].Set(item.cardName, ItemText.Gold(item.Price), colour, picked);
            }
        }
    }
}
