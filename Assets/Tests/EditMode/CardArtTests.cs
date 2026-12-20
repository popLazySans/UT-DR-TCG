// CardArtTests.cs — the two kinds of picture a card can have: a still sprite (Art) and a
// sprite sheet (Art Animation, a Frame Animation asset). What the card says its picture is,
// that the Inspector draws both fields, and that every sprite sheet the project's cards
// point at can be played. No card's numbers and no card's choice of picture are pinned.
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UTCG.Core;
using UTCG.EditorTools;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class CardArtTests
    {
        private readonly List<Object> _temp = new List<Object>();

        [TearDown]
        public void DestroyTemp()
        {
            foreach (var o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
        }

        private Sprite NewSprite(string name)
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            sprite.name = name;
            _temp.Add(sprite);
            return sprite;
        }

        private FrameAnimation NewAnimation(params Sprite[] sprites)
        {
            var animation = ScriptableObject.CreateInstance<FrameAnimation>();
            foreach (var s in sprites) animation.frames.Add(new FrameAnimation.Frame { sprite = s, seconds = 0.1f });
            _temp.Add(animation);
            return animation;
        }

        private CardDefinition NewCard(Sprite art, FrameAnimation animation)
        {
            var card = CardDefinition.Create(9300f, CardType.Monster, "Picture Test", "");
            card.art = art;
            card.artAnimation = animation;
            _temp.Add(card);
            return card;
        }

        [Test]
        public void ACard_TakesAStillPicture_ASpriteSheet_Both_OrNeither()
        {
            Sprite still = NewSprite("still"), f0 = NewSprite("f0"), f1 = NewSprite("f1");

            var none = NewCard(null, null);
            Assert.IsFalse(none.HasArtAnimation);
            Assert.IsNull(none.StillArt, "no picture at all");

            var stillOnly = NewCard(still, null);
            Assert.IsFalse(stillOnly.HasArtAnimation);
            Assert.AreSame(still, stillOnly.StillArt);

            var sheetOnly = NewCard(null, NewAnimation(f0, f1));
            Assert.IsTrue(sheetOnly.HasArtAnimation, "a sprite sheet with frames: the picture moves");
            Assert.AreSame(f0, sheetOnly.StillArt, "without Art, the card's still picture is the first frame of its sheet");

            var both = NewCard(still, NewAnimation(f0, f1));
            Assert.IsTrue(both.HasArtAnimation);
            Assert.AreSame(still, both.StillArt, "Art stays the still picture of a card that has both");

            var emptySheet = NewCard(still, NewAnimation());
            Assert.IsFalse(emptySheet.HasArtAnimation, "a Frame Animation without frames moves nothing");
            Assert.AreSame(still, emptySheet.StillArt);
            Assert.IsNull(NewCard(null, NewAnimation()).StillArt);

            var firstFrameEmpty = NewCard(null, NewAnimation(null, f1));
            Assert.AreSame(f1, firstFrameEmpty.StillArt, "a frame without sprite is passed over");
        }

        [Test]
        public void CardInspector_DrawsBothPictureFields()
        {
            CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "art");
            CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "artAnimation");
        }

        [Test]
        public void CardLibrary_EverySpriteSheetOfACardCanBePlayed()
        {
            var library = UtcgCardAssetBuilder.LoadLibrary();
            Assert.IsNotNull(library, "the project has a Card Library");
            int sheets = 0, stills = 0, none = 0;
            foreach (var card in library.cards)
            {
                if (card == null) continue;
                if (card.artAnimation == null)
                {
                    if (card.art != null) stills++; else none++;
                    continue;
                }
                sheets++;
                var animation = card.artAnimation;
                Assert.Greater(animation.FrameCount, 0, card.cardName + ": its Art Animation has frames");
                Assert.Greater(animation.TotalSeconds, 0f, card.cardName + ": its frames take time");
                for (int i = 0; i < animation.FrameCount; i++)
                    Assert.IsNotNull(animation.frames[i].sprite, card.cardName + ": frame " + i + " of " + animation.name + " has a sprite");
                Assert.IsNotNull(card.StillArt, card.cardName);
            }
            Debug.Log("card pictures: " + sheets + " sprite sheet(s), " + stills + " still picture(s), " + none + " card(s) without picture");
        }
    }
}
