// UiFactory.cs — small editor-only helpers to assemble uGUI + TextMeshPro
// hierarchies from code. Used by UtcgUiBuilder to generate the default UI into the
// Game scene and the prefabs; nothing here runs in the game itself.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;
using UTCG.Presentation;

namespace UTCG.EditorTools
{
    public static class UiFactory
    {
        /// <summary>Font asset given to every text this factory creates.</summary>
        public static TMP_FontAsset Font;

        // The two text sizes of the UI. The pixel font is 11 font pixels to the em, so at size 22
        // one font pixel is 2x2 canvas units and at 44 it is 4x4: whole screen pixels at 1600x900.
        // Sizes in between would put half pixels on the screen there.
        public const float TextSize = 22f;
        public const float BigTextSize = 44f;
        /// <summary>
        /// Height of one line of text at TextSize: 16 font pixels, 13 above the baseline and 3 below,
        /// which Thai with its marks fills exactly. A box with a frame around one line of Thai is
        /// therefore 40 high (a pixel of air above and below); a label of digits or capitals is
        /// centred on the capitals instead of the line (TextAlignmentOptions.Capline...).
        /// </summary>
        public const float LineHeight = 32f;
        public const float BigLineHeight = 64f;

        // "liga" and "mark" are what makes Thai readable in the pixel font (stacked marks are
        // ligatures there, marks on tall consonants are moved by mark records); TextMeshPro
        // turns only "kern" on by itself.
        private static readonly List<OTL_FeatureTag> TextFeatures =
            new List<OTL_FeatureTag>
            {
                OTL_FeatureTag.kern, OTL_FeatureTag.liga,
                OTL_FeatureTag.mark, OTL_FeatureTag.mkmk,
            };

        /// <summary>The parts of a button made by <see cref="Button"/>.</summary>
        public struct ButtonParts
        {
            public Button Button;
            public Image Border;
            public Image Fill;
            public TextMeshProUGUI Label;
            public LayoutElement Layout;
        }

        public static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        public static RectTransform Rect(GameObject go) => (RectTransform)go.transform;

        public static void Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Fixed size, positioned from the parent's top-left corner.</summary>
        public static void TopLeft(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Fixed height, stretched horizontally between the parent's left and right margins.</summary>
        public static void TopStretch(RectTransform rt, float left, float right, float y, float height)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -(y + height));
            rt.offsetMax = new Vector2(-right, -y);
        }

