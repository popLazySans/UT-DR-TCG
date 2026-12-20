// DeckList.cs — port of DECKS in cards.js (starter decks, same for both players).
// A deck names its cards by Card ID (CardDefinition.cardId).
// There are two starter decks: Test1, the test deck of set 1 (CARDS.md part 6), which the
// Game scene plays, and Mock, the deck of the mock cards the game started with, which the
// engine falls back on when it is given no deck (the engine tests).
using System;
using System.Collections.Generic;

namespace UTCG.Core
{
    [Serializable]
    public struct DeckEntry
    {
        /// <summary>Card ID of the card.</summary>
        public float cid;
        public int count;
        public DeckEntry(float cid, int count) { this.cid = cid; this.count = count; }
    }

    /// <summary>The starter decks written in code (DeckList.Create). The numbers are what the scene stores.</summary>
    public enum StarterDeckKind
    {
        /// <summary>Set 1: two of each of its eleven monsters, 2 Annoying Dog, 6 Just Acting.</summary>
        Test1 = 0,
        /// <summary>The mock deck: 18 Annoying Dog, 12 Just Acting.</summary>
        Mock = 1,
    }

    [Serializable]
    public sealed class DeckList
    {
        /// <summary>How many cards each part of a player's deck holds (the starter decks have exactly these).</summary>
        public const int MainSize = 30, ItemSize = 10, FieldSize = 3, BossSize = 1;

        public List<DeckEntry> main = new List<DeckEntry>();
        public List<DeckEntry> item = new List<DeckEntry>();
        public List<float> fieldPlayer0 = new List<float>();
        public List<float> fieldPlayer1 = new List<float>();
        public float boss;

        public List<float> FieldFor(int player) => player == 0 ? fieldPlayer0 : fieldPlayer1;

        public int MainCount { get { int n = 0; foreach (var e in main) n += e.count; return n; } }
        public int ItemCount { get { int n = 0; foreach (var e in item) n += e.count; return n; } }

        /// <summary>The starter deck of this kind.</summary>
        public static DeckList Create(StarterDeckKind kind) => kind == StarterDeckKind.Mock ? CreateDefault() : CreateTest1();

        /// <summary>
        /// The test deck of set 1 (CARDS.md part 6): main = two of each monster of set 1 (22),
        /// 2 Annoying Dog (so that the mock boss can still be turned face up) and 6 Just Acting;
        /// item deck, field cards and boss as in the mock deck.
        /// </summary>
        public static DeckList CreateTest1()
        {
            var d = CreateDefault();
            d.main.Clear();
            foreach (float cid in CardDatabase.Set1) d.main.Add(new DeckEntry(cid, 2));
            d.main.Add(new DeckEntry(CardDatabase.AnnoyingDog, 2));
            d.main.Add(new DeckEntry(CardDatabase.JustActing, 6));
            return d;
        }

        /// <summary>
        /// The mock deck: main = 30, item = 10, field = 3 each, one boss — exactly DECKS in cards.js.
        /// What the engine plays when it is given no deck.
        /// </summary>
        public static DeckList CreateDefault()
        {
            var d = new DeckList();
            d.main.Add(new DeckEntry(CardDatabase.AnnoyingDog, 18));
            d.main.Add(new DeckEntry(CardDatabase.JustActing, 12));
            d.item.Add(new DeckEntry(CardDatabase.Pie, 3));
            d.item.Add(new DeckEntry(CardDatabase.DogBone, 7));
            d.fieldPlayer0.AddRange(new[] { CardDatabase.StrangeForest, CardDatabase.Blank, CardDatabase.Blank });
            d.fieldPlayer1.AddRange(new[] { CardDatabase.StrangeForest, CardDatabase.StrangeForest, CardDatabase.Blank });
            d.boss = CardDatabase.BiggerAnnoyingDog;
            return d;
        }
    }
}
