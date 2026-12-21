// PlayedCardView.cs — the card that has just been used, shown in full until it takes effect
// (the PlayedCard object of the Game scene). Either side's card comes up here: a title in
// the colour of the side that used it ("บอทใช้การ์ด"), a bar that runs out as the effect
// comes nearer, and the card itself. GameController decides when it shows and for how long.
// It lies over the card preview, and over the open log as well: what the other side used
// can be read without opening the log. This component sits on the always-active root;
// Panel is the box that is shown and hidden (saved hidden).
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class PlayedCardView : MonoBehaviour
    {
        [Tooltip("The box with title, time bar and card; hidden while no card is on show")]
        public GameObject Panel;
        [Tooltip("Frame of the box: the colour of the side that used the card")]
        public Image Border;
        [Tooltip("Who used the card, in that side's colour")]
        public TextMeshProUGUI TitleText;
        [Tooltip("Hung on the left end of its track; gets shorter until the card takes effect")]
        public Image TimeBar;
        public CardFaceView Card;
        [Tooltip("The time bar gets shorter in steps of this many canvas units (4 font pixels)")]
        public float TimeBarStep = 8f;

        public bool IsShowing => Panel.activeSelf;
        /// <summary>Name on the card on show, or null.</summary>
        public string ShownName => IsShowing ? Card.NameText.text : null;

        /// <param name="title">who used it and how ("บอทใช้การ์ด", "คุณอัญเชิญ")</param>
        /// <param name="side">colour of the side that used it</param>
        public void Show(CardDefinition card, string title, Color side)
        {
            Border.color = side;
            TitleText.text = title;
            TitleText.color = side;
            TimeBar.color = side;
            Panel.SetActive(true);   // first: the card measures its texts against its box
            Card.ShowCard(card);
        }

        /// <summary>An item used from the bag, through the item menu: the card without its picture (CardFaceView.ShowItem).</summary>
        public void ShowItem(CardDefinition card, string title, Color side)
        {
            Border.color = side;
            TitleText.text = title;
            TitleText.color = side;
            TimeBar.color = side;
            Panel.SetActive(true);
            Card.ShowItem(card);
        }

        /// <summary>A card that is put down face down (a trap of the other side): the title, and what is known about it.</summary>
        public void ShowHidden(string title, Color side, string name, string type, string text)
        {
            Border.color = side;
            TitleText.text = title;
            TitleText.color = side;
            TimeBar.color = side;
            Panel.SetActive(true);
            Card.ShowHidden(name, type, text);
        }

        /// <param name="fraction">1 = the card has just been put down, 0 = it takes effect now</param>
        public void SetTimeLeft(float fraction)
        {
            var bar = TimeBar.rectTransform;
            float full = ((RectTransform)bar.parent).rect.width;
            float width = full * Mathf.Clamp01(fraction);
            if (TimeBarStep > 0f) width = Mathf.Min(full, Mathf.Ceil(width / TimeBarStep) * TimeBarStep);
            bar.sizeDelta = new Vector2(width, bar.sizeDelta.y);
        }

        public void Hide()
        {
            Panel.SetActive(false);
        }
    }
}
