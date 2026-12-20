// FrameAnimation.cs — a picture that moves, as a ScriptableObject asset: a list of sprites,
// each shown for its own time, the way a GIF stores it.
//
// Made from a .gif file by UTCG > GIF to Sprite Sheet (Assets/Editor/UtcgGifToSpriteSheet.cs),
// or by hand (Create > UTCG > Frame Animation) from sprites drawn elsewhere.
// A card takes one as its picture (CardDefinition.artAnimation, "Art Animation" in the card's
// Inspector) and the game plays it wherever that card is shown: CardArt and
// FrameAnimationPlayer in Scripts/Presentation. This file is the data only.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UTCG.Core
{
    [CreateAssetMenu(fileName = "New Frame Animation", menuName = "UTCG/Frame Animation", order = 3)]
    public sealed class FrameAnimation : ScriptableObject
    {
        [Serializable]
        public struct Frame
        {
            public Sprite sprite;
            [Tooltip("How long this frame stays on screen, in seconds")]
            [Min(0f)] public float seconds;
        }

        [Tooltip("The pictures in the order they are shown, each with its own time")]
        public List<Frame> frames = new List<Frame>();
        [Tooltip("On: after the last frame it starts again. Off: it stops on the last frame.")]
        public bool loop = true;

        public int FrameCount => frames.Count;

        /// <summary>Time of one pass through every frame, in seconds.</summary>
        public float TotalSeconds
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < frames.Count; i++) total += Mathf.Max(0f, frames[i].seconds);
                return total;
            }
        }

        /// <summary>
        /// Which frame is on screen <paramref name="time"/> seconds after the animation started.
        /// -1 when there is no frame. Past the end: starts again when <see cref="loop"/> is on,
        /// otherwise stays on the last frame.
        /// </summary>
        public int FrameIndexAt(float time)
        {
            int count = frames.Count;
            if (count == 0) return -1;
            float total = TotalSeconds;
            if (total <= 0f || time <= 0f) return 0;
            if (time >= total)
            {
                if (!loop) return count - 1;
                time %= total;
            }
            float end = 0f;
            for (int i = 0; i < count; i++)
            {
                end += Mathf.Max(0f, frames[i].seconds);
                if (time < end) return i;
            }
            return count - 1;
        }

        /// <summary>The sprite on screen at that time; null when there is no frame.</summary>
        public Sprite SpriteAt(float time)
        {
            int i = FrameIndexAt(time);
            return i < 0 ? null : frames[i].sprite;
        }
    }
}
