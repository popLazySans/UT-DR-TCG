// CardPoolView.cs — the middle of the deck builder's edit page: every card of the Card
// Library that can go into a deck, as PoolCard prefab instances in a scrolling grid, with
// a search box and one button per card type over it. The chosen type button is white.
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

        public Filter Current { get; private set; }
        public string Search => SearchInput.text;

        /// <summary>The filter or the search text changed: the pool has to be drawn again.</summary>
        public event Action Changed;
        /// <summary>The pointer came onto or left a card.</summary>
        public event Action HoverChanged;

        private readonly List<PoolCardView> _pool = new List<PoolCardView>();
        private readonly List<CardDefinition> _visible = new List<CardDefinition>();
        private bool _init;

        /// <summary>The cards shown, in order.</summary>
        public IReadOnlyList<CardDefinition> Visible => _visible;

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

        /// <param name="cards">every card that can go into a deck, in the order to show them</param>
        /// <param name="onAdd">a card was clicked</param>
        public void Render(IList<CardDefinition> cards, SavedDeck deck, Action<CardDefinition> onAdd)
        {
            Init();
            _visible.Clear();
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
                view.Render(card, deck.CountOf(card.cardId), deck.CanAdd(card), () => onAdd(card), otherSoul);
            }
            EmptyText.gameObject.SetActive(_visible.Count == 0);
            ResultText.text = _visible.Count + "/" + cards.Count + " ใบ";
        }
    }
}
