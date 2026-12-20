// NameFitTextTests.cs — the rule of Name Fit Text on a real TextMeshPro text:
// a word is never cut in two (the font gets smaller), a name with spaces breaks at a space,
// the font stops at Min Font Size, and the text gets its size back when the component goes.
// The boxes are sized from what the test font measures, so any font will do.
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace NameFit.Tests
{
    public class NameFitTextTests
    {
        private const float Size = 40f;
        private GameObject _root;
        private TextMeshProUGUI _text;
        private TMP_FontAsset _font;

        [SetUp]
        public void SetUp()
        {
            _font = TMP_Settings.defaultFontAsset;
            if (_font == null) _font = TMP_FontAsset.CreateFontAsset("Arial", "Regular");
            if (_font == null)
            {
                var names = Font.GetOSInstalledFontNames();
                if (names.Length > 0) _font = TMP_FontAsset.CreateFontAsset(Font.CreateDynamicFontFromOSFont(names[0], 32));
            }
            if (_font == null) Assert.Ignore("no font to test with");

            _root = new GameObject("NameFitTest", typeof(RectTransform), typeof(Canvas));
            var go = new GameObject("Name", typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            _text = go.AddComponent<TextMeshProUGUI>();
            _text.font = _font;
            _text.fontSize = Size;
            _text.textWrappingMode = TextWrappingModes.Normal;
            _text.overflowMode = TextOverflowModes.Overflow;
            _text.alignment = TextAlignmentOptions.TopLeft;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        /// <summary>Width of a string on one line at the full size.</summary>
        private float Width(string s)
        {
            var probe = Object.Instantiate(_text, _root.transform);
            probe.enableAutoSizing = false; probe.fontSize = Size;
            float w = probe.GetPreferredValues(s, 100000f, 100000f).x;
            Object.DestroyImmediate(probe.gameObject);
            return w;
        }

        private float LineHeight()
        {
            var probe = Object.Instantiate(_text, _root.transform);
            probe.enableAutoSizing = false; probe.fontSize = Size;
            float h = probe.GetPreferredValues("Ag", 100000f, 100000f).y;
            Object.DestroyImmediate(probe.gameObject);
            return h;
        }

        private void Show(string name, float width, float lines)
        {
            // a third of a line more than asked for: the lines are meant to fit, the test is about the width
            _text.rectTransform.sizeDelta = new Vector2(width, LineHeight() * (lines + 0.3f));
            _text.text = name;
            _text.ForceMeshUpdate(true, true);
        }

        /// <summary>Every line but the last ends at a space, and what is drawn is not wider than the box.</summary>
        private void AssertNoWordIsCut(string what)
        {
            var info = _text.textInfo;
            for (int i = 0; i < info.lineCount - 1; i++)
            {
                char last = info.characterInfo[info.lineInfo[i].lastCharacterIndex].character;
                Assert.IsTrue(char.IsWhiteSpace(last), what + ": line " + (i + 1) + " of \"" + _text.text + "\" ends inside a word, at '" + last + "'");
            }
            Assert.LessOrEqual(_text.renderedWidth, _text.rectTransform.rect.width + 0.5f, what + ": wider than the box");
        }

        [Test]
        public void AOneWordName_ThatIsTooLong_GetsASmallerFont_NotASecondLine()
        {
            const string name = "Napstablook";
            float w = Width(name);
            NameFitText.Fit(_text);
            Show(name, w * 0.7f, 3f);
            Assert.AreEqual(1, _text.textInfo.lineCount, "one word, one line");
            Assert.Less(_text.fontSize, Size);
            Assert.AreEqual(Size * 0.7f, _text.fontSize, Size * 0.04f, "as large as the box lets it be");
            AssertNoWordIsCut(name);
            Assert.IsTrue(_text.GetComponent<NameFitText>().IsShrunk);
        }

        [Test]
        public void AThaiName_WithoutSpaces_IsOneWord()
        {
            const string name = "หมาน้อยน่ารำคาญ";
            // a font of the system that has Thai letters; TextMeshPro ends a line of Thai only at a space
            if (!_font.HasCharacters(name, out _, true, true))
            {
                var thai = TMP_FontAsset.CreateFontAsset("Tahoma", "Regular");
                if (thai == null || !thai.HasCharacters(name, out _, false, true)) Assert.Ignore("no font with Thai letters to test with");
                _text.font = thai;
            }
            float w = Width(name);
            NameFitText.Fit(_text);
            Show(name, w * 0.8f, 3f);
            Assert.AreEqual(1, _text.textInfo.lineCount);
            Assert.Less(_text.fontSize, Size);
            AssertNoWordIsCut(name);
        }

        [Test]
        public void ANameWithSpaces_ThatIsTooLong_GoesOnAtTheNextLine_AtTheSpace_AtFullSize()
        {
            const string name = "Annoying Dog";
            float longest = Mathf.Max(Width("Annoying"), Width("Dog"));
            NameFitText.Fit(_text);
            Show(name, longest + 4f, 2f);
            Assert.Less(longest + 4f, Width(name), "the name does not fit one line");
            Assert.AreEqual(2, _text.textInfo.lineCount);
            Assert.AreEqual(Size, _text.fontSize, 0.001f, "every word fits: the font keeps its size");
            AssertNoWordIsCut(name);
            Assert.IsFalse(_text.GetComponent<NameFitText>().IsShrunk);
        }

        [Test]
        public void ANameThatFits_IsLeftAlone()
        {
            const string name = "Dog";
            NameFitText.Fit(_text);
            Show(name, Width(name) + 20f, 2f);
            Assert.AreEqual(1, _text.textInfo.lineCount);
            Assert.AreEqual(Size, _text.fontSize, 0.001f);
        }

        [Test]
        public void ANameWithSpaces_AndOneWordTooLong_GetsSmallerUntilThatWordFits_AndStillBreaksAtTheSpace()
        {
            const string name = "Bigger Napstablook";
            float w = Width("Napstablook");
            NameFitText.Fit(_text);
            Show(name, w * 0.8f, 3f);
            Assert.AreEqual(2, _text.textInfo.lineCount);
            Assert.Less(_text.fontSize, Size);
            Assert.AreEqual(Size * 0.8f, _text.fontSize, Size * 0.04f);
            AssertNoWordIsCut(name);
        }

        [Test]
        public void MoreLinesThanTheBoxIsHigh_MakeTheFontSmaller()
        {
            // three words, each on a line of its own at the full size, in a box that has no room for three such lines
            const string name = "Bigger Annoying Dog";
            float longest = Mathf.Max(Width("Bigger"), Width("Annoying"), Width("Dog"));
            NameFitText.Fit(_text);
            Show(name, longest + 4f, 2f);
            // how many lines it ends up with is up to the largest size that fits; what counts is that it fits
            Assert.Less(_text.fontSize, Size);
            AssertNoWordIsCut(name);
            Assert.LessOrEqual(_text.renderedHeight, _text.rectTransform.rect.height + 0.5f, "inside the box");
        }

        [Test]
        public void WithoutLineBreaks_TheNameStaysOnOneLine_AndGetsSmaller()
        {
            const string name = "Bigger Annoying Dog";
            float w = Width(name);
            NameFitText.Fit(_text, breakAtSpaces: false);
            Show(name, w * 0.75f, 1f);
            Assert.AreEqual(1, _text.textInfo.lineCount);
            Assert.AreEqual(Size * 0.75f, _text.fontSize, Size * 0.04f);
            Assert.LessOrEqual(_text.renderedWidth, _text.rectTransform.rect.width + 0.5f);
        }

        [Test]
        public void TheFont_NeverGetsSmallerThanMinFontSize()
        {
            const string name = "Napstablook";
            float w = Width(name);
            var fit = NameFitText.Fit(_text, minFontSize: 30f);
            Show(name, w * 0.25f, 1f);
            Assert.AreEqual(30f, _text.fontSize, 0.051f);

            // no Min Font Size given: half of the full size
            fit.MinFontSize = 0f;
            fit.Apply();
            Show(name, w * 0.25f, 1f);
            Assert.AreEqual(Size * 0.5f, _text.fontSize, 0.051f);
        }

        [Test]
        public void ANewName_IsFittedAgain()
        {
            float w = Width("Napstablook");
            NameFitText.Fit(_text);
            Show("Napstablook", w * 0.7f, 2f);
            Assert.Less(_text.fontSize, Size);
            Show("Dog", w * 0.7f, 2f);
            Assert.AreEqual(Size, _text.fontSize, 0.001f, "a short name after a long one is back at the full size");
            Show("Napstablook", w * 0.7f, 2f);
            Assert.Less(_text.fontSize, Size);
        }

        [Test]
        public void Fit_KeepsAComponentThatIsThereAlready()
        {
            var mine = _text.gameObject.AddComponent<NameFitText>();
            mine.MinFontSize = 33f;
            mine.BreakAtSpaces = false;
            mine.Apply();
            var again = NameFitText.Fit(_text, minFontSize: 5f, breakAtSpaces: true);
            Assert.AreSame(mine, again);
            Assert.AreEqual(33f, again.MinFontSize);
            Assert.IsFalse(again.BreakAtSpaces);
            Assert.AreEqual(1, _text.GetComponents<NameFitText>().Length);
            Assert.AreEqual(33f, _text.fontSizeMin);
            Assert.AreEqual(Size, _text.fontSizeMax);
            Assert.AreEqual(TextWrappingModes.NoWrap, _text.textWrappingMode);
            Assert.IsNull(NameFitText.Fit(null));
        }

        [Test]
        public void TakenAway_TheTextHasItsSizeBack()
        {
            float w = Width("Napstablook");
            var fit = NameFitText.Fit(_text);
            Show("Napstablook", w * 0.7f, 2f);
            Assert.Less(_text.fontSize, Size);
            fit.enabled = false;
            Assert.IsFalse(_text.enableAutoSizing);
            Assert.AreEqual(Size, _text.fontSize, 0.001f);
            Assert.AreEqual(TextWrappingModes.Normal, _text.textWrappingMode);
            fit.enabled = true;
            Show("Napstablook", w * 0.7f, 2f);
            Assert.Less(_text.fontSize, Size);
        }
    }
}
