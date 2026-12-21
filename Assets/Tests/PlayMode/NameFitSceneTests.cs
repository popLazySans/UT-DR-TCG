// NameFitSceneTests.cs — the names of the Game scene are fitted by the Name Fit Text package
// (Packages/com.namefit.text): a word that is too long for its box gets a smaller font instead
// of being cut in two, a name with spaces goes on at the next line at a space, and a name that
// fits keeps the full size of the pixel font. Looked at where a card's name is drawn: a card
// of the hand, the Field zone, the boss block and the card preview.
// The cards are made here, under Card IDs of their own, so the card assets can be renamed.
using System.Collections;
using System.Collections.Generic;
using NameFit;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.PlayMode
{
    public class NameFitSceneTests
    {
#if UNITY_EDITOR
        private const int ME = GameController.ME;
        private const int BOT = GameController.BOT_IDX;
        private const float Full = 22f;

        private Scene _scene;
        private readonly List<CardDefinition> _made = new List<CardDefinition>();
        private float _nextId = 9500f;

        private CardDefinition Make(GameController ctrl, CardType type, string name)
        {
            var card = CardDefinition.Create(_nextId++, type, name, "");
            card.determinationCost = 1; card.atk = 1; card.hp = 1;
            _made.Add(card);
            ctrl.State.Cards.Add(card);
            return card;
        }

        private IEnumerator StartMyTurn()
        {
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = StarterDeckKind.Mock;
            DeckChoice.StarterSoul = SoulColor.Red;
            DeckChoice.BotSoul = SoulPick.Red;
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Game.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var ctrl = Object.FindFirstObjectByType<GameController>();
            Assert.IsNotNull(ctrl, "scene must contain a GameController");
            ctrl.Feel.BotCardShowTime = 0f; ctrl.Feel.MyCardShowTime = 0f; ctrl.Feel.TrapShowTime = 0f;
            ctrl.BotDelay = 0.01f;
            ctrl.Seed = 7;
            ctrl.NewGame();
            float timeout = 8f;
            while (!ctrl.State.Winner.HasValue && (ctrl.BotBusy || ctrl.State.Current == BOT) && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(ME, ctrl.State.Current, "the bot's turn is over");
            Assert.IsTrue(ctrl.DoAction(GameAction.Draw(DrawSource.Deck)));
            ctrl.State.Players[ME].Hand.Clear();
            ctrl.Render();
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            foreach (var card in _made) if (card != null) Object.Destroy(card);
            _made.Clear();
            DeckChoice.Chosen = null; DeckChoice.StarterDeck = null; DeckChoice.StarterSoul = null; DeckChoice.BotSoul = null;
        }

        private static IEnumerator Settle(params TMP_Text[] texts)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (var t in texts) t.ForceMeshUpdate(true, true);
        }

        /// <summary>The name is whole, inside its box, and no line of it ends inside a word.</summary>
        private static void AssertWhole(TMP_Text t, string what)
        {
            Assert.IsNotNull(t.GetComponent<NameFitText>(), what + ": the name is fitted");
            Assert.IsFalse(t.isTextTruncated, what + ": \"" + t.text + "\" is cut");
            var info = t.textInfo;
            for (int i = 0; i < info.lineCount - 1; i++)
            {
                char last = info.characterInfo[info.lineInfo[i].lastCharacterIndex].character;
                Assert.IsTrue(char.IsWhiteSpace(last), what + ": line " + (i + 1) + " of \"" + t.text + "\" ends inside a word, at '" + last + "'");
            }
            var margin = t.margin;
            float room = t.rectTransform.rect.width - margin.x - margin.z;
            Assert.LessOrEqual(t.renderedWidth, room + 0.5f, what + ": \"" + t.text + "\" is wider than its box");
            Assert.LessOrEqual(t.renderedHeight, t.rectTransform.rect.height + 0.5f, what + ": \"" + t.text + "\" is higher than its box");
        }

        private static CardView HandCard(GameController ctrl, int index)
        {
            var views = ctrl.Hand.Content.GetComponentsInChildren<CardView>();
            Assert.Greater(views.Length, index, "cards in the hand");
            return views[index];
        }

        [UnityTest]
        public IEnumerator ACardOfTheHand_ShrinksALongWord_AndBreaksAtASpace()
        {
            yield return StartMyTurn();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            var st = ctrl.State;
            // 11 letters in a box of 8; two words that fit a line each; a short one
            foreach (string name in new[] { "Napstablook", "Annoying Dog", "Dog", "หมาน้อยน่ารำคาญที่สุด" })
                st.Players[ME].Hand.Add(new CardInstance(st.NextIid++, Make(ctrl, CardType.Monster, name).cardId));
            ctrl.Render();
            var longWord = HandCard(ctrl, 0).NameText; var twoWords = HandCard(ctrl, 1).NameText;
            var small = HandCard(ctrl, 2).NameText; var thai = HandCard(ctrl, 3).NameText;
            yield return Settle(longWord, twoWords, small, thai);

            Assert.AreEqual("Napstablook", longWord.text, "the text itself is the name, untouched");
            Assert.AreEqual(1, longWord.textInfo.lineCount, "one word stays on one line");
            Assert.Less(longWord.fontSize, Full, "and gets a smaller font");
            Assert.Greater(longWord.fontSize, Full * 0.5f);
            AssertWhole(longWord, "Napstablook");

            Assert.AreEqual(2, twoWords.textInfo.lineCount, "Annoying / Dog");
            Assert.AreEqual(Full, twoWords.fontSize, 0.001f, "both words fit: the full size");
            AssertWhole(twoWords, "Annoying Dog");

            Assert.AreEqual(1, small.textInfo.lineCount, "Dog");
            Assert.AreEqual(Full, small.fontSize, 0.001f);
            AssertWhole(small, "Dog");

            // Thai without a space is one word
            Assert.AreEqual(1, thai.textInfo.lineCount, "a Thai name without a space stays on one line");
            Assert.Less(thai.fontSize, Full);
            AssertWhole(thai, "a Thai name");
        }

        [UnityTest]
        public IEnumerator TheFieldZone_KeepsWordsWhole()
        {
            yield return StartMyTurn();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            var st = ctrl.State;
            var name = ctrl.Field.NameText;

            // eight letters use the room beside the box: the full size, two lines
            st.FieldCard = new CardInstance(st.NextIid++, Make(ctrl, CardType.Field, "Toriel's Home").cardId);
            ctrl.Render();
            yield return Settle(name);
            Assert.AreEqual(2, name.textInfo.lineCount);
            Assert.AreEqual(Full, name.fontSize, 0.001f);
            AssertWhole(name, "Toriel's Home");

            // nine letters: one line, smaller
            st.FieldCard = new CardInstance(st.NextIid++, Make(ctrl, CardType.Field, "Waterfall").cardId);
            ctrl.Render();
            yield return Settle(name);
            Assert.AreEqual(1, name.textInfo.lineCount);
            Assert.Less(name.fontSize, Full);
            AssertWhole(name, "Waterfall");

            // and back to the full size with a name that fits
            st.FieldCard = new CardInstance(st.NextIid++, Make(ctrl, CardType.Field, "Strange Forest").cardId);
            ctrl.Render();
            yield return Settle(name);
            Assert.AreEqual(2, name.textInfo.lineCount);
            Assert.AreEqual(Full, name.fontSize, 0.001f);
            AssertWhole(name, "Strange Forest");
        }

        [UnityTest]
        public IEnumerator TheBossBlock_ShowsTheWholeNameOnOneLine()
        {
            yield return StartMyTurn();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            var title = ctrl.DecksMe.Boss.TitleText;
            yield return Settle(title);
            Assert.AreEqual("Bigger Annoying Dog", title.text, "my own boss is known to me");
            Assert.AreEqual(1, title.textInfo.lineCount, "the block has one line for the name");
            Assert.Less(title.fontSize, Full, "19 letters in a box of 12");
            AssertWhole(title, "the boss");

            // the bot's boss is face down: a short word at the full size
            var hidden = ctrl.DecksBot.Boss.TitleText;
            yield return Settle(hidden);
            Assert.AreEqual("BOSS", hidden.text);
            Assert.AreEqual(Full, hidden.fontSize, 0.001f);
        }

        [UnityTest]
        public IEnumerator TheCardPreview_ShowsALongNameWhole()
        {
            yield return StartMyTurn();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            var face = ctrl.Preview.Face;
            ctrl.Preview.ShowCard(Make(ctrl, CardType.Monster, "Pneumonoultramicroscopic"), "ทดสอบ");
            yield return Settle(face.NameText);
            Assert.AreEqual(1, face.NameText.textInfo.lineCount);
            Assert.Less(face.NameText.fontSize, Full);
            AssertWhole(face.NameText, "a word of 24 letters");

            ctrl.Preview.ShowCard(Make(ctrl, CardType.Monster, "Bigger Annoying Dog"), "ทดสอบ");
            yield return Settle(face.NameText);
            Assert.AreEqual(Full, face.NameText.fontSize, 0.001f);
            AssertWhole(face.NameText, "Bigger Annoying Dog");
        }
#endif
    }
}
