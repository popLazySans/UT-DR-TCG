// ShopTests.cs — the item shop and G (Rules.ItemShop, the owner's rulings of 2026-12-21): a player
// gets G for each enemy monster they kill, as much as its D cost; a shop of five items, picked at
// random from cheap to dear, comes with every Field card, the first one too; the player whose turn it
// is buys from it into their bag of eight; an item sold is gone from that shop for both players until
// the next one. Also what the bot buys, the words of the shop (ItemText) and the prices of the card
// assets. Using and throwing away the items of the bag: ItemMenuTests.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UTCG.AI;
using UTCG.Core;
using UTCG.Presentation;
using Object = UnityEngine.Object;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class ShopTests
    {
        private readonly List<Object> _temp = new List<Object>();

        [TearDown]
        public void DestroyTemp()
        {
            foreach (var o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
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

        private static string Snapshot(GameState st)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(st.TurnNumber).Append(' ').Append(st.Phase).Append(' ').Append(st.Current).Append(" log ").Append(st.Log.Count)
              .Append(" pending ").Append(st.Pending != null).Append(" round ").Append(st.ShopRound);
            foreach (var p in st.Players)
                sb.Append(" | D ").Append(p.D).Append(" G ").Append(p.Gold).Append(" bag ").Append(string.Join(",", p.Bag.Select(i => i.Iid)))
                  .Append(" hand ").Append(p.Hand.Count).Append(" act ").Append(p.Actived.Count);
            foreach (var sl in st.Shop) sb.Append(" | ").Append(sl.Item.Iid).Append(' ').Append(sl.Price).Append(" sold ").Append(sl.SoldTo);
            return sb.ToString();
        }

        /// <summary>A new game, player 0 first: the Act phase of turn 1, the first shop open.</summary>
        private static GameState Game(Rules rules = null, CardDatabase cards = null, SoulColor[] souls = null, uint seed = 1)
            => GameEngine.CreateGame(new GameOptions { Seed = seed, FirstPlayer = 0, Rules = rules, Cards = cards ?? TwoItems(), Souls = souls });

        /// <summary>
        /// The cards written in code with the shop these tests were written for: Dog Bone 1 G and Pie 4 G.
        /// The two items of ACTIONS.md that shops sell too (Toy Knife, Butterscotch-cinnamon pie) are kept
        /// out of it here; HeartActionsTests has them on sale.
        /// </summary>
        private static CardDatabase TwoItems()
        {
            var cards = CardDatabase.CreateDefault();
            cards[CardDatabase.ToyKnife].notInShop = true;
            cards[CardDatabase.ButterscotchPie].notInShop = true;
            return cards;
        }

        /// <summary>The Fight phase of player 0's second turn (turn 3), the Field card Blank and never changing. Events cleared.</summary>
        private static GameState Fight(Rules rules = null, CardDatabase cards = null, SoulColor[] souls = null)
        {
            var st = Game(rules, cards, souls);
            st.FieldCard = new CardInstance(9000, CardDatabase.Blank);
            st.FieldDeck.Clear();
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            Assert.AreEqual((Phase.Fight, 0, 3), (st.Phase, st.Current, st.TurnNumber));
            st.Events.Clear();
            return st;
        }

        /// <summary>A unit of this card on the board that may act this turn. Not a card from any deck.</summary>
        private static Unit Put(GameState st, int owner, int r, int c, float cid = CardDatabase.AnnoyingDog, int hp = 1, int atk = 1,
            UnitKind kind = UnitKind.Monster)
        {
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = kind, Row = r, Col = c, Cid = cid, Iid = st.NextIid++,
                Name = st.Cards[cid].cardName, Atk = atk, Hp = hp, MaxHp = hp, SummonedTurn = 0,
            };
            st.Units[u.Uid] = u;
            st.Board[r, c] = u.Uid;
            return u;
        }

        private static int SlotOf(GameState st, float cid, bool unsold = true)
        {
            for (int i = 0; i < st.Shop.Count; i++)
                if (st.Shop[i].Item.Cid == cid && (!unsold || !st.Shop[i].Sold)) return i;
            Assert.Fail(st.Cards[cid].cardName + " is not on sale");
            return -1;
        }

        // ---------- the shop ----------
        [Test]
        public void TheFirstShop_ComesWithTheFirstFieldCard_FiveItems_CheapestFirst()
        {
            var st = Game();
            Assert.AreEqual(1, st.ShopRound);
            Assert.AreEqual(5, st.Shop.Count);
            // the starter cards sell two items, Dog Bone 1 G and Pie 4 G: the cheapest stretch is Dog Bone, the dearest Pie
            CollectionAssert.AreEqual(new[] { CardDatabase.DogBone, CardDatabase.Pie }, GameEngine.ShopCatalogue(st).Select(c => c.cardId).ToArray());
            Assert.AreEqual(CardDatabase.DogBone, st.Shop[0].Item.Cid);
            Assert.AreEqual(CardDatabase.DogBone, st.Shop[1].Item.Cid);
            Assert.AreEqual(CardDatabase.Pie, st.Shop[3].Item.Cid);
            Assert.AreEqual(CardDatabase.Pie, st.Shop[4].Item.Cid);
            for (int i = 0; i < st.Shop.Count; i++)
            {
                var sl = st.Shop[i];
                Assert.IsFalse(sl.Sold);
                Assert.AreEqual(-1, sl.SoldTo);
                Assert.AreEqual(st.Cards[sl.Item.Cid].Price, sl.Price, "the price of its card");
                if (i > 0) Assert.LessOrEqual(st.Shop[i - 1].Price, sl.Price, "the cheapest first");
            }
            Assert.AreEqual(5, st.Shop.Select(sl => sl.Item.Iid).Distinct().Count(), "each place is an item of its own");
            foreach (var p in st.Players)
                foreach (var pile in new[] { p.Hand, p.Deck, p.ItemDeck, p.Bag })
                    Assert.IsFalse(pile.Any(c => st.Shop.Any(sl => sl.Item.Iid == c.Iid)));

            // said in the log right after the first Field card, before who begins
            int field = st.Log.FindIndex(l => l.Msg.StartsWith("เริ่มเกม · Field เริ่มต้น"));
            var line = st.Log[field + 1];
            Assert.AreEqual(LogKind.Shop, line.Kind);
            Assert.AreEqual("ร้านค้ามาพร้อม Field: " + string.Join(" · ", st.Shop.Select(sl => st.Cards[sl.Item.Cid].cardName + " " + sl.Price + " G")), line.Msg);
            StringAssert.StartsWith("ร้านค้ามาพร้อม Field: Dog Bone 1 G · Dog Bone 1 G · ", line.Msg);
        }

        [Test]
        public void TheShop_PicksOneItemFromEachStretchOfTheCatalogue_NeverAllCheapNorAllDear()
        {
            // twelve items: the two of the starter cards and ten more
            var cards = TwoItems();
            int[] prices = { 2, 2, 3, 5, 6, 7, 8, 9, 10, 12 };
            for (int i = 0; i < prices.Length; i++)
            {
                var c = CardDefinition.Create(900 + i, CardType.Item, "Item " + i, "");
                c.price = prices[i];
                _temp.Add(c);
                cards.Add(c);
            }
            var seen = new HashSet<float>();
            for (uint seed = 1; seed <= 300; seed++)
            {
                var st = Game(cards: cards, seed: seed);
                var catalogue = GameEngine.ShopCatalogue(st);
                int n = catalogue.Count, k = st.Rules.ShopSize;
                Assert.AreEqual(12, n);
                for (int i = 1; i < n; i++) Assert.LessOrEqual(catalogue[i - 1].Price, catalogue[i].Price, "the catalogue runs from cheap to dear");
                Assert.AreEqual(k, st.Shop.Count);
                for (int i = 0; i < k; i++)
                {
                    int at = catalogue.FindIndex(c => c.cardId == st.Shop[i].Item.Cid);
                    int lo = i * n / k, hi = (int)System.Math.Ceiling((i + 1) * n / (double)k) - 1;
                    Assert.That(at, Is.InRange(lo, hi), "seed " + seed + ", place " + i + ": its own stretch of the catalogue");
                    if (i > 0) Assert.LessOrEqual(st.Shop[i - 1].Price, st.Shop[i].Price, "seed " + seed);
                    seen.Add(st.Shop[i].Item.Cid);
                }
                Assert.LessOrEqual(st.Shop[0].Price, catalogue[2].Price, "seed " + seed + ": something cheap");
                Assert.GreaterOrEqual(st.Shop[k - 1].Price, catalogue[n - 3].Price, "seed " + seed + ": something dear");
            }
            Assert.AreEqual(12, seen.Count, "every item comes up in some shop");
        }

        [Test]
        public void TheShop_TakesNoRandomNumberOfTheGame()
        {
            // the same seed deals the same game with the shop and without: the shop has a random stream of its own
            var shop = Game();
            var old = Game(new Rules { ItemShop = false });
            Assert.AreEqual(shop.FieldCard.Cid, old.FieldCard.Cid);
            CollectionAssert.AreEqual(old.FieldDeck.Select(c => c.Cid).ToArray(), shop.FieldDeck.Select(c => c.Cid).ToArray());
            for (int p = 0; p < 2; p++)
            {
                CollectionAssert.AreEqual(old.Players[p].Deck.Select(c => c.Cid).ToArray(), shop.Players[p].Deck.Select(c => c.Cid).ToArray());
                CollectionAssert.AreEqual(old.Players[p].Hand.Where(c => old.Cards[c.Cid].cardType != CardType.Item).Select(c => c.Cid).ToArray(),
                    shop.Players[p].Hand.Select(c => c.Cid).ToArray());
            }
            // and two games of one seed have the same shops
            var twin = Game();
            CollectionAssert.AreEqual(shop.Shop.Select(sl => sl.Item.Cid).ToArray(), twin.Shop.Select(sl => sl.Item.Cid).ToArray());
        }

        [Test]
        public void ANewFieldCard_BringsANewShop_AndWhatWasLeftOfTheOldOneIsGone()
        {
            var st = Game();
            var p0 = st.Players[0];
            p0.Gold = 10;
            Do(st, GameAction.Buy(0));
            var old = st.Shop.Select(sl => sl.Item.Iid).ToArray();
            int field = st.FieldCard.Iid;

            Do(st, GameAction.EndAct());                                                    // turn 2, player 1: the same Field card
            Assert.AreEqual(1, st.ShopRound, "the same Field card, the same shop");
            Assert.IsTrue(st.Shop[0].Sold);
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());   // turn 3: a new round, a new Field card
            Assert.AreNotEqual(field, st.FieldCard.Iid, "another Field card");
            Assert.AreEqual(2, st.ShopRound);
            Assert.AreEqual(5, st.Shop.Count);
            Assert.IsFalse(st.Shop.Any(sl => sl.Sold), "nothing of the new shop is sold");
            Assert.IsFalse(st.Shop.Any(sl => old.Contains(sl.Item.Iid)), "new items, none of the old shop");
            Assert.IsTrue(st.Events.Any(e => e.Type == GameEventType.ShopStocked && e.Amount == 2));
            int fieldLine = st.Log.FindLastIndex(l => l.Msg.StartsWith("Field เปลี่ยนเป็น "));
            StringAssert.StartsWith("ร้านค้ามาพร้อม Field: ", st.Log[fieldLine + 1].Msg, "the shop comes with the Field card");

            // the item sold in the old shop is on sale again
            Do(st, GameAction.Draw(DrawSource.Deck));
            Do(st, GameAction.Buy(SlotOf(st, CardDatabase.DogBone)));
            Assert.AreEqual(2, p0.Bag.Count(i => i.Cid == CardDatabase.DogBone));

            // without a new Field card there is no new shop
            var still = Game(new Rules { RotateFieldEachRound = false });
            Do(still, GameAction.EndAct());
            Do(still, GameAction.Draw(DrawSource.Deck)); Do(still, GameAction.EndAct()); Do(still, GameAction.EndTurn());
            Assert.AreEqual(3, still.TurnNumber);
            Assert.AreEqual(1, still.ShopRound);
        }

        [Test]
        public void Buying_TakesTheGold_AndPutsTheItemInTheBag()
        {
            var st = Game();
            var p0 = st.Players[0];
            Assert.IsFalse(GameEngine.CanBuyAny(st, 0), "0 G");
            Assert.AreEqual("G ไม่พอ (ต้องใช้ 1 G)", GameEngine.WhyCannotBuy(st, 0, 0));
            p0.Gold = 5;
            Assert.IsTrue(GameEngine.CanBuyAny(st, 0));
            int d = p0.D, hand = p0.Hand.Count, pie = SlotOf(st, CardDatabase.Pie);
            var slot = st.Shop[pie];
            st.Events.Clear();

            Do(st, GameAction.Buy(pie));
            Assert.AreEqual(1, p0.Gold);
            Assert.AreSame(slot.Item, p0.Bag.Last(), "the item of the shop goes into the bag");
            Assert.AreEqual(0, slot.SoldTo);
            Assert.IsTrue(slot.Sold);
            Assert.AreEqual(p0.Name + " ซื้อ Pie (−4 G · เหลือ 1 G)", st.Log.Last().Msg);
            Assert.AreEqual(LogKind.Shop, st.Log.Last().Kind);
            var ev = st.Events.Single();
            Assert.AreEqual(GameEventType.Bought, ev.Type);
            Assert.AreEqual((0, slot.Item.Iid, CardDatabase.Pie, 4), (ev.Player, ev.Iid, ev.Cid, ev.Amount));
            Assert.AreEqual((d, hand), (p0.D, p0.Hand.Count), "no D, no card of the hand");
            Assert.IsFalse(GameEngine.UsedItemThisTurn(st, 0), "buying is not using");

            Refused(st, GameAction.Buy(SlotOf(st, CardDatabase.Pie)), "G ไม่พอ (ต้องใช้ 4 G)");
            Do(st, GameAction.Buy(SlotOf(st, CardDatabase.DogBone)));
            Assert.AreEqual(0, p0.Gold);
            Assert.IsFalse(GameEngine.CanBuyAny(st, 0));
            Refused(st, GameAction.Buy(-1), "ไม่มีของชิ้นนี้ในร้าน");
            Refused(st, GameAction.Buy(5), "ไม่มีของชิ้นนี้ในร้าน");
            CollectionAssert.AreEqual(new[] { CardDatabase.Pie, CardDatabase.DogBone }, p0.Bag.Select(i => i.Cid).ToArray());
        }

        [Test]
        public void ASoldItem_IsGoneForBothPlayers()
        {
            var st = Game();
            st.Players[0].Gold = 5;
            st.Players[1].Gold = 5;
            Do(st, GameAction.Buy(0));
            Refused(st, GameAction.Buy(0), GameEngine.SoldReason);
            Do(st, GameAction.EndAct());   // player 1's turn
            Assert.AreEqual(GameEngine.SoldReason, GameEngine.WhyCannotBuy(st, 1, 0));
            Refused(st, GameAction.Buy(0), GameEngine.SoldReason);
            Do(st, GameAction.Buy(1));     // the other Dog Bone is another item
            Assert.AreEqual(1, st.Shop[1].SoldTo);
            Assert.AreEqual(0, st.Shop[0].SoldTo);
            Assert.AreEqual(1, st.Players[1].Bag.Count);
            Assert.AreEqual(4, st.Players[1].Gold);
        }

        [Test]
        public void TheBag_HoldsEightItems_AndAFullBagBuysNothing()
        {
            var st = Game();
            var p0 = st.Players[0];
            p0.Gold = 100;
            for (int i = 0; i < 7; i++) p0.Bag.Add(new CardInstance(st.NextIid++, CardDatabase.DogBone));
            Do(st, GameAction.Buy(4));
            Assert.AreEqual(8, p0.Bag.Count);
            Assert.IsTrue(GameEngine.BagFull(st, 0));
            Assert.AreEqual("กระเป๋าเต็มแล้ว (8 ชิ้น)", GameEngine.BagFullReason(st));
            Refused(st, GameAction.Buy(3), "กระเป๋าเต็มแล้ว (8 ชิ้น)");
            Assert.IsFalse(GameEngine.CanBuyAny(st, 0));
            Do(st, GameAction.DropItem(p0.Bag[0].Iid));   // room again
            Do(st, GameAction.Buy(3));
            Assert.AreEqual(8, p0.Bag.Count);
            Assert.AreEqual(92, p0.Gold);

            // a rule of another size
            var big = Game(new Rules { BagSize = 2 });
            big.Players[0].Gold = 100;
            Do(big, GameAction.Buy(0)); Do(big, GameAction.Buy(1));
            Refused(big, GameAction.Buy(2), "กระเป๋าเต็มแล้ว (2 ชิ้น)");
        }

        [Test]
        public void Buying_IsForThePlayerWhoseTurnItIs_InAnyPhaseOfIt()
        {
            var st = Game();
            st.Players[0].Gold = 20;
            st.Players[1].Gold = 20;
            Assert.AreEqual(GameEngine.NotYourTurnReason, GameEngine.WhyCannotShop(st, 1));
            Assert.AreEqual(GameEngine.NotYourTurnReason, GameEngine.WhyCannotBuy(st, 1, 0));
            Assert.IsFalse(GameEngine.CanBuyAny(st, 1));
            Do(st, GameAction.EndAct());
            Assert.AreEqual((1, Phase.Draw), (st.Current, st.Phase));
            Do(st, GameAction.Buy(0));                                           // the Draw phase
            Do(st, GameAction.Draw(DrawSource.Deck));
            Do(st, GameAction.Buy(1));                                           // the Act phase
            Do(st, GameAction.EndAct());
            Assert.AreEqual(Phase.Fight, st.Phase);
            Do(st, GameAction.Buy(2));                                           // the Fight phase
            Assert.IsTrue(GameEngine.HasFightPhase(st), "buying costs the turn nothing");
            Assert.AreEqual(3, st.Players[1].Bag.Count);
            Assert.AreEqual(GameEngine.NotYourTurnReason, GameEngine.WhyCannotBuy(st, 0, 3));

            // not while a card waits on show, not once the game is over
            st = Game();
            st.Players[0].Gold = 20;
            var pie = new CardInstance(st.NextIid++, CardDatabase.Pie);
            st.Players[0].Bag.Add(pie);
            st.SoulOf(0).Hp = 10;
            Assert.IsTrue(GameEngine.Announce(st, GameAction.UseItem(pie.Iid)).Ok);
            Assert.AreEqual(GameEngine.PendingReason, GameEngine.WhyCannotShop(st, 0));
            Refused(st, GameAction.Buy(0), GameEngine.PendingReason);
            Assert.IsTrue(GameEngine.Resolve(st).Ok);
            Do(st, GameAction.Buy(0));
            st.Winner = 1;
            Assert.AreEqual("เกมจบแล้ว", GameEngine.WhyCannotShop(st, 0));
        }

        [Test]
        public void AnItemOfOneSoul_IsSoldOnlyToThatSoul()
        {
            foreach (var mine in new[] { SoulColor.Red, SoulColor.Yellow })
            {
                var cards = TwoItems();
                cards[CardDatabase.DogBone].tribe = CardTribe.Yellow;
                var st = Game(cards: cards, souls: new[] { mine, SoulColor.Red });
                st.Players[0].Gold = 5;
                int bone = SlotOf(st, CardDatabase.DogBone);
                if (mine == SoulColor.Yellow) { Do(st, GameAction.Buy(bone)); continue; }
                Assert.AreEqual(SoulDefinition.TribeReason(CardTribe.Yellow), GameEngine.WhyCannotBuy(st, 0, bone));
                Refused(st, GameAction.Buy(bone), SoulDefinition.TribeReason(CardTribe.Yellow));
                Do(st, GameAction.Buy(SlotOf(st, CardDatabase.Pie)));   // no tribe: for everyone
            }
        }

        // ---------- G ----------
        [Test]
        public void G_ComesFromKillingAnEnemyMonster_AsMuchAsItsDCost_WhicheverWayItDies()
        {
            // an attack
            var st = Fight();
            var p0 = st.Players[0];
            var mine = Put(st, 0, 3, 2, hp: 5);
            var foe = Put(st, 1, 2, 2);   // 1 HP, Annoying Dog: 1 D
            Do(st, GameAction.Attack(mine.Uid));
            Assert.IsNull(st.GetUnit(foe.Uid));
            Assert.AreEqual(1, p0.Gold);
            Assert.AreEqual(0, st.Players[1].Gold);
            var line = st.Log.Last(l => l.Kind == LogKind.Shop);
            Assert.AreEqual(p0.Name + " ได้ 1 G จาก Annoying Dog (มี 1 G)", line.Msg);
            var ev = st.Events.Single(e => e.Type == GameEventType.Gold);
            Assert.AreEqual((0, 1, foe.Uid, 2, 2), (ev.Player, ev.Amount, ev.Uid, ev.R, ev.C), "said where it died");
            var types = st.Events.Select(e => e.Type).ToList();
            Assert.AreEqual(types.IndexOf(GameEventType.Kill) + 1, types.IndexOf(GameEventType.Gold), "right after the kill");

            // a card: as much as the D cost of the card of the dead unit
            st = Fight();
            p0 = st.Players[0];
            st.Phase = Phase.Act;
            p0.D = 9;
            var ja = new CardInstance(st.NextIid++, CardDatabase.JustActing);
            p0.Hand.Add(ja);
            var dear = Put(st, 1, 2, 0, CardDatabase.Migospel, hp: 2);   // 3 D
            Do(st, GameAction.Play(ja.Iid, dear.Uid));
            Assert.IsNull(st.GetUnit(dear.Uid));
            Assert.AreEqual(3, p0.Gold);

            // a boss counts as well
            st = Fight();
            st.Phase = Phase.Act;
            st.Players[0].D = 9;
            ja = new CardInstance(st.NextIid++, CardDatabase.JustActing);
            st.Players[0].Hand.Add(ja);
            var boss = Put(st, 1, 2, 0, CardDatabase.BiggerAnnoyingDog, hp: 2, kind: UnitKind.Boss);   // 2 D
            Do(st, GameAction.Play(ja.Iid, boss.Uid));
            Assert.AreEqual(2, st.Players[0].Gold);

            // a Soul skill: the yellow Soul's shot
            st = Fight(souls: new[] { SoulColor.Yellow, SoulColor.Red });
            foe = Put(st, 1, 2, 2);
            Do(st, GameAction.SoulShoot());
            Assert.IsNull(st.GetUnit(foe.Uid));
            Assert.AreEqual(1, st.Players[0].Gold);

            // G adds up
            foe = Put(st, 1, 2, 3);
            mine = Put(st, 0, 3, 3, hp: 5);
            Do(st, GameAction.Attack(mine.Uid));
            Assert.AreEqual(2, st.Players[0].Gold);
        }

        [Test]
        public void NoG_ForAUnitOfYourOwn_AFieldCardsDamage_A0DMonster_OrASoul()
        {
            // my own monster, killed by my own card
            var st = Fight();
            st.Phase = Phase.Act;
            st.Players[0].D = 9;
            var ja = new CardInstance(st.NextIid++, CardDatabase.JustActing);
            st.Players[0].Hand.Add(ja);
            var own = Put(st, 0, 3, 0, hp: 2);
            Do(st, GameAction.Play(ja.Iid, own.Uid));
            Assert.IsNull(st.GetUnit(own.Uid));
            Assert.AreEqual((0, 0), (st.Players[0].Gold, st.Players[1].Gold));
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.Gold));

            // the damage of a Field card: no unit killed it
            var cards = TwoItems();
            cards[CardDatabase.Froggit].determinationCost = 1;   // 1 HP, and worth G
            st = Fight(cards: cards);
            st.Phase = Phase.Act;
            st.FieldCard = new CardInstance(9001, CardDatabase.Ruins);   // 1 damage to a unit that comes in
            st.Players[0].D = 9;
            var frog = new CardInstance(st.NextIid++, CardDatabase.Froggit);
            st.Players[0].Hand.Add(frog);
            Do(st, GameAction.Summon(frog.Iid, 3, 0));
            Assert.IsTrue(st.Players[0].Killed.Any(c => c.Iid == frog.Iid), "Ruins killed it");
            Assert.AreEqual((0, 0), (st.Players[0].Gold, st.Players[1].Gold));

            // a monster of 0 D: nothing to give, nothing said
            st = Fight();
            var mine = Put(st, 0, 3, 2, hp: 5);
            var froggit = Put(st, 1, 2, 2, CardDatabase.Froggit);
            Do(st, GameAction.Attack(mine.Uid));
            Assert.IsNull(st.GetUnit(froggit.Uid));
            Assert.AreEqual(0, st.Players[0].Gold);
            Assert.IsFalse(st.Log.Any(l => l.Kind == LogKind.Shop && l.Msg.Contains(" G จาก ")));

            // a Soul: the game is over, there is nothing to buy with it
            st = Fight();
            st.Phase = Phase.Act;
            st.Players[0].D = 9;
            ja = new CardInstance(st.NextIid++, CardDatabase.JustActing);
            st.Players[0].Hand.Add(ja);
            st.SoulOf(1).Hp = 2;
            Do(st, GameAction.Play(ja.Iid, st.SoulOf(1).Uid));
            Assert.AreEqual(0, st.Winner);
            Assert.AreEqual(0, st.Players[0].Gold);

            // the prototype rule: no G at all
            st = Fight(new Rules { ItemShop = false });
            mine = Put(st, 0, 3, 2, hp: 5);
            Put(st, 1, 2, 2);
            Do(st, GameAction.Attack(mine.Uid));
            Assert.AreEqual(0, st.Players[0].Gold);
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.Gold));
        }

        // ---------- the bot ----------
        private static GameAction BotStep(GameState st) => new BotPlayer(1).Step(st);

        [Test]
        public void Bot_BuysTheDearestItemItCanPay_AndSavesUpForADearerOne()
        {
            // 4 G: a Pie
            var st = Game();
            var me = st.Players[0];
            me.Gold = 4;
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Buy, a.Type);
            Assert.AreEqual(CardDatabase.Pie, st.Shop[a.Slot].Item.Cid);

            // 1 G and nothing in the bag: a Dog Bone now
            st = Game();
            me = st.Players[0];
            me.Gold = 1;
            a = BotStep(st);
            Assert.AreEqual(ActionType.Buy, a.Type);
            Assert.AreEqual(CardDatabase.DogBone, st.Shop[a.Slot].Item.Cid);
            Do(st, a);

            // 1 G, an item in the bag and a Pie on sale: it keeps its G for the Pie
            me.Gold = 1;
            Assert.AreNotEqual(ActionType.Buy, BotStep(st).Type);
            // no Pie left: the Dog Bone after all
            foreach (var sl in st.Shop) if (sl.Item.Cid == CardDatabase.Pie) sl.SoldTo = 1;
            a = BotStep(st);
            Assert.AreEqual(ActionType.Buy, a.Type);
            Assert.AreEqual(CardDatabase.DogBone, st.Shop[a.Slot].Item.Cid);

            // a full bag: nothing, and it throws nothing away to make room
            st = Game();
            me = st.Players[0];
            me.Gold = 50;
            for (int i = 0; i < 8; i++) me.Bag.Add(new CardInstance(st.NextIid++, CardDatabase.DogBone));
            a = BotStep(st);
            Assert.AreNotEqual(ActionType.Buy, a.Type);
            Assert.AreNotEqual(ActionType.DropItem, a.Type);
        }

        [Test]
        public void Bot_BuysBeforeItPlaysItsCards_AndAgainInTheFightPhase()
        {
            var st = Game();
            var me = st.Players[0];
            me.Gold = 4;
            Assert.AreEqual(ActionType.Buy, BotStep(st).Type, "the shop first");
            st = Fight();
            st.Players[0].Gold = 1;
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Buy, a.Type, "G from a kill in the Fight phase is spent there");
        }

        // ---------- the words of the shop ----------
        [Test]
        public void TheShop_SaysWhatItHas_AndWhyAnItemCannotBeBought()
        {
            var st = Game();
            var p0 = st.Players[0];
            p0.Gold = 5;
            StringAssert.Contains("5 G", ItemText.ShopHeader(st, 0));
            StringAssert.EndsWith("· กระเป๋า 0/8", ItemText.ShopHeader(st, 0));
            Assert.AreEqual("คุณ 3 G", ItemText.GoldLine("คุณ", 3));
            Assert.AreEqual("4 G", ItemText.Gold(4));

            Assert.AreEqual(ItemText.ShopRule, ItemText.ShopNote(st, 0, -1, out bool warning), "nothing picked: what buying does");
            Assert.IsFalse(warning);
            Assert.AreEqual(ItemText.ShopRule, ItemText.ShopNote(st, 0, 0, out warning));
            Assert.IsFalse(warning);
            Do(st, GameAction.Buy(0));
            Assert.AreEqual(GameEngine.SoldReason, ItemText.ShopNote(st, 0, 0, out warning));
            Assert.IsTrue(warning);
            Assert.AreEqual(GameEngine.NotYourTurnReason, ItemText.ShopNote(st, 1, 1, out warning));
            Assert.IsTrue(warning);

            string tip = ItemText.ShopTooltip(st, 0, false);
            StringAssert.Contains("Dog Bone " + st.Players[0].Name + "ซื้อ", tip, "sold: who bought it, in place of the price");
            StringAssert.Contains("Pie 4 G", tip);
            StringAssert.Contains("กดเพื่อเปิดร้านค้า", tip);
            StringAssert.Contains("กดเพื่อปิดร้านค้า", ItemText.ShopTooltip(st, 0, true));
        }

        [Test]
        public void ASoldItem_SaysWhoBoughtIt()
        {
            var st = Game();
            st.Players[0].Name = "คุณ";
            st.Players[1].Name = "บอท";
            st.Players[0].Gold = 9;
            Do(st, GameAction.Buy(0));
            Assert.AreEqual("คุณซื้อ", ItemText.SoldBy(st, st.Shop[0]));
            // the other side's buy, put in by hand: it is not the bot's turn
            st.Shop[1].SoldTo = 1;
            Assert.AreEqual("บอทซื้อ", ItemText.SoldBy(st, st.Shop[1]));
            string tip = ItemText.ShopTooltip(st, 0, false);
            StringAssert.Contains(st.Cards[st.Shop[0].Item.Cid].cardName + " คุณซื้อ", tip);
            StringAssert.Contains(st.Cards[st.Shop[1].Item.Cid].cardName + " บอทซื้อ", tip);
            Assert.AreEqual(GameEngine.SoldReason, ItemText.ShopNote(st, 0, 1, out bool warning), "sold to the other side: sold all the same");
            Assert.IsTrue(warning);
            Assert.AreEqual("ขายแล้ว", ItemText.SoldBy(st, st.Shop[2]), "a line not sold names nobody");

            // what is bought floats up beside the SHOP block as "+Pie"; while the bot's does, the hint says this
            Assert.AreEqual("+Pie", ItemText.BoughtFloat("Pie"));
            Assert.AreEqual("บอทซื้อ Pie (4 G)\nบอทเหลือ 5 G", GameController.ShownBuyHint("บอท", "Pie", 4, 5));
        }

        // ---------- the card assets ----------
        [Test]
        public void TheItemAssets_HaveTheOwnersPrices()
        {
            var pie = AssetDatabase.LoadAssetAtPath<CardDefinition>("Assets/Cards/Pie.asset");
            var bone = AssetDatabase.LoadAssetAtPath<CardDefinition>("Assets/Cards/Dog Bone.asset");
            Assert.IsNotNull(pie);
            Assert.IsNotNull(bone);
            Assert.AreEqual(CardType.Item, pie.cardType);
            Assert.AreEqual(4, pie.Price);
            Assert.AreEqual(1, bone.Price);
            var code = CardDatabase.CreateDefault();
            Assert.AreEqual(code[CardDatabase.Pie].Price, pie.Price, "the asset and the card written in code agree");
            Assert.AreEqual(code[CardDatabase.DogBone].Price, bone.Price);
        }
    }
}
