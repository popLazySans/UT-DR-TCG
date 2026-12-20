// TooltipTrigger.cs — shows Text in the scene's tooltip while the pointer rests on this
// object (mouse held over it, or a finger held on it). The text may use TextMeshPro rich
// text; views replace it at runtime with what the object currently stands for.
using UnityEngine;
using UnityEngine.EventSystems;

namespace UTCG.Presentation
{
    public sealed class TooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [TextArea(2, 8)] public string Text;

        private bool _inside;

        /// <summary>Replaces the text; a tooltip that is open for this object follows.</summary>
        public void SetText(string text)
        {
            if (Text == text) return;
            Text = text;
            if (_inside && TooltipView.Current != null) TooltipView.Current.Show((RectTransform)transform, Text);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _inside = true;
            if (TooltipView.Current != null) TooltipView.Current.Show((RectTransform)transform, Text);
        }

        public void OnPointerExit(PointerEventData eventData) => Leave();
        private void OnDisable() => Leave();

        private void Leave()
        {
            if (!_inside) return;
            _inside = false;
            if (TooltipView.Current != null) TooltipView.Current.Hide((RectTransform)transform);
        }
    }
}
