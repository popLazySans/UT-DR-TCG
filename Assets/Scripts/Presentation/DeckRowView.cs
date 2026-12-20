// DeckRowView.cs — one line of the deck contents in the deck builder: how many copies, the
// card's name, its D cost (cards that have one) and buttons that take one copy out or put
// one more in. The hierarchy is Assets/Prefabs/UI/DeckRow.prefab.
using System;
using NameFit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class DeckRowView : MonoBehaviour
    {
        public HoverArea Hover;
        public TextMeshProUGUI CountText;
        public TextMeshProUGUI NameText;
        [Tooltip("The D cost; hidden on a card that costs nothing to play (Item, Field)")]
        public TextMeshProUGUI CostText;
        public Button MinusButton;
        public Button PlusButton;

        /// <summary>Card ID of the line.</summary>
        public float CardId { get; private set; }
        /// <summary>The card of the line; null when the Card Library has no card with its Card ID.</summary>
        public CardDefinition Shown { get; private set; }

        private Action _minus, _plus;

        private void Awake()
        {
            NameFitText.Fit(NameText, breakAtSpaces: false);   // one line: a name that is too long gets a smaller font (the Name Fit Text package)
            MinusButton.onClick.AddListener(() => _minus?.Invoke());
            PlusButton.onClick.AddListener(() => _plus?.Invoke());
        }

        /// <param name="card">null when no card has this Card ID (the line still shows, so it can be taken out)</param>
        /// <param name="canAdd">its part of the deck has room for one more</param>
        /// <param name="otherSoul">the card belongs to another Soul than the deck's: its name is in the warning colour, like a card that is gone</param>
        public void Render(float cardId, CardDefinition card, int count, bool canAdd, Action onMinus, Action onPlus, bool otherSoul = false)
        {
            CardId = cardId;
            Shown = card;
            CountText.text = "x" + count;
            NameText.text = card != null ? card.cardName : "Card ID " + CardDefinition.FormatId(cardId) + " (ไม่มีแล้ว)";
            NameText.color = card != null && !otherSoul ? UiTheme.Text : UiTheme.Warn;
            bool hasCost = card != null && card.HasCost;
            CostText.gameObject.SetActive(hasCost);
            CostText.text = hasCost ? "D" + card.Cost : "";
            PlusButton.interactable = card != null && canAdd && !otherSoul;
            _minus = onMinus;
            _plus = onPlus;
        }
    }
}
