// DeckTileView.cs — one saved deck on the first page of the deck builder: its name, the Soul
// it is played with, whether it can be played, the count of each part (main deck, field, boss; no items) and the buttons
// to edit it or to play a game with it. The deck the next game is played with has a blue
// frame and a mark. The hierarchy is Assets/Prefabs/UI/DeckTile.prefab.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class DeckTileView : MonoBehaviour
    {
        [Tooltip("Frame of the tile: blue on the deck in use")]
        public Image Border;
        public TextMeshProUGUI NameText;
        [Tooltip("Shows the picture of the deck's Soul (from the Soul Library)")]
        public Image SoulImage;
        [Tooltip("The deck's Soul, and: ready to play, or not complete yet")]
        public TextMeshProUGUI StatusText;
        [Tooltip("The count of each part, in the order: main deck, items, field, boss")]
        public TextMeshProUGUI[] PartTexts = new TextMeshProUGUI[4];
        public Button EditButton;
        public Button PlayButton;
        [Tooltip("Says on the Play button why it cannot be pressed")]
        public TooltipTrigger PlayTooltip;
        [Tooltip("Shown on the deck the next game is played with")]
        public GameObject InUseRoot;

        /// <summary>The deck shown.</summary>
        public SavedDeck Deck { get; private set; }

        private Action _edit, _play;

        private void Awake()
        {
            EditButton.onClick.AddListener(() => _edit?.Invoke());
            PlayButton.onClick.AddListener(() => _play?.Invoke());
        }

        /// <param name="soulArt">the picture of the deck's Soul; null shows none</param>
        /// <param name="otherSoulCards">copies in the deck of cards that belong to another Soul: it cannot be played with any</param>
        public void Render(SavedDeck deck, bool inUse, Action onEdit, Action onPlay, Sprite soulArt = null, int otherSoulCards = 0)
        {
            Deck = deck;
            _edit = onEdit;
            _play = onPlay;
            NameText.text = string.IsNullOrEmpty(deck.name) ? "(ไม่มีชื่อ)" : deck.name;
            SoulImage.sprite = soulArt;
            SoulImage.enabled = soulArt != null;
            bool complete = deck.IsComplete;
            string soul = UiTheme.Tag(UiTheme.OfSoul(deck.Soul)) + SoulDefinition.Get(deck.Soul).Name + "</color> · ";
            StatusText.text = soul + (otherSoulCards > 0 ? "มีการ์ดสีอื่น" : complete ? "พร้อมเล่น" : "ยังไม่ครบ");
            StatusText.color = otherSoulCards > 0 ? UiTheme.Warn : complete ? UiTheme.Good : UiTheme.Muted;
            for (int i = 0; i < PartTexts.Length; i++)   // a part a deck does not have (items) is hidden
                if (PartTexts[i] != null && !SavedDeck.HasSection((DeckSection)i)) PartTexts[i].gameObject.SetActive(false);
            foreach (var section in SavedDeck.Sections)
            {
                var t = PartTexts[(int)section];
                t.text = DeckText.PartCount(deck, section);
                t.color = DeckText.CountColour(deck, section);
            }
            PlayButton.interactable = complete && otherSoulCards == 0;
            PlayTooltip.SetText(otherSoulCards > 0 ? "มีการ์ดของ Soul สีอื่น " + otherSoulCards + " ใบ\nเอาออกในหน้าแก้ไขก่อนจึงจะเล่นได้"
                : complete ? "" : "เล่นได้เมื่อครบทุกส่วน\n" + DeckText.Missing(deck));
            InUseRoot.SetActive(inUse);
            Border.color = inUse ? UiTheme.Me : UiTheme.LineStrong;
        }
    }
}
