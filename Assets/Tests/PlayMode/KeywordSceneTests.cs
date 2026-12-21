// KeywordSceneTests.cs — the keywords of a card (CardKeyword.cs) through the Game scene's own
// UI: a card names its keywords and says what they mean, a card with Fast is played in the
// Fight phase, a Show off with a target takes the cell and then the target, Root / Silence /
// Stun show on the cell and Silence greys the Soul's skill, a unit with Swift moves in the turn
// it came in, a trap is put down on show, listed on its pile and turned face up when it takes
// effect (at the turn start, or when what its card waits for happens), and the purple Soul's
// skill may not pick a unit with Fear and has to pick a Famous one.
// No card asset has a keyword yet: the cards with keywords are made here and added to the
// cards of the running game, the assets are not touched.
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
    public class KeywordSceneTests
    {
#if UNITY_EDITOR
        private const int ME = GameController.ME;
        private const int BOT = GameController.BOT_IDX;

        private Scene _scene;
        private readonly List<CardDefinition> _made = new List<CardDefinition>();
        private float _nextId = 900f;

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
            Assert.IsTrue(ctrl.enabled);
            // these tests act and look in the same frame: a used card takes effect at once, unless a test turns the show on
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

        /// <summary>
        /// The seed-7 game, red against red, in the Act phase of the player's first turn with 9 D:
        /// the bot played its first turn (it summons a monster), the player drew a card.
        /// </summary>
        private static IEnumerator StartMyTurn(GameController ctrl)
        {
            ctrl.Seed = 7;
            ctrl.NewGame();
            float timeout = 5f;
            while ((ctrl.BotBusy || ctrl.State.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            var st = ctrl.State;
            Assert.AreEqual(ME, st.Current, "the bot's first turn is over");
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
            Assert.AreEqual(Phase.Act, st.Phase);
            st.Players[ME].MaxD = 9; st.Players[ME].D = 9;
            ctrl.Render();
        }

        /// <summary>A card made for the test. Not an asset, and not known to any game until Give adds it.</summary>
        private CardDefinition Make(CardType type, string name, CardKeyword keywords, EffectKind kind = EffectKind.None, int amount = 0,
            EffectTarget target = EffectTarget.None, string effect = "", string description = "")
        {
            var card = CardDefinition.Create(_nextId++, type, name, effect);
            card.cardDescription = description;
            card.determinationCost = 1; card.atk = 1; card.hp = 3;
            card.keywords = keywords; card.effectKind = kind; card.effectAmount = amount; card.effectTarget = target;
            _made.Add(card);
            return card;
        }

        /// <summary>One more copy of the card in the player's hand (the game learns the card if it is new to it).</summary>
        private static CardInstance Give(GameController ctrl, CardDefinition card, int player = ME)
        {
            var st = ctrl.State;
            if (!st.Cards.Contains(card.cardId)) st.Cards.Add(card);
            var inst = new CardInstance(st.NextIid++, card.cardId);
            st.Players[player].Hand.Add(inst);
            ctrl.Render();
            return inst;
        }

        /// <summary>A unit of this card on the board, as if it had been summoned in the turn given.</summary>
        private static Unit Put(GameController ctrl, CardDefinition card, int owner, int r, int c, int summonedTurn)
        {
            var st = ctrl.State;
            if (!st.Cards.Contains(card.cardId)) st.Cards.Add(card);
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = UnitKind.Monster, Row = r, Col = c, Cid = card.cardId, Iid = st.NextIid++,
                Name = card.cardName, Atk = card.atk, Hp = card.hp, MaxHp = card.hp, SummonedTurn = summonedTurn, Keywords = card.Keywords,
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

        // how many lines a text of a card face takes, once the layout of the face has given the text its width
        // (a text that was just switched on has no width of its own before that)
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

        [UnityTest]
        public IEnumerator Card_NamesItsKeywordsInFrontOfItsEffect_AndDoesNotExplainThem()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var face = ctrl.Preview.Face;
            string yellow = UiTheme.Tag(UiTheme.Emphasis);

            // one keyword at a time: its name is the effect text, and the card says nothing about what it means
            foreach (var d in KeywordDefinition.All)
            {
                var card = Make(d.OnUnits ? CardType.Monster : CardType.Action, d.Name + " Card", d.Keyword);
                ctrl.Preview.ShowCard(card, "ในมือของคุณ");
                string name = d.Name.Contains(" ") ? "<nobr>" + d.Name + "</nobr>" : d.Name;
                Assert.AreEqual(yellow + name + "</color>", face.RulesText.text, d.Name + ": named where the effect stands");
                Assert.IsFalse(face.DescriptionText.gameObject.activeSelf, d.Name + ": no explanation under it (that is for the rules and the manual)");
                Assert.AreEqual(1, LinesOf(face.RulesText), d.Name);
                Assert.IsTrue(FitsItsBox(face), d.Name);
                CollectionAssert.Contains(KeywordText.NameOrder, d.Keyword, d.Name + " has its place in the order of names");
            }
            Assert.AreEqual(KeywordDefinition.All.Count, KeywordText.NameOrder.Length);

            // keywords and an effect without a heading: the names, then the effect on its own line; the description alone under it
            var full = Make(CardType.Monster, "Show Dog", CardKeyword.Swift | CardKeyword.ShowOff, EffectKind.Damage, 2, EffectTarget.Enemy,
                effect: "ยิงศัตรู 1 ตัว 2 ดาเมจ", description: "หมาขี้อวด");
            ctrl.Preview.ShowCard(full);
            Assert.AreEqual(yellow + "Swift, <nobr>Show off</nobr></color>\nยิงศัตรู 1 ตัว 2 ดาเมจ", face.RulesText.text, "what the unit is first, what sets its effect off last");
            Assert.AreEqual("หมาขี้อวด", face.DescriptionText.text);
            Assert.IsTrue(FitsItsBox(face));

            // an effect headed by a keyword of the card: one text, that keyword last ("Famous, Killed: ...")
            var napsta = Make(CardType.Monster, "Ghost Dog", CardKeyword.Killed | CardKeyword.Famous, effect: "Killed: นำการ์ดใบนี้กลับเข้าเด็ค", description: "\"...\"");
            ctrl.Preview.ShowCard(napsta);
            Assert.AreEqual(yellow + "Famous, Killed:</color> นำการ์ดใบนี้กลับเข้าเด็ค", face.RulesText.text);
            Assert.AreEqual("\"...\"", face.DescriptionText.text, "the quote, and no line about Famous or Killed");
            Assert.LessOrEqual(LinesOf(face.RulesText), 2);
            Assert.IsTrue(FitsItsBox(face));
            // the same text whichever way the keyword is ticked or written
            Assert.AreEqual(yellow + "Famous, Killed:</color> นำการ์ดใบนี้กลับเข้าเด็ค", KeywordText.CardText(CardKeyword.Famous | CardKeyword.Killed, "killed:นำการ์ดใบนี้กลับเข้าเด็ค"));
            Assert.AreEqual(yellow + "Killed:</color> ฟื้นฟู 4", KeywordText.CardText(CardKeyword.Killed, "Killed: ฟื้นฟู 4"));
            Assert.AreEqual(yellow + "Famous, Killed</color>", KeywordText.CardText(CardKeyword.Famous | CardKeyword.Killed, "Killed:"));
            Assert.AreEqual(yellow + "Famous, Killed</color>", KeywordText.CardText(CardKeyword.Killed | CardKeyword.Famous, ""));
            Assert.AreEqual(yellow + "Famous</color>", KeywordText.CardText(CardKeyword.Famous, null));
            // another heading in front of the text joins the names ("Show off, Choose one: ...")
            Assert.AreEqual(yellow + "<nobr>Show off</nobr>, <nobr>Choose one</nobr>:</color> ATK +2 หรือ HP +2", KeywordText.CardText(CardKeyword.ShowOff, "Choose one: ATK +2 หรือ HP +2"));
            // a text of two lines, each headed by a keyword of the card: each keeps its own
            Assert.AreEqual(yellow + "Famous, <nobr>Show off</nobr>:</color> ก\n" + yellow + "Killed:</color> ข",
                KeywordText.CardText(CardKeyword.Famous | CardKeyword.ShowOff | CardKeyword.Killed, "Show off: ก\nKilled: ข"));
            // no keywords: the text as it is, whatever it starts with
            Assert.AreEqual("Killed: ข", KeywordText.CardText(CardKeyword.None, "Killed: ข"));
            Assert.AreEqual("", KeywordText.CardText(CardKeyword.None, ""));
            // a colon further in, or after Thai words, is no heading
            Assert.AreEqual(yellow + "Swift</color>\nเมื่อลงสนาม: ยิง 1", KeywordText.CardText(CardKeyword.Swift, "เมื่อลงสนาม: ยิง 1"));

            // a trap card does not say on its face what it waits for either: that goes into its Effect text
            var trap = Make(CardType.Action, "Quiet Trap", CardKeyword.Trap);
            trap.trapCondition = TrapCondition.Summon;
            ctrl.Preview.ShowCard(trap, "ในมือของคุณ");
            Assert.AreEqual(yellow + "Trap</color>", face.RulesText.text);
            Assert.IsFalse(face.DescriptionText.gameObject.activeSelf);

            // a card without keywords looks as it always did
            var plain = Make(CardType.Monster, "Plain Dog", CardKeyword.None);
            ctrl.Preview.ShowCard(plain);
            Assert.AreEqual(face.NoEffectText, face.RulesText.text);
            Assert.IsFalse(face.DescriptionText.gameObject.activeSelf);
            plain.effect = "ข้อความ"; plain.cardDescription = "คำอธิบาย";
            ctrl.Preview.ShowCard(plain);
            Assert.AreEqual("ข้อความ", face.RulesText.text);
            Assert.AreEqual("คำอธิบาย", face.DescriptionText.text);
            // a keyword the type cannot have is not shown
            var odd = Make(CardType.Monster, "Odd Dog", CardKeyword.Fast | CardKeyword.Trap);
            ctrl.Preview.ShowCard(odd);
            Assert.AreEqual(face.NoEffectText, face.RulesText.text);
            // Fast and Trap are keywords of an Action: an Item shows none
            var item = Make(CardType.Item, "Odd Pie", CardKeyword.Fast | CardKeyword.Trap);
            ctrl.Preview.ShowCard(item);
            Assert.AreEqual(face.NoEffectText, face.RulesText.text);
            Assert.IsFalse(face.DescriptionText.gameObject.activeSelf);

            // the rules dialog lists all ten
            ctrl.ShowRules();
            string rules = ctrl.Overlay.BodyText.text;
            StringAssert.Contains("Keyword ของการ์ด", rules);
            foreach (var d in KeywordDefinition.All)
            {
                StringAssert.Contains("<b>" + d.Name + "</b></color>: ", rules, d.Name);
                StringAssert.Contains(d.Text, rules, d.Name);
            }
            // and what a card says for itself: what a trap can wait for, who is hit when nobody picks, who Fear and Famous hold
            foreach (var condition in KeywordDefinition.TrapConditions)
                StringAssert.Contains(KeywordDefinition.TrapWhen(condition), rules, condition.ToString());
            StringAssert.Contains("(เฉพาะการ์ด Action)", rules);
            StringAssert.Contains("เป้าหมายกำหนดไว้ที่การ์ดแต่ละใบ", rules);
            StringAssert.Contains("สกิล Soul สีม่วง", rules);
            Assert.IsFalse(rules.Contains("ยังเคลื่อนที่ไม่ได้"), "Swift moves as well as attacks");
            ctrl.Overlay.ActionButton.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator FastCard_IsPlayedFromTheHandInTheFightPhase()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var fastCard = Make(CardType.Action, "Fast Shot", CardKeyword.Fast, EffectKind.Damage, 2, EffectTarget.Any);
            var slowCard = Make(CardType.Action, "Slow Shot", CardKeyword.None, EffectKind.Damage, 2, EffectTarget.Any);
            var fast = Give(ctrl, fastCard);
            var slow = Give(ctrl, slowCard);
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            Assert.AreEqual(Phase.Fight, st.Phase);

            // the hand: only the Fast card is drawn as something to play
            var views = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false);
            Assert.AreEqual(me.Hand.Count, views.Length);
            for (int i = 0; i < me.Hand.Count; i++)
            {
                bool isFast = me.Hand[i].Iid == fast.Iid;
                Assert.AreEqual(isFast, views[i].Group.alpha > 0.99f, "hand card " + i + " (" + st.Cards[me.Hand[i].Cid].cardName + ") is " + (isFast ? "" : "not ") + "playable in the Fight phase");
            }

            // a card without Fast: the old answer
            ctrl.OnHandCard(slow, slowCard, false);
            StringAssert.StartsWith(GameEngine.ActPhaseOnlyReason, ctrl.HintText.text);
            Assert.IsTrue(ctrl.Sel.IsNone);

            // the Fast card: its targets, then its effect
            ctrl.OnHandCard(fast, fastCard, true);
            Assert.AreEqual(SelectionKind.Hand, ctrl.Sel.Kind);
            var botSoul = st.SoulOf(BOT);
            var h = ctrl.ComputeHighlights();
            Assert.IsTrue(h.Choosing);
            Assert.IsTrue(h.Target.Contains(Key(botSoul)));
            AssertHintFits(ctrl, "a Fast card picked in the Fight phase");
            int hp = botSoul.Hp, d = me.D;
            ctrl.OnCell(botSoul.Row, botSoul.Col);
            Assert.AreEqual(hp - 2 - GameEngine.FieldBonus(st), botSoul.Hp);
            Assert.AreEqual(d - 1, me.D);
            Assert.IsNull(me.FindInHand(fast.Iid));
            Assert.AreEqual(Phase.Fight, st.Phase);

            // a Fast card in the hand is something left to do in the Fight phase
            st.SoulOf(ME).SkillUsed = true;
            ctrl.Render();
            Assert.IsFalse(ctrl.CanStillAct(), "no monster of mine, the Soul's skill used, no Fast card");
            var again = Give(ctrl, fastCard);
            Assert.IsTrue(ctrl.CanStillAct());
            me.D = 0;
            ctrl.Render();
            Assert.IsFalse(ctrl.CanStillAct(), "it cannot be paid for");
            Assert.IsNotNull(me.FindInHand(again.Iid));
        }

        [UnityTest]
        public IEnumerator ShowOff_TakesTheCellAndThenTheTarget()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var showCard = Make(CardType.Monster, "Show Dog", CardKeyword.ShowOff, EffectKind.Damage, 2, EffectTarget.Enemy);
            var botSoul = st.SoulOf(BOT);
            var mySoul = st.SoulOf(ME);
            int bonus = GameEngine.FieldBonus(st);

            var dog = Give(ctrl, showCard);
            var free = GameEngine.PlaceCells(st, ME);
            ctrl.OnHandCard(dog, showCard, true);
            Assert.IsFalse(ctrl.Sel.HasCell);
            ctrl.OnCell(free[0].r, free[0].c);

            // the cell is only picked: nothing is summoned, the targets of the Show off light up
            Assert.IsNull(st.UnitAt(free[0].r, free[0].c));
            Assert.IsNull(st.Pending);
            Assert.IsNotNull(me.FindInHand(dog.Iid));
            Assert.IsTrue(ctrl.Sel.HasCell);
            Assert.AreEqual((free[0].r, free[0].c), (ctrl.Sel.Row, ctrl.Sel.Col));
            var h = ctrl.ComputeHighlights();
            Assert.IsTrue(h.Choosing);
            Assert.IsTrue(h.Picked.Contains(Highlights.Key(free[0].r, free[0].c)), "the picked cell has the white frame");
            var targets = GameEngine.ValidTargets(st, ME, showCard.cardId);
            Assert.GreaterOrEqual(targets.Count, 2, "the bot's Soul and the monster it summoned");
            Assert.AreEqual(targets.Count, h.Target.Count);
            foreach (int uid in targets) Assert.IsTrue(h.Target.Contains(Key(st.Units[uid])));
            Assert.IsFalse(h.Target.Contains(Key(mySoul)), "an enemy unit only");
            Assert.IsTrue(ctrl.Board.Cell(botSoul.Row, botSoul.Col).IsChoice, "a target can be chosen: it blinks under the pointer");
            StringAssert.Contains("Show off", ctrl.HintText.text);
            AssertHintFits(ctrl, "the target of a Show off is being picked");

            // another free cell: the pick moves there
            ctrl.OnCell(free[1].r, free[1].c);
            Assert.AreEqual((free[1].r, free[1].c), (ctrl.Sel.Row, ctrl.Sel.Col));
            Assert.IsNull(st.UnitAt(free[1].r, free[1].c));

            // the target: now it is summoned, and its effect hits what was picked
            int hp = botSoul.Hp;
            ctrl.OnCell(botSoul.Row, botSoul.Col);
            var unit = st.UnitAt(free[1].r, free[1].c);
            Assert.IsNotNull(unit, "summoned on the cell picked last");
            Assert.AreEqual("Show Dog", unit.Name);
            Assert.IsNull(st.UnitAt(free[0].r, free[0].c));
            Assert.AreEqual(hp - 2 - bonus, botSoul.Hp);
            Assert.IsTrue(ctrl.Sel.IsNone);

            // a click on something that is neither: the summon is let go of
            var dog2 = Give(ctrl, showCard);
            free = GameEngine.PlaceCells(st, ME);
            ctrl.OnHandCard(dog2, showCard, true);
            ctrl.OnCell(free[0].r, free[0].c);
            Assert.IsTrue(ctrl.Sel.HasCell);
            ctrl.OnCell(mySoul.Row, mySoul.Col);
            Assert.AreEqual(SelectionKind.Unit, ctrl.Sel.Kind);
            Assert.IsFalse(ctrl.Sel.HasCell);
            Assert.IsNotNull(me.FindInHand(dog2.Iid));
            Assert.IsNull(st.UnitAt(free[0].r, free[0].c));

            // with the card show on: the card waits with its cell and its target marked
            ctrl.Feel.MyCardShowTime = 5f;
            ctrl.OnHandCard(dog2, showCard, true);
            ctrl.OnCell(free[0].r, free[0].c);
            ctrl.OnCell(botSoul.Row, botSoul.Col);
            Assert.IsNotNull(st.Pending, "announced, not done");
            Assert.AreEqual(botSoul.Uid, st.Pending.Action.Target);
            Assert.IsTrue(ctrl.PlayedCard.IsShowing);
            h = ctrl.ComputeHighlights();
            Assert.AreEqual(Key(botSoul), h.Aim, "what the Show off is aimed at");
            Assert.IsTrue(h.Place.Contains(Highlights.Key(free[0].r, free[0].c)), "and where the unit lands");
            StringAssert.Contains("เป้าหมาย", ctrl.HintText.text);
            StringAssert.Contains(GameEngine.CellName(free[0].r, free[0].c), ctrl.HintText.text);
            AssertHintFits(ctrl, "a summon with a Show off target on show");
            hp = botSoul.Hp;
            ctrl.Feel.QueueDuringShow = false;   // so that the next input ends the show (on, it would go into the queue)
            ctrl.OnPhaseButton();   // the next input ends the show: the card takes effect
            Assert.IsNull(st.Pending);
            Assert.IsNotNull(st.UnitAt(free[0].r, free[0].c));
            Assert.AreEqual(hp - 2 - bonus, botSoul.Hp);
        }

        [UnityTest]
        public IEnumerator RootSilenceStun_ShowOnTheCell_AndSilenceGreysTheSoulSkill()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            Assert.AreEqual(Phase.Fight, st.Phase);
            var soul = st.SoulOf(ME);
            var cell = ctrl.Board.Cell(soul.Row, soul.Col);
            var label = cell.RootedRoot.GetComponentInChildren<TextMeshProUGUI>(true);
            Assert.IsNotNull(label, "the tag of the cell has a text");
            var bar = ctrl.SoulBar;
            Assert.IsFalse(cell.RootedRoot.activeSelf);
            Assert.IsTrue(bar.CanPress(0), "the red Soul can walk: " + bar.Tooltips[0].Text);

            // Silence, as a card effect leaves it: the tag, the grey button and its reason, the Soul's card
            Assert.IsTrue(GameEngine.GiveStatus(st, soul.Uid, CardKeyword.Silence, "test"));
            ctrl.Render();
            Assert.IsTrue(cell.RootedRoot.activeSelf);
            Assert.AreEqual(KeywordText.SilencedTag, label.text);
            Assert.IsFalse(bar.CanPress(0));
            StringAssert.Contains(GameEngine.SilencedReason, bar.Tooltips[0].Text);
            cell.Button.onClick.Invoke();
            StringAssert.Contains(GameEngine.SilencedReason, ctrl.HintText.text);
            StringAssert.Contains(GameEngine.SilencedReason + " (ถึงจบเทิร์น " + soul.SilencedUntil + ")", ctrl.Preview.Face.RulesText.text);
            AssertHintFits(ctrl, "a silenced Soul is selected");

            // with Root as well it is Stun
            Assert.IsTrue(GameEngine.GiveStatus(st, soul.Uid, CardKeyword.Root, "test"));
            ctrl.Render();
            Assert.AreEqual(KeywordText.StunnedTag, label.text);
            StringAssert.Contains(GameEngine.RootedReason + " · " + GameEngine.SilencedReason, ctrl.Preview.Face.RulesText.text);
            Assert.IsTrue(FitsItsBox(ctrl.Preview.Face), "the card of a stunned red Soul fits its box");
            // Root alone, as the purple Soul leaves it
            soul.SilencedUntil = 0;
            ctrl.Render();
            Assert.AreEqual(SoulText.RootedTag, label.text);
            soul.RootedUntil = 0;
            ctrl.Render();
            Assert.IsFalse(cell.RootedRoot.activeSelf);
            Assert.IsTrue(bar.CanPress(0));

            // as keywords of a card: the tag is there for good, and the card says it by name, not as a state that ends
            var free = GameEngine.PlaceCells(st, ME);
            var stunned = Put(ctrl, Make(CardType.Monster, "Stun Dog", CardKeyword.Stun), ME, free[0].r, free[0].c, st.TurnNumber);
            var silent = Put(ctrl, Make(CardType.Monster, "Silent Dog", CardKeyword.Silence), ME, free[1].r, free[1].c, 0);
            var swift = Put(ctrl, Make(CardType.Monster, "Swift Dog", CardKeyword.Swift), ME, free[2].r, free[2].c, st.TurnNumber);
            var stunCell = ctrl.Board.Cell(stunned.Row, stunned.Col);
            var silentCell = ctrl.Board.Cell(silent.Row, silent.Col);
            var swiftCell = ctrl.Board.Cell(swift.Row, swift.Col);
            Assert.IsTrue(stunCell.RootedRoot.activeSelf);
            Assert.AreEqual(KeywordText.StunnedTag, stunCell.RootedRoot.GetComponentInChildren<TextMeshProUGUI>(true).text);
            Assert.AreEqual(KeywordText.SilencedTag, silentCell.RootedRoot.GetComponentInChildren<TextMeshProUGUI>(true).text);
            Assert.IsFalse(swiftCell.RootedRoot.activeSelf);
            Assert.AreEqual("NEW", stunCell.BadgeText.text, "summoned this turn");
            Assert.IsTrue(stunCell.BadgeRoot.activeSelf);
            Assert.IsFalse(swiftCell.BadgeRoot.activeSelf, "a unit with Swift is ready in the turn it comes in: no NEW on it");
            stunCell.Button.onClick.Invoke();
            StringAssert.Contains("Stun", ctrl.Preview.Face.RulesText.text);
            Assert.IsFalse(ctrl.Preview.Face.RulesText.text.Contains("ถึงจบเทิร์น"), "a keyword is no state with an end");

            // the Swift unit: in the turn it came in it is chosen like any unit that may act, to move or to attack
            swiftCell.Button.onClick.Invoke();
            Assert.AreEqual(swift.Uid, ctrl.Sel.Uid);
            StringAssert.Contains("เพื่อย้าย", ctrl.HintText.text);
            Assert.IsFalse(ctrl.HintText.text.Contains("Swift"), "nothing special is said: " + ctrl.HintText.text);
            AssertHintFits(ctrl, "a Swift unit is selected in the turn it came in");
            var h = ctrl.ComputeHighlights();
            Assert.IsTrue(h.Choosing);
            Assert.Greater(h.Move.Count, 0, "it may move in the turn it came in");
            Assert.AreEqual(GameEngine.MoveCells(st, swift.Uid).Count, h.Move.Count);
            Assert.IsTrue(h.Selectable.Contains(Key(swift)));
            Assert.IsFalse(h.Selectable.Contains(Key(stunned)), "an ordinary unit summoned this turn cannot act");

            // a unit with Root that may act: the hint offers no move and says why, with and without something to attack
            ctrl.Board.Cell(silent.Row, silent.Col).Button.onClick.Invoke();
            StringAssert.Contains("เพื่อย้าย", ctrl.HintText.text, "a unit that only has Silence moves like any other");
            foreach (var foe in GameEngine.UnitsOf(st, BOT))
            {
                if (foe.IsSoul) continue;
                st.Board[foe.Row, foe.Col] = 0; st.Units.Remove(foe.Uid);   // nothing but the bot's Soul on its side
            }
            var botSoul = st.SoulOf(BOT);
            int lane = botSoul.Col, other = lane == 0 ? 1 : 0;
            foreach (int col in new[] { other, lane })
            {
                int row = -1;
                foreach (var cellAt in GameEngine.PlaceCells(st, ME)) if (cellAt.c == col) { row = cellAt.r; break; }
                Assert.GreaterOrEqual(row, 0, "a free cell in column " + col);
                var rooted = Put(ctrl, Make(CardType.Monster, "Root Dog", CardKeyword.Root), ME, row, col, 0);
                ctrl.Board.Cell(rooted.Row, rooted.Col).Button.onClick.Invoke();
                Assert.AreEqual(rooted.Uid, ctrl.Sel.Uid);
                bool hasTarget = GameEngine.FindAttackTarget(st, rooted.Uid) != null;
                Assert.AreEqual(col == lane, hasTarget, "column " + col);
                StringAssert.EndsWith("ยูนิตนี้" + GameEngine.RootedReason, ctrl.HintText.text);
                Assert.IsFalse(ctrl.HintText.text.Contains("เพื่อย้าย"), "no move is offered: " + ctrl.HintText.text);
                Assert.AreEqual(hasTarget, ctrl.HintText.text.Contains("เพื่อโจมตี"), ctrl.HintText.text);
                AssertHintFits(ctrl, "a unit with Root is selected");
                h = ctrl.ComputeHighlights();
                Assert.AreEqual(0, h.Move.Count);
                Assert.IsTrue(h.Selectable.Contains(Key(rooted)), "it can still be chosen: it attacks");
            }

            // and the Swift unit does move: a click on it, a click on one of its cells, in the turn it came in
            Assert.AreEqual(st.TurnNumber, swift.SummonedTurn);
            ctrl.Board.Cell(swift.Row, swift.Col).Button.onClick.Invoke();
            Assert.AreEqual(swift.Uid, ctrl.Sel.Uid);
            var to = GameEngine.MoveCells(st, swift.Uid)[0];
            ctrl.OnCell(to.r, to.c);
            Assert.AreEqual((to.r, to.c), (swift.Row, swift.Col), "it moved");
            Assert.IsTrue(swift.Acted);
            Assert.IsFalse(ctrl.ComputeHighlights().Selectable.Contains(Key(swift)), "one action a turn, as for every unit");
        }

        [UnityTest]
        public IEnumerator Trap_IsPutDownOnShow_ListedOnItsPile_AndTurnedFaceUpWhenItTakesEffect()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var show = ctrl.PlayedCard;
            var trapCard = Make(CardType.Action, "Trap Shot", CardKeyword.Trap, EffectKind.Damage, 1, EffectTarget.Enemy);
            var trap = Give(ctrl, trapCard);
            string myName = st.Players[ME].Name, botName = st.Players[BOT].Name;

            // my trap on show: face up, under "วางกับดัก", aimed at nothing
            ctrl.Feel.MyCardShowTime = 5f;
            ctrl.OnHandCard(trap, trapCard, true);
            Assert.IsNotNull(st.Pending, "no target to pick: announced at once");
            Assert.IsTrue(show.IsShowing);
            Assert.AreEqual("Trap Shot", show.ShownName);
            Assert.AreEqual(myName + KeywordText.TrapSetTitle, show.TitleText.text);
            StringAssert.Contains("Trap Shot", ctrl.HintText.text);
            StringAssert.Contains(botName, ctrl.HintText.text);
            AssertHintFits(ctrl, "my trap on show");
            var h = ctrl.ComputeHighlights();
            Assert.AreEqual(-1, h.Aim);
            Assert.AreEqual(0, h.Place.Count + h.Target.Count);

            // the same card as the bot's: face down, nothing says which card it is
            var mine = st.Pending;
            st.Pending = new PendingCard { Player = BOT, Inst = mine.Inst, Action = mine.Action };
            ctrl.Render();
            Assert.AreEqual(KeywordText.HiddenTrapName, show.ShownName);
            Assert.AreEqual(botName + KeywordText.TrapSetTitle, show.TitleText.text);
            Assert.IsFalse(show.Card.CostRoot.activeSelf || show.Card.StatsRoot.activeSelf || show.Card.ArtImage.enabled);
            Assert.IsFalse(ctrl.HintText.text.Contains("Trap Shot") || show.Card.RulesText.text.Contains("Trap Shot") || show.Card.TypeText.text.Contains("Shot"));
            Assert.IsTrue(FitsItsBox(show.Card), "the text of a face-down trap fits the card on show");
            AssertHintFits(ctrl, "the bot's trap on show");
            st.Pending = mine;
            ctrl.Render();
            Assert.AreEqual("Trap Shot", show.ShownName);

            // the next input ends the show (with Queue During Show off; on, it would go into the queue): the trap lies there now
            ctrl.Feel.QueueDuringShow = false;
            var mySoul = st.SoulOf(ME);
            ctrl.OnCell(mySoul.Row, mySoul.Col);
            Assert.IsNull(st.Pending);
            Assert.AreEqual(1, me.Traps.Count);
            Assert.AreEqual(0, me.Actived.Count);
            Assert.IsFalse(show.IsShowing);

            // its pile says so (the TRAP pile, TRAPS.md): mine by name, of the bot's only how many lie there
            Assert.AreEqual("1", ctrl.TrapMe.CountText.text);
            StringAssert.Contains("กับดักที่วางไว้ 1 ใบ", ctrl.TrapMe.Tooltip.Text);
            StringAssert.Contains("Trap Shot", ctrl.TrapMe.Tooltip.Text);
            StringAssert.Contains("เมื่อเริ่มเทิร์นของ" + botName, ctrl.TrapMe.Tooltip.Text, "and what it waits for");
            Assert.IsFalse(ctrl.ActivedMe.Tooltip.Text.Contains("กับดัก"), "the Actived zone holds the traps that took effect, not these");
            Assert.IsFalse(ctrl.ActivedBot.Tooltip.Text.Contains("กับดัก"));
            Assert.IsFalse(ctrl.KilledMe.Tooltip.Text.Contains("กับดัก"), "the Killed zone has nothing to do with traps");
            st.Players[BOT].Traps.Add(new CardInstance(st.NextIid++, trapCard.cardId));
            ctrl.Render();
            Assert.AreEqual("1", ctrl.TrapBot.CountText.text);
            StringAssert.Contains("คว่ำอยู่ 1 ใบ ไม่รู้ว่าเป็นใบไหน", ctrl.TrapBot.Tooltip.Text);
            Assert.IsFalse(ctrl.TrapBot.Tooltip.Text.Contains("Trap Shot"));
            st.Players[BOT].Traps.Clear();
            ctrl.Render();

            // my turn ends: the trap takes effect as the bot's turn begins, face up on show for a moment
            ctrl.Feel.QueueDuringShow = true;
            ctrl.Feel.TrapShowTime = 0.4f;   // its show has its own time (Trap Show Time), whatever the cards' times are
            ctrl.BotDelay = 2f;   // the bot's first move comes after the show
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            int botUnitsHp = 0;
            foreach (var u in GameEngine.UnitsOf(st, BOT)) botUnitsHp += u.Hp;
            int botUnits = GameEngine.UnitsOf(st, BOT).Count;
            Assert.IsTrue(ctrl.DoAction(GameAction.EndTurn()));
            Assert.AreEqual(0, me.Traps.Count);
            Assert.AreEqual(trap.Iid, me.Actived[me.Actived.Count - 1].Iid, "it went to my Actived zone");
            int after = 0;
            foreach (var u in GameEngine.UnitsOf(st, BOT)) after += u.Hp;
            Assert.IsTrue(after < botUnitsHp || GameEngine.UnitsOf(st, BOT).Count < botUnits, "one unit of the bot was hit");
            Assert.IsNotNull(ctrl.ShownTrap);
            Assert.AreEqual(trapCard.cardId, ctrl.ShownTrap.Cid);
            Assert.IsTrue(show.IsShowing);
            Assert.AreEqual("Trap Shot", show.ShownName);
            Assert.AreEqual(myName + KeywordText.TrapSprungTitle, show.TitleText.text);
            Assert.IsTrue(st.Log.Exists(l => l.Kind == LogKind.Keyword && l.Msg.EndsWith("ทำงาน: Trap Shot")), "now the log names the trap");

            // and is put away by itself
            float timeout = 3f;
            while (ctrl.ShownTrap != null && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsNull(ctrl.ShownTrap, "the show of a trap ends by itself");
            Assert.IsFalse(show.IsShowing);
        }

        [UnityTest]
        public IEnumerator Trap_WithACondition_WaitsForIt_AndIsTurnedFaceUpWhenItHappens()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var bot = st.Players[BOT];
            var show = ctrl.PlayedCard;
            string botName = bot.Name;
            // Trap, Summon, Trigger Unit: 1 damage to the unit the bot summons
            var trapCard = Make(CardType.Action, "Summon Trap", CardKeyword.Trap, EffectKind.Damage, 1, EffectTarget.Enemy);
            trapCard.trapCondition = TrapCondition.Summon; trapCard.autoTarget = AutoTarget.TriggerUnit;
            var trap = Give(ctrl, trapCard);

            // the card names its keyword and no more: what it waits for is said by the hint once it is put down (and by its Effect text, if the card has one)
            ctrl.Preview.ShowCard(trapCard, "ในมือของคุณ");
            Assert.IsFalse(ctrl.Preview.Face.DescriptionText.gameObject.activeSelf);
            Assert.IsFalse(ctrl.Preview.Face.RulesText.text.Contains(KeywordDefinition.TrapWhen(TrapCondition.Summon)));

            // on show: the hint says it about this game; a trap that lies face down does not say it
            ctrl.Feel.MyCardShowTime = 5f;
            ctrl.OnHandCard(trap, trapCard, true);
            Assert.IsNotNull(st.Pending);
            string waits = "เมื่อ" + botName + "อัญเชิญ";
            StringAssert.Contains(waits, ctrl.HintText.text);
            AssertHintFits(ctrl, "my trap with a condition on show");
            var mine = st.Pending;
            st.Pending = new PendingCard { Player = BOT, Inst = mine.Inst, Action = mine.Action };
            ctrl.Render();
            Assert.IsFalse(ctrl.HintText.text.Contains("อัญเชิญ") || show.Card.RulesText.text.Contains("อัญเชิญ"), "what the bot's trap waits for is not said");
            StringAssert.Contains(me.Name, ctrl.HintText.text, "only whose turn it waits for");
            Assert.IsTrue(FitsItsBox(show.Card), "the text of a face-down trap fits the card on show");
            AssertHintFits(ctrl, "the bot's trap on show");
            st.Pending = mine;
            ctrl.Render();
            var mySoul = st.SoulOf(ME);
            ctrl.Feel.QueueDuringShow = false;   // so that the next input ends the show (on, it would go into the queue)
            ctrl.OnCell(mySoul.Row, mySoul.Col);   // the next input ends the show
            ctrl.Feel.QueueDuringShow = true;
            Assert.IsNull(st.Pending);
            Assert.AreEqual(1, me.Traps.Count);
            StringAssert.Contains(waits, ctrl.TrapMe.Tooltip.Text, "its pile says what it waits for");
            // whatever a trap waits for, its line in the tooltip is not too wide for the box (a name as long as "Just Acting")
            var tip = Object.FindFirstObjectByType<TooltipView>(FindObjectsInactive.Include);
            Assert.IsNotNull(tip);
            float inner = tip.MaxWidth - 2f * tip.Padding.x;
            foreach (var condition in KeywordDefinition.TrapConditions)
            {
                trapCard.trapCondition = condition;
                foreach (string line in ZoneText.TrapLines(st, ME, ME).Split('\n'))
                {
                    float wide = tip.Text.GetPreferredValues(line).x;
                    if (line.Length > 0) Debug.Log("trap line " + condition + ": " + wide + " of " + inner + " wide: " + line);
                    Assert.LessOrEqual(wide, inner, condition + ": the tooltip would break the line \"" + line + "\"");
                }
            }
            trapCard.trapCondition = TrapCondition.Summon;

            // my turn ends and the bot's begins: this trap stays where it lies
            Give(ctrl, Make(CardType.Monster, "Bot Dog", CardKeyword.None), BOT);
            bot.MaxD = 8;   // enough D for whatever monster comes first in its hand
            ctrl.Feel.TrapShowTime = 1f;
            ctrl.BotDelay = 0.3f;
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            int killed = bot.Killed.Count;
            Assert.IsTrue(ctrl.DoAction(GameAction.EndTurn()));
            Assert.AreEqual(BOT, st.Current);
            Assert.AreEqual(1, me.Traps.Count, "the bot's turn began: this trap waits for a summon");
            Assert.IsNull(ctrl.ShownTrap);
            Assert.IsFalse(show.IsShowing);

            // the bot summons a monster: now the trap is turned face up and hits what came
            float timeout = 10f;
            while (me.Traps.Count > 0 && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(0, me.Traps.Count, "the bot summoned a monster in its turn");
            Assert.AreEqual(trap.Iid, me.Actived[me.Actived.Count - 1].Iid, "it went to my Actived zone");
            Assert.IsNotNull(ctrl.ShownTrap);
            Assert.AreEqual(trapCard.cardId, ctrl.ShownTrap.Cid);
            Assert.IsTrue(show.IsShowing);
            Assert.AreEqual("Summon Trap", show.ShownName);
            Assert.AreEqual(me.Name + KeywordText.TrapSprungTitle, show.TitleText.text);
            Assert.IsTrue(st.Log.Exists(l => l.Kind == LogKind.Keyword && l.Msg.EndsWith("ทำงาน: Summon Trap")));
            bool hit = bot.Killed.Count > killed;
            foreach (var u in GameEngine.UnitsOf(st, BOT))
                if (!u.IsSoul && u.SummonedTurn == st.TurnNumber && u.Hp < u.MaxHp) hit = true;
            Assert.IsTrue(hit, "the unit that was summoned took the damage");

            timeout = 3f;
            while (ctrl.ShownTrap != null && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsNull(ctrl.ShownTrap, "the show of a trap ends by itself");
        }

        [UnityTest]
        public IEnumerator QueueDuringShow_MovesMadeWhileACardIsOnShow_AreDoneInOrder_EachCardShownWhole_AndTheBotWaits()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var show = ctrl.PlayedCard;
            Assert.IsTrue(ctrl.Feel.QueueDuringShow, "on in the scene");
            var trapCard = Make(CardType.Action, "Wait Trap", CardKeyword.Trap, EffectKind.Damage, 1, EffectTarget.Enemy);
            var dogCard = Make(CardType.Monster, "Queue Dog", CardKeyword.None);
            var first = Give(ctrl, trapCard);
            var second = Give(ctrl, trapCard);
            var dog1 = Give(ctrl, dogCard);
            var dog2 = Give(ctrl, dogCard);
            var mySoul = st.SoulOf(ME);
            var free = GameEngine.PlaceCells(st, ME);
            Assert.Greater(free.Count, 1);
            var cell = free[0];
            const float time = 0.6f;
            ctrl.Feel.MyCardShowTime = time;
            ctrl.Feel.TrapShowTime = time;

            // my card on show: the hand stays lit, and what I play meanwhile goes into the queue
            ctrl.OnHandCard(first, trapCard, true);
            float start = Time.time;
            Assert.IsNotNull(st.Pending);
            Assert.IsTrue(ctrl.ShowHoldsGame);
            CardView last = null;
            foreach (var view in ctrl.Hand.Content.GetComponentsInChildren<CardView>(false)) last = view;
            Assert.IsNotNull(last);
            Assert.AreEqual(1f, last.Group.alpha, "the hand is not dimmed while a card is on show");
            Assert.IsTrue(ctrl.CanStillAct(), "the phase button does not turn pink");
            ctrl.OnHandCard(second, trapCard, true);
            Assert.AreEqual(first.Iid, st.Pending.Inst.Iid, "the card on show is still the first one");
            Assert.AreEqual(1, ctrl.Queued.Count, "the second card is in the queue");
            Assert.AreEqual(second.Iid, ctrl.Queued[0].Iid);
            Assert.IsNotNull(me.FindInHand(second.Iid), "in the game it is still in the hand until its turn comes");
            Assert.IsFalse(ctrl.DoAction(GameAction.Play(second.Iid)), "the same card only once");
            Assert.AreEqual(GameController.AlreadyQueuedReason, ctrl.HintText.text);
            ctrl.OnHandCard(dog1, dogCard, true);
            ctrl.OnCell(cell.r, cell.c);
            Assert.AreEqual(2, ctrl.Queued.Count, "a monster too, on its cell");
            Assert.AreEqual(ActionType.Summon, ctrl.Queued[1].Type);
            Assert.IsNull(st.UnitAt(cell.r, cell.c), "not on the board yet");
            int views = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false).Length;
            Assert.AreEqual(me.Hand.Count - 2, views, "the cards of the queue have left the hand on screen");
            Assert.AreEqual("D " + (me.D - 2) + "/" + me.MaxD, ctrl.TurnPanel.DText.text, "and their D counts as spent");
            StringAssert.EndsWith(GameController.QueueNoteOf(2), show.TitleText.text, "the card on show says how many wait");

            // another monster cannot be put on the cell the first one waits for
            ctrl.OnHandCard(dog2, dogCard, true);
            var marks = ctrl.ComputeHighlights();
            Assert.Greater(marks.Place.Count, 0, "the cells to pick are shown while the card is on show");
            Assert.IsFalse(marks.Place.Contains(Highlights.Key(cell.r, cell.c)), "not the cell of the monster in the queue");
            Assert.AreEqual(free.Count - 1, marks.Place.Count);
            ctrl.OnCell(cell.r, cell.c);
            Assert.AreEqual(2, ctrl.Queued.Count, "a click on that cell queues nothing");
            Assert.IsTrue(ctrl.Sel.IsNone);

            // looking does not end the show
            ctrl.ToggleItemMenu();
            Assert.IsTrue(ctrl.ItemMenu.IsOpen, "the bag opens to be looked at");
            ctrl.ToggleItemMenu();
            Assert.IsFalse(ctrl.ItemMenu.IsOpen);
            Assert.AreEqual(first.Iid, st.Pending.Inst.Iid, "looking did not end the show");

            // the phase button goes into the queue too; after it nothing more can be queued
            ctrl.OnPhaseButton();
            Assert.AreEqual(Phase.Act, st.Phase, "not yet");
            Assert.AreEqual(3, ctrl.Queued.Count);
            Assert.AreEqual(ActionType.EndAct, ctrl.Queued[2].Type);
            StringAssert.Contains("Fight phase", ctrl.HintText.text);
            AssertHintFits(ctrl, "the phase button in the queue");
            Assert.IsFalse(ctrl.DoAction(GameAction.Play(dog2.Iid)));
            Assert.AreEqual(GameController.ShowWaitReason, ctrl.HintText.text);
            Assert.AreEqual(3, ctrl.Queued.Count);

            // each card of the queue is shown for its whole time, one after the other, and then the phase changes
            float timeout = 3f;
            while (st.Pending != null && st.Pending.Inst.Iid == first.Iid && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.GreaterOrEqual(Time.time - start, time - 0.05f, "the first card was shown whole");
            Assert.AreEqual(1, me.Traps.Count, "and took effect");
            Assert.IsNotNull(st.Pending, "then the next card of the queue is on show");
            Assert.AreEqual(second.Iid, st.Pending.Inst.Iid);
            Assert.AreEqual(2, ctrl.Queued.Count);
            StringAssert.EndsWith(GameController.QueueNoteOf(2), show.TitleText.text);
            start = Time.time;
            timeout = 3f;
            while (st.Pending != null && st.Pending.Inst.Iid == second.Iid && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.GreaterOrEqual(Time.time - start, time - 0.05f, "the second card was shown whole");
            Assert.AreEqual(2, me.Traps.Count);
            Assert.IsNotNull(st.Pending);
            Assert.AreEqual(dog1.Iid, st.Pending.Inst.Iid, "then the monster");
            Assert.AreEqual(Phase.Act, st.Phase, "the phase button waits for its turn");
            start = Time.time;
            timeout = 3f;
            while (st.Pending != null && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.GreaterOrEqual(Time.time - start, time - 0.05f, "the monster was shown whole");
            Assert.IsNotNull(st.UnitAt(cell.r, cell.c), "the monster is on its cell");
            Assert.AreEqual(Phase.Fight, st.Phase, "and then the phase button was carried out");
            Assert.AreEqual(0, ctrl.Queued.Count);
            Assert.IsFalse(ctrl.ShowHoldsGame);
            Assert.IsFalse(show.IsShowing);
            Assert.AreEqual("D " + me.D + "/" + me.MaxD, ctrl.TurnPanel.DText.text);

            // a trap of the bot's on show in my turn holds my moves as well; a move that cannot be done
            // any more when its turn comes is dropped, and the hint says why
            Assert.AreEqual(0f, ctrl.Feel.BotCardShowTime, "the bot's cards are not shown here: a trap has its own time (Trap Show Time)");
            st.Events.Add(new GameEvent { Type = GameEventType.TrapSprung, Player = BOT, Cid = trapCard.cardId, Uid = mySoul.Uid, R = mySoul.Row, C = mySoul.Col });
            ctrl.Render();
            Assert.IsNotNull(ctrl.ShownTrap);
            Assert.IsTrue(ctrl.ShowHoldsGame);
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)), "into the queue");
            timeout = 3f;
            while (ctrl.ShownTrap != null && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.IsNull(ctrl.ShownTrap);
            Assert.AreEqual(0, ctrl.Queued.Count);
            StringAssert.StartsWith(GameController.QueueDroppedPrefix, ctrl.HintText.text, "a draw in the Fight phase is dropped");
            Assert.AreEqual(UiTheme.Soul, ctrl.HintText.color, "in red");
            AssertHintFits(ctrl, "a move dropped from the queue");

            // the turn is ended during a show: the bot's turn begins once the show is over
            st.Events.Add(new GameEvent { Type = GameEventType.TrapSprung, Player = BOT, Cid = trapCard.cardId, Uid = mySoul.Uid, R = mySoul.Row, C = mySoul.Col });
            ctrl.Render();
            start = Time.time;
            ctrl.BotDelay = 0.01f;
            ctrl.OnPhaseButton();
            Assert.AreEqual(1, ctrl.Queued.Count);
            Assert.AreEqual(ActionType.EndTurn, ctrl.Queued[0].Type);
            StringAssert.Contains("จบเทิร์นแล้ว", ctrl.HintText.text);
            AssertHintFits(ctrl, "the turn ended into the queue");
            int frames = 0;
            timeout = 3f;
            while (ctrl.ShownTrap != null && ctrl.ShownTrap.Player == BOT && timeout > 0f)
            {
                Assert.AreEqual(ME, st.Current, "still my turn while the show is on");
                frames++;
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.Greater(frames, 1);
            Assert.GreaterOrEqual(Time.time - start, time - 0.05f, "after the whole show");
            Assert.AreEqual(BOT, st.Current, "then my turn ended");
            Assert.AreEqual(0, ctrl.Queued.Count);

            // my traps take effect as the bot's turn begins: the bot waits for their whole show before its first move
            Assert.IsNotNull(ctrl.ShownTrap, "one of my traps is on show");
            Assert.AreEqual(ME, ctrl.ShownTrap.Player);
            start = Time.time;
            var phase = st.Phase;
            int log = st.Log.Count;
            frames = 0;
            timeout = 4f;
            while (ctrl.ShownTrap != null && timeout > 0f)
            {
                Assert.AreEqual(phase, st.Phase, "the bot has not moved yet");
                Assert.AreEqual(log, st.Log.Count, "nothing new in the log");
                frames++;
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNull(ctrl.ShownTrap);
            Assert.Greater(frames, 1);
            Assert.GreaterOrEqual(Time.time - start, time - 0.05f);
            timeout = 3f;
            while (st.Log.Count == log && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.Greater(st.Log.Count, log, "then the bot plays on");
        }

        [UnityTest]
        public IEnumerator PurpleSoul_MayNotPickAUnitWithFear_AndHasToPickAFamousOne()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            DeckChoice.StarterSoul = SoulColor.Purple;
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            Assert.AreEqual(SoulColor.Purple, me.Soul);
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            Assert.AreEqual(Phase.Fight, st.Phase);
            var bar = ctrl.SoulBar;
            var botSoul = st.SoulOf(BOT);
            var freeBot = GameEngine.PlaceCells(st, BOT);
            var scared = Put(ctrl, Make(CardType.Monster, "Fear Dog", CardKeyword.Fear), BOT, freeBot[0].r, freeBot[0].c, 0);
            Assert.Greater(me.Hand.Count, 1);

            // the skill, a card to throw away: now the aim
            bar.Buttons[0].onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.PickCard, ctrl.SoulSkillStep);
            ctrl.Hand.Content.GetComponentsInChildren<CardView>(false)[0].Button.onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.PickAim, ctrl.SoulSkillStep);

            // Fear: no frame on that unit; a click on it picks nothing and says why
            var h = ctrl.ComputeHighlights();
            Assert.IsTrue(h.Choosing);
            Assert.IsFalse(h.Target.Contains(Key(scared)), "the bot's unit with Fear cannot be picked");
            Assert.IsTrue(h.Target.Contains(Key(botSoul)));
            Assert.AreEqual(st.Units.Count - 1, h.Target.Count, "every other unit can");
            ctrl.OnCell(scared.Row, scared.Col);
            StringAssert.StartsWith(GameEngine.FearTargetReason, ctrl.HintText.text);
            AssertHintFits(ctrl, "purple: a unit with Fear was clicked");
            Assert.AreEqual(GameController.SoulStep.PickAim, ctrl.SoulSkillStep, "the skill is still being put together");
            Assert.IsFalse(ctrl.ComputeHighlights().Picked.Contains(Key(scared)));
            Assert.IsFalse(bar.CanPress(0), "nothing is picked");

            // Famous: that unit and nothing else
            var star = Put(ctrl, Make(CardType.Monster, "Famous Dog", CardKeyword.Famous), BOT, freeBot[1].r, freeBot[1].c, 0);
            h = ctrl.ComputeHighlights();
            Assert.AreEqual(1, h.Target.Count);
            Assert.IsTrue(h.Target.Contains(Key(star)));
            ctrl.OnCell(botSoul.Row, botSoul.Col);
            StringAssert.StartsWith(GameEngine.FamousTargetReason, ctrl.HintText.text);
            AssertHintFits(ctrl, "purple: a unit that is not the Famous one was clicked");
            Assert.IsFalse(bar.CanPress(0));
            // the hint of the step says so, whatever card is thrown away
            var views = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false);
            for (int i = views.Length - 1; i >= 0; i--)
            {
                views[i].Button.onClick.Invoke();
                Assert.AreEqual(GameController.SoulStep.PickAim, ctrl.SoulSkillStep);
                StringAssert.Contains("Famous", ctrl.HintText.text);
                StringAssert.Contains(st.Cards[me.Hand[i].Cid].cardName, ctrl.HintText.text);
                AssertHintFits(ctrl, "purple: the aim has to be a Famous unit, card " + i);
            }

            // the Famous unit: picked, confirmed, forbidden to move
            ctrl.OnCell(star.Row, star.Col);
            Assert.IsTrue(ctrl.ComputeHighlights().Picked.Contains(Key(star)));
            Assert.IsTrue(bar.CanPress(0));
            int hand = me.Hand.Count;
            bar.Buttons[0].onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.None, ctrl.SoulSkillStep);
            Assert.AreEqual(hand - 1, me.Hand.Count, "the card was thrown away");
            Assert.IsTrue(GameEngine.IsRootedForNow(st, star));
            Assert.IsFalse(GameEngine.IsRootedForNow(st, botSoul));
        }
#endif
    }
}
