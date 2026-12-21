// CardFaceView.cs — a card in full: cost, name, art, type, effect text with the card
// description under it, and ATK / HP beside the cost. A card with keywords (CardKeyword.cs)
// names them in front of its effect text, "Famous, Killed: ..." (KeywordText.CardText); what a
// keyword means is not said on the card. The Game scene has two of them:
// the one of the card preview (CardPreviewView) and the one of the card that is being
// used (PlayedCardView).
// The name of a card only one Soul can use (a heart card) is in that Soul's colour, that of
// every other card white (UiTheme.NameOf).
// Everything shown comes from the card's asset (CardDefinition); a Soul is not a card:
// its picture comes from the Soul Library (passed in by the caller), its name, its frame
// colour and the text of its skill from its colour (SoulDefinition, SoulText).
using NameFit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class CardFaceView : MonoBehaviour
    {
        [Tooltip("Frame of the card: its colour says the card type")]
        public Image Border;
        public GameObject CostRoot;
        public TextMeshProUGUI CostText;
        public TextMeshProUGUI NameText;
        [Tooltip("Shows the Art sprite of the card asset, or for a Soul the picture of its colour")]
        public Image ArtImage;
        public TextMeshProUGUI TypeText;
        [Tooltip("The Effect text of the card asset")]
        public TextMeshProUGUI RulesText;
        [Tooltip("The Card Description of the card asset; hidden while the card has none")]
        public TextMeshProUGUI DescriptionText;

        [Header("Stats row (unit cards only)")]
        public GameObject StatsRoot;
        public GameObject AtkRoot;
        public TextMeshProUGUI AtkText;
        public TextMeshProUGUI HpText;

        [Tooltip("Effect text of a card that has none")]
        public string NoEffectText = "ไม่มีเอฟเฟกต์พิเศษ";

        /// <summary>A card as printed. `note` is added to the type line ("in your hand", ...).</summary>
        public void ShowCard(CardDefinition card, string note = null)
        {
            Show(card, card.Keywords, card.atk, card.hp, card.hp, note, null);
        }

        /// <summary>
        /// An item of the bag (Rules.ItemShop): the card as printed but without its picture.
        /// Items are words, a name and what it does, as in the menus of the games this is a fan work of.
        /// </summary>
        public void ShowItem(CardDefinition card, string note = null)
        {
            ShowCard(card, note);
            SetArt(null);
        }

        /// <summary>A unit on the board: its card with the unit's current ATK and HP.</summary>
        /// <param name="status">the temporary states of the unit in words (SoulText.StatusLine), or null</param>
        /// <param name="atk">the ATK the unit attacks with right now (GameEngine.EffectiveAtk); null = the ATK of its card</param>
        /// <param name="cannotAttack">its card does not let it attack right now: the ATK is grey</param>
        public void ShowUnit(CardDefinition card, Unit unit, string note = null, string status = null, int? atk = null, bool cannotAttack = false)
        {
            Show(card, unit.Keywords, atk ?? unit.Atk, unit.Hp, unit.MaxHp, note, status);
            AtkText.color = UiTheme.AtkColor(atk ?? unit.Atk, unit.Atk, cannotAttack);
        }

        /// <summary>
        /// A card that lies face down (a trap of the other side): no cost, no picture, no numbers,
        /// only what is known about it.
        /// </summary>
        /// <param name="name">what stands for its name ("กับดัก")</param>
        /// <param name="type">its type line</param>
        public void ShowHidden(string name, string type, string text)
        {
            Border.color = UiTheme.LineStrong;
            CostRoot.SetActive(false);
            NameText.text = name;
            NameText.color = UiTheme.Text;   // white: the colour of a heart card's name would tell what the card is
            SetArt(null);
            TypeText.text = type;
            RulesText.text = text; RulesText.color = UiTheme.Muted;
            SetDescription(null);
            StatsRoot.SetActive(false);
        }

        /// <summary>
        /// A Soul on the board: the name, the frame colour and the skill of its colour.
        /// `art` is its picture (from the Soul Library); null leaves the frame empty.
        /// </summary>
        /// <param name="status">the temporary states of the Soul in words (SoulText.StatusLine), or null</param>
        public void ShowSoul(Unit soul, Sprite art, string note = null, string status = null)
        {
            Border.color = UiTheme.OfSoul(soul.SoulColor);
            CostRoot.SetActive(false);
            NameText.text = SoulDefinition.Get(soul.SoulColor).Name;
            NameText.color = UiTheme.Text;   // its frame has its colour already
            SetArt(art);
            TypeText.text = WithNote("Soul", note);
            RulesText.text = WithStatus(SoulText.CardText(soul.SoulColor), status); RulesText.color = UiTheme.Text;
            SetDescription(null);
            StatsRoot.SetActive(true);
            AtkRoot.SetActive(false);
            SetHp(soul.Hp, soul.MaxHp);
        }

        // the states a Soul skill left on the unit, as a line of their own under the effect
        // a card only one Soul can use says so first, in that Soul's colour
        private static string TribeLine(CardDefinition card)
        {
            if (card.tribe == CardTribe.None) return "";
            var soul = SoulDefinition.ColorOf(card.tribe);
            return UiTheme.Tag(UiTheme.OfSoul(soul)) + "เฉพาะ " + SoulDefinition.Get(soul).Name + "</color>\n";
        }

        private static string WithStatus(string text, string status)
        {
            if (string.IsNullOrEmpty(status)) return text;
            return text + "\n" + UiTheme.Tag(UiTheme.Warn) + status + "</color>";
        }

        private void Awake()
        {
            NameFitText.Fit(NameText);   // a long word gets a smaller font instead of being cut in two (the Name Fit Text package)
        }

        /// <param name="keywords">the keywords shown: those of the card, or those the unit was summoned with</param>
        private void Show(CardDefinition card, CardKeyword keywords, int atk, int hp, int maxHp, string note, string status)
        {
            Border.color = BorderOf(card.cardType);
            CostRoot.SetActive(card.HasCost);
            CostText.text = "D " + card.Cost;
            NameText.text = card.cardName;
            NameText.color = UiTheme.NameOf(card);   // a card of one Soul only: its name in that Soul's colour
            CardArt.Show(ArtImage, card);   // a card without art leaves the frame empty
            TypeText.text = WithNote(card.cardType.ToString(), note);
            // the keywords by name in front of the effect; a card that has some is not "without effect", whatever its text
            string lines = KeywordText.CardText(keywords, card.effect);
            bool hasText = lines.Length > 0;
            RulesText.text = WithStatus(TribeLine(card) + (hasText ? lines : NoEffectText), status);
            RulesText.color = hasText ? UiTheme.Text : UiTheme.Muted;
            SetDescription(card.cardDescription);
            StatsRoot.SetActive(card.IsUnitCard);
            AtkRoot.SetActive(true);
            AtkText.text = "⚔ " + atk;
            AtkText.color = UiTheme.AtkColor(atk, atk);
            SetHp(hp, maxHp);
        }

        // a still picture (a Soul's, or none: the frame stays empty); a card's own picture goes through CardArt.Show(ArtImage, card)
        private void SetArt(Sprite art)
        {
            CardArt.Show(ArtImage, art);
        }

        // the card description under the effect text; hidden for a card that has none
        private void SetDescription(string description)
        {
            bool has = !string.IsNullOrEmpty(description);
            DescriptionText.gameObject.SetActive(has);
            DescriptionText.text = has ? description : "";
        }

        private void SetHp(int hp, int maxHp)
        {
            HpText.text = "♥ " + hp;
            HpText.color = hp < maxHp ? UiTheme.Soul : UiTheme.Good;
        }

        private static string WithNote(string type, string note)
        {
            return string.IsNullOrEmpty(note) ? type : type + " · " + note;
        }

        private static Color BorderOf(CardType type)
        {
            switch (type)
            {
                case CardType.Action: return UiTheme.ActionBorder;
                case CardType.Item: return UiTheme.ItemBorder;
                case CardType.Boss: return UiTheme.Dt;
                case CardType.Field: return UiTheme.Text;
                default: return UiTheme.LineStrong;
            }
        }
    }
}
