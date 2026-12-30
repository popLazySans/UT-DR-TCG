// CardAssetTests.cs — the card data as ScriptableObject assets: the CardDefinition class
// itself, the Card Library asset of the project, and that the engine plays with whatever
// the cards say. None of these tests pins a card's numbers, so balancing a card in the
// Inspector does not break them.
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UTCG.AI;
using UTCG.Core;
using UTCG.EditorTools;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class CardDefinitionTests
    {
        private readonly List<Object> _temp = new List<Object>();

        [TearDown]
        public void DestroyTemp()
        {
            foreach (var o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
        }

        private CardDefinition Card(float id, CardType type, string name)
        {
            var c = CardDefinition.Create(id, type, name, "");
            c.hp = 1;
            _temp.Add(c);
            return c;
        }

        [Test]
        public void RelatedCards_AreTheCardsTheCardNames_EachOnce()
        {
            var dummy = Card(901, CardType.Monster, "token");
            var item = Card(902, CardType.Item, "item");
            var field = Card(903, CardType.Field, "field");
            var plain = Card(904, CardType.Monster, "plain");
            Assert.AreEqual(0, plain.RelatedCards.Count, "a card that names no other card");

            var summon = Card(905, CardType.Action, "summon");
            summon.effectCard = dummy;
            Assert.AreEqual(0, summon.RelatedCards.Count, "Effect Card counts only for an Effect Kind that reads it");
            summon.effectKind = EffectKind.SummonToken;
            CollectionAssert.AreEqual(new[] { dummy }, summon.RelatedCards);
            summon.effectKind = EffectKind.AddShopItem;
            summon.effectCard = item;
            CollectionAssert.AreEqual(new[] { item }, summon.RelatedCards);

            // the Effects list: the field it brings and the item it gives; the same card twice is one, the card itself none
            var choice = Card(906, CardType.Action, "choice");
            choice.effects.Add(CardEffect.OnPlayChooseOne(EffectDo.SetField(field), EffectDo.GainItem(item), EffectDo.GainItem(item), EffectDo.GainItem(choice), EffectDo.HealSoul(SoulSide.Own, 1)));
            CollectionAssert.AreEqual(new[] { field, item }, choice.RelatedCards);

            var boss = Card(907, CardType.Boss, "boss");
            boss.requirementCard = plain;
            Assert.AreEqual(0, boss.RelatedCards.Count, "Requirement Card counts only for Summon Count");
            boss.requirementKind = RequirementKind.SummonCount;
            CollectionAssert.AreEqual(new[] { plain }, boss.RelatedCards);
        }

        private CardLibrary Library(params CardDefinition[] cards)
        {
            var lib = ScriptableObject.CreateInstance<CardLibrary>();
            lib.name = "test library";
            lib.cards.AddRange(cards);
            _temp.Add(lib);
            return lib;
        }

        [Test]
        public void CardType_HasTheNumbersTheAssetsStore()
        {
            Assert.AreEqual(0, (int)CardType.None);
            Assert.AreEqual(1, (int)CardType.Monster);
            Assert.AreEqual(2, (int)CardType.Action);
            Assert.AreEqual(3, (int)CardType.Item);
            Assert.AreEqual(4, (int)CardType.Field);
            Assert.AreEqual(5, (int)CardType.Boss);
            Assert.AreEqual(CardType.None, Card(1, CardType.None, "x").cardType);
            Assert.AreEqual(CardType.None, default(CardType), "a card nobody gave a type is None");
        }

        [Test]
        public void DeterminationCost_CountsForEveryTypeButItemAndField()
        {
            foreach (CardType type in System.Enum.GetValues(typeof(CardType)))
            {
                var card = Card(1, type, type.ToString());
                card.determinationCost = 3;
                bool free = type == CardType.Item || type == CardType.Field;
                Assert.AreEqual(!free, card.HasCost, type.ToString());
                Assert.AreEqual(free ? 0 : 3, card.Cost, type + ": the cost the engine takes");
            }
            Assert.IsTrue(Card(1, CardType.Monster, "m").IsUnitCard);
            Assert.IsTrue(Card(1, CardType.Boss, "b").IsUnitCard);
            Assert.IsFalse(Card(1, CardType.Action, "a").IsUnitCard);
        }

        [Test]
        public void Price_IsWhatAnItemCostsInTheShop_AndNothingForAnyOtherType()
        {
            foreach (CardType type in System.Enum.GetValues(typeof(CardType)))
            {
                var card = Card(1, type, type.ToString());
                card.price = 4;
                Assert.AreEqual(type == CardType.Item ? 4 : 0, card.Price, type + ": the price the shop asks");
            }
            // the owner's ruling of 2026-12-21: Dog Bone 1 G, Pie 4 G
            var db = CardDatabase.CreateDefault();
            Assert.AreEqual(1, db[CardDatabase.DogBone].Price);
            Assert.AreEqual(4, db[CardDatabase.Pie].Price);
        }

        [Test]
        public void CardInspector_DrawsEveryFieldOfTheCard()
        {
            var so = new SerializedObject(Card(1, CardType.Monster, "m"));
            foreach (var name in CardDefinitionEditor.FieldNames)
                Assert.IsNotNull(so.FindProperty(name), "the Inspector draws \"" + name + "\", which CardDefinition does not have");

            var drawn = new HashSet<string>(CardDefinitionEditor.FieldNames);
            var p = so.GetIterator();
            for (bool enter = true; p.NextVisible(enter); enter = false)
                if (p.propertyPath != "m_Script")
                    Assert.IsTrue(drawn.Contains(p.propertyPath), "CardDefinition." + p.propertyPath + " is not drawn by CardDefinitionEditor");
        }

        [Test]
        public void CardDatabase_FindsCardsByCardId_AndRefusesARepeatedId()
        {
            var a = Card(1.5f, CardType.Monster, "A");
            var b = Card(2f, CardType.Action, "B");
            var db = CardDatabase.FromDefinitions(new[] { a, b });
            Assert.AreSame(a, db[1.5f]);
            Assert.AreSame(b, db[2f]);
            Assert.IsTrue(db.Contains(2f));
            Assert.IsFalse(db.Contains(3f));
            Assert.Throws<KeyNotFoundException>(() => db.Get(3f));
            db.Add(a);   // the same card again is not a second card
            Assert.AreEqual(2, db.Count);
            var clash = Card(2f, CardType.Item, "C");
            var ex = Assert.Throws<System.ArgumentException>(() => db.Add(clash));
            StringAssert.Contains("\"B\"", ex.Message);
            StringAssert.Contains("\"C\"", ex.Message);
        }

        [Test]
        public void CardLibrary_FindProblems_NamesWhatIsWrong()
        {
            var monster = Card(1, CardType.Monster, "Monster");
            var field = Card(2, CardType.Field, "Field");
            var boss = Card(3, CardType.Boss, "Boss");
            boss.requirementKind = RequirementKind.SummonCount; boss.requirementCard = monster; boss.requirementCount = 2;
            var decks = new DeckList { boss = 3 };
            decks.main.Add(new DeckEntry(1, 4));
            decks.fieldPlayer0.Add(2); decks.fieldPlayer1.Add(2);
            Assert.IsEmpty(Library(monster, field, boss).FindProblems(decks), "a complete set");

            var untyped = Card(4, CardType.None, "Untyped");
            var twin = Card(1, CardType.Monster, "Twin");
            var problems = Library(monster, null, untyped, twin).FindProblems();
            Assert.AreEqual(3, problems.Count, string.Join(" | ", problems));
            StringAssert.Contains("empty", problems[0]);
            StringAssert.Contains("Untyped", problems[1]);
            StringAssert.Contains("Twin", problems[2]);
            StringAssert.Contains("same Card ID", problems[2]);

            // decks that name a card nobody has, or a card of the wrong type
            decks.main.Add(new DeckEntry(9, 1));
            decks.boss = 1;
            problems = Library(monster, field, boss).FindProblems(decks);
            Assert.AreEqual(2, problems.Count, string.Join(" | ", problems));
            StringAssert.Contains("Card ID 9", problems[0]);
            StringAssert.Contains("not a Boss card", problems[1]);

            // a boss whose condition counts a card that is not in the list
            var lone = Library(field, boss).FindProblems();
            Assert.AreEqual(1, lone.Count, string.Join(" | ", lone));
            StringAssert.Contains("Monster", lone[0]);
        }

        [Test]
        public void Engine_PlaysWithTheNumbersOnTheCards()
        {
            // the starter set with other numbers, as if the assets had been edited
            var db = CardDatabase.CreateDefault();
            var dog = db[CardDatabase.AnnoyingDog];
            dog.cardName = "Tuned Dog"; dog.determinationCost = 3; dog.atk = 4; dog.hp = 9;
            var acting = db[CardDatabase.JustActing];
            acting.determinationCost = 1; acting.effectAmount = 5;
            var boss = db[CardDatabase.BiggerAnnoyingDog];
            boss.requirementCount = 1;
            foreach (var c in db.All) _temp.Add(c);

            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Cards = db });
            var p0 = st.Players[0];
            p0.Hand.Insert(0, new CardInstance(900, CardDatabase.AnnoyingDog));
            p0.Hand.Insert(0, new CardInstance(901, CardDatabase.JustActing));
            p0.MaxD = 4; p0.D = 2;
            Assert.IsFalse(GameEngine.Apply(st, GameAction.Summon(900, 3, 0)).Ok, "2 D do not pay a cost of 3");
            p0.D = 4;
            var summon = GameEngine.Apply(st, GameAction.Summon(900, 3, 0));
            Assert.IsTrue(summon.Ok, summon.Reason);
            Assert.AreEqual(1, p0.D, "4 - 3");
            var unit = st.Units[summon.Uid];
            Assert.AreEqual("Tuned Dog", unit.Name);
            Assert.AreEqual(4, unit.Atk); Assert.AreEqual(9, unit.Hp); Assert.AreEqual(9, unit.MaxHp);
            Assert.AreEqual(CardDatabase.AnnoyingDog, unit.Cid, "a unit remembers its card by Card ID");
            Assert.IsTrue(p0.Boss.Revealed, "one summon meets a requirement count of 1");

            int bonus = GameEngine.FieldBonus(st);
            var play = GameEngine.Apply(st, GameAction.Play(901, st.Players[1].SoulUid));
            Assert.IsTrue(play.Ok, play.Reason);
            Assert.AreEqual(0, p0.D, "1 - 1");
            Assert.AreEqual(20 - 5 - bonus, st.SoulOf(1).Hp, "effect amount 5 plus the field bonus");
        }
    }

    /// <summary>The assets in Assets/Cards: what the Game scene really plays with.</summary>
    [TestFixture]
    public class CardAssetTests
    {
        private static CardLibrary LoadLibrary()
        {
            var library = UtcgCardAssetBuilder.LoadLibrary();
            Assert.IsNotNull(library, "no Card Library at " + UtcgCardAssetBuilder.LibraryPath + " (menu: UTCG > Create Missing Card Assets)");
            return library;
        }

        [Test]
        public void CardLibraryAsset_CanBePlayedWith()
        {
            var library = LoadLibrary();
            Assert.IsNotEmpty(library.cards);
            var problems = library.FindProblems(DeckList.CreateDefault());
            Assert.IsEmpty(problems, "the Card Library and the starter decks do not fit:\n" + string.Join("\n", problems));
            Assert.AreEqual(library.cards.Count, library.CreateDatabase().Count);
        }

        [Test]
        public void EveryCardAsset_IsInTheCardLibrary()
        {
            var library = LoadLibrary();
            var cards = UtcgCardAssetBuilder.FindCardAssets();
            Assert.IsNotEmpty(cards);
            foreach (var card in cards)
                Assert.IsTrue(library.cards.Contains(card), AssetDatabase.GetAssetPath(card) + " is not in the Card Library, so the game does not know it");
        }

        [Test]
        public void CardAssets_PlayWholeGames()
        {
            // bot against bot on the asset data; BotVsBotSimulation throws on the first broken invariant
            var cards = LoadLibrary().CreateDatabase();
            var stats = BotVsBotSimulation.Run(30, BotVsBotTests.FirstSeed, cards);
            TestContext.WriteLine(stats.ToString());
            foreach (var line in stats.ErrorLines) TestContext.WriteLine(line);
            Assert.AreEqual(30, stats.Games, "every game must finish or hit the turn limit");
            Assert.AreEqual(0, stats.ActionErrors, "the bot must never produce an action the engine rejects");
        }
    }
}
