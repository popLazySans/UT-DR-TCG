// FieldTests.cs — a Field card that hits what comes onto the board (Enter Damage), and the
// first card that has it: Ruins ("เมื่อมียูนิตลงสนาม ทำความเสียหายมัน 1 หน่วย").
// Every monster and boss that is summoned takes the damage, on either side, after its Show off;
// a unit it destroys goes to the Killed zone and its Killed effect happens; the Souls, and the
// units that stand on the board when the field comes up, are left alone. The bot keeps a unit
// in the hand that would die of it. The starter decks do not hold the card, so the games that
// are pinned line for line elsewhere stay as they are.
//
// And a Field card that gives HP back at the start of a turn (Turn Start Heal), with the first
// card that has it: Toriel's Home ("เมื่อเริ่มต้นเทิร์นของแต่ละฝ่าย Soul ของเจ้าของจะได้ฟื้นฟูพลังชีวิต
// 1 หน่วย"). The Soul of the player whose turn begins gets the HP, each player on their own
// turns, never above its max HP; a Soul that is whole gets nothing and nothing is said.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;
using UTCG.EditorTools;

namespace UTCG.Tests.EditMode
{
    public class FieldTests
    {
        // cards made for these tests
        private const float Martyr = 701f, Spikes = 702f, Tough = 703f, Spa = 704f, Snare = 705f;

        private static CardDatabase Cards()
        {
            var db = CardDatabase.CreateDefault();
            // 1 HP, and its death heals its own Soul: the field kills it and its Killed effect happens
            var martyr = CardDefinition.Create(Martyr, CardType.Monster, "Martyr", "");
            martyr.determinationCost = 0; martyr.atk = 1; martyr.hp = 1;
            martyr.effects.Add(CardEffect.OnKilled(EffectDo.HealSoul(SoulSide.Own, 3)));
            db.Add(martyr);
            // a field with both numbers
            var spikes = CardDefinition.Create(Spikes, CardType.Field, "Spikes", "");
            spikes.enterDamage = 2; spikes.bonusDamage = 1;
            db.Add(spikes);
            // 1 HP and a Show off without a choice that gives HP: it lives
            var tough = CardDefinition.Create(Tough, CardType.Monster, "Tough", "");
            tough.determinationCost = 0; tough.atk = 1; tough.hp = 1;
            tough.effects.Add(CardEffect.ShowOff(EffectDo.Buff(0, 1), EffectDo.Buff(1, 1)));
            db.Add(tough);
            // a field that gives 3 HP back at the start of a turn
            var spa = CardDefinition.Create(Spa, CardType.Field, "Spa", "");
            spa.turnStartHeal = 3;
            db.Add(spa);
            // a trap for the start of the enemy's turn: 3 damage to the Soul whose turn begins
            var snare = CardDefinition.Create(Snare, CardType.Action, "Snare", "");
            snare.determinationCost = 0; snare.keywords = CardKeyword.Trap;
            snare.effectKind = EffectKind.Damage; snare.effectAmount = 3; snare.effectTarget = EffectTarget.Enemy;
            snare.trapCondition = TrapCondition.TurnStart; snare.autoTarget = AutoTarget.TriggerUnit;
            db.Add(snare);
            return db;
        }

        private static ActionResult Do(GameState st, GameAction a)
        {
            var res = GameEngine.Apply(st, a);
            Assert.IsTrue(res.Ok, a + ": " + res.Reason);
            return res;
        }

