// CardEffectDrawers.cs — how one entry of a card's Effects list (CardEffect, EffectDo) is drawn
// in the Inspector: only the fields its kind uses. A hidden field keeps its value; the game
// simply does not read it for that kind. CardEffectNotes says each entry in words and warns
// about entries that can never do anything (CardDefinitionEditor shows it under the list).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UTCG.Core;

namespace UTCG.EditorTools
{
    internal static class EffectDrawing
    {
        public static float Line => EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

        /// <summary>Draws the named child fields under each other from y on; returns the y below the last one.</summary>
        public static float Fields(Rect position, float y, SerializedProperty property, string[] names)
        {
            foreach (var name in names)
            {
                var child = property.FindPropertyRelative(name);
                float height = EditorGUI.GetPropertyHeight(child, true);
                EditorGUI.PropertyField(new Rect(position.x, y, position.width, height), child, true);
                y += height + EditorGUIUtility.standardVerticalSpacing;
            }
            return y;
        }

        public static float Height(SerializedProperty property, string[] names)
        {
            float height = 0f;
            foreach (var name in names)
                height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(name), true) + EditorGUIUtility.standardVerticalSpacing;
            return height;
        }
    }

    [CustomPropertyDrawer(typeof(EffectDo))]
    public sealed class EffectDoDrawer : PropertyDrawer
    {
        /// <summary>The fields an entry of this kind uses, besides Kind itself.</summary>
        public static string[] FieldsOf(EffectDoKind kind)
        {
            switch (kind)
            {
                case EffectDoKind.HealSoul: return new[] { "who", "amount" };
                case EffectDoKind.Buff: return new[] { "atk", "hp" };
                case EffectDoKind.SetField:
                case EffectDoKind.GainItem: return new[] { "card" };
                default: return new string[0];
            }
        }

        private static string[] Shown(SerializedProperty property) => FieldsOf((EffectDoKind)property.FindPropertyRelative("kind").intValue);

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EffectDrawing.Line + EffectDrawing.Height(property, Shown(property));

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.PropertyField(new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight), property.FindPropertyRelative("kind"), new GUIContent("Does"));
            EditorGUI.indentLevel++;
            EffectDrawing.Fields(position, position.y + EffectDrawing.Line, property, Shown(property));
            EditorGUI.indentLevel--;
            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(CardEffect))]
    public sealed class CardEffectDrawer : PropertyDrawer
    {
        /// <summary>The fields an entry of this kind uses, besides Kind itself.</summary>
        public static string[] FieldsOf(CardEffectKind kind)
        {
            switch (kind)
            {
                case CardEffectKind.AtkMod: return new[] { "amount", "when" };
                case CardEffectKind.CannotAttack: return new[] { "when" };
                case CardEffectKind.AttackAll: return new[] { "when" };
                case CardEffectKind.ShowOff:
                case CardEffectKind.OnPlay: return new[] { "chooseOne", "does" };
                default: return new[] { "does" };
            }
        }

        private static string[] Shown(SerializedProperty property) => FieldsOf((CardEffectKind)property.FindPropertyRelative("kind").intValue);

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EffectDrawing.Line + EffectDrawing.Height(property, Shown(property));

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.PropertyField(new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight), property.FindPropertyRelative("kind"), new GUIContent("Kind"));
            EditorGUI.indentLevel++;
            EffectDrawing.Fields(position, position.y + EffectDrawing.Line, property, Shown(property));
            EditorGUI.indentLevel--;
            EditorGUI.EndProperty();
        }
    }

    /// <summary>The Effects list of a card in words, and what is wrong with it.</summary>
    public static class CardEffectNotes
    {
        private static string When(EffectCondition when)
        {
            switch (when)
            {
                case EffectCondition.NoOtherAlly: return "while its side has no other monster or boss on the board";
                case EffectCondition.OtherAlly: return "while its side has another monster or boss on the board";
                case EffectCondition.Damaged: return "while its HP is below its max HP";
                default: return "all the time";
            }
        }

        private static string Does(EffectDo d)
        {
            if (d == null) return "nothing";
            switch (d.kind)
            {
                case EffectDoKind.HealSoul:
                    return (d.who == SoulSide.Both ? "both Souls get " : d.who == SoulSide.Enemy ? "the opponent's Soul gets " : "its owner's Soul gets ")
                        + d.amount + " HP back (never above max HP)";
                case EffectDoKind.ReturnToDeck: return "its card leaves the Killed zone and goes back into its owner's deck at a random place";
                case EffectDoKind.SetField:
                    return d.card == null ? "nothing (Set Field has no Card)"
                        : d.card.cardName + " comes out of the Field deck and becomes the current field, the old one goes under the deck (only while it is in the Field deck)";
                case EffectDoKind.GainItem:
                    return d.card == null ? "nothing (Gain Item has no Card)" : "the player gets one " + d.card.cardName + " into their bag (only with room in the bag)";
                default:
                    string buff = CardEffectText.Buff(d.atk, d.hp);
                    return buff.Length > 0 ? "the unit gets " + buff.Replace("−", "-") + " for as long as it is on the board" : "nothing (a Buff of 0)";
            }
        }

        private static string DoesAll(CardEffect e, string joiner)
        {
            var parts = new List<string>();
            if (e.does != null) foreach (var d in e.does) parts.Add(Does(d));
            return parts.Count == 0 ? "nothing (Does is empty)" : string.Join(joiner, parts);
        }

        /// <summary>One entry in a sentence.</summary>
        public static string Describe(CardEffect e)
        {
            if (e == null) return "(empty)";
            switch (e.kind)
            {
                case CardEffectKind.AtkMod: return "ATK " + (e.amount < 0 ? "-" + (-e.amount) : "+" + e.amount) + " " + When(e.when) + " (never below 0).";
                case CardEffectKind.CannotAttack: return "The unit may not attack " + When(e.when) + ". It can still move.";
                case CardEffectKind.OnKilled: return "Killed: when the unit dies, " + DoesAll(e, "; then ") + ".";
                case CardEffectKind.AttackAll:
                    return "Attack All: " + When(e.when) + " its attack hits every other monster and boss on the board, those of its own side too, and never a Soul. It needs nothing in the line ahead of it.";
                case CardEffectKind.OnPlay:
                    return e.IsChoice ? "On Play, Choose one: when the card is used, its player picks one: " + DoesAll(e, " / ") + ". The card cannot be used while none of them can happen."
                        : "On Play: when the card is used, " + DoesAll(e, "; then ") + ". The card cannot be used while one of them cannot happen.";
                default:
                    return e.IsChoice ? "Show off, Choose one: when the unit is summoned, its player picks one: " + DoesAll(e, " / ") + "."
                        : "Show off: when the unit is summoned, " + DoesAll(e, "; then ") + ".";
            }
        }

        /// <summary>Every entry in a sentence, numbered; "" for an empty list.</summary>
        public static string DescribeAll(CardDefinition card)
        {
            var lines = new List<string>();
            if (card.effects != null)
                for (int i = 0; i < card.effects.Count; i++) lines.Add((i + 1) + ". " + Describe(card.effects[i]));
            return string.Join("\n", lines);
        }

        /// <summary>What can never work in the Effects list of this card, in plain words; empty when all is well.</summary>
        public static List<string> Problems(CardDefinition card)
        {
            var problems = new List<string>();
            if (card.effects == null || card.effects.Count == 0) return problems;
            if (!card.IsUnitCard && !card.IsPlayCard)
            {
                problems.Add("The Effects list is read for a Monster, a Boss, an Action or an Item only: on a card of type " + card.cardType + " it does nothing.");
                return problems;
            }
            if (card.IsPlayCard)
            {
                // an Action or an Item reads its On Play entries, nothing else
                for (int i = 0; i < card.effects.Count; i++)
                {
                    var e = card.effects[i];
                    if (e == null) continue;
                    string entry = "Entry " + (i + 1) + ": ";
                    if (e.kind != CardEffectKind.OnPlay) { problems.Add(entry + "an " + card.cardType + " reads On Play entries only: this one does nothing."); continue; }
                    if (card.Has(CardKeyword.Trap)) problems.Add(entry + "On Play does nothing on a trap: a trap is put down, not used.");
                    if (e.does == null || e.does.Count == 0) { problems.Add(entry + "Does is empty, so nothing happens."); continue; }
                    if (e.chooseOne && e.does.Count < 2) problems.Add(entry + "Choose One needs at least two entries in Does to choose from; with fewer, what is there just happens.");
                    if (e.IsChoice && e.does.Count > 3) problems.Add(entry + "the choice box has room for three buttons; more than three entries do not fit.");
                    foreach (var d in e.does)
                    {
                        if (d == null) continue;
                        if (d.kind == EffectDoKind.Buff || d.kind == EffectDoKind.ReturnToDeck) problems.Add(entry + d.kind + " does nothing On Play: there is no unit it could act on.");
                        if ((d.kind == EffectDoKind.SetField || d.kind == EffectDoKind.GainItem) && d.card == null) problems.Add(entry + d.kind + " has no Card.");
                        if (d.kind == EffectDoKind.SetField && d.card != null && d.card.cardType != CardType.Field) problems.Add(entry + "Set Field needs a Field card; " + d.card.cardName + " is none.");
                        if (d.kind == EffectDoKind.GainItem && d.card != null && d.card.cardType != CardType.Item) problems.Add(entry + "Gain Item needs an Item card; " + d.card.cardName + " is none.");
                    }
                }
                return problems;
            }
            int choices = 0;
            for (int i = 0; i < card.effects.Count; i++)
            {
                var e = card.effects[i];
                if (e == null) continue;
                string entry = "Entry " + (i + 1) + ": ";
                if (e.kind == CardEffectKind.OnPlay) { problems.Add(entry + "On Play is read for an Action or an Item only: on a " + card.cardType + " it does nothing."); continue; }
                bool acts = e.kind == CardEffectKind.OnKilled || e.kind == CardEffectKind.ShowOff;
                if (acts && (e.does == null || e.does.Count == 0)) problems.Add(entry + "Does is empty, so nothing happens.");
                if (e.kind == CardEffectKind.AtkMod && e.amount == 0) problems.Add(entry + "Amount is 0, so the ATK never changes.");
                if (e.kind == CardEffectKind.ShowOff && e.chooseOne && (e.does == null || e.does.Count < 2))
                    problems.Add(entry + "Choose One needs at least two entries in Does to choose from; with fewer, what is there just happens.");
                if (e.IsChoice && ++choices > 1) problems.Add(entry + "a card asks for one choice only: this second Choose One uses the same pick as the first.");
                if (e.IsChoice && e.does.Count > 3) problems.Add(entry + "the choice box has room for three buttons; more than three entries do not fit.");
                if (!acts || e.does == null) continue;
                foreach (var d in e.does)
                {
                    if (d == null) continue;
                    if (e.kind == CardEffectKind.OnKilled && d.kind == EffectDoKind.Buff) problems.Add(entry + "a Buff on Killed does nothing: the unit is gone.");
                    if (e.kind == CardEffectKind.ShowOff && d.kind == EffectDoKind.ReturnToDeck) problems.Add(entry + "Return To Deck on Show off does nothing: the card is not in the Killed zone.");
                    if (d.kind == EffectDoKind.ReturnToDeck && card.cardType == CardType.Boss) problems.Add(entry + "Return To Deck does nothing for a Boss: a boss has no deck to go back to.");
                }
            }
            return problems;
        }
    }
}
