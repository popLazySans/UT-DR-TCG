// TurnPanelView.cs — the bottom-right corner (the TurnPanel object of the Game scene):
// the player's D and the one button that moves the turn on. GameController decides what
// the button says: "Fight Phase" in the Act phase, "End Phase" in the Fight phase, and a
// disabled label while there is nothing to press (draw first, bot's turn, game over).
// Its colour says whether it has to be pressed: orange like any button while the player can
// still play a card, move or attack; pink once it is the only way on (nothing else left, or
// nothing to draw). Like any button it is yellow while the pointer is on it or holds it down.
using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class TurnPanelView : MonoBehaviour
    {
        [Header("D of the player")]
        public TextMeshProUGUI DText;
        public TextMeshProUGUI PipsText;

        [Header("Phase button")]
        public Button PhaseButton;
        [Tooltip("Knows when the pointer is on the button or holds it down: frame and label are yellow then")]
        public ButtonSkin PhaseSkin;
        public Image PhaseBorder;
        public TextMeshProUGUI PhaseLabel;
        public TextMeshProUGUI PhaseSubLabel;

        public event Action PhaseClicked;

        private bool _interactable;
        private Urge _urge;

        private void Awake()
        {
            PhaseButton.onClick.AddListener(() => PhaseClicked?.Invoke());
            PhaseSkin.LitChanged += Paint;
        }

        private static string Tag(Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";

        public void RenderD(int d, int maxD)
        {
            DText.text = "D " + d + "/" + maxD;
            var pips = new StringBuilder();
            for (int i = 0; i < maxD; i++) pips.Append(i < d ? Tag(UiTheme.Dt) + "■</color>" : Tag(UiTheme.LineStrong) + "□</color>");
            PipsText.text = pips.ToString();
        }

        /// <param name="label">what pressing the button does, or why it cannot be pressed</param>
        /// <param name="sub">the small line under it</param>
        /// <param name="urge">whether the press is the only way on: orange or pink frame and label</param>
        public void RenderPhase(string label, string sub, bool interactable, Urge urge = Urge.None)
        {
            PhaseLabel.text = label;
            PhaseSubLabel.text = sub;
            PhaseButton.interactable = interactable;
            _interactable = interactable;
            _urge = urge;
            Paint();
        }

        private void Paint()
        {
            Color active = PhaseSkin.Tint(UiTheme.Of(_urge));   // yellow under the pointer
            PhaseBorder.color = _interactable ? active : UiTheme.Line;
            PhaseLabel.color = _interactable ? active : UiTheme.Muted;
        }
    }
}
