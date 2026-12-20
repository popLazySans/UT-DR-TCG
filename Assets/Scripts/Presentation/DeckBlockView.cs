// DeckBlockView.cs — one pile on the left of the screen drawn as a card lying on its side:
// a main deck, an item deck or a boss card (Assets/Prefabs/UI/DeckBlock.prefab, used three
// times per player). PlayerDecksView fills it in; the icon, title and their colours are
// the ones saved on each instance in the Game scene unless the view replaces them.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class DeckBlockView : MonoBehaviour
    {
        [Header("Card")]
        public Button Button;
        public Image Border;
        public Image Fill;
        public CanvasGroup Group;
        [Tooltip("The cards drawn under the top one; hidden when the pile has one card or none")]
        public GameObject Stack;
        [Tooltip("The inner line that marks a card back; hidden on a face-up card")]
        public GameObject BackPattern;

        [Header("Texts")]
        [Tooltip("The symbol of a pile or of a face-down card")]
        public TextMeshProUGUI IconText;
        [Tooltip("Takes the place of the icon while the block shows a known card: the Art sprite of its asset")]
        public Image ArtImage;
        public TextMeshProUGUI TitleText;
        public TextMeshProUGUI SubText;
        public TextMeshProUGUI CountText;

        [Header("Pointer")]
        public HoverArea Hover;
        public TooltipTrigger Tooltip;
        [Tooltip("Knows when the pointer is on the block or holds it down: a block that waits for a press is yellow then")]
        public ButtonSkin Skin;

        [Range(0f, 1f)] public float DimmedAlpha = 0.45f;

        public event Action Clicked;

        private Color _border, _subColor;
        private bool _lights;

        private void Awake()
        {
            Button.onClick.AddListener(() => Clicked?.Invoke());
            _border = Border.color;
            _subColor = SubText.color;
            Skin.LitChanged += Paint;
        }

        /// <summary>Shows a card's picture (moving when it has a sprite sheet) where the icon is; null, or a card without picture, brings the icon back.</summary>
        public void SetArt(CardDefinition card)
        {
            bool shown = CardArt.Show(ArtImage, card);
            ArtImage.gameObject.SetActive(shown);
            IconText.gameObject.SetActive(!shown);
        }

        /// <param name="sub">the small line under the title</param>
        /// <param name="border">colour of the frame at rest</param>
        /// <param name="subColor">colour of the small line at rest</param>
        /// <param name="clickable">whether a click is passed on</param>
        /// <param name="dimmed">an empty pile, or a card that has left this place</param>
        /// <param name="lights">the block waits for a press: like a button, frame and small line are yellow under the pointer</param>
        public void Set(string sub, Color border, Color subColor, bool clickable, bool dimmed, bool lights)
        {
            SubText.text = sub;
            _border = border;
            _subColor = subColor;
            _lights = lights;
            Button.interactable = clickable;
            Group.alpha = dimmed ? DimmedAlpha : 1f;
            Paint();
        }

        private void Paint()
        {
            bool lit = _lights && Skin.IsLit;
            Border.color = lit ? Skin.Lit : _border;
            SubText.color = lit ? Skin.Lit : _subColor;
        }
    }
}
