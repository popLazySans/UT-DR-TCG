// SavedDeck.cs — a deck the player puts together in the deck builder and keeps (one JSON
// file each, see DeckStore). It holds the three parts of a player's deck:
//   main  : Monster and Action cards, DeckList.MainSize (30)
//   field : Field cards, DeckList.FieldSize (3)
//   boss  : the Boss card, DeckList.BossSize (1)
// Items are no part of a deck: they are bought in the shop during the game (Rules.ItemShop, the
// owner's ruling of 2026-12-21). The item list stays so that a file from before that still
// reads; the items it held are dropped as it is read, and the deck is saved again without them.
// Any card may be put in any number of times as long as its part has room: there is no
// limit per card yet. ToDeckList() turns a complete deck into what the engine plays with.
// A deck also names the Soul it is played with (chosen before the deck is put together): a
// card that belongs to another Soul (CardDefinition.tribe) cannot go into it.
using System;
using System.Collections.Generic;

namespace UTCG.Core
{
    /// <summary>
    /// The part of a deck a card goes into, decided by its Card Type. The numbers are what the views
    /// of the deck builder index their parts by. Item is no longer a part a deck has (SavedDeck.Sections).
    /// </summary>
    public enum DeckSection { Main = 0, Item = 1, Field = 2, Boss = 3 }

    [Serializable]
    public sealed class SavedDeck
    {
        /// <summary>The parts a deck has, in the order they are shown. No Item part: items come from the shop.</summary>
        public static readonly DeckSection[] Sections = { DeckSection.Main, DeckSection.Field, DeckSection.Boss };

        /// <summary>Is this one of the parts a deck has (Sections)?</summary>
        public static bool HasSection(DeckSection section) => Array.IndexOf(Sections, section) >= 0;

        /// <summary>Stays the same for the life of the deck; the file is named after it.</summary>
        public string id = "";
        public string name = "";
        /// <summary>When it was last saved, in DateTime.UtcNow.Ticks (0 = never).</summary>
        public long savedAt;
        /// <summary>The Soul the deck is played with, by its id: "red", "yellow", "purple", "green", "cyan" (SoulDefinition). Read it through Soul.</summary>
        public string soul = "red";
        public List<DeckEntry> main = new List<DeckEntry>();
        public List<DeckEntry> item = new List<DeckEntry>();
        public List<DeckEntry> field = new List<DeckEntry>();
        public List<DeckEntry> boss = new List<DeckEntry>();

        public static SavedDeck CreateNew(string name, SoulColor soul = SoulColor.Red)
        {
            return new SavedDeck { id = Guid.NewGuid().ToString("N"), name = name ?? "", Soul = soul };
        }

        /// <summary>The Soul the deck is played with. A file from before decks named a Soul, or one that names none the game knows, is red.</summary>
        public SoulColor Soul
        {
            get => SoulDefinition.TryParse(soul, out var colour) ? colour : SoulColor.Red;
            set => soul = SoulDefinition.Get(value).Id;
        }

        /// <summary>May the card be in a deck of this Soul? Yes unless it belongs to another Soul.</summary>
        public bool Allows(CardDefinition card) => card != null && SoulDefinition.Allows(card.tribe, Soul);

        /// <summary>Copies in the deck of cards that belong to another Soul (left over after the deck's Soul was changed). The deck cannot be played while there are any.</summary>
        public int CountOfOtherSouls(CardDatabase cards)
        {
            int n = 0;
            if (cards == null) return n;
            foreach (var section in Sections)
                foreach (var e in Entries(section))
                    if (e.count > 0 && cards.TryGet(e.cid, out var card) && !Allows(card)) n += e.count;
            return n;
        }

        /// <summary>Which part of a deck a card of this type goes into; false for an Item (bought in the shop, never in a deck) and a card with no type.</summary>
        public static bool TrySectionOf(CardType type, out DeckSection section)
        {
            switch (type)
            {
                case CardType.Monster:
                case CardType.Action: section = DeckSection.Main; return true;
                case CardType.Item: section = DeckSection.Item; return false;
                case CardType.Field: section = DeckSection.Field; return true;
                case CardType.Boss: section = DeckSection.Boss; return true;
                default: section = DeckSection.Main; return false;
            }
        }

