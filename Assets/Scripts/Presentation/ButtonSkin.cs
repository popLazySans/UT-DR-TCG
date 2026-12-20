// ButtonSkin.cs — how a button of the UI answers the pointer: the graphics listed here (the
// frame and the label of an ordinary button) change colour while the pointer is on the button
// or holds it down, and go back when it leaves. While the button cannot be pressed (not
// interactable) they are grey instead of orange. The backgrounds of the UI are black, so the
// tint a uGUI Button puts on its fill would not show; this is the feedback instead.
// Sits on the object that has the Button. The resting colour is also what the scene has saved.
// A button whose resting colour changes with the game (the phase button, a deck, the boss card)
// lists no graphics here: its view paints it, takes the colour from Tint() and paints again on
// LitChanged.
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UTCG.Presentation
{
    public sealed class ButtonSkin : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("The button this is the look of: it lights up only while the button can be pressed")]
        public Selectable Button;
        [Tooltip("What changes colour")]
        public Graphic[] Graphics = new Graphic[0];
        [Tooltip("Colour at rest")]
        public Color Normal = new Color32(0xFF, 0x7F, 0x27, 0xFF);
        [Tooltip("Colour while the pointer is on the button or holds it down")]
        public Color Lit = new Color32(0xFF, 0xFF, 0x00, 0xFF);
        [Tooltip("Colour while the button cannot be pressed (not interactable): grey, not orange")]
        public Color Disabled = new Color32(0x6C, 0x6C, 0x86, 0xFF);

        /// <summary>Is the button shown in its Lit colour right now?</summary>
        public bool IsLit { get; private set; }

        /// <summary>Raised when IsLit changes while the button is in use (not when it is switched off).</summary>
        public event Action LitChanged;

        /// <summary>The colour to paint with right now: Lit while the button is lit, otherwise the resting colour given.</summary>
        public Color Tint(Color resting) => IsLit ? Lit : resting;

        /// <summary>
        /// Gives the button another resting colour and paints it at once (unless it is lit right now,
        /// then it takes the colour when the pointer leaves): a filter button that is the chosen one,
        /// a Save button that has to be pressed.
        /// </summary>
        public void SetNormal(Color normal)
        {
            Normal = normal;
            if (IsLit || !_interactable) return;
            foreach (var g in Graphics)
                if (g != null) g.color = normal;
        }

        private bool _inside, _held;
        private bool _interactable = true;

        private void OnEnable() { _inside = false; _held = false; Apply(true, false); }
        // no LitChanged here: on the way out of a scene the listeners' graphics may be gone already
        private void OnDisable() { _inside = false; _held = false; Apply(true, false); }

        public void OnPointerEnter(PointerEventData eventData) { _inside = true; Apply(false); }
        public void OnPointerExit(PointerEventData eventData) { _inside = false; Apply(false); }
        public void OnPointerDown(PointerEventData eventData) { _held = true; Apply(false); }
        public void OnPointerUp(PointerEventData eventData) { _held = false; Apply(false); }

        // the button can become pressable (or stop being so) while the pointer rests on it, or at any time
        private void Update() => Apply(false);

        private void Apply(bool always, bool notify = true)
        {
            bool interactable = Button == null || Button.IsInteractable();
            bool lit = (_inside || _held) && Button != null && interactable;
            if (lit == IsLit && interactable == _interactable && !always) return;
            bool changed = lit != IsLit;
            IsLit = lit;
            _interactable = interactable;
            var colour = lit ? Lit : interactable ? Normal : Disabled;
            foreach (var g in Graphics)
                if (g != null) g.color = colour;
            if (changed && notify) LitChanged?.Invoke();
        }
    }
}
