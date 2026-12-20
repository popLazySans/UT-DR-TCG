// HoverArea.cs — knows whether the pointer is on this object or one of its children:
// a mouse hovering over it, or a finger held on it on a touch screen.
// Views put one on anything whose card should show up in the card preview.
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UTCG.Presentation
{
    public sealed class HoverArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsInside { get; private set; }

        /// <summary>Raised when the pointer enters (true) or leaves (false).</summary>
        public event Action<bool> Changed;

        public void OnPointerEnter(PointerEventData eventData) => Set(true);
        public void OnPointerExit(PointerEventData eventData) => Set(false);
        private void OnDisable() => Set(false);

        private void Set(bool inside)
        {
            if (IsInside == inside) return;
            IsInside = inside;
            Changed?.Invoke(inside);
        }
    }
}
