// DeckSummaryView.cs — the left column of the deck builder's edit page: the Soul the deck is
// played with (and the button that changes it), the main deck's
// count against the 30 it needs (with a bar), how many of those are Monster and Action
// cards, the D gauge of the Monster cards, the counts of the other parts (field, boss; the
// items line of older scenes is hidden, no deck holds items) and what the deck still lacks.
// Part of the DeckBuilder scene (EditPage/Summary).
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class DeckSummaryView : MonoBehaviour
    {
        [Header("The deck's Soul")]
        [Tooltip("Shows the picture of the deck's Soul (from the Soul Library)")]
        public Image SoulImage;
        [Tooltip("\"Soul สีแดง\", in the Soul's colour")]
        public TextMeshProUGUI SoulNameText;
        [Tooltip("On the name: says what the Soul's skill does")]
        public TooltipTrigger SoulTooltip;
        [Tooltip("Opens the Soul page to give the deck another Soul")]
        public Button SoulButton;

        /// <summary>The button that changes the deck's Soul was pressed.</summary>
        public event Action SoulClicked;

        [Header("Main deck")]
        [Tooltip("\"12/30\"")]
        public TextMeshProUGUI MainCountText;
        [Tooltip("The filled part of the bar under the count; a child of the bar's track, hung on its left edge")]
        public RectTransform MainBarFill;
        public TextMeshProUGUI MonsterText;
        public TextMeshProUGUI ActionText;

        [Header("Monster cards by D")]
        public CostGaugeView Gauge;

        [Header("The other parts")]
        public TextMeshProUGUI ItemText;
        public TextMeshProUGUI FieldText;
        public TextMeshProUGUI BossText;

        [Tooltip("Ready to play, or what is missing")]
        public TextMeshProUGUI StatusText;

        public int MonsterCount { get; private set; }
        public int ActionCount { get; private set; }
        /// <summary>Copies of cards the Card Library does not have (in any part).</summary>
        public int UnknownCount { get; private set; }
        /// <summary>Copies of cards that belong to another Soul than the deck's (left over after its Soul was changed).</summary>
        public int OtherSoulCount { get; private set; }

        private readonly int[] _byCost = new int[CostGaugeView.Columns];

        private void Awake()
        {
            SoulButton.onClick.AddListener(() => SoulClicked?.Invoke());
        }

        /// <param name="soulArt">the picture of the deck's Soul; null shows none</param>
        public void Render(SavedDeck deck, CardDatabase cards, Sprite soulArt = null)
        {
            SoulImage.sprite = soulArt;
            SoulImage.enabled = soulArt != null;
            SoulNameText.text = SoulDefinition.Get(deck.Soul).Name;
            SoulNameText.color = UiTheme.OfSoul(deck.Soul);
            SoulTooltip.SetText(SoulText.Tooltip(deck.Soul));
            OtherSoulCount = deck.CountOfOtherSouls(cards);

            int main = deck.Count(DeckSection.Main);
            MainCountText.text = main + "/" + DeckList.MainSize;
            MainCountText.color = DeckText.CountColour(main, DeckList.MainSize);
            SetBar(Mathf.Clamp01(main / (float)DeckList.MainSize), DeckText.CountColour(main, DeckList.MainSize));

            int monsters = 0, actions = 0, unknown = 0;
            System.Array.Clear(_byCost, 0, _byCost.Length);
            foreach (var section in SavedDeck.Sections)
            {
                foreach (var e in deck.Entries(section))
                {
                    if (e.count <= 0) continue;
                    if (!cards.TryGet(e.cid, out var card)) { unknown += e.count; continue; }
                    if (card.cardType == CardType.Monster)
                    {
                        monsters += e.count;
                        _byCost[CostGaugeView.ColumnOf(card.Cost)] += e.count;
                    }
                    else if (card.cardType == CardType.Action) actions += e.count;
                }
            }
            MonsterCount = monsters; ActionCount = actions; UnknownCount = unknown;
            MonsterText.text = "Monster " + monsters + " ใบ";
            ActionText.text = "Action " + actions + " ใบ";
            Gauge.Render(_byCost);

            if (ItemText != null) ItemText.gameObject.SetActive(false);   // items are bought in the shop: no part of a deck
            SetPart(FieldText, deck, DeckSection.Field);
            SetPart(BossText, deck, DeckSection.Boss);

            string missing = DeckText.Missing(deck);
            if (OtherSoulCount > 0)
            {
                StatusText.text = "มีการ์ดของ Soul สีอื่น " + OtherSoulCount + " ใบ · เอาออกก่อนจึงจะเล่นได้";
                StatusText.color = UiTheme.Warn;
            }
            else if (unknown > 0)
            {
                StatusText.text = "มีการ์ดที่ไม่อยู่ใน Card Library " + unknown + " ใบ · เอาออกก่อนจึงจะเล่นได้";
                StatusText.color = UiTheme.Warn;
            }
            else if (missing.Length == 0)
            {
                StatusText.text = "ครบแล้ว · เล่นด้วยเด็คนี้ได้";
                StatusText.color = UiTheme.Good;
            }
            else
            {
                StatusText.text = missing;
                StatusText.color = UiTheme.Muted;
            }
        }

        private static void SetPart(TextMeshProUGUI text, SavedDeck deck, DeckSection section)
        {
            text.text = DeckText.PartCount(deck, section);
            text.color = DeckText.CountColour(deck, section);
        }

        // the fill is hung on the left edge of its track; its width is a whole, even number of units
        private void SetBar(float fraction, Color colour)
        {
            var track = MainBarFill.parent as RectTransform;
            float width = track != null ? track.rect.width : 0f;
            if (width <= 0f && track != null)   // the layout has not run yet: the width it will give
            {
                var layout = track.GetComponent<LayoutElement>();
                if (layout != null) width = layout.preferredWidth;
            }
            MainBarFill.anchorMin = new Vector2(0f, 0f);
            MainBarFill.anchorMax = new Vector2(0f, 1f);
            MainBarFill.pivot = new Vector2(0f, 0.5f);
            MainBarFill.anchoredPosition = Vector2.zero;
            MainBarFill.sizeDelta = new Vector2(Mathf.Round(fraction * width * 0.5f) * 2f, 0f);
            var image = MainBarFill.GetComponent<Graphic>();
            if (image != null) image.color = colour;
        }
    }
}
