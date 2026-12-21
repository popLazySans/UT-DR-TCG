// TorielSceneTests.cs — the Boss card Toriel through the Game scene's own UI: the card as the
// scene's Card Library has it fits the card preview, the boss block counts the hits and heals
// its condition waits for and turns the card up, and its attack (Attack All) is shown and
// ordered on the board: every enemy unit it would hit gets the frame of a target and a click on
// one of them attacks, the units of its own side that are hit as well get the thin frame, and a
// click on one of those selects that unit as always.
// What the screen does is tested with the cards as they are written in code, under Card IDs of
// their own, so the card assets can be changed in the Inspector without breaking these tests.
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.PlayMode
{
    public class TorielSceneTests
    {
#if UNITY_EDITOR
        private const int ME = GameController.ME;
        private const int BOT = GameController.BOT_IDX;

        private Scene _scene;
        private readonly List<CardDefinition> _made = new List<CardDefinition>();

        private const float CodeCardIds = 9000f;
        private static float T(float id) => id + CodeCardIds;

        private void AddCodeCards(GameController ctrl)
        {
            var code = CardDatabase.CreateDefault();
            _made.AddRange(code.All);
            foreach (float id in new[] { CardDatabase.Toriel, CardDatabase.AnnoyingDog })
            {
                var card = code[id];
                card.cardId = T(id);
                ctrl.State.Cards.Add(card);
            }
        }

        private IEnumerator LoadGameScene()
        {
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = StarterDeckKind.Mock;
            DeckChoice.StarterSoul = SoulColor.Red;
            DeckChoice.BotSoul = SoulPick.Red;
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Game.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            Assert.IsTrue(_scene.isLoaded);
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl, "scene must contain a GameController");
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

        /// <summary>
        /// The seed-7 game in the Act phase of the player's first turn with 9 D, an empty hand, only the two Souls on the
        /// board, a field without a rule, and Toriel (the card written in code) as the face-down boss of both players.
        /// </summary>
        private IEnumerator StartMyTurn(GameController ctrl)
        {
            ctrl.Seed = 7;
            ctrl.NewGame();
            float timeout = 8f;
            while (!ctrl.State.Winner.HasValue && (ctrl.BotBusy || ctrl.State.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            var st = ctrl.State;
            Assert.AreEqual(ME, st.Current, "the bot's turn is over");
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
            Assert.AreEqual(Phase.Act, st.Phase);
            st.Players[ME].MaxD = 9; st.Players[ME].D = 9;
            st.Players[ME].Hand.Clear();
            foreach (var u in new List<Unit>(st.Units.Values))
                if (!u.IsSoul) { st.Board[u.Row, u.Col] = 0; st.Units.Remove(u.Uid); }
            AddCodeCards(ctrl);
            st.FieldDeck.Clear();
            st.FieldCard = new CardInstance(st.NextIid++, CardDatabase.Blank);
            foreach (var p in st.Players)
            {
                p.Boss.Inst = new CardInstance(st.NextIid++, T(CardDatabase.Toriel));
                p.Boss.Revealed = false; p.Boss.Summoned = false; p.Boss.Dead = false;
                st.SoulOf(p.Idx).Hp = st.SoulOf(p.Idx).MaxHp;
            }
            st.HpChangeCount = 0;
            ctrl.Render();
        }

        private static Unit Put(GameController ctrl, int owner, int r, int c, float cid)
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
            return u;
        }

        private static void AssertHintFits(GameController ctrl, string what)
        {
            var hint = ctrl.HintText;
            hint.ForceMeshUpdate();
            Assert.LessOrEqual(hint.textInfo.lineCount, 4, what + ": lines of \"" + hint.text + "\"");
            Assert.LessOrEqual(hint.preferredHeight, hint.rectTransform.rect.height + 0.5f, what + ": the hint fits its box");
        }

        private static bool FitsItsBox(CardFaceView face)
        {
            var texts = (RectTransform)face.RulesText.transform.parent;
            var viewport = (RectTransform)texts.parent;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(texts);
            return texts.rect.height <= viewport.rect.height + 0.5f;
        }

        private const string MoveOrAttack = "เลือกช่องสีเหลืองเพื่อย้าย หรือกดศัตรู (กรอบเหลืองหนา) เพื่อโจมตี";

        [UnityTest]
        public IEnumerator TheTorielCardOfTheLibrary_FitsThePreview_AndTheBossBlock()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            Assert.IsTrue(st.Cards.Contains(CardDatabase.Toriel), "the Card Library of the scene has the card " + CardDatabase.Toriel);
            var card = st.Cards[CardDatabase.Toriel];
            Assert.AreEqual(CardType.Boss, card.cardType);

            var face = ctrl.Preview.Face;
            ctrl.Preview.ShowCard(card, "Boss");
            Assert.AreEqual(card.cardName, face.NameText.text);
            yield return null;   // the preview has laid itself out
            Canvas.ForceUpdateCanvases();
            face.NameText.ForceMeshUpdate();
            Assert.AreEqual(1, face.NameText.textInfo.lineCount, "its name is one line");
            StringAssert.Contains(card.effect, face.RulesText.text);
            Assert.IsTrue(FitsItsBox(face), "the card fits the card preview: " + face.RulesText.text.Replace("\n", " / "));
            // no line of the text ends inside a word: at a space, or where the text itself has a new line
            var rules = face.RulesText;
            rules.ForceMeshUpdate();
            for (int i = 0; i < rules.textInfo.lineCount - 1; i++)
            {
                var line = rules.textInfo.lineInfo[i];
                char last = rules.textInfo.characterInfo[line.lastCharacterIndex].character;
                Assert.IsTrue(char.IsWhiteSpace(last), "line " + (i + 1) + " of the card text ends inside a word, at '" + last + "': " + rules.text.Replace("\n", " / "));
            }
            if (card.StillArt != null) Assert.AreSame(CardArt.SpriteNow(card), face.ArtImage.sprite, "it shows its picture");

            // as my boss, face up: its name whole on the block, its picture
            st.Players[ME].Boss.Inst = new CardInstance(st.NextIid++, CardDatabase.Toriel);
            st.Players[ME].Boss.Revealed = true;
            ctrl.Render();
            var block = ctrl.DecksMe.Boss;
            Assert.AreEqual(card.cardName, block.TitleText.text);
            block.TitleText.ForceMeshUpdate();
            Assert.AreEqual(1, block.TitleText.textInfo.lineCount);
            Assert.IsFalse(block.TitleText.isTextTruncated);
            StringAssert.Contains("กดเพื่ออัญเชิญ (D 3)", block.SubText.text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheBossBlock_CountsHitsAndHeals_AndTorielsAttackIsOrderedOnAnEnemyUnit()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            var block = ctrl.DecksMe.Boss;
            float dog = T(CardDatabase.AnnoyingDog);

            // face down: how far the condition is
            Assert.AreEqual("คว่ำอยู่ · 0/5", block.SubText.text);
            StringAssert.Contains("เงื่อนไข: ", block.Tooltip.Text);
            StringAssert.Contains("ยูนิตเสียหายหรือฟื้นฟู 0/5 ครั้ง", block.Tooltip.Text);
            var theirs = Put(ctrl, BOT, 0, 0, dog);
            var theirs2 = Put(ctrl, BOT, 2, 4, dog);
            var mine = Put(ctrl, ME, 5, 4, dog);
            for (int i = 0; i < 4; i++) GameEngine.ApplyDamage(st, st.SoulOf(BOT).Uid, 1, "test");
            ctrl.Render();
            Assert.AreEqual("คว่ำอยู่ · 4/5", block.SubText.text);
            StringAssert.Contains("ยูนิตเสียหายหรือฟื้นฟู 4/5 ครั้ง", block.Tooltip.Text);
            Assert.AreEqual("BOSS", ctrl.DecksBot.Boss.TitleText.text, "the bot's face-down boss stays unknown");

            // the fifth: both are turned up, mine can be summoned
            GameEngine.ApplyDamage(st, st.SoulOf(ME).Uid, 1, "test");
            ctrl.Render();
            Assert.IsTrue(me.Boss.Revealed); Assert.IsTrue(st.Players[BOT].Boss.Revealed);
            Assert.AreEqual("กดเพื่ออัญเชิญ (D 3)", block.SubText.text);
            StringAssert.Contains("ยูนิตเสียหายหรือฟื้นฟู 5/5 ครั้ง", block.Tooltip.Text);
            Assert.AreEqual("Toriel", ctrl.DecksBot.Boss.TitleText.text);
            ctrl.OnBossZone();
            ctrl.OnCell(3, 1);
            var toriel = st.UnitAt(3, 1);
            Assert.IsNotNull(toriel, "Toriel stands on B4");
            Assert.AreEqual(UnitKind.Boss, toriel.Kind);
            Assert.AreEqual("1/6", toriel.Atk + "/" + toriel.Hp);
            Assert.AreEqual(6, me.D);
            yield return null;

            // the Fight phase of a later turn: selected, every enemy unit is framed like a target, my own unit is marked
            toriel.SummonedTurn = 0;
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            Assert.AreEqual(Phase.Fight, st.Phase);
            ctrl.OnCell(3, 1);
            Assert.AreEqual(MoveOrAttack + "\n" + GameController.AttackAllHint, ctrl.HintText.text);
            AssertHintFits(ctrl, "Toriel selected");
            var h = ctrl.ComputeHighlights();
            Assert.AreEqual(Highlights.Key(3, 1), h.Selected);
            Assert.AreEqual(-1, h.AtkTarget);
            CollectionAssert.AreEquivalent(new[] { Highlights.Key(0, 0), Highlights.Key(2, 4) }, h.AtkTargets);
            CollectionAssert.AreEquivalent(new[] { Highlights.Key(5, 4) }, h.AlsoHit, "the unit of my own side that is hit as well");
            Assert.AreEqual(0, h.Line.Count, "its attack has no line");
            Assert.Greater(h.Move.Count, 0);
            yield return null;   // drawn without an error

            // a click on my own unit selects it: nothing is attacked
            int hits = st.HpChangeCount;
            ctrl.OnCell(5, 4);
            Assert.AreEqual(hits, st.HpChangeCount);
            Assert.AreEqual(Highlights.Key(5, 4), ctrl.ComputeHighlights().Selected);
            Assert.AreEqual(0, ctrl.ComputeHighlights().AtkTargets.Count, "an ordinary unit has one target at most");
            Assert.AreEqual(0, ctrl.ComputeHighlights().AlsoHit.Count);

            // back to Toriel, and a click on an enemy unit that is nowhere near its column: every unit is hit, no Soul
            ctrl.OnCell(3, 1);
            yield return new WaitForSeconds(1.5f);   // the numbers of the hits above have floated away
            int soulMe = st.SoulOf(ME).Hp, soulBot = st.SoulOf(BOT).Hp;
            ctrl.OnCell(2, 4);
            Assert.AreEqual(theirs.MaxHp - 1, theirs.Hp);
            Assert.AreEqual(theirs2.MaxHp - 1, theirs2.Hp);
            Assert.AreEqual(mine.MaxHp - 1, mine.Hp);
            Assert.AreEqual(6, toriel.Hp);
            Assert.AreEqual(soulMe, st.SoulOf(ME).Hp); Assert.AreEqual(soulBot, st.SoulOf(BOT).Hp);
            Assert.IsTrue(toriel.Acted);
            Assert.IsTrue(st.Log.Exists(l => l.Kind == LogKind.Attack && l.Msg == "Toriel ของ " + me.Name + " โจมตียูนิตทั้งหมดบนสนาม (3 ตัว)"));
            var floats = new List<string>();
            foreach (var f in ctrl.Board.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                if (f.name.StartsWith("FloatText")) floats.Add(f.text);
            Assert.AreEqual(3, floats.FindAll(f => f == "-1").Count, "a -1 over each unit that was hit: " + string.Join(" ", floats));
            yield return null;   // drawn without an error

            // with no enemy unit on the board there is nothing to click: the hint says so
            toriel.Acted = false;
            foreach (var u in new[] { theirs, theirs2 }) { st.Board[u.Row, u.Col] = 0; st.Units.Remove(u.Uid); }
            ctrl.Render();
            ctrl.OnCell(5, 4);   // some other unit first, then Toriel: selected anew
            ctrl.OnCell(3, 1);
            Assert.AreEqual("เลือกช่องสีเหลืองเพื่อย้าย (ไม่มียูนิตศัตรูให้โจมตี)\n" + GameController.AttackAllHint, ctrl.HintText.text);
            AssertHintFits(ctrl, "Toriel with no enemy unit");
            Assert.AreEqual(0, ctrl.ComputeHighlights().AtkTargets.Count);

            // the bot's Toriel, selected: what it would hit, seen from its side
            var botToriel = Put(ctrl, BOT, 1, 0, T(CardDatabase.Toriel));
            botToriel.Kind = UnitKind.Boss;
            toriel.Acted = true;   // mine has attacked: a click on the bot's unit selects it
            ctrl.Render();
            ctrl.OnCell(1, 0);
            h = ctrl.ComputeHighlights();
            CollectionAssert.AreEquivalent(new[] { Highlights.Key(3, 1), Highlights.Key(5, 4) }, h.AtkTargets, "my units");
            Assert.AreEqual(0, h.AlsoHit.Count, "no other unit of the bot stands on the board");
            Assert.AreEqual(GameController.BotAttackAllHint, ctrl.HintText.text);
            AssertHintFits(ctrl, "the bot's Toriel selected");
            int before = st.HpChangeCount;
            ctrl.OnCell(5, 4);   // not my attack to order
            Assert.AreEqual(before, st.HpChangeCount);
            yield return null;
        }
#endif
    }
}
