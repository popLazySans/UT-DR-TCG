// DeckText.cs — words, colours and the card order the views of the deck builder share.
using System.Collections.Generic;
using UnityEngine;
using UTCG.Core;

namespace UTCG.Presentation
{
    public static class DeckText
    {
        public static string SectionName(DeckSection section)
        {
            switch (section)
            {
                case DeckSection.Main: return "เด็คหลัก";
                case DeckSection.Item: return "ไอเทม";
                case DeckSection.Field: return "Field";
                default: return "Boss";
            }
        }

        /// <summary>"เด็คหลัก 12/30".</summary>
        public static string PartCount(SavedDeck deck, DeckSection section)
        {
            return SectionName(section) + " " + deck.Count(section) + "/" + SavedDeck.Capacity(section);
        }

        /// <summary>Green once the part holds what it should, white while it is short (amber if a file put too many in).</summary>
        public static Color CountColour(int count, int capacity)
        {
            return count == capacity ? UiTheme.Good : count > capacity ? UiTheme.Warn : UiTheme.Text;
        }

        public static Color CountColour(SavedDeck deck, DeckSection section)
        {
            return CountColour(deck.Count(section), SavedDeck.Capacity(section));
        }

        /// <summary>What the deck still lacks, "ขาด เด็คหลัก 18 · Boss 1"; empty when it is complete.</summary>
        public static string Missing(SavedDeck deck)
        {
            var parts = new List<string>();
            foreach (var section in SavedDeck.Sections)
            {
                int diff = SavedDeck.Capacity(section) - deck.Count(section);
                if (diff > 0) parts.Add(SectionName(section) + " " + diff);
                else if (diff < 0) parts.Add(SectionName(section) + " เกิน " + (-diff));
            }
            return parts.Count == 0 ? "" : "ขาด " + string.Join(" · ", parts);
        }

        /// <summary>Monster, Action, Item, Field, Boss: the order cards are listed in.</summary>
        public static int TypeOrder(CardType type)
        {
            switch (type)
            {
                case CardType.Monster: return 0;
                case CardType.Action: return 1;
                case CardType.Item: return 2;
                case CardType.Field: return 3;
                case CardType.Boss: return 4;
                default: return 5;
            }
        }

        /// <summary>By type, then D cost, then name, then Card ID.</summary>
        public static int Compare(CardDefinition a, CardDefinition b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;
            int c = TypeOrder(a.cardType).CompareTo(TypeOrder(b.cardType));
            if (c == 0) c = a.Cost.CompareTo(b.Cost);
            if (c == 0) c = string.CompareOrdinal(a.cardName, b.cardName);
            if (c == 0) c = a.cardId.CompareTo(b.cardId);
            return c;
        }
    }
}
