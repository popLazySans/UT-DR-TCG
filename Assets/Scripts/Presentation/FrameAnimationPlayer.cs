// FrameAnimationPlayer.cs — plays a Frame Animation asset (a sprite sheet with a time per
// frame) on the UI Image of its object, by changing Image.sprite when a frame's time is up.
// CardArt adds it where a card with a sprite sheet is shown; it is not placed by hand.
//
// A looping animation reads one clock for the whole game (CardArt.Now), so every copy of a
// card moves in step and redrawing a view does not start the picture again. An animation
// that does not loop starts when it is put on the Image and stays on its last frame.
// The time is unscaled: the pictures keep moving while the game waits.
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class FrameAnimationPlayer : MonoBehaviour
    {
        private Image _image;
        private FrameAnimation _animation;
        private Sprite _still;
        private float _start;

        /// <summary>The animation being played; null while the Image shows a still picture.</summary>
        public FrameAnimation Animation => _animation;

        /// <param name="animation">what to play; null shows `still` and stops</param>
        /// <param name="still">shown without an animation, and for a frame that has no sprite</param>
        public void Play(FrameAnimation animation, Sprite still)
        {
            if (_image == null) _image = GetComponent<Image>();
            if (animation != _animation) { _animation = animation; _start = CardArt.Now; }
            _still = still;
            enabled = animation != null;
            Apply();
        }

        private void Update()
        {
            Apply();
        }

        private void Apply()
        {
            Sprite sprite = null;
            if (_animation != null) sprite = _animation.SpriteAt(_animation.loop ? CardArt.Now : CardArt.Now - _start);
            if (sprite == null) sprite = _still;
            if (_image.sprite != sprite) _image.sprite = sprite;
        }
    }
}
