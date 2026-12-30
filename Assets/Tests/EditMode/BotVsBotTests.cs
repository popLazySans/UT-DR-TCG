// BotVsBotTests.cs — port of test.js: 200 seeded bot-vs-bot games, every
// action followed by the same invariant checks (board/unit consistency, HP
// range, D range, units in own zone, 40-card conservation excluding the boss).
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class BotVsBotTests
    {
        public const int Games = 200;
        public const uint FirstSeed = 1000;   // test.js: seed = 1000 + g

        [Test]
        public void TwoHundredSeededGames_HoldAllInvariants()
        {
            var stats = BotVsBotSimulation.Run(Games, FirstSeed);
            TestContext.WriteLine(stats.ToString());
            foreach (var line in stats.ErrorLines) TestContext.WriteLine(line);

            Assert.AreEqual(Games, stats.Games, "every game must finish or hit the turn limit");
            Assert.AreEqual(0, stats.ActionErrors, "the bot must never produce an action the engine rejects");
            Assert.Greater(stats.Wins[0] + stats.Wins[1], 0, "at least some games must be decided");
            Assert.Greater(stats.BossSummonedGames, 0, "the boss must come out in some games");
        }

        [Test]
        public void SampleGame_Seed7_ProducesLog()
        {
            var st = BotVsBotSimulation.PlayGame(7);
            Assert.Greater(st.Log.Count, 70);
            for (int i = 0; i < 70; i++) TestContext.WriteLine(st.Log[i].ToString());
            TestContext.WriteLine("... total " + st.Log.Count + " log lines, winner " + st.Winner + " at turn " + st.TurnNumber);
        }

        [Test]
        public void SameSeed_SameGame()
        {
            var a = BotVsBotSimulation.PlayGame(123);
            var b = BotVsBotSimulation.PlayGame(123);
            Assert.AreEqual(a.Log.Count, b.Log.Count);
            for (int i = 0; i < a.Log.Count; i++) Assert.AreEqual(a.Log[i].Msg, b.Log[i].Msg, "log line " + i);
            Assert.AreEqual(a.Winner, b.Winner);
        }
    }

    [TestFixture]
    public class EngineTests
    {
        [Test]
        public void Mulberry32_MatchesJsSequence()
        {
            // node: mulberry32(42)() x3 — same generator as engine.js
            var r = new Mulberry32(42);
            Assert.AreEqual(0.6011037519201636, r.NextDouble());
            Assert.AreEqual(0.44829055899754167, r.NextDouble());
            Assert.AreEqual(0.8524657934904099, r.NextDouble());
        }

        [Test]
        public void CardDatabase_MatchesCardsJs()
        {
            // the mock cards written in code (the card assets were created from it and may be edited since); set 1 is in CardSet1Tests,
            // the Field cards Ruins and Toriel's Home in FieldTests
            var db = CardDatabase.CreateDefault();
            Assert.AreEqual(7 + CardDatabase.Set1.Length + 3 + CardDatabase.HeartCards.Length + CardDatabase.HeartActions.Length + 4, db.Count);   // + the three heart cards of TRAPS.md, the heart Actions (the sixteen of ACTIONS.md and Kill or be Killed), the token and the three items
            var dog = db[CardDatabase.AnnoyingDog];
            Assert.AreEqual(CardType.Monster, dog.cardType); Assert.AreEqual(1, dog.Cost); Assert.AreEqual(1, dog.atk); Assert.AreEqual(5, dog.hp);
            var ja = db[CardDatabase.JustActing];
            Assert.AreEqual(CardType.Action, ja.cardType); Assert.AreEqual(2, ja.Cost); Assert.AreEqual(EffectKind.Damage, ja.effectKind); Assert.AreEqual(2, ja.effectAmount); Assert.AreEqual(EffectTarget.Any, ja.effectTarget);
            Assert.AreEqual(1, db[CardDatabase.StrangeForest].bonusDamage);
            Assert.AreEqual(0, db[CardDatabase.Blank].bonusDamage);
            Assert.IsFalse(db[CardDatabase.Blank].HasCost);
            Assert.AreEqual(EffectKind.HealFull, db[CardDatabase.Pie].effectKind);
            var bone = db[CardDatabase.DogBone];
            Assert.AreEqual(EffectKind.Heal, bone.effectKind); Assert.AreEqual(1, bone.effectAmount); Assert.AreEqual(EffectTarget.Ally, bone.effectTarget);
            var boss = db[CardDatabase.BiggerAnnoyingDog];
            Assert.AreEqual(CardType.Boss, boss.cardType); Assert.AreEqual(2, boss.Cost); Assert.AreEqual(2, boss.atk); Assert.AreEqual(10, boss.hp);
            Assert.AreEqual(RequirementKind.SummonCount, boss.requirementKind); Assert.AreSame(dog, boss.requirementCard); Assert.AreEqual(2, boss.requirementCount);

            var decks = DeckList.CreateDefault();
            Assert.AreEqual(30, decks.MainCount);
            Assert.AreEqual(10, decks.ItemCount);
            Assert.AreEqual(3, decks.fieldPlayer0.Count);
            Assert.AreEqual(3, decks.fieldPlayer1.Count);
        }

        [Test]
        public void CreateGame_DealsLikeThePrototype()
        {
            // the prototype's deal: an item into the hand as well (the item shop off)
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Rules = new Rules { ItemShop = false } });
            Assert.AreEqual(1, st.TurnNumber);
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(0, st.Current);
            foreach (var p in st.Players)
            {
                Assert.AreEqual(6, p.Hand.Count, "5 from main deck + 1 item");
                Assert.AreEqual(25, p.Deck.Count);
                Assert.AreEqual(9, p.ItemDeck.Count);
                Assert.IsFalse(p.Boss.Revealed);
            }
            // with the item shop (the default) no item comes from the deck: an empty item deck, an empty bag, 0 G; nothing else changes
            var menu = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            for (int i = 0; i < 2; i++)
            {
                var p = menu.Players[i];
                Assert.AreEqual(5, p.Hand.Count, "5 from the main deck, no item");
                Assert.AreEqual(25, p.Deck.Count);
                Assert.AreEqual(0, p.ItemDeck.Count, "items come from the shop");
                Assert.AreEqual(0, p.Bag.Count, "the bag starts empty");
                Assert.AreEqual(0, p.Gold, "everyone starts with 0 G");
                for (int k = 0; k < 5; k++)
                    Assert.AreEqual(st.Players[i].Hand[k].Cid, p.Hand[k].Cid, "the same hand: the deal draws the same random numbers");
            }
            Assert.AreEqual(5, st.FieldDeck.Count, "6 field cards minus the one face up");
            Assert.IsNotNull(st.FieldCard);
            Assert.AreEqual(1, st.Players[0].MaxD); Assert.AreEqual(1, st.Players[0].D);
            Assert.AreEqual(0, st.Players[1].MaxD);
            var s0 = st.SoulOf(0); var s1 = st.SoulOf(1);
            Assert.AreEqual(20, s0.Hp); Assert.AreEqual(4, s0.Row); Assert.AreEqual(2, s0.Col);
            Assert.AreEqual(20, s1.Hp); Assert.AreEqual(1, s1.Row); Assert.AreEqual(2, s1.Col);
            Assert.AreEqual(2, st.Units.Count);
        }

        [Test]
        public void FirstTurn_EndActEndsTheTurn_NoFightPhase()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            var res = GameEngine.Apply(st, GameAction.EndAct());
            Assert.IsTrue(res.Ok);
            Assert.AreEqual(2, st.TurnNumber);
            Assert.AreEqual(1, st.Current);
            Assert.AreEqual(Phase.Draw, st.Phase);
            Assert.IsFalse(GameEngine.Apply(st, GameAction.EndAct()).Ok, "cannot end act during draw phase");
            Assert.IsTrue(GameEngine.Apply(st, GameAction.Draw(DrawSource.Deck)).Ok);
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.IsTrue(GameEngine.Apply(st, GameAction.EndAct()).Ok);
            Assert.AreEqual(Phase.Fight, st.Phase, "from turn 2 on, endAct enters the fight phase");
        }

        [Test]
        public void LineAttack_HitsFirstEnemyInColumn_AndSummonSicknessApplies()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            // force a monster into P0's hand (conservation is not checked here)
            st.Players[0].Hand.Insert(0, new CardInstance(900, CardDatabase.AnnoyingDog));
            var summon = GameEngine.Apply(st, GameAction.Summon(900, 3, 2));   // straight below the enemy soul at (1,2)
            Assert.IsTrue(summon.Ok, summon.Reason);
            int dogUid = summon.Uid;
            Assert.AreEqual(0, st.Players[0].D);
            Assert.IsFalse(GameEngine.Apply(st, GameAction.Attack(dogUid)).Ok, "turn 1 has no fight phase");

            GameEngine.Apply(st, GameAction.EndAct());                       // -> P1 turn 2
            GameEngine.Apply(st, GameAction.Draw(DrawSource.Deck));
            GameEngine.Apply(st, GameAction.EndAct());
            GameEngine.Apply(st, GameAction.EndTurn());                      // -> P0 turn 3
            GameEngine.Apply(st, GameAction.Draw(DrawSource.Deck));
            GameEngine.Apply(st, GameAction.EndAct());
            Assert.AreEqual(Phase.Fight, st.Phase);

            var target = GameEngine.FindAttackTarget(st, dogUid);
            Assert.IsNotNull(target);
            Assert.AreEqual(st.Players[1].SoulUid, target.Uid, "line attack passes the empty cell (2,2) and hits the soul");
            var path = GameEngine.AttackPath(st, dogUid);
            Assert.AreEqual(2, path.Count);

            int bonus = GameEngine.FieldBonus(st);
            var atk = GameEngine.Apply(st, GameAction.Attack(dogUid));
            Assert.IsTrue(atk.Ok, atk.Reason);
            Assert.AreEqual(20 - 1 - bonus, st.SoulOf(1).Hp);
            Assert.IsFalse(GameEngine.Apply(st, GameAction.Attack(dogUid)).Ok, "one action per unit per turn");
            Assert.IsTrue(GameEngine.ThreatsToSoul(st, 1).Count == 1);
            Assert.IsTrue(GameEngine.IsCellThreatened(st, 1, 1, 2));
        }

        [Test]
        public void Monsters_CannotCrossTheMidline_ByDefault()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            st.Players[0].Hand.Insert(0, new CardInstance(900, CardDatabase.AnnoyingDog));
            int uid = GameEngine.Apply(st, GameAction.Summon(900, 3, 0)).Uid;
            foreach (var cell in GameEngine.MoveCells(st, uid)) Assert.IsTrue(cell.r >= 3, "cell " + cell + " is in the enemy zone");
            Assert.IsFalse(GameEngine.CanPlace(st, 0, 2, 0));
            Assert.AreEqual(13, GameEngine.PlaceCells(st, 0).Count, "15 own cells minus the soul minus the dog");
        }

        // There is no move stat: every unit, the boss included, moves inside the 3x3 block around it.
        // (The JS prototype let the boss move 5x5; this port dropped that on purpose.)
        [Test]
        public void EveryUnit_MovesOnlyInsideThe3x3AroundIt_BossIncluded()
        {
            Assert.AreEqual(1, GameEngine.MoveRange);
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            var p0 = st.Players[0];
            p0.Hand.Insert(0, new CardInstance(900, CardDatabase.AnnoyingDog));
            p0.Hand.Insert(0, new CardInstance(901, CardDatabase.AnnoyingDog));
            p0.MaxD = 4; p0.D = 4;
            int dog = GameEngine.Apply(st, GameAction.Summon(900, 3, 0)).Uid;
            Assert.IsTrue(GameEngine.Apply(st, GameAction.Summon(901, 3, 1)).Ok);
            var summonBoss = GameEngine.Apply(st, GameAction.SummonBoss(4, 4));
            Assert.IsTrue(summonBoss.Ok, summonBoss.Reason);
            int boss = summonBoss.Uid;

            // own zone = rows 3-5, my soul is on (4,2)
            CollectionAssert.AreEquivalent(new[] { (4, 0), (4, 1) }, GameEngine.MoveCells(st, dog), "dog on (3,0), other dog on (3,1)");
            CollectionAssert.AreEquivalent(new[] { (3, 3), (3, 4), (4, 3), (5, 3), (5, 4) }, GameEngine.MoveCells(st, boss), "boss on (4,4)");
            CollectionAssert.AreEquivalent(new[] { (3, 2), (3, 3), (4, 1), (4, 3), (5, 1), (5, 2), (5, 3) }, GameEngine.SoulMoveCells(st, 0), "soul on (4,2)");

            // and the engine refuses a longer step when the boss may act
            st.Units[boss].SummonedTurn = 0;
            st.Phase = Phase.Fight;
            Assert.IsFalse(GameEngine.Apply(st, GameAction.Move(boss, 5, 2)).Ok, "two cells away");
            Assert.IsTrue(GameEngine.Apply(st, GameAction.Move(boss, 5, 3)).Ok, "one cell away");
        }

        [Test]
        public void Boss_RevealsAfterTwoDogs_AndCanBeSummoned()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            var p0 = st.Players[0];
            p0.Hand.Insert(0, new CardInstance(900, CardDatabase.AnnoyingDog));
            p0.Hand.Insert(0, new CardInstance(901, CardDatabase.AnnoyingDog));
            p0.MaxD = 4; p0.D = 4;
            Assert.IsFalse(GameEngine.Apply(st, GameAction.SummonBoss(5, 0)).Ok, "boss hidden");
            Assert.IsTrue(GameEngine.Apply(st, GameAction.Summon(900, 3, 0)).Ok);
            Assert.IsFalse(p0.Boss.Revealed);
            Assert.AreEqual("อัญเชิญ Annoying Dog 1/2", GameEngine.BossProgress(st, 0).Text);
            Assert.IsTrue(GameEngine.Apply(st, GameAction.Summon(901, 3, 1)).Ok);
            Assert.IsTrue(p0.Boss.Revealed);
            Assert.IsTrue(GameEngine.BossProgress(st, 0).Met);
            var res = GameEngine.Apply(st, GameAction.SummonBoss(5, 0));
            Assert.IsTrue(res.Ok, res.Reason);
            Assert.IsTrue(p0.Boss.Summoned);
            Assert.AreEqual(UnitKind.Boss, st.Units[res.Uid].Kind);
            Assert.AreEqual(10, st.Units[res.Uid].Hp);
            Assert.AreEqual(0, p0.D);
            Assert.IsFalse(GameEngine.Apply(st, GameAction.SummonBoss(5, 1)).Ok, "only once");
        }

        [Test]
        public void Items_AreFree_AndDogBoneNeedsAWoundedAlly()
        {
            // items played from the hand: the prototype's rule (the item shop off)
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Rules = new Rules { ItemShop = false } });
            var p0 = st.Players[0];
            p0.Hand.Insert(0, new CardInstance(900, CardDatabase.DogBone));
            p0.Hand.Insert(0, new CardInstance(901, CardDatabase.Pie));
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, CardDatabase.DogBone).Count, "nobody is hurt yet");
            Assert.IsFalse(GameEngine.Apply(st, GameAction.Play(900, p0.SoulUid)).Ok);
            st.SoulOf(0).Hp = 15;
            Assert.IsTrue(GameEngine.Apply(st, GameAction.Play(900, p0.SoulUid)).Ok);
            Assert.AreEqual(16, st.SoulOf(0).Hp);
            Assert.IsTrue(GameEngine.Apply(st, GameAction.Play(901)).Ok, "pie needs no target");
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            Assert.AreEqual(1, p0.D, "items cost nothing");
            Assert.AreEqual(2, p0.Actived.Count);
        }

        [Test]
        public void JustActing_CanKillTheEnemySoul_AndEndsTheGame()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            var p0 = st.Players[0];
            p0.Hand.Insert(0, new CardInstance(900, CardDatabase.JustActing));
            p0.MaxD = 2; p0.D = 2;
            st.SoulOf(1).Hp = 2;
            var res = GameEngine.Apply(st, GameAction.Play(900, st.Players[1].SoulUid));
            Assert.IsTrue(res.Ok, res.Reason);
            Assert.AreEqual(0, st.Winner);
            Assert.AreEqual(Phase.Over, st.Phase);
            Assert.IsFalse(GameEngine.Apply(st, GameAction.EndTurn()).Ok, "game over");
        }

        // both players pass: draw where there is a Draw phase, then straight to the end of the turn
        private static void PassTurn(GameState st)
        {
            if (st.Phase == Phase.Draw) Assert.IsTrue(GameEngine.Apply(st, GameAction.Draw(DrawSource.Deck)).Ok);
            Assert.IsTrue(GameEngine.Apply(st, GameAction.EndAct()).Ok);
            if (st.Phase == Phase.Fight) Assert.IsTrue(GameEngine.Apply(st, GameAction.EndTurn()).Ok);
        }

        [Test]
        public void MaxD_GrowsByOneATurn_AndStopsAtTen()
        {
            Assert.AreEqual(10, Rules.Default.MaxDCap, "D can be 10 at most");
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            for (int i = 0; i < 28; i++)
            {
                var p = st.CurrentPlayer;
                int ownTurn = (st.TurnNumber + 1) / 2;   // turn 1 and 2 are each player's first
                Assert.AreEqual(System.Math.Min(10, ownTurn), p.MaxD, "max D on turn " + st.TurnNumber);
                Assert.AreEqual(p.MaxD, p.D, "D is refilled to max D on turn " + st.TurnNumber);
                BotVsBotSimulation.CheckInvariants(st);
                PassTurn(st);
            }
            Assert.AreEqual(29, st.TurnNumber);
            Assert.AreEqual(10, st.Players[0].MaxD, "15 turns of player 0");
            Assert.AreEqual(10, st.Players[1].MaxD, "14 turns of player 1");
            Assert.AreEqual(10, st.Players[0].D);

            // the cap is a rule: 0 switches it off, another number moves it
            var free = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Rules = new Rules { MaxDCap = 0 } });
            for (int i = 0; i < 28; i++) PassTurn(free);
            Assert.AreEqual(15, free.Players[0].MaxD);
            Assert.AreEqual(14, free.Players[1].MaxD);
            var low = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Rules = new Rules { MaxDCap = 3 } });
            for (int i = 0; i < 28; i++) PassTurn(low);
            Assert.AreEqual(3, low.Players[0].MaxD);
            Assert.AreEqual(3, low.Players[0].D);
        }

        [Test]
        public void ACard_IsAnnouncedFirst_AndTakesEffectOnResolve()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            var p0 = st.Players[0];
            p0.Hand.Insert(0, new CardInstance(900, CardDatabase.AnnoyingDog));
            p0.Hand.Insert(0, new CardInstance(901, CardDatabase.JustActing));
            p0.MaxD = 4; p0.D = 4;
            int hand = p0.Hand.Count, log = st.Log.Count;
            int enemySoul = st.Players[1].SoulUid;

            Assert.IsTrue(GameEngine.UsesCard(GameAction.Summon(900, 3, 0)));
            Assert.IsTrue(GameEngine.UsesCard(GameAction.SummonBoss(3, 0)));
            Assert.IsTrue(GameEngine.UsesCard(GameAction.Play(901)));
            Assert.IsFalse(GameEngine.UsesCard(GameAction.EndAct()));
            Assert.IsFalse(GameEngine.UsesCard(GameAction.Draw(DrawSource.Deck)));
            Assert.IsFalse(GameEngine.Resolve(st).Ok, "nothing is pending");
            Assert.IsFalse(GameEngine.Announce(st, GameAction.EndAct()).Ok, "only a card can be announced");

            // a summon: out of the hand and paid for, not on the board
            var summon = GameAction.Summon(900, 3, 0);
            var announced = GameEngine.Announce(st, summon);
            Assert.IsTrue(announced.Ok, announced.Reason);
            Assert.IsNotNull(st.Pending);
            Assert.AreEqual(0, st.Pending.Player);
            Assert.AreEqual(900, st.Pending.Inst.Iid);
            Assert.AreSame(summon, st.Pending.Action);
            Assert.AreEqual(hand - 1, p0.Hand.Count);
            Assert.IsNull(p0.FindInHand(900));
            Assert.AreEqual(3, p0.D);
            Assert.IsTrue(st.IsEmpty(3, 0), "the cell is still empty");
            Assert.AreEqual(2, st.Units.Count, "the two Souls");
            Assert.AreEqual(0, st.Events.Count, "nothing to animate yet");
            Assert.AreEqual(log + 1, st.Log.Count, "the summon is logged when it is announced");
            StringAssert.Contains("Annoying Dog", st.Log[log].Msg);

            // nothing else is accepted until it has taken effect
            var refused = GameEngine.Apply(st, GameAction.EndAct());
            Assert.IsFalse(refused.Ok);
            Assert.AreEqual(GameEngine.PendingReason, refused.Reason);
            Assert.IsFalse(GameEngine.Announce(st, GameAction.Play(901, enemySoul)).Ok, "one card at a time");
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.IsNotNull(p0.FindInHand(901));

            var res = GameEngine.Resolve(st);
            Assert.IsTrue(res.Ok, res.Reason);
            Assert.IsNull(st.Pending);
            Assert.AreEqual(res.Uid, st.Board[3, 0]);
            Assert.AreEqual(UnitKind.Monster, st.Units[res.Uid].Kind);
            Assert.AreEqual(900, st.Units[res.Uid].Iid);
            Assert.AreEqual(1, p0.SummonCountOf(CardDatabase.AnnoyingDog));
            Assert.AreEqual(1, st.Events.Count, "the summon is animated when it happens");

            // a played card: the target is hit on Resolve
            int soulHp = st.SoulOf(1).Hp;
            Assert.IsTrue(GameEngine.Announce(st, GameAction.Play(901, enemySoul)).Ok);
            Assert.AreEqual(soulHp, st.SoulOf(1).Hp, "no damage yet");
            Assert.AreEqual(1, p0.D, "the cost is paid");
            Assert.AreEqual(0, p0.Actived.Count, "not in the Actived zone before it has taken effect");
            Assert.IsTrue(GameEngine.Resolve(st).Ok);
            Assert.AreEqual(soulHp - 2 - GameEngine.FieldBonus(st), st.SoulOf(1).Hp);
            Assert.AreEqual(1, p0.Actived.Count);
            Assert.IsNull(st.Pending);

            // an announcement the engine refuses changes nothing
            p0.Hand.Insert(0, new CardInstance(902, CardDatabase.JustActing));
            Assert.IsFalse(GameEngine.Announce(st, GameAction.Play(902, enemySoul)).Ok, "1 D left, the card costs 2");
            Assert.IsNull(st.Pending);
            Assert.IsNotNull(p0.FindInHand(902));
            Assert.AreEqual(1, p0.D);

            // the boss: it leaves its zone when it is announced
            p0.Boss.Revealed = true;
            p0.D = 4;
            Assert.IsTrue(GameEngine.Announce(st, GameAction.SummonBoss(5, 0)).Ok);
            Assert.IsTrue(p0.Boss.Summoned);
            Assert.AreSame(p0.Boss.Inst, st.Pending.Inst);
            Assert.IsTrue(st.IsEmpty(5, 0));
            var boss = GameEngine.Resolve(st);
            Assert.IsTrue(boss.Ok, boss.Reason);
            Assert.AreEqual(UnitKind.Boss, st.Units[boss.Uid].Kind);
            Assert.AreEqual(boss.Uid, st.Board[5, 0]);
        }

        [Test]
        public void AnnounceThenResolve_PlaysTheSameGameAsApply()
        {
            // the same bot-vs-bot games twice: through Apply, and with every card announced and then resolved
            foreach (uint seed in new uint[] { 7, 123, 1000, 1001, 1002 })
            {
                var whole = BotVsBotSimulation.PlayGame(seed);
                var st = GameEngine.CreateGame(new GameOptions { Seed = seed, Names = new[] { "P0", "P1" } });
                var bot = new BotPlayer(seed);
                int steps = 0, cards = 0;
                while (!st.Winner.HasValue && st.TurnNumber < BotVsBotSimulation.TurnLimit)
                {
                    var a = bot.Step(st);
                    Assert.IsNotNull(a, "seed " + seed);
                    ActionResult res;
                    if (GameEngine.UsesCard(a))
                    {
                        res = GameEngine.Announce(st, a);
                        Assert.IsTrue(res.Ok, "seed " + seed + ": announce " + a + ": " + res.Reason);
                        Assert.IsNotNull(st.Pending);
                        BotVsBotSimulation.CheckInvariants(st);   // they hold with a card on the table too
                        res = GameEngine.Resolve(st);
                        cards++;
                    }
                    else res = GameEngine.Apply(st, a);
                    Assert.IsTrue(res.Ok, "seed " + seed + ": " + a + ": " + res.Reason);
                    Assert.IsNull(st.Pending);
                    BotVsBotSimulation.CheckInvariants(st);
                    st.Events.Clear();
                    Assert.Less(++steps, BotVsBotSimulation.StepLimit, "seed " + seed);
                }
                Assert.Greater(cards, 5, "seed " + seed + ": cards were used");
                Assert.AreEqual(whole.Winner, st.Winner, "seed " + seed);
                Assert.AreEqual(whole.TurnNumber, st.TurnNumber, "seed " + seed);
                Assert.AreEqual(whole.Log.Count, st.Log.Count, "seed " + seed);
                for (int i = 0; i < st.Log.Count; i++) Assert.AreEqual(whole.Log[i].Msg, st.Log[i].Msg, "seed " + seed + " log line " + i);
            }
        }
    }
}
