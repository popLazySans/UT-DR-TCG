// TorielTests.cs — the Boss card Toriel, as its owner wrote it (2026-12-20):
//   เงื่อนไข: ยูนิตได้รับความเสียหายหรือฟื้นฟูครบ 5 ครั้ง · D 3 · ATK 1 · HP 6
//   เมื่อโจมตี จะทำโจมตียูนิตทั้งหมดบนสนาม(รวมถึงฝั่งเดียวกันด้วย) แต่จะไม่ทำความเสียหาย Soul ของทั้งสองฝ่าย
// (the card has a space before the bracket, so the line can break there)
// The condition is a Requirement Kind of its own (Damage Or Heal Count): every time a unit on
// the board — a monster, a boss or a Soul, of either player — loses HP to damage or gets HP
// back, the game counts one; a hit or a heal that changes no HP is not counted. The attack is an
// entry of the card's effect list (Attack All): every other monster and boss on the board takes
// its ATK, no Soul does, and it needs nothing in the line ahead of it.
// The starter decks do not hold the card, so the games that are pinned line for line elsewhere
// stay as they are.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;
using UTCG.EditorTools;

namespace UTCG.Tests.EditMode
{
    public class TorielTests
    {
        // cards made for these tests
        private const float Pawn = 721f, Martyr = 722f, Snare = 723f, Spikes = 724f, Spa = 725f, Tough = 726f;

        private static CardDatabase Cards()
        {
            var db = CardDatabase.CreateDefault();
            // a monster without a text: 1 ATK, 3 HP
            var pawn = CardDefinition.Create(Pawn, CardType.Monster, "Pawn", "");
            pawn.determinationCost = 0; pawn.atk = 1; pawn.hp = 3;
            db.Add(pawn);
            // 1 HP, and its death heals its own Soul by 3
            var martyr = CardDefinition.Create(Martyr, CardType.Monster, "Martyr", "");
            martyr.determinationCost = 0; martyr.atk = 1; martyr.hp = 1;
            martyr.effects.Add(CardEffect.OnKilled(EffectDo.HealSoul(SoulSide.Own, 3)));
            db.Add(martyr);
            // a trap for an attack: 3 damage to the unit that attacks
            var snare = CardDefinition.Create(Snare, CardType.Action, "Snare", "");
            snare.determinationCost = 0; snare.keywords = CardKeyword.Trap;
            snare.effectKind = EffectKind.Damage; snare.effectAmount = 3; snare.effectTarget = EffectTarget.Enemy;
            snare.trapCondition = TrapCondition.Attack; snare.autoTarget = AutoTarget.TriggerUnit;
            db.Add(snare);
            // a field that adds 1 to every damage
            var spikes = CardDefinition.Create(Spikes, CardType.Field, "Spikes", "");
            spikes.bonusDamage = 1;
            db.Add(spikes);
            // a field that gives 3 HP back at the start of a turn
            var spa = CardDefinition.Create(Spa, CardType.Field, "Spa", "");
            spa.turnStartHeal = 3;
            db.Add(spa);
            // 1 HP and a Show off without a choice that gives ATK and HP
            var tough = CardDefinition.Create(Tough, CardType.Monster, "Tough", "");
            tough.determinationCost = 0; tough.atk = 1; tough.hp = 1;
            tough.effects.Add(CardEffect.ShowOff(EffectDo.Buff(1, 1)));
            db.Add(tough);
            return db;
        }

        private static ActionResult Do(GameState st, GameAction a)
        {
            var res = GameEngine.Apply(st, a);
            Assert.IsTrue(res.Ok, a + ": " + res.Reason);
            return res;
        }

        private static DeckList Deck(float boss, bool test1 = false)
        {
            var deck = test1 ? DeckList.CreateTest1() : DeckList.CreateDefault();
            deck.boss = boss;
            return deck;
        }

