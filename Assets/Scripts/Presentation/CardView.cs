// CardView.cs — one card in the hand, drawn like a small trading card: the art on top with
// the cost on its corner, the name under it, then ATK left and HP right (unit cards) or
// the card type (other cards). The effect text is not on the small card; the card preview
// at the top right shows it while the pointer is on the card. The name of a card only one
// Soul can use (a heart card) is in that Soul's colour, that of every other card white (UiTheme.NameOf).
// Everything shown comes from the card's asset (CardDefinition).
// The hierarchy is Assets/Prefabs/UI/Card.prefab: the root is the slot the hand's layout
// group positions, Body is the card itself, which is nudged up when selected.
using NameFit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class CardView : MonoBehaviour
    {
        public RectTransform Body;
        public CanvasGroup Group;
        public Button Button;
        public HoverArea Hover;
        public UiFrame Border;
        [Tooltip("The tag with the cost; hidden on a card that costs nothing to play (Item, Field)")]
        public GameObject CostRoot;
        public TextMeshProUGUI CostText;
        public TextMeshProUGUI NameText;
        [Tooltip("Shows the Art sprite of the card asset")]
        public Image ArtImage;
        [Tooltip("Shown instead of ATK / HP on a card that is not a unit")]
        public TextMeshProUGUI TypeText;
        public TextMeshProUGUI AtkText;
        public TextMeshProUGUI HpText;

        [Tooltip("Thickness of the card's frame")]
        public float BorderWidth = 4f;
        [Tooltip("How far a selected card is lifted")]
        public float SelectedLift = 8f;
        [Range(0f, 1f)] public float UnplayableAlpha = 0.5f;

        private System.Action _onClick;

        private void Awake()
        {
            NameFitText.Fit(NameText);   // a long word gets a smaller font instead of being cut in two (the Name Fit Text package)
            Button.onClick.AddListener(() => _onClick?.Invoke());
        }

        public void Render(CardDefinition card, bool selected, bool playable, System.Action onClick)
        {
            _onClick = onClick;
            CostRoot.SetActive(card.HasCost);
            CostText.text = card.HasCost ? card.Cost.ToString() : "";   // the plate has its own "D" over the number
            NameText.text = card.cardName;
            NameText.color = UiTheme.NameOf(card);   // a card of one Soul only: its name in that Soul's colour
            CardArt.Show(ArtImage, card);   // a sprite sheet moves, a still picture stands, no picture leaves the space empty
            TypeText.text = card.cardType.ToString();
            TypeText.gameObject.SetActive(!card.IsUnitCard);
            AtkText.gameObject.SetActive(card.IsUnitCard);
            HpText.gameObject.SetActive(card.IsUnitCard);
            AtkText.text = "⚔" + card.atk;
            HpText.text = "♥" + card.hp;

            Color border = UiTheme.LineStrong;
            if (card.cardType == CardType.Action) border = UiTheme.ActionBorder;
            else if (card.cardType == CardType.Item) border = UiTheme.ItemBorder;
            if (selected) border = UiTheme.Dt;
            Border.Set(border, BorderWidth, true);
            Group.alpha = playable ? 1f : UnplayableAlpha;
            Body.anchoredPosition = new Vector2(0f, selected ? SelectedLift : 0f);
        }
    }
}
