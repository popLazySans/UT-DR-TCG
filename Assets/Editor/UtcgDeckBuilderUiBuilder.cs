// UtcgDeckBuilderUiBuilder.cs — generates the deck builder: the Canvas hierarchy of
// Assets/Scenes/DeckBuilder.unity and its prefabs in Assets/Prefabs/UI (PoolCard, DeckRow,
// DeckTile). Like the Game scene, the game builds nothing at runtime: the scene and the
// prefabs are where this UI is edited. The "DeckBuilder" object keeps its settings (Save
// Folder Name, Game Scene) when the UI is built again; it is given the Card Library, and the
// Soul Library (the pictures of the Souls) unless it has one already.
//
// Menu: UTCG > Rebuild Deck Builder UI (resets layout). It replaces the Canvas of that scene
// and those three prefabs, and so throws away any manual changes to them.
//
//   Unity.exe -batchmode -projectPath <project> -executeMethod UTCG.EditorTools.UtcgUiBuilder.RebuildDeckBuilder -quit
//
// Default arrangement (1600x900), both pages fill the screen under a top bar:
//   ListPage  which deck and Soul the next game is played with and the Soul of the bot, a
//             line for messages, the saved decks as tiles (four in a row), where they are
//             saved at the bottom
//   SoulPage  the five Souls side by side: picture, cost, what the skill does, a button
//   EditPage  left: the summary (main deck x/30, Monster/Action, the D gauge, the other parts)
//             centre: search, type buttons and the card pool (the Item button lists the items,
//                     words only, in place of the cards: no deck holds one)
//             right: the card preview over the deck's contents
//             over all of it, hidden until a pool card is clicked with the left mouse button:
//                     CardZoom, the dark layer with that card and its related cards in the middle
//
// Menu: UTCG > Add Item List To Deck Builder puts only that item list into the scene as it is
// (AddItemListToDeckBuilder), for a scene made before it existed.
// Menu: UTCG > Add Card Zoom To Deck Builder does the same for the CardZoom layer, and gives the
// PoolCard prefab the component that hears the right mouse button (AddCardZoomToDeckBuilder).
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.EditorTools
{
    public static partial class UtcgUiBuilder
    {
        public const string DeckBuilderScenePath = "Assets/Scenes/DeckBuilder.unity";

        // ---- deck builder arrangement, canvas units at the reference resolution (all even) ----
        private const float DbColumnGap = 12f;
        private const float SummaryWidth = 376f;       // 352 inside: the gauge's 11 columns of 32
        private const float GaugeColumn = 32f;          // "10" under the last bar is two letters
        private const float GaugeBarWidth = 20f;
        private const float GaugeBarArea = 120f;
        private const float DbPreviewHeight = 320f;     // the effect box of a 432-wide card face keeps whole lines at 416 - 3 x 32
        private const float PoolCardHeight = CardHeight + 4f + Line;   // the card and the "ในเด็ค 3" line under it
        private const float PoolGap = 4f;               // five cards in a row: 5 x 136 + 4 x 4 = 696 of the 700 left of the scrollbar
        private const float TileWidth = 380f, TileHeight = 208f, TileGap = 12f;   // four in a row: 4 x 380 + 3 x 12 = 1556
        private const float RowHeight = 40f;            // a line of the deck contents
        private const float SmallButton = 40f;          // the - and + of a line
        private const float NameInputWidth = 352f;      // 20 letters of the monospaced Latin
        private const float SoulTileWidth = 300f, SoulTileHeight = 640f;   // five in a row: 5 x 300 + 4 x 12 = 1548
        private const float SoulTileArt = 96f;
        private const int ZoomRelatedSlots = 2;         // the clicked card and two related ones side by side: 3 x 432 + 2 x 16 = 1328 of the 1600
        private const float ZoomGap = 16f;
        private const float ZoomLabel = Line + 8f;      // "การ์ดที่เกี่ยวข้อง" over a related card
        private const string DbPreviewHint = "ชี้การ์ดเพื่อดูรายละเอียด\nคลิกซ้าย: ดูการ์ดใบใหญ่\nคลิกขวา: ใส่ลงเด็ค";

        [MenuItem("UTCG/Rebuild Deck Builder UI (resets layout)")]
        public static void RebuildDeckBuilderMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            bool ok = EditorUtility.DisplayDialog("Rebuild Deck Builder UI",
                "This replaces the Canvas in " + DeckBuilderScenePath + " and the prefabs PoolCard, DeckRow and DeckTile in " + PrefabDir + " with the default UI.\n\n" +
                "Every manual change to that Canvas and those prefabs will be lost. Saved decks are not touched.", "Rebuild", "Cancel");
            if (!ok) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            RebuildDeckBuilder();
        }

        /// <summary>Builds the deck builder's prefabs and scene UI, and saves them.</summary>
        public static void RebuildDeckBuilder()
        {
            // the scene first, as in Rebuild(): opening one unloads assets nothing refers to yet
            Scene scene;
            if (File.Exists(DeckBuilderScenePath)) scene = EditorSceneManager.OpenScene(DeckBuilderScenePath, OpenSceneMode.Single);
            else
            {
                EnsureFolder(Path.GetDirectoryName(DeckBuilderScenePath).Replace('\\', '/'));
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            UiFactory.Font = EnsureFont();
            var library = UtcgCardAssetBuilder.EnsureCards();
            _sampleUnitArt = SampleArt(library, CardType.Monster);
            _sampleFieldArt = SampleArt(library, CardType.Field);
            var souls = EnsureSoulLibrary();
            _sampleSoulArt = souls.ArtOf(SoulColor.Red);
            EnsureFolder(PrefabDir);
            var poolCard = BuildPoolCardPrefab();
            var deckRow = BuildDeckRowPrefab();
            var deckTile = BuildDeckTilePrefab();

            BuildDeckBuilderScene(scene, poolCard, deckRow, deckTile, library, souls);
            EditorSceneManager.SaveScene(scene, DeckBuilderScenePath);
            AssetDatabase.SaveAssets();
            UtcgBuildScenes.AddMissing();
            Debug.Log("UTCG: deck builder UI rebuilt into " + DeckBuilderScenePath);
        }

        // =====================================================================
        // prefabs
        // =====================================================================

        /// <summary>A card of the pool: the card as in the hand, and how many copies the deck holds under it.</summary>
        private static PoolCardView BuildPoolCardPrefab()
        {
            var root = UiFactory.Node("PoolCard", null);
            UiFactory.Rect(root).sizeDelta = new Vector2(CardWidth, PoolCardHeight);
            var v = root.AddComponent<PoolCardView>();

            var slot = UiFactory.Node("Card", root.transform);
            v.Card = BuildCard(slot);
            UiFactory.TopLeft(UiFactory.Rect(slot), 0, 0, CardWidth, CardHeight);

            v.CountText = UiFactory.Text("Count", root.transform, "ในเด็ค 3", F1, UiTheme.Dt, TextAlignmentOptions.Center, FontStyles.Normal, false);
            BottomStretch(v.CountText.rectTransform, 0, 0, 0, Line);
            v.RightClick = v.Card.Button.gameObject.AddComponent<RightClickArea>();   // the left button looks at the card, the right one puts it into the deck
            return SavePrefab<PoolCardView>(root, "PoolCard");
        }

        /// <summary>A line of the deck contents: count, name, cost, and - / + buttons.</summary>
        private static DeckRowView BuildDeckRowPrefab()
        {
            // a clear image under the whole line, so the pointer is "on the line" between its parts too
            var root = UiFactory.Panel("DeckRow", null, new Color(0, 0, 0, 0), true);
            root.rectTransform.sizeDelta = new Vector2(396, RowHeight);
            UiFactory.Size(root.gameObject, prefH: RowHeight, minH: RowHeight);
            var v = root.gameObject.AddComponent<DeckRowView>();
            v.Hover = root.gameObject.AddComponent<HoverArea>();
            UiFactory.HStack(root.gameObject, 6, 0, false, true, true, true, TextAnchor.MiddleLeft);

            v.CountText = UiFactory.Text("Count", root.transform, "x18", F1, UiTheme.Dt, TextAlignmentOptions.CaplineLeft, FontStyles.Normal, false);
            UiFactory.Size(v.CountText.gameObject, prefW: 48, minW: 48);   // "x18": three letters
            v.NameText = UiFactory.Text("Name", root.transform, "Annoying Dog", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.NameText.overflowMode = TextOverflowModes.Ellipsis;   // the preview has the name in full
            UiFactory.Size(v.NameText.gameObject, flexW: 1, minW: 0);
            v.CostText = UiFactory.Text("Cost", root.transform, "D1", F1, UiTheme.Dt, TextAlignmentOptions.CaplineRight, FontStyles.Normal, false);
            UiFactory.Size(v.CostText.gameObject, prefW: 48, minW: 48);   // "D10"
            var minus = UiFactory.Button("MinusButton", root.transform, "-", RowHeight, SmallButton);
            minus.Label.alignment = TextAlignmentOptions.Capline;
            SetButtonWidth(minus, SmallButton);
            v.MinusButton = minus.Button;
            var plus = UiFactory.Button("PlusButton", root.transform, "+", RowHeight, SmallButton);
            plus.Label.alignment = TextAlignmentOptions.Capline;
            SetButtonWidth(plus, SmallButton);
            v.PlusButton = plus.Button;
            return SavePrefab<DeckRowView>(root.gameObject, "DeckRow");
        }

        /// <summary>A saved deck on the list page: name, state, the count of each part, Edit and Play.</summary>
        private static DeckTileView BuildDeckTilePrefab()
        {
            var content = UiFactory.Framed("DeckTile", null, UiTheme.LineStrong, UiTheme.Panel, Frame, out var border, out _);
            border.rectTransform.sizeDelta = new Vector2(TileWidth, TileHeight);
            var v = border.gameObject.AddComponent<DeckTileView>();
            v.Border = border;
            UiFactory.VStack(content.gameObject, 4, 8, true, false, true, true);

            var head = UiFactory.Node("Head", content);
            UiFactory.HStack(head, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(head, prefH: Line, minH: Line, flexH: 0);   // the plate of the deck in use must not make the row taller
            // the Soul the deck is played with: its picture before the name, its name on the line under it
            v.SoulImage = UiFactory.Art("Soul", head.transform, _sampleSoulArt);
            UiFactory.Size(v.SoulImage.gameObject, prefW: Line, minW: Line, prefH: Line, minH: Line);
            v.NameText = UiFactory.Text("Name", head.transform, "เด็คใหม่", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.NameText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.NameText.gameObject, flexW: 1, minW: 0, prefH: Line);
            var inUse = UiFactory.Tag("InUse", head.transform, "ใช้อยู่", UiTheme.Me, UiTheme.Bg, out _, UiTheme.Me);
            UiFactory.Size(inUse.gameObject, prefH: TagHeight + 4, minH: TagHeight + 4);
            v.InUseRoot = inUse.gameObject;
            v.InUseRoot.SetActive(false);

            v.StatusText = UiFactory.Text("Status", content,
                ColorTag(UiTheme.OfSoul(SoulColor.Red)) + SoulDefinition.Get(SoulColor.Red).Name + "</color> · ยังไม่ครบ", F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.StatusText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.StatusText.gameObject, prefH: Line);

            // the four parts, two to a line
            var parts = UiFactory.Node("Parts", content);
            var grid = parts.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2((TileWidth - 2 * Frame - 16 - 8) * 0.5f, Line);
            grid.spacing = new Vector2(8, 0);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            UiFactory.Size(parts, prefH: 2 * Line, minH: 2 * Line);
            string[] sample = { "เด็คหลัก 0/30", "ไอเทม 0/10", "Field 0/3", "Boss 0/1" };
            for (int i = 0; i < 4; i++)
            {
                v.PartTexts[i] = UiFactory.Text("Part" + i, parts.transform, sample[i], F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
                if (!SavedDeck.HasSection((DeckSection)i)) v.PartTexts[i].gameObject.SetActive(false);   // items: bought in the shop, no part of a deck
            }

            var buttons = UiFactory.Node("Buttons", content);
            UiFactory.HStack(buttons, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(buttons, prefH: 40, minH: 40);
            v.EditButton = UiFactory.Button("EditButton", buttons.transform, "แก้ไข").Button;
            v.PlayButton = UiFactory.Button("PlayButton", buttons.transform, "เล่นด้วยเด็คนี้").Button;
            v.PlayTooltip = v.PlayButton.gameObject.AddComponent<TooltipTrigger>();
            return SavePrefab<DeckTileView>(border.gameObject, "DeckTile");
        }

        private static void SetButtonWidth(UiFactory.ButtonParts parts, float width)
        {
            parts.Layout.minWidth = width;
            parts.Layout.preferredWidth = width;
            parts.Border.rectTransform.sizeDelta = new Vector2(width, parts.Layout.preferredHeight);
        }

        /// <summary>A button whose label changes between two texts: as wide as the longer one.</summary>
        private static UiFactory.ButtonParts TwoLabelButton(string name, Transform parent, string label, string other)
        {
            var parts = UiFactory.Button(name, parent, label);
            float otherWidth = UiFactory.Even(parts.Label.GetPreferredValues(other).x) + 2 * (ThinFrame + 12);
            if (otherWidth > parts.Layout.preferredWidth) SetButtonWidth(parts, otherWidth);
            return parts;
        }

        /// <summary>
        /// A one-line text box in a thin frame, 40 high: what is typed, or the grey placeholder while
        /// it is empty. width &lt; 0 = it takes the room the row leaves.
        /// </summary>
        private static TMP_InputField InputBox(string name, Transform parent, string placeholder, float width)
        {
            var inside = UiFactory.Framed(name, parent, UiTheme.LineStrong, UiTheme.Bg, ThinFrame, out var border, out var fill);
            fill.raycastTarget = true;
            if (width >= 0) UiFactory.Size(border.gameObject, prefW: width, minW: width, prefH: 40, minH: 40);
            else UiFactory.Size(border.gameObject, flexW: 1, minW: 0, prefH: 40, minH: 40);
            var input = border.gameObject.AddComponent<TMP_InputField>();

            var area = UiFactory.Node("Text Area", inside);
            UiFactory.Stretch(UiFactory.Rect(area), 8, 2, 8, 2);   // one line of 32 in the 36 inside the frame
            area.AddComponent<RectMask2D>();
            var hint = UiFactory.Text("Placeholder", area.transform, placeholder, F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Stretch(hint.rectTransform);
            var text = UiFactory.Text("Text", area.transform, "", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Stretch(text.rectTransform);
            text.richText = false;

            input.textViewport = UiFactory.Rect(area);
            input.textComponent = text;
            input.placeholder = hint;
            input.targetGraphic = fill;
            input.transition = Selectable.Transition.None;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            input.customCaretColor = true;
            input.caretColor = UiTheme.Dt;
            input.caretWidth = 2;
            input.selectionColor = UiTheme.WithAlpha(UiTheme.Blue, 0.6f);
            // the frame goes yellow under the pointer, like a button
            UiFactory.Skin(input, UiTheme.LineStrong, UiTheme.ButtonLit, border);
            return input;
        }

        /// <summary>
        /// A vertical scroll view whose content is as wide as the viewport (less room for the bar on the
        /// right) and as tall as what the caller's layout group puts in it.
        /// </summary>
        private static ScrollRect ListScroll(string name, Transform parent, out RectTransform content)
        {
            var sr = UiFactory.Scroll(name, parent, false, true, out content);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.scrollSensitivity = 48;

            var track = UiFactory.Panel("Scrollbar", sr.transform, UiTheme.Line, true);
            var trt = track.rectTransform;
            trt.anchorMin = new Vector2(1, 0); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(1, 0.5f);
            trt.anchoredPosition = Vector2.zero; trt.sizeDelta = new Vector2(ScrollbarWidth, 0);
            var area = UiFactory.Node("Sliding Area", track.transform);
            UiFactory.Stretch(UiFactory.Rect(area));
            var handle = UiFactory.Panel("Handle", area.transform, UiTheme.LineStrong, true);
            UiFactory.Stretch(handle.rectTransform);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            UiFactory.StyleButton(bar);
            sr.verticalScrollbar = bar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return sr;
        }

        private static Image Divider(Transform parent)
        {
            var line = UiFactory.Panel("Divider", parent, UiTheme.Line);
            UiFactory.Size(line.gameObject, prefH: ThinFrame, minH: ThinFrame);
            return line;
        }

        // =====================================================================
        // scene
        // =====================================================================
        private static void BuildDeckBuilderScene(Scene scene, PoolCardView poolCard, DeckRowView deckRow, DeckTileView deckTile, CardLibrary library, SoulLibrary souls)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponent<Canvas>() != null) Object.DestroyImmediate(root);

            EnsureCamera();
            EnsureEventSystem();
            var ctrl = EnsureDeckBuilderController(scene);
            ctrl.Cards = library;
            if (ctrl.Souls == null) ctrl.Souls = souls;   // one the user assigned stays

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var canvas = canvasGo.transform;

            var bg = UiFactory.Panel("Background", canvas, UiTheme.Bg);
            UiFactory.Stretch(bg.rectTransform);

            ctrl.ListPage = BuildListPage(canvas, deckTile);
            ctrl.SoulPage = BuildSoulPage(canvas, ctrl.Souls);
            ctrl.SoulPage.gameObject.SetActive(false);
            ctrl.EditPage = BuildEditPage(canvas, poolCard, deckRow);
            ctrl.EditPage.gameObject.SetActive(false);   // the list page is the first one
            BuildTooltip(canvas);

            UiFactory.SetLayerRecursively(canvasGo, UiLayer);
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static DeckBuilderController EnsureDeckBuilderController(Scene scene)
        {
            var ctrl = Object.FindFirstObjectByType<DeckBuilderController>();
            if (ctrl != null) return ctrl;   // keeps its Save Folder Name and Game Scene
            GameObject go = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "DeckBuilder") { go = root; break; }
            if (go == null) go = new GameObject("DeckBuilder");
            return go.AddComponent<DeckBuilderController>();
        }

        /// <summary>The bar over a page: a title on the left, what the caller puts after it.</summary>
        private static Transform PageTopBar(Transform page, string title, float titleWidth)
        {
            var bar = UiFactory.Panel("TopBar", page, UiTheme.Panel);
            UiFactory.TopStretch(bar.rectTransform, 0, 0, 0, TopBarHeight);
            var layout = UiFactory.HStack(bar.gameObject, 12, 0, false, false, true, true, TextAnchor.MiddleLeft);
            layout.padding = new RectOffset(16, 16, 2, 6);
            var edge = UiFactory.Panel("Edge", bar.transform, UiTheme.LineStrong);
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            BottomStretch(edge.rectTransform, 0, 0, 0, Frame);
            if (title != null)
            {
                var t = UiFactory.Text("Title", bar.transform, title, F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
                UiFactory.Size(t.gameObject, prefW: titleWidth, minW: titleWidth, prefH: 40);
            }
            return bar.transform;
        }

        private static GameObject Page(string name, Transform canvas)
        {
            var page = UiFactory.Node(name, canvas);
            UiFactory.Stretch(UiFactory.Rect(page));
            return page;
        }

        // ---------- the first page: the saved decks ----------
        private static DeckListPageView BuildListPage(Transform canvas, DeckTileView tilePrefab)
        {
            var page = Page("ListPage", canvas);
            var v = page.AddComponent<DeckListPageView>();

            var bar = PageTopBar(page.transform, "UT CARD TACTICS · จัดเด็ค", 0);
            var title = bar.Find("Title").GetComponent<LayoutElement>();
            title.preferredWidth = -1; title.minWidth = -1; title.flexibleWidth = 1;
            v.NewButton = UiFactory.Button("NewButton", bar, "+ สร้างเด็คใหม่").Button;
            v.BackButton = UiFactory.Button("BackButton", bar, "กลับไปที่เกม").Button;

            // which deck and which Soul the next game is played with on the left, the Soul of the bot on the right
            var inUse = UiFactory.Node("InUse", page.transform);
            UiFactory.TopStretch(UiFactory.Rect(inUse), Margin, Margin, ContentTop, 40);
            UiFactory.HStack(inUse, 12, 0, false, false, true, true, TextAnchor.MiddleLeft);
            v.InUseText = UiFactory.Text("Text", inUse.transform,
                "เด็คที่ใช้เล่นตอนนี้: เด็คเริ่มต้น · " + ColorTag(UiTheme.OfSoul(SoulColor.Red)) + SoulDefinition.Get(SoulColor.Red).Name + "</color>",
                F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.InUseText.gameObject, prefH: Line);
            v.StarterSoulButton = UiFactory.Button("StarterSoulButton", inUse.transform, "เปลี่ยน Soul").Button;
            v.StarterSoulTooltip = v.StarterSoulButton.gameObject.AddComponent<TooltipTrigger>();
            v.StarterSoulTooltip.Text = "<b>Soul ของเด็คเริ่มต้น</b>\nเลือกสีของ Soul ที่คุณใช้เล่นกับเด็คเริ่มต้น";
            v.UseStarterButton = UiFactory.Button("UseStarterButton", inUse.transform, "ใช้เด็คเริ่มต้น").Button;
            v.UseStarterButton.gameObject.AddComponent<TooltipTrigger>().Text = "<b>เด็คเริ่มต้น</b>\nเกมต่อไปเล่นด้วยเด็คที่มากับเกม (บอทใช้เด็คนี้เสมอ)";
            var gap = UiFactory.Node("Gap", inUse.transform);
            UiFactory.Size(gap, flexW: 1, minW: 0);
            v.BotSoulText = UiFactory.Text("BotSoul", inUse.transform, "Soul ของบอท: " + SoulText.PickName(SoulPick.Random), F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.BotSoulText.gameObject, prefH: Line);
            v.BotSoulButton = UiFactory.Button("BotSoulButton", inUse.transform, "เปลี่ยน").Button;
            v.BotSoulButton.gameObject.AddComponent<TooltipTrigger>().Text = "<b>Soul ของบอท</b>\nเลือกสีของ Soul ที่บอทใช้ หรือให้สุ่มสีใหม่ทุกเกม";

            v.MessageText = UiFactory.Text("Message", page.transform, "", F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.MessageText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.TopStretch(v.MessageText.rectTransform, Margin, Margin, ContentTop + 48, Line);

            var label = UiFactory.ZoneLabel("Label", page.transform, "เด็คที่จัดไว้");
            UiFactory.TopStretch(label.rectTransform, Margin, Margin, ContentTop + 88, Line);

            // the tiles, four to a row; the scroll view ends over the folder line
            float listTop = ContentTop + 128;
            var sr = ListScroll("Decks", page.transform, out var content);
            var srt = (RectTransform)sr.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(Margin, BottomMargin + Line + 8);
            srt.offsetMax = new Vector2(-Margin, -listTop);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(TileWidth, TileHeight);
            grid.spacing = new Vector2(TileGap, TileGap);
            grid.padding = new RectOffset(0, (int)ScrollbarWidth + 4, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            v.Content = content;
            v.TilePrefab = tilePrefab;
            v.EmptyText = UiFactory.Text("Empty", sr.transform, "ยังไม่มีเด็คที่บันทึกไว้ · กด \"+ สร้างเด็คใหม่\" เพื่อเริ่มจัดเด็ค", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, true);
            UiFactory.Stretch(v.EmptyText.rectTransform, 40, 40, 40, 40);

            v.FolderText = UiFactory.Text("Folder", page.transform, "บันทึกไว้ที่ ...", F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.FolderText.overflowMode = TextOverflowModes.Ellipsis;
            BottomStretch(v.FolderText.rectTransform, Margin, Margin, BottomMargin, Line);
            return v;
        }

        // ---------- the Soul page: the five Souls to choose from ----------
        private static SoulPickPageView BuildSoulPage(Transform canvas, SoulLibrary souls)
        {
            var page = Page("SoulPage", canvas);
            var v = page.AddComponent<SoulPickPageView>();

            var bar = PageTopBar(page.transform, null, 0);
            v.BackButton = UiFactory.Button("BackButton", bar, "« กลับ").Button;
            v.TitleText = UiFactory.Text("Title", bar, "เด็คใหม่: เลือก Soul ที่จะใช้กับเด็คนี้ก่อน", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.TitleText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.TitleText.gameObject, flexW: 1, minW: 0, prefH: 40);
            var random = UiFactory.Button("RandomButton", bar, "สุ่มสีทุกเกม");
            v.RandomButton = random.Button;
            v.RandomSkin = random.Button.GetComponent<ButtonSkin>();
            random.Button.gameObject.AddComponent<TooltipTrigger>().Text = "<b>สุ่มสีทุกเกม</b>\nบอทได้ Soul สีใหม่ทุกครั้งที่เริ่มเกม";
            random.Button.gameObject.SetActive(false);   // only while the bot's Soul is chosen

            var note = UiFactory.Text("Note", page.transform, "Soul ใช้สกิลได้ 1 ครั้งต่อเทิร์น ใน Fight phase ของตัวเอง · สีของ Soul กำหนดว่าสกิลนั้นคืออะไร",
                F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            note.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.TopStretch(note.rectTransform, Margin, Margin, ContentTop, Line);

            // the five tiles side by side, in the middle of the page
            var row = UiFactory.Node("Tiles", page.transform);
            float rowWidth = SoulDefinition.Count * SoulTileWidth + (SoulDefinition.Count - 1) * TileGap;
            UiFactory.Place(UiFactory.Rect(row), TopCentre, TopCentre, new Vector2(0, -(ContentTop + Line + 8)), new Vector2(rowWidth, SoulTileHeight));
            UiFactory.HStack(row, TileGap, 0, false, true, true, true, TextAnchor.UpperLeft);
            for (int i = 0; i < SoulDefinition.Count; i++)
            {
                var colour = SoulDefinition.All[i].Color;
                v.Tiles[i] = BuildSoulTile(row.transform, colour, souls != null ? souls.ArtOf(colour) : null);
            }
            return v;
        }

        /// <summary>One Soul of the Soul page: picture, name, cost, what the skill does, and the button that picks it.</summary>
        private static SoulTileView BuildSoulTile(Transform parent, SoulColor colour, Sprite art)
        {
            var def = SoulDefinition.Get(colour);
            Color tint = UiTheme.OfSoul(colour);
            var content = UiFactory.Framed("Soul" + colour, parent, UiTheme.LineStrong, UiTheme.Panel, Frame, out var border, out _);
            UiFactory.Size(border.gameObject, prefW: SoulTileWidth, minW: SoulTileWidth);
            var v = border.gameObject.AddComponent<SoulTileView>();
            v.Colour = colour;
            v.Border = border;
            UiFactory.VStack(content.gameObject, 8, 8, true, false, true, true);

            var window = UiFactory.Framed("Art", content, UiTheme.Line, UiTheme.Panel2, ThinFrame, out var artBorder, out _);
            float box = SoulTileArt + 2 * ThinFrame + 4;
            UiFactory.Size(artBorder.gameObject, prefH: box, minH: box);
            v.ArtImage = UiFactory.Art("Picture", window, art);
            UiFactory.Place(v.ArtImage.rectTransform, Centre, Centre, Vector2.zero, new Vector2(SoulTileArt, SoulTileArt));

            var head = UiFactory.Node("Head", content);
            UiFactory.HStack(head, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            // flexH 0 said out loud: the mark of the current choice would otherwise make this row share
            // the room of the tile with the skill text, and the rows of that tile would stand lower
            UiFactory.Size(head, prefH: Line, minH: Line, flexH: 0);
            v.NameText = UiFactory.Text("Name", head.transform, def.Name, F1, tint, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.NameText.gameObject, flexW: 1, minW: 0, prefH: Line);
            var current = UiFactory.Tag("Current", head.transform, "ใช้อยู่", tint, UiTheme.Bg, out _, tint);
            UiFactory.Size(current.gameObject, prefH: TagHeight + 4, minH: TagHeight + 4);
            v.CurrentRoot = current.gameObject;
            v.CurrentRoot.SetActive(false);

            v.CostText = UiFactory.Text("Cost", content, "ค่าใช้: " + def.CostText, F1, UiTheme.Dt, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.CostText.gameObject, prefH: Line);
            Divider(content);
            v.SkillText = UiFactory.Text("Skill", content, SoulTileView.SkillLines(colour), F1, UiTheme.Text, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            UiFactory.Size(v.SkillText.gameObject, flexH: 1, minH: Line);
            v.PickButton = UiFactory.Button("PickButton", content, "เลือก", 44).Button;
            return v;
        }

        // ---------- the second page: one deck ----------
        private static DeckEditPageView BuildEditPage(Transform canvas, PoolCardView poolCard, DeckRowView deckRow)
        {
            var page = Page("EditPage", canvas);
            var v = page.AddComponent<DeckEditPageView>();

            var bar = PageTopBar(page.transform, null, 0);
            var back = TwoLabelButton("BackButton", bar, v.BackText, v.BackConfirmText);
            v.BackButton = back.Button; v.BackLabel = back.Label;
            var nameLabel = UiFactory.Text("NameLabel", bar, "ชื่อเด็ค", F1, UiTheme.Muted, TextAlignmentOptions.Right, FontStyles.Normal, false);
            UiFactory.Size(nameLabel.gameObject, prefW: 72, minW: 72, prefH: 40);   // fixed: a long message must not squeeze it
            v.NameInput = InputBox("NameInput", bar, "พิมพ์ชื่อเด็ค", NameInputWidth);
            v.MessageText = UiFactory.Text("Message", bar, "", F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.MessageText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.MessageText.gameObject, flexW: 1, minW: 0, prefH: 40);
            var delete = TwoLabelButton("DeleteButton", bar, v.DeleteText, v.DeleteConfirmText);
            v.DeleteButton = delete.Button; v.DeleteLabel = delete.Label;
            var save = UiFactory.Button("SaveButton", bar, "บันทึก");
            v.SaveButton = save.Button;
            v.SaveSkin = save.Button.GetComponent<ButtonSkin>();
            v.PlayButton = UiFactory.Button("PlayButton", bar, "บันทึกแล้วเล่น").Button;
            v.PlayButton.gameObject.AddComponent<TooltipTrigger>().Text = "<b>บันทึกแล้วเล่น</b>\nเกมต่อไปคุณใช้เด็คนี้ บอทใช้เด็คเริ่มต้น · กดได้เมื่อเด็คครบทุกส่วน";

            v.Summary = BuildSummary(page.transform);
            v.Pool = BuildPool(page.transform, poolCard);
            v.Preview = BuildDeckPreview(page.transform);
            v.Contents = BuildContents(page.transform, deckRow);
            v.Zoom = BuildCardZoom(page.transform);   // last: over everything else of the page
            return v;
        }

        /// <summary>A block with a thick frame, hung between the top bar and the bottom margin.</summary>
        private static RectTransform Column(string name, Transform parent, float left, float right, float width, float top, out Image border)
        {
            var content = UiFactory.Framed(name, parent, UiTheme.LineStrong, UiTheme.Panel, Frame, out border, out _);
            var rt = border.rectTransform;
            if (width > 0)
            {
                bool fromRight = left < 0;
                rt.anchorMin = new Vector2(fromRight ? 1 : 0, 0); rt.anchorMax = new Vector2(fromRight ? 1 : 0, 1); rt.pivot = new Vector2(fromRight ? 1 : 0, 1);
                rt.offsetMin = new Vector2(fromRight ? -right - width : left, BottomMargin);
                rt.offsetMax = new Vector2(fromRight ? -right : left + width, -top);
            }
            else
            {
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(left, BottomMargin);
                rt.offsetMax = new Vector2(-right, -top);
            }
            return content;
        }

        // ---------- left: the summary ----------
        private static DeckSummaryView BuildSummary(Transform page)
        {
            var content = Column("Summary", page, Margin, 0, SummaryWidth, ContentTop, out var border);
            var v = border.gameObject.AddComponent<DeckSummaryView>();
            UiFactory.VStack(content.gameObject, 8, 8, true, false, true, true);

            // the Soul the deck is made for, and the button that opens the Soul page to change it
            var soulRow = UiFactory.Node("Soul", content);
            UiFactory.HStack(soulRow, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(soulRow, prefH: 40, minH: 40);
            v.SoulImage = UiFactory.Art("Art", soulRow.transform, _sampleSoulArt);
            UiFactory.Size(v.SoulImage.gameObject, prefW: Line, minW: Line, prefH: Line, minH: Line);
            v.SoulNameText = UiFactory.Text("Name", soulRow.transform, SoulDefinition.Get(SoulColor.Red).Name, F1, UiTheme.OfSoul(SoulColor.Red), TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.SoulNameText.raycastTarget = true;   // the pointer on the name shows what the skill does
            UiFactory.Size(v.SoulNameText.gameObject, flexW: 1, minW: 0, prefH: Line);
            v.SoulTooltip = v.SoulNameText.gameObject.AddComponent<TooltipTrigger>();
            v.SoulTooltip.Text = SoulText.Tooltip(SoulColor.Red);
            v.SoulButton = UiFactory.Button("SoulButton", soulRow.transform, "เปลี่ยน").Button;
            v.SoulButton.gameObject.AddComponent<TooltipTrigger>().Text = "<b>เปลี่ยน Soul</b>\nเลือกสีอื่นให้เด็คนี้ · การ์ดที่เป็นของ Soul สีเดิมต้องเอาออกก่อนจึงจะเล่นได้";
            Divider(content);

            UiFactory.ZoneLabel("MainLabel", content, "เด็คหลัก");
            v.MainCountText = UiFactory.Text("MainCount", content, "0/30", F2, UiTheme.Text, TextAlignmentOptions.CaplineLeft, FontStyles.Normal, false);
            UiFactory.Size(v.MainCountText.gameObject, prefH: 48);
            var track = UiFactory.Panel("MainBar", content, UiTheme.Line);
            UiFactory.Size(track.gameObject, prefW: SummaryWidth - 2 * Frame - 16, prefH: 8, minH: 8);
            var fill = UiFactory.Panel("Fill", track.transform, UiTheme.Text);
            v.MainBarFill = fill.rectTransform;
            UiFactory.Place(v.MainBarFill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 8));
            v.MainBarFill.anchorMin = new Vector2(0, 0); v.MainBarFill.anchorMax = new Vector2(0, 1); v.MainBarFill.sizeDelta = new Vector2(0, 0);

            // what the main deck is made of, a line each ("Monster 18 ใบ" and "Action 12 ใบ" do not fit side by side)
            v.MonsterText = UiFactory.Text("Monster", content, "Monster 0 ใบ", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.MonsterText.gameObject, prefH: Line);
            v.ActionText = UiFactory.Text("Action", content, "Action 0 ใบ", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.ActionText.gameObject, prefH: Line);

            Divider(content);
            UiFactory.ZoneLabel("GaugeLabel", content, "Monster ตามค่า D");
            v.Gauge = BuildGauge(content);

            Divider(content);
            v.ItemText = UiFactory.Text("Item", content, "ไอเทม 0/10", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.ItemText.gameObject, prefH: Line);
            v.ItemText.gameObject.SetActive(false);   // items: bought in the shop, no part of a deck
            v.FieldText = UiFactory.Text("Field", content, "Field 0/3", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.FieldText.gameObject, prefH: Line);
            v.BossText = UiFactory.Text("Boss", content, "Boss 0/1", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.BossText.gameObject, prefH: Line);

            Divider(content);
            v.StatusText = UiFactory.Text("Status", content, "ขาด เด็คหลัก 30 · ไอเทม 10 · Field 3 · Boss 1", F1, UiTheme.Muted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            UiFactory.Size(v.StatusText.gameObject, flexH: 1);
            return v;
        }

        /// <summary>Eleven columns, D 0 to 10: the number on top, the bar growing up from the bottom, the D value under it.</summary>
        private static CostGaugeView BuildGauge(Transform parent)
        {
            var root = UiFactory.Node("Gauge", parent);
            var v = root.AddComponent<CostGaugeView>();
            v.MaxBarHeight = GaugeBarArea;
            UiFactory.HStack(root, 0, 0, false, true, true, true, TextAnchor.UpperLeft);
            UiFactory.Size(root, prefH: 2 * Line + GaugeBarArea + 4, minH: 2 * Line + GaugeBarArea + 4);
            int[] sample = { 0, 1, 4, 6, 3, 2, 1, 0, 0, 0, 0 };
            int max = 6;
            for (int i = 0; i < CostGaugeView.Columns; i++)
            {
                var column = UiFactory.Node("D" + i, root.transform);
                UiFactory.Size(column, prefW: GaugeColumn, minW: GaugeColumn);
                UiFactory.VStack(column, 2, 0, true, false, true, true, TextAnchor.UpperCenter);
                v.Counts[i] = UiFactory.Text("Count", column.transform, sample[i] > 0 ? sample[i].ToString() : "", F1, UiTheme.Text, TextAlignmentOptions.Capline, FontStyles.Normal, false);
                UiFactory.Size(v.Counts[i].gameObject, prefH: Line);
                var area = UiFactory.Node("Area", column.transform);
                UiFactory.Size(area, prefH: GaugeBarArea, minH: GaugeBarArea);
                var bar = UiFactory.Panel("Bar", area.transform, UiTheme.Dt);
                float h = sample[i] == 0 ? 0 : Mathf.Round(sample[i] * GaugeBarArea / max * 0.5f) * 2f;
                UiFactory.Place(bar.rectTransform, BottomCentre, BottomCentre, Vector2.zero, new Vector2(GaugeBarWidth, h));
                v.Bars[i] = bar.rectTransform;
                var label = UiFactory.Text("Label", column.transform, i.ToString(), F1, UiTheme.Muted, TextAlignmentOptions.Capline, FontStyles.Normal, false);
                UiFactory.Size(label.gameObject, prefH: Line);
            }
            return v;
        }

        // ---------- centre: search, type buttons, the pool ----------
        private static CardPoolView BuildPool(Transform page, PoolCardView poolCard)
        {
            float left = Margin + SummaryWidth + DbColumnGap;
            float right = Margin + RightWidth + DbColumnGap;
            var content = Column("Pool", page, left, right, 0, ContentTop, out var border);
            var v = border.gameObject.AddComponent<CardPoolView>();
            UiFactory.VStack(content.gameObject, 8, 8, true, false, true, true);

            var search = UiFactory.Node("Search", content);
            UiFactory.HStack(search, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(search, prefH: 40, minH: 40);
            v.SearchInput = InputBox("SearchInput", search.transform, "ค้นหา: ชื่อ, เอฟเฟกต์ หรือ D2", -1);
            v.ResultText = UiFactory.Text("Result", search.transform, "7/7 ใบ", F1, UiTheme.Muted, TextAlignmentOptions.Right, FontStyles.Normal, false);
            UiFactory.Size(v.ResultText.gameObject, prefW: 128, minW: 128, prefH: 40);

            var filters = UiFactory.Node("Filters", content);
            UiFactory.HStack(filters, 6, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(filters, prefH: 40, minH: 40);
            string[] labels = { "ทั้งหมด", "Monster", "Action", "Item", "Field", "Boss" };
            for (int i = 0; i < labels.Length; i++)
            {
                var b = UiFactory.Button("Filter" + ((CardPoolView.Filter)i), filters.transform, labels[i]);
                v.FilterButtons[i] = b.Button;
                if (i == 0) foreach (var g in b.Button.GetComponent<ButtonSkin>().Graphics) g.color = UiTheme.Text;   // the chosen one is white
            }
            v.FilterButtons[0].GetComponent<ButtonSkin>().Normal = UiTheme.Text;

            var sr = ListScroll("Cards", content, out var cards);
            UiFactory.Size(sr.gameObject, flexH: 1, minH: PoolCardHeight);
            var grid = cards.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CardWidth, PoolCardHeight);
            grid.spacing = new Vector2(PoolGap, 8);
            grid.padding = new RectOffset(0, (int)ScrollbarWidth + 4, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            v.Content = cards;
            v.CardPrefab = poolCard;
            v.CardsRoot = sr.gameObject;
            v.EmptyText = UiFactory.Text("Empty", sr.transform, "ไม่มีการ์ดที่ตรงกับการค้นหา", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, true);
            UiFactory.Stretch(v.EmptyText.rectTransform, 40, 40, 40, 40);
            v.EmptyText.gameObject.SetActive(false);
            BuildPoolItems(content, v);
            return v;
        }

        // the lines of the pool's item list are as wide as those of the game's shop: heart, name, price
        private static float PoolItemWidth => ItemMenuWidth - 2 * Frame - 2 * ItemMenuPadding;

        /// <summary>
        /// What the pool shows in place of its cards while the Item button is chosen: every item as a
        /// line of words in the style of the game's shop (a red heart in front of the item it is on,
        /// the name, the price on the right), no pictures, and under the list where items come from.
        /// It comes after the card grid in the pool's column; saved hidden, as the cards are shown first.
        /// </summary>
        private static void BuildPoolItems(Transform content, CardPoolView v)
        {
            var root = UiFactory.Node("Items", content);
            UiFactory.Size(root, flexH: 1, minH: PoolCardHeight);
            UiFactory.VStack(root, 8, 0, true, false, true, true);
            v.ItemsRoot = root;

            var sr = ListScroll("List", root.transform, out var list);
            UiFactory.Size(sr.gameObject, flexH: 1, minH: 2 * Line);
            var layout = UiFactory.VStack(list.gameObject, 0, 0, false, false, true, true);
            layout.padding = new RectOffset(0, (int)ScrollbarWidth + 4, 0, 0);
            v.ItemList = list;
            v.ItemRowTemplate = BuildItemMenuLine("Row", list, "Dog Bone", "1 G", UiTheme.Text, ShopPriceWidth);
            UiFactory.Size(v.ItemRowTemplate.gameObject, prefW: PoolItemWidth, minW: PoolItemWidth, flexW: 0);   // not across the whole column: the price stays near the name
            v.ItemRowTemplate.gameObject.SetActive(false);   // the view makes a copy of it for each item
            v.ItemEmptyText = UiFactory.Text("Empty", sr.transform, ItemText.PoolEmpty, F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, true);
            UiFactory.Stretch(v.ItemEmptyText.rectTransform, 40, 40, 40, 40);
            v.ItemEmptyText.gameObject.SetActive(false);

            Divider(root.transform);
            v.ItemNoteText = UiFactory.Text("Note", root.transform, ItemText.PoolNote, F1, UiTheme.Muted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            UiFactory.Size(v.ItemNoteText.gameObject, flexH: 0);
            root.SetActive(false);
        }

        /// <summary>
        /// Puts the item list into the deck builder's card pool as it is, without rebuilding the rest
        /// of its UI: the Item button is shown, and the list it opens (Pool/.../Items, after the card
        /// grid) is made again (an old one is replaced) and given to the pool. Everything else in the
        /// scene stays as it was.
        /// </summary>
        [MenuItem("UTCG/Add Item List To Deck Builder")]
        public static void AddItemListToDeckBuilderMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddItemListToDeckBuilder();
        }

        /// <summary>The batch-mode form of the menu item: -executeMethod UTCG.EditorTools.UtcgUiBuilder.AddItemListToDeckBuilder</summary>
        public static void AddItemListToDeckBuilder()
        {
            var scene = EditorSceneManager.OpenScene(DeckBuilderScenePath, OpenSceneMode.Single);
            UiFactory.Font = EnsureFont();
            var pool = Object.FindFirstObjectByType<CardPoolView>(FindObjectsInactive.Include);
            var cards = pool != null && pool.Content != null ? pool.Content.GetComponentInParent<ScrollRect>(true) : null;
            if (cards == null)
            {
                Debug.LogError("UTCG: " + DeckBuilderScenePath + " has no card pool. Use UTCG > Rebuild Deck Builder UI instead.");
                return;
            }
            var content = cards.transform.parent;
            var old = content.Find("Items");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            pool.CardsRoot = cards.gameObject;
            BuildPoolItems(content, pool);
            UiFactory.SetLayerRecursively(pool.ItemsRoot, UiLayer);
            var itemButton = pool.FilterButtons[(int)CardPoolView.Filter.Item];
            if (itemButton != null) itemButton.gameObject.SetActive(true);

            EditorUtility.SetDirty(pool);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, DeckBuilderScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("UTCG: item list added to the card pool of " + DeckBuilderScenePath);
        }

        // ---------- right, top: the card under the pointer ----------
        private static CardPreviewView BuildDeckPreview(Transform page)
        {
            var root = UiFactory.Node("CardPreview", page);
            UiFactory.Place(UiFactory.Rect(root), TopRightCorner, TopRightCorner, new Vector2(-Margin, -ContentTop), new Vector2(RightWidth, DbPreviewHeight));
            var v = root.AddComponent<CardPreviewView>();
            var empty = UiFactory.Frame("Empty", root.transform, UiTheme.Line, Frame);
            var emptyText = UiFactory.Text("Hint", empty.transform, DbPreviewHint, F1, UiTheme.LineStrong, TextAlignmentOptions.Center, FontStyles.Normal, true);
            UiFactory.Stretch(emptyText.rectTransform, 20, 20, 20, 20);
            v.EmptyRoot = empty.gameObject;
            v.Face = BuildCardFace(root.transform);
            UiFactory.Stretch((RectTransform)v.Face.transform);
            v.Face.gameObject.SetActive(false);
            return v;
        }

        // ---------- over the page: the pool card that is looked at, and its related cards ----------
        /// <summary>
        /// The layer a left click on a pool card opens (CardZoomView): the page goes dark and the
        /// card stands in the middle of the screen in full, the cards it has to do with beside it
        /// under a label. The dark image takes every click, so nothing under it can be pressed, and
        /// the view closes on any of them. Saved hidden.
        /// </summary>
        private static CardZoomView BuildCardZoom(Transform page)
        {
            var root = UiFactory.Node("CardZoom", page);
            UiFactory.Stretch(UiFactory.Rect(root));
            var v = root.AddComponent<CardZoomView>();

            var dim = UiFactory.Panel("Panel", root.transform, UiTheme.OverlayDim, true);
            UiFactory.Stretch(dim.rectTransform);
            v.Panel = dim.gameObject;

            // the cards in a row in the middle; a related slot that is hidden leaves the others centred
            float slotHeight = ZoomLabel + PreviewHeight;
            var row = UiFactory.Node("Cards", dim.transform);
            var rowRect = UiFactory.Rect(row);
            rowRect.anchorMin = new Vector2(0, 0.5f); rowRect.anchorMax = new Vector2(1, 0.5f); rowRect.pivot = Centre;
            rowRect.anchoredPosition = Vector2.zero; rowRect.sizeDelta = new Vector2(0, slotHeight);
            UiFactory.HStack(row, ZoomGap, 0, false, false, true, true, TextAnchor.MiddleCenter);

            v.Main = BuildZoomSlot(row.transform, "Main", "การ์ดที่เลือก", UiTheme.Text, out _);
            v.Related = new CardFaceView[ZoomRelatedSlots];
            v.RelatedSlots = new GameObject[ZoomRelatedSlots];
            for (int i = 0; i < ZoomRelatedSlots; i++)
                v.Related[i] = BuildZoomSlot(row.transform, "Related" + i, "การ์ดที่เกี่ยวข้อง", UiTheme.Dt, out v.RelatedSlots[i]);

            var hint = UiFactory.Text("Hint", dim.transform, "คลิกที่ใดก็ได้ หรือกด Esc เพื่อปิด", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Place(hint.rectTransform, Centre, TopCentre, new Vector2(0, -(slotHeight * 0.5f + 16)), new Vector2(800, Line));

            dim.gameObject.SetActive(false);
            return v;
        }

        /// <summary>One card of the zoom layer: a label, and under it a card in full, as large as the card preview of the game.</summary>
        private static CardFaceView BuildZoomSlot(Transform row, string name, string label, Color labelColour, out GameObject slot)
        {
            slot = UiFactory.Node(name, row);
            float height = ZoomLabel + PreviewHeight;
            UiFactory.Size(slot, prefW: RightWidth, minW: RightWidth, prefH: height, minH: height, flexW: 0, flexH: 0);
            var text = UiFactory.Text("Label", slot.transform, label, F1, labelColour, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.TopStretch(text.rectTransform, 0, 0, 0, Line);
            var face = BuildCardFace(slot.transform);
            UiFactory.Stretch((RectTransform)face.transform, 0, ZoomLabel, 0, 0);
            return face;
        }

        /// <summary>
        /// Puts the CardZoom layer into the deck builder's edit page as it is, without rebuilding the
        /// rest of its UI (an old one is replaced), gives the PoolCard prefab the component that hears
        /// the right mouse button, and makes the hint of the empty card preview say what the two
        /// mouse buttons do. Everything else in the scene and the prefab stays as it was.
        /// </summary>
        [MenuItem("UTCG/Add Card Zoom To Deck Builder")]
        public static void AddCardZoomToDeckBuilderMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddCardZoomToDeckBuilder();
        }

        /// <summary>The batch-mode form of the menu item: -executeMethod UTCG.EditorTools.UtcgUiBuilder.AddCardZoomToDeckBuilder</summary>
        public static void AddCardZoomToDeckBuilder()
        {
            var scene = EditorSceneManager.OpenScene(DeckBuilderScenePath, OpenSceneMode.Single);
            UiFactory.Font = EnsureFont();
            var page = Object.FindFirstObjectByType<DeckEditPageView>(FindObjectsInactive.Include);
            if (page == null)
            {
                Debug.LogError("UTCG: " + DeckBuilderScenePath + " has no edit page. Use UTCG > Rebuild Deck Builder UI instead.");
                return;
            }
            var ctrl = Object.FindFirstObjectByType<DeckBuilderController>(FindObjectsInactive.Include);
            _sampleUnitArt = ctrl != null && ctrl.Cards != null ? SampleArt(ctrl.Cards, CardType.Monster) : null;

            var old = page.transform.Find("CardZoom");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            page.Zoom = BuildCardZoom(page.transform);
            UiFactory.SetLayerRecursively(page.Zoom.gameObject, UiLayer);

            if (page.Preview != null && page.Preview.EmptyRoot != null)
            {
                var hint = page.Preview.EmptyRoot.GetComponentInChildren<TextMeshProUGUI>(true);
                if (hint != null) { hint.text = DbPreviewHint; EditorUtility.SetDirty(hint); }
            }

            // the pool card: the right mouse button, next to the Button that hears the left one
            string prefabPath = PrefabDir + "/PoolCard.prefab";
            if (File.Exists(prefabPath))
            {
                var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var card = prefab.GetComponent<PoolCardView>();
                    if (card != null && card.RightClick == null && card.Card != null && card.Card.Button != null)
                    {
                        card.RightClick = card.Card.Button.gameObject.GetComponent<RightClickArea>();
                        if (card.RightClick == null) card.RightClick = card.Card.Button.gameObject.AddComponent<RightClickArea>();
                        PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }

            EditorUtility.SetDirty(page);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, DeckBuilderScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("UTCG: card zoom added to the edit page of " + DeckBuilderScenePath);
        }

        // ---------- right, under the preview: what the deck holds ----------
        private static DeckContentsView BuildContents(Transform page, DeckRowView rowPrefab)
        {
            var content = Column("Contents", page, -1, Margin, RightWidth, ContentTop + DbPreviewHeight + 8, out var border);
            var v = border.gameObject.AddComponent<DeckContentsView>();
            UiFactory.VStack(content.gameObject, 4, 8, true, false, true, true);
            UiFactory.ZoneLabel("Label", content, "การ์ดในเด็ค");

            var sr = ListScroll("List", content, out var list);
            UiFactory.Size(sr.gameObject, flexH: 1, minH: 2 * RowHeight);
            var layout = UiFactory.VStack(list.gameObject, 4, 0, true, false, true, true);
            layout.padding = new RectOffset(0, (int)ScrollbarWidth + 4, 0, 4);
            string[] samples = { "เด็คหลัก 0/30", "ไอเทม 0/10", "Field 0/3", "Boss 0/1" };
            for (int i = 0; i < 4; i++)
            {
                v.Headers[i] = UiFactory.Text("Header" + i, list, samples[i], F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
                UiFactory.Size(v.Headers[i].gameObject, prefH: Line);
                var rows = UiFactory.Node("Rows" + i, list);
                UiFactory.VStack(rows, 4, 0, true, false, true, true);
                v.Lists[i] = UiFactory.Rect(rows);
                var none = UiFactory.Text("Empty" + i, list, "  ยังไม่มีการ์ด", F1, UiTheme.LineStrong, TextAlignmentOptions.Left, FontStyles.Normal, false);
                UiFactory.Size(none.gameObject, prefH: Line);
                v.Empties[i] = none.gameObject;
                if (SavedDeck.HasSection((DeckSection)i)) continue;
                v.Headers[i].gameObject.SetActive(false);   // items: bought in the shop, no part of a deck
                rows.SetActive(false);
                none.gameObject.SetActive(false);
            }
            v.RowPrefab = rowPrefab;
            return v;
        }
    }
}
