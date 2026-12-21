// ItemMenuTests.cs — the item menu with the item shop (Rules.ItemShop, the owner's rulings of
// 2026-12-21): no item is dealt and no deck holds one; an item of the player's bag can be picked and
// used without drawing it, one item a turn, in the Act phase, free of D, and the turn an item is used
// in has no Fight phase. An item of the bag can be thrown away (ทิ้ง). Also what the bot does with the
// menu, whole games bot against bot, and the words the menu shows (ItemText). The prototype's rule
// (items in the hand) is the same flag set to false. The shop itself and G: ShopTests.
using System.Linq;
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class ItemMenuTests
    {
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

        private static string Snapshot(GameState st)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(st.TurnNumber).Append(' ').Append(st.Phase).Append(' ').Append(st.Current).Append(" log ").Append(st.Log.Count)
              .Append(" pending ").Append(st.Pending != null);
            foreach (var p in st.Players)
                sb.Append(" | D ").Append(p.D).Append(" hand ").Append(p.Hand.Count).Append(" deck ").Append(p.Deck.Count)
                  .Append(" item ").Append(p.ItemDeck.Count).Append(" bag ").Append(string.Join(",", p.Bag.Select(i => i.Iid)))
                  .Append(" G ").Append(p.Gold).Append(" act ").Append(p.Actived.Count).Append(" itemTurn ").Append(p.ItemTurn);
            foreach (var sl in st.Shop) sb.Append(" | shop ").Append(sl);
            foreach (var u in st.Units.Values) sb.Append(" | ").Append(u.Uid).Append(" hp ").Append(u.Hp);
            return sb.ToString();
        }

        /// <summary>
        /// A game in the Act phase of player 0's second turn (turn 3): both Souls on the board, nothing
        /// else, no field bonus, 0 G. With the shop each bag holds 3 Pie and 3 Dog Bone (Fill) unless
        /// <paramref name="fill"/> is false.
        /// </summary>
        private static GameState Act(Rules rules = null, bool fill = true)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Rules = rules });
            st.FieldCard = new CardInstance(9000, CardDatabase.Blank);
            st.FieldDeck.Clear();   // nothing to rotate to
            Do(st, GameAction.EndAct());   // turn 1 has no Fight phase
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(3, st.TurnNumber);
            Assert.AreEqual(2, st.Units.Count);
            if (fill && st.Rules.ItemShop) { Fill(st, 0); Fill(st, 1); }
            st.Events.Clear();
            return st;
        }

        /// <summary>Puts items into player p's bag, as if bought: 3 Pie and 3 Dog Bone, in that order.</summary>
        private static void Fill(GameState st, int p)
        {
            for (int i = 0; i < 3; i++) Give(st, p, CardDatabase.Pie);
            for (int i = 0; i < 3; i++) Give(st, p, CardDatabase.DogBone);
        }

        /// <summary>One item into player p's bag, as if bought; the item.</summary>
        private static CardInstance Give(GameState st, int p, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[p].Bag.Add(inst);
            return inst;
        }

        /// <summary>A monster on the board that may act this turn (not summoned now).</summary>
        private static Unit Put(GameState st, int owner, int r, int c, int hp = 5, int atk = 1)
        {
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = UnitKind.Monster, Row = r, Col = c, Cid = CardDatabase.AnnoyingDog, Iid = st.NextIid++,
                Name = "Annoying Dog", Atk = atk, Hp = hp, MaxHp = hp, SummonedTurn = 0,
            };
            st.Units[u.Uid] = u;
            st.Board[r, c] = u.Uid;
            return u;
        }

        private static int ItemIid(GameState st, int player, float cid)
        {
            var inst = GameEngine.FindItem(st, player, cid);
            Assert.IsNotNull(inst, st.Cards[cid].cardName + " in the bag of player " + player);
            return inst.Iid;
        }

        // ---------- the deal and the Draw phase ----------
        [Test]
        public void TheItemShop_IsTheDefault_NoItemIsDealt_AndNothingIsDrawnForItems()
        {
            Assert.IsTrue(Rules.Default.ItemShop);
            Assert.AreEqual(8, Rules.Default.BagSize, "the owner's ruling of 2026-12-21");
            Assert.AreEqual(5, Rules.Default.ShopSize);
            Assert.AreEqual(0, Rules.Default.StartGold);
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            foreach (var p in st.Players)
            {
                Assert.AreEqual(5, p.Hand.Count);
                Assert.AreEqual(0, p.ItemDeck.Count, "no deck brings items");
                Assert.AreEqual(0, p.Bag.Count, "nobody has an item to begin with");
                Assert.AreEqual(0, p.Gold, "everyone starts with 0 G");
                Assert.IsFalse(p.Hand.Any(h => st.Cards[h.Cid].cardType == CardType.Item), "no item is dealt");
            }
            Do(st, GameAction.EndAct());
            Assert.AreEqual(1, st.Current);
            Assert.AreEqual(Phase.Draw, st.Phase);
            Refused(st, GameAction.Draw(DrawSource.Item), GameEngine.ItemNoDrawReason);
            Assert.IsTrue(GameEngine.HasCardToDraw(st, 1));
            Give(st, 1, CardDatabase.Pie);
            st.Players[1].Deck.Clear();
            Assert.IsFalse(GameEngine.HasCardToDraw(st, 1), "the bag does not count: it is not drawn from");
            Do(st, GameAction.Draw(DrawSource.None));
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(1, st.Players[1].Bag.Count);
        }

        // ---------- using an item ----------
        [Test]
        public void AnItem_IsTakenFromTheBag_FreeOfD_AndEndsInTheActivedZone()
        {
            var st = Act();
            var p0 = st.Players[0];
            var soul = st.SoulOf(0);
            soul.Hp = 9;
            int d = p0.D, items = p0.Bag.Count, hand = p0.Hand.Count, gold = p0.Gold;
            var pie = GameEngine.FindItem(st, 0, CardDatabase.Pie);
            Assert.IsTrue(GameEngine.CanUseAnyItem(st, 0));
            Assert.IsNull(GameEngine.WhyCannotUseItem(st, 0, CardDatabase.Pie));

            // announced first: out of the bag and on show, no effect yet
            var res = GameEngine.Announce(st, GameAction.UseItem(pie.Iid));
            Assert.IsTrue(res.Ok, res.Reason);
            Assert.IsNotNull(st.Pending);
            Assert.AreEqual(ActionType.UseItem, st.Pending.Action.Type);
            Assert.AreSame(pie, st.Pending.Inst);
            Assert.IsFalse(p0.Bag.Contains(pie));
            Assert.AreEqual(9, soul.Hp, "on show: no effect yet");
            Assert.AreEqual(GameEngine.PendingReason, GameEngine.WhyCannotUseItem(st, 0));
            Assert.AreEqual(p0.Name + " ใช้ไอเทม " + st.Cards[CardDatabase.Pie].cardName + " · เทิร์นนี้ไม่มี Fight phase", st.Log.Last().Msg);

            Assert.IsTrue(GameEngine.Resolve(st).Ok);
            Assert.AreEqual(20, soul.Hp);
            Assert.AreEqual(d, p0.D, "items cost nothing to use");
            Assert.AreEqual(gold, p0.Gold, "nor G: that was paid in the shop");
            Assert.AreEqual(items - 1, p0.Bag.Count);
            Assert.AreEqual(hand, p0.Hand.Count, "the hand is not touched");
            Assert.AreSame(pie, p0.Actived.Last());
        }

        [Test]
        public void UsingAnItem_CostsTheTurnItsFightPhase_AndOneATurnIsAll()
        {
            var st = Act();
            var p0 = st.Players[0];
            st.SoulOf(0).Hp = 10;
            Assert.IsTrue(GameEngine.HasFightPhase(st));
            Do(st, GameAction.UseItem(ItemIid(st, 0, CardDatabase.Pie)));
            Assert.IsTrue(GameEngine.UsedItemThisTurn(st, 0));
            Assert.AreEqual(st.TurnNumber, p0.ItemTurn);
            Assert.IsFalse(GameEngine.HasFightPhase(st));

            // one a turn
            Assert.AreEqual(GameEngine.OneItemReason, GameEngine.WhyCannotUseItem(st, 0));
            Assert.AreEqual(GameEngine.OneItemReason, GameEngine.WhyCannotUseItem(st, 0, CardDatabase.Pie));
            Assert.IsFalse(GameEngine.CanUseAnyItem(st, 0));
            Refused(st, GameAction.UseItem(ItemIid(st, 0, CardDatabase.Pie)), GameEngine.OneItemReason);

            // the end of the Act phase is the end of the turn
            Do(st, GameAction.EndAct());
            Assert.AreEqual(1, st.Current, "no Fight phase");
            Assert.AreEqual(Phase.Draw, st.Phase);
            Assert.AreEqual(4, st.TurnNumber);
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, 0));
            Assert.IsTrue(GameEngine.HasFightPhase(st), "the other side's turn has its Fight phase");

            // the other side, its own item
            Do(st, GameAction.Draw(DrawSource.Deck));
            st.SoulOf(1).Hp = 10;
            Do(st, GameAction.UseItem(ItemIid(st, 1, CardDatabase.Pie)));
            Do(st, GameAction.EndAct());
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(5, st.TurnNumber);

            // a new turn: a new item
            Do(st, GameAction.Draw(DrawSource.Deck));
            Assert.IsNull(GameEngine.WhyCannotUseItem(st, 0));
            Assert.IsTrue(GameEngine.HasFightPhase(st));
            Do(st, GameAction.EndAct());
            Assert.AreEqual(Phase.Fight, st.Phase, "no item this turn: the Fight phase is there");
        }

        [Test]
        public void AnItem_IsUsedOnlyInTheActPhaseOfItsPlayer()
        {
            var st = Act();
            int pie = ItemIid(st, 0, CardDatabase.Pie);
            Do(st, GameAction.EndAct());
            Assert.AreEqual(Phase.Fight, st.Phase);
            Assert.AreEqual(GameEngine.ItemActOnlyReason, GameEngine.WhyCannotUseItem(st, 0));
            Refused(st, GameAction.UseItem(pie), GameEngine.ItemActOnlyReason);
            Assert.AreEqual(GameEngine.NotYourTurnReason, GameEngine.WhyCannotUseItem(st, 1));
            Assert.IsFalse(GameEngine.CanUseAnyItem(st, 1));

            Do(st, GameAction.EndTurn());
            Assert.AreEqual(Phase.Draw, st.Phase);
            Refused(st, GameAction.UseItem(ItemIid(st, 1, CardDatabase.Pie)), GameEngine.ItemActOnlyReason);
            Do(st, GameAction.Draw(DrawSource.Deck));
            Refused(st, GameAction.UseItem(pie), "ไม่มีไอเทมชิ้นนี้ในกระเป๋า");   // player 0's: not in player 1's bag
        }

        [Test]
        public void AnEmptyBag_HasNothingToUse()
        {
            var st = Act(fill: false);
            Assert.AreEqual(0, st.Players[0].Bag.Count);
            Assert.IsNull(GameEngine.WhyCannotUseItem(st, 0), "nothing stops an item: there is just none");
            Assert.IsFalse(GameEngine.CanUseAnyItem(st, 0));
            Assert.IsNull(GameEngine.FindItem(st, 0, CardDatabase.Pie));
            Refused(st, GameAction.UseItem(12345), "ไม่มีไอเทมชิ้นนี้ในกระเป๋า");
        }

        [Test]
        public void DogBone_NeedsAHurtUnitOfItsSide()
        {
            var st = Act();
            int bone = ItemIid(st, 0, CardDatabase.DogBone);
            Assert.AreEqual(GameEngine.NoItemTargetReason, GameEngine.WhyCannotUseItem(st, 0, CardDatabase.DogBone), "nobody is hurt");
            Assert.IsNull(GameEngine.WhyCannotUseItem(st, 0, CardDatabase.Pie), "Pie needs no target");
            Assert.IsTrue(GameEngine.CanUseAnyItem(st, 0));
            Refused(st, GameAction.UseItem(bone, st.SoulOf(0).Uid), "เป้าหมายไม่ถูกต้อง");

            st.SoulOf(0).Hp = 15;
            st.SoulOf(1).Hp = 15;
            Assert.IsNull(GameEngine.WhyCannotUseItem(st, 0, CardDatabase.DogBone));
            Refused(st, GameAction.UseItem(bone, st.SoulOf(1).Uid), "เป้าหมายไม่ถูกต้อง");   // the other side's Soul
            Refused(st, GameAction.UseItem(bone), "เป้าหมายไม่ถูกต้อง");
            Do(st, GameAction.UseItem(bone, st.SoulOf(0).Uid));
            Assert.AreEqual(16, st.SoulOf(0).Hp);
        }

        // ---------- throwing an item away (ทิ้ง) ----------
        [Test]
        public void DropItem_ThrowsAnItemOutOfTheGame_InAnyPhaseOfYourOwnTurn()
        {
            var st = Act();
            var p0 = st.Players[0];
            int before = p0.Bag.Count, d = p0.D, gold = p0.Gold;
            var bone = GameEngine.FindItem(st, 0, CardDatabase.DogBone);
            Do(st, GameAction.DropItem(bone.Iid));
            Assert.AreEqual(before - 1, p0.Bag.Count);
            Assert.IsFalse(p0.Bag.Contains(bone));
            Assert.AreEqual(p0.Name + " ทิ้ง Dog Bone", st.Log.Last().Msg);
            Assert.AreEqual(LogKind.Shop, st.Log.Last().Kind);
            var ev = st.Events.Last();
            Assert.AreEqual(GameEventType.ItemDropped, ev.Type);
            Assert.AreEqual((0, bone.Iid, CardDatabase.DogBone), (ev.Player, ev.Iid, ev.Cid));
            // it leaves the game: in no pile of anyone's, nothing given back for it
            foreach (var pl in st.Players)
                foreach (var pile in new[] { pl.Hand, pl.Deck, pl.ItemDeck, pl.Bag, pl.Actived, pl.Killed })
                    Assert.IsFalse(pile.Contains(bone));
            Assert.AreEqual((d, gold), (p0.D, p0.Gold));

            // it is not a use: the item of the turn and the Fight phase are still there
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, 0));
            Assert.IsTrue(GameEngine.HasFightPhase(st));
            Assert.IsTrue(GameEngine.CanUseAnyItem(st, 0));

            // as many as the player likes, in the Fight phase as well
            Do(st, GameAction.DropItem(GameEngine.FindItem(st, 0, CardDatabase.DogBone).Iid));
            Do(st, GameAction.EndAct());
            Assert.AreEqual(Phase.Fight, st.Phase);
            Do(st, GameAction.DropItem(GameEngine.FindItem(st, 0, CardDatabase.DogBone).Iid));
            Assert.IsNull(GameEngine.FindItem(st, 0, CardDatabase.DogBone));

            // not in the other player's turn, not another player's item, not what is not in the bag
            int pie = ItemIid(st, 0, CardDatabase.Pie);
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(Phase.Draw, st.Phase);
            Assert.AreEqual(GameEngine.NotYourTurnReason, GameEngine.WhyCannotShop(st, 0));
            Refused(st, GameAction.DropItem(pie), "ไม่มีไอเทมชิ้นนี้ในกระเป๋า");   // player 1 acts: player 0's item is not in their bag
            Do(st, GameAction.DropItem(ItemIid(st, 1, CardDatabase.Pie)));   // in the Draw phase of their own turn
        }

        [Test]
        public void DropItem_WaitsForTheCardOnShow()
        {
            var st = Act();
            st.SoulOf(0).Hp = 10;
            var res = GameEngine.Announce(st, GameAction.UseItem(ItemIid(st, 0, CardDatabase.Pie)));
            Assert.IsTrue(res.Ok, res.Reason);
            Assert.AreEqual(GameEngine.PendingReason, GameEngine.WhyCannotShop(st, 0));
            Refused(st, GameAction.DropItem(ItemIid(st, 0, CardDatabase.DogBone)), GameEngine.PendingReason);
            Assert.IsTrue(GameEngine.Resolve(st).Ok);
            Do(st, GameAction.DropItem(ItemIid(st, 0, CardDatabase.DogBone)));
        }

        [Test]
        public void TheBagAndTheHand_AreTwoRules_NeverBoth()
        {
            // the shop on: an item in the hand (put there by hand) is not played from it
            var st = Act();
            var inst = new CardInstance(st.NextIid++, CardDatabase.Pie);
            st.Players[0].Hand.Add(inst);
            st.SoulOf(0).Hp = 10;
            Refused(st, GameAction.Play(inst.Iid), GameEngine.ItemFromMenuReason);

            // the shop off: the prototype's rule, items in the hand, no bag, no shop, no G
            var old = Act(new Rules { ItemShop = false });
            Assert.AreEqual(GameEngine.ItemInHandReason, GameEngine.WhyCannotUseItem(old, 0));
            Assert.IsFalse(GameEngine.CanUseAnyItem(old, 0));
            Refused(old, GameAction.UseItem(old.Players[0].ItemDeck[0].Iid), GameEngine.ItemInHandReason);
            Assert.IsTrue(old.Players[0].Hand.Any(h => old.Cards[h.Cid].cardType == CardType.Item), "an item was dealt");
            Assert.AreEqual(9, old.Players[0].ItemDeck.Count, "the item deck: 10 minus the one dealt");
            Assert.IsTrue(GameEngine.HasFightPhase(old));
            Assert.AreEqual(GameEngine.NoShopReason, GameEngine.WhyCannotShop(old, 0));
            Refused(old, GameAction.Buy(0), GameEngine.NoShopReason);
            Refused(old, GameAction.DropItem(old.Players[0].ItemDeck[0].Iid), GameEngine.NoShopReason);
            Assert.AreEqual(0, old.Shop.Count);
            foreach (var p in old.Players) Assert.AreEqual((0, 0), (p.Bag.Count, p.Gold));
        }

        // ---------- the bot ----------
        private static GameAction BotStep(GameState st) => new BotPlayer(1).Step(st);

        [Test]
        public void Bot_UsesPie_AtHalfItsHp_AndOtherHealsOnlyWhenTheFightPhaseBringsNothing()
        {
            var st = Act();
            var me = st.Players[0];
            me.Hand.Clear();
            var dog = Put(st, 0, 3, 2);   // in the lane of the enemy Soul: it would attack

            // down to half: the Pie, Fight phase or not
            st.SoulOf(0).Hp = 10;
            var a = BotStep(st);
            Assert.AreEqual(ActionType.UseItem, a.Type);
            Assert.AreEqual(CardDatabase.Pie, me.Bag.First(i => i.Iid == a.Iid).Cid);

            // above half, with a unit that would attack: the Fight phase is worth more
            st.SoulOf(0).Hp = 11;
            Assert.AreEqual(ActionType.EndAct, BotStep(st).Type);

            // nothing would attack, the Soul out of every attack line: nothing to lose. 8 short: the Pie
            st.Units.Remove(dog.Uid); st.Board[dog.Row, dog.Col] = 0;
            st.SoulOf(0).Hp = 12;
            a = BotStep(st);
            Assert.AreEqual(ActionType.UseItem, a.Type);
            Assert.AreEqual(CardDatabase.Pie, me.Bag.First(i => i.Iid == a.Iid).Cid);
            // less short: the Dog Bone, on its own Soul
            st.SoulOf(0).Hp = 19;
            a = BotStep(st);
            Assert.AreEqual(ActionType.UseItem, a.Type);
            Assert.AreEqual(CardDatabase.DogBone, me.Bag.First(i => i.Iid == a.Iid).Cid);
            Assert.AreEqual(st.SoulOf(0).Uid, a.Target);
            // full: nothing to heal
            st.SoulOf(0).Hp = 20;
            Assert.AreEqual(ActionType.EndAct, BotStep(st).Type);

            // its Soul in an attack line: the Fight phase is where it walks away, so no small heal
            Put(st, 1, 2, 2);
            st.SoulOf(0).Hp = 19;
            Assert.AreEqual(ActionType.EndAct, BotStep(st).Type);

            // an empty bag: nothing to use
            me.Bag.Clear();
            st.SoulOf(0).Hp = 5;
            Assert.AreNotEqual(ActionType.UseItem, BotStep(st).Type);
        }

        [Test]
        public void Bot_PlaysTheRestOfItsActPhase_BeforeItsItem()
        {
            var st = Act();
            var me = st.Players[0];
            me.Hand.Clear();
            me.Hand.Add(new CardInstance(st.NextIid++, CardDatabase.AnnoyingDog));
            me.MaxD = 9; me.D = 9;
            st.SoulOf(0).Hp = 10;
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Summon, a.Type, "the summon first");
            Do(st, a);
            a = BotStep(st);
            Assert.AreEqual(ActionType.UseItem, a.Type, "then the item");
            Do(st, a);
            Assert.AreEqual(ActionType.EndAct, BotStep(st).Type);
        }

        [Test]
        public void Bot_DrawsFromTheMainDeckOnly()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            Do(st, GameAction.EndAct());
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Draw, a.Type);
            Assert.AreEqual(DrawSource.Deck, a.Source);
            st.Players[1].Deck.Clear();
            a = BotStep(st);
            Assert.AreEqual(ActionType.Draw, a.Type);
            Assert.AreEqual(DrawSource.None, a.Source, "there is no item deck: nothing to draw");
            Do(st, a);
        }

        [Test]
        public void BotAgainstBot_EarnsGold_BuysAndUsesItems_AndNeverFightsInATurnWithOne()
        {
            int used = 0, bought = 0, gold = 0, dropped = 0, games = 0;
            for (uint seed = 1000; seed < 1030; seed++)
            {
                uint game = seed;
                var st = BotVsBotSimulation.PlayGame(game, after: (s, a, res) =>
                {
                    if (!res.Ok) return;
                    if (a.Type == ActionType.UseItem) used++;
                    if (a.Type == ActionType.Buy) bought++;
                    if (a.Type == ActionType.DropItem) dropped++;
                    Assert.IsFalse(a.Type == ActionType.Draw && a.Source == DrawSource.Item, "seed " + game + ": an item was drawn");
                    Assert.IsFalse(s.Phase == Phase.Fight && GameEngine.UsedItemThisTurn(s, s.Current), "seed " + game + ": a Fight phase in a turn with an item");
                });
                games++;
                gold += st.Log.Count(l => l.Kind == LogKind.Shop && l.Msg.Contains(" ได้ ") && l.Msg.Contains(" G จาก "));
                foreach (var p in st.Players)
                {
                    Assert.IsFalse(p.Hand.Any(h => st.Cards[h.Cid].cardType == CardType.Item), "seed " + game + ": an item in the hand");
                    Assert.LessOrEqual(p.Bag.Count, st.Rules.BagSize, "seed " + game);
                    Assert.GreaterOrEqual(p.Gold, 0, "seed " + game);
                }
            }
            TestContext.WriteLine(games + " games: G for " + gold + " kills, " + bought + " items bought, " + used + " used, " + dropped + " dropped");
            Assert.Greater(gold, 0, "the bots kill for G");
            Assert.Greater(bought, 0, "the bots buy items");
            Assert.Greater(used, 0, "the bots use items");
            Assert.AreEqual(0, dropped, "the bot never throws an item away");
        }

        // ---------- the words of the menu ----------
        [Test]
        public void TheMenu_ListsEveryItemOfTheBag_InTheOrderItWasBought()
        {
            var st = Act(fill: false);
            var p0 = st.Players[0];
            Assert.IsEmpty(ItemText.Entries(st, 0));
            Assert.AreEqual("ไอเทม 0/8", ItemText.BagTitle(st, 0));
            var bone = Give(st, 0, CardDatabase.DogBone);
            var pie1 = Give(st, 0, CardDatabase.Pie);
            var pie2 = Give(st, 0, CardDatabase.Pie);
            var entries = ItemText.Entries(st, 0);
            CollectionAssert.AreEqual(new[] { bone.Iid, pie1.Iid, pie2.Iid }, entries.Select(e => e.Iid).ToArray(), "one line for each item, two Pie two lines");
            CollectionAssert.AreEqual(new[] { CardDatabase.DogBone, CardDatabase.Pie, CardDatabase.Pie }, entries.Select(e => e.Cid).ToArray());
            Assert.AreSame(pie1, entries[1].Inst);
            Assert.AreSame(st.Cards[CardDatabase.Pie], entries[1].Card);
            Assert.AreEqual("ไอเทม 3/8", ItemText.BagTitle(st, 0));

            st.SoulOf(0).Hp = 10;
            Do(st, GameAction.UseItem(pie1.Iid));
            CollectionAssert.AreEqual(new[] { bone.Iid, pie2.Iid }, ItemText.Entries(st, 0).Select(e => e.Iid).ToArray());
            p0.Bag.Clear();
            Assert.IsEmpty(ItemText.Entries(st, 0));
        }

        [Test]
        public void TheMenu_SaysWhatAnItemDoes_AndWhyItCannotBeUsed()
        {
            var st = Act();
            var pie = st.Cards[CardDatabase.Pie];
            string info = ItemText.Info(pie);
            StringAssert.StartsWith("* \"" + pie.cardName + "\" - ", info);
            StringAssert.Contains(pie.effect.Trim(), info);
            StringAssert.Contains("ราคาในร้าน 4 G", info);

            Assert.AreEqual(ItemText.Rule, ItemText.Note(st, 0, CardDatabase.Pie, out bool warning));
            Assert.IsFalse(warning);
            Assert.AreEqual(ItemText.Rule, ItemText.Note(st, 0, null, out warning), "nothing picked: the rule");
            Assert.AreEqual(GameEngine.NoItemTargetReason, ItemText.Note(st, 0, CardDatabase.DogBone, out warning));
            Assert.IsTrue(warning);
            Do(st, GameAction.EndAct());
            Assert.AreEqual(GameEngine.ItemActOnlyReason, ItemText.Note(st, 0, CardDatabase.Pie, out warning));
            Assert.IsTrue(warning);
        }

        [Test]
        public void TheDeckBuildersItemList_GoesCheapestFirst_AndSaysWhereItemsComeFrom()
        {
            var st = Act();
            var bone = st.Cards[CardDatabase.DogBone];
            var pie = st.Cards[CardDatabase.Pie];
            Assert.AreEqual("ราคาในร้าน 1 G", ItemText.PriceNote(bone));
            Assert.AreEqual("ราคาในร้าน 4 G", ItemText.PriceNote(pie));
            Assert.AreEqual("ราคา 4 G", ItemText.PreviewPrice(pie));
            Assert.AreEqual("2/5 ชิ้น", ItemText.PoolCount(2, 5));

            // the cheapest first, as in the shop; the same price by name
            Assert.Less(ItemText.ComparePrice(bone, pie), 0);
            Assert.Greater(ItemText.ComparePrice(pie, bone), 0);
            Assert.AreEqual(0, ItemText.ComparePrice(pie, pie));
            var cheapPie = UnityEngine.ScriptableObject.CreateInstance<CardDefinition>();
            try
            {
                cheapPie.cardId = 99; cheapPie.cardType = CardType.Item; cheapPie.cardName = "Apple"; cheapPie.price = pie.Price;
                Assert.Less(ItemText.ComparePrice(cheapPie, pie), 0, "4 G each: Apple before Pie");
            }
            finally { UnityEngine.Object.DestroyImmediate(cheapPie); }

            // under the list, a line each: items are no part of a deck, the shop, the G, what using one costs
            string[] lines = ItemText.PoolNote.Split('\n');
            Assert.AreEqual(5, lines.Length);
            StringAssert.Contains("ไม่ได้อยู่ในเด็ค", lines[0]);
            StringAssert.Contains("ร้านค้า", lines[1]);
            StringAssert.Contains("ค่า D", lines[2]);
            StringAssert.Contains("เทิร์นละ 1 ชิ้นใน Act phase", lines[3]);
            StringAssert.Contains("ไม่มี Fight phase", lines[4]);

            // the search box finds items by name or by what they do, as it finds cards
            Assert.IsTrue(CardPoolView.Matches(pie, CardPoolView.Filter.Item, "PIE"));
            Assert.IsTrue(CardPoolView.Matches(pie, CardPoolView.Filter.Item, pie.effect.Trim().Substring(0, 4)));
            Assert.IsFalse(CardPoolView.Matches(pie, CardPoolView.Filter.Item, "bone"));
            Assert.IsFalse(CardPoolView.Matches(pie, CardPoolView.Filter.Monster, ""), "an item is listed under Item only");
        }

        [Test]
        public void TheBagTooltip_ListsTheItemsForItsOwnerOnly_WithTheirG()
        {
            var st = Act(fill: false);
            st.Players[0].Gold = 3;
            string empty = ItemText.BagTooltip(st, 0, 0, false);
            StringAssert.Contains("0/8 ชิ้น", empty);
            StringAssert.Contains("3 G", empty);
            StringAssert.Contains("ซื้อไอเทมได้ที่ร้านค้า", empty);
            StringAssert.Contains("กดเพื่อเปิดเมนูไอเทม", empty);
            Give(st, 0, CardDatabase.Pie); Give(st, 0, CardDatabase.DogBone);
            string full = ItemText.BagTooltip(st, 0, 0, true);
            StringAssert.Contains("Pie · Dog Bone", full);
            StringAssert.Contains("กดเพื่อปิดเมนูไอเทม", full);
            Give(st, 1, CardDatabase.Pie);
            string other = ItemText.BagTooltip(st, 1, 0, false);
            StringAssert.Contains("1/8 ชิ้น", other);
            StringAssert.DoesNotContain("Pie", other, "the other player's items are not shown");
        }
    }
}
