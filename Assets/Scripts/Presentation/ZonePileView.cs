// ZonePileView.cs — one pile beside the board: the Killed zone, the Actived zone or the Trap
// zone of one player (Assets/Prefabs/UI/ZonePile.prefab, used six times in the Game scene: the
// bot's beside the top rows, the player's beside the bottom rows, the two TRAP piles between the
// Killed piles). It shows how many cards the zone holds. The pointer resting on it opens a tooltip
// with that number; a click opens the zone viewer with every card of the zone (GameController), a
// second click closes it. The bot's TRAP pile only counts: its cards lie face down.
// A pile is a button: its frame is orange while the zone has cards to show, yellow under the
// pointer and grey while the zone is empty (the ButtonSkin on the same object paints it).
// The word on the pile and its colour (the side's) are the ones saved on each instance.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class ZonePileView : MonoBehaviour
    {
        [Tooltip("Which zone this pile stands for: Killed, Actived or Trap")]
        public ZoneKind Kind = ZoneKind.Killed;
        [Tooltip("Index of the player the zone belongs to: 0 = you, 1 = bot")]
        public int Player;

        [Tooltip("Pressable while the zone has a card")]
        public Button Button;
        [Tooltip("How many cards the zone holds")]
        public TextMeshProUGUI CountText;
        public TooltipTrigger Tooltip;

        /// <summary>The pile was clicked (only raised while its zone has a card).</summary>
        public event Action<ZonePileView> Clicked;

        private void Awake()
        {
            Button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        /// <param name="count">cards in the zone</param>
        /// <param name="open">the zone viewer shows this zone right now: the pile stays pressable, a click closes the viewer</param>
        /// <param name="canOpen">false for a zone whose cards may not be looked at (the traps of the other side): never pressable, the number still counts</param>
        public void Render(int count, bool open, string tooltip, bool canOpen = true)
        {
            CountText.text = count.ToString();
            CountText.color = count > 0 ? UiTheme.Text : UiTheme.Muted;
            Button.interactable = (count > 0 && canOpen) || open;
            Tooltip.SetText(tooltip);
        }
    }
}
