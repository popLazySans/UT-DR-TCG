// BotVsBotSimulation.cs — port of the headless loop in test.js. Shared by the
// EditMode tests and by the out-of-Unity console check, so both run the exact
// same code. Throws InvariantViolation on the first broken invariant.
// The invariants of the Soul colours (SOULS.md part 9) are checked here as well; RunColourPairs
// plays every pair of colours.
using System;
using System.Collections.Generic;
using UTCG.Core;

namespace UTCG.AI
{
    public sealed class InvariantViolation : Exception
    {
        public InvariantViolation(string msg) : base(msg) { }
    }

    public sealed class SimulationStats
    {
        public int Games;
        public int[] Wins = new int[2];
        public int NoWinner;
        public int ActionErrors;
        public int BossSummonedGames;
        public int BossKilledGames;
        public List<int> Turns = new List<int>();
        public List<string> ErrorLines = new List<string>();

        public int MinTurns { get { var t = Sorted(); return t.Count == 0 ? 0 : t[0]; } }
        public int MaxTurns { get { var t = Sorted(); return t.Count == 0 ? 0 : t[t.Count - 1]; } }
        public int MedianTurns { get { var t = Sorted(); return t.Count == 0 ? 0 : t[t.Count / 2]; } }
        public double AvgTurns { get { if (Turns.Count == 0) return 0; double sum = 0; foreach (var x in Turns) sum += x; return sum / Turns.Count; } }

        private List<int> Sorted() { var t = new List<int>(Turns); t.Sort(); return t; }

        /// <summary>Games no one had won when the turn limit was reached, in percent of the games played.</summary>
        public double NoWinnerPercent => Games == 0 ? 0 : 100.0 * NoWinner / Games;

        public override string ToString()
        {
            return "games=" + Games + " wins P0=" + Wins[0] + " P1=" + Wins[1] + " noWinner=" + NoWinner + " actionErrors=" + ActionErrors
                + "\nboss summoned in " + BossSummonedGames + " games, boss killed in " + BossKilledGames
                + "\nturns: min=" + MinTurns + " median=" + MedianTurns + " max=" + MaxTurns + " avg=" + AvgTurns.ToString("F1");
        }
    }

    public static class BotVsBotSimulation
    {
        public const int TurnLimit = 400;
        public const int StepLimit = 50000;

