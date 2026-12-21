// FieldSceneTests.cs — a Field card that hits what comes onto the board (Enter Damage: Ruins)
// through the Game scene's own UI: the card as the scene's Card Library has it fits the card
// preview and stands in the Field zone, the hint of a summon says what the field will do to
// the unit (and when it would destroy it), and a unit that is summoned takes the damage.
// And one that gives HP back at the start of a turn (Turn Start Heal: Toriel's Home): the card
// of the library fits the same places, and the Soul of the player whose turn begins gets its HP.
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
    public class FieldSceneTests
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
            foreach (float id in new[] { CardDatabase.Ruins, CardDatabase.TorielsHome, CardDatabase.Froggit, CardDatabase.AnnoyingDog, CardDatabase.Moldessa })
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

        /// <summary>The seed-7 game in the Act phase of the player's first turn with 9 D, an empty hand and only the two Souls on the board.</summary>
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
            ctrl.Render();
        }

        private static void SetField(GameController ctrl, float cid)
        {
            ctrl.State.FieldCard = new CardInstance(ctrl.State.NextIid++, cid);
            ctrl.Render();
        }

        private static CardInstance Give(GameController ctrl, float cid)
        {
            var st = ctrl.State;
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[ME].Hand.Add(inst);
            ctrl.Render();
            return inst;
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

        private const string PickCell = "เลือกช่องสีเขียวในฝั่งของคุณเพื่ออัญเชิญ";

        [UnityTest]
        public IEnumerator TheRuinsCardOfTheLibrary_FitsThePreview_AndStandsInTheFieldZone()
        {
            yield return TheFieldCardOfTheLibraryFits(CardDatabase.Ruins);
        }

        [UnityTest]
        public IEnumerator TheTorielsHomeCardOfTheLibrary_FitsThePreview_AndStandsInTheFieldZone()
        {
            yield return TheFieldCardOfTheLibraryFits(CardDatabase.TorielsHome);
        }

        private IEnumerator TheFieldCardOfTheLibraryFits(float id)
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            Assert.IsTrue(st.Cards.Contains(id), "the Card Library of the scene has the card " + id);
            var card = st.Cards[id];
            Assert.AreEqual(CardType.Field, card.cardType);

            var face = ctrl.Preview.Face;
            ctrl.Preview.ShowCard(card, "Field ปัจจุบัน");
            Assert.AreEqual(card.cardName, face.NameText.text);
            yield return null;   // the preview has laid itself out
            Canvas.ForceUpdateCanvases();
            face.NameText.ForceMeshUpdate();
            Assert.AreEqual(1, face.NameText.textInfo.lineCount, "its name is one line");
            StringAssert.Contains(card.effect, face.RulesText.text);
            Assert.IsTrue(FitsItsBox(face), "the card fits the card preview: " + face.RulesText.text.Replace("\n", " / "));
            if (card.StillArt != null) Assert.AreSame(CardArt.SpriteNow(card), face.ArtImage.sprite, "it shows its picture");

            SetField(ctrl, id);
            Assert.AreEqual(card.cardName, ctrl.Field.NameText.text);
            ctrl.Field.NameText.ForceMeshUpdate();
            Assert.IsFalse(ctrl.Field.NameText.isTextTruncated, "its name is whole in the Field zone");
            // and no word of it is cut in two
            var name = ctrl.Field.NameText;
            Assert.LessOrEqual(name.textInfo.lineCount, 2, "the Field zone has two lines for a name");
            for (int i = 0; i < name.textInfo.lineCount - 1; i++)
            {
                var last = name.textInfo.characterInfo[name.textInfo.lineInfo[i].lastCharacterIndex];
                Assert.IsTrue(char.IsWhiteSpace(last.character), "line " + (i + 1) + " of \"" + name.text + "\" in the Field zone ends inside a word, at '" + last.character + "'");
            }
            if (card.StillArt != null)
            {
                Assert.IsTrue(ctrl.Field.ArtImage.enabled);
                Assert.AreSame(CardArt.SpriteNow(card), ctrl.Field.ArtImage.sprite);
            }
            StringAssert.Contains(card.effect, ZoneText.FieldCardTooltip(st, false));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Ruins_SaysWhatItWillDoBeforeASummon_AndHitsWhatComesIn()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            var me = st.Players[ME];
            SetField(ctrl, T(CardDatabase.Ruins));
            Assert.AreEqual("Ruins", ctrl.Field.NameText.text);

            // a monster the field would destroy: the hint says so
            var frogCard = st.Cards[T(CardDatabase.Froggit)];
            var frog = Give(ctrl, T(CardDatabase.Froggit));
            ctrl.OnHandCard(frog, frogCard, true);
            Assert.AreEqual(PickCell + "\nRuins: ลงสนามแล้วเสียหาย 1 (จะถูกทำลาย)", ctrl.HintText.text);
            AssertHintFits(ctrl, "a monster the field would destroy");
            ctrl.OnHandCard(frog, frogCard, true);   // let go of it

            // one that lives: the damage only; summoned, it has taken it
            var dogCard = st.Cards[T(CardDatabase.AnnoyingDog)];
            var dog = Give(ctrl, T(CardDatabase.AnnoyingDog));
            ctrl.OnHandCard(dog, dogCard, true);
            Assert.AreEqual(PickCell + "\nRuins: ลงสนามแล้วเสียหาย 1", ctrl.HintText.text);
            AssertHintFits(ctrl, "a monster that lives through the field");
            ctrl.OnCell(3, 0);
            var unit = st.UnitAt(3, 0);
            Assert.IsNotNull(unit);
            Assert.AreEqual("4/5", unit.Hp + "/" + unit.MaxHp);
            StringAssert.Contains("รับความเสียหาย 1 จาก Ruins", st.Log[st.Log.Count - 1].Msg);
            // a name that fits the cell is shown as it is
            var floats = new List<string>();
            foreach (var f in ctrl.Board.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                if (f.name.StartsWith("FloatText")) floats.Add(f.text);
            CollectionAssert.Contains(floats, "Ruins");
            CollectionAssert.Contains(floats, "-1");
            yield return null;   // the floats of the board (Ruins, -1) are drawn without an error

            // Moldessa can take the HP of its Show off: not said to be destroyed; with HP +2 it stands at 2/3
            var moldessaCard = st.Cards[T(CardDatabase.Moldessa)];
            var moldessa = Give(ctrl, T(CardDatabase.Moldessa));
            ctrl.OnHandCard(moldessa, moldessaCard, true);
            Assert.AreEqual(PickCell + "\nRuins: ลงสนามแล้วเสียหาย 1", ctrl.HintText.text);
            ctrl.OnCell(3, 1);
            Assert.IsTrue(ctrl.IsChoosing);
            ctrl.Overlay.ActionButton.onClick.Invoke();   // cancel: the hint of the summon is back, with the field's line
            Assert.AreEqual(PickCell + "\nRuins: ลงสนามแล้วเสียหาย 1", ctrl.HintText.text);
            ctrl.OnCell(3, 1);
            ctrl.Overlay.ChoiceButtons[1].onClick.Invoke();
            var stood = st.UnitAt(3, 1);
            Assert.IsNotNull(stood, "HP +2, then 1 damage");
            Assert.AreEqual("2/3", stood.Hp + "/" + stood.MaxHp);

            // the one with 1 HP, summoned all the same: gone at once, its card in my Killed zone
            ctrl.OnHandCard(frog, frogCard, true);
            ctrl.OnCell(3, 2);
            Assert.IsNull(st.UnitAt(3, 2));
            Assert.IsNull(me.FindInHand(frog.Iid));
            Assert.AreEqual(1, me.Killed.Count);
            Assert.AreEqual(1, ZoneText.Count(st, ZoneKind.Killed, ME));
            yield return null;

            // the boss: its own hint, with the field's line
            me.Boss.Revealed = true;
            ctrl.Render();
            ctrl.OnBossZone();
            StringAssert.EndsWith("\nRuins: ลงสนามแล้วเสียหาย 1", ctrl.HintText.text);
            AssertHintFits(ctrl, "the boss under Ruins");
            ctrl.OnBossZone();   // let go of it

            // another field: the hint is the one line it always was
            SetField(ctrl, CardDatabase.Blank);
            var second = Give(ctrl, T(CardDatabase.Froggit));
            ctrl.OnHandCard(second, frogCard, true);
            Assert.AreEqual(PickCell, ctrl.HintText.text);
            ctrl.OnCell(3, 3);
            Assert.AreEqual(1, st.UnitAt(3, 3).Hp);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TorielsHome_GivesTheSoulWhoseTurnBeginsItsHpBack()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;
            st.FieldDeck.Clear();   // no other field comes up with the next round
            SetField(ctrl, T(CardDatabase.TorielsHome));
            Assert.AreEqual("Toriel's Home", ctrl.Field.NameText.text);

            // it does nothing to what comes in: the hint of a summon is the one line it always was
            var dogCard = st.Cards[T(CardDatabase.AnnoyingDog)];
            var dog = Give(ctrl, T(CardDatabase.AnnoyingDog));
            ctrl.OnHandCard(dog, dogCard, true);
            Assert.AreEqual(PickCell, ctrl.HintText.text);
            ctrl.OnHandCard(dog, dogCard, true);   // let go of it
            st.Players[ME].Hand.Clear();

            st.SoulOf(ME).Hp = 10; st.SoulOf(BOT).Hp = 10;
            ctrl.Render();
            int before = st.Log.Count;

            // my turn ends: the bot's begins, and its Soul gets 1 back; mine does not
            Assert.IsTrue(ctrl.DoAction(GameAction.EndAct()));
            if (st.Current == ME) Assert.IsTrue(ctrl.DoAction(GameAction.EndTurn()));
            string botLine = "Soul ของ " + st.Players[BOT].Name + " ฟื้นฟู 1 HP จาก Toriel's Home → 11/" + st.SoulOf(BOT).MaxHp;
            Assert.IsTrue(st.Log.Exists(l => l.Kind == LogKind.Heal && l.Player == BOT && l.Msg == botLine), "the log says: " + botLine);
            Assert.IsFalse(st.Log.Exists(l => st.Log.IndexOf(l) >= before && l.Kind == LogKind.Heal && l.Player == ME), "not my turn");
            // over the bot's Soul: the name of the field is too long for a cell, so the word for it, and the number
            var floats = new List<string>();
            foreach (var t in ctrl.Board.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                if (t.name.StartsWith("FloatText")) floats.Add(t.text);
            CollectionAssert.AreEqual(new[] { ctrl.Board.FieldText, "+1" }, floats);
            Assert.AreEqual("Field", ctrl.Board.FieldText);
            yield return null;   // drawn without an error

            // the bot plays; my turn begins: mine
            float timeout = 8f;
            while (!st.Winner.HasValue && (ctrl.BotBusy || st.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(ME, st.Current, "the bot's turn is over");
            var mine = st.Log.FindLast(l => l.Kind == LogKind.Heal && l.Player == ME);
            Assert.IsNotNull(mine, "my Soul got its HP at the start of my turn");
            Assert.AreEqual(st.TurnNumber, mine.Turn);
            StringAssert.StartsWith("Soul ของ " + st.Players[ME].Name + " ฟื้นฟู 1 HP จาก Toriel's Home → ", mine.Msg);
            StringAssert.EndsWith("→ " + st.SoulOf(ME).Hp + "/" + st.SoulOf(ME).MaxHp, mine.Msg);
            yield return null;
        }
#endif
    }
}
