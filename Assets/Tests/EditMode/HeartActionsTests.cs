// HeartActionsTests.cs — the sixteen heart Actions of ACTIONS.md (2026-12-23), the token Dummy and
// the three items they bring. For every card: what it does when it is used, and when it cannot be
// used (part 7 of that file); the counter of heals Paw sweep reads; the rule knobs of part 6; a
// card of one Soul in the hand of another; what the bot does with the cards; and whole games bot
// against bot on every pair of Souls with decks that hold them, in which every one is used.
// And the heart Action the owner added on 2026-12-30: Kill or be Killed (green, Effect Kind Duel).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class HeartActionsTests
    {
        private const float Practice = CardDatabase.PracticeWithDummy, TooMuch = CardDatabase.TakeTooMuch, Spider = CardDatabase.SpiderShop, Pink = CardDatabase.PinkSpare;
        private const float NotNow = CardDatabase.NotNow, Hole = CardDatabase.TrapHole, Devour = CardDatabase.Devour;
        private const float Hand = CardDatabase.TakeMyHand, Zzz = CardDatabase.ZzzBlockTheWay, Kill = CardDatabase.KillOrBeKilled;
        private const float Fill = CardDatabase.FillYourDetermination, Dapper = CardDatabase.DapperBlook, ToHome = CardDatabase.ToTheTorielsHome;
        private const float Gift = CardDatabase.TorielsGift, Paw = CardDatabase.PawSweep;
        private const float ItsYou = CardDatabase.ItsYou, Education = CardDatabase.Education;
        private const float Dummy = CardDatabase.Dummy, Knife = CardDatabase.ToyKnife, Butter = CardDatabase.ButterscotchPie, Donut = CardDatabase.SpiderDonut;
        // cards made for these tests
        private const float Hitter = 701f, Big = 702f, Poke = 703f;

        private static CardDatabase Cards()
        {
            var db = CardDatabase.CreateDefault();
            Monster(db, Hitter, "Hitter", 1, 5, 5);
            Monster(db, Big, "Big", 5, 1, 8);
            Monster(db, Poke, "Poke", 1, 2, 5);
            return db;
        }

        private static void Monster(CardDatabase db, float id, string name, int cost, int atk, int hp)
        {
            var c = CardDefinition.Create(id, CardType.Monster, name, "");
            c.determinationCost = cost; c.atk = atk; c.hp = hp;
            db.Add(c);
        }

        private static void Do(GameState st, GameAction a)
        {
            var res = GameEngine.Apply(st, a);
            Assert.IsTrue(res.Ok, a + ": " + res.Reason);
        }

        private static string Refused(GameState st, GameAction a)
        {
            var res = GameEngine.Apply(st, a);
            Assert.IsFalse(res.Ok, a + " should be refused");
            return res.Reason;
        }

        /// <summary>
        /// A game in the Act phase of player 0's second turn (turn 3), 9 D for both sides, only the two
        /// Souls on the board (mine on (4,2), the other on (1,2)), the field Blank, no other Field card,
        /// nothing on sale, nothing in either hand.
        /// </summary>
        private static GameState Act(SoulColor soul0 = SoulColor.Red, SoulColor soul1 = SoulColor.Red, uint seed = 1, Rules rules = null)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = seed, FirstPlayer = 0, Cards = Cards(), Rules = rules, Souls = new[] { soul0, soul1 } });
            st.FieldCard = new CardInstance(9000, CardDatabase.Blank);
            st.FieldDeck.Clear();
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            foreach (var p in st.Players) { p.MaxD = 9; p.D = 9; p.Hand.Clear(); }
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
            int current = st.Current;
            if (st.Phase == Phase.Act) Do(st, GameAction.EndAct());
            if (st.Current == current) Do(st, GameAction.EndTurn());   // a turn in which an item was used has no Fight phase: it is over already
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

        private static int Bag(GameState st, int player, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Bag.Add(inst);
            return inst.Iid;
        }

        private static void Sell(GameState st, float cid)
        {
            st.Shop.Add(new ShopSlot { Item = new CardInstance(st.NextIid++, cid), Price = st.Cards[cid].Price });
        }

        /// <summary>A unit of this card on the board that may act this turn. Not summoned: no Show off.</summary>
        private static Unit Put(GameState st, int owner, int r, int c, float cid, UnitKind kind = UnitKind.Monster)
        {
            var card = st.Cards[cid];
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = kind, Row = r, Col = c, Cid = cid, Iid = st.NextIid++,
                Name = card.cardName, Atk = card.atk, Hp = card.hp, MaxHp = card.hp, SummonedTurn = 0, Keywords = card.Keywords, Token = card.token,
            };
            st.Units[u.Uid] = u;
            st.Board[r, c] = u.Uid;
            return u;
        }

        /// <summary>The boss of a player on the board: Toriel, out of its zone.</summary>
        private static Unit PutBoss(GameState st, int owner, int r, int c)
        {
            var boss = st.Players[owner].Boss;
            boss.Inst = new CardInstance(st.NextIid++, CardDatabase.Toriel);
            boss.Revealed = true; boss.Summoned = true; boss.Dead = false;
            var u = Put(st, owner, r, c, CardDatabase.Toriel, UnitKind.Boss);
            u.Iid = boss.Inst.Iid;
            return u;
        }

        private static int Count(GameState st, GameEventType type) => st.Events.Count(e => e.Type == type);
        private static bool InHand(GameState st, int player, int iid) => st.Players[player].Hand.Any(h => h.Iid == iid);

        // ---------- the cards ----------
        [Test]
        public void TheCardsOfActionsMd_AreInTheSetWrittenInCode()
        {
            var db = CardDatabase.CreateDefault();
            // the sixteen of ACTIONS.md, then Kill or be Killed (2026-12-30), which took the next free number
            CollectionAssert.AreEqual(Enumerable.Range(118, 16).Select(i => (float)i).Concat(new[] { 138f }).ToArray(), CardDatabase.HeartActions);
            var expected = new (float id, string name, CardTribe tribe, int cost, EffectKind kind)[]
            {
                (Practice, "Practice with dummy", CardTribe.Purple, 1, EffectKind.SummonToken),
                (TooMuch, "Take too much", CardTribe.Purple, 4, EffectKind.ShopBonus),
                (Spider, "Spider shop", CardTribe.Purple, 1, EffectKind.AddShopItem),
                (Pink, "Pink spare", CardTribe.Purple, 3, EffectKind.KillGoldBonus),
                (NotNow, "Not now", CardTribe.Cyan, 2, EffectKind.ReturnToHand),
                (Hole, "Trap hole", CardTribe.Cyan, 2, EffectKind.MoveRandomly),
                (Devour, "Devour", CardTribe.Cyan, 1, EffectKind.DestroyHealSoul),
                (Hand, "Take my hand", CardTribe.Green, 1, EffectKind.MoveBehindBoss),
                (Zzz, "ZZZ block the way", CardTribe.Green, 2, EffectKind.MoveBeforeSoul),
                (Fill, "Fill your DETERMINATION", CardTribe.Red, 10, EffectKind.HealFull),
                (Dapper, "Dapper blook", CardTribe.Red, 1, EffectKind.BuffMaxHp),
                (ToHome, "To the Toriel's home", CardTribe.Red, 2, EffectKind.None),
                (Gift, "Toriel's gift", CardTribe.Red, 4, EffectKind.None),
                (Paw, "Paw sweep", CardTribe.Red, 7, EffectKind.DamageByHeals),
                (ItsYou, "It's you!", CardTribe.Yellow, 2, EffectKind.ReflectAttack),
                (Education, "Education", CardTribe.Yellow, 3, EffectKind.GainMaxD),
                (Kill, "Kill or be Killed", CardTribe.Green, 5, EffectKind.Duel),
            };
            foreach (var e in expected)
            {
                var card = db[e.id];
                Assert.AreEqual(e.name, card.cardName);
                Assert.AreEqual(CardType.Action, card.cardType, e.name);
                Assert.AreEqual(e.tribe, card.tribe, e.name);
                Assert.AreEqual(e.cost, card.Cost, e.name);
                Assert.AreEqual(e.kind, card.effectKind, e.name);
                Assert.IsFalse(string.IsNullOrEmpty(card.effect), e.name);
            }
            Assert.IsTrue(db[NotNow].Has(CardKeyword.Fast));
            Assert.IsTrue(db[Hole].Has(CardKeyword.Trap)); Assert.AreEqual(TrapCondition.BeforeMove, db[Hole].trapCondition);
            Assert.IsTrue(db[ItsYou].Has(CardKeyword.Trap)); Assert.AreEqual(TrapCondition.Attack, db[ItsYou].trapCondition);
            Assert.AreEqual(PlayCondition.OwnBossOnBoard, db[Gift].playCondition);
            Assert.IsNotNull(db[ToHome].PlayChoice, "a Choose one");
            Assert.AreEqual(2, db[ToHome].PlayChoice.does.Count);
            Assert.IsNull(db[Gift].PlayChoice);
            Assert.AreSame(db[Dummy], db[Practice].effectCard);
            Assert.AreSame(db[Donut], db[Spider].effectCard);

            var dummy = db[Dummy];
            Assert.AreEqual(CardType.Monster, dummy.cardType);
            Assert.IsTrue(dummy.token);
            Assert.AreEqual(0, dummy.Cost); Assert.AreEqual(0, dummy.atk); Assert.AreEqual(2, dummy.hp);
            Assert.IsFalse(new SavedDeck().CanAdd(dummy), "no deck holds a token");

            Assert.AreEqual(7, db[Donut].Price); Assert.AreEqual(6, db[Knife].Price); Assert.AreEqual(15, db[Butter].Price);
            Assert.IsTrue(db[Donut].notInShop); Assert.IsFalse(db[Knife].notInShop); Assert.IsFalse(db[Butter].notInShop);
            var st = Act();
            CollectionAssert.DoesNotContain(GameEngine.ShopCatalogue(st).Select(c => c.cardId).ToList(), Donut, "only Spider shop brings it");
            CollectionAssert.Contains(GameEngine.ShopCatalogue(st).Select(c => c.cardId).ToList(), Knife);
            CollectionAssert.Contains(GameEngine.ShopCatalogue(st).Select(c => c.cardId).ToList(), Butter);
        }

        [Test]
        public void TheNumbersTheAssetsStore_AreTheOnesAdded()
        {
            Assert.AreEqual(11, (int)EffectKind.SummonToken); Assert.AreEqual(12, (int)EffectKind.ShopBonus); Assert.AreEqual(13, (int)EffectKind.AddShopItem);
            Assert.AreEqual(14, (int)EffectKind.KillGoldBonus); Assert.AreEqual(15, (int)EffectKind.ReturnToHand); Assert.AreEqual(16, (int)EffectKind.MoveRandomly);
            Assert.AreEqual(17, (int)EffectKind.DestroyHealSoul); Assert.AreEqual(18, (int)EffectKind.MoveBehindBoss); Assert.AreEqual(19, (int)EffectKind.MoveBeforeSoul);
            Assert.AreEqual(20, (int)EffectKind.BuffMaxHp); Assert.AreEqual(21, (int)EffectKind.DamageByHeals); Assert.AreEqual(22, (int)EffectKind.ReflectAttack);
            Assert.AreEqual(23, (int)EffectKind.GainMaxD); Assert.AreEqual(24, (int)EffectKind.HealRoot);
            Assert.AreEqual(25, (int)EffectKind.Duel);
            Assert.AreEqual(9, (int)TrapCondition.BeforeMove);
            Assert.AreEqual(5, (int)CardEffectKind.OnPlay);
            Assert.AreEqual(3, (int)EffectDoKind.SetField); Assert.AreEqual(4, (int)EffectDoKind.GainItem);
            Assert.AreEqual(1, (int)PlayCondition.OwnBossOnBoard); Assert.AreEqual(2, (int)PlayCondition.AnyBossOnBoard);
        }

        [Test]
        public void AHeartAction_IsNotUsedByAnotherSoul()
        {
            foreach (float cid in CardDatabase.HeartActions)
            {
                var st = Act(SoulColor.Red, SoulColor.Yellow);
                var card = st.Cards[cid];
                int wrong = card.tribe == CardTribe.Red ? 1 : 0;   // the red player holds the cards of the others, the yellow one the red cards
                if (wrong == 1) ToOtherAct(st);
                st.Players[wrong].D = 10;
                int iid = Give(st, wrong, cid);
                Assert.AreEqual(SoulDefinition.TribeReason(card.tribe), Refused(st, GameAction.Play(iid)), card.cardName);
                Assert.IsTrue(InHand(st, wrong, iid), card.cardName);
            }
        }

        // ---------- purple ----------
        [Test]
        public void PracticeWithDummy_PutsADummyOnTheCellPicked()
        {
            var st = Act(SoulColor.Purple);
            int iid = Give(st, 0, Practice);
            Assert.IsTrue(GameEngine.NeedsCell(st, Practice));
            Assert.AreEqual(GameEngine.PlayCellReason, Refused(st, GameAction.Play(iid)), "it needs a cell");
            Assert.AreEqual(GameEngine.PlayCellReason, Refused(st, GameAction.PlayAt(iid, 4, 2)), "not the cell of the Soul");
            Assert.AreEqual(GameEngine.PlayCellReason, Refused(st, GameAction.PlayAt(iid, 2, 0)), "not the other side");
            Do(st, GameAction.PlayAt(iid, 3, 0));
            var u = st.Units[st.Board[3, 0]];
            Assert.AreEqual(Dummy, u.Cid);
            Assert.IsTrue(u.Token);
            Assert.AreEqual(UnitKind.Monster, u.Kind);
            Assert.AreEqual(0, u.Atk); Assert.AreEqual(2, u.Hp); Assert.AreEqual(2, u.MaxHp);
            Assert.AreEqual(8, st.Players[0].D);
            Assert.AreEqual(1, Count(st, GameEventType.Summon));
            Assert.AreEqual(0, st.Players[0].SummonCountOf(Dummy), "not a summon from the hand");
            Assert.IsTrue(st.Players[0].Actived.Any(c => c.Iid == iid));
        }

        [Test]
        public void PracticeWithDummy_CannotBeUsedWithNoFreeCell()
        {
            var st = Act(SoulColor.Purple);
            for (int r = 3; r <= 5; r++)
                for (int c = 0; c < 5; c++)
                    if (st.Board[r, c] == 0) Put(st, 0, r, c, CardDatabase.Froggit);
            int iid = Give(st, 0, Practice);
            Assert.AreEqual(GameEngine.NoFreeCellReason, GameEngine.WhyCannotPlay(st, 0, Practice));
            Assert.AreEqual(GameEngine.NoFreeCellReason, Refused(st, GameAction.PlayAt(iid, 3, 0)));
            Assert.AreEqual(9, st.Players[0].D);
        }

        [Test]
        public void ADummy_TakesTheFieldsHit_AndIsGoneWhenItDies()
        {
            var st = Act(SoulColor.Purple);
            st.FieldCard = new CardInstance(9001, CardDatabase.Ruins);
            int iid = Give(st, 0, Practice);
            Do(st, GameAction.PlayAt(iid, 3, 0));
            var u = st.Units[st.Board[3, 0]];
            Assert.AreEqual(1, u.Hp, "Ruins hits what comes onto the board");
            st.Events.Clear();
            int gold = st.Players[1].Gold, killed = st.Players[0].Killed.Count;
            GameEngine.ApplyDamage(st, u.Uid, 5, "test", st.Players[1].SoulUid);
            Assert.IsNull(st.GetUnit(u.Uid));
            Assert.AreEqual(killed, st.Players[0].Killed.Count, "a token is gone from the game");
            Assert.AreEqual(gold, st.Players[1].Gold, "it costs 0 D: no G");
            Assert.AreEqual(1, Count(st, GameEventType.Kill));

            // Rules.TokensToKilled: it goes to the Killed zone like any monster
            st = Act(SoulColor.Purple, rules: new Rules { TokensToKilled = true });
            var d = Put(st, 0, 3, 0, Dummy);
            GameEngine.ApplyDamage(st, d.Uid, 5, "test");
            Assert.IsTrue(st.Players[0].Killed.Any(c => c.Cid == Dummy));
        }

        [Test]
        public void TakeTooMuch_GivesTwoMoreOfTheNextItemBought_AndTheShopNeverSellsItAgain()
        {
            var st = Act(SoulColor.Purple);
            Sell(st, CardDatabase.DogBone); Sell(st, CardDatabase.DogBone); Sell(st, CardDatabase.Pie);
            st.Players[0].Gold = 10;
            int iid = Give(st, 0, TooMuch), again = Give(st, 0, TooMuch);
            Do(st, GameAction.Play(iid));
            Assert.AreEqual(2, st.Players[0].BuyBonus);
            Assert.AreEqual(5, st.Players[0].D);
            Assert.AreEqual(GameEngine.BuyBonusWaitsReason, Refused(st, GameAction.Play(again)), "not added to one that waits");
            Do(st, GameAction.Buy(0));
            Assert.AreEqual(3, st.Players[0].Bag.Count(c => c.Cid == CardDatabase.DogBone));
            Assert.AreEqual(9, st.Players[0].Gold, "one price for the three");
            Assert.AreEqual(0, st.Players[0].BuyBonus);
            Assert.IsTrue(st.ShopBanned.Contains(CardDatabase.DogBone));
            CollectionAssert.DoesNotContain(GameEngine.ShopCatalogue(st).Select(c => c.cardId).ToList(), CardDatabase.DogBone);
            Assert.AreEqual(2, Count(st, GameEventType.ItemGained));
            // the next purchase is an ordinary one again
            Do(st, GameAction.Buy(2));
            Assert.AreEqual(1, st.Players[0].Bag.Count(c => c.Cid == CardDatabase.Pie));
            // and no later shop has the item
            st.FieldDeck.Add(new CardInstance(st.NextIid++, CardDatabase.Blank));   // a field to change to: a new shop every round
            int round = st.ShopRound, later = 0;   // the shop that was open keeps what it has: the ban is on the shops that come
            for (int i = 0; i < 6; i++) { ToOtherAct(st); foreach (var sl in st.Shop) if (st.ShopRound > round) Assert.AreNotEqual(CardDatabase.DogBone, sl.Item.Cid); if (st.ShopRound > round) later++; }
            Assert.Greater(later, 0, "a later shop was looked at");
        }

        [Test]
        public void TakeTooMuch_GivesOnlyWhatTheBagHolds_AndNeedsTheShop()
        {
            var st = Act(SoulColor.Purple);
            Sell(st, CardDatabase.DogBone);
            st.Players[0].Gold = 10;
            for (int i = 0; i < st.Rules.BagSize - 2; i++) Bag(st, 0, CardDatabase.Pie);   // room for two
            Do(st, GameAction.Play(Give(st, 0, TooMuch)));
            Do(st, GameAction.Buy(0));
            Assert.AreEqual(st.Rules.BagSize, st.Players[0].Bag.Count);
            Assert.AreEqual(2, st.Players[0].Bag.Count(c => c.Cid == CardDatabase.DogBone), "the one bought and one of the two on top");

            st = Act(SoulColor.Purple, rules: new Rules { ItemShop = false });
            Assert.AreEqual(GameEngine.NoShopReason, Refused(st, GameAction.Play(Give(st, 0, TooMuch))));
        }

        [Test]
        public void SpiderShop_AddsASpiderDonutToTheShop_OrGivesThreeG()
        {
            var st = Act(SoulColor.Purple);
            Sell(st, CardDatabase.DogBone);
            Do(st, GameAction.Play(Give(st, 0, Spider)));
            Assert.AreEqual(2, st.Shop.Count);
            Assert.AreEqual(Donut, st.Shop[1].Item.Cid); Assert.AreEqual(7, st.Shop[1].Price);
            Assert.AreEqual(1, st.ShopAdded);
            Assert.AreEqual(0, st.Players[0].Gold);
            Assert.AreEqual(8, st.Players[0].D);
            Assert.AreEqual(1, Count(st, GameEventType.ShopSlotAdded));
            // one is on sale: 3 G instead
            Do(st, GameAction.Play(Give(st, 0, Spider)));
            Assert.AreEqual(2, st.Shop.Count);
            Assert.AreEqual(3, st.Players[0].Gold);
            // bought: the next one is added again
            st.Players[0].Gold = 7;
            Do(st, GameAction.Buy(1));
            Assert.IsTrue(st.Players[0].Bag.Any(c => c.Cid == Donut));
            Do(st, GameAction.Play(Give(st, 0, Spider)));
            Assert.AreEqual(3, st.Shop.Count);
            Assert.AreEqual(0, st.Players[0].Gold);
            // a new shop has none
            st.FieldDeck.Add(new CardInstance(st.NextIid++, CardDatabase.Blank));   // a field to change to: a new shop with the next round
            ToOtherAct(st); ToOtherAct(st);
            Assert.AreEqual(0, st.ShopAdded);
            Assert.IsFalse(st.Shop.Any(sl => sl.Item.Cid == Donut));

            st = Act(SoulColor.Purple, rules: new Rules { ItemShop = false });
            Assert.AreEqual(GameEngine.NoShopReason, Refused(st, GameAction.Play(Give(st, 0, Spider))));
        }

        [Test]
        public void PinkSpare_GivesOneMoreGForEveryKill_OfAnEnemyUnit()
        {
            var st = Act(SoulColor.Purple);
            Do(st, GameAction.Play(Give(st, 0, Pink)));
            Assert.AreEqual(1, st.Players[0].GoldPerKillBonus);
            Assert.AreEqual(6, st.Players[0].D);
            var froggit = Put(st, 1, 2, 0, CardDatabase.Froggit);
            GameEngine.ApplyDamage(st, froggit.Uid, 9, "test", st.Players[0].SoulUid);
            Assert.AreEqual(1, st.Players[0].Gold, "Froggit costs 0 D: the bonus alone");
            var mold = Put(st, 1, 2, 1, CardDatabase.Moldsmal);
            GameEngine.ApplyDamage(st, mold.Uid, 9, "test", st.Players[0].SoulUid);
            Assert.AreEqual(3, st.Players[0].Gold, "1 for its D and 1 on top");
            var mine = Put(st, 0, 3, 0, CardDatabase.Moldsmal);
            GameEngine.ApplyDamage(st, mine.Uid, 9, "test", st.Players[0].SoulUid);
            Assert.AreEqual(3, st.Players[0].Gold, "nothing for a unit of its own");
            var theirs = Put(st, 1, 2, 2, CardDatabase.Moldsmal);
            GameEngine.ApplyDamage(st, theirs.Uid, 9, "test");
            Assert.AreEqual(3, st.Players[0].Gold, "nothing when nobody killed it");
            Assert.AreEqual(0, st.Players[1].Gold, "the other player has no bonus");
            // it adds up
            Do(st, GameAction.Play(Give(st, 0, Pink)));
            Assert.AreEqual(2, st.Players[0].GoldPerKillBonus);

            st = Act(SoulColor.Purple, rules: new Rules { KillGoldBonusStacks = false });
            Do(st, GameAction.Play(Give(st, 0, Pink))); Do(st, GameAction.Play(Give(st, 0, Pink)));
            Assert.AreEqual(1, st.Players[0].GoldPerKillBonus);

            st = Act(SoulColor.Purple, rules: new Rules { ItemShop = false });
            Assert.AreEqual(GameEngine.NoShopReason, Refused(st, GameAction.Play(Give(st, 0, Pink))));
        }

        // ---------- cyan ----------
        [Test]
        public void NotNow_SendsTheEnemyMonsterAhead_BackToItsOwnersHand()
        {
            var st = Act(SoulColor.Cyan);
            Put(st, 0, 3, 1, CardDatabase.Napstablook);   // 3 D
            var froggit = Put(st, 1, 2, 1, CardDatabase.Froggit);
            froggit.Hp = 1; froggit.BonusAtk = 3;
            int iid = Give(st, 0, NotNow);
            CollectionAssert.AreEqual(new[] { froggit.Uid }, GameEngine.ValidTargets(st, 0, NotNow));
            Assert.AreEqual("เป้าหมายไม่ถูกต้อง", Refused(st, GameAction.Play(iid, st.Players[1].SoulUid)));
            Do(st, GameAction.Play(iid, froggit.Uid));
            Assert.IsNull(st.GetUnit(froggit.Uid));
            Assert.AreEqual(0, st.Board[2, 1]);
            Assert.IsTrue(InHand(st, 1, froggit.Iid), "its card is in its owner's hand");
            Assert.IsFalse(st.Players[1].Killed.Any(c => c.Iid == froggit.Iid), "not a death");
            Assert.AreEqual(0, st.Players[0].Gold);
            Assert.AreEqual(0, Count(st, GameEventType.Kill));
            Assert.AreEqual(1, Count(st, GameEventType.ReturnToHand));
            Assert.AreEqual(7, st.Players[0].D);
        }

        [Test]
        public void NotNow_CountsOnlyTheMonstersWithTheHighestD_AndAnEnemyThatCostsLess()
        {
            var st = Act(SoulColor.Cyan);
            Give(st, 0, NotNow);
            Assert.AreEqual(GameEngine.NoPlayTargetReason, GameEngine.WhyCannotPlay(st, 0, NotNow), "no monster of its own");
            // the monster ahead of the enemy is not the one with the highest D
            Put(st, 0, 3, 0, CardDatabase.Moldsmal);   // 1 D
            var low = Put(st, 1, 2, 0, CardDatabase.Froggit);
            var big = Put(st, 0, 3, 4, Big);   // 5 D, nothing ahead
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, NotNow).Count);
            // an enemy that costs as much is none
            var same = Put(st, 1, 2, 4, Big);
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, NotNow).Count);
            same.Cid = CardDatabase.Napstablook;   // 3 D now
            CollectionAssert.AreEqual(new[] { same.Uid }, GameEngine.ValidTargets(st, 0, NotNow));
            // two with the highest D: both count
            st.Units[st.Board[3, 0]].Cid = Big;
            CollectionAssert.AreEquivalent(new[] { low.Uid, same.Uid }, GameEngine.ValidTargets(st, 0, NotNow));
            // the Soul ahead is no monster
            var third = Put(st, 0, 3, 2, Big);
            Assert.IsFalse(GameEngine.ValidTargets(st, 0, NotNow).Contains(st.Players[1].SoulUid));
            Assert.IsNotNull(third); Assert.IsNotNull(big);
        }

        [Test]
        public void NotNow_FirstInTheAttackLine_OrOnlyTheNextCell()
        {
            var st = Act(SoulColor.Cyan);
            Put(st, 0, 4, 0, Big);
            var far = Put(st, 1, 0, 0, CardDatabase.Froggit);   // four cells ahead, nothing between
            CollectionAssert.AreEqual(new[] { far.Uid }, GameEngine.ValidTargets(st, 0, NotNow));
            st = Act(SoulColor.Cyan, rules: new Rules { BounceAdjacentOnly = true });
            Put(st, 0, 4, 0, Big);
            Put(st, 1, 0, 0, CardDatabase.Froggit);
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, NotNow).Count);
            var near = Put(st, 1, 2, 4, CardDatabase.Froggit);
            Put(st, 0, 3, 4, Big);
            CollectionAssert.AreEqual(new[] { near.Uid }, GameEngine.ValidTargets(st, 0, NotNow));
        }

        [Test]
        public void NotNow_SendsABossBackToItsZone_AndATokenOutOfTheGame()
        {
            var st = Act(SoulColor.Cyan);
            Put(st, 0, 3, 1, Big);
            var boss = PutBoss(st, 1, 2, 1);   // Toriel, 3 D
            boss.Hp = 2;
            Do(st, GameAction.Play(Give(st, 0, NotNow), boss.Uid));
            Assert.IsNull(st.GetUnit(boss.Uid));
            Assert.IsFalse(st.Players[1].Boss.Summoned, "back in its zone");
            Assert.IsTrue(st.Players[1].Boss.Revealed, "face up: it can be summoned again");
            Assert.IsFalse(st.Players[1].Boss.Dead);
            Assert.AreEqual(0, st.Players[1].Hand.Count, "a boss does not go to the hand");
            Assert.AreEqual(0, st.Players[1].Killed.Count);
            // summoned again, it is as new
            ToOtherAct(st);
            Do(st, GameAction.SummonBoss(2, 1));
            Assert.AreEqual(st.Cards[CardDatabase.Toriel].hp, st.Units[st.Board[2, 1]].Hp);

            st = Act(SoulColor.Cyan, rules: new Rules { BounceBoss = false });
            Put(st, 0, 3, 1, Big);
            PutBoss(st, 1, 2, 1);
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, NotNow).Count);

            st = Act(SoulColor.Cyan);
            Put(st, 0, 3, 1, Big);
            var token = Put(st, 1, 2, 1, Dummy);
            Do(st, GameAction.Play(Give(st, 0, NotNow), token.Uid));
            Assert.IsNull(st.GetUnit(token.Uid));
            Assert.AreEqual(0, st.Players[1].Hand.Count, "a token is gone");
            Assert.AreEqual(0, st.Players[1].Killed.Count);
        }

        [Test]
        public void NotNow_HasFast_ItIsUsedInTheFightPhaseToo()
        {
            var st = Act(SoulColor.Cyan);
            Put(st, 0, 3, 1, Big);
            var froggit = Put(st, 1, 2, 1, CardDatabase.Froggit);
            int iid = Give(st, 0, NotNow), devour = Give(st, 0, Devour);
            Do(st, GameAction.EndAct());
            Assert.AreEqual(Phase.Fight, st.Phase);
            Assert.AreEqual(GameEngine.ActPhaseOnlyReason, Refused(st, GameAction.Play(devour, st.Board[3, 1])), "a card without Fast");
            Do(st, GameAction.Play(iid, froggit.Uid));
            Assert.IsTrue(InHand(st, 1, froggit.Iid));
        }

        [Test]
        public void TrapHole_SendsAMoveToAnotherCellAtRandom()
        {
            var cells = new List<(int, int)>();
            for (int run = 0; run < 2; run++)
            {
                var st = Act(SoulColor.Cyan, seed: 5);
                int trap = Give(st, 0, Hole);
                Do(st, GameAction.Play(trap));
                Assert.AreEqual(1, st.Players[0].Traps.Count);
                var hitter = Put(st, 1, 1, 0, Hitter);
                ToOtherFight(st);
                var could = GameEngine.MoveCells(st, hitter.Uid);
                Assert.Greater(could.Count, 1);
                Do(st, GameAction.Move(hitter.Uid, 2, 0));
                Assert.AreNotEqual((2, 0), (hitter.Row, hitter.Col), "never the cell it picked while there is another");
                CollectionAssert.Contains(could, (hitter.Row, hitter.Col));
                Assert.AreEqual(hitter.Uid, st.Board[hitter.Row, hitter.Col]);
                Assert.AreEqual(0, st.Board[1, 0]);
                Assert.IsTrue(hitter.Acted);
                Assert.AreEqual(0, st.Players[0].Traps.Count);
                Assert.IsTrue(st.Players[0].Actived.Any(c => c.Iid == trap));
                Assert.AreEqual(1, Count(st, GameEventType.TrapSprung));
                Assert.AreEqual(1, Count(st, GameEventType.MoveRedirected));
                cells.Add((hitter.Row, hitter.Col));
            }
            Assert.AreEqual(cells[0], cells[1], "one seed, one cell");
        }

        [Test]
        public void TrapHole_WithOneCellToGoTo_TheUnitGoesThere()
        {
            var st = Act(SoulColor.Cyan);
            Do(st, GameAction.Play(Give(st, 0, Hole)));
            var hitter = Put(st, 1, 0, 0, Hitter);
            Put(st, 1, 0, 1, CardDatabase.Froggit); Put(st, 1, 1, 1, CardDatabase.Froggit);
            ToOtherFight(st);
            CollectionAssert.AreEqual(new[] { (1, 0) }, GameEngine.MoveCells(st, hitter.Uid));
            Do(st, GameAction.Move(hitter.Uid, 1, 0));
            Assert.AreEqual((1, 0), (hitter.Row, hitter.Col));
            Assert.AreEqual(0, st.Players[0].Traps.Count, "turned up and lost");
        }

        [Test]
        public void TrapHole_AlsoForTheWalkOfASoul_NotForTheCyanJump()
        {
            var st = Act(SoulColor.Cyan, SoulColor.Red);
            Do(st, GameAction.Play(Give(st, 0, Hole)));
            ToOtherFight(st);
            var soul = st.SoulOf(1);
            var could = GameEngine.SoulWalkCells(st, 1);
            Do(st, GameAction.SoulSkill(0, 2));
            Assert.AreNotEqual((0, 2), (soul.Row, soul.Col));
            CollectionAssert.Contains(could, (soul.Row, soul.Col));
            Assert.AreEqual(0, st.Players[0].Traps.Count);

            st = Act(SoulColor.Cyan, SoulColor.Red, rules: new Rules { BeforeMoveTrapsOnSouls = false });
            Do(st, GameAction.Play(Give(st, 0, Hole)));
            ToOtherFight(st);
            Do(st, GameAction.SoulSkill(0, 2));
            Assert.AreEqual((0, 2), (st.SoulOf(1).Row, st.SoulOf(1).Col));
            Assert.AreEqual(1, st.Players[0].Traps.Count);

            st = Act(SoulColor.Cyan, SoulColor.Cyan);
            Do(st, GameAction.Play(Give(st, 0, Hole)));
            ToOtherFight(st);
            Do(st, GameAction.SoulCyan(DrawSource.Deck));
            Assert.AreEqual(1, st.Players[0].Traps.Count, "the jump of the cyan Soul is no walk");
        }

        [Test]
        public void Devour_DestroysItsOwnMonster_AndHealsTheSoulByItsHp()
        {
            var st = Act(SoulColor.Cyan);
            st.SoulOf(0).Hp = 10;
            var blook = Put(st, 0, 3, 1, CardDatabase.Napstablook);
            blook.Hp = 4;
            var enemy = Put(st, 1, 2, 1, CardDatabase.Froggit);
            int deck = st.Players[0].Deck.Count, heals = st.HealCount;
            int iid = Give(st, 0, Devour);
            CollectionAssert.AreEqual(new[] { blook.Uid }, GameEngine.ValidTargets(st, 0, Devour), "its own monsters only");
            Assert.AreEqual("เป้าหมายไม่ถูกต้อง", Refused(st, GameAction.Play(iid, enemy.Uid)));
            Do(st, GameAction.Play(iid, blook.Uid));
            Assert.IsNull(st.GetUnit(blook.Uid));
            Assert.AreEqual(14, st.SoulOf(0).Hp);
            Assert.AreEqual(heals + 1, st.HealCount, "one heal");
            Assert.AreEqual(0, Count(st, GameEventType.Damage), "destroyed, not hit");
            Assert.AreEqual(1, Count(st, GameEventType.Kill));
            Assert.AreEqual(0, st.Players[0].Gold); Assert.AreEqual(0, st.Players[1].Gold);
            // its Killed effect happens: Napstablook goes back into the deck
            Assert.AreEqual(deck + 1, st.Players[0].Deck.Count);
            Assert.IsFalse(st.Players[0].Killed.Any(c => c.Iid == blook.Iid));
            Assert.AreEqual(8, st.Players[0].D);
        }

        [Test]
        public void Devour_OnABoss_AndWithNothingToDestroy()
        {
            var st = Act(SoulColor.Cyan);
            Assert.AreEqual(GameEngine.NoPlayTargetReason, Refused(st, GameAction.Play(Give(st, 0, Devour), st.Players[0].SoulUid)));
            st.SoulOf(0).Hp = 19;
            var boss = PutBoss(st, 0, 3, 0);
            Do(st, GameAction.Play(Give(st, 0, Devour), boss.Uid));
            Assert.IsTrue(st.Players[0].Boss.Dead);
            Assert.AreEqual(20, st.SoulOf(0).Hp, "never above its max HP");
            Assert.IsTrue(st.Players[0].Killed.Any(c => c.Cid == CardDatabase.Toriel));

            st = Act(SoulColor.Cyan, rules: new Rules { DestroyTargetsBoss = false });
            PutBoss(st, 0, 3, 0);
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, Devour).Count);
            // a Soul that is whole: the card is used, nothing is healed, no heal is counted
            st = Act(SoulColor.Cyan);
            var froggit = Put(st, 0, 3, 0, CardDatabase.Froggit);
            int heals = st.HealCount;
            Do(st, GameAction.Play(Give(st, 0, Devour), froggit.Uid));
            Assert.IsNull(st.GetUnit(froggit.Uid));
            Assert.AreEqual(heals, st.HealCount);
            Assert.IsTrue(st.Players[0].Killed.Any(c => c.Iid == froggit.Iid));
        }

        // ---------- green ----------
        [Test]
        public void TakeMyHand_MovesTheSoulOrAMonster_BehindTheBoss()
        {
            var st = Act(SoulColor.Green);
            int iid = Give(st, 0, Hand);
            Assert.AreEqual(GameEngine.NeedOwnBossReason, Refused(st, GameAction.Play(iid, st.Players[0].SoulUid)));
            var boss = PutBoss(st, 0, 3, 0);
            var froggit = Put(st, 0, 3, 4, CardDatabase.Froggit);
            var enemy = Put(st, 1, 2, 4, CardDatabase.Froggit);
            CollectionAssert.AreEquivalent(new[] { st.Players[0].SoulUid, froggit.Uid }, GameEngine.ValidTargets(st, 0, Hand), "not the boss, not an enemy");
            Assert.IsNotNull(enemy);
            Do(st, GameAction.Play(iid, st.Players[0].SoulUid));
            var soul = st.SoulOf(0);
            Assert.AreEqual((4, 0), (soul.Row, soul.Col), "behind the boss: toward its own back row");
            Assert.AreEqual(0, st.Board[4, 2]);
            Assert.AreEqual(8, st.Players[0].D);
            Assert.AreEqual(1, Count(st, GameEventType.Move));
            Assert.IsFalse(soul.SkillUsed);
            // the cell is taken now
            Assert.AreEqual("ช่องข้างหลัง Boss ไม่ว่าง", Refused(st, GameAction.Play(Give(st, 0, Hand), froggit.Uid)));
            Assert.IsNotNull(boss);

            // a monster, and a boss on the back row has no cell behind it
            st = Act(SoulColor.Green);
            PutBoss(st, 0, 4, 0);
            var mine = Put(st, 0, 3, 4, CardDatabase.Froggit);
            Do(st, GameAction.Play(Give(st, 0, Hand), mine.Uid));
            Assert.AreEqual((5, 0), (mine.Row, mine.Col));
            Assert.IsFalse(mine.Acted);
            st = Act(SoulColor.Green);
            PutBoss(st, 0, 5, 0);
            Assert.AreEqual("ช่องข้างหลัง Boss ไม่ว่าง", GameEngine.WhyCannotPlay(st, 0, Hand));
        }

        [Test]
        public void TheCardsThatMoveAUnit_DoNotPickOneThatMayNotMove()
        {
            var st = Act(SoulColor.Green);
            PutBoss(st, 0, 3, 0);
            var rooted = Put(st, 0, 3, 4, CardDatabase.Froggit);
            rooted.RootedUntil = st.TurnNumber + 1;
            st.SoulOf(0).AnchoredUntil = st.TurnNumber + 1;
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, Hand).Count, "Root and a held position");
            Assert.AreEqual(GameEngine.NoPlayTargetReason, Refused(st, GameAction.Play(Give(st, 0, Hand), rooted.Uid)));

            st = Act(SoulColor.Green);
            var rock = Put(st, 0, 3, 0, CardDatabase.Rock);
            CollectionAssert.AreEqual(new[] { rock.Uid }, GameEngine.ValidTargets(st, 0, Zzz));
            rock.RootedUntil = st.TurnNumber + 1;
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, Zzz).Count);
            rock.RootedUntil = 0; rock.AnchoredUntil = st.TurnNumber + 1;
            Assert.AreEqual(0, GameEngine.ValidTargets(st, 0, Zzz).Count);
            Assert.AreEqual(GameEngine.NoPlayTargetReason, Refused(st, GameAction.Play(Give(st, 0, Zzz), rock.Uid)));
        }

        [Test]
        public void ZzzBlockTheWay_PutsAFamousMonsterInFrontOfTheSoul()
        {
            var st = Act(SoulColor.Green);
            var rock = Put(st, 0, 5, 0, CardDatabase.Rock);
            var plain = Put(st, 0, 3, 0, CardDatabase.Froggit);
            var theirs = Put(st, 1, 0, 0, CardDatabase.Rock);
            int iid = Give(st, 0, Zzz);
            CollectionAssert.AreEqual(new[] { rock.Uid }, GameEngine.ValidTargets(st, 0, Zzz), "its own, with Famous");
            Assert.IsNotNull(plain); Assert.IsNotNull(theirs);
            Do(st, GameAction.Play(iid, rock.Uid));
            Assert.AreEqual((3, 2), (rock.Row, rock.Col));
            Assert.AreEqual(rock.Uid, st.Board[3, 2]);
            Assert.AreEqual(0, st.Board[5, 0]);
            Assert.AreEqual(7, st.Players[0].D);
            // the cell is taken now
            var other = Put(st, 0, 5, 1, CardDatabase.Rock);
            Assert.AreEqual("ช่องข้างหน้า Soul ไม่ว่าง", Refused(st, GameAction.Play(Give(st, 0, Zzz), other.Uid)));
        }

        [Test]
        public void ZzzBlockTheWay_NeedsFamousThatCounts_AndACellOnItsOwnSide()
        {
            var st = Act(SoulColor.Green);
            Put(st, 0, 3, 0, CardDatabase.Froggit);
            Assert.AreEqual(GameEngine.NoPlayTargetReason, GameEngine.WhyCannotPlay(st, 0, Zzz), "no Famous monster");
            var rock = Put(st, 0, 5, 0, CardDatabase.Rock);
            Assert.IsNull(GameEngine.WhyCannotPlay(st, 0, Zzz));
            rock.SilencedUntil = st.TurnNumber + 1;
            Assert.AreEqual(GameEngine.NoPlayTargetReason, GameEngine.WhyCannotPlay(st, 0, Zzz), "a silenced monster is not Famous");
            rock.SilencedUntil = 0;
            // the Soul on the front row of its side: the cell ahead is the other side
            var soul = st.SoulOf(0);
            st.Board[soul.Row, soul.Col] = 0; soul.Row = 3; st.Board[3, 2] = soul.Uid;
            Assert.AreEqual("ช่องข้างหน้า Soul ไม่ว่าง", GameEngine.WhyCannotPlay(st, 0, Zzz));
        }

        // ---------- red ----------
        [Test]
        public void FillYourDetermination_HealsTheSoulInFull_For10D()
        {
            var st = Act();
            int iid = Give(st, 0, Fill);
            st.SoulOf(0).Hp = 3;
            StringAssert.StartsWith("D ไม่พอ", Refused(st, GameAction.Play(iid)));
            st.Players[0].MaxD = 10; st.Players[0].D = 10;
            int heals = st.HealCount;
            Do(st, GameAction.Play(iid));
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            Assert.AreEqual(0, st.Players[0].D);
            Assert.AreEqual(heals + 1, st.HealCount);
            // a Soul that is whole: used all the same, and no heal is counted
            st.Players[0].D = 10;
            Do(st, GameAction.Play(Give(st, 0, Fill)));
            Assert.AreEqual(heals + 1, st.HealCount);
        }

        [Test]
        public void DapperBlook_GivesAMonsterTwoMaxHp_AndIsNoHeal()
        {
            var st = Act();
            int iid = Give(st, 0, Dapper);
            Assert.AreEqual(GameEngine.NoPlayTargetReason, Refused(st, GameAction.Play(iid, st.Players[0].SoulUid)), "no monster on the board");
            var froggit = Put(st, 0, 3, 0, CardDatabase.Froggit);
            var theirs = Put(st, 1, 2, 0, Hitter);
            theirs.Hp = 2;
            var boss = PutBoss(st, 0, 3, 4);
            CollectionAssert.AreEquivalent(new[] { froggit.Uid, theirs.Uid, boss.Uid }, GameEngine.ValidTargets(st, 0, Dapper), "any monster or boss, no Soul");
            int heals = st.HealCount, changes = st.HpChangeCount;
            Do(st, GameAction.Play(iid, froggit.Uid));
            Assert.AreEqual(3, froggit.Hp); Assert.AreEqual(3, froggit.MaxHp);
            Do(st, GameAction.Play(Give(st, 0, Dapper), theirs.Uid));
            Assert.AreEqual(4, theirs.Hp); Assert.AreEqual(7, theirs.MaxHp);
            Assert.AreEqual(heals, st.HealCount); Assert.AreEqual(changes, st.HpChangeCount);
            Assert.AreEqual(7, st.Players[0].D);

            st = Act(rules: new Rules { BuffCountsAsHeal = true });
            froggit = Put(st, 0, 3, 0, CardDatabase.Froggit);
            Do(st, GameAction.Play(Give(st, 0, Dapper), froggit.Uid));
            Assert.AreEqual(1, st.HealCount);
        }

        [Test]
        public void ToTheTorielsHome_ChangesTheField_AndANewShopOpens()
        {
            var st = Act();
            st.FieldDeck.Add(new CardInstance(st.NextIid++, CardDatabase.Ruins));
            st.FieldDeck.Add(new CardInstance(st.NextIid++, CardDatabase.TorielsHome));
            int iid = Give(st, 0, ToHome);
            Assert.IsTrue(GameEngine.PlayNeedsChoice(st, ToHome));
            Assert.AreEqual(GameEngine.PlayChoiceReason, Refused(st, GameAction.Play(iid)), "a choice has to be named");
            int round = st.ShopRound;
            Do(st, GameAction.PlayChoice(iid, 0));
            Assert.AreEqual(CardDatabase.TorielsHome, st.FieldCard.Cid);
            CollectionAssert.AreEqual(new[] { CardDatabase.Ruins, CardDatabase.Blank }, st.FieldDeck.Select(c => c.Cid).ToArray(), "the old field under the deck");
            Assert.AreEqual(1, Count(st, GameEventType.Field));
            Assert.AreEqual(round + 1, st.ShopRound, "a change of field: a new shop");
            Assert.AreEqual(st.Rules.ShopSize, st.Shop.Count);
            Assert.AreEqual(0, st.Players[0].Bag.Count);
            Assert.AreEqual(7, st.Players[0].D);
            // it is the field already: only the item is left to choose
            int again = Give(st, 0, ToHome);
            StringAssert.Contains("เป็นสนามอยู่แล้ว", GameEngine.WhyCannotChoose(st, 0, ToHome, 0));
            StringAssert.Contains("เป็นสนามอยู่แล้ว", Refused(st, GameAction.PlayChoice(again, 0)));
            Assert.IsNull(GameEngine.WhyCannotPlay(st, 0, ToHome));

            st = Act(rules: new Rules { FieldCardOpensShop = false });
            st.FieldDeck.Add(new CardInstance(st.NextIid++, CardDatabase.TorielsHome));
            round = st.ShopRound;
            Do(st, GameAction.PlayChoice(Give(st, 0, ToHome), 0));
            Assert.AreEqual(round, st.ShopRound);
        }

        [Test]
        public void ToTheTorielsHome_GivesAToyKnife_AndCannotBeUsedWhenNeitherCanHappen()
        {
            var st = Act();
            int iid = Give(st, 0, ToHome);
            StringAssert.Contains("ในเด็ค Field", GameEngine.WhyCannotChoose(st, 0, ToHome, 0), "no Toriel's Home in the Field deck");
            Do(st, GameAction.PlayChoice(iid, 1));
            Assert.AreEqual(1, st.Players[0].Bag.Count);
            Assert.AreEqual(Knife, st.Players[0].Bag[0].Cid);
            Assert.AreEqual(CardDatabase.Blank, st.FieldCard.Cid);
            Assert.AreEqual(1, Count(st, GameEventType.ItemGained));
            // a full bag and no Toriel's Home: nothing can happen
            while (!GameEngine.BagFull(st, 0)) Bag(st, 0, CardDatabase.DogBone);
            int again = Give(st, 0, ToHome);
            Assert.AreEqual(GameEngine.BagFullReason(st), GameEngine.WhyCannotChoose(st, 0, ToHome, 1));
            Assert.IsNotNull(GameEngine.WhyCannotPlay(st, 0, ToHome));
            Assert.IsNotNull(Refused(st, GameAction.PlayChoice(again, 1)));
            Assert.IsTrue(InHand(st, 0, again));
            Assert.AreEqual(7, st.Players[0].D, "only the first one was paid for");
            // with the field to change, the card can be used again, for the field
            st.FieldDeck.Add(new CardInstance(st.NextIid++, CardDatabase.TorielsHome));
            Assert.IsNull(GameEngine.WhyCannotPlay(st, 0, ToHome));
            Assert.AreEqual(GameEngine.BagFullReason(st), Refused(st, GameAction.PlayChoice(again, 1)));
            Do(st, GameAction.PlayChoice(again, 0));
        }

        [Test]
        public void TorielsGift_GivesThePie_WhileItsOwnBossIsOnTheBoard()
        {
            var st = Act();
            int iid = Give(st, 0, Gift);
            Assert.AreEqual(GameEngine.NeedOwnBossReason, Refused(st, GameAction.Play(iid)));
            PutBoss(st, 1, 2, 0);
            Assert.AreEqual(GameEngine.NeedOwnBossReason, Refused(st, GameAction.Play(iid)), "the boss of the other side does not count");
            PutBoss(st, 0, 3, 0);
            Do(st, GameAction.Play(iid));
            Assert.AreEqual(Butter, st.Players[0].Bag.Single().Cid);
            Assert.AreEqual(5, st.Players[0].D);
            while (!GameEngine.BagFull(st, 0)) Bag(st, 0, CardDatabase.DogBone);
            Assert.AreEqual(GameEngine.BagFullReason(st), Refused(st, GameAction.Play(Give(st, 0, Gift))));
        }

        [Test]
        public void PawSweep_DealsAsMuchAsHpWasGivenBack_AndNeverKillsASoul()
        {
            var st = Act();
            int iid = Give(st, 0, Paw);
            Assert.AreEqual(GameEngine.NoHealYetReason, Refused(st, GameAction.Play(iid, st.Players[1].SoulUid)), "nothing has been healed yet");
            st.HealCount = 3;
            var blook = Put(st, 1, 2, 0, Hitter);
            CollectionAssert.AreEquivalent(new[] { st.Players[0].SoulUid, st.Players[1].SoulUid, blook.Uid }, GameEngine.ValidTargets(st, 0, Paw), "any unit");
            Do(st, GameAction.Play(iid, blook.Uid));
            Assert.AreEqual(2, blook.Hp);
            Assert.AreEqual(2, st.Players[0].D);
            // a Soul keeps 1 HP
            st.Players[0].D = 9;
            st.SoulOf(1).Hp = 2;
            Do(st, GameAction.Play(Give(st, 0, Paw), st.Players[1].SoulUid));
            Assert.AreEqual(1, st.SoulOf(1).Hp);
            Assert.IsFalse(st.Winner.HasValue);
            st.Players[0].D = 9;
            Do(st, GameAction.Play(Give(st, 0, Paw), st.Players[1].SoulUid));
            Assert.AreEqual(1, st.SoulOf(1).Hp);
            Assert.IsFalse(st.Winner.HasValue);
        }

        [Test]
        public void PawSweep_IsOrdinaryDamage_TheFieldAddsToIt_AndTheKillGivesG()
        {
            var st = Act();
            st.FieldCard = new CardInstance(9001, CardDatabase.StrangeForest);
            st.HealCount = 2;
            var blook = Put(st, 1, 2, 0, CardDatabase.Napstablook);
            blook.Hp = 3;
            Do(st, GameAction.Play(Give(st, 0, Paw), blook.Uid));
            Assert.IsNull(st.GetUnit(blook.Uid), "2 and 1 from the field");
            Assert.AreEqual(3, st.Players[0].Gold);

            st = Act(rules: new Rules { CountDamageNeedsCount = false });
            Do(st, GameAction.Play(Give(st, 0, Paw), st.Players[1].SoulUid));
            Assert.AreEqual(20, st.SoulOf(1).Hp, "used with a count of 0: nothing");
        }

        [Test]
        public void TheHealCount_CountsEveryTimeHpReallyWentUp()
        {
            var st = Act();
            Assert.AreEqual(0, st.HealCount);
            // an item on a wounded Soul
            st.SoulOf(0).Hp = 15;
            Do(st, GameAction.UseItem(Bag(st, 0, CardDatabase.DogBone), st.Players[0].SoulUid));
            Assert.AreEqual(1, st.HealCount);
            // a Killed effect that heals the other Soul, wounded or whole
            st.SoulOf(1).Hp = 10;
            var veg = Put(st, 0, 3, 0, CardDatabase.Vegetoid);
            GameEngine.ApplyDamage(st, veg.Uid, 9, "test");
            Assert.AreEqual(14, st.SoulOf(1).Hp);
            Assert.AreEqual(2, st.HealCount);
            st.SoulOf(1).Hp = 20;
            veg = Put(st, 0, 3, 0, CardDatabase.Vegetoid);
            GameEngine.ApplyDamage(st, veg.Uid, 9, "test");
            Assert.AreEqual(2, st.HealCount, "nothing was healed");
            // damage is no heal
            GameEngine.ApplyDamage(st, st.Players[1].SoulUid, 3, "test");
            Assert.AreEqual(2, st.HealCount);
            // the field at the start of a turn, for the other player too
            st.FieldCard = new CardInstance(9001, CardDatabase.TorielsHome);
            ToOtherAct(st);
            Assert.AreEqual(18, st.SoulOf(1).Hp);
            Assert.AreEqual(3, st.HealCount);
            // a monster of the other side healed in its turn
            var dog = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            dog.Hp = 1;
            Do(st, GameAction.UseItem(Bag(st, 1, CardDatabase.DogBone), dog.Uid));
            Assert.AreEqual(4, st.HealCount);
            Assert.GreaterOrEqual(st.HpChangeCount, st.HealCount, "the boss's count has the hits as well");
        }

        [Test]
        public void TheTextOfPawSweep_ShowsTheCountOfTheGameOnScreen()
        {
            var card = CardDatabase.CreateDefault()[Paw];
            StringAssert.Contains(CardDatabase.HealCountMark, card.effect);
            int before = KeywordText.ShownHealCount;
            try
            {
                KeywordText.ShownHealCount = 4;
                string text = KeywordText.CardText(card.Keywords, card.effect);
                StringAssert.Contains("(ตอนนี้ 4)", text);
                StringAssert.DoesNotContain("{", text);
                KeywordText.ShownHealCount = 0;
                StringAssert.Contains("(ตอนนี้ 0)", KeywordText.CardText(card.Keywords, card.effect));
            }
            finally { KeywordText.ShownHealCount = before; }
        }

        // ---------- yellow ----------
        [Test]
        public void ItsYou_TurnsAnAttackOnTheAttacker()
        {
            var st = Act(SoulColor.Yellow);
            int trap = Give(st, 0, ItsYou);
            Do(st, GameAction.Play(trap));
            var poke = Put(st, 1, 2, 2, Poke);   // 2 ATK, 5 HP, my Soul in its line
            ToOtherFight(st);
            Do(st, GameAction.Attack(poke.Uid));
            Assert.AreEqual(20, st.SoulOf(0).Hp, "the attack did not happen");
            Assert.AreEqual(3, poke.Hp, "it took its own ATK");
            Assert.IsTrue(poke.Acted);
            Assert.AreEqual(0, st.Players[0].Traps.Count);
            Assert.IsTrue(st.Players[0].Actived.Any(c => c.Iid == trap));
            Assert.AreEqual(1, Count(st, GameEventType.TrapSprung));
            Assert.AreEqual("ยูนิตนี้ทำการไปแล้วในเทิร์นนี้ (1 อย่างต่อเทิร์น)", Refused(st, GameAction.Attack(poke.Uid)));
        }

        [Test]
        public void ItsYou_KillsAnAttackerWithEnoughAtk_AndItsOwnerGetsTheG()
        {
            var st = Act(SoulColor.Yellow);
            Do(st, GameAction.Play(Give(st, 0, ItsYou)));
            var hitter = Put(st, 1, 2, 2, Hitter);   // 5 ATK, 5 HP, 1 D
            ToOtherFight(st);
            Do(st, GameAction.Attack(hitter.Uid));
            Assert.IsNull(st.GetUnit(hitter.Uid));
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            Assert.AreEqual(1, st.Players[0].Gold, "the owner of the trap killed it");
            Assert.IsTrue(st.Players[1].Killed.Any(c => c.Iid == hitter.Iid));
        }

        [Test]
        public void ItsYou_AnAttackOnEveryUnit_HitsOnlyTheAttackerOnce()
        {
            var st = Act(SoulColor.Yellow);
            Do(st, GameAction.Play(Give(st, 0, ItsYou)));
            var toriel = PutBoss(st, 1, 2, 0);
            var mine = Put(st, 0, 3, 4, CardDatabase.Napstablook);
            var theirs = Put(st, 1, 2, 4, CardDatabase.Napstablook);
            ToOtherFight(st);
            Do(st, GameAction.Attack(toriel.Uid));
            Assert.AreEqual(st.Cards[CardDatabase.Toriel].hp - 1, toriel.Hp);
            Assert.AreEqual(5, mine.Hp); Assert.AreEqual(5, theirs.Hp);
            Assert.AreEqual(1, Count(st, GameEventType.Damage));
            Assert.AreEqual(0, st.Players[0].Traps.Count);
        }

        [Test]
        public void ItsYou_DoesNotWaitForTheShotOfTheYellowSoul()
        {
            var st = Act(SoulColor.Yellow, SoulColor.Yellow);
            Do(st, GameAction.Play(Give(st, 0, ItsYou)));
            ToOtherFight(st);
            Do(st, GameAction.SoulShoot());
            Assert.Less(st.SoulOf(0).Hp, 20, "the shot landed");
            Assert.AreEqual(20, st.SoulOf(1).Hp);
            Assert.AreEqual(1, st.Players[0].Traps.Count);
        }

        [Test]
        public void Education_RaisesMaxDForGood_PastTheCap_AndGivesNoD()
        {
            var st = Act(SoulColor.Yellow);
            Do(st, GameAction.Play(Give(st, 0, Education)));
            Assert.AreEqual(10, st.Players[0].MaxD);
            Assert.AreEqual(6, st.Players[0].D, "no D is given");
            Assert.AreEqual(1, st.Players[0].MaxDBonus);
            Assert.AreEqual(st.Rules.MaxDCap + 1, GameEngine.MaxDCapOf(st, 0));
            Assert.AreEqual(st.Rules.MaxDCap, GameEngine.MaxDCapOf(st, 1), "the other player's cap is the rule's");
            // at the cap already: one more
            Do(st, GameAction.Play(Give(st, 0, Education)));
            Assert.AreEqual(11, st.Players[0].MaxD);
            ToOtherAct(st); ToOtherAct(st);
            Assert.AreEqual(12, st.Players[0].MaxD, "10 of the rule and 2 of the cards");
            Assert.AreEqual(12, st.Players[0].D);
            ToOtherAct(st); ToOtherAct(st);
            Assert.AreEqual(12, st.Players[0].MaxD, "its own cap");
            Assert.AreEqual(10, st.Players[1].MaxD);
        }

        [Test]
        public void Education_TheKnobs()
        {
            var st = Act(SoulColor.Yellow, rules: new Rules { MaxDGainBreaksCap = false });
            st.Players[0].MaxD = 10; st.Players[0].D = 10;
            Do(st, GameAction.Play(Give(st, 0, Education)));
            Assert.AreEqual(10, st.Players[0].MaxD, "it stops at the cap");

            st = Act(SoulColor.Yellow, rules: new Rules { MaxDGainRefills = true });
            Do(st, GameAction.Play(Give(st, 0, Education)));
            Assert.AreEqual(10, st.Players[0].MaxD);
            Assert.AreEqual(7, st.Players[0].D, "9 less 3, and the 1 it gave");
        }

        // ---------- green: Kill or be Killed (2026-12-30) ----------
        [Test]
        public void KillOrBeKilled_TwoMonstersHitInTurn_MineFirst_UntilOneDies()
        {
            var st = Act(SoulColor.Green);
            var mine = Put(st, 0, 3, 0, Poke);     // 2 ATK, 5 HP
            mine.SummonedTurn = st.TurnNumber;     // it has just come in: it fights all the same
            var theirs = Put(st, 1, 0, 4, Big);    // 1 ATK, 8 HP, 5 D; nowhere near its attack line
            int iid = Give(st, 0, Kill);
            Assert.IsFalse(GameEngine.NeedsTarget(st, Kill), "nobody picks");
            Assert.IsNull(GameEngine.WhyCannotPlay(st, 0, Kill));
            Do(st, GameAction.Play(iid));
            Assert.IsNull(st.GetUnit(theirs.Uid), "8 HP: the fourth hit of 2");
            Assert.AreEqual(2, mine.Hp, "three hits of 1 came back in between");
            Assert.AreEqual(7, Count(st, GameEventType.Attack));
            Assert.AreEqual(7, Count(st, GameEventType.Damage));
            Assert.AreEqual(1, Count(st, GameEventType.Kill));
            Assert.AreEqual(4, st.Players[0].D, "9 less 5");
            Assert.AreEqual(5, st.Players[0].Gold, "the D of what its monster killed");
            Assert.IsFalse(mine.Acted, "not its action of the turn");
            Assert.AreEqual(20, st.SoulOf(0).Hp); Assert.AreEqual(20, st.SoulOf(1).Hp);
            Assert.IsTrue(st.Players[0].Actived.Any(c => c.Iid == iid));
            Assert.IsTrue(st.Players[1].Killed.Any(c => c.Iid == theirs.Iid));
        }

        [Test]
        public void KillOrBeKilled_MyMonsterMayBeTheOneThatDies_AndTheKilledEffectComesAfter()
        {
            var st = Act(SoulColor.Green);
            var mine = Put(st, 0, 3, 0, Poke);
            var theirs = Put(st, 1, 2, 4, Hitter);   // 5 ATK, 5 HP
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.IsNull(st.GetUnit(mine.Uid), "one hit of 5");
            Assert.AreEqual(3, theirs.Hp, "my hit came first");
            Assert.AreEqual(2, Count(st, GameEventType.Attack));
            Assert.AreEqual(1, st.Players[1].Gold, "the other player's monster made the kill");
            Assert.AreEqual(0, st.Players[0].Gold);

            // a monster with Killed that dies in the fight: its effect happens like after any death
            st = Act(SoulColor.Green);
            st.SoulOf(0).Hp = 10;
            Put(st, 0, 3, 0, Hitter);
            var veg = Put(st, 1, 2, 4, CardDatabase.Vegetoid);   // Killed: 4 HP for the Soul of its enemy
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.IsNull(st.GetUnit(veg.Uid));
            Assert.AreEqual(14, st.SoulOf(0).Hp);
        }

        [Test]
        public void KillOrBeKilled_WithoutAMonsterOnEachSide_IsUsedAndNothingHappens_ABossIsOne()
        {
            // the owner's ruling of 2026-12-30: the card can be used all the same
            var st = Act(SoulColor.Green);
            Assert.IsNull(GameEngine.WhyCannotPlay(st, 0, Kill));
            int iid = Give(st, 0, Kill);
            Do(st, GameAction.Play(iid));   // only the two Souls
            Assert.AreEqual(4, st.Players[0].D, "9 less 5");
            Assert.IsTrue(st.Players[0].Actived.Any(c => c.Iid == iid));
            Assert.AreEqual(0, Count(st, GameEventType.Attack)); Assert.AreEqual(0, Count(st, GameEventType.Damage));
            Assert.AreEqual(20, st.SoulOf(0).Hp); Assert.AreEqual(20, st.SoulOf(1).Hp);

            st = Act(SoulColor.Green);
            var mine = Put(st, 0, 3, 0, Poke);
            Do(st, GameAction.Play(Give(st, 0, Kill)));   // no monster of the other side
            Assert.AreEqual(0, Count(st, GameEventType.Attack));
            Assert.AreEqual(5, mine.Hp); Assert.AreEqual(20, st.SoulOf(1).Hp);

            st = Act(SoulColor.Green);
            var theirs = Put(st, 1, 2, 0, CardDatabase.Froggit);
            Do(st, GameAction.Play(Give(st, 0, Kill)));   // no monster of mine
            Assert.AreEqual(0, Count(st, GameEventType.Attack));
            Assert.AreEqual(1, theirs.Hp); Assert.AreEqual(20, st.SoulOf(0).Hp);

            // a boss is a monster
            var boss = PutBoss(st, 0, 3, 0);   // Toriel, 1 ATK
            st.Players[0].D = 9;
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.IsNull(st.GetUnit(theirs.Uid), "Froggit has 1 HP");
            Assert.AreEqual(st.Cards[CardDatabase.Toriel].hp, boss.Hp);
        }

        [Test]
        public void KillOrBeKilled_EveryHitPicksItsAttackerAndItsTargetAgain_TheSidesInTurn_NeverASoul()
        {
            // the owner's ruling of 2026-12-30: A of mine hits B, C of theirs hits A, D of mine hits B, B hits A, ...
            bool otherAttacker = false, otherTarget = false;
            for (uint seed = 1; seed <= 12; seed++)
            {
                List<(int, int, int, int)> first = null;
                for (int run = 0; run < 2; run++)
                {
                    var st = Act(SoulColor.Green, seed: seed);
                    var all = new[] { Put(st, 0, 3, 0, Poke), Put(st, 0, 3, 1, Poke), Put(st, 1, 2, 0, Poke), Put(st, 1, 2, 1, Poke) };
                    Do(st, GameAction.Play(Give(st, 0, Kill)));
                    Assert.AreEqual(1, all.Count(u => st.GetUnit(u.Uid) == null), "seed " + seed + ": it ends with the first death");
                    var hits = st.Events.Where(e => e.Type == GameEventType.Attack).Select(e => (e.FromR, e.FromC, e.ToR, e.ToC)).ToList();
                    Assert.GreaterOrEqual(hits.Count, 5, "seed " + seed + ": three hits of 2 on one monster of 5 HP, the sides in turn");
                    Assert.AreEqual(hits.Count, Count(st, GameEventType.Damage), "seed " + seed + ": every hit landed");
                    for (int i = 0; i < hits.Count; i++)
                    {
                        // mine stand in row 3, theirs in row 2: my side hits first, then they take turns
                        Assert.AreEqual(i % 2 == 0 ? 3 : 2, hits[i].Item1, "seed " + seed + " hit " + i + ": whose hit it is");
                        Assert.AreEqual(i % 2 == 0 ? 2 : 3, hits[i].Item3, "seed " + seed + " hit " + i + ": a monster of the other side");
                    }
                    Assert.AreEqual(2 * hits.Count, all.Sum(u => 5 - u.Hp) + 1, "seed " + seed + ": every hit took 2 (the one that died had 1 left)");
                    Assert.AreEqual(20, st.SoulOf(0).Hp); Assert.AreEqual(20, st.SoulOf(1).Hp);
                    if (run == 0) first = hits; else CollectionAssert.AreEqual(first, hits, "seed " + seed + " replays the same");
                    // a side whose hits did not all come from one monster, or did not all go to one
                    for (int side = 0; side < 2; side++)
                    {
                        var ofSide = hits.Where((h, i) => i % 2 == side).ToList();
                        otherAttacker |= ofSide.Select(h => h.Item2).Distinct().Count() > 1;
                        otherTarget |= ofSide.Select(h => h.Item4).Distinct().Count() > 1;
                    }
                }
            }
            Assert.IsTrue(otherAttacker, "the attacker is picked again");
            Assert.IsTrue(otherTarget, "the target is picked again");
        }

        [Test]
        public void KillOrBeKilled_TheKnob_TheFirstTwoFightItOut_TheSameSeedTheSamePair()
        {
            var pairs = new HashSet<(int, int)>();
            for (uint seed = 1; seed <= 12; seed++)
            {
                (int, int) first = (-1, -1);
                for (int run = 0; run < 2; run++)
                {
                    var st = Act(SoulColor.Green, seed: seed, rules: new Rules { DuelRepicksEachHit = false });
                    var mine = new[] { Put(st, 0, 3, 0, Poke), Put(st, 0, 3, 1, Poke) };
                    var theirs = new[] { Put(st, 1, 2, 0, Poke), Put(st, 1, 2, 1, Poke) };
                    Do(st, GameAction.Play(Give(st, 0, Kill)));
                    // Poke against Poke: three hits of 2 kill the other one, two came back
                    Assert.AreEqual(1, theirs.Count(u => st.GetUnit(u.Uid) == null), "seed " + seed);
                    Assert.AreEqual(1, theirs.Count(u => u.Hp == 5), "seed " + seed + ": the other one was not in it");
                    Assert.AreEqual(1, mine.Count(u => u.Hp == 1), "seed " + seed);
                    Assert.AreEqual(1, mine.Count(u => u.Hp == 5), "seed " + seed);
                    Assert.AreEqual(20, st.SoulOf(0).Hp); Assert.AreEqual(20, st.SoulOf(1).Hp);
                    var pair = (System.Array.FindIndex(mine, u => u.Hp == 1), System.Array.FindIndex(theirs, u => st.GetUnit(u.Uid) == null));
                    if (run == 0) first = pair; else Assert.AreEqual(first, pair, "seed " + seed + " replays the same");
                    pairs.Add(pair);
                }
            }
            Assert.Greater(pairs.Count, 1, "the pair is not always the same");
        }

        [Test]
        public void KillOrBeKilled_AMonsterWithNoAtkNeverAttacks_ItsSideLosesTheHit()
        {
            // the owner's rulings of 2026-12-30. Nobody on the board has ATK, whatever the field adds: the card is used and nothing happens
            var st = Act(SoulColor.Green);
            st.FieldCard = new CardInstance(9001, CardDatabase.StrangeForest);   // every hit deals 1 more
            var mine = Put(st, 0, 3, 0, Dummy);                 // 0 ATK, 2 HP
            var theirs = Put(st, 1, 2, 0, CardDatabase.Rock);   // 0 ATK, 5 HP
            int iid = Give(st, 0, Kill);
            Assert.IsNull(GameEngine.WhyCannotPlay(st, 0, Kill));
            Do(st, GameAction.Play(iid));
            Assert.IsTrue(st.Players[0].Actived.Any(c => c.Iid == iid));
            Assert.AreEqual(4, st.Players[0].D, "9 less 5");
            Assert.AreEqual(0, Count(st, GameEventType.Attack));
            Assert.AreEqual(2, mine.Hp); Assert.AreEqual(5, theirs.Hp);

            // my side has nobody to hit with: only the other side hits
            st = Act(SoulColor.Green);
            mine = Put(st, 0, 3, 0, CardDatabase.Rock);
            theirs = Put(st, 1, 2, 0, Poke);                    // 2 ATK
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.IsNull(st.GetUnit(mine.Uid), "5 HP: three hits of 2");
            Assert.AreEqual(5, theirs.Hp, "Rock never hit");
            Assert.AreEqual(3, Count(st, GameEventType.Attack));
            Assert.IsTrue(st.Events.Where(e => e.Type == GameEventType.Attack).All(e => e.FromR == 2), "every hit came from the other side");

            // a side with one monster that has ATK and one that has none: it is always the first that hits, and either may be hit
            bool dummyHit = false;
            for (uint seed = 1; seed <= 8; seed++)
            {
                st = Act(SoulColor.Green, seed: seed);
                var dummy = Put(st, 0, 3, 0, Dummy);
                Put(st, 0, 3, 1, Poke);
                Put(st, 1, 2, 4, Big);                          // 1 ATK, 8 HP
                Do(st, GameAction.Play(Give(st, 0, Kill)));
                var hits = st.Events.Where(e => e.Type == GameEventType.Attack).ToList();
                Assert.IsTrue(hits.Where(e => e.FromR == 3).All(e => e.FromC == 1), "seed " + seed + ": Dummy never attacks");
                dummyHit |= hits.Any(e => e.ToR == 3 && e.ToC == 0);
                Assert.AreEqual(2, GameEngine.MonstersOf(st, 0).Count + GameEngine.MonstersOf(st, 1).Count, "seed " + seed);
                Assert.IsTrue(st.GetUnit(dummy.Uid) == null || dummy.Hp == 2 || dummy.Hp == 1);
            }
            Assert.IsTrue(dummyHit, "a monster with no ATK is still a target");

            // the field bonus counts for the ones that attack
            st = Act(SoulColor.Green);
            st.FieldCard = new CardInstance(9001, CardDatabase.StrangeForest);
            mine = Put(st, 0, 3, 0, Poke);
            theirs = Put(st, 1, 2, 0, Big);
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.IsNull(st.GetUnit(theirs.Uid), "8 HP: three hits of 2 + 1");
            Assert.AreEqual(1, mine.Hp, "two hits of 1 + 1 came back");
        }

        [Test]
        public void KillOrBeKilled_TheOpponentsTraps_AnAttackTurnedOnItself_AHitCancelled_AHitSentElsewhere()
        {
            // It's you!: the first hit is my monster's attack
            var st = Act(SoulColor.Green);
            var mine = Put(st, 0, 3, 0, Hitter);
            var theirs = Put(st, 1, 2, 0, Poke);
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, ItsYou));
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.IsNull(st.GetUnit(mine.Uid), "it took its own 5");
            Assert.AreEqual(5, theirs.Hp);
            Assert.AreEqual(1, Count(st, GameEventType.TrapSprung));
            Assert.AreEqual(1, Count(st, GameEventType.Attack), "a monster died: over");
            Assert.AreEqual(1, st.Players[1].Gold, "the owner of the trap killed it");

            // Protect from killing: the first hit is cancelled and the monster is whole again; the fight goes on
            st = Act(SoulColor.Green);
            mine = Put(st, 0, 3, 0, Poke);
            theirs = Put(st, 1, 2, 0, Poke);
            theirs.Hp = 1;
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, CardDatabase.ProtectFromKilling));
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.AreEqual(1, Count(st, GameEventType.TrapSprung));
            Assert.IsNull(st.GetUnit(mine.Uid), "5 HP against 5 HP, and it lost its first hit");
            Assert.AreEqual(1, theirs.Hp);
            Assert.AreEqual(0, st.Players[1].Traps.Count);

            // Wrong switch: the first hit goes elsewhere (here a Soul: nothing else is left), and the two fight on
            st = Act(SoulColor.Green);
            mine = Put(st, 0, 3, 0, Hitter);
            theirs = Put(st, 1, 2, 0, Poke);
            st.Players[1].Traps.Add(new CardInstance(st.NextIid++, CardDatabase.WrongSwitch));
            Do(st, GameAction.Play(Give(st, 0, Kill)));
            Assert.AreEqual(1, Count(st, GameEventType.TrapSprung));
            Assert.AreEqual(35, st.SoulOf(0).Hp + st.SoulOf(1).Hp, "one of the Souls took the 5");
            Assert.AreEqual(3, mine.Hp, "then the other monster hit back");
            Assert.IsNull(st.GetUnit(theirs.Uid), "and the next hit landed");
        }

        // ---------- the items ----------
        [Test]
        public void SpiderDonut_HealsFive_AndRootsTheUnit()
        {
            var st = Act();
            var soul = st.SoulOf(0);
            soul.Hp = 10;
            Do(st, GameAction.UseItem(Bag(st, 0, Donut), soul.Uid));
            Assert.AreEqual(15, soul.Hp);
            Assert.IsTrue(GameEngine.IsRooted(st, soul));
            Assert.AreEqual(st.TurnNumber + 1, soul.RootedUntil, "as long as any Root");
            Assert.AreEqual(1, st.HealCount);
            Assert.AreEqual(1, Count(st, GameEventType.Rooted));
            // any unit, whole or not
            st = Act();
            var theirs = Put(st, 1, 2, 0, Hitter);
            CollectionAssert.AreEquivalent(new[] { st.Players[0].SoulUid, st.Players[1].SoulUid, theirs.Uid }, GameEngine.ValidTargets(st, 0, Donut));
            Do(st, GameAction.UseItem(Bag(st, 0, Donut), theirs.Uid));
            Assert.AreEqual(5, theirs.Hp);
            Assert.IsTrue(GameEngine.IsRooted(st, theirs));
            Assert.AreEqual(0, st.HealCount, "no HP came back");
        }

        [Test]
        public void ToyKnife_AndButterscotchPie()
        {
            var st = Act();
            Do(st, GameAction.UseItem(Bag(st, 0, Knife), st.Players[1].SoulUid));
            Assert.AreEqual(17, st.SoulOf(1).Hp);
            ToOtherAct(st); ToOtherAct(st);
            var blook = Put(st, 0, 3, 0, CardDatabase.Napstablook);
            Do(st, GameAction.UseItem(Bag(st, 0, Knife), blook.Uid));
            Assert.AreEqual(2, blook.Hp, "any unit");
            ToOtherAct(st); ToOtherAct(st);
            st.SoulOf(0).Hp = 5;
            var theirs = Put(st, 1, 2, 0, CardDatabase.Napstablook);
            theirs.Hp = 1;
            int pie = Bag(st, 0, Butter);
            CollectionAssert.AreEquivalent(new[] { st.Players[0].SoulUid, blook.Uid }, GameEngine.ValidTargets(st, 0, Butter), "its own wounded units");
            Do(st, GameAction.UseItem(pie, st.Players[0].SoulUid));
            Assert.AreEqual(13, st.SoulOf(0).Hp);
        }

        // ---------- the bot ----------
        private static GameAction BotStep(GameState st) => new BotPlayer(1).Step(st);

        private static void AssertPlays(GameAction a, int iid, string why)
        {
            Assert.IsNotNull(a, why);
            Assert.IsTrue(a.Type == ActionType.Play && a.Iid == iid, why + ": " + a);
        }

        private static void AssertDoesNotPlay(GameAction a, int iid, string why)
        {
            Assert.IsFalse(a != null && a.Type == ActionType.Play && a.Iid == iid, why + ": " + a);
        }

        [Test]
        public void TheBot_UsesEducationAndPinkSpare_WhileItsSoulIsInNoAttackLine()
        {
            var st = Act(SoulColor.Yellow);
            int iid = Give(st, 0, Education);
            AssertPlays(BotStep(st), iid, "Education at once");
            Put(st, 1, 2, 2, Hitter);   // aims at the bot's Soul
            AssertDoesNotPlay(BotStep(st), iid, "not while its Soul is threatened");

            st = Act(SoulColor.Purple);
            iid = Give(st, 0, Pink);
            AssertPlays(BotStep(st), iid, "Pink spare at once");
        }

        [Test]
        public void TheBot_UsesKillOrBeKilled_WhenItsMonstersWinMostPairings()
        {
            var st = Act(SoulColor.Green);
            int iid = Give(st, 0, Kill);
            AssertDoesNotPlay(BotStep(st), iid, "nobody to fight");
            Put(st, 0, 3, 0, Hitter);            // 5 ATK, 5 HP
            Put(st, 1, 2, 4, Poke);              // 2 ATK, 5 HP: dies of the first hit
            Assert.IsTrue(BotPlayer.DuelPays(st, 0));
            AssertPlays(BotStep(st), iid, "its monster wins the only pairing");
            Put(st, 1, 2, 3, Hitter);            // against this one it wins too: it hits first
            Assert.IsTrue(BotPlayer.DuelPays(st, 0));
            Put(st, 0, 3, 1, CardDatabase.Froggit);   // 1 ATK, 1 HP: loses both of its pairings
            Assert.IsFalse(BotPlayer.DuelPays(st, 0), "two won, two lost");
            AssertDoesNotPlay(BotStep(st), iid, "too often its own monster would die");

            st = Act(SoulColor.Green);
            iid = Give(st, 0, Kill);
            Put(st, 0, 3, 0, Dummy); Put(st, 1, 2, 4, CardDatabase.Rock);
            Assert.IsFalse(BotPlayer.DuelPays(st, 0), "neither can hurt the other");
            AssertDoesNotPlay(BotStep(st), iid, "nothing would happen");
        }

        [Test]
        public void TheBot_FillsItsDetermination_WhenTheSoulMissesTen()
        {
            var st = Act();
            st.Players[0].MaxD = 10; st.Players[0].D = 10;
            int iid = Give(st, 0, Fill);
            st.SoulOf(0).Hp = 11;
            AssertDoesNotPlay(BotStep(st), iid, "9 short is not enough");
            st.SoulOf(0).Hp = 10;
            AssertPlays(BotStep(st), iid, "10 short");
        }

        [Test]
        public void TheBot_Devours_TheMonsterThatComesBack_NotTheOneThatGuardsItsSoul()
        {
            var st = Act(SoulColor.Cyan);
            st.SoulOf(0).Hp = 10;
            Put(st, 0, 3, 0, CardDatabase.Froggit);
            var blook = Put(st, 0, 3, 1, CardDatabase.Napstablook);
            int iid = Give(st, 0, Devour);
            var a = BotStep(st);
            AssertPlays(a, iid, "Devour");
            Assert.AreEqual(blook.Uid, a.Target, "Napstablook goes back into the deck");
            // a Soul that misses less than the monster has: not that monster
            st.SoulOf(0).Hp = 17;
            a = BotStep(st);
            AssertPlays(a, iid, "Devour on the small one");
            Assert.AreEqual(st.Board[3, 0], a.Target);
            // the only monster stands between its Soul and an attack: it stays
            st = Act(SoulColor.Cyan);
            st.SoulOf(0).Hp = 10;
            Put(st, 1, 2, 2, Hitter);
            Put(st, 0, 3, 2, CardDatabase.Froggit);
            iid = Give(st, 0, Devour);
            AssertDoesNotPlay(BotStep(st), iid, "the blocker");
        }

        [Test]
        public void TheBot_SweepsWhenItKillsADearMonster_OrTheCountIsHigh()
        {
            var st = Act();
            st.HealCount = 3;
            var blook = Put(st, 1, 2, 0, Big);   // 5 D, 8 HP
            int iid = Give(st, 0, Paw);
            AssertDoesNotPlay(BotStep(st), iid, "it would not die and the count is low");
            blook.Hp = 3;
            var a = BotStep(st);
            AssertPlays(a, iid, "it kills a monster of 5 D");
            Assert.AreEqual(blook.Uid, a.Target);
            blook.Hp = 9; blook.MaxHp = 9;
            st.HealCount = 5;
            a = BotStep(st);
            AssertPlays(a, iid, "a count of 5");
            Assert.AreEqual(st.Players[1].SoulUid, a.Target, "nothing to kill: the enemy Soul");
        }

        [Test]
        public void TheBot_SendsBackTheEnemyWithTheHighestD()
        {
            var st = Act(SoulColor.Cyan);
            Put(st, 0, 3, 0, Big); Put(st, 0, 3, 1, Big);
            Put(st, 1, 2, 0, CardDatabase.Froggit);
            var dear = Put(st, 1, 2, 1, CardDatabase.Napstablook);
            int iid = Give(st, 0, NotNow);
            var a = BotStep(st);
            AssertPlays(a, iid, "Not now");
            Assert.AreEqual(dear.Uid, a.Target);
        }

        [Test]
        public void TheBot_NeverUsesACardThatGivesAnItem_WithAFullBag()
        {
            var st = Act();
            PutBoss(st, 0, 3, 0);
            int gift = Give(st, 0, Gift), home = Give(st, 0, ToHome);
            while (!GameEngine.BagFull(st, 0)) Bag(st, 0, Knife);
            var full = BotStep(st);
            AssertDoesNotPlay(full, gift, "Toriel's gift"); AssertDoesNotPlay(full, home, "To the Toriel's home");
            // with room: the gift first, then the knife of the other card
            st = Act();
            PutBoss(st, 0, 3, 0);
            gift = Give(st, 0, Gift);
            AssertPlays(BotStep(st), gift, "Toriel's gift");
            st = Act();
            home = Give(st, 0, ToHome);
            var pick = BotStep(st);
            AssertPlays(pick, home, "To the Toriel's home");
            Assert.AreEqual(1, pick.Choice, "the item");
        }

        [Test]
        public void TheBot_PutsADummyBetweenItsSoulAndAnAttack()
        {
            var st = Act(SoulColor.Purple);
            Put(st, 1, 2, 2, Hitter);
            int iid = Give(st, 0, Practice);
            var a = BotStep(st);
            AssertPlays(a, iid, "Practice with dummy");
            Assert.IsTrue(a.HasCell);
            Assert.AreEqual((3, 2), (a.R, a.C), "the cell in front of its Soul");
            Do(st, a);
        }

        // ---------- whole games ----------
        private static readonly Dictionary<SoulColor, float[]> HeartsOf = new Dictionary<SoulColor, float[]>
        {
            { SoulColor.Purple, new[] { Practice, TooMuch, Spider, Pink } },
            { SoulColor.Cyan, new[] { NotNow, Hole, Devour } },
            { SoulColor.Green, new[] { Hand, Zzz, Kill } },
            { SoulColor.Red, new[] { Fill, Dapper, ToHome, Gift, Paw } },
            { SoulColor.Yellow, new[] { ItsYou, Education } },
        };

        /// <summary>A deck of 30 for a Soul: its heart Actions of ACTIONS.md, monsters of set 1, Toriel as the boss and Toriel's Home among the fields.</summary>
        private static DeckList HeartDeck(SoulColor soul)
        {
            var d = new DeckList();
            var hearts = HeartsOf[soul];
            int copies = hearts.Length >= 5 ? 2 : 3, n = 0;
            foreach (float cid in hearts) { d.main.Add(new DeckEntry(cid, copies)); n += copies; }
            foreach (float cid in new[] { CardDatabase.Froggit, CardDatabase.Moldsmal, CardDatabase.Loox, CardDatabase.Migosp, CardDatabase.Napstablook,
                         CardDatabase.Rock, CardDatabase.Vegetoid, CardDatabase.Parsnik, CardDatabase.Moldessa })
            { d.main.Add(new DeckEntry(cid, 2)); n += 2; }
            d.main.Add(new DeckEntry(CardDatabase.AnnoyingDog, DeckList.MainSize - n));
            d.fieldPlayer0.AddRange(new[] { CardDatabase.Blank, CardDatabase.TorielsHome, CardDatabase.StrangeForest });
            d.fieldPlayer1.AddRange(new[] { CardDatabase.Blank, CardDatabase.TorielsHome, CardDatabase.Blank });
            d.boss = CardDatabase.Toriel;
            Assert.AreEqual(DeckList.MainSize, d.MainCount);
            return d;
        }

        [Test]
        public void BotAgainstBot_WithTheHeartActions_EveryCardIsUsed_AndNothingBreaks()
        {
            var souls = new[] { SoulColor.Red, SoulColor.Yellow, SoulColor.Purple, SoulColor.Green, SoulColor.Cyan };
            var used = new HashSet<float>();
            var sprung = new HashSet<float>();
            var errors = new List<string>();
            int games = 0, tokens = 0;
            foreach (var a0 in souls)
                foreach (var b0 in souls)
                    for (uint seed = 1; seed <= 4; seed++)
                    {
                        uint gameSeed = 7000 + seed + 10u * (uint)games;
                        var st = GameEngine.CreateGame(new GameOptions
                        {
                            Seed = gameSeed, Names = new[] { "P0", "P1" }, Souls = new[] { a0, b0 },
                            PlayerDecks = new[] { HeartDeck(a0), HeartDeck(b0) },
                        });
                        var bot = new BotPlayer(gameSeed);
                        int steps = 0;
                        while (!st.Winner.HasValue && st.TurnNumber < BotVsBotSimulation.TurnLimit)
                        {
                            var a = bot.Step(st);
                            Assert.IsNotNull(a);
                            float cid = 0f;
                            if (a.Type == ActionType.Play) { var inst = st.Players[st.Current].FindInHand(a.Iid); if (inst != null) cid = inst.Cid; }
                            var held = BotVsBotSimulation.HeldPositions(st);
                            var res = GameEngine.Apply(st, a);
                            BotVsBotSimulation.CheckHeldPositions(st, held, a);   // a card that moves a unit moves only one that may change position
                            if (!res.Ok)
                            {
                                errors.Add(a0 + " vs " + b0 + " seed " + gameSeed + " T" + st.TurnNumber + ": " + a + " failed: " + res.Reason);
                                GameEngine.Apply(st, BotPlayer.FallbackAction(st));
                            }
                            else if (cid != 0f) used.Add(cid);
                            foreach (var e in st.Events) if (e.Type == GameEventType.TrapSprung) sprung.Add(e.Cid);
                            BotVsBotSimulation.CheckInvariants(st);
                            foreach (var p in st.Players)
                            {
                                Assert.GreaterOrEqual(p.Gold, 0);
                                Assert.LessOrEqual(p.Bag.Count, st.Rules.BagSize);
                            }
                            tokens += st.Units.Values.Count(u => u.Token) > 0 ? 1 : 0;
                            st.Events.Clear();
                            Assert.Less(++steps, BotVsBotSimulation.StepLimit);
                        }
                        games++;
                    }
            Assert.AreEqual(0, errors.Count, string.Join("\n", errors.Take(10)));
            var missing = CardDatabase.HeartActions.Where(c => !used.Contains(c)).Select(c => CardDatabase.CreateDefault()[c].cardName).ToList();
            Assert.AreEqual(0, missing.Count, "never used in " + games + " games: " + string.Join(", ", missing));
            Assert.IsTrue(sprung.Contains(Hole), "Trap hole never took effect");
            Assert.IsTrue(sprung.Contains(ItsYou), "It's you! never took effect");
            Assert.Greater(tokens, 0, "no Dummy was ever on the board");
        }
    }
}
