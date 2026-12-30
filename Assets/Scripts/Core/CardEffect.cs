// CardEffect.cs — what a Monster or Boss card does besides having ATK and HP, as data.
// A card asset holds a list of these (CardDefinition.effects, the "Effects" list of its
// Inspector); GameEngine reads the list, so no card has code of its own.
//
//   Atk Mod        ATK changes by Amount while When is true          Whimsun, Loox, Migosp
//   Cannot Attack  the unit may not attack while When is true        Migospel
//   On Killed      Does happens when the unit dies (Killed)          Vegetoid, Napstablook, Parsnik
//   Show Off       Does happens when the unit is summoned the        Moldessa
//                  normal way (Show off); with Choose One the
//                  player picks one entry of Does instead
//   Attack All     while When is true its attack hits every other    Toriel
//                  monster and boss on the board, of both sides,
//                  and never a Soul
//
// A card with an On Killed or Show Off entry has that keyword by itself (CardDefinition.Keywords).
// The single effect of a card (Effect Kind / Amount / Target) is still there next to this list:
// it is what an Action or Item does, and what a unit with the Show off or Killed box ticked does
// to a target. Silence switches off everything in this list (GameEngine.IsSilenced); what a
// Show off has already given stays.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UTCG.Core
{
    /// <summary>The numbers are what the card assets store: add new kinds at the end, never renumber.</summary>
    public enum CardEffectKind
    {
        AtkMod = 0, CannotAttack = 1, OnKilled = 2, ShowOff = 3, AttackAll = 4,
        /// <summary>Action / Item: Does happens when the card is used; with Choose One the player picks one entry of Does (ACTIONS.md: To the Toriel's home).</summary>
        OnPlay = 5,
    }

    /// <summary>
    /// When an Atk Mod or a Cannot Attack counts. "Another monster" is a monster or boss of the
    /// same side on the board: not the unit itself, not a Soul. The numbers are what the card
    /// assets store: add new ones at the end, never renumber.
    /// </summary>
    public enum EffectCondition
    {
        /// <summary>All the time.</summary>
        Always = 0,
        /// <summary>While the unit's side has no other monster on the board.</summary>
        NoOtherAlly = 1,
        /// <summary>While the unit's side has another monster on the board.</summary>
        OtherAlly = 2,
        /// <summary>While the unit's HP is below its max HP.</summary>
        Damaged = 3,
    }

    /// <summary>The numbers are what the card assets store: add new kinds at the end, never renumber.</summary>
    public enum EffectDoKind
    {
        /// <summary>The Soul named by Who gets Amount HP back, up to its max HP.</summary>
        HealSoul = 0,
        /// <summary>On Killed: the card leaves the Killed zone and goes back into its owner's deck at a random place.</summary>
        ReturnToDeck = 1,
        /// <summary>Show Off: the unit itself gets Atk and Hp for as long as it is on the board (HP and max HP both go up).</summary>
        Buff = 2,
        /// <summary>On Play: Card (a Field card) comes out of the Field deck and becomes the current field; the old one goes under the deck. Only while Card is in the Field deck.</summary>
        SetField = 3,
        /// <summary>On Play: the player gets one Card (an item) into their bag. Only with room in the bag.</summary>
        GainItem = 4,
    }

    /// <summary>Whose Soul, seen from the owner of the card. The numbers are what the card assets store.</summary>
    public enum SoulSide { Own = 0, Enemy = 1, Both = 2 }

    /// <summary>One thing an On Killed or Show Off effect does.</summary>
    [Serializable]
    public sealed class EffectDo
    {
        public EffectDoKind kind = EffectDoKind.HealSoul;
        [Tooltip("Heal Soul: whose Soul, seen from the owner of the card")]
        public SoulSide who = SoulSide.Own;
        [Tooltip("Heal Soul: HP given back (never above max HP)")]
        [Min(0)] public int amount;
        [Tooltip("Buff: added to the unit's ATK")]
        public int atk;
        [Tooltip("Buff: added to the unit's HP and max HP")]
        [Min(0)] public int hp;
        [Tooltip("Set Field: the Field card that becomes the current field. Gain Item: the item the player gets.")]
        public CardDefinition card;

        public static EffectDo SetField(CardDefinition card) => new EffectDo { kind = EffectDoKind.SetField, card = card };
        public static EffectDo GainItem(CardDefinition card) => new EffectDo { kind = EffectDoKind.GainItem, card = card };
        public static EffectDo HealSoul(SoulSide who, int amount) => new EffectDo { kind = EffectDoKind.HealSoul, who = who, amount = amount };
        public static EffectDo ReturnToDeck() => new EffectDo { kind = EffectDoKind.ReturnToDeck };
        public static EffectDo Buff(int atk, int hp) => new EffectDo { kind = EffectDoKind.Buff, atk = atk, hp = hp };
    }

    /// <summary>One entry of a card's Effects list.</summary>
    [Serializable]
    public sealed class CardEffect
    {
        public CardEffectKind kind = CardEffectKind.AtkMod;
        [Tooltip("Atk Mod, Cannot Attack, Attack All: when it counts")]
        public EffectCondition when = EffectCondition.Always;
        [Tooltip("Atk Mod: added to ATK (negative takes away; ATK never goes below 0)")]
        public int amount;
        [Tooltip("Show Off: the player picks one entry of Does when summoning, instead of all of them happening")]
        public bool chooseOne;
        [Tooltip("On Killed, Show Off: what happens, in this order")]
        public List<EffectDo> does = new List<EffectDo>();

        /// <summary>A Show Off whose player has to pick one of its entries.</summary>
        public bool IsChoice => (kind == CardEffectKind.ShowOff || kind == CardEffectKind.OnPlay) && chooseOne && does != null && does.Count > 1;

        public static CardEffect AtkMod(int amount, EffectCondition when) => new CardEffect { kind = CardEffectKind.AtkMod, amount = amount, when = when };
        public static CardEffect CannotAttack(EffectCondition when) => new CardEffect { kind = CardEffectKind.CannotAttack, when = when };
        public static CardEffect AttackAll(EffectCondition when = EffectCondition.Always) => new CardEffect { kind = CardEffectKind.AttackAll, when = when };
        public static CardEffect OnKilled(params EffectDo[] does) => new CardEffect { kind = CardEffectKind.OnKilled, does = new List<EffectDo>(does) };
        public static CardEffect ShowOff(params EffectDo[] does) => new CardEffect { kind = CardEffectKind.ShowOff, does = new List<EffectDo>(does) };
        public static CardEffect ShowOffChooseOne(params EffectDo[] does) => new CardEffect { kind = CardEffectKind.ShowOff, chooseOne = true, does = new List<EffectDo>(does) };
        public static CardEffect OnPlay(params EffectDo[] does) => new CardEffect { kind = CardEffectKind.OnPlay, does = new List<EffectDo>(does) };
        public static CardEffect OnPlayChooseOne(params EffectDo[] does) => new CardEffect { kind = CardEffectKind.OnPlay, chooseOne = true, does = new List<EffectDo>(does) };
    }

    /// <summary>The words the game uses for the entries of an Effects list: logs, buttons, reasons.</summary>
    public static class CardEffectText
    {
        /// <summary>"+2", "−2", "+0".</summary>
        public static string Signed(int n) => n < 0 ? "−" + (-n) : "+" + n;

        /// <summary>"ATK +2", "HP +2", "ATK +1 HP +1"; "" when the buff gives nothing.</summary>
        public static string Buff(int atk, int hp)
        {
            string a = atk != 0 ? "ATK " + Signed(atk) : "", h = hp != 0 ? "HP " + Signed(hp) : "";
            return a.Length > 0 && h.Length > 0 ? a + " " + h : a + h;
        }

        /// <summary>One entry in a few words: the label of its button when the player picks one (Choose One).</summary>
        public static string Label(EffectDo d)
        {
            if (d == null) return "";
            switch (d.kind)
            {
                case EffectDoKind.Buff: return Buff(d.atk, d.hp);
                case EffectDoKind.HealSoul:
                    return (d.who == SoulSide.Both ? "Soul ทั้งคู่ +" : d.who == SoulSide.Enemy ? "Soul ศัตรู +" : "Soul เรา +") + d.amount;
                case EffectDoKind.SetField: return "เปลี่ยนสนามเป็น " + (d.card != null ? d.card.cardName : "?");
                case EffectDoKind.GainItem: return "ได้รับ " + (d.card != null ? d.card.cardName : "?");
                default: return "กลับเข้าเด็ค";
            }
        }

        /// <summary>Why a unit with a Cannot Attack entry may not attack right now.</summary>
        public static string CannotAttackReason(EffectCondition when)
        {
            switch (when)
            {
                case EffectCondition.NoOtherAlly: return "โจมตีไม่ได้เมื่อไม่มีมอนสเตอร์ตัวอื่น";
                case EffectCondition.OtherAlly: return "โจมตีไม่ได้เมื่อมีมอนสเตอร์ตัวอื่น";
                case EffectCondition.Damaged: return "โจมตีไม่ได้เมื่อพลังชีวิตไม่เต็ม";
                default: return "ยูนิตนี้โจมตีไม่ได้";
            }
        }
    }
}
