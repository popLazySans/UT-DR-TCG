// SoulSceneTests.cs — proves the five Souls can be played through the Game scene's own UI:
// the Soul bar says what the player's Soul can do and does it, the cells and the card preview
// show the Soul's picture and the states a skill leaves behind, and the Souls of a game come
// from the choice made in the deck builder (DeckChoice) or from the controller's own fields.
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.PlayMode
{
    public class SoulSceneTests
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
            Assert.IsTrue(ctrl.enabled);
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

        /// <summary>
        /// A seed-7 game with these Souls, brought to the player's first Fight phase: the bot played
        /// its first turn (it summons a monster into the lane of my Soul), I drew a card and, if
        /// asked, summoned the first monster I can pay for.
        /// </summary>
        private static IEnumerator StartFight(GameController ctrl, SoulColor mine, SoulPick bot = SoulPick.Red, bool summon = false)
        {
            DeckChoice.StarterSoul = mine;
            DeckChoice.BotSoul = bot;
            ctrl.Seed = 7;
            ctrl.NewGame();
            float timeout = 5f;
            while ((ctrl.BotBusy || ctrl.State.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            var st = ctrl.State;
            Assert.AreEqual(ME, st.Current, "the bot's first turn is over");
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
            var me = st.Players[ME];
            if (summon)
            {
                CardInstance monster = null;
                foreach (var inst in me.Hand)
                    if (st.Cards[inst.Cid].cardType == CardType.Monster && me.D >= st.Cards[inst.Cid].Cost) { monster = inst; break; }
                Assert.IsNotNull(monster, "seed 7 deals a monster I can pay for");
                var free = GameEngine.PlaceCells(st, ME);
                Assert.IsTrue(ctrl.DoAction(GameAction.Summon(monster.Iid, free[0].r, free[0].c)));
            }
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            Assert.AreEqual(Phase.Fight, st.Phase);
            Assert.AreEqual(mine, me.Soul, "the Soul chosen for the starter deck is the player's");
        }

        private static Rect WorldRect(Component c)
        {
            var corners = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(corners);
            return new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
        }

        private static void AssertHintFits(GameController ctrl, string what)
        {
            var hint = ctrl.HintText;
            hint.ForceMeshUpdate();
            Assert.LessOrEqual(hint.textInfo.lineCount, 4, what + ": lines of \"" + hint.text + "\"");
            Assert.LessOrEqual(hint.preferredHeight, hint.rectTransform.rect.height + 0.5f, what + ": the hint fits its box");
        }

        [UnityTest]
        public IEnumerator SoulBar_ShowsTheSoulAndTheButtonsOfItsColour()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            var bar = ctrl.SoulBar;
            var labels = new Dictionary<SoulColor, string[]>
            {
                { SoulColor.Red, new[] { "เดิน", null } },
                { SoulColor.Yellow, new[] { "ยิง", "เดิน" } },
                { SoulColor.Purple, new[] { "ใช้สกิล", null } },
                { SoulColor.Green, new[] { "ตั้งโล่", null } },
                { SoulColor.Cyan, new[] { "จั่วเด็ค", null } },   // no "จั่วไอเทม": the items are in the item menu, not drawn
            };
            string botName = SoulDefinition.Get(SoulColor.Red).Name;
            foreach (var def in SoulDefinition.All)
            {
                yield return StartFight(ctrl, def.Color);
                var st = ctrl.State;
                string what = def.Id + ": ";
                Assert.AreEqual(SoulColor.Red, st.Players[BOT].Soul, what + "the bot's Soul is the one chosen for it");
                var soul = st.SoulOf(ME);
                var botSoul = st.SoulOf(BOT);
                Assert.AreEqual(def.Color, soul.SoulColor);

                // the picture of the colour: on the cell, on the bar, on the Soul's card in the preview
                var art = ctrl.Souls.ArtOf(def.Color);
                Assert.IsNotNull(art, what + "the Soul Library has its picture");
                Assert.AreSame(art, ctrl.Board.Cell(soul.Row, soul.Col).ArtImage.sprite, what + "its cell shows the picture of its colour");
                Assert.AreSame(ctrl.Souls.ArtOf(SoulColor.Red), ctrl.Board.Cell(botSoul.Row, botSoul.Col).ArtImage.sprite, what + "the bot's cell shows the bot's colour");
                Assert.AreSame(art, bar.ArtImage.sprite, what + "the Soul bar shows it");
                Assert.IsTrue(bar.ArtImage.enabled);

                // what the skill costs, and what it does on the pointer
                Assert.AreEqual(def.CostText, bar.CostText.text, what + "cost on the bar");
                StringAssert.Contains(def.Name, bar.InfoTooltip.Text);
                StringAssert.Contains(SoulText.Detail(def.Color), bar.InfoTooltip.Text);

                // the buttons of the colour, all of them ready in this game
                Assert.AreEqual(labels[def.Color][0], bar.LabelOf(0), what + "left button");
                Assert.AreEqual(labels[def.Color][1], bar.LabelOf(1), what + "right button");
                Canvas.ForceUpdateCanvases();
                yield return null;
                var barRect = WorldRect(bar);
                for (int i = 0; i < SoulBarView.ButtonCount; i++)
                {
                    if (labels[def.Color][i] == null) { Assert.IsFalse(bar.Buttons[i].gameObject.activeSelf, what + "no second button"); continue; }
                    Assert.IsTrue(bar.CanPress(i), what + "\"" + bar.LabelOf(i) + "\" can be pressed: " + bar.Tooltips[i].Text);
                    StringAssert.Contains(bar.LabelOf(i), bar.Tooltips[i].Text, what + "the tooltip names the button");
                    var label = bar.Labels[i];
                    label.ForceMeshUpdate();
                    Assert.AreEqual(1, label.textInfo.lineCount, what + "a button label is one line");
                    var button = WorldRect(bar.Buttons[i]);
                    var ink = WorldRect(label);
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.01f, what + "\"" + label.text + "\" fits its button");
                    Assert.IsTrue(ink.xMin >= button.xMin - 0.01f && ink.xMax <= button.xMax + 0.01f, what + "the label stays inside its button");
                    Assert.IsTrue(button.xMin >= barRect.xMin - 0.01f && button.xMax <= barRect.xMax + 0.01f, what + "the button stays inside the bar");
                }
                bar.CostText.ForceMeshUpdate();
                Assert.IsFalse(bar.CostText.isTextTruncated, what + "the cost is not cut short");
                Assert.LessOrEqual(bar.CostText.preferredWidth, bar.CostText.rectTransform.rect.width + 0.01f, what + "the cost fits beside the buttons");

                // selected, the Soul's card is in the preview with its name and its skill
                ctrl.Board.Cell(soul.Row, soul.Col).Button.onClick.Invoke();
                Assert.AreEqual(def.Name, ctrl.Preview.ShownName, what + "the preview names the Soul by its colour");
                Assert.AreSame(art, ctrl.Preview.Face.ArtImage.sprite);
                StringAssert.Contains(SoulText.Detail(def.Color), ctrl.Preview.Face.RulesText.text);
                StringAssert.Contains(def.CostText, ctrl.Preview.Face.RulesText.text);
                AssertHintFits(ctrl, what + "hint of the selected Soul");
                var rules = ctrl.Preview.Face.RulesText;
                Canvas.ForceUpdateCanvases();
                yield return null;
                rules.ForceMeshUpdate();
                Assert.LessOrEqual(rules.preferredHeight, rules.rectTransform.rect.height + 0.5f, what + "the text of the Soul's card fits its box");

                // every state a skill can leave on a Soul at once: the card still fits, the two plates of
                // its cell stand side by side inside the tile
                int until = st.TurnNumber + 1;
                soul.RootedUntil = until; soul.AnchoredUntil = until; soul.Shield = 2; soul.ShieldUntil = until;
                ctrl.Render();
                StringAssert.Contains(GameEngine.RootedReason, rules.text);
                StringAssert.Contains(SoulText.ShieldTag + " 2", rules.text);
                Canvas.ForceUpdateCanvases();
                yield return null;
                rules.ForceMeshUpdate();
                Assert.LessOrEqual(rules.preferredHeight, rules.rectTransform.rect.height + 0.5f, what + "the text of the Soul's card fits its box with every state on it");
                var cell = ctrl.Board.Cell(soul.Row, soul.Col);
                Assert.IsTrue(cell.RootedRoot.activeSelf, what + "the plate of a unit that may not move");
                Assert.IsTrue(cell.GuardRoot.activeSelf, what + "the plate of the shield");
                Canvas.ForceUpdateCanvases();
                yield return null;
                var tile = WorldRect(cell.UnitRoot.transform);
                var left = WorldRect(cell.RootedRoot.transform);
                var right = WorldRect(cell.GuardRoot.transform);
                var row = WorldRect(cell.RootedRoot.transform.parent);
                Assert.GreaterOrEqual(left.xMin, row.xMin - 0.01f, what + "the left plate starts inside the row of plates");
                Assert.LessOrEqual(right.xMax, row.xMax + 0.01f, what + "the right plate ends inside the row of plates");
                Assert.IsTrue(row.xMin >= tile.xMin - 0.01f && row.xMax <= tile.xMax + 0.01f, what + "and the row lies inside the tile");
                Assert.LessOrEqual(left.xMax, right.xMin + 0.01f, what + "the two plates do not overlap");
                var picture = WorldRect(cell.ArtImage);
                Assert.Greater(left.yMax, picture.yMin, what + "the plates lie on the lower edge of the picture");
                Assert.Less(left.yMax, picture.center.y, what + "and leave its upper half free");
                Assert.Greater(cell.RootedRoot.transform.parent.GetSiblingIndex(), cell.Threat.transform.GetSiblingIndex(),
                    what + "the plates lie over the red frame of a Soul in an attack line, which would cover their ends");
                // they are not part of the unit tile: a cell the Soul has left must hide them itself
                int oldCol = soul.Col, newCol = soul.Col > 0 ? soul.Col - 1 : soul.Col + 1;
                Assert.AreEqual(0, st.Board[soul.Row, newCol], what + "the cell beside the Soul is empty");
                st.Board[soul.Row, oldCol] = 0; st.Board[soul.Row, newCol] = soul.Uid; soul.Col = newCol;
                ctrl.Render();
                Assert.IsFalse(cell.RootedRoot.activeSelf || cell.GuardRoot.activeSelf, what + "an empty cell shows no plates");
                Assert.IsTrue(ctrl.Board.Cell(soul.Row, newCol).GuardRoot.activeSelf, what + "the plates went with the Soul");
                st.Board[soul.Row, newCol] = 0; st.Board[soul.Row, oldCol] = soul.Uid; soul.Col = oldCol;
                ctrl.Render();

                // the log says which Souls play
                string line = def.Name + "ของ" + GameController.Names[ME] + " · " + botName + "ของ" + GameController.Names[BOT];
                Assert.IsTrue(st.Log.Exists(l => l.Kind == LogKind.Soul && l.Msg == line), what + "the log has \"" + line + "\"");
            }
        }

        [UnityTest]
        public IEnumerator SoulBar_AButtonThatCannotBePressed_IsGreyAndSaysWhy()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            var bar = ctrl.SoulBar;
            var yellow = SoulDefinition.Get(SoulColor.Yellow);

            // the bot's turn (seed 7 lets it start), then my Draw and Act phase: not yet
            DeckChoice.StarterSoul = SoulColor.Yellow;
            ctrl.Seed = 7;
            ctrl.NewGame();
            var st = ctrl.State;
            Assert.AreEqual(BOT, st.Current);
            Assert.IsFalse(bar.CanPress(0));
            Assert.IsFalse(bar.CanPress(1));
            StringAssert.Contains("ยังไม่ถึงเทิร์นของคุณ", bar.Tooltips[0].Text);
            float timeout = 5f;
            while ((ctrl.BotBusy || st.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(Phase.Draw, st.Phase);
            Assert.IsFalse(bar.CanPress(0));
            StringAssert.Contains("เฉพาะใน Fight phase", bar.Tooltips[0].Text);
            Assert.AreEqual(yellow.CostText, bar.CostText.text, "the cost is shown in every phase");
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
            Assert.IsFalse(bar.CanPress(0), "Act phase");
            StringAssert.Contains("เฉพาะใน Fight phase", bar.Tooltips[1].Text);
            yield return null;
            foreach (var g in bar.Buttons[0].GetComponent<ButtonSkin>().Graphics)
                Assert.AreEqual(UiTheme.LineStrong, g.color, "a button that cannot be pressed is grey, not orange");

            // Fight phase: ready, and orange
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            Assert.IsTrue(bar.CanPress(0), bar.Tooltips[0].Text);
            Assert.IsTrue(bar.CanPress(1), bar.Tooltips[1].Text);
            yield return null;
            foreach (var g in bar.Buttons[0].GetComponent<ButtonSkin>().Graphics)
                Assert.AreEqual(UiTheme.Button, g.color, "one that can is orange");
            Assert.IsTrue(ctrl.CanStillAct(), "the skill is something left to do");

            // not enough D: both grey, the tooltip and (if pressed anyway) the hint say so
            var me = st.Players[ME];
            int d = me.D;
            me.D = 0;
            ctrl.Render();
            Assert.IsFalse(bar.CanPress(0));
            Assert.IsFalse(bar.CanPress(1));
            StringAssert.Contains("D ไม่พอ", bar.Tooltips[0].Text);
            StringAssert.Contains("D ไม่พอ", bar.Tooltips[1].Text);
            Assert.IsFalse(ctrl.CanStillAct(), "nothing left to do: the phase button turns pink");
            ctrl.OnSoulButton(0);
            Assert.IsFalse(st.SoulOf(ME).SkillUsed, "the controller refuses as well");
            StringAssert.Contains("D ไม่พอ", ctrl.HintText.text);
            me.D = d;
            ctrl.Render();

            // used: "ใช้แล้ว" instead of the cost, both buttons grey
            bar.Buttons[0].onClick.Invoke();
            Assert.IsTrue(st.SoulOf(ME).SkillUsed);
            Assert.AreEqual("ใช้แล้ว", bar.CostText.text);
            Assert.IsFalse(bar.CanPress(0));
            Assert.IsFalse(bar.CanPress(1));
            StringAssert.Contains("ไปแล้วในเทิร์นนี้", bar.Tooltips[0].Text);

            // cyan: the Soul may not pay its last HP; with the main deck empty there is nothing to draw (items
            // are bought in the shop, and the bag is not drawn from)
            yield return StartFight(ctrl, SoulColor.Cyan);
            st = ctrl.State; me = st.Players[ME];
            Assert.IsTrue(bar.CanPress(0));
            Assert.IsFalse(bar.Buttons[1].gameObject.activeSelf, "no button to draw an item");
            var kept = new List<CardInstance>(me.Deck);
            me.Deck.Clear();
            ctrl.Render();
            me.Bag.Add(new CardInstance(st.NextIid++, CardDatabase.Pie));   // as if bought
            ctrl.Render();
            Assert.AreEqual(0, me.ItemDeck.Count);
            Assert.IsFalse(bar.CanPress(0), "the main deck is empty, the bag does not count");
            StringAssert.Contains("ไม่มีการ์ดเหลือให้จั่ว", bar.Tooltips[0].Text);
            me.Deck.AddRange(kept);
            st.SoulOf(ME).Hp = SoulDefinition.Get(SoulColor.Cyan).CostHp;
            ctrl.Render();
            Assert.IsFalse(bar.CanPress(0));
            Assert.IsFalse(bar.CanPress(1));
            StringAssert.Contains("HP ไม่พอ", bar.Tooltips[0].Text);

            // purple: nothing in hand to throw away
            yield return StartFight(ctrl, SoulColor.Purple);
            st = ctrl.State; me = st.Players[ME];
            Assert.IsTrue(bar.CanPress(0));
            me.Hand.Clear();
            ctrl.Render();
            Assert.IsFalse(bar.CanPress(0));
            StringAssert.Contains("ไม่มีการ์ดในมือให้ทิ้ง", bar.Tooltips[0].Text);
        }

        [UnityTest]
        public IEnumerator RedSoul_WalksFromTheBarOrTheBoard()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            var bar = ctrl.SoulBar;
            yield return StartFight(ctrl, SoulColor.Red);
            var st = ctrl.State;
            var soul = st.SoulOf(ME);
            var walk = GameEngine.SoulWalkCells(st, ME);
            Assert.Greater(walk.Count, 0);

            bar.Buttons[0].onClick.Invoke();   // "เดิน": the same as clicking the Soul
            Assert.AreEqual(SelectionKind.Unit, ctrl.Sel.Kind);
            Assert.AreEqual(soul.Uid, ctrl.Sel.Uid);
            var h = ctrl.ComputeHighlights();
            Assert.AreEqual(walk.Count, h.Move.Count, "the cells it can walk to are marked");
            Assert.IsFalse(h.Choosing);
            StringAssert.Contains("เดิน", ctrl.HintText.text);
            ctrl.Board.Cell(walk[0].r, walk[0].c).Button.onClick.Invoke();
            Assert.AreEqual(walk[0].r, soul.Row);
            Assert.AreEqual(walk[0].c, soul.Col);
            Assert.IsTrue(soul.SkillUsed);
            Assert.AreEqual("ใช้แล้ว", bar.CostText.text);
            Assert.IsFalse(bar.CanPress(0));

            // the bot's Soul selected: my own Soul does not walk on the next click
            yield return StartFight(ctrl, SoulColor.Red);
            st = ctrl.State; soul = st.SoulOf(ME);
            var botSoul = st.SoulOf(BOT);
            walk = GameEngine.SoulWalkCells(st, ME);
            ctrl.Board.Cell(botSoul.Row, botSoul.Col).Button.onClick.Invoke();
            Assert.AreEqual(botSoul.Uid, ctrl.Sel.Uid);
            Assert.AreEqual(0, ctrl.ComputeHighlights().Move.Count, "the bot's Soul shows no cells of mine");
            int row = soul.Row, col = soul.Col;
            ctrl.Board.Cell(walk[0].r, walk[0].c).Button.onClick.Invoke();
            Assert.IsFalse(soul.SkillUsed, "a click on a cell does not move my Soul while the bot's is selected");
            Assert.AreEqual(row, soul.Row);
            Assert.AreEqual(col, soul.Col);
        }

        [UnityTest]
        public IEnumerator YellowSoul_ShootsAndWalks_FromTheBarOrTheBoard()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            var bar = ctrl.SoulBar;
            var def = SoulDefinition.Get(SoulColor.Yellow);

            // "ยิง" on the bar
            yield return StartFight(ctrl, SoulColor.Yellow);
            var st = ctrl.State;
            var me = st.Players[ME];
            var target = GameEngine.SoulShootTarget(st, ME);
            Assert.IsNotNull(target, "seed 7: the bot's first monster stands in the lane of my Soul");
            StringAssert.Contains(target.Name, bar.Tooltips[0].Text, "the tooltip says what the shot would hit");
            int uid = target.Uid, hp = target.Hp, d = me.D;
            int damage = def.Damage + GameEngine.FieldBonus(st);
            bar.Buttons[0].onClick.Invoke();
            Assert.IsTrue(st.SoulOf(ME).SkillUsed, "the shot is the Soul's action of the turn");
            Assert.AreEqual(d - def.CostD, me.D, "it costs D");
            var after = st.GetUnit(uid);
            Assert.AreEqual(Mathf.Max(0, hp - damage), after != null ? after.Hp : 0, "the target took the damage");
            Assert.AreEqual("ใช้แล้ว", bar.CostText.text);

            // the Soul clicked: its lane and its target are shown, a click on the target shoots
            yield return StartFight(ctrl, SoulColor.Yellow);
            st = ctrl.State; me = st.Players[ME];
            var soul = st.SoulOf(ME);
            target = GameEngine.SoulShootTarget(st, ME);
            uid = target.Uid; hp = target.Hp;
            ctrl.Board.Cell(soul.Row, soul.Col).Button.onClick.Invoke();
            var h = ctrl.ComputeHighlights();
            Assert.Greater(h.Line.Count, 0, "the lane of the shot");
            Assert.AreEqual(Highlights.Key(target.Row, target.Col), h.AtkTarget, "what the shot would hit");
            Assert.IsTrue(h.Choosing, "the target is a choice: it has the yellow frame");
            Assert.AreEqual(GameEngine.SoulWalkCells(st, ME).Count, h.Move.Count, "and so are the cells to walk to");
            StringAssert.Contains("ยิง", ctrl.HintText.text);
            AssertHintFits(ctrl, "yellow Soul selected");
            ctrl.Board.Cell(target.Row, target.Col).Button.onClick.Invoke();
            Assert.IsTrue(soul.SkillUsed);
            after = st.GetUnit(uid);
            Assert.AreEqual(Mathf.Max(0, hp - damage), after != null ? after.Hp : 0);

            // "เดิน" on the bar, then a cell: one step, up, down, left or right
            yield return StartFight(ctrl, SoulColor.Yellow);
            st = ctrl.State; me = st.Players[ME]; soul = st.SoulOf(ME);
            d = me.D;
            var walk = GameEngine.SoulWalkCells(st, ME);
            Assert.Greater(walk.Count, 0);
            foreach (var cell in walk)
                Assert.AreEqual(1, Mathf.Abs(cell.r - soul.Row) + Mathf.Abs(cell.c - soul.Col), "no diagonal step for the yellow Soul");
            bar.Buttons[1].onClick.Invoke();
            Assert.AreEqual(soul.Uid, ctrl.Sel.Uid);
            ctrl.Board.Cell(walk[0].r, walk[0].c).Button.onClick.Invoke();
            Assert.AreEqual(walk[0].r, soul.Row);
            Assert.AreEqual(walk[0].c, soul.Col);
            Assert.IsTrue(soul.SkillUsed, "walking is the action of the turn as well");
            Assert.AreEqual(d - def.CostD, me.D);

            // the bot's yellow Soul selected: its lane is shown, nothing of it can be chosen
            yield return StartFight(ctrl, SoulColor.Red, SoulPick.Yellow);
            st = ctrl.State;
            var botSoul = st.SoulOf(BOT);
            Assert.AreEqual(SoulColor.Yellow, botSoul.SoulColor);
            Assert.AreSame(ctrl.Souls.ArtOf(SoulColor.Yellow), ctrl.Board.Cell(botSoul.Row, botSoul.Col).ArtImage.sprite);
            ctrl.Board.Cell(botSoul.Row, botSoul.Col).Button.onClick.Invoke();
            h = ctrl.ComputeHighlights();
            Assert.Greater(h.Line.Count, 0, "the lane the bot's Soul shoots along");
            Assert.AreEqual(0, h.Move.Count);
            Assert.IsFalse(h.Choosing);
        }

        [UnityTest]
        public IEnumerator PurpleSoul_SkillIsPutTogetherStepByStep()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            var bar = ctrl.SoulBar;
            yield return StartFight(ctrl, SoulColor.Purple, SoulPick.Red, true);
            var st = ctrl.State;
            var me = st.Players[ME];
            var soul = st.SoulOf(ME);
            int hand = me.Hand.Count;
            Assert.Greater(hand, 1);
            Unit foe = null;
            foreach (var u in GameEngine.UnitsOf(st, BOT)) if (!u.IsSoul) foe = u;
            Assert.IsNotNull(foe, "seed 7: the bot has a monster on the board");

            // 1. "ใช้สกิล": a card to throw away is asked for; the buttons become confirm and cancel
            Assert.AreEqual(GameController.SoulStep.None, ctrl.SoulSkillStep);
            bar.Buttons[0].onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.PickCard, ctrl.SoulSkillStep);
            Assert.AreEqual("ยืนยัน", bar.LabelOf(0));
            Assert.AreEqual("ยกเลิก", bar.LabelOf(1));
            Assert.IsFalse(bar.CanPress(0), "nothing to confirm yet");
            Assert.IsTrue(bar.CanPress(1));
            StringAssert.Contains("การ์ดในมือ", ctrl.HintText.text);
            AssertHintFits(ctrl, "purple: pick a card");
            var views = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false);
            Assert.AreEqual(hand, views.Length);
            foreach (var view in views) Assert.AreEqual(1f, view.Group.alpha, 0.001f, "any card can be thrown away: none is dimmed");

            // 2. a hand card: it is the one lifted, nothing is thrown away yet; every card's hint fits
            for (int i = views.Length - 1; i >= 0; i--)
            {
                views[i].Button.onClick.Invoke();
                Assert.AreEqual(GameController.SoulStep.PickAim, ctrl.SoulSkillStep);
                StringAssert.Contains(st.Cards[me.Hand[i].Cid].cardName, ctrl.HintText.text, "the hint names the card to throw away");
                AssertHintFits(ctrl, "purple: pick an aim, card " + i);
            }
            var thrown = me.Hand[0];
            Assert.AreEqual(hand, me.Hand.Count);
            Assert.IsFalse(bar.CanPress(0), "a card alone is not enough");
            var h = ctrl.ComputeHighlights();
            Assert.IsTrue(h.Choosing);
            var walk = GameEngine.SoulWalkCells(st, ME);
            Assert.Greater(walk.Count, 0);
            Assert.AreEqual(walk.Count, h.Move.Count, "the cells the Soul can walk to");
            foreach (var cell in walk)
                Assert.IsTrue(cell.r == soul.Row || cell.c == soul.Col, "straight lines only");
            Assert.AreEqual(st.Units.Count, h.Target.Count, "every unit can be kept from moving");
            Assert.AreEqual(0, h.Picked.Count);

            // 3. a cell it cannot walk to: said, nothing picked
            (int r, int c) wrong = (-1, -1);
            for (int r = 0; r < GameState.Rows && wrong.r < 0; r++)
                for (int c = 0; c < GameState.Cols; c++)
                    if (st.Board[r, c] == 0 && !walk.Contains((r, c))) { wrong = (r, c); break; }
            Assert.GreaterOrEqual(wrong.r, 0);
            ctrl.Board.Cell(wrong.r, wrong.c).Button.onClick.Invoke();
            Assert.AreEqual(0, ctrl.ComputeHighlights().Picked.Count);
            Assert.IsFalse(bar.CanPress(0));

            // 4. a unit and a cell: both marked, each let go of by a second click; now it can be confirmed
            ctrl.Board.Cell(foe.Row, foe.Col).Button.onClick.Invoke();
            Assert.IsTrue(ctrl.ComputeHighlights().Picked.Contains(Highlights.Key(foe.Row, foe.Col)));
            Assert.IsTrue(bar.CanPress(0), "a unit to keep from moving is enough");
            var to = walk[walk.Count - 1];
            ctrl.Board.Cell(to.r, to.c).Button.onClick.Invoke();
            Assert.AreEqual(2, ctrl.ComputeHighlights().Picked.Count);
            ctrl.Board.Cell(to.r, to.c).Button.onClick.Invoke();
            Assert.AreEqual(1, ctrl.ComputeHighlights().Picked.Count, "clicked again, the cell is let go of");
            ctrl.Board.Cell(to.r, to.c).Button.onClick.Invoke();
            AssertHintFits(ctrl, "purple: both picked");

            // 5. "ยกเลิก": nothing happened
            bar.Buttons[1].onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.None, ctrl.SoulSkillStep);
            Assert.AreEqual(hand, me.Hand.Count, "no card was thrown away");
            Assert.IsFalse(soul.SkillUsed);
            Assert.IsFalse(GameEngine.IsRooted(st, foe));
            Assert.AreEqual("ใช้สกิล", bar.LabelOf(0));
            Assert.IsNull(bar.LabelOf(1));
            Assert.IsTrue(bar.CanPress(0));

            // 6. the same again, confirmed: the card is gone, the Soul walked, the unit may not move
            bar.Buttons[0].onClick.Invoke();
            ctrl.Hand.Content.GetComponentsInChildren<CardView>(false)[0].Button.onClick.Invoke();
            ctrl.Board.Cell(to.r, to.c).Button.onClick.Invoke();
            ctrl.Board.Cell(foe.Row, foe.Col).Button.onClick.Invoke();
            bar.Buttons[0].onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.None, ctrl.SoulSkillStep);
            Assert.IsTrue(soul.SkillUsed);
            Assert.AreEqual(hand - 1, me.Hand.Count);
            Assert.IsNull(me.FindInHand(thrown.Iid), "the card picked is the one thrown away");
            Assert.AreEqual(to.r, soul.Row);
            Assert.AreEqual(to.c, soul.Col);
            Assert.IsTrue(GameEngine.IsRooted(st, foe));
            var foeCell = ctrl.Board.Cell(foe.Row, foe.Col);
            Assert.IsTrue(foeCell.RootedRoot.activeSelf, "the unit's cell carries the tag");
            Assert.IsFalse(ctrl.Board.Cell(soul.Row, soul.Col).RootedRoot.activeSelf);
            Assert.AreEqual("ใช้แล้ว", bar.CostText.text);
            Assert.AreEqual("ใช้สกิล", bar.LabelOf(0));
            Assert.IsFalse(bar.CanPress(0));

            // the unit's card in the preview says it, and until when
            foeCell.Button.onClick.Invoke();
            StringAssert.Contains(GameEngine.RootedReason, ctrl.Preview.Face.RulesText.text);
            StringAssert.Contains("ถึงจบเทิร์น " + foe.RootedUntil, ctrl.Preview.Face.RulesText.text);

            // a click on the board while a card is still being asked for drops the skill
            yield return StartFight(ctrl, SoulColor.Purple, SoulPick.Red, true);
            st = ctrl.State;
            bar.Buttons[0].onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.PickCard, ctrl.SoulSkillStep);
            var mine = st.SoulOf(ME);
            ctrl.Board.Cell(mine.Row, mine.Col).Button.onClick.Invoke();
            Assert.AreEqual(GameController.SoulStep.None, ctrl.SoulSkillStep);
            Assert.AreEqual("ใช้สกิล", bar.LabelOf(0));
        }

        [UnityTest]
        public IEnumerator GreenSoul_ShieldAndHold_ShowOnItsCell()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            var bar = ctrl.SoulBar;
            var def = SoulDefinition.Get(SoulColor.Green);
            yield return StartFight(ctrl, SoulColor.Green);
            var st = ctrl.State;
            var me = st.Players[ME];
            var soul = st.SoulOf(ME);
            var cell = ctrl.Board.Cell(soul.Row, soul.Col);
            Assert.IsFalse(cell.GuardRoot.activeSelf, "no shield yet");
            int d = me.D;

            bar.Buttons[0].onClick.Invoke();
            Assert.IsTrue(soul.SkillUsed);
            Assert.AreEqual(d - def.CostD, me.D);
            Assert.AreEqual(def.Block, GameEngine.ShieldOf(st, soul));
            Assert.IsTrue(GameEngine.IsAnchored(st, soul));
            Assert.IsTrue(cell.GuardRoot.activeSelf, "the Soul's cell carries the shield");
            Assert.AreEqual(SoulText.ShieldTag + def.Block, cell.GuardText.text);
            Assert.IsFalse(cell.RootedRoot.activeSelf);
            Assert.AreEqual("ใช้แล้ว", bar.CostText.text);
            cell.Button.onClick.Invoke();
            StringAssert.Contains(SoulText.ShieldTag + " " + def.Block, ctrl.Preview.Face.RulesText.text, "the Soul's card says how much the shield still takes");
            StringAssert.Contains("ยึดตำแหน่ง", ctrl.Preview.Face.RulesText.text);

            // the shield used up, the Soul still holds its position until the bot's turn is over
            soul.Shield = 0;
            ctrl.Render();
            Assert.IsTrue(cell.GuardRoot.activeSelf);
            Assert.AreEqual(SoulText.AnchoredTag, cell.GuardText.text);

            // both over: the tag is gone
            soul.AnchoredUntil = 0;
            ctrl.Render();
            Assert.IsFalse(cell.GuardRoot.activeSelf);
        }

        [UnityTest]
        public IEnumerator CyanSoul_PaysHp_AndDrawsFromTheMainDeck()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            var bar = ctrl.SoulBar;
            var def = SoulDefinition.Get(SoulColor.Cyan);

            yield return StartFight(ctrl, SoulColor.Cyan);
            var st = ctrl.State;
            var me = st.Players[ME];
            var soul = st.SoulOf(ME);
            me.Bag.Add(new CardInstance(st.NextIid++, CardDatabase.Pie));   // as if bought
            int hp = soul.Hp, hand = me.Hand.Count, deck = me.Deck.Count, items = me.Bag.Count;
            bar.Buttons[0].onClick.Invoke();   // "จั่วเด็ค"
            Assert.IsTrue(soul.SkillUsed);
            Assert.AreEqual(hp - def.CostHp, soul.Hp, "the skill is paid for in HP");
            Assert.AreEqual(hand + 1, me.Hand.Count);
            Assert.AreEqual(deck - 1, me.Deck.Count);
            Assert.AreEqual(items, me.Bag.Count, "the bag is never drawn from");
            Assert.AreEqual(0, me.ItemDeck.Count, "there is no item deck with the shop");
            Assert.AreSame(soul, st.UnitAt(soul.Row, soul.Col), "wherever it went, the board knows");
            Assert.IsTrue(ctrl.Board.Cell(soul.Row, soul.Col).UnitRoot.activeSelf, "and its new cell shows it");
            Assert.AreEqual(soul.Hp.ToString(), ctrl.Board.Cell(soul.Row, soul.Col).HpText.text.TrimStart('♥', '❤'));
            Assert.AreEqual("ใช้แล้ว", bar.CostText.text);
            Assert.IsFalse(bar.CanPress(0));
            Assert.IsFalse(bar.CanPress(1));
        }

        /// <summary>A complete deck of the given cards for this Soul: 30 x main, 3 x field, the boss (no items: they are bought in the shop).</summary>
        private static SavedDeck WholeDeck(string name, SoulColor soul, float main, float field, float boss)
        {
            var deck = SavedDeck.CreateNew(name, soul);
            deck.main.Add(new DeckEntry(main, DeckList.MainSize));
            deck.field.Add(new DeckEntry(field, DeckList.FieldSize));
            deck.boss.Add(new DeckEntry(boss, DeckList.BossSize));
            return deck;
        }

        [UnityTest]
        public IEnumerator SoulsOfAGame_ComeFromTheDeckBuilderChoice_OrTheController()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            CardDefinition tribeCard = null;
            try
            {
                // chosen in the deck builder
                DeckChoice.StarterSoul = SoulColor.Purple;
                DeckChoice.BotSoul = SoulPick.Green;
                ctrl.Seed = 7;
                ctrl.NewGame();
                var st = ctrl.State;
                Assert.AreEqual(SoulColor.Purple, st.Players[ME].Soul);
                Assert.AreEqual(SoulColor.Green, st.Players[BOT].Soul);
                var botSoul = st.SoulOf(BOT);
                Assert.AreSame(ctrl.Souls.ArtOf(SoulColor.Green), ctrl.Board.Cell(botSoul.Row, botSoul.Col).ArtImage.sprite);

                // nothing chosen there: the controller's own fields, which the deck builder shows as what applies
                DeckChoice.StarterSoul = null;
                DeckChoice.BotSoul = null;
                ctrl.StarterSoul = SoulColor.Cyan;
                ctrl.BotSoul = SoulPick.Yellow;
                ctrl.NewGame();
                Assert.AreEqual(SoulColor.Cyan, ctrl.State.Players[ME].Soul);
                Assert.AreEqual(SoulColor.Yellow, ctrl.State.Players[BOT].Soul);
                Assert.AreEqual(SoulColor.Cyan, DeckChoice.StarterSoulNow);
                Assert.AreEqual(SoulPick.Yellow, DeckChoice.BotSoulNow);

                // Random with a fixed seed: the same colour each time
                ctrl.BotSoul = SoulPick.Random;
                ctrl.NewGame();
                var first = ctrl.State.Players[BOT].Soul;
                Assert.IsTrue(SoulDefinition.IsValid(first));
                for (int i = 0; i < 3; i++)
                {
                    ctrl.NewGame();
                    Assert.AreEqual(first, ctrl.State.Players[BOT].Soul, "seed 7 gives the bot the same Soul every game");
                }
                // ...and without one, not always the same
                ctrl.Seed = 0;
                var seen = new HashSet<SoulColor>();
                for (int i = 0; i < 40; i++)
                {
                    ctrl.NewGame();
                    Assert.IsTrue(SoulDefinition.IsValid(ctrl.State.Players[BOT].Soul));
                    seen.Add(ctrl.State.Players[BOT].Soul);
                }
                Assert.Greater(seen.Count, 1, "40 games without a seed gave the bot one colour only");

                // a deck made in the deck builder brings its own Soul, whatever the starter deck's is
                ctrl.Seed = 3;
                DeckChoice.BotSoul = SoulPick.Red;
                DeckChoice.StarterSoul = SoulColor.Green;
                DeckChoice.Chosen = WholeDeck("เหลือง", SoulColor.Yellow, CardDatabase.JustActing, CardDatabase.Blank, CardDatabase.BiggerAnnoyingDog);
                ctrl.NewGame();
                st = ctrl.State;
                Assert.AreEqual(SoulColor.Yellow, st.Players[ME].Soul, "the deck's Soul is played");
                Assert.AreNotSame(st.Decks, st.PlayerDecks[ME]);
                Assert.IsTrue(st.Log.Exists(l => l.Msg == "เด็คของคุณ: เหลือง"));
                Assert.IsTrue(st.Log.Exists(l => l.Kind == LogKind.Soul && l.Msg.StartsWith(SoulDefinition.Get(SoulColor.Yellow).Name)));

                // a card of another Soul in it: the deck is not played, the starter deck with its Soul is
                tribeCard = st.Cards[CardDatabase.BiggerAnnoyingDog];
                tribeCard.tribe = CardTribe.Purple;
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("\"เหลือง\" chosen in the deck builder holds " + DeckList.BossSize + " card\\(s\\) of another Soul than its own \\(yellow\\)"));
                ctrl.NewGame();
                st = ctrl.State;
                Assert.AreSame(st.Decks, st.PlayerDecks[ME], "the starter deck is played instead");
                Assert.AreEqual(SoulColor.Green, st.Players[ME].Soul, "with the Soul chosen for the starter deck");
                Assert.IsTrue(st.Log.Exists(l => l.Msg.Contains("มีการ์ดของ Soul สีอื่น")));
            }
            finally
            {
                if (tribeCard != null) tribeCard.tribe = CardTribe.None;   // the asset object lives on after the test
                DeckChoice.Chosen = null;
            }
        }

        [UnityTest]
        public IEnumerator CardOfAnotherSoul_IsDimmedInTheHand_AndSaysWhy()
        {
            yield return LoadGameScene();
            var ctrl = Controller();
            CardDefinition tribeCard = null;
            try
            {
                DeckChoice.StarterSoul = SoulColor.Green;
                ctrl.Seed = 7;
                ctrl.NewGame();
                float timeout = 5f;
                while ((ctrl.BotBusy || ctrl.State.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
                var st = ctrl.State;
                var me = st.Players[ME];
                Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
                CardInstance monster = null;
                foreach (var inst in me.Hand)
                    if (st.Cards[inst.Cid].cardType == CardType.Monster && me.D >= st.Cards[inst.Cid].Cost) { monster = inst; break; }
                Assert.IsNotNull(monster, "seed 7 deals a monster I can pay for");
                int index = me.Hand.IndexOf(monster);
                var view = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false)[index];
                Assert.AreEqual(1f, view.Group.alpha, 0.001f, "a card every Soul can use is not dimmed");

                // the card belongs to the purple Soul now, mine is green
                tribeCard = st.Cards[monster.Cid];
                tribeCard.tribe = CardTribe.Purple;
                ctrl.Render();
                view = ctrl.Hand.Content.GetComponentsInChildren<CardView>(false)[index];
                Assert.Less(view.Group.alpha, 1f, "a card of another Soul cannot be used: it is dimmed");
                view.Button.onClick.Invoke();
                Assert.IsTrue(ctrl.Sel.IsNone, "it is not selected");
                StringAssert.Contains(SoulDefinition.TribeReason(CardTribe.Purple), ctrl.HintText.text, "the hint says whose card it is");
                var free = GameEngine.PlaceCells(st, ME);
                Assert.IsFalse(ctrl.DoAction(GameAction.Summon(monster.Iid, free[0].r, free[0].c)), "the engine refuses as well");
            }
            finally
            {
                if (tribeCard != null) tribeCard.tribe = CardTribe.None;
            }
        }
#endif
    }
}