        /// <summary>
        /// A game on the mock deck in the Act phase of player 0's second turn (turn 3) with 9 D,
        /// only the two Souls on the board, this card as the current field and no field deck.
        /// </summary>
        private static GameState Act(float field)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Cards = Cards() });
            st.FieldCard = new CardInstance(9000, field);
            st.FieldDeck.Clear();
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            foreach (var p in st.Players) { p.MaxD = 9; p.D = 9; p.Hand.Clear(); }
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(2, st.Units.Count);
            st.Events.Clear();
            return st;
        }

        private static int Give(GameState st, int player, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Hand.Add(inst);
            return inst.Iid;
        }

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

        private static string LastLog(GameState st) => st.Log[st.Log.Count - 1].Msg;
        private static List<GameEventType> EventTypes(GameState st) => st.Events.Select(e => e.Type).ToList();

        // ---------- the card ----------
        [Test]
        public void Ruins_IsAFieldCard_WithTheOwnersText()
        {
            var db = CardDatabase.CreateDefault();
            var ruins = db[CardDatabase.Ruins];
            Assert.AreEqual(112f, CardDatabase.Ruins);
            Assert.AreEqual(CardType.Field, ruins.cardType);
            Assert.AreEqual("Ruins", ruins.cardName);
            Assert.AreEqual("เมื่อมียูนิตลงสนาม ทำความเสียหายมัน 1 หน่วย", ruins.effect);
            Assert.AreEqual(1, ruins.enterDamage);
            Assert.AreEqual(0, ruins.bonusDamage);
            Assert.IsFalse(ruins.HasCost);
            Assert.AreEqual(CardKeyword.None, ruins.Keywords);
            Assert.AreEqual(45, db.Count, "the seven mock cards, the eleven of set 1, Ruins, Toriel's Home, Toriel, the three heart traps, the twenty cards of ACTIONS.md and Kill or be Killed");
            CollectionAssert.DoesNotContain(CardDatabase.Set1, CardDatabase.Ruins, "set 1 is its eleven monsters");
            // the fields that were there before deal nothing to what comes in
            Assert.AreEqual(0, db[CardDatabase.StrangeForest].enterDamage);
            Assert.AreEqual(0, db[CardDatabase.Blank].enterDamage);
            CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "enterDamage");
        }

        [Test]
        public void TheStarterDecks_DoNotHoldRuins()
        {
            foreach (var deck in new[] { DeckList.CreateDefault(), DeckList.CreateTest1() })
                for (int p = 0; p < 2; p++)
                    CollectionAssert.DoesNotContain(deck.FieldFor(p), CardDatabase.Ruins, "a starter deck plays as it did before the card");
        }

        [Test]
        public void TheCardLibraryAsset_HasRuinsAsAFieldCard()
        {
            var library = UtcgCardAssetBuilder.LoadLibrary();
            Assert.IsNotNull(library);
            var ruins = library.cards.FirstOrDefault(c => c != null && c.cardId == CardDatabase.Ruins);
            Assert.IsNotNull(ruins, "the Card Library has no card with Card ID " + CardDatabase.Ruins);
            Assert.AreEqual(CardType.Field, ruins.cardType);
            // a deck with three of it can be played with the assets
            var deck = DeckList.CreateTest1();
            for (int p = 0; p < 2; p++) { deck.FieldFor(p).Clear(); deck.FieldFor(p).AddRange(new[] { CardDatabase.Ruins, CardDatabase.Ruins, CardDatabase.Ruins }); }
            Assert.IsEmpty(library.FindProblems(deck), string.Join("\n", library.FindProblems(deck)));
        }

        // ---------- what the field does ----------
        [Test]
        public void ASummonedMonster_TakesTheEnterDamage()
        {
            var st = Act(CardDatabase.Ruins);
            Assert.AreEqual(1, GameEngine.FieldEnterDamage(st));
            int dog = Give(st, 0, CardDatabase.AnnoyingDog);
            var res = Do(st, GameAction.Summon(dog, 3, 0));
            var u = st.GetUnit(res.Uid);
            Assert.IsNotNull(u);
            Assert.AreEqual("4/5", u.Hp + "/" + u.MaxHp);
            Assert.AreEqual("Annoying Dog (Player) รับความเสียหาย 1 จาก Ruins → HP 4", LastLog(st));
            Assert.AreEqual(new[] { GameEventType.Summon, GameEventType.FieldTrigger, GameEventType.Damage }, EventTypes(st).ToArray());
            var ev = st.Events[1];
            Assert.AreEqual("Ruins", ev.Name);
            Assert.AreEqual(CardDatabase.Ruins, ev.Cid);
            Assert.AreEqual(u.Uid, ev.Uid);
            Assert.AreEqual("3,0", ev.R + "," + ev.C);
            Assert.AreEqual(20, st.SoulOf(0).Hp, "nothing else is hurt");
            Assert.AreEqual(20, st.SoulOf(1).Hp);
        }

        [Test]
        public void TheOtherSide_TakesItToo()
        {
            var st = Act(CardDatabase.Ruins);
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            Assert.AreEqual(1, st.Current);
            st.Players[1].Hand.Clear();
            int dog = Give(st, 1, CardDatabase.AnnoyingDog);
            var res = Do(st, GameAction.Summon(dog, 2, 4));
            Assert.AreEqual(4, st.GetUnit(res.Uid).Hp);
            Assert.AreEqual("Annoying Dog (Bot) รับความเสียหาย 1 จาก Ruins → HP 4", LastLog(st));
        }

        [Test]
        public void AUnitWithOneHp_IsDestroyedAsItComesIn()
        {
            var st = Act(CardDatabase.Ruins);
            var me = st.Players[0];
            Assert.IsTrue(GameEngine.DiesEntering(st, CardDatabase.Froggit));
            int frog = Give(st, 0, CardDatabase.Froggit);
            var res = Do(st, GameAction.Summon(frog, 3, 0));
            Assert.IsNull(st.GetUnit(res.Uid));
            Assert.IsNull(st.UnitAt(3, 0), "the cell is free again");
            Assert.AreEqual(2, st.Units.Count);
            Assert.AreEqual(1, me.Killed.Count);
            Assert.AreEqual(CardDatabase.Froggit, me.Killed[0].Cid);
            Assert.AreEqual(frog, me.Killed[0].Iid);
            Assert.IsEmpty(me.Hand);
            Assert.AreEqual(1, me.SummonCountOf(CardDatabase.Froggit), "it was summoned all the same");
            Assert.AreEqual(new[] { GameEventType.Summon, GameEventType.FieldTrigger, GameEventType.Damage, GameEventType.Kill }, EventTypes(st).ToArray());
            Assert.AreEqual("Froggit ของ Player ถูกทำลาย → Killed zone", LastLog(st));
            Assert.AreEqual(0, st.ActionDepth);
            Assert.IsEmpty(st.KilledQueue);
        }

        [Test]
        public void AUnitTheFieldDestroys_HasItsKilledEffect()
        {
            var st = Act(CardDatabase.Ruins);
            st.SoulOf(0).Hp = 10;
            int martyr = Give(st, 0, Martyr);
            Do(st, GameAction.Summon(martyr, 3, 0));
            Assert.IsNull(st.UnitAt(3, 0));
            Assert.AreEqual(13, st.SoulOf(0).Hp, "Killed: its own Soul +3");
            Assert.IsEmpty(st.KilledQueue);
            var types = EventTypes(st);
            Assert.Less(types.IndexOf(GameEventType.Kill), types.IndexOf(GameEventType.KeywordTrigger), "it dies, then its Killed effect happens");
        }

        [Test]
        public void ShowOff_ComesBeforeTheField()
        {
            // Moldessa 2/1, Choose one: HP +2 makes it 2/3 before the field hits, ATK +2 leaves it at 1 HP
            var st = Act(CardDatabase.Ruins);
            Assert.IsFalse(GameEngine.DiesEntering(st, CardDatabase.Moldessa), "it can take the HP");
            Assert.AreEqual(2, GameEngine.ShowOffHp(st.Cards[CardDatabase.Moldessa]));
            int hp = Give(st, 0, CardDatabase.Moldessa);
            var res = Do(st, GameAction.Summon(hp, 3, 0, GameAction.NoTarget, 1));
            var u = st.GetUnit(res.Uid);
            Assert.IsNotNull(u, "HP +2 first, then 1 damage");
            Assert.AreEqual("2/3", u.Hp + "/" + u.MaxHp);
            var types = EventTypes(st);
            Assert.Less(types.IndexOf(GameEventType.KeywordTrigger), types.IndexOf(GameEventType.FieldTrigger));
            Assert.Less(types.IndexOf(GameEventType.Buff), types.IndexOf(GameEventType.FieldTrigger));

            st.Events.Clear();
            int atk = Give(st, 0, CardDatabase.Moldessa);
            res = Do(st, GameAction.Summon(atk, 3, 1, GameAction.NoTarget, 0));
            Assert.IsNull(st.GetUnit(res.Uid), "ATK +2 does not save it");
            Assert.AreEqual(1, st.Players[0].Killed.Count);

            // a Show off without a choice counts as well
            Assert.AreEqual(2, GameEngine.ShowOffHp(st.Cards[Tough]));
            Assert.IsFalse(GameEngine.DiesEntering(st, Tough));
            int tough = Give(st, 0, Tough);
            res = Do(st, GameAction.Summon(tough, 3, 2));
            Assert.AreEqual("2/3", st.GetUnit(res.Uid).Hp + "/" + st.GetUnit(res.Uid).MaxHp);
        }

        [Test]
        public void TheBoss_TakesItToo()
        {
            var st = Act(CardDatabase.Ruins);
            st.Players[0].Boss.Revealed = true;
            var res = Do(st, GameAction.SummonBoss(3, 1));
            var boss = st.GetUnit(res.Uid);
            Assert.AreEqual(UnitKind.Boss, boss.Kind);
            Assert.AreEqual("9/10", boss.Hp + "/" + boss.MaxHp);
            Assert.IsFalse(GameEngine.DiesEntering(st, CardDatabase.BiggerAnnoyingDog));
        }

        [Test]
        public void AFieldWithoutEnterDamage_DoesNothingToWhatComesIn()
        {
            foreach (float field in new[] { CardDatabase.Blank, CardDatabase.StrangeForest })
            {
                var st = Act(field);
                Assert.AreEqual(0, GameEngine.FieldEnterDamage(st));
                Assert.IsFalse(GameEngine.DiesEntering(st, CardDatabase.Froggit));
                int frog = Give(st, 0, CardDatabase.Froggit);
                var res = Do(st, GameAction.Summon(frog, 3, 0));
                Assert.AreEqual(1, st.GetUnit(res.Uid).Hp);
                Assert.AreEqual(new[] { GameEventType.Summon }, EventTypes(st).ToArray());
            }
        }

        [Test]
        public void BonusDamage_IsAddedToTheEnterDamage()
        {
            var st = Act(Spikes);
            Assert.AreEqual(3, GameEngine.FieldEnterDamage(st), "Enter Damage 2 and Bonus Damage 1");
            Assert.IsTrue(GameEngine.DiesEntering(st, CardDatabase.Vegetoid), "3 HP");
            Assert.IsFalse(GameEngine.DiesEntering(st, CardDatabase.Parsnik), "4 HP");
            int dog = Give(st, 0, CardDatabase.AnnoyingDog);
            var res = Do(st, GameAction.Summon(dog, 3, 0));
            Assert.AreEqual(2, st.GetUnit(res.Uid).Hp);
            Assert.AreEqual("Annoying Dog (Player) รับความเสียหาย 3 [2+1 Field] จาก Spikes → HP 2", LastLog(st));
        }

        [Test]
        public void OnlyWhileItIsTheCurrentField_AndOnlyWhatComesIn()
        {
            // Blank now, Ruins next: the dog that stands there when Ruins comes up is not hurt
            var st = Act(CardDatabase.Blank);
            st.FieldDeck.Add(new CardInstance(9001, CardDatabase.Ruins));
            int first = Give(st, 0, CardDatabase.AnnoyingDog);
            var stood = st.GetUnit(Do(st, GameAction.Summon(first, 3, 0)).Uid);
            Assert.AreEqual(5, stood.Hp);
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.AreEqual(CardDatabase.Ruins, st.FieldCard.Cid, "a new round: the field changed");
            Assert.AreEqual(5, stood.Hp, "it was on the board already");
            Do(st, GameAction.Draw(DrawSource.Deck));
            st.Players[0].D = 9;
            int second = Give(st, 0, CardDatabase.AnnoyingDog);
            Assert.AreEqual(4, st.GetUnit(Do(st, GameAction.Summon(second, 3, 1)).Uid).Hp);
            // and Blank again a round later
            Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.AreEqual(CardDatabase.Blank, st.FieldCard.Cid);
            Do(st, GameAction.Draw(DrawSource.Deck));
            st.Players[0].D = 9;
            int third = Give(st, 0, CardDatabase.AnnoyingDog);
            Assert.AreEqual(5, st.GetUnit(Do(st, GameAction.Summon(third, 3, 2)).Uid).Hp);
        }

        private static DeckList RuinsDeck()
        {
            var deck = DeckList.CreateTest1();
            for (int p = 0; p < 2; p++) { deck.FieldFor(p).Clear(); deck.FieldFor(p).AddRange(new[] { CardDatabase.Ruins, CardDatabase.Ruins, CardDatabase.Ruins }); }
            return deck;
        }

        [Test]
        public void TheSouls_AreNotHurtWhenTheGameStarts()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 5, Decks = RuinsDeck() });
            Assert.AreEqual(CardDatabase.Ruins, st.FieldCard.Cid);
            Assert.AreEqual(1, GameEngine.FieldEnterDamage(st));
            for (int p = 0; p < 2; p++) Assert.AreEqual(st.Rules.SoulHp, st.SoulOf(p).Hp, "the Soul of P" + p);
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.FieldTrigger));
            Assert.IsFalse(st.Log.Any(l => l.Kind == LogKind.Damage));
        }

        // ---------- the bot ----------
        [Test]
        public void TheBot_KeepsAMonsterTheFieldWouldDestroy()
        {
            var st = Act(CardDatabase.Ruins);
            int frog = Give(st, 0, CardDatabase.Froggit);
            Assert.AreEqual(ActionType.EndAct, new BotPlayer(1).Step(st).Type, "Froggit alone stays in the hand");
            int dog = Give(st, 0, CardDatabase.AnnoyingDog);
            var a = new BotPlayer(1).Step(st);
            Assert.AreEqual(ActionType.Summon, a.Type);
            Assert.AreEqual(dog, a.Iid, "the dog lives through it");

            // with a field that does nothing it summons the first monster of its hand, as it always did
            var calm = Act(CardDatabase.Blank);
            frog = Give(calm, 0, CardDatabase.Froggit);
            Give(calm, 0, CardDatabase.AnnoyingDog);
            a = new BotPlayer(1).Step(calm);
            Assert.AreEqual(ActionType.Summon, a.Type);
            Assert.AreEqual(frog, a.Iid);
        }

        [Test]
        public void TheBot_TakesTheHpOfAChooseOne_ToLiveThroughTheField()
        {
            foreach (float field in new[] { CardDatabase.Ruins, CardDatabase.Blank })
            {
                var st = Act(field);
                // something with 4 HP or less in every column: without the field the bot takes ATK
                for (int c = 0; c < GameState.Cols; c++) Put(st, 1, 0, c, CardDatabase.Froggit);
                int moldessa = Give(st, 0, CardDatabase.Moldessa);
                var a = new BotPlayer(1).Step(st);
                Assert.AreEqual(ActionType.Summon, a.Type);
                Assert.AreEqual(moldessa, a.Iid);
                Assert.AreEqual(field == CardDatabase.Ruins ? 1 : 0, a.Choice, field == CardDatabase.Ruins ? "HP +2 under Ruins" : "ATK +2 otherwise");
                var res = Do(st, a);
                Assert.IsNotNull(st.GetUnit(res.Uid));
            }
        }

        [Test]
        public void BotAgainstBot_WithRuinsAsEveryField_PlaysWholeGames()
        {
            var pairs = new List<SoulColor[]>
            {
                new[] { SoulColor.Red, SoulColor.Red }, new[] { SoulColor.Yellow, SoulColor.Purple }, new[] { SoulColor.Green, SoulColor.Cyan },
            };
            int summons = 0, hits = 0, games = 0, noWinner = 0;
            foreach (var souls in pairs)
            {
                var stats = new SimulationStats();
                int n = souls[0] == SoulColor.Red ? 60 : 20;
                for (int g = 0; g < n; g++)
                    BotVsBotSimulation.PlayGame(BotVsBotTests.FirstSeed + (uint)g, stats, souls: souls, decks: RuinsDeck(),
                        after: (st, a, res) =>
                        {
                            hits += st.Events.Count(e => e.Type == GameEventType.FieldTrigger);
                            if (!res.Ok || (a.Type != ActionType.Summon && a.Type != ActionType.SummonBoss)) return;
                            summons++;
                            var u = st.GetUnit(res.Uid);
                            Assert.IsNotNull(u, "the bot summoned " + st.Log[st.Log.Count - 1].Msg + " into its death");
                            Assert.AreEqual(u.MaxHp - 1, u.Hp, u.Name + " took 1 as it came in");
                        });
                string what = souls[0] + " vs " + souls[1];
                foreach (var line in stats.ErrorLines) TestContext.WriteLine(what + ": " + line);
                Assert.AreEqual(n, stats.Games, what);
                Assert.AreEqual(0, stats.ActionErrors, what + ": the bot must never produce an action the engine rejects");
                TestContext.WriteLine(what + ": " + stats.Wins[0] + "-" + stats.Wins[1] + "-" + stats.NoWinner + " (P0-P1-no winner), turns min " + stats.MinTurns
                    + " median " + stats.MedianTurns + " max " + stats.MaxTurns);
                games += stats.Games; noWinner += stats.NoWinner;
            }
            TestContext.WriteLine(games + " games with Ruins as every field: " + summons + " summons, " + hits + " hits of the field, " + noWinner + " without a winner");
            Assert.Greater(summons, 0);
            Assert.AreEqual(summons, hits, "every unit that came in was hit once");
        }

        // ---------- Turn Start Heal: Toriel's Home ----------
        private const string HomeText = "เมื่อเริ่มต้นเทิร์นของแต่ละฝ่าย Soul ของเจ้าของจะได้ฟื้นฟูพลังชีวิต 1 หน่วย";

        private static DeckList FieldDeck(float cid)
        {
            var deck = DeckList.CreateTest1();
            for (int p = 0; p < 2; p++) { deck.FieldFor(p).Clear(); deck.FieldFor(p).AddRange(new[] { cid, cid, cid }); }
            return deck;
        }

        /// <summary>The player whose turn it is ends it (from the Act or the Fight phase); the other one's turn has begun, nothing drawn yet.</summary>
        private static void NextTurn(GameState st)
        {
            int turn = st.TurnNumber;
            if (st.Phase == Phase.Draw) Do(st, GameAction.Draw(DrawSource.Deck));
            if (st.Phase == Phase.Act) Do(st, GameAction.EndAct());
            if (st.TurnNumber == turn) Do(st, GameAction.EndTurn());
            Assert.AreEqual(turn + 1, st.TurnNumber);
        }

        private static int FieldHeals(GameState st) => st.Events.Count(e => e.Type == GameEventType.FieldTrigger);

        [Test]
        public void TorielsHome_IsAFieldCard_WithTheOwnersText()
        {
            var db = CardDatabase.CreateDefault();
            var home = db[CardDatabase.TorielsHome];
            Assert.AreEqual(113f, CardDatabase.TorielsHome);
            Assert.AreEqual(CardType.Field, home.cardType);
            Assert.AreEqual("Toriel's Home", home.cardName);
            Assert.AreEqual(HomeText, home.effect);
            Assert.AreEqual(1, home.turnStartHeal);
            Assert.AreEqual(0, home.enterDamage);
            Assert.AreEqual(0, home.bonusDamage);
            Assert.IsFalse(home.HasCost);
            Assert.AreEqual(CardKeyword.None, home.Keywords);
            CollectionAssert.DoesNotContain(CardDatabase.Set1, CardDatabase.TorielsHome, "set 1 is its eleven monsters");
            // the fields that were there before give no HP back
            foreach (float other in new[] { CardDatabase.StrangeForest, CardDatabase.Blank, CardDatabase.Ruins })
                Assert.AreEqual(0, db[other].turnStartHeal, db[other].cardName);
            CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "turnStartHeal");
        }

        [Test]
        public void TheStarterDecks_DoNotHoldTorielsHome()
        {
            foreach (var deck in new[] { DeckList.CreateDefault(), DeckList.CreateTest1() })
                for (int p = 0; p < 2; p++)
                    CollectionAssert.DoesNotContain(deck.FieldFor(p), CardDatabase.TorielsHome, "a starter deck plays as it did before the card");
        }

        [Test]
        public void TheCardLibraryAsset_HasTorielsHomeAsAFieldCard()
        {
            var library = UtcgCardAssetBuilder.LoadLibrary();
            Assert.IsNotNull(library);
            var home = library.cards.FirstOrDefault(c => c != null && c.cardId == CardDatabase.TorielsHome);
            Assert.IsNotNull(home, "the Card Library has no card with Card ID " + CardDatabase.TorielsHome);
            Assert.AreEqual(CardType.Field, home.cardType);
            // a deck with three of it can be played with the assets
            var deck = FieldDeck(CardDatabase.TorielsHome);
            Assert.IsEmpty(library.FindProblems(deck), string.Join("\n", library.FindProblems(deck)));
        }

        [Test]
        public void TheSoulWhoseTurnBegins_GetsOneHpBack()
        {
            var st = Act(CardDatabase.TorielsHome);
            st.SoulOf(0).Hp = 10; st.SoulOf(1).Hp = 10;
            Assert.AreEqual(0, GameEngine.FieldEnterDamage(st), "it hurts nothing that comes in");

            // player 1's turn begins: their Soul, not the other one
            NextTurn(st);
            Assert.AreEqual(1, st.Current);
            Assert.AreEqual(11, st.SoulOf(1).Hp);
            Assert.AreEqual(10, st.SoulOf(0).Hp, "it is not their turn");
            var soul = st.SoulOf(1);
            var trigger = st.Events.Single(e => e.Type == GameEventType.FieldTrigger);
            Assert.AreEqual(soul.Uid, trigger.Uid);
            Assert.AreEqual("Toriel's Home", trigger.Name);
            Assert.AreEqual(CardDatabase.TorielsHome, trigger.Cid);
            Assert.AreEqual(soul.Row + "," + soul.Col, trigger.R + "," + trigger.C);
            var healed = st.Events.Single(e => e.Type == GameEventType.Heal);
            Assert.AreEqual(soul.Uid, healed.Uid);
            Assert.AreEqual(1, healed.Amount);
            Assert.Less(st.Events.IndexOf(trigger), st.Events.IndexOf(healed), "the name of the field, then the number");
            var line = st.Log[st.Log.Count - 1];
            Assert.AreEqual("Soul ของ " + st.Players[1].Name + " ฟื้นฟู 1 HP จาก Toriel's Home → 11/" + soul.MaxHp, line.Msg);
            Assert.AreEqual(LogKind.Heal, line.Kind);
            Assert.AreEqual(1, line.Player);

            // player 0's turn begins: theirs
            st.Events.Clear();
            NextTurn(st);
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(11, st.SoulOf(0).Hp);
            Assert.AreEqual(11, st.SoulOf(1).Hp, "once a turn of their own, not on the other player's");
            Assert.AreEqual(st.SoulOf(0).Uid, st.Events.Single(e => e.Type == GameEventType.Heal).Uid);

            // and so on, every turn
            for (int i = 0; i < 4; i++) NextTurn(st);
            Assert.AreEqual(13, st.SoulOf(0).Hp);
            Assert.AreEqual(13, st.SoulOf(1).Hp);
            // nothing else on the board got anything, and no unit was hurt
            Assert.AreEqual(2, st.Units.Count);
        }

        [Test]
        public void ASoulThatIsWhole_GetsNothing_AndNothingIsSaid()
        {
            var st = Act(CardDatabase.TorielsHome);
            int logs = st.Log.Count(l => l.Kind == LogKind.Heal);
            Assert.AreEqual(0, logs, "two turns began with whole Souls: no line");
            NextTurn(st);
            Assert.AreEqual(st.SoulOf(1).MaxHp, st.SoulOf(1).Hp);
            Assert.AreEqual(0, FieldHeals(st));
            Assert.IsFalse(st.Events.Any(e => e.Type == GameEventType.Heal));
            Assert.AreEqual(0, st.Log.Count(l => l.Kind == LogKind.Heal));

            // a field that gives 3: a Soul that lacks 1 gets 1, and the line and the number say 1
            var spa = Act(Spa);
            var soul = spa.SoulOf(1);
            soul.Hp = soul.MaxHp - 1;
            NextTurn(spa);
            Assert.AreEqual(soul.MaxHp, soul.Hp);
            Assert.AreEqual(1, spa.Events.Single(e => e.Type == GameEventType.Heal).Amount);
            StringAssert.Contains("ฟื้นฟู 1 HP จาก Spa → " + soul.MaxHp + "/" + soul.MaxHp, LastLog(spa));
            // one that lacks more gets the 3
            spa.SoulOf(0).Hp = 5;
            spa.Events.Clear();
            NextTurn(spa);
            Assert.AreEqual(8, spa.SoulOf(0).Hp);
            Assert.AreEqual(3, spa.Events.Single(e => e.Type == GameEventType.Heal).Amount);
        }

        [Test]
        public void AFieldWithoutTurnStartHeal_GivesNothingBack()
        {
            foreach (float field in new[] { CardDatabase.Blank, CardDatabase.StrangeForest, CardDatabase.Ruins, Spikes })
            {
                var st = Act(field);
                st.SoulOf(0).Hp = 10; st.SoulOf(1).Hp = 10;
                for (int i = 0; i < 4; i++) NextTurn(st);
                Assert.AreEqual(10, st.SoulOf(0).Hp, st.Cards[field].cardName);
                Assert.AreEqual(10, st.SoulOf(1).Hp, st.Cards[field].cardName);
                Assert.AreEqual(0, st.Log.Count(l => l.Kind == LogKind.Heal), st.Cards[field].cardName);
            }
        }

        [Test]
        public void OnlyWhileItIsTheCurrentField_FromTheVeryTurnItComesUp()
        {
            // Blank now, Toriel's Home from the next round on, Blank again a round later
            var st = Act(CardDatabase.Blank);
            st.FieldDeck.Add(new CardInstance(9001, CardDatabase.TorielsHome));
            st.SoulOf(0).Hp = 10; st.SoulOf(1).Hp = 10;
            NextTurn(st);   // player 1, still Blank
            Assert.AreEqual(CardDatabase.Blank, st.FieldCard.Cid);
            Assert.AreEqual(10, st.SoulOf(1).Hp);
            NextTurn(st);   // player 0: a new round, the field changes, and it counts at once
            Assert.AreEqual(CardDatabase.TorielsHome, st.FieldCard.Cid);
            Assert.AreEqual(11, st.SoulOf(0).Hp, "the field that has just come up heals the Soul whose turn begins");
            int field = st.Log.FindLastIndex(l => l.Kind == LogKind.Field), heal = st.Log.FindLastIndex(l => l.Kind == LogKind.Heal);
            Assert.Less(field, heal, "the field changes, then it heals");
            NextTurn(st);   // player 1, same round
            Assert.AreEqual(11, st.SoulOf(1).Hp);
            NextTurn(st);   // player 0: Blank again
            Assert.AreEqual(CardDatabase.Blank, st.FieldCard.Cid);
            Assert.AreEqual(11, st.SoulOf(0).Hp);
            NextTurn(st);
            Assert.AreEqual(11, st.SoulOf(1).Hp);
        }

        [Test]
        public void TheField_ComesBeforeATrapForTheStartOfTheTurn()
        {
            // a whole Soul and a trap that hits it as its turn begins: the field found nothing to give
            // back, and the 3 damage stay (the other way round it would stand 2 under its max HP)
            var st = Act(CardDatabase.TorielsHome);
            Do(st, GameAction.Play(Give(st, 0, Snare)));
            var soul = st.SoulOf(1);
            NextTurn(st);
            Assert.AreEqual(soul.MaxHp - 3, soul.Hp);
            Assert.AreEqual(0, FieldHeals(st));

            // a Soul that lacks 1: whole again, then the trap
            st = Act(CardDatabase.TorielsHome);
            Do(st, GameAction.Play(Give(st, 0, Snare)));
            soul = st.SoulOf(1);
            soul.Hp = soul.MaxHp - 1;
            NextTurn(st);
            Assert.AreEqual(soul.MaxHp - 3, soul.Hp);
            Assert.AreEqual(1, FieldHeals(st));
        }

        [Test]
        public void TheFirstTurnOfAGame_HasNothingToGiveBack()
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = 5, Decks = FieldDeck(CardDatabase.TorielsHome) });
            Assert.AreEqual(CardDatabase.TorielsHome, st.FieldCard.Cid);
            for (int p = 0; p < 2; p++) Assert.AreEqual(st.Rules.SoulHp, st.SoulOf(p).Hp, "the Soul of P" + p);
            Assert.AreEqual(0, FieldHeals(st));
            Assert.IsFalse(st.Log.Any(l => l.Kind == LogKind.Heal));
        }

        [Test]
        public void BotAgainstBot_WithTorielsHomeAsEveryField_PlaysWholeGames()
        {
            var pairs = new List<SoulColor[]>
            {
                new[] { SoulColor.Red, SoulColor.Red }, new[] { SoulColor.Yellow, SoulColor.Purple }, new[] { SoulColor.Green, SoulColor.Cyan },
            };
            int heals = 0, games = 0, noWinner = 0;
            foreach (var souls in pairs)
            {
                var stats = new SimulationStats();
                int n = souls[0] == SoulColor.Red ? 60 : 20;
                for (int g = 0; g < n; g++)
                    BotVsBotSimulation.PlayGame(BotVsBotTests.FirstSeed + (uint)g, stats, souls: souls, decks: FieldDeck(CardDatabase.TorielsHome),
                        after: (st, a, res) =>
                        {
                            for (int i = 0; i < st.Events.Count; i++)
                            {
                                if (st.Events[i].Type != GameEventType.FieldTrigger) continue;
                                heals++;
                                var soul = st.SoulOf(st.Current);
                                Assert.AreEqual(soul.Uid, st.Events[i].Uid, "the Soul of the player whose turn has begun");
                                Assert.AreEqual(GameEventType.Heal, st.Events[i + 1].Type);
                                Assert.AreEqual(1, st.Events[i + 1].Amount);
                                Assert.AreEqual(soul.Uid, st.Events[i + 1].Uid);
                            }
                            foreach (var p in st.Players) Assert.LessOrEqual(st.SoulOf(p.Idx).Hp, st.SoulOf(p.Idx).MaxHp);
                        });
                string what = souls[0] + " vs " + souls[1];
                foreach (var line in stats.ErrorLines) TestContext.WriteLine(what + ": " + line);
                Assert.AreEqual(n, stats.Games, what);
                Assert.AreEqual(0, stats.ActionErrors, what + ": the bot must never produce an action the engine rejects");
                TestContext.WriteLine(what + ": " + stats.Wins[0] + "-" + stats.Wins[1] + "-" + stats.NoWinner + " (P0-P1-no winner), turns min " + stats.MinTurns
                    + " median " + stats.MedianTurns + " max " + stats.MaxTurns);
                games += stats.Games; noWinner += stats.NoWinner;
            }
            TestContext.WriteLine(games + " games with Toriel's Home as every field: " + heals + " heals of the field, " + noWinner + " without a winner");
            Assert.Greater(heals, 0);
        }
    }
}
