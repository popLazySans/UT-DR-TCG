// GameEngine.Effects.cs — the part of the engine that reads the Effects list of a card
// (CardEffect.cs): the ATK a unit really has right now, the cards that may not attack, what
// happens on Show off and Killed, the order in which Killed effects happen, and the units an
// attack hits when the card says it hits all of them (Attack All). Also what
// the current Field card does to a unit that comes onto the board (FieldOnEnter).
//
// ATK is never stored with its conditions added in: EffectiveAtk works it out from the board
// every time it is asked, so a condition that starts or stops counting (a friend arrives, the
// unit is hurt, the unit is silenced) needs no bookkeeping.
//
// Killed effects do not happen in the middle of what destroyed the unit. A unit that dies is
// put in a queue (GameState.KilledQueue) and the queue is run when the action is over: the
// units of the player whose turn it is first, then by uid. What a Killed effect destroys joins
// the queue and has its turn after the ones already there; nothing is run from inside another.
using System;
using System.Collections.Generic;

namespace UTCG.Core
{
    /// <summary>How a unit comes onto the board. Show off happens for Summon and Boss only.</summary>
    public enum EnterSource { Summon, Boss, Effect }

    public static partial class GameEngine
    {
        public const string ShowOffChoiceReason = "ต้องเลือกเอฟเฟกต์ Show off";

        // the keywords that are states of the unit itself: Silence does not take them away
        private const CardKeyword StateKeywords = CardKeyword.Root | CardKeyword.Silence | CardKeyword.Stun;
        private static readonly List<CardEffect> NoEffects = new List<CardEffect>();

        /// <summary>
        /// Does the unit have this keyword right now? Silence switches off the text of a monster:
        /// a silenced unit has no Show off, Killed, Famous, Fear or Swift. Root, Silence and Stun
        /// are states and stay. HasKeyword(unit, keyword) asks what its card says, silenced or not.
        /// </summary>
        public static bool HasKeyword(GameState s, Unit u, CardKeyword keyword)
        {
            if (u == null) return false;
            var has = u.Keywords & keyword;
            if ((has & StateKeywords) != 0) return true;
            return has != 0 && !IsSilenced(s, u);
        }

        /// <summary>The Effects list that counts for the unit right now: none for a Soul, and none while it is silenced.</summary>
        private static List<CardEffect> EffectsOf(GameState s, Unit u)
        {
            if (u == null || u.Kind == UnitKind.Soul || IsSilenced(s, u)) return NoEffects;
            return s.Cards.TryGet(u.Cid, out var card) && card.effects != null ? card.effects : NoEffects;
        }

        /// <summary>
        /// Is there another monster of the unit's side on the board: "มอนสเตอร์ตัวอื่น บนสนามเรา" of a card
        /// text? "Monster" in a text takes in a Boss: the unit itself and the Soul do not count.
        /// </summary>
        public static bool OtherAllyOnBoard(GameState s, Unit u)
        {
            if (u == null) return false;
            foreach (var o in s.Units.Values)
                if (o.Owner == u.Owner && o.Uid != u.Uid && o.Kind != UnitKind.Soul) return true;
            return false;
        }

        public static bool OtherAllyOnBoard(GameState s, int uid) => OtherAllyOnBoard(s, s.GetUnit(uid));

        /// <summary>Is the condition of an effect true for the unit right now?</summary>
        public static bool ConditionHolds(GameState s, Unit u, EffectCondition when)
        {
            switch (when)
            {
                case EffectCondition.NoOtherAlly: return !OtherAllyOnBoard(s, u);
                case EffectCondition.OtherAlly: return OtherAllyOnBoard(s, u);
                case EffectCondition.Damaged: return u != null && u.Hp < u.MaxHp;
                default: return true;
            }
        }

        /// <summary>
        /// The ATK the unit attacks with right now: the ATK of its card, what a Show off gave it,
        /// and every Atk Mod of its card whose condition is true. Never below 0. A silenced unit
        /// has no Atk Mod; what a Show off gave it stays.
        /// </summary>
        public static int EffectiveAtk(GameState s, Unit u)
        {
            if (u == null) return 0;
            int atk = u.Atk + u.BonusAtk;
            foreach (var e in EffectsOf(s, u))
                if (e.kind == CardEffectKind.AtkMod && ConditionHolds(s, u, e.when)) atk += e.amount;
            return Math.Max(0, atk);
        }

