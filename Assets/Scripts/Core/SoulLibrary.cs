// SoulLibrary.cs — the pictures of the five Souls (Assets/Souls/Soul Library.asset).
// A Soul is not a card, so its picture is not on a card asset: it is set here, one sprite per
// colour, in the Inspector. The Game scene (GameController.Souls) and the deck builder
// (DeckBuilderController.Souls) both hold a reference to this asset and ask it for the picture
// of a colour. Nothing looks a picture up by file name: what is shown is what is assigned here.
// A colour without a picture is allowed: that Soul is shown without one.
using System.Collections.Generic;
using UnityEngine;

namespace UTCG.Core
{
    [CreateAssetMenu(fileName = "Soul Library", menuName = "UTCG/Soul Library", order = 2)]
    public sealed class SoulLibrary : ScriptableObject
    {
        [Tooltip("Picture of the red Soul: on its board cell, on its card in the preview, on the Soul bar and in the deck builder")]
        public Sprite red;
        [Tooltip("Picture of the yellow Soul")]
        public Sprite yellow;
        [Tooltip("Picture of the purple Soul")]
        public Sprite purple;
        [Tooltip("Picture of the green Soul")]
        public Sprite green;
        [Tooltip("Picture of the cyan (blue) Soul")]
        public Sprite cyan;

        /// <summary>The picture of the Soul of this colour; null when none is assigned.</summary>
        public Sprite ArtOf(SoulColor color)
        {
            switch (color)
            {
                case SoulColor.Yellow: return yellow;
                case SoulColor.Purple: return purple;
                case SoulColor.Green: return green;
                case SoulColor.Cyan: return cyan;
                default: return red;
            }
        }

        public void SetArt(SoulColor color, Sprite art)
        {
            switch (color)
            {
                case SoulColor.Yellow: yellow = art; break;
                case SoulColor.Purple: purple = art; break;
                case SoulColor.Green: green = art; break;
                case SoulColor.Cyan: cyan = art; break;
                default: red = art; break;
            }
        }

        /// <summary>The colours that have no picture yet, in the order of SoulColor.</summary>
        public List<SoulColor> WithoutArt()
        {
            var missing = new List<SoulColor>();
            foreach (var def in SoulDefinition.All)
                if (ArtOf(def.Color) == null) missing.Add(def.Color);
            return missing;
        }
    }
}
