// CardSet1SceneTests.cs — the monsters of set 1 (CARDS.md) through the Game scene's own UI:
// the scene starts on the test deck and the bot plays it, a unit shows the ATK it has right
// now (and why it is not the ATK of its card), a unit that may not attack is only moved,
// Moldessa asks in a box which effect to take, a Famous unit holds Just Acting, every card of
// set 1 fits the card boxes, and the rules dialog says all of it.
// The deck and the card boxes are tested with the card assets of the scene's Card Library; what
// the screen does is tested with the cards as they are written in code (CARDS.md), so a card
// asset can be rebalanced in the Inspector without breaking these tests.
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.PlayMode
{
    public class CardSet1SceneTests
    {
#if UNITY_EDITOR
        private const int ME = GameController.ME;
        private const int BOT = GameController.BOT_IDX;

        private Scene _scene;
        private readonly List<CardDefinition> _made = new List<CardDefinition>();

        // The tests about what the screen does play with the cards of set 1 as CARDS.md has them (written in
        // code), under Card IDs of their own: what they expect stays true when a card asset is rebalanced in
        // the Inspector. The tests about the card assets (the deck, the text that fits) use the assets.
        private const float CodeCardIds = 9000f;
        private static float T(float id) => id + CodeCardIds;

        private void AddCodeCards(GameController ctrl)
        {
            var code = CardDatabase.CreateDefault();
            var all = new List<CardDefinition>(code.All);
            _made.AddRange(all);
            foreach (float id in CardDatabase.Set1)
            {
                var card = code[id];
                card.cardId = T(id);
                ctrl.State.Cards.Add(card);
            }
        }

        /// <param name="deck">null = whatever the scene says (the test deck)</param>
        private IEnumerator LoadGameScene(StarterDeckKind? deck = StarterDeckKind.Mock)
        {
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = deck;
            DeckChoice.StarterSoul = SoulColor.Red;
            DeckChoice.BotSoul = SoulPick.Red;
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Game.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            Assert.IsTrue(_scene.isLoaded);
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl, "scene must contain a GameController");
            Assert.IsTrue(ctrl.enabled);
            ctrl.Feel.BotCardShowTime = 0f; ctrl.Feel.MyCardShowTime = 0f; ctrl.Feel.TrapShowTime = 0f;
            ctrl.BotDelay = 0.01f;
        }

        [UnityTearDown]
        public IEnumerator UnloadGameScene()
        {
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            foreach (var card in _made) if (card != null) Object.Destroy(card);
            _made.Clear();
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = null;
            DeckChoice.StarterSoul = null;
            DeckChoice.BotSoul = null;
        }

        private static GameController Controller() => Object.FindFirstObjectByType<GameController>();

        private static IEnumerator WaitForMyTurn(GameController ctrl)
        {
            float timeout = 8f;
            while (!ctrl.State.Winner.HasValue && (ctrl.BotBusy || ctrl.State.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(ctrl.State.Winner.HasValue || ctrl.State.Current == ME, "the bot's turn is over");
        }

        /// <summary>The seed-7 game in the Act phase of the player's first turn with 9 D, the bot's monsters taken off the board.</summary>
        private IEnumerator StartMyTurn(GameController ctrl)
        {
            ctrl.Seed = 7;
            ctrl.NewGame();
            yield return WaitForMyTurn(ctrl);
            var st = ctrl.State;
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
            Assert.AreEqual(Phase.Act, st.Phase);
            st.Players[ME].MaxD = 9; st.Players[ME].D = 9;
            // only the two Souls: what stands where is what the test puts there
            foreach (var u in new List<Unit>(st.Units.Values))
                if (!u.IsSoul) { st.Board[u.Row, u.Col] = 0; st.Units.Remove(u.Uid); }
            AddCodeCards(ctrl);
            ctrl.Render();
        }

        private static CardInstance Give(GameController ctrl, float cid, int player = ME)
        {
            var st = ctrl.State;
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Hand.Add(inst);
            ctrl.Render();
            return inst;
        }

        private static Unit Put(GameController ctrl, float cid, int owner, int r, int c)
        {
            var st = ctrl.State;
            var card = st.Cards[cid];
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = UnitKind.Monster, Row = r, Col = c, Cid = cid, Iid = st.NextIid++,
                Name = card.cardName, Atk = card.atk, Hp = card.hp, MaxHp = card.hp, SummonedTurn = 0, Keywords = card.Keywords,
            };
            st.Units[u.Uid] = u;
            st.Board[r, c] = u.Uid;
            ctrl.Render();
            return u;
        }

        private static int Key(Unit u) => Highlights.Key(u.Row, u.Col);

        private static void AssertHintFits(GameController ctrl, string what)
        {
            var hint = ctrl.HintText;
            hint.ForceMeshUpdate();
            Assert.LessOrEqual(hint.textInfo.lineCount, 4, what + ": lines of \"" + hint.text + "\"");
            Assert.LessOrEqual(hint.preferredHeight, hint.rectTransform.rect.height + 0.5f, what + ": the hint fits its box");
        }

        private static int LinesOf(TextMeshProUGUI text)
        {
            if (!text.gameObject.activeInHierarchy) return 0;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)text.transform.parent);
            text.ForceMeshUpdate();
            return text.textInfo.lineCount;
        }

        private static bool FitsItsBox(CardFaceView face)
        {
            var texts = (RectTransform)face.RulesText.transform.parent;
            var viewport = (RectTransform)texts.parent;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(texts);
            return texts.rect.height <= viewport.rect.height + 0.5f;
        }

        private static void AssertSameColor(Color expected, Color actual, string what)
        {
            Assert.IsTrue(Mathf.Abs(expected.r - actual.r) < 0.01f && Mathf.Abs(expected.g - actual.g) < 0.01f && Mathf.Abs(expected.b - actual.b) < 0.01f,
                what + ": expected " + ColorUtility.ToHtmlStringRGB(expected) + ", was " + ColorUtility.ToHtmlStringRGB(actual));
        }

        [UnityTest]
        public IEnumerator Scene_StartsOnTheTestDeck_AndTheBotPlaysIt()
        {
            yield return LoadGameScene(null);
            var ctrl = Controller();
            Assert.AreEqual(StarterDeckKind.Test1, ctrl.StarterDeck, "the Starter Deck of the scene's Game Controller");
            Assert.AreEqual(StarterDeckKind.Test1, ctrl.StarterDeckNow);
            Assert.AreEqual(0, ctrl.Cards.FindProblems(DeckList.CreateTest1()).Count, "the Card Library has every card of the test deck");
            ctrl.Seed = 7;
            ctrl.NewGame();
            var st = ctrl.State;
            Assert.AreEqual(13, st.Decks.main.Count, "the test deck: 11 monsters of set 1, Annoying Dog, Just Acting");
            foreach (var p in st.Players)
            {
                var names = new HashSet<string>();
                foreach (var c in p.Deck) names.Add(st.Cards[c.Cid].cardName);
                foreach (var c in p.Hand) names.Add(st.Cards[c.Cid].cardName);
                foreach (float id in CardDatabase.Set1) Assert.IsTrue(names.Contains(st.Cards[id].cardName), p.Name + " has " + st.Cards[id].cardName);
            }

            // ten turns of mine that only draw and pass: the bot summons, attacks and uses cards of set 1 on its own
            int turns = 0;
            for (; turns < 10; turns++)
            {
                yield return WaitForMyTurn(ctrl);
                if (st.Winner.HasValue) break;
                if (st.Phase == Phase.Draw) Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
                if (st.Phase == Phase.Act) Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
                if (st.Phase == Phase.Fight) Assert.IsTrue(ctrl.DoAction(GameAction.EndTurn()));
                yield return null;
            }
            yield return WaitForMyTurn(ctrl);
            int botSummons = 0;
            foreach (var l in st.Log) if (l.Kind == LogKind.Summon && l.Msg.Contains(st.Players[BOT].Name)) botSummons++;
            Debug.Log("test deck in the scene: " + turns + " turns of mine, turn " + st.TurnNumber + ", the bot summoned " + botSummons + " time(s), winner "
                + (st.Winner.HasValue ? st.Winner.Value.ToString() : "-"));
            Assert.Greater(botSummons, 2, "the bot summons monsters of the test deck");
            Assert.IsTrue(st.Winner.HasValue || st.TurnNumber >= 20);
        }

        [UnityTest]
        public IEnumerator Unit_ShowsTheAtkItHasRightNow()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            Assert.AreEqual(Phase.Fight, st.Phase);

            // Whimsun alone: 0, in red (below the ATK of its card); the card preview says from what to what
            var whim = Put(ctrl, T(CardDatabase.Whimsun), ME, 3, 0);
            var cell = ctrl.Board.Cell(3, 0);
            Assert.AreEqual("⚔0", cell.AtkText.text);
            AssertSameColor(UiTheme.AtkColor(0, 2), cell.AtkText.color, "Whimsun alone");
            AssertSameColor(UiTheme.Soul, cell.AtkText.color, "below its card: red");
            ctrl.OnCell(3, 0);
            var face = ctrl.Preview.Face;
            Assert.AreEqual("Whimsun", ctrl.Preview.ShownName);
            StringAssert.Contains("ATK 2 → 0", face.RulesText.text);
            Assert.AreEqual("⚔ 0", face.AtkText.text);
            AssertSameColor(UiTheme.Soul, face.AtkText.color, "the preview's ATK");
            Assert.IsTrue(FitsItsBox(face), "Whimsun with the line about its ATK fits the preview");
            ctrl.OnCell(3, 0);   // let go of it

            // a friend arrives: the ATK of its card again, in the usual colour, and nothing to say
            var frog = Put(ctrl, T(CardDatabase.Froggit), ME, 5, 4);
            Assert.AreEqual("⚔2", cell.AtkText.text);
            AssertSameColor(UiTheme.Warn, cell.AtkText.color, "as on its card");
            Assert.AreEqual("⚔1", ctrl.Board.Cell(5, 4).AtkText.text);
            ctrl.OnCell(3, 0);
            Assert.IsFalse(face.RulesText.text.Contains("→"), "nothing to say about its ATK: " + face.RulesText.text);
            ctrl.OnCell(3, 0);

            // Migosp beside them: 2, in green (above its card)
            Put(ctrl, T(CardDatabase.Migosp), ME, 3, 1);
            Assert.AreEqual("⚔2", ctrl.Board.Cell(3, 1).AtkText.text);
            AssertSameColor(UiTheme.Good, ctrl.Board.Cell(3, 1).AtkText.color, "above its card: green");
            // Loox: hurt, 3
            var loox = Put(ctrl, T(CardDatabase.Loox), ME, 3, 3);
            Assert.AreEqual("⚔1", ctrl.Board.Cell(3, 3).AtkText.text);
            loox.Hp = 1;
            ctrl.Render();
            Assert.AreEqual("⚔3", ctrl.Board.Cell(3, 3).AtkText.text);
            ctrl.OnCell(3, 3);
            StringAssert.Contains("ATK 1 → 3", face.RulesText.text);
            ctrl.OnCell(3, 3);

            // the attack deals what the cell shows
            var foe = Put(ctrl, CardDatabase.AnnoyingDog, BOT, 2, 3);
            int bonus = GameEngine.FieldBonus(st);
            ctrl.OnCell(3, 3);
            ctrl.OnCell(2, 3);
            Assert.AreEqual(5 - 3 - bonus, foe.Hp);
            // the bot's units show theirs as well
            var botWhim = Put(ctrl, T(CardDatabase.Whimsun), BOT, 0, 0);
            Assert.AreEqual("⚔2", ctrl.Board.Cell(0, 0).AtkText.text, "the bot has another monster");
            GameEngine.ApplyDamage(st, foe.Uid, 99, "test");
            ctrl.Render();
            Assert.AreEqual("⚔0", ctrl.Board.Cell(0, 0).AtkText.text);
            Assert.IsNotNull(botWhim);
            Assert.IsNotNull(frog); Assert.IsNotNull(whim);
        }

        [UnityTest]
        public IEnumerator Migospel_Alone_IsMovedButDoesNotAttack()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            var mig = Put(ctrl, T(CardDatabase.Migospel), ME, 3, 0);
            var foe = Put(ctrl, CardDatabase.AnnoyingDog, BOT, 2, 0);
            var cell = ctrl.Board.Cell(3, 0);

            // its ATK is greyed: it may not attack
            Assert.AreEqual("⚔4", cell.AtkText.text);
            AssertSameColor(UiTheme.Muted, cell.AtkText.color, "may not attack: grey");
            Assert.IsTrue(ctrl.CanStillAct(), "it can still be moved");

            // selected: the cells it can move to, no target, and the reason in the hint
            ctrl.OnCell(3, 0);
            var h = ctrl.ComputeHighlights();
            Assert.AreEqual(-1, h.AtkTarget, "no target is offered");
            Assert.Greater(h.Move.Count, 0);
            Assert.AreEqual("เลือกช่องสีเหลืองเพื่อย้าย\nโจมตีไม่ได้เมื่อไม่มีมอนสเตอร์ตัวอื่น", ctrl.HintText.text);
            AssertHintFits(ctrl, "Migospel alone");
            var face = ctrl.Preview.Face;
            StringAssert.Contains(KeywordText.CannotAttackNow, face.RulesText.text);
            AssertSameColor(UiTheme.Muted, face.AtkText.color, "the preview's ATK");
            Assert.IsTrue(FitsItsBox(face), "Migospel with the line about its attack fits the preview");

            // a click on the enemy ahead does not attack
            ctrl.OnCell(2, 0);
            Assert.AreEqual(5, foe.Hp);
            Assert.IsFalse(mig.Acted);
            Assert.AreEqual(foe.Uid, ctrl.Sel.Uid, "the click only looks at the bot's unit");
            // it moves
            ctrl.OnCell(3, 0);
            ctrl.OnCell(3, 1);
            Assert.AreEqual(1, mig.Col);
            Assert.IsTrue(mig.Acted);

            // with a friend, next turn: the usual colour, the target, the attack
            Put(ctrl, T(CardDatabase.Froggit), ME, 5, 4);
            mig.Acted = false;
            st.Board[3, 1] = 0; mig.Col = 0; st.Board[3, 0] = mig.Uid;
            ctrl.Render();
            AssertSameColor(UiTheme.Warn, cell.AtkText.color, "with a friend");
            ctrl.OnCell(3, 0);
            h = ctrl.ComputeHighlights();
            Assert.AreEqual(Key(foe), h.AtkTarget);
            ctrl.OnCell(2, 0);
            Assert.AreEqual(5 - 4 - GameEngine.FieldBonus(st), foe.Hp);
        }

        [UnityTest]
        public IEnumerator Moldessa_AsksWhichEffectToTake_InABox()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var card = st.Cards[T(CardDatabase.Moldessa)];
            var first = Give(ctrl, T(CardDatabase.Moldessa));
            var second = Give(ctrl, T(CardDatabase.Moldessa));
            var overlay = ctrl.Overlay;
            Assert.IsFalse(overlay.IsVisible);

            // the card, then the cell: the box, and nothing summoned yet
            ctrl.OnHandCard(first, card, true);
            ctrl.OnCell(3, 0);
            Assert.IsTrue(ctrl.IsChoosing);
            Assert.IsTrue(overlay.IsVisible);
            Assert.AreEqual("Show off: Moldessa", overlay.TitleText.text);
            StringAssert.Contains(GameEngine.CellName(3, 0), overlay.BodyText.text);
            Assert.AreEqual("ยกเลิก", overlay.ActionLabel.text);
            var buttons = overlay.ChoiceButtons;
            Assert.AreEqual(2, buttons.Count);
            Assert.AreEqual("ATK +2", buttons[0].GetComponentInChildren<TextMeshProUGUI>().text);
            Assert.AreEqual("HP +2", buttons[1].GetComponentInChildren<TextMeshProUGUI>().text);
            Assert.IsNull(st.UnitAt(3, 0));
            Assert.IsNotNull(me.FindInHand(first.Iid));
            Assert.AreEqual(9, me.D);
            Assert.AreEqual(KeywordText.ChooseOneHint, ctrl.HintText.text);
            AssertHintFits(ctrl, "the choice box on show");
            Assert.IsTrue(ctrl.ComputeHighlights().Picked.Contains(Highlights.Key(3, 0)), "the cell keeps its white frame under the box");

            // the three buttons stand side by side inside the box, in order, each wide enough for its label
            yield return null;
            Canvas.ForceUpdateCanvases();
            var all = new List<Button>(buttons) { overlay.ActionButton };
            var box = new Vector3[4];
            overlay.Dialog.GetWorldCorners(box);
            float right = float.NegativeInfinity;
            foreach (var b in all)
            {
                var corners = new Vector3[4];
                ((RectTransform)b.transform).GetWorldCorners(corners);
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                label.ForceMeshUpdate();
                Debug.Log("choice box: \"" + label.text + "\" " + ((RectTransform)b.transform).rect.size + " label " + label.preferredWidth);
                Assert.GreaterOrEqual(corners[0].x, box[0].x - 0.5f, label.text + ": inside the box (left)");
                Assert.LessOrEqual(corners[2].x, box[2].x + 0.5f, label.text + ": inside the box (right)");
                Assert.GreaterOrEqual(corners[0].y, box[0].y - 0.5f, label.text + ": inside the box (bottom)");
                Assert.LessOrEqual(corners[2].y, box[2].y + 0.5f, label.text + ": inside the box (top)");
                Assert.GreaterOrEqual(corners[0].x, right - 0.5f, label.text + ": right of the button before it");
                right = corners[2].x;
                Assert.LessOrEqual(label.preferredWidth, ((RectTransform)b.transform).rect.width, label.text + ": the label fits its button");
                Assert.AreEqual(1, label.textInfo.lineCount, label.text);
            }

            // while the box is up, a new render does not take it away
            ctrl.Render();
            Assert.IsTrue(overlay.IsVisible);

            // cancel: back to picking a cell, the card still selected
            overlay.ActionButton.onClick.Invoke();
            Assert.IsFalse(ctrl.IsChoosing);
            Assert.IsFalse(overlay.IsVisible);
            Assert.AreEqual(SelectionKind.Hand, ctrl.Sel.Kind);
            Assert.AreEqual(first.Iid, ctrl.Sel.Iid);
            Assert.IsFalse(ctrl.Sel.HasCell);
            Assert.IsNotNull(me.FindInHand(first.Iid));
            Assert.IsNull(st.UnitAt(3, 0));
            Assert.IsTrue(ctrl.ComputeHighlights().Place.Contains(Highlights.Key(3, 0)));
            AssertHintFits(ctrl, "after cancelling the choice");

            // another cell, then HP +2
            ctrl.OnCell(3, 1);
            Assert.IsTrue(ctrl.IsChoosing);
            overlay.ChoiceButtons[1].onClick.Invoke();
            Assert.IsFalse(ctrl.IsChoosing);
            Assert.IsFalse(overlay.IsVisible);
            var hp = st.UnitAt(3, 1);
            Assert.IsNotNull(hp);
            Assert.AreEqual("3/3", hp.Hp + "/" + hp.MaxHp);
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, hp));
            Assert.AreEqual(7, me.D);
            Assert.IsNull(me.FindInHand(first.Iid));
            Assert.AreEqual("⚔2", ctrl.Board.Cell(3, 1).AtkText.text);

            // the second one, with the card show on: it waits with what was picked said in the hint, then ATK +2
            ctrl.Feel.MyCardShowTime = 5f;
            ctrl.OnHandCard(second, card, true);
            ctrl.OnCell(3, 3);
            overlay.ChoiceButtons[0].onClick.Invoke();
            Assert.IsNotNull(st.Pending, "announced, not done");
            Assert.AreEqual(0, st.Pending.Action.Choice);
            Assert.IsTrue(ctrl.PlayedCard.IsShowing);
            Assert.AreEqual("Moldessa", ctrl.PlayedCard.ShownName);
            StringAssert.Contains("เลือก ATK +2", ctrl.HintText.text);
            AssertHintFits(ctrl, "Moldessa on show with its choice");
            Assert.IsTrue(FitsItsBox(ctrl.PlayedCard.Card), "Moldessa fits the card on show");
            ctrl.Feel.QueueDuringShow = false;   // so that the next input ends the show (on, it would go into the queue: KeywordSceneTests.QueueDuringShow_…)
            ctrl.OnPhaseButton();
            Assert.IsNull(st.Pending);
            var atk = st.UnitAt(3, 3);
            Assert.IsNotNull(atk);
            Assert.AreEqual(4, GameEngine.EffectiveAtk(st, atk));
            Assert.AreEqual("⚔4", ctrl.Board.Cell(3, 3).AtkText.text);
            AssertSameColor(UiTheme.Good, ctrl.Board.Cell(3, 3).AtkText.color, "above its card");
            Assert.AreEqual("1/1", atk.Hp + "/" + atk.MaxHp);
            ctrl.Feel.MyCardShowTime = 0f;
        }

        [UnityTest]
        public IEnumerator Famous_HoldsJustActing_AndKilledEffectsShowOnTheBoard()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var bot = st.Players[BOT];
            var ja = st.Cards[CardDatabase.JustActing];
            var nap = Put(ctrl, T(CardDatabase.Napstablook), BOT, 2, 0);
            var veg = Put(ctrl, T(CardDatabase.Vegetoid), BOT, 2, 4);
            var botSoul = st.SoulOf(BOT);
            var mySoul = st.SoulOf(ME);

            // Just Acting: only the Famous unit can be picked, and the hint says why
            var shot = Give(ctrl, CardDatabase.JustActing);
            ctrl.OnHandCard(shot, ja, true);
            var h = ctrl.ComputeHighlights();
            Assert.IsTrue(h.Target.Contains(Key(nap)));
            Assert.AreEqual(1, h.Target.Count, "Napstablook stands in front of the Soul and of Vegetoid");
            StringAssert.Contains(KeywordText.FamousOnlyHint, ctrl.HintText.text);
            Assert.AreEqual("ต้องเลือกยูนิต Famous", KeywordText.FamousOnlyHint);
            AssertHintFits(ctrl, "Just Acting against a Famous unit");
            ctrl.OnCell(botSoul.Row, botSoul.Col);
            Assert.IsNotNull(me.FindInHand(shot.Iid), "a click on the Soul does not use the card");
            Assert.AreEqual(20, botSoul.Hp);

            // Napstablook dies: its card goes back into the bot's deck, and nothing else is Famous any more
            nap.Hp = 1;
            ctrl.OnHandCard(shot, ja, true);
            int deck = bot.Deck.Count, killed = bot.Killed.Count;
            ctrl.OnCell(nap.Row, nap.Col);
            Assert.IsNull(st.GetUnit(nap.Uid));
            Assert.AreEqual(deck + 1, bot.Deck.Count);
            Assert.AreEqual(killed, bot.Killed.Count);
            Assert.IsNull(st.UnitAt(2, 0));
            yield return null;   // the floats of the board (กลับเด็ค) are drawn without an error

            // Vegetoid dies by my card: my Soul is healed
            mySoul.Hp = 10;
            veg.Hp = 1;
            var second = Give(ctrl, CardDatabase.JustActing);
            ctrl.OnHandCard(second, ja, true);
            h = ctrl.ComputeHighlights();
            Assert.Greater(h.Target.Count, 1, "no Famous unit is left");
            ctrl.OnCell(veg.Row, veg.Col);
            Assert.IsNull(st.GetUnit(veg.Uid));
            Assert.AreEqual(14, mySoul.Hp);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheHeartActions_FitTheCardBoxes()
        {
            // ACTIONS.md: the sixteen heart Actions, their token and their three items, in the preview and on show
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var face = ctrl.Preview.Face;
            var ids = new System.Collections.Generic.List<float>(CardDatabase.HeartActions)
                { CardDatabase.Dummy, CardDatabase.ToyKnife, CardDatabase.ButterscotchPie, CardDatabase.SpiderDonut };
            foreach (int heals in new[] { 0, 27 })   // Paw sweep shows the count of the game
            {
                st.HealCount = heals;
                ctrl.Render();
                foreach (float id in ids)
                {
                    var card = st.Cards[id];
                    ctrl.Preview.ShowCard(card, "ในมือของคุณ");
                    Assert.AreEqual(card.cardName, face.NameText.text);
                    Assert.IsFalse(face.NameText.isTextTruncated, card.cardName + ": its name is whole");
                    Assert.IsFalse(face.RulesText.text.Contains(CardDatabase.HealCountMark), card.cardName + ": the count is a number");
                    if (id == CardDatabase.PawSweep) StringAssert.Contains("(ตอนนี้ " + heals + ")", face.RulesText.text);
                    int rules = LinesOf(face.RulesText);
                    Debug.Log("heart action " + card.cardName + ": effect " + rules + " line(s) in the preview: " + face.RulesText.text.Replace("\n", " / "));
                    Assert.IsTrue(FitsItsBox(face), card.cardName + " fits the card preview (" + rules + " lines)");
                    ctrl.PlayedCard.Show(card, st.Players[ME].Name, UiTheme.Me);
                    Assert.IsTrue(FitsItsBox(ctrl.PlayedCard.Card), card.cardName + " fits the card on show");
                    ctrl.PlayedCard.Hide();
                }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheHeartTraps_FitTheCardBoxes_AndTheHintSaysWhatEachWaitsFor()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var face = ctrl.Preview.Face;
            string botName = st.Players[BOT].Name;
            ctrl.Feel.MyCardShowTime = 5f;
            ctrl.Feel.QueueDuringShow = false;   // the next input ends each show (on, it would go into the queue)
            foreach (float id in CardDatabase.HeartTraps)
            {
                var card = st.Cards[id];
                // the preview of a hand card: name on one line, "Trap: …" whole
                ctrl.Preview.ShowCard(card, "ในมือของคุณ");
                Assert.AreEqual(card.cardName, face.NameText.text);
                Assert.IsFalse(face.NameText.isTextTruncated, card.cardName + ": its name is whole");
                Assert.AreEqual("D 2", face.CostText.text, card.cardName);
                StringAssert.Contains(KeywordText.CardText(card.Keywords, card.effect), face.RulesText.text, card.cardName);
                int rules = LinesOf(face.RulesText);
                Debug.Log("heart trap " + card.cardName + ": effect " + rules + " line(s) in the preview: " + face.RulesText.text.Replace("\n", " / "));
                Assert.IsTrue(FitsItsBox(face), card.cardName + " fits the card preview (" + rules + " lines)");

                // the card on show, as it is turned face up when it takes effect
                ctrl.PlayedCard.Show(card, me.Name + KeywordText.TrapSprungTitle, UiTheme.Me);
                Assert.IsTrue(FitsItsBox(ctrl.PlayedCard.Card), card.cardName + " fits the card on show");
                ctrl.PlayedCard.Hide();

                // put down by a click (a Soul of its colour): the hint says what it waits for, in whose turn, and fits
                me.Soul = SoulDefinition.ColorOf(card.tribe);
                me.D = 9;
                int traps = me.Traps.Count;
                var inst = Give(ctrl, id);
                ctrl.OnHandCard(inst, card, true);
                Assert.IsNotNull(st.Pending, card.cardName + " is put down at once");
                StringAssert.Contains(KeywordDefinition.TrapWhen(card.trapCondition, botName), ctrl.HintText.text, card.cardName);
                AssertHintFits(ctrl, card.cardName + " on show");
                // Thai has no spaces between words: a line of the hint breaks at a space or where the text says so, never inside a word
                var hint = ctrl.HintText;
                hint.ForceMeshUpdate();
                for (int line = 0; line < hint.textInfo.lineCount - 1; line++)
                {
                    int last = hint.textInfo.lineInfo[line].lastCharacterIndex;
                    char end = hint.textInfo.characterInfo[last].character;
                    char next = last + 1 < hint.textInfo.characterCount ? hint.textInfo.characterInfo[last + 1].character : ' ';
                    Assert.IsTrue(char.IsWhiteSpace(end) || char.IsWhiteSpace(next),
                        card.cardName + ": line " + (line + 1) + " of the hint breaks inside a word: \"" + hint.text + "\"");
                }
                var mySoul = st.SoulOf(ME);
                ctrl.OnCell(mySoul.Row, mySoul.Col);   // the next input ends the show
                Assert.IsNull(st.Pending);
                Assert.AreEqual(traps + 1, me.Traps.Count, card.cardName + " lies face down");
                Assert.AreEqual(7, me.D, card.cardName + " costs 2 D");
                yield return null;
            }
            Assert.AreEqual(CardDatabase.HeartTraps.Length.ToString(), ctrl.TrapMe.CountText.text, "the TRAP pile counts them");
        }

        [UnityTest]
        public IEnumerator TheHeartCards_HaveTheirNameInTheColourOfTheirSoul_EveryOtherCardWhite()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var face = ctrl.Preview.Face;
            var wild = st.Cards[CardDatabase.JustActing];
            Assert.AreEqual(CardTribe.None, wild.tribe, "Just Acting is a card every Soul can use");

            // the hand: the heart cards in the colour of their Soul, the others white
            st.Players[ME].Hand.Clear();
            Give(ctrl, CardDatabase.JustActing);
            foreach (float id in CardDatabase.HeartCards) Give(ctrl, id);
            yield return null;
            var views = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false);
            Assert.AreEqual(1 + CardDatabase.HeartCards.Length, views.Length);
            for (int i = 0; i < views.Length; i++)
            {
                var card = st.Cards[st.Players[ME].Hand[i].Cid];
                Assert.AreEqual(card.cardName, views[i].NameText.text);
                Color expected = card.tribe == CardTribe.None ? UiTheme.Text : UiTheme.OfSoul(SoulDefinition.ColorOf(card.tribe));
                Assert.AreEqual(expected, views[i].NameText.color, card.cardName + ": the name of its card in the hand");
            }

            foreach (float id in CardDatabase.HeartCards)
            {
                var card = st.Cards[id];
                Color heart = UiTheme.OfSoul(SoulDefinition.ColorOf(card.tribe));
                // the preview, and what it shows next: a card any Soul can use, a Soul, a face-down trap are white again
                ctrl.Preview.ShowCard(card, "ในมือของคุณ");
                Assert.AreEqual(heart, face.NameText.color, card.cardName + ": its name in the preview");
                ctrl.Preview.ShowCard(wild, "ในมือของคุณ");
                Assert.AreEqual(UiTheme.Text, face.NameText.color, "Just Acting after " + card.cardName);
                face.ShowCard(card);
                face.ShowSoul(st.SoulOf(ME), null);
                Assert.AreEqual(UiTheme.Text, face.NameText.color, "a Soul after " + card.cardName);
                face.ShowCard(card);
                face.ShowHidden("กับดัก", "Trap", "?");
                Assert.AreEqual(UiTheme.Text, face.NameText.color, "a face-down trap does not tell its Soul by the colour of its name");

                // the card on show, as it is turned face up
                ctrl.PlayedCard.Show(card, st.Players[ME].Name + KeywordText.TrapSprungTitle, UiTheme.Me);
                Assert.AreEqual(heart, ctrl.PlayedCard.Card.NameText.color, card.cardName + ": its name on show");
                ctrl.PlayedCard.Hide();
            }
            Assert.AreEqual(UiTheme.Soul, UiTheme.NameOf(st.Cards[CardDatabase.YouIdiot]), "red");
            Assert.AreEqual(UiTheme.Yellow, UiTheme.NameOf(st.Cards[CardDatabase.WrongSwitch]), "yellow");
        }

        [UnityTest]
        public IEnumerator EveryCardOfSet1_FitsTheCardBoxes()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var face = ctrl.Preview.Face;
            int quotes = 0;
            foreach (float id in CardDatabase.Set1)
            {
                var card = st.Cards[id];
                // the preview of a hand card
                ctrl.Preview.ShowCard(card, "ในมือของคุณ");
                Assert.AreEqual(card.cardName, face.NameText.text);
                face.NameText.ForceMeshUpdate();
                Assert.AreEqual(1, face.NameText.textInfo.lineCount, card.cardName + ": its name is one line");
                Assert.IsFalse(face.NameText.isTextTruncated, card.cardName + ": its name is whole");
                Assert.AreEqual("D " + card.Cost, face.CostText.text, card.cardName + " D");
                Assert.AreEqual("⚔ " + card.atk, face.AtkText.text, card.cardName);
                StringAssert.Contains(card.hp.ToString(), face.HpText.text, card.cardName);
                // keywords and effect as one text: "Famous, Killed: ..." (KeywordText.CardText)
                string text = KeywordText.CardText(card.Keywords, card.effect);
                if (text.Length > 0) StringAssert.Contains(text, face.RulesText.text, card.cardName);
                foreach (var d in KeywordDefinition.All)
                    if (card.Has(d.Keyword)) StringAssert.Contains(d.Name, face.RulesText.text, card.cardName + " names " + d.Name);
                // under it the quote of the card and nothing else: a card does not explain its keywords
                bool quote = !string.IsNullOrEmpty(card.cardDescription);
                Assert.AreEqual(quote, face.DescriptionText.gameObject.activeSelf, card.cardName);
                if (quote) Assert.AreEqual(card.cardDescription, face.DescriptionText.text, card.cardName + ": its quote, whole");
                foreach (var d in KeywordDefinition.All)
                    Assert.IsFalse(face.RulesText.text.Contains(d.Short) || face.DescriptionText.text.Contains(d.Short), card.cardName + " does not say what " + d.Name + " means");
                if (quote) quotes++;
                int rules = LinesOf(face.RulesText), description = LinesOf(face.DescriptionText);
                Debug.Log("set 1 " + card.cardName + ": effect " + rules + " line(s), quote " + description + " line(s) in the preview: " + face.RulesText.text.Replace("\n", " / "));
                Assert.IsTrue(FitsItsBox(face), card.cardName + " fits the card preview (" + rules + " + " + description + " lines)");
                if (card.StillArt != null) Assert.AreSame(CardArt.SpriteNow(card), face.ArtImage.sprite, card.cardName + " shows its picture (Art, or the frame of its Art Animation)");

                // the card on show
                ctrl.PlayedCard.Show(card, st.Players[ME].Name + "อัญเชิญ", UiTheme.Me);
                Assert.AreEqual(card.cardName, ctrl.PlayedCard.ShownName);
                Assert.IsTrue(FitsItsBox(ctrl.PlayedCard.Card), card.cardName + " fits the card on show");
                var shown = ctrl.PlayedCard.Card.DescriptionText;
                Debug.Log("set 1 " + card.cardName + " on show: \"" + (shown.gameObject.activeSelf ? shown.text.Replace("\n", " / ") : "") + "\"");
                ctrl.PlayedCard.Hide();
            }
            Debug.Log("set 1: " + quotes + " card(s) with a quote, each shown whole");

            // the hand: every card of set 1 as a hand card, with its cost and its numbers
            st.Players[ME].Hand.Clear();
            foreach (float id in CardDatabase.Set1) Give(ctrl, id);
            yield return null;
            var views = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false);
            Assert.AreEqual(CardDatabase.Set1.Length, views.Length);

            // a unit with everything a line can be added for: the ATK line and a state
            var whim = Put(ctrl, CardDatabase.Whimsun, ME, 3, 0);
            GameEngine.GiveStatus(st, whim.Uid, CardKeyword.Root, "test");
            ctrl.Render();
            ctrl.OnCell(3, 0);
            int alone = GameEngine.EffectiveAtk(st, whim);
            if (alone != whim.Atk) StringAssert.Contains("ATK " + whim.Atk + " → " + alone, face.RulesText.text);
            Assert.IsTrue(FitsItsBox(face), "Whimsun alone and rooted fits the preview: " + face.RulesText.text);
            var mig = Put(ctrl, CardDatabase.Migospel, ME, 3, 1);
            st.Board[3, 0] = 0; st.Units.Remove(whim.Uid);
            GameEngine.GiveStatus(st, mig.Uid, CardKeyword.Root, "test");
            ctrl.Render();
            ctrl.OnCell(3, 1);
            if (GameEngine.AttackRestriction(st, mig) != null) StringAssert.Contains(KeywordText.CannotAttackNow, face.RulesText.text);
            Assert.IsTrue(FitsItsBox(face), "Migospel alone and rooted fits the preview: " + face.RulesText.text);
        }

        [UnityTest]
        public IEnumerator RulesDialog_SaysWhatSet1Needs()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            ctrl.ShowRules();
            string rules = ctrl.Overlay.BodyText.text;
            StringAssert.Contains("เด็คทดสอบเซ็ต 1", rules);
            StringAssert.Contains("Choose one", rules);
            StringAssert.Contains("มอนสเตอร์ตัวอื่นบนสนามเรา", rules);
            StringAssert.Contains("ถูกปิดเอฟเฟกต์ข้อความทั้งหมด", rules);
            StringAssert.Contains("ATK บนยูนิตคือค่าตอนนี้", rules);
            foreach (string name in new[] { "Napstablook", "Rock", "Vegetoid", "Parsnik", "Moldessa" }) StringAssert.Contains(name, rules);
            Assert.AreEqual(0, ctrl.Overlay.ChoiceButtons.Count, "the rules dialog has no choice buttons");
            // after a choice box was up, the rules dialog still has only its own button
            ctrl.Overlay.ActionButton.onClick.Invoke();
            var card = ctrl.State.Cards[T(CardDatabase.Moldessa)];
            var inst = Give(ctrl, T(CardDatabase.Moldessa));
            ctrl.OnHandCard(inst, card, true);
            ctrl.OnCell(3, 0);
            Assert.AreEqual(2, ctrl.Overlay.ChoiceButtons.Count);
            ctrl.Overlay.ActionButton.onClick.Invoke();
            ctrl.ShowRules();
            Assert.AreEqual(0, ctrl.Overlay.ChoiceButtons.Count);
            Assert.AreEqual("ปิด", ctrl.Overlay.ActionLabel.text);
            ctrl.Overlay.ActionButton.onClick.Invoke();
            Assert.IsFalse(ctrl.Overlay.IsVisible);
        }
#endif
    }
}
