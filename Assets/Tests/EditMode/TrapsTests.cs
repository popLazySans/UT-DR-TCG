// TrapsTests.cs — the heart cards of TRAPS.md: the traps Protect from killing (a hit is cancelled,
// the unit healed to full) and Wrong switch (a target is sent to another unit at random), and
// You idiot., a trap until the owner's ruling of 2026-12-23 and now an Action used on one monster,
// which is left with 1 HP. What it did as a trap (a lethal hit leaves 1 HP: Trap Condition Lethal
// Damage, Effect Kind Survive At) the engine still does; a card made for these tests, Last Stand,
// stands in for it. The cards; one event turns up one trap, the one put down
// first, for every trap (the owner's ruling of 2026-12-21); every row of the table of part 4.4
// and every case of part 8; what counts as a target (the owner: attacks, the yellow Soul's shot,
// the purple Soul's ban, card effects, items and Show off); the rule knobs of part 9; the
// starter deck of set 1 with the heart cards of the Soul; the bot (part 7); and whole games bot
// against bot on every pair of Souls, in which every one of the three takes effect.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class TrapsTests
    {
        private const float Idiot = CardDatabase.YouIdiot, Protect = CardDatabase.ProtectFromKilling, Switch = CardDatabase.WrongSwitch;
        // cards made for these tests
        private const float Hitter = 601f, KilledDog = 602f, ShowDog = 603f, FamousDog = 604f, FearDog = 605f, Zap = 606f, LastStand = 607f;

        private static CardDefinition Card(CardDatabase db, float id, CardType type, string name, int cost, int atk, int hp,
            CardKeyword keywords = CardKeyword.None, EffectKind kind = EffectKind.None, int amount = 0, EffectTarget target = EffectTarget.None,
            AutoTarget auto = AutoTarget.Random)
        {
            var c = CardDefinition.Create(id, type, name, "");
            c.determinationCost = cost; c.atk = atk; c.hp = hp;
            c.keywords = keywords; c.effectKind = kind; c.effectAmount = amount; c.effectTarget = target; c.autoTarget = auto;
            db.Add(c);
            return c;
        }

        /// <summary>The cards of the game as written in code (the three heart traps among them) and a few made for these tests.</summary>
        private static CardDatabase Cards()
        {
            var db = CardDatabase.CreateDefault();
            Card(db, Hitter, CardType.Monster, "Hitter", 1, 5, 5);
            // Killed: 3 damage to the Soul of the other side of its owner
            Card(db, KilledDog, CardType.Monster, "Killed Dog", 1, 1, 1, CardKeyword.Killed, EffectKind.Damage, 3, EffectTarget.Enemy, AutoTarget.EnemySoul);
            Card(db, ShowDog, CardType.Monster, "Show Dog", 1, 1, 5, CardKeyword.ShowOff, EffectKind.Damage, 2, EffectTarget.Enemy);
            Card(db, FamousDog, CardType.Monster, "Famous Dog", 1, 1, 5, CardKeyword.Famous);
            Card(db, FearDog, CardType.Monster, "Fear Dog", 1, 1, 5, CardKeyword.Fear);
            Card(db, Zap, CardType.Item, "Zap", 0, 0, 0, CardKeyword.None, EffectKind.Damage, 2, EffectTarget.Enemy);   // an item that picks an enemy
            // what You idiot. was until 2026-12-23: a red trap that leaves a monster 1 HP of a hit that would kill it
            var stand = Card(db, LastStand, CardType.Action, "Last Stand", 2, 0, 0, CardKeyword.Trap, EffectKind.SurviveAt, 1, EffectTarget.Ally, AutoTarget.TriggerUnit);
            stand.tribe = CardTribe.Red; stand.trapCondition = TrapCondition.LethalDamage;
            return db;
        }

        private static void Do(GameState st, GameAction a)
        {
            var res = GameEngine.Apply(st, a);
            Assert.IsTrue(res.Ok, a + ": " + res.Reason);
        }

        /// <summary>
        /// A game in the Act phase of player 0's second turn (turn 3), 9 D for both sides, only the two
        /// Souls on the board (mine on (4,2), the other on (1,2)), no field bonus, nothing on sale.
        /// </summary>
        private static GameState Act(SoulColor soul0 = SoulColor.Red, SoulColor soul1 = SoulColor.Red, uint seed = 1, Rules rules = null)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = seed, FirstPlayer = 0, Cards = Cards(), Rules = rules, Souls = new[] { soul0, soul1 } });
            st.FieldCard = new CardInstance(9000, CardDatabase.Blank);
            st.FieldDeck.Clear();
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            foreach (var p in st.Players) { p.MaxD = 9; p.D = 9; }
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(2, st.Units.Count);
            st.Shop.Clear();
            st.Events.Clear();
            return st;
        }

        /// <summary>The current player's turn ends; the other side has drawn and stands in its Act phase.</summary>
        private static void ToOtherAct(GameState st)
        {
            if (st.Phase == Phase.Act) Do(st, GameAction.EndAct());
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            st.Events.Clear();
        }

        private static void ToOtherFight(GameState st)
        {
            ToOtherAct(st);
            Do(st, GameAction.EndAct());
            st.Events.Clear();
        }

        private static int Give(GameState st, int player, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Hand.Add(inst);
            return inst.Iid;
        }

        /// <summary>A trap of this card put down by player 0 in its Act phase, the way a player does: played from the hand. Its instance id.</summary>
        private static int SetTrap(GameState st, float cid, int player = 0)
        {
            int iid = Give(st, player, cid);
            Do(st, GameAction.Play(iid));
            return iid;
        }

        /// <summary>A unit of this card on the board, with the keywords of the card, that may act this turn. Not summoned: no Show off.</summary>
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

        private static List<GameEventType> EventTypes(GameState st) => st.Events.Select(e => e.Type).ToList();
        private static int Sprung(GameState st) => st.Events.Count(e => e.Type == GameEventType.TrapSprung);
        private static float[] TrapCards(PlayerState p) => p.Traps.Select(t => t.Cid).ToArray();
        private static string Me(GameState st) => st.Players[0].Name;

        // ---------- the cards ----------
        [Test]
        public void TheThreeHeartCards_AreTheCardsOfTheSpec()
        {
            var db = CardDatabase.CreateDefault();
            CollectionAssert.AreEqual(new[] { 115f, 116f, 117f }, CardDatabase.HeartCards);
            CollectionAssert.AreEqual(new[] { 116f, 117f }, CardDatabase.HeartTraps, "You idiot. is no trap any more");
            var idiot = db[Idiot]; var protect = db[Protect]; var swap = db[Switch];
            Assert.AreEqual("You idiot.", idiot.cardName);
            Assert.AreEqual("Protect from killing", protect.cardName);
            Assert.AreEqual("Wrong switch", swap.cardName);
            Assert.AreEqual(CardTribe.Red, idiot.tribe); Assert.AreEqual(CardTribe.Red, protect.tribe); Assert.AreEqual(CardTribe.Yellow, swap.tribe);
            Assert.AreEqual(TrapCondition.Damage, protect.trapCondition); Assert.AreEqual(EffectKind.CancelDamageHealFull, protect.effectKind);
            Assert.AreEqual(TrapCondition.Targeted, swap.trapCondition); Assert.AreEqual(EffectKind.RetargetRandom, swap.effectKind);
            Assert.AreEqual("Trap: เมื่อมอนสเตอร์หรือบอสฝั่งเรา โดนความเสียหาย ยกเลิกความเสียหายนั้น และฟื้นฟูพลังชีวิตจนเต็ม", protect.effect);
            Assert.AreEqual("Trap: เมื่อยูนิตฝั่งเรา ตกเป็นเป้าหมายการโจมตีหรือสกิล สุ่มเป้าหมายใหม่ จากยูนิตอื่นทั้งกระดาน", swap.effect);
            // You idiot. (the owner's ruling of 2026-12-23): an Action used on one monster, the rest as it was
            Assert.AreEqual("ทำความเสียหายให้มอนสเตอร์ 1 ตัว จนพลังชีวิตเหลือ 1", idiot.effect);
            Assert.AreEqual(CardType.Action, idiot.cardType);
            Assert.AreEqual(2, idiot.Cost);
            Assert.AreEqual(CardKeyword.None, idiot.Keywords, "no Trap");
            Assert.AreEqual(EffectKind.DamageDownTo, idiot.effectKind); Assert.AreEqual(1, idiot.effectAmount); Assert.AreEqual(1, idiot.DownToHp);
            Assert.AreEqual(EffectTarget.Any, idiot.effectTarget, "a monster of either side");
            Assert.IsTrue(idiot.EffectNeedsTarget); Assert.IsFalse(idiot.EffectInterrupts);
            Assert.AreEqual(10, (int)EffectKind.DamageDownTo, "the number the card assets store");
            foreach (var c in new[] { protect, swap })
            {
                Assert.AreEqual(CardType.Action, c.cardType, c.cardName);
                Assert.AreEqual(2, c.Cost, c.cardName + ": 2 D");
                Assert.AreEqual(CardKeyword.Trap, c.Keywords, c.cardName);
                Assert.IsTrue(c.EffectInterrupts, c.cardName);
                Assert.IsFalse(c.EffectNeedsTarget, c.cardName + ": put down without a target");
                Assert.AreEqual(KeywordDefinition.InterruptEffect(c.trapCondition), c.effectKind, c.cardName);
                Assert.IsTrue(KeywordDefinition.EffectWorksAt(c.trapCondition, c.effectKind), c.cardName);
                Assert.IsTrue(KeywordDefinition.Interrupts(c.trapCondition), c.cardName);
            }
            // the ordinary effects do nothing at these moments, the new ones nothing at the others
            Assert.IsFalse(KeywordDefinition.EffectWorksAt(TrapCondition.Damage, EffectKind.Damage));
            Assert.IsFalse(KeywordDefinition.EffectWorksAt(TrapCondition.TurnStart, EffectKind.RetargetRandom));
            Assert.IsTrue(KeywordDefinition.EffectWorksAt(TrapCondition.LethalDamage, EffectKind.CancelDamageHealFull));
            Assert.IsFalse(KeywordDefinition.EffectWorksAt(TrapCondition.Damage, EffectKind.SurviveAt));
            Assert.IsTrue(KeywordDefinition.EffectWorksAt(TrapCondition.TurnStart, EffectKind.Damage));
        }

        [Test]
        public void PuttingOneDown_CostsTwoD_SaysNoName_AndOnlyItsOwnSoulMayPlayIt()
        {
            var st = Act();
            var p0 = st.Players[0];
            int log = st.Log.Count;
            int iid = Give(st, 0, Protect);
            Assert.IsFalse(GameEngine.NeedsTarget(st, Protect));
            Do(st, GameAction.Play(iid));
            Assert.AreEqual(7, p0.D);
            CollectionAssert.AreEqual(new[] { Protect }, TrapCards(p0));
            Assert.AreEqual(Me(st) + " วางกับดัก 1 ใบ (−2 D)", st.Log[log].Msg);
            for (int i = log; i < st.Log.Count; i++) StringAssert.DoesNotContain("Protect", st.Log[i].Msg, "the log the other side reads names no card");
            var set = st.Events.Single(e => e.Type == GameEventType.TrapSet);
            Assert.AreEqual(0, set.Cid, "nor does the event");
            Assert.AreEqual(1, GameEngine.TrapCount(st, 0));

            // a red card in the hand of a yellow Soul, a yellow one in the hand of a red Soul: refused, nothing changes
            st = Act(SoulColor.Yellow);
            int red = Give(st, 0, Protect);
            var res = GameEngine.Apply(st, GameAction.Play(red));
            Assert.IsFalse(res.Ok);
            Assert.AreEqual(SoulDefinition.TribeReason(CardTribe.Red), res.Reason);
            Assert.AreEqual(9, st.Players[0].D);
            Assert.AreEqual(0, st.Players[0].Traps.Count);
            Do(st, GameAction.Play(Give(st, 0, Switch)));   // its own
            st = Act(SoulColor.Red);
            res = GameEngine.Apply(st, GameAction.Play(Give(st, 0, Switch)));
            Assert.IsFalse(res.Ok);
            Assert.AreEqual(SoulDefinition.TribeReason(CardTribe.Yellow), res.Reason);
        }

        // ---------- You idiot. (the owner's ruling of 2026-12-23): used on one monster, which is left with 1 HP ----------
        [Test]
        public void YouIdiot_IsUsedOnOneMonster_OfEitherSide_AndLeavesIt1Hp()
        {
            var st = Act();
            var p0 = st.Players[0];
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);   // 5 HP
            var mine = Put(st, 0, 3, 1, Hitter);                    // 5 HP
            var weak = Put(st, 1, 2, 3, CardDatabase.Froggit);      // 1 HP already
            var boss = Put(st, 1, 0, 4, CardDatabase.BiggerAnnoyingDog, UnitKind.Boss);
            Assert.IsTrue(GameEngine.NeedsTarget(st, Idiot), "it is aimed, not put down");
            CollectionAssert.AreEquivalent(new[] { foe.Uid, mine.Uid, boss.Uid }, GameEngine.LegalTargets(st, 0, Idiot), "monsters with more than 1 HP, a boss too (\"monster\" takes in a Boss): no Soul");
            foreach (int bad in new[] { GameAction.NoTarget, st.SoulOf(1).Uid, st.SoulOf(0).Uid, weak.Uid })
            {
                var res = GameEngine.Apply(st, GameAction.Play(Give(st, 0, Idiot), bad));
                Assert.IsFalse(res.Ok, "target " + bad);
                Assert.AreEqual(9, p0.D);
                p0.Hand.RemoveAt(p0.Hand.Count - 1);
            }

            int log = st.Log.Count, gold = p0.Gold;
            int iid = Give(st, 0, Idiot);
            Do(st, GameAction.Play(iid, foe.Uid));
            Assert.AreEqual(1, foe.Hp, "left with 1 HP");
            Assert.AreSame(foe, st.GetUnit(foe.Uid), "still on the board");
            Assert.AreEqual(7, p0.D, "2 D");
            Assert.AreEqual(0, p0.Traps.Count, "no trap");
            Assert.AreEqual(iid, p0.Actived.Last().Iid);
            Assert.AreEqual(gold, p0.Gold);
            Assert.AreEqual(Me(st) + " ใช้ You idiot. (−2 D)", st.Log[log].Msg, "by name: it is not face down");
            var hit = st.Events.Single(e => e.Type == GameEventType.Damage);
            Assert.AreEqual(foe.Uid, hit.Uid); Assert.AreEqual(4, hit.Amount, "as much damage as that takes");
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.TrapSet || e.Type == GameEventType.Kill));
            Assert.IsTrue(st.Log.Skip(log).Any(l => l.Kind == LogKind.Damage && l.Msg.Contains("รับความเสียหาย 4 จาก You idiot. → HP 1")));
            CollectionAssert.AreEquivalent(new[] { mine.Uid, boss.Uid }, GameEngine.LegalTargets(st, 0, Idiot), "not a second time on the same monster");

            // one of the player's own
            Do(st, GameAction.Play(Give(st, 0, Idiot), mine.Uid));
            Assert.AreEqual(1, mine.Hp);

            // a boss: the owner's ruling of 2026-12-23, "monster" in a card text takes in a Boss
            Assert.Greater(boss.Hp, 1);
            Do(st, GameAction.Play(Give(st, 0, Idiot), boss.Uid));
            Assert.AreEqual(1, boss.Hp);
            Assert.AreSame(boss, st.GetUnit(boss.Uid));
            Assert.AreEqual(0, GameEngine.LegalTargets(st, 0, Idiot).Count);

            // a yellow Soul cannot use the red card
            st = Act(SoulColor.Yellow);
            foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            var no = GameEngine.Apply(st, GameAction.Play(Give(st, 0, Idiot), foe.Uid));
            Assert.IsFalse(no.Ok);
            Assert.AreEqual(SoulDefinition.TribeReason(CardTribe.Red), no.Reason);
            Assert.AreEqual(5, foe.Hp);
        }

        [Test]
        public void YouIdiot_TakesNoFieldBonus_IsDamageATrapCancels_AndDoesNothingToASoul()
        {
            // Strange Forest adds 1 to every damage: the monster is still left with 1 HP
            var st = Act();
            st.FieldCard = new CardInstance(9001, CardDatabase.StrangeForest);
            Assert.AreEqual(1, GameEngine.FieldBonus(st));
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Do(st, GameAction.Play(Give(st, 0, Idiot), foe.Uid));
            Assert.AreEqual(1, foe.Hp);
            Assert.AreSame(foe, st.GetUnit(foe.Uid));
            Assert.AreEqual(4, st.Events.Single(e => e.Type == GameEventType.Damage).Amount);

            // it is damage: Protect from killing of the other side cancels it, and heals
            st = Act();
            foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            foe.Hp = 3;
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, Protect));
            Do(st, GameAction.Play(Give(st, 0, Idiot), foe.Uid));
            Assert.AreEqual(5, foe.Hp);
            Assert.AreEqual(0, st.Players[1].Traps.Count);
            Assert.AreEqual(2, st.Events.Single(e => e.Type == GameEventType.DamageCancelled).Amount);

            // a trap that waits for a lethal hit stays face down: this hit never kills
            st = Act();
            foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, LastStand));
            Do(st, GameAction.Play(Give(st, 0, Idiot), foe.Uid));
            Assert.AreEqual(1, foe.Hp);
            Assert.AreEqual(1, st.Players[1].Traps.Count);

            // Wrong switch sends it to a Soul (there is nothing else): the card is spent and does nothing
            st = Act(SoulColor.Red, SoulColor.Yellow);
            foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, Switch));
            int log = st.Log.Count;
            Do(st, GameAction.Play(Give(st, 0, Idiot), foe.Uid));
            var moved = st.Events.Single(e => e.Type == GameEventType.Retarget);
            Assert.IsTrue(st.GetUnit(moved.Uid).IsSoul);
            Assert.AreEqual(5, foe.Hp);
            Assert.AreEqual(20, st.SoulOf(0).Hp); Assert.AreEqual(20, st.SoulOf(1).Hp);
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.Damage));
            Assert.AreEqual(7, st.Players[0].D);
            Assert.IsTrue(st.Log.Skip(log).Any(l => l.Msg == "You idiot. ไม่มีผลกับ " + GameEngine.UnitLabel(st, st.GetUnit(moved.Uid))));
        }

        [Test]
        public void Bot_UsesYouIdiot_OnTheEnemyMonsterThatLosesTheMost_AndKeepsItOtherwise()
        {
            var st = Act();
            st.Players[0].Hand.Clear();
            Put(st, 1, 0, 0, CardDatabase.Vegetoid);                 // 3 HP
            var big = Put(st, 1, 0, 4, CardDatabase.AnnoyingDog);    // 5 HP
            Put(st, 0, 3, 3, Hitter);                                // its own: never
            int iid = Give(st, 0, Idiot);
            var actions = BotTurn(st, new BotPlayer(1), Phase.Fight);
            var play = actions.Single(a => a.Type == ActionType.Play);
            Assert.AreEqual(iid, play.Iid);
            Assert.AreEqual(big.Uid, play.Target, string.Join(", ", actions));
            Assert.AreEqual(1, big.Hp);

            // an enemy monster that would lose less than BotPlayer.DownToWorth HP: the card stays in the hand
            st = Act();
            st.Players[0].Hand.Clear();
            Put(st, 1, 0, 0, CardDatabase.Loox);   // 2 HP
            Put(st, 0, 3, 3, Hitter);
            Give(st, 0, Idiot);
            actions = BotTurn(st, new BotPlayer(1), Phase.Fight);
            Assert.IsFalse(actions.Any(a => a.Type == ActionType.Play), string.Join(", ", actions));
            Assert.AreEqual(1, st.Players[0].Hand.Count);
        }

        // ---------- part 4.4: one event, one trap ----------
        [Test]
        public void ProtectPutDownFirst_TakesTheLethalHit_AndTheLethalTrapStaysFaceDown()
        {
            var st = Act();
            var p0 = st.Players[0];
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);   // 1/5
            mine.Hp = 2;
            SetTrap(st, Protect); SetTrap(st, LastStand);
            ToOtherFight(st);
            var foe = Put(st, 1, 2, 0, Hitter);   // ATK 5, straight at my dog
            int log = st.Log.Count;
            Do(st, GameAction.Attack(foe.Uid));
            Assert.AreEqual(5, mine.Hp, "the hit came to nothing and the dog has all its HP");
            Assert.AreSame(mine, st.GetUnit(mine.Uid));
            CollectionAssert.AreEqual(new[] { LastStand }, TrapCards(p0), "Last Stand still lies face down");
            Assert.AreEqual(Protect, p0.Actived.Last().Cid, "the one that took effect went to the Actived zone");
            CollectionAssert.AreEqual(new[] { GameEventType.Attack, GameEventType.TrapSprung, GameEventType.DamageCancelled, GameEventType.Heal }, EventTypes(st));
            var cancelled = st.Events.Single(e => e.Type == GameEventType.DamageCancelled);
            Assert.AreEqual(mine.Uid, cancelled.Uid); Assert.AreEqual(5, cancelled.Amount);
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword && l.Msg == "กับดักของ " + Me(st) + " ทำงาน: Protect from killing · ยกเลิกความเสียหาย 5 และ Annoying Dog ฟื้นฟูเต็ม (5/5)"));
            Assert.IsFalse(st.Log.Skip(log).Any(l => l.Kind == LogKind.Damage), "no damage line: there was no damage");
        }

        [Test]
        public void TheLethalTrapPutDownFirst_TakesTheLethalHit_AndProtectStaysFaceDown()
        {
            var st = Act();
            var p0 = st.Players[0];
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            mine.Hp = 2;
            SetTrap(st, LastStand); SetTrap(st, Protect);
            ToOtherFight(st);
            var foe = Put(st, 1, 2, 0, Hitter);
            int gold = st.Players[1].Gold;
            Do(st, GameAction.Attack(foe.Uid));
            Assert.AreEqual(1, mine.Hp, "left with 1 HP");
            Assert.AreSame(mine, st.GetUnit(mine.Uid), "still on the board");
            CollectionAssert.AreEqual(new[] { Protect }, TrapCards(p0));
            Assert.AreEqual(LastStand, p0.Actived.Last().Cid);
            Assert.AreEqual(0, p0.Killed.Count, "it did not die");
            Assert.AreEqual(gold, st.Players[1].Gold, "nothing died: no G");
            CollectionAssert.AreEqual(new[] { GameEventType.Attack, GameEventType.TrapSprung, GameEventType.Damage }, EventTypes(st));
            Assert.AreEqual(5, st.Events.Last().Amount, "the hit as it was dealt");
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword && l.Msg == "กับดักของ " + Me(st) + " ทำงาน: Last Stand · Annoying Dog เหลือ HP 1"));
            Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Damage && l.Msg.EndsWith("→ HP 1")));
        }

        [Test]
        public void TheLethalTrapPutDownFirst_AHitThatDoesNotKill_TurnsUpProtect()
        {
            var st = Act();
            var p0 = st.Players[0];
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);   // 5 HP
            SetTrap(st, LastStand); SetTrap(st, Protect);
            ToOtherFight(st);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);   // ATK 1
            Do(st, GameAction.Attack(foe.Uid));
            Assert.AreEqual(5, mine.Hp);
            CollectionAssert.AreEqual(new[] { LastStand }, TrapCards(p0), "Last Stand waits for a hit that kills");
            Assert.AreEqual(Protect, p0.Actived.Last().Cid);
            Assert.IsTrue(st.Events.Any(e => e.Type == GameEventType.DamageCancelled), "even a unit with all its HP: the hit is cancelled");
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.Heal), "nothing to heal");
        }

        [Test]
        public void TwoLethalTraps_TwoLethalHitsInOneTurn_TheFirstThenTheSecond()
        {
            var st = Act();
            var p0 = st.Players[0];
            var a = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            var b = Put(st, 0, 3, 1, CardDatabase.AnnoyingDog);
            a.Hp = 1; b.Hp = 1;
            int one = SetTrap(st, LastStand), two = SetTrap(st, LastStand);   // the same card twice: allowed
            ToOtherFight(st);
            var foeA = Put(st, 1, 2, 0, Hitter);
            var foeB = Put(st, 1, 2, 1, Hitter);
            Do(st, GameAction.Attack(foeA.Uid));
            Assert.AreEqual(one, st.Events.Single(e => e.Type == GameEventType.TrapSprung).Iid, "the first one put down");
            Assert.AreEqual(1, a.Hp);
            Assert.AreEqual(1, p0.Traps.Count, "one event, one trap");
            st.Events.Clear();
            Do(st, GameAction.Attack(foeB.Uid));
            Assert.AreEqual(two, st.Events.Single(e => e.Type == GameEventType.TrapSprung).Iid, "the next event, the next one");
            Assert.AreEqual(1, b.Hp);
            Assert.AreEqual(0, p0.Traps.Count);
            Assert.AreEqual(0, p0.Killed.Count);
        }

        [Test]
        public void WrongSwitch_OntoAnEnemyMonsterThatDies_ItsKilledEffectHappensAsUsual()
        {
            // my dog is attacked; the other units: the two Souls and the attacker's own Killed Dog (1 HP).
            // Whichever the seed sends the attack to, it lands there; on the Killed Dog, its Killed effect follows
            int ontoTheDog = 0;
            for (uint seed = 1; seed <= 30; seed++)
            {
                var st = Act(SoulColor.Yellow, seed: seed);
                var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
                SetTrap(st, Switch);
                ToOtherFight(st);
                var foe = Put(st, 1, 2, 0, Hitter);
                var bomb = Put(st, 1, 0, 4, KilledDog);   // Killed: 3 damage to my Soul
                int soul0 = st.SoulOf(0).Hp, soul1 = st.SoulOf(1).Hp;
                CollectionAssert.AreEquivalent(new[] { st.SoulOf(0).Uid, st.SoulOf(1).Uid, bomb.Uid }, GameEngine.RetargetPool(st, mine.Uid, foe.Uid));
                Do(st, GameAction.Attack(foe.Uid));
                var moved = st.Events.Single(e => e.Type == GameEventType.Retarget);
                Assert.AreEqual(mine.Uid, moved.FromUid);
                Assert.AreEqual(5, mine.Hp, "seed " + seed + ": the dog it was aimed at is not hit");
                Assert.AreNotEqual(foe.Uid, moved.Uid, "never the attacker itself");
                if (moved.Uid == bomb.Uid)
                {
                    ontoTheDog++;
                    Assert.IsNull(st.GetUnit(bomb.Uid), "seed " + seed);
                    Assert.AreEqual(KilledDog, st.Players[1].Killed.Last().Cid);
                    Assert.IsTrue(st.Events.Any(e => e.Type == GameEventType.KeywordTrigger && e.Keyword == CardKeyword.Killed && e.Uid == bomb.Uid), "its Killed effect");
                    Assert.AreEqual(soul0 - 3, st.SoulOf(0).Hp, "on my Soul");
                }
                else if (moved.Uid == st.SoulOf(1).Uid) Assert.AreEqual(soul1 - 5, st.SoulOf(1).Hp, "the attacker's own Soul");
                else Assert.AreEqual(soul0 - 5, st.SoulOf(0).Hp, "my Soul");
            }
            Assert.Greater(ontoTheDog, 0, "some seed sends it to the Killed Dog");
        }

        [Test]
        public void InTheTurnOfTheTrapsOwner_NoTrapTakesEffect()
        {
            var st = Act(SoulColor.Red);
            var p0 = st.Players[0];
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            mine.Hp = 2;
            SetTrap(st, Protect); SetTrap(st, LastStand);
            // my own Just Acting on my own dog: it dies, and no trap of mine turns up
            Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), mine.Uid));
            Assert.IsNull(st.GetUnit(mine.Uid));
            Assert.AreEqual(2, p0.Traps.Count);
            Assert.AreEqual(0, Sprung(st));
            // nor a hit from outside an action while it is my turn
            var other = Put(st, 0, 3, 1, CardDatabase.AnnoyingDog);
            GameEngine.ApplyDamage(st, other.Uid, 9, "test");
            Assert.IsNull(st.GetUnit(other.Uid));
            Assert.AreEqual(2, p0.Traps.Count);

            // Wrong switch: a yellow Soul aims its own card at its own Soul
            st = Act(SoulColor.Yellow);
            SetTrap(st, Switch);
            Do(st, GameAction.Play(Give(st, 0, CardDatabase.JustActing), st.SoulOf(0).Uid));
            Assert.AreEqual(18, st.SoulOf(0).Hp);
            Assert.AreEqual(1, st.Players[0].Traps.Count);
        }

        // ---------- part 8: the Souls are not saved ----------
        [Test]
        public void ALethalHitOnASoul_EndsTheGame_AndNoTrapTurnsUp()
        {
            var st = Act();
            var p0 = st.Players[0];
            SetTrap(st, LastStand); SetTrap(st, Protect);
            ToOtherFight(st);
            st.SoulOf(0).Hp = 3;
            var foe = Put(st, 1, 2, 2, Hitter);   // in the lane of my Soul (4,2)
            Do(st, GameAction.Attack(foe.Uid));
            Assert.AreEqual(1, st.Winner);
            Assert.AreEqual(0, st.SoulOf(0).Hp);
            Assert.AreEqual(2, p0.Traps.Count, "neither saves a Soul");
            Assert.AreEqual(0, Sprung(st));
        }

        [Test]
        public void AHitOnASoul_DoesNotTurnUpProtect()
        {
            var st = Act();
            var p0 = st.Players[0];
            SetTrap(st, Protect);
            ToOtherFight(st);
            var foe = Put(st, 1, 2, 2, Hitter);
            Do(st, GameAction.Attack(foe.Uid));
            Assert.AreEqual(15, st.SoulOf(0).Hp);
            CollectionAssert.AreEqual(new[] { Protect }, TrapCards(p0));
            Assert.AreEqual(0, Sprung(st));
        }

        [Test]
        public void AUnitALethalTrapSaves_IsNotDead_NoKilledZone_NoKilledEffect_NoG()
        {
            var st = Act();
            var p0 = st.Players[0];
            var bomb = Put(st, 0, 3, 0, KilledDog);   // 1 HP, Killed: 3 damage to the Soul of the other side
            SetTrap(st, LastStand);
            ToOtherFight(st);
            var foe = Put(st, 1, 2, 0, Hitter);
            int gold = st.Players[1].Gold, soul1 = st.SoulOf(1).Hp;
            Do(st, GameAction.Attack(foe.Uid));
            Assert.AreSame(bomb, st.GetUnit(bomb.Uid));
            Assert.AreEqual(1, bomb.Hp);
            Assert.AreEqual(0, p0.Killed.Count, "not in the Killed zone");
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.Kill), "no kill");
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.KeywordTrigger && e.Keyword == CardKeyword.Killed), "no Killed effect");
            Assert.AreEqual(soul1, st.SoulOf(1).Hp, "the Killed effect did not hit the bot's Soul");
            Assert.AreEqual(gold, st.Players[1].Gold, "no G for a kill that did not happen");
            Assert.AreEqual(0, st.KilledQueue.Count);
        }

        [Test]
        public void TheHeartTraps_GuardABoss_TheLethalOneOnlyWithTrapSavesBoss()
        {
            foreach (bool saves in new[] { true, false })
            {
                var st = Act(rules: new Rules { TrapSavesBoss = saves });
                var p0 = st.Players[0];
                var boss = Put(st, 0, 3, 0, CardDatabase.BiggerAnnoyingDog, UnitKind.Boss);
                boss.Hp = 2;
                SetTrap(st, LastStand);
                ToOtherFight(st);
                var foe = Put(st, 1, 2, 0, Hitter);
                Do(st, GameAction.Attack(foe.Uid));
                if (saves)
                {
                    Assert.AreEqual(1, boss.Hp, "Rules.TrapSavesBoss (the default): a boss is saved");
                    Assert.AreEqual(0, p0.Traps.Count);
                }
                else
                {
                    Assert.IsNull(st.GetUnit(boss.Uid), "without it the boss dies");
                    Assert.AreEqual(1, p0.Traps.Count, "and the trap waits on");
                }
            }
            // Protect: a boss too
            var s2 = Act();
            var b2 = Put(s2, 0, 3, 0, CardDatabase.BiggerAnnoyingDog, UnitKind.Boss);
            b2.Hp = 1;
            SetTrap(s2, Protect);
            ToOtherFight(s2);
            Do(s2, GameAction.Attack(Put(s2, 1, 2, 0, Hitter).Uid));
            Assert.AreEqual(b2.MaxHp, b2.Hp);
        }

        // ---------- Wrong switch ----------
        [Test]
        public void WrongSwitch_NeverTheTargetNorTheSource_TheSameSeedTheSameUnit_AndFamousPicksNothing()
        {
            var landed = new HashSet<string>();
            for (uint seed = 1; seed <= 20; seed++)
            {
                string first = null;
                for (int again = 0; again < 2; again++)
                {
                    var st = Act(SoulColor.Yellow, seed: seed);
                    var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
                    var star = Put(st, 1, 0, 4, FamousDog);   // Famous: any picking must take it. A random target is not picked
                    var fear = Put(st, 0, 5, 4, FearDog);
                    SetTrap(st, Switch);
                    ToOtherFight(st);
                    var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);   // ATK 1
                    var pool = GameEngine.RetargetPool(st, mine.Uid, foe.Uid);
                    CollectionAssert.AreEquivalent(new[] { st.SoulOf(0).Uid, st.SoulOf(1).Uid, star.Uid, fear.Uid }, pool, "every other unit, Fear and Famous alike");
                    CollectionAssert.AreEqual(pool.OrderBy(x => x).ToList(), pool, "by uid");
                    Do(st, GameAction.Attack(foe.Uid));
                    var moved = st.Events.Single(e => e.Type == GameEventType.Retarget);
                    var to = st.GetUnit(moved.Uid);
                    Assert.AreNotEqual(mine.Uid, moved.Uid, "seed " + seed + ": not the unit it was aimed at");
                    Assert.AreNotEqual(foe.Uid, moved.Uid, "seed " + seed + ": not the attacker");
                    CollectionAssert.Contains(pool, moved.Uid);
                    Assert.AreEqual(5, mine.Hp);
                    Assert.AreEqual(to.MaxHp - 1, to.Hp, "seed " + seed + ": the attack lands on the new target, in full");
                    Assert.AreEqual((mine.Row, mine.Col), (moved.FromR, moved.FromC));
                    Assert.AreEqual((to.Row, to.Col), (moved.R, moved.C));
                    string label = GameEngine.UnitLabel(st, to);
                    Assert.IsTrue(st.Log.Any(l => l.Kind == LogKind.Keyword
                        && l.Msg == "กับดักของ " + Me(st) + " ทำงาน: Wrong switch · เป้าหมายเปลี่ยนจาก Annoying Dog (" + Me(st) + ") เป็น " + label), label);
                    if (again == 0) { first = label; landed.Add(label); }
                    else Assert.AreEqual(first, label, "seed " + seed + ": the same seed, the same unit");
                }
            }
            Assert.Greater(landed.Count, 1, "different seeds, different units: " + string.Join(", ", landed));
            Assert.IsTrue(landed.Any(l => !l.StartsWith("Famous Dog")), "Famous does not draw it");
        }

        [Test]
        public void WrongSwitch_TheYellowShot_ThePurpleBan_ACard_AnItem_AndAShowOff()
        {
            // the yellow Soul shoots my dog: the shot goes elsewhere, never back to that Soul
            var st = Act(SoulColor.Yellow, SoulColor.Yellow);
            var mine = Put(st, 0, 3, 2, CardDatabase.AnnoyingDog);   // in the lane of the bot's Soul (1,2)
            var other = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            SetTrap(st, Switch);
            ToOtherFight(st);
            CollectionAssert.AreEquivalent(new[] { st.SoulOf(0).Uid, other.Uid }, GameEngine.RetargetPool(st, mine.Uid, st.SoulOf(1).Uid));
            Do(st, GameAction.SoulShoot());
            Assert.AreEqual(5, mine.Hp);
            var moved = st.Events.Single(e => e.Type == GameEventType.Retarget);
            Assert.IsTrue(moved.Uid == st.SoulOf(0).Uid || moved.Uid == other.Uid);
            Assert.IsTrue(st.Events.Any(e => e.Type == GameEventType.Damage && e.Uid == moved.Uid), "the shot hits the new target");

            // the purple Soul forbids my dog to move: the ban lands on the new target
            st = Act(SoulColor.Yellow, SoulColor.Purple);
            mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            SetTrap(st, Switch);
            ToOtherFight(st);
            Do(st, GameAction.SoulPurple(Give(st, 1, CardDatabase.AnnoyingDog), null, mine.Uid));
            moved = st.Events.Single(e => e.Type == GameEventType.Retarget);
            Assert.AreNotEqual(st.SoulOf(1).Uid, moved.Uid, "not the purple Soul itself");
            Assert.IsFalse(GameEngine.IsRootedForNow(st, mine), "my dog may move");
            Assert.IsTrue(GameEngine.IsRootedForNow(st, st.GetUnit(moved.Uid)), "the new target may not");
            Assert.AreEqual(moved.Uid, st.Events.Single(e => e.Type == GameEventType.Rooted).Uid);

            // a card: Just Acting on my Soul (a card has no source: anything but my Soul)
            st = Act(SoulColor.Yellow);
            var dog = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            SetTrap(st, Switch);
            ToOtherAct(st);
            Do(st, GameAction.Play(Give(st, 1, CardDatabase.JustActing), st.SoulOf(0).Uid));
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            moved = st.Events.Single(e => e.Type == GameEventType.Retarget);
            Assert.IsTrue(moved.Uid == dog.Uid || moved.Uid == st.SoulOf(1).Uid);
            Assert.IsTrue(st.Events.Any(e => e.Type == GameEventType.Damage && e.Uid == moved.Uid && e.Amount == 2));

            // an item of the bag aimed at my dog
            st = Act(SoulColor.Yellow);
            dog = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            SetTrap(st, Switch);
            ToOtherAct(st);
            var zap = new CardInstance(st.NextIid++, Zap);
            st.Players[1].Bag.Add(zap);
            Do(st, GameAction.UseItem(zap.Iid, dog.Uid));
            Assert.AreEqual(5, dog.Hp);
            Assert.AreEqual(1, st.Events.Count(e => e.Type == GameEventType.Retarget));

            // the Show off of a unit that is summoned, aimed at my Soul: never the unit that came in
            st = Act(SoulColor.Yellow);
            SetTrap(st, Switch);
            ToOtherAct(st);
            Do(st, GameAction.Summon(Give(st, 1, ShowDog), 2, 0, st.SoulOf(0).Uid));
            var came = st.UnitAt(2, 0);
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            moved = st.Events.Single(e => e.Type == GameEventType.Retarget);
            Assert.AreEqual(st.SoulOf(1).Uid, moved.Uid, "the only other unit: the bot's own Soul");
            Assert.AreEqual(came.MaxHp, came.Hp);
            Assert.AreEqual(18, st.SoulOf(1).Hp);
        }

        [Test]
        public void WrongSwitch_WaitsWhenNothingElseCanBeHit_AndForWhatPicksNoTarget()
        {
            // the yellow Soul shoots my Soul, and there is no other unit: no new target, the trap waits
            var st = Act(SoulColor.Yellow, SoulColor.Yellow);
            SetTrap(st, Switch);
            ToOtherFight(st);
            Assert.AreEqual(0, GameEngine.RetargetPool(st, st.SoulOf(0).Uid, st.SoulOf(1).Uid).Count);
            Do(st, GameAction.SoulShoot());
            Assert.AreEqual(1, st.Players[0].Traps.Count);
            Assert.Less(st.SoulOf(0).Hp, 20, "the shot hits my Soul");

            // Toriel hits every unit: nobody picked a target
            st = Act(SoulColor.Yellow);
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            SetTrap(st, Switch);
            ToOtherFight(st);
            var toriel = Put(st, 1, 2, 4, CardDatabase.Toriel, UnitKind.Boss);
            st.Players[1].Boss.Revealed = true; st.Players[1].Boss.Summoned = true;
            Assert.IsTrue(GameEngine.AttacksAll(st, toriel));
            Do(st, GameAction.Attack(toriel.Uid));
            Assert.Less(mine.Hp, mine.MaxHp, "hit with the rest");
            Assert.AreEqual(1, st.Players[0].Traps.Count, "Wrong switch waits");
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.Retarget));
        }

        // ---------- part 9: the knobs ----------
        [Test]
        public void TheKnobs_MaxTraps_SprungTrapToKilled_RetargetExcludesSource_RetargetOnCardEffects_RetargetSkipsFear()
        {
            // the defaults of part 9
            var rules = new Rules();
            Assert.AreEqual(0, rules.MaxTraps, "as many as the D pays for");
            Assert.IsFalse(rules.SprungTrapToKilled, "to the Actived zone");
            Assert.IsTrue(rules.TrapSavesBoss);
            Assert.IsTrue(rules.RetargetExcludesSource);
            Assert.IsTrue(rules.RetargetOnCardEffects);
            Assert.IsFalse(rules.RetargetSkipsFear);

            var st = Act(rules: new Rules { MaxTraps = 1 });
            SetTrap(st, LastStand);
            var res = GameEngine.Apply(st, GameAction.Play(Give(st, 0, Protect)));
            Assert.IsFalse(res.Ok);
            Assert.AreEqual(GameEngine.TrapLimitReason(1), res.Reason);
            Assert.AreEqual(7, st.Players[0].D);

            st = Act(rules: new Rules { SprungTrapToKilled = true });
            var mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            SetTrap(st, Protect);
            ToOtherFight(st);
            Do(st, GameAction.Attack(Put(st, 1, 2, 0, Hitter).Uid));
            Assert.AreEqual(Protect, st.Players[0].Killed.Last().Cid, "Rules.SprungTrapToKilled: into the Killed zone");
            Assert.AreEqual(5, mine.Hp);

            st = Act(SoulColor.Yellow, rules: new Rules { RetargetExcludesSource = false });
            mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            CollectionAssert.Contains(GameEngine.RetargetPool(st, mine.Uid, foe.Uid), foe.Uid, "the attacker may be hit by its own attack");

            st = Act(SoulColor.Yellow, rules: new Rules { RetargetOnCardEffects = false });
            SetTrap(st, Switch);
            ToOtherAct(st);
            Do(st, GameAction.Play(Give(st, 1, CardDatabase.JustActing), st.SoulOf(0).Uid));
            Assert.AreEqual(18, st.SoulOf(0).Hp, "a card effect is not sent elsewhere");
            Assert.AreEqual(1, st.Players[0].Traps.Count);

            st = Act(SoulColor.Yellow, rules: new Rules { RetargetSkipsFear = true });
            mine = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            var fear = Put(st, 1, 0, 0, FearDog);
            CollectionAssert.DoesNotContain(GameEngine.RetargetPool(st, mine.Uid, 0), fear.Uid);
        }

        // ---------- part 8: the starter deck of set 1 ----------
        [Test]
        public void TheTestDeck_TakesTheHeartCardsOfTheSoul_InPlaceOfJustActing()
        {
            var test1 = DeckList.CreateTest1();
            Assert.IsTrue(test1.heartCards);
            int CountOf(DeckList d, float cid) => d.main.Where(e => e.cid == cid).Sum(e => e.count);

            var red = test1.ForSoul(SoulColor.Red);
            Assert.AreEqual(DeckList.MainSize, red.MainCount, "still 30 cards");
            Assert.AreEqual(CountOf(test1, CardDatabase.JustActing) - 4, CountOf(red, CardDatabase.JustActing));
            Assert.AreEqual(2, CountOf(red, Idiot)); Assert.AreEqual(2, CountOf(red, Protect)); Assert.AreEqual(0, CountOf(red, Switch));
            var yellow = test1.ForSoul(SoulColor.Yellow);
            Assert.AreEqual(DeckList.MainSize, yellow.MainCount);
            Assert.AreEqual(CountOf(test1, CardDatabase.JustActing) - 2, CountOf(yellow, CardDatabase.JustActing));
            Assert.AreEqual(2, CountOf(yellow, Switch)); Assert.AreEqual(0, CountOf(yellow, Idiot));
            foreach (var soul in new[] { SoulColor.Purple, SoulColor.Green, SoulColor.Cyan })
                Assert.AreSame(test1, test1.ForSoul(soul), soul + ": no heart cards yet");
            Assert.IsFalse(red.heartCards, "dealt once");
            var mock = DeckList.CreateDefault();
            Assert.AreSame(mock, mock.ForSoul(SoulColor.Red), "the mock deck stays as it is");
            Assert.AreEqual(test1.ItemCount, red.ItemCount);
            CollectionAssert.AreEqual(test1.fieldPlayer0, red.fieldPlayer0);
            Assert.AreEqual(test1.boss, red.boss);

            // a game on it: each player gets the heart cards of their own Soul
            var st = GameEngine.CreateGame(new GameOptions { Seed = 5, Decks = DeckList.CreateTest1(), Souls = new[] { SoulColor.Red, SoulColor.Yellow } });
            int Held(int p, float cid) => st.Players[p].Deck.Concat(st.Players[p].Hand).Count(c => c.Cid == cid);
            Assert.AreEqual(2, Held(0, Idiot)); Assert.AreEqual(2, Held(0, Protect)); Assert.AreEqual(0, Held(0, Switch));
            Assert.AreEqual(2, Held(1, Switch)); Assert.AreEqual(0, Held(1, Idiot));
            Assert.AreEqual(2, Held(0, CardDatabase.JustActing)); Assert.AreEqual(4, Held(1, CardDatabase.JustActing));
            Assert.AreEqual(2, CountOf(st.PlayerDecks[0], Idiot));
            BotVsBotSimulation.CheckInvariants(st);

            // a card library without one of them cannot run the test deck
            var lib = UnityEngine.ScriptableObject.CreateInstance<CardLibrary>();
            var all = CardDatabase.CreateDefault().All.ToList();
            try
            {
                lib.cards = all.Where(c => c.cardId != Switch).ToList();
                Assert.AreEqual(0, lib.FindProblems(DeckList.CreateDefault()).Count, "the mock deck has no heart cards");
                var problems = lib.FindProblems(DeckList.CreateTest1());
                Assert.IsTrue(problems.Any(p => p.StartsWith("the main deck of a Yellow Soul uses Card ID 117")), string.Join("\n", problems));
                lib.cards = all;
                Assert.AreEqual(0, lib.FindProblems(DeckList.CreateTest1()).Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(lib);
                foreach (var c in all) UnityEngine.Object.DestroyImmediate(c);
            }
        }

        // ---------- part 7: the bot ----------
        private static List<GameAction> BotTurn(GameState st, BotPlayer bot, Phase until)
        {
            var actions = new List<GameAction>();
            int me = st.Current;
            for (int i = 0; i < 40 && st.Current == me && st.Phase != until && !st.Winner.HasValue; i++)
            {
                var a = bot.Step(st);
                actions.Add(a);
                Do(st, a);
            }
            return actions;
        }

        [Test]
        public void Bot_PutsDownARedTrap_AfterItsMonster_AndOnlyWithAMonsterToGuard()
        {
            var st = Act();
            var p0 = st.Players[0];
            p0.Hand.Clear();
            int dog = Give(st, 0, CardDatabase.AnnoyingDog);
            int guard = Give(st, 0, Protect);
            var actions = BotTurn(st, new BotPlayer(1), Phase.Fight);
            int summon = actions.FindIndex(a => a.Type == ActionType.Summon && a.Iid == dog);
            int trap = actions.FindIndex(a => a.Type == ActionType.Play && a.Iid == guard);
            Assert.GreaterOrEqual(summon, 0, string.Join(", ", actions));
            Assert.Greater(trap, summon, "the trap after the monster: " + string.Join(", ", actions));
            Assert.AreEqual(GameAction.NoTarget, actions[trap].Target);
            CollectionAssert.AreEqual(new[] { Protect }, TrapCards(p0));

            // nothing worth guarding: the card stays in the hand
            st = Act();
            st.Players[0].Hand.Clear();
            Give(st, 0, Protect);
            actions = BotTurn(st, new BotPlayer(1), Phase.Fight);
            Assert.IsFalse(actions.Any(a => a.Type == ActionType.Play), string.Join(", ", actions));
            Assert.IsFalse(BotPlayer.TrapWorthSetting(st, st.Players[0], st.Players[1], st.Cards[Protect]));
            Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            Assert.IsTrue(BotPlayer.TrapWorthSetting(st, st.Players[0], st.Players[1], st.Cards[Protect]), "a monster worth 1 D");

            // a yellow Soul never tries the red cards
            st = Act(SoulColor.Yellow);
            st.Players[0].Hand.Clear();
            Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            Put(st, 1, 0, 0, CardDatabase.AnnoyingDog);   // something You idiot. could be used on
            Give(st, 0, Idiot); Give(st, 0, Protect);
            actions = BotTurn(st, new BotPlayer(1), Phase.Fight);
            Assert.IsFalse(actions.Any(a => a.Type == ActionType.Play), string.Join(", ", actions));
            Assert.AreEqual(2, st.Players[0].Hand.Count);
        }

        [Test]
        public void Bot_PutsDownWrongSwitch_WhenItsSoulIsThreatened_OrTheEnemyHasTwoMonsters()
        {
            var st = Act(SoulColor.Yellow);
            var me = st.Players[0]; var en = st.Players[1];
            var swap = st.Cards[Switch];
            Put(st, 1, 0, 0, CardDatabase.AnnoyingDog);   // out of the lane of my Soul
            Assert.AreEqual(0, GameEngine.ThreatsToSoul(st, 0).Count);
            Assert.IsFalse(BotPlayer.TrapWorthSetting(st, me, en, swap), "one enemy monster, no threat");
            Put(st, 1, 0, 4, CardDatabase.AnnoyingDog);
            Assert.IsTrue(BotPlayer.TrapWorthSetting(st, me, en, swap), "two enemy monsters");

            st = Act(SoulColor.Yellow);
            Put(st, 1, 2, 2, CardDatabase.AnnoyingDog);   // in the lane of my Soul
            Assert.Greater(GameEngine.ThreatsToSoul(st, 0).Count, 0);
            Assert.IsTrue(BotPlayer.TrapWorthSetting(st, st.Players[0], st.Players[1], st.Cards[Switch]), "a threat to the Soul");
            st.Players[0].Hand.Clear();
            int iid = Give(st, 0, Switch);
            var actions = BotTurn(st, new BotPlayer(1), Phase.Fight);
            Assert.IsTrue(actions.Any(a => a.Type == ActionType.Play && a.Iid == iid), string.Join(", ", actions));
        }

        [Test]
        public void Bot_AgainstTrapsFaceDown_AttacksWithItsWeakestFirst_WhateverTheyAre()
        {
            GameAction FirstAttack(float[] enemyTraps)
            {
                var st = Act();
                foreach (float cid in enemyTraps) st.Players[1].Traps.Add(new CardInstance(st.NextIid++, cid));
                Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);   // ATK 1
                Put(st, 0, 3, 1, Hitter);                     // ATK 5
                Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
                Put(st, 1, 2, 1, CardDatabase.AnnoyingDog);
                Do(st, GameAction.EndAct());
                var bot = new BotPlayer(1);
                for (int i = 0; i < 10; i++)
                {
                    var a = bot.Step(st);
                    if (a.Type == ActionType.Attack) return a;
                    Do(st, a);
                }
                Assert.Fail("no attack");
                return null;
            }
            var calm = FirstAttack(new float[0]);
            var baited = FirstAttack(new[] { Protect });
            var other = FirstAttack(new[] { Switch });
            Assert.AreNotEqual(calm.Uid, baited.Uid);
            // the units are put down in the same order in every game: the uids say which is which
            var probe = Act();
            int weakUid = probe.NextUid, strongUid = probe.NextUid + 1;
            Assert.AreEqual(strongUid, calm.Uid, "no trap: the strongest first");
            Assert.AreEqual(weakUid, baited.Uid, "a trap face down: the weakest springs it");
            Assert.AreEqual(baited.Uid, other.Uid, "which trap lies there makes no difference: the bot knows only how many");
        }

        // ---------- part 8: bot against bot ----------
        [Test]
        public void BotAgainstBot_EveryPairOfSouls_OnTheTestDeck_EveryHeartCardTakesEffect()
        {
            const int GamesPerPair = 4;
            var fired = new Dictionary<float, int> { { Protect, 0 }, { Switch, 0 } };
            int games = 0, retargets = 0, cancels = 0, idiots = 0;
            foreach (var a in SoulDefinition.All)
                foreach (var b in SoulDefinition.All)
                {
                    var stats = new SimulationStats();
                    var souls = new[] { a.Color, b.Color };
                    for (int g = 0; g < GamesPerPair; g++)
                        BotVsBotSimulation.PlayGame(BotVsBotTests.FirstSeed + (uint)g, stats, souls: souls, decks: DeckList.CreateTest1(),
                            after: (st, act, res) =>
                            {
                                foreach (var e in st.Events)
                                {
                                    if (e.Type == GameEventType.TrapSprung && fired.ContainsKey(e.Cid)) fired[e.Cid]++;
                                    if (e.Type == GameEventType.Retarget) retargets++;
                                    if (e.Type == GameEventType.DamageCancelled) cancels++;
                                }
                                // one event, one trap: no action turns up two of one player's traps
                                // (a Killed effect is an event of its own, and may turn up its own)
                                if (st.Events.Count(e => e.Type == GameEventType.KeywordTrigger) == 0)
                                    for (int p = 0; p < 2; p++)
                                        Assert.LessOrEqual(st.Events.Count(e => e.Type == GameEventType.TrapSprung && e.Player == p), 1, act.ToString());
                                // You idiot. is used, not put down: a red Soul's, on a monster
                                if (res.Ok && act.Type == ActionType.Play && st.Players.Any(p => p.Actived.Any(c => c.Iid == act.Iid && c.Cid == Idiot)))
                                {
                                    idiots++;
                                    Assert.IsFalse(st.Players.Any(p => p.Traps.Any(c => c.Cid == Idiot)), "never face down");
                                }
                                // the bot never plays a card of another Soul
                                if (res.Ok && act.Type == ActionType.Play)
                                    Assert.IsFalse(st.Players.Any(p => p.Traps.Concat(p.Actived).Any(c => c.Iid == act.Iid
                                        && !SoulDefinition.Allows(st.Cards[c.Cid].tribe, p.Soul))), act.ToString());
                            });
                    foreach (var line in stats.ErrorLines) TestContext.WriteLine(a.Color + " vs " + b.Color + ": " + line);
                    Assert.AreEqual(0, stats.ActionErrors, a.Color + " vs " + b.Color + ": the bot never produces an action the engine rejects");
                    games += stats.Games;
                }
            Assert.Greater(idiots, 0, "You idiot. was used in these games");
            TestContext.WriteLine(games + " games: You idiot. used " + idiots + " times, Protect from killing " + fired[Protect] + ", Wrong switch " + fired[Switch]
                + " (" + retargets + " targets sent elsewhere, " + cancels + " hits cancelled)");
            Assert.AreEqual(SoulDefinition.Count * SoulDefinition.Count * GamesPerPair, games, "25 pairs");
            foreach (var kv in fired) Assert.Greater(kv.Value, 0, CardDatabase.CreateDefault()[kv.Key].cardName + " took effect in these games");
        }
    }
}
