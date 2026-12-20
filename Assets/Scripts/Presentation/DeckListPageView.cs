// DeckListPageView.cs — the first page of the deck builder: the decks the player has saved,
// one DeckTile prefab instance each (the last saved first), a button that starts a new deck,
// which deck and which Soul the next game is played with, the Soul of the bot, and the way
// back to the game. Part of the DeckBuilder scene (the ListPage object).
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class DeckListPageView : MonoBehaviour
    {
        [Header("Top bar")]
        public Button NewButton;
        [Tooltip("Back to the game scene")]
        public Button BackButton;

        [Header("Deck in use")]
        public TextMeshProUGUI InUseText;
        [Tooltip("Plays the next games with the starter deck again")]
        public Button UseStarterButton;
        [Tooltip("Opens the Soul page to choose the Soul the starter deck is played with; only while the starter deck is in use")]
        public Button StarterSoulButton;
        [Tooltip("Says on that button why it cannot be pressed")]
        public TooltipTrigger StarterSoulTooltip;

        [Header("The bot")]
        [Tooltip("\"Soul ของบอท: สุ่ม\"")]
        public TextMeshProUGUI BotSoulText;
        [Tooltip("Opens the Soul page to choose the Soul of the bot")]
        public Button BotSoulButton;

        [Header("Saved decks")]
        [Tooltip("Parent of the spawned tiles (the grid inside the scroll view)")]
        public RectTransform Content;
        public DeckTileView TilePrefab;
        [Tooltip("Shown while there is no saved deck")]
        public TextMeshProUGUI EmptyText;
        [Tooltip("What just happened (saved, deleted) or what went wrong (a file that could not be read)")]
        public TextMeshProUGUI MessageText;
        [Tooltip("Where the decks are saved")]
        public TextMeshProUGUI FolderText;

        public event Action NewClicked;
        public event Action BackClicked;
        public event Action UseStarterClicked;
        public event Action StarterSoulClicked;
        public event Action BotSoulClicked;

        private readonly List<DeckTileView> _tiles = new List<DeckTileView>();

        /// <summary>The tiles shown, in order.</summary>
        public List<DeckTileView> Tiles
        {
            get
            {
                var shown = new List<DeckTileView>();
                foreach (var t in _tiles) if (t.gameObject.activeSelf) shown.Add(t);
                return shown;
            }
        }

        private void Awake()
        {
            NewButton.onClick.AddListener(() => NewClicked?.Invoke());
            BackButton.onClick.AddListener(() => BackClicked?.Invoke());
            UseStarterButton.onClick.AddListener(() => UseStarterClicked?.Invoke());
            StarterSoulButton.onClick.AddListener(() => StarterSoulClicked?.Invoke());
            BotSoulButton.onClick.AddListener(() => BotSoulClicked?.Invoke());
        }

        /// <param name="inUse">the deck the next game is played with, or null for the starter deck</param>
        /// <param name="souls">the pictures of the Souls; null shows the tiles without one</param>
        /// <param name="cards">the cards of the game, to tell which belong to another Soul than a deck's; null skips that check</param>
        /// <param name="starterSoul">the Soul the starter deck is played with</param>
        /// <param name="botSoul">the Soul of the bot, or Random</param>
        public void Render(IList<SavedDeck> decks, SavedDeck inUse, Action<SavedDeck> onEdit, Action<SavedDeck> onPlay,
            SoulLibrary souls = null, CardDatabase cards = null, SoulColor starterSoul = SoulColor.Red, SoulPick botSoul = SoulPick.Random)
        {
            while (_tiles.Count < decks.Count) _tiles.Add(Instantiate(TilePrefab, Content));
            for (int i = 0; i < _tiles.Count; i++)
            {
                var tile = _tiles[i];
                if (i >= decks.Count) { tile.gameObject.SetActive(false); continue; }
                var deck = decks[i];
                tile.gameObject.SetActive(true);
                tile.transform.SetSiblingIndex(i);
                tile.Render(deck, inUse != null && inUse.id == deck.id, () => onEdit(deck), () => onPlay(deck),
                    souls != null ? souls.ArtOf(deck.Soul) : null, deck.CountOfOtherSouls(cards));
            }
            EmptyText.gameObject.SetActive(decks.Count == 0);
            // the deck in use and the Soul that goes with it: a saved deck names its own, the starter deck takes the chosen one
            var soul = inUse != null ? inUse.Soul : starterSoul;
            InUseText.text = "เด็คที่ใช้เล่นตอนนี้: " + (inUse == null ? "เด็คเริ่มต้น" : string.IsNullOrEmpty(inUse.name) ? "(ไม่มีชื่อ)" : inUse.name)
                + " · " + UiTheme.Tag(UiTheme.OfSoul(soul)) + SoulDefinition.Get(soul).Name + "</color>";
            UseStarterButton.interactable = inUse != null;
            StarterSoulButton.interactable = inUse == null;
            StarterSoulTooltip.SetText(inUse == null ? "<b>Soul ของเด็คเริ่มต้น</b>\nเลือกสีของ Soul ที่คุณใช้เล่นกับเด็คเริ่มต้น"
                : "<b>Soul ของเด็คเริ่มต้น</b>\nตอนนี้ใช้เด็คที่จัดเอง · Soul ของเด็คนั้นเปลี่ยนได้ในหน้าแก้ไขเด็ค");
            BotSoulText.text = "Soul ของบอท: " + (botSoul == SoulPick.Random ? SoulText.PickName(botSoul)
                : UiTheme.Tag(UiTheme.OfSoul((SoulColor)(int)botSoul)) + SoulText.PickName(botSoul) + "</color>");
        }

        public void SetMessage(string text, bool warn = false)
        {
            MessageText.text = text ?? "";
            MessageText.color = warn ? UiTheme.Warn : UiTheme.Muted;
        }

        public void SetFolder(string folder)
        {
            FolderText.text = "บันทึกไว้ที่ " + folder;
        }
    }
}
