// SoulTests.cs — the five Soul colours (SOULS.md): what each skill does and costs, when it is
// refused (and that a refused skill changes nothing), how long the temporary states last, the
// shield, the tribe of a card, what the bot does with each colour, and every pair of colours
// played bot against bot with the invariants checked after every action.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;

namespace UTCG.Tests.EditMode
{
    [TestFixture]
    public class SoulTests
    {
        private const string Name0 = "Player", Name1 = "Bot";   // the default names of CreateGame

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
            Assert.AreEqual(before, Snapshot(st), "a refused skill changes nothing: " + a);
        }

        /// <summary>Everything a Soul skill could touch, as text.</summary>
        private static string Snapshot(GameState st)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(st.TurnNumber).Append(' ').Append(st.Phase).Append(' ').Append(st.Current).Append(" log ").Append(st.Log.Count).Append(" ev ").Append(st.Events.Count);
            foreach (var p in st.Players)
                sb.Append(" | D ").Append(p.D).Append(" hand ").Append(string.Join(",", p.Hand.Select(h => h.Iid))).Append(" deck ").Append(p.Deck.Count)
                    .Append(" item ").Append(p.ItemDeck.Count).Append(" act ").Append(p.Actived.Count).Append(" kill ").Append(p.Killed.Count);
            foreach (var u in st.Units.Values)
                sb.Append(" | ").Append(u.Uid).Append('@').Append(u.Row).Append(',').Append(u.Col).Append(" hp ").Append(u.Hp).Append(" used ").Append(u.SkillUsed)
                    .Append(" r").Append(u.RootedUntil).Append(" a").Append(u.AnchoredUntil).Append(" s").Append(u.Shield).Append('/').Append(u.ShieldUntil);
            return sb.ToString();
        }

        /// <summary>A game in the Fight phase of player 0's second turn (turn 3, D 2/2), or of player 1's first (turn 2, D 1/1). No field bonus, and the field never changes.</summary>
        private static GameState Fight(SoulColor soul0, SoulColor soul1 = SoulColor.Red, int player = 0, Rules rules = null, uint seed = 1)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = seed, FirstPlayer = 0, Souls = new[] { soul0, soul1 }, Rules = rules });
            Field(st, forest: false);
            Do(st, GameAction.EndAct());   // turn 1 has no Fight phase
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            if (player == 0) { Do(st, GameAction.EndTurn()); Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); }
            Assert.AreEqual(Phase.Fight, st.Phase);
            Assert.AreEqual(player, st.Current);
            st.Events.Clear();
            return st;
        }

        private static void Field(GameState st, bool forest)
        {
            st.FieldCard = new CardInstance(9000, forest ? CardDatabase.StrangeForest : CardDatabase.Blank);
            st.FieldDeck.Clear();   // nothing to rotate to
        }

        /// <summary>The opponent's whole turn passes; back in the Fight phase of the player who just acted.</summary>
        private static void NextOwnFight(GameState st)
        {
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
        }

        /// <summary>A dog on the board that may act this turn. Not a card from any deck: do not run the card count on such a state.</summary>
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

        private static List<GameEventType> EventTypes(GameState st) => st.Events.Select(e => e.Type).ToList();
        private static string LastLog(GameState st) => st.Log[st.Log.Count - 1].Msg;

        // ---------- the table ----------
        [Test]
        public void SoulTable_HoldsTheFiveColoursAndTheirNumbers()
        {
            Assert.AreEqual(5, SoulDefinition.All.Count);
            Assert.AreEqual(SoulDefinition.Count, SoulDefinition.All.Count);
            CollectionAssert.AreEqual(new[] { "red", "yellow", "purple", "green", "cyan" }, SoulDefinition.All.Select(d => d.Id).ToArray());
            for (int i = 0; i < 5; i++) Assert.AreEqual((SoulColor)i, SoulDefinition.All[i].Color, "the table is in the order of the enum");

            var red = SoulDefinition.Get(SoulColor.Red);
            Assert.AreEqual("Soul สีแดง", red.Name); Assert.AreEqual("ฟรี", red.CostText);
            Assert.AreEqual(0, red.CostD + red.CostDiscard + red.CostHp);
            var yellow = SoulDefinition.Get(SoulColor.Yellow);
            Assert.AreEqual(1, yellow.CostD); Assert.AreEqual(1, yellow.Damage); Assert.AreEqual("1 D", yellow.CostText);
            var purple = SoulDefinition.Get(SoulColor.Purple);
            Assert.AreEqual(1, purple.CostDiscard); Assert.AreEqual(0, purple.CostD); Assert.AreEqual("ทิ้ง 1 ใบ", purple.CostText);
            var green = SoulDefinition.Get(SoulColor.Green);
            Assert.AreEqual(1, green.CostD); Assert.AreEqual(2, green.Block); Assert.AreEqual("1 D", green.CostText);
            var cyan = SoulDefinition.Get(SoulColor.Cyan);
            Assert.AreEqual(2, cyan.CostHp); Assert.AreEqual("2 HP", cyan.CostText);
            foreach (var d in SoulDefinition.All)
            {
                Assert.IsFalse(string.IsNullOrEmpty(d.Skill), d.Id);
                Assert.IsFalse(d.Skill.Contains("\n"), "the skill of " + d.Id + " reads in one line");
                Assert.IsTrue(SoulDefinition.TryParse(d.Id, out var parsed)); Assert.AreEqual(d.Color, parsed);
                Assert.AreEqual(d.Color, SoulDefinition.ColorOf(SoulDefinition.TribeOf(d.Color)));
            }
            Assert.IsTrue(SoulDefinition.TryParse("CYAN", out var c)); Assert.AreEqual(SoulColor.Cyan, c);
            Assert.IsFalse(SoulDefinition.TryParse("blue", out c)); Assert.AreEqual(SoulColor.Red, c, "an unknown id falls back to red");
            Assert.IsFalse(SoulDefinition.TryParse(null, out _));
        }

        [Test]
        public void CreateGame_GivesEachPlayerItsColour_RedWhenNoneIsNamed()
        {
            var plain = GameEngine.CreateGame(new GameOptions { Seed = 1 });
            foreach (var p in plain.Players)
            {
                Assert.AreEqual(SoulColor.Red, p.Soul);
                Assert.AreEqual(SoulColor.Red, plain.SoulOf(p.Idx).SoulColor);
            }
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, Souls = new[] { SoulColor.Green, SoulColor.Cyan } });
            Assert.AreEqual(SoulColor.Green, st.Players[0].Soul); Assert.AreEqual(SoulColor.Green, st.SoulOf(0).SoulColor);
            Assert.AreEqual(SoulColor.Cyan, st.Players[1].Soul); Assert.AreEqual(SoulColor.Cyan, st.SoulOf(1).SoulColor);
            foreach (var u in st.Units.Values)
            {
                Assert.AreEqual("Soul", u.Name); Assert.AreEqual(20, u.Hp);
                Assert.AreEqual(0, u.RootedUntil + u.AnchoredUntil + u.Shield + u.ShieldUntil, "no state at the start");
            }
            var one = GameEngine.CreateGame(new GameOptions { Seed = 1, Souls = new[] { SoulColor.Purple } });
            Assert.AreEqual(SoulColor.Purple, one.Players[0].Soul);
            Assert.AreEqual(SoulColor.Red, one.Players[1].Soul, "a colour that is not named is red");

            // the colours do not change the deal: same seed, same hands
            for (int p = 0; p < 2; p++)
                CollectionAssert.AreEqual(plain.Players[p].Hand.Select(h => h.Cid).ToArray(), st.Players[p].Hand.Select(h => h.Cid).ToArray());
            Assert.AreEqual(plain.FirstPlayer, st.FirstPlayer);
        }

        // FNV-1a over the log lines, each followed by a line feed
        private static ulong Fnv(GameState st)
        {
            ulong h = 14695981039346656037UL;
            foreach (var l in st.Log)
            {
                foreach (char ch in l.Msg) { h ^= ch; h *= 1099511628211UL; }
                h ^= '\n'; h *= 1099511628211UL;
            }
            return h;
        }

        [Test]
        public void RedAgainstRed_PlaysTheGamesItPlayedBeforeSoulsHadColours()
        {
            // seed, log lines, last turn, hash of the log: taken from the engine as it was before the colours
            var before = new (uint seed, int lines, int turn, ulong fnv)[]
            {
                (7, 442, 42, 13290218465647345245UL), (123, 2721, 400, 15834106466203365907UL),
                (1000, 2562, 400, 9880355797678237406UL), (1001, 750, 71, 11869038252305777385UL),
                (1002, 832, 89, 17882746222306731986UL), (1003, 390, 31, 14174686017893493082UL),
                (1004, 532, 53, 14403894404660636450UL), (1005, 527, 51, 15983842130535407939UL),
            };
            // the games of that engine had the items in the hand: the item shop off
            var handItems = new Rules { ItemShop = false };
            foreach (var game in before)
            {
                var st = BotVsBotSimulation.PlayGame(game.seed, rules: handItems);
                Assert.AreEqual(game.lines, st.Log.Count, "seed " + game.seed + ": log lines");
                Assert.AreEqual(game.turn, st.TurnNumber, "seed " + game.seed + ": last turn");
                Assert.AreEqual(game.fnv, Fnv(st), "seed " + game.seed + ": the log, line by line");
                var named = BotVsBotSimulation.PlayGame(game.seed, souls: new[] { SoulColor.Red, SoulColor.Red }, rules: handItems);
                Assert.AreEqual(game.fnv, Fnv(named), "seed " + game.seed + ": red named for both players is the same game");
            }
        }

        // ---------- what every colour shares ----------
        private static GameAction AnySkill(GameState st, SoulColor colour)
        {
            switch (colour)
            {
                case SoulColor.Yellow: return GameAction.SoulShoot();
                case SoulColor.Purple: return GameAction.SoulPurple(st.Players[0].Hand[0].Iid, null, st.Players[1].SoulUid);
                case SoulColor.Green: return GameAction.SoulGreen();
                case SoulColor.Cyan: return GameAction.SoulCyan(DrawSource.Deck);
                default:
                    var to = GameEngine.SoulWalkCells(st, 0)[0];
                    return GameAction.SoulSkill(to.r, to.c);
            }
        }

        [Test]
        public void EverySkill_OnlyInTheOwnFightPhase_AndOnceATurn()
        {
            foreach (var def in SoulDefinition.All)
            {
                // Act phase of turn 3
                var act = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Souls = new[] { def.Color, SoulColor.Red } });
                Do(act, GameAction.EndAct());
                Do(act, GameAction.Draw(DrawSource.Deck)); Do(act, GameAction.EndAct()); Do(act, GameAction.EndTurn());
                Refused(act, AnySkill(act, def.Color), "ใช้สกิล Soul ได้เฉพาะใน Fight phase");
                var info = GameEngine.SoulActionInfo(act, 0);
                Assert.IsFalse(info.CanUse, def.Id); Assert.AreEqual("ใช้สกิล Soul ได้เฉพาะใน Fight phase", info.Reason);
                Do(act, GameAction.Draw(DrawSource.Deck));
                Refused(act, AnySkill(act, def.Color), "ใช้สกิล Soul ได้เฉพาะใน Fight phase");

                var st = Fight(def.Color);
                info = GameEngine.SoulActionInfo(st, 0);
                Assert.IsTrue(info.CanUse, def.Id + ": " + info.Reason);
                Assert.IsNull(info.Reason);
                Assert.AreEqual(def.Color, info.Color);
                Assert.AreEqual(def.CostText, info.CostText);
                Assert.AreEqual("ไม่ใช่เทิร์นของผู้เล่นนี้", GameEngine.SoulActionInfo(st, 1).Reason, "the other player's Soul waits for its own turn");

                Do(st, AnySkill(st, def.Color));
                Assert.IsTrue(st.SoulOf(0).SkillUsed, def.Id);
                Refused(st, AnySkill(st, def.Color), "ใช้สกิล Soul ไปแล้วในเทิร์นนี้");
                Assert.AreEqual("ใช้สกิล Soul ไปแล้วในเทิร์นนี้", GameEngine.SoulActionInfo(st, 0).Reason);

                // and again in the next own turn
                NextOwnFight(st);
                Assert.IsFalse(st.SoulOf(0).SkillUsed, def.Id);
                Assert.IsTrue(GameEngine.SoulActionInfo(st, 0).CanUse, def.Id + " in the next turn: " + GameEngine.SoulActionInfo(st, 0).Reason);
                Do(st, AnySkill(st, def.Color));

                st.Winner = 1;
                Assert.AreEqual("เกมจบแล้ว", GameEngine.SoulActionInfo(st, 0).Reason);
                Assert.AreEqual("เกมจบแล้ว", GameEngine.SoulSkill(st, AnySkill(st, def.Color)).Reason);
            }
        }

        // ---------- red ----------
        [Test]
        public void Red_WalksOneCellInEightDirections_ForFree()
        {
            var st = Fight(SoulColor.Red);
            CollectionAssert.AreEquivalent(new[] { (3, 1), (3, 2), (3, 3), (4, 1), (4, 3), (5, 1), (5, 2), (5, 3) }, GameEngine.SoulWalkCells(st, 0));
            CollectionAssert.AreEqual(GameEngine.SoulWalkCells(st, 0), GameEngine.SoulMoveCells(st, 0), "the old name gives the same cells");
            Refused(st, GameAction.SoulSkill(2, 2), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");   // not its own zone
            Refused(st, GameAction.SoulSkill(4, 4), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");   // two cells away
            int d = st.Players[0].D;
            Do(st, GameAction.SoulSkill(3, 3));   // a diagonal
            Assert.AreEqual((3, 3), (st.SoulOf(0).Row, st.SoulOf(0).Col));
            Assert.AreEqual(d, st.Players[0].D, "free");
            Assert.AreEqual("Soul ของ " + Name0 + " เคลื่อนที่ C5 → D4", LastLog(st), "the line the red Soul always wrote");
            CollectionAssert.AreEqual(new[] { GameEventType.Move }, EventTypes(st));
            Assert.IsNull(GameEngine.SoulShootTarget(st, 0), "only the yellow Soul shoots");
        }

        [Test]
        public void Red_ForbiddenToMove_CannotUseItsSkill()
        {
            var st = Fight(SoulColor.Red);
            st.SoulOf(0).RootedUntil = st.TurnNumber;
            Assert.IsFalse(GameEngine.CanChangePosition(st, st.Players[0].SoulUid));
            Assert.AreEqual(0, GameEngine.SoulWalkCells(st, 0).Count);
            Refused(st, GameAction.SoulSkill(3, 2), "Soul ถูกห้ามเคลื่อนที่");
            var info = GameEngine.SoulActionInfo(st, 0);
            Assert.IsFalse(info.CanUse); Assert.AreEqual("Soul ถูกห้ามเคลื่อนที่", info.Reason);
        }

        // ---------- yellow ----------
        [Test]
        public void Yellow_Shoots_TheFirstEnemyUnitAhead_For1D()
        {
            var st = Fight(SoulColor.Yellow);
            var enemySoul = st.SoulOf(1);
            Assert.AreSame(enemySoul, GameEngine.SoulShootTarget(st, 0), "both Souls start in the middle column");
            Assert.AreEqual(2, st.Players[0].D);
            var res = GameEngine.Apply(st, GameAction.SoulShoot());
            Assert.IsTrue(res.Ok, res.Reason);
            Assert.AreEqual(enemySoul.Uid, res.Target);
            Assert.AreEqual(19, enemySoul.Hp);
            Assert.AreEqual(1, st.Players[0].D, "1 D");
            Assert.AreEqual((4, 2), (st.SoulOf(0).Row, st.SoulOf(0).Col), "shooting is not moving");
            Assert.AreEqual("Soul สีเหลืองของ " + Name0 + " ยิง Soul (" + Name1 + ") (−1 D)", st.Log[st.Log.Count - 2].Msg);
            Assert.AreEqual("Soul (" + Name1 + ") รับความเสียหาย 1 จาก Soul สีเหลือง → HP 19", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.SoulShoot, GameEventType.Damage }, EventTypes(st));
            var shot = st.Events[0];
            Assert.AreEqual((4, 2, 1, 2), (shot.FromR, shot.FromC, shot.ToR, shot.ToC));

            // a monster in the lane takes the shot; the field bonus is added like to any damage
            st = Fight(SoulColor.Yellow);
            Field(st, forest: true);
            var dog = Put(st, 1, 2, 2);
            var own = Put(st, 0, 3, 2);   // own units do not block
            Assert.AreSame(dog, GameEngine.SoulShootTarget(st, 0));
            Do(st, GameAction.SoulShoot());
            Assert.AreEqual(3, dog.Hp, "1 + 1 from the field");
            Assert.AreEqual(20, st.SoulOf(1).Hp);
            Assert.AreEqual(5, own.Hp);

            // a shot that kills
            st = Fight(SoulColor.Yellow);
            var weak = Put(st, 1, 0, 2, hp: 1);
            st.Board[1, 2] = 0; st.SoulOf(1).Col = 4; st.Board[1, 4] = st.Players[1].SoulUid;   // the enemy Soul steps aside
            Do(st, GameAction.SoulShoot());
            Assert.IsNull(st.GetUnit(weak.Uid));
            Assert.AreEqual(1, st.Players[1].Killed.Count);
        }

        [Test]
        public void Yellow_WithNothingAhead_OrNoD_CannotShoot()
        {
            var st = Fight(SoulColor.Yellow);
            st.Board[1, 2] = 0; st.SoulOf(1).Col = 0; st.Board[1, 0] = st.Players[1].SoulUid;
            Assert.IsNull(GameEngine.SoulShootTarget(st, 0));
            Refused(st, GameAction.SoulShoot(), "ไม่มีเป้าหมายในแนวยิง");
            Assert.IsTrue(GameEngine.SoulActionInfo(st, 0).CanUse, "it can still walk");

            st = Fight(SoulColor.Yellow);
            st.Players[0].D = 0;
            Refused(st, GameAction.SoulShoot(), "D ไม่พอ (ต้องใช้ 1)");
            Refused(st, GameAction.SoulWalk(4, 1), "D ไม่พอ (ต้องใช้ 1)");
            Assert.AreEqual("D ไม่พอ (ต้องใช้ 1)", GameEngine.SoulActionInfo(st, 0).Reason);

            st = Fight(SoulColor.Yellow);
            Refused(st, GameAction.SoulSkill(4, 1), "Soul สีเหลืองต้องเลือกว่าจะยิงหรือเดิน");
        }

        [Test]
        public void Yellow_Walks_OneCellInFourDirections_For1D()
        {
            var st = Fight(SoulColor.Yellow);
            CollectionAssert.AreEquivalent(new[] { (3, 2), (5, 2), (4, 1), (4, 3) }, GameEngine.SoulWalkCells(st, 0));
            Refused(st, GameAction.SoulWalk(3, 3), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");   // a diagonal
            Refused(st, GameAction.SoulWalk(4, 4), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");
            Do(st, GameAction.SoulWalk(4, 1));
            Assert.AreEqual((4, 1), (st.SoulOf(0).Row, st.SoulOf(0).Col));
            Assert.AreEqual(1, st.Players[0].D);
            Assert.AreEqual("Soul สีเหลืองของ " + Name0 + " เคลื่อนที่ C5 → B5 (−1 D)", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.Move }, EventTypes(st));

            // at the edge of its zone and next to a unit: fewer cells
            st = Fight(SoulColor.Yellow);
            st.Board[4, 2] = 0; st.SoulOf(0).Row = 3; st.SoulOf(0).Col = 0; st.Board[3, 0] = st.Players[0].SoulUid;
            Put(st, 0, 3, 1);
            CollectionAssert.AreEquivalent(new[] { (4, 0) }, GameEngine.SoulWalkCells(st, 0), "row 2 is the enemy's, (3,1) is taken");
        }

        [Test]
        public void Yellow_ForbiddenToMove_StillShoots()
        {
            var st = Fight(SoulColor.Yellow);
            st.SoulOf(0).RootedUntil = st.TurnNumber;
            Assert.AreEqual(0, GameEngine.SoulWalkCells(st, 0).Count);
            Refused(st, GameAction.SoulWalk(4, 1), "Soul ถูกห้ามเคลื่อนที่");
            Assert.IsTrue(GameEngine.SoulActionInfo(st, 0).CanUse);
            Do(st, GameAction.SoulShoot());
            Assert.AreEqual(19, st.SoulOf(1).Hp);

            // nothing to shoot either: no use at all
            st = Fight(SoulColor.Yellow);
            st.SoulOf(0).RootedUntil = st.TurnNumber;
            st.Board[1, 2] = 0; st.SoulOf(1).Col = 0; st.Board[1, 0] = st.Players[1].SoulUid;
            var info = GameEngine.SoulActionInfo(st, 0);
            Assert.IsFalse(info.CanUse);
            Assert.AreEqual("ไม่มีเป้าหมายในแนวยิง และ Soul ถูกห้ามเคลื่อนที่", info.Reason);
        }

        [Test]
        public void TheLaneOfAYellowSoul_IsALineOfFire()
        {
            var st = Fight(SoulColor.Red, SoulColor.Yellow);
            var yellow = st.SoulOf(1);
            Assert.IsTrue(GameEngine.SoulShoots(st, yellow));
            Assert.IsFalse(GameEngine.SoulShoots(st, st.SoulOf(0)));
            Assert.IsTrue(GameEngine.IsCellThreatened(st, 0, 4, 2), "my Soul stands in its column");
            Assert.IsTrue(GameEngine.IsCellThreatened(st, 0, 3, 2));
            Assert.IsFalse(GameEngine.IsCellThreatened(st, 0, 5, 2), "my Soul is in the way");
            Assert.IsTrue(GameEngine.IsCellThreatened(st, 0, 5, 2, st.Players[0].SoulUid), "not once it has stepped back there");
            Assert.IsFalse(GameEngine.IsCellThreatened(st, 0, 4, 1));
            CollectionAssert.AreEqual(new[] { yellow }, GameEngine.ThreatsToSoul(st, 0));
            Assert.IsFalse(GameEngine.IsCellThreatened(st, 1, 1, 2), "a red Soul threatens nothing");
            Assert.AreEqual(0, GameEngine.ThreatsToSoul(st, 1).Count);

            // one of my units in between takes the shot instead
            var dog = Put(st, 0, 3, 2);
            Assert.IsFalse(GameEngine.IsCellThreatened(st, 0, 4, 2));
            Assert.IsTrue(GameEngine.IsCellThreatened(st, 0, 3, 2));
            Assert.AreEqual(0, GameEngine.ThreatsToSoul(st, 0).Count);
            Assert.AreSame(dog, GameEngine.SoulShootTarget(st, 1));

            // so the red bot steps out of the lane
            st = Fight(SoulColor.Red, SoulColor.Yellow);
            var a = BotSoulAction(st);
            Assert.IsNotNull(a);
            Assert.AreNotEqual(2, a.C);
        }

        // ---------- purple ----------
        [Test]
        public void Purple_DiscardsACard_ThenWalksLikeARook_AndOrForbidsAUnitToMove()
        {
            var st = Fight(SoulColor.Purple);
            var p0 = st.Players[0];
            int hand = p0.Hand.Count, d = p0.D;
            CollectionAssert.AreEquivalent(new[] { (4, 0), (4, 1), (4, 3), (4, 4), (3, 2), (5, 2) }, GameEngine.SoulWalkCells(st, 0),
                "its row and its column, inside its own zone");
            CollectionAssert.AreEquivalent(st.Units.Keys, GameEngine.DenyTargets(st), "any unit on the board");

            // both at once
            var card = p0.Hand[2];
            string cardName = st.Cards[card.Cid].cardName;
            var enemySoul = st.SoulOf(1);
            Do(st, GameAction.SoulPurple(card.Iid, (4, 0), enemySoul.Uid));
            Assert.AreEqual((4, 0), (st.SoulOf(0).Row, st.SoulOf(0).Col));
            Assert.AreEqual(hand - 1, p0.Hand.Count);
            Assert.IsNull(p0.FindInHand(card.Iid));
            var zone = st.Cards[card.Cid].IsUnitCard ? p0.Killed : p0.Actived;
            Assert.AreSame(card, zone[zone.Count - 1], "the discarded card lies in the zone of its kind: a monster in the Killed zone, any other card in the Actived zone");
            Assert.AreEqual(d, p0.D, "no D");
            Assert.AreEqual(st.TurnNumber + 1, enemySoul.RootedUntil, "until the end of the opponent's turn");
            Assert.IsTrue(GameEngine.IsRooted(st, enemySoul));
            Assert.AreEqual("Soul สีม่วงของ " + Name0 + " ทิ้ง " + cardName + " แล้วเคลื่อนที่ C5 → A5 และห้าม Soul ของ " + Name1 + " เคลื่อนที่จนจบเทิร์นหน้า", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.Discard, GameEventType.Move, GameEventType.Rooted }, EventTypes(st));
            Assert.AreEqual(card.Iid, st.Events[0].Iid);
            Assert.AreEqual(enemySoul.Uid, st.Events[2].Uid);

            // walk only
            st = Fight(SoulColor.Purple);
            p0 = st.Players[0];
            Do(st, GameAction.SoulPurple(p0.Hand[0].Iid, (3, 2)));
            Assert.AreEqual((3, 2), (st.SoulOf(0).Row, st.SoulOf(0).Col));
            StringAssert.EndsWith("แล้วเคลื่อนที่ C5 → C4", LastLog(st));
            Assert.IsTrue(st.Units.Values.All(u => u.RootedUntil == 0));

            // forbid only: an own unit is allowed too
            st = Fight(SoulColor.Purple);
            p0 = st.Players[0];
            var mine = Put(st, 0, 3, 0);
            Do(st, GameAction.SoulPurple(p0.Hand[0].Iid, null, mine.Uid));
            Assert.AreEqual((4, 2), (st.SoulOf(0).Row, st.SoulOf(0).Col));
            StringAssert.EndsWith("แล้วห้าม Annoying Dog ของ " + Name0 + " เคลื่อนที่จนจบเทิร์นหน้า", LastLog(st));
            Assert.AreEqual(0, GameEngine.MoveCells(st, mine.Uid).Count, "at once, in the turn it was forbidden");

            // one zone for every discarded card is a rule
            st = Fight(SoulColor.Purple, rules: new Rules { DiscardZone = DiscardZone.Killed });
            p0 = st.Players[0];
            card = p0.Hand[0];
            Do(st, GameAction.SoulPurple(card.Iid, (5, 2)));
            Assert.AreSame(card, p0.Killed[p0.Killed.Count - 1]);
            Assert.AreEqual(0, p0.Actived.Count);
        }

        [Test]
        public void Purple_ADiscardedMonsterGoesToTheKilledZone_AnyOtherCardToTheActivedZone()
        {
            Assert.AreEqual(DiscardZone.ByCardType, Rules.Default.DiscardZone, "the owner's ruling of 2026-12-19 is the rule a game starts with");
            // every kind of card a hand can hold: a plain monster, monsters with a Killed effect, an Action, an Item
            var cases = new (float cid, bool killed)[]
            {
                (CardDatabase.AnnoyingDog, true), (CardDatabase.Vegetoid, true), (CardDatabase.Napstablook, true),
                (CardDatabase.JustActing, false), (CardDatabase.Pie, false),
            };
            foreach (var (cid, killed) in cases)
            {
                var st = Fight(SoulColor.Purple);
                var p0 = st.Players[0];
                var def = st.Cards[cid];
                Assert.AreEqual(killed, def.IsUnitCard, def.cardName);
                var card = new CardInstance(st.NextIid++, cid);
                p0.Hand.Add(card);
                int killedBefore = p0.Killed.Count, activedBefore = p0.Actived.Count, deck = p0.Deck.Count;
                int enemySoulHp = st.SoulOf(1).Hp = 10, mySoulHp = st.SoulOf(0).Hp;
                Do(st, GameAction.SoulPurple(card.Iid, (5, 2)));
                Assert.IsNull(p0.FindInHand(card.Iid), def.cardName);
                Assert.AreEqual(killedBefore + (killed ? 1 : 0), p0.Killed.Count, def.cardName + ": Killed zone");
                Assert.AreEqual(activedBefore + (killed ? 0 : 1), p0.Actived.Count, def.cardName + ": Actived zone");
                var zone = killed ? p0.Killed : p0.Actived;
                Assert.AreSame(card, zone[zone.Count - 1], def.cardName);
                Assert.AreEqual(killed, GameEngine.DiscardsToKilled(st.Rules, def));
                // thrown away is not killed: it was never a unit, so no Killed effect (Vegetoid heals nobody, Napstablook stays where it lies)
                Assert.AreEqual(enemySoulHp, st.SoulOf(1).Hp, def.cardName + ": the other Soul is not healed");
                Assert.AreEqual(mySoulHp, st.SoulOf(0).Hp, def.cardName);
                Assert.AreEqual(deck, p0.Deck.Count, def.cardName + ": nothing went back into the deck");
                Assert.IsFalse(st.Events.Exists(e => e.Type == GameEventType.Kill || e.Type == GameEventType.KeywordTrigger || e.Type == GameEventType.ReturnToDeck), def.cardName + ": nothing died");
            }

            // the old rule (SOULS.md's proposal) can still be chosen: every card to the Actived zone
            var old = Fight(SoulColor.Purple, rules: new Rules { DiscardZone = DiscardZone.Actived });
            var monster = new CardInstance(old.NextIid++, CardDatabase.AnnoyingDog);
            old.Players[0].Hand.Add(monster);
            Do(old, GameAction.SoulPurple(monster.Iid, (5, 2)));
            Assert.AreSame(monster, old.Players[0].Actived[old.Players[0].Actived.Count - 1]);
            Assert.IsFalse(GameEngine.DiscardsToKilled(old.Rules, old.Cards[CardDatabase.AnnoyingDog]));
        }

        [Test]
        public void Purple_CannotWalkThroughUnits_AndIsRefusedWithoutACardOrAChoice()
        {
            var st = Fight(SoulColor.Purple);
            var p0 = st.Players[0];
            Put(st, 0, 4, 1);     // its own dog on the left
            Put(st, 1, 2, 2);     // an enemy ahead, outside its zone anyway
            CollectionAssert.AreEquivalent(new[] { (4, 3), (4, 4), (3, 2), (5, 2) }, GameEngine.SoulWalkCells(st, 0), "(4,0) lies behind the dog");
            int iid = p0.Hand[0].Iid;
            Refused(st, GameAction.SoulPurple(iid, (4, 0)), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");
            Refused(st, GameAction.SoulPurple(iid, (4, 1)), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");   // taken
            Refused(st, GameAction.SoulPurple(iid, (3, 3)), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");   // a diagonal
            Refused(st, GameAction.SoulPurple(iid, (2, 2)), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");   // the enemy's zone
            Refused(st, GameAction.SoulPurple(iid), "ต้องเดินหรือห้ามยูนิตเคลื่อนที่อย่างน้อย 1 อย่าง");
            Refused(st, GameAction.SoulPurple(123456, (4, 3)), "ไม่มีการ์ดใบนี้ในมือ");
            Refused(st, GameAction.SoulPurple(iid, null, 987), "ไม่พบยูนิตที่จะห้ามเคลื่อนที่");
            Refused(st, GameAction.SoulPurple(iid, (4, 0), st.Players[1].SoulUid), "Soul เคลื่อนที่ไปช่องนี้ไม่ได้");   // a bad half refuses the whole

            p0.Hand.Clear();
            Refused(st, GameAction.SoulPurple(iid, (4, 3)), "ไม่มีการ์ดในมือให้ทิ้ง");
            var info = GameEngine.SoulActionInfo(st, 0);
            Assert.IsFalse(info.CanUse); Assert.AreEqual("ไม่มีการ์ดในมือให้ทิ้ง", info.Reason);
        }

        [Test]
        public void Purple_ForbiddenToMoveItself_StillForbidsOthers()
        {
            var st = Fight(SoulColor.Purple);
            var p0 = st.Players[0];
            st.SoulOf(0).RootedUntil = st.TurnNumber;
            Assert.AreEqual(0, GameEngine.SoulWalkCells(st, 0).Count);
            Refused(st, GameAction.SoulPurple(p0.Hand[0].Iid, (4, 3)), "Soul ถูกห้ามเคลื่อนที่");
            Assert.IsTrue(GameEngine.SoulActionInfo(st, 0).CanUse);
            Do(st, GameAction.SoulPurple(p0.Hand[0].Iid, null, st.Players[1].SoulUid));
            Assert.IsTrue(GameEngine.IsRooted(st, st.SoulOf(1)));
        }

        [Test]
        public void AForbiddenUnit_CannotMoveByAnyMeans_ButStillAttacks_UntilTheEndOfTheOpponentsTurn()
        {
            var st = Fight(SoulColor.Purple, SoulColor.Red);
            var p0 = st.Players[0];
            var dog = Put(st, 1, 2, 0);
            var blocker = Put(st, 0, 3, 0);
            var enemySoul = st.SoulOf(1);
            int used = st.TurnNumber;   // turn 3
            Do(st, GameAction.SoulPurple(p0.Hand[0].Iid, null, dog.Uid));
            Assert.AreEqual(used + 1, dog.RootedUntil);
            Assert.AreEqual(GameEngine.RootedReason, GameEngine.WhyCannotChangePosition(st, dog.Uid));

            Do(st, GameAction.EndTurn());   // the end of the purple player's turn does not end it
            Assert.AreEqual(used + 1, dog.RootedUntil, "still forbidden when the opponent's turn starts");
            Assert.IsTrue(GameEngine.IsRooted(st, dog));
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            Assert.AreEqual(1, st.Current);
            Assert.IsTrue(GameEngine.CanUnitAct(st, dog), "it may act");
            Assert.AreEqual(0, GameEngine.MoveCells(st, dog.Uid).Count, "but has nowhere to go");
            Refused(st, GameAction.Move(dog.Uid, 1, 0), "Annoying Dog ถูกห้ามเคลื่อนที่");
            Assert.IsTrue(GameEngine.CanChangePosition(st, enemySoul.Uid), "the others are free");
            st.Events.Clear();
            Do(st, GameAction.Attack(dog.Uid));
            Assert.AreEqual(4, blocker.Hp, "attacking is not moving");

            Do(st, GameAction.EndTurn());
            Assert.AreEqual(0, dog.RootedUntil, "over at the end of the opponent's turn");
            Assert.IsTrue(st.Events.Any(e => e.Type == GameEventType.StatusEnd && e.Uid == dog.Uid && e.Status == UnitStatus.Rooted));
            Assert.IsTrue(GameEngine.CanChangePosition(st, dog.Uid));

            // the same on a red Soul: its walk is its skill, so it has none while forbidden
            st = Fight(SoulColor.Purple, SoulColor.Red);
            Do(st, GameAction.SoulPurple(st.Players[0].Hand[0].Iid, null, st.Players[1].SoulUid));
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            Refused(st, GameAction.SoulSkill(0, 2), "Soul ถูกห้ามเคลื่อนที่");
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            // no limit on the same unit turn after turn
            Do(st, GameAction.SoulPurple(st.Players[0].Hand[0].Iid, null, st.Players[1].SoulUid));
            Assert.AreEqual(st.TurnNumber + 1, st.SoulOf(1).RootedUntil);
        }

        // ---------- green ----------
        [Test]
        public void Green_RaisesAShieldOf2_AndHoldsItsPosition_For1D()
        {
            var st = Fight(SoulColor.Green);
            var soul = st.SoulOf(0);
            Assert.AreEqual(0, GameEngine.SoulWalkCells(st, 0).Count, "the green Soul does not walk");
            Do(st, GameAction.SoulGreen());
            Assert.AreEqual(1, st.Players[0].D);
            Assert.AreEqual(2, soul.Shield);
            Assert.AreEqual(st.TurnNumber + 1, soul.ShieldUntil);
            Assert.AreEqual(st.TurnNumber + 1, soul.AnchoredUntil);
            Assert.AreEqual(2, GameEngine.ShieldOf(st, soul));
            Assert.IsTrue(GameEngine.IsAnchored(st, soul));
            Assert.AreEqual(GameEngine.AnchoredReason, GameEngine.WhyCannotChangePosition(st, soul.Uid));
            Assert.AreEqual("Soul สีเขียวของ " + Name0 + " ตั้งโล่ 2 และยึดตำแหน่ง (−1 D)", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.Shield, GameEventType.Anchored }, EventTypes(st));
            Assert.AreEqual(2, st.Events[0].Amount);

            st = Fight(SoulColor.Green);
            st.Players[0].D = 0;
            Refused(st, GameAction.SoulGreen(), "D ไม่พอ (ต้องใช้ 1)");
        }

        [Test]
        public void TheShield_IsAPoolThatTakesDamageFirst_AndIsGoneWhenUsedUp()
        {
            var st = Fight(SoulColor.Green);
            var soul = st.SoulOf(0);
            Do(st, GameAction.SoulGreen());
            st.Events.Clear();

            Assert.AreEqual(0, GameEngine.ApplyDamage(st, soul.Uid, 1, "เทสต์"), "1 of the 2 is used");
            Assert.AreEqual(20, soul.Hp); Assert.AreEqual(1, soul.Shield);
            Assert.AreEqual("Soul (" + Name0 + ") รับความเสียหาย 0 [1 กันได้ 1] จาก เทสต์ → HP 20", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.Shield }, EventTypes(st), "a hit the shield takes whole is no damage event");
            Assert.AreEqual(1, st.Events[0].Absorbed);

            st.Events.Clear();
            Assert.AreEqual(2, GameEngine.ApplyDamage(st, soul.Uid, 3, "เทสต์"), "the last 1 is used, 2 go through");
            Assert.AreEqual(18, soul.Hp); Assert.AreEqual(0, soul.Shield); Assert.AreEqual(0, soul.ShieldUntil);
            Assert.AreEqual("Soul (" + Name0 + ") รับความเสียหาย 2 [3 กันได้ 1] จาก เทสต์ → HP 18", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.Shield, GameEventType.StatusEnd, GameEventType.Damage }, EventTypes(st));
            Assert.AreEqual(UnitStatus.Shield, st.Events[1].Status);
            Assert.IsTrue(GameEngine.IsAnchored(st, soul), "the held position lasts on");

            Assert.AreEqual(3, GameEngine.ApplyDamage(st, soul.Uid, 3, "เทสต์"));
            Assert.AreEqual(15, soul.Hp);
            Assert.AreEqual("Soul (" + Name0 + ") รับความเสียหาย 3 จาก เทสต์ → HP 15", LastLog(st), "no shield, the line it always was");

            // the field bonus is added before the shield takes its share
            st = Fight(SoulColor.Green);
            soul = st.SoulOf(0);
            Do(st, GameAction.SoulGreen());
            Field(st, forest: true);
            GameEngine.ApplyDamage(st, soul.Uid, 2, "เทสต์");
            Assert.AreEqual(19, soul.Hp);
            Assert.AreEqual("Soul (" + Name0 + ") รับความเสียหาย 1 [2+1 Field กันได้ 2] จาก เทสต์ → HP 19", LastLog(st));

            // a monster has no shield, whatever its field says
            var dog = Put(st, 0, 3, 0);
            dog.Shield = 2; dog.ShieldUntil = st.TurnNumber + 1;
            GameEngine.ApplyDamage(st, dog.Uid, 1, "เทสต์");
            Assert.AreEqual(3, dog.Hp, "1 + 1 from the field, nothing taken off");

            // the other way to count is a rule: 2 off every hit while it lasts
            st = Fight(SoulColor.Green, rules: new Rules { ShieldMode = ShieldMode.PerHit });
            soul = st.SoulOf(0);
            Do(st, GameAction.SoulGreen());
            GameEngine.ApplyDamage(st, soul.Uid, 3, "เทสต์");
            GameEngine.ApplyDamage(st, soul.Uid, 3, "เทสต์");
            Assert.AreEqual(18, soul.Hp, "1 from each hit");
            Assert.AreEqual(2, soul.Shield);
        }

        [Test]
        public void Green_ShieldAndHold_LastUntilTheEndOfTheOpponentsTurn_AndAreSetAnewNotAddedUp()
        {
            var st = Fight(SoulColor.Green);
            var soul = st.SoulOf(0);
            Do(st, GameAction.SoulGreen());
            int used = st.TurnNumber;
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(2, soul.Shield, "there through the opponent's turn");
            Assert.AreEqual(used + 1, st.TurnNumber);
            Assert.IsTrue(GameEngine.IsAnchored(st, soul));

            // the opponent plays Just Acting on it: 2 damage, all taken
            var p1 = st.Players[1];
            p1.Hand.Insert(0, new CardInstance(901, CardDatabase.JustActing));
            Do(st, GameAction.Draw(DrawSource.Deck));
            Do(st, GameAction.Play(901, soul.Uid));
            Assert.AreEqual(20, soul.Hp);
            Assert.AreEqual(0, soul.Shield);
            Do(st, GameAction.EndAct());
            st.Events.Clear();
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(0, soul.AnchoredUntil); Assert.AreEqual(0, soul.ShieldUntil);
            Assert.IsTrue(st.Events.Any(e => e.Type == GameEventType.StatusEnd && e.Status == UnitStatus.Anchored && e.Uid == soul.Uid));
            Assert.IsTrue(GameEngine.CanChangePosition(st, soul.Uid));

            // unused, the shield ends with the opponent's turn as well
            st = Fight(SoulColor.Green);
            soul = st.SoulOf(0);
            Do(st, GameAction.SoulGreen());
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            Assert.AreEqual(2, soul.Shield);
            st.Events.Clear();
            Do(st, GameAction.EndTurn());
            Assert.AreEqual(0, soul.Shield); Assert.AreEqual(0, soul.ShieldUntil); Assert.AreEqual(0, soul.AnchoredUntil);
            Assert.AreEqual(2, st.Events.Count(e => e.Type == GameEventType.StatusEnd), "the shield and the hold");

            // used again in the next own turn: 2 again
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
            Do(st, GameAction.SoulGreen());
            Assert.AreEqual(2, soul.Shield);
            soul.Shield = 1;   // half used
            NextOwnFight(st);
            Do(st, GameAction.SoulGreen());
            Assert.AreEqual(2, soul.Shield, "set to 2, never above");
        }

        // ---------- cyan ----------
        [Test]
        public void Cyan_Pays2Hp_DrawsACard_AndJumpsToARandomEmptyCellOfItsZone()
        {
            var st = Fight(SoulColor.Cyan);
            Field(st, forest: true);   // paying is not damage: the field adds nothing
            var p0 = st.Players[0];
            var soul = st.SoulOf(0);
            Assert.AreEqual(0, GameEngine.SoulWalkCells(st, 0).Count, "the cyan Soul does not walk");
            int hand = p0.Hand.Count, deck = p0.Deck.Count, d = p0.D;
            var top = p0.Deck[0];
            Do(st, GameAction.SoulCyan(DrawSource.Deck));
            Assert.AreEqual(18, soul.Hp, "2 HP, no field bonus");
            Assert.AreEqual(hand + 1, p0.Hand.Count); Assert.AreEqual(deck - 1, p0.Deck.Count);
            Assert.AreSame(top, p0.Hand[p0.Hand.Count - 1]);
            Assert.AreEqual(d, p0.D, "no D");
            Assert.AreNotEqual((4, 2), (soul.Row, soul.Col), "never the cell it stood on");
            Assert.IsTrue(GameEngine.InOwnZone(0, soul.Row));
            Assert.AreEqual(soul.Uid, st.Board[soul.Row, soul.Col]);
            Assert.AreEqual(0, st.Board[4, 2]);
            Assert.AreEqual("Soul สีฟ้าของ " + Name0 + " จ่าย 2 HP (18/20) จั่วการ์ดจากเด็คหลัก แล้ววาร์ปไป " + GameEngine.CellName(soul.Row, soul.Col), LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.HpPaid, GameEventType.Teleport }, EventTypes(st), "no damage event");
            var jump = st.Events[1];
            Assert.AreEqual((4, 2, soul.Row, soul.Col), (jump.FromR, jump.FromC, jump.ToR, jump.ToC));
            Assert.IsNull(st.Winner);

            // the same game jumps to the same cell
            var twin = Fight(SoulColor.Cyan);
            Do(twin, GameAction.SoulCyan(DrawSource.Deck));
            Assert.AreEqual((soul.Row, soul.Col), (twin.SoulOf(0).Row, twin.SoulOf(0).Col));

            // the item deck is the other pile, while the items are drawn into the hand (the item shop off)
            st = Fight(SoulColor.Cyan, rules: new Rules { ItemShop = false });
            p0 = st.Players[0];
            int items = p0.ItemDeck.Count;
            Do(st, GameAction.SoulCyan(DrawSource.Item));
            Assert.AreEqual(items - 1, p0.ItemDeck.Count);
            StringAssert.Contains("จั่วไอเทม", LastLog(st));

            // with the item shop (the default) there is no item deck: items are bought
            st = Fight(SoulColor.Cyan);
            items = st.Players[0].ItemDeck.Count;
            Refused(st, GameAction.SoulCyan(DrawSource.Item), GameEngine.ItemNoDrawReason);
            Assert.AreEqual(items, st.Players[0].ItemDeck.Count);
        }

        [Test]
        public void Cyan_NeverKillsItself_AndNeedsACardToDraw()
        {
            var st = Fight(SoulColor.Cyan);
            var soul = st.SoulOf(0);
            soul.Hp = 2;
            Refused(st, GameAction.SoulCyan(DrawSource.Deck), "HP ไม่พอ");
            Assert.AreEqual("HP ไม่พอ", GameEngine.SoulActionInfo(st, 0).Reason);
            soul.Hp = 3;
            Do(st, GameAction.SoulCyan(DrawSource.Deck));
            Assert.AreEqual(1, soul.Hp);
            Assert.IsNull(st.Winner);

            // with the item shop the main deck is the only pile to draw from: once it is empty there is nothing to draw
            st = Fight(SoulColor.Cyan);
            st.Players[0].Deck.Clear();
            st.Players[0].Bag.Add(new CardInstance(st.NextIid++, CardDatabase.Pie));   // what is in the bag is not drawn
            Assert.AreEqual(0, st.Players[0].ItemDeck.Count);
            Assert.AreEqual("ไม่มีการ์ดเหลือให้จั่ว", GameEngine.SoulActionInfo(st, 0).Reason, "the items are not drawn");
            Refused(st, GameAction.SoulCyan(DrawSource.Item), GameEngine.ItemNoDrawReason);

            // the item shop off: two piles
            st = Fight(SoulColor.Cyan, rules: new Rules { ItemShop = false });
            st.Players[0].ItemDeck.Clear();
            Refused(st, GameAction.SoulCyan(DrawSource.Item), "Item deck หมดแล้ว");
            Refused(st, GameAction.SoulCyan(DrawSource.None), "แหล่งจั่วไม่ถูกต้อง");
            Assert.IsTrue(GameEngine.SoulActionInfo(st, 0).CanUse, "the main deck is still there");
            st.Players[0].Deck.Clear();
            Refused(st, GameAction.SoulCyan(DrawSource.Deck), "เด็คหลักหมดแล้ว");
            Assert.AreEqual("ไม่มีการ์ดเหลือให้จั่ว", GameEngine.SoulActionInfo(st, 0).Reason);
            Assert.AreEqual(20, st.SoulOf(0).Hp, "no HP paid");
        }

        [Test]
        public void Cyan_ThatMayNotMove_OrHasNoEmptyCell_PaysAndDrawsAndStays()
        {
            var st = Fight(SoulColor.Cyan);
            var p0 = st.Players[0];
            var soul = st.SoulOf(0);
            soul.RootedUntil = st.TurnNumber;
            int hand = p0.Hand.Count;
            Do(st, GameAction.SoulCyan(DrawSource.Deck));
            Assert.AreEqual(18, soul.Hp); Assert.AreEqual(hand + 1, p0.Hand.Count);
            Assert.AreEqual((4, 2), (soul.Row, soul.Col));
            StringAssert.EndsWith("จั่วการ์ดจากเด็คหลัก (ถูกห้ามเคลื่อนที่ จึงไม่วาร์ป)", LastLog(st));
            CollectionAssert.AreEqual(new[] { GameEventType.HpPaid }, EventTypes(st));

            st = Fight(SoulColor.Cyan);
            soul = st.SoulOf(0);
            foreach (var r in GameEngine.OwnRows(0))
                for (int c = 0; c < GameState.Cols; c++) if (st.Board[r, c] == 0) Put(st, 0, r, c);
            Do(st, GameAction.SoulCyan(DrawSource.Deck));
            Assert.AreEqual((4, 2), (soul.Row, soul.Col));
            StringAssert.EndsWith("(ไม่มีช่องว่างให้วาร์ป)", LastLog(st));

            // one empty cell: that one
            st = Fight(SoulColor.Cyan);
            soul = st.SoulOf(0);
            foreach (var r in GameEngine.OwnRows(0))
                for (int c = 0; c < GameState.Cols; c++) if (st.Board[r, c] == 0 && (r, c) != (5, 4)) Put(st, 0, r, c);
            Do(st, GameAction.SoulCyan(DrawSource.Deck));
            Assert.AreEqual((5, 4), (soul.Row, soul.Col));
        }

        [Test]
        public void Cyan_JumpsOnlyToEmptyCellsOfItsOwnZone_AnyOfThem()
        {
            var seen = new HashSet<(int, int)>();
            for (uint seed = 1; seed <= 80; seed++)
            {
                var st = Fight(SoulColor.Cyan, seed: seed);
                var dog = Put(st, 0, 3, 3);
                var soul = st.SoulOf(0);
                Do(st, GameAction.SoulCyan(DrawSource.Deck));
                Assert.IsTrue(GameEngine.InOwnZone(0, soul.Row), "seed " + seed);
                Assert.AreNotEqual((4, 2), (soul.Row, soul.Col), "seed " + seed);
                Assert.AreNotEqual((3, 3), (soul.Row, soul.Col), "seed " + seed + ": the dog's cell is taken");
                Assert.AreEqual(dog.Uid, st.Board[3, 3]);
                seen.Add((soul.Row, soul.Col));
            }
            Assert.AreEqual(13, seen.Count, "15 cells less the Soul's own and the dog's: every one of them comes up in 80 games");

            // with the rule switched off the Soul's own cell is one of the choices
            bool stayed = false;
            for (uint seed = 1; seed <= 80 && !stayed; seed++)
            {
                var st = Fight(SoulColor.Cyan, rules: new Rules { CyanExcludeCurrent = false }, seed: seed);
                Do(st, GameAction.SoulCyan(DrawSource.Deck));
                stayed = (st.SoulOf(0).Row, st.SoulOf(0).Col) == (4, 2);
                if (stayed) StringAssert.EndsWith("แล้วสุ่มได้ช่องเดิม", LastLog(st));
            }
            Assert.IsTrue(stayed, "the Soul's own cell comes up when it is not left out");
        }

        // ---------- tribe ----------
        [Test]
        public void ATribeCard_IsUsedOnlyByTheSoulOfItsColour()
        {
            foreach (var mine in new[] { SoulColor.Red, SoulColor.Yellow })
            {
                var cards = CardDatabase.CreateDefault();
                cards[CardDatabase.AnnoyingDog].tribe = CardTribe.Yellow;
                cards[CardDatabase.JustActing].tribe = CardTribe.Yellow;
                cards[CardDatabase.BiggerAnnoyingDog].tribe = CardTribe.Yellow;
                cards[CardDatabase.DogBone].tribe = CardTribe.Yellow;
                var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Cards = cards, Souls = new[] { mine, SoulColor.Red } });
                var p0 = st.Players[0];
                p0.Hand.Insert(0, new CardInstance(900, CardDatabase.AnnoyingDog));
                p0.Hand.Insert(0, new CardInstance(901, CardDatabase.JustActing));
                p0.Bag.Insert(0, new CardInstance(902, CardDatabase.Pie));            // the bag; no tribe: for everyone
                p0.Bag.Insert(0, new CardInstance(903, CardDatabase.DogBone));        // the yellow Soul's only
                st.SoulOf(0).Hp = 15;   // something for the Dog Bone to heal
                p0.MaxD = 9; p0.D = 9; p0.Boss.Revealed = true;
                var summon = GameAction.Summon(900, 3, 0);
                var play = GameAction.Play(901, st.Players[1].SoulUid);
                var boss = GameAction.SummonBoss(3, 1);
                if (mine == SoulColor.Yellow)
                {
                    Do(st, summon); Do(st, play); Do(st, boss);
                }
                else
                {
                    const string reason = "การ์ดนี้ใช้ได้เฉพาะ Soul สีเหลือง";
                    Refused(st, summon, reason); Refused(st, play, reason); Refused(st, boss, reason);
                    Assert.AreEqual(reason, GameEngine.Announce(st, summon).Reason);
                    Assert.IsNull(st.Pending);
                    // an item of the bag: the same
                    Assert.AreEqual(reason, GameEngine.WhyCannotUseItem(st, 0, CardDatabase.DogBone));
                    Refused(st, GameAction.UseItem(903, st.SoulOf(0).Uid), reason);
                    Do(st, GameAction.UseItem(902));   // no tribe: for everyone
                    Assert.AreEqual(20, st.SoulOf(0).Hp);
                    continue;
                }
                Do(st, GameAction.UseItem(903, st.SoulOf(0).Uid));
                Assert.AreEqual(16, st.SoulOf(0).Hp);
            }
            Assert.IsTrue(SoulDefinition.Allows(CardTribe.None, SoulColor.Cyan));
            Assert.IsTrue(SoulDefinition.Allows(CardTribe.Cyan, SoulColor.Cyan));
            Assert.IsFalse(SoulDefinition.Allows(CardTribe.Cyan, SoulColor.Green));
            Assert.AreEqual(CardTribe.None, CardDatabase.CreateDefault()[CardDatabase.AnnoyingDog].tribe, "the starter cards belong to no Soul");
        }

        // ---------- the bot ----------
        /// <summary>What the bot does with its Soul this turn: its Soul action, or null when it ends the turn without one.</summary>
        private static GameAction BotSoulAction(GameState st)
        {
            var bot = new BotPlayer(1);
            for (int i = 0; i < 40; i++)
            {
                var a = bot.Step(st);
                if (a.Type == ActionType.SoulSkill) return a;
                if (a.Type == ActionType.EndTurn) return null;
                Do(st, a);
            }
            Assert.Fail("the bot never ended its turn");
            return null;
        }

        [Test]
        public void Bot_Yellow_StepsOutOfALineOfFire_OtherwiseShoots()
        {
            var st = Fight(SoulColor.Yellow);
            Put(st, 1, 2, 2);   // aims at the Soul on (4,2)
            var a = BotSoulAction(st);
            Assert.AreEqual(SoulMode.Walk, a.Mode);
            Assert.AreEqual((4, 1), (a.R, a.C), "sideways: the cells ahead and behind are in the same lane");
            Do(st, a);

            st = Fight(SoulColor.Yellow);
            a = BotSoulAction(st);
            Assert.AreEqual(SoulMode.Shoot, a.Mode, "safe, and the enemy Soul is ahead");
            Do(st, a);

            st = Fight(SoulColor.Yellow);
            st.Players[0].D = 0;
            Assert.IsNull(BotSoulAction(st), "no D, no skill");

            st = Fight(SoulColor.Yellow);
            st.Board[1, 2] = 0; st.SoulOf(1).Col = 0; st.Board[1, 0] = st.Players[1].SoulUid;
            Assert.IsNull(BotSoulAction(st), "safe and nothing ahead: it keeps its D");
        }

        [Test]
        public void Bot_Purple_PinsARedSoulItsUnitsCanHit_AndWalksOutOfALineOfFire()
        {
            // (a) our dog has the red enemy Soul ahead
            var st = Fight(SoulColor.Purple, SoulColor.Red);
            Put(st, 0, 3, 2);
            var a = BotSoulAction(st);
            Assert.IsNotNull(a);
            Assert.AreEqual(st.Players[1].SoulUid, a.DenyUid);
            Assert.IsFalse(a.HasWalk);
            Do(st, a);

            // not against a Soul that does not walk on its own
            st = Fight(SoulColor.Purple, SoulColor.Green);
            Put(st, 0, 3, 2);
            Assert.IsNull(BotSoulAction(st));

            // (b) in a line of fire: a safe cell along the row or column
            st = Fight(SoulColor.Purple, SoulColor.Red);
            Put(st, 1, 2, 2);
            a = BotSoulAction(st);
            Assert.IsTrue(a.HasWalk);
            Assert.AreEqual(0, a.DenyUid);
            Assert.AreEqual(4, a.R, "the row it is on: (3,2) and (5,2) stay in the lane");
            Do(st, a);

            // the card it gives up: one it could not use anyway, else a plain monster, else the cheapest
            st = Fight(SoulColor.Purple, SoulColor.Red);
            Put(st, 1, 2, 2);
            var p0 = st.Players[0];
            p0.Hand.Clear();
            p0.Hand.Add(new CardInstance(910, CardDatabase.JustActing));   // 2 D
            p0.Hand.Add(new CardInstance(911, CardDatabase.AnnoyingDog));  // 1 D
            p0.Hand.Add(new CardInstance(912, CardDatabase.Pie));          // free
            Assert.AreEqual(911, BotSoulAction(st).DiscardIid, "a monster without an effect goes first (CARDS.md part 7)");
            p0.Hand.RemoveAt(1);
            Assert.AreEqual(912, BotSoulAction(st).DiscardIid, "no plain monster: the cheapest");
            p0.Hand.Add(new CardInstance(913, CardDatabase.DogBone));      // nobody is wounded: no target
            Assert.AreEqual(913, new BotPlayer(1).Step(st).DiscardIid, "a card with no use comes first");

            // with one card left it walks no more, but still pins
            p0.Hand.RemoveRange(1, 2);
            Assert.IsNull(new BotPlayer(1).Step(st).Type == ActionType.SoulSkill ? "skill" : null);
            st = Fight(SoulColor.Purple, SoulColor.Red);
            Put(st, 0, 3, 2);
            st.Players[0].Hand.RemoveRange(1, st.Players[0].Hand.Count - 1);
            a = BotSoulAction(st);
            Assert.IsNotNull(a, "the pin is worth the last card");
            Assert.AreEqual(st.Players[1].SoulUid, a.DenyUid);
        }

        [Test]
        public void Bot_Green_RaisesTheShieldWhenItsSoulIsAimedAt()
        {
            var st = Fight(SoulColor.Green);
            Assert.IsNull(BotSoulAction(st), "nothing aims at it");
            st = Fight(SoulColor.Green);
            Put(st, 1, 2, 2);
            var a = BotSoulAction(st);
            Assert.IsNotNull(a);
            Do(st, a);
            Assert.AreEqual(2, st.SoulOf(0).Shield);
            st = Fight(SoulColor.Green);
            Put(st, 1, 2, 2);
            st.Players[0].D = 0;
            Assert.IsNull(BotSoulAction(st));
        }

        [Test]
        public void Bot_Cyan_DrawsWhenAimedAtOrShortOfCards_AndNeverBelow8Hp()
        {
            var st = Fight(SoulColor.Cyan);
            Assert.IsNull(BotSoulAction(st), "safe with a full hand");

            st = Fight(SoulColor.Cyan);
            Put(st, 1, 2, 2);
            var a = BotSoulAction(st);
            Assert.AreEqual(DrawSource.Deck, a.Source);
            Do(st, a);

            // the main deck empty: the items, while they are drawn into the hand (the item shop off)
            st = Fight(SoulColor.Cyan, rules: new Rules { ItemShop = false });
            st.Players[0].Hand.RemoveRange(2, st.Players[0].Hand.Count - 2);
            st.Players[0].Deck.Clear();
            a = BotSoulAction(st);
            Assert.AreEqual(DrawSource.Item, a.Source, "the main deck is empty");
            // with the item shop there is nothing to draw then
            st = Fight(SoulColor.Cyan);
            st.Players[0].Hand.RemoveRange(2, st.Players[0].Hand.Count - 2);
            st.Players[0].Deck.Clear();
            Assert.IsNull(BotSoulAction(st), "there is no item deck: items are bought");

            st = Fight(SoulColor.Cyan);
            Put(st, 1, 2, 2);
            st.SoulOf(0).Hp = 7;
            Assert.IsNull(BotSoulAction(st));
        }

        [Test]
        public void Bot_KeepsTheDItsSoulWillNeed_ThroughTheActPhase()
        {
            // green, aimed at, 1 D and a dog in hand: the D is for the shield
            var st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0, Souls = new[] { SoulColor.Red, SoulColor.Green } });
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck));
            var p1 = st.Players[1];
            p1.Hand.Clear();
            p1.Hand.Add(new CardInstance(900, CardDatabase.AnnoyingDog));
            Assert.AreEqual(1, p1.D);
            Assert.AreEqual(ActionType.Summon, new BotPlayer(1).Step(st).Type, "nothing aims at the Soul: the dog comes out");
            Put(st, 0, 3, 2);   // now something does
            Assert.AreEqual(ActionType.EndAct, new BotPlayer(1).Step(st).Type);
            // a red Soul needs no D
            st = GameEngine.CreateGame(new GameOptions { Seed = 1, FirstPlayer = 0 });
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck));
            st.Players[1].Hand.Clear();
            st.Players[1].Hand.Add(new CardInstance(900, CardDatabase.AnnoyingDog));
            Put(st, 0, 3, 2);
            Assert.AreEqual(ActionType.Summon, new BotPlayer(1).Step(st).Type);
        }

        // ---------- bot against bot ----------
        public const int GamesPerPair = 12;

        [Test]
        public void EveryPairOfColours_BotAgainstBot_HoldsAllInvariants()
        {
            var pairs = BotVsBotSimulation.RunColourPairs(GamesPerPair, BotVsBotTests.FirstSeed);
            TestContext.WriteLine(BotVsBotSimulation.ColourPairTable(pairs));
            int games = 0, noWinner = 0;
            foreach (var a in SoulDefinition.All)
                foreach (var b in SoulDefinition.All)
                {
                    var stats = pairs[(int)a.Color, (int)b.Color];
                    foreach (var line in stats.ErrorLines) TestContext.WriteLine(a.Id + " vs " + b.Id + ": " + line);
                    Assert.AreEqual(GamesPerPair, stats.Games, a.Id + " vs " + b.Id);
                    Assert.AreEqual(0, stats.ActionErrors, a.Id + " vs " + b.Id + ": the bot must never produce an action the engine rejects");
                    games += stats.Games; noWinner += stats.NoWinner;
                }
            Assert.AreEqual(25 * GamesPerPair, games);
            TestContext.WriteLine("games " + games + ", no winner at the turn limit " + noWinner);
        }

        [Test]
        public void EveryColour_IsUsedByTheBot()
        {
            foreach (var def in SoulDefinition.All)
            {
                int used = 0;
                for (uint seed = BotVsBotTests.FirstSeed; seed < BotVsBotTests.FirstSeed + 6; seed++)
                {
                    var st = BotVsBotSimulation.PlayGame(seed, souls: new[] { def.Color, def.Color });
                    string mark = def.Color == SoulColor.Red ? "Soul ของ " : def.Name + "ของ ";
                    used += st.Log.Count(l => l.Msg.StartsWith(mark) && (def.Color != SoulColor.Red || l.Msg.Contains(" เคลื่อนที่ ")));
                }
                TestContext.WriteLine(def.Id + ": " + used + " Soul actions in 6 games");
                Assert.Greater(used, 0, "the bot never used the skill of the " + def.Id + " Soul");
            }
        }

        [Test]
        public void TheOtherRules_PlayThroughAsWell()
        {
            var rules = new Rules { DiscardZone = DiscardZone.Killed, ShieldMode = ShieldMode.PerHit, CyanExcludeCurrent = false };
            var souls = new[] { SoulColor.Purple, SoulColor.Green, SoulColor.Cyan, SoulColor.Yellow };
            for (int i = 0; i < souls.Length; i++)
            {
                var stats = BotVsBotSimulation.Run(6, 2000, souls: new[] { souls[i], souls[(i + 1) % souls.Length] }, rules: rules);
                foreach (var line in stats.ErrorLines) TestContext.WriteLine(line);
                Assert.AreEqual(0, stats.ActionErrors);
                Assert.AreEqual(6, stats.Games);
            }
        }

        [Test]
        public void Invariants_CatchAUnitThatMovedWhileHeld_AndAStateLeftOver()
        {
            var st = Fight(SoulColor.Green);
            Do(st, GameAction.SoulGreen());
            var held = BotVsBotSimulation.HeldPositions(st);
            Assert.IsTrue(held.ContainsKey(st.Players[0].SoulUid));
            BotVsBotSimulation.CheckHeldPositions(st, held, GameAction.EndTurn());
            var soul = st.SoulOf(0);
            st.Board[4, 2] = 0; soul.Col = 3; st.Board[4, 3] = soul.Uid;
            Assert.Throws<InvariantViolation>(() => BotVsBotSimulation.CheckHeldPositions(st, held, GameAction.EndTurn()));

            st = Fight(SoulColor.Red);
            BotVsBotSimulation.CheckInvariants(st);
            st.SoulOf(1).RootedUntil = st.TurnNumber - 1;
            Assert.Throws<InvariantViolation>(() => BotVsBotSimulation.CheckInvariants(st), "a state from an earlier turn");
            st.SoulOf(1).RootedUntil = 0;
            st.SoulOf(0).Shield = 3; st.SoulOf(0).ShieldUntil = st.TurnNumber;
            Assert.Throws<InvariantViolation>(() => BotVsBotSimulation.CheckInvariants(st), "a shield above the block of its Soul");
            st.SoulOf(0).Shield = 0; st.SoulOf(0).ShieldUntil = 0;
            st.SoulOf(0).Hp = 0;
            Assert.Throws<InvariantViolation>(() => BotVsBotSimulation.CheckInvariants(st), "a Soul at 0 HP in a game that goes on");
        }
    }
}
