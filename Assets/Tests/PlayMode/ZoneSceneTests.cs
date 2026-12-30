// ZoneSceneTests.cs — proves the zones of the Game scene can be looked into: the Killed zone
// and the Actived zone of each side are piles beside the board that count their cards, the
// pointer resting on one opens a tooltip with that number, a click shows every card of the
// zone in the zone viewer in front of the board, and the Field zone on the left works the
// same way.
using System.Collections;
using System.Collections.Generic;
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
    public class ZoneSceneTests
    {
#if UNITY_EDITOR
        private const int ME = GameController.ME;
        private const int BOT = GameController.BOT_IDX;

        private Scene _scene;

        private IEnumerator LoadGameScene()
        {
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = StarterDeckKind.Mock;   // these tests were written for the mock deck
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
        }

        /// <summary>Takes cards off a player's deck and puts them into one of that player's zones, as if they had got there in play.</summary>
        private static List<CardInstance> Fill(GameState st, int player, ZoneKind kind, int count)
        {
            var pl = st.Players[player];
            var zone = kind == ZoneKind.Killed ? pl.Killed : pl.Actived;
            var moved = new List<CardInstance>();
            for (int i = 0; i < count; i++)
            {
                // a different pile every other time, so the zone holds more than one kind of card (with the item
                // shop there is no item deck: the bag, else the main deck)
                var from = i % 2 == 0 && pl.ItemDeck.Count > 0 ? pl.ItemDeck : i % 2 == 0 && pl.Bag.Count > 0 ? pl.Bag : pl.Deck;
                Assert.Greater(from.Count, 0, "the decks hold enough cards for this test");
                var inst = from[from.Count - 1];
                from.RemoveAt(from.Count - 1);
                zone.Add(inst);
                moved.Add(inst);
            }
            return moved;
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

        private static void AssertHitsInside(Transform target, string what)
        {
            var hit = TopHit(target);
            Assert.IsNotNull(hit, what + ": nothing under the pointer");
            Assert.IsTrue(hit.transform.IsChildOf(target), what + ": the pointer hits " + hit.name + " instead");
        }

        /// <summary>The text of a tooltip stands as it was written: no line is too wide for the box and broken by it.</summary>
        private static void AssertNoLineBroken(TMPro.TMP_Text text, string what)
        {
            text.ForceMeshUpdate();
            int written = text.text.Split('\n').Length;
            Assert.AreEqual(written, text.textInfo.lineCount, what + ": a line is too wide and was broken:\n" + text.text);
        }

        private static void AssertColour(Color expected, Color actual, string what)
        {
            Assert.IsTrue(Mathf.Abs(expected.r - actual.r) < 0.01f && Mathf.Abs(expected.g - actual.g) < 0.01f && Mathf.Abs(expected.b - actual.b) < 0.01f,
                what + ": expected #" + ColorUtility.ToHtmlStringRGB(expected) + " but was #" + ColorUtility.ToHtmlStringRGB(actual));
        }

        /// <summary>The frame of a pile: the graphic its ButtonSkin paints.</summary>
        private static Graphic FrameOf(Component button)
        {
            var skin = button.GetComponent<ButtonSkin>();
            Assert.IsNotNull(skin, button.name + " has a ButtonSkin");
            Assert.AreEqual(1, skin.Graphics.Length, button.name + ": the skin paints the frame");
            return skin.Graphics[0];
        }

        private static void AssertFits(TMPro.TMP_Text text, string what)
        {
            text.ForceMeshUpdate();
            Assert.IsFalse(text.isTextTruncated, what + ": \"" + text.text + "\" is cut");
            Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, what + ": \"" + text.text + "\" is wider than its box");
        }

        private static ZonePileView[] Piles(GameController ctrl) => new[] { ctrl.KilledBot, ctrl.ActivedBot, ctrl.KilledMe, ctrl.ActivedMe };

        [UnityTest]
        public IEnumerator ZonePiles_StandBesideTheBoard_AndCountTheirCards()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            Assert.IsNotNull(ctrl.KilledBot); Assert.IsNotNull(ctrl.ActivedBot);
            Assert.IsNotNull(ctrl.KilledMe); Assert.IsNotNull(ctrl.ActivedMe);
            Assert.IsNotNull(ctrl.ZoneViewer);
            Assert.AreEqual(ZoneKind.Killed, ctrl.KilledBot.Kind); Assert.AreEqual(BOT, ctrl.KilledBot.Player);
            Assert.AreEqual(ZoneKind.Actived, ctrl.ActivedBot.Kind); Assert.AreEqual(BOT, ctrl.ActivedBot.Player);
            Assert.AreEqual(ZoneKind.Killed, ctrl.KilledMe.Kind); Assert.AreEqual(ME, ctrl.KilledMe.Player);
            Assert.AreEqual(ZoneKind.Actived, ctrl.ActivedMe.Kind); Assert.AreEqual(ME, ctrl.ActivedMe.Player);
            Canvas.ForceUpdateCanvases();
            yield return null;

            // where they stand: Killed left of the board and Actived right of it, the bot's level with
            // the top of the board and the player's with its bottom, as far from the board on both sides
            var board = WorldRect(ctrl.Board);
            float unit = board.width / 532f;   // one canvas unit in world units: the board is 532 wide
            var kb = WorldRect(ctrl.KilledBot); var ab = WorldRect(ctrl.ActivedBot);
            var km = WorldRect(ctrl.KilledMe); var am = WorldRect(ctrl.ActivedMe);
            foreach (var killed in new[] { kb, km }) Assert.Less(killed.xMax, board.xMin, "a Killed zone is left of the board");
            foreach (var actived in new[] { ab, am }) Assert.Greater(actived.xMin, board.xMax, "an Actived zone is right of the board");
            Assert.AreEqual(board.yMax, kb.yMax, 0.01f * unit, "the bot's Killed zone starts where the board does");
            Assert.AreEqual(board.yMax, ab.yMax, 0.01f * unit, "the bot's Actived zone starts where the board does");
            Assert.AreEqual(board.yMin, km.yMin, 0.01f * unit, "my Killed zone ends where the board does");
            Assert.AreEqual(board.yMin, am.yMin, 0.01f * unit, "my Actived zone ends where the board does");
            Assert.Greater(kb.yMin, km.yMax, "the bot's zones are above mine");
            Assert.AreEqual(board.xMin - kb.xMax, ab.xMin - board.xMax, 0.01f * unit, "the same distance to the board on both sides");
            Assert.AreEqual(12f, (board.xMin - kb.xMax) / unit, 0.01f, "12 canvas units from the board");
            Assert.AreEqual(kb.xMin, km.xMin, 0.01f * unit); Assert.AreEqual(ab.xMin, am.xMin, 0.01f * unit);

            // clear of everything else on the screen
            var others = new Dictionary<string, Rect>
            {
                { "top bar", WorldRect(ctrl.TopBar) }, { "bot piles", WorldRect(ctrl.DecksBot) }, { "field", WorldRect(ctrl.Field) },
                { "my piles", WorldRect(ctrl.DecksMe) }, { "board", board }, { "hand", WorldRect(ctrl.Hand) },
                { "LOG button", WorldRect(ctrl.Log.ToggleButton) }, { "card preview", WorldRect(ctrl.Preview) },
                { "hint", WorldRect(ctrl.HintText) }, { "Soul bar", WorldRect(ctrl.SoulBar) }, { "turn panel", WorldRect(ctrl.TurnPanel) },
            };
            foreach (var pile in Piles(ctrl))
            {
                var rect = WorldRect(pile);
                foreach (var other in others)
                    Assert.IsFalse(rect.Overlaps(other.Value), pile.name + " " + rect + " overlaps " + other.Key + " " + other.Value);
                foreach (var second in Piles(ctrl))
                    if (second != pile) Assert.IsFalse(rect.Overlaps(WorldRect(second)), pile.name + " overlaps " + second.name);
                // on the pixel grid: even canvas units
                var rt = (RectTransform)pile.transform;
                Assert.AreEqual(0f, Mathf.Repeat(rt.anchoredPosition.x, 2f), 0.001f, pile.name + " x");
                Assert.AreEqual(0f, Mathf.Repeat(rt.anchoredPosition.y, 2f), 0.001f, pile.name + " y");
                Assert.AreEqual(0f, Mathf.Repeat(rt.rect.width, 2f), 0.001f, pile.name + " width");
                Assert.AreEqual(0f, Mathf.Repeat(rt.rect.height, 2f), 0.001f, pile.name + " height");
                AssertHitsInside(pile.transform, pile.name);
            }

            // what is written on them: the zone, in the colour of its side
            foreach (var pile in Piles(ctrl))
            {
                var label = pile.transform.Find("Card/Fill/Label").GetComponent<TMPro.TMP_Text>();
                Assert.AreEqual(pile.Kind == ZoneKind.Killed ? "KILLED" : "ACTIVED", label.text);
                AssertColour(pile.Player == ME ? UiTheme.Me : UiTheme.Bot, label.color, pile.name + " label");
                AssertFits(label, pile.name + " label");
            }

            // a game starts with empty zones: nothing to look at, the piles are grey and cannot be pressed
            var st = ctrl.State;
            foreach (var pile in Piles(ctrl))
            {
                Assert.AreEqual("0", pile.CountText.text, pile.name);
                Assert.IsFalse(pile.Button.interactable, pile.name + " has nothing to show");
                AssertColour(pile.Button.GetComponent<ButtonSkin>().Disabled, FrameOf(pile.Button).color, pile.name + " frame while empty");
                AssertColour(UiTheme.Muted, pile.CountText.color, pile.name + " number while empty");
                pile.Button.onClick.Invoke();
                ctrl.OnZonePile(pile);
                Assert.AreEqual(ZoneKind.None, ctrl.OpenZone, "an empty zone does not open");
            }
            Assert.IsFalse(ctrl.ZoneViewer.IsOpen, "the zone viewer starts closed");

            // the piles count what the game puts into the zones
            yield return StartMyAct(ctrl);
            st = ctrl.State;
            var me = st.Players[ME];
            // an item of the bag (bought: put there by hand), used from the item menu (the bag clicked, the item picked, ใช้)
            me.Bag.Add(new CardInstance(st.NextIid++, CardDatabase.DogBone));
            me.Bag.Add(new CardInstance(st.NextIid++, CardDatabase.Pie));
            ctrl.Render();
            ctrl.DecksMe.ItemDeck.Button.onClick.Invoke();
            Assert.IsTrue(ctrl.ItemMenu.IsOpen, "the bag opens the item menu");
            int line = -1;
            for (int i = 0; i < ctrl.ItemMenu.Entries.Count; i++)
                if (!GameEngine.NeedsTarget(st, ctrl.ItemMenu.Entries[i].Cid)) { line = i; break; }
            Assert.GreaterOrEqual(line, 0, "an item that needs no target (Pie)");
            var item = ctrl.ItemMenu.Entries[line].Inst;
            ctrl.ItemMenu.Pick(line);
            ctrl.ItemMenu.Use();   // an item without a target is used at once
            Assert.Contains(item, me.Actived, "a used item lies in my Actived zone");
            Assert.AreEqual("1", ctrl.ActivedMe.CountText.text, "the pile counts it");
            Assert.AreEqual("0", ctrl.KilledMe.CountText.text);
            Assert.AreEqual("0", ctrl.ActivedBot.CountText.text, "the bot's zones are its own");
            yield return null;
            Assert.IsTrue(ctrl.ActivedMe.Button.interactable, "a zone with a card can be looked into");
            AssertColour(UiTheme.Button, FrameOf(ctrl.ActivedMe.Button).color, "a pile that can be pressed is orange");
            AssertColour(UiTheme.Text, ctrl.ActivedMe.CountText.color, "the number of a zone with cards");

            Fill(st, BOT, ZoneKind.Killed, 3);
            Fill(st, BOT, ZoneKind.Actived, 12);
            Fill(st, ME, ZoneKind.Killed, 2);
            ctrl.Render();
            Assert.AreEqual("3", ctrl.KilledBot.CountText.text);
            Assert.AreEqual("12", ctrl.ActivedBot.CountText.text);
            Assert.AreEqual("2", ctrl.KilledMe.CountText.text);
            Assert.AreEqual("1", ctrl.ActivedMe.CountText.text);
            foreach (var pile in Piles(ctrl)) AssertFits(pile.CountText, pile.name + " number");

            // under the pointer a pile that can be pressed is yellow, like any button
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(ctrl.KilledBot.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            AssertColour(UiTheme.ButtonLit, FrameOf(ctrl.KilledBot.Button).color, "a pile under the pointer");
            ExecuteEvents.Execute(ctrl.KilledBot.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            AssertColour(UiTheme.Button, FrameOf(ctrl.KilledBot.Button).color, "the pointer left");
        }

        [UnityTest]
        public IEnumerator TrapPiles_StandBetweenTheKilledPiles_CountTheTrapsFaceDown_AndOnlyMineOpens()
        {
            // TRAPS.md part 3 and 7, the owner's answer of 2026-12-21: one TRAP pile for each side in
            // the gap between the two Killed piles, as large as they are
            yield return LoadGameScene();
            var ctrl = Controller();
            Assert.IsNotNull(ctrl.TrapBot); Assert.IsNotNull(ctrl.TrapMe);
            Assert.AreEqual(ZoneKind.Trap, ctrl.TrapBot.Kind); Assert.AreEqual(BOT, ctrl.TrapBot.Player);
            Assert.AreEqual(ZoneKind.Trap, ctrl.TrapMe.Kind); Assert.AreEqual(ME, ctrl.TrapMe.Player);
            Canvas.ForceUpdateCanvases();
            yield return null;

            var board = WorldRect(ctrl.Board);
            float unit = board.width / 532f;
            var kb = WorldRect(ctrl.KilledBot); var km = WorldRect(ctrl.KilledMe);
            var tb = WorldRect(ctrl.TrapBot); var tm = WorldRect(ctrl.TrapMe);
            foreach (var t in new[] { tb, tm })
            {
                Assert.AreEqual(kb.xMin, t.xMin, 0.01f * unit, "in the column of the Killed piles");
                Assert.AreEqual(kb.width, t.width, 0.01f * unit, "as wide as a Killed pile");
                Assert.AreEqual(kb.height, t.height, 0.01f * unit, "as high");
            }
            Assert.AreEqual(12f, (kb.yMin - tb.yMax) / unit, 0.01f, "the bot's 12 units under the bot's Killed pile");
            Assert.AreEqual(12f, (tm.yMin - km.yMax) / unit, 0.01f, "mine 12 units over my Killed pile");
            Assert.Greater(tb.yMin, tm.yMax, "the bot's above mine, with room between them");
            foreach (var pile in new[] { ctrl.TrapBot, ctrl.TrapMe })
            {
                foreach (var other in Piles(ctrl)) Assert.IsFalse(WorldRect(pile).Overlaps(WorldRect(other)), pile.name + " overlaps " + other.name);
                var rt = (RectTransform)pile.transform;
                Assert.AreEqual(0f, Mathf.Repeat(rt.anchoredPosition.x, 2f), 0.001f, pile.name + " x");
                Assert.AreEqual(0f, Mathf.Repeat(rt.anchoredPosition.y, 2f), 0.001f, pile.name + " y");
                AssertHitsInside(pile.transform, pile.name);
                var label = pile.transform.Find("Card/Fill/Label").GetComponent<TMPro.TMP_Text>();
                Assert.AreEqual("TRAP", label.text);
                AssertColour(pile.Player == ME ? UiTheme.Me : UiTheme.Bot, label.color, pile.name + " label");
                AssertFits(label, pile.name + " label");
                // nothing put down yet: grey, nothing to open
                Assert.AreEqual("0", pile.CountText.text, pile.name);
                Assert.IsFalse(pile.Button.interactable, pile.name);
                StringAssert.Contains("ไม่มีกับดักคว่ำอยู่", pile.Tooltip.Text);
                ctrl.OnZonePile(pile);
                Assert.AreEqual(ZoneKind.None, ctrl.OpenZone);
            }

            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            string botName = st.Players[BOT].Name;
            var tooltip = TooltipView.Current;
            var pointer = new PointerEventData(EventSystem.current);
            // mine: how many, and by name in the order they take effect, with what each waits for
            var first = new CardInstance(st.NextIid++, CardDatabase.ProtectFromKilling);
            var second = new CardInstance(st.NextIid++, CardDatabase.WrongSwitch);
            me.Traps.Add(first); me.Traps.Add(second);
            ctrl.Render();
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual("2", ctrl.TrapMe.CountText.text);
            Assert.IsTrue(ctrl.TrapMe.Button.interactable, "my own traps can be looked at");
            ExecuteEvents.Execute(ctrl.TrapMe.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            Assert.IsTrue(tooltip.IsVisible);
            StringAssert.Contains("Trap zone", tooltip.Text.text);
            StringAssert.Contains("1. Protect from killing", tooltip.Text.text, "the one put down first takes effect first");
            StringAssert.Contains("2. Wrong switch", tooltip.Text.text);
            StringAssert.Contains("เมื่อมอนสเตอร์ของเรา โดนดาเมจ</color>", tooltip.Text.text, "what it waits for, under its name");
            StringAssert.Contains("ทำงานในเทิร์นของ" + botName, tooltip.Text.text, "in whose turn: once for all of them");
            StringAssert.Contains("กดเพื่อดูการ์ดทั้งหมด", tooltip.Text.text);
            AssertNoLineBroken(tooltip.Text, "tooltip of my Trap zone");
            ExecuteEvents.Execute(ctrl.TrapMe.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(ctrl.ActivedMe.Tooltip.Text.Contains("กับดัก"), "the Actived pile leaves the traps to the TRAP pile");

            // a click: both cards, in the order they take effect
            ctrl.TrapMe.Button.onClick.Invoke();
            Assert.IsTrue(ctrl.ZoneViewer.IsOpen);
            Assert.AreEqual(ZoneKind.Trap, ctrl.OpenZone);
            Assert.AreEqual(2, ctrl.ZoneViewer.Shown.Count);
            Assert.AreSame(first, ctrl.ZoneViewer.Shown[0].Inst);
            Assert.AreSame(second, ctrl.ZoneViewer.Shown[1].Inst);
            StringAssert.Contains("ใบที่ 1", ctrl.ZoneViewer.Shown[0].Note);
            ctrl.TrapMe.Button.onClick.Invoke();
            Assert.IsFalse(ctrl.ZoneViewer.IsOpen, "a second click puts them away");

            // the bot's: only how many (TRAPS.md part 3: the other side sees the number), and it never opens
            st.Players[BOT].Traps.Add(new CardInstance(st.NextIid++, CardDatabase.WrongSwitch));
            st.Players[BOT].Traps.Add(new CardInstance(st.NextIid++, CardDatabase.ProtectFromKilling));
            ctrl.Render();
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual("2", ctrl.TrapBot.CountText.text);
            Assert.IsFalse(ctrl.TrapBot.Button.interactable, "the bot's traps lie face down");
            ExecuteEvents.Execute(ctrl.TrapBot.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            Assert.IsTrue(tooltip.IsVisible, "its tooltip still says how many");
            StringAssert.Contains("คว่ำอยู่ 2 ใบ", tooltip.Text.text);
            Assert.IsFalse(tooltip.Text.text.Contains("Wrong switch") || tooltip.Text.text.Contains("Protect from killing"), "no name");
            StringAssert.DoesNotContain("กดเพื่อดู", tooltip.Text.text);
            AssertNoLineBroken(tooltip.Text, "tooltip of the bot's Trap zone");
            ExecuteEvents.Execute(ctrl.TrapBot.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            ctrl.OnZonePile(ctrl.TrapBot);
            Assert.AreEqual(ZoneKind.None, ctrl.OpenZone, "the bot's Trap zone does not open");
            Assert.IsFalse(ctrl.ZoneViewer.IsOpen);
        }

        [UnityTest]
        public IEnumerator ZonePile_PointerSaysHowManyCards_AClickShowsThem()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var viewer = ctrl.ZoneViewer;
            var tooltip = TooltipView.Current;
            var pointer = new PointerEventData(EventSystem.current);
            var killed = Fill(st, BOT, ZoneKind.Killed, 4);
            var actived = Fill(st, ME, ZoneKind.Actived, 2);
            ctrl.Render();
            Canvas.ForceUpdateCanvases();
            yield return null;

            // the pointer resting on a pile: whose zone it is and how many cards it holds
            var pile = ctrl.KilledBot;
            ExecuteEvents.Execute(pile.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.IsFalse(tooltip.IsVisible, "the tooltip waits for the pointer to rest");
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            Assert.IsTrue(tooltip.IsVisible, "holding the pointer on a zone opens its tooltip");
            StringAssert.Contains("Killed zone", tooltip.Text.text);
            StringAssert.Contains(st.Players[BOT].Name, tooltip.Text.text, "whose zone it is");
            StringAssert.Contains("มี 4 ใบ", tooltip.Text.text, "the number of cards in the zone");
            StringAssert.Contains("กดเพื่อดูการ์ดทั้งหมด", tooltip.Text.text);
            AssertNoLineBroken(tooltip.Text, "tooltip of the Killed zone");
            Assert.IsFalse(viewer.IsOpen, "pointing at a zone does not open it");
            ExecuteEvents.Execute(pile.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(tooltip.IsVisible, "leaving closes it");
            // the Actived zone as well (both zones say what the purple Soul discards into them)
            ExecuteEvents.Execute(ctrl.ActivedMe.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            StringAssert.Contains("Actived zone", tooltip.Text.text);
            StringAssert.Contains("มี 2 ใบ", tooltip.Text.text);
            AssertNoLineBroken(tooltip.Text, "tooltip of the Actived zone");
            ExecuteEvents.Execute(ctrl.ActivedMe.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            // an empty zone says so, and offers nothing to press
            ExecuteEvents.Execute(ctrl.KilledMe.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            StringAssert.Contains("ยังไม่มีการ์ด", tooltip.Text.text);
            StringAssert.DoesNotContain("กดเพื่อดู", tooltip.Text.text);
            ExecuteEvents.Execute(ctrl.KilledMe.gameObject, pointer, ExecuteEvents.pointerExitHandler);

            // a click: every card of the zone, the one that came in last first
            var cell = ctrl.Board.Cell(0, 0);
            Assert.AreEqual(cell.gameObject, TopHit(cell.transform), "closed, the viewer leaves the board to the pointer");
            pile.Button.onClick.Invoke();   // button -> ZonePileView -> GameController.OnZonePile
            Assert.IsTrue(viewer.IsOpen, "a click on a zone shows its cards");
            Assert.AreEqual(ZoneKind.Killed, ctrl.OpenZone);
            Assert.AreEqual(BOT, ctrl.OpenZonePlayer);
            Assert.AreEqual(4, viewer.Shown.Count, "all the cards of the zone");
            for (int i = 0; i < 4; i++)
            {
                var expected = killed[killed.Count - 1 - i];
                Assert.AreSame(expected, viewer.Shown[i].Inst, "card " + i + ": the newest first");
                var view = viewer.ViewAt(i);
                Assert.IsTrue(view.gameObject.activeInHierarchy, "card " + i + " is on screen");
                Assert.AreEqual(st.Cards[expected.Cid].cardName, view.NameText.text);
                Assert.AreEqual(1f, view.Group.alpha, 0.001f, "a card to look at is not dimmed");
                Assert.AreSame(CardArt.SpriteNow(st.Cards[expected.Cid]), view.ArtImage.sprite, "card " + i + ": its picture (still, or the frame of its sprite sheet)");
            }
            Assert.AreEqual(4, viewer.Content.GetComponentsInChildren<CardView>(false).Length, "one card object per card, no more");
            StringAssert.Contains("Killed zone", viewer.TitleText.text);
            StringAssert.Contains(st.Players[BOT].Name, viewer.TitleText.text);
            StringAssert.Contains("4 ใบ", viewer.SubText.text);
            AssertColour(UiTheme.Bot, viewer.Border.color, "the frame of the bot's zone");
            AssertColour(UiTheme.Bot, viewer.TitleText.color, "the title of the bot's zone");
            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFits(viewer.TitleText, "viewer title");
            AssertFits(viewer.SubText, "viewer line");

            // it lies in front of the whole board and of nothing else
            var board = WorldRect(ctrl.Board);
            var panel = WorldRect(viewer.Panel.transform);
            Assert.IsTrue(panel.xMin <= board.xMin + 0.001f && panel.xMax >= board.xMax - 0.001f && panel.yMin <= board.yMin + 0.001f && panel.yMax >= board.yMax - 0.001f,
                "the viewer " + panel + " covers the board " + board);
            foreach (var at in new[] { ctrl.Board.Cell(0, 0), ctrl.Board.Cell(GameState.Rows - 1, GameState.Cols - 1), ctrl.Board.Cell(3, 2) })
            {
                var hit = TopHit(at.transform);
                Assert.IsTrue(hit != null && hit.transform.IsChildOf(viewer.Panel.transform), "the viewer is in front of " + at.name);
            }
            foreach (var other in Piles(ctrl)) AssertHitsInside(other.transform, other.name + " with the viewer open");
            AssertHitsInside(ctrl.Field.DeckButton.transform, "field deck with the viewer open");
            AssertHitsInside(ctrl.TurnPanel.PhaseButton.transform, "phase button with the viewer open");
            AssertHitsInside(viewer.CloseButton.transform, "the viewer's close button");
            // (the middle card: with seven cards in hand the outer ones are cut by the hand's frame)
            var handCards = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false);
            var handCard = handCards[handCards.Length / 2];
            Assert.AreEqual(handCard.Body.gameObject, TopHit(handCard.Body), "the hand stays free");
            Assert.IsFalse(panel.Overlaps(WorldRect(ctrl.Preview)), "the card preview stays readable");
            // the cards stand in rows of three inside the box
            var first = WorldRect(viewer.ViewAt(0)); var third = WorldRect(viewer.ViewAt(2)); var fourth = WorldRect(viewer.ViewAt(3));
            Assert.AreEqual(first.yMax, third.yMax, 0.001f, "three cards in a row");
            Assert.Less(fourth.yMax, first.yMin, "the fourth starts the next row");
            Assert.AreEqual(first.xMin, fourth.xMin, 0.001f);
            Assert.Greater(first.xMin, panel.xMin); Assert.Less(third.xMax, panel.xMax);

            // the pointer on a card of the viewer: the card in full in the card preview
            var second = viewer.ViewAt(1);
            Assert.AreEqual(second.Body.gameObject, TopHit(second.Body), "a card of the viewer receives the pointer");
            ExecuteEvents.Execute(second.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreSame(viewer.Shown[1], viewer.HoveredCard);
            Assert.AreEqual(viewer.Shown[1].Card.cardName, ctrl.Preview.ShownName, "a card of a zone is previewed while pointed at");
            StringAssert.Contains(st.Players[BOT].Name, ctrl.Preview.Face.TypeText.text, "the preview says whose card it is");
            ExecuteEvents.Execute(second.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(ctrl.Preview.IsShowing, "the preview empties when the pointer leaves");

            // while its zone is on show the pile says how to put it away
            ExecuteEvents.Execute(pile.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            StringAssert.Contains("กดอีกครั้งเพื่อปิด", tooltip.Text.text);
            ExecuteEvents.Execute(pile.gameObject, pointer, ExecuteEvents.pointerExitHandler);

            // another zone: the viewer changes over without closing
            ctrl.ActivedMe.Button.onClick.Invoke();
            Assert.IsTrue(viewer.IsOpen);
            Assert.AreEqual(ZoneKind.Actived, ctrl.OpenZone);
            Assert.AreEqual(ME, ctrl.OpenZonePlayer);
            Assert.AreEqual(2, viewer.Shown.Count);
            Assert.AreSame(actived[1], viewer.Shown[0].Inst);
            Assert.AreEqual(2, viewer.Content.GetComponentsInChildren<CardView>(false).Length, "the cards of the zone before are gone");
            StringAssert.Contains("Actived zone", viewer.TitleText.text);
            StringAssert.Contains(st.Players[ME].Name, viewer.TitleText.text);
            AssertColour(UiTheme.Me, viewer.Border.color, "the frame of my zone");

            // the same zone again: closed, and the board is back
            ctrl.ActivedMe.Button.onClick.Invoke();
            Assert.IsFalse(viewer.IsOpen, "a second click on the zone closes the viewer");
            Assert.AreEqual(ZoneKind.None, ctrl.OpenZone);
            Assert.IsNull(viewer.HoveredCard);
            Assert.AreEqual(cell.gameObject, TopHit(cell.transform), "the board receives the pointer again");

            // the viewer's own button
            pile.Button.onClick.Invoke();
            Assert.IsTrue(viewer.IsOpen);
            viewer.CloseButton.onClick.Invoke();
            Assert.IsFalse(viewer.IsOpen, "the close button closes the viewer");
            Assert.AreEqual(ZoneKind.None, ctrl.OpenZone);
        }

        [UnityTest]
        public IEnumerator ZoneViewer_FollowsTheGame_AndGivesWayToThePlayersMove()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var viewer = ctrl.ZoneViewer;
            Fill(st, BOT, ZoneKind.Actived, 2);
            ctrl.Render();

            // open, it is drawn again with the game: a card that comes in shows up first
            ctrl.ActivedBot.Button.onClick.Invoke();
            Assert.AreEqual(2, viewer.Shown.Count);
            var added = Fill(st, BOT, ZoneKind.Actived, 1)[0];
            ctrl.Render();
            Assert.IsTrue(viewer.IsOpen, "a redraw of the game leaves the viewer open");
            Assert.AreEqual(3, viewer.Shown.Count, "the viewer follows the zone");
            Assert.AreSame(added, viewer.Shown[0].Inst, "the card that came in last is first");
            Assert.AreEqual("3", ctrl.ActivedBot.CountText.text);
            StringAssert.Contains("3 ใบ", viewer.SubText.text);

            // more cards than the box holds: three in a row, and the rest is reached by scrolling
            Fill(st, BOT, ZoneKind.Actived, 19);
            ctrl.Render();
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual(22, viewer.Shown.Count);
            Assert.AreEqual(22, viewer.Content.GetComponentsInChildren<CardView>(false).Length);
            float viewport = viewer.Scroll.viewport.rect.height;
            Assert.Greater(viewer.Content.rect.height, viewport, "22 cards are more than the box shows at once");
            Assert.AreEqual(8 * 172f + 7 * 8f, viewer.Content.rect.height, 0.5f, "eight rows of three");
            Assert.AreEqual(3 * 172f + 2 * 8f, viewport, 0.5f, "the box shows three whole rows");
            Assert.IsTrue(viewer.Scroll.vertical && !viewer.Scroll.horizontal);
            Assert.AreEqual(1f, viewer.Scroll.verticalNormalizedPosition, 0.001f, "it starts at the newest cards");
            Assert.IsTrue(viewer.Scroll.verticalScrollbar.gameObject.activeSelf, "the scrollbar shows there is more");
            viewer.Scroll.verticalNormalizedPosition = 0f;
            Canvas.ForceUpdateCanvases();
            yield return null;
            var box = WorldRect(viewer.Scroll.viewport);
            var last = WorldRect(viewer.ViewAt(21));
            Assert.IsTrue(last.yMin >= box.yMin - 0.001f && last.yMax <= box.yMax + 0.001f, "scrolled down, the oldest card is inside the box");
            // a redraw keeps the place the player scrolled to; another zone starts at its top again
            ctrl.Render();
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual(0f, viewer.Scroll.verticalNormalizedPosition, 0.001f, "a redraw does not scroll back");
            Fill(st, ME, ZoneKind.Killed, 12);
            ctrl.Render();
            ctrl.KilledMe.Button.onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual(12, viewer.Shown.Count);
            Assert.AreEqual(1f, viewer.Scroll.verticalNormalizedPosition, 0.001f, "another zone starts at its top");

            // the player's next move puts the viewer away: the board under it is needed again
            CardInstance monster = null;
            foreach (var inst in me.Hand)
                if (st.Cards[inst.Cid].cardType == CardType.Monster && me.D >= st.Cards[inst.Cid].Cost) { monster = inst; break; }
            Assert.IsNotNull(monster, "seed 7 deals a monster I can pay for");
            ctrl.OnHandCard(monster, st.Cards[monster.Cid], true);
            Assert.IsFalse(viewer.IsOpen, "choosing a hand card closes the viewer");
            Assert.AreEqual(SelectionKind.Hand, ctrl.Sel.Kind, "and the card is chosen");
            var free = GameEngine.PlaceCells(st, ME);
            Assert.AreEqual(ctrl.Board.Cell(free[0].r, free[0].c).gameObject, TopHit(ctrl.Board.Cell(free[0].r, free[0].c).transform),
                "the cell to summon into can be clicked");
            ctrl.OnHandCard(monster, st.Cards[monster.Cid], true);   // let go of it again

            ctrl.KilledMe.Button.onClick.Invoke();
            Assert.IsTrue(viewer.IsOpen);
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.AreEqual(Phase.Fight, st.Phase);
            Assert.IsFalse(viewer.IsOpen, "the phase button closes the viewer");

            // looking is not a move: during the bot's turn the zones still open, and the bot plays on
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.AreEqual(BOT, st.Current, "the bot's turn");
            ctrl.ActivedBot.Button.onClick.Invoke();
            Assert.IsTrue(viewer.IsOpen, "a zone can be looked into during the bot's turn");
            Assert.AreEqual(ZoneKind.Actived, ctrl.OpenZone);
            ctrl.OnHandCard(me.Hand[0], st.Cards[me.Hand[0].Cid], false);
            Assert.IsTrue(viewer.IsOpen, "a click that is not a move (not my turn) leaves it open");
            float timeout = 8f;
            while ((ctrl.BotBusy || st.Current == BOT) && !st.Winner.HasValue && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(ME, st.Current, "the bot finished its turn with the viewer open");
            Assert.IsTrue(viewer.IsOpen, "the bot's moves do not close it");
            Assert.AreEqual(st.Players[BOT].Actived.Count, viewer.Shown.Count, "and it shows the zone as it is now");

            // a new game starts with the viewer closed
            ctrl.NewGame();
            Assert.IsFalse(viewer.IsOpen, "a new game closes the viewer");
            Assert.AreEqual(ZoneKind.None, ctrl.OpenZone);
            Assert.AreEqual("0", ctrl.ActivedBot.CountText.text);
        }

        [UnityTest]
        public IEnumerator FieldZone_IsLookedIntoTheSameWay()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyAct(ctrl);
            var st = ctrl.State;
            var viewer = ctrl.ZoneViewer;
            var field = ctrl.Field;
            var tooltip = TooltipView.Current;
            var pointer = new PointerEventData(EventSystem.current);
            int inDeck = st.FieldDeck.Count, total = inDeck + 1;
            Assert.Greater(inDeck, 1, "both sides brought field cards");
            Canvas.ForceUpdateCanvases();
            yield return null;

            // the Field deck is a pile that can be looked into: framed like a button, yellow under the pointer
            Assert.IsNotNull(field.DeckButton); Assert.IsNotNull(field.CardButton);
            AssertHitsInside(field.DeckButton.transform, "field deck");
            AssertHitsInside(field.CardButton.transform, "field card");
            AssertColour(UiTheme.Button, FrameOf(field.DeckButton).color, "the field deck can be pressed");
            ExecuteEvents.Execute(field.DeckButton.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            AssertColour(UiTheme.ButtonLit, FrameOf(field.DeckButton).color, "the field deck under the pointer");
            // its tooltip: how many cards lie face down, how many the zone holds
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            Assert.IsTrue(tooltip.IsVisible, "holding the pointer on the field deck opens the tooltip");
            StringAssert.Contains("Field deck", tooltip.Text.text);
            StringAssert.Contains("คว่ำอยู่ " + inDeck + " ใบ", tooltip.Text.text);
            StringAssert.Contains("Field zone มีทั้งหมด " + total + " ใบ", tooltip.Text.text);
            StringAssert.Contains("กดเพื่อดูการ์ดทั้งหมด", tooltip.Text.text);
            AssertNoLineBroken(tooltip.Text, "tooltip of the field deck");
            ExecuteEvents.Execute(field.DeckButton.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            AssertColour(UiTheme.Button, FrameOf(field.DeckButton).color, "the pointer left the field deck");
            // the current field card: its effect as before, and the number of cards of the zone
            var current = st.Cards[st.FieldCard.Cid];
            ExecuteEvents.Execute(field.CardButton.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(current.cardName, ctrl.Preview.ShownName, "the field card is previewed while pointed at");
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            StringAssert.Contains(current.cardName, tooltip.Text.text);
            StringAssert.Contains(current.effect, tooltip.Text.text);
            StringAssert.Contains("Field zone มี " + total + " ใบ", tooltip.Text.text);
            ExecuteEvents.Execute(field.CardButton.gameObject, pointer, ExecuteEvents.pointerExitHandler);

            // a click on the deck: the current card first, marked, then the cards of the deck by name
            field.DeckButton.onClick.Invoke();
            Assert.IsTrue(viewer.IsOpen, "a click on the field deck shows the Field zone");
            Assert.AreEqual(ZoneKind.Field, ctrl.OpenZone);
            Assert.AreEqual(total, viewer.Shown.Count, "the current field card and every card of the deck");
            Assert.AreSame(st.FieldCard, viewer.Shown[0].Inst, "the current field card comes first");
            Assert.IsTrue(viewer.Shown[0].Marked);
            AssertColour(UiTheme.Dt, viewer.ViewAt(0).Border.Top.color, "the current field card has the yellow frame");
            var seen = new HashSet<CardInstance>();
            for (int i = 1; i < total; i++)
            {
                Assert.IsFalse(viewer.Shown[i].Marked);
                Assert.Contains(viewer.Shown[i].Inst, st.FieldDeck, "card " + i + " lies in the field deck");
                Assert.IsTrue(seen.Add(viewer.Shown[i].Inst), "every card once");
                AssertColour(UiTheme.LineStrong, viewer.ViewAt(i).Border.Top.color, "a face-down field card has the plain frame");
                if (i > 1)
                    Assert.LessOrEqual(string.CompareOrdinal(viewer.Shown[i - 1].Card.cardName, viewer.Shown[i].Card.cardName), 0,
                        "the cards of the deck are listed by name, not in the order they lie in");
            }
            Assert.AreEqual("Field zone", viewer.TitleText.text);
            StringAssert.Contains("ใบแรกหงายอยู่", viewer.SubText.text, "says which card lies face up");
            StringAssert.Contains("คว่ำ " + inDeck + " ใบ", viewer.SubText.text);
            AssertColour(UiTheme.Text, viewer.Border.color, "the Field zone belongs to no side: white frame");
            Canvas.ForceUpdateCanvases();
            yield return null;
            AssertFits(viewer.TitleText, "viewer title");
            AssertFits(viewer.SubText, "viewer line");
            // a card of the deck under the pointer: previewed, and said to lie face down
            ExecuteEvents.Execute(viewer.ViewAt(1).gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(viewer.Shown[1].Card.cardName, ctrl.Preview.ShownName);
            StringAssert.Contains("คว่ำอยู่", ctrl.Preview.Face.TypeText.text);
            ExecuteEvents.Execute(viewer.ViewAt(1).gameObject, pointer, ExecuteEvents.pointerExitHandler);

            // the field turns over a new card: the viewer follows
            var before = st.FieldCard;
            st.FieldDeck.Add(st.FieldCard);
            st.FieldCard = st.FieldDeck[0];
            st.FieldDeck.RemoveAt(0);
            ctrl.Render();
            Assert.AreSame(st.FieldCard, viewer.Shown[0].Inst, "the new field card comes first");
            Assert.AreNotSame(before, viewer.Shown[0].Inst);
            Assert.AreEqual(total, viewer.Shown.Count);

            // the face-up card opens and closes the same zone
            field.CardButton.onClick.Invoke();
            Assert.IsFalse(viewer.IsOpen, "the Field zone was on show: a click on its card closes it");
            field.CardButton.onClick.Invoke();
            Assert.IsTrue(viewer.IsOpen, "a click on the field card shows the Field zone");
            Assert.AreEqual(ZoneKind.Field, ctrl.OpenZone);
            field.DeckButton.onClick.Invoke();
            Assert.IsFalse(viewer.IsOpen, "and a click on the deck closes it");
            // a card, the face-up one keeps its white frame under the pointer
            var cardFrame = field.CardButton.GetComponent<Image>();
            AssertColour(UiTheme.Text, cardFrame.color, "the field card's frame");
            ExecuteEvents.Execute(field.CardButton.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            AssertColour(UiTheme.Text, cardFrame.color, "the field card's frame under the pointer");
            ExecuteEvents.Execute(field.CardButton.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        }
#endif
    }
}
