// UiFrame.cs — a rectangle outline made of four thin bars (top, bottom, left, right).
// Used for the cell highlights and the card border. The bars are ordinary child
// Images laid out in the prefab; this component only recolours them, sets their
// thickness and shows/hides the whole outline.
using UnityEngine;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class UiFrame : MonoBehaviour
    {
        public Image Top;
        public Image Bottom;
        public Image Left;
        public Image Right;

        public void Set(Color color, float width, bool visible)
        {
            gameObject.SetActive(visible);
            if (!visible) return;
            Top.color = color; Bottom.color = color; Left.color = color; Right.color = color;
            Top.rectTransform.offsetMin = new Vector2(0, -width);
            Bottom.rectTransform.offsetMax = new Vector2(0, width);
            Left.rectTransform.offsetMax = new Vector2(width, 0);
            Right.rectTransform.offsetMin = new Vector2(-width, 0);
        }
    }
}
