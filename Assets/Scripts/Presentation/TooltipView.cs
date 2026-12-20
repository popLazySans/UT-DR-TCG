// TooltipView.cs — the one tooltip of the Game scene (the Tooltip object, drawn above
// everything but the dialogs). TooltipTrigger components ask it to show their text; the
// panel is sized to the text and placed beside the object the pointer rests on.
using System.Collections;
using TMPro;
using UnityEngine;

namespace UTCG.Presentation
{
    public sealed class TooltipView : MonoBehaviour
    {
        /// <summary>The tooltip of the loaded scene, or null (triggers then do nothing).</summary>
        public static TooltipView Current { get; private set; }

        [Tooltip("The box that is shown, sized and moved; a child of this object")]
        public RectTransform Panel;
        public TextMeshProUGUI Text;

        [Tooltip("Widest the box may get before the text wraps")]
        public float MaxWidth = 520f;
        [Tooltip("Space between the box edge and the text; the Text object uses the same offsets")]
        public Vector2 Padding = new Vector2(14f, 10f);
        [Tooltip("Distance between the box and the object it describes")]
        public float Gap = 8f;
        [Tooltip("Seconds the pointer must rest on an object before the box appears")]
        public float Delay = 0.25f;

        private RectTransform _owner;
        private string _text;
        private Coroutine _pending;
        private readonly Vector3[] _corners = new Vector3[4];

        public bool IsVisible => Panel.gameObject.activeSelf;
        /// <summary>The object the tooltip is (or is about to be) shown for.</summary>
        public RectTransform Owner => _owner;

        private void OnEnable()
        {
            Current = this;
            Panel.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
            _pending = null;
            _owner = null;
        }

        public void Show(RectTransform owner, string text)
        {
            if (owner == null) return;
            if (string.IsNullOrEmpty(text)) { Hide(owner); return; }
            bool alreadyOpen = _owner == owner && IsVisible;
            CancelPending();
            _owner = owner;
            _text = text;
            if (alreadyOpen || Delay <= 0f || !isActiveAndEnabled) { Display(); return; }
            Panel.gameObject.SetActive(false);
            _pending = StartCoroutine(DisplayAfterDelay());
        }

        /// <summary>Closes the tooltip if it belongs to this owner (a newer owner keeps it).</summary>
        public void Hide(RectTransform owner)
        {
            if (_owner != owner) return;
            CancelPending();
            _owner = null;
            Panel.gameObject.SetActive(false);
        }

        private void CancelPending()
        {
            if (_pending != null) { StopCoroutine(_pending); _pending = null; }
        }

        private IEnumerator DisplayAfterDelay()
        {
            yield return new WaitForSecondsRealtime(Delay);
            _pending = null;
            Display();
        }

        private void Display()
        {
            if (_owner == null) { Panel.gameObject.SetActive(false); return; }
            Panel.gameObject.SetActive(true);
            string shown = UiTheme.Emphasise(_text);   // the name on the first line stands out by colour
            Text.text = shown;

            float inner = MaxWidth - 2f * Padding.x;
            Vector2 preferred = Text.GetPreferredValues(shown, inner, 0f);
            // whole, even canvas units: the pixel font and the frame stay on the pixel grid
            var size = new Vector2(Even(Mathf.Min(preferred.x, inner) + 2f * Padding.x), Even(preferred.y + 2f * Padding.y));
            Panel.sizeDelta = size;

            // beside the owner (right if it fits, else left), top edges level, kept on screen
            var layer = (RectTransform)transform;
            _owner.GetWorldCorners(_corners);   // 0 bottom-left, 1 top-left, 2 top-right, 3 bottom-right
            Vector2 topLeft = layer.InverseTransformPoint(_corners[1]);
            Vector2 bottomRight = layer.InverseTransformPoint(_corners[3]);
            Rect bounds = layer.rect;
            float x = bottomRight.x + Gap;
            if (x + size.x > bounds.xMax) x = topLeft.x - Gap - size.x;
            x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
            float top = Mathf.Min(topLeft.y, bounds.yMax);
            if (top - size.y < bounds.yMin) top = Mathf.Min(bounds.yMax, bounds.yMin + size.y);
            Panel.pivot = new Vector2(0f, 1f);
            Panel.localPosition = new Vector3(Mathf.Round(x), Mathf.Round(top), 0f);
        }

        private static float Even(float v) => Mathf.Ceil(v * 0.5f) * 2f;
    }
}