        public static int EffectiveAtk(GameState s, int uid) => EffectiveAtk(s, s.GetUnit(uid));

        /// <summary>
        /// null when the card of the unit lets it attack right now, otherwise why not (a Cannot
        /// Attack entry whose condition is true). Says nothing about the phase or whether the unit
        /// has acted: WhyCannotAttack asks both.
        /// </summary>
        public static string AttackRestriction(GameState s, Unit u)
        {
            foreach (var e in EffectsOf(s, u))
                if (e.kind == CardEffectKind.CannotAttack && ConditionHolds(s, u, e.when)) return CardEffectText.CannotAttackReason(e.when);
            return null;
        }

        /// <summary>
        /// "" when the unit may attack now. Otherwise why it cannot act at all (WhyCannotAct), or
        /// why it cannot attack although it may still move (AttackRestriction).
        /// </summary>
        public static string WhyCannotAttack(GameState s, Unit u)
        {
            string why = WhyCannotAct(s, u);
            if (!string.IsNullOrEmpty(why)) return why;
            return AttackRestriction(s, u) ?? "";
        }

        public static bool CanAttack(GameState s, Unit u) => string.IsNullOrEmpty(WhyCannotAttack(s, u));

        /// <summary>
        /// Does the attack of the unit hit every other monster and boss on the board right now: an
        /// Attack All entry of its card whose condition is true? Not while it is silenced: then it
        /// attacks like any other unit, the first enemy straight ahead.
        /// </summary>
        public static bool AttacksAll(GameState s, Unit u)
        {
            foreach (var e in EffectsOf(s, u))
                if (e.kind == CardEffectKind.AttackAll && ConditionHolds(s, u, e.when)) return true;
            return false;
        }

        /// <summary>
        /// The units an attack of this unit would hit right now, whether or not it may attack: the
        /// first enemy straight ahead, or with Attack All every other monster and boss on the board
        /// (both sides, no Soul), row by row. Empty when there is nothing to hit.
        /// </summary>
        public static List<Unit> AttackTargets(GameState s, Unit u)
        {
            var list = new List<Unit>();
            if (u == null || u.Kind == UnitKind.Soul) return list;
            if (!AttacksAll(s, u))
            {
                var t = FindAttackTargetFrom(s, u.Owner, u.Row, u.Col);
                if (t != null) list.Add(t);
                return list;
            }
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    int id = s.Board[r, c];
                    if (id == 0 || id == u.Uid) continue;
                    var t = s.Units[id];
                    if (t.Kind != UnitKind.Soul) list.Add(t);
                }
            return list;
        }

        // ---------- Show off with a choice (Choose one) ----------
        /// <summary>Does summoning this card take a choice as well as a cell: a Show Off entry with Choose One?</summary>
        /// <param name="cid">Card ID</param>
        public static bool SummonNeedsChoice(GameState s, float cid) => s.Cards[cid].ShowOffChoice != null;

        /// <summary>The entries the player picks one of when summoning this card; empty when there is nothing to pick.</summary>
        /// <param name="cid">Card ID</param>
        public static List<EffectDo> ShowOffOptions(GameState s, float cid)
        {
            var e = s.Cards[cid].ShowOffChoice;
            return e != null ? e.does : new List<EffectDo>();
        }

        // the choice a summon names fits the card: an entry of its Choose One; a card without one takes any
        private static bool IsShowOffChoice(CardDefinition card, int choice)
        {
            var e = card.ShowOffChoice;
            return e == null || (choice >= 0 && choice < e.does.Count);
        }

        /// <summary>
        /// A unit has just been put on the board. Every way onto the board comes through here.
        /// Show off happens for a normal summon (from the hand, the boss from its zone), not for a
        /// unit an effect puts there. Then the current Field card has its say (FieldOnEnter),
        /// however the unit came.
        /// </summary>
        /// <param name="a">the summon: the target and the choice its player named; null when an effect put the unit there</param>
        private static void EnterBoard(GameState s, Unit u, EnterSource source, GameAction a)
        {
            if (source != EnterSource.Effect && a != null)
                TriggerShowOff(s, u.Owner, s.Cards[u.Cid], u, a.Target, a.Choice);
            FieldOnEnter(s, u);
        }

