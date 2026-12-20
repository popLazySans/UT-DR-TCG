// PoolCardView.cs — one card of the card pool in the deck builder: the card drawn as in the
// hand (a CardView) and, under it, how many copies of it the deck being edited holds.
// Clicking the card puts one more copy into the deck; a card whose part of the deck is full
// is dimmed, and so is a card that belongs to another Soul than the deck's, which says whose
// it is instead of the count. The hierarchy is Assets/Prefabs/UI/PoolCard.prefab.
using System;
using TMPro;
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class PoolCardView : MonoBehaviour
    {
        [Tooltip("The card itself, as in the hand")]
        public CardView Card;
        [Tooltip("How many copies of the card are in the deck")]
        public TextMeshProUGUI CountText;

        [Tooltip("Under a card the deck does not hold yet")]
        public string NotInDeckText = "ยังไม่ได้ใส่";
        [Tooltip("Under a card the deck holds; {0} is the number of copies")]
        public string InDeckText = "ในเด็ค {0}";

        /// <summary>The card shown, or null.</summary>
        public CardDefinition Shown { get; private set; }
        public HoverArea Hover => Card.Hover;

        /// <param name="inDeck">copies of the card in the deck</param>
        /// <param name="canAdd">its part of the deck has room (otherwise the card is dimmed)</param>
        /// <param name="onAdd">the card was clicked</param>
        /// <param name="otherSoul">"ของสีม่วง" when the card belongs to another Soul than the deck's, else null</param>
        public void Render(CardDefinition card, int inDeck, bool canAdd, Action onAdd, string otherSoul = null)
        {
            Shown = card;
            Card.Render(card, false, canAdd, onAdd);
            if (!string.IsNullOrEmpty(otherSoul))
            {
                CountText.text = otherSoul;
                CountText.color = UiTheme.Warn;
                return;
            }
            CountText.text = inDeck > 0 ? string.Format(InDeckText, inDeck) : NotInDeckText;
            CountText.color = inDeck > 0 ? UiTheme.Dt : UiTheme.Muted;
        }
    }
}
