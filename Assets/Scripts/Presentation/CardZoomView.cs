// CardZoomView.cs — a card of the deck builder's pool looked at closely: a left click on a
// pool card darkens the whole page and puts the card in full (a CardFaceView) in the middle of
// the screen, with the cards it has to do with beside it (CardDefinition.RelatedCards: the
// Dummy a card summons, the item it gives, the field it brings, the monster a boss waits for).
// A click anywhere, or Esc, closes it. Part of the DeckBuilder scene (EditPage/CardZoom): this
// component sits on the always-active root, Panel is the dark layer with the cards on it,
// which is shown and hidden (saved hidden).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class CardZoomView : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("The dark layer over the page, with the cards on it; hidden while no card is looked at")]
        public GameObject Panel;
        [Tooltip("The card that was clicked")]
        public CardFaceView Main;
        [Tooltip("The cards the clicked card has to do with, one face each. A card with more related cards than there are faces shows the first ones.")]
        public CardFaceView[] Related = new CardFaceView[0];
        [Tooltip("The object shown and hidden for each entry of Related (the face with its label), in the same order")]
        public GameObject[] RelatedSlots = new GameObject[0];

        public bool IsShowing => Panel.activeSelf;
        /// <summary>The card looked at, or null.</summary>
        public CardDefinition Shown { get; private set; }
        /// <summary>The related cards on show beside it, in order.</summary>
        public IReadOnlyList<CardDefinition> ShownRelated => _related;

        private readonly List<CardDefinition> _related = new List<CardDefinition>();

        /// <param name="note">added to the type line of the card ("ในเด็ค 2"), or null</param>
        /// <param name="related">the cards to show beside it; null = none</param>
        public void Show(CardDefinition card, string note = null, IList<CardDefinition> related = null)
        {
            if (card == null) return;
            Shown = card;
            Panel.SetActive(true);   // first: a card measures its texts against its box
            ShowFace(Main, card, note);
            _related.Clear();
            for (int i = 0; i < Related.Length; i++)
            {
                var other = related != null && i < related.Count ? related[i] : null;
                RelatedSlots[i].SetActive(other != null);
                if (other == null) continue;
                _related.Add(other);
                ShowFace(Related[i], other, null);
            }
        }

        public void Hide()
        {
            Shown = null;
            _related.Clear();
            Panel.SetActive(false);
        }

        // an item is words: no picture, its price in the shop on the type line (as in the card preview)
        private static void ShowFace(CardFaceView face, CardDefinition card, string note)
        {
            if (card.cardType == CardType.Item) face.ShowItem(card, ItemText.PreviewPrice(card));
            else face.ShowCard(card, note);
        }

        /// <summary>A click of any mouse button, anywhere on the dark layer or the cards: closes.</summary>
        public void OnPointerClick(PointerEventData eventData) => Hide();

        private void Update()
        {
            if (IsShowing && Input.GetKeyDown(KeyCode.Escape)) Hide();
        }

        private void OnDisable()
        {
            if (Panel != null) Hide();   // the page was left: it comes back without the card
        }
    }
}
