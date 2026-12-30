// CardKeyword.cs — the keywords a card can carry, and what each of them means.
// A card asset has any number of them (CardDefinition.keywords, ticked in its Inspector); a
// unit keeps the keywords of the card it came from (Unit.Keywords). What a keyword does is in
// GameEngine; the table below is the one place its name and its words live, so the card
// preview, the rules dialog and the Inspector all say the same thing.
//
//   Show off   the card's effect happens when the unit is summoned the normal way
//   Killed     the card's effect happens when the unit dies and goes to the Killed zone
//              (what other card games call a Deathrattle)
//   Famous     an enemy that picks a target has to pick this unit (if it can)
//   Fear       an enemy that picks a target cannot pick this unit
//   Root       the unit cannot move
//   Silence    the unit cannot use its skill
//   Stun       Root and Silence together
//   Swift      the unit can act (attack or move) in the turn it is summoned
//   Fast       the card (an Action) can also be used in the Fight phase
//   Trap       the card (an Action) is put down ahead of time and takes effect in the opponent's turn
//
// Two things a card says for itself, because no player is there to pick when they happen:
//   Trap Condition   what a trap waits for in the opponent's turn (TrapCondition). Six come after
//                    what they wait for; three (TRAPS.md: Lethal Damage, Damage, Targeted) come
//                    in the middle of it and change it, with the Effect Kinds made for them
//                    (Survive At, Cancel Damage Heal Full, Retarget Random)
//   Auto Target      who the effect of a Killed unit or of a trap acts on (AutoTarget)
// One event turns up one trap at most, the one its owner put down first (TRAPS.md part 2,
// for every trap: the owner's ruling of 2026-12-21).
//
// Root, Silence and Stun are also states a card effect can put on a unit for a while
// (EffectKind.Root / Silence / Stun, GameEngine.GiveStatus).
using System;
using System.Collections.Generic;

namespace UTCG.Core
{
    /// <summary>
    /// The numbers are what the card assets store (one bit each): add new keywords at the end,
    /// never renumber.
    /// </summary>
    [Flags]
    public enum CardKeyword
    {
        None = 0,
        ShowOff = 1 << 0,
        Killed = 1 << 1,
        Famous = 1 << 2,
        Fear = 1 << 3,
        Root = 1 << 4,
        Silence = 1 << 5,
        Stun = 1 << 6,
        Swift = 1 << 7,
        Fast = 1 << 8,
        Trap = 1 << 9,
    }

    /// <summary>
    /// What a trap (a card with Trap) waits for before it takes effect. Always something in the
    /// turn of the opponent of the player who put it down. The numbers are what the card assets
    /// store: add new conditions at the end, never renumber.
    /// </summary>
    public enum TrapCondition
    {
        /// <summary>The opponent's turn begins.</summary>
        TurnStart = 0,
        /// <summary>The opponent has summoned a monster or a boss.</summary>
        Summon = 1,
        /// <summary>The opponent has used an Action or an Item (a trap that is put down counts).</summary>
        PlayCard = 2,
        /// <summary>A unit of the opponent attacks: the trap comes first, the attack after it if both units are still there.</summary>
        Attack = 3,
        /// <summary>A unit of the opponent has moved.</summary>
        Move = 4,
        /// <summary>The opponent's Soul has used its skill.</summary>
        SoulSkill = 5,
        /// <summary>
        /// A hit would destroy a monster or boss of the trap's owner (TRAPS.md): the trap comes after
        /// the damage is known and before the HP goes down. Never a Soul.
        /// </summary>
        LethalDamage = 6,
        /// <summary>A monster or boss of the trap's owner takes damage (TRAPS.md): before the HP goes down. Never a Soul.</summary>
        Damage = 7,
        /// <summary>
        /// A unit of the trap's owner, its Soul too, has been picked as the target of something the
        /// opponent does (TRAPS.md): after the target is known, before anything happens to it.
        /// </summary>
        Targeted = 8,
        /// <summary>
        /// A unit of the opponent is about to walk to a cell its player picked (ACTIONS.md, Trap hole): the
        /// move of a monster or boss, the walk of a red, yellow or purple Soul. Before it moves; Move comes after.
        /// </summary>
        BeforeMove = 9,
    }

