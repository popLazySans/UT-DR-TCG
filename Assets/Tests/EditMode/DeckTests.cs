// DeckTests.cs — the player's own decks: what a SavedDeck accepts, how it turns into the deck
// the engine plays, how DeckStore keeps decks as files (in a temporary folder, never the
// player's), and that the engine deals each player from that player's own deck.
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UTCG.Core;
using UTCG.Presentation;
using Object = UnityEngine.Object;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class SavedDeckTests
    {
        private readonly List<Object> _temp = new List<Object>();

        [TearDown]
        public void DestroyTemp()
        {
            foreach (var o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
        }

        private CardDefinition Card(float id, CardType type, int cost = 1)
        {
            var c = CardDefinition.Create(id, type, type + " " + id, "");
            c.determinationCost = cost;
            c.hp = 1;
            _temp.Add(c);
            return c;
        }

        [Test]
        public void EachCardType_GoesIntoItsPart()
        {
            Assert.IsTrue(SavedDeck.TrySectionOf(CardType.Monster, out var s)); Assert.AreEqual(DeckSection.Main, s);
            Assert.IsTrue(SavedDeck.TrySectionOf(CardType.Action, out s)); Assert.AreEqual(DeckSection.Main, s);
            Assert.IsFalse(SavedDeck.TrySectionOf(CardType.Item, out _), "items are bought in the shop: no part of a deck holds them");
            CollectionAssert.AreEqual(new[] { DeckSection.Main, DeckSection.Field, DeckSection.Boss }, SavedDeck.Sections);
            Assert.IsFalse(SavedDeck.HasSection(DeckSection.Item));
            Assert.AreEqual(0, SavedDeck.Capacity(DeckSection.Item));
            Assert.IsFalse(new SavedDeck().CanAdd(Card(5, CardType.Item)));
            Assert.IsTrue(SavedDeck.TrySectionOf(CardType.Field, out s)); Assert.AreEqual(DeckSection.Field, s);
            Assert.IsTrue(SavedDeck.TrySectionOf(CardType.Boss, out s)); Assert.AreEqual(DeckSection.Boss, s);
            Assert.IsFalse(SavedDeck.TrySectionOf(CardType.None, out _), "a card with no type goes nowhere");
            Assert.IsFalse(new SavedDeck().CanAdd(Card(9, CardType.None)));
        }

        [Test]
        public void Add_FillsEachPartUpToItsSize_AnyCardAnyNumberOfTimes()
        {
            var deck = SavedDeck.CreateNew("x");
            var monster = Card(1, CardType.Monster);
            var action = Card(2, CardType.Action);
            for (int i = 0; i < 20; i++) Assert.IsTrue(deck.Add(monster), "copy " + (i + 1) + ": no limit per card");
            for (int i = 0; i < 10; i++) Assert.IsTrue(deck.Add(action));
            Assert.AreEqual(DeckList.MainSize, deck.Count(DeckSection.Main));
            Assert.IsFalse(deck.Add(monster), "the main deck is full at 30");
            Assert.IsFalse(deck.CanAdd(action));
            Assert.AreEqual(DeckList.MainSize, deck.Count(DeckSection.Main), "a refused card changes nothing");
            Assert.AreEqual(1, deck.main.FindAll(e => e.cid == 1).Count, "copies of a card share one entry");
            Assert.AreEqual(20, deck.CountOf(1));

            Assert.IsFalse(deck.Add(Card(5, CardType.Item)), "no items: they are bought in the shop");
            Assert.AreEqual(0, deck.Count(DeckSection.Item));
            var field = Card(3, CardType.Field);
            for (int i = 0; i < DeckList.FieldSize; i++) Assert.IsTrue(deck.Add(field));
            Assert.IsFalse(deck.Add(field), "field cards stop at 3");
            Assert.IsFalse(deck.IsComplete, "no boss yet");
            var boss = Card(7, CardType.Boss);
            Assert.IsTrue(deck.Add(boss));
            Assert.IsFalse(deck.Add(Card(8, CardType.Boss)), "one boss");
            Assert.IsTrue(deck.IsComplete);
        }

        [Test]
        public void Remove_TakesOneCopy_AndDropsTheEntryAtZero()
        {
            var deck = SavedDeck.CreateNew("x");
            var monster = Card(1, CardType.Monster);
            deck.Add(monster); deck.Add(monster);
            Assert.IsTrue(deck.Remove(1));
            Assert.AreEqual(1, deck.CountOf(1));
            Assert.IsTrue(deck.Remove(1));
            Assert.AreEqual(0, deck.main.Count, "no entry with a count of 0 is kept");
            Assert.IsFalse(deck.Remove(1), "nothing left to take out");
        }

        [Test]
        public void ToDeckList_IsWhatTheEngineDealsFrom()
        {
            var deck = SavedDeck.CreateNew("x");
            deck.main.Add(new DeckEntry(CardDatabase.AnnoyingDog, 25));
            deck.main.Add(new DeckEntry(CardDatabase.JustActing, 5));
            deck.field.Add(new DeckEntry(CardDatabase.StrangeForest, 2));
            deck.field.Add(new DeckEntry(CardDatabase.Blank, 1));
            deck.boss.Add(new DeckEntry(CardDatabase.BiggerAnnoyingDog, 1));
            Assert.IsTrue(deck.IsComplete);

            var list = deck.ToDeckList();
            Assert.AreEqual(DeckList.MainSize, list.MainCount);
            Assert.AreEqual(0, list.ItemCount, "no items: they are bought in the shop");
            var fields = new[] { CardDatabase.StrangeForest, CardDatabase.StrangeForest, CardDatabase.Blank };
            CollectionAssert.AreEqual(fields, list.FieldFor(0), "the deck brings its own field cards in either seat");
            CollectionAssert.AreEqual(fields, list.FieldFor(1));
            Assert.AreEqual(CardDatabase.BiggerAnnoyingDog, list.boss);
            Assert.AreEqual(0, CardLibraryProblems(list).Count, "the starter cards can play it");
        }

        private static List<string> CardLibraryProblems(DeckList list)
        {
            var lib = ScriptableObject.CreateInstance<CardLibrary>();
            try
            {
                foreach (var c in CardDatabase.CreateDefault().All) lib.cards.Add(c);
                return lib.FindProblems(list);
            }
            finally { Object.DestroyImmediate(lib); }
        }

        [Test]
        public void Json_KeepsNameIdsAndCounts()
        {
            var deck = SavedDeck.CreateNew("เด็คทดสอบ \"1\"");
            deck.main.Add(new DeckEntry(1.5f, 3));
            deck.main.Add(new DeckEntry(12.25f, 27));
            deck.boss.Add(new DeckEntry(7f, 1));
            deck.savedAt = 638000000000000000L;
            var back = JsonUtility.FromJson<SavedDeck>(JsonUtility.ToJson(deck, true));
            Assert.AreEqual(deck.id, back.id);
            Assert.AreEqual(deck.savedAt, back.savedAt);
            Assert.IsTrue(deck.SameContentAs(back), "name and every entry survive the file");
            Assert.AreEqual(1.5f, back.main[0].cid, "a Card ID with a fraction stays exact");
        }

        [Test]
        public void Clone_IsACopy_AndSameContentAsComparesNameAndCards()
        {
            var deck = SavedDeck.CreateNew("a");
            deck.Add(Card(1, CardType.Monster));
            var copy = deck.Clone();
            Assert.IsTrue(deck.SameContentAs(copy));
            Assert.AreEqual(deck.id, copy.id);
            copy.Add(Card(1, CardType.Monster));
            Assert.AreEqual(1, deck.CountOf(1), "changing the copy leaves the original alone");
            Assert.IsFalse(deck.SameContentAs(copy));
            copy.Remove(1);
            Assert.IsTrue(deck.SameContentAs(copy));
            copy.name = "b";
            Assert.IsFalse(deck.SameContentAs(copy), "the name counts");
        }

        [Test]
        public void AFileWithoutLists_StillWorks()
        {
            var deck = JsonUtility.FromJson<SavedDeck>("{\"id\":\"abc\",\"name\":\"old\"}");
            Assert.AreEqual(0, deck.Count(DeckSection.Main));
            Assert.IsFalse(deck.IsComplete);
            Assert.IsTrue(deck.Add(Card(1, CardType.Monster)));
            Assert.AreEqual(SoulColor.Red, deck.Soul, "a deck saved before decks named a Soul is red");
        }

        [Test]
        public void AFileFromBeforeTheShop_LosesItsItems_AndStaysComplete()
        {
            var deck = JsonUtility.FromJson<SavedDeck>("{\"id\":\"abc\",\"name\":\"old\",\"main\":[{\"cid\":1.0,\"count\":30}],"
                + "\"item\":[{\"cid\":30.0,\"count\":10}],\"field\":[{\"cid\":20.0,\"count\":3}],\"boss\":[{\"cid\":40.0,\"count\":1}]}");
            Assert.AreEqual(0, deck.Count(DeckSection.Item), "the items of an old file are dropped");
            Assert.AreEqual(0, deck.item.Count);
            Assert.IsTrue(deck.IsComplete, "main, field and boss: a whole deck");
            Assert.AreEqual(0, deck.ToDeckList().ItemCount);
            Assert.IsFalse(JsonUtility.ToJson(deck).Contains("\"cid\":30.0"), "saved again, the file has no items");
        }

        [Test]
        public void ADeck_NamesItsSoul_AndTheFileKeepsIt()
        {
            Assert.AreEqual(SoulColor.Red, new SavedDeck().Soul);
            Assert.AreEqual(SoulColor.Red, SavedDeck.CreateNew("x").Soul, "red unless another Soul is chosen");
            foreach (var def in SoulDefinition.All)
            {
                var deck = SavedDeck.CreateNew("เด็ค " + def.Id, def.Color);
                Assert.AreEqual(def.Color, deck.Soul);
                Assert.AreEqual(def.Id, deck.soul, "the file names the Soul in words");
                string json = JsonUtility.ToJson(deck, true);
                StringAssert.Contains("\"soul\": \"" + def.Id + "\"", json);
                var back = JsonUtility.FromJson<SavedDeck>(json);
                Assert.AreEqual(def.Color, back.Soul);
                Assert.IsTrue(deck.SameContentAs(back));
                Assert.AreEqual(def.Color, deck.Clone().Soul);
            }
            var a = SavedDeck.CreateNew("a", SoulColor.Green);
            var b = a.Clone();
            b.Soul = SoulColor.Cyan;
            Assert.IsFalse(a.SameContentAs(b), "another Soul is another deck");
            Assert.AreEqual(SoulColor.Green, a.Soul);

            // a Soul the game does not know, or none at all, is red
            Assert.AreEqual(SoulColor.Red, JsonUtility.FromJson<SavedDeck>("{\"id\":\"abc\",\"soul\":\"orange\"}").Soul);
            Assert.AreEqual(SoulColor.Red, JsonUtility.FromJson<SavedDeck>("{\"id\":\"abc\",\"soul\":\"\"}").Soul);
            Assert.AreEqual(SoulColor.Purple, JsonUtility.FromJson<SavedDeck>("{\"id\":\"abc\",\"soul\":\"PURPLE\"}").Soul);
        }

        [Test]
        public void ACardOfAnotherSoul_DoesNotGoIntoTheDeck()
        {
            var plain = Card(1, CardType.Monster);
            var yellowOnly = Card(2, CardType.Monster);
            yellowOnly.tribe = CardTribe.Yellow;
            var cards = CardDatabase.FromDefinitions(new[] { plain, yellowOnly });

            var red = SavedDeck.CreateNew("แดง", SoulColor.Red);
            Assert.IsTrue(red.Allows(plain));
            Assert.IsFalse(red.Allows(yellowOnly));
            Assert.IsFalse(red.CanAdd(yellowOnly));
            Assert.IsFalse(red.Add(yellowOnly));
            Assert.AreEqual(0, red.CountOf(2));
            Assert.IsTrue(red.Add(plain));

            var yellow = SavedDeck.CreateNew("เหลือง", SoulColor.Yellow);
            Assert.IsTrue(yellow.Add(yellowOnly));
            Assert.IsTrue(yellow.Add(yellowOnly));
            Assert.IsTrue(yellow.Add(plain));
            Assert.AreEqual(0, yellow.CountOfOtherSouls(cards));

            // the Soul is changed afterwards: the cards stay, and are counted as not belonging
            yellow.Soul = SoulColor.Green;
            Assert.AreEqual(2, yellow.CountOfOtherSouls(cards));
            Assert.IsTrue(yellow.Remove(2));
            Assert.AreEqual(1, yellow.CountOfOtherSouls(cards));
            Assert.AreEqual(0, yellow.CountOfOtherSouls(null));
        }
    }

    [TestFixture]
    public class DeckStoreTests
    {
        private string _folder;

        [SetUp]
        public void MakeFolderName()
        {
            _folder = Path.Combine(Path.GetTempPath(), "utcg-deckstore-test-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void AMissingFolder_HasNoDecks_AndIsNotCreatedByReading()
        {
            var store = new DeckStore(_folder);
            Assert.AreEqual(0, store.LoadAll().Count);
            Assert.IsFalse(Directory.Exists(_folder), "reading creates nothing");
        }

        [Test]
        public void Save_WritesOneFilePerDeck_AndLoadAllReadsThemBack_LastSavedFirst()
        {
            var store = new DeckStore(_folder);
            var first = SavedDeck.CreateNew("แรก");
            first.main.Add(new DeckEntry(1, 30));
            store.Save(first);
            System.Threading.Thread.Sleep(30);   // a later savedAt
            var second = SavedDeck.CreateNew("สอง");
            store.Save(second);

            Assert.IsTrue(File.Exists(Path.Combine(_folder, first.id + ".json")), "named after the deck's id");
            Assert.AreEqual(2, Directory.GetFiles(_folder).Length, "nothing else is left in the folder");
            Assert.Greater(first.savedAt, 0);
            var decks = store.LoadAll();
            Assert.AreEqual(2, decks.Count);
            Assert.AreEqual("สอง", decks[0].name, "the last saved first");
            Assert.IsTrue(first.SameContentAs(decks[1]));

            first.name = "แรก (แก้)";
            System.Threading.Thread.Sleep(30);
            store.Save(first);
            decks = store.LoadAll();
            Assert.AreEqual(2, decks.Count, "saving again replaces the file");
            Assert.AreEqual("แรก (แก้)", decks[0].name);
        }

        [Test]
        public void ABrokenFile_IsSkippedAndReported_TheOthersStillLoad()
        {
            var store = new DeckStore(_folder);
            store.Save(SavedDeck.CreateNew("ดี"));
            File.WriteAllText(Path.Combine(_folder, "broken.json"), "{ not json");
            var problems = new List<string>();
            var decks = store.LoadAll(problems);
            Assert.AreEqual(1, decks.Count);
            Assert.AreEqual(1, problems.Count);
            StringAssert.Contains("broken.json", problems[0]);
            Assert.IsTrue(File.Exists(Path.Combine(_folder, "broken.json")), "a file that cannot be read is left alone");
        }

        [Test]
        public void Delete_RemovesTheFile()
        {
            var store = new DeckStore(_folder);
            var deck = SavedDeck.CreateNew("ลบ");
            store.Save(deck);
            Assert.IsTrue(store.Delete(deck.id));
            Assert.AreEqual(0, store.LoadAll().Count);
            Assert.IsFalse(store.Delete(deck.id), "already gone");
        }
    }

    [TestFixture]
    public class PlayerDeckEngineTests
    {
        private static Dictionary<float, int> CardsOf(PlayerState p)
        {
            var counts = new Dictionary<float, int>();
            foreach (var pile in new[] { p.Deck, p.ItemDeck, p.Hand })
                foreach (var inst in pile) counts[inst.Cid] = (counts.TryGetValue(inst.Cid, out int n) ? n : 0) + 1;
            return counts;
        }

        [Test]
        public void PlayerDecks_DealsEachPlayerFromTheirOwnDeck()
        {
            var mine = new DeckList();
            mine.main.Add(new DeckEntry(CardDatabase.JustActing, 30));
            mine.item.Add(new DeckEntry(CardDatabase.Pie, 10));
            mine.fieldPlayer0.AddRange(new[] { CardDatabase.Blank, CardDatabase.Blank, CardDatabase.Blank });
            mine.fieldPlayer1.AddRange(mine.fieldPlayer0);
            mine.boss = CardDatabase.BiggerAnnoyingDog;

            // items dealt from the deck: the prototype rule (the item shop off)
            var st = GameEngine.CreateGame(new GameOptions { Seed = 11, PlayerDecks = new[] { mine, null }, Rules = new Rules { ItemShop = false } });
            Assert.AreSame(mine, st.PlayerDecks[0]);
            Assert.AreSame(st.Decks, st.PlayerDecks[1], "null = the shared deck");
            var p0 = CardsOf(st.Players[0]);
            Assert.AreEqual(2, p0.Count);
            Assert.AreEqual(30, p0[CardDatabase.JustActing]);
            Assert.AreEqual(10, p0[CardDatabase.Pie]);
            var p1 = CardsOf(st.Players[1]);
            Assert.AreEqual(18, p1[CardDatabase.AnnoyingDog]);
            Assert.AreEqual(12, p1[CardDatabase.JustActing]);
            Assert.AreEqual(3, p1[CardDatabase.Pie]);
            Assert.AreEqual(7, p1[CardDatabase.DogBone]);
            Assert.AreEqual(CardDatabase.BiggerAnnoyingDog, st.Players[0].Boss.Inst.Cid);

            var field = new List<float>();
            foreach (var inst in st.FieldDeck) field.Add(inst.Cid);
            field.Add(st.FieldCard.Cid);
            Assert.AreEqual(6, field.Count, "three field cards from each player");
            Assert.AreEqual(4, field.FindAll(c => c == CardDatabase.Blank).Count, "my three Blank and the starter deck's one for player 1");

            // with the item shop (the default) the items of a deck list are dealt to nobody
            st = GameEngine.CreateGame(new GameOptions { Seed = 11, PlayerDecks = new[] { mine, null } });
            p0 = CardsOf(st.Players[0]);
            Assert.AreEqual(1, p0.Count);
            Assert.AreEqual(30, p0[CardDatabase.JustActing]);
            p1 = CardsOf(st.Players[1]);
            Assert.IsFalse(p1.ContainsKey(CardDatabase.Pie) || p1.ContainsKey(CardDatabase.DogBone));
            Assert.AreEqual(30, p1[CardDatabase.AnnoyingDog] + p1[CardDatabase.JustActing]);
            foreach (var pl in st.Players) Assert.AreEqual(0, pl.Bag.Count + pl.ItemDeck.Count);
        }

        [Test]
        public void NoPlayerDecks_IsTheSameGameAsBefore()
        {
            var a = GameEngine.CreateGame(new GameOptions { Seed = 5 });
            var b = GameEngine.CreateGame(new GameOptions { Seed = 5, PlayerDecks = new DeckList[] { null, null } });
            Assert.AreEqual(a.Log.Count, b.Log.Count);
            for (int i = 0; i < a.Log.Count; i++) Assert.AreEqual(a.Log[i].Msg, b.Log[i].Msg);
            for (int p = 0; p < 2; p++)
            {
                Assert.AreEqual(a.Players[p].Hand.Count, b.Players[p].Hand.Count);
                for (int i = 0; i < a.Players[p].Hand.Count; i++) Assert.AreEqual(a.Players[p].Hand[i].Cid, b.Players[p].Hand[i].Cid);
                for (int i = 0; i < a.Players[p].Deck.Count; i++) Assert.AreEqual(a.Players[p].Deck[i].Cid, b.Players[p].Deck[i].Cid);
            }
            Assert.AreSame(a.Decks, a.PlayerDecks[0]);
            Assert.AreSame(a.Decks, a.PlayerDecks[1]);
        }
    }
}
