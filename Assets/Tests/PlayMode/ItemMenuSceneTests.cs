// ItemMenuSceneTests.cs — proves the item menu and the shop of the Game scene (Rules.ItemShop).
// The player's bag (where the item deck was) opens a box of words in front of the board, as in the
// menus of the games this is a fan work of: the items of the bag by name, a red heart on the line
// the cursor is on, ใช้ / ข้อมูล / ทิ้ง at the bottom, no pictures. A click picks an item, ข้อมูล says
// what it does, ใช้ uses it at once or, for an item with a target, lets the player aim it on the
// board, ทิ้ง throws it away. One item a turn, and the turn an item is used in has no Fight phase:
// the phase button ends it. The SHOP block beside the board shows the G of both players and opens
// the shop of the current Field card, a box of the same kind: the items on sale with their price,
// ซื้อ / ข้อมูล; what is bought goes into the bag, what is sold stays on its line with who bought
// it (คุณซื้อ / บอทซื้อ). What is bought floats up beside the SHOP block, "+Pie" on the buyer's side.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.PlayMode
{
    public class ItemMenuSceneTests
    {
#if UNITY_EDITOR
        private const int ME = GameController.ME;
        private const int BOT = GameController.BOT_IDX;

        private Scene _scene;

        private IEnumerator LoadGameScene()
        {
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = StarterDeckKind.Mock;   // these tests were written for the mock deck (the seed-7 game)
            DeckChoice.StarterSoul = SoulColor.Red;
            DeckChoice.BotSoul = SoulPick.Red;
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Game.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            Assert.IsTrue(_scene.isLoaded);
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl, "scene must contain a GameController");
            Assert.IsTrue(ctrl.enabled, "GameController disables itself when a view reference is missing");
            Assert.IsNotNull(ctrl.ItemMenu, "the scene has the item menu");
            Assert.IsNotNull(ctrl.Shop, "the scene has the shop");
            Assert.IsNotNull(ctrl.ShopPile, "the scene has the SHOP block");
            // these tests act and look in the same frame: a used card takes effect at once
            ctrl.Feel.BotCardShowTime = 0f; ctrl.Feel.MyCardShowTime = 0f; ctrl.Feel.TrapShowTime = 0f;
            ctrl.BotDelay = 0.01f;
        }

        [UnityTearDown]
        public IEnumerator UnloadGameScene()
        {
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = null;
            DeckChoice.StarterSoul = null;
            DeckChoice.BotSoul = null;
        }

        private static GameController Controller() => Object.FindFirstObjectByType<GameController>();

        /// <summary>The seed-7 game (the bot plays first), brought to the player's Act phase.</summary>
        private static IEnumerator StartMyAct(GameController ctrl)
        {
            ctrl.Seed = 7;
            ctrl.NewGame();
            float timeout = 5f;
            while ((ctrl.BotBusy || ctrl.State.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(ME, ctrl.State.Current, "the bot's first turn is over");
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
            Assert.AreEqual(Phase.Act, ctrl.State.Phase);
            Assert.IsTrue(GameEngine.HasFightPhase(ctrl.State), "my first turn has a Fight phase (only turn 1 has none)");
        }

        /// <summary>Items into the player's bag, as if bought, and the screen redrawn.</summary>
        private static void Give(GameController ctrl, params float[] cids)
        {
            foreach (var cid in cids) ctrl.State.Players[ME].Bag.Add(new CardInstance(ctrl.State.NextIid++, cid));
            ctrl.Render();
        }

        /// <summary>The first line of the menu that lists this item.</summary>
        private static int LineOf(ItemMenuView menu, float cid)
        {
            for (int i = 0; i < menu.Entries.Count; i++) if (menu.Entries[i].Cid == cid) return i;
            Assert.Fail("the menu lists card " + cid);
            return -1;
        }

        /// <summary>Puts these items on sale in place of what the shop has, at the price of their cards.</summary>
        private static void Stock(GameState st, params float[] cids)
        {
            st.Shop.Clear();
            foreach (float cid in cids) st.Shop.Add(new ShopSlot { Item = new CardInstance(st.NextIid++, cid), Price = st.Cards[cid].Price });
        }

        /// <summary>The first place of the shop that sells this item and is not sold.</summary>
        private static int SlotOf(GameState st, float cid, int after = -1)
        {
            for (int i = after + 1; i < st.Shop.Count; i++) if (st.Shop[i].Item.Cid == cid && !st.Shop[i].Sold) return i;
            Assert.Fail("the shop sells card " + cid);
            return -1;
        }

        private static Rect WorldRect(Component c)
        {
            var corners = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>The object a pointer in the middle of the target would hit first, through the scene's EventSystem.</summary>
        private static GameObject TopHit(Transform target)
        {
            var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var eventSystem = EventSystem.current;
            var data = new PointerEventData(eventSystem) { position = RectTransformUtility.WorldToScreenPoint(cam, WorldRect(target).center) };
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(data, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static void AssertHitsInside(Transform target, Transform inside, string what)
        {
            var hit = TopHit(target);
            Assert.IsNotNull(hit, what + ": nothing under the pointer");
            Assert.IsTrue(hit.transform.IsChildOf(inside), what + ": the pointer hits " + hit.name + " instead");
        }

        private static void AssertColour(Color expected, Color actual, string what)
        {
            Assert.IsTrue(Mathf.Abs(expected.r - actual.r) < 0.01f && Mathf.Abs(expected.g - actual.g) < 0.01f && Mathf.Abs(expected.b - actual.b) < 0.01f,
                what + ": expected #" + ColorUtility.ToHtmlStringRGB(expected) + " but was #" + ColorUtility.ToHtmlStringRGB(actual));
        }

        private static void AssertFits(TMPro.TMP_Text text, string what)
        {
            text.ForceMeshUpdate();
            Assert.IsFalse(text.isTextTruncated, what + ": \"" + text.text + "\" is cut");
            // a text that makes its font smaller for a long name (Name Fit Text) is measured as it is drawn: preferredWidth is the width at full size
            float width = text.enableAutoSizing ? text.renderedWidth : text.preferredWidth, height = text.enableAutoSizing ? text.renderedHeight : text.preferredHeight;
            Assert.LessOrEqual(width, text.rectTransform.rect.width + 0.5f, what + ": \"" + text.text + "\" is wider than its box");
            Assert.LessOrEqual(height, text.rectTransform.rect.height + 0.5f, what + ": \"" + text.text + "\" is taller than its box");
        }

        /// <summary>A text that wraps its lines (the words of ข้อมูล): every line it wraps into fits the height of its box.</summary>
        private static void AssertFitsWrapped(TMPro.TMP_Text text, string what)
        {
            Assert.AreNotEqual(TMPro.TextWrappingModes.NoWrap, text.textWrappingMode, what + " wraps its lines");
            text.ForceMeshUpdate();
            Assert.IsFalse(text.isTextTruncated, what + ": \"" + text.text + "\" is cut");
            Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 0.5f, what + ": \"" + text.text + "\" is taller than its box");
        }

        /// <summary>The text stands as it was written: no line is too wide for the box and broken by it.</summary>
        private static void AssertNoLineBroken(TMPro.TMP_Text text, string what)
        {
            Canvas.ForceUpdateCanvases();   // a box opened in this frame has not been laid out yet: its text has no width to wrap in
            text.ForceMeshUpdate();
            Assert.AreEqual(text.text.Split('\n').Length, text.textInfo.lineCount, what + ": a line is too wide and was broken:\n" + text.text);
        }

        private static void AssertHintFits(GameController ctrl, string what)
        {
            var hint = ctrl.HintText;
            hint.ForceMeshUpdate();
            Assert.LessOrEqual(hint.textInfo.lineCount, 4, what + ": lines of \"" + hint.text + "\"");
            Assert.LessOrEqual(hint.preferredHeight, hint.rectTransform.rect.height + 0.5f, what + ": the hint fits its box");
        }

        private static void AssertNoPictures(GameObject panel, string what)
        {
            foreach (var image in panel.GetComponentsInChildren<Image>(true))
                Assert.IsNull(image.sprite, image.name + ": " + what + " has no pictures");
            Assert.AreEqual(0, panel.GetComponentsInChildren<RawImage>(true).Length, what + ": no pictures");
            Assert.AreEqual(0, panel.GetComponentsInChildren<CardView>(true).Length, what + ": no cards");
        }

        /// <summary>The one line the heart is in front of, among these, or null when it is on none.</summary>
        private static ItemMenuLine OneHeart(IEnumerable<ItemMenuLine> lines)
        {
            ItemMenuLine on = null;
            foreach (var line in lines)
            {
                if (!line.Heart.enabled) continue;
                Assert.IsNull(on, "one heart only: on " + (on != null ? on.name : "") + " and on " + line.name);
                on = line;
            }
            return on;
        }

        private static ItemMenuLine Cursor(ItemMenuView menu)
        {
            var lines = new List<ItemMenuLine> { menu.UseOption, menu.InfoOption, menu.DropOption };
            for (int i = 0; i < menu.Entries.Count; i++) lines.Add(menu.RowAt(i));
            return OneHeart(lines);
        }

        private static ItemMenuLine Cursor(ShopView shop)
        {
            var lines = new List<ItemMenuLine> { shop.BuyOption, shop.InfoOption };
            for (int i = 0; i < shop.RowCount; i++) lines.Add(shop.RowAt(i));
            return OneHeart(lines);
        }

        // ---------- the bag and the item menu ----------
        [UnityTest]
        public IEnumerator Bag_OpensAMenuOfWords_InFrontOfTheBoard()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var menu = ctrl.ItemMenu;
            var bag = ctrl.DecksMe.ItemDeck;
            Assert.AreEqual(0, me.Bag.Count, "nobody has an item to begin with");
            Assert.AreEqual(0, me.ItemDeck.Count, "no deck brings items");
            Assert.IsFalse(menu.IsOpen, "the menu starts closed");

            // an empty bag: grey, it says where items come from, and it opens to look
            Assert.AreEqual(PlayerDecksView.BagTitle, bag.TitleText.text);
            Assert.AreEqual("0", bag.CountText.text);
            Assert.AreEqual("ว่าง · ซื้อที่ SHOP", bag.SubText.text);
            AssertColour(UiTheme.LineStrong, bag.Border.color, "an empty bag: nothing to use");
            Assert.IsTrue(bag.Button.interactable, "it can be opened to look");
            bag.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual("ไอเทม 0/8", menu.TitleText.text);
            Assert.IsTrue(menu.EmptyText.gameObject.activeInHierarchy, "the line of an empty bag in place of the list");
            Assert.AreEqual(ItemText.Empty, menu.EmptyText.text);
            Assert.AreEqual("", menu.NoteText.text);
            foreach (var option in new[] { menu.UseOption, menu.InfoOption, menu.DropOption })
            {
                Assert.IsFalse(option.Button.interactable, option.name + ": nothing to do it to");
                AssertColour(UiTheme.LineStrong, option.Label.color, option.name + " is grey");
            }
            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFitsWrapped(menu.EmptyText, "the line of an empty bag");
            AssertNoLineBroken(menu.EmptyText, "the line of an empty bag");
            bag.Button.onClick.Invoke();
            Assert.IsFalse(menu.IsOpen);

            // two items bought: the bag is orange and says it uses an item, the hint tells of it and of its price
            Give(ctrl, CardDatabase.Pie, CardDatabase.DogBone);
            Assert.AreEqual("2", bag.CountText.text);
            Assert.AreEqual("กดเพื่อใช้ไอเทม", bag.SubText.text);
            AssertColour(UiTheme.Button, bag.Border.color, "an item can be used: the bag can be pressed");
            StringAssert.Contains("กดกระเป๋าเพื่อใช้ไอเทม 1 ชิ้น", ctrl.HintText.text);
            StringAssert.Contains(GameController.ItemNoFightLine, ctrl.HintText.text);
            AssertHintFits(ctrl, "Act phase with an item to use");

            // a click on the bag opens the menu
            bag.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen, "the bag opens the item menu");
            Assert.IsTrue(ctrl.IsItemMenuOpen);
            Assert.IsFalse(menu.InfoShown, "the list first");
            Assert.AreEqual(GameController.ItemMenuHint, ctrl.HintText.text);
            AssertHintFits(ctrl, "item menu");
            Assert.AreEqual("เมนูไอเทมเปิดอยู่", bag.SubText.text);
            AssertColour(UiTheme.Text, bag.Border.color, "the bag of the open menu: the white frame");
            Assert.AreEqual(2, me.Bag.Count, "opening the menu uses nothing");
            Assert.AreEqual(Phase.Act, st.Phase);

            // the items by name, one line each, in the order they were bought, nothing on the right
            var entries = ItemText.Entries(st, ME);
            Assert.AreEqual(2, menu.Entries.Count);
            int pie = LineOf(menu, CardDatabase.Pie), bone = LineOf(menu, CardDatabase.DogBone);
            Assert.AreEqual(menu.Entries.Count, menu.List.GetComponentsInChildren<ItemMenuLine>(false).Length, "one row per item, no more");
            for (int i = 0; i < entries.Count; i++)
            {
                var row = menu.RowAt(i);
                Assert.IsNotNull(row, "row " + i);
                Assert.IsTrue(row.gameObject.activeInHierarchy, "row " + i + " is on screen");
                Assert.AreEqual(entries[i].Iid, menu.Entries[i].Iid, "row " + i + ": the order of the bag");
                Assert.AreEqual(entries[i].Card.cardName, row.Label.text, "row " + i + ": the item's name");
                Assert.AreEqual("", row.Count.text, "row " + i + ": one line is one item, no count");
            }
            Assert.AreEqual("ไอเทม 2/8", menu.TitleText.text, "the title: the items in the bag and how many it holds");
            AssertNoPictures(menu.Panel, "the item menu");

            // the heart: red, on the first item that can be used (Pie; nobody is hurt, so Dog Bone has nothing to heal)
            Assert.AreEqual((float?)CardDatabase.Pie, menu.PickedCid, "the item that can be used is picked");
            var cursor = Cursor(menu);
            Assert.AreSame(menu.RowAt(pie), cursor, "the heart is on the picked item");
            Assert.AreEqual(ItemText.Heart, cursor.Heart.text);
            AssertColour(UiTheme.Soul, cursor.Heart.color, "the heart is red");
            AssertColour(UiTheme.ButtonLit, menu.RowAt(pie).Label.color, "the picked item is yellow");
            AssertColour(UiTheme.Muted, menu.RowAt(bone).Label.color, "an item that cannot be used now is grey");

            // under the list: the price of using an item; at the bottom ใช้, ข้อมูล and ทิ้ง, orange like any button
            Assert.AreEqual(ItemText.Rule, menu.NoteText.text);
            AssertColour(UiTheme.Muted, menu.NoteText.color, "the price is not a warning");
            Assert.AreEqual(ItemText.UseLabel, menu.UseOption.Label.text);
            Assert.AreEqual(ItemText.InfoLabel, menu.InfoOption.Label.text);
            Assert.AreEqual(ItemText.DropLabel, menu.DropOption.Label.text);
            foreach (var option in new[] { menu.UseOption, menu.InfoOption, menu.DropOption })
            {
                Assert.IsTrue(option.Button.interactable, option.name + " can be pressed");
                AssertColour(UiTheme.Button, option.Label.color, option.name + " is orange");
            }

            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFits(menu.TitleText, "title");
            AssertFits(menu.NoteText, "note");
            AssertNoLineBroken(menu.NoteText, "the price of an item");
            // every other reason the line can give stands on one line of the box as well
            foreach (var reason in new[] { GameEngine.OneItemReason, GameEngine.ItemActOnlyReason, GameEngine.NoItemTargetReason, GameEngine.PendingReason, GameEngine.NotYourTurnReason })
            {
                var note = menu.NoteText.text;
                menu.NoteText.text = reason;
                AssertNoLineBroken(menu.NoteText, "reason \"" + reason + "\"");
                menu.NoteText.text = note;
            }
            foreach (var option in new[] { menu.UseOption, menu.InfoOption, menu.DropOption }) AssertFits(option.Label, option.Label.text);
            for (int i = 0; i < menu.Entries.Count; i++) AssertFits(menu.RowAt(i).Label, "name of row " + i);

            // in front of the board and inside it: the hand, the piles, the SHOP block and the phase button stay free
            var board = WorldRect(ctrl.Board);
            var panel = WorldRect(menu.Panel.transform);
            Assert.IsTrue(panel.xMin >= board.xMin - 0.001f && panel.xMax <= board.xMax + 0.001f && panel.yMin >= board.yMin - 0.001f && panel.yMax <= board.yMax + 0.001f,
                "the menu " + panel + " lies on the board " + board);
            AssertHitsInside(ctrl.Board.Cell(GameState.Rows / 2, GameState.Cols / 2).transform, menu.Panel.transform, "the menu is in front of the board");
            for (int i = 0; i < menu.Entries.Count; i++) AssertHitsInside(menu.RowAt(i).transform, menu.RowAt(i).transform, "row " + i);
            foreach (var option in new[] { menu.UseOption, menu.InfoOption, menu.DropOption })
                AssertHitsInside(option.transform, option.transform, option.Label.text);
            AssertHitsInside(menu.CloseButton.transform, menu.CloseButton.transform, "the close button");
            AssertHitsInside(bag.transform, bag.transform, "the bag, to close the menu again");
            AssertHitsInside(ctrl.ShopPile.transform, ctrl.ShopPile.transform, "the SHOP block");
            AssertHitsInside(ctrl.TurnPanel.PhaseButton.transform, ctrl.TurnPanel.PhaseButton.transform, "the phase button");
            Assert.IsFalse(panel.Overlaps(WorldRect(ctrl.Hand)), "the hand stays free");
            Assert.IsFalse(panel.Overlaps(WorldRect(ctrl.Preview)), "the card preview stays readable");
            Assert.IsFalse(panel.Overlaps(WorldRect(ctrl.ShopPile)), "the SHOP block stays free");

            // a full bag: eight lines, each inside the list
            bag.Button.onClick.Invoke();
            Give(ctrl, Enumerable.Repeat(CardDatabase.DogBone, 6).ToArray());
            Assert.AreEqual(st.Rules.BagSize, me.Bag.Count);
            bag.Button.onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual("ไอเทม 8/8", menu.TitleText.text);
            var list = WorldRect(menu.List);
            for (int i = 0; i < 8; i++)
            {
                var row = WorldRect(menu.RowAt(i));
                Assert.IsTrue(row.yMin >= list.yMin - 0.5f && row.yMax <= list.yMax + 0.5f, "row " + i + " " + row + " lies in the list " + list);
                AssertHitsInside(menu.RowAt(i).transform, menu.RowAt(i).transform, "row " + i + " of a full bag");
            }
        }

        [UnityTest]
        public IEnumerator ItemMenu_PicksAnItem_SaysWhatItDoes_AndCloses()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var menu = ctrl.ItemMenu;
            var bag = ctrl.DecksMe.ItemDeck;
            var pointer = new PointerEventData(EventSystem.current);
            Give(ctrl, CardDatabase.Pie, CardDatabase.DogBone);
            bag.Button.onClick.Invoke();
            int pie = LineOf(menu, CardDatabase.Pie), bone = LineOf(menu, CardDatabase.DogBone);

            // a click on an item picks it: the heart follows; Dog Bone has nobody to heal, the line says so and ใช้ is grey
            menu.RowAt(bone).Button.onClick.Invoke();
            Assert.AreEqual((float?)CardDatabase.DogBone, menu.PickedCid);
            Assert.AreSame(menu.RowAt(bone), Cursor(menu));
            AssertColour(UiTheme.ButtonLit, menu.RowAt(bone).Label.color, "the picked item is yellow");
            AssertColour(UiTheme.Text, menu.RowAt(pie).Label.color, "an item that can be used, not picked: white");
            Assert.AreEqual(GameEngine.NoItemTargetReason, menu.NoteText.text, "why it cannot be used");
            AssertColour(UiTheme.Warn, menu.NoteText.color, "in the colour of a warning");
            AssertNoLineBroken(menu.NoteText, "no target");
            Assert.IsFalse(menu.UseOption.Button.interactable, "ใช้ cannot be pressed");
            AssertColour(UiTheme.LineStrong, menu.UseOption.Label.color, "ใช้ is grey");
            Assert.IsTrue(menu.DropOption.Button.interactable, "but it can be thrown away");
            int items = me.Bag.Count;
            menu.Use();
            Assert.IsTrue(menu.IsOpen, "nothing happens");
            Assert.AreEqual(items, me.Bag.Count);
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, ME));

            // ข้อมูล: what the picked item does, in place of the list, the heart on ข้อมูล
            menu.InfoOption.Button.onClick.Invoke();
            Assert.IsTrue(menu.InfoShown);
            Assert.IsFalse(menu.List.gameObject.activeSelf, "the list makes room for the words");
            Assert.IsTrue(menu.InfoButton.gameObject.activeInHierarchy);
            var bonecard = st.Cards[CardDatabase.DogBone];
            StringAssert.Contains(bonecard.cardName, menu.InfoText.text);
            StringAssert.Contains(bonecard.effect.Trim(), menu.InfoText.text, "what it does");
            StringAssert.Contains("ราคาในร้าน " + ItemText.Gold(bonecard.Price), menu.InfoText.text, "what it costs in the shop");
            Assert.AreSame(menu.InfoOption, Cursor(menu));
            AssertColour(UiTheme.ButtonLit, menu.InfoOption.Label.color, "ข้อมูล is lit while its words are shown");
            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFitsWrapped(menu.InfoText, "the words of Dog Bone");
            // a click on the words brings the list back, as ข้อมูล pressed again does
            menu.InfoButton.onClick.Invoke();
            Assert.IsFalse(menu.InfoShown);
            Assert.IsTrue(menu.List.gameObject.activeSelf);
            menu.InfoOption.Button.onClick.Invoke();
            Assert.IsTrue(menu.InfoShown);
            menu.InfoOption.Button.onClick.Invoke();
            Assert.IsFalse(menu.InfoShown);
            Assert.AreSame(menu.RowAt(bone), Cursor(menu), "the heart is back on the picked item");

            // the pointer on a line: the heart goes to it, and back when the pointer leaves
            menu.RowAt(pie).Button.onClick.Invoke();
            Assert.AreEqual(ItemText.Rule, menu.NoteText.text, "Pie can be used: the price again");
            AssertColour(UiTheme.Muted, menu.NoteText.color, "not a warning");
            AssertColour(UiTheme.Button, menu.UseOption.Label.color, "ใช้ can be pressed again");
            foreach (var option in new[] { menu.UseOption, menu.DropOption })
            {
                ExecuteEvents.Execute(option.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.AreSame(option, Cursor(menu), "the heart is on the line under the pointer");
                AssertColour(UiTheme.ButtonLit, option.Label.color, option.Label.text + " under the pointer");
                ExecuteEvents.Execute(option.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Assert.AreSame(menu.RowAt(pie), Cursor(menu));
            }
            ExecuteEvents.Execute(menu.RowAt(bone).gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreSame(menu.RowAt(bone), Cursor(menu));
            AssertColour(UiTheme.ButtonLit, menu.RowAt(bone).Label.color, "an item under the pointer is yellow");
            ExecuteEvents.Execute(menu.RowAt(bone).gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.AreSame(menu.RowAt(pie), Cursor(menu));
            Assert.AreEqual((float?)CardDatabase.Pie, menu.PickedCid, "pointing is not picking");

            // its own button closes it; opened again it starts over
            menu.RowAt(bone).Button.onClick.Invoke();
            menu.CloseButton.onClick.Invoke();
            Assert.IsFalse(menu.IsOpen, "the close button closes the menu");
            Assert.IsFalse(ctrl.IsItemMenuOpen);
            Assert.AreNotEqual(GameController.ItemMenuHint, ctrl.HintText.text, "the hint of the menu goes with it");
            Assert.AreEqual("กดเพื่อใช้ไอเทม", bag.SubText.text);
            bag.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual((float?)CardDatabase.Pie, menu.PickedCid, "opened again: the item that can be used is picked");
            // a second click on the bag closes it
            bag.Button.onClick.Invoke();
            Assert.IsFalse(menu.IsOpen, "a second click on the bag closes the menu");

            // the player's next move elsewhere puts it away
            bag.Button.onClick.Invoke();
            CardInstance monster = null;
            foreach (var inst in me.Hand)
                if (st.Cards[inst.Cid].cardType == CardType.Monster && me.D >= st.Cards[inst.Cid].Cost) { monster = inst; break; }
            Assert.IsNotNull(monster, "seed 7 deals a monster I can pay for");
            ctrl.OnHandCard(monster, st.Cards[monster.Cid], true);
            Assert.IsFalse(menu.IsOpen, "choosing a hand card closes the menu");
            Assert.AreEqual(SelectionKind.Hand, ctrl.Sel.Kind);
            ctrl.OnHandCard(monster, st.Cards[monster.Cid], true);   // let go of it again

            bag.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen);
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.AreEqual(Phase.Fight, st.Phase, "no item used: the Fight phase comes");
            Assert.IsFalse(menu.IsOpen, "the phase button closes the menu");

            // outside the Act phase it only shows: the bag is grey and says so, the menu says why nothing can be used
            Assert.AreEqual("กดเพื่อดูไอเทม", bag.SubText.text);
            AssertColour(UiTheme.LineStrong, bag.Border.color, "no item can be used now");
            Assert.IsTrue(bag.Button.interactable, "but the items can be looked at");
            bag.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen, "the menu opens to look");
            Assert.AreEqual(GameEngine.ItemActOnlyReason, menu.NoteText.text);
            AssertColour(UiTheme.Warn, menu.NoteText.color, "why nothing can be used");
            AssertNoLineBroken(menu.NoteText, "Act phase only");
            Assert.IsFalse(menu.UseOption.Button.interactable);
            foreach (var row in new[] { menu.RowAt(pie), menu.RowAt(bone) })
                Assert.AreNotEqual(UiTheme.Muted, row.Label.color, "no item is greyed for a reason that holds for them all");
            Assert.IsTrue(menu.InfoOption.Button.interactable, "what an item does can always be read");
            Assert.IsTrue(menu.DropOption.Button.interactable, "an item can be thrown away in any phase of my turn");
            menu.Use();
            Assert.AreEqual(items, me.Bag.Count, "nothing is used in the Fight phase");
            bag.Button.onClick.Invoke();
            Assert.IsFalse(menu.IsOpen);

            // a new game starts with the menu closed
            bag.Button.onClick.Invoke();
            ctrl.NewGame();
            Assert.IsFalse(menu.IsOpen, "a new game closes the menu");
        }

        [UnityTest]
        public IEnumerator UsingAnItem_IsTheOneItemOfTheTurn_AndTheTurnHasNoFightPhase()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var menu = ctrl.ItemMenu;
            var bag = ctrl.DecksMe.ItemDeck;
            var soul = st.SoulOf(ME);
            soul.Hp = 10;
            Give(ctrl, CardDatabase.Pie, CardDatabase.Pie, CardDatabase.DogBone);
            int items = me.Bag.Count, d = me.D, hand = me.Hand.Count;

            // Pie: ใช้ uses it at once, the menu closes
            bag.Button.onClick.Invoke();
            Assert.AreEqual((float?)CardDatabase.Pie, menu.PickedCid);
            var pie = menu.Entries[LineOf(menu, CardDatabase.Pie)].Inst;
            menu.UseOption.Button.onClick.Invoke();
            Assert.IsFalse(menu.IsOpen, "using an item closes the menu");
            Assert.AreEqual(soul.MaxHp, soul.Hp, "the Pie healed the Soul in full");
            Assert.AreEqual(items - 1, me.Bag.Count, "taken out of the bag");
            Assert.Contains(pie, me.Actived, "and into the Actived zone");
            Assert.AreEqual(d, me.D, "free of D");
            Assert.AreEqual(hand, me.Hand.Count, "the hand is not touched");
            Assert.IsTrue(GameEngine.UsedItemThisTurn(st, ME));
            Assert.AreEqual(Phase.Act, st.Phase, "still the Act phase");
            Assert.AreEqual((items - 1).ToString(), bag.CountText.text);

            // the turn has no Fight phase: the phase button says it ends the turn, and the hint why
            Assert.AreEqual("End Phase", ctrl.TurnPanel.PhaseLabel.text);
            Assert.AreEqual("ใช้ไอเทมแล้ว · กดจบเทิร์น", ctrl.TurnPanel.PhaseSubLabel.text);
            StringAssert.StartsWith("ใช้ไอเทมแล้ว: ไม่มี Fight phase", ctrl.HintText.text);
            AssertHintFits(ctrl, "after the item");
            Assert.AreEqual("กดเพื่อดูไอเทม", bag.SubText.text, "no more items this turn");
            AssertColour(UiTheme.LineStrong, bag.Border.color, "the bag is grey");

            // one a turn: the menu still opens, ใช้ is grey and the line says why
            bag.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual("ไอเทม 2/8", menu.TitleText.text);
            Assert.AreEqual(GameEngine.OneItemReason, menu.NoteText.text);
            AssertColour(UiTheme.Warn, menu.NoteText.color, "why no item can be used");
            AssertNoLineBroken(menu.NoteText, "one item a turn");
            Assert.IsFalse(menu.UseOption.Button.interactable);
            menu.Use();
            Assert.AreEqual(items - 1, me.Bag.Count, "a second item is not used");

            // the phase button ends the turn: the bot's turn, with no Fight phase of mine in between
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.IsFalse(menu.IsOpen);
            Assert.AreEqual(BOT, st.Current, "the turn is over");
            Assert.AreNotEqual(Phase.Fight, st.Phase);
            float timeout = 8f;
            while ((ctrl.BotBusy || st.Current == BOT) && !st.Winner.HasValue && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(ME, st.Current, "my next turn");
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, ME), "a new turn, a new item");
        }

        [UnityTest]
        public IEnumerator AnItemWithATarget_IsAimedOnTheBoard()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var menu = ctrl.ItemMenu;
            var bag = ctrl.DecksMe.ItemDeck;
            var soul = st.SoulOf(ME);
            soul.Hp = 15;
            Give(ctrl, CardDatabase.Pie, CardDatabase.DogBone);
            int items = me.Bag.Count;

            // Dog Bone heals one unit of my side: ใช้ closes the menu and the targets light up on the board
            bag.Button.onClick.Invoke();
            int bone = LineOf(menu, CardDatabase.DogBone);
            menu.RowAt(bone).Button.onClick.Invoke();
            Assert.IsTrue(menu.UseOption.Button.interactable, "my Soul is hurt: Dog Bone can be used");
            menu.UseOption.Button.onClick.Invoke();
            Assert.IsFalse(menu.IsOpen, "the menu makes way for the board");
            Assert.AreEqual(SelectionKind.Item, ctrl.Sel.Kind, "the item waits for its target");
            Assert.AreEqual(items, me.Bag.Count, "not used yet");
            StringAssert.Contains(st.Cards[CardDatabase.DogBone].cardName, ctrl.HintText.text);
            StringAssert.Contains(GameController.ItemNoFightLine, ctrl.HintText.text, "the price is said before it is paid");
            AssertHintFits(ctrl, "aiming Dog Bone");
            var h = ctrl.ComputeHighlights();
            Assert.IsTrue(h.Target.Contains(Highlights.Key(soul.Row, soul.Col)), "my hurt Soul is a target");
            Assert.AreEqual(1, h.Target.Count, "and the only one");

            // a click on a cell that is no target lets go of the item
            int er = -1, ec = -1;
            for (int r = 0; r < GameState.Rows && er < 0; r++)
                for (int c = 0; c < GameState.Cols; c++)
                    if (st.Board[r, c] == 0) { er = r; ec = c; break; }
            ctrl.OnCell(er, ec);
            Assert.AreEqual(SelectionKind.None, ctrl.Sel.Kind, "an empty cell lets go of the item");
            Assert.AreEqual(items, me.Bag.Count);
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, ME), "nothing was used");

            // again, and the Soul: healed by 1
            bag.Button.onClick.Invoke();
            menu.RowAt(LineOf(menu, CardDatabase.DogBone)).Button.onClick.Invoke();
            menu.UseOption.Button.onClick.Invoke();
            Assert.AreEqual(SelectionKind.Item, ctrl.Sel.Kind);
            ctrl.OnCell(soul.Row, soul.Col);
            Assert.AreEqual(16, soul.Hp, "Dog Bone heals 1");
            Assert.AreEqual(items - 1, me.Bag.Count);
            Assert.IsTrue(GameEngine.UsedItemThisTurn(st, ME));
            Assert.AreEqual(SelectionKind.None, ctrl.Sel.Kind);
            Assert.AreEqual("End Phase", ctrl.TurnPanel.PhaseLabel.text, "no Fight phase this turn");
        }

        [UnityTest]
        public IEnumerator AnItemOnShow_HasNoPicture_AndSaysWhatItCosts()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var soul = st.SoulOf(ME);
            soul.Hp = 10;
            ctrl.Feel.MyCardShowTime = 30f;   // the item stays on show for this test
            Give(ctrl, CardDatabase.Pie);

            ctrl.DecksMe.ItemDeck.Button.onClick.Invoke();
            Assert.AreEqual((float?)CardDatabase.Pie, ctrl.ItemMenu.PickedCid);
            ctrl.ItemMenu.UseOption.Button.onClick.Invoke();
            Assert.IsNotNull(st.Pending, "the item is on show before it takes effect");
            Assert.AreEqual(ActionType.UseItem, st.Pending.Action.Type);
            Assert.AreEqual(10, soul.Hp, "no effect yet");

            // the card on show: who used an item, its name and words, and no picture
            var shown = ctrl.PlayedCard;
            Assert.IsTrue(shown.IsShowing);
            StringAssert.EndsWith("ใช้ไอเทม", shown.TitleText.text);
            Assert.AreEqual(st.Cards[CardDatabase.Pie].cardName, shown.ShownName);
            Assert.IsTrue(!shown.Card.ArtImage.enabled || shown.Card.ArtImage.sprite == null, "an item on show has no picture");
            AssertColour(UiTheme.Me, shown.Border.color, "my card on show has my colour");
            // the hint: what was used and that the turn has no Fight phase
            StringAssert.Contains("ใช้ไอเทม " + st.Cards[CardDatabase.Pie].cardName, ctrl.HintText.text);
            StringAssert.Contains("ไม่มี Fight phase", ctrl.HintText.text);
            AssertHintFits(ctrl, "an item on show");

            // with Queue During Show off, my next move does not wait for it: the Pie takes effect first
            ctrl.Feel.QueueDuringShow = false;
            ctrl.DecksMe.ItemDeck.Button.onClick.Invoke();
            Assert.IsNull(st.Pending, "the item took effect");
            Assert.AreEqual(soul.MaxHp, soul.Hp);
            Assert.IsTrue(GameEngine.UsedItemThisTurn(st, ME));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Drop_ThrowsThePickedItemAway_AndTheMenuStaysOpen()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var menu = ctrl.ItemMenu;
            var bag = ctrl.DecksMe.ItemDeck;
            Give(ctrl, CardDatabase.Pie, CardDatabase.DogBone, CardDatabase.Pie);

            bag.Button.onClick.Invoke();
            menu.RowAt(LineOf(menu, CardDatabase.DogBone)).Button.onClick.Invoke();
            AssertColour(UiTheme.Button, menu.DropOption.Label.color, "ทิ้ง can be pressed");
            menu.DropOption.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen, "the menu stays open");
            Assert.AreEqual(2, me.Bag.Count);
            Assert.IsNull(GameEngine.FindItem(st, ME, CardDatabase.DogBone), "the Dog Bone is gone");
            Assert.IsFalse(me.Actived.Exists(c => c.Cid == CardDatabase.DogBone), "a thrown-away item goes into no zone");
            Assert.AreEqual("ทิ้ง Dog Bone แล้ว", ctrl.HintText.text);
            AssertHintFits(ctrl, "after a drop");
            Assert.IsTrue(st.Log.Exists(l => l.Kind == LogKind.Shop && l.Msg == me.Name + " ทิ้ง Dog Bone"), "the log says so");
            Assert.AreEqual("ไอเทม 2/8", menu.TitleText.text);
            Assert.AreEqual("2", bag.CountText.text);
            Assert.AreEqual((float?)CardDatabase.Pie, menu.PickedCid, "the heart goes to an item that can be used");
            Assert.AreEqual(2, menu.Entries.Count);
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, ME), "throwing away is not using");
            Assert.AreEqual("Fight Phase", ctrl.TurnPanel.PhaseLabel.text, "the Fight phase is still there");

            // all of them: the menu says the bag is empty
            menu.Drop();
            menu.Drop();
            Assert.AreEqual(0, me.Bag.Count);
            Assert.IsTrue(menu.IsOpen);
            Assert.IsTrue(menu.EmptyText.gameObject.activeInHierarchy, "an empty bag");
            Assert.IsFalse(menu.DropOption.Button.interactable, "nothing left to throw away");
            Assert.AreEqual("0", bag.CountText.text);

            // in the bot's turn the menu shows the bag, and ทิ้ง cannot be pressed
            Give(ctrl, CardDatabase.Pie);
            bag.Button.onClick.Invoke();
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();   // the Fight phase
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();   // the end of the turn
            Assert.AreEqual(BOT, st.Current);
            bag.Button.onClick.Invoke();
            Assert.IsTrue(menu.IsOpen, "the bag can be looked into in the bot's turn");
            Assert.IsFalse(menu.DropOption.Button.interactable, "not my turn");
            Assert.IsFalse(menu.UseOption.Button.interactable);
            menu.Drop();
            Assert.AreEqual(1, me.Bag.Count, "nothing is thrown away in the bot's turn");
        }

        // ---------- the SHOP block and the shop ----------
        [UnityTest]
        public IEnumerator ShopBlock_ShowsTheGOfBothPlayers_AndOpensTheShop()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var shop = ctrl.Shop;
            var pile = ctrl.ShopPile;
            Assert.AreEqual(5, st.Shop.Count, "the shop of the first Field card");
            Assert.IsFalse(shop.IsOpen, "the shop starts closed");

            // 0 G: grey, the G of both players on it
            Assert.IsTrue(pile.gameObject.activeInHierarchy);
            Assert.AreEqual("5", pile.CountText.text, "five items on sale");
            Assert.AreEqual("คุณ 0 G", pile.MyGoldText.text);
            Assert.AreEqual("บอท 0 G", pile.BotGoldText.text);
            AssertColour(UiTheme.LineStrong, pile.Skin.Normal, "nothing can be bought: grey");
            Assert.IsTrue(pile.Button.interactable, "it can always be opened to look");
            StringAssert.DoesNotContain(GameController.ShopCanBuyLine, ctrl.HintText.text);

            // G enough: orange, and the hint says it
            me.Gold = 5;
            st.Players[BOT].Gold = 2;
            ctrl.Render();
            Assert.AreEqual("คุณ 5 G", pile.MyGoldText.text);
            Assert.AreEqual("บอท 2 G", pile.BotGoldText.text);
            AssertColour(UiTheme.Me, pile.MyGoldText.color, "my G in my colour");
            AssertColour(UiTheme.Bot, pile.BotGoldText.color, "the bot's in its colour");
            AssertColour(UiTheme.Button, pile.Skin.Normal, "something can be bought: orange");
            StringAssert.Contains(GameController.ShopCanBuyLine, ctrl.HintText.text);
            AssertHintFits(ctrl, "Act phase with G to spend");
            StringAssert.Contains("Dog Bone 1 G", pile.Tooltip.Text);
            Assert.AreEqual(ItemText.ShopTooltip(st, ME, false), pile.Tooltip.Text);

            // a click on the block opens the shop
            pile.Button.onClick.Invoke();
            Assert.IsTrue(shop.IsOpen);
            Assert.IsTrue(ctrl.IsShopOpen);
            Assert.AreEqual(GameController.ShopHint, ctrl.HintText.text);
            AssertHintFits(ctrl, "the shop");
            AssertColour(UiTheme.Text, pile.Skin.Normal, "the block of the open shop: the white frame");
            Assert.AreEqual(ItemText.ShopTitle, shop.TitleText.text);
            Assert.AreEqual(ItemText.ShopHeader(st, ME), shop.GoldText.text);
            StringAssert.Contains("5 G", shop.GoldText.text);
            Assert.AreEqual(5, shop.RowCount);
            Assert.AreEqual(5, shop.List.GetComponentsInChildren<ItemMenuLine>(false).Length, "one row per item on sale");
            for (int i = 0; i < 5; i++)
            {
                var row = shop.RowAt(i);
                Assert.IsTrue(row.gameObject.activeInHierarchy, "row " + i);
                Assert.AreEqual(st.Cards[st.Shop[i].Item.Cid].cardName, row.Label.text, "row " + i + ": the item's name");
                Assert.AreEqual(ItemText.Gold(st.Shop[i].Price), row.Count.text, "row " + i + ": its price");
            }
            AssertNoPictures(shop.Panel, "the shop");

            // the heart on the first item that can be bought; the line under the list says what buying does
            Assert.AreEqual(0, shop.PickedSlot);
            Assert.AreSame(shop.RowAt(0), Cursor(shop));
            AssertColour(UiTheme.Soul, shop.RowAt(0).Heart.color, "the heart is red");
            AssertColour(UiTheme.ButtonLit, shop.RowAt(0).Label.color, "the picked item is yellow");
            AssertColour(UiTheme.ButtonLit, shop.RowAt(0).Count.color, "its price as well");
            AssertColour(UiTheme.Text, shop.RowAt(1).Label.color, "an item that can be bought: white");
            Assert.AreEqual(ItemText.ShopRule, shop.NoteText.text);
            AssertColour(UiTheme.Muted, shop.NoteText.color, "not a warning");
            Assert.AreEqual(ItemText.BuyLabel, shop.BuyOption.Label.text);
            Assert.AreEqual(ItemText.InfoLabel, shop.InfoOption.Label.text);
            foreach (var option in new[] { shop.BuyOption, shop.InfoOption })
            {
                Assert.IsTrue(option.Button.interactable, option.Label.text + " can be pressed");
                AssertColour(UiTheme.Button, option.Label.color, option.Label.text + " is orange");
            }

            // ข้อมูล: what the picked item does and costs
            shop.InfoOption.Button.onClick.Invoke();
            Assert.IsTrue(shop.InfoShown);
            StringAssert.Contains("ราคาในร้าน 1 G", shop.InfoText.text);
            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFitsWrapped(shop.InfoText, "the words of an item in the shop");
            shop.InfoButton.onClick.Invoke();
            Assert.IsFalse(shop.InfoShown);

            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFits(shop.TitleText, "title");
            AssertFits(shop.GoldText, "the line of G");
            AssertFits(shop.NoteText, "note");
            AssertNoLineBroken(shop.NoteText, "what buying does");
            foreach (var reason in new[] { GameEngine.SoldReason, GameEngine.BagFullReason(st), "G ไม่พอ (ต้องใช้ 4 G)", GameEngine.NotYourTurnReason, GameEngine.PendingReason })
            {
                var note = shop.NoteText.text;
                shop.NoteText.text = reason;
                AssertNoLineBroken(shop.NoteText, "reason \"" + reason + "\"");
                shop.NoteText.text = note;
            }
            for (int i = 0; i < shop.RowCount; i++)
            {
                AssertFits(shop.RowAt(i).Label, "name of row " + i);
                AssertFits(shop.RowAt(i).Count, "price of row " + i);
                var count = shop.RowAt(i).Count.text;
                foreach (var who in GameController.Names)
                {
                    shop.RowAt(i).Count.text = who + "ซื้อ";
                    AssertFits(shop.RowAt(i).Count, who + "ซื้อ on row " + i);
                }
                shop.RowAt(i).Count.text = count;
            }
            foreach (var option in new[] { shop.BuyOption, shop.InfoOption }) AssertFits(option.Label, option.Label.text);

            // in front of the board and inside it
            var board = WorldRect(ctrl.Board);
            var panel = WorldRect(shop.Panel.transform);
            Assert.IsTrue(panel.xMin >= board.xMin - 0.001f && panel.xMax <= board.xMax + 0.001f && panel.yMin >= board.yMin - 0.001f && panel.yMax <= board.yMax + 0.001f,
                "the shop " + panel + " lies on the board " + board);
            AssertHitsInside(ctrl.Board.Cell(GameState.Rows / 2, GameState.Cols / 2).transform, shop.Panel.transform, "the shop is in front of the board");
            for (int i = 0; i < shop.RowCount; i++) AssertHitsInside(shop.RowAt(i).transform, shop.RowAt(i).transform, "row " + i);
            foreach (var option in new[] { shop.BuyOption, shop.InfoOption }) AssertHitsInside(option.transform, option.transform, option.Label.text);
            AssertHitsInside(shop.CloseButton.transform, shop.CloseButton.transform, "the close button");
            AssertHitsInside(pile.transform, pile.transform, "the SHOP block, to close the shop again");
            AssertHitsInside(ctrl.DecksMe.ItemDeck.transform, ctrl.DecksMe.ItemDeck.transform, "the bag");
            Assert.IsFalse(panel.Overlaps(WorldRect(ctrl.Hand)), "the hand stays free");
            Assert.IsFalse(panel.Overlaps(WorldRect(pile)), "the SHOP block stays free");

            // one box at a time: the bag opens the item menu in place of the shop, the block the shop again
            ctrl.DecksMe.ItemDeck.Button.onClick.Invoke();
            Assert.IsTrue(ctrl.ItemMenu.IsOpen);
            Assert.IsFalse(shop.IsOpen, "the item menu takes the place of the shop");
            pile.Button.onClick.Invoke();
            Assert.IsTrue(shop.IsOpen);
            Assert.IsFalse(ctrl.ItemMenu.IsOpen, "and the shop that of the item menu");
            // its own button closes it, and so does a second click on the block
            shop.CloseButton.onClick.Invoke();
            Assert.IsFalse(shop.IsOpen);
            Assert.IsFalse(ctrl.IsShopOpen);
            Assert.AreNotEqual(GameController.ShopHint, ctrl.HintText.text, "the hint of the shop goes with it");
            pile.Button.onClick.Invoke();
            pile.Button.onClick.Invoke();
            Assert.IsFalse(shop.IsOpen, "a second click on the block closes the shop");

            // the words on the block fit, two figures of G as well
            me.Gold = 99;
            st.Players[BOT].Gold = 99;
            ctrl.Render();
            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFits(pile.MyGoldText, "my G");
            AssertFits(pile.BotGoldText, "the bot's G");
            // the big number stands on its cap line like the number of a zone pile (ZoneSceneTests):
            // a line of the big size is taller than the box, the figures are not, so only the width is checked
            pile.CountText.text = "55";
            pile.CountText.ForceMeshUpdate();
            Assert.IsFalse(pile.CountText.isTextTruncated, "the number of items on sale is cut");
            Assert.LessOrEqual(pile.CountText.preferredWidth, pile.CountText.rectTransform.rect.width + 0.5f, "two figures of the number fit across");
        }

        [UnityTest]
        public IEnumerator Buying_PutsTheItemInTheBag_AndTheShopStaysOpen()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            // the shop of this test, whatever the seed stocked (the library sells four items since ACTIONS.md)
            Stock(st, CardDatabase.DogBone, CardDatabase.DogBone, CardDatabase.DogBone, CardDatabase.Pie, CardDatabase.Pie);
            var me = st.Players[ME];
            var shop = ctrl.Shop;
            var pile = ctrl.ShopPile;
            me.Gold = 5;
            ctrl.Render();
            pile.Button.onClick.Invoke();

            // a Pie: 4 G
            int pie = SlotOf(st, CardDatabase.Pie);
            shop.RowAt(pie).Button.onClick.Invoke();
            Assert.AreEqual(pie, shop.PickedSlot);
            Assert.AreSame(shop.RowAt(pie), Cursor(shop));
            shop.BuyOption.Button.onClick.Invoke();
            Assert.IsTrue(shop.IsOpen, "the shop stays open to buy more");
            Assert.AreEqual(1, me.Gold);
            Assert.AreEqual(CardDatabase.Pie, me.Bag.Last().Cid, "into the bag");
            Assert.AreEqual(ME, st.Shop[pie].SoldTo);
            Assert.AreEqual(GameController.BoughtHint("Pie"), ctrl.HintText.text);
            AssertHintFits(ctrl, "after buying");
            Assert.AreEqual("คุณซื้อ", shop.RowAt(pie).Count.text, "sold: who bought it in place of the price");
            // "+Pie" floats up in my colour, in the gap between the SHOP block and my Actived pile
            Assert.IsTrue(pile.MyBoughtText.enabled, "my buy floats");
            Assert.AreEqual("+Pie", pile.MyBoughtText.text);
            AssertColour(UiTheme.Me, pile.MyBoughtText.color, "the name of what I bought");
            Assert.IsFalse(pile.BotBoughtText.enabled, "nothing floats on the bot's side");
            Assert.IsFalse(ctrl.PlayedCard.IsShowing, "the card preview is for what is used, not for what is bought");
            Canvas.ForceUpdateCanvases();
            AssertFloatsInItsGap(ctrl, pile.MyBoughtText, WorldRect(pile), WorldRect(ctrl.ActivedMe), "my buy");
            // the heart leaves the line just sold for the first item that can still be bought
            int next = shop.PickedSlot;
            Assert.AreNotEqual(pie, next, "the heart is not left on the line just sold");
            Assert.IsNull(GameEngine.WhyCannotBuy(st, ME, next), "it is on an item that can still be bought");
            Assert.AreSame(shop.RowAt(next), Cursor(shop));
            Assert.AreEqual(ItemText.ShopRule, shop.NoteText.text, "no reason greets a buy");
            Assert.IsTrue(shop.BuyOption.Button.interactable);
            // the line sold, picked again: why it cannot be bought
            shop.RowAt(pie).Button.onClick.Invoke();
            Assert.AreEqual(GameEngine.SoldReason, shop.NoteText.text);
            AssertColour(UiTheme.Warn, shop.NoteText.color, "why it cannot be bought");
            Assert.IsFalse(shop.BuyOption.Button.interactable);
            AssertColour(UiTheme.LineStrong, shop.BuyOption.Label.color, "ซื้อ is grey");
            StringAssert.Contains("1 G", shop.GoldText.text);
            StringAssert.EndsWith("กระเป๋า 1/8", shop.GoldText.text);
            Assert.AreEqual("4", pile.CountText.text, "four left on sale");
            Assert.AreEqual("คุณ 1 G", pile.MyGoldText.text);
            Assert.AreEqual("1", ctrl.DecksMe.ItemDeck.CountText.text, "the bag holds it");
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, ME), "buying is not using");
            Assert.AreEqual("Fight Phase", ctrl.TurnPanel.PhaseLabel.text);

            // the other Pie: G short. The one sold is grey
            int other = SlotOf(st, CardDatabase.Pie, pie);
            shop.RowAt(other).Button.onClick.Invoke();
            Assert.AreEqual("G ไม่พอ (ต้องใช้ 4 G)", shop.NoteText.text);
            AssertColour(UiTheme.Warn, shop.NoteText.color, "why it cannot be bought");
            Assert.IsFalse(shop.BuyOption.Button.interactable);
            shop.Buy();
            Assert.AreEqual(1, me.Gold, "nothing bought");
            AssertColour(UiTheme.LineStrong, shop.RowAt(pie).Label.color, "a sold item is grey");
            AssertColour(UiTheme.LineStrong, shop.RowAt(pie).Count.color, "and so is its คุณซื้อ");
            AssertColour(UiTheme.Text, shop.RowAt(0).Label.color, "a Dog Bone for 1 G can be bought: white");

            // a Dog Bone: 1 G
            shop.RowAt(0).Button.onClick.Invoke();
            shop.BuyOption.Button.onClick.Invoke();
            Assert.AreEqual(0, me.Gold);
            Assert.AreEqual(2, me.Bag.Count);
            AssertColour(UiTheme.Text, pile.Skin.Normal, "the block of the open shop stays white");
            shop.CloseButton.onClick.Invoke();
            AssertColour(UiTheme.LineStrong, pile.Skin.Normal, "nothing more can be bought: the block is grey");

            // the item menu lists them in the order they were bought
            ctrl.DecksMe.ItemDeck.Button.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { CardDatabase.Pie, CardDatabase.DogBone }, ctrl.ItemMenu.Entries.Select(e => e.Cid).ToArray());
            ctrl.DecksMe.ItemDeck.Button.onClick.Invoke();

            // in the bot's turn the shop shows, and nothing can be bought
            me.Gold = 10;
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();   // the Fight phase
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();   // the end of the turn
            Assert.AreEqual(BOT, st.Current);
            pile.Button.onClick.Invoke();
            Assert.IsTrue(shop.IsOpen, "the shop can be looked into in the bot's turn");
            Assert.AreEqual(GameEngine.NotYourTurnReason, shop.NoteText.text);
            Assert.IsFalse(shop.BuyOption.Button.interactable);
            int bag = me.Bag.Count;
            shop.Buy();
            Assert.AreEqual(bag, me.Bag.Count, "nothing is bought in the bot's turn");
            Assert.AreEqual(10, me.Gold);
        }

        [UnityTest]
        public IEnumerator WhatTheBotBuys_FloatsUpAboveTheShopBlock_AndItsLineSaysWhoBoughtIt()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var bot = st.Players[BOT];
            var pile = ctrl.ShopPile;
            var text = pile.BotBoughtText;
            bot.Gold = 9;
            ctrl.Feel.BotCardShowTime = 1.5f;   // the bot waits for what it buys while things are shown at all
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();   // the Fight phase
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();   // the end of the turn: the bot's, and it goes to the shop first
            float timeout = 5f;
            while (ctrl.ShownBuy == null && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            var slot = ctrl.ShownBuy;
            Assert.IsNotNull(slot, "the bot bought something");
            Assert.AreEqual(BOT, slot.SoldTo);
            var item = st.Cards[slot.Item.Cid];
            Assert.AreEqual(9 - slot.Price, bot.Gold, "paid for");
            Assert.AreEqual(slot.Item.Cid, bot.Bag.Last().Cid, "in the bot's bag");

            // "+Pie" floats up in the bot's colour, in the gap between the bot's Actived pile and the SHOP block
            Assert.IsTrue(text.enabled, "the bot's buy floats");
            Assert.AreEqual("+" + item.cardName, text.text);
            AssertColour(UiTheme.Bot, text.color, "the name of what the bot bought");
            Assert.IsFalse(pile.MyBoughtText.enabled, "nothing floats on the player's side");
            Assert.IsFalse(ctrl.PlayedCard.IsShowing, "the card preview is for what is used, not for what is bought");
            Canvas.ForceUpdateCanvases();
            AssertFloatsInItsGap(ctrl, text, WorldRect(ctrl.ActivedBot), WorldRect(pile), "the bot's buy");
            // a long name breaks into two lines and still fits
            var name = text.text;
            text.text = ItemText.BoughtFloat("Butterscotch Pie");
            AssertFitsWrapped(text, "a long name");
            text.text = ItemText.BoughtFloat("Dog Bone");
            AssertNoLineBroken(text, "+Dog Bone, on one line");
            text.text = name;
            // the hint says it as well, and how much G the bot has left
            Assert.AreEqual("บอทซื้อ " + item.cardName + " (" + ItemText.Gold(slot.Price) + ")\nบอทเหลือ " + ItemText.Gold(bot.Gold), ctrl.HintText.text);
            AssertColour(UiTheme.Text, ctrl.HintText.color, "the hint of what the bot bought");
            AssertHintFits(ctrl, "what the bot bought");
            // and in the shop its line says who bought it, after the float as well
            pile.Button.onClick.Invoke();
            Assert.IsTrue(ctrl.Shop.IsOpen, "the shop can be looked into in the bot's turn");
            int line = st.Shop.IndexOf(slot);
            Assert.AreEqual("บอทซื้อ", ctrl.Shop.RowAt(line).Count.text);
            Canvas.ForceUpdateCanvases();
            AssertFits(ctrl.Shop.RowAt(line).Count, "บอทซื้อ");
            AssertColour(UiTheme.LineStrong, ctrl.Shop.RowAt(line).Label.color, "a sold item is grey");
            StringAssert.Contains(item.cardName + " บอทซื้อ", ItemText.ShopTooltip(st, ME, true));
            pile.Button.onClick.Invoke();
            Assert.IsFalse(ctrl.Shop.IsOpen);

            // the bot waits while it floats; the name rises and stays in its gap
            var rects = new[] { WorldRect(ctrl.ActivedBot), WorldRect(pile) };
            float first = WorldRect(text).yMin;
            int hand = bot.Hand.Count, bag = bot.Bag.Count;
            bool rose = false;
            timeout = 5f;
            while (ctrl.ShownBuy == slot && timeout > 0f)
            {
                Assert.AreEqual(hand, bot.Hand.Count, "the bot plays nothing while its buy floats");
                Assert.AreEqual(bag, bot.Bag.Count, "and buys nothing more");
                Assert.IsFalse(ctrl.PlayedCard.IsShowing, "nothing in the card preview");
                if (text.enabled) AssertFloatsInItsGap(ctrl, text, rects[0], rects[1], "the bot's buy, floating");
                rose |= WorldRect(text).yMin > first + 0.001f;
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreNotSame(slot, ctrl.ShownBuy, "the wait ends by itself");
            Assert.IsTrue(rose, "the name floated up");

            // then the bot goes on with its turn
            ctrl.Feel.BotCardShowTime = 0f;
            timeout = 10f;
            while ((ctrl.BotBusy || st.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(ctrl.IsMyTurn, "the bot's turn is over");
            Assert.IsNull(ctrl.ShownBuy);
            Assert.AreNotEqual("บอทซื้อ", ctrl.HintText.text.Split(' ')[0], "the hint of the bot's buy goes with it");
            timeout = 3f;
            while (pile.IsFloating(false) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsFalse(text.enabled, "the name is gone when it has floated up");
        }

        /// <summary>
        /// The "+Pie" of the SHOP block lies in its gap: between the two blocks above and under it, and
        /// between the board and the card preview, clear of both.
        /// </summary>
        private static void AssertFloatsInItsGap(GameController ctrl, TMPro.TMP_Text text, Rect upper, Rect lower, string what)
        {
            if (upper.yMin < lower.yMin) { var swap = upper; upper = lower; lower = swap; }   // world y grows upwards
            var r = WorldRect(text);
            Assert.GreaterOrEqual(r.yMin, lower.yMax - 0.001f, what + ": " + r + " is clear of the block under it " + lower);
            Assert.LessOrEqual(r.yMax, upper.yMin + 0.001f, what + ": " + r + " is clear of the block above it " + upper);
            Assert.GreaterOrEqual(r.xMin, WorldRect(ctrl.Board).xMax - 0.001f, what + ": clear of the board");
            Assert.LessOrEqual(r.xMax, WorldRect(ctrl.Preview).xMin + 0.001f, what + ": clear of the card preview");
            text.ForceMeshUpdate();
            Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, what + ": \"" + text.text + "\" fits across");
            Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 0.5f, what + ": \"" + text.text + "\" fits its box");
        }
#endif
    }
}
