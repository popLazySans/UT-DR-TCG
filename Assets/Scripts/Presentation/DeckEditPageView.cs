// DeckEditPageView.cs — the second page of the deck builder, where one deck is put together.
// Top bar: back to the deck list, the deck's name (typed in), a line that says what just
// happened, and the Delete, Save and Save-and-play buttons. Under it, left to right: the
// summary (DeckSummaryView), the card pool (CardPoolView) and the card preview over the
// deck's contents (DeckContentsView). Over all of it, while a pool card is looked at: that card
// in the middle of the screen (CardZoomView). Part of the DeckBuilder scene (the EditPage object).
// Delete, and leaving with unsaved changes, take a second press: the button's label then
// asks for it. Save is pink while there are unsaved changes.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class DeckEditPageView : MonoBehaviour
    {
        [Header("Top bar")]
        public Button BackButton;
        public TextMeshProUGUI BackLabel;
        public TMP_InputField NameInput;
        [Tooltip("What just happened, or why a click did nothing")]
        public TextMeshProUGUI MessageText;
        public Button DeleteButton;
        public TextMeshProUGUI DeleteLabel;
        public Button SaveButton;
        [Tooltip("The look of the Save button: pink while there are unsaved changes")]
        public ButtonSkin SaveSkin;
        [Tooltip("Saves the deck and starts a game with it; only while the deck is complete")]
        public Button PlayButton;

        [Header("Parts of the page")]
        public DeckSummaryView Summary;
        public CardPoolView Pool;
        public DeckContentsView Contents;
        public CardPreviewView Preview;
        [Tooltip("The card a left click on a pool card puts in the middle of the screen, with its related cards (EditPage/CardZoom). Empty: the click only shows the card in the preview. The menu UTCG > Add Card Zoom To Deck Builder makes it.")]
        [OptionalReference] public CardZoomView Zoom;

        [Header("Labels")]
        public string BackText = "« เด็คทั้งหมด";
        public string BackConfirmText = "ออกโดยไม่บันทึก";
        public string DeleteText = "ลบเด็ค";
        public string DeleteConfirmText = "ยืนยันลบ";

        public event Action BackClicked;
        public event Action DeleteClicked;
        public event Action SaveClicked;
        public event Action PlayClicked;
        /// <summary>The name in the box changed (each key typed).</summary>
        public event Action<string> NameChanged;

        private void Awake()
        {
            BackButton.onClick.AddListener(() => BackClicked?.Invoke());
            DeleteButton.onClick.AddListener(() => DeleteClicked?.Invoke());
            SaveButton.onClick.AddListener(() => SaveClicked?.Invoke());
            PlayButton.onClick.AddListener(() => PlayClicked?.Invoke());
            NameInput.onValueChanged.AddListener(text => NameChanged?.Invoke(text));
        }

        /// <summary>Puts a name into the box without raising NameChanged.</summary>
        public void SetName(string name) => NameInput.SetTextWithoutNotify(name ?? "");

        public void SetMessage(string text, bool warn = false)
        {
            MessageText.text = text ?? "";
            MessageText.color = warn ? UiTheme.Warn : UiTheme.Muted;
        }

        /// <param name="dirty">there are unsaved changes</param>
        /// <param name="complete">the deck can be played</param>
        /// <param name="confirmBack">the next press of Back leaves without saving</param>
        /// <param name="confirmDelete">the next press of Delete deletes</param>
        public void SetButtons(bool dirty, bool complete, bool confirmBack, bool confirmDelete)
        {
            SaveSkin.SetNormal(dirty ? UiTheme.Forced : UiTheme.Button);
            PlayButton.interactable = complete;
            BackLabel.text = confirmBack ? BackConfirmText : BackText;
            DeleteLabel.text = confirmDelete ? DeleteConfirmText : DeleteText;
        }
    }
}
