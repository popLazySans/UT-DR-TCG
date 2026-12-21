// GameFeelConfig.cs — the timings and looks of the game's feedback, in one place for the
// Inspector: how long a used card, or a trap that has just taken effect, stays on show (and whether the
// player's moves meanwhile go into a queue, Queue During Show), how a target blinks
// while the pointer is on it, and the frames that tell what can be chosen. (The pictures of
// the Souls are not here any more: there are five of them now and the deck builder shows them
// too, so they are in the Soul Library asset, GameController.Souls.)
// It sits on the scene's "Game" object, next to the GameController, and UTCG > Rebuild UI In
// Scene keeps its values. The blink values are read every frame and the others at the next
// card / the next redraw, so a change made in Play mode is seen at once (and, as with any
// component, is lost when Play mode ends: note it down, or change it outside Play mode).
using UnityEngine;

namespace UTCG.Presentation
{
    public sealed class GameFeelConfig : MonoBehaviour
    {
        [Header("Card on show (before it takes effect)")]
        [Tooltip("Seconds a card the bot uses stays on show before it takes effect (0 = it takes effect at once)")]
        [Min(0f)] public float BotCardShowTime = 2f;
        [Tooltip("Seconds a card the player uses stays on show before it takes effect (0 = it takes effect at once)")]
        [Min(0f)] public float MyCardShowTime = 1.2f;
        [Tooltip("Seconds a trap that has just taken effect stays on show face up, the player's and the bot's alike (0 = it is not shown). Putting a trap down is a card like any other: Bot / My Card Show Time")]
        [Min(0f)] public float TrapShowTime = 2f;
        [Tooltip("On: while a card of the player's is on show, or a trap of either side that has just taken effect, the player goes on playing and each move goes into a queue; once the show ends the moves are done in order, each card after its own whole show (the phase button too: the bot's turn begins once the queue is empty). The bot waits for a trap on show before its next move. Off: the player's next move ends the show at once (the card takes effect first), and the game goes on under a trap on show.")]
        public bool QueueDuringShow = true;

        [Header("Target blink (only the target under the pointer)")]
        [Tooltip("Seconds the target takes to turn white")]
        [Min(0f)] public float BlinkFadeIn = 0.3f;
        [Tooltip("Seconds it stays white")]
        [Min(0f)] public float BlinkHold = 0.1f;
        [Tooltip("Seconds it takes to fade back to the plain tile")]
        [Min(0f)] public float BlinkFadeOut = 0.5f;
        [Tooltip("Seconds the tile stays plain before the next blink, while the pointer is still on it")]
        [Min(0f)] public float BlinkRest = 0.2f;
        [Tooltip("How white the whole tile turns at the top of a blink (1 = nothing shows through, 0 = no blink)")]
        [Range(0f, 1f)] public float BlinkWhite = 0.85f;
        [Tooltip("The colour the tile turns")]
        public Color BlinkColor = Color.white;

        [Header("Frames while a target is being chosen")]
        [Tooltip("Frame of a target that can be chosen (a card's target, an attack target), and of the target of the card on show")]
        public Color ChoiceFrame = new Color(1f, 1f, 0f, 1f);                   // the base yellow, #FFFF00
        [Tooltip("Frame of every other cell while a target is being chosen")]
        public Color NoChoiceFrame = new Color(155f / 255f, 155f / 255f, 176f / 255f, 0.35f);   // the muted grey #9B9BB0, faint
        [Tooltip("Thickness of that faint frame, in canvas units (keep it even: the UI sits on a 2-unit grid)")]
        [Min(0f)] public float NoChoiceFrameWidth = 2f;

        /// <summary>Seconds of one whole blink: white, held, back, rest.</summary>
        public float BlinkCycle => BlinkFadeIn + BlinkHold + BlinkFadeOut + BlinkRest;
    }
}