        /// <summary>checkInvariants() from test.js.</summary>
        public static void CheckInvariants(GameState st)
        {
            int count = 0;
            for (int r = 0; r < GameState.Rows; r++)
                for (int c = 0; c < GameState.Cols; c++)
                {
                    int x = st.Board[r, c];
                    if (x != 0)
                    {
                        count++;
                        if (!st.Units.ContainsKey(x)) throw new InvariantViolation("dangling uid on board");
                    }
                }
            if (count != st.Units.Count) throw new InvariantViolation("board/unit count mismatch");
            // Killed effects happen at the end of the action that killed: none waits between two actions
            if (st.KilledQueue.Count != 0) throw new InvariantViolation(st.KilledQueue.Count + " Killed effect(s) still waiting after the action");
            if (st.ActionDepth != 0 || st.KilledRunning) throw new InvariantViolation("an action did not finish (depth " + st.ActionDepth + ")");
            foreach (var u in st.Units.Values)
            {
                if (u.Hp < 0 || u.Hp > u.MaxHp) throw new InvariantViolation("hp out of range: " + u.Name + " " + u.Hp + "/" + u.MaxHp);
                if (st.Board[u.Row, u.Col] != u.Uid) throw new InvariantViolation("unit position mismatch");
                if (!st.Rules.AllowCrossing && !GameEngine.InOwnZone(u.Owner, u.Row)) throw new InvariantViolation("unit crossed into enemy zone");
                // a Soul at 0 HP was killed by damage, which ends the game: a skill never takes the last HP
                if (u.Kind == UnitKind.Soul && u.Hp <= 0 && st.Winner != 1 - u.Owner)
                    throw new InvariantViolation("the Soul of P" + u.Owner + " is at 0 HP and the game goes on");
                // a temporary state is over at the end of its turn: none is left from an earlier turn, none reaches past the next
                CheckUntil(st, u, u.RootedUntil, "rooted");
                CheckUntil(st, u, u.AnchoredUntil, "anchored");
                CheckUntil(st, u, u.ShieldUntil, "shield");
                CheckUntil(st, u, u.SilencedUntil, "silenced");
                int block = u.Kind == UnitKind.Soul ? SoulDefinition.Get(u.SoulColor).Block : 0;
                if (u.Shield < 0 || u.Shield > block) throw new InvariantViolation("shield " + u.Shield + " out of range on " + u);
                if ((u.Shield > 0) != (u.ShieldUntil > 0)) throw new InvariantViolation("shield " + u.Shield + " with until " + u.ShieldUntil + " on " + u);
            }
            foreach (var p in st.Players)
            {
                if (p.D < 0 || p.D > p.MaxD) throw new InvariantViolation("D out of range");
                // the cap of a player is the rule's and what cards gave them on top (Gain Max D: Education)
                int cap = GameEngine.MaxDCapOf(st, p.Idx);
                if (cap > 0 && p.MaxD > cap) throw new InvariantViolation("max D " + p.MaxD + " above the cap of " + cap);
                if (p.GoldPerKillBonus < 0 || p.MaxDBonus < 0 || p.BuyBonus < 0) throw new InvariantViolation("a bonus below 0 for P" + p.Idx);
                // a token is on the board or nowhere: no deck, no hand, no trap zone; the Killed zone only with Rules.TokensToKilled
                foreach (var c in p.Deck) if (st.Cards[c.Cid].token) throw new InvariantViolation("a token in the deck of P" + p.Idx + ": " + c);
                foreach (var c in p.Hand) if (st.Cards[c.Cid].token) throw new InvariantViolation("a token in the hand of P" + p.Idx + ": " + c);
                foreach (var c in p.Actived) if (st.Cards[c.Cid].token) throw new InvariantViolation("a token in the Actived zone of P" + p.Idx + ": " + c);
                int killedNonBoss = 0;
                foreach (var k in p.Killed)
                {
                    bool token = st.Cards[k.Cid].token;
                    if (token && !st.Rules.TokensToKilled) throw new InvariantViolation("a token in the Killed zone of P" + p.Idx + ": " + k);
                    if (st.Cards[k.Cid].cardType != CardType.Boss && !token) killedNonBoss++;
                }
                int monstersOnBoard = 0;
                foreach (var u in st.Units.Values) if (u.Owner == p.Idx && u.Kind == UnitKind.Monster && !u.Token) monstersOnBoard++;
                // with the shop no deck brings items: the items bought (in the bag, used, dropped) are not counted
                bool shop = st.Rules.ItemShop;
                int actived = 0;
                foreach (var a in p.Actived) if (!shop || st.Cards[a.Cid].cardType != CardType.Item) actived++;
                // a card that is announced and not yet resolved is in none of the zones
                var pendingType = st.Pending != null && st.Pending.Player == p.Idx ? st.Cards[st.Pending.Inst.Cid].cardType : CardType.None;
                int pending = pendingType != CardType.None && pendingType != CardType.Boss && !(shop && pendingType == CardType.Item) ? 1 : 0;
                // a trap that was put down lies in none of the other zones until it takes effect
                int total = p.Deck.Count + p.ItemDeck.Count + p.Hand.Count + actived + p.Traps.Count + killedNonBoss + monstersOnBoard + pending;
                int expected = st.Decks.MainCount + (shop ? 0 : st.Decks.ItemCount + p.ItemsGained);
                if (total != expected) throw new InvariantViolation("card conservation broken for P" + p.Idx + ": " + total);
                if (shop)
                {
                    if (p.ItemDeck.Count > 0) throw new InvariantViolation("an item deck with the shop");
                    if (p.Gold < 0) throw new InvariantViolation("G below 0 for P" + p.Idx + ": " + p.Gold);
                    if (p.Bag.Count > st.Rules.BagSize) throw new InvariantViolation("bag of P" + p.Idx + " holds " + p.Bag.Count + ", more than " + st.Rules.BagSize);
                    foreach (var b in p.Bag) if (st.Cards[b.Cid].cardType != CardType.Item) throw new InvariantViolation("no item in the bag: " + b);
                }
                else if (p.Gold != 0 || p.Bag.Count > 0) throw new InvariantViolation("G or a bag without the shop");
            }
            if (st.Rules.ItemShop)
            {
                // the places a card added (Add Shop Item: Spider shop) come after the stocked ones, past the size of the shop
                int stocked = st.Shop.Count - st.ShopAdded;
                if (st.ShopAdded < 0 || stocked < 0 || stocked > st.Rules.ShopSize) throw new InvariantViolation("the shop sells " + stocked + " stocked item(s) and " + st.ShopAdded + " added, of " + st.Rules.ShopSize);
                for (int i = 1; i < stocked; i++)
                    if (st.Shop[i].Price < st.Shop[i - 1].Price) throw new InvariantViolation("the shop is not cheapest first at slot " + i);

                foreach (var sl in st.Shop)
                    if (sl.SoldTo < -1 || sl.SoldTo > 1) throw new InvariantViolation("a shop slot sold to nobody known: " + sl);
            }
        }

