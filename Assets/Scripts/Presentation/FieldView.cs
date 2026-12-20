// FieldView.cs — the Field zone between the players' piles on the left: the field deck
// lying face down and the current field card face up (the FieldZone object of the Game
// scene). The cards carry no rules text; that is in their tooltips: the deck says how many
// cards lie face down and how many the zone holds, the face-up card explains its effect.
// A click on either opens the zone viewer with every card of the Field zone (GameController).
// The deck is a pile and looks like a button (orange frame, yellow under the pointer: its
// ButtonSkin); the face-up card keeps the white frame of a Field card.
using System;
using NameFit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class FieldView : MonoBehaviour
    {
        [Header("Field deck (face down)")]
        public TextMeshProUGUI DeckCountText;
        public TooltipTrigger DeckTooltip;
        [Tooltip("The Field deck is a button: a click shows the cards of the Field zone")]
        public Button DeckButton;

        [Header("Current field card (face up)")]
        [Tooltip("Shows the Art sprite of the card asset")]
        public Image ArtImage;
        public TextMeshProUGUI NameText;
        public TooltipTrigger CardTooltip;
        public HoverArea CardHover;
        [Tooltip("A click on the current field card shows the cards of the Field zone too")]
        public Button CardButton;

        /// <summary>The pointer came onto or left the face-up card.</summary>
        public event Action CardHoverChanged;
        /// <summary>The field deck or the face-up card was clicked.</summary>
        public event Action ZoneClicked;

        public bool IsCardHovered => CardHover.IsInside;

        // The name may use the 4 units of empty room on either side of its box, inside the frame of
        // the card: a word of eight letters ("Toriel's") stays whole instead of losing its last letter
        // to the next line, at its full size.
        private const float NameOverhang = 4f;

        private void Awake()
        {
            NameText.margin = new Vector4(-NameOverhang, 0f, -NameOverhang, 0f);
            NameFitText.Fit(NameText);   // a longer word gets a smaller font instead (the Name Fit Text package)
            CardHover.Changed += inside => CardHoverChanged?.Invoke();
            DeckButton.onClick.AddListener(() => ZoneClicked?.Invoke());
            CardButton.onClick.AddListener(() => ZoneClicked?.Invoke());
        }

        /// <param name="open">the zone viewer shows the Field zone right now</param>
        public void Render(GameState st, bool open)
        {
            var field = st.Cards[st.FieldCard.Cid];
            CardArt.Show(ArtImage, field);
            NameText.text = field.cardName;
            CardTooltip.SetText(ZoneText.FieldCardTooltip(st, open));

            DeckCountText.text = st.FieldDeck.Count.ToString();
            DeckTooltip.SetText(ZoneText.FieldDeckTooltip(st, open));
        }
    }
}
