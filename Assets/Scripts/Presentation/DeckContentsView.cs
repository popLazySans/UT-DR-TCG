// DeckContentsView.cs — the right column of the deck builder's edit page: every card in the
// deck being edited, grouped by part (main deck, field, boss; the items part of older scenes is
// hidden, no deck holds items), each part under a title
// with its count, one DeckRow prefab instance per card. Part of the DeckBuilder scene
// (EditPage/Contents).
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class DeckContentsView : MonoBehaviour
    {
        private const int Parts = 4;

        [Tooltip("Title of each part, in the order: main deck, items, field, boss")]
        public TextMeshProUGUI[] Headers = new TextMeshProUGUI[Parts];
        [Tooltip("Where the rows of each part are spawned (same order)")]
        public RectTransform[] Lists = new RectTransform[Parts];
        [Tooltip("Shown under a part that holds no card yet (same order)")]
        public GameObject[] Empties = new GameObject[Parts];
        public DeckRowView RowPrefab;

        /// <summary>The pointer came onto or left a row.</summary>
        public event Action HoverChanged;

        private readonly List<DeckRowView>[] _rows = { new List<DeckRowView>(), new List<DeckRowView>(), new List<DeckRowView>(), new List<DeckRowView>() };
        private readonly List<DeckEntry> _sorted = new List<DeckEntry>();

        /// <summary>The card of the row the pointer is on, or null.</summary>
        public CardDefinition HoveredCard
        {
            get
            {
                foreach (var list in _rows)
                    foreach (var row in list)
                        if (row != null && row.gameObject.activeInHierarchy && row.Hover.IsInside) return row.Shown;
                return null;
            }
        }

        /// <summary>The rows shown for one part, top to bottom.</summary>
        public List<DeckRowView> RowsOf(DeckSection section)
        {
            var shown = new List<DeckRowView>();
            foreach (var row in _rows[(int)section]) if (row.gameObject.activeSelf) shown.Add(row);
            return shown;
        }

        /// <param name="onMinus">take one copy of this Card ID out</param>
        /// <param name="onPlus">put one more copy of this card in</param>
        public void Render(SavedDeck deck, CardDatabase cards, Action<float> onMinus, Action<CardDefinition> onPlus)
        {
            // a part a deck does not have (items: bought in the shop) is hidden, whatever the scene holds for it
            for (int i = 0; i < Parts; i++)
            {
                if (SavedDeck.HasSection((DeckSection)i)) continue;
                if (Headers[i] != null) Headers[i].gameObject.SetActive(false);
                if (Lists[i] != null) Lists[i].gameObject.SetActive(false);
                if (Empties[i] != null) Empties[i].SetActive(false);
            }
            foreach (var section in SavedDeck.Sections)
            {
                int s = (int)section;
                Headers[s].text = DeckText.PartCount(deck, section);
                Headers[s].color = DeckText.CountColour(deck, section);

                _sorted.Clear();
                foreach (var e in deck.Entries(section)) if (e.count > 0) _sorted.Add(e);
                _sorted.Sort((a, b) =>
                {
                    cards.TryGet(a.cid, out var ca); cards.TryGet(b.cid, out var cb);
                    int c = DeckText.Compare(ca, cb);
                    return c != 0 ? c : a.cid.CompareTo(b.cid);
                });
                Empties[s].SetActive(_sorted.Count == 0);

                var rows = _rows[s];
                while (rows.Count < _sorted.Count)
                {
                    var spawned = Instantiate(RowPrefab, Lists[s]);
                    spawned.Hover.Changed += inside => HoverChanged?.Invoke();
                    rows.Add(spawned);
                }
                bool room = !deck.IsFull(section);
                for (int i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    if (i >= _sorted.Count) { row.gameObject.SetActive(false); continue; }
                    var e = _sorted[i];
                    cards.TryGet(e.cid, out var card);
                    row.gameObject.SetActive(true);
                    row.transform.SetSiblingIndex(i);
                    float cid = e.cid;
                    row.Render(cid, card, e.count, room, () => onMinus(cid), () => onPlus(card), card != null && !deck.Allows(card));
                }
            }
        }
    }
}