        public static int Capacity(DeckSection section)
        {
            switch (section)
            {
                case DeckSection.Main: return DeckList.MainSize;
                case DeckSection.Item: return 0;   // no part of a deck
                case DeckSection.Field: return DeckList.FieldSize;
                default: return DeckList.BossSize;
            }
        }

        public List<DeckEntry> Entries(DeckSection section)
        {
            Repair();
            switch (section)
            {
                case DeckSection.Main: return main;
                case DeckSection.Item: return item;
                case DeckSection.Field: return field;
                default: return boss;
            }
        }

        /// <summary>How many cards the part holds now.</summary>
        public int Count(DeckSection section)
        {
            int n = 0;
            foreach (var e in Entries(section)) n += e.count;
            return n;
        }

        /// <summary>How many copies of this card are in the deck (in whichever part holds it).</summary>
        public int CountOf(float cardId)
        {
            int n = 0;
            foreach (var section in Sections)
                foreach (var e in Entries(section))
                    if (e.cid == cardId) n += e.count;
            return n;
        }

        public bool IsFull(DeckSection section) => Count(section) >= Capacity(section);

        /// <summary>Every part holds exactly as many cards as it should: the deck can be played.</summary>
        public bool IsComplete
        {
            get
            {
                foreach (var section in Sections) if (Count(section) != Capacity(section)) return false;
                return true;
            }
        }

        public bool CanAdd(CardDefinition card)
        {
            return card != null && !card.token && Allows(card) && TrySectionOf(card.cardType, out var section) && !IsFull(section);   // a token is in no deck
        }

        /// <summary>Puts one more copy of the card in its part; false (and nothing changes) when the part is full or the card belongs to another Soul.</summary>
        public bool Add(CardDefinition card)
        {
            if (!CanAdd(card)) return false;
            TrySectionOf(card.cardType, out var section);
            var list = Entries(section);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].cid != card.cardId) continue;
                list[i] = new DeckEntry(card.cardId, list[i].count + 1);
                return true;
            }
            list.Add(new DeckEntry(card.cardId, 1));
            return true;
        }

        /// <summary>Takes one copy of the card out of the deck; false when there is none.</summary>
        public bool Remove(float cardId)
        {
            foreach (var section in Sections)
            {
                var list = Entries(section);
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].cid != cardId || list[i].count <= 0) continue;
                    if (list[i].count == 1) list.RemoveAt(i);
                    else list[i] = new DeckEntry(cardId, list[i].count - 1);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The deck as the engine plays it. Both field lists are this deck's field cards, so the
        /// deck brings the same field cards whichever seat it plays in. Only meaningful when IsComplete.
        /// </summary>
        public DeckList ToDeckList()
        {
            var d = new DeckList();
            foreach (var e in Entries(DeckSection.Main)) if (e.count > 0) d.main.Add(e);
            foreach (var e in Entries(DeckSection.Field))
                for (int i = 0; i < e.count; i++) { d.fieldPlayer0.Add(e.cid); d.fieldPlayer1.Add(e.cid); }
            foreach (var e in Entries(DeckSection.Boss))
                if (e.count > 0) { d.boss = e.cid; break; }
            return d;
        }

        public SavedDeck Clone()
        {
            var c = new SavedDeck { id = id, name = name, savedAt = savedAt, soul = soul };
            foreach (var section in Sections) c.Entries(section).AddRange(Entries(section));
            return c;
        }

        /// <summary>Same name, same Soul and same cards in the same order (id and savedAt are not compared).</summary>
        public bool SameContentAs(SavedDeck other)
        {
            if (other == null || (name ?? "") != (other.name ?? "") || Soul != other.Soul) return false;
            foreach (var section in Sections)
            {
                var a = Entries(section); var b = other.Entries(section);
                if (a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++)
                    if (a[i].cid != b[i].cid || a[i].count != b[i].count) return false;
            }
            return true;
        }

        /// <summary>A file written by hand (or by an older version) may leave lists out: JSON gives them null.</summary>
        private void Repair()
        {
            if (main == null) main = new List<DeckEntry>();
            if (item == null) item = new List<DeckEntry>();
            else if (item.Count > 0) item.Clear();   // the items of a file from before the shop: no deck holds items now
            if (field == null) field = new List<DeckEntry>();
            if (boss == null) boss = new List<DeckEntry>();
            if (id == null) id = "";
            if (name == null) name = "";
        }
    }
}
