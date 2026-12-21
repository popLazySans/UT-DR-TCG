// SceneSmokeTests.cs — proves the UI authored in Assets/Scenes/Game.unity is wired
// up (every view reference, all 30 cells, the prefabs), that the pointer reaches what
// must be clickable, and that a game can be driven through the scene's own buttons
// (the part a bot-vs-bot EditMode test cannot see).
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
    public class SceneSmokeTests
    {
#if UNITY_EDITOR
        private Scene _scene;

        private IEnumerator LoadGameScene()
        {
            // every game of these tests is red against red unless a test asks for other Souls (the
            // scene itself lets the bot's colour be drawn at random)
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = StarterDeckKind.Mock;   // these tests were written for the mock deck
            DeckChoice.StarterSoul = SoulColor.Red;
            DeckChoice.BotSoul = SoulPick.Red;
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Game.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            Assert.IsTrue(_scene.isLoaded);
            // These tests act and look in the same frame, so a used card takes effect at once;
            // the test about the card show turns the show on again.
            var ctrl = Object.FindFirstObjectByType<GameController>();
            if (ctrl != null && ctrl.Feel != null) { ctrl.Feel.BotCardShowTime = 0f; ctrl.Feel.MyCardShowTime = 0f; ctrl.Feel.TrapShowTime = 0f; }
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

        /// <summary>Starts the seed-7 game (the bot plays first) and waits until it is the player's Draw phase.</summary>
        private static IEnumerator StartSeed7(GameController ctrl)
        {
            ctrl.Seed = 7;
            ctrl.BotDelay = 0.01f;
            ctrl.NewGame();
            Assert.AreEqual(7u, ctrl.State.Seed, "seed from the controller must reach the game");
            Assert.AreEqual(GameController.BOT_IDX, ctrl.State.FirstPlayer, "seed 7 gives the bot the first turn");
            float timeout = 5f;
            while ((ctrl.BotBusy || ctrl.State.Current == GameController.BOT_IDX) && timeout > 0)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(GameController.ME, ctrl.State.Current, "bot turn should have ended");
            Assert.AreEqual(Phase.Draw, ctrl.State.Phase);
        }

        [UnityTest]
        public IEnumerator GameScene_HasTheWholeUiWiredUp()
        {
            yield return LoadGameScene();

            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl, "scene must contain a GameController");
            Assert.AreEqual(_scene, ctrl.gameObject.scene);
            Assert.IsTrue(ctrl.enabled, "GameController disables itself when a view reference is missing");
            Assert.IsNotNull(ctrl.State, "the controller starts a game on its own");

            // the UI comes from the scene, nothing builds it at runtime
            var canvas = Object.FindFirstObjectByType<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(_scene, canvas.gameObject.scene);
            Assert.IsNotNull(canvas.GetComponent<CanvasScaler>());
            Assert.IsNotNull(Object.FindFirstObjectByType<EventSystem>());
            Assert.IsNotNull(Object.FindFirstObjectByType<Camera>());

            Assert.IsNotNull(ctrl.TopBar); Assert.IsNotNull(ctrl.DecksBot); Assert.IsNotNull(ctrl.DecksMe);
            Assert.IsNotNull(ctrl.Field); Assert.IsNotNull(ctrl.Board); Assert.IsNotNull(ctrl.Preview);
            Assert.IsNotNull(ctrl.HintText); Assert.IsNotNull(ctrl.Hand); Assert.IsNotNull(ctrl.TurnPanel);
            Assert.IsNotNull(ctrl.SoulBar, "the bar of the Soul's skill");
            Assert.IsNotNull(ctrl.KilledBot, "the bot's Killed zone"); Assert.IsNotNull(ctrl.ActivedBot, "the bot's Actived zone");
            Assert.IsNotNull(ctrl.KilledMe, "my Killed zone"); Assert.IsNotNull(ctrl.ActivedMe, "my Actived zone");
            Assert.IsNotNull(ctrl.TrapBot, "the bot's Trap zone (TRAPS.md)"); Assert.IsNotNull(ctrl.TrapMe, "my Trap zone");
            Assert.IsNotNull(ctrl.ZoneViewer, "the viewer that shows the cards of a zone");
            Assert.IsNotNull(ctrl.ZoneViewer.CardPrefab);
            Assert.IsNotNull(ctrl.Souls, "the controller has the Soul Library asset");
            Assert.IsNotNull(ctrl.Log); Assert.IsNotNull(ctrl.Overlay); Assert.IsNotNull(ctrl.PlayedCard);
            Assert.IsNotNull(ctrl.Cards, "the controller has the Card Library asset");
            Assert.IsNotNull(ctrl.Feel, "the controller has the Game Feel Config");
            Assert.AreSame(ctrl.GetComponent<GameFeelConfig>(), ctrl.Feel, "the config sits on the Game object, next to the controller");
            Assert.IsNotNull(ctrl.Hand.CardPrefab);
            Assert.IsNotNull(TooltipView.Current, "the scene has a tooltip");
            Assert.AreEqual(_scene, TooltipView.Current.gameObject.scene);

            // the piles: the bot's run deck, bag (where the item deck was), boss from the top; the player's are the mirror image
            Assert.AreEqual(GameController.BOT_IDX, ctrl.DecksBot.Player);
            Assert.AreEqual(GameController.ME, ctrl.DecksMe.Player);
            Canvas.ForceUpdateCanvases();
            AssertTopToBottom("bot piles", ctrl.DecksBot.Deck, ctrl.DecksBot.ItemDeck, ctrl.DecksBot.Boss);
            AssertTopToBottom("field between the piles", ctrl.DecksBot.Boss, ctrl.Field, ctrl.DecksMe.Boss);
            AssertTopToBottom("my piles", ctrl.DecksMe.Boss, ctrl.DecksMe.ItemDeck, ctrl.DecksMe.Deck);
            var st = ctrl.State;
            Assert.AreEqual(st.Players[GameController.ME].Deck.Count.ToString(), ctrl.DecksMe.Deck.CountText.text);
            Assert.AreEqual(st.Players[GameController.ME].Bag.Count.ToString(), ctrl.DecksMe.ItemDeck.CountText.text, "the bag: how many items it holds");
            Assert.AreEqual(PlayerDecksView.BagTitle, ctrl.DecksMe.ItemDeck.TitleText.text, "with the item shop the item deck is the bag");
            Assert.AreEqual(PlayerDecksView.BagTitle, ctrl.DecksBot.ItemDeck.TitleText.text);
            Assert.IsNotNull(ctrl.Shop, "the shop window");
            Assert.IsNotNull(ctrl.ShopPile, "the SHOP block beside the board");
            Assert.IsTrue(ctrl.ShopPile.gameObject.activeInHierarchy, "the shop is on (Rules.ItemShop)");
            Assert.AreEqual(st.Shop.Count.ToString(), ctrl.ShopPile.CountText.text, "a whole shop on sale");
            Assert.IsNotNull(ctrl.ShopPile.BotBoughtText, "what the bot buys floats up above the SHOP block");
            Assert.IsNotNull(ctrl.ShopPile.MyBoughtText, "what the player buys floats up under it");
            Assert.IsFalse(ctrl.ShopPile.BotBoughtText.enabled || ctrl.ShopPile.MyBoughtText.enabled, "nothing has been bought yet");
            Assert.IsFalse(ctrl.ShopPile.BotBoughtText.raycastTarget || ctrl.ShopPile.MyBoughtText.raycastTarget, "the floating names take no clicks");
            Assert.AreEqual(st.Players[GameController.BOT_IDX].Deck.Count.ToString(), ctrl.DecksBot.Deck.CountText.text);
            Assert.AreEqual(st.FieldDeck.Count.ToString(), ctrl.Field.DeckCountText.text);
            Assert.AreEqual(st.Cards[st.FieldCard.Cid].cardName, ctrl.Field.NameText.text);
            Assert.AreEqual("BOSS", ctrl.DecksBot.Boss.TitleText.text, "the bot's face-down boss stays unknown");

            // what starts closed
            Assert.IsFalse(ctrl.Overlay.IsVisible, "no dialog at the start of a game");
            Assert.IsFalse(ctrl.Log.IsOpen, "the log (debug) starts hidden");
            Assert.IsFalse(ctrl.Log.Panel.gameObject.activeSelf);
            Assert.IsFalse(TooltipView.Current.IsVisible);
            Assert.IsFalse(ctrl.Preview.IsShowing, "nothing is selected yet");
            Assert.IsFalse(ctrl.PlayedCard.IsShowing, "no card has been used yet");
            Assert.IsFalse(ctrl.ZoneViewer.IsOpen, "no zone is being looked into");
            Assert.IsFalse(ctrl.ItemMenu.IsOpen, "the item menu starts closed");
            Assert.IsFalse(ctrl.Shop.IsOpen, "the shop starts closed");

            Assert.AreEqual(GameState.Rows * GameState.Cols, ctrl.Board.GetComponentsInChildren<CellView>(true).Length);
            for (int r = 0; r < GameState.Rows; r++)
                for (int c = 0; c < GameState.Cols; c++)
                {
                    var cell = ctrl.Board.Cell(r, c);
                    Assert.IsNotNull(cell, "cell " + r + "," + c);
                    Assert.AreEqual(r, cell.Row);
                    Assert.AreEqual(c, cell.Col);
                    Assert.IsNotNull(cell.FloatTextPrefab);
                    Assert.IsNotNull(cell.Hover);
                }

            // the first Render() put the state on screen
            Assert.AreEqual(st.Players[GameController.ME].Hand.Count, ctrl.Hand.Content.GetComponentsInChildren<CardView>(false).Length,
                "one card object per card in hand");
            Assert.IsTrue(ctrl.Board.Cell(st.SoulOf(GameController.ME).Row, st.SoulOf(GameController.ME).Col).UnitRoot.activeSelf,
                "my soul is drawn on its cell");
            Assert.IsNotEmpty(ctrl.HintText.text, "the hint says what to do");
            Assert.IsNotEmpty(ctrl.TurnPanel.PhaseLabel.text);
        }

        private static void AssertTopToBottom(string what, params Component[] parts)
        {
            for (int i = 1; i < parts.Length; i++)
                Assert.Greater(CentreOf(parts[i - 1].transform).y, CentreOf(parts[i].transform).y,
                    what + ": " + parts[i - 1].name + " must be above " + parts[i].name);
        }

        private static Vector3 CentreOf(Transform target)
        {
            var corners = new Vector3[4];
            ((RectTransform)target).GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        [UnityTest]
        public IEnumerator GameScene_PointerReachesTheClickableParts()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            Canvas.ForceUpdateCanvases();
            yield return null;

            // nothing invisible (a stretched panel, the tooltip layer, the hidden overlay...) may sit between the pointer and these
            var cell = ctrl.Board.Cell(0, 0);
            Assert.AreEqual(cell.gameObject, TopHit(cell.transform), "an empty cell receives the pointer");
            var card = ctrl.Hand.Content.GetComponentInChildren<CardView>(false);
            Assert.IsNotNull(card, "a hand card exists");
            Assert.AreEqual(card.Body.gameObject, TopHit(card.Body), "a hand card receives the pointer");
            AssertHitsInside(ctrl.TopBar.DeckButton.transform, "deck builder button");
            AssertHitsInside(ctrl.TopBar.RulesButton.transform, "rules button");
            AssertHitsInside(ctrl.TopBar.RestartButton.transform, "restart button");
            AssertHitsInside(ctrl.DecksMe.Deck.transform, "my deck");
            AssertHitsInside(ctrl.DecksMe.ItemDeck.transform, "my bag");
            AssertHitsInside(ctrl.DecksMe.Boss.transform, "my boss");
            AssertHitsInside(ctrl.DecksBot.Boss.transform, "the bot's boss (tooltip)");
            AssertHitsInside(ctrl.Field.DeckTooltip.transform, "field deck (tooltip)");
            AssertHitsInside(ctrl.Field.CardTooltip.transform, "field card (tooltip)");
            AssertHitsInside(ctrl.KilledBot.transform, "the bot's Killed zone (tooltip)");
            AssertHitsInside(ctrl.ActivedBot.transform, "the bot's Actived zone (tooltip)");
            AssertHitsInside(ctrl.KilledMe.transform, "my Killed zone (tooltip)");
            AssertHitsInside(ctrl.ActivedMe.transform, "my Actived zone (tooltip)");
            AssertHitsInside(ctrl.TrapBot.transform, "the bot's Trap zone (tooltip)");
            AssertHitsInside(ctrl.TrapMe.transform, "my Trap zone (tooltip)");
            AssertHitsInside(ctrl.ShopPile.transform, "the SHOP block");
            AssertHitsInside(ctrl.TurnPanel.PhaseButton.transform, "phase button");
            AssertHitsInside(ctrl.Log.ToggleButton.transform, "LOG button");

            // the open log drawer lies in front of the whole card preview and of nothing else that is used
            var previewRect = WorldRect(ctrl.Preview);
            var overPreview = HitAt(ctrl.Preview.transform, previewRect.center);
            Assert.IsFalse(overPreview != null && overPreview.transform.IsChildOf(ctrl.Log.transform), "closed, the log is not over the preview");
            ctrl.Log.SetOpen(true, true);
            Canvas.ForceUpdateCanvases();
            yield return null;
            var drawerRect = WorldRect(ctrl.Log.Panel);
            Assert.IsTrue(drawerRect.xMin <= previewRect.xMin && drawerRect.xMax >= previewRect.xMax
                && drawerRect.yMin <= previewRect.yMin && drawerRect.yMax >= previewRect.yMax,
                "the open drawer " + drawerRect + " covers the whole card preview " + previewRect);
            var inset = new Vector2(1f, 1f);
            foreach (var point in new[] { previewRect.center, previewRect.min + inset, previewRect.max - inset,
                new Vector2(previewRect.xMin + 1f, previewRect.yMax - 1f), new Vector2(previewRect.xMax - 1f, previewRect.yMin + 1f) })
            {
                var hit = HitAt(ctrl.Preview.transform, point);
                Assert.IsTrue(hit != null && hit.transform.IsChildOf(ctrl.Log.Panel), "the drawer is in front of the preview at " + point);
            }
            AssertHitsInside(ctrl.Log.CloseButton.transform, "log close button");
            AssertHitsInside(ctrl.Log.ToggleButton.transform, "LOG button with the log open");
            AssertHitsInside(ctrl.TurnPanel.PhaseButton.transform, "phase button with the log open");
            Assert.AreEqual(cell.gameObject, TopHit(cell.transform), "the board stays clear of the log drawer");
            Assert.IsFalse(drawerRect.Overlaps(WorldRect(ctrl.HintText)), "the hint stays readable with the log open");
            ctrl.Log.SetOpen(false, true);

            // while a dialog is open the dimmer swallows clicks on the board, its own button still works
            ctrl.ShowRules();
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.AreEqual(ctrl.Overlay.gameObject, TopHit(cell.transform), "the overlay blocks the board");
            AssertHitsInside(ctrl.Overlay.ActionButton.transform, "overlay button");
        }

        private static void AssertHitsInside(Transform target, string what)
        {
            var hit = TopHit(target);
            Assert.IsNotNull(hit, what + ": nothing under the pointer");
            Assert.IsTrue(hit.transform.IsChildOf(target), what + ": pointer hits " + hit.name + " instead");
        }

        /// <summary>The object a pointer at the centre of the target would hit first, through the scene's EventSystem.</summary>
        private static GameObject TopHit(Transform target) => HitAt(target, CentreOf(target));

        /// <summary>The object a pointer at a world position on the target's canvas would hit first.</summary>
        private static GameObject HitAt(Transform target, Vector3 worldPoint)
        {
            var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var eventSystem = EventSystem.current;
            var data = new PointerEventData(eventSystem) { position = RectTransformUtility.WorldToScreenPoint(cam, worldPoint) };
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(data, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        /// <summary>The rectangle a UI object covers, in world units (the canvas is not rotated).</summary>
        private static Rect WorldRect(Component part)
        {
            var corners = new Vector3[4];
            ((RectTransform)part.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [UnityTest]
        public IEnumerator GameScene_BlocksStandClearOfEachOther()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            Canvas.ForceUpdateCanvases();
            yield return null;

            // the board is as large as its neighbours allow: it may touch none of them
            var blocks = new Dictionary<string, Rect>
            {
                { "top bar", WorldRect(ctrl.TopBar) }, { "bot piles", WorldRect(ctrl.DecksBot) }, { "field", WorldRect(ctrl.Field) },
                { "my piles", WorldRect(ctrl.DecksMe) }, { "board", WorldRect(ctrl.Board) }, { "hand", WorldRect(ctrl.Hand) },
                { "LOG button", WorldRect(ctrl.Log.ToggleButton) }, { "card preview", WorldRect(ctrl.Preview) },
                { "hint", WorldRect(ctrl.HintText) }, { "Soul bar", WorldRect(ctrl.SoulBar) }, { "turn panel", WorldRect(ctrl.TurnPanel) },
                { "bot Killed zone", WorldRect(ctrl.KilledBot) }, { "bot Actived zone", WorldRect(ctrl.ActivedBot) },
                { "my Killed zone", WorldRect(ctrl.KilledMe) }, { "my Actived zone", WorldRect(ctrl.ActivedMe) },
                { "SHOP block", WorldRect(ctrl.ShopPile) },
                { "bot Trap zone", WorldRect(ctrl.TrapBot) }, { "my Trap zone", WorldRect(ctrl.TrapMe) },
            };
            var names = new List<string>(blocks.Keys);
            for (int i = 0; i < names.Count; i++)
                for (int j = i + 1; j < names.Count; j++)
                    Assert.IsFalse(blocks[names[i]].Overlaps(blocks[names[j]]),
                        names[i] + " " + blocks[names[i]] + " overlaps " + names[j] + " " + blocks[names[j]]);

            // the SHOP block: in the column of the Actived zones, halfway between them, right of the board
            AssertTopToBottom("the column right of the board", ctrl.ActivedBot, ctrl.ShopPile, ctrl.ActivedMe);
            Assert.Less(Mathf.Abs(blocks["SHOP block"].xMin - blocks["my Actived zone"].xMin), 0.5f, "as far from the board as the Actived zones");
            Assert.Less(Mathf.Abs(blocks["SHOP block"].width - blocks["my Actived zone"].width), 0.5f, "and as wide");
            Assert.Less(Mathf.Abs((blocks["SHOP block"].center.y - blocks["board"].center.y)), 2f, "halfway up the board");

            // the TRAP piles (TRAPS.md): in the column of the Killed zones, between them, left of the board; the bot's
            // under the bot's Killed pile, mine over mine, each as large as a Killed pile
            AssertTopToBottom("the column left of the board", ctrl.KilledBot, ctrl.TrapBot, ctrl.TrapMe, ctrl.KilledMe);
            foreach (var trap in new[] { "bot Trap zone", "my Trap zone" })
            {
                Assert.Less(Mathf.Abs(blocks[trap].xMin - blocks["my Killed zone"].xMin), 0.5f, trap + ": as far from the board as the Killed zones");
                Assert.Less(Mathf.Abs(blocks[trap].width - blocks["my Killed zone"].width), 0.5f, trap + ": as wide");
                Assert.Less(Mathf.Abs(blocks[trap].height - blocks["my Killed zone"].height), 0.5f, trap + ": as high");
            }
            Assert.Less(Mathf.Abs((blocks["bot Killed zone"].yMin - blocks["bot Trap zone"].yMax) - (blocks["my Trap zone"].yMin - blocks["my Killed zone"].yMax)), 0.5f,
                "as far from the Killed pile of their side, both");

            // the right column from the top: LOG button, card preview, hint, the Soul bar, D and the phase button
            var board = blocks["board"];
            var preview = blocks["card preview"];
            Assert.Greater(preview.xMin, board.xMax, "the card preview is right of the board");
            Assert.Greater(preview.xMin, blocks["hand"].xMax, "and right of the hand");
            AssertTopToBottom("right column", ctrl.Log.ToggleButton, ctrl.Preview, ctrl.HintText, ctrl.SoulBar, ctrl.TurnPanel);
            Assert.Less(Mathf.Abs(blocks["Soul bar"].xMax - blocks["turn panel"].xMax), 0.01f * preview.width, "the Soul bar ends where the phase button does");
            Assert.Less(Mathf.Abs(blocks["Soul bar"].xMin - blocks["turn panel"].xMin), 0.01f * preview.width, "and starts where it does");
            Assert.Less(Mathf.Abs(preview.xMax - blocks["turn panel"].xMax), 0.01f * preview.width, "preview and phase button share the right edge");
            Assert.Less(blocks["hand"].yMax, board.yMin, "the hand is under the board");
        }

        [UnityTest]
        public IEnumerator GameScene_PlaysATurnThroughTheSceneButtons()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            yield return StartSeed7(ctrl);
            var me = ctrl.State.Players[GameController.ME];

            // Draw phase: the player's own decks are the draw buttons, the phase button waits
            Assert.IsTrue(ctrl.DecksMe.Deck.Button.interactable, "my deck can be clicked to draw");
            Assert.IsTrue(ctrl.DecksMe.ItemDeck.Button.interactable, "my bag can be clicked: it opens the item menu");
            Assert.IsTrue(ctrl.ShopPile.Button.interactable, "the SHOP block can be clicked: it opens the shop");
            Assert.IsFalse(ctrl.DecksBot.Deck.Button.interactable, "the bot's deck is not mine to draw from");
            Assert.IsFalse(ctrl.TurnPanel.PhaseButton.interactable, "draw before moving on");
            int hand = me.Hand.Count, deck = me.Deck.Count;
            ctrl.DecksBot.Deck.Button.onClick.Invoke();
            Assert.AreEqual(Phase.Draw, ctrl.State.Phase, "clicking the bot's deck does nothing");
            ctrl.DecksMe.Deck.Button.onClick.Invoke();   // button -> DeckBlockView -> PlayerDecksView -> GameController.OnDeck
            Assert.AreEqual(Phase.Act, ctrl.State.Phase, "clicking my deck draws and enters the Act phase");
            Assert.AreEqual(hand + 1, me.Hand.Count);
            Assert.AreEqual(deck - 1, me.Deck.Count);
            Assert.AreEqual(me.Deck.Count.ToString(), ctrl.DecksMe.Deck.CountText.text, "the pile shows how many cards are left");
            Assert.IsFalse(ctrl.DecksMe.Deck.Button.interactable, "one draw per turn");

            // selecting a hand card shows it in the card preview
            CardInstance monster = null;
            foreach (var inst in me.Hand)
                if (ctrl.State.Cards[inst.Cid].cardType == CardType.Monster) { monster = inst; break; }
            Assert.IsNotNull(monster, "seed 7 deals a monster");
            var monsterCard = ctrl.State.Cards[monster.Cid];
            ctrl.OnHandCard(monster, monsterCard, true);
            Assert.AreEqual(SelectionKind.Hand, ctrl.Sel.Kind);
            Assert.IsTrue(ctrl.Preview.IsShowing, "the selected card is previewed");
            Assert.AreEqual(monsterCard.cardName, ctrl.Preview.ShownName);
            Assert.IsTrue(ctrl.Preview.Face.StatsRoot.activeSelf, "a monster shows ATK and HP");
            ctrl.OnHandCard(monster, monsterCard, true);
            Assert.IsTrue(ctrl.Sel.IsNone, "clicking it again deselects");
            Assert.IsFalse(ctrl.Preview.IsShowing);

            // the one phase button: Act -> Fight phase -> end of turn
            Assert.IsTrue(ctrl.TurnPanel.PhaseButton.interactable);
            Assert.AreEqual("Fight Phase", ctrl.TurnPanel.PhaseLabel.text);
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.AreEqual(Phase.Fight, ctrl.State.Phase);
            Assert.AreEqual("End Phase", ctrl.TurnPanel.PhaseLabel.text);

            var soul = ctrl.State.SoulOf(GameController.ME);
            ctrl.Board.Cell(soul.Row, soul.Col).Button.onClick.Invoke();   // cell button -> CellView -> BoardView -> GameController.OnCell
            Assert.AreEqual(SelectionKind.Unit, ctrl.Sel.Kind, "clicking the soul selects it");
            var moves = ctrl.ComputeHighlights().Move;
            Assert.IsTrue(moves.Count > 0, "soul move cells are highlighted");
            Assert.AreEqual(GameEngine.SoulMoveCells(ctrl.State, GameController.ME).Count, moves.Count);
            Assert.IsFalse(ctrl.ComputeHighlights().Choosing, "the Soul's skill picks a cell, not a target: no grey frames");
            Assert.AreEqual(SoulDefinition.Get(SoulColor.Red).Name, ctrl.Preview.ShownName, "the selected unit is previewed");
            Assert.AreSame(ctrl.Souls.ArtOf(SoulColor.Red), ctrl.Preview.Face.ArtImage.sprite, "with the red Soul's picture of the Soul Library");

            ctrl.TopBar.RulesButton.onClick.Invoke();
            Assert.IsTrue(ctrl.Overlay.IsVisible, "the rules button opens the overlay");
            ctrl.Overlay.ActionButton.onClick.Invoke();
            Assert.IsFalse(ctrl.Overlay.IsVisible, "the overlay button closes it");

            int turn = ctrl.State.TurnNumber;
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.AreEqual(turn + 1, ctrl.State.TurnNumber, "End Phase ends the turn");
            Assert.IsFalse(ctrl.TurnPanel.PhaseButton.interactable, "nothing to press during the bot's turn");
            yield return null;
        }

        private static void AssertColour(Color expected, Color actual, string what)
        {
            Assert.IsTrue(Mathf.Abs(expected.r - actual.r) < 0.01f && Mathf.Abs(expected.g - actual.g) < 0.01f && Mathf.Abs(expected.b - actual.b) < 0.01f,
                what + ": expected #" + ColorUtility.ToHtmlStringRGB(expected) + " but was #" + ColorUtility.ToHtmlStringRGB(actual));
        }

        [UnityTest]
        public IEnumerator GameScene_ColoursTellTheSidesAndWhatToPress()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            yield return StartSeed7(ctrl);
            var st = ctrl.State;
            var me = st.Players[GameController.ME];

            // the player is blue, the other side red: units at runtime, zones and pile titles as saved in the scene
            Assert.Greater(UiTheme.Me.b, UiTheme.Me.r, "the player's colour is a blue");
            Assert.Greater(UiTheme.Bot.r, UiTheme.Bot.b, "the bot's colour is a red");
            var mySoul = st.SoulOf(GameController.ME);
            var botSoul = st.SoulOf(GameController.BOT_IDX);
            AssertColour(UiTheme.Me, ctrl.Board.Cell(mySoul.Row, mySoul.Col).UnitBorder.color, "my soul's frame");
            AssertColour(UiTheme.Bot, ctrl.Board.Cell(botSoul.Row, botSoul.Col).UnitBorder.color, "the bot soul's frame");
            AssertColour(UiTheme.ZoneMe, ctrl.Board.Cell(GameState.Rows - 1, 0).Background.color, "my half of the board");
            AssertColour(UiTheme.ZoneBot, ctrl.Board.Cell(0, 0).Background.color, "the bot's half of the board");
            Assert.Greater(UiTheme.ZoneMe.b, UiTheme.ZoneMe.r, "my half is tinted blue");
            Assert.Greater(UiTheme.ZoneBot.r, UiTheme.ZoneBot.b, "the bot's half is tinted red");
            AssertColour(UiTheme.Me, ctrl.DecksMe.Deck.TitleText.color, "my deck's title");
            AssertColour(UiTheme.Me, ctrl.DecksMe.Boss.TitleText.color, "my boss's title");
            AssertColour(UiTheme.Bot, ctrl.DecksBot.Deck.TitleText.color, "the bot deck's title");
            AssertColour(UiTheme.Bot, ctrl.TopBar.BotText.color, "the bot's pill in the top bar");

            // Draw phase: the main deck is the only one drawn from (items come from the shop), so it is
            // framed pink: it has to be pressed to go on. The bag waits, grey, until an item can be used
            AssertColour(UiTheme.Forced, ctrl.DecksMe.Deck.Border.color, "my deck while it has to be drawn from");
            AssertColour(UiTheme.LineStrong, ctrl.DecksMe.ItemDeck.Border.color, "my bag: not drawn from");
            AssertColour(UiTheme.Forced, ctrl.DecksMe.Deck.SubText.color, "the 'click to draw' line");
            AssertColour(UiTheme.Muted, ctrl.DecksMe.ItemDeck.SubText.color, "the line of the bag");
            AssertColour(UiTheme.LineStrong, ctrl.DecksBot.Deck.Border.color, "the bot's deck");
            Assert.IsFalse(ctrl.TurnPanel.PhaseButton.interactable);
            ctrl.DecksMe.Deck.Button.onClick.Invoke();
            Assert.AreEqual(Phase.Act, st.Phase);
            AssertColour(UiTheme.LineStrong, ctrl.DecksMe.Deck.Border.color, "my deck after the draw");

            // Act phase: orange like any button while a card can still be played...
            Assert.IsTrue(ctrl.CanStillAct(), "seed 7 deals a monster that 1 D pays for");
            AssertColour(UiTheme.Button, ctrl.TurnPanel.PhaseBorder.color, "phase button with a playable card");
            AssertColour(UiTheme.Button, ctrl.TurnPanel.PhaseLabel.color, "phase label with a playable card");
            // ...play everything in the hand that can be played...
            for (int guard = 0; guard < 12 && ctrl.CanStillAct(); guard++)
            {
                CardInstance next = null;
                foreach (var inst in me.Hand)
                {
                    var card = st.Cards[inst.Cid];
                    if (card.cardType == CardType.Item) continue;   // used from the item menu, not from the hand
                    int cost = card.Cost;
                    if (me.D < cost) continue;
                    if (card.cardType == CardType.Monster && GameEngine.PlaceCells(st, GameController.ME).Count == 0) continue;
                    if (card.cardType != CardType.Monster && GameEngine.NeedsTarget(st, card.cardId) && GameEngine.ValidTargets(st, GameController.ME, card.cardId).Count == 0) continue;
                    next = inst;
                    break;
                }
                if (next == null) break;
                var def = st.Cards[next.Cid];
                if (def.cardType == CardType.Monster)
                {
                    var free = GameEngine.PlaceCells(st, GameController.ME);
                    Assert.IsTrue(ctrl.DoAction(GameAction.Summon(next.Iid, free[0].r, free[0].c)));
                }
                else if (GameEngine.NeedsTarget(st, def.cardId))
                    Assert.IsTrue(ctrl.DoAction(GameAction.Play(next.Iid, GameEngine.ValidTargets(st, GameController.ME, def.cardId)[0])));
                else Assert.IsTrue(ctrl.DoAction(GameAction.Play(next.Iid)));
            }
            // ...an item of the bag is one more thing to do: still orange, and the hint says where it is...
            me.Bag.Add(new CardInstance(st.NextIid++, CardDatabase.Pie));   // as if bought
            ctrl.Render();
            Assert.IsTrue(GameEngine.CanUseAnyItem(st, GameController.ME), "the Pie can be used");
            Assert.IsTrue(ctrl.CanStillAct(), "an item can still be used");
            AssertColour(UiTheme.Button, ctrl.TurnPanel.PhaseBorder.color, "phase button while an item can be used");
            StringAssert.Contains("กดกระเป๋าเพื่อใช้ไอเทม", ctrl.HintText.text);
            // ...and pink once the button is all that is left (no item either): it has to be pressed to go on
            var items = new List<CardInstance>(me.Bag);
            me.Bag.Clear();
            ctrl.Render();
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.IsFalse(ctrl.CanStillAct(), "nothing in hand can be played any more");
            Assert.IsTrue(ctrl.TurnPanel.PhaseButton.interactable);
            AssertColour(UiTheme.Forced, ctrl.TurnPanel.PhaseBorder.color, "phase button with nothing left to play");
            AssertColour(UiTheme.Forced, ctrl.TurnPanel.PhaseLabel.color, "phase label with nothing left to play");
            StringAssert.Contains("ปุ่มสีชมพู", ctrl.HintText.text, "the hint points at the pink button");

            // a boss that can be summoned is a choice: its frame is orange like any button, and so is the phase button again
            AssertColour(UiTheme.LineStrong, ctrl.DecksMe.Boss.Border.color, "my face-down boss");
            int dBefore = me.D;
            me.Boss.Revealed = true;
            me.D = st.Cards[me.Boss.Inst.Cid].Cost;
            ctrl.Render();
            Assert.IsTrue(ctrl.CanStillAct(), "the boss can be summoned");
            var bossBlock = ctrl.DecksMe.Boss;
            AssertColour(UiTheme.Button, bossBlock.Border.color, "my boss while it can be summoned");
            AssertColour(UiTheme.Button, bossBlock.SubText.color, "the 'click to summon' line");
            AssertColour(UiTheme.Button, ctrl.TurnPanel.PhaseBorder.color, "phase button while the boss can be summoned");
            Assert.AreNotEqual(UiTheme.Button, UiTheme.Forced, "a button and one that has to be pressed are different colours");
            Assert.AreNotEqual(UiTheme.ButtonLit, UiTheme.Button, "a held button is a different colour");
            Assert.AreNotEqual(UiTheme.ButtonLit, UiTheme.Forced, "a held button is a different colour");
            // ...and yellow under the pointer, like any button
            var bossPointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(bossBlock.Button.gameObject, bossPointer, ExecuteEvents.pointerEnterHandler);
            AssertColour(UiTheme.ButtonLit, bossBlock.Border.color, "my boss under the pointer while it can be summoned");
            AssertColour(UiTheme.ButtonLit, bossBlock.SubText.color, "its state line under the pointer");
            ctrl.Render();
            AssertColour(UiTheme.ButtonLit, bossBlock.Border.color, "a render of the game does not take the yellow away");
            me.Boss.Revealed = false;
            me.D = dBefore;
            ctrl.Render();
            AssertColour(UiTheme.LineStrong, bossBlock.Border.color, "a boss that cannot be summoned does not light up under the pointer");
            ExecuteEvents.Execute(bossBlock.Button.gameObject, bossPointer, ExecuteEvents.pointerExitHandler);
            AssertColour(UiTheme.Forced, ctrl.TurnPanel.PhaseBorder.color, "phase button once the boss is out of reach again");
            me.Bag.AddRange(items);   // the items back: they play no part in the Fight phase
            ctrl.Render();

            // Fight phase: the Soul skill is still unused -> orange; the monsters summoned this turn cannot act
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.AreEqual(Phase.Fight, st.Phase);
            Assert.IsTrue(ctrl.CanStillAct(), "the Soul can still move");
            AssertColour(UiTheme.Button, ctrl.TurnPanel.PhaseBorder.color, "phase button while the Soul skill is unused");
            // the longest hint there is: what the Fight phase is for plus the warning that the Soul stands in a
            // line of attack (seed 7: the bot's first monster faces it). It has to stay inside its own box.
            StringAssert.Contains("Fight phase", ctrl.HintText.text);
            StringAssert.Contains("แนวโจมตีของบอท", ctrl.HintText.text, "the Soul is warned about the line of attack");
            ctrl.HintText.ForceMeshUpdate();
            Assert.LessOrEqual(ctrl.HintText.textInfo.lineCount, 4, "lines of the longest hint");
            Assert.LessOrEqual(ctrl.HintText.preferredHeight, ctrl.HintText.rectTransform.rect.height + 0.5f, "the longest hint fits its box");
            var steps = GameEngine.SoulMoveCells(st, GameController.ME);
            Assert.IsTrue(steps.Count > 0);
            Assert.IsTrue(ctrl.DoAction(GameAction.SoulSkill(steps[0].r, steps[0].c)));
            Assert.IsFalse(ctrl.CanStillAct(), "skill used, every monster was summoned this turn");
            AssertColour(UiTheme.Forced, ctrl.TurnPanel.PhaseBorder.color, "phase button with nothing left in the Fight phase");
            StringAssert.Contains("ปุ่มสีชมพู", ctrl.HintText.text, "the hint points at the pink button");
            Assert.AreEqual("End Phase", ctrl.TurnPanel.PhaseLabel.text);

            // the bot's turn: no colour at all
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.IsFalse(ctrl.TurnPanel.PhaseButton.interactable);
            AssertColour(UiTheme.Line, ctrl.TurnPanel.PhaseBorder.color, "phase button during the bot's turn");
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_ButtonsAnswerThePointerAndTargetsBlink()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            yield return StartSeed7(ctrl);
            var pointer = new PointerEventData(EventSystem.current);

            // black behind everything
            AssertColour(Color.black, UiTheme.Bg, "the background colour");
            Camera sceneCamera = null;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (cam.gameObject.scene == _scene) sceneCamera = cam;
            Assert.IsNotNull(sceneCamera, "the scene has its own camera");
            AssertColour(Color.black, sceneCamera.backgroundColor, "what the camera clears to");

            // an ordinary button: orange frame and label, saved that way in the scene
            foreach (var button in new[] { ctrl.TopBar.DeckButton, ctrl.TopBar.RulesButton, ctrl.TopBar.RestartButton, ctrl.Log.ToggleButton, ctrl.Log.CloseButton, ctrl.Overlay.ActionButton })
            {
                var skin = button.GetComponent<ButtonSkin>();
                Assert.IsNotNull(skin, button.name + " has a ButtonSkin");
                Assert.AreSame(button, skin.Button, button.name + ": the skin watches its own button");
                Assert.AreEqual(2, skin.Graphics.Length, button.name + ": frame and label");
                AssertColour(UiTheme.Button, skin.Normal, button.name + ": resting colour");
                AssertColour(UiTheme.ButtonLit, skin.Lit, button.name + ": lit colour");
                foreach (var g in skin.Graphics) AssertColour(UiTheme.Button, g.color, button.name + "/" + g.name + " at rest");
            }
            Assert.Greater(UiTheme.Button.r, UiTheme.Button.g, "the button colour is an orange");
            Assert.Greater(UiTheme.Button.g, UiTheme.Button.b, "the button colour is an orange");

            // ...yellow while the pointer is on it, and while it is held down even after the pointer slid off
            var rules = ctrl.TopBar.RulesButton;
            var rulesSkin = rules.GetComponent<ButtonSkin>();
            var frame = rules.GetComponent<Image>();
            var label = rules.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            ExecuteEvents.Execute(rules.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.IsTrue(rulesSkin.IsLit);
            AssertColour(UiTheme.ButtonLit, frame.color, "frame under the pointer");
            AssertColour(UiTheme.ButtonLit, label.color, "label under the pointer");
            ExecuteEvents.Execute(rules.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(rules.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            AssertColour(UiTheme.ButtonLit, frame.color, "frame while held down");
            ExecuteEvents.Execute(rules.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            Assert.IsFalse(rulesSkin.IsLit);
            AssertColour(UiTheme.Button, frame.color, "frame after release");
            AssertColour(UiTheme.Button, label.color, "label after release");

            // the phase button and the decks are buttons too: orange or pink at rest, yellow under the pointer or held down,
            // and only while they can be pressed
            var phase = ctrl.TurnPanel.PhaseButton;
            var phaseSkin = ctrl.TurnPanel.PhaseSkin;
            Assert.AreSame(phase.GetComponent<ButtonSkin>(), phaseSkin, "the phase button has its ButtonSkin");
            AssertColour(UiTheme.ButtonLit, phaseSkin.Lit, "phase button: lit colour");
            Assert.IsFalse(phase.interactable, "Draw phase: draw first");
            ExecuteEvents.Execute(phase.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.IsFalse(phaseSkin.IsLit, "a button that cannot be pressed does not light up");
            AssertColour(UiTheme.Line, ctrl.TurnPanel.PhaseBorder.color, "phase button that cannot be pressed, under the pointer");

            // the deck that has to be drawn from (the only one: items come from the shop): pink, yellow
            // under the pointer, pink again when it leaves
            var deck = ctrl.DecksMe.Deck;
            Assert.AreSame(deck.Button.GetComponent<ButtonSkin>(), deck.Skin, "a deck has its ButtonSkin");
            AssertColour(UiTheme.ButtonLit, deck.Skin.Lit, "deck: lit colour");
            AssertColour(UiTheme.Forced, deck.Border.color, "deck to draw from, at rest");
            ExecuteEvents.Execute(deck.Button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            AssertColour(UiTheme.ButtonLit, deck.Border.color, "deck to draw from, under the pointer");
            AssertColour(UiTheme.ButtonLit, deck.SubText.color, "its 'click to draw' line under the pointer");
            ExecuteEvents.Execute(deck.Button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            AssertColour(UiTheme.Forced, deck.Border.color, "deck to draw from, after the pointer left");
            AssertColour(UiTheme.Forced, deck.SubText.color, "its 'click to draw' line after the pointer left");
            AssertColour(UiTheme.LineStrong, ctrl.DecksMe.ItemDeck.Border.color, "the bag is not drawn from");
            // the bot's deck is no button
            var botDeck = ctrl.DecksBot.Deck;
            ExecuteEvents.Execute(botDeck.Button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            AssertColour(UiTheme.LineStrong, botDeck.Border.color, "the bot's deck under the pointer");
            ExecuteEvents.Execute(botDeck.Button.gameObject, pointer, ExecuteEvents.pointerExitHandler);

            deck.Button.onClick.Invoke();
            Assert.IsTrue(phase.interactable);
            yield return null;   // the skin notices in its Update
            Assert.IsTrue(phaseSkin.IsLit, "it lights up once it can be pressed, the pointer still on it");
            AssertColour(UiTheme.ButtonLit, ctrl.TurnPanel.PhaseBorder.color, "phase button frame under the pointer");
            AssertColour(UiTheme.ButtonLit, ctrl.TurnPanel.PhaseLabel.color, "phase button label under the pointer");
            ctrl.Render();
            AssertColour(UiTheme.ButtonLit, ctrl.TurnPanel.PhaseBorder.color, "a render of the game does not take the yellow away");
            ExecuteEvents.Execute(phase.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(phase.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            AssertColour(UiTheme.ButtonLit, ctrl.TurnPanel.PhaseBorder.color, "phase button while held down");
            ExecuteEvents.Execute(phase.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            AssertColour(UiTheme.Button, ctrl.TurnPanel.PhaseBorder.color, "phase button at rest: orange, a card can be played");
            AssertColour(UiTheme.Button, ctrl.TurnPanel.PhaseLabel.color, "phase label at rest");

            // targets: what can be chosen has a yellow frame and only the one under the pointer blinks,
            // turning white and fading back gradually; while a target is being chosen, every cell that
            // cannot be chosen has a faint grey frame
            var feel = ctrl.Feel;
            Assert.IsNotNull(feel, "the controller has its Game Feel Config");
            var cell = ctrl.Board.Cell(2, 2);
            var other = ctrl.Board.Cell(2, 3);
            int turn = ctrl.State.TurnNumber;
            Assert.IsNotNull(cell.TargetFlash, "the cell has the white plate of a target");
            Assert.IsFalse(cell.TargetFlash.enabled, "a cell that is no target is not washed white");
            Assert.IsFalse(cell.TargetFlash.raycastTarget, "the plate does not take the click meant for the cell");
            var plate = cell.TargetFlash.rectTransform.rect; var whole = ((RectTransform)cell.transform).rect;
            Assert.AreEqual(whole.width, plate.width, 0.01f, "the white plate covers the whole cell");
            Assert.AreEqual(whole.height, plate.height, 0.01f, "the white plate covers the whole cell");
            Assert.Greater(cell.TargetFlash.transform.GetSiblingIndex(), cell.UnitRoot.transform.GetSiblingIndex(), "the plate lies over the unit tile");
            Assert.Less(cell.TargetFlash.transform.GetSiblingIndex(), cell.Highlight.transform.GetSiblingIndex(), "and under the frame");

            cell.Render(null, null, new CellStyle { Target = true, Choice = true }, GameController.ME, turn, feel);
            other.Render(null, null, new CellStyle { NoChoice = true }, GameController.ME, turn, feel);
            Assert.IsTrue(cell.IsChoice, "a card's target can be chosen");
            Assert.IsTrue(cell.Highlight.gameObject.activeSelf, "its frame is shown");
            AssertColour(UiTheme.Yellow, feel.ChoiceFrame, "the frame of a choice is the base yellow");
            AssertColour(feel.ChoiceFrame, cell.Highlight.Top.color, "target frame");
            Assert.AreEqual(1f, cell.Highlight.Top.color.a, 0.01f, "at full strength, and it stays so");
            Assert.AreEqual(-cell.FrameWidth, cell.Highlight.Top.rectTransform.offsetMin.y, 0.01f, "as thick as the other frames");
            Assert.IsTrue(other.Highlight.gameObject.activeSelf, "a cell that cannot be chosen is framed too");
            Assert.IsFalse(other.IsChoice);
            AssertColour(feel.NoChoiceFrame, other.Highlight.Top.color, "in grey");
            Assert.AreEqual(feel.NoChoiceFrame.a, other.Highlight.Top.color.a, 0.01f, "with the grey's own opacity");
            Assert.Less(feel.NoChoiceFrame.a, 0.6f, "the grey is faint");
            Assert.Less(feel.NoChoiceFrame.r, 0.7f, "and darker than white");
            Assert.AreEqual(-feel.NoChoiceFrameWidth, other.Highlight.Top.rectTransform.offsetMin.y, 0.01f, "and as thin as set");
            Assert.AreEqual(0f, Mathf.Repeat(feel.NoChoiceFrameWidth, 2f), 0.001f, "on the 2-unit grid");

            // nothing blinks while the pointer is elsewhere
            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(cell.IsBlinking, "a target blinks only under the pointer");

            // the pointer on it: it turns white gradually, stays, fades back gradually, and blinks again
            Assert.Greater(feel.BlinkFadeIn, 0.1f, "turning white takes a while");
            Assert.GreaterOrEqual(feel.BlinkFadeOut, feel.BlinkFadeIn, "fading back takes at least as long");
            Assert.GreaterOrEqual(feel.BlinkWhite, 0.5f, "at its whitest the tile is mostly white");
            AssertColour(Color.white, feel.BlinkColor, "it turns white");
            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.IsTrue(cell.Hover.IsInside);
            // the eased curve is at most 1.5 times as steep as a straight fade
            float steepest = 1.5f / Mathf.Min(feel.BlinkFadeIn, feel.BlinkFadeOut);
            float until = Time.unscaledTime + feel.BlinkCycle * 1.6f + 0.2f;
            float last = cell.BlinkLevel;
            int between = 0;
            bool rose = false, backDown = false, again = false;
            while (Time.unscaledTime < until)
            {
                yield return null;
                float level = cell.BlinkLevel;
                Assert.LessOrEqual(Mathf.Abs(level - last), steepest * Time.unscaledDeltaTime + 0.02f, "no jump: from " + last + " to " + level);
                Assert.AreEqual(level * feel.BlinkWhite > 0.001f, cell.TargetFlash.enabled, "the plate shows exactly while the tile is whitened");
                if (level > 0.02f && level < 0.98f) between++;
                if (level >= 0.999f)
                {
                    rose = true;
                    AssertColour(feel.BlinkColor, cell.TargetFlash.color, "the plate is white");
                    Assert.AreEqual(feel.BlinkWhite, cell.TargetFlash.color.a, 0.01f, "as white as Blink White at the top");
                }
                if (rose && level <= 0.001f) backDown = true;
                if (backDown && level > 0.02f) again = true;
                Assert.AreEqual(1f, cell.Highlight.Top.color.a, 0.01f, "the yellow frame does not blink with it");
                last = level;
            }
            Assert.IsTrue(rose, "it turned fully white");
            Assert.IsTrue(backDown, "and faded back to the plain tile");
            Assert.IsTrue(again, "and began the next blink while the pointer stayed on it");
            Assert.Greater(between, 4, "with steps in between, not just on and off");
            Assert.IsFalse(other.IsBlinking, "a cell that cannot be chosen never blinks");

            // the pointer leaves in the middle of a blink: the white fades out, it does not vanish
            float wait = Time.unscaledTime + 3f;
            while (cell.BlinkLevel < 0.4f && Time.unscaledTime < wait) yield return null;
            Assert.GreaterOrEqual(cell.BlinkLevel, 0.4f, "caught half white");
            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            last = cell.BlinkLevel;
            yield return null;
            Assert.IsTrue(cell.IsBlinking, "a frame after the pointer left, it is still fading");
            wait = Time.unscaledTime + feel.BlinkFadeOut + 0.5f;
            while (cell.BlinkLevel > 0f && Time.unscaledTime < wait)
            {
                Assert.LessOrEqual(cell.BlinkLevel, last + 0.0001f, "once the pointer is gone it only fades");
                last = cell.BlinkLevel;
                yield return null;
            }
            Assert.AreEqual(0f, cell.BlinkLevel, "faded out");
            Assert.IsFalse(cell.TargetFlash.enabled);

            // the attack target of a monster that can act: the yellow frame, thicker, blinks under the pointer
            cell.Render(null, null, new CellStyle { AtkTarget = true, Choice = true }, GameController.ME, turn, feel);
            Assert.IsTrue(cell.IsChoice, "an attack target can be chosen");
            AssertColour(feel.ChoiceFrame, cell.Highlight.Top.color, "attack target frame");
            Assert.AreEqual(-cell.StrongFrameWidth, cell.Highlight.Top.rectTransform.offsetMin.y, 0.01f, "thicker than a card's target");
            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            wait = Time.unscaledTime + feel.BlinkFadeIn + 0.5f;
            while (!cell.IsBlinking && Time.unscaledTime < wait) yield return null;
            Assert.IsTrue(cell.IsBlinking, "the attack target blinks under the pointer");
            // the target of the card on show, and where a unit that cannot act would attack: the
            // yellow frame without the blink, even with the pointer on it
            cell.Render(null, null, new CellStyle { Aim = true }, GameController.ME, turn, feel);
            Assert.IsFalse(cell.IsChoice, "the target of the card on show is not to be chosen");
            AssertColour(feel.ChoiceFrame, cell.Highlight.Top.color, "but has the yellow frame");
            wait = Time.unscaledTime + feel.BlinkFadeOut + 0.5f;
            while (cell.IsBlinking && Time.unscaledTime < wait) yield return null;
            Assert.IsFalse(cell.IsBlinking, "the white fades out and does not come back under the pointer");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(cell.IsBlinking);
            cell.Render(null, null, new CellStyle { AtkTarget = true }, GameController.ME, turn, feel);
            Assert.IsFalse(cell.IsChoice, "where another unit would attack is no choice");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(cell.IsBlinking);
            // the selected cell and a cell to move to: no blink, no plate
            cell.Render(null, null, new CellStyle { Selected = true }, GameController.ME, turn, feel);
            Assert.IsFalse(cell.IsChoice, "the selected cell is framed steadily");
            AssertColour(UiTheme.Text, cell.Highlight.Top.color, "in white");
            Assert.AreEqual(1f, cell.Highlight.Top.color.a, 0.01f);
            cell.Render(null, null, new CellStyle { Move = true }, GameController.ME, turn, feel);
            Assert.IsFalse(cell.IsChoice);
            AssertColour(UiTheme.Dt, cell.Highlight.Top.color, "a cell to move to stays yellow");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(cell.TargetFlash.enabled, "and is never washed white");
            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            StringAssert.Contains("กรอบสีเหลือง", OverlayView.RulesText, "the rules name the target as it looks");
            StringAssert.Contains("กรอบสีเทาจาง", OverlayView.RulesText, "and what cannot be chosen");
            StringAssert.DoesNotContain("กะพริบขาวทั้งใบ", OverlayView.RulesText, "not every target blinks any more");
            ctrl.Render();   // back to what the game says

            // in the game: my monster that can act is selected in the Fight phase -> its attack target
            // is a choice, the cells it can move to are yellow, everything else is grey
            var st = ctrl.State;
            var mine = st.Players[GameController.ME];
            CardInstance dog = null;
            foreach (var inst in mine.Hand)
                if (st.Cards[inst.Cid].cardType == CardType.Monster && st.Cards[inst.Cid].Cost <= mine.D) { dog = inst; break; }
            Assert.IsNotNull(dog, "seed 7: a monster to summon");
            (int r, int c) spot = (-1, -1);
            foreach (var p in GameEngine.PlaceCells(st, GameController.ME))
                if (GameEngine.FindAttackTargetFrom(st, GameController.ME, p.r, p.c) != null) { spot = p; break; }
            Assert.AreNotEqual(-1, spot.r, "a free cell of mine with an enemy in its line");
            ctrl.OnHandCard(dog, st.Cards[dog.Cid], true);
            var summoning = ctrl.ComputeHighlights();
            Assert.IsFalse(summoning.Choosing, "summoning is no target choice: no grey frames");
            ctrl.OnCell(spot.r, spot.c);
            var unit = st.UnitAt(spot.r, spot.c);
            Assert.IsNotNull(unit, "summoned");
            unit.SummonedTurn = -1;   // as if it had been there since an earlier turn
            if (st.Phase == Phase.Act) ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.AreEqual(Phase.Fight, st.Phase);
            ctrl.OnCell(spot.r, spot.c);
            var marks = ctrl.ComputeHighlights();
            Assert.IsTrue(marks.Choosing, "a monster that can act: choosing what to attack or where to go");
            var foe = GameEngine.FindAttackTarget(st, unit.Uid);
            Assert.AreEqual(Highlights.Key(foe.Row, foe.Col), marks.AtkTarget);
            var foeCell = ctrl.Board.Cell(foe.Row, foe.Col);
            Assert.IsTrue(foeCell.IsChoice, "the attack target can be chosen");
            AssertColour(feel.ChoiceFrame, foeCell.Highlight.Top.color, "yellow");
            int grey = 0, yellow = 0;
            for (int r = 0; r < GameState.Rows; r++)
                for (int c = 0; c < GameState.Cols; c++)
                {
                    var view = ctrl.Board.Cell(r, c);
                    int k = Highlights.Key(r, c);
                    bool canChoose = marks.Move.Contains(k) || marks.AtkTarget == k;
                    if (k == marks.Selected) { AssertColour(UiTheme.Text, view.Highlight.Top.color, "the selected monster"); continue; }
                    Assert.IsTrue(view.Highlight.gameObject.activeSelf, "every cell is framed while choosing: " + GameEngine.CellName(r, c));
                    if (canChoose) { yellow++; AssertColour(UiTheme.Yellow, view.Highlight.Top.color, "can be chosen: " + GameEngine.CellName(r, c)); }
                    else
                    {
                        grey++;
                        AssertColour(feel.NoChoiceFrame, view.Highlight.Top.color, "cannot be chosen: " + GameEngine.CellName(r, c));
                        Assert.AreEqual(feel.NoChoiceFrame.a, view.Highlight.Top.color.a, 0.01f);
                    }
                    Assert.AreEqual(marks.AtkTarget == k, view.IsChoice, "only the attack target blinks under the pointer: " + GameEngine.CellName(r, c));
                }
            Assert.Greater(grey, 10);
            Assert.Greater(yellow, 1, "the attack target and at least one cell to move to");
            // pointer on a cell to move to: no blink; on the attack target: it blinks, nothing else
            var step = GameEngine.MoveCells(st, unit.Uid)[0];
            var stepCell = ctrl.Board.Cell(step.r, step.c);
            ExecuteEvents.Execute(stepCell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsFalse(stepCell.IsBlinking, "a cell to move to does not blink");
            ExecuteEvents.Execute(stepCell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(foeCell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            wait = Time.unscaledTime + feel.BlinkFadeIn + 0.5f;
            while (!foeCell.IsBlinking && Time.unscaledTime < wait) yield return null;
            Assert.IsTrue(foeCell.IsBlinking, "the attack target under the pointer blinks");
            int blinking = 0;
            foreach (var view in ctrl.Board.GetComponentsInChildren<CellView>()) if (view.IsBlinking) blinking++;
            Assert.AreEqual(1, blinking, "only the one under the pointer");
            ExecuteEvents.Execute(foeCell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            // deselected: no choice, no grey
            ctrl.OnCell(spot.r, spot.c);
            Assert.IsFalse(ctrl.ComputeHighlights().Choosing);
            Assert.IsFalse(ctrl.Board.Cell(4, 0).Highlight.gameObject.activeSelf || ctrl.Board.Cell(0, 4).Highlight.gameObject.activeSelf,
                "the grey frames are gone with the choice");
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_IsSetInThePixelFontOnItsGrid()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            yield return StartSeed7(ctrl);
            ctrl.DecksMe.Deck.Button.onClick.Invoke();   // the hand is on screen: card prefab instances count too
            yield return null;

            var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/UTCG Pixel SDF.asset");
            Assert.IsNotNull(font, "the pixel font asset is part of the project");
            Assert.IsTrue(font.HasCharacter((char)0x0E01), "the pixel font has Thai");
            foreach (char symbol in "⚔♥✓♛■□▌→")
                Assert.IsTrue(font.HasCharacter(symbol), "the pixel font draws U+" + ((int)symbol).ToString("X4") + " itself");
            Assert.Greater(font.fontFeatureTable.ligatureRecords.Count, 200, "stacked Thai marks and the consonants that move them are ligatures of the pixel font");
            Assert.Greater(font.fontFeatureTable.MarkToBaseAdjustmentRecords.Count, 0, "marks on ป ฝ ฟ and the like are moved by mark records");
            Assert.AreEqual(0f, font.boldStyle, "one weight: bold must not thicken the pixels");

            // English is set in Determination Mono: every letter, digit and sign in a cell 8 font
            // pixels wide, capitals 9 high, small letters 7 (a glyph's numbers are atlas texels)
            float texelsPerPixel = font.faceInfo.pointSize / 11f;
            foreach (char c in "AMWIilmw01.,:! ")
                Assert.AreEqual(8f, font.characterLookupTable[c].glyph.metrics.horizontalAdvance / texelsPerPixel, 0.01f,
                    "'" + c + "' is not one 8-pixel cell wide: the Latin is not Determination Mono");
            Assert.AreEqual(9f, font.characterLookupTable['H'].glyph.metrics.height / texelsPerPixel, 0.01f, "capitals are 9 pixels high");
            Assert.AreEqual(7f, font.characterLookupTable['x'].glyph.metrics.height / texelsPerPixel, 0.01f, "small letters are 7 pixels high");

            // One font pixel is 2x2 canvas units at size 22 and 4x4 at 44; any other size puts half
            // pixels on a 1600x900 screen. Without liga and mark the Thai marks are not placed.
            // The one exception, asked for by the owner on 2026-12-20: a name with the Name Fit Text
            // component gets a smaller font when a word of it is too long for its box. Its full size
            // is 22 or 44 all the same, and a name that fits is drawn at it.
            int texts = 0, fitted = 0;
            foreach (var t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.gameObject.scene != _scene) continue;
                texts++;
                string where = t.transform.parent != null ? t.transform.parent.name + "/" + t.name : t.name;
                Assert.AreSame(font, t.font, where + ": not in the pixel font");
                var fit = t.GetComponent<NameFit.NameFitText>();
                if (fit != null && fit.isActiveAndEnabled)
                {
                    fitted++;
                    Assert.IsTrue(fit.MaxFontSize == 22f || fit.MaxFontSize == 44f, where + ": full size of a fitted name " + fit.MaxFontSize);
                    Assert.AreEqual(fit.MaxFontSize, t.fontSizeMax, where + ": full size of a fitted name");
                    if (!fit.IsShrunk) Assert.AreEqual(fit.MaxFontSize, t.fontSize, 0.001f, where + ": a name that fits is drawn at its full size");
                }
                else
                {
                    Assert.IsTrue(t.fontSize == 22f || t.fontSize == 44f, where + ": font size " + t.fontSize);
                    Assert.IsFalse(t.enableAutoSizing, where + ": auto size would leave the pixel grid");
                }
                Assert.AreEqual(0f, t.characterSpacing, where + ": character spacing");
                Assert.IsTrue(t.fontFeatures.Contains(UnityEngine.TextCore.OTL_FeatureTag.liga), where + ": liga is off");
                Assert.IsTrue(t.fontFeatures.Contains(UnityEngine.TextCore.OTL_FeatureTag.mark), where + ": mark is off");
            }
            Assert.Greater(texts, 100, "every text of the scene was looked at (30 cells alone have 4 each)");
            Assert.Greater(fitted, 0, "the names are fitted: the Field card, the bosses, the card preview, the cards of the hand");

            // the pictures are pixel drawings shown at whole multiples of their 16 pixels
            var cell = ctrl.Board.Cell(ctrl.State.SoulOf(GameController.ME).Row, ctrl.State.SoulOf(GameController.ME).Col);
            Assert.AreEqual(48f, cell.ArtImage.rectTransform.rect.width, 0.01f, "cell art is 3x");
            var handCard = ctrl.Hand.Content.GetComponentInChildren<CardView>(false);
            Assert.AreEqual(64f, handCard.ArtImage.rectTransform.rect.width, 0.01f, "hand card art is 4x");
            Assert.AreEqual(96f, ctrl.Preview.Face.ArtImage.rectTransform.rect.width, 0.01f, "preview art is 6x");
        }

        [UnityTest]
        public IEnumerator GameScene_ShowsAndPlaysWhatTheCardAssetsSay()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            Assert.IsNotNull(ctrl.Cards, "the scene's controller has the Card Library");
            Assert.IsTrue(UnityEditor.AssetDatabase.Contains(ctrl.Cards), "the Card Library is an asset of the project");
            yield return StartSeed7(ctrl);
            var st = ctrl.State;
            var me = st.Players[GameController.ME];

            // the cards of the running game are the library's card assets themselves, not copies
            Assert.AreEqual(ctrl.Cards.cards.Count, st.Cards.Count);
            foreach (var card in st.Cards.All)
            {
                Assert.IsTrue(ctrl.Cards.cards.Contains(card), card.cardName + " is not one of the library's cards");
                Assert.IsTrue(UnityEditor.AssetDatabase.Contains(card), card.cardName + " is a card asset");
            }

            // what is on screen is what the assets say: hand cards...
            ctrl.DecksMe.Deck.Button.onClick.Invoke();
            Assert.AreEqual(Phase.Act, st.Phase);
            // the item shop deals no item: one put into the hand by hand, as the prototype's rule (Rules.ItemShop false) deals it
            me.Hand.Add(new CardInstance(st.NextIid++, CardDatabase.Pie));
            ctrl.Render();
            var views = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false);
            Assert.AreEqual(me.Hand.Count, views.Length);
            bool sawFreeCard = false;
            for (int i = 0; i < views.Length; i++)
            {
                var def = st.Cards[me.Hand[i].Cid];
                Assert.AreEqual(def.cardName, views[i].NameText.text);
                // the still picture of the asset, or the frame of its sprite sheet at this moment
                Assert.AreSame(CardArt.SpriteNow(def), views[i].ArtImage.sprite, def.cardName + ": the hand card shows the asset's picture");
                Assert.AreEqual(def.StillArt != null, views[i].ArtImage.enabled);
                Assert.AreEqual(def.HasCost ? def.Cost.ToString() : "", views[i].CostText.text, def.cardName + ": Item and Field cards show no cost");
                Assert.AreEqual(def.HasCost, views[i].CostRoot.activeSelf, def.cardName + ": the cost plate is there only for a card with a cost");
                // the plate stands beside the picture, never on it
                var costCorners = new Vector3[4]; var artCorners = new Vector3[4];
                ((RectTransform)views[i].CostRoot.transform).GetWorldCorners(costCorners);
                views[i].ArtImage.rectTransform.GetWorldCorners(artCorners);
                Assert.LessOrEqual(costCorners[2].x, artCorners[0].x + 0.01f, def.cardName + ": the cost plate ends left of the art");
                sawFreeCard |= !def.HasCost;
            }
            Assert.IsTrue(sawFreeCard, "an item has no Determination cost");
            // ...the field card, the Souls (no card: the picture of their colour in the Soul Library), the boss blocks
            Assert.AreSame(CardArt.SpriteNow(st.Cards[st.FieldCard.Cid]), ctrl.Field.ArtImage.sprite, "field card art");
            var soul = st.SoulOf(GameController.ME);
            var soulCell = ctrl.Board.Cell(soul.Row, soul.Col);
            var botSoul = st.SoulOf(GameController.BOT_IDX);
            var botSoulCell = ctrl.Board.Cell(botSoul.Row, botSoul.Col);
            var library = ctrl.Souls;
            Assert.IsNotNull(library, "the scene's controller has the Soul Library");
            Assert.AreEqual(0, library.WithoutArt().Count, "the Soul Library has a picture for each of the five Souls");
            var soulArt = library.ArtOf(SoulColor.Red);
            Assert.AreSame(soulArt, soulCell.ArtImage.sprite, "my Soul's cell shows the red Soul's picture of the Soul Library");
            Assert.AreSame(soulArt, botSoulCell.ArtImage.sprite, "so does the bot's (red as well in this game)");
            Assert.AreSame(soulArt, ctrl.SoulBar.ArtImage.sprite, "and the Soul bar");
            Assert.IsTrue(soulCell.ArtImage.enabled);
            Assert.IsFalse(ctrl.WarnAboutEmptyPictures(), "with every picture set nothing is said");
            // another library is what every Soul shows (the asset itself is left alone); no picture leaves the HP alone
            var otherArt = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            var other = ScriptableObject.CreateInstance<SoulLibrary>();
            other.name = "Test Souls";
            try
            {
                other.SetArt(SoulColor.Red, otherArt);
                ctrl.Souls = other;
                ctrl.Render();
                Assert.AreSame(otherArt, soulCell.ArtImage.sprite, "the picture of another library reaches my Soul's cell");
                Assert.AreSame(otherArt, botSoulCell.ArtImage.sprite, "and the bot's");
                Assert.AreSame(otherArt, ctrl.SoulBar.ArtImage.sprite, "and the Soul bar");
                ctrl.Preview.ShowSoul(soul, ctrl.SoulArtOf(soul.SoulColor));
                Assert.AreSame(otherArt, ctrl.Preview.Face.ArtImage.sprite, "and the Soul's card in the preview");
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("the Soul Library \"Test Souls\" has no picture for: yellow, purple, green, cyan"));
                Assert.IsTrue(ctrl.WarnAboutEmptyPictures(), "colours without a picture are said once, as a warning");

                other.SetArt(SoulColor.Red, null);
                ctrl.Render();
                Assert.IsFalse(soulCell.ArtImage.enabled, "no picture: the Soul's cell shows none");
                Assert.IsFalse(botSoulCell.ArtImage.enabled);
                Assert.IsFalse(ctrl.SoulBar.ArtImage.enabled);
                Assert.AreEqual(soul.Hp.ToString(), soulCell.HpText.text, "but still its HP");
                ctrl.Preview.ShowSoul(soul, ctrl.SoulArtOf(soul.SoulColor));
                Assert.IsFalse(ctrl.Preview.Face.ArtImage.enabled, "and its card in the preview no picture either");

                ctrl.Souls = null;
                ctrl.Render();
                Assert.IsFalse(soulCell.ArtImage.enabled, "no library at all: the game still runs, without Soul pictures");
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("\"Souls\" is empty"));
                Assert.IsTrue(ctrl.WarnAboutEmptyPictures(), "an empty Souls field is said as a warning");
            }
            finally
            {
                ctrl.Souls = library;
                Object.Destroy(otherArt);
                Object.Destroy(other);
                ctrl.Render();
            }
            Assert.AreSame(soulArt, soulCell.ArtImage.sprite);
            var bossCard = st.Cards[me.Boss.Inst.Cid];
            Assert.AreEqual(bossCard.StillArt != null, ctrl.DecksMe.Boss.ArtImage.gameObject.activeSelf, "my own boss is known to me: its art is shown");
            Assert.AreSame(CardArt.SpriteNow(bossCard), ctrl.DecksMe.Boss.ArtImage.sprite);
            Assert.IsFalse(ctrl.DecksBot.Boss.ArtImage.gameObject.activeSelf, "the bot's face-down boss shows no art");
            Assert.IsTrue(ctrl.DecksBot.Boss.IconText.gameObject.activeSelf);

            // change a card asset the way the Inspector would: the game shows and plays the new values
            CardInstance inst = null;
            foreach (var h in me.Hand)
                if (st.Cards[h.Cid].cardType == CardType.Monster) { inst = h; break; }
            Assert.IsNotNull(inst, "seed 7 deals a monster");
            var monster = st.Cards[inst.Cid];
            string oldName = monster.cardName, oldDescription = monster.cardDescription;
            int oldAtk = monster.atk, oldHp = monster.hp;
            try
            {
                monster.cardName = "Edited In Test";
                monster.cardDescription = "คำอธิบายสำหรับทดสอบ";
                monster.atk = oldAtk + 3;
                monster.hp = oldHp + 4;
                me.D = Mathf.Max(me.D, monster.Cost);
                ctrl.Render();
                Assert.AreEqual("Edited In Test", views[me.Hand.IndexOf(inst)].NameText.text, "the hand card follows the asset");

                ctrl.OnHandCard(inst, monster, true);
                Assert.AreEqual("Edited In Test", ctrl.Preview.ShownName);
                Assert.AreSame(CardArt.SpriteNow(monster), ctrl.Preview.Face.ArtImage.sprite, "the preview shows the asset's picture");
                Assert.AreEqual("⚔ " + (oldAtk + 3), ctrl.Preview.Face.AtkText.text);
                Assert.IsTrue(ctrl.Preview.Face.DescriptionText.gameObject.activeSelf, "a card with a description shows it");
                Assert.AreEqual("คำอธิบายสำหรับทดสอบ", ctrl.Preview.Face.DescriptionText.text);

                var free = GameEngine.PlaceCells(st, GameController.ME);
                ctrl.OnCell(free[0].r, free[0].c);
                var unit = st.UnitAt(free[0].r, free[0].c);
                Assert.IsNotNull(unit, "the monster was summoned");
                Assert.AreEqual(oldAtk + 3, unit.Atk, "the unit has the ATK of the asset");
                Assert.AreEqual(oldHp + 4, unit.Hp, "the unit has the HP of the asset");
                var cell = ctrl.Board.Cell(unit.Row, unit.Col);
                // the tile shows the picture and the numbers; the name is in the card preview
                Assert.AreSame(CardArt.SpriteNow(monster), cell.ArtImage.sprite, "the unit tile shows the asset's picture");
                Assert.AreEqual("⚔" + (oldAtk + 3), cell.AtkText.text, "the unit tile shows the ATK of the asset");
                Assert.AreEqual("♥" + (oldHp + 4), cell.HpText.text, "the unit tile shows the HP of the asset");
                ctrl.OnCell(unit.Row, unit.Col);
                Assert.AreEqual("Edited In Test", ctrl.Preview.ShownName, "selecting the unit shows its name in the preview");

                monster.cardDescription = "";
                ctrl.Preview.ShowCard(monster);
                Assert.IsFalse(ctrl.Preview.Face.DescriptionText.gameObject.activeSelf, "no description, no empty line");
            }
            finally
            {
                // the asset object lives on after the test: leave it as it was
                monster.cardName = oldName; monster.cardDescription = oldDescription;
                monster.atk = oldAtk; monster.hp = oldHp;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_AUsedCardIsOnShowBeforeItTakesEffect()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            var show = ctrl.PlayedCard;
            Assert.IsNotNull(show, "the scene has the view for a used card");

            // ---- the bot's card: seed 7 lets the bot start, and the first thing it does is summon ----
            ctrl.Seed = 7;
            ctrl.BotDelay = 0.01f;
            ctrl.Feel.BotCardShowTime = 3f;   // long enough to be looked at over several frames
            ctrl.NewGame();
            var st = ctrl.State;
            var bot = st.Players[GameController.BOT_IDX];
            int botHand = bot.Hand.Count, botD = bot.D, units = st.Units.Count;
            float timeout = 5f;
            while (st.Pending == null && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(st.Pending, "the bot announced a card");
            var pending = st.Pending;
            var botCard = st.Cards[pending.Inst.Cid];
            Assert.AreEqual(GameController.BOT_IDX, pending.Player);
            Assert.AreEqual(ActionType.Summon, pending.Action.Type, "seed 7: the bot's first action is a summon");
            int r = pending.Action.R, c = pending.Action.C;
            var bar = show.TimeBar.rectTransform;
            float first = bar.rect.width;

            // the card is on show: who used it, in that side's colour, and the card itself
            Assert.IsTrue(show.IsShowing, "the bot's card is on show");
            Assert.AreEqual(botCard.cardName, show.ShownName);
            StringAssert.StartsWith("บอท", show.TitleText.text);
            AssertColour(UiTheme.Bot, show.TitleText.color, "title of the bot's card");
            AssertColour(UiTheme.Bot, show.Border.color, "frame around the bot's card");
            // it has left the hand and is paid for...
            Assert.AreEqual(botHand - 1, bot.Hand.Count);
            Assert.AreEqual(botD - botCard.Cost, bot.D);
            StringAssert.Contains("มือ " + (botHand - 1) + " ใบ", ctrl.TopBar.BotText.text);
            // ...but has had no effect yet: the cell it will land on is empty and marked
            Assert.AreEqual(units, st.Units.Count, "no unit yet");
            Assert.IsNull(st.UnitAt(r, c));
            Assert.IsFalse(ctrl.Board.Cell(r, c).UnitRoot.activeSelf, "the cell is still drawn empty");
            var marks = ctrl.ComputeHighlights();
            Assert.AreEqual(1, marks.Place.Count, "only the cell the card lands on is marked");
            Assert.IsTrue(marks.Place.Contains(Highlights.Key(r, c)));
            StringAssert.Contains(botCard.cardName, ctrl.HintText.text, "the hint names the card");
            StringAssert.Contains(GameEngine.CellName(r, c), ctrl.HintText.text, "and where it lands");
            Assert.IsFalse(ctrl.IsMyTurn);

            // it lies in front of the card preview, and of the open log as well
            Canvas.ForceUpdateCanvases();
            var previewRect = WorldRect(ctrl.Preview);
            var showRect = WorldRect(show);
            Assert.IsTrue(showRect.xMin <= previewRect.xMin && showRect.xMax >= previewRect.xMax
                && showRect.yMin <= previewRect.yMin && showRect.yMax >= previewRect.yMax, "the card on show covers the card preview");
            Assert.IsFalse(showRect.Overlaps(WorldRect(ctrl.HintText)), "the hint stays readable");
            Assert.IsFalse(showRect.Overlaps(WorldRect(ctrl.Log.ToggleButton)), "the LOG button stays free");
            Assert.IsFalse(showRect.Overlaps(WorldRect(ctrl.Board)), "the board stays free");
            var hit = HitAt(ctrl.Preview.transform, previewRect.center);
            Assert.IsTrue(hit != null && hit.transform.IsChildOf(show.transform), "the card on show is in front of the preview");
            ctrl.Log.SetOpen(true, true);
            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.IsNotNull(st.Pending, "the card is still on show a frame later");
            hit = HitAt(ctrl.Preview.transform, previewRect.center);
            Assert.IsTrue(hit != null && hit.transform.IsChildOf(show.transform), "the card on show is in front of the open log");
            ctrl.Log.SetOpen(false, true);

            // the time bar runs out in whole steps while the card waits
            float track = ((RectTransform)bar.parent).rect.width;
            bool shorter = false;
            timeout = 5f;
            while (st.Pending != null && timeout > 0f)
            {
                float w = bar.rect.width;
                Assert.LessOrEqual(w, track + 0.01f);
                Assert.AreEqual(0f, Mathf.Repeat(w + 0.01f, show.TimeBarStep), 0.02f, "the bar is " + w + " wide: not a whole step");
                shorter |= w < first - 0.01f;
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(shorter, "the time bar got shorter");

            // time is up: the card takes effect and leaves the show
            Assert.IsNull(st.Pending, "the card resolved by itself");
            Assert.IsFalse(show.IsShowing);
            var summoned = st.UnitAt(r, c);
            Assert.IsNotNull(summoned, "the bot's monster is on the board now");
            Assert.AreEqual(GameController.BOT_IDX, summoned.Owner);
            Assert.IsTrue(ctrl.Board.Cell(r, c).UnitRoot.activeSelf);

            ctrl.Feel.BotCardShowTime = 0f;
            timeout = 5f;
            while ((ctrl.BotBusy || st.Current == GameController.BOT_IDX) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(ctrl.IsMyTurn);

            // ---- the player's own card ----
            var me = st.Players[GameController.ME];
            ctrl.Feel.MyCardShowTime = 1f;
            ctrl.DecksMe.Deck.Button.onClick.Invoke();
            Assert.AreEqual(Phase.Act, st.Phase);
            CardInstance monster = null;
            foreach (var inst in me.Hand)
                if (st.Cards[inst.Cid].cardType == CardType.Monster) { monster = inst; break; }
            Assert.IsNotNull(monster, "seed 7 deals a monster");
            var monsterCard = st.Cards[monster.Cid];
            int myD = me.D, myHand = me.Hand.Count;
            ctrl.OnHandCard(monster, monsterCard, true);
            var free = GameEngine.PlaceCells(st, GameController.ME);
            ctrl.OnCell(free[0].r, free[0].c);
            Assert.IsNotNull(st.Pending, "my summon is announced, not done");
            Assert.AreEqual(GameController.ME, st.Pending.Player);
            Assert.IsTrue(show.IsShowing);
            Assert.AreEqual(monsterCard.cardName, show.ShownName);
            StringAssert.StartsWith("คุณ", show.TitleText.text);
            AssertColour(UiTheme.Me, show.TitleText.color, "title of my card");
            Assert.IsNull(me.FindInHand(monster.Iid), "the card has left my hand");
            Assert.AreEqual(myHand - 1, ctrl.Hand.Content.GetComponentsInChildren<CardView>(false).Length, "and the hand on screen");
            Assert.AreEqual(myD - monsterCard.Cost, me.D);
            StringAssert.StartsWith("D " + me.D + "/", ctrl.TurnPanel.DText.text);
            Assert.IsNull(st.UnitAt(free[0].r, free[0].c), "no unit yet");
            Assert.IsTrue(ctrl.Sel.IsNone);
            Assert.IsTrue(ctrl.IsMyTurn, "it stays my turn while my card is on show");
            marks = ctrl.ComputeHighlights();
            Assert.AreEqual(1, marks.Place.Count);
            Assert.IsTrue(marks.Place.Contains(Highlights.Key(free[0].r, free[0].c)));
            timeout = 5f;
            while (st.Pending != null && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsNull(st.Pending, "my card resolved by itself");
            Assert.IsFalse(show.IsShowing);
            Assert.IsNotNull(st.UnitAt(free[0].r, free[0].c), "my monster is on the board");

            // a card with a target: the target is marked while the card is on show, and (with Queue
            // During Show off) my next click does not wait for the show to end
            var act = new CardInstance(9001, CardDatabase.JustActing);
            var actCard = st.Cards[act.Cid];
            Assert.AreEqual(EffectKind.Damage, actCard.effectKind);
            me.Hand.Insert(0, act);
            me.D = actCard.Cost;
            ctrl.Render();
            var botSoul = st.SoulOf(GameController.BOT_IDX);
            int soulHp = botSoul.Hp;
            ctrl.Feel.MyCardShowTime = 5f;   // the show outlasts the checks below; the click on the phase button ends it
            ctrl.OnHandCard(act, actCard, true);
            Assert.AreEqual(SelectionKind.Hand, ctrl.Sel.Kind, "a card that needs a target is selected first");
            marks = ctrl.ComputeHighlights();
            Assert.IsTrue(marks.Choosing, "choosing the card's target");
            Assert.IsTrue(marks.Target.Contains(Highlights.Key(botSoul.Row, botSoul.Col)), "the bot's Soul can be hit");
            var soulCell = ctrl.Board.Cell(botSoul.Row, botSoul.Col);
            Assert.IsTrue(soulCell.IsChoice, "the bot's Soul is a choice");
            AssertColour(ctrl.Feel.ChoiceFrame, soulCell.Highlight.Top.color, "with the yellow frame");
            Assert.IsFalse(soulCell.IsBlinking, "no blink while the pointer is not on it");
            CellView emptyCell = null;
            for (int er = 0; er < GameState.Rows && emptyCell == null; er++)
                for (int ec = 0; ec < GameState.Cols && emptyCell == null; ec++)
                    if (st.Board[er, ec] == 0) emptyCell = ctrl.Board.Cell(er, ec);
            Assert.IsNotNull(emptyCell);
            Assert.IsTrue(emptyCell.Highlight.gameObject.activeSelf, "an empty cell cannot be chosen: framed");
            AssertColour(ctrl.Feel.NoChoiceFrame, emptyCell.Highlight.Top.color, "in faint grey");
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(soulCell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            timeout = 2f;
            while (!soulCell.IsBlinking && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(soulCell.IsBlinking, "the target under the pointer blinks");
            int blinkingCells = 0;
            foreach (var view in ctrl.Board.GetComponentsInChildren<CellView>()) if (view.IsBlinking) blinkingCells++;
            Assert.AreEqual(1, blinkingCells, "and no other cell");
            ctrl.OnCell(botSoul.Row, botSoul.Col);
            Assert.IsNotNull(st.Pending, "my card is announced");
            Assert.AreEqual(ActionType.Play, st.Pending.Action.Type);
            Assert.AreEqual(actCard.cardName, show.ShownName);
            Assert.AreEqual(soulHp, botSoul.Hp, "no damage yet");
            marks = ctrl.ComputeHighlights();
            Assert.AreEqual(0, marks.Place.Count);
            Assert.AreEqual(0, marks.Target.Count, "nothing to choose while the card is on show");
            Assert.IsFalse(marks.Choosing, "no grey frames while the card is on show");
            Assert.AreEqual(Highlights.Key(botSoul.Row, botSoul.Col), marks.Aim, "only the target is marked");
            Assert.IsFalse(soulCell.IsChoice, "the target of the card on show is no choice");
            AssertColour(ctrl.Feel.ChoiceFrame, soulCell.Highlight.Top.color, "it keeps the yellow frame");
            Assert.IsFalse(emptyCell.Highlight.gameObject.activeSelf, "the grey frames are gone");
            timeout = ctrl.Feel.BlinkFadeOut + 0.5f;
            while (soulCell.IsBlinking && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsFalse(soulCell.IsBlinking, "the white fades out although the pointer is still on it");
            Assert.IsNotNull(st.Pending, "the card is still on show");
            ExecuteEvents.Execute(soulCell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            StringAssert.Contains("เป้าหมาย", ctrl.HintText.text);
            StringAssert.Contains("Soul", ctrl.HintText.text);
            ctrl.HintText.ForceMeshUpdate();
            Assert.LessOrEqual(ctrl.HintText.textInfo.lineCount, 4, "the hint of a card on show fits its box");
            Assert.LessOrEqual(ctrl.HintText.preferredHeight, ctrl.HintText.rectTransform.rect.height + 0.5f);
            Assert.AreEqual(Phase.Act, st.Phase);
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.IsNotNull(st.Pending, "with Queue During Show on (the default) the click does not cut the show short");
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(1, ctrl.Queued.Count, "the click went into the queue");
            Assert.AreEqual(ActionType.EndAct, ctrl.Queued[0].Type);
            ctrl.Feel.QueueDuringShow = false;   // turned off: what waits in the queue is dropped, and the next click ends the show
            ctrl.TurnPanel.PhaseButton.onClick.Invoke();
            Assert.IsNull(st.Pending, "the click ended the show: the card took effect first");
            Assert.IsFalse(show.IsShowing);
            Assert.AreEqual(soulHp - actCard.effectAmount - GameEngine.FieldBonus(st), botSoul.Hp, "the damage was dealt");
            Assert.AreEqual(Phase.Fight, st.Phase, "and the click itself was carried out");
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_DBarHoldsTheMostDThereIs()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            yield return StartSeed7(ctrl);
            var st = ctrl.State;
            int cap = st.Rules.MaxDCap;
            Assert.AreEqual(10, cap, "the game in the scene plays with at most 10 D");
            foreach (var p in st.Players) { p.MaxD = cap; p.D = cap; }
            ctrl.Render();
            Canvas.ForceUpdateCanvases();

            var panel = ctrl.TurnPanel;
            Assert.AreEqual("D 10/10", panel.DText.text);
            var pips = panel.PipsText;
            pips.ForceMeshUpdate();
            Assert.AreEqual(cap, pips.textInfo.characterCount, "one pip for each D");
            Assert.AreEqual(1, pips.textInfo.lineCount, "the pips stay on one line");
            Assert.LessOrEqual(pips.preferredWidth, pips.rectTransform.rect.width + 0.01f, "ten pips fit the D bar");
            var barRect = WorldRect(pips.transform.parent);
            var pipsRect = WorldRect(pips);
            Assert.IsTrue(pipsRect.xMin >= barRect.xMin - 0.01f && pipsRect.xMax <= barRect.xMax + 0.01f, "the pips stay inside the D bar");

            var botText = ctrl.TopBar.BotText;
            StringAssert.Contains("D 10/10", botText.text);
            botText.ForceMeshUpdate();
            Assert.AreEqual(1, botText.textInfo.lineCount);
            Assert.LessOrEqual(botText.preferredWidth, botText.rectTransform.rect.width + 0.01f, "the bot's pill holds D 10/10");

            // half spent: five lit, five dark, still ten
            st.Players[GameController.ME].D = 5;
            ctrl.Render();
            Assert.AreEqual("D 5/10", panel.DText.text);
            pips.ForceMeshUpdate();
            Assert.AreEqual(cap, pips.textInfo.characterCount);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_LogDrawerOpensAndSlidesShut()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            var log = ctrl.Log;
            Assert.IsFalse(log.IsOpen);

            log.ToggleButton.onClick.Invoke();
            Assert.IsTrue(log.IsOpen, "the LOG button opens the drawer");
            Assert.IsTrue(log.Panel.gameObject.activeSelf);
            Assert.IsNotEmpty(log.Text.text, "the log has the lines of the game so far");
            yield return new WaitForSecondsRealtime(log.SlideDuration + 0.2f);
            Vector2 open = log.Panel.anchoredPosition;

            log.CloseButton.onClick.Invoke();
            Assert.IsFalse(log.IsOpen, "the drawer's own button closes it");
            yield return new WaitForSecondsRealtime(log.SlideDuration + 0.2f);
            Assert.IsFalse(log.Panel.gameObject.activeSelf, "closed, the drawer is gone");

            log.ToggleButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(log.SlideDuration + 0.2f);
            Assert.IsTrue(log.Panel.gameObject.activeSelf);
            Assert.Less(Vector2.Distance(open, log.Panel.anchoredPosition), 0.01f, "it slides back to the same place");
            log.ToggleButton.onClick.Invoke();
            Assert.IsFalse(log.IsOpen, "the LOG button also closes it");
        }

        [UnityTest]
        public IEnumerator GameScene_PointerOnACardShowsTooltipAndPreview()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl);
            var tooltip = TooltipView.Current;
            Assert.IsNotNull(tooltip);
            var pointer = new PointerEventData(EventSystem.current);

            // field deck: how many cards lie face down (which ones they are is shown by a click: ZoneSceneTests)
            var deck = ctrl.Field.DeckTooltip.gameObject;
            ExecuteEvents.Execute(deck, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.IsFalse(tooltip.IsVisible, "the tooltip waits for the pointer to rest");
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            Assert.IsTrue(tooltip.IsVisible, "holding the pointer on the field deck opens the tooltip");
            StringAssert.Contains("Field deck", tooltip.Text.text);
            StringAssert.Contains(ctrl.State.FieldDeck.Count + " ใบ", tooltip.Text.text);
            StringAssert.Contains("<color=#", tooltip.Text.text, "the pixel font has one weight: what the text marks as bold is shown in colour");
            ExecuteEvents.Execute(deck, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(tooltip.IsVisible, "leaving closes it");

            // the game title on the top bar: what used to be the subtitle is its tooltip
            var title = ctrl.TopBar.GetComponentInChildren<TooltipTrigger>(true);
            Assert.IsNotNull(title, "the title has a tooltip");
            Assert.IsTrue(title.GetComponent<Graphic>().raycastTarget, "the pointer must be able to rest on the title");
            ExecuteEvents.Execute(title.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            Assert.IsTrue(tooltip.IsVisible, "holding the pointer on the title opens its tooltip");
            StringAssert.Contains("Unity port", tooltip.Text.text);
            ExecuteEvents.Execute(title.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(tooltip.IsVisible);

            // current field card: tooltip with its rules, and the card preview
            var fieldCard = ctrl.State.Cards[ctrl.State.FieldCard.Cid];
            var field = ctrl.Field.CardTooltip.gameObject;
            ExecuteEvents.Execute(field, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(fieldCard.cardName, ctrl.Preview.ShownName, "the field card is previewed while pointed at");
            Assert.IsFalse(ctrl.Preview.Face.StatsRoot.activeSelf, "a field card has no ATK / HP");
            yield return new WaitForSecondsRealtime(tooltip.Delay + 0.2f);
            Assert.IsTrue(tooltip.IsVisible);
            StringAssert.Contains(fieldCard.cardName, tooltip.Text.text);
            ExecuteEvents.Execute(field, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(tooltip.IsVisible);
            Assert.IsFalse(ctrl.Preview.IsShowing, "the preview empties when the pointer leaves");

            // a card in the hand
            var hand = ctrl.State.Players[GameController.ME].Hand;
            var view = ctrl.Hand.Content.GetComponentInChildren<CardView>(false);
            ExecuteEvents.Execute(view.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(hand[0], ctrl.Hand.HoveredCard);
            Assert.AreEqual(ctrl.State.Cards[hand[0].Cid].cardName, ctrl.Preview.ShownName, "a hand card is previewed while pointed at");
            ExecuteEvents.Execute(view.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(ctrl.Preview.IsShowing);

            // a unit on the board
            var soul = ctrl.State.SoulOf(GameController.BOT_IDX);
            var cell = ctrl.Board.Cell(soul.Row, soul.Col);
            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(SoulDefinition.Get(SoulColor.Red).Name, ctrl.Preview.ShownName, "a unit on the board is previewed while pointed at");
            ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(ctrl.Preview.IsShowing);

            // my own face-down boss is known to me, the bot's is not
            ExecuteEvents.Execute(ctrl.DecksMe.Boss.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            var myBoss = ctrl.State.Cards[ctrl.State.Players[GameController.ME].Boss.Inst.Cid];
            Assert.AreEqual(myBoss.cardName, ctrl.Preview.ShownName);
            ExecuteEvents.Execute(ctrl.DecksMe.Boss.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(ctrl.DecksBot.Boss.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.IsFalse(ctrl.Preview.IsShowing, "the bot's face-down boss is not revealed by pointing at it");
            ExecuteEvents.Execute(ctrl.DecksBot.Boss.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        }

        /// <summary>A complete deck of the given cards: 30 x main, 3 x field, the boss (no items: they are bought in the shop).</summary>
        private static SavedDeck WholeDeck(string name, float main, float field, float boss)
        {
            var deck = SavedDeck.CreateNew(name);
            deck.main.Add(new DeckEntry(main, DeckList.MainSize));
            deck.field.Add(new DeckEntry(field, DeckList.FieldSize));
            deck.boss.Add(new DeckEntry(boss, DeckList.BossSize));
            return deck;
        }

        private static Dictionary<float, int> CardsOf(PlayerState p)
        {
            var counts = new Dictionary<float, int>();
            foreach (var pile in new[] { p.Deck, p.ItemDeck, p.Bag, p.Hand })
                foreach (var inst in pile) counts[inst.Cid] = (counts.TryGetValue(inst.Cid, out int n) ? n : 0) + 1;
            return counts;
        }

        [UnityTest]
        public IEnumerator ChosenDeck_IsPlayedByThePlayer_TheBotKeepsTheStarterDeck()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(ctrl.DeckBuilderScene),
                "the deck builder scene \"" + ctrl.DeckBuilderScene + "\" is in the scene list, so the \"เด็ค\" button can open it");
            try
            {
                // the deck picked in the deck builder
                DeckChoice.Chosen = WholeDeck("ทดสอบ", CardDatabase.JustActing, CardDatabase.Blank, CardDatabase.BiggerAnnoyingDog);
                ctrl.Seed = 3;
                ctrl.NewGame();
                var me = CardsOf(ctrl.State.Players[GameController.ME]);
                Assert.AreEqual(1, me.Count, "only the cards of the chosen deck: " + string.Join(", ", me.Keys));
                Assert.AreEqual(DeckList.MainSize, me[CardDatabase.JustActing]);
                var bot = CardsOf(ctrl.State.Players[GameController.BOT_IDX]);
                Assert.AreEqual(18, bot[CardDatabase.AnnoyingDog], "the bot plays the starter deck");
                Assert.IsFalse(bot.ContainsKey(CardDatabase.DogBone) || bot.ContainsKey(CardDatabase.Pie), "no deck brings items: they are bought in the shop");
                Assert.AreSame(ctrl.State.Decks, ctrl.State.PlayerDecks[GameController.BOT_IDX]);
                int blanks = 0;
                foreach (var inst in ctrl.State.FieldDeck) if (inst.Cid == CardDatabase.Blank) blanks++;
                if (ctrl.State.FieldCard.Cid == CardDatabase.Blank) blanks++;
                Assert.AreEqual(DeckList.FieldSize + 1, blanks, "my three Blank field cards and the bot's one");
                Assert.IsTrue(ctrl.State.Log.Exists(l => l.Msg == "เด็คของคุณ: ทดสอบ"), "the play log says which deck I play");

                // a deck that is not complete is not played: the starter deck is, and a warning says why
                DeckChoice.Chosen.main[0] = new DeckEntry(CardDatabase.JustActing, 29);
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("\"ทดสอบ\" chosen in the deck builder is not complete"));
                ctrl.NewGame();
                Assert.AreSame(ctrl.State.Decks, ctrl.State.PlayerDecks[GameController.ME]);
                Assert.IsTrue(ctrl.State.Log.Exists(l => l.Msg.Contains("ใช้เด็คเริ่มต้นแทน")));

                // none chosen: the game as it always was, no extra line in the log
                DeckChoice.Chosen = null;
                ctrl.NewGame();
                Assert.AreSame(ctrl.State.Decks, ctrl.State.PlayerDecks[GameController.ME]);
                Assert.IsFalse(ctrl.State.Log.Exists(l => l.Msg.StartsWith("เด็คของคุณ") || l.Msg.Contains("ใช้เด็คเริ่มต้นแทน")), "no deck line in the log");
            }
            finally
            {
                DeckChoice.Chosen = null;
            }
        }
#endif
    }
}
