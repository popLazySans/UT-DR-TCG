// UtcgUiBuilder.cs — generates the default UI *into assets*: the Canvas hierarchy of
// Assets/Scenes/Game.unity, the prefabs in Assets/Prefabs/UI and the font assets in
// Assets/Fonts. The game itself builds nothing at runtime; it only uses what is saved in
// the scene, so the scene and the prefabs are where the UI is edited.
// It also makes sure the card assets exist (UtcgCardAssetBuilder) and gives the scene's
// GameController the Card Library; card assets that are already there are left alone. The
// "Game" object gets a GameFeelConfig (timings and looks) if it has none; an existing one
// keeps its values. The pictures of the Souls are in the Soul Library asset (Assets/Souls):
// the controller is given that asset unless it has one already. The builder never picks a
// Soul picture by itself: a Soul Library it has to create starts without pictures, and the
// views show what is assigned in it.
//
// Menu: UTCG > Rebuild UI In Scene (resets layout). Run it only to get the default
// arrangement back — it replaces the Canvas and the prefabs and so throws away any
// manual changes to them.
//
//   Unity.exe -batchmode -projectPath <project> -executeMethod UTCG.EditorTools.UtcgUiBuilder.Rebuild -quit
//
// Menu: UTCG > Add Item Menu To Scene puts only the item menu (ItemMenuView) into the scene,
// or makes it again, and leaves the rest of the scene as it is (batch mode: ...UtcgUiBuilder.AddItemMenu).
//
// The look is a pixel UI: one pixel font (UtcgPixelFontBuilder) in two sizes, square
// frames two font pixels thick, pixel drawings for the cards. Everything sits on even
// canvas units, so at 1600x900 every font pixel is exactly 2x2 screen pixels.
//
// Default arrangement (1600x900):
//   left    the bot's piles (deck, item deck, boss) from the top, the field deck and the
//           current field card in the middle, the player's piles (boss, item deck, deck)
//           down to the bottom
//   centre  the board, as large as fits between the top bar and the hand, and the hand;
//           beside the board the Killed zone (left) and the Actived zone (right) of each
//           side, the bot's level with the top row and the player's with the bottom row.
//           The zone viewer has the rectangle of the board and lies in front of it; the item
//           menu is a smaller box in the middle of the board, also in front of it
//   right   the LOG button, the card preview under it (the open log drawer lies in front
//           of the preview, and the card that is being used in front of both), the hint,
//           the Soul bar (the player's Soul and the buttons of its skill), D and the phase
//           button in the bottom corner
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.EditorTools
{
    // The deck builder scene is built by the same class: UtcgDeckBuilderUiBuilder.cs.
    public static partial class UtcgUiBuilder
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";
        public const string PrefabDir = "Assets/Prefabs/UI";
        public const string FontDir = "Assets/Fonts";
        /// <summary>The smooth font: what the pixel font falls back on for characters it does not have.</summary>
        public const string FontPath = FontDir + "/UTCG Font SDF.asset";
        public const string SoulDir = "Assets/Souls";
        /// <summary>Where a Soul Library is made when the project has none. One that exists is found wherever it lies (EnsureSoulLibrary).</summary>
        public const string SoulLibraryPath = SoulDir + "/Soul Library.asset";

        // The UI is Thai, so the fonts must have Thai glyphs; TMP's LiberationSans has none.
        // The smooth font asset is a "Dynamic OS" one: it rasterises glyphs from a font installed
        // on the machine (looked up by family name), so no font file is copied into the project.
        private static readonly string[] OsFontCandidates = { "Leelawadee UI", "Leelawadee", "Tahoma", "Segoe UI", "Arial" };
        private static readonly string[] OsFallbackCandidates = { "Segoe UI Emoji", "Segoe UI Symbol" };
        private const char ThaiProbe = (char)0x0E01;

        // ---- text: two sizes, see UiFactory ----
        private const float F1 = UiFactory.TextSize, F2 = UiFactory.BigTextSize;
        private const float Line = UiFactory.LineHeight, BigLine = UiFactory.BigLineHeight;

        // ---- default arrangement, in canvas units at the reference resolution (all even) ----
        private static readonly Vector2 ReferenceResolution = new Vector2(1600, 900);
        private const float Margin = 16f;           // screen edge to the blocks, left and right
        private const float BottomMargin = 12f;
        private const float TopBarHeight = 48f;
        private const float ContentTop = TopBarHeight + 12f;
        private const float Frame = 4f;             // frames of the main blocks: two font pixels
        private const float ThinFrame = 2f;         // frames inside a block, and of small buttons
        private const float TagHeight = 22f;        // the small plates: NEW, the cost on a hand card

        // left column: the piles
        private const float DeckWidth = 272f, DeckHeight = 96f, DeckGap = 8f;
        private const float PileInset = 6f;         // room for the cards drawn under the top card of a pile
        private const float FieldDeckWidth = 124f, FieldCardWidth = 140f, FieldCardHeight = 188f;
        private static float DeckStackHeight => 3 * DeckHeight + 2 * DeckGap;

        // centre: the board and the hand under it, both in the middle of the room between the side columns.
        // The cell is the largest square that keeps the 6 rows clear of the top bar and the hand:
        // a larger board needs a lower hand or top bar first.
        private const float CellSize = 100f, CellGap = 4f, BoardBorder = 4f;
        private const float CellArt = 48f;          // a 16-pixel drawing three times its size
        private const float CardWidth = 136f, CardHeight = 172f, CardGap = 6f;   // 128 inside: eight letters ("Annoying")
        private const float CardArt = 64f;
        private const float CardCostWidth = 28f;    // the cost plate of a hand card: one letter (16) and its frame, inside the 32 left of the art
        private const float CentreWidth = 848f;     // the hand: 6 cards fit before it scrolls
        private const float HandHeight = CardHeight + 12f;

        // beside the board: the Killed and the Actived zone of each side, and the viewer that shows their cards
        private const float ZoneWidth = 142f, ZoneHeight = 124f;   // 134 inside the frame: "ACTIVED" is 112
        private const float ZoneGap = 12f;                          // from a pile to the board; the side columns are as far away
        private const int ZoneColumns = 3;                          // cards in a row of the zone viewer: what the width of the board holds
        private const float ZoneCardGap = 16f;

        // right column, top to bottom: LOG button, card preview, hint, Soul bar, D, phase button
        private const float RightWidth = 432f, RightGap = 8f;   // 27 letters of the monospaced Latin
        private const float LogButtonHeight = 44f;
        private const float PreviewHeight = 416f;
        private const float PreviewArt = 96f;
        private const float LogCover = 4f;          // the open log drawer reaches this far past the card preview on every side
        private const float PlayedHeader = 64f;     // title and time bar over the card that is being used: leaves its effect box six whole lines
        private const float PlayedInset = 12f;
        private const float HintHeight = 152f;      // four lines, and 24 over them for the marks of the first
        private const float SoulBarHeight = 40f;
        private const float DBarHeight = 32f, TurnPanelGap = 8f, PhaseButtonHeight = 104f;

        private static float BoardWidth => GameState.Cols * CellSize + (GameState.Cols - 1) * CellGap + 2 * CellGap + 2 * BoardBorder;
        private static float BoardHeight => GameState.Rows * CellSize + (GameState.Rows - 1) * CellGap + 2 * CellGap + 2 * BoardBorder;
        private static float TurnPanelHeight => DBarHeight + TurnPanelGap + PhaseButtonHeight;
        private static float PreviewTop => ContentTop + LogButtonHeight + RightGap;
        private static float HalfWidth => ReferenceResolution.x * 0.5f;
        // the middle of the room between the left and the right column, measured from the middle of the
        // canvas (the same on every screen width, because both columns hang on their own screen edge)
        private static float CentreOffset => (Margin + DeckWidth + ReferenceResolution.x - Margin - RightWidth) * 0.5f - HalfWidth;

        // anchors / pivots
        private static readonly Vector2 TopLeftCorner = new Vector2(0, 1);
        private static readonly Vector2 BottomLeftCorner = new Vector2(0, 0);
        private static readonly Vector2 MiddleLeft = new Vector2(0, 0.5f);
        private static readonly Vector2 TopCentre = new Vector2(0.5f, 1);
        private static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 BottomCentre = new Vector2(0.5f, 0);
        private static readonly Vector2 TopRightCorner = new Vector2(1, 1);
        private static readonly Vector2 BottomRightCorner = new Vector2(1, 0);

        private const int UiLayer = 5;

        [MenuItem("UTCG/Rebuild UI In Scene (resets layout)")]
        public static void RebuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            bool ok = EditorUtility.DisplayDialog("Rebuild UI",
                "This replaces the Canvas in " + ScenePath + " and the prefabs in " + PrefabDir + " with the default UI.\n\n" +
                "Every manual change to that Canvas and those prefabs will be lost.", "Rebuild", "Cancel");
            if (!ok) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Rebuild();
        }

        /// <summary>Builds the font assets (if missing), the prefabs and the scene UI, and saves them.</summary>
        public static void Rebuild()
        {
            // The scene is opened first: opening one unloads every asset nothing refers to yet,
            // which would turn freshly saved prefabs and the font into dead references.
            Scene scene;
            if (File.Exists(ScenePath)) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
            {
                EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            UiFactory.Font = EnsureFont();
            // the cards the scene plays with, and the pictures the views show as samples
            var library = UtcgCardAssetBuilder.EnsureCards();
            _sampleUnitArt = SampleArt(library, CardType.Monster);
            _sampleFieldArt = SampleArt(library, CardType.Field);
            var souls = EnsureSoulLibrary();
            _sampleSoulArt = souls.ArtOf(SoulColor.Red);
            EnsureFolder(PrefabDir);
            var floatText = BuildFloatTextPrefab();
            var cell = BuildCellPrefab(floatText);
            var card = BuildCardPrefab();
            var deckBlock = BuildDeckBlockPrefab();
            var zonePile = BuildZonePilePrefab();

            BuildScene(scene, cell, card, deckBlock, zonePile, library, souls);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("UTCG: UI rebuilt into " + ScenePath + " (font: " + (UiFactory.Font != null ? UiFactory.Font.name : "none") + ")");
        }

        // pictures put into the saved scene and prefabs; at runtime the views replace the samples
        private static Sprite _sampleUnitArt, _sampleFieldArt, _sampleSoulArt;

        /// <summary>
        /// The Soul Library asset both scenes take the pictures of the Souls from. It is never looked
        /// up by its file name, so it can be moved or renamed: first comes the one the open scene is
        /// already wired to ("Souls" of its controller, what the user set), then the Soul Library of
        /// the project wherever it lies (found by its type). Only where there is none an empty one is
        /// made at SoulLibraryPath, and a warning says to assign the pictures in its Inspector (the
        /// builder does not go looking for picture files).
        /// </summary>
        internal static SoulLibrary EnsureSoulLibrary()
        {
            var game = Object.FindFirstObjectByType<GameController>(FindObjectsInactive.Include);
            if (game != null && game.Souls != null) return game.Souls;
            var deckBuilder = Object.FindFirstObjectByType<DeckBuilderController>(FindObjectsInactive.Include);
            if (deckBuilder != null && deckBuilder.Souls != null) return deckBuilder.Souls;

            var paths = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(SoulLibrary))) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            paths.Sort(string.CompareOrdinal);
            foreach (var path in paths)
            {
                var found = AssetDatabase.LoadAssetAtPath<SoulLibrary>(path);
                if (found == null) continue;
                if (paths.Count > 1)
                    Debug.LogWarning("UTCG: the project has " + paths.Count + " Soul Library assets; the scene is wired to " + path +
                        ". To use another one, drag it into \"Souls\" of the scene's controller.", found);
                return found;
            }

            EnsureFolder(SoulDir);
            var souls = ScriptableObject.CreateInstance<SoulLibrary>();
            AssetDatabase.CreateAsset(souls, SoulLibraryPath);
            AssetDatabase.SaveAssets();
            Debug.LogWarning("UTCG: created " + SoulLibraryPath + " without pictures. Select it and assign a sprite to each Soul colour; " +
                "until then the Souls are shown without a picture.", souls);
            return souls;
        }

        /// <summary>Art of the first card of that type that has any: the sample content of a prefab.</summary>
        private static Sprite SampleArt(CardLibrary library, CardType type)
        {
            foreach (var card in library.cards)
                if (card != null && card.cardType == type && card.StillArt != null) return card.StillArt;
            return null;
        }

        // =====================================================================
        // fonts
        // =====================================================================

        /// <summary>
        /// The font of the UI: the pixel font, with the smooth font behind it for characters the
        /// pixel font lacks. Where the pixel font cannot be made (its source font is not installed)
        /// the smooth font is used alone. Font assets that exist are never replaced.
        /// </summary>
        internal static TMP_FontAsset EnsureFont()
        {
            var smooth = EnsureSmoothFont();
            var pixel = UtcgPixelFontBuilder.EnsureFont(new[] { smooth });
            return pixel != null ? pixel : smooth;
        }

        private static TMP_FontAsset EnsureSmoothFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing != null) return existing;   // never overwrite a font the user put there

            TMP_FontAsset main = null;
            foreach (var family in OsFontCandidates)
            {
                var fa = TMP_FontAsset.CreateFontAsset(family, "Regular", 90);
                if (fa == null) continue;
                // must actually be able to rasterise Thai, otherwise try the next candidate
                if (fa.HasCharacter(ThaiProbe, false, true)) { main = fa; break; }
                DestroyFont(fa);
            }
            if (main == null)
            {
                Debug.LogWarning("UTCG: no installed font with Thai glyphs found; using the TMP default font (Thai will show as boxes). " +
                    "Create a Thai TMP font asset at " + FontPath + " and rebuild.");
                return TMP_Settings.defaultFontAsset;
            }

            EnsureFolder(FontDir);
            SaveFont(main, FontPath);
            var fallbacks = new List<TMP_FontAsset>();
            foreach (var family in OsFallbackCandidates)   // emoji and symbols
            {
                var fb = TMP_FontAsset.CreateFontAsset(family, "Regular", 90);
                if (fb == null) continue;
                SaveFont(fb, FontDir + "/UTCG Fallback " + family + " SDF.asset");
                fallbacks.Add(fb);
            }
            if (TMP_Settings.defaultFontAsset != null) fallbacks.Add(TMP_Settings.defaultFontAsset);
            main.fallbackFontAssetTable = fallbacks;
            EditorUtility.SetDirty(main);
            AssetDatabase.SaveAssets();
            return main;
        }

        // A font asset is three objects: the asset itself plus its material and atlas texture as sub-assets.
        private static void SaveFont(TMP_FontAsset fa, string path)
        {
            AssetDatabase.CreateAsset(fa, path);
            foreach (var tex in fa.atlasTextures)
                if (tex != null) AssetDatabase.AddObjectToAsset(tex, fa);
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
        }

        private static void DestroyFont(TMP_FontAsset fa)
        {
            foreach (var tex in fa.atlasTextures)
                if (tex != null) Object.DestroyImmediate(tex);
            if (fa.material != null) Object.DestroyImmediate(fa.material);
            Object.DestroyImmediate(fa);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // =====================================================================
        // prefabs
        // =====================================================================
        private static T SavePrefab<T>(GameObject root, string name) where T : Component
        {
            UiFactory.SetLayerRecursively(root, UiLayer);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<T>();
        }

        /// <summary>Fixed height on the parent's bottom edge, between its left and right margins.</summary>
        private static void BottomStretch(RectTransform rt, float left, float right, float bottom, float height)
        {
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, bottom + height);
        }

        /// <summary>The floating "-3" / "+2" number spawned inside a cell.</summary>
        private static TextMeshProUGUI BuildFloatTextPrefab()
        {
            var t = UiFactory.Text("FloatText", null, "-1", F1, UiTheme.Soul, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Place(t.rectTransform, TopCentre, TopCentre, new Vector2(0, -8), new Vector2(80, Line));
            return SavePrefab<TextMeshProUGUI>(t.gameObject, "FloatText");
        }

        /// <summary>
        /// One board cell. The unit tile shows the art with ATK and HP under it (the name is in the
        /// card preview); it is left visible with sample content so the prefab can be edited by eye.
        /// </summary>
        private static CellView BuildCellPrefab(TextMeshProUGUI floatText)
        {
            var go = UiFactory.Node("Cell", null);
            UiFactory.Rect(go).sizeDelta = new Vector2(CellSize, CellSize);
            var v = go.AddComponent<CellView>();
            v.FloatTextPrefab = floatText;
            v.Hover = go.AddComponent<HoverArea>();

            v.Background = go.AddComponent<Image>();
            v.Background.color = UiTheme.ZoneBot;
            v.Background.raycastTarget = true;
            v.Button = go.AddComponent<Button>();
            v.Button.targetGraphic = v.Background;
            v.Button.transition = Selectable.Transition.None;

            var coord = UiFactory.Text("Coord", go.transform, "A1", F1, UiTheme.Line, TextAlignmentOptions.TopLeft, FontStyles.Normal, false);
            UiFactory.TopLeft(coord.rectTransform, 6, 0, 48, Line);

            var line = UiFactory.Panel("AttackLine", go.transform, UiTheme.WithAlpha(UiTheme.Soul, 0.55f));
            var lrt = line.rectTransform;
            lrt.anchorMin = new Vector2(0.5f, 0); lrt.anchorMax = new Vector2(0.5f, 1); lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = new Vector2(4, 0); lrt.anchoredPosition = Vector2.zero;
            line.gameObject.SetActive(false);
            v.AttackLine = line.gameObject;

            // unit tile: a frame in the owner's colour around the art and the numbers
            v.UnitRoot = UiFactory.Node("Unit", go.transform);
            UiFactory.Stretch(UiFactory.Rect(v.UnitRoot), 2, 2, 2, 2);
            v.UnitBorder = v.UnitRoot.AddComponent<Image>();
            v.UnitBorder.color = UiTheme.Bot;
            v.UnitBorder.raycastTarget = false;
            v.UnitFill = UiFactory.Panel("Fill", v.UnitRoot.transform, UiTheme.Panel2);
            UiFactory.Stretch(v.UnitFill.rectTransform, Frame, Frame, Frame, Frame);
            v.ArtImage = UiFactory.Art("Art", v.UnitFill.transform, _sampleUnitArt);
            UiFactory.Place(v.ArtImage.rectTransform, TopCentre, TopCentre, new Vector2(0, -4), new Vector2(CellArt, CellArt));
            // ATK and HP side by side in the middle; a Soul shows its HP alone
            var stats = UiFactory.Node("Stats", v.UnitFill.transform);
            // the whole 88 units of the tile and nothing between the two: "⚔2♥10" needs all of it
            BottomStretch(UiFactory.Rect(stats), 0, 0, 2, 28);
            UiFactory.HStack(stats, 0, 0, false, true, true, true, TextAnchor.MiddleCenter);
            v.AtkText = UiFactory.Text("Atk", stats.transform, "⚔1", F1, UiTheme.Warn, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            v.HpText = UiFactory.Text("Hp", stats.transform, "♥5", F1, UiTheme.Good, TextAlignmentOptions.Capline, FontStyles.Normal, false);

            // dark plates on the top corners of the tile, lying over the corners of the art like stickers:
            // a crown for a boss, NEW / ✓ for what the unit may still do
            var badge = UiFactory.Tag("Badge", v.UnitRoot.transform, "NEW", UiTheme.Dt, UiTheme.Bg, out v.BadgeText);
            UiFactory.Place(badge.rectTransform, TopRightCorner, TopRightCorner, new Vector2(-Frame, -Frame), new Vector2(52, TagHeight));
            v.BadgeRoot = badge.gameObject;
            var boss = UiFactory.Tag("BossBadge", v.UnitRoot.transform, "♛", UiTheme.Dt, UiTheme.Bg, out _);
            UiFactory.Place(boss.rectTransform, TopLeftCorner, TopLeftCorner, new Vector2(Frame, -Frame), new Vector2(26, TagHeight));
            boss.gameObject.SetActive(false);
            v.BossBadge = boss.gameObject;
            // over the tile and its corner plates, under the frames: the white a target under the pointer
            // turns (colour and strength come from the GameFeelConfig at runtime)
            v.TargetFlash = UiFactory.Panel("TargetFlash", go.transform, UiTheme.WithAlpha(UiTheme.Target, 0.85f));
            UiFactory.Stretch(v.TargetFlash.rectTransform);
            v.TargetFlash.enabled = false;

            v.Highlight = UiFactory.Frame("Highlight", go.transform, UiTheme.Good, v.FrameWidth);
            v.Highlight.gameObject.SetActive(false);
            v.Threat = UiFactory.Frame("Threat", go.transform, UiTheme.WithAlpha(UiTheme.Soul, 0.8f), v.FrameWidth);
            UiFactory.Stretch((RectTransform)v.Threat.transform, 6, 6, 6, 6);
            v.Threat.gameObject.SetActive(false);

            // a row of plates between the art and the numbers, like a caption under the picture: what a
            // Soul skill left on the unit. "It may not move" (purple Soul) and the shield or the held
            // position of a Soul (green Soul); one plate stands in the middle, two side by side.
            // Two of them nearly fill the tile, so the plates are cut closer than other tags (with
            // the usual 4 + 2 around the text they would be wider than the tile), and the row lies
            // over the frames: the red frame of a Soul in an attack line would cover their first and
            // last letter. Saved hidden.
            var status = UiFactory.Node("Status", go.transform);
            BottomStretch(UiFactory.Rect(status), 4, 4, 2 + Frame + 2 + 28, TagHeight);
            UiFactory.HStack(status, 2, 0, false, true, true, true, TextAnchor.MiddleCenter);
            var rooted = UiFactory.Tag("Rooted", status.transform, SoulText.RootedTag, UiTheme.OfSoul(SoulColor.Purple), UiTheme.Bg, out _);
            rooted.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(2, 0, 0, 0);
            rooted.gameObject.SetActive(false);
            v.RootedRoot = rooted.gameObject;
            var guard = UiFactory.Tag("Guard", status.transform, SoulText.ShieldTag + "2", UiTheme.OfSoul(SoulColor.Green), UiTheme.Bg, out v.GuardText);
            guard.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(2, 0, 0, 0);
            guard.gameObject.SetActive(false);
            v.GuardRoot = guard.gameObject;

            return SavePrefab<CellView>(go, "Cell");
        }

        /// <summary>
        /// One card in the hand, laid out like a small trading card: the art in a window with the
        /// cost beside it, the name on up to two lines, then ATK left / HP right or the card
        /// type. The root is the layout slot, Body the card that lifts when selected.
        /// </summary>
        private static CardView BuildCardPrefab()
        {
            var slot = UiFactory.Node("Card", null);
            BuildCard(slot);
            return SavePrefab<CardView>(slot, "Card");
        }

        /// <summary>Makes <paramref name="slot"/> a card as in the hand (the pool cards of the deck builder are built the same way).</summary>
        private static CardView BuildCard(GameObject slot)
        {
            UiFactory.Rect(slot).sizeDelta = new Vector2(CardWidth, CardHeight);
            UiFactory.Size(slot, prefW: CardWidth, prefH: CardHeight, minW: CardWidth, minH: CardHeight, flexW: 0, flexH: 0);
            var v = slot.AddComponent<CardView>();
            v.Hover = slot.AddComponent<HoverArea>();

            // fill first, border bars last (drawn on top): a border *behind* the fill would show
            // through once the CanvasGroup dims an unplayable card
            var fill = UiFactory.Panel("Body", slot.transform, UiTheme.Panel, true);
            v.Body = fill.rectTransform;
            UiFactory.Stretch(v.Body);
            v.Group = fill.gameObject.AddComponent<CanvasGroup>();
            v.Button = fill.gameObject.AddComponent<Button>();
            v.Button.targetGraphic = fill;
            v.Button.transition = Selectable.Transition.None;

            // everything inside the frame is placed by hand, top to bottom: window 68, name 64, numbers 28
            var content = UiFactory.Node("Content", fill.transform);
            UiFactory.Stretch(UiFactory.Rect(content), Frame, Frame, Frame, Frame);

            var window = UiFactory.Panel("Art", content.transform, UiTheme.Panel2);
            UiFactory.TopStretch(window.rectTransform, 0, 0, 0, CardArt + 4);
            v.ArtImage = UiFactory.Art("Picture", window.transform, _sampleUnitArt);
            UiFactory.Place(v.ArtImage.rectTransform, Centre, Centre, Vector2.zero, new Vector2(CardArt, CardArt));
            // The cost stands in the margin left of the art (32 units: the art is 64 in a window of
            // 128) as a plate one letter wide, "D" over the number, so it never lies on the picture.
            var costInside = UiFactory.Framed("Cost", content.transform, UiTheme.Dt, UiTheme.Bg, ThinFrame, out var cost, out _);
            UiFactory.Place(cost.rectTransform, TopLeftCorner, TopLeftCorner, Vector2.zero, new Vector2(CardCostWidth, 2 * TagHeight + 2 * ThinFrame));
            var costUnit = UiFactory.Text("Unit", costInside, "D", F1, UiTheme.Dt, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            UiFactory.TopStretch(costUnit.rectTransform, 0, 0, 0, TagHeight);
            v.CostText = UiFactory.Text("Text", costInside, "1", F1, UiTheme.Dt, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            BottomStretch(v.CostText.rectTransform, 0, 0, 0, TagHeight);
            v.CostRoot = cost.gameObject;

            v.NameText = UiFactory.Text("Name", content.transform, "Annoying Dog", F1, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Normal, true);
            v.NameText.overflowMode = TextOverflowModes.Ellipsis;   // a name longer than two lines is cut; the preview has it in full
            UiFactory.TopStretch(v.NameText.rectTransform, 0, 0, CardArt + 6, 2 * Line);   // the whole width: "Annoying" is 126 of the 128 units

            v.TypeText = UiFactory.Text("Type", content.transform, "Monster", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.UpperCase, false);
            BottomStretch(v.TypeText.rectTransform, 0, 0, 0, 28);
            v.TypeText.gameObject.SetActive(false);   // the sample card is a unit: it shows ATK and HP instead
            v.AtkText = UiFactory.Text("Atk", content.transform, "⚔1", F1, UiTheme.Warn, TextAlignmentOptions.CaplineLeft, FontStyles.Normal, false);
            UiFactory.Place(v.AtkText.rectTransform, BottomLeftCorner, BottomLeftCorner, new Vector2(4, 0), new Vector2(52, 28));
            v.HpText = UiFactory.Text("Hp", content.transform, "♥5", F1, UiTheme.Good, TextAlignmentOptions.CaplineRight, FontStyles.Normal, false);
            UiFactory.Place(v.HpText.rectTransform, BottomRightCorner, BottomRightCorner, new Vector2(-4, 0), new Vector2(52, 28));

            v.Border = UiFactory.Frame("Border", fill.transform, UiTheme.LineStrong, v.BorderWidth);
            return v;
        }

        /// <summary>
        /// One pile on the left, a card lying on its side: icon, title and the number of cards left
        /// on the first line, a state line under it. Used for both decks and the boss of each
        /// player; the scene instances override the icon, title, title colour and what a boss does
        /// not need.
        /// </summary>
        private static DeckBlockView BuildDeckBlockPrefab()
        {
            var root = UiFactory.Node("DeckBlock", null);
            UiFactory.Rect(root).sizeDelta = new Vector2(DeckWidth, DeckHeight);
            UiFactory.Size(root, prefH: DeckHeight, minH: DeckHeight);
            var v = root.AddComponent<DeckBlockView>();
            v.Group = root.AddComponent<CanvasGroup>();
            v.Hover = root.AddComponent<HoverArea>();
            v.Tooltip = root.AddComponent<TooltipTrigger>();

            v.Stack = BuildPileShadow(root.transform);
            var content = UiFactory.Framed("Card", root.transform, UiTheme.LineStrong, UiTheme.Panel2, Frame, out v.Border, out v.Fill);
            UiFactory.Stretch(v.Border.rectTransform, 0, 0, PileInset, PileInset);
            v.Fill.raycastTarget = true;
            v.Button = root.AddComponent<Button>();
            v.Button.targetGraphic = v.Fill;
            v.Button.transition = Selectable.Transition.None;   // not clickable most of the time; the border colour says when it is
            v.Skin = UiFactory.Skin(v.Button, UiTheme.Button, UiTheme.ButtonLit);   // watches the pointer; DeckBlockView paints the frame and the state line

            var back = UiFactory.Frame("Back", content, UiTheme.Line, ThinFrame);
            UiFactory.Stretch((RectTransform)back.transform, 4, 4, 4, 4);
            v.BackPattern = back.gameObject;

            var body = UiFactory.Node("Content", content);
            UiFactory.Stretch(UiFactory.Rect(body), 8, 4, 6, 4);
            UiFactory.VStack(body, 2, 0, true, false, true, true, TextAnchor.UpperLeft);

            var row = UiFactory.Node("Top", body.transform);
            UiFactory.HStack(row, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(row, prefH: 40, minH: 40);
            v.IconText = UiFactory.Text("Icon", row.transform, "🃏", F1, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(v.IconText.gameObject, prefW: 28, minW: 28, prefH: Line);
            // a known boss shows the art of its card here instead of the icon
            v.ArtImage = UiFactory.Art("Art", row.transform, null);
            UiFactory.Size(v.ArtImage.gameObject, prefW: 32, minW: 32, prefH: 32, minH: 32);
            v.ArtImage.gameObject.SetActive(false);
            v.TitleText = UiFactory.Text("Title", row.transform, "เด็คหลัก", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.TitleText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.TitleText.gameObject, flexW: 1, prefH: Line);
            v.CountText = UiFactory.Text("Count", row.transform, "25", F2, UiTheme.Text, TextAlignmentOptions.CaplineRight, FontStyles.Normal, false);
            UiFactory.Size(v.CountText.gameObject, prefW: 64, minW: 64, prefH: 40);   // two digits of the big size

            v.SubText = UiFactory.Text("Sub", body.transform, "กดเพื่อจั่ว 1 ใบ", F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.SubText.gameObject, prefH: Line);

            return SavePrefab<DeckBlockView>(root, "DeckBlock");
        }

        /// <summary>
        /// One zone pile beside the board (a Killed or an Actived zone): the name of the zone, the
        /// number of cards in it and "ใบ". It is a button: its skin paints the frame orange, yellow
        /// under the pointer and grey while the zone is empty (ZonePileView switches the button off
        /// then). The scene instances override the name, its colour and whose zone it is.
        /// </summary>
        private static ZonePileView BuildZonePilePrefab()
        {
            var root = UiFactory.Node("ZonePile", null);
            UiFactory.Rect(root).sizeDelta = new Vector2(ZoneWidth, ZoneHeight);
            var v = root.AddComponent<ZonePileView>();
            v.Tooltip = root.AddComponent<TooltipTrigger>();

            var content = UiFactory.Framed("Card", root.transform, UiTheme.Button, UiTheme.Panel2, Frame, out var border, out var fill);
            UiFactory.Stretch(border.rectTransform);
            fill.raycastTarget = true;
            v.Button = root.AddComponent<Button>();
            v.Button.targetGraphic = fill;
            v.Button.transition = Selectable.Transition.None;
            UiFactory.Skin(v.Button, UiTheme.Button, UiTheme.ButtonLit, border);

            // name 28, number 44, "ใบ" 32 and 2 between them: 108, which the frame and 4 around it make 124
            UiFactory.VStack(content.gameObject, 2, 4, true, false, true, true, TextAnchor.MiddleCenter);
            var label = UiFactory.Text("Label", content, ZoneText.Label(ZoneKind.Killed), F1, UiTheme.Bot, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            UiFactory.Size(label.gameObject, prefH: 28);
            v.CountText = UiFactory.Text("Count", content, "0", F2, UiTheme.Muted, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            UiFactory.Size(v.CountText.gameObject, prefH: 44);
            var unit = UiFactory.Text("Unit", content, "ใบ", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(unit.gameObject, prefH: Line);
            return SavePrefab<ZonePileView>(root, "ZonePile");
        }

        /// <summary>Two card outlines stepping down-right from where the top card of a pile will sit.</summary>
        private static GameObject BuildPileShadow(Transform parent)
        {
            var pile = UiFactory.Node("Stack", parent);
            UiFactory.Stretch(UiFactory.Rect(pile));
            UiFactory.Framed("Card3", pile.transform, UiTheme.Line, UiTheme.Panel, ThinFrame, out var third, out _);
            UiFactory.Stretch(third.rectTransform, PileInset, PileInset, 0, 0);
            UiFactory.Framed("Card2", pile.transform, UiTheme.Line, UiTheme.Panel, ThinFrame, out var second, out _);
            UiFactory.Stretch(second.rectTransform, PileInset * 0.5f, PileInset * 0.5f, PileInset * 0.5f, PileInset * 0.5f);
            return pile;
        }

        // =====================================================================
        // scene
        // =====================================================================
        private static void BuildScene(Scene scene, CellView cellPrefab, CardView cardPrefab, DeckBlockView deckPrefab, ZonePileView zonePrefab,
            CardLibrary library, SoulLibrary souls)
        {
            // replace the previous UI
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponent<Canvas>() != null) Object.DestroyImmediate(root);

            EnsureCamera();
            EnsureEventSystem();
            var ctrl = EnsureController(scene);
            ctrl.Cards = library;
            if (ctrl.Souls == null) ctrl.Souls = souls;   // one the user assigned stays
            ctrl.Feel = EnsureFeel(ctrl);

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            // Expand: the canvas is never smaller than 1600x900 units, so on a screen that is not
            // 16:9 the blocks spread out from the edges they are anchored to instead of overlapping.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var canvas = canvasGo.transform;

            var bg = UiFactory.Panel("Background", canvas, UiTheme.Bg);
            UiFactory.Stretch(bg.rectTransform);

            // Every block below is anchored on its own (no layout group between them), so it can be
            // dragged and resized freely in the Scene view. Inside a block the content is laid out
            // by layout groups. Later blocks are drawn over earlier ones.
            ctrl.TopBar = BuildTopBar(canvas);
            ctrl.DecksBot = BuildDecks(canvas, deckPrefab, "DecksBot", GameController.BOT_IDX);
            ctrl.Field = BuildField(canvas);
            ctrl.DecksMe = BuildDecks(canvas, deckPrefab, "DecksMe", GameController.ME);
            ctrl.Board = BuildBoard(canvas, cellPrefab);
            ctrl.KilledBot = PlaceZonePile(canvas, zonePrefab, "KilledBot", ZoneKind.Killed, GameController.BOT_IDX);
            ctrl.ActivedBot = PlaceZonePile(canvas, zonePrefab, "ActivedBot", ZoneKind.Actived, GameController.BOT_IDX);
            ctrl.KilledMe = PlaceZonePile(canvas, zonePrefab, "KilledMe", ZoneKind.Killed, GameController.ME);
            ctrl.ActivedMe = PlaceZonePile(canvas, zonePrefab, "ActivedMe", ZoneKind.Actived, GameController.ME);
            ctrl.TrapBot = PlaceZonePile(canvas, zonePrefab, "TrapBot", ZoneKind.Trap, GameController.BOT_IDX);   // between the two Killed piles
            ctrl.TrapMe = PlaceZonePile(canvas, zonePrefab, "TrapMe", ZoneKind.Trap, GameController.ME);
            ctrl.ShopPile = BuildShopPile(canvas);                   // between the two Actived piles
            ctrl.ZoneViewer = BuildZoneViewer(canvas, cardPrefab);   // after the board: open, it lies in front of it
            ctrl.ItemMenu = BuildItemMenu(canvas);                   // the same, in the middle of the board
            ctrl.Shop = BuildShop(canvas);                           // the same
            ctrl.Preview = BuildPreview(canvas);
            ctrl.HintText = BuildHint(canvas);
            ctrl.Hand = BuildHand(canvas, cardPrefab);
            ctrl.TurnPanel = BuildTurnPanel(canvas);
            ctrl.SoulBar = BuildSoulBar(canvas);
            ctrl.Log = BuildLog(canvas);
            ctrl.PlayedCard = BuildPlayedCard(canvas);   // after the log: an open log does not hide the card
            BuildTooltip(canvas);
            ctrl.Overlay = BuildOverlay(canvas);   // last = drawn over everything

            UiFactory.SetLayerRecursively(canvasGo, UiLayer);
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void EnsureCamera()
        {
            var cam = Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                var go = new GameObject("Main Camera", typeof(Camera));
                go.tag = "MainCamera";
                go.transform.position = new Vector3(0, 0, -10);
                cam = go.GetComponent<Camera>();
                cam.orthographic = true;
            }
            // the canvas covers the screen, but whatever it does not cover is the same black
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiTheme.Bg;
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private static GameController EnsureController(Scene scene)
        {
            var ctrl = Object.FindFirstObjectByType<GameController>();
            if (ctrl != null) return ctrl;   // keeps its Seed / BotDelay
            GameObject go = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Game") { go = root; break; }
            if (go == null) go = new GameObject("Game");
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);   // e.g. the GameBootstrap of older versions
            return go.AddComponent<GameController>();
        }

        // the timings and looks the controller and the board read, beside the controller; one that
        // is already there keeps what was set in it
        private static GameFeelConfig EnsureFeel(GameController ctrl)
        {
            var feel = ctrl.GetComponent<GameFeelConfig>();
            if (feel == null) feel = ctrl.gameObject.AddComponent<GameFeelConfig>();
            EditorUtility.SetDirty(feel);
            return feel;
        }

        private static void RecordOverrides(params Object[] objects)
        {
            foreach (var o in objects) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }

        private static string ColorTag(Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">";

        // ---------- top bar ----------
        private static TopBarView BuildTopBar(Transform parent)
        {
            var bar = UiFactory.Panel("TopBar", parent, UiTheme.Panel);
            UiFactory.TopStretch(bar.rectTransform, 0, 0, 0, TopBarHeight);
            var v = bar.gameObject.AddComponent<TopBarView>();
            var layout = UiFactory.HStack(bar.gameObject, 16, 0, false, false, true, true, TextAnchor.MiddleLeft);
            layout.padding = new RectOffset(16, 16, 2, 6);   // 40 high inside, above the line that closes the bar

            var edge = UiFactory.Panel("Edge", bar.transform, UiTheme.LineStrong);
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            BottomStretch(edge.rectTransform, 0, 0, 0, Frame);

            // the title; what the web page had as a subtitle is its tooltip
            var title = UiFactory.Text("Title", bar.transform, "UT CARD TACTICS", F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            title.raycastTarget = true;
            UiFactory.Size(title.gameObject, prefW: 244, minW: 244, prefH: 40);   // 15 letters, 16 units each
            title.gameObject.AddComponent<TooltipTrigger>().Text = "แฟนเมด Undertale & Deltarune · Unity port · เล่นกับบอท";

            var status = UiFactory.Node("Status", bar.transform);
            UiFactory.HStack(status, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(status, flexW: 1);
            v.TurnText = Pill("TurnPill", status.transform, "เทิร์น 1 · รอบ 1", UiTheme.LineStrong, UiTheme.Text, 252, out _);          // "เทิร์น 12 · รอบ 12" is 238
            v.PhaseText = Pill("PhasePill", status.transform, "คุณ: Act phase", UiTheme.Dt, UiTheme.Dt, 264, out v.PhaseBorder);             // "บอท: Fight phase" is 250
            v.BotText = Pill("BotPill", status.transform, "บอท · D 0/0 · มือ 6 ใบ", UiTheme.Bot, UiTheme.Bot, 384, out _);                // "บอท · D 10/10 · มือ 10 ใบ" is 370

            var buttons = UiFactory.Node("Buttons", bar.transform);
            UiFactory.HStack(buttons, 8, 0, false, false, true, true, TextAnchor.MiddleRight);
            v.DeckButton = UiFactory.Button("DeckButton", buttons.transform, "เด็ค").Button;
            v.DeckButton.gameObject.AddComponent<TooltipTrigger>().Text = "<b>จัดเด็ค</b>\nเลือกการ์ดเข้าเด็คของคุณ แล้วกดเล่นจากหน้านั้น · เกมนี้จะจบลง";
            v.RulesButton = UiFactory.Button("RulesButton", buttons.transform, "กติกา").Button;
            v.RestartButton = UiFactory.Button("RestartButton", buttons.transform, "เริ่มใหม่").Button;
            return v;
        }

        private static TextMeshProUGUI Pill(string name, Transform parent, string text, Color border, Color fg, float width, out Image borderImg)
        {
            var content = UiFactory.Framed(name, parent, border, UiTheme.Panel, ThinFrame, out borderImg, out _);
            UiFactory.Size(borderImg.gameObject, prefH: 40, minH: 40, prefW: width, minW: width);
            var t = UiFactory.Text("Text", content, text, F1, fg, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Stretch(t.rectTransform);
            return t;
        }

        // ---------- left column: a player's piles (deck block prefab instances) ----------
        private static PlayerDecksView BuildDecks(Transform parent, DeckBlockView prefab, string name, int player)
        {
            bool mine = player == GameController.ME;
            var root = UiFactory.Node(name, parent);
            var size = new Vector2(DeckWidth, DeckStackHeight);
            if (mine) UiFactory.Place(UiFactory.Rect(root), BottomLeftCorner, BottomLeftCorner, new Vector2(Margin, BottomMargin), size);
            else UiFactory.Place(UiFactory.Rect(root), TopLeftCorner, TopLeftCorner, new Vector2(Margin, -ContentTop), size);
            var v = root.AddComponent<PlayerDecksView>();
            v.Player = player;
            UiFactory.VStack(root, DeckGap, 0, true, false, true, true);

            Color owner = mine ? UiTheme.Me : UiTheme.Bot;
            // the bot's piles run deck, bag (item deck without the shop), boss from the top; the player's mirror that
            if (mine) v.Boss = PlaceDeckBlock(prefab, root.transform, "Boss", "❓", "BOSS", owner, false);
            v.Deck = PlaceDeckBlock(prefab, root.transform, "Deck", "🃏", "เด็คหลัก", owner, true);
            v.ItemDeck = PlaceDeckBlock(prefab, root.transform, "ItemDeck", "🎒", PlayerDecksView.BagTitle, owner, true);
            if (mine) v.Deck.transform.SetAsLastSibling();
            else v.Boss = PlaceDeckBlock(prefab, root.transform, "Boss", "❓", "BOSS", owner, false);
            return v;
        }

        private static DeckBlockView PlaceDeckBlock(DeckBlockView prefab, Transform parent, string name, string icon, string title, Color titleColor, bool isPile)
        {
            var block = (DeckBlockView)PrefabUtility.InstantiatePrefab(prefab, parent);
            block.name = name;
            block.IconText.text = icon;
            block.TitleText.text = title;
            block.TitleText.color = titleColor;
            block.SubText.text = isPile ? "" : "คว่ำอยู่";
            block.CountText.text = isPile ? "25" : "";
            block.CountText.gameObject.SetActive(isPile);   // a boss is one card: no count, nothing under it
            block.Stack.SetActive(isPile);
            RecordOverrides(block.gameObject, block.transform, block.IconText, block.TitleText, block.SubText, block.CountText,
                block.CountText.gameObject, block.Stack);
            return block;
        }

        // ---------- left column: field deck (face down) and current field card (face up) ----------
        private static FieldView BuildField(Transform parent)
        {
            var root = UiFactory.Node("FieldZone", parent);
            // halfway between the two stacks of piles
            float above = ContentTop + DeckStackHeight;
            float below = ReferenceResolution.y - BottomMargin - DeckStackHeight;
            float centreFromTop = (above + below) * 0.5f;
            UiFactory.Place(UiFactory.Rect(root), MiddleLeft, MiddleLeft,
                new Vector2(Margin, ReferenceResolution.y * 0.5f - centreFromTop), new Vector2(DeckWidth, FieldCardHeight));
            var v = root.AddComponent<FieldView>();
            UiFactory.HStack(root, DeckWidth - FieldDeckWidth - FieldCardWidth, 0, false, true, true, true, TextAnchor.MiddleLeft);

            // field deck
            var deck = UiFactory.Node("FieldDeck", root.transform);
            UiFactory.Size(deck, prefW: FieldDeckWidth, minW: FieldDeckWidth);
            v.DeckTooltip = deck.AddComponent<TooltipTrigger>();
            BuildPileShadow(deck.transform);
            var deckContent = UiFactory.Framed("Card", deck.transform, UiTheme.Button, UiTheme.Panel2, Frame, out var deckBorder, out var deckFill);
            UiFactory.Stretch(deckBorder.rectTransform, 0, 0, PileInset, PileInset);
            deckFill.raycastTarget = true;
            // a pile that can be looked into is a button: orange frame, yellow under the pointer
            v.DeckButton = deck.AddComponent<Button>();
            v.DeckButton.targetGraphic = deckFill;
            v.DeckButton.transition = Selectable.Transition.None;
            UiFactory.Skin(v.DeckButton, UiTheme.Button, UiTheme.ButtonLit, deckBorder);
            var back = UiFactory.Frame("Back", deckContent, UiTheme.Line, ThinFrame);
            UiFactory.Stretch((RectTransform)back.transform, 4, 4, 4, 4);
            var deckStack = UiFactory.Node("Content", deckContent);
            UiFactory.Stretch(UiFactory.Rect(deckStack));
            UiFactory.VStack(deckStack, 2, 8, true, false, true, true, TextAnchor.MiddleCenter);
            var deckLabel = UiFactory.Text("Label", deckStack.transform, "FIELD\nDECK", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            deckLabel.lineSpacing = -800f / F1;   // two lines of capitals need no room for Thai marks: 8 units closer
            UiFactory.Size(deckLabel.gameObject, prefH: 2 * Line - 8);
            v.DeckCountText = UiFactory.Text("Count", deckStack.transform, "5", F2, UiTheme.Text, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            UiFactory.Size(v.DeckCountText.gameObject, prefH: 44);
            var deckUnit = UiFactory.Text("Unit", deckStack.transform, "ใบ คว่ำ", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(deckUnit.gameObject, prefH: Line);

            // current field card
            var card = UiFactory.Framed("FieldCard", root.transform, UiTheme.Text, UiTheme.Panel, Frame, out var cardBorder, out var cardFill);
            UiFactory.Size(cardBorder.gameObject, prefW: FieldCardWidth, minW: FieldCardWidth);
            cardFill.raycastTarget = true;
            v.CardTooltip = cardBorder.gameObject.AddComponent<TooltipTrigger>();
            v.CardHover = cardBorder.gameObject.AddComponent<HoverArea>();
            // a click on the card opens the Field zone as well; a card, it keeps the white frame of its type
            v.CardButton = cardBorder.gameObject.AddComponent<Button>();
            v.CardButton.targetGraphic = cardFill;
            v.CardButton.transition = Selectable.Transition.None;
            UiFactory.VStack(card.gameObject, 2, 4, true, false, true, true, TextAnchor.MiddleCenter);
            var cardLabel = UiFactory.Text("Label", card, "FIELD", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(cardLabel.gameObject, prefH: 28);
            v.ArtImage = UiFactory.Art("Art", card, _sampleFieldArt);
            UiFactory.Size(v.ArtImage.gameObject, prefH: CardArt);
            v.NameText = UiFactory.Text("Name", card, "Strange Forest", F1, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Normal, true);
            v.NameText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.NameText.gameObject, prefH: 2 * Line);
            return v;
        }

        // ---------- board (30 cell prefab instances in a grid) ----------
        private static BoardView BuildBoard(Transform parent, CellView cellPrefab)
        {
            var outer = UiFactory.Panel("Board", parent, UiTheme.Text);
            // centred between the side columns, on whole canvas units
            UiFactory.Place(outer.rectTransform, TopCentre, TopLeftCorner, new Vector2(BoardLeft, -ContentTop), new Vector2(BoardWidth, BoardHeight));
            var v = outer.gameObject.AddComponent<BoardView>();

            var grid = UiFactory.Panel("Grid", outer.transform, UiTheme.Line);
            UiFactory.Stretch(grid.rectTransform, BoardBorder, BoardBorder, BoardBorder, BoardBorder);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(CellSize, CellSize);
            layout.spacing = new Vector2(CellGap, CellGap);
            layout.padding = new RectOffset((int)CellGap, (int)CellGap, (int)CellGap, (int)CellGap);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = GameState.Cols;
            layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            layout.startAxis = GridLayoutGroup.Axis.Horizontal;
            layout.childAlignment = TextAnchor.UpperLeft;

            for (int r = 0; r < GameState.Rows; r++)
                for (int c = 0; c < GameState.Cols; c++)
                {
                    var cell = (CellView)PrefabUtility.InstantiatePrefab(cellPrefab, grid.transform);
                    string cellName = GameEngine.CellName(r, c);
                    cell.name = "Cell " + cellName;
                    cell.Row = r; cell.Col = c;
                    cell.Background.color = r <= 2 ? UiTheme.ZoneBot : UiTheme.ZoneMe;
                    var coord = cell.transform.Find("Coord").GetComponent<TextMeshProUGUI>();
                    coord.text = cellName;
                    cell.UnitRoot.SetActive(false);   // the board starts empty; the sample tile stays visible in the prefab
                    RecordOverrides(cell.gameObject, cell, cell.Background, coord, cell.UnitRoot);
                }

            // the line between the two halves of the board, in the gap between the third and the fourth row
            int half = GameState.Rows / 2;
            var mid = UiFactory.Panel("Midline", outer.transform, UiTheme.LineStrong);
            UiFactory.TopStretch(mid.rectTransform, BoardBorder, BoardBorder, BoardBorder + half * (CellSize + CellGap), CellGap);
            return v;
        }

        // ---------- beside the board: the Killed and the Actived zone of each side (zone pile prefab instances) ----------
        private static float BoardLeft => Mathf.Floor(CentreOffset - BoardWidth * 0.5f);

        private static ZonePileView PlaceZonePile(Transform parent, ZonePileView prefab, string name, ZoneKind kind, int player)
        {
            bool mine = player == GameController.ME;
            var pile = (ZonePileView)PrefabUtility.InstantiatePrefab(prefab, parent);
            pile.name = name;
            pile.Kind = kind;
            pile.Player = player;
            // hung on the same point as the board, so a pile keeps its distance to it on every screen:
            // Killed left of the board and Actived right of it, the bot's level with the top row and
            // the player's with the bottom row; Trap under the bot's Killed pile and over the player's
            bool left = kind == ZoneKind.Killed || kind == ZoneKind.Trap;
            float x = left ? BoardLeft - ZoneGap - ZoneWidth : BoardLeft + BoardWidth + ZoneGap;
            float y = mine ? ContentTop + BoardHeight - ZoneHeight : ContentTop;
            if (kind == ZoneKind.Trap) y += mine ? -(ZoneHeight + ZoneGap) : ZoneHeight + ZoneGap;
            var rt = (RectTransform)pile.transform;
            UiFactory.Place(rt, TopCentre, TopLeftCorner, new Vector2(x, -y), new Vector2(ZoneWidth, ZoneHeight));
            var label = pile.transform.Find("Card/Fill/Label").GetComponent<TextMeshProUGUI>();
            label.text = ZoneText.Label(kind);
            label.color = mine ? UiTheme.Me : UiTheme.Bot;
            RecordOverrides(pile.gameObject, pile, rt, label);
            return pile;
        }

        // ---------- zone viewer: every card of the zone that was clicked, in front of the board ----------
        private static ZoneViewerView BuildZoneViewer(Transform parent, CardView cardPrefab)
        {
            // the rectangle of the board, and after it in the canvas: open, it covers the board and
            // nothing else, so the piles beside it can still be clicked
            var root = UiFactory.Node("ZoneViewer", parent);
            UiFactory.Place(UiFactory.Rect(root), TopCentre, TopLeftCorner, new Vector2(BoardLeft, -ContentTop), new Vector2(BoardWidth, BoardHeight));
            var v = root.AddComponent<ZoneViewerView>();

            // the frame is in the colour of the side the zone belongs to (the view sets it; saved as the bot's)
            var content = UiFactory.Framed("Panel", root.transform, UiTheme.Bot, UiTheme.Bg, Frame, out v.Border, out var fill);
            UiFactory.Stretch(v.Border.rectTransform);
            fill.raycastTarget = true;   // a click on the viewer must not reach the board under it
            v.Panel = v.Border.gameObject;
            // 612 high inside: the title 40, the line under it 32, and 532 for three rows of cards
            UiFactory.VStack(content.gameObject, 4, 8, true, false, true, true);

            var head = UiFactory.Node("Header", content);
            UiFactory.HStack(head, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(head, prefH: 40, minH: 40, flexH: 0);
            v.TitleText = UiFactory.Text("Title", head.transform, ZoneText.Name(ZoneKind.Killed) + " ของ" + GameController.Names[GameController.BOT_IDX],
                F1, UiTheme.Bot, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.TitleText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.TitleText.gameObject, flexW: 1, minW: 0, prefH: 40);
            v.CloseButton = UiFactory.Button("CloseButton", head.transform, "ปิด").Button;
            v.SubText = UiFactory.Text("Sub", content, "3 ใบ · ใบล่าสุดอยู่ซ้ายบน", F1, UiTheme.Muted, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.SubText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.SubText.gameObject, prefH: Line, minH: Line, flexH: 0);

            // the cards: three in a row in the middle of the box, the scrollbar in the margin right of them
            v.Scroll = ListScroll("Cards", content, out var cards);
            UiFactory.Size(v.Scroll.gameObject, flexH: 1, minH: CardHeight);
            var grid = cards.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CardWidth, CardHeight);
            grid.spacing = new Vector2(ZoneCardGap, 8);
            float inside = BoardWidth - 2 * Frame - 2 * 8;
            int margin = (int)((inside - ZoneColumns * CardWidth - (ZoneColumns - 1) * ZoneCardGap) * 0.5f);
            grid.padding = new RectOffset(margin, margin, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = ZoneColumns;
            v.Content = cards;
            v.CardPrefab = cardPrefab;
            v.EmptyText = UiFactory.Text("Empty", v.Scroll.transform, "ยังไม่มีการ์ดใน zone นี้", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, true);
            UiFactory.Stretch(v.EmptyText.rectTransform, 40, 40, 40, 40);
            v.EmptyText.gameObject.SetActive(false);

            v.Panel.SetActive(false);
            return v;
        }

        // ---------- item menu: the items of the player's bag, words only, in the middle of the board ----------
        private const float ItemMenuWidth = 468f;
        private const float ItemMenuPadding = 16f;
        private static int ItemMenuRows => Rules.Default.BagSize;   // one row per item: a full bag fits
        private const float ItemMenuNoteHeight = 2 * Line;
        private const float ItemMenuOptionHeight = 40f;
        private const float ItemMenuHeartWidth = 32f;         // the heart and the space after it
        private static float ItemMenuHeight => 2 * Frame + 2 * ItemMenuPadding + 40 + ItemMenuRows * Line + ItemMenuNoteHeight + ItemMenuOptionHeight + 3 * 8;

        /// <summary>
        /// The item menu (ItemMenuView), in the style of the menus of the games this is a fan work
        /// of: a black box with a thick white frame, the items of the bag as a list of words with a
        /// red heart in front of the line the cursor is on, and ใช้ / ข้อมูล / ทิ้ง at the bottom. No pictures.
        /// </summary>
        private static ItemMenuView BuildItemMenu(Transform parent)
        {
            var root = MenuBox("ItemMenu", parent, ItemMenuHeight, out var border, out var content);
            var v = root.AddComponent<ItemMenuView>();
            v.Border = border;
            v.Panel = border.gameObject;
            v.TitleText = MenuHeader(content, ItemText.Title + " 0/" + ItemMenuRows, out v.CloseButton);

            // the list, and in its place the words of the picked item (ข้อมูล) or the line of an empty bag
            var body = MenuBody(content, ItemMenuRows, out v.List, out v.EmptyText, ItemText.Empty, out v.InfoButton, out v.InfoText);
            v.RowTemplate = BuildItemMenuLine("Row", v.List, "Pie", "", UiTheme.Text, 0f);   // nothing on the right: the name has the whole line
            v.RowTemplate.gameObject.SetActive(false);   // the view makes a copy of it for each item

            v.NoteText = MenuNote(content, ItemText.Rule);

            // ใช้, ข้อมูล and ทิ้ง, side by side in the middle under the list
            var options = MenuOptions(content);
            v.UseOption = BuildItemMenuLine("Use", options, ItemText.UseLabel, null, UiTheme.Button);
            v.InfoOption = BuildItemMenuLine("InfoOption", options, ItemText.InfoLabel, null, UiTheme.Button);
            v.DropOption = BuildItemMenuLine("Drop", options, ItemText.DropLabel, null, UiTheme.Button);
            v.UseOption.Heart.enabled = true;   // the sample: the cursor on ใช้

            v.Panel.SetActive(false);
            return v;
        }

        // ---------- shop: what the shop of the current Field card sells, words only, in the middle of the board ----------
        private static int ShopRows => Rules.Default.ShopSize;
        private const float ShopPriceWidth = 96f;   // "4 G", and บอทซื้อ / คุณซื้อ once sold
        private static float ShopHeight => 2 * Frame + 2 * ItemMenuPadding + 40 + Line + ShopRows * Line + ItemMenuNoteHeight + ItemMenuOptionHeight + 4 * 8;

        /// <summary>
        /// The shop (ShopView), in the style of the item menu: a black box with a thick white frame,
        /// the player's G and room in the bag under the title, the items on sale as a list of words
        /// with their price on the right and a red heart in front of the line the cursor is on, and
        /// ซื้อ / ข้อมูล at the bottom. No pictures.
        /// </summary>
        private static ShopView BuildShop(Transform parent)
        {
            var root = MenuBox("Shop", parent, ShopHeight, out var border, out var content);
            var v = root.AddComponent<ShopView>();
            v.Border = border;
            v.Panel = border.gameObject;
            v.TitleText = MenuHeader(content, ItemText.ShopTitle, out v.CloseButton);
            v.GoldText = UiFactory.Text("Gold", content, "มี " + ColorTag(UiTheme.Gold) + "0 G</color> · กระเป๋า 0/" + ItemMenuRows, F1, UiTheme.Text,
                TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.GoldText.gameObject, prefH: Line, minH: Line, flexH: 0);

            var body = MenuBody(content, ShopRows, out v.List, out v.EmptyText, ItemText.ShopEmpty, out v.InfoButton, out v.InfoText);
            v.RowTemplate = BuildItemMenuLine("Row", v.List, "Dog Bone", "1 G", UiTheme.Text, ShopPriceWidth);
            v.RowTemplate.gameObject.SetActive(false);   // the view makes a copy of it for each item on sale

            v.NoteText = MenuNote(content, ItemText.ShopRule);

            var options = MenuOptions(content);
            v.BuyOption = BuildItemMenuLine("Buy", options, ItemText.BuyLabel, null, UiTheme.Button);
            v.InfoOption = BuildItemMenuLine("InfoOption", options, ItemText.InfoLabel, null, UiTheme.Button);
            v.BuyOption.Heart.enabled = true;   // the sample: the cursor on ซื้อ

            v.Panel.SetActive(false);
            return v;
        }

        /// <summary>
        /// The root of a box in front of the board (the item menu, the shop): centred on the board,
        /// and after it in the canvas, so that open it lies in front. The root stays active; the box
        /// with the white frame is what the view shows and hides. Content is a column with the padding.
        /// </summary>
        private static GameObject MenuBox(string name, Transform parent, float height, out Image border, out Transform content)
        {
            var root = UiFactory.Node(name, parent);
            float x = BoardLeft + Mathf.Floor((BoardWidth - ItemMenuWidth) * 0.25f) * 2f;
            float y = ContentTop + Mathf.Floor((BoardHeight - height) * 0.25f) * 2f;
            UiFactory.Place(UiFactory.Rect(root), TopCentre, TopLeftCorner, new Vector2(x, -y), new Vector2(ItemMenuWidth, height));
            content = UiFactory.Framed("Panel", root.transform, UiTheme.Text, UiTheme.Bg, Frame, out border, out var fill);
            UiFactory.Stretch(border.rectTransform);
            fill.raycastTarget = true;   // a click on the box must not reach the board under it
            UiFactory.VStack(content.gameObject, 8, (int)ItemMenuPadding, true, false, true, true);
            return root;
        }

        /// <summary>The title of a box and its close button (ปิด).</summary>
        private static TextMeshProUGUI MenuHeader(Transform content, string title, out Button close)
        {
            var head = UiFactory.Node("Header", content);
            UiFactory.HStack(head, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(head, prefH: 40, minH: 40, flexH: 0);
            var t = UiFactory.Text("Title", head.transform, title, F1, UiTheme.Text, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(t.gameObject, flexW: 1, minW: 0, prefH: 40);
            close = UiFactory.Button("CloseButton", head.transform, "ปิด").Button;
            return t;
        }

        /// <summary>
        /// The part of a box that holds the list (rows lines high) and, in its place, the line of an
        /// empty list or the words of the picked item (ข้อมูล; a click on them brings the list back).
        /// Returns the body; the caller puts the row template into the list.
        /// </summary>
        private static Transform MenuBody(Transform content, int rows, out RectTransform list, out TextMeshProUGUI empty, string emptyText,
            out Button infoButton, out TextMeshProUGUI infoText)
        {
            var body = UiFactory.Node("Body", content);
            UiFactory.Size(body, prefH: rows * Line, minH: rows * Line, flexH: 0);
            var listGo = UiFactory.Node("List", body.transform);
            UiFactory.Stretch(UiFactory.Rect(listGo));
            UiFactory.VStack(listGo, 0, 0, true, false, true, true);
            list = UiFactory.Rect(listGo);
            empty = UiFactory.Text("Empty", body.transform, emptyText, F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, true);
            UiFactory.Stretch(empty.rectTransform);
            empty.gameObject.SetActive(false);
            var info = UiFactory.Panel("Info", body.transform, new Color(0, 0, 0, 0), true);
            UiFactory.Stretch(info.rectTransform);
            infoButton = info.gameObject.AddComponent<Button>();
            infoButton.targetGraphic = info;
            infoButton.transition = Selectable.Transition.None;
            infoText = UiFactory.Text("Text", info.transform, "* \"Pie\" - ฟื้นฟู HP ของ Soul จนเต็ม", F1, UiTheme.Text, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            UiFactory.Stretch(infoText.rectTransform);
            info.gameObject.SetActive(false);
            return body.transform;
        }

        /// <summary>The line under the list of a box: two lines high, wrapped.</summary>
        private static TextMeshProUGUI MenuNote(Transform content, string sample)
        {
            var t = UiFactory.Text("Note", content, sample, F1, UiTheme.Muted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            UiFactory.Size(t.gameObject, prefH: ItemMenuNoteHeight, minH: ItemMenuNoteHeight, flexH: 0);
            return t;
        }

        /// <summary>The row of words at the bottom of a box, side by side in the middle.</summary>
        private static Transform MenuOptions(Transform content)
        {
            var options = UiFactory.Node("Options", content);
            UiFactory.HStack(options, 48, 0, false, false, true, true, TextAnchor.MiddleCenter);
            UiFactory.Size(options, prefH: ItemMenuOptionHeight, minH: ItemMenuOptionHeight, flexH: 0);
            return options.transform;
        }

        // ---------- the SHOP block beside the board, between the two Actived piles ----------
        private const float ShopPileHeight = 192f;   // the bot's G 32, SHOP 28, the number 44, ชิ้น 32, your G 32, 2 between them, 4 around them and the frame (4)

        /// <summary>
        /// The SHOP block (ShopPileView): a pile-like button as wide as the zone piles, halfway
        /// between the two Actived piles on the right of the board. The G of the bot on top, SHOP and
        /// the number of items still on sale in the middle, the player's G at the bottom.
        /// </summary>
        private static ShopPileView BuildShopPile(Transform parent)
        {
            var root = UiFactory.Node("ShopPile", parent);
            float x = BoardLeft + BoardWidth + ZoneGap;
            float y = ContentTop + Mathf.Floor((BoardHeight - ShopPileHeight) * 0.25f) * 2f;
            UiFactory.Place(UiFactory.Rect(root), TopCentre, TopLeftCorner, new Vector2(x, -y), new Vector2(ZoneWidth, ShopPileHeight));
            var v = root.AddComponent<ShopPileView>();
            v.Tooltip = root.AddComponent<TooltipTrigger>();

            var content = UiFactory.Framed("Card", root.transform, UiTheme.LineStrong, UiTheme.Panel2, Frame, out var border, out var fill);
            UiFactory.Stretch(border.rectTransform);
            fill.raycastTarget = true;
            v.Button = root.AddComponent<Button>();
            v.Button.targetGraphic = fill;
            v.Button.transition = Selectable.Transition.None;
            v.Skin = UiFactory.Skin(v.Button, UiTheme.LineStrong, UiTheme.ButtonLit, border);

            UiFactory.VStack(content.gameObject, 2, 4, true, false, true, true, TextAnchor.MiddleCenter);
            v.BotGoldText = UiFactory.Text("BotGold", content, ItemText.GoldLine(GameController.Names[GameController.BOT_IDX], 0), F1, UiTheme.Bot,
                TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(v.BotGoldText.gameObject, prefH: Line);
            var label = UiFactory.Text("Label", content, "SHOP", F1, UiTheme.Gold, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            UiFactory.Size(label.gameObject, prefH: 28);
            v.CountText = UiFactory.Text("Count", content, "5", F2, UiTheme.Text, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            UiFactory.Size(v.CountText.gameObject, prefH: 44);
            var unit = UiFactory.Text("Unit", content, "ชิ้น", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(unit.gameObject, prefH: Line);
            v.MyGoldText = UiFactory.Text("MyGold", content, ItemText.GoldLine(GameController.Names[GameController.ME], 0), F1, UiTheme.Me,
                TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(v.MyGoldText.gameObject, prefH: Line);

            // what is bought floats up in the gaps beside the block: the bot's between its Actived pile
            // and the block, the player's between the block and theirs. Two lines high, for a long name;
            // it starts low enough to rise BoughtRise and still end inside its gap
            float above = y - (ContentTop + ZoneHeight);
            float below = (ContentTop + BoardHeight - ZoneHeight) - (y + ShopPileHeight);
            float start = Mathf.Max(0f, Mathf.Floor((Mathf.Min(above, below) - BoughtHeight - v.BoughtRise) * 0.5f) * 2f);
            v.BotBoughtText = BuildBoughtText("BotBought", root.transform, new Vector2(0.5f, 1f), start, UiTheme.Bot);
            v.MyBoughtText = BuildBoughtText("MyBought", root.transform, new Vector2(0.5f, 0f), start - below, UiTheme.Me);
            return v;
        }

        private const float BoughtHeight = 2 * Line;   // "+Pie" on one line; a long name breaks into two

        /// <summary>
        /// One of the two "+Pie" texts of the SHOP block: hidden, at the bottom of its gap, as wide as
        /// the column between the board and the card preview. y: from the edge of the block it hangs on
        /// (anchor) to the bottom of the text.
        /// </summary>
        private static TextMeshProUGUI BuildBoughtText(string name, Transform block, Vector2 anchor, float y, Color colour)
        {
            var t = UiFactory.Text(name, block, ItemText.BoughtFloat("Dog Bone"), F1, colour, TextAlignmentOptions.Center, FontStyles.Normal, false);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            UiFactory.Place(t.rectTransform, anchor, new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(ZoneWidth + 2 * ZoneGap - 4f, BoughtHeight));
            t.enabled = false;
            return t;
        }

        /// <summary>
        /// One line of the item menu or the shop (ItemMenuLine): the heart, the words and, for an
        /// item, what stands on its right (the price in the shop; nothing in the item menu, count "").
        /// Without a count (null) the line is as wide as its words (an option).
        /// </summary>
        private static ItemMenuLine BuildItemMenuLine(string name, Transform parent, string label, string count, Color colour, float countWidth = 64f)
        {
            // a clear image takes the clicks: the line has no frame or fill of its own
            var hit = UiFactory.Panel(name, parent, new Color(0, 0, 0, 0), true);
            var line = hit.gameObject.AddComponent<ItemMenuLine>();
            line.Button = hit.gameObject.AddComponent<Button>();
            line.Button.targetGraphic = hit;
            line.Button.transition = Selectable.Transition.None;
            line.Hover = hit.gameObject.AddComponent<HoverArea>();
            UiFactory.HStack(hit.gameObject, 0, 0, false, true, true, true, TextAnchor.MiddleLeft);

            line.Heart = UiFactory.Text("Heart", hit.transform, ItemText.Heart, F1, UiTheme.Soul, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(line.Heart.gameObject, prefW: ItemMenuHeartWidth, minW: ItemMenuHeartWidth);
            line.Heart.enabled = false;
            line.Label = UiFactory.Text("Label", hit.transform, label, F1, colour, TextAlignmentOptions.Left, FontStyles.Normal, false);
            if (count != null)
            {
                line.Label.overflowMode = TextOverflowModes.Ellipsis;
                UiFactory.Size(line.Label.gameObject, flexW: 1, minW: 0);
                line.Count = UiFactory.Text("Count", hit.transform, count, F1, colour, TextAlignmentOptions.Right, FontStyles.Normal, false);
                UiFactory.Size(line.Count.gameObject, prefW: countWidth, minW: countWidth);
                UiFactory.Size(hit.gameObject, prefH: Line, minH: Line, flexH: 0);
            }
            else
            {
                float width = ItemMenuHeartWidth + UiFactory.Even(line.Label.GetPreferredValues(label).x) + 8;
                UiFactory.Size(line.Label.gameObject, prefW: width - ItemMenuHeartWidth, minW: width - ItemMenuHeartWidth);
                UiFactory.Size(hit.gameObject, prefW: width, minW: width, prefH: ItemMenuOptionHeight, minH: ItemMenuOptionHeight);
            }
            return line;
        }

        /// <summary>
        /// Puts the item shop into the Game scene as it is, without rebuilding the rest of its UI:
        /// the item menu (the bag), the shop window and the SHOP block beside the board are made
        /// again (old ones are replaced) and given to the controller, and the item deck blocks of
        /// both players are named กระเป๋า. Everything else in the scene stays as it was.
        /// </summary>
        [MenuItem("UTCG/Add Item Shop To Scene")]
        public static void AddItemShopMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddItemShop();
        }

        /// <summary>The batch-mode form of the menu item: -executeMethod UTCG.EditorTools.UtcgUiBuilder.AddItemShop</summary>
        public static void AddItemShop()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            UiFactory.Font = EnsureFont();
            var ctrl = Object.FindFirstObjectByType<GameController>(FindObjectsInactive.Include);
            Transform canvas = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponent<Canvas>() != null) { canvas = root.transform; break; }
            if (ctrl == null || canvas == null)
            {
                Debug.LogError("UTCG: " + ScenePath + " has no GameController or no Canvas. Use UTCG > Rebuild UI In Scene instead.");
                return;
            }
            foreach (var name in new[] { "ItemMenu", "Shop", "ShopPile" })
            {
                var old = canvas.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // the SHOP block with the piles beside the board, the two boxes in front of the board after the zone viewer
            var pile = BuildShopPile(canvas);
            var actived = canvas.Find("ActivedMe");
            if (actived != null) pile.transform.SetSiblingIndex(actived.GetSiblingIndex() + 1);
            var menu = BuildItemMenu(canvas);
            var viewer = canvas.Find("ZoneViewer");
            if (viewer != null) menu.transform.SetSiblingIndex(viewer.GetSiblingIndex() + 1);
            var shop = BuildShop(canvas);
            shop.transform.SetSiblingIndex(menu.transform.GetSiblingIndex() + 1);
            foreach (var go in new[] { pile.gameObject, menu.gameObject, shop.gameObject }) UiFactory.SetLayerRecursively(go, UiLayer);

            foreach (var decks in new[] { ctrl.DecksMe, ctrl.DecksBot })
            {
                if (decks == null || decks.ItemDeck == null || decks.ItemDeck.TitleText == null) continue;
                decks.ItemDeck.TitleText.text = PlayerDecksView.BagTitle;
                EditorUtility.SetDirty(decks.ItemDeck.TitleText);
                PrefabUtility.RecordPrefabInstancePropertyModifications(decks.ItemDeck.TitleText);
            }

            ctrl.ItemMenu = menu;
            ctrl.Shop = shop;
            ctrl.ShopPile = pile;
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("UTCG: item shop added to " + ScenePath);
        }

        /// <summary>
        /// Puts the two TRAP piles (TRAPS.md: how many traps each side has face down) into the Game
        /// scene as it is, without rebuilding the rest of its UI: zone pile prefab instances between
        /// the two Killed piles, left of the board (old ones are replaced), given to the controller.
        /// Everything else in the scene stays as it was.
        /// </summary>
        [MenuItem("UTCG/Add Trap Piles To Scene")]
        public static void AddTrapPilesMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("UTCG", "Leave Play mode first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddTrapPiles();
        }

        /// <summary>The batch-mode form of the menu item: -executeMethod UTCG.EditorTools.UtcgUiBuilder.AddTrapPiles</summary>
        public static void AddTrapPiles()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            UiFactory.Font = EnsureFont();
            var ctrl = Object.FindFirstObjectByType<GameController>(FindObjectsInactive.Include);
            Transform canvas = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponent<Canvas>() != null) { canvas = root.transform; break; }
            var prefab = AssetDatabase.LoadAssetAtPath<ZonePileView>(PrefabDir + "/ZonePile.prefab");
            if (ctrl == null || canvas == null || prefab == null)
            {
                Debug.LogError("UTCG: " + ScenePath + " has no GameController or no Canvas, or there is no ZonePile prefab. Use UTCG > Rebuild UI In Scene instead.");
                return;
            }
            foreach (var name in new[] { "TrapBot", "TrapMe" })
            {
                var old = canvas.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // with the other piles beside the board: after the player's Actived pile, so the zone viewer stays in front of them
            var bot = PlaceZonePile(canvas, prefab, "TrapBot", ZoneKind.Trap, GameController.BOT_IDX);
            var me = PlaceZonePile(canvas, prefab, "TrapMe", ZoneKind.Trap, GameController.ME);
            var actived = canvas.Find("ActivedMe");
            if (actived != null)
            {
                bot.transform.SetSiblingIndex(actived.GetSiblingIndex() + 1);
                me.transform.SetSiblingIndex(bot.transform.GetSiblingIndex() + 1);
            }
            foreach (var pile in new[] { bot, me }) UiFactory.SetLayerRecursively(pile.gameObject, UiLayer);

            ctrl.TrapBot = bot;
            ctrl.TrapMe = me;
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("UTCG: trap piles added to " + ScenePath);
        }

        // ---------- card preview: the selected / pointed-at card in full, on the right edge under the LOG button ----------
        private static CardPreviewView BuildPreview(Transform parent)
        {
            var root = UiFactory.Node("CardPreview", parent);
            UiFactory.Place(UiFactory.Rect(root), TopRightCorner, TopRightCorner,
                new Vector2(-Margin, -PreviewTop), new Vector2(RightWidth, PreviewHeight));
            var v = root.AddComponent<CardPreviewView>();

            // what is left when there is nothing to show: an outline and a hint (saved hidden)
            var empty = UiFactory.Frame("Empty", root.transform, UiTheme.Line, Frame);
            var emptyText = UiFactory.Text("Hint", empty.transform, "ชี้หรือเลือกการ์ด\nเพื่อดูรายละเอียด", F1, UiTheme.LineStrong, TextAlignmentOptions.Center, FontStyles.Normal, true);
            UiFactory.Stretch(emptyText.rectTransform, 20, 20, 20, 20);
            v.EmptyRoot = empty.gameObject;
            v.EmptyRoot.SetActive(false);

            // the card, saved with sample content so it can be styled by eye
            v.Face = BuildCardFace(root.transform);
            UiFactory.Stretch((RectTransform)v.Face.transform);
            return v;
        }

        /// <summary>
        /// A card in full (CardFaceView), with sample content: the art with name, type and the
        /// numbers beside it, and the effect box, which takes whatever height is left. The caller
        /// places the returned object; 432 wide, its effect box has whole lines when the object is
        /// 416 high (eight lines) or a multiple of 32 less.
        /// </summary>
        private static CardFaceView BuildCardFace(Transform parent)
        {
            var content = UiFactory.Framed("Card", parent, UiTheme.LineStrong, UiTheme.Panel, Frame, out var border, out _);
            var v = border.gameObject.AddComponent<CardFaceView>();
            v.Border = border;
            // 10 at the sides and 8 between art and text leave the text 292 units: "MONSTER · ในมือของคุณ" is 290
            UiFactory.VStack(content.gameObject, 8, 12, true, false, true, true).padding = new RectOffset(10, 10, 12, 12);

            // head: the art on the left; name, type and the numbers beside it
            var head = UiFactory.Node("Header", content);
            UiFactory.HStack(head, 8, 0, false, false, true, true, TextAnchor.UpperLeft);
            UiFactory.Size(head, flexH: 0);   // the effect box takes the spare height, not this row
            var art = UiFactory.Framed("Art", head.transform, UiTheme.Line, UiTheme.Panel2, ThinFrame, out var artBorder, out _);
            float artBox = PreviewArt + 2 * ThinFrame + 4;
            UiFactory.Size(artBorder.gameObject, prefW: artBox, minW: artBox, prefH: artBox, minH: artBox);
            v.ArtImage = UiFactory.Art("Picture", art, _sampleUnitArt);
            UiFactory.Place(v.ArtImage.rectTransform, Centre, Centre, Vector2.zero, new Vector2(PreviewArt, PreviewArt));

            var info = UiFactory.Node("Info", head.transform);
            UiFactory.VStack(info, 2, 0, true, false, true, true);
            UiFactory.Size(info, flexW: 1);
            v.NameText = UiFactory.Text("Name", info.transform, "Annoying Dog", F1, UiTheme.Text, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);   // a long name takes a second line
            v.TypeText = UiFactory.Text("Type", info.transform, "Monster", F1, UiTheme.Muted, TextAlignmentOptions.TopLeft, FontStyles.UpperCase, true);

            // cost, ATK and HP in a row of boxes; each shows only when the card has it
            var numbers = UiFactory.Node("Numbers", info.transform);
            UiFactory.HStack(numbers, 6, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(numbers, prefH: Line, minH: Line);
            v.CostText = Box("Cost", numbers.transform, "D 1", UiTheme.Dt, 60, out v.CostRoot);
            var stats = UiFactory.Node("Stats", numbers.transform);
            UiFactory.HStack(stats, 6, 0, false, false, true, true, TextAnchor.MiddleLeft);
            v.StatsRoot = stats;
            v.AtkText = Box("Atk", stats.transform, "⚔ 1", UiTheme.Warn, 80, out v.AtkRoot);   // "⚔ 10" and "♥ 20" are 68
            v.HpText = Box("Hp", stats.transform, "♥ 5", UiTheme.Good, 80, out _);

            var effect = UiFactory.Framed("Effect", content, UiTheme.Line, UiTheme.Bg, ThinFrame, out var effectBorder, out _);
            UiFactory.Size(effectBorder.gameObject, flexH: 1, minH: 96);
            // the effect text with the card description under it, as tall as they need; what does not
            // fit is cut by the mask, which ends where the eighth line does
            var viewport = UiFactory.Node("Viewport", effect);
            UiFactory.Stretch(UiFactory.Rect(viewport), 0, 0, 0, 4);
            viewport.AddComponent<RectMask2D>();
            var texts = UiFactory.Node("Texts", viewport.transform);
            UiFactory.TopStretch(UiFactory.Rect(texts), 0, 0, 0, 0);
            var textLayout = UiFactory.VStack(texts, 8, 0, true, false, true, true);
            textLayout.padding = new RectOffset(8, 6, 8, 0);
            texts.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            v.RulesText = UiFactory.Text("Effect", texts.transform, v.NoEffectText, F1, UiTheme.Muted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            v.DescriptionText = UiFactory.Text("Description", texts.transform, "คำอธิบายการ์ด (Card Description)", F1, UiTheme.Muted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            return v;
        }

        /// <summary>A number in a small frame of its own colour (cost, ATK, HP of the card preview).</summary>
        private static TextMeshProUGUI Box(string name, Transform parent, string text, Color color, float width, out GameObject root)
        {
            var content = UiFactory.Framed(name, parent, color, UiTheme.Panel2, ThinFrame, out var border, out _);
            UiFactory.Size(border.gameObject, prefW: width, minW: width, prefH: Line, minH: Line);
            root = border.gameObject;
            var t = UiFactory.Text("Text", content, text, F1, color, TextAlignmentOptions.Capline, FontStyles.Normal, false);
            UiFactory.Stretch(t.rectTransform);
            return t;
        }

        // ---------- the card that is being used: over the card preview and the log until it takes effect ----------
        private static PlayedCardView BuildPlayedCard(Transform parent)
        {
            // the rectangle of the log drawer, and after it in the canvas
            var root = UiFactory.Node("PlayedCard", parent);
            UiFactory.Place(UiFactory.Rect(root), TopRightCorner, TopRightCorner,
                new Vector2(-(Margin - LogCover), -(PreviewTop - LogCover)), new Vector2(RightWidth + 2 * LogCover, PreviewHeight + 2 * LogCover));
            var v = root.AddComponent<PlayedCardView>();

            // the frame is in the colour of the side that used the card (the view sets it; saved as the bot's)
            var content = UiFactory.Framed("Panel", root.transform, UiTheme.Bot, UiTheme.Bg, Frame, out v.Border, out var fill);
            UiFactory.Stretch(v.Border.rectTransform);
            fill.raycastTarget = true;   // a click on the card must not reach the log under it
            v.Panel = v.Border.gameObject;

            // title and time bar are placed by hand, not by a layout group: the bar is sized from its track the moment the box opens
            v.TitleText = UiFactory.Text("Title", content, "บอทใช้การ์ด", F1, UiTheme.Bot, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.TopStretch(v.TitleText.rectTransform, PlayedInset, PlayedInset, 6, Line);
            var track = UiFactory.Panel("TimeTrack", content, UiTheme.Line);
            UiFactory.TopStretch(track.rectTransform, PlayedInset, PlayedInset, 44, 8);
            v.TimeBar = UiFactory.Panel("TimeBar", track.transform, UiTheme.Bot);
            var bar = v.TimeBar.rectTransform;
            bar.anchorMin = new Vector2(0, 0); bar.anchorMax = new Vector2(0, 1); bar.pivot = new Vector2(0, 0.5f);
            bar.anchoredPosition = Vector2.zero; bar.sizeDelta = new Vector2(RightWidth - 2 * PlayedInset, 0);

            v.Card = BuildCardFace(content);
            UiFactory.Stretch((RectTransform)v.Card.transform, 0, PlayedHeader, 0, 0);
            v.Panel.SetActive(false);
            return v;
        }

        // ---------- hint: what to do now, standing on the Soul bar, D and the phase button ----------
        private static TextMeshProUGUI BuildHint(Transform parent)
        {
            var t = UiFactory.Text("Hint", parent, "คำใบ้ของเฟสปัจจุบันจะแสดงตรงนี้", F1, UiTheme.Muted, TextAlignmentOptions.BottomLeft, FontStyles.Normal, true);
            UiFactory.Place(t.rectTransform, BottomRightCorner, BottomRightCorner,
                new Vector2(-Margin, BottomMargin + TurnPanelHeight + RightGap + SoulBarHeight + RightGap), new Vector2(RightWidth, HintHeight));
            return t;
        }

        // ---------- Soul bar: the player's Soul, the cost of its skill and the buttons that use it, over D ----------
        private static SoulBarView BuildSoulBar(Transform parent)
        {
            var root = UiFactory.Node("SoulBar", parent);
            UiFactory.Place(UiFactory.Rect(root), BottomRightCorner, BottomRightCorner,
                new Vector2(-Margin, BottomMargin + TurnPanelHeight + RightGap), new Vector2(RightWidth, SoulBarHeight));
            var v = root.AddComponent<SoulBarView>();
            UiFactory.HStack(root, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);

            // the picture and the cost take the room the buttons leave; the pointer on either shows what the skill does
            var info = UiFactory.Panel("Info", root.transform, new Color(0, 0, 0, 0), true);
            UiFactory.HStack(info.gameObject, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(info.gameObject, flexW: 1, minW: 0, prefH: SoulBarHeight, minH: SoulBarHeight);
            v.InfoTooltip = info.gameObject.AddComponent<TooltipTrigger>();
            v.InfoTooltip.Text = SoulText.Tooltip(SoulColor.Red);
            v.ArtImage = UiFactory.Art("Art", info.transform, _sampleSoulArt);
            UiFactory.Size(v.ArtImage.gameObject, prefW: 32, minW: 32, prefH: 32, minH: 32);
            v.CostText = UiFactory.Text("Cost", info.transform, SoulDefinition.Get(SoulColor.Red).CostText, F1, UiTheme.Dt, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.CostText.overflowMode = TextOverflowModes.Ellipsis;
            UiFactory.Size(v.CostText.gameObject, flexW: 1, minW: 0, prefH: Line);

            // the buttons are saved as the red Soul has them: one that walks; the view relabels and resizes them
            string[] samples = { "เดิน", "ยกเลิก" };
            for (int i = 0; i < SoulBarView.ButtonCount; i++)
            {
                var b = UiFactory.Button("Button" + i, root.transform, samples[i], SoulBarHeight);
                v.Buttons[i] = b.Button;
                v.Labels[i] = b.Label;
                v.Layouts[i] = b.Layout;
                v.Tooltips[i] = b.Button.gameObject.AddComponent<TooltipTrigger>();
            }
            v.Buttons[1].gameObject.SetActive(false);
            v.ButtonPadding = 2 * (ThinFrame + 12);
            return v;
        }

        // ---------- hand (horizontal scroller of card prefabs) ----------
        private static HandView BuildHand(Transform parent, CardView cardPrefab)
        {
            var sr = UiFactory.Scroll("Hand", parent, true, false, out var content);
            UiFactory.Place((RectTransform)sr.transform, BottomCentre, BottomCentre,
                new Vector2(CentreOffset, BottomMargin), new Vector2(CentreWidth, HandHeight));
            var v = sr.gameObject.AddComponent<HandView>();
            // content strip: fixed height, as wide as the cards and hung on the middle of the scroller, so
            // the hand stays centred under the board (the ScrollRect only moves it once it is wider than
            // the scroller); the layout group sizes each card slot from its LayoutElement and keeps the
            // cards on the bottom edge, which leaves the room above them for a selected card to lift into
            content.anchorMin = new Vector2(0.5f, 1); content.anchorMax = new Vector2(0.5f, 1); content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = new Vector2(0, HandHeight);
            UiFactory.HStack(content.gameObject, CardGap, 2, false, false, true, true, TextAnchor.LowerLeft);
            content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            v.Content = content;
            v.EmptyText = UiFactory.Text("Empty", sr.transform, "ไม่มีการ์ดในมือ", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Stretch(v.EmptyText.rectTransform, 8, 0, 8, 0);
            v.CardPrefab = cardPrefab;
            return v;
        }

        // ---------- bottom right: D and the phase button ----------
        private static TurnPanelView BuildTurnPanel(Transform parent)
        {
            var root = UiFactory.Node("TurnPanel", parent);
            UiFactory.Place(UiFactory.Rect(root), BottomRightCorner, BottomRightCorner,
                new Vector2(-Margin, BottomMargin), new Vector2(RightWidth, TurnPanelHeight));
            var v = root.AddComponent<TurnPanelView>();
            UiFactory.VStack(root, TurnPanelGap, 0, true, false, true, true);

            var dbar = UiFactory.Node("DBar", root.transform);
            UiFactory.HStack(dbar, 12, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(dbar, prefH: DBarHeight, minH: DBarHeight);
            v.DText = UiFactory.Text("DNum", dbar.transform, "D 1/3", F1, UiTheme.Dt, TextAlignmentOptions.Left, FontStyles.Normal, false);
            v.PipsText = UiFactory.Text("Pips", dbar.transform, "■" + ColorTag(UiTheme.LineStrong) + "□□</color>", F1, UiTheme.Dt, TextAlignmentOptions.Left, FontStyles.Normal, false);
            UiFactory.Size(v.PipsText.gameObject, flexW: 1);

            var content = UiFactory.Framed("PhaseButton", root.transform, UiTheme.Button, UiTheme.Panel2, Frame, out v.PhaseBorder, out var fill);
            UiFactory.Size(v.PhaseBorder.gameObject, prefH: PhaseButtonHeight, minH: PhaseButtonHeight);
            fill.raycastTarget = true;
            v.PhaseButton = v.PhaseBorder.gameObject.AddComponent<Button>();
            v.PhaseButton.targetGraphic = fill;
            // frame and label say orange / pink and go yellow under the pointer: TurnPanelView paints them, the skin watches the pointer
            v.PhaseButton.transition = Selectable.Transition.None;
            v.PhaseSkin = UiFactory.Skin(v.PhaseButton, UiTheme.Button, UiTheme.ButtonLit);
            UiFactory.VStack(content.gameObject, 0, 2, true, false, true, true, TextAnchor.MiddleCenter);
            v.PhaseLabel = UiFactory.Text("Label", content, "Fight Phase", F2, UiTheme.Button, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(v.PhaseLabel.gameObject, prefH: 60);
            v.PhaseSubLabel = UiFactory.Text("Sub", content, "กดเพื่อเข้าสู่ Fight Phase", F1, UiTheme.Muted, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(v.PhaseSubLabel.gameObject, prefH: Line);
            return v;
        }

        // ---------- log: the LOG button and the drawer it opens in front of the card preview ----------
        private static LogView BuildLog(Transform parent)
        {
            var toggle = UiFactory.Button("LogButton", parent, "LOG ON/OFF", LogButtonHeight);
            toggle.Label.alignment = TextAlignmentOptions.Capline;   // capitals only
            UiFactory.Place(toggle.Border.rectTransform, TopRightCorner, TopRightCorner,
                new Vector2(-Margin, -ContentTop), new Vector2(RightWidth, LogButtonHeight));

            // The root stays active and holds the LogView; Panel is what slides and is saved hidden.
            // The drawer is the card preview's rectangle and a little more on every side, and comes
            // after the preview in the canvas, so the open log hides the preview completely. The LOG
            // button above it stays free.
            var root = UiFactory.Node("LogDrawer", parent);
            UiFactory.Place(UiFactory.Rect(root), TopRightCorner, TopRightCorner,
                new Vector2(-(Margin - LogCover), -(PreviewTop - LogCover)), new Vector2(RightWidth + 2 * LogCover, PreviewHeight + 2 * LogCover));
            var v = root.AddComponent<LogView>();
            v.ToggleButton = toggle.Button;

            var content = UiFactory.Framed("Panel", root.transform, UiTheme.LineStrong, UiTheme.Panel, Frame, out var border, out var fill);
            UiFactory.Stretch(border.rectTransform);
            fill.raycastTarget = true;   // a click on the drawer must not reach what it covers
            v.Panel = border.rectTransform;
            // header 40, gap 8: the 352 units left for the lines are eleven of them exactly, so the
            // newest lines end on the bottom edge and the oldest visible one is not cut through
            UiFactory.VStack(content.gameObject, 8, 8, true, false, true, true);

            var head = UiFactory.Node("Header", content);
            UiFactory.HStack(head, 8, 0, false, false, true, true, TextAnchor.MiddleLeft);
            UiFactory.Size(head, prefH: 40, minH: 40);
            var label = UiFactory.ZoneLabel("Label", head.transform, "Log · บันทึกการเล่น");
            UiFactory.Size(label.gameObject, flexW: 1);
            v.CloseButton = UiFactory.Button("CloseButton", head.transform, "ปิด »").Button;

            v.Scroll = TextScroll("Scroll", content, "บันทึกการเล่นจะแสดงตรงนี้", out v.Text);
            UiFactory.Size(v.Scroll.gameObject, flexH: 1, minH: 120);

            border.gameObject.SetActive(false);
            return v;
        }

        private const float ScrollbarWidth = 8f;

        /// <summary>
        /// A vertical scroll view around one wrapping text. The content is as wide as the viewport and
        /// as tall as the text (layout group + size fitter), so the ScrollRect knows how far it can scroll.
        /// A bar on the right edge shows where in the text the view is; it hides while everything fits.
        /// </summary>
        private static ScrollRect TextScroll(string name, Transform parent, string placeholder, out TextMeshProUGUI text)
        {
            var sr = UiFactory.Scroll(name, parent, false, true, out var content);
            content.sizeDelta = Vector2.zero;
            var layout = UiFactory.VStack(content.gameObject, 0, 0, true, false, true, true);
            // top: a tone mark on the first line reaches above the line, keep it inside the mask;
            // right: the text stays clear of the scrollbar
            layout.padding = new RectOffset(0, (int)ScrollbarWidth + 4, 8, 0);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            text = UiFactory.Text("Text", content, placeholder, F1, UiTheme.Text, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            sr.scrollSensitivity = 48;

            var track = UiFactory.Panel("Scrollbar", sr.transform, UiTheme.Line, true);
            var trt = track.rectTransform;
            trt.anchorMin = new Vector2(1, 0); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(1, 0.5f);
            trt.anchoredPosition = Vector2.zero; trt.sizeDelta = new Vector2(ScrollbarWidth, 0);
            var area = UiFactory.Node("Sliding Area", track.transform);
            UiFactory.Stretch(UiFactory.Rect(area));
            var handle = UiFactory.Panel("Handle", area.transform, UiTheme.LineStrong, true);
            UiFactory.Stretch(handle.rectTransform);   // the Scrollbar moves and sizes it through its anchors
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            UiFactory.StyleButton(bar);
            sr.verticalScrollbar = bar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return sr;
        }

        // ---------- tooltip (one for the whole scene, above everything but the dialogs) ----------
        private static TooltipView BuildTooltip(Transform parent)
        {
            var layer = UiFactory.Node("Tooltip", parent);
            UiFactory.Stretch(UiFactory.Rect(layer));
            var v = layer.AddComponent<TooltipView>();

            // nothing here is a raycast target: the tooltip must never take the pointer from what it describes
            UiFactory.Framed("Panel", layer.transform, UiTheme.Text, UiTheme.Panel2, ThinFrame, out var border, out _);
            v.Panel = border.rectTransform;
            UiFactory.Place(v.Panel, Centre, TopLeftCorner, new Vector2(-560, 60), new Vector2(v.MaxWidth, 116));
            v.Text = UiFactory.Text("Text", border.transform, UiTheme.Emphasise("<b>ชื่อ</b>\nคำอธิบายของสิ่งที่ชี้ค้างไว้จะแสดงในกล่องนี้"), F1, UiTheme.Text, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            UiFactory.Stretch(v.Text.rectTransform, v.Padding.x, v.Padding.y, v.Padding.x, v.Padding.y);
            border.gameObject.SetActive(false);
            return v;
        }

        // ---------- overlay (rules / game over), saved inactive ----------
        private static OverlayView BuildOverlay(Transform parent)
        {
            var dim = UiFactory.Panel("Overlay", parent, UiTheme.OverlayDim, true);
            UiFactory.Stretch(dim.rectTransform);
            var v = dim.gameObject.AddComponent<OverlayView>();

            var content = UiFactory.Framed("Dialog", dim.transform, UiTheme.Text, UiTheme.Panel, Frame, out var border, out _);
            v.Dialog = border.rectTransform;
            v.Dialog.anchorMin = Centre; v.Dialog.anchorMax = Centre; v.Dialog.pivot = Centre;
            v.Dialog.sizeDelta = v.RulesSize;
            UiFactory.VStack(content.gameObject, 12, 20, true, false, true, true, TextAnchor.UpperCenter);

            v.TitleText = UiFactory.Text("Title", content, "กติกาที่ใช้ในต้นแบบนี้", F2, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Normal, false);
            UiFactory.Size(v.TitleText.gameObject, prefH: BigLine);
            v.BodyScroll = TextScroll("Body", content, UiTheme.Emphasise(OverlayView.RulesText), out v.BodyText);
            UiFactory.Size(v.BodyScroll.gameObject, flexH: 1, minH: 64);

            var actions = UiFactory.Node("Actions", content);
            UiFactory.HStack(actions, 8, 0, false, false, true, true, TextAnchor.MiddleCenter);
            UiFactory.Size(actions, prefH: 44, minH: 44);
            var action = UiFactory.Button("ActionButton", actions.transform, "ปิด", 44, 200);
            v.ActionButton = action.Button;
            v.ActionLabel = action.Label;

            dim.gameObject.SetActive(false);
            return v;
        }
    }
}
