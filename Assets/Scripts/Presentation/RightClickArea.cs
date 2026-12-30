// RightClickArea.cs — tells when the right mouse button is clicked on this object. A Button
// only hears the left one; this sits next to the Button of a pool card in the deck builder,
// where the left button looks at the card and the right one puts it into the deck.
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UTCG.Presentation
{
    public sealed class RightClickArea : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>The right mouse button was clicked on the object.</summary>
        public event Action Clicked;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Right) Clicked?.Invoke();
        }
    }
}