        private static void CheckUntil(GameState st, Unit u, int until, string status)
        {
            if (until == 0) return;
            if (until < st.TurnNumber) throw new InvariantViolation(status + " until turn " + until + " still on " + u + " in turn " + st.TurnNumber);
            if (until > st.TurnNumber + 1) throw new InvariantViolation(status + " until turn " + until + " on " + u + " reaches past the next turn (" + st.TurnNumber + ")");
        }

        /// <summary>Where every unit that may not change position stands, taken before an action.</summary>
        public static Dictionary<int, (int r, int c)> HeldPositions(GameState st)
        {
            var held = new Dictionary<int, (int r, int c)>();
            foreach (var u in st.Units.Values)
                if (!GameEngine.CanChangePosition(st, u.Uid)) held[u.Uid] = (u.Row, u.Col);
            return held;
        }

        /// <summary>After the action: none of those units has left its cell.</summary>
        public static void CheckHeldPositions(GameState st, Dictionary<int, (int r, int c)> held, GameAction a)
        {
            foreach (var kv in held)
            {
                var u = st.GetUnit(kv.Key);
                if (u == null) continue;   // killed
                if (u.Row != kv.Value.r || u.Col != kv.Value.c)
                    throw new InvariantViolation(u + " was moved from " + GameEngine.CellName(kv.Value.r, kv.Value.c) + " by " + a + " while it could not change position");
            }
        }