    /// <summary>
    /// Who the effect of a card acts on when no player is there to pick: the effect of a unit
    /// with Killed, the effect of a trap. Always one of the units the effect can act on (Effect
    /// Kind and Effect Target decide that); when it is not, nothing happens. The numbers are what
    /// the card assets store: add new ones at the end, never renumber.
    /// </summary>
    public enum AutoTarget
    {
        /// <summary>One of the units the effect can act on, at random.</summary>
        Random = 0,
        /// <summary>
        /// The unit that caused it. Killed: the unit that killed this one. Trap: the unit that was
        /// summoned, attacks or moved. When a card or a Soul skill did it, or a turn began: the
        /// Soul of that player.
        /// </summary>
        TriggerUnit = 1,
        /// <summary>The Soul of the opponent of the card's owner.</summary>
        EnemySoul = 2,
        /// <summary>The Soul of the card's owner.</summary>
        OwnSoul = 3,
        /// <summary>Every unit the effect can act on.</summary>
        All = 4,
    }

    public sealed class KeywordDefinition
    {
        public CardKeyword Keyword { get; private set; }
        /// <summary>The name as it is printed on a card: "Show off".</summary>
        public string Name { get; private set; }
        /// <summary>
        /// What the keyword means, in the words of the game's owner. Thai is written without spaces
        /// between words and a text box can only end a line at a space: the spaces stand where a
        /// line may end.
        /// </summary>
        public string Text { get; private set; }
        /// <summary>The same in a few words, for the card preview: the name and this fit two lines of its text box.</summary>
        public string Short { get; private set; }
        /// <summary>What the engine does with it, for the Inspector of a card.</summary>
        public string Rule { get; private set; }
        /// <summary>A keyword of a card that becomes a unit (Monster, Boss).</summary>
        public bool OnUnits { get; private set; }
        /// <summary>A keyword of an Action card. An Item has none.</summary>
        public bool OnActions { get; private set; }

        private static readonly KeywordDefinition[] Table =
        {
            new KeywordDefinition { Keyword = CardKeyword.ShowOff, Name = "Show off", OnUnits = true,
                Text = "แสดงเอฟเฟกต์ครั้งแรก เมื่อมอนสเตอร์ลงสนาม จากการเรียกแบบปกติ",
                Short = "แสดงเอฟเฟกต์ เมื่อลงสนามจากการเรียกปกติ",
                Rule = "When the unit is summoned from the hand (a boss: from its zone), the effect in the Rules group happens once. " +
                       "An effect that needs a target: the player picks it together with the cell." },
            new KeywordDefinition { Keyword = CardKeyword.Killed, Name = "Killed", OnUnits = true,
                Text = "แสดงเอฟเฟกต์ เมื่อตายและลงโซน Killed",
                Short = "แสดงเอฟเฟกต์ เมื่อตายและลงโซน Killed",
                Rule = "Deathrattle: when the unit is destroyed and its card goes to the Killed zone, the effect in the Rules group happens, for the unit's owner. " +
                       "Nobody picks a target then: Auto Target says who an effect that needs one acts on." },
            new KeywordDefinition { Keyword = CardKeyword.Famous, Name = "Famous", OnUnits = true,
                Text = "ทำให้ศัตรูเลือกเป้า เป็นการ์ดนี้ จากการ์ดเอฟเฟกต์ศัตรู ได้เพียงตัวเดียว (หากเลือกได้)",
                Short = "การ์ดและสกิลของศัตรู ต้องเลือกตัวนี้เป็นเป้า",
                Rule = "While the opponent picks a target (a card effect, or the unit the purple Soul forbids to move) and this unit is one that could be picked, " +
                       "only this unit (or another Famous one) can be picked." },
            new KeywordDefinition { Keyword = CardKeyword.Fear, Name = "Fear", OnUnits = true,
                Text = "ทำให้ศัตรู ไม่สามารถเลือกเป้าการ์ดนี้ จากการ์ดเอฟเฟกต์ศัตรูได้ (หากเลือกได้)",
                Short = "การ์ดและสกิลของศัตรู เลือกตัวนี้เป็นเป้าไม่ได้",
                Rule = "The opponent cannot pick this unit as a target: not for a card effect, not as the unit the purple Soul forbids to move. " +
                       "Attacks and effects that pick nothing still hit it." },
            new KeywordDefinition { Keyword = CardKeyword.Root, Name = "Root", OnUnits = true,
                Text = "ไม่สามารถเคลื่อนที่ได้",
                Short = "เคลื่อนที่ไม่ได้",
                Rule = "The unit never changes position: it cannot move and nothing moves it. It can still attack." },
            new KeywordDefinition { Keyword = CardKeyword.Silence, Name = "Silence", OnUnits = true,
                Text = "ไม่สามารถใช้สกิลได้",
                Short = "ใช้สกิลไม่ได้",
                Rule = "A Soul cannot use its skill. A monster or boss has no text while it is silenced: no Show off, Killed, Famous, Fear or Swift, " +
                       "and nothing of its Effects list counts (ATK changes, Cannot Attack, On Killed). What a Show off has already given stays." },
            new KeywordDefinition { Keyword = CardKeyword.Stun, Name = "Stun", OnUnits = true,
                Text = "Root + Silence",
                Short = "เคลื่อนที่และใช้สกิลไม่ได้",
                Rule = "Root and Silence together." },
            new KeywordDefinition { Keyword = CardKeyword.Swift, Name = "Swift", OnUnits = true,
                Text = "สามารถ Action ได้ทันที หลังจากลงสนาม: โจมตี หรือเคลื่อนที่",
                Short = "โจมตีหรือเคลื่อนที่ได้ทันที หลังลงสนาม",
                Rule = "The unit can act in the Fight phase of the turn it was summoned: attack or move, one of the two as for every unit." },
            new KeywordDefinition { Keyword = CardKeyword.Fast, Name = "Fast", OnActions = true,
                Text = "สามารถใช้การ์ดใบนี้ได้ ใน Fight phase",
                Short = "ใช้ใน Fight phase ได้ด้วย",
                Rule = "The card can be used in its owner's Fight phase as well as in the Act phase." },
            new KeywordDefinition { Keyword = CardKeyword.Trap, Name = "Trap", OnActions = true,
                Text = "ใช้การ์ดใบนี้ล่วงหน้า เพื่อรอแสดงผล ในเทิร์นศัตรู",
                Short = "วางล่วงหน้า แสดงผลในเทิร์นศัตรู",
                Rule = "Using the card pays its cost and puts it down face down. Its effect happens in the opponent's turn, when what Trap Condition names happens; " +
                       "until then it waits. One event turns up one trap at most: the one put down first. Nobody picks a target then: Auto Target says who an effect " +
                       "that needs one acts on. Then the card goes to the Actived zone." },
        };