        /// <summary>
        /// A game on the mock deck with this boss for both players, in the Act phase of player 0's
        /// second turn (turn 3) with 9 D, an empty hand, only the two Souls on the board, this card
        /// as the current field and no field deck. Nothing has been hurt or healed yet.
        /// </summary>
        private static GameState Act(float field = CardDatabase.Blank, float boss = CardDatabase.Toriel, SoulColor[] souls = null, Rules rules = null)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Cards = Cards(), Decks = Deck(boss), Souls = souls, Rules = rules });
            st.FieldCard = new CardInstance(9000, field);
            st.FieldDeck.Clear();
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            foreach (var p in st.Players) { p.MaxD = 9; p.D = 9; p.Hand.Clear(); }
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(2, st.Units.Count);
            Assert.AreEqual(0, st.HpChangeCount, "nothing has been hurt or healed yet");
            st.Events.Clear();
            return st;
        }

        /// <summary>As Act, and on into player 0's Fight phase.</summary>
        private static GameState Fight(float field = CardDatabase.Blank, float boss = CardDatabase.Toriel)
        {
            var st = Act(field, boss);
            Do(st, GameAction.EndAct());
            Assert.AreEqual(Phase.Fight, st.Phase);
            Assert.AreEqual(0, st.Current);
            st.Events.Clear();
            return st;
        }

        private static int Give(GameState st, int player, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Hand.Add(inst);
            return inst.Iid;
        }

        private static Unit Put(GameState st, int owner, int r, int c, float cid, UnitKind kind = UnitKind.Monster)
        {
            var card = st.Cards[cid];
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = kind, Row = r, Col = c, Cid = cid, Iid = st.NextIid++,
                Name = card.cardName, Atk = card.atk, Hp = card.hp, MaxHp = card.hp, SummonedTurn = 0, Keywords = card.Keywords,
            };
            st.Units[u.Uid] = u;
            st.Board[r, c] = u.Uid;
            return u;
        }

        /// <summary>Toriel on the board as the boss of this player, summoned an earlier turn.</summary>
        private static Unit PutToriel(GameState st, int owner, int r, int c)
        {
            var u = Put(st, owner, r, c, CardDatabase.Toriel, UnitKind.Boss);
            st.Players[owner].Boss.Revealed = true; st.Players[owner].Boss.Summoned = true;
            return u;
        }

        private static List<GameEvent> EventsOf(GameState st, GameEventType type) => st.Events.Where(e => e.Type == type).ToList();
        private const string Owners = "เมื่อโจมตี จะทำโจมตียูนิตทั้งหมดบนสนาม (รวมถึงฝั่งเดียวกันด้วย) แต่จะไม่ทำความเสียหาย Soul ของทั้งสองฝ่าย";

        // ---------- the card ----------
        [Test]
        public void Toriel_IsABossCard_WithTheOwnersNumbersAndText()
        {
            var db = CardDatabase.CreateDefault();
            Assert.AreEqual(45, db.Count, "the seven mock cards, the eleven of set 1, Ruins, Toriel's Home, Toriel, the three heart traps, the twenty cards of ACTIONS.md and Kill or be Killed");
            var toriel = db[CardDatabase.Toriel];
            Assert.AreEqual(114f, CardDatabase.Toriel);
            Assert.AreEqual(CardType.Boss, toriel.cardType);
            Assert.AreEqual("Toriel", toriel.cardName);
            Assert.AreEqual(3, toriel.Cost, "D value 3");
            Assert.AreEqual(1, toriel.atk);
            Assert.AreEqual(6, toriel.hp);
            Assert.AreEqual("เงื่อนไข: ยูนิตได้รับความเสียหายหรือฟื้นฟูครบ 5 ครั้ง\n" + Owners, toriel.effect);
            Assert.AreEqual(RequirementKind.DamageOrHealCount, toriel.requirementKind);
            Assert.AreEqual(5, toriel.requirementCount);
            Assert.IsNull(toriel.requirementCard);
            Assert.AreEqual(1, toriel.effects.Count);
            Assert.AreEqual(CardEffectKind.AttackAll, toriel.effects[0].kind);
            Assert.AreEqual(EffectCondition.Always, toriel.effects[0].when);
            Assert.AreEqual(CardKeyword.None, toriel.Keywords);
            // what the card assets store
            Assert.AreEqual(2, (int)RequirementKind.DamageOrHealCount);
            Assert.AreEqual(1, (int)RequirementKind.SummonCount);
            Assert.AreEqual(4, (int)CardEffectKind.AttackAll);
            // the starter decks keep the boss they had
            Assert.AreEqual(CardDatabase.BiggerAnnoyingDog, DeckList.CreateDefault().boss);
            Assert.AreEqual(CardDatabase.BiggerAnnoyingDog, DeckList.CreateTest1().boss);
        }

        [Test]
        public void TheCardLibraryAsset_HasTorielAsTheCardWrittenInCode_WithItsPicture()
        {
            var library = UtcgCardAssetBuilder.LoadLibrary();
            Assert.IsNotNull(library);
            var toriel = library.cards.FirstOrDefault(c => c != null && c.cardId == CardDatabase.Toriel);
            Assert.IsNotNull(toriel, "the Card Library has no card with Card ID " + CardDatabase.Toriel);
            var code = CardDatabase.CreateDefault()[CardDatabase.Toriel];
            Assert.AreEqual(CardType.Boss, toriel.cardType);
            Assert.AreEqual(code.cardName, toriel.cardName);
            Assert.AreEqual(code.effect, toriel.effect);
            Assert.AreEqual("3/1/6", toriel.Cost + "/" + toriel.atk + "/" + toriel.hp);
            Assert.AreEqual(RequirementKind.DamageOrHealCount, toriel.requirementKind);
            Assert.AreEqual(5, toriel.requirementCount);
            Assert.AreEqual(1, toriel.effects.Count);
            Assert.AreEqual(CardEffectKind.AttackAll, toriel.effects[0].kind);
            Assert.IsNotNull(toriel.art, "the picture is set on the card asset (its Art field)");
            // a deck with it as the boss can be played with the assets
            Assert.IsEmpty(library.FindProblems(Deck(CardDatabase.Toriel, test1: true)), string.Join("\n", library.FindProblems(Deck(CardDatabase.Toriel, test1: true))));
        }

        // ---------- the condition ----------
        [Test]
        public void EveryHitAndEveryHeal_OfAnyUnitOfEitherPlayer_IsCounted_AndTheFifthTurnsBothBossesUp()
        {
            // two heals with items in one turn: items played from the hand (the item shop off allows more than one a turn)
            var st = Act(rules: new Rules { ItemShop = false });
            var mine = Put(st, 0, 3, 0, Pawn);
            var theirs = Put(st, 1, 2, 4, Pawn);
            var progress = GameEngine.BossProgress(st, 0);
            Assert.AreEqual("0/5", progress.Have + "/" + progress.Need);
            Assert.IsFalse(progress.Met);
            Assert.AreEqual("ยูนิตเสียหายหรือฟื้นฟู 0/5 ครั้ง", progress.Text);

            GameEngine.ApplyDamage(st, theirs.Uid, 1, "test");            // an enemy monster
            Assert.AreEqual(1, st.HpChangeCount);
            GameEngine.ApplyDamage(st, st.SoulOf(0).Uid, 2, "test");      // my Soul: one hit, however much
            Assert.AreEqual(2, st.HpChangeCount);
            GameEngine.ApplyDamage(st, mine.Uid, 2, "test");              // my monster
            Assert.AreEqual(3, st.HpChangeCount);
            Do(st, GameAction.Play(Give(st, 0, CardDatabase.DogBone), mine.Uid));   // a heal of a monster
            Assert.AreEqual(2, mine.Hp);
            Assert.AreEqual(4, st.HpChangeCount);
            foreach (var p in st.Players)
            {
                Assert.AreEqual("4/5", GameEngine.BossProgress(st, p.Idx).Have + "/" + GameEngine.BossProgress(st, p.Idx).Need);
                Assert.IsFalse(p.Boss.Revealed, p.Name + ": four are not five");
            }
            Assert.IsFalse(Do0(st, GameAction.SummonBoss(3, 1)).Ok, "a boss that lies face down cannot be summoned");

            st.Events.Clear();
            Do(st, GameAction.Play(Give(st, 0, CardDatabase.Pie)));       // a heal of a Soul: the fifth
            Assert.AreEqual(st.SoulOf(0).MaxHp, st.SoulOf(0).Hp);
            Assert.AreEqual(5, st.HpChangeCount);
            foreach (var p in st.Players)
            {
                Assert.IsTrue(p.Boss.Revealed, p.Name + ": the count is the game's, not a player's");
                Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Boss && l.Player == p.Idx && l.Msg == "เงื่อนไขสำเร็จ! Boss ของ " + p.Name + " ถูกหงายขึ้น: Toriel"));
            }
            CollectionAssert.AreEqual(new[] { 0, 1 }, EventsOf(st, GameEventType.BossReveal).Select(e => e.Player).ToList());
            progress = GameEngine.BossProgress(st, 1);
            Assert.IsTrue(progress.Met);
            Assert.AreEqual("ยูนิตเสียหายหรือฟื้นฟู 5/5 ครั้ง", progress.Text);

            // face up, it is summoned like any boss: 3 D, 1 ATK, 6 HP
            var res = Do(st, GameAction.SummonBoss(3, 1));
            var boss = st.GetUnit(res.Uid);
            Assert.IsNotNull(boss);
            Assert.AreEqual(UnitKind.Boss, boss.Kind);
            Assert.AreEqual("Toriel 1/6", boss.Name + " " + boss.Atk + "/" + boss.Hp);
            Assert.AreEqual(6, st.Players[0].D);
            Assert.IsTrue(GameEngine.AttacksAll(st, boss));

            // the count goes on; the text stays at 5/5
            GameEngine.ApplyDamage(st, theirs.Uid, 1, "test");
            Assert.AreEqual(6, st.HpChangeCount);
            Assert.AreEqual("ยูนิตเสียหายหรือฟื้นฟู 5/5 ครั้ง", GameEngine.BossProgress(st, 0).Text);
            Assert.AreEqual(1, EventsOf(st, GameEventType.BossReveal).Count(e => e.Player == 0), "turned up once");
        }

        private static ActionResult Do0(GameState st, GameAction a) => GameEngine.Apply(st, a);

        [Test]
        public void WhatChangesNoHp_IsNotCounted()
        {
            var st = Act(Spa);
            var soul = st.SoulOf(0);
            var theirs = Put(st, 1, 2, 4, Pawn);

            GameEngine.ApplyDamage(st, theirs.Uid, 0, "test");            // a hit of 0
            Assert.AreEqual(3, theirs.Hp);
            soul.Shield = 5; soul.ShieldUntil = st.TurnNumber + 1;         // a hit the shield takes whole
            GameEngine.ApplyDamage(st, soul.Uid, 2, "test");
            Assert.AreEqual(soul.MaxHp, soul.Hp);
            Do(st, GameAction.Summon(Give(st, 0, Tough), 3, 0));           // a Show off that gives ATK and HP
            Assert.AreEqual(2, st.UnitAt(3, 0).Hp);
            Assert.AreEqual(0, st.HpChangeCount);

            // a shield that takes a part of the hit: the rest reached the HP, one count
            GameEngine.ApplyDamage(st, soul.Uid, 4, "test");
            Assert.AreEqual(soul.MaxHp - 1, soul.Hp);
            Assert.AreEqual(1, st.HpChangeCount);
            soul.Hp = soul.MaxHp;

            // the field heals at the start of a turn: nothing for a Soul that is whole
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.AreEqual(1, st.Current);
            Assert.AreEqual(1, st.HpChangeCount);
        }

        [Test]
        public void PayingHpForTheCyanSoulsSkill_IsNotCounted()
        {
            var st = Act(souls: new[] { SoulColor.Cyan, SoulColor.Red });
            Do(st, GameAction.EndAct());
            var soul = st.SoulOf(0);
            int hp = soul.Hp;
            Do(st, GameAction.SoulCyan(DrawSource.Deck));
            Assert.Less(soul.Hp, hp, "the skill was paid for");
            Assert.AreEqual(0, st.HpChangeCount, "paying is neither damage nor a heal");
        }

        [Test]
        public void TheFieldCards_CountAsWell()
        {
            // Ruins: what comes onto the board is hit
            var st = Act(CardDatabase.Ruins);
            Do(st, GameAction.Summon(Give(st, 0, CardDatabase.AnnoyingDog), 3, 0));
            Assert.AreEqual(1, st.HpChangeCount);

            // a heal at the start of a turn
            st = Act(Spa);
            st.SoulOf(1).Hp -= 4;
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.AreEqual(1, st.Current);
            Assert.AreEqual(st.SoulOf(1).MaxHp - 1, st.SoulOf(1).Hp);
            Assert.AreEqual(1, st.HpChangeCount);
        }

        [Test]
        public void AKilledEffectThatHeals_IsCounted_AndTheHitThatKilled()
        {
            var st = Act();
            st.SoulOf(1).Hp -= 5;
            var martyr = Put(st, 1, 2, 0, Martyr);
            GameEngine.ApplyDamage(st, martyr.Uid, 1, "test");
            Assert.IsNull(st.GetUnit(martyr.Uid));
            Assert.AreEqual(st.SoulOf(1).MaxHp - 2, st.SoulOf(1).Hp);
            Assert.AreEqual(2, st.HpChangeCount, "the hit, and the heal of its Killed effect");
        }

        [Test]
        public void TheNumberOnTheCard_IsWhatIsCounted_AndTheMockBossDoesNotCountHits()
        {
            var st = Act();
            st.Cards[CardDatabase.Toriel].requirementCount = 2;
            GameEngine.ApplyDamage(st, st.SoulOf(1).Uid, 1, "test");
            Assert.IsFalse(st.Players[0].Boss.Revealed);
            GameEngine.ApplyDamage(st, st.SoulOf(1).Uid, 1, "test");
            Assert.IsTrue(st.Players[0].Boss.Revealed);
            Assert.AreEqual("ยูนิตเสียหายหรือฟื้นฟู 2/2 ครั้ง", GameEngine.BossProgress(st, 0).Text);

            // Bigger Annoying Dog waits for two Annoying Dogs, whatever is hurt
            st = Act(boss: CardDatabase.BiggerAnnoyingDog);
            for (int i = 0; i < 6; i++) GameEngine.ApplyDamage(st, st.SoulOf(1).Uid, 1, "test");
            Assert.AreEqual(6, st.HpChangeCount);
            Assert.IsFalse(st.Players[0].Boss.Revealed);
            Assert.AreEqual("อัญเชิญ Annoying Dog 0/2", GameEngine.BossProgress(st, 0).Text);
        }

        [Test]
        public void AGameThatEndsWithTheFifthHit_TurnsNoBossUp()
        {
            var st = Act();
            st.HpChangeCount = 4;
            st.SoulOf(1).Hp = 1;
            GameEngine.ApplyDamage(st, st.SoulOf(1).Uid, 1, "test");
            Assert.AreEqual(0, st.Winner);
            Assert.AreEqual(5, st.HpChangeCount);
            Assert.IsFalse(st.Players[0].Boss.Revealed, "the game is over");
        }

        // ---------- the attack ----------
        [Test]
        public void TorielsAttack_HitsEveryOtherMonsterAndBoss_OfBothSides_AndNoSoul()
        {
            var st = Fight();
            var toriel = PutToriel(st, 0, 3, 1);
            var own1 = Put(st, 0, 3, 0, Pawn);
            var own2 = Put(st, 0, 5, 4, Pawn);
            var en1 = Put(st, 1, 0, 0, Pawn);
            var en2 = Put(st, 1, 2, 3, Pawn);
            var enBoss = Put(st, 1, 1, 4, CardDatabase.BiggerAnnoyingDog, UnitKind.Boss);
            int soul0 = st.SoulOf(0).Hp, soul1 = st.SoulOf(1).Hp;
            Assert.IsTrue(GameEngine.AttacksAll(st, toriel));
            Assert.IsNull(GameEngine.FindAttackTarget(st, toriel.Uid), "nothing stands in its column");
            // row by row, whoever owns it; not itself, not a Soul
            CollectionAssert.AreEqual(new[] { en1.Uid, enBoss.Uid, en2.Uid, own1.Uid, own2.Uid }, GameEngine.AttackTargets(st, toriel).Select(u => u.Uid).ToList());

            var res = Do(st, GameAction.Attack(toriel.Uid));
            Assert.AreEqual(en1.Uid, res.Target);
            foreach (var u in new[] { own1, own2, en1, en2 }) Assert.AreEqual(2, u.Hp, u.Name + " of player " + u.Owner + " at " + GameEngine.CellName(u.Row, u.Col));
            Assert.AreEqual(enBoss.MaxHp - 1, enBoss.Hp, "the enemy's boss");
            Assert.AreEqual(6, toriel.Hp, "not itself");
            Assert.AreEqual(soul0, st.SoulOf(0).Hp, "not my Soul");
            Assert.AreEqual(soul1, st.SoulOf(1).Hp, "not the enemy's Soul");
            Assert.IsTrue(toriel.Acted);
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Attack && l.Msg == "Toriel ของ " + st.Players[0].Name + " โจมตียูนิตทั้งหมดบนสนาม (5 ตัว)"));
            Assert.AreEqual(5, EventsOf(st, GameEventType.Attack).Count);
            var damage = EventsOf(st, GameEventType.Damage);
            CollectionAssert.AreEqual(new[] { en1.Uid, enBoss.Uid, en2.Uid, own1.Uid, own2.Uid }, damage.Select(e => e.Uid).ToList());
            Assert.IsTrue(damage.All(e => e.Amount == 1));
            Assert.AreEqual(5, st.HpChangeCount, "one for each unit that was hit");

            // one action a turn, as for any unit
            Assert.IsFalse(GameEngine.Apply(st, GameAction.Attack(toriel.Uid)).Ok);
            Assert.IsFalse(GameEngine.CanUnitAct(st, toriel), "nor move");
        }

        [Test]
        public void TheEnemySoulStraightAhead_IsNeverHit_AndWithNoOtherUnitThereIsNothingToAttack()
        {
            var st = Fight();
            var soul0 = st.SoulOf(0);
            // out of the way of column C: Toriel looks straight at the enemy's Soul
            st.Board[soul0.Row, soul0.Col] = 0; soul0.Row = 5; soul0.Col = 0; st.Board[5, 0] = soul0.Uid;
            var toriel = PutToriel(st, 0, 3, 2);
            int hp = st.SoulOf(1).Hp;
            Assert.AreSame(st.SoulOf(1), GameEngine.FindAttackTarget(st, toriel.Uid), "an ordinary unit would hit the Soul from here");
            Assert.AreEqual(0, GameEngine.AttackTargets(st, toriel).Count);
            Assert.IsFalse(GameEngine.IsCellThreatened(st, 1, st.SoulOf(1).Row, st.SoulOf(1).Col), "no threat to the Soul it faces");

            var res = GameEngine.Apply(st, GameAction.Attack(toriel.Uid));
            Assert.IsFalse(res.Ok);
            Assert.AreEqual(GameEngine.NothingToAttackAllReason, res.Reason);
            Assert.AreEqual(hp, st.SoulOf(1).Hp);
            Assert.IsFalse(toriel.Acted, "it may still move");
            Assert.Greater(GameEngine.MoveCells(st, toriel.Uid).Count, 0);

            // one unit anywhere is enough, even one of its own side
            var own = Put(st, 0, 5, 4, Pawn);
            Do(st, GameAction.Attack(toriel.Uid));
            Assert.AreEqual(2, own.Hp);
            Assert.AreEqual(hp, st.SoulOf(1).Hp);
        }

        [Test]
        public void WhatItDestroys_GoesToTheKilledZone_AndTheKilledEffectsComeAfterTheLastHit()
        {
            var st = Fight();
            var toriel = PutToriel(st, 0, 3, 1);
            st.SoulOf(1).Hp -= 5;
            var martyr = Put(st, 1, 0, 0, Martyr);     // the first that is hit
            var pawn = Put(st, 1, 2, 3, Pawn);
            var mine = Put(st, 0, 5, 4, Martyr);       // one of its own side dies of it as well
            st.SoulOf(0).Hp -= 5;
            int log = st.Log.Count;

            Do(st, GameAction.Attack(toriel.Uid));
            Assert.IsNull(st.GetUnit(martyr.Uid)); Assert.IsNull(st.GetUnit(mine.Uid));
            Assert.AreEqual(1, st.Players[1].Killed.Count); Assert.AreEqual(1, st.Players[0].Killed.Count);
            Assert.AreEqual(2, pawn.Hp);
            Assert.AreEqual(st.SoulOf(1).MaxHp - 2, st.SoulOf(1).Hp, "Killed: its own Soul gets 3 HP");
            Assert.AreEqual(st.SoulOf(0).MaxHp - 2, st.SoulOf(0).Hp);
            var lines = st.Log.Skip(log).ToList();
            int lastHit = lines.FindLastIndex(l => l.Kind == LogKind.Damage), firstHeal = lines.FindIndex(l => l.Kind == LogKind.Heal);
            Assert.GreaterOrEqual(firstHeal, 0);
            Assert.Less(lastHit, firstHeal, "every unit is hit before the first Killed effect happens");
            Assert.AreEqual(5, st.HpChangeCount, "three hits and two heals");
        }

        [Test]
        public void TheFieldsBonusDamage_IsAddedToEveryHit()
        {
            var st = Fight(Spikes);
            var toriel = PutToriel(st, 0, 3, 1);
            var own = Put(st, 0, 3, 0, Pawn);
            var en = Put(st, 1, 0, 0, Pawn);
            Do(st, GameAction.Attack(toriel.Uid));
            Assert.AreEqual(1, own.Hp);
            Assert.AreEqual(1, en.Hp);
        }

        [Test]
        public void ASilencedToriel_AttacksLikeAnyUnit()
        {
            var st = Fight();
            var toriel = PutToriel(st, 0, 3, 1);
            var ahead = Put(st, 1, 2, 1, Pawn);
            var aside = Put(st, 1, 0, 4, Pawn);
            var own = Put(st, 0, 3, 0, Pawn);
            toriel.SilencedUntil = st.TurnNumber;
            Assert.IsTrue(GameEngine.IsSilenced(st, toriel));
            Assert.IsFalse(GameEngine.AttacksAll(st, toriel), "a silenced unit has no text");
            CollectionAssert.AreEqual(new[] { ahead.Uid }, GameEngine.AttackTargets(st, toriel).Select(u => u.Uid).ToList());

            var res = Do(st, GameAction.Attack(toriel.Uid));
            Assert.AreEqual(ahead.Uid, res.Target);
            Assert.AreEqual(2, ahead.Hp);
            Assert.AreEqual(3, aside.Hp);
            Assert.AreEqual(3, own.Hp);
        }

        [Test]
        public void ATrapForAnAttack_ComesBeforeTheDamage()
        {
            // the trap hurts Toriel and the attack goes on
            var st = Fight();
            var toriel = PutToriel(st, 0, 3, 1);
            var en = Put(st, 1, 0, 0, Pawn);
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, Snare));
            Do(st, GameAction.Attack(toriel.Uid));
            Assert.AreEqual(0, st.Players[1].Traps.Count);
            Assert.AreEqual(3, toriel.Hp);
            Assert.AreEqual(2, en.Hp);

            // the trap destroys it: nothing is hit
            st = Fight();
            toriel = PutToriel(st, 0, 3, 1);
            toriel.Hp = 3;
            en = Put(st, 1, 0, 0, Pawn);
            var own = Put(st, 0, 3, 0, Pawn);
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, Snare));
            Do(st, GameAction.Attack(toriel.Uid));
            Assert.IsNull(st.GetUnit(toriel.Uid));
            Assert.IsTrue(st.Players[0].Boss.Dead);
            Assert.AreEqual(3, en.Hp);
            Assert.AreEqual(3, own.Hp);
            Assert.AreEqual("การโจมตีของ Toriel ไม่เกิดขึ้น", st.Log[st.Log.Count - 1].Msg);
        }

        [Test]
        public void AnyCardCanHaveTheEntry_AndAnOrdinaryUnitAttacksAsBefore()
        {
            var st = Fight();
            st.Cards[Pawn].effects.Add(CardEffect.AttackAll(EffectCondition.NoOtherAlly));
            var pawn = Put(st, 0, 3, 1, Pawn);
            var en = Put(st, 1, 0, 4, Pawn);
            var ally = Put(st, 0, 5, 4, Martyr);
            // with another monster of its side on the board the condition is false: its column only, and nothing stands there
            Assert.IsFalse(GameEngine.AttacksAll(st, pawn));
            Assert.AreEqual(0, GameEngine.AttackTargets(st, pawn).Count);
            Assert.IsFalse(GameEngine.Apply(st, GameAction.Attack(pawn.Uid)).Ok);
            // alone, it hits every unit
            st.Board[ally.Row, ally.Col] = 0; st.Units.Remove(ally.Uid);
            Assert.IsTrue(GameEngine.AttacksAll(st, pawn));
            Do(st, GameAction.Attack(pawn.Uid));
            Assert.AreEqual(2, en.Hp);
        }

        // ---------- the bot ----------
        [Test]
        public void TheBot_AttacksWithToriel_OnlyWhenItCostsTheEnemyMore()
        {
            // two enemy units, none of its own: it attacks
            var st = Fight();
            var toriel = PutToriel(st, 0, 3, 1);
            Put(st, 1, 0, 0, Pawn); Put(st, 1, 0, 4, Pawn);
            Assert.IsTrue(BotPlayer.AttackAllPays(st, toriel, 0));
            var a = new BotPlayer(1).Step(st);
            Assert.AreEqual(ActionType.Attack, a.Type);
            Assert.AreEqual(toriel.Uid, a.Uid);

            // two of its own against one of the enemy's: not with Toriel
            st = Fight();
            toriel = PutToriel(st, 0, 3, 1);
            Put(st, 1, 0, 0, Pawn);
            Put(st, 0, 5, 3, Pawn); Put(st, 0, 5, 4, Pawn);
            Assert.IsFalse(BotPlayer.AttackAllPays(st, toriel, 0));
            var bot = new BotPlayer(1);
            for (int i = 0; i < 12 && st.Phase == Phase.Fight && st.Current == 0; i++)
            {
                a = bot.Step(st);
                Assert.IsFalse(a.Type == ActionType.Attack && a.Uid == toriel.Uid, "step " + i + ": the attack would cost the bot more than the enemy");
                Do(st, a);
            }

            // one of its own that lives against one of the enemy's that dies: worth it
            st = Fight();
            toriel = PutToriel(st, 0, 3, 1);
            Put(st, 1, 0, 0, Martyr);
            Put(st, 0, 5, 4, Pawn);
            Assert.IsTrue(BotPlayer.AttackAllPays(st, toriel, 0));
            // nothing but its own side: never
            st = Fight();
            toriel = PutToriel(st, 0, 3, 1);
            Put(st, 0, 5, 4, Pawn);
            Assert.IsFalse(BotPlayer.AttackAllPays(st, toriel, 0));
            a = new BotPlayer(1).Step(st);
            Assert.IsFalse(a.Type == ActionType.Attack && a.Uid == toriel.Uid);
        }

        [Test]
        public void BotAgainstBot_WithTorielAsTheBossOfBoth_PlaysWholeGames()
        {
            var pairs = new List<SoulColor[]>
            {
                new[] { SoulColor.Red, SoulColor.Red }, new[] { SoulColor.Yellow, SoulColor.Purple }, new[] { SoulColor.Green, SoulColor.Cyan },
            };
            int games = 0, noWinner = 0, revealed = 0, summoned = 0, killed = 0, attacks = 0, hits = 0, ownHits = 0;
            foreach (var souls in pairs)
            {
                var stats = new SimulationStats();
                int n = souls[0] == SoulColor.Red ? 60 : 20;
                for (int g = 0; g < n; g++)
                {
                    List<int> targets = null;
                    int attacker = 0, hp0 = 0, hp1 = 0;
                    var st = BotVsBotSimulation.PlayGame(BotVsBotTests.FirstSeed + (uint)g, stats, souls: souls, decks: Deck(CardDatabase.Toriel, test1: true),
                        before: (s, a) =>
                        {
                            targets = null;
                            var u = a.Type == ActionType.Attack ? s.GetUnit(a.Uid) : null;
                            if (u == null || !GameEngine.AttacksAll(s, u)) return;
                            Assert.AreEqual("Toriel", u.Name);
                            targets = GameEngine.AttackTargets(s, u).Select(t => t.Uid).ToList();
                            attacker = u.Uid; hp0 = s.SoulOf(0).Hp; hp1 = s.SoulOf(1).Hp;
                            Assert.IsTrue(targets.Any(t => s.Units[t].Owner != u.Owner), "the bot attacks all only with an enemy unit on the board");
                            ownHits += targets.Count(t => s.Units[t].Owner == u.Owner);
                        },
                        after: (s, a, res) =>
                        {
                            if (targets == null) return;
                            Assert.IsTrue(res.Ok, res.Reason);
                            attacks++;
                            // no trap came in between: every unit was hit, in that order, and nothing else by Toriel
                            if (!s.Events.Any(e => e.Type == GameEventType.TrapSprung))
                            {
                                var damage = s.Events.Where(e => e.Type == GameEventType.Damage).Select(e => e.Uid).Take(targets.Count).ToList();
                                CollectionAssert.AreEqual(targets, damage);
                                hits += targets.Count;
                            }
                            Assert.IsFalse(s.Log.Any(l => l.Kind == LogKind.Damage && l.Msg.StartsWith("Soul (") && l.Msg.Contains(" จาก Toriel →")), "Toriel never hurts a Soul");
                        });
                    foreach (var p in st.Players)
                    {
                        if (p.Boss.Revealed) revealed++;
                        if (p.Boss.Summoned) summoned++;
                        if (p.Boss.Dead) killed++;
                        if (p.Boss.Revealed) Assert.GreaterOrEqual(st.HpChangeCount, 5, "face up only after five were counted");
                        if (st.HpChangeCount >= 5 && !st.Winner.HasValue) Assert.IsTrue(p.Boss.Revealed, "five were counted: face up");
                    }
                }
                string what = souls[0] + " vs " + souls[1];
                foreach (var line in stats.ErrorLines) TestContext.WriteLine(what + ": " + line);
                Assert.AreEqual(n, stats.Games, what);
                Assert.AreEqual(0, stats.ActionErrors, what + ": the bot must never produce an action the engine rejects");
                TestContext.WriteLine(what + ": " + stats.Wins[0] + "-" + stats.Wins[1] + "-" + stats.NoWinner + " (P0-P1-no winner), turns min " + stats.MinTurns
                    + " median " + stats.MedianTurns + " max " + stats.MaxTurns);
                games += stats.Games; noWinner += stats.NoWinner;
            }
            TestContext.WriteLine(games + " games with Toriel as both bosses: face up " + revealed + ", summoned " + summoned + ", destroyed " + killed
                + " (of " + (games * 2) + " bosses); " + attacks + " attacks of Toriel hit " + hits + " units, " + ownHits + " of them its own side; " + noWinner + " games without a winner");
            Assert.Greater(summoned, 0, "the bot summons the boss");
            Assert.Greater(attacks, 0, "and attacks with it");
        }
    }
}