        /// <summary>Plays one bot-vs-bot game to the end (or the turn limit), checking invariants after every action.</summary>
        /// <param name="cards">null = the starter set written in code; pass CardLibrary.CreateDatabase() to play with the card assets</param>
        /// <param name="souls">the Soul colour of each player; null = red against red</param>
        /// <param name="decks">null = the mock deck; DeckList.CreateTest1() = the test deck of set 1</param>
        /// <param name="before">called with the state and the bot's action before it is applied</param>
        /// <param name="after">called after it, with its result, while the events of the action are still there</param>
        public static GameState PlayGame(uint seed, SimulationStats stats = null, uint botSeed = 0, string[] names = null, CardDatabase cards = null,
            SoulColor[] souls = null, Rules rules = null, DeckList decks = null,
            System.Action<GameState, GameAction> before = null, System.Action<GameState, GameAction, ActionResult> after = null)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = seed, Names = names ?? new[] { "P0", "P1" }, Cards = cards, Souls = souls, Rules = rules, Decks = decks });
            var bot = new BotPlayer(botSeed == 0 ? seed : botSeed);
            int steps = 0;
            while (!st.Winner.HasValue && st.TurnNumber < TurnLimit)
            {
                var a = bot.Step(st);
                if (a == null) throw new InvariantViolation("bot returned no action: phase=" + st.Phase + " turn=" + st.TurnNumber);
                var held = HeldPositions(st);
                before?.Invoke(st, a);
                var res = GameEngine.Apply(st, a);
                CheckHeldPositions(st, held, a);
                after?.Invoke(st, a, res);
                if (!res.Ok)
                {
                    if (stats != null)
                    {
                        stats.ActionErrors++;
                        stats.ErrorLines.Add("seed " + seed + " T" + st.TurnNumber + " " + st.Phase + ": " + a + " failed: " + res.Reason);
                    }
                    GameEngine.Apply(st, BotPlayer.FallbackAction(st));
                }
                CheckInvariants(st);
                st.Events.Clear();
                if (++steps > StepLimit) throw new InvariantViolation("too many steps (loop?)");
            }
            if (stats != null)
            {
                stats.Games++;
                if (st.Winner.HasValue) stats.Wins[st.Winner.Value]++; else stats.NoWinner++;
                stats.Turns.Add(st.TurnNumber);
                bool summoned = false, killed = false;
                foreach (var p in st.Players) { summoned |= p.Boss.Summoned; killed |= p.Boss.Dead; }
                if (summoned) stats.BossSummonedGames++;
                if (killed) stats.BossKilledGames++;
            }
            return st;
        }

        /// <summary>Runs N games with seeds firstSeed .. firstSeed+N-1 (test.js uses 1000+g).</summary>
        public static SimulationStats Run(int games, uint firstSeed = 1000, CardDatabase cards = null, SoulColor[] souls = null, Rules rules = null, DeckList decks = null)
        {
            var stats = new SimulationStats();
            for (int g = 0; g < games; g++) PlayGame(firstSeed + (uint)g, stats, cards: cards, souls: souls, rules: rules, decks: decks);
            return stats;
        }

        /// <summary>
        /// Every pair of Soul colours, bot against bot: result[a, b] is the Soul of colour a as
        /// player 0 against colour b as player 1, gamesPerPair games each on the same seeds.
        /// </summary>
        public static SimulationStats[,] RunColourPairs(int gamesPerPair, uint firstSeed = 1000, CardDatabase cards = null, Rules rules = null)
        {
            var result = new SimulationStats[SoulDefinition.Count, SoulDefinition.Count];
            foreach (var a in SoulDefinition.All)
                foreach (var b in SoulDefinition.All)
                    result[(int)a.Color, (int)b.Color] = Run(gamesPerPair, firstSeed, cards, new[] { a.Color, b.Color }, rules);
            return result;
        }

        /// <summary>The table of RunColourPairs as text: one row per Soul of player 0, "wins of P0 - wins of P1 - games no one won".</summary>
        public static string ColourPairTable(SimulationStats[,] pairs)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("P0 \\ P1");
            foreach (var b in SoulDefinition.All) sb.Append(" | ").Append(b.Id);
            sb.Append(" | avg turns\n");
            foreach (var a in SoulDefinition.All)
            {
                sb.Append(a.Id);
                double turns = 0; int games = 0;
                foreach (var b in SoulDefinition.All)
                {
                    var st = pairs[(int)a.Color, (int)b.Color];
                    sb.Append(" | ").Append(st.Wins[0]).Append('-').Append(st.Wins[1]).Append('-').Append(st.NoWinner);
                    foreach (var t in st.Turns) turns += t;
                    games += st.Games;
                }
                sb.Append(" | ").Append(games == 0 ? "0" : (turns / games).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)).Append("\n");
            }
            return sb.ToString();
        }
    }
}
