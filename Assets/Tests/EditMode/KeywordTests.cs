// KeywordTests.cs — the keywords of a card (CardKeyword.cs): the table and its numbers, what
// each of the ten does in the engine and when it is refused, what the bot does with them, the
// keyword boxes of the card Inspector, and whole games bot against bot on starter cards that
// were given keywords, with the invariants checked after every action.
// What a card says for itself: what its trap waits for (Trap Condition) and who the effect of a
// Killed unit or of a trap acts on (Auto Target).
// No card of the game has a keyword yet: the cards with keywords here are made in memory.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UTCG.AI;
using UTCG.Core;
using UTCG.EditorTools;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class KeywordTests
    {
        // Card IDs of the cards made for these tests (101..111 are the monsters of set 1)
        private const float ShowDog = 501f, HealDog = 502f, PieDog = 503f, KilledDog = 504f, AnyBomb = 505f, FamousDog = 506f, FearDog = 507f,
            ShyStar = 508f, RootDog = 509f, SilentDog = 510f, StunDog = 511f, SwiftDog = 512f, FastDog = 513f,
            FastShot = 521f, TrapShot = 522f, TrapPie = 523f, TrapBone = 524f, FastTrap = 525f, FastPie = 526f,
            RootCard = 527f, SilenceCard = 528f, StunCard = 529f,
            SummonTrap = 530f, PlayTrap = 531f, AttackTrap = 532f, MoveTrap = 533f, SkillTrap = 534f, SoulTrap = 535f, AllTrap = 536f, ItemTrap = 537f,
            RevengeDog = 541f, SoulBomb = 542f, SelfBomb = 543f, BadBomb = 544f, AllBomb = 545f;

        private const string BadTarget = "เป้าหมายไม่ถูกต้อง";
        private const string SummonInActOnly = "อัญเชิญได้เฉพาะใน Act phase";

        private static CardDefinition Monster(CardDatabase db, float id, string name, CardKeyword keywords,
            EffectKind kind = EffectKind.None, int amount = 0, EffectTarget target = EffectTarget.None, int atk = 1, int hp = 5, AutoTarget auto = AutoTarget.Random)
        {
            var c = CardDefinition.Create(id, CardType.Monster, name, "");
            c.determinationCost = 1; c.atk = atk; c.hp = hp;
            c.keywords = keywords; c.effectKind = kind; c.effectAmount = amount; c.effectTarget = target; c.autoTarget = auto;
            db.Add(c);
            return c;
        }

        private static CardDefinition Used(CardDatabase db, float id, string name, CardType type, CardKeyword keywords,
            EffectKind kind, int amount = 0, EffectTarget target = EffectTarget.None, int cost = 1,
            TrapCondition when = TrapCondition.TurnStart, AutoTarget auto = AutoTarget.Random)
        {
            var c = CardDefinition.Create(id, type, name, "");
            c.determinationCost = cost;
            c.keywords = keywords; c.effectKind = kind; c.effectAmount = amount; c.effectTarget = target;
            c.trapCondition = when; c.autoTarget = auto;
            db.Add(c);
            return c;
        }

        /// <summary>The starter cards, untouched, and one card for every keyword and effect these tests need.</summary>
        private static CardDatabase Cards()
        {
            var db = CardDatabase.CreateDefault();
            Monster(db, ShowDog, "Show Dog", CardKeyword.ShowOff, EffectKind.Damage, 2, EffectTarget.Enemy);
            Monster(db, HealDog, "Heal Dog", CardKeyword.ShowOff, EffectKind.Heal, 2, EffectTarget.Ally);
            Monster(db, PieDog, "Pie Dog", CardKeyword.ShowOff, EffectKind.HealFull, 0, EffectTarget.OwnSoul);
            Monster(db, KilledDog, "Killed Dog", CardKeyword.Killed, EffectKind.Damage, 3, EffectTarget.Enemy, hp: 1);
            Monster(db, AnyBomb, "Any Bomb", CardKeyword.Killed, EffectKind.Damage, 9, EffectTarget.Any, hp: 1);
            Monster(db, FamousDog, "Famous Dog", CardKeyword.Famous);
            Monster(db, FearDog, "Fear Dog", CardKeyword.Fear);
            Monster(db, ShyStar, "Shy Star", CardKeyword.Fear | CardKeyword.Famous);
            Monster(db, RootDog, "Root Dog", CardKeyword.Root);
            Monster(db, SilentDog, "Silent Dog", CardKeyword.Silence);
            Monster(db, StunDog, "Stun Dog", CardKeyword.Stun);
            Monster(db, SwiftDog, "Swift Dog", CardKeyword.Swift, atk: 2);
            Monster(db, FastDog, "Fast Dog", CardKeyword.Fast);   // not a keyword of a monster: stored, never read
            Used(db, FastShot, "Fast Shot", CardType.Action, CardKeyword.Fast, EffectKind.Damage, 2, EffectTarget.Any);
            Used(db, TrapShot, "Trap Shot", CardType.Action, CardKeyword.Trap, EffectKind.Damage, 3, EffectTarget.Enemy, cost: 2);
            Used(db, TrapPie, "Trap Pie", CardType.Action, CardKeyword.Trap, EffectKind.HealFull, 0, EffectTarget.OwnSoul);
            Used(db, TrapBone, "Trap Bone", CardType.Action, CardKeyword.Trap, EffectKind.Heal, 1, EffectTarget.Ally);
            Used(db, FastTrap, "Fast Trap", CardType.Action, CardKeyword.Fast | CardKeyword.Trap, EffectKind.Damage, 1, EffectTarget.Enemy);
            Used(db, FastPie, "Fast Pie", CardType.Action, CardKeyword.Fast, EffectKind.HealFull, 0, EffectTarget.OwnSoul);
            Used(db, RootCard, "Root Card", CardType.Action, CardKeyword.None, EffectKind.Root, 0, EffectTarget.Enemy);
            Used(db, SilenceCard, "Silence Card", CardType.Action, CardKeyword.None, EffectKind.Silence, 0, EffectTarget.Ally);
            Used(db, StunCard, "Stun Card", CardType.Action, CardKeyword.None, EffectKind.Stun, 0, EffectTarget.Any);
            // traps that wait for something of their own and act on the unit their card names
            Used(db, SummonTrap, "Summon Trap", CardType.Action, CardKeyword.Trap, EffectKind.Damage, 3, EffectTarget.Enemy, when: TrapCondition.Summon, auto: AutoTarget.TriggerUnit);
            Used(db, PlayTrap, "Play Trap", CardType.Action, CardKeyword.Trap, EffectKind.Damage, 3, EffectTarget.Enemy, when: TrapCondition.PlayCard, auto: AutoTarget.TriggerUnit);
            Used(db, AttackTrap, "Attack Trap", CardType.Action, CardKeyword.Trap, EffectKind.Damage, 3, EffectTarget.Enemy, when: TrapCondition.Attack, auto: AutoTarget.TriggerUnit);
            Used(db, MoveTrap, "Move Trap", CardType.Action, CardKeyword.Trap, EffectKind.Root, 0, EffectTarget.Enemy, when: TrapCondition.Move, auto: AutoTarget.TriggerUnit);
            Used(db, SkillTrap, "Skill Trap", CardType.Action, CardKeyword.Trap, EffectKind.Damage, 3, EffectTarget.Enemy, when: TrapCondition.SoulSkill, auto: AutoTarget.TriggerUnit);
            Used(db, SoulTrap, "Soul Trap", CardType.Action, CardKeyword.Trap, EffectKind.Damage, 2, EffectTarget.Enemy, auto: AutoTarget.EnemySoul);
            Used(db, AllTrap, "All Trap", CardType.Action, CardKeyword.Trap, EffectKind.Damage, 1, EffectTarget.Enemy, auto: AutoTarget.All);
            Used(db, ItemTrap, "Item Trap", CardType.Item, CardKeyword.Trap | CardKeyword.Fast, EffectKind.HealFull, 0, EffectTarget.OwnSoul);   // no keywords of an Item: stored, never read
            // units whose Killed effect acts on the unit their card names
            Monster(db, RevengeDog, "Revenge Dog", CardKeyword.Killed, EffectKind.Damage, 3, EffectTarget.Enemy, hp: 1, auto: AutoTarget.TriggerUnit);
            Monster(db, SoulBomb, "Soul Bomb", CardKeyword.Killed, EffectKind.Damage, 2, EffectTarget.Enemy, hp: 1, auto: AutoTarget.EnemySoul);
            Monster(db, SelfBomb, "Self Bomb", CardKeyword.Killed, EffectKind.Damage, 2, EffectTarget.Any, hp: 1, auto: AutoTarget.OwnSoul);
            Monster(db, BadBomb, "Bad Bomb", CardKeyword.Killed, EffectKind.Damage, 2, EffectTarget.Enemy, hp: 1, auto: AutoTarget.OwnSoul);   // can never act on its own Soul
            Monster(db, AllBomb, "All Bomb", CardKeyword.Killed, EffectKind.Damage, 1, EffectTarget.Any, hp: 1, auto: AutoTarget.All);
            return db;
        }

        private static void Do(GameState st, GameAction a)
        {
            var res = GameEngine.Apply(st, a);
            Assert.IsTrue(res.Ok, a + ": " + res.Reason);
        }

        private static void Refused(GameState st, GameAction a, string reason)
        {
            string before = Snapshot(st);
            var res = GameEngine.Apply(st, a);
            Assert.IsFalse(res.Ok, a + " must be refused");
            Assert.AreEqual(reason, res.Reason, a.ToString());
            Assert.AreEqual(before, Snapshot(st), "a refused action changes nothing: " + a);
        }

        /// <summary>Everything an action could touch, as text.</summary>
        private static string Snapshot(GameState st)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(st.TurnNumber).Append(' ').Append(st.Phase).Append(' ').Append(st.Current).Append(" log ").Append(st.Log.Count).Append(" ev ").Append(st.Events.Count)
                .Append(" pending ").Append(st.Pending != null);
            foreach (var p in st.Players)
                sb.Append(" | D ").Append(p.D).Append(" hand ").Append(string.Join(",", p.Hand.Select(h => h.Iid))).Append(" deck ").Append(p.Deck.Count)
                    .Append(" item ").Append(p.ItemDeck.Count).Append(" act ").Append(p.Actived.Count).Append(" kill ").Append(p.Killed.Count)
                    .Append(" traps ").Append(p.Traps.Count).Append(" boss ").Append(p.Boss.Summoned);
            foreach (var u in st.Units.Values)
                sb.Append(" | ").Append(u.Uid).Append('@').Append(u.Row).Append(',').Append(u.Col).Append(" hp ").Append(u.Hp).Append(" acted ").Append(u.Acted)
                    .Append(" used ").Append(u.SkillUsed).Append(" r").Append(u.RootedUntil).Append(" s").Append(u.SilencedUntil);
            return sb.ToString();
        }

        /// <summary>
        /// A game in the Act phase of player 0's second turn (turn 3) with 9 D for both sides, only
        /// the two Souls on the board (mine on (4,2), the other on (1,2)) and no field bonus.
        /// </summary>
        private static GameState Act(CardDatabase cards = null, Rules rules = null, SoulColor soul0 = SoulColor.Red, uint seed = 1)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = seed, FirstPlayer = 0, Cards = cards ?? Cards(), Rules = rules, Souls = new[] { soul0, SoulColor.Red } });
            st.FieldCard = new CardInstance(9000, CardDatabase.Blank);
            st.FieldDeck.Clear();   // nothing to rotate to
            Do(st, GameAction.EndAct());   // turn 1 has no Fight phase
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            foreach (var p in st.Players) { p.MaxD = 9; p.D = 9; }
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(3, st.TurnNumber);
            Assert.AreEqual(2, st.Units.Count);
            st.Shop.Clear();   // nothing on sale: the bot would buy the Item Trap (it has no price, so it is free) before anything else
            st.Events.Clear();
            return st;
        }

        /// <summary>The other side's whole turn passes without a move; back in the Act phase of the player who just ended the turn.</summary>
        private static void PassOtherTurn(GameState st)
        {
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
        }

        /// <summary>The current player's turn ends; the other side has drawn and stands in its Act phase.</summary>
        private static void ToOtherAct(GameState st)
        {
            if (st.Phase == Phase.Act) Do(st, GameAction.EndAct());
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
        }

        /// <summary>As ToOtherAct, and on into the Fight phase of the other side.</summary>
        private static void ToOtherFight(GameState st)
        {
            ToOtherAct(st);
            Do(st, GameAction.EndAct());
        }

        /// <summary>A card of this kind in the player's hand; its instance id.</summary>
        private static int Give(GameState st, int player, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Hand.Add(inst);
            return inst.Iid;
        }

        /// <summary>A card of this kind in the player's bag, where the item menu takes it from; its instance id.</summary>
        private static int GiveItem(GameState st, int player, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Bag.Add(inst);
            return inst.Iid;
        }

        /// <summary>A unit of this card on the board, with the keywords of the card, that may act this turn. Not summoned: no Show off.</summary>
        private static Unit Put(GameState st, int owner, int r, int c, float cid)
        {
            var card = st.Cards[cid];
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = UnitKind.Monster, Row = r, Col = c, Cid = cid, Iid = st.NextIid++,
                Name = card.cardName, Atk = card.atk, Hp = card.hp, MaxHp = card.hp, SummonedTurn = 0, Keywords = card.Keywords,
            };
            st.Units[u.Uid] = u;
            st.Board[r, c] = u.Uid;
            return u;
        }

        private static List<GameEventType> EventTypes(GameState st) => st.Events.Select(e => e.Type).ToList();
        private static string LastLog(GameState st) => st.Log[st.Log.Count - 1].Msg;

        // ---------- the table ----------
        [Test]
        public void KeywordTable_HoldsTheTenKeywordsAndTheirNumbers()
        {
            var names = new[] { "Show off", "Killed", "Famous", "Fear", "Root", "Silence", "Stun", "Swift", "Fast", "Trap" };
            Assert.AreEqual(10, KeywordDefinition.All.Count);
            CollectionAssert.AreEqual(names, KeywordDefinition.All.Select(d => d.Name).ToArray());
            // the numbers the card assets store: one bit each, in this order
            for (int i = 0; i < 10; i++) Assert.AreEqual(1 << i, (int)KeywordDefinition.All[i].Keyword, names[i]);
            Assert.AreEqual(1, (int)CardKeyword.ShowOff); Assert.AreEqual(2, (int)CardKeyword.Killed); Assert.AreEqual(4, (int)CardKeyword.Famous);
            Assert.AreEqual(8, (int)CardKeyword.Fear); Assert.AreEqual(16, (int)CardKeyword.Root); Assert.AreEqual(32, (int)CardKeyword.Silence);
            Assert.AreEqual(64, (int)CardKeyword.Stun); Assert.AreEqual(128, (int)CardKeyword.Swift); Assert.AreEqual(256, (int)CardKeyword.Fast);
            Assert.AreEqual(512, (int)CardKeyword.Trap);
            Assert.AreEqual(1023, (int)KeywordDefinition.Known);
            foreach (var d in KeywordDefinition.All)
            {
                Assert.AreSame(d, KeywordDefinition.Get(d.Keyword));
                Assert.IsFalse(string.IsNullOrEmpty(d.Text), d.Name);
                Assert.IsFalse(string.IsNullOrEmpty(d.Short), d.Name);
                Assert.IsFalse(string.IsNullOrEmpty(d.Rule), d.Name);
                Assert.IsFalse(d.Text.Contains("\n") || d.Short.Contains("\n"), d.Name + " reads without a line break of its own");
                Assert.AreNotEqual(d.OnUnits, d.OnActions, d.Name + " belongs to units or to Action cards");
            }
            Assert.IsNull(KeywordDefinition.Get(CardKeyword.None));
            Assert.IsNull(KeywordDefinition.Get(CardKeyword.Root | CardKeyword.Silence), "one keyword at a time");

            // which card types can have which
            var unit = CardKeyword.ShowOff | CardKeyword.Killed | CardKeyword.Famous | CardKeyword.Fear | CardKeyword.Root | CardKeyword.Silence | CardKeyword.Stun | CardKeyword.Swift;
            var play = CardKeyword.Fast | CardKeyword.Trap;
            Assert.AreEqual(unit, KeywordDefinition.AllowedOn(CardType.Monster));
            Assert.AreEqual(unit, KeywordDefinition.AllowedOn(CardType.Boss));
            Assert.AreEqual(play, KeywordDefinition.AllowedOn(CardType.Action));
            Assert.AreEqual(CardKeyword.None, KeywordDefinition.AllowedOn(CardType.Item), "an Item is no Action: it has no keywords");
            Assert.AreEqual(CardKeyword.None, KeywordDefinition.AllowedOn(CardType.Field));
            Assert.AreEqual(CardKeyword.None, KeywordDefinition.AllowedOn(CardType.None));

            Assert.AreEqual("Show off · Swift", KeywordDefinition.Names(CardKeyword.Swift | CardKeyword.ShowOff), "in table order");
            Assert.AreEqual("Fast, Trap", KeywordDefinition.Names(play, ", "));
            Assert.AreEqual("", KeywordDefinition.Names(CardKeyword.None));
            Assert.AreEqual(2, KeywordDefinition.Of(play).Count);
        }

        [Test]
        public void TrapConditionAndAutoTarget_HaveTheNumbersTheAssetsStore_AndWordsForEachOfThem()
        {
            Assert.AreEqual(0, (int)TrapCondition.TurnStart); Assert.AreEqual(1, (int)TrapCondition.Summon); Assert.AreEqual(2, (int)TrapCondition.PlayCard);
            Assert.AreEqual(3, (int)TrapCondition.Attack); Assert.AreEqual(4, (int)TrapCondition.Move); Assert.AreEqual(5, (int)TrapCondition.SoulSkill);
            Assert.AreEqual(6, (int)TrapCondition.LethalDamage); Assert.AreEqual(7, (int)TrapCondition.Damage); Assert.AreEqual(8, (int)TrapCondition.Targeted);
            Assert.AreEqual(0, (int)AutoTarget.Random); Assert.AreEqual(1, (int)AutoTarget.TriggerUnit); Assert.AreEqual(2, (int)AutoTarget.EnemySoul);
            Assert.AreEqual(3, (int)AutoTarget.OwnSoul); Assert.AreEqual(4, (int)AutoTarget.All);
            CollectionAssert.AreEqual(System.Enum.GetValues(typeof(TrapCondition)), KeywordDefinition.TrapConditions, "the list names every condition");

            // a card that says nothing: the trap of the first version, a random target
            var plain = CardDefinition.Create(950f, CardType.Action, "Plain", "");
            try
            {
                Assert.AreEqual(TrapCondition.TurnStart, plain.trapCondition);
                Assert.AreEqual(AutoTarget.Random, plain.autoTarget);
            }
            finally { Object.DestroyImmediate(plain); }

            var when = new HashSet<string>();
            var rules = new HashSet<string>();
            foreach (var condition in KeywordDefinition.TrapConditions)
            {
                string words = KeywordDefinition.TrapWhen(condition);
                StringAssert.Contains(KeywordDefinition.Opponent, words, condition + ": said about the other side");
                StringAssert.Contains("บอท", KeywordDefinition.TrapWhen(condition, "บอท"));
                Assert.IsFalse(KeywordDefinition.TrapWhen(condition, "บอท").Contains(KeywordDefinition.Opponent), condition + ": with a name, only the name");
                Assert.AreEqual("วางล่วงหน้า แสดงผล เมื่อ" + words, KeywordDefinition.TrapShort(condition));
                Assert.IsTrue(when.Add(words), condition + " has words of its own");
                Assert.IsTrue(rules.Add(KeywordDefinition.TrapRule(condition)), condition + " has a rule of its own");
                StringAssert.Contains("Trigger Unit", KeywordDefinition.TrapRule(condition), condition + ": the rule says who the Trigger Unit is");
            }
            Assert.AreEqual("เริ่มเทิร์นของศัตรู", KeywordDefinition.TrapWhen(TrapCondition.TurnStart));
            var targets = new HashSet<string>();
            foreach (AutoTarget target in System.Enum.GetValues(typeof(AutoTarget)))
                Assert.IsTrue(targets.Add(KeywordDefinition.AutoTargetRule(target)), target + " has a rule of its own");
        }

        [Test]
        public void ACard_HasOnlyTheKeywordsACardOfItsTypeCanHave()
        {
            var cards = Cards();
            Assert.AreEqual(CardKeyword.Fast, cards[FastDog].keywords, "what is ticked stays stored");
            Assert.AreEqual(CardKeyword.None, cards[FastDog].Keywords, "Fast is no keyword of a monster");
            Assert.IsFalse(cards[FastDog].Has(CardKeyword.Fast));
            Assert.IsTrue(cards[ShyStar].Has(CardKeyword.Fear));
            Assert.IsTrue(cards[ShyStar].Has(CardKeyword.Famous | CardKeyword.Swift), "any of them");
            var action = cards[FastTrap];
            action.keywords |= CardKeyword.Swift;
            Assert.AreEqual(CardKeyword.Fast | CardKeyword.Trap, action.Keywords);
            action.cardType = CardType.Item;
            Assert.AreEqual(CardKeyword.None, action.Keywords, "Fast and Trap are keywords of an Action: an Item has none");
            action.cardType = CardType.Field;
            Assert.AreEqual(CardKeyword.None, action.Keywords, "a Field card has none");
            Assert.AreEqual(CardKeyword.Trap | CardKeyword.Fast, cards[ItemTrap].keywords, "what is ticked on an Item stays stored");
            Assert.IsFalse(cards[ItemTrap].Has(CardKeyword.Trap | CardKeyword.Fast));
            // the mock cards as they are written in code carry no keyword (set 1 does: CardSet1Tests; the
            // heart traps of TRAPS.md are traps, You idiot. is none any more: TrapsTests)
            foreach (var card in CardDatabase.CreateDefault().All)
            {
                if (System.Array.IndexOf(CardDatabase.Set1, card.cardId) >= 0) continue;
                var expected = System.Array.IndexOf(CardDatabase.HeartTraps, card.cardId) >= 0 || card.cardId == CardDatabase.TrapHole || card.cardId == CardDatabase.ItsYou ? CardKeyword.Trap
                    : card.cardId == CardDatabase.NotNow ? CardKeyword.Fast : CardKeyword.None;   // the three of ACTIONS.md with a keyword
                Assert.AreEqual(expected, card.Keywords, card.cardName);
            }
            // a unit keeps the keywords of its card
            var st = Act(cards);
            Do(st, GameAction.Summon(Give(st, 0, ShyStar), 3, 0));
            Assert.AreEqual(CardKeyword.Fear | CardKeyword.Famous, st.UnitAt(3, 0).Keywords);
            Assert.AreEqual(CardKeyword.None, st.SoulOf(0).Keywords, "a Soul is no card");
            Assert.IsFalse(GameEngine.HasKeyword(null, CardKeyword.Fear));
        }

        [Test]
        public void EffectKind_HasTheNumbersTheAssetsStore()
        {
            Assert.AreEqual(0, (int)EffectKind.None); Assert.AreEqual(1, (int)EffectKind.Damage); Assert.AreEqual(2, (int)EffectKind.Heal);
            Assert.AreEqual(3, (int)EffectKind.HealFull); Assert.AreEqual(4, (int)EffectKind.Root); Assert.AreEqual(5, (int)EffectKind.Silence);
            Assert.AreEqual(6, (int)EffectKind.Stun);
            // TRAPS.md: the effects of the traps that change what the opponent is doing
            Assert.AreEqual(7, (int)EffectKind.SurviveAt); Assert.AreEqual(8, (int)EffectKind.CancelDamageHealFull); Assert.AreEqual(9, (int)EffectKind.RetargetRandom);
            Assert.AreEqual(10, (int)EffectKind.DamageDownTo);   // You idiot. since 2026-12-23
        }

        // ---------- Show off ----------
        [Test]
        public void ShowOff_HappensWhenTheUnitIsSummoned_OnTheTargetPickedWithTheCell()
        {
            var st = Act();
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            int foeSoul = st.Players[1].SoulUid, mySoul = st.Players[0].SoulUid;
            int iid = Give(st, 0, ShowDog);   // Show off: 2 damage to an enemy unit
            Assert.IsTrue(GameEngine.SummonNeedsTarget(st, 0, ShowDog));
            Assert.IsFalse(GameEngine.NeedsTarget(st, ShowDog), "a card that is summoned is not a card that is used");
            CollectionAssert.AreEquivalent(new[] { foe.Uid, foeSoul }, GameEngine.ValidTargets(st, 0, ShowDog));
            Refused(st, GameAction.Summon(iid, 3, 0), GameEngine.ShowOffTargetReason);
            Refused(st, GameAction.Summon(iid, 3, 0, mySoul), GameEngine.ShowOffTargetReason);

            // announced: on the table, nothing has happened yet
            Assert.IsTrue(GameEngine.Announce(st, GameAction.Summon(iid, 3, 0, foe.Uid)).Ok);
            Assert.AreEqual(5, foe.Hp);
            Assert.AreEqual(foe.Uid, st.Pending.Action.Target);
            Assert.IsTrue(GameEngine.Resolve(st).Ok);
            Assert.AreEqual(3, foe.Hp);
            var dog = st.UnitAt(3, 0);
            Assert.AreEqual(CardKeyword.ShowOff, dog.Keywords);
            CollectionAssert.AreEqual(new[] { GameEventType.Summon, GameEventType.KeywordTrigger, GameEventType.Damage }, EventTypes(st));
            var trigger = st.Events[1];
            Assert.AreEqual(CardKeyword.ShowOff, trigger.Keyword);
            Assert.AreEqual((3, 0), (trigger.R, trigger.C));
            Assert.AreEqual(dog.Uid, trigger.Uid);
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword && l.Msg == "Show off ของ Show Dog ทำงาน"));

            // once: it does not happen again in the turns that follow
            st.Events.Clear();
            Do(st, GameAction.EndAct());
            PassOtherTurn(st);
            Assert.IsFalse(st.Log.Count(l => l.Msg.StartsWith("Show off ของ")) > 1);
            Assert.AreEqual(3, foe.Hp);
        }

        [Test]
        public void ShowOff_WithNothingToPick_SummonsAllTheSame_AndAnEffectWithoutATargetJustHappens()
        {
            var st = Act();
            var soul = st.SoulOf(0);
            int heal = Give(st, 0, HealDog);   // Show off: 2 HP to one of its player's wounded units
            Assert.IsFalse(GameEngine.SummonNeedsTarget(st, 0, HealDog), "nobody is wounded");
            Do(st, GameAction.Summon(heal, 3, 0));
            Assert.IsNotNull(st.UnitAt(3, 0));
            Assert.AreEqual("Show off ของ Heal Dog: ไม่มีเป้าหมาย", LastLog(st));

            // now there is something to pick, and it has to be picked
            soul.Hp = 10;
            int heal2 = Give(st, 0, HealDog);
            Assert.IsTrue(GameEngine.SummonNeedsTarget(st, 0, HealDog));
            Refused(st, GameAction.Summon(heal2, 3, 1), GameEngine.ShowOffTargetReason);
            Do(st, GameAction.Summon(heal2, 3, 1, soul.Uid));
            Assert.AreEqual(12, soul.Hp);

            // an effect that names no unit
            int pie = Give(st, 0, PieDog);   // Show off: its player's Soul to full HP
            Assert.IsFalse(GameEngine.SummonNeedsTarget(st, 0, PieDog));
            Do(st, GameAction.Summon(pie, 3, 3, 12345));   // whatever the action names is not looked at
            Assert.AreEqual(soul.MaxHp, soul.Hp);

            // a unit with an effect and without Show off or Killed: the effect never happens
            var cards = Cards();
            cards[ShowDog].keywords = CardKeyword.Swift;
            st = Act(cards);
            Assert.IsFalse(GameEngine.SummonNeedsTarget(st, 0, ShowDog));
            Do(st, GameAction.Summon(Give(st, 0, ShowDog), 3, 0));
            Assert.AreEqual(20, st.SoulOf(1).Hp);
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.KeywordTrigger));
        }

        [Test]
        public void ShowOff_OfABoss_HappensWhenItIsSummonedFromItsZone()
        {
            var cards = Cards();
            var boss = cards[CardDatabase.BiggerAnnoyingDog];
            boss.keywords = CardKeyword.ShowOff; boss.effectKind = EffectKind.Damage; boss.effectAmount = 3; boss.effectTarget = EffectTarget.Enemy;
            var st = Act(cards);
            st.Players[0].Boss.Revealed = true;
            Refused(st, GameAction.SummonBoss(3, 1), GameEngine.ShowOffTargetReason);
            Do(st, GameAction.SummonBoss(3, 1, st.Players[1].SoulUid));
            Assert.AreEqual(17, st.SoulOf(1).Hp);
            Assert.AreEqual(UnitKind.Boss, st.UnitAt(3, 1).Kind);
            Assert.AreEqual(CardKeyword.ShowOff, st.UnitAt(3, 1).Keywords);
        }

        // ---------- Killed ----------
        [Test]
        public void Killed_HappensWhenTheUnitDies_OnAUnitNobodyPicks()
        {
            var st = Act();
            var bomb = Put(st, 1, 2, 0, KilledDog);   // 1 HP; Killed: 3 damage to an enemy unit of its owner
            int ja = Give(st, 0, CardDatabase.JustActing);
            Do(st, GameAction.Play(ja, bomb.Uid));
            Assert.IsNull(st.GetUnit(bomb.Uid));
            Assert.AreEqual(KilledDog, st.Players[1].Killed.Last().Cid, "its card lies in the Killed zone of its owner");
            Assert.AreEqual(17, st.SoulOf(0).Hp, "the only unit of the other side is my Soul");
            // the G of the kill (the item shop) comes with the death, before the Killed effect
            CollectionAssert.AreEqual(new[] { GameEventType.Damage, GameEventType.Kill, GameEventType.Gold, GameEventType.KeywordTrigger, GameEventType.Damage }, EventTypes(st));
            Assert.AreEqual(CardKeyword.Killed, st.Events[3].Keyword);
            Assert.AreEqual((2, 0), (st.Events[3].R, st.Events[3].C), "where it died");
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword && l.Msg == "Killed ของ Killed Dog ทำงาน"));

            // killed by an attack: the same
            st = Act();
            bomb = Put(st, 1, 2, 0, KilledDog);
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Attack(mine.Uid));
            Assert.IsNull(st.GetUnit(bomb.Uid));
            Assert.AreEqual(3, (20 - st.SoulOf(0).Hp) + (mine.MaxHp - mine.Hp), "one of my two units took the 3");
        }

        [Test]
        public void Killed_TakesARandomLegalTarget_TheSameForTheSameSeed_AndFearDoesNotHideFromIt()
        {
            var hit = new HashSet<string>();
            for (uint seed = 1; seed <= 12; seed++)
            {
                string first = null;
                for (int run = 0; run < 2; run++)
                {
                    var st = Act(seed: seed);
                    var bomb = Put(st, 1, 2, 0, KilledDog);
                    var scared = Put(st, 0, 3, 4, FearDog);   // Fear: a player could not pick it; the random pick can
                    Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), bomb.Uid));
                    string who = st.SoulOf(0).Hp == 17 ? "soul" : scared.Hp == scared.MaxHp - 3 ? "fear dog" : "nobody";
                    Assert.AreNotEqual("nobody", who, "seed " + seed);
                    Assert.AreEqual(20, st.SoulOf(1).Hp, "never a unit of its own side");
                    if (run == 0) first = who;
                    else Assert.AreEqual(first, who, "seed " + seed + " replays the same");
                    hit.Add(who);
                }
            }
            CollectionAssert.AreEquivalent(new[] { "soul", "fear dog" }, hit, "over a dozen seeds each of the two is hit");
        }

        [Test]
        public void Killed_CanChain_AndEndsTheGameLikeAnyDamage()
        {
            // the unit I kill takes my Soul with it
            var st = Act();
            var bomb = Put(st, 1, 2, 0, KilledDog);
            st.SoulOf(0).Hp = 3;
            Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), bomb.Uid));
            Assert.AreEqual(1, st.Winner);
            Assert.AreEqual(Phase.Over, st.Phase);

            // two bombs that hit any unit for 9: the second goes off when the first one happens to hit it
            bool chained = false;
            for (uint seed = 1; seed <= 12; seed++)
            {
                st = Act(seed: seed);
                var first = Put(st, 1, 2, 0, AnyBomb);
                var second = Put(st, 0, 3, 4, AnyBomb);
                Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), first.Uid));
                bool secondDied = st.GetUnit(second.Uid) == null;
                Assert.AreEqual(secondDied ? 2 : 1, st.Log.Count(l => l.Msg == "Killed ของ Any Bomb ทำงาน"), "seed " + seed);
                Assert.AreEqual(9, (20 - st.SoulOf(0).Hp) + (20 - st.SoulOf(1).Hp), "seed " + seed + ": in the end one Soul took the 9");
                chained |= secondDied;
            }
            Assert.IsTrue(chained, "in a dozen seeds the second bomb is hit at least once");
        }

        [Test]
        public void Killed_ActsOnTheUnitThatKilledIt_WhenItsCardSaysTriggerUnit()
        {
            // killed by an attack: the attacker
            var st = Act();
            var revenge = Put(st, 1, 2, 0, RevengeDog);   // 1 HP; Killed: 3 damage to the unit that killed it
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            var other = Put(st, 0, 3, 4, CardDatabase.AnnoyingDog);
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Attack(mine.Uid));
            Assert.IsNull(st.GetUnit(revenge.Uid));
            Assert.AreEqual(mine.MaxHp - 3, mine.Hp, "the dog that killed it");
            Assert.AreEqual(other.MaxHp, other.Hp);
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword && l.Msg == "Killed ของ Revenge Dog ทำงาน"));

            // killed by a card: the Soul of the player who used it, whatever else stands there
            for (uint seed = 1; seed <= 6; seed++)
            {
                st = Act(seed: seed);
                revenge = Put(st, 1, 2, 0, RevengeDog);
                mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
                Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), revenge.Uid));
                Assert.AreEqual(17, st.SoulOf(0).Hp, "seed " + seed);
                Assert.AreEqual(mine.MaxHp, mine.Hp, "seed " + seed);
            }

            // killed by the shot of the yellow Soul: that Soul
            st = Act(soul0: SoulColor.Yellow);
            revenge = Put(st, 1, 2, 2, RevengeDog);   // in the lane of my Soul
            Do(st, GameAction.EndAct());
            Do(st, GameAction.SoulShoot());
            Assert.IsNull(st.GetUnit(revenge.Uid));
            Assert.AreEqual(17, st.SoulOf(0).Hp);

            // killed by the Show off of a unit: that unit
            st = Act();
            revenge = Put(st, 1, 2, 0, RevengeDog);
            Do(st, GameAction.Summon(Give(st, 0, ShowDog), 3, 0, revenge.Uid));   // Show off: 2 damage
            var show = st.UnitAt(3, 0);
            Assert.IsNull(st.GetUnit(revenge.Uid));
            Assert.AreEqual(show.MaxHp - 3, show.Hp);
            Assert.AreEqual(20, st.SoulOf(0).Hp);

            // the killer has to be a unit the effect can act on: one of its own side is not (Effect Target Enemy)
            st = Act();
            revenge = Put(st, 1, 2, 0, RevengeDog);
            ToOtherAct(st);
            Do(st, GameAction.Play(Give(st, 1, CardDatabase.JustActing), revenge.Uid));   // its own player kills it
            Assert.IsNull(st.GetUnit(revenge.Uid));
            Assert.AreEqual("Killed ของ Revenge Dog: ไม่มีเป้าหมาย", LastLog(st));
            Assert.AreEqual(40, st.SoulOf(0).Hp + st.SoulOf(1).Hp);
        }

        [Test]
        public void Killed_ActsOnTheSoulOrOnEveryUnit_WhenItsCardSaysSo()
        {
            for (uint seed = 1; seed <= 6; seed++)
            {
                // Enemy Soul: never the dog beside it
                var st = Act(seed: seed);
                var bomb = Put(st, 1, 2, 0, SoulBomb);
                var mine = Put(st, 0, 3, 4, CardDatabase.AnnoyingDog);
                Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), bomb.Uid));
                Assert.AreEqual(18, st.SoulOf(0).Hp, "seed " + seed);
                Assert.AreEqual(mine.MaxHp, mine.Hp, "seed " + seed);
                Assert.AreEqual(20, st.SoulOf(1).Hp, "seed " + seed);

                // Own Soul (the effect can hit any unit): the Soul of the unit's owner
                st = Act(seed: seed);
                bomb = Put(st, 1, 2, 0, SelfBomb);
                mine = Put(st, 0, 3, 4, CardDatabase.AnnoyingDog);
                Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), bomb.Uid));
                Assert.AreEqual(18, st.SoulOf(1).Hp, "seed " + seed);
                Assert.AreEqual(20, st.SoulOf(0).Hp, "seed " + seed);
                Assert.AreEqual(mine.MaxHp, mine.Hp, "seed " + seed);
            }

            // Own Soul with an effect for enemy units only: it can never act on it, nothing happens
            var state = Act();
            var bad = Put(state, 1, 2, 0, BadBomb);
            Do(state, GameAction.Play(Give(state, 0, CardDatabase.JustActing), bad.Uid));
            Assert.AreEqual("Killed ของ Bad Bomb: ไม่มีเป้าหมาย", LastLog(state));
            Assert.AreEqual(40, state.SoulOf(0).Hp + state.SoulOf(1).Hp);

            // All: every unit the effect can act on, one after the other
            state = Act();
            var all = Put(state, 1, 2, 0, AllBomb);   // Killed: 1 damage to every unit
            var dog = Put(state, 0, 3, 4, CardDatabase.AnnoyingDog);
            var theirs = Put(state, 1, 2, 4, CardDatabase.AnnoyingDog);
            state.Events.Clear();
            Do(state, GameAction.Play(Give(state, 0, CardDatabase.JustActing), all.Uid));
            Assert.AreEqual(19, state.SoulOf(0).Hp);
            Assert.AreEqual(19, state.SoulOf(1).Hp);
            Assert.AreEqual(dog.MaxHp - 1, dog.Hp);
            Assert.AreEqual(theirs.MaxHp - 1, theirs.Hp);
            Assert.AreEqual(1, state.Log.Count(l => l.Msg == "Killed ของ All Bomb ทำงาน"), "said once");
            Assert.AreEqual(5, state.Events.Count(e => e.Type == GameEventType.Damage), "the card on the bomb, then the four units that are left");

            // All that ends the game on the way: the units after the Soul are left alone
            state = Act();
            all = Put(state, 1, 2, 0, AllBomb);
            dog = Put(state, 0, 3, 4, CardDatabase.AnnoyingDog);
            state.SoulOf(0).Hp = 1;   // the first unit in line (uid 1)
            Do(state, GameAction.Play(Give(state, 0, CardDatabase.JustActing), all.Uid));
            Assert.AreEqual(1, state.Winner);
            Assert.AreEqual(20, state.SoulOf(1).Hp);
            Assert.AreEqual(dog.MaxHp, dog.Hp);
        }

        // ---------- Famous, Fear ----------
        [Test]
        public void FearAndFamous_AlsoHoldTheUnitThePurpleSoulForbidsToMove()
        {
            var st = Act(soul0: SoulColor.Purple);
            var scared = Put(st, 1, 2, 0, FearDog);
            var plain = Put(st, 1, 2, 1, CardDatabase.AnnoyingDog);
            var mine = Put(st, 0, 3, 1, CardDatabase.AnnoyingDog);
            var myFear = Put(st, 0, 3, 3, FearDog);
            Do(st, GameAction.EndAct());
            int card = st.Players[0].Hand[0].Iid;
            int foeSoul = st.Players[1].SoulUid;

            // Fear: the skill can act on every unit, the player may pick every one but the enemy's unit with Fear
            CollectionAssert.AreEquivalent(st.Units.Keys, GameEngine.DenyTargets(st));
            var valid = GameEngine.ValidDenyTargets(st, 0);
            CollectionAssert.DoesNotContain(valid, scared.Uid);
            CollectionAssert.Contains(valid, myFear.Uid, "Fear holds the other side only");
            Assert.AreEqual(st.Units.Count - 1, valid.Count);
            Assert.IsFalse(GameEngine.DenyNarrowedByFamous(st, 0));
            Refused(st, GameAction.SoulPurple(card, null, scared.Uid), GameEngine.FearTargetReason);
            CollectionAssert.Contains(GameEngine.ValidDenyTargets(st, 1), scared.Uid, "its own side can pick it");

            // Famous: nothing else can be picked
            var star = Put(st, 1, 2, 3, FamousDog);
            CollectionAssert.AreEqual(new[] { star.Uid }, GameEngine.ValidDenyTargets(st, 0));
            Assert.IsTrue(GameEngine.DenyNarrowedByFamous(st, 0));
            Assert.IsFalse(GameEngine.DenyNarrowedByFamous(st, 1), "its own side is not held by it");
            foreach (int uid in new[] { plain.Uid, foeSoul, mine.Uid, st.Players[0].SoulUid })
                Refused(st, GameAction.SoulPurple(card, null, uid), GameEngine.FamousTargetReason);
            Refused(st, GameAction.SoulPurple(card, null, scared.Uid), GameEngine.FearTargetReason);
            Refused(st, GameAction.SoulPurple(card, (4, 0), plain.Uid), GameEngine.FamousTargetReason);   // with a walk as well: nothing happens

            // the Famous unit itself, and the skill does what it always did
            Do(st, GameAction.SoulPurple(card, null, star.Uid));
            Assert.IsTrue(GameEngine.IsRootedForNow(st, star));
            Assert.IsNull(st.Players[0].FindInHand(card));

            // a walk alone picks nothing: allowed whatever stands on the other side
            st = Act(soul0: SoulColor.Purple);
            Put(st, 1, 2, 3, FamousDog);
            Do(st, GameAction.EndAct());
            Do(st, GameAction.SoulPurple(st.Players[0].Hand[0].Iid, (4, 0)));
            Assert.AreEqual((4, 0), (st.SoulOf(0).Row, st.SoulOf(0).Col));
        }

        [Test]
        public void Famous_IsTheOnlyUnitAnEnemyCardEffectCanPick()
        {
            var st = Act();
            var star = Put(st, 1, 2, 0, FamousDog);
            var plain = Put(st, 1, 2, 1, CardDatabase.AnnoyingDog);
            var mine = Put(st, 0, 3, 1, CardDatabase.AnnoyingDog);
            int foeSoul = st.Players[1].SoulUid, mySoul = st.Players[0].SoulUid;
            int ja = Give(st, 0, CardDatabase.JustActing);   // 2 damage to any unit
            Assert.AreEqual(5, GameEngine.LegalTargets(st, 0, CardDatabase.JustActing).Count);
            CollectionAssert.AreEqual(new[] { star.Uid }, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing));
            Assert.IsTrue(GameEngine.TargetsNarrowedByFamous(st, 0, CardDatabase.JustActing));
            foreach (int uid in new[] { plain.Uid, foeSoul, mySoul, mine.Uid })
                Refused(st, GameAction.Play(ja, uid), BadTarget);

            // its own side is not held by it
            Assert.AreEqual(5, GameEngine.ValidTargets(st, 1, CardDatabase.JustActing).Count);
            Assert.IsFalse(GameEngine.TargetsNarrowedByFamous(st, 1, CardDatabase.JustActing));

            // an effect that cannot act on it is not held either: Dog Bone heals one of my own wounded units
            st.SoulOf(0).Hp = 10;
            CollectionAssert.AreEqual(new[] { mySoul }, GameEngine.ValidTargets(st, 0, CardDatabase.DogBone));
            Assert.IsFalse(GameEngine.TargetsNarrowedByFamous(st, 0, CardDatabase.DogBone));

            // the same for the target of a Show off
            CollectionAssert.AreEqual(new[] { star.Uid }, GameEngine.ValidTargets(st, 0, ShowDog));
            Refused(st, GameAction.Summon(Give(st, 0, ShowDog), 3, 3, foeSoul), GameEngine.ShowOffTargetReason);

            // a second Famous unit: either of the two
            var star2 = Put(st, 1, 2, 3, FamousDog);
            CollectionAssert.AreEquivalent(new[] { star.Uid, star2.Uid }, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing));
            Do(st, GameAction.Play(ja, star.Uid));
            Assert.AreEqual(3, star.Hp);

            // an attack picks nothing: my dog in column 1 hits the plain dog ahead of it
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Attack(mine.Uid));
            Assert.AreEqual(4, plain.Hp);

            // once the Famous units are gone, everything can be picked again
            st.Board[star.Row, star.Col] = 0; st.Units.Remove(star.Uid);
            st.Board[star2.Row, star2.Col] = 0; st.Units.Remove(star2.Uid);
            Assert.AreEqual(4, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing).Count);
        }

        [Test]
        public void Fear_CannotBePickedByAnEnemyCardEffect_ButIsStillHit()
        {
            var st = Act(soul0: SoulColor.Yellow);
            var scared = Put(st, 1, 2, 0, FearDog);
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            int ja = Give(st, 0, CardDatabase.JustActing);
            CollectionAssert.Contains(GameEngine.LegalTargets(st, 0, CardDatabase.JustActing), scared.Uid);
            CollectionAssert.DoesNotContain(GameEngine.ValidTargets(st, 0, CardDatabase.JustActing), scared.Uid);
            Assert.AreEqual(3, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing).Count, "the two Souls and my dog");
            Assert.IsFalse(GameEngine.TargetsNarrowedByFamous(st, 0, CardDatabase.JustActing));
            Refused(st, GameAction.Play(ja, scared.Uid), BadTarget);
            CollectionAssert.Contains(GameEngine.ValidTargets(st, 1, CardDatabase.JustActing), scared.Uid, "its own side can pick it");
            CollectionAssert.DoesNotContain(GameEngine.ValidTargets(st, 0, ShowDog), scared.Uid, "nor can a Show off");

            // Fear and Famous on one unit: it cannot be picked, so nothing has to pick it
            var both = Put(st, 1, 2, 4, ShyStar);
            var valid = GameEngine.ValidTargets(st, 0, CardDatabase.JustActing);
            CollectionAssert.DoesNotContain(valid, both.Uid);
            CollectionAssert.Contains(valid, st.Players[1].SoulUid);

            // an attack and the shot of the yellow Soul pick nothing: both hit it
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Attack(mine.Uid));
            Assert.AreEqual(4, scared.Hp);
            st.Board[scared.Row, scared.Col] = 0; scared.Col = 2; st.Board[scared.Row, scared.Col] = scared.Uid;   // into the lane of my Soul
            Assert.AreSame(scared, GameEngine.SoulShootTarget(st, 0));
            Do(st, GameAction.SoulShoot());
            Assert.AreEqual(4 - SoulDefinition.Get(SoulColor.Yellow).Damage, scared.Hp);
        }

        // ---------- Root, Silence, Stun ----------
        [Test]
        public void RootSilenceStun_AsKeywordsOfACard_HoldForAsLongAsTheUnitLives()
        {
            var st = Act();
            var root = Put(st, 0, 3, 0, RootDog);
            var silent = Put(st, 0, 3, 1, SilentDog);
            var stun = Put(st, 0, 3, 3, StunDog);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            for (int round = 0; round < 2; round++)
            {
                string what = "round " + round + ": ";
                Assert.IsTrue(GameEngine.IsRooted(st, root), what + "Root");
                Assert.IsFalse(GameEngine.IsSilenced(st, root));
                Assert.IsFalse(GameEngine.IsStunned(st, root));
                Assert.IsFalse(GameEngine.IsRootedForNow(st, root), what + "nothing that runs out");
                Assert.AreEqual(0, root.RootedUntil);
                Assert.IsFalse(GameEngine.IsRooted(st, silent));
                Assert.IsTrue(GameEngine.IsSilenced(st, silent), what + "Silence");
                Assert.IsTrue(GameEngine.IsRooted(st, stun) && GameEngine.IsSilenced(st, stun) && GameEngine.IsStunned(st, stun), what + "Stun is both");
                Assert.AreEqual(0, GameEngine.MoveCells(st, root.Uid).Count);
                Assert.AreEqual(0, GameEngine.MoveCells(st, stun.Uid).Count);
                Assert.Greater(GameEngine.MoveCells(st, silent.Uid).Count, 0, what + "Silence does not hold a unit in place");
                Assert.AreEqual(GameEngine.RootedReason, GameEngine.WhyCannotChangePosition(st, root.Uid));
                Assert.IsNull(GameEngine.WhyCannotUseSkill(st, root.Uid));
                Assert.AreEqual(GameEngine.SilencedReason, GameEngine.WhyCannotUseSkill(st, silent.Uid));
                Assert.IsFalse(GameEngine.CanUseSkill(st, stun.Uid));
                if (round == 1) break;
                Do(st, GameAction.EndAct());
                Refused(st, GameAction.Move(root.Uid, 4, 0), "Root Dog " + GameEngine.RootedReason);
                Do(st, GameAction.Attack(root.Uid));   // it still attacks
                Assert.AreEqual(4, foe.Hp);
                Do(st, GameAction.Move(silent.Uid, 4, 1));
                PassOtherTurn(st);   // a whole round later nothing has changed
            }
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.StatusEnd), "a keyword is no state that ends");
        }

        [Test]
        public void RootSilenceStun_AsCardEffects_LastUntilTheEndOfTheNextTurn()
        {
            var st = Act();   // turn 3
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            var foeSoul = st.SoulOf(1);
            var mySoul = st.SoulOf(0);
            int root = Give(st, 0, RootCard), silence = Give(st, 0, SilenceCard), stun = Give(st, 0, StunCard);
            // who can be picked goes by Effect Target: an enemy unit (Root Card), one of my own (Silence Card), any (Stun Card)
            CollectionAssert.AreEquivalent(new[] { foe.Uid, foeSoul.Uid }, GameEngine.ValidTargets(st, 0, RootCard));
            CollectionAssert.AreEquivalent(new[] { mySoul.Uid }, GameEngine.ValidTargets(st, 0, SilenceCard));
            Assert.AreEqual(3, GameEngine.ValidTargets(st, 0, StunCard).Count);
            Assert.IsTrue(GameEngine.NeedsTarget(st, RootCard));
            Refused(st, GameAction.Play(root, mySoul.Uid), BadTarget);
            Refused(st, GameAction.Play(root), BadTarget);

            Do(st, GameAction.Play(root, foe.Uid));
            Assert.AreEqual(4, foe.RootedUntil);
            Assert.AreEqual(0, foe.SilencedUntil);
            Assert.IsTrue(GameEngine.IsRooted(st, foe) && GameEngine.IsRootedForNow(st, foe));
            CollectionAssert.AreEqual(new[] { GameEventType.Rooted }, EventTypes(st));
            Assert.AreEqual("Annoying Dog (Bot) ติด Root จาก Root Card จนจบเทิร์นหน้า", LastLog(st));
            Assert.AreEqual(LogKind.Keyword, st.Log[st.Log.Count - 1].Kind);
            st.Events.Clear();

            Do(st, GameAction.Play(stun, foeSoul.Uid));
            Assert.AreEqual(4, foeSoul.RootedUntil);
            Assert.AreEqual(4, foeSoul.SilencedUntil);
            Assert.IsTrue(GameEngine.IsStunned(st, foeSoul));
            CollectionAssert.AreEqual(new[] { GameEventType.Rooted, GameEventType.Silenced }, EventTypes(st));
            Assert.AreEqual(4, st.Events[1].Until);
            StringAssert.Contains("ติด Stun จาก Stun Card", LastLog(st));

            Do(st, GameAction.Play(silence, mySoul.Uid));
            Assert.IsTrue(GameEngine.IsSilenced(st, mySoul) && !GameEngine.IsRooted(st, mySoul));
            Assert.AreEqual(root, st.Players[0].Actived[st.Players[0].Actived.Count - 3].Iid, "the three cards went to the Actived zone");

            // my Fight phase: my Soul may not use its skill
            Do(st, GameAction.EndAct());
            var info = GameEngine.SoulActionInfo(st, 0);
            Assert.IsFalse(info.CanUse);
            Assert.AreEqual("Soul " + GameEngine.SilencedReason, info.Reason);
            Refused(st, GameAction.SoulSkill(4, 1), "Soul " + GameEngine.SilencedReason);

            // the other side's turn (4): the dog may not move, the Soul neither walks nor uses its skill
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            Refused(st, GameAction.Move(foe.Uid, 2, 1), "Annoying Dog " + GameEngine.RootedReason);
            Assert.AreEqual("Soul " + GameEngine.SilencedReason, GameEngine.SoulActionInfo(st, 1).Reason);
            Refused(st, GameAction.SoulSkill(0, 2), "Soul " + GameEngine.SilencedReason);

            // over at the end of that turn, on every unit
            st.Events.Clear();
            Do(st, GameAction.EndTurn());
            foreach (var u in new[] { foe, foeSoul, mySoul })
            {
                Assert.AreEqual(0, u.RootedUntil + u.SilencedUntil, u.Name);
                Assert.IsFalse(GameEngine.IsRooted(st, u) || GameEngine.IsSilenced(st, u), u.Name);
            }
            var ended = st.Events.Where(e => e.Type == GameEventType.StatusEnd).Select(e => e.Uid + ":" + e.Status).ToList();
            CollectionAssert.AreEquivalent(new[]
            {
                foe.Uid + ":" + UnitStatus.Rooted, foeSoul.Uid + ":" + UnitStatus.Rooted, foeSoul.Uid + ":" + UnitStatus.Silenced, mySoul.Uid + ":" + UnitStatus.Silenced,
            }, ended);

            // GiveStatus by hand: nothing for a unit that is not there or for a keyword that is no state
            Assert.IsFalse(GameEngine.GiveStatus(st, 9999, CardKeyword.Root, "test"));
            Assert.IsFalse(GameEngine.GiveStatus(st, foe.Uid, CardKeyword.Swift, "test"));
            Assert.IsTrue(GameEngine.GiveStatus(st, foe.Uid, CardKeyword.Silence, "test"));
            Assert.AreEqual(st.TurnNumber + 1, foe.SilencedUntil);
        }

        // ---------- Swift ----------
        [Test]
        public void Swift_ActsInTheTurnItIsSummoned_AttackOrMove()
        {
            var st = Act();
            Do(st, GameAction.Summon(Give(st, 0, SwiftDog), 3, 2));               // the other Soul straight ahead
            Do(st, GameAction.Summon(Give(st, 0, SwiftDog), 3, 4));
            Do(st, GameAction.Summon(Give(st, 0, CardDatabase.AnnoyingDog), 3, 0));
            var swift = st.UnitAt(3, 2);
            var mover = st.UnitAt(3, 4);
            var plain = st.UnitAt(3, 0);
            Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);   // something for the plain dog to attack, if it could
            Assert.AreEqual(CardKeyword.Swift, swift.Keywords);
            Assert.IsFalse(GameEngine.CanUnitAct(st, swift), "the Act phase is no time to act");

            Do(st, GameAction.EndAct());
            Assert.IsTrue(GameEngine.CanUnitAct(st, swift));
            Assert.AreEqual("", GameEngine.WhyCannotAct(st, swift));
            Assert.Greater(GameEngine.MoveCells(st, swift.Uid).Count, 0, "it may move as well as attack");
            Assert.IsFalse(GameEngine.CanUnitAct(st, plain));
            Assert.AreEqual(GameEngine.JustSummonedReason, GameEngine.WhyCannotAct(st, plain));
            Refused(st, GameAction.Attack(plain.Uid), GameEngine.JustSummonedReason);
            Refused(st, GameAction.Move(plain.Uid, 4, 0), GameEngine.JustSummonedReason);

            // one attacks
            Do(st, GameAction.Attack(swift.Uid));
            Assert.AreEqual(20 - swift.Atk, st.SoulOf(1).Hp);
            Assert.IsFalse(GameEngine.CanUnitAct(st, swift), "one action a turn, as for every unit");
            Refused(st, GameAction.Move(swift.Uid, 3, 1), GameEngine.WhyCannotAct(st, swift));

            // the other moves, and has then acted too
            Do(st, GameAction.Move(mover.Uid, 4, 4));
            Assert.AreEqual((4, 4), (mover.Row, mover.Col));
            Assert.IsFalse(GameEngine.CanUnitAct(st, mover));
            Refused(st, GameAction.Move(mover.Uid, 3, 4), GameEngine.WhyCannotAct(st, mover));

            // the turn after they are units like any other
            PassOtherTurn(st);
            Do(st, GameAction.EndAct());
            Assert.IsTrue(GameEngine.CanUnitAct(st, swift) && GameEngine.CanUnitAct(st, mover) && GameEngine.CanUnitAct(st, plain));
            Do(st, GameAction.Move(swift.Uid, 3, 1));

            // Swift does not lift Root: a unit with both attacks at once and stays where it is
            var cards = Cards();
            cards[SwiftDog].keywords = CardKeyword.Swift | CardKeyword.Root;
            st = Act(cards);
            Do(st, GameAction.Summon(Give(st, 0, SwiftDog), 3, 2));
            Do(st, GameAction.EndAct());
            swift = st.UnitAt(3, 2);
            Assert.IsTrue(GameEngine.CanUnitAct(st, swift));
            Assert.AreEqual(0, GameEngine.MoveCells(st, swift.Uid).Count);
            Refused(st, GameAction.Move(swift.Uid, 3, 1), "Swift Dog " + GameEngine.RootedReason);
            Do(st, GameAction.Attack(swift.Uid));
        }

        // ---------- Fast ----------
        [Test]
        public void Fast_CardIsUsedInTheFightPhaseAsWell()
        {
            var st = Act();
            var p0 = st.Players[0];
            var cards = st.Cards;
            int fast = Give(st, 0, FastShot), fast2 = Give(st, 0, FastShot), slow = Give(st, 0, CardDatabase.JustActing);
            int pie = Give(st, 0, FastPie), dog = Give(st, 0, FastDog);
            int foeSoul = st.Players[1].SoulUid;

            // Act phase: every card
            Assert.IsTrue(GameEngine.PhaseAllows(st, cards[FastShot]) && GameEngine.PhaseAllows(st, cards[CardDatabase.JustActing]) && GameEngine.PhaseAllows(st, cards[FastDog]));
            Do(st, GameAction.Play(fast, foeSoul));
            Assert.AreEqual(18, st.SoulOf(1).Hp);

            // Fight phase: the cards with Fast
            Do(st, GameAction.EndAct());
            Assert.IsTrue(GameEngine.PhaseAllows(st, cards[FastShot]));
            Assert.IsFalse(GameEngine.PhaseAllows(st, cards[CardDatabase.JustActing]));
            Assert.IsFalse(GameEngine.PhaseAllows(st, cards[FastDog]), "Fast is no keyword of a monster");
            Refused(st, GameAction.Play(slow, foeSoul), GameEngine.ActPhaseOnlyReason);
            Refused(st, GameAction.Summon(dog, 3, 0), SummonInActOnly);
            int d = p0.D;
            Do(st, GameAction.Play(fast2, foeSoul));
            Assert.AreEqual(16, st.SoulOf(1).Hp);
            Assert.AreEqual(d - 1, p0.D, "it costs what it costs");
            Assert.AreEqual(fast2, p0.Actived.Last().Iid);
            st.SoulOf(0).Hp = 4;
            Do(st, GameAction.Play(pie));
            Assert.AreEqual(20, st.SoulOf(0).Hp);

            // an Item with Fast ticked: no keyword of an Item, so it is no card for the Fight phase
            int item = Give(st, 0, ItemTrap);
            Assert.IsFalse(GameEngine.PhaseAllows(st, cards[ItemTrap]));
            Refused(st, GameAction.Play(item), GameEngine.ActPhaseOnlyReason);

            // not in the Draw phase
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(Phase.Draw, st.Phase);
            int theirs = Give(st, 1, FastShot);
            Assert.IsFalse(GameEngine.PhaseAllows(st, cards[FastShot]));
            Refused(st, GameAction.Play(theirs, st.Players[0].SoulUid), GameEngine.ActPhaseOnlyReason);
        }

        // ---------- Trap ----------
        [Test]
        public void Trap_IsPutDownFaceDown_AndTakesEffectWhenTheOpponentsTurnBegins()
        {
            var st = Act();
            var p0 = st.Players[0];
            int trap = Give(st, 0, TrapShot);   // 2 D; Trap: 3 damage to an enemy unit
            Assert.IsFalse(GameEngine.NeedsTarget(st, TrapShot), "a trap is put down without a target");
            int d = p0.D, hand = p0.Hand.Count, actived = p0.Actived.Count, log = st.Log.Count;

            Assert.IsTrue(GameEngine.Announce(st, GameAction.Play(trap)).Ok);
            Assert.AreEqual("Player วางกับดัก 1 ใบ (−2 D)", LastLog(st));
            Assert.IsTrue(GameEngine.Resolve(st).Ok);
            Assert.AreEqual(d - 2, p0.D, "paid when it is put down");
            Assert.AreEqual(hand - 1, p0.Hand.Count);
            Assert.AreEqual(actived, p0.Actived.Count, "not in the Actived zone yet");
            Assert.AreEqual(1, p0.Traps.Count);
            Assert.AreEqual(trap, p0.Traps[0].Iid);
            CollectionAssert.AreEqual(new[] { GameEventType.TrapSet }, EventTypes(st));
            Assert.AreEqual(20, st.SoulOf(1).Hp, "nothing has happened yet");
            for (int i = log; i < st.Log.Count; i++)
                StringAssert.DoesNotContain("Trap Shot", st.Log[i].Msg, "the log does not say which card lies there");

            st.Events.Clear();
            Do(st, GameAction.EndAct());
            Assert.AreEqual(1, p0.Traps.Count, "it waits through my own Fight phase");
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(0, p0.Traps.Count);
            Assert.AreEqual(trap, p0.Actived.Last().Iid, "then it goes to the Actived zone");
            Assert.AreEqual(17, st.SoulOf(1).Hp, "the only unit of the other side: its Soul");
            Assert.AreEqual(1, st.Current);
            Assert.AreEqual(Phase.Draw, st.Phase, "the first thing that happens in the other side's turn");
            var types = EventTypes(st);
            int sprung = types.IndexOf(GameEventType.TrapSprung);
            Assert.GreaterOrEqual(sprung, 0);
            Assert.AreEqual(GameEventType.Damage, types[sprung + 1]);
            Assert.AreEqual(TrapShot, st.Events[sprung].Cid);
            Assert.AreEqual(0, st.Events[sprung].Player);
            Assert.AreEqual(trap, st.Events[sprung].Iid);
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword && l.Msg == "กับดักของ Player ทำงาน: Trap Shot"), "now the log names it");
        }

        [Test]
        public void Trap_WithoutATarget_WithNothingToHit_AndOneThatEndsTheGame()
        {
            var st = Act();
            var p0 = st.Players[0];
            st.SoulOf(0).Hp = 5;
            Do(st, GameAction.Play(Give(st, 0, TrapPie)));    // Trap: my Soul to full HP
            Do(st, GameAction.Play(Give(st, 0, TrapBone)));   // Trap: 1 HP to one of my wounded units
            Assert.AreEqual(2, p0.Traps.Count);
            Assert.AreEqual(5, st.SoulOf(0).Hp);
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.AreEqual(20, st.SoulOf(0).Hp, "the oldest trap first: the Soul is healed");
            // one event turns up one trap (TRAPS.md part 2, for every trap): the other waits for the next turn start
            Assert.AreEqual(1, st.Events.Count(e => e.Type == GameEventType.TrapSprung));
            Assert.AreEqual(1, p0.Traps.Count);
            Assert.AreEqual(TrapBone, p0.Traps[0].Cid);
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());   // the other side's turn
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());   // mine: it waits
            Assert.AreEqual(0, p0.Traps.Count);
            Assert.IsTrue(st.Log.Any(l => l.Msg == "กับดักของ Player เปิดออก: Trap Bone (ไม่มีเป้าหมาย)"), "nobody was wounded any more");
            Assert.AreEqual(TrapBone, p0.Actived.Last().Cid, "a trap that finds nothing goes to the Actived zone too");

            // the other side puts down two that do 3 each; my Soul has 3 HP left: the first ends the game
            Do(st, GameAction.Draw(DrawSource.Deck));
            st.SoulOf(0).Hp = 3;
            Do(st, GameAction.Play(Give(st, 1, TrapShot)));
            Do(st, GameAction.Play(Give(st, 1, TrapShot)));
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.AreEqual(1, st.Winner);
            Assert.AreEqual(Phase.Over, st.Phase);
            Assert.AreEqual(1, st.Players[1].Traps.Count, "the game is over: the second trap stays where it lies");
        }

        [Test]
        public void Trap_GoesDownInTheFightPhaseOnlyWithFast()
        {
            var st = Act();
            int plain = Give(st, 0, TrapShot), quick = Give(st, 0, FastTrap);
            Do(st, GameAction.EndAct());
            Refused(st, GameAction.Play(plain), GameEngine.ActPhaseOnlyReason);
            Do(st, GameAction.Play(quick));
            Assert.AreEqual(1, st.Players[0].Traps.Count);
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(19, st.SoulOf(1).Hp);
        }

        [Test]
        public void Trap_ThatWaitsForASummon_ActsOnTheUnitThatCame_AndWaitsForAsLongAsItTakes()
        {
            var st = Act();   // turn 3, mine
            var p0 = st.Players[0];
            int trap = Give(st, 0, SummonTrap);   // Trap, Summon, Trigger Unit: 3 damage to an enemy unit
            Do(st, GameAction.Play(trap));
            Do(st, GameAction.Summon(Give(st, 0, CardDatabase.AnnoyingDog), 3, 0));
            Assert.AreEqual(1, p0.Traps.Count, "my own summon is nothing it waits for");

            // the other side's turn passes without a summon: the trap stays face down
            PassOtherTurn(st);   // turn 5, mine again
            Assert.AreEqual(1, p0.Traps.Count, "the turn began and ended: this trap waits for a summon");
            Assert.AreEqual(20, st.SoulOf(1).Hp);
            Assert.IsFalse(st.Log.Any(l => l.Msg.StartsWith("กับดักของ")));

            // the turn after: the other side summons, and the unit that came takes the 3
            ToOtherAct(st);
            st.Events.Clear();
            Do(st, GameAction.Summon(Give(st, 1, CardDatabase.AnnoyingDog), 2, 4));
            var dog = st.UnitAt(2, 4);
            Assert.AreEqual(dog.MaxHp - 3, dog.Hp);
            Assert.AreEqual(20, st.SoulOf(1).Hp, "not its Soul");
            Assert.AreEqual(0, p0.Traps.Count);
            Assert.AreEqual(trap, p0.Actived.Last().Iid);
            CollectionAssert.AreEqual(new[] { GameEventType.Summon, GameEventType.TrapSprung, GameEventType.Damage }, EventTypes(st));
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword && l.Msg == "กับดักของ Player ทำงาน: Summon Trap"));

            // once: the next summon is safe
            Do(st, GameAction.Summon(Give(st, 1, CardDatabase.AnnoyingDog), 2, 3));
            Assert.AreEqual(5, st.UnitAt(2, 3).Hp);

            // it comes after the Show off of the unit that was summoned, and can kill what came
            st = Act();
            Do(st, GameAction.Play(Give(st, 0, SummonTrap)));
            ToOtherAct(st);
            var cards = st.Cards;
            cards[ShowDog].hp = 3;
            st.Events.Clear();
            Do(st, GameAction.Summon(Give(st, 1, ShowDog), 2, 0, st.Players[0].SoulUid));   // Show off: 2 damage to my Soul
            Assert.AreEqual(18, st.SoulOf(0).Hp, "its Show off happened");
            Assert.IsNull(st.UnitAt(2, 0), "then the trap killed it");
            Assert.AreEqual(ShowDog, st.Players[1].Killed.Last().Cid);
            var types = EventTypes(st);
            Assert.Less(types.IndexOf(GameEventType.KeywordTrigger), types.IndexOf(GameEventType.TrapSprung));
        }

        [Test]
        public void Trap_ThatWaitsForAnAttack_ComesBeforeTheDamage()
        {
            // the attacker dies in the trap: its attack does not happen
            var st = Act();
            var p0 = st.Players[0];
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            var weak = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            weak.Hp = 3;
            Do(st, GameAction.Play(Give(st, 0, AttackTrap)));   // Trap, Attack, Trigger Unit: 3 damage to an enemy unit
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Attack(mine.Uid));
            Assert.AreEqual(1, p0.Traps.Count, "my own attack is nothing it waits for");
            ToOtherFight(st);
            Assert.AreEqual(1, p0.Traps.Count);
            st.Events.Clear();
            int hp = mine.Hp;
            var res = GameEngine.Apply(st, GameAction.Attack(weak.Uid));
            Assert.IsTrue(res.Ok, res.Reason);
            Assert.IsNull(st.GetUnit(weak.Uid));
            Assert.AreEqual(hp, mine.Hp, "the attack never landed");
            Assert.AreEqual("การโจมตีของ Annoying Dog ไม่เกิดขึ้น", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.Attack, GameEventType.TrapSprung, GameEventType.Damage, GameEventType.Kill, GameEventType.Gold }, EventTypes(st));   // the trap's player gets the G
            Assert.AreEqual(0, p0.Traps.Count);

            // the attacker lives through it: hit first, then its attack lands
            st = Act();
            mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            var strong = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Do(st, GameAction.Play(Give(st, 0, AttackTrap)));
            ToOtherFight(st);
            st.Events.Clear();
            Do(st, GameAction.Attack(strong.Uid));
            Assert.AreEqual(strong.MaxHp - 3, strong.Hp);
            Assert.AreEqual(mine.MaxHp - strong.Atk, mine.Hp);
            CollectionAssert.AreEqual(new[] { GameEventType.Attack, GameEventType.TrapSprung, GameEventType.Damage, GameEventType.Damage }, EventTypes(st));
            Assert.IsTrue(strong.Acted);

            // a trap that takes what was attacked away: the attack does not happen either
            st = Act();
            mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            mine.Hp = 1;
            strong = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            var cards = st.Cards;
            cards[AttackTrap].effectTarget = EffectTarget.Any; cards[AttackTrap].effectAmount = 1; cards[AttackTrap].autoTarget = AutoTarget.All;
            Do(st, GameAction.Play(Give(st, 0, AttackTrap)));
            ToOtherFight(st);
            Do(st, GameAction.Attack(strong.Uid));
            Assert.IsNull(st.GetUnit(mine.Uid), "my own trap killed my dog");
            Assert.AreEqual(strong.MaxHp - 1, strong.Hp);
            Assert.AreEqual(19, st.SoulOf(0).Hp, "1 from the trap; the attack did not go on to what stands behind");
            Assert.AreEqual("การโจมตีของ Annoying Dog ไม่เกิดขึ้น", LastLog(st));
        }

        [Test]
        public void Trap_ThatWaitsForAMove_ACard_OrASoulSkill()
        {
            // a move: the unit that moved is forbidden to move, where it stands now
            var st = Act();
            var p0 = st.Players[0];
            var runner = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Do(st, GameAction.Play(Give(st, 0, MoveTrap)));   // Trap, Move, Trigger Unit: Root on an enemy unit
            ToOtherFight(st);
            st.Events.Clear();
            Do(st, GameAction.Move(runner.Uid, 2, 1));
            Assert.AreEqual((2, 1), (runner.Row, runner.Col), "it has moved");
            Assert.IsTrue(GameEngine.IsRootedForNow(st, runner));
            Assert.AreEqual(0, p0.Traps.Count);
            CollectionAssert.AreEqual(new[] { GameEventType.Move, GameEventType.TrapSprung, GameEventType.Rooted }, EventTypes(st));

            // a card: the Soul of the player who used it. An Item counts, and so does a trap that is put down
            foreach (float used in new[] { CardDatabase.JustActing, CardDatabase.Pie, TrapShot })
            {
                // items played from the hand (the item shop off); an item of the bag: ItemMenuTests
                st = Act(rules: new Rules { ItemShop = false });
                p0 = st.Players[0];
                Do(st, GameAction.Play(Give(st, 0, PlayTrap)));   // Trap, PlayCard, Trigger Unit: 3 damage to an enemy unit
                Do(st, GameAction.Play(Give(st, 0, CardDatabase.Pie)));
                Assert.AreEqual(1, p0.Traps.Count, "my own card is nothing it waits for");
                ToOtherAct(st);
                Assert.AreEqual(1, p0.Traps.Count);
                int target = used == CardDatabase.JustActing ? st.Players[0].SoulUid : GameAction.NoTarget;
                Do(st, GameAction.Play(Give(st, 1, used), target));
                string what = st.Cards[used].cardName;
                Assert.AreEqual(0, p0.Traps.Count, what);
                Assert.AreEqual(17, st.SoulOf(1).Hp, what + ": the Soul of the player who used it");
                if (used == CardDatabase.JustActing) Assert.AreEqual(18, st.SoulOf(0).Hp, "the card had its effect first");
                if (used == TrapShot) Assert.AreEqual(1, st.Players[1].Traps.Count, "their trap lies there");
            }

            // a Soul skill: that Soul
            st = Act();
            p0 = st.Players[0];
            Do(st, GameAction.Play(Give(st, 0, SkillTrap)));   // Trap, SoulSkill, Trigger Unit: 3 damage to an enemy unit
            Do(st, GameAction.EndAct());
            Do(st, GameAction.SoulSkill(4, 1));
            Assert.AreEqual(1, p0.Traps.Count, "my own Soul's skill is nothing it waits for");
            ToOtherFight(st);
            var soul = st.SoulOf(1);
            st.Events.Clear();
            Do(st, GameAction.SoulSkill(0, 2));   // the red Soul walks
            Assert.AreEqual((0, 2), (soul.Row, soul.Col));
            Assert.AreEqual(17, soul.Hp);
            Assert.AreEqual(0, p0.Traps.Count);
            CollectionAssert.AreEqual(new[] { GameEventType.Move, GameEventType.TrapSprung, GameEventType.Damage }, EventTypes(st));
            // a skill that is refused springs nothing
            st = Act();
            Do(st, GameAction.Play(Give(st, 0, SkillTrap)));
            ToOtherFight(st);
            Refused(st, GameAction.SoulSkill(5, 4), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");
            Assert.AreEqual(1, st.Players[0].Traps.Count);
        }

        [Test]
        public void Traps_OnlyTheOnesThatWaitForWhatHappened_TakeEffect_AndTheirAutoTargetSaysOnWhom()
        {
            // three traps: one for the turn start, one for a summon, one for an attack
            var st = Act();
            var p0 = st.Players[0];
            int summon = Give(st, 0, SummonTrap), start = Give(st, 0, SoulTrap), attack = Give(st, 0, AttackTrap);
            var foe = Put(st, 1, 2, 2, CardDatabase.AnnoyingDog);   // in the lane of my Soul
            Do(st, GameAction.Play(summon)); Do(st, GameAction.Play(start)); Do(st, GameAction.Play(attack));
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            CollectionAssert.AreEqual(new[] { summon, attack }, p0.Traps.Select(t => t.Iid).ToArray(), "the turn began: only the one that waits for it is gone");
            Assert.AreEqual(18, st.SoulOf(1).Hp, "Soul Trap, Enemy Soul: the Soul, not the dog beside it");
            Assert.AreEqual(foe.MaxHp, foe.Hp);
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            Do(st, GameAction.Attack(foe.Uid));   // the dog attacks my Soul
            CollectionAssert.AreEqual(new[] { summon }, p0.Traps.Select(t => t.Iid).ToArray());
            Assert.AreEqual(foe.MaxHp - 3, foe.Hp);
            Assert.AreEqual(20 - foe.Atk, st.SoulOf(0).Hp);

            // Enemy Soul, whatever the seed
            for (uint seed = 1; seed <= 6; seed++)
            {
                st = Act(seed: seed);
                foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
                Do(st, GameAction.Play(Give(st, 0, SoulTrap)));
                Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
                Assert.AreEqual(18, st.SoulOf(1).Hp, "seed " + seed);
                Assert.AreEqual(foe.MaxHp, foe.Hp, "seed " + seed);
            }

            // All: every enemy unit
            st = Act();
            foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            var foe2 = Put(st, 1, 2, 4, CardDatabase.AnnoyingDog);
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            Do(st, GameAction.Play(Give(st, 0, AllTrap)));   // Trap, All: 1 damage to an enemy unit
            Do(st, GameAction.EndAct());
            st.Events.Clear();
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(19, st.SoulOf(1).Hp);
            Assert.AreEqual(foe.MaxHp - 1, foe.Hp);
            Assert.AreEqual(foe2.MaxHp - 1, foe2.Hp);
            Assert.AreEqual(mine.MaxHp, mine.Hp);
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            Assert.AreEqual(1, st.Events.Count(e => e.Type == GameEventType.TrapSprung));
            Assert.AreEqual(3, st.Events.Count(e => e.Type == GameEventType.Damage));

            // Trigger Unit at the turn start: the Soul of the player whose turn begins
            st = Act();
            var cards = st.Cards;
            cards[SoulTrap].autoTarget = AutoTarget.TriggerUnit;
            Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Do(st, GameAction.Play(Give(st, 0, SoulTrap)));
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.AreEqual(18, st.SoulOf(1).Hp);

            // an Item with Trap ticked is no trap: it is used, and takes effect, at once. From the item
            // menu (the bag, the default), and from the hand (the item shop off)
            foreach (bool menu in new[] { true, false })
            {
                st = Act(rules: new Rules { ItemShop = menu });
                st.SoulOf(0).Hp = 5;
                Do(st, menu ? GameAction.UseItem(GiveItem(st, 0, ItemTrap)) : GameAction.Play(Give(st, 0, ItemTrap)));
                Assert.AreEqual(20, st.SoulOf(0).Hp);
                Assert.AreEqual(0, st.Players[0].Traps.Count);
                Assert.AreEqual(ItemTrap, st.Players[0].Actived.Last().Cid);
            }
        }

        // ---------- the bot ----------
        private static GameAction BotStep(GameState st) => new BotPlayer(1).Step(st);

        [Test]
        public void Bot_AimsOnlyAtWhatFearAndFamousLetItPick()
        {
            // a dog in the lane of its Soul that Just Acting kills: it does
            var st = Act();
            st.Players[0].Hand.Clear();
            int ja = Give(st, 0, CardDatabase.JustActing);
            var threat = Put(st, 1, 2, 2, CardDatabase.AnnoyingDog);
            threat.Hp = 2;
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Play, a.Type);
            Assert.AreEqual(threat.Uid, a.Target);

            // the same dog with Fear: the bot may not pick it, the shot goes to the enemy Soul
            st = Act();
            st.Players[0].Hand.Clear();
            ja = Give(st, 0, CardDatabase.JustActing);
            threat = Put(st, 1, 2, 2, FearDog);
            threat.Hp = 2;
            a = BotStep(st);
            Assert.AreEqual(ja, a.Iid);
            Assert.AreEqual(st.Players[1].SoulUid, a.Target);
            Do(st, a);

            // a Famous dog out of the lane of the bot's Soul: nothing else may be picked, and it is
            // not worth the card (CARDS.md part 7): Just Acting stays in the hand
            st = Act();
            st.Players[0].Hand.Clear();
            ja = Give(st, 0, CardDatabase.JustActing);
            var star = Put(st, 1, 2, 0, FamousDog);
            a = BotStep(st);
            Assert.AreEqual(ActionType.EndAct, a.Type, "what Famous leaves to pick is not worth the card");

            // the same dog in the lane of the bot's Soul: that is what it hits
            st = Act();
            st.Players[0].Hand.Clear();
            ja = Give(st, 0, CardDatabase.JustActing);
            star = Put(st, 1, 2, 2, FamousDog);
            a = BotStep(st);
            Assert.AreEqual(ja, a.Iid);
            Assert.AreEqual(star.Uid, a.Target);
            Do(st, a);
            Assert.AreEqual(3, star.Hp);
        }

        [Test]
        public void Bot_PutsDownItsTraps_AndNamesATargetForAShowOff()
        {
            var st = Act();
            var p0 = st.Players[0];
            p0.Hand.Clear();
            int trap = Give(st, 0, TrapShot);
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Play, a.Type);
            Assert.AreEqual(trap, a.Iid);
            Assert.AreEqual(GameAction.NoTarget, a.Target);
            Do(st, a);
            Assert.AreEqual(1, p0.Traps.Count);

            // Show off, 2 damage: the monster it kills
            Give(st, 0, ShowDog);
            var weak = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            weak.Hp = 2;
            a = BotStep(st);
            Assert.AreEqual(ActionType.Summon, a.Type);
            Assert.AreEqual(weak.Uid, a.Target);
            Do(st, a);
            Assert.IsNull(st.GetUnit(weak.Uid));

            // nothing it kills: the enemy Soul
            Give(st, 0, ShowDog);
            a = BotStep(st);
            Assert.AreEqual(ActionType.Summon, a.Type);
            Assert.AreEqual(st.Players[1].SoulUid, a.Target);
            Do(st, a);
            Assert.AreEqual(18, st.SoulOf(1).Hp);

            // a Show off that heals, nobody wounded: summoned without a target
            Give(st, 0, HealDog);
            a = BotStep(st);
            Assert.AreEqual(ActionType.Summon, a.Type);
            Assert.AreEqual(GameAction.NoTarget, a.Target);
            Do(st, a);
        }

        [Test]
        public void Bot_ActsWithASwiftUnitItJustSummoned()
        {
            // a target ahead: it attacks at once
            var st = Act();
            st.Players[0].Hand.Clear();
            Do(st, GameAction.Summon(Give(st, 0, SwiftDog), 3, 2));
            var swift = st.UnitAt(3, 2);
            var actions = BotTurn(st);
            Assert.IsTrue(actions.Any(a => a.Type == ActionType.Attack && a.Uid == swift.Uid), "it attacks in its first turn");
            Assert.AreEqual(18, st.SoulOf(1).Hp);

            // nothing ahead and no better cell in reach: it stays
            st = Act();
            st.Players[0].Hand.Clear();
            Do(st, GameAction.Summon(Give(st, 0, SwiftDog), 3, 0));
            swift = st.UnitAt(3, 0);
            actions = BotTurn(st);
            Assert.IsFalse(actions.Any(a => a.Type == ActionType.Move || a.Type == ActionType.Attack), "nothing worth doing");
            Assert.AreEqual((3, 0), (swift.Row, swift.Col));

            // nothing ahead, the lane of the enemy Soul one step away: it moves there in its first turn
            st = Act();
            st.Players[0].Hand.Clear();
            Do(st, GameAction.Summon(Give(st, 0, SwiftDog), 3, 1));
            swift = st.UnitAt(3, 1);
            actions = BotTurn(st);
            Assert.IsTrue(actions.Any(a => a.Type == ActionType.Move && a.Uid == swift.Uid), "it moves in the turn it came in");
            Assert.AreEqual(st.SoulOf(1).Col, swift.Col, "into the lane of the enemy Soul");
        }

        [Test]
        public void Bot_PurpleSoul_PinsOnlyWhatFearAndFamousLetItPick()
        {
            // a dog of its own that hits the red enemy Soul: it keeps that Soul where it stands
            var st = Act(soul0: SoulColor.Purple);
            Put(st, 0, 3, 2, CardDatabase.AnnoyingDog);
            int enemySoul = st.Players[1].SoulUid;
            Do(st, GameAction.EndAct());
            var actions = BotTurn(st);
            var skill = actions.FirstOrDefault(a => a.Type == ActionType.SoulSkill);
            Assert.IsNotNull(skill, "the purple Soul uses its skill");
            Assert.AreEqual(enemySoul, skill.DenyUid);

            // the same with a Famous unit on the other side: the Soul may not be picked, so the skill is not used on it
            st = Act(soul0: SoulColor.Purple);
            Put(st, 0, 3, 2, CardDatabase.AnnoyingDog);
            Put(st, 1, 2, 0, FamousDog);
            Do(st, GameAction.EndAct());
            actions = BotTurn(st);   // every action it takes is accepted
            Assert.IsFalse(actions.Any(a => a.Type == ActionType.SoulSkill && a.DenyUid != 0), "nothing it may pick is worth the card");
        }

        /// <summary>The bot plays the rest of the current turn; every action has to be accepted. The actions, without the one that ends the turn.</summary>
        private static List<GameAction> BotTurn(GameState st)
        {
            var bot = new BotPlayer(1);
            var actions = new List<GameAction>();
            int player = st.Current;
            for (int i = 0; i < 60 && st.Current == player && !st.Winner.HasValue; i++)
            {
                var a = bot.Step(st);
                Do(st, a);
                if (a.Type != ActionType.EndTurn) actions.Add(a);
            }
            Assert.AreNotEqual(player, st.Current, "the bot ended its turn");
            return actions;
        }

        // ---------- the Inspector ----------
        [Test]
        public void CardInspector_TicksOneKeywordAndLeavesTheOthers()
        {
            var a = CardDefinition.Create(900f, CardType.Monster, "A", "");
            var b = CardDefinition.Create(901f, CardType.Monster, "B", "");
            try
            {
                a.keywords = CardKeyword.Swift;
                b.keywords = CardKeyword.Fear | CardKeyword.Root;
                var both = new Object[] { a, b };
                CardDefinitionEditor.SetKeyword(both, CardKeyword.Root, true);
                Assert.AreEqual(CardKeyword.Swift | CardKeyword.Root, a.keywords);
                Assert.AreEqual(CardKeyword.Fear | CardKeyword.Root, b.keywords);
                CardDefinitionEditor.SetKeyword(both, CardKeyword.Swift | CardKeyword.Fear, false);
                Assert.AreEqual(CardKeyword.Root, a.keywords);
                Assert.AreEqual(CardKeyword.Root, b.keywords);
                CardDefinitionEditor.SetKeyword(new Object[] { a }, CardKeyword.Root, false);
                Assert.AreEqual(CardKeyword.None, a.keywords);
                Assert.AreEqual(CardKeyword.Root, b.keywords);
                CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "keywords");
                CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "trapCondition");
                CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "autoTarget");
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void CardInspector_KnowsWhenAnAutoTargetCanNeverWork()
        {
            // Random, Trigger Unit and All are found among the units the effect can act on: always possible
            foreach (EffectKind kind in System.Enum.GetValues(typeof(EffectKind)))
                foreach (EffectTarget target in System.Enum.GetValues(typeof(EffectTarget)))
                    foreach (var auto in new[] { AutoTarget.Random, AutoTarget.TriggerUnit, AutoTarget.All })
                        Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(kind, target, auto), kind + " " + target + " " + auto);
            // the Soul of the other side: damage always, a state unless it is for the owner's units, never a heal
            Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Damage, EffectTarget.Enemy, AutoTarget.EnemySoul));
            Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Damage, EffectTarget.Any, AutoTarget.EnemySoul));
            Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Stun, EffectTarget.Enemy, AutoTarget.EnemySoul));
            Assert.IsFalse(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Root, EffectTarget.Ally, AutoTarget.EnemySoul));
            Assert.IsFalse(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Heal, EffectTarget.Ally, AutoTarget.EnemySoul));
            // the owner's own Soul: a heal, damage only when any unit can be hit, a state when it is for any unit or the owner's
            Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Heal, EffectTarget.Ally, AutoTarget.OwnSoul));
            Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Damage, EffectTarget.Any, AutoTarget.OwnSoul));
            Assert.IsFalse(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Damage, EffectTarget.Enemy, AutoTarget.OwnSoul));
            Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Silence, EffectTarget.Ally, AutoTarget.OwnSoul));
            Assert.IsFalse(CardDefinitionEditor.AutoTargetCanWork(EffectKind.Silence, EffectTarget.Enemy, AutoTarget.OwnSoul));

            // what the engine does agrees: Bad Bomb (damage to an enemy unit, Auto Target Own Soul) never finds its target
            var cards = Cards();
            var bad = cards[BadBomb];
            Assert.IsFalse(CardDefinitionEditor.AutoTargetCanWork(bad.effectKind, bad.effectTarget, bad.autoTarget));
            var self = cards[SelfBomb];
            Assert.IsTrue(CardDefinitionEditor.AutoTargetCanWork(self.effectKind, self.effectTarget, self.autoTarget));
        }

        // ---------- bot against bot ----------
        public const int GamesPerSet = 8;

        private static void Effect(CardDefinition card, CardKeyword keywords, EffectKind kind = EffectKind.None, int amount = 0, EffectTarget target = EffectTarget.None,
            TrapCondition when = TrapCondition.TurnStart, AutoTarget auto = AutoTarget.Random)
        {
            card.keywords = keywords; card.trapCondition = when; card.autoTarget = auto;
            if (kind == EffectKind.None) return;   // keeps the effect the starter card has
            card.effectKind = kind; card.effectAmount = amount; card.effectTarget = target;
        }

        /// <summary>
        /// The starter cards with keywords on them, in seven mixes that between them use all ten
        /// keywords, the three new effects, every trap condition and every Auto Target. Just Acting
        /// is the one Action of the starter set, so it is the trap; the Items keep Fast and Trap
        /// ticked in some mixes, which has to change nothing.
        /// </summary>
        private static Dictionary<string, CardDatabase> KeywordSets()
        {
            var sets = new Dictionary<string, CardDatabase>();

            var db = CardDatabase.CreateDefault();
            Effect(db[CardDatabase.AnnoyingDog], CardKeyword.ShowOff | CardKeyword.Swift, EffectKind.Damage, 1, EffectTarget.Enemy);
            Effect(db[CardDatabase.JustActing], CardKeyword.Trap);
            Effect(db[CardDatabase.Pie], CardKeyword.Fast);
            Effect(db[CardDatabase.BiggerAnnoyingDog], CardKeyword.Killed | CardKeyword.Famous, EffectKind.Stun, 0, EffectTarget.Enemy);
            sets["show off, swift, trap at the turn start"] = db;

            db = CardDatabase.CreateDefault();
            Effect(db[CardDatabase.AnnoyingDog], CardKeyword.Killed | CardKeyword.Fear, EffectKind.Damage, 1, EffectTarget.Any, auto: AutoTarget.TriggerUnit);
            Effect(db[CardDatabase.JustActing], CardKeyword.Fast);
            Effect(db[CardDatabase.DogBone], CardKeyword.Trap);
            Effect(db[CardDatabase.BiggerAnnoyingDog], CardKeyword.ShowOff | CardKeyword.Silence, EffectKind.Damage, 3, EffectTarget.Any);
            sets["killed on its killer, fear, fast"] = db;

            db = CardDatabase.CreateDefault();
            Effect(db[CardDatabase.AnnoyingDog], CardKeyword.Root | CardKeyword.Famous);
            Effect(db[CardDatabase.JustActing], CardKeyword.Trap | CardKeyword.Fast, when: TrapCondition.Attack, auto: AutoTarget.TriggerUnit);
            Effect(db[CardDatabase.Pie], CardKeyword.Trap);
            Effect(db[CardDatabase.BiggerAnnoyingDog], CardKeyword.Stun | CardKeyword.ShowOff, EffectKind.Root, 0, EffectTarget.Enemy);
            sets["root, famous, stun, trap on an attack"] = db;

            db = CardDatabase.CreateDefault();
            Effect(db[CardDatabase.AnnoyingDog], CardKeyword.Silence | CardKeyword.Killed | CardKeyword.ShowOff, EffectKind.Silence, 0, EffectTarget.Enemy, auto: AutoTarget.EnemySoul);
            Effect(db[CardDatabase.JustActing], CardKeyword.Trap, EffectKind.Stun, 0, EffectTarget.Enemy, when: TrapCondition.Move, auto: AutoTarget.TriggerUnit);
            Effect(db[CardDatabase.DogBone], CardKeyword.Fast | CardKeyword.Trap);
            Effect(db[CardDatabase.BiggerAnnoyingDog], CardKeyword.Swift | CardKeyword.Fear | CardKeyword.Killed, EffectKind.HealFull, 0, EffectTarget.OwnSoul);
            sets["silence and stun effects, trap on a move"] = db;

            db = CardDatabase.CreateDefault();
            Effect(db[CardDatabase.AnnoyingDog], CardKeyword.Killed | CardKeyword.Swift, EffectKind.Damage, 1, EffectTarget.Any, auto: AutoTarget.All);
            Effect(db[CardDatabase.JustActing], CardKeyword.Trap, when: TrapCondition.Summon, auto: AutoTarget.TriggerUnit);
            Effect(db[CardDatabase.BiggerAnnoyingDog], CardKeyword.Killed, EffectKind.Damage, 2, EffectTarget.Any, auto: AutoTarget.OwnSoul);
            sets["killed on every unit, trap on a summon"] = db;

            db = CardDatabase.CreateDefault();
            Effect(db[CardDatabase.AnnoyingDog], CardKeyword.Famous | CardKeyword.Swift);
            Effect(db[CardDatabase.JustActing], CardKeyword.Trap, when: TrapCondition.SoulSkill, auto: AutoTarget.EnemySoul);
            Effect(db[CardDatabase.BiggerAnnoyingDog], CardKeyword.ShowOff | CardKeyword.Fear, EffectKind.Damage, 2, EffectTarget.Enemy);
            sets["famous, trap on a soul skill"] = db;

            db = CardDatabase.CreateDefault();
            Effect(db[CardDatabase.AnnoyingDog], CardKeyword.ShowOff, EffectKind.Root, 0, EffectTarget.Enemy);
            Effect(db[CardDatabase.JustActing], CardKeyword.Trap, when: TrapCondition.PlayCard, auto: AutoTarget.All);
            sets["trap on a card, on every unit"] = db;

            return sets;
        }

        [Test]
        public void BotAgainstBot_OnCardsWithKeywords_HoldsAllInvariants()
        {
            var soulPairs = new[]
            {
                new[] { SoulColor.Red, SoulColor.Red }, new[] { SoulColor.Yellow, SoulColor.Purple }, new[] { SoulColor.Green, SoulColor.Cyan },
            };
            int games = 0;
            foreach (var set in KeywordSets())
            {
                int keywordLines = 0;
                foreach (var souls in soulPairs)
                {
                    string what = set.Key + ", " + souls[0] + " vs " + souls[1];
                    var stats = new SimulationStats();
                    for (int g = 0; g < GamesPerSet; g++)
                    {
                        var st = BotVsBotSimulation.PlayGame(BotVsBotTests.FirstSeed + (uint)g, stats, cards: set.Value, souls: souls);
                        keywordLines += st.Log.Count(l => l.Kind == LogKind.Keyword);
                    }
                    foreach (var line in stats.ErrorLines) TestContext.WriteLine(what + ": " + line);
                    Assert.AreEqual(GamesPerSet, stats.Games, what);
                    Assert.AreEqual(0, stats.ActionErrors, what + ": the bot must never produce an action the engine rejects");
                    TestContext.WriteLine(what + ": " + stats.Wins[0] + "-" + stats.Wins[1] + "-" + stats.NoWinner + ", avg turns " + stats.AvgTurns.ToString("F1"));
                    games += stats.Games;
                }
                Assert.Greater(keywordLines, 0, set.Key + ": the keywords did something in these games");
            }
            Assert.AreEqual(7 * soulPairs.Length * GamesPerSet, games);
        }

        [Test]
        public void KeywordsACardOfThatTypeCannotHave_ChangeNothing()
        {
            // the same seeds on the starter cards and on cards whose only keywords are ones their type cannot have
            var ignored = CardDatabase.CreateDefault();
            ignored[CardDatabase.AnnoyingDog].keywords = CardKeyword.Fast | CardKeyword.Trap;
            ignored[CardDatabase.JustActing].keywords = CardKeyword.Swift | CardKeyword.Famous | CardKeyword.Fear | CardKeyword.Root;
            ignored[CardDatabase.StrangeForest].keywords = KeywordDefinition.Known;
            // Fast and Trap are keywords of an Action: on the two Items they are not read
            ignored[CardDatabase.Pie].keywords = CardKeyword.Fast | CardKeyword.Trap;
            ignored[CardDatabase.DogBone].keywords = CardKeyword.Fast | CardKeyword.Trap;
            // what a card says for a keyword it does not have is not read either
            foreach (var card in ignored.All) { card.trapCondition = TrapCondition.Attack; card.autoTarget = AutoTarget.All; }
            for (uint seed = BotVsBotTests.FirstSeed; seed < BotVsBotTests.FirstSeed + 6; seed++)
            {
                var plain = BotVsBotSimulation.PlayGame(seed);
                var same = BotVsBotSimulation.PlayGame(seed, cards: ignored);
                Assert.AreEqual(plain.TurnNumber, same.TurnNumber, "seed " + seed);
                Assert.AreEqual(plain.Winner, same.Winner, "seed " + seed);
                CollectionAssert.AreEqual(plain.Log.Select(l => l.Msg).ToList(), same.Log.Select(l => l.Msg).ToList(), "seed " + seed + ": line for line");
                Assert.IsFalse(plain.Log.Any(l => l.Kind == LogKind.Keyword), "seed " + seed);
            }
        }
    }
}