        /// <summary>
        /// Field: a unit has just come onto the board and its Show off is done. A current Field
        /// card with Enter Damage (Ruins) deals that damage to it, whoever it belongs to; Bonus
        /// Damage is added by ApplyDamage as to any damage. The unit may die of it: its card goes
        /// to the Killed zone and its Killed effect happens like any other. Nothing dealt it, so
        /// a Killed effect that acts on its killer finds nobody.
        /// </summary>
        private static void FieldOnEnter(GameState s, Unit u)
        {
            if (s.Winner.HasValue || s.FieldCard == null || s.GetUnit(u.Uid) == null) return;
            var field = s.Cards[s.FieldCard.Cid];
            if (field.enterDamage <= 0) return;
            Emit(s, new GameEvent { Type = GameEventType.FieldTrigger, R = u.Row, C = u.Col, Uid = u.Uid, Cid = field.cardId, Name = field.cardName });
            ApplyDamage(s, u.Uid, field.enterDamage, field.cardName);
        }

        /// <summary>
        /// Field: a turn begins. A current Field card with Turn Start Heal (Toriel's Home) gives
        /// that much HP back to the Soul of the player whose turn it is, never above its max HP:
        /// each player gets it at the start of their own turns. A Soul that is whole gets nothing
        /// and nothing is said. The field of a new round has been turned up before this, so a
        /// card that has just become the field counts for this very turn; the traps that wait
        /// for the start of the turn come after it.
        /// </summary>
        private static void FieldOnTurnStart(GameState s, PlayerState p)
        {
            if (s.Winner.HasValue || s.FieldCard == null) return;
            var field = s.Cards[s.FieldCard.Cid];
            if (field.turnStartHeal <= 0) return;
            var soul = s.Units[p.SoulUid];
            int heal = Math.Min(field.turnStartHeal, soul.MaxHp - soul.Hp);
            if (heal <= 0) return;
            soul.Hp += heal;
            Log(s, "Soul ของ " + p.Name + " ฟื้นฟู " + heal + " HP จาก " + field.cardName + " → " + soul.Hp + "/" + soul.MaxHp, LogKind.Heal, p.Idx);
            Emit(s, new GameEvent { Type = GameEventType.FieldTrigger, R = soul.Row, C = soul.Col, Uid = soul.Uid, Cid = field.cardId, Name = field.cardName });
            Emit(s, new GameEvent { Type = GameEventType.Heal, R = soul.Row, C = soul.Col, Amount = heal, Uid = soul.Uid });
            NoteHeal(s);
        }

        // ---------- what an On Killed / Show Off entry does ----------
        // every entry of the card's list of this kind, in order; a Choose One does the entry that was picked
        private static void RunEffects(GameState s, Unit u, CardDefinition card, CardEffectKind kind, int choice)
        {
            if (card.effects == null) return;
            foreach (var e in card.effects)
            {
                if (e.kind != kind || e.does == null) continue;
                if (e.IsChoice)
                {
                    if (choice >= 0 && choice < e.does.Count) Do(s, u, e.does[choice]);
                    continue;
                }
                foreach (var d in e.does)
                {
                    if (s.Winner.HasValue) return;
                    Do(s, u, d);
                }
            }
        }

        private static void Do(GameState s, Unit u, EffectDo d)
        {
            if (d == null) return;
            switch (d.kind)
            {
                case EffectDoKind.HealSoul:
                    if (d.who != SoulSide.Enemy) HealSoul(s, u.Owner, d.amount);
                    if (d.who != SoulSide.Own) HealSoul(s, 1 - u.Owner, d.amount);
                    break;
                case EffectDoKind.ReturnToDeck: ReturnToDeck(s, u); break;
                case EffectDoKind.Buff: Buff(s, u, d.atk, d.hp); break;
                // On Play: for the player whose card it is (u is their Soul)
                case EffectDoKind.SetField: if (d.card != null) SetFieldCard(s, d.card.cardId, u.Owner); break;
                case EffectDoKind.GainItem: GiveItem(s, u.Owner, d.card, null); break;
            }
        }

        // HP back for the Soul of a player, never above its max HP; what is too much is lost
        private static void HealSoul(GameState s, int player, int amount)
        {
            var p = s.Players[player];
            var soul = s.Units[p.SoulUid];
            int before = soul.Hp;
            soul.Hp = Math.Min(soul.MaxHp, soul.Hp + Math.Max(0, amount));
            Log(s, "Soul ของ " + p.Name + " ฟื้นฟู " + (soul.Hp - before) + " HP → " + soul.Hp + "/" + soul.MaxHp, LogKind.Heal, player);
            Emit(s, new GameEvent { Type = GameEventType.Heal, R = soul.Row, C = soul.Col, Amount = soul.Hp - before, Uid = soul.Uid });
            if (soul.Hp > before) NoteHeal(s);
        }