        /// <summary>In the order they are listed everywhere: Show off first, Trap last.</summary>
        public static IReadOnlyList<KeywordDefinition> All => Table;

        /// <summary>The definition of one keyword (a single bit); null for None or a combination.</summary>
        public static KeywordDefinition Get(CardKeyword keyword)
        {
            foreach (var d in Table) if (d.Keyword == keyword) return d;
            return null;
        }

        /// <summary>Every keyword bit the table knows.</summary>
        public static CardKeyword Known
        {
            get
            {
                var mask = CardKeyword.None;
                foreach (var d in Table) mask |= d.Keyword;
                return mask;
            }
        }

        /// <summary>
        /// The keywords a card of this type can have: the game ignores any other on it. A Monster
        /// or a Boss has the unit keywords, an Action has Fast and Trap, an Item or a Field has none.
        /// </summary>
        public static CardKeyword AllowedOn(CardType type)
        {
            bool unit = type == CardType.Monster || type == CardType.Boss;
            bool action = type == CardType.Action;
            var mask = CardKeyword.None;
            foreach (var d in Table)
                if ((unit && d.OnUnits) || (action && d.OnActions)) mask |= d.Keyword;
            return mask;
        }

        /// <summary>The keywords in a set, in table order.</summary>
        public static List<KeywordDefinition> Of(CardKeyword keywords)
        {
            var list = new List<KeywordDefinition>();
            foreach (var d in Table) if ((keywords & d.Keyword) != 0) list.Add(d);
            return list;
        }

        /// <summary>"Show off · Swift": the names of the keywords in a set; "" for none.</summary>
        public static string Names(CardKeyword keywords, string separator = " · ")
        {
            var names = new List<string>();
            foreach (var d in Of(keywords)) names.Add(d.Name);
            return string.Join(separator, names);
        }

        // ---------- what a trap waits for ----------
        /// <summary>The word for the other side where no name is known: on a card, in the rules.</summary>
        public const string Opponent = "ศัตรู";

