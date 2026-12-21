// HandView.cs — the horizontal scroller of CardViews at the bottom of the screen.
// The scroller is the Hand object of the Game scene; the cards are instances of
// CardPrefab spawned into Content as the hand grows.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class HandView : MonoBehaviour
    {
        [Tooltip("Parent of the spawned cards (the ScrollRect content with the layout group)")]
        public RectTransform Content;
        [Tooltip("Shown while the hand is empty")]
        public TextMeshProUGUI EmptyText;
        public CardView CardPrefab;

        /// <summary>The pointer came onto or left a card.</summary>
        public event Action HoverChanged;

        private readonly List<CardView> _pool = new List<CardView>();
        private readonly List<CardInstance> _shown = new List<CardInstance>();

        /// <summary>The card of the hand the pointer is on, or null.</summary>
        public CardInstance HoveredCard
        {
            get
            {
                for (int i = 0; i < _pool.Count && i < _shown.Count; i++)
                    if (_pool[i] != null && _pool[i].Hover.IsInside) return _shown[i];
                return null;
            }
        }

        /// <param name="isPlayable">may this card be played right now (unplayable cards are dimmed)</param>
        /// <param name="onCard">a card was clicked: (card instance, its definition, playable)</param>
        /// <param name="hide">a card still in the hand that is not drawn: one the player has played into the queue</param>
        public void Render(GameState st, int me, Selection sel, Func<CardInstance, CardDefinition, bool> isPlayable,
            Action<CardInstance, CardDefinition, bool> onCard, Func<CardInstance, bool> hide = null)
        {
            var pl = st.Players[me];
            var hand = new List<CardInstance>(pl.Hand.Count);
            foreach (var inst in pl.Hand) if (hide == null || !hide(inst)) hand.Add(inst);
            EmptyText.gameObject.SetActive(hand.Count == 0);
            while (_pool.Count < hand.Count)
            {
                var spawned = Instantiate(CardPrefab, Content);
                spawned.Hover.Changed += inside => HoverChanged?.Invoke();
                _pool.Add(spawned);
            }
            _shown.Clear();
            for (int i = 0; i < _pool.Count; i++)
            {
                var view = _pool[i];
                if (i >= hand.Count) { view.gameObject.SetActive(false); continue; }
                var inst = hand[i];
                var card = st.Cards[inst.Cid];
                bool playable = isPlayable(inst, card);
                bool selected = sel.Kind == SelectionKind.Hand && sel.Iid == inst.Iid;
                _shown.Add(inst);
                view.gameObject.SetActive(true);
                view.transform.SetSiblingIndex(i);
                view.Render(card, selected, playable, () => onCard(inst, card, playable));
            }
        }
    }
}