        // Killed: the card of the dead monster leaves the Killed zone for a random place in its
        // owner's deck (an empty deck: it is the only card there). The place comes from the game's
        // own random numbers, so a seed replays the same. A boss has no deck to go back to.
        private static void ReturnToDeck(GameState s, Unit dead)
        {
            if (dead.Kind != UnitKind.Monster) return;
            var p = s.Players[dead.Owner];
            int at = p.Killed.FindLastIndex(x => x.Iid == dead.Iid);
            if (at < 0) return;   // not in the Killed zone: the unit is still alive, or its card was taken out already
            var inst = p.Killed[at];
            p.Killed.RemoveAt(at);
            p.Deck.Insert(s.Rng.NextInt(p.Deck.Count + 1), inst);
            Log(s, dead.Name + " ของ " + p.Name + " กลับเข้าเด็ค", LogKind.Keyword, dead.Owner);
            Emit(s, new GameEvent { Type = GameEventType.ReturnToDeck, R = dead.Row, C = dead.Col, Player = dead.Owner, Iid = dead.Iid, Uid = dead.Uid });
        }

        // Show off: ATK and HP for the unit itself, for as long as it is on the board. HP raises
        // HP and max HP together. A unit that is gone (a Killed effect) gets nothing.
        private static void Buff(GameState s, Unit u, int atk, int hp)
        {
            if (s.GetUnit(u.Uid) == null || (atk == 0 && hp <= 0)) return;
            hp = Math.Max(0, hp);
            u.BonusAtk += atk;
            u.BonusHp += hp; u.MaxHp += hp; u.Hp += hp;
            Log(s, u.Name + " ของ " + s.Players[u.Owner].Name + " ได้ " + CardEffectText.Buff(atk, hp)
                + " → ATK " + EffectiveAtk(s, u) + " HP " + u.Hp + "/" + u.MaxHp, LogKind.Keyword, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.Buff, R = u.Row, C = u.Col, Uid = u.Uid, BuffAtk = atk, BuffHp = hp });
        }

        // ---------- the Killed queue ----------
        // A unit has just been destroyed. One with Killed that is not silenced as it dies waits
        // in the queue for the end of the action.
        private static void QueueKilled(GameState s, Unit dead, int killerUid)
        {
            if (!HasKeyword(s, dead, CardKeyword.Killed)) return;
            s.KilledQueue.Add(new KilledEntry { Dead = dead, KillerUid = killerUid });
        }

        // An action of the engine that can destroy units is over (see the callers).
        private static void EndAction(GameState s)
        {
            if (--s.ActionDepth == 0) RunKilledQueue(s);
        }

        /// <summary>
        /// Runs the Killed effects that are waiting, one at a time: the units of the player whose
        /// turn it is first, then by uid. What they destroy waits its turn behind them, until
        /// nobody is left. A Soul that breaks ends the game and the rest is dropped.
        /// </summary>
        private static void RunKilledQueue(GameState s)
        {
            if (s.KilledRunning || s.KilledQueue.Count == 0) return;
            s.KilledRunning = true;
            s.ActionDepth++;   // damage a Killed effect deals queues what it destroys; it runs nothing itself
            try
            {
                while (s.KilledQueue.Count > 0 && !s.Winner.HasValue)
                {
                    var batch = new List<KilledEntry>(s.KilledQueue);
                    s.KilledQueue.Clear();
                    int current = s.Current;
                    batch.Sort((a, b) =>
                    {
                        int pa = a.Dead.Owner == current ? 0 : 1, pb = b.Dead.Owner == current ? 0 : 1;
                        return pa != pb ? pa.CompareTo(pb) : a.Dead.Uid.CompareTo(b.Dead.Uid);
                    });
                    foreach (var e in batch)
                    {
                        if (s.Winner.HasValue) break;
                        TriggerKilled(s, e.Dead, e.KillerUid);
                    }
                }
                s.KilledQueue.Clear();
            }
            finally
            {
                s.ActionDepth--;
                s.KilledRunning = false;
            }
        }
    }
}
