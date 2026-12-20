// SoulPickPageView.cs — the "choose a Soul" page of the deck builder (the SoulPage object of
// the DeckBuilder scene): the five Souls side by side, each with its picture, its cost and
// what its skill does. The deck builder opens it before a new deck is put together (a deck is
// made for one Soul), to change the Soul of a deck that is being edited, and to choose the
// Soul the starter deck is played with or the Soul of the bot. For the bot there is one more
// choice in the top bar: another colour each game.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class SoulPickPageView : MonoBehaviour
    {
        [Header("Top bar")]
        [Tooltip("Back to the page this one was opened from, with nothing chosen")]
        public Button BackButton;
        [Tooltip("What the Soul is being chosen for")]
        public TextMeshProUGUI TitleText;
        [Tooltip("\"Another colour each game\": offered only while the bot's Soul is chosen")]
        public Button RandomButton;
        [Tooltip("The look of that button: white while Random is the current choice")]
        public ButtonSkin RandomSkin;

        [Header("The Souls")]
        [Tooltip("One tile per Soul, in the order red, yellow, purple, green, cyan")]
        public SoulTileView[] Tiles = new SoulTileView[SoulDefinition.Count];

        public event Action BackClicked;
        /// <summary>A Soul was picked (a colour, or Random).</summary>
        public event Action<SoulPick> Picked;

        private bool _init;

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            BackButton.onClick.AddListener(() => BackClicked?.Invoke());
            RandomButton.onClick.AddListener(() => Picked?.Invoke(SoulPick.Random));
            foreach (var tile in Tiles)
                if (tile != null) tile.Picked += colour => Picked?.Invoke((SoulPick)(int)colour);
        }

        /// <summary>The tile of this colour.</summary>
        public SoulTileView TileOf(SoulColor colour)
        {
            foreach (var tile in Tiles)
                if (tile != null && tile.Colour == colour) return tile;
            return null;
        }

        /// <param name="title">what the Soul is being chosen for</param>
        /// <param name="souls">the pictures; null shows the tiles without one</param>
        /// <param name="current">what is chosen right now, marked on its tile; null marks none (a new deck)</param>
        /// <param name="offerRandom">also offer "another colour each game" (the bot)</param>
        public void Show(string title, SoulLibrary souls, SoulPick? current, bool offerRandom)
        {
            Init();
            TitleText.text = title ?? "";
            foreach (var tile in Tiles)
            {
                if (tile == null) continue;
                bool isCurrent = current.HasValue && (int)current.Value == (int)tile.Colour;
                tile.Render(souls != null ? souls.ArtOf(tile.Colour) : null, isCurrent);
            }
            RandomButton.gameObject.SetActive(offerRandom);
            RandomSkin.SetNormal(offerRandom && current == SoulPick.Random ? UiTheme.Text : UiTheme.Button);
        }
    }
}