        /// <summary>Every trap condition, in the order of their numbers.</summary>
        public static readonly TrapCondition[] TrapConditions =
        {
            TrapCondition.TurnStart, TrapCondition.Summon, TrapCondition.PlayCard, TrapCondition.Attack, TrapCondition.Move, TrapCondition.SoulSkill,
            TrapCondition.LethalDamage, TrapCondition.Damage, TrapCondition.Targeted, TrapCondition.BeforeMove,
        };

        /// <summary>
        /// The conditions that come in the middle of what the opponent does (TRAPS.md), before it
        /// lands, so that the trap can change it: a hit (Lethal Damage, Damage) or a target (Targeted).
        /// The others come after what they wait for (Attack: before the damage of the attack).
        /// </summary>
        public static bool Interrupts(TrapCondition condition)
        {
            return condition == TrapCondition.LethalDamage || condition == TrapCondition.Damage || condition == TrapCondition.Targeted
                || condition == TrapCondition.BeforeMove;
        }

        /// <summary>
        /// The Effect Kind that does something at this moment of a trap: Survive At for a lethal hit,
        /// Cancel Damage Heal Full for any hit, Retarget Random for a target. None for the conditions
        /// after the fact, which take the ordinary effects.
        /// </summary>
        public static EffectKind InterruptEffect(TrapCondition condition)
        {
            switch (condition)
            {
                case TrapCondition.LethalDamage: return EffectKind.SurviveAt;
                case TrapCondition.Damage: return EffectKind.CancelDamageHealFull;
                case TrapCondition.Targeted: return EffectKind.RetargetRandom;
                case TrapCondition.BeforeMove: return EffectKind.MoveRandomly;
                default: return EffectKind.None;
            }
        }

        /// <summary>Can an effect of this kind do anything when a trap with this condition takes effect?</summary>
        public static bool EffectWorksAt(TrapCondition condition, EffectKind kind)
        {
            if (kind == EffectKind.None) return false;
            if (kind == EffectKind.CancelDamageHealFull) return condition == TrapCondition.Damage || condition == TrapCondition.LethalDamage;
            if (kind == EffectKind.SurviveAt) return condition == TrapCondition.LethalDamage;
            if (kind == EffectKind.RetargetRandom) return condition == TrapCondition.Targeted;
            if (kind == EffectKind.MoveRandomly) return condition == TrapCondition.BeforeMove;
            if (kind == EffectKind.ReflectAttack) return condition == TrapCondition.Attack;   // it comes before the damage of the attack
            return !Interrupts(condition);   // an ordinary effect needs a moment after the fact
        }

        /// <summary>
        /// What a trap with this condition waits for, in the words that follow "เมื่อ":
        /// "เริ่มเทิร์นของศัตรู", "ศัตรูอัญเชิญ". Give the name of the other side to say it about a game
        /// that is being played: "บอทอัญเชิญ".
        /// </summary>
        /// <param name="sayTurn">
        /// false: leave out "ในเทิร์นของศัตรู" of the damage conditions, where the text around says it
        /// already (the tooltip of the TRAP pile), so that the line stays short
        /// </param>
        public static string TrapWhen(TrapCondition condition, string opponent = Opponent, bool sayTurn = true)
        {
            string turn = sayTurn ? " ในเทิร์นของ" + opponent : "";
            switch (condition)
            {
                case TrapCondition.Summon: return opponent + "อัญเชิญ";
                case TrapCondition.PlayCard: return opponent + "ใช้การ์ด";
                case TrapCondition.Attack: return "มอนสเตอร์ของ" + opponent + "โจมตี";
                case TrapCondition.Move: return "มอนสเตอร์ของ" + opponent + "เคลื่อนที่";
                case TrapCondition.SoulSkill: return opponent + "ใช้สกิล Soul";
                // the trap's owner is "เรา": these watch over its own units, in the turn of the other side.
                // A space after "ของเรา", where a line of the hint may break (Thai has none between words)
                case TrapCondition.LethalDamage: return "มอนสเตอร์ของเรา จะตายจากดาเมจ" + turn;
                case TrapCondition.Damage: return "มอนสเตอร์ของเรา โดนดาเมจ" + turn;
                case TrapCondition.Targeted: return "ยูนิตของเรา ตกเป็นเป้าของ" + opponent;
                case TrapCondition.BeforeMove: return "ยูนิตของ" + opponent + "จะเคลื่อนที่";
                default: return "เริ่มเทิร์นของ" + opponent;
            }
        }

