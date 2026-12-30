// ItemMenuLine.cs — one line of the item menu (ItemMenuView) or of the shop (ShopView): an item
// of the list, or one of the words at the bottom (ใช้, ข้อมูล, ทิ้ง, ซื้อ). It is words only, as in
// the menus of the games this is a fan work of: a red heart in front of the line the cursor is
// on, the name, and on the right of an item of the shop its price (or who bought it). The views paint
// it; this only holds the parts and passes the click on.
using System;
using NameFit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class ItemMenuLine : MonoBehaviour
    {
        public Button Button;
        [Tooltip("Knows whether the pointer is on the line: the heart then moves to it")]
        public HoverArea Hover;
        [Tooltip("The red heart in front of the line; shown on the one line the cursor is on")]
        public TextMeshProUGUI Heart;
        public TextMeshProUGUI Label;
        [Tooltip("On the right of an item: its price in the shop (4 G, or บอทซื้อ / คุณซื้อ once sold); empty in the item menu; the words at the bottom have none")]
        [OptionalReference] public TextMeshProUGUI Count;

        public event Action Clicked;

        private bool _init;

        private void Awake() => Init();

        public void Init()
        {
            if (_init) return;
            _init = true;
            // an item line is one line high and shares its width with the price: a name that is too long
            // gets a smaller font (the Name Fit Text package), not three dots
            if (Count != null) NameFitText.Fit(Label, breakAtSpaces: false);
            Button.onClick.AddListener(() => Clicked?.Invoke());
        }

        public bool IsHovered => Hover != null && Hover.IsInside && Button.IsInteractable();

        /// <param name="colour">colour of the name and the count</param>
        /// <param name="cursor">the heart is in front of this line</param>
        public void Set(string label, string count, Color colour, bool cursor, bool clickable = true)
        {
            Label.text = label;
            Label.color = colour;
            if (Count != null)
            {
                Count.text = count ?? "";
                Count.color = colour;
            }
            Heart.enabled = cursor;
            Button.interactable = clickable;
        }

        /// <summary>Moves the heart to this line or away from it, nothing else.</summary>
        public void SetCursor(bool cursor) => Heart.enabled = cursor;

        public void SetColour(Color colour)
        {
            Label.color = colour;
            if (Count != null) Count.color = colour;
        }
    }
}
