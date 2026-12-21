// CardLibrary.cs — the list of card assets a game is played with (Assets/Cards/Card Library.asset).
// The Game scene's GameController holds a reference to this asset and turns it into the
// CardDatabase of each new game, so the game shows and plays what the card assets say.
// A new card asset takes part once it is in this list (and in a deck: DeckList).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UTCG.Core
{
    [CreateAssetMenu(fileName = "Card Library", menuName = "UTCG/Card Library", order = 1)]
    public sealed class CardLibrary : ScriptableObject
    {
        public List<CardDefinition> cards = new List<CardDefinition>();

        /// <summary>The lookup the engine uses. Throws when the list has an empty slot or two cards with one Card ID: check FindProblems() first.</summary>
        public CardDatabase CreateDatabase() => CardDatabase.FromDefinitions(cards);

        /// <summary>
        /// What would stop a game from running on these cards, in plain words; empty when all is well.
        /// With <paramref name="decks"/> it also checks that every card the decks name exists and has the right type.
        /// </summary>
        public List<string> FindProblems(DeckList decks = null)
        {
            var problems = new List<string>();
            var byId = new Dictionary<float, CardDefinition>();
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null) { problems.Add("slot " + i + " of the card list is empty"); continue; }
                string label = "\"" + card.name + "\" (Card ID " + CardDefinition.FormatId(card.cardId) + ")";
                if (byId.TryGetValue(card.cardId, out var other))
                {
                    if (!ReferenceEquals(other, card)) problems.Add(label + " has the same Card ID as \"" + other.name + "\"");
                    else problems.Add(label + " is in the card list twice");
                    continue;
                }
                byId[card.cardId] = card;
                if (card.cardType == CardType.None) problems.Add(label + " has no Card Type");
                if (string.IsNullOrEmpty(card.cardName)) problems.Add(label + " has no Card Name");
                if (card.IsUnitCard && card.hp <= 0) problems.Add(label + " is a " + card.cardType + " with HP " + card.hp);
                if (card.requirementKind == RequirementKind.SummonCount && card.requirementCard == null)
                    problems.Add(label + " needs a card to count (Requirement Card is empty)");
            }
            foreach (var card in byId.Values)
            {
                var needed = card.requirementKind == RequirementKind.SummonCount ? card.requirementCard : null;
                if (needed != null && (!byId.TryGetValue(needed.cardId, out var found) || !ReferenceEquals(found, needed)))
                    problems.Add("\"" + card.name + "\" counts summons of \"" + needed.name + "\", which is not in the card list");
            }
            if (decks == null) return problems;

            foreach (var e in decks.main) CheckDeckCard(problems, byId, e.cid, "the main deck", CardType.None);
            // the heart cards the starter deck of set 1 takes in for a red or yellow Soul (DeckList.ForSoul)
            if (decks.heartCards)
                foreach (SoulColor soul in Enum.GetValues(typeof(SoulColor)))
                    foreach (var e in DeckList.HeartCardsOf(soul)) CheckDeckCard(problems, byId, e.cid, "the main deck of a " + soul + " Soul", CardType.None);
            foreach (var e in decks.item) CheckDeckCard(problems, byId, e.cid, "the item deck", CardType.None);
            for (int p = 0; p < 2; p++)
                foreach (var cid in decks.FieldFor(p)) CheckDeckCard(problems, byId, cid, "the field cards of player " + p, CardType.Field);
            CheckDeckCard(problems, byId, decks.boss, "the boss slot", CardType.Boss);
            return problems;
        }

        private static void CheckDeckCard(List<string> problems, Dictionary<float, CardDefinition> byId, float cardId, string where, CardType mustBe)
        {
            string message;
            if (!byId.TryGetValue(cardId, out var card))
                message = where + " uses Card ID " + CardDefinition.FormatId(cardId) + ", which no card in the card list has";
            else if (mustBe != CardType.None && card.cardType != mustBe)
                message = where + " uses \"" + card.name + "\", which is a " + card.cardType + " card, not a " + mustBe + " card";
            else return;
            if (!problems.Contains(message)) problems.Add(message);
        }
    }
}
