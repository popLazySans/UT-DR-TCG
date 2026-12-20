// CardArt.cs — puts the picture of a card on a UI Image, whichever kind the card has:
//   - a sprite sheet (CardDefinition.artAnimation, a Frame Animation asset): the picture moves;
//   - a still picture (CardDefinition.art): the picture stands still;
//   - neither: the Image is switched off.
// Every view that draws a card's picture goes through here (hand card, unit tile, the big
// card face, the Field card, the boss block), so a card looks the same wherever it is shown.
// The frames are played by a FrameAnimationPlayer, added to the Image's object the first
// time a moving picture is shown on it; nothing has to be added to the scene or the prefabs.
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public static class CardArt
    {
        /// <summary>The clock every looping picture reads: copies of one card move in step.</summary>
        public static float Now => Time.unscaledTime;

        /// <summary>The picture of the card at this moment: the current frame of its sprite sheet, or its still picture; null without either.</summary>
        public static Sprite SpriteNow(CardDefinition card)
        {
            if (card == null) return null;
            // read the way a FrameAnimationPlayer does for a looping sheet; one that plays once has its own start
            var frame = card.HasArtAnimation ? card.artAnimation.SpriteAt(Now) : null;
            return frame != null ? frame : card.StillArt;
        }

        /// <summary>Shows the card's picture on the Image: moving when the card has a sprite sheet, still otherwise. Returns whether there is a picture.</summary>
        public static bool Show(Image image, CardDefinition card)
        {
            return card == null ? Show(image, null, null) : Show(image, card.StillArt, card.HasArtAnimation ? card.artAnimation : null);
        }

        /// <summary>
        /// Shows a picture on the Image: the frames of `animation` when there are some, else `still`;
        /// the Image is switched off when there is nothing to show. Returns whether there is a picture.
        /// Also the way to show a plain sprite on an Image that showed a moving one before.
        /// </summary>
        public static bool Show(Image image, Sprite still, FrameAnimation animation = null)
        {
            bool moves = animation != null && animation.FrameCount > 0;
            var player = image.GetComponent<FrameAnimationPlayer>();
            if (player == null && moves) player = image.gameObject.AddComponent<FrameAnimationPlayer>();
            if (player != null) player.Play(moves ? animation : null, still);
            else image.sprite = still;
            image.enabled = image.sprite != null;
            return image.enabled;
        }
    }
}
