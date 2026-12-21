// CardArtSceneTests.cs — a card's picture on screen: a sprite sheet (Art Animation) moves,
// a still picture (Art) stands, and a card with neither leaves its space empty. First on a
// bare Image (CardArt + FrameAnimationPlayer), then in the Game scene wherever a card is
// drawn: the hand, the unit tile, the card preview, the card on show, the boss block.
// The cards and their pictures are made in the tests, so no card asset is pinned.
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
    public class CardArtSceneTests
    {
#if UNITY_EDITOR
        private const int ME = GameController.ME;
        private const int BOT = GameController.BOT_IDX;
        private const float FrameSeconds = 0.05f;

        private Scene _scene;
        private readonly List<Object> _made = new List<Object>();

        private Sprite NewSprite(string name)
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            sprite.name = name;
            _made.Add(sprite);
            return sprite;
        }

        private FrameAnimation NewAnimation(string name, bool loop, params Sprite[] sprites)
        {
            var animation = ScriptableObject.CreateInstance<FrameAnimation>();
            animation.name = name;
            animation.loop = loop;
            foreach (var s in sprites) animation.frames.Add(new FrameAnimation.Frame { sprite = s, seconds = FrameSeconds });
            _made.Add(animation);
            return animation;
        }

        private CardDefinition NewMonster(float id, string name, Sprite art, FrameAnimation animation)
        {
            var card = CardDefinition.Create(id, CardType.Monster, name, "");
            card.atk = 1; card.hp = 3; card.determinationCost = 1;
            card.art = art;
            card.artAnimation = animation;
            _made.Add(card);
            return card;
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            foreach (var o in _made) if (o != null) Object.Destroy(o);
            _made.Clear();
            DeckChoice.Chosen = null;
            DeckChoice.StarterDeck = null;
            DeckChoice.StarterSoul = null;
            DeckChoice.BotSoul = null;
        }

        /// <summary>
        /// Watches the Image for a while: every frame it must show the frame of the looping sheet
        /// that the shared clock says. Returns (through `seen`) the different sprites that were shown.
        /// </summary>
        private static IEnumerator WatchLoop(Image image, FrameAnimation animation, HashSet<Sprite> seen, string what, float seconds = 1f)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end && seen.Count < animation.FrameCount)
            {
                Assert.AreSame(animation.SpriteAt(CardArt.Now), image.sprite, what + ": the frame of this moment");
                Assert.IsTrue(image.enabled, what);
                seen.Add(image.sprite);
                yield return null;
            }
        }

        private static IEnumerator WatchStill(Image image, Sprite still, string what, int frames = 8)
        {
            for (int i = 0; i < frames; i++)
            {
                Assert.AreSame(still, image.sprite, what + ": the still picture stays");
                Assert.AreEqual(still != null, image.enabled, what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AnImage_PlaysASpriteSheet_AndKeepsAStillPictureStill()
        {
            var go = new GameObject("picture test", typeof(RectTransform), typeof(Image));
            _made.Add(go);
            var image = go.GetComponent<Image>();
            Sprite still = NewSprite("still"), a = NewSprite("a"), b = NewSprite("b"), c = NewSprite("c");

            // nothing to show: the Image is off; a still picture needs no player
            Assert.IsFalse(CardArt.Show(image, null, null));
            Assert.IsFalse(image.enabled);
            Assert.IsTrue(CardArt.Show(image, still));
            Assert.AreSame(still, image.sprite);
            Assert.IsTrue(image.enabled);
            Assert.IsNull(go.GetComponent<FrameAnimationPlayer>(), "a still picture adds no player");
            yield return WatchStill(image, still, "still");

            // a looping sheet: the right frame at once, then every frame in its turn
            var loop = NewAnimation("loop", true, a, b, c);
            Assert.IsTrue(CardArt.Show(image, still, loop));
            var player = go.GetComponent<FrameAnimationPlayer>();
            Assert.IsNotNull(player, "a sprite sheet is played by a FrameAnimationPlayer on the Image");
            Assert.AreSame(loop, player.Animation);
            Assert.AreSame(loop.SpriteAt(CardArt.Now), image.sprite, "the frame of this moment is shown at once");
            var seen = new HashSet<Sprite>();
            yield return WatchLoop(image, loop, seen, "loop", 2f);
            Assert.AreEqual(3, seen.Count, "all three frames were shown");
            CollectionAssert.DoesNotContain(seen, still, "Art is not shown while the sheet plays");

            // showing it again (a view that redraws) keeps the one player
            CardArt.Show(image, still, loop);
            Assert.AreEqual(1, go.GetComponents<FrameAnimationPlayer>().Length);

            // a frame without sprite shows the still picture for its time
            var gap = NewAnimation("gap", true, null, b);
            CardArt.Show(image, still, gap);
            seen.Clear();
            float end = Time.unscaledTime + 2f;
            while (Time.unscaledTime < end && seen.Count < 2)
            {
                var frame = gap.SpriteAt(CardArt.Now);
                Assert.AreSame(frame != null ? frame : still, image.sprite);
                seen.Add(image.sprite);
                yield return null;
            }
            CollectionAssert.AreEquivalent(new[] { still, b }, seen);

            // a sheet that does not loop starts on its first frame and stays on its last
            var once = NewAnimation("once", false, a, b, c);
            CardArt.Show(image, still, once);
            Assert.AreSame(a, image.sprite, "played once: it starts on the first frame when it is shown");
            yield return new WaitForSecondsRealtime(FrameSeconds * 3 + 0.2f);
            yield return null;
            Assert.AreSame(c, image.sprite, "and stops on the last frame");
            yield return WatchStill(image, c, "played once, at its end");

            // a Frame Animation without frames: the still picture
            var empty = NewAnimation("empty", true);
            Assert.IsTrue(CardArt.Show(image, still, empty));
            Assert.IsNull(player.Animation);
            yield return WatchStill(image, still, "empty sheet");

            // back to a still picture, on an Image that moved before: it stands still, the player rests
            CardArt.Show(image, still, loop);
            yield return null;
            CardArt.Show(image, c);
            Assert.IsNull(player.Animation);
            Assert.IsFalse(player.enabled);
            yield return WatchStill(image, c, "still after moving");
            Assert.IsFalse(CardArt.Show(image, null, null));
            Assert.IsFalse(image.enabled);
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

        /// <summary>The seed-7 game in the Act phase of the player's first turn with 9 D, only the two Souls on the board.</summary>
        private static IEnumerator StartMyTurn(GameController ctrl)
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
            foreach (var u in new List<Unit>(st.Units.Values))
                if (!u.IsSoul) { st.Board[u.Row, u.Col] = 0; st.Units.Remove(u.Uid); }
            ctrl.Render();
        }

        private static CardView HandCard(GameController ctrl, string name)
        {
            foreach (var view in ctrl.Hand.Content.GetComponentsInChildren<CardView>(false))
                if (view.NameText.text == name) return view;
            Assert.Fail("no hand card named " + name);
            return null;
        }

        [UnityTest]
        public IEnumerator ACardWithASpriteSheet_MovesWhereverItIsShown_AndAStillCardStandsStill()
        {
            yield return LoadGameScene();
            var ctrl = Object.FindFirstObjectByType<GameController>();
            yield return StartMyTurn(ctrl);
            var st = ctrl.State;

            Sprite stillA = NewSprite("still A"), stillB = NewSprite("still B");
            var sheet = NewAnimation("sheet", true, NewSprite("s0"), NewSprite("s1"), NewSprite("s2"));
            var sheet2 = NewAnimation("sheet 2", true, NewSprite("t0"), NewSprite("t1"));
            var moving = NewMonster(9201f, "Moves", stillA, sheet);          // both set: the sheet plays
            var sheetOnly = NewMonster(9202f, "Sheet", null, sheet2);        // only a sprite sheet
            var still = NewMonster(9203f, "Stands", stillB, null);          // only a still picture
            var none = NewMonster(9204f, "Bare", null, null);               // no picture
            var hand = st.Players[ME].Hand;
            hand.Clear();
            var insts = new Dictionary<CardDefinition, CardInstance>();
            foreach (var card in new[] { moving, sheetOnly, still, none })
            {
                st.Cards.Add(card);
                insts[card] = new CardInstance(st.NextIid++, card.cardId);
                hand.Add(insts[card]);
            }
            ctrl.Render();

            // ---- the hand ----
            Image movingHand = HandCard(ctrl, "Moves").ArtImage, sheetHand = HandCard(ctrl, "Sheet").ArtImage;
            Image stillHand = HandCard(ctrl, "Stands").ArtImage, noneHand = HandCard(ctrl, "Bare").ArtImage;
            Assert.AreSame(CardArt.SpriteNow(moving), movingHand.sprite, "the hand card shows the frame of this moment as soon as it is drawn");
            Assert.AreSame(stillB, stillHand.sprite);
            Assert.IsNull(stillHand.GetComponent<FrameAnimationPlayer>(), "a still card gets no player");
            Assert.IsFalse(noneHand.enabled, "a card without picture leaves its space empty");
            var seen = new HashSet<Sprite>();
            yield return WatchLoop(movingHand, sheet, seen, "hand card", 2f);
            Assert.AreEqual(3, seen.Count, "the hand card went through every frame of its sheet");
            seen.Clear();
            yield return WatchLoop(sheetHand, sheet2, seen, "hand card with only a sheet", 2f);
            Assert.AreEqual(2, seen.Count);
            yield return WatchStill(stillHand, stillB, "still hand card");
            Assert.IsFalse(noneHand.enabled);

            // redrawing the hand (every action does) neither stops nor restarts the picture
            ctrl.Render();
            Assert.AreSame(sheet.SpriteAt(CardArt.Now), HandCard(ctrl, "Moves").ArtImage.sprite);

            // ---- the card preview, in step with the hand card ----
            ctrl.OnHandCard(insts[moving], moving, true);
            var face = ctrl.Preview.Face.ArtImage;
            seen.Clear();
            float end = Time.unscaledTime + 2f;
            while (Time.unscaledTime < end && seen.Count < 3)
            {
                Assert.AreSame(sheet.SpriteAt(CardArt.Now), face.sprite, "the preview shows the frame of this moment");
                Assert.AreSame(HandCard(ctrl, "Moves").ArtImage.sprite, face.sprite, "the same frame as the hand card");
                seen.Add(face.sprite);
                yield return null;
            }
            Assert.AreEqual(3, seen.Count, "the preview went through every frame");

            // ---- the unit tile ----
            var free = GameEngine.PlaceCells(st, ME);
            ctrl.OnCell(free[0].r, free[0].c);
            var unit = st.UnitAt(free[0].r, free[0].c);
            Assert.IsNotNull(unit, "the monster was summoned");
            var cell = ctrl.Board.Cell(unit.Row, unit.Col);
            seen.Clear();
            yield return WatchLoop(cell.ArtImage, sheet, seen, "unit tile", 2f);
            Assert.AreEqual(3, seen.Count, "the unit on the board went through every frame");

            // the Souls keep their still picture
            var soul = st.SoulOf(ME);
            yield return WatchStill(ctrl.Board.Cell(soul.Row, soul.Col).ArtImage, ctrl.Souls.ArtOf(soul.SoulColor), "my Soul", 3);

            // the same cell with a still unit afterwards: the picture stands, nothing of the sheet is left
            st.Board[unit.Row, unit.Col] = 0; st.Units.Remove(unit.Uid);
            var stander = new Unit
            {
                Uid = st.NextUid++, Owner = ME, Kind = UnitKind.Monster, Row = unit.Row, Col = unit.Col, Cid = still.cardId, Iid = st.NextIid++,
                Name = still.cardName, Atk = still.atk, Hp = still.hp, MaxHp = still.hp, SummonedTurn = 0, Keywords = still.Keywords,
            };
            st.Units[stander.Uid] = stander;
            st.Board[stander.Row, stander.Col] = stander.Uid;
            ctrl.Render();
            yield return WatchStill(cell.ArtImage, stillB, "a still unit on a cell that showed a moving one");
            // and an empty cell shows no unit at all
            st.Board[stander.Row, stander.Col] = 0; st.Units.Remove(stander.Uid);
            ctrl.Render();
            Assert.IsFalse(cell.UnitRoot.activeSelf);

            // ---- the card on show ----
            ctrl.PlayedCard.Show(moving, "test", UiTheme.Me);
            seen.Clear();
            yield return WatchLoop(ctrl.PlayedCard.Card.ArtImage, sheet, seen, "card on show", 2f);
            Assert.AreEqual(3, seen.Count);
            ctrl.PlayedCard.Show(still, "test", UiTheme.Me);
            yield return WatchStill(ctrl.PlayedCard.Card.ArtImage, stillB, "still card on show", 4);
            ctrl.PlayedCard.ShowHidden("test", UiTheme.Me, "?", "?", "?");
            Assert.IsFalse(ctrl.PlayedCard.Card.ArtImage.enabled, "a hidden card shows no picture");
            ctrl.PlayedCard.Hide();

            // ---- the boss block ----
            var boss = ctrl.DecksMe.Boss;
            boss.SetArt(moving);
            Assert.IsTrue(boss.ArtImage.gameObject.activeSelf);
            Assert.IsFalse(boss.IconText.gameObject.activeSelf);
            seen.Clear();
            yield return WatchLoop(boss.ArtImage, sheet, seen, "boss block", 2f);
            Assert.AreEqual(3, seen.Count);
            boss.SetArt(still);
            yield return WatchStill(boss.ArtImage, stillB, "still boss", 4);
            boss.SetArt(none);
            Assert.IsFalse(boss.ArtImage.gameObject.activeSelf, "no picture: the icon is back");
            Assert.IsTrue(boss.IconText.gameObject.activeSelf);
            boss.SetArt(null);
            Assert.IsTrue(boss.IconText.gameObject.activeSelf);
        }
#endif
    }
}
