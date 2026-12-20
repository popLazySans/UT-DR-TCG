// NameFitText.cs — fits a name into the box of its TextMeshPro text.
//
// The rule:
//   - a word is never cut in two: a name that is one long word (no space in it) gets a smaller
//     font until the word fits the width of the box;
//   - a name with spaces that is too long for one line goes on at the next line, and the line
//     ends at a space;
//   - when the lines are more than the box is high, the font gets smaller until they fit.
// The font never gets smaller than Min Font Size. A word that is too long even then is broken
// by TextMeshPro after all, and lines the box has no room for are drawn the way the text's own
// Overflow setting says (ellipsis, overflow, ...).
//
// How: this is what TextMeshPro's own Auto Size does when wrapping is on. The component turns
// it on with the two sizes and keeps the text set up that way, so a name text is one component
// (or one line of code, NameFitText.Fit) in every project instead of settings to remember.
// Removing or disabling the component gives the text its size back.
//
// Use: add the component to the object of a TextMeshPro text (Add Component > UI > Name Fit
// Text), or call NameFitText.Fit(text) once from code. Then set the text as always.
using TMPro;
using UnityEngine;

namespace NameFit
{
    [AddComponentMenu("UI/Name Fit Text")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    [ExecuteAlways]
    public sealed class NameFitText : MonoBehaviour
    {
        [Tooltip("The font size of a name that fits. 0 = the size the text has when this component starts.")]
        [Min(0f)] public float MaxFontSize;
        [Tooltip("The font never gets smaller than this. 0 = half of Max Font Size.")]
        [Min(0f)] public float MinFontSize;
        [Tooltip("On: a name with spaces that is too long for one line goes on at the next line, at a space. " +
                 "Off: the name stays on one line and only the font gets smaller (for a box that is one line high).")]
        public bool BreakAtSpaces = true;

        private TMP_Text _text;
        private bool _applied, _hadAutoSize;
        private TextWrappingModes _hadWrapping;

        /// <summary>The text this component fits.</summary>
        public TMP_Text Text => _text != null ? _text : _text = GetComponent<TMP_Text>();

        /// <summary>The font is smaller than Max Font Size right now: the name did not fit at full size.</summary>
        public bool IsShrunk => _applied && Text.fontSize < MaxFontSize - 0.01f;

        /// <summary>
        /// Makes this text fit its names from now on; call it once (in Awake, say), then set the text
        /// as always. A text that has the component already (put there in the Inspector) keeps the
        /// values it was given there.
        /// </summary>
        /// <param name="minFontSize">0 = half of the size the text has now</param>
        /// <param name="breakAtSpaces">false for a box that is one line high: the font gets smaller, no second line</param>
        public static NameFitText Fit(TMP_Text text, float minFontSize = 0f, bool breakAtSpaces = true)
        {
            if (text == null) return null;
            var fit = text.GetComponent<NameFitText>();
            if (fit != null) return fit;
            fit = text.gameObject.AddComponent<NameFitText>();
            fit.MinFontSize = minFontSize;
            fit.BreakAtSpaces = breakAtSpaces;
            fit.Apply();
            return fit;
        }

        // added in the Inspector: the sizes are written down at once, so they can be read and changed there
        private void Reset()
        {
            var t = Text;
            if (t == null) return;
            MaxFontSize = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
            MinFontSize = MaxFontSize * 0.5f;
        }

        private void OnEnable() => Apply();

        private void OnDisable()
        {
            var t = Text;
            if (!_applied || t == null) return;
            _applied = false;
            t.enableAutoSizing = _hadAutoSize;
            t.textWrappingMode = _hadWrapping;
            if (!_hadAutoSize) t.fontSize = MaxFontSize;
        }

#if UNITY_EDITOR
        // a value changed in the Inspector; the text is touched after the validation, not during it
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () => { if (this != null && isActiveAndEnabled) Apply(); };
        }
#endif

        /// <summary>Sets the text up with the values of this component. Call it after changing them from code.</summary>
        public void Apply()
        {
            var t = Text;
            if (t == null) return;
            if (!_applied)
            {
                _hadAutoSize = t.enableAutoSizing;
                _hadWrapping = t.textWrappingMode;
                _applied = true;
            }
            if (MaxFontSize <= 0f) MaxFontSize = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
            float min = MinFontSize > 0f ? Mathf.Min(MinFontSize, MaxFontSize) : MaxFontSize * 0.5f;
            t.fontSizeMax = MaxFontSize;
            t.fontSizeMin = min;
            t.enableAutoSizing = true;
            t.textWrappingMode = BreakAtSpaces ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        }
    }
}
