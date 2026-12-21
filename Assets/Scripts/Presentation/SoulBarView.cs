// SoulBarView.cs — the bar over the player's D (the SoulBar object of the Game scene): the
// picture of the player's Soul, what its skill costs, and one or two buttons that use it.
// What the buttons say depends on the colour of the Soul, so GameController sets their labels
// each time it draws the game: "เดิน" for red, "ยิง" and "เดิน" for yellow, "ใช้สกิล" for purple
// (then "ยืนยัน" and "ยกเลิก" while the skill is being put together), "ตั้งโล่" for green,
// "จั่วเด็ค" for cyan ("จั่วไอเทม" beside it only while the shop, Rules.ItemShop, is off:
// the items are not drawn with it). A button that cannot be pressed right now is grey, and
// its tooltip says why. Each button is as wide as its label.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class SoulBarView : MonoBehaviour
    {
        public const int ButtonCount = 2;

        [Header("The Soul")]
        [Tooltip("Shows the picture of the player's Soul (from the Soul Library)")]
        public Image ArtImage;
        [Tooltip("What the skill costs, or that it has been used this turn")]
        public TextMeshProUGUI CostText;
        [Tooltip("On the picture and the cost: says what the skill does")]
        public TooltipTrigger InfoTooltip;

        [Header("Skill buttons, left to right")]
        public Button[] Buttons = new Button[ButtonCount];
        public TextMeshProUGUI[] Labels = new TextMeshProUGUI[ButtonCount];
        [Tooltip("The layout element of each button: its width follows the label")]
        public LayoutElement[] Layouts = new LayoutElement[ButtonCount];
        [Tooltip("Says what the button does, or why it cannot be pressed")]
        public TooltipTrigger[] Tooltips = new TooltipTrigger[ButtonCount];

        [Tooltip("Room left and right of a label inside its button, both sides together, in canvas units (keep it even)")]
        public float ButtonPadding = 28f;

        /// <summary>A skill button was pressed: its index, 0 = the left one.</summary>
        public event Action<int> Clicked;

        private bool _init;

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            for (int i = 0; i < Buttons.Length; i++)
            {
                int index = i;
                Buttons[i].onClick.AddListener(() => Clicked?.Invoke(index));
            }
        }

        /// <param name="art">picture of the Soul; null shows none</param>
        /// <param name="cost">"ฟรี", "1 D", ... or "ใช้แล้ว"</param>
        public void RenderInfo(Sprite art, string cost, Color costColor, string tooltip)
        {
            Init();
            ArtImage.sprite = art;
            ArtImage.enabled = art != null;
            CostText.text = cost ?? "";
            CostText.color = costColor;
            InfoTooltip.SetText(tooltip ?? "");
        }

        /// <summary>One of the two buttons. A null label hides it.</summary>
        /// <param name="tooltip">what it does, or why it cannot be pressed</param>
        public void RenderButton(int index, string label, bool canPress, string tooltip = null)
        {
            Init();
            var button = Buttons[index];
            bool shown = !string.IsNullOrEmpty(label);
            if (button.gameObject.activeSelf != shown) button.gameObject.SetActive(shown);
            if (!shown) return;
            button.interactable = canPress;
            Tooltips[index].SetText(tooltip ?? "");
            var text = Labels[index];
            if (text.text == label) return;
            text.text = label;
            // as wide as the label, on whole even canvas units so the centred pixel text stays on the grid
            float width = Mathf.Ceil(text.GetPreferredValues(label).x * 0.5f - 0.01f) * 2f + ButtonPadding;
            Layouts[index].minWidth = width;
            Layouts[index].preferredWidth = width;
        }

        /// <summary>Is the button there and can it be pressed?</summary>
        public bool CanPress(int index) => Buttons[index].gameObject.activeSelf && Buttons[index].interactable;
        public string LabelOf(int index) => Buttons[index].gameObject.activeSelf ? Labels[index].text : null;
    }
}