        /// <summary>
        /// Fixed size, hung on one point of the parent: <paramref name="anchor"/> is that point (0..1 in
        /// both axes), <paramref name="pivot"/> the point of this rect that sits on it and
        /// <paramref name="offset"/> the distance between the two (x to the right, y up).
        /// </summary>
        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 offset, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
        }

        /// <summary>The hover / pressed / disabled tints of a control whose graphic is not black (the scrollbar handles).</summary>
        public static void StyleButton(Selectable button)
        {
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            button.colors = colors;
        }

        public static Image Panel(string name, Transform parent, Color color, bool raycast = false)
        {
            var go = Node(name, parent);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>Outer image = border colour, inner image = fill. Returns the inner (content) transform.</summary>
        public static RectTransform Framed(string name, Transform parent, Color border, Color fill, float width, out Image borderImg, out Image fillImg)
        {
            borderImg = Panel(name, parent, border);
            fillImg = Panel("Fill", borderImg.transform, fill);
            Stretch(Rect(fillImg.gameObject), width, width, width, width);
            return Rect(fillImg.gameObject);
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, FontStyles style = FontStyles.Normal, bool wrap = true)
        {
            var go = Node(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (Font != null) tmp.font = Font;
            tmp.fontFeatures = new List<OTL_FeatureTag>(TextFeatures);
            tmp.text = text ?? "";
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>
        /// The Image a view puts a card's Art sprite into: drawn whole and unstretched inside its
        /// rect, in the sprite's own colours. The view sets the sprite at runtime; the one given
        /// here is the sample saved in the scene / prefab.
        /// </summary>
        public static Image Art(string name, Transform parent, Sprite sample)
        {
            var go = Node(name, parent);
            var img = go.AddComponent<Image>();
            img.sprite = sample;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Border image (with the Button, its ButtonSkin and a LayoutElement) > Fill image > Label.
        /// Frame and label are orange and turn yellow while the pointer is on the button or holds
        /// it down (the skin does that; the fill is black, a tint on it would not show).
        /// The button is as wide as its label plus padding, never narrower than minWidth.
        /// </summary>
        public static ButtonParts Button(string name, Transform parent, string label, float height = 40, float minWidth = 0, float borderWidth = 2)
        {
            var parts = new ButtonParts();
            var content = Framed(name, parent, UiTheme.Button, UiTheme.Panel, borderWidth, out parts.Border, out parts.Fill);
            parts.Fill.raycastTarget = true;
            parts.Button = parts.Border.gameObject.AddComponent<Button>();
            parts.Button.targetGraphic = parts.Fill;
            parts.Button.transition = Selectable.Transition.None;
            parts.Label = Text("Label", content, label, TextSize, UiTheme.Button, TextAlignmentOptions.Center, FontStyles.Normal, false);
            Skin(parts.Button, UiTheme.Button, UiTheme.ButtonLit, parts.Border, parts.Label);
            Stretch(parts.Label.rectTransform);
            parts.Layout = parts.Border.gameObject.AddComponent<LayoutElement>();
            parts.Layout.preferredHeight = height;
            parts.Layout.minHeight = height;
            // an even width keeps the centred label on whole canvas units
            float width = Mathf.Max(minWidth, Even(parts.Label.GetPreferredValues(label).x) + 2 * (borderWidth + 12));
            parts.Layout.minWidth = width;
            parts.Layout.preferredWidth = width;
            Rect(parts.Border.gameObject).sizeDelta = new Vector2(width, height);
            return parts;
        }

        /// <summary>Gives a button the colours that answer the pointer: <paramref name="graphics"/> go from normal to lit.</summary>
        public static ButtonSkin Skin(Selectable button, Color normal, Color lit, params Graphic[] graphics)
        {
            var skin = button.gameObject.AddComponent<ButtonSkin>();
            skin.Button = button;
            skin.Graphics = graphics;
            skin.Normal = normal;
            skin.Lit = lit;
            foreach (var g in graphics) g.color = normal;
            return skin;
        }

        /// <summary>The next even number: sizes of boxes with centred pixel text are kept even.</summary>
        public static float Even(float v) => Mathf.Ceil(v * 0.5f - 0.01f) * 2f;

        /// <summary>
        /// A small label on a dark plate, as wide as its text (a size fitter keeps it so when a view
        /// changes the text), with a thin frame around the plate when a frame colour is given.
        /// Place the returned plate; give it 4 units more height when it has a frame.
        /// </summary>
        public static Image Tag(string name, Transform parent, string text, Color color, Color plate, out TextMeshProUGUI label, Color? frame = null)
        {
            var img = Panel(name, parent, frame ?? plate);
            int edge = frame.HasValue ? 2 : 0;
            if (frame.HasValue)
            {
                var fill = Panel("Fill", img.transform, plate);
                fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Stretch(fill.rectTransform, edge, edge, edge, edge);
            }
            var layout = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(4 + edge, 2 + edge, 0, 0);   // the last pixel column of a glyph is empty: 4 + 2 looks even
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = true;
            var fitter = img.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            label = Text("Text", img.transform, text, TextSize, color, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            return img;
        }

        public static VerticalLayoutGroup VStack(GameObject go, float spacing = 6, int padding = 0,
            bool expandW = true, bool expandH = false, bool controlW = true, bool controlH = true, TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childForceExpandWidth = expandW; v.childForceExpandHeight = expandH;
            v.childControlWidth = controlW; v.childControlHeight = controlH;
            v.childAlignment = align;
            return v;
        }

        public static HorizontalLayoutGroup HStack(GameObject go, float spacing = 6, int padding = 0,
            bool expandW = false, bool expandH = true, bool controlW = true, bool controlH = true, TextAnchor align = TextAnchor.UpperLeft)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padding, padding, padding, padding);
            h.childForceExpandWidth = expandW; h.childForceExpandHeight = expandH;
            h.childControlWidth = controlW; h.childControlHeight = controlH;
            h.childAlignment = align;
            return h;
        }

        public static LayoutElement Size(GameObject go, float prefW = -1, float prefH = -1, float flexW = -1, float flexH = -1, float minW = -1, float minH = -1)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            if (prefW >= 0) le.preferredWidth = prefW;
            if (prefH >= 0) le.preferredHeight = prefH;
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            if (minW >= 0) le.minWidth = minW;
            if (minH >= 0) le.minHeight = minH;
            return le;
        }

        /// <summary>A dim, upper-case label that names a zone.</summary>
        public static TextMeshProUGUI ZoneLabel(string name, Transform parent, string text)
        {
            var t = Text(name, parent, text, TextSize, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.UpperCase, false);
            Size(t.gameObject, prefH: LineHeight);
            return t;
        }

        /// <summary>Four thin bars forming a rectangle outline inside the parent, driven by a UiFrame.</summary>
        public static UiFrame Frame(string name, Transform parent, Color color, float width)
        {
            var root = Node(name, parent);
            Stretch(Rect(root));
            var frame = root.AddComponent<UiFrame>();
            frame.Top = Bar("Top", root.transform, color, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -width), Vector2.zero);
            frame.Bottom = Bar("Bottom", root.transform, color, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, width));
            frame.Left = Bar("Left", root.transform, color, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(width, 0));
            frame.Right = Bar("Right", root.transform, color, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-width, 0), Vector2.zero);
            return frame;
        }

        private static Image Bar(string name, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax)
        {
            var img = Panel(name, parent, color);
            var rt = img.rectTransform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
            rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
            return img;
        }

        public static ScrollRect Scroll(string name, Transform parent, bool horizontal, bool vertical, out RectTransform content)
        {
            var viewport = Panel(name, parent, new Color(0, 0, 0, 0), true);
            viewport.gameObject.AddComponent<RectMask2D>();
            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            var contentGo = Node("Content", viewport.transform);
            content = Rect(contentGo);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(horizontal ? 0 : 1, 1); content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            sr.viewport = Rect(viewport.gameObject);
            sr.content = content;
            sr.horizontal = horizontal; sr.vertical = vertical;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30;
            return sr;
        }

        public static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
        }
    }
}