        /// <summary>
        /// Trap in a few words for the preview of one card, with what that card waits for:
        /// "วางล่วงหน้า แสดงผล เมื่อศัตรูอัญเชิญ". The name and this fit two lines of its text box.
        /// </summary>
        public static string TrapShort(TrapCondition condition) => "วางล่วงหน้า แสดงผล เมื่อ" + TrapWhen(condition);

        /// <summary>What the engine does with a trap condition, for the Inspector of a card.</summary>
        public static string TrapRule(TrapCondition condition)
        {
            switch (condition)
            {
                case TrapCondition.Summon: return "The trap takes effect when the opponent has summoned a monster or a boss, after the Show off of that unit. Trigger Unit: the unit that was summoned.";
                case TrapCondition.PlayCard: return "The trap takes effect when the opponent has used an Action or an Item, after the effect of that card (a trap the opponent puts down counts). Trigger Unit: the opponent's Soul.";
                case TrapCondition.Attack: return "The trap takes effect when a unit of the opponent attacks, before the damage of the attack: if the attacker or what it attacks is gone after the trap, the attack does not happen. Trigger Unit: the attacker.";
                case TrapCondition.Move: return "The trap takes effect when a unit of the opponent has moved (monsters and bosses; the walk of a Soul is its skill). Trigger Unit: the unit that moved.";
                case TrapCondition.SoulSkill: return "The trap takes effect when the opponent's Soul has used its skill. Trigger Unit: that Soul.";
                case TrapCondition.LethalDamage:
                    return "The trap takes effect when damage in the opponent's turn would destroy a monster or boss of its owner (never a Soul), once the damage is known " +
                           "and before the HP goes down. Trigger Unit: that unit. Effect Kind Survive At keeps it on the board with Effect Amount HP (at least 1): it does not die, " +
                           "no Killed zone, no Killed effect. Cancel Damage Heal Full works here too. Rules.TrapSavesBoss: whether a boss counts.";
                case TrapCondition.Damage:
                    return "The trap takes effect when a monster or boss of its owner (never a Soul) takes damage in the opponent's turn, once the damage is known " +
                           "and before the HP goes down: even when the unit has all its HP. Trigger Unit: that unit. Effect Kind Cancel Damage Heal Full cancels the hit and gives it all its HP back.";
                case TrapCondition.Targeted:
                    return "The trap takes effect when a unit of its owner (the Soul too) is picked as the target of an attack, of the yellow Soul's shot, of the purple Soul's " +
                           "ban on moving, or of a card effect (an Action, an item, a Show off), once the target is known and before anything happens to it. " +
                           "Not an attack that hits every unit, not a target nobody picks. Trigger Unit: that unit. Effect Kind Retarget Random sends it to another unit " +
                           "of the board at random, either side, Souls too, never the attacker itself; with no other unit the trap waits.";
                case TrapCondition.BeforeMove:
                    return "The trap takes effect when a unit of the opponent is about to walk to a cell its player picked (the move of a monster or boss; the walk of a red, " +
                           "yellow or purple Soul, Rules.BeforeMoveTrapsOnSouls), before it moves. Effect Kind Move Randomly sends it to a cell picked at random among " +
                           "those it could have walked to, not the one that was picked when there is another. Trigger Unit: the unit that walks. Not the cyan Soul's jump, not a move a card makes.";
                default: return "The trap takes effect when the opponent's next turn begins, before anything else in it. Trigger Unit: the opponent's Soul.";
            }
        }

        /// <summary>What an Auto Target means, for the Inspector of a card.</summary>
        public static string AutoTargetRule(AutoTarget target)
        {
            switch (target)
            {
                case AutoTarget.TriggerUnit: return "The unit that caused it. Killed: the unit that killed this one. Trap: the unit named under Trap Condition. A card or a Soul skill did it: the Soul of that player.";
                case AutoTarget.EnemySoul: return "The opponent's Soul.";
                case AutoTarget.OwnSoul: return "The owner's own Soul.";
                case AutoTarget.All: return "Every unit the effect can act on, one after the other.";
                default: return "One of the units the effect can act on, at random (the game's own random numbers: a seed replays the same).";
            }
        }
    }
}
