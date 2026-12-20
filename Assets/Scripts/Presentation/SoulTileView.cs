// SoulTileView.cs — one Soul on the "choose a Soul" page of the deck builder: its picture,
// its name, what its skill costs and does, and the button that picks it. The five tiles are
// part of the DeckBuilder scene (SoulPage/Tiles); each one knows its colour (Colour) and
// writes its texts from SoulDefinition / SoulText, so a rebalanced Soul shows its new numbers.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class SoulTileView : MonoBehaviour
    {
        [Tooltip("The Soul this tile stands for")]
        public SoulColor Colour;

        [Tooltip("Frame of the tile: in the Soul's colour on the one that is the current choice")]
        public Image Border;
        [Tooltip("Shows the picture of this colour from the Soul Library")]
        public Image ArtImage;
        public TextMeshProUGUI NameText;
        [Tooltip("What the skill costs")]
        public TextMeshProUGUI CostText;
        [Tooltip("What the skill does: in one line, then in full")]
        public TextMeshProUGUI SkillText;
        public Button PickButton;
        [Tooltip("Shown on the Soul that is the current choice")]
        public GameObject CurrentRoot;

        /// <summary>The button of this tile was pressed.</summary>
        public event Action<SoulColor> Picked;

        /// <summary>Is this the Soul marked as the current choice?</summary>
        public bool IsCurrent => CurrentRoot.activeSelf;

        private bool _init;

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            PickButton.onClick.AddListener(() => Picked?.Invoke(Colour));
        }

        /// <param name="art">the picture of this colour; null shows none</param>
        /// <param name="current">this Soul is what is chosen right now</param>
        public void Render(Sprite art, bool current)
        {
            Init();
            var def = SoulDefinition.Get(Colour);
            Color tint = UiTheme.OfSoul(Colour);
            ArtImage.sprite = art;
            ArtImage.enabled = art != null;
            NameText.text = def.Name;
            NameText.color = tint;
            CostText.text = "ค่าใช้: " + def.CostText;
            SkillText.text = SkillLines(Colour);
            CurrentRoot.SetActive(current);
            Border.color = current ? tint : UiTheme.LineStrong;
        }

        /// <summary>The skill in one line (SoulDefinition.Skill), and under it, dimmer, what it does in full.</summary>
        public static string SkillLines(SoulColor colour)
        {
            return SoulDefinition.Get(colour).Skill + "\n" + UiTheme.Tag(UiTheme.Muted) + SoulText.Detail(colour) + "</color>";
        }
    }
}
