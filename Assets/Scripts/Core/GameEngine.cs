// GameEngine.cs — port of engine.js, function by function.
// Pure game logic: no UnityEngine, no timers. State in, action in, result out.
// Every player/bot move goes through Apply(state, action). A card can also be used in
// two steps, Announce and then Resolve, by a UI that shows the card before its effect.
// The keywords of the cards (CardKeyword.cs) are applied here: search for "keywords" below.
// What the Effects list of a card does (CardEffect.cs) is in GameEngine.Effects.cs.
// Items (Rules.ItemShop): search for "item shop" below. G for each enemy monster killed, a shop
// with every Field card (Buy), a bag the items wait in (DropItem throws one away); an item of the
// bag is used (UseItem) one a turn in the Act phase, and the turn then has no Fight phase.
using System;
using System.Collections.Generic;

namespace UTCG.Core
{
    public sealed class GameOptions
    {
        /// <summary>null = random seed (like the JS prototype).</summary>
        public uint? Seed;
        /// <summary>Default: { "Player", "Bot" }.</summary>
        public string[] Names;
        /// <summary>null = Rules.Default.</summary>
        public Rules Rules;
        /// <summary>null = decided by the seeded RNG.</summary>
        public int? FirstPlayer;
        /// <summary>
        /// The cards to play with. The Game scene passes the card assets (CardLibrary.CreateDatabase());
        /// null = the starter set written in code (CardDatabase.CreateDefault), which is what the engine tests use.
        /// </summary>
        public CardDatabase Cards;
        /// <summary>null = DeckList.CreateDefault().</summary>
        public DeckList Decks;
        /// <summary>
        /// A deck of its own per player: PlayerDecks[p] when it is there and not null, otherwise Decks.
        /// Player p brings the main deck, item deck, boss and FieldFor(p) of the deck it plays with.
        /// The Game scene gives the player the deck chosen in the deck builder this way.
        /// </summary>
        public DeckList[] PlayerDecks;
        /// <summary>
        /// The Soul colour of each player: Souls[p] when it is there, otherwise red.
        /// null = red for both, the game as it was before Souls had colours.
        /// </summary>
        public SoulColor[] Souls;
    }

    public struct BossProgressInfo
    {
        public int Have;
        public int Need;
        public bool Met;
        public string Text;
    }

    /// <summary>What GameEngine.SoulActionInfo answers: may the Soul of a player act now, and if not, why.</summary>
    public struct SoulActionStatus
    {
        public SoulColor Color;
        public bool CanUse;
        /// <summary>null when CanUse.</summary>
        public string Reason;
        /// <summary>"ฟรี", "1 D", "ทิ้ง 1 ใบ", "2 HP".</summary>
        public string CostText;
    }

    public static partial class GameEngine
    {
        public const int Rows = GameState.Rows;
        public const int Cols = GameState.Cols;

        /// <summary>
        /// How far a unit moves, in cells in any direction (1 = the 3x3 block around it). The same
        /// for every monster, the boss and the Soul; a card that moves differently has to say so
        /// through an effect, there is no per-card move stat.
        /// </summary>
        public const int MoveRange = 1;

        // ---------- small helpers ----------
        public static int Cheb(int r1, int c1, int r2, int c2) => Math.Max(Math.Abs(r1 - r2), Math.Abs(c1 - c2));
        public static bool InBounds(int r, int c) => r >= 0 && r < Rows && c >= 0 && c < Cols;
        /// <summary>Row direction "in front of" a unit of player p.</summary>
        public static int Forward(int p) => p == 0 ? -1 : 1;
        public static bool InOwnZone(int p, int r) => p == 0 ? r >= 3 : r <= 2;
        public static int[] OwnRows(int p) => p == 0 ? new[] { 3, 4, 5 } : new[] { 0, 1, 2 };
        public static string CellName(int r, int c) => "ABCDE".Substring(c, 1) + (r + 1);

        private static ActionResult Ok() => ActionResult.Success();
        private static ActionResult Fail(string reason) => ActionResult.Fail(reason);

        private static void Shuffle<T>(List<T> arr, Mulberry32 rnd)
        {
            for (int i = arr.Count - 1; i > 0; i--)
            {
                int j = rnd.NextInt(i + 1);
                var t = arr[i]; arr[i] = arr[j]; arr[j] = t;
            }
        }

        private static void Log(GameState s, string msg, LogKind kind = LogKind.None, int player = -1)
        {
            s.Log.Add(new LogEntry { Turn = s.TurnNumber, Player = player >= 0 ? player : s.Current, Msg = msg, Kind = kind });
        }

        private static void Emit(GameState s, GameEvent ev) { s.Events.Add(ev); }
        private static PlayerState Cur(GameState s) => s.Players[s.Current];

        public static List<Unit> UnitsOf(GameState s, int p)
        {
            var list = new List<Unit>();
            foreach (var u in s.Units.Values) if (u.Owner == p) list.Add(u);
            return list;
        }

        public static int FieldBonus(GameState s)
        {
            if (s.FieldCard == null) return 0;
            return s.Cards[s.FieldCard.Cid].bonusDamage;
        }

        /// <summary>
        /// The damage a unit takes from the current Field card as it comes onto the board: the
        /// Enter Damage of that card and, as with any damage, its Bonus Damage. 0 when the current
        /// field deals none. For the bot and the hints; the engine deals it in FieldOnEnter.
        /// </summary>
        public static int FieldEnterDamage(GameState s)
        {
            if (s.FieldCard == null) return 0;
            int enter = s.Cards[s.FieldCard.Cid].enterDamage;
            return enter > 0 ? Math.Max(0, enter + FieldBonus(s)) : 0;
        }

        /// <summary>
        /// The most HP the Show off of a card can give its unit as it is summoned: every Buff of
        /// its Show Off entries, and of a Choose one the entry with the most HP. What a unit can
        /// have on top of the HP of its card by the time the current Field card hits it.
        /// </summary>
        public static int ShowOffHp(CardDefinition card)
        {
            if (card == null || !card.IsUnitCard || card.effects == null) return 0;
            int hp = 0;
            foreach (var e in card.effects)
            {
                if (e == null || e.kind != CardEffectKind.ShowOff || e.does == null) continue;
                int best = 0;
                foreach (var d in e.does)
                {
                    if (d == null || d.kind != EffectDoKind.Buff) continue;
                    if (e.IsChoice) best = Math.Max(best, d.hp); else best += Math.Max(0, d.hp);
                }
                hp += best;
            }
            return hp;
        }

        /// <summary>
        /// Would a unit of this card be destroyed by the current Field card the moment it is
        /// summoned, whatever its player picks for its Show off?
        /// </summary>
        /// <param name="cid">Card ID</param>
        public static bool DiesEntering(GameState s, float cid)
        {
            int damage = FieldEnterDamage(s);
            if (damage <= 0) return false;
            var card = s.Cards[cid];
            return card.IsUnitCard && card.hp + ShowOffHp(card) <= damage;
        }

        private static List<CardInstance> MakeInstances(GameState s, List<DeckEntry> list)
        {
            var result = new List<CardInstance>();
            foreach (var e in list)
                for (int i = 0; i < e.count; i++) result.Add(new CardInstance(s.NextIid++, e.cid));
            return result;
        }

        private static Unit MakeUnit(GameState s, int owner, UnitKind kind, CardDefinition card, CardInstance inst, int r, int c)
        {
            int uid = s.NextUid++;
            var u = new Unit { Uid = uid, Owner = owner, Kind = kind, Row = r, Col = c, SummonedTurn = s.TurnNumber, Acted = false, SkillUsed = false };
            if (kind == UnitKind.Soul)
            {
                u.Cid = 0; u.Iid = 0; u.Name = "Soul"; u.Atk = 0;
                u.Hp = s.Rules.SoulHp; u.MaxHp = s.Rules.SoulHp; u.SoulColor = s.Players[owner].Soul;
            }
            else
            {
                u.Cid = card.cardId; u.Iid = inst.Iid; u.Name = card.cardName;
                u.Atk = card.atk; u.Hp = card.hp; u.MaxHp = card.hp;
                u.Keywords = card.Keywords;
            }
            s.Units[uid] = u;
            s.Board[r, c] = uid;
            return u;
        }

        private static void RemoveUnit(GameState s, int uid)
        {
            var u = s.GetUnit(uid); if (u == null) return;
            s.Board[u.Row, u.Col] = 0;
            s.Units.Remove(uid);
        }

        private static uint RandomSeed()
        {
            unchecked
            {
                return (uint)(DateTime.UtcNow.Ticks ^ Environment.TickCount ^ Guid.NewGuid().GetHashCode());
            }
        }

        // ---------- setup ----------
        public static GameState CreateGame(GameOptions opts = null)
        {
            opts = opts ?? new GameOptions();
            uint seed = opts.Seed ?? RandomSeed();
            var rnd = new Mulberry32(seed);
            var s = new GameState
            {
                Seed = seed,
                Rules = (opts.Rules ?? Rules.Default).Clone(),
                Cards = opts.Cards ?? CardDatabase.CreateDefault(),
                Decks = opts.Decks ?? DeckList.CreateDefault(),
                Rng = rnd,
                ShopRng = new Mulberry32(seed ^ 0x5EED5409u),   // a stream of its own: the shop takes no number from Rng
            };
            var names = opts.Names ?? new[] { "Player", "Bot" };
            var fieldAll = new List<CardInstance>();
            for (int p = 0; p < 2; p++)
            {
                var deck = opts.PlayerDecks != null && p < opts.PlayerDecks.Length && opts.PlayerDecks[p] != null ? opts.PlayerDecks[p] : s.Decks;
                var pl = new PlayerState { Idx = p, Name = names[p] };
                if (opts.Souls != null && p < opts.Souls.Length && SoulDefinition.IsValid(opts.Souls[p])) pl.Soul = opts.Souls[p];
                deck = deck.ForSoul(pl.Soul);   // the starter deck of set 1: the heart cards of this Soul in place of some Just Acting
                s.PlayerDecks[p] = deck;
                pl.Deck = MakeInstances(s, deck.main); Shuffle(pl.Deck, rnd);
                // with the shop no deck brings items: the item deck stays empty and the bag starts empty.
                // The items of the deck list are still shuffled, and then left out of the game, so that
                // a seed draws the same numbers and deals the same game under both rules.
                var items = MakeInstances(s, deck.item); Shuffle(items, rnd);
                if (!s.Rules.ItemShop) pl.ItemDeck = items;
                pl.Gold = s.Rules.ItemShop ? s.Rules.StartGold : 0;
                pl.MaxD = 0; pl.D = 0;
                pl.Boss = new BossState { Inst = new CardInstance(s.NextIid++, deck.boss), Revealed = false, Summoned = false, Dead = false };
                pl.SoulUid = 0;
                s.Players[p] = pl;
                foreach (var cid in deck.FieldFor(p)) fieldAll.Add(new CardInstance(s.NextIid++, cid));
            }
            Shuffle(fieldAll, rnd);
            s.FieldDeck = fieldAll;
            s.FieldCard = s.FieldDeck[0]; s.FieldDeck.RemoveAt(0);
            int[][] soulPos = { new[] { 4, 2 }, new[] { 1, 2 } };
            for (int p = 0; p < 2; p++)
            {
                var u = MakeUnit(s, p, UnitKind.Soul, null, null, soulPos[p][0], soulPos[p][1]);
                s.Players[p].SoulUid = u.Uid;
            }
            foreach (var pl in s.Players)
            {
                for (int i = 0; i < s.Rules.StartHand; i++) if (pl.Deck.Count > 0) { pl.Hand.Add(pl.Deck[0]); pl.Deck.RemoveAt(0); }
                for (int i = 0; i < s.Rules.StartItems; i++) if (pl.ItemDeck.Count > 0) { pl.Hand.Add(pl.ItemDeck[0]); pl.ItemDeck.RemoveAt(0); }
            }
            s.FirstPlayer = (opts.FirstPlayer == 0 || opts.FirstPlayer == 1) ? opts.FirstPlayer.Value : (rnd.NextDouble() < 0.5 ? 0 : 1);
            s.Current = s.FirstPlayer;
            Log(s, "เริ่มเกม · Field เริ่มต้น: " + s.Cards[s.FieldCard.Cid].cardName, LogKind.Field);
            if (s.Rules.ItemShop) StockShop(s, emit: false);   // the first shop comes with the first Field card
            Log(s, "สุ่มได้ " + names[s.FirstPlayer] + " เล่นก่อน", LogKind.Turn);
            BeginTurn(s);
            return s;
        }

        // ---------- turn flow ----------
        private static void BeginTurn(GameState s)
        {
            s.TurnNumber++;
            var p = Cur(s);
            if (s.TurnNumber > 1 && s.Current == s.FirstPlayer && s.Rules.RotateFieldEachRound) RotateField(s);
            p.MaxD++;
            int cap = MaxDCapOf(s, p.Idx);
            if (cap > 0 && p.MaxD > cap) p.MaxD = cap;
            p.D = p.MaxD;
            foreach (var u in UnitsOf(s, p.Idx)) { u.Acted = false; u.SkillUsed = false; }
            s.Phase = s.TurnNumber == 1 ? Phase.Act : Phase.Draw;
            Log(s, "เทิร์น " + s.TurnNumber + " (รอบ " + s.Round + ") · " + p.Name + " · D " + p.D + "/" + p.MaxD, LogKind.Turn);
            if (s.TurnNumber == 1) Log(s, p.Name + " เล่นก่อน: เทิร์นแรกไม่จั่วการ์ดและไม่มี Fight phase");
            s.TrapFired = false;      // the start of a turn is an event of its own (keywords: Trap)
            FieldOnTurnStart(s, p);   // the field lies there before either player's card does anything
            SpringTraps(s, 1 - p.Idx, TrapCondition.TurnStart, p.SoulUid);   // the first thing a card does in the turn
        }

        /// <summary>
        /// The most max D player p can have: Rules.MaxDCap, and what cards have given them on top
        /// (Effect Kind Gain Max D, with Rules.MaxDGainBreaksCap). 0 = no cap.
        /// </summary>
        public static int MaxDCapOf(GameState s, int p)
        {
            if (s.Rules.MaxDCap <= 0) return 0;
            return s.Rules.MaxDCap + (s.Rules.MaxDGainBreaksCap ? s.Players[p].MaxDBonus : 0);
        }

        private static void RotateField(GameState s)
        {
            if (s.FieldDeck.Count == 0) return;
            s.FieldDeck.Add(s.FieldCard);
            s.FieldCard = s.FieldDeck[0]; s.FieldDeck.RemoveAt(0);
            Log(s, "Field เปลี่ยนเป็น " + s.Cards[s.FieldCard.Cid].cardName, LogKind.Field);
            Emit(s, new GameEvent { Type = GameEventType.Field });
            if (s.Rules.ItemShop) StockShop(s);   // a new shop comes with every Field card
        }

        /// <summary>Why there is no item deck to draw from while items come from the shop (Rules.ItemShop).</summary>
        public const string ItemNoDrawReason = "ไม่มีไอเทมเด็ค: ไอเทมซื้อจากร้านค้า";

        /// <summary>
        /// Is there a card player p could draw? The main deck, and with the prototype's item rule the
        /// item deck as well; with the shop (Rules.ItemShop) there is no item deck to draw from.
        /// </summary>
        public static bool HasCardToDraw(GameState s, int p)
        {
            var pl = s.Players[p];
            return pl.Deck.Count > 0 || (!s.Rules.ItemShop && pl.ItemDeck.Count > 0);
        }

        public static ActionResult Draw(GameState s, DrawSource source)
        {
            if (s.Phase != Phase.Draw) return Fail("ไม่ได้อยู่ใน Draw phase");
            var p = Cur(s);
            if (source == DrawSource.Deck)
            {
                if (p.Deck.Count == 0) return Fail("เด็คหลักหมดแล้ว");
                p.Hand.Add(p.Deck[0]); p.Deck.RemoveAt(0);
                Log(s, p.Name + " จั่วการ์ดจากเด็คหลัก", LogKind.Draw);
            }
            else if (source == DrawSource.Item)
            {
                if (s.Rules.ItemShop) return Fail(ItemNoDrawReason);
                if (p.ItemDeck.Count == 0) return Fail("Item deck หมดแล้ว");
                p.Hand.Add(p.ItemDeck[0]); p.ItemDeck.RemoveAt(0);
                Log(s, p.Name + " จั่วไอเทม", LogKind.Draw);
            }
            else if (source == DrawSource.None)
            {
                if (HasCardToDraw(s, p.Idx)) return Fail("ยังมีการ์ดให้จั่ว");
                Log(s, p.Name + " ไม่มีการ์ดเหลือให้จั่ว", LogKind.Draw);
            }
            else return Fail("แหล่งจั่วไม่ถูกต้อง");
            s.Phase = Phase.Act;
            return Ok();
        }

        /// <summary>Has player p used an item from the item menu in the turn that is going on? Then there is no Fight phase for them.</summary>
        public static bool UsedItemThisTurn(GameState s, int p) => s.Current == p && s.TurnNumber > 0 && s.Players[p].ItemTurn == s.TurnNumber;

        /// <summary>
        /// Does the turn that is going on have a Fight phase? Not the first turn of the game, and not
        /// the turn in which its player used an item from the item menu: ending the Act phase ends the turn then.
        /// </summary>
        public static bool HasFightPhase(GameState s) => s.TurnNumber != 1 && !UsedItemThisTurn(s, s.Current);

        public static ActionResult EndAct(GameState s)
        {
            if (s.Phase != Phase.Act) return Fail("ไม่ได้อยู่ใน Act phase");
            if (!HasFightPhase(s)) return EndTurn(s);   // the first turn, or an item was used
            s.Phase = Phase.Fight;
            Log(s, Cur(s).Name + " เข้าสู่ Fight phase", LogKind.Phase);
            return Ok();
        }

        public static ActionResult EndTurn(GameState s)
        {
            s.ActionDepth++;
            try { return EndTurnNow(s); }
            finally { EndAction(s); }
        }

        private static ActionResult EndTurnNow(GameState s)
        {
            if (s.Winner.HasValue) return Fail("เกมจบแล้ว");
            if (s.Phase != Phase.Fight && s.Phase != Phase.Act) return Fail("จบเทิร์นตอนนี้ไม่ได้");
            Log(s, Cur(s).Name + " จบเทิร์น", LogKind.Phase);
            ExpireStatuses(s);   // before the player changes: "until the end of this turn" ends here
            s.Current = 1 - s.Current;
            if (s.Current == s.FirstPlayer) s.Round++;
            BeginTurn(s);
            return Ok();
        }

        // ---------- act phase ----------
        public static bool CanPlace(GameState s, int p, int r, int c)
        {
            return InBounds(r, c) && InOwnZone(p, r) && s.Board[r, c] == 0;
        }

        public static List<(int r, int c)> PlaceCells(GameState s, int p)
        {
            var result = new List<(int r, int c)>();
            foreach (var r in OwnRows(p))
                for (int c = 0; c < Cols; c++) if (s.Board[r, c] == 0) result.Add((r, c));
            return result;
        }

        public static BossProgressInfo BossProgress(GameState s, int p)
        {
            var pl = s.Players[p];
            var card = s.Cards[pl.Boss.Inst.Cid];
            if (card.requirementKind == RequirementKind.SummonCount && card.requirementCard != null)
            {
                int have = pl.SummonCountOf(card.requirementCard.cardId);
                int need = card.requirementCount;
                return new BossProgressInfo
                {
                    Have = have, Need = need, Met = have >= need,
                    Text = "อัญเชิญ " + card.requirementCard.cardName + " " + Math.Min(have, need) + "/" + need,
                };
            }
            if (card.requirementKind == RequirementKind.DamageOrHealCount)
            {
                int have = s.HpChangeCount, need = card.requirementCount;
                return new BossProgressInfo
                {
                    Have = have, Need = need, Met = have >= need,
                    Text = "ยูนิตเสียหายหรือฟื้นฟู " + Math.Min(have, need) + "/" + need + " ครั้ง",
                };
            }
            return new BossProgressInfo { Have = 0, Need = 1, Met = false, Text = "?" };
        }

        /// <summary>
        /// A unit has just lost HP to damage or got HP back: counted for the bosses that wait for it
        /// (Requirement Kind Damage Or Heal Count), which are turned face up at once when that was the last one.
        /// </summary>
        private static void NoteHpChange(GameState s)
        {
            s.HpChangeCount++;
            if (!s.Winner.HasValue) CheckBossReveal(s);
        }

        /// <summary>A unit has just got HP back (its HP really went up): counted as a heal (GameState.HealCount) and as an HP change.</summary>
        private static void NoteHeal(GameState s)
        {
            s.HealCount++;
            NoteHpChange(s);
        }

        private static void CheckBossReveal(GameState s)
        {
            foreach (var pl in s.Players)
            {
                if (!pl.Boss.Revealed && BossProgress(s, pl.Idx).Met)
                {
                    pl.Boss.Revealed = true;
                    Log(s, "เงื่อนไขสำเร็จ! Boss ของ " + pl.Name + " ถูกหงายขึ้น: " + s.Cards[pl.Boss.Inst.Cid].cardName, LogKind.Boss, pl.Idx);
                    Emit(s, new GameEvent { Type = GameEventType.BossReveal, Player = pl.Idx });
                }
            }
        }

        // ---------- cards: announced, then resolved ----------
        // Using a card takes two steps. Announce checks the action, takes the card out of the
        // hand (the boss out of its zone) and pays its cost: the card lies on the table as
        // GameState.Pending. Resolve makes it happen: the unit appears, the effect is applied.
        // Apply does both in one go. A UI that shows the card before its effect calls the two
        // itself and waits in between; until Resolve no other action is accepted.

        /// <summary>Why nothing else is accepted while a card is pending.</summary>
        public const string PendingReason = "การ์ดที่เพิ่งใช้ยังไม่เกิดผล";

        /// <summary>Does the action use a card (summon, boss summon, play, an item from the item menu)?</summary>
        public static bool UsesCard(GameAction a)
        {
            return a != null && (a.Type == ActionType.Summon || a.Type == ActionType.SummonBoss || a.IsUse);
        }

        /// <summary>First half of a summon, a boss summon, a play or an item from the item menu. On success the card is GameState.Pending.</summary>
        public static ActionResult Announce(GameState s, GameAction a)
        {
            if (!UsesCard(a)) return Fail("action นี้ไม่ได้ใช้การ์ด");
            if (s.Winner.HasValue) return Fail("เกมจบแล้ว");
            if (s.Pending != null) return Fail(PendingReason);
            switch (a.Type)
            {
                case ActionType.Summon: return AnnounceSummon(s, a);
                case ActionType.SummonBoss: return AnnounceBoss(s, a);
                case ActionType.UseItem: return AnnounceItem(s, a);
                default: return AnnouncePlay(s, a);
            }
        }

        /// <summary>Second half: the pending card takes effect. The result is the one Apply gives for the whole action.</summary>
        public static ActionResult Resolve(GameState s)
        {
            var pc = s.Pending;
            if (pc == null) return Fail("ไม่มีการ์ดที่รอเกิดผล");
            s.Pending = null;
            s.TrapFired = false;   // a card that is used or summoned is one event, its Show off included (keywords: Trap)
            s.ActionDepth++;
            try
            {
                switch (pc.Action.Type)
                {
                    case ActionType.Summon: return ResolveSummon(s, pc);
                    case ActionType.SummonBoss: return ResolveBoss(s, pc);
                    default: return ResolvePlay(s, pc);
                }
            }
            finally { EndAction(s); }
        }

        private static ActionResult UseCard(GameState s, GameAction a)
        {
            var res = Announce(s, a);
            return res.Ok ? Resolve(s) : res;
        }

        public static ActionResult Summon(GameState s, int iid, int r, int c) => UseCard(s, GameAction.Summon(iid, r, c));

        private static ActionResult AnnounceSummon(GameState s, GameAction a)
        {
            if (s.Phase != Phase.Act) return Fail("อัญเชิญได้เฉพาะใน Act phase");
            var p = Cur(s);
            int hi = p.Hand.FindIndex(x => x.Iid == a.Iid);
            if (hi < 0) return Fail("ไม่มีการ์ดใบนี้ในมือ");
            var card = s.Cards[p.Hand[hi].Cid];
            if (card.cardType != CardType.Monster) return Fail("การ์ดนี้ไม่ใช่มอนสเตอร์");
            if (!SoulDefinition.Allows(card.tribe, p.Soul)) return Fail(SoulDefinition.TribeReason(card.tribe));
            if (p.D < card.Cost) return Fail("D ไม่พอ (ต้องใช้ " + card.Cost + ")");
            if (!CanPlace(s, p.Idx, a.R, a.C)) return Fail("วางได้เฉพาะช่องว่างในฝั่งของเรา");
            if (!IsShowOffTarget(s, p.Idx, card, a.Target)) return Fail(ShowOffTargetReason);
            if (!IsShowOffChoice(card, a.Choice)) return Fail(ShowOffChoiceReason);
            var inst = p.Hand[hi]; p.Hand.RemoveAt(hi);
            p.D -= card.Cost;
            s.Pending = new PendingCard { Player = p.Idx, Inst = inst, Action = a };
            Log(s, p.Name + " อัญเชิญ " + card.cardName + " ที่ " + CellName(a.R, a.C) + " (−" + card.Cost + " D)", LogKind.Summon, p.Idx);
            return Ok();
        }

        private static ActionResult ResolveSummon(GameState s, PendingCard pc)
        {
            var p = s.Players[pc.Player];
            var card = s.Cards[pc.Inst.Cid];
            int r = pc.Action.R, c = pc.Action.C;
            // nothing is accepted between Announce and Resolve, so the cell is still free; if the
            // board was changed by hand all the same, the card goes back instead of landing on a unit
            if (!CanPlace(s, p.Idx, r, c)) { p.Hand.Add(pc.Inst); p.D += card.Cost; return Fail("ช่องที่จะอัญเชิญลงไม่ว่างแล้ว"); }
            var u = MakeUnit(s, p.Idx, UnitKind.Monster, card, pc.Inst, r, c);
            p.SummonCounts[card.cardId] = p.SummonCountOf(card.cardId) + 1;
            Emit(s, new GameEvent { Type = GameEventType.Summon, R = r, C = c });
            CheckBossReveal(s);
            EnterBoard(s, u, EnterSource.Summon, pc.Action);
            SpringTraps(s, 1 - p.Idx, TrapCondition.Summon, u.Uid);
            return ActionResult.Success(uid: u.Uid);
        }

        public static ActionResult SummonBoss(GameState s, int r, int c) => UseCard(s, GameAction.SummonBoss(r, c));

        private static ActionResult AnnounceBoss(GameState s, GameAction a)
        {
            if (s.Phase != Phase.Act) return Fail("อัญเชิญได้เฉพาะใน Act phase");
            var p = Cur(s);
            var b = p.Boss;
            var card = s.Cards[b.Inst.Cid];
            if (!b.Revealed) return Fail("Boss ยังไม่ถูกเปิดเผย");
            if (b.Summoned) return Fail("Boss ถูกอัญเชิญไปแล้ว");
            if (!SoulDefinition.Allows(card.tribe, p.Soul)) return Fail(SoulDefinition.TribeReason(card.tribe));
            if (p.D < card.Cost) return Fail("D ไม่พอ (ต้องใช้ " + card.Cost + ")");
            if (!CanPlace(s, p.Idx, a.R, a.C)) return Fail("วางได้เฉพาะช่องว่างในฝั่งของเรา");
            if (!IsShowOffTarget(s, p.Idx, card, a.Target)) return Fail(ShowOffTargetReason);
            if (!IsShowOffChoice(card, a.Choice)) return Fail(ShowOffChoiceReason);
            p.D -= card.Cost;
            b.Summoned = true;   // it has left the boss zone
            s.Pending = new PendingCard { Player = p.Idx, Inst = b.Inst, Action = a };
            Log(s, p.Name + " อัญเชิญ BOSS " + card.cardName + " ที่ " + CellName(a.R, a.C) + " (−" + card.Cost + " D)", LogKind.Boss, p.Idx);
            return Ok();
        }

        private static ActionResult ResolveBoss(GameState s, PendingCard pc)
        {
            var p = s.Players[pc.Player];
            var card = s.Cards[pc.Inst.Cid];
            int r = pc.Action.R, c = pc.Action.C;
            if (!CanPlace(s, p.Idx, r, c)) { p.Boss.Summoned = false; p.D += card.Cost; return Fail("ช่องที่จะอัญเชิญลงไม่ว่างแล้ว"); }   // see ResolveSummon
            var u = MakeUnit(s, p.Idx, UnitKind.Boss, card, pc.Inst, r, c);
            Emit(s, new GameEvent { Type = GameEventType.Summon, R = r, C = c, Boss = true });
            EnterBoard(s, u, EnterSource.Boss, pc.Action);
            SpringTraps(s, 1 - p.Idx, TrapCondition.Summon, u.Uid);
            return ActionResult.Success(uid: u.Uid);
        }

        /// <summary>
        /// Does using this card (an Action or an Item) take a target its player picks? A trap takes
        /// none: it is put down without one, and when it takes effect its Auto Target says who it acts on.
        /// </summary>
        /// <param name="cid">Card ID</param>
        public static bool NeedsTarget(GameState s, float cid)
        {
            var card = s.Cards[cid];
            return card.IsPlayCard && card.EffectNeedsTarget && !card.Has(CardKeyword.Trap);
        }

        /// <summary>
        /// Does summoning this card take a target as well as a cell? Yes for a Monster or Boss with
        /// Show off whose effect acts on one unit, while there is a unit player p can pick. With
        /// nothing to pick the unit is summoned all the same and its effect does nothing.
        /// </summary>
        /// <param name="cid">Card ID</param>
        public static bool SummonNeedsTarget(GameState s, int p, float cid)
        {
            var card = s.Cards[cid];
            return card.IsUnitCard && card.SingleEffectOn(CardKeyword.ShowOff) && card.EffectNeedsTarget && ValidTargets(s, p, cid).Count > 0;
        }

        /// <summary>
        /// Every unit the effect of the card can act on for player p, whoever or whatever does the
        /// picking: the keywords of the units are not looked at. ValidTargets is what a player may pick.
        /// </summary>
        /// <param name="cid">Card ID</param>
        public static List<int> LegalTargets(GameState s, int p, float cid)
        {
            var card = s.Cards[cid];
            var result = new List<int>();
            switch (card.effectKind)
            {
                case EffectKind.Damage:
                    foreach (var u in s.Units.Values)
                        if (card.effectTarget == EffectTarget.Any || u.Owner != p) result.Add(u.Uid);
                    break;
                case EffectKind.Heal:
                    foreach (var u in s.Units.Values)
                        if (u.Owner == p && u.Hp < u.MaxHp) result.Add(u.Uid);
                    break;
                case EffectKind.Root:
                case EffectKind.Silence:
                case EffectKind.Stun:
                    // Any: every unit; Ally: the player's own; otherwise the opponent's
                    foreach (var u in s.Units.Values)
                        if (card.effectTarget == EffectTarget.Any || (card.effectTarget == EffectTarget.Ally ? u.Owner == p : u.Owner != p)) result.Add(u.Uid);
                    break;
                case EffectKind.DamageDownTo:
                    // a monster or a boss ("monster" in a card text takes in a Boss), never a Soul, with more HP than it would be left with; the sides as for a state
                    foreach (var u in s.Units.Values)
                        if (!u.IsSoul && u.Hp > card.DownToHp
                            && (card.effectTarget == EffectTarget.Any || (card.effectTarget == EffectTarget.Ally ? u.Owner == p : u.Owner != p))) result.Add(u.Uid);
                    break;
                case EffectKind.HealRoot:
                    foreach (var u in s.Units.Values) if (SideFits(card, u, p)) result.Add(u.Uid);
                    break;
                case EffectKind.BuffMaxHp:
                    foreach (var u in s.Units.Values) if (!u.IsSoul && SideFits(card, u, p)) result.Add(u.Uid);
                    break;
                case EffectKind.DamageByHeals:
                    if (s.HealCount <= 0 && s.Rules.CountDamageNeedsCount) break;
                    foreach (var u in s.Units.Values) if (SideFits(card, u, p)) result.Add(u.Uid);
                    break;
                case EffectKind.ReturnToHand: return BounceTargets(s, p);
                case EffectKind.DestroyHealSoul:
                    // a monster of the player's own; a boss too (Rules.DestroyTargetsBoss)
                    foreach (var u in s.Units.Values)
                        if (u.Owner == p && !u.IsSoul && (u.Kind != UnitKind.Boss || s.Rules.DestroyTargetsBoss)) result.Add(u.Uid);
                    break;
                case EffectKind.MoveBehindBoss:
                    // the player's Soul or a monster of theirs that is no boss, one that may change position; a Soul stays on its own side
                    if (!BehindBossCell(s, p, out int br, out _)) break;
                    foreach (var u in s.Units.Values)
                        if (u.Owner == p && u.Kind != UnitKind.Boss && CanChangePosition(s, u.Uid) && (!u.IsSoul || InOwnZone(p, br))) result.Add(u.Uid);
                    break;
                case EffectKind.MoveBeforeSoul:
                    // a monster of the player's own that has Famous right now (not silenced) and may change position
                    if (!BeforeSoulCell(s, p, out _, out _)) break;
                    foreach (var u in s.Units.Values)
                        if (u.Owner == p && !u.IsSoul && HasKeyword(s, u, CardKeyword.Famous) && CanChangePosition(s, u.Uid)) result.Add(u.Uid);
                    break;
            }
            return result;
        }

        // the side of a unit fits the Effect Target of a card: Any every unit, Ally the player's own, otherwise the opponent's
        private static bool SideFits(CardDefinition card, Unit u, int p)
        {
            return card.effectTarget == EffectTarget.Any || (card.effectTarget == EffectTarget.Ally ? u.Owner == p : u.Owner != p);
        }

        /// <summary>The boss of player p when it stands on the board, or null.</summary>
        public static Unit BossOnBoard(GameState s, int p)
        {
            foreach (var u in s.Units.Values) if (u.Owner == p && u.Kind == UnitKind.Boss) return u;
            return null;
        }

        /// <summary>
        /// Move Behind Boss (Take my hand): the cell behind the boss of player p, the next one of its
        /// column toward the player's own back row. False when the boss is not on the board, or that
        /// cell is off the board or taken.
        /// </summary>
        public static bool BehindBossCell(GameState s, int p, out int r, out int c)
        {
            r = -1; c = -1;
            var boss = BossOnBoard(s, p);
            if (boss == null) return false;
            r = boss.Row - Forward(p); c = boss.Col;
            return InBounds(r, c) && s.Board[r, c] == 0;
        }

        /// <summary>
        /// Move Before Soul (ZZZ block the way): the cell in front of the Soul of player p. False when
        /// that cell is off the board, not on the player's side or taken.
        /// </summary>
        public static bool BeforeSoulCell(GameState s, int p, out int r, out int c)
        {
            var soul = s.Units[s.Players[p].SoulUid];
            r = soul.Row + Forward(p); c = soul.Col;
            return InBounds(r, c) && InOwnZone(p, r) && s.Board[r, c] == 0;
        }

        // the D cost of the card of a unit; 0 for a Soul
        private static int CostOf(GameState s, Unit u) => !u.IsSoul && s.Cards.TryGet(u.Cid, out var card) ? card.Cost : 0;

        /// <summary>
        /// Return To Hand (Not now): the enemy monsters player p can send back. Of the player's
        /// monsters (a boss is one) those with the highest D cost count, all of them when several
        /// share it; ahead of one of them, as the first unit of its attack line (Rules.BounceAdjacentOnly:
        /// in the very next cell), stands an enemy monster that costs less D than it. Never a Soul;
        /// a boss with Rules.BounceBoss.
        /// </summary>
        public static List<int> BounceTargets(GameState s, int p)
        {
            var result = new List<int>();
            int top = -1;
            foreach (var u in s.Units.Values) if (u.Owner == p && !u.IsSoul) top = Math.Max(top, CostOf(s, u));
            if (top < 0) return result;
            foreach (var m in UnitsOf(s, p))
            {
                if (m.IsSoul || CostOf(s, m) != top) continue;
                Unit t;
                if (s.Rules.BounceAdjacentOnly)
                {
                    int r = m.Row + Forward(p);
                    t = InBounds(r, m.Col) ? s.GetUnit(s.Board[r, m.Col]) : null;
                }
                else t = FindAttackTargetFrom(s, p, m.Row, m.Col);
                if (t == null || t.Owner == p || t.IsSoul) continue;
                if (t.Kind == UnitKind.Boss && !s.Rules.BounceBoss) continue;
                if (CostOf(s, t) < top && !result.Contains(t.Uid)) result.Add(t.Uid);
            }
            result.Sort();
            return result;
        }

        /// <summary>
        /// The units player p may pick as the target of this card's effect (keywords: Fear, Famous).
        /// An enemy unit with Fear cannot be picked. While an enemy unit with Famous can be picked,
        /// nothing else can: the player's own units neither.
        /// </summary>
        /// <param name="cid">Card ID</param>
        public static List<int> ValidTargets(GameState s, int p, float cid) => Pickable(s, p, LegalTargets(s, p, cid));

        /// <summary>Why a unit cannot be picked by the other side (keywords: Fear, Famous).</summary>
        public const string FearTargetReason = "เลือกตัวที่มี Fear เป็นเป้าไม่ได้";
        public const string FamousTargetReason = "ต้องเลือกยูนิต Famous";

        // keywords: Fear, Famous. What is left of the units something can act on once player p does
        // the picking: the target of a card effect, the unit the purple Soul forbids to move
        private static List<int> Pickable(GameState s, int p, List<int> units)
        {
            units.RemoveAll(uid => { var u = s.Units[uid]; return u.Owner != p && HasKeyword(s, u, CardKeyword.Fear); });
            if (units.Exists(uid => IsFamousTo(s, p, uid))) units.RemoveAll(uid => !IsFamousTo(s, p, uid));
            return units;
        }

        private static bool IsFamousTo(GameState s, int p, int uid)
        {
            var u = s.Units[uid];
            return u.Owner != p && HasKeyword(s, u, CardKeyword.Famous);   // a silenced unit is not Famous
        }

        /// <summary>Is the choice of player p for this card cut down to the opponent's Famous units right now? For a hint.</summary>
        /// <param name="cid">Card ID</param>
        public static bool TargetsNarrowedByFamous(GameState s, int p, float cid)
        {
            var valid = ValidTargets(s, p, cid);
            return valid.Count > 0 && IsFamousTo(s, p, valid[0]) && valid.Count < LegalTargets(s, p, cid).Count;
        }

        /// <summary>
        /// May a card be used or summoned in the phase the game is in? Everything in the Act phase;
        /// in the Fight phase only an Action with Fast (keywords: Fast).
        /// </summary>
        public static bool PhaseAllows(GameState s, CardDefinition card)
        {
            if (s.Phase == Phase.Act) return true;
            return s.Phase == Phase.Fight && card.IsPlayCard && card.Has(CardKeyword.Fast);
        }

        public const string ActPhaseOnlyReason = "ใช้การ์ดได้เฉพาะใน Act phase";
        public const string ShowOffTargetReason = "ต้องเลือกเป้าหมายของ Show off";

        // the target a summon names fits the card: one the player may pick when the Show off effect
        // needs one; otherwise whatever it names is not looked at
        private static bool IsShowOffTarget(GameState s, int p, CardDefinition card, int target)
        {
            return !SummonNeedsTarget(s, p, card.cardId) || ValidTargets(s, p, card.cardId).Contains(target);
        }

        public static ActionResult PlayCard(GameState s, int iid, int targetUid) => UseCard(s, GameAction.Play(iid, targetUid));

        // ---------- what a card needs besides its cost and its target (ACTIONS.md) ----------
        public const string NeedOwnBossReason = "ต้องมี Boss ของเราอยู่บนสนาม";
        public const string NeedAnyBossReason = "ต้องมี Boss อยู่บนสนาม";
        public const string NoFreeCellReason = "ไม่มีช่องว่างในฝั่งของเรา";
        public const string NoHealYetReason = "ยังไม่มีการฟื้นฟูในเกมนี้";
        public const string NoPlayTargetReason = "ไม่มีเป้าหมายที่ใช้การ์ดนี้ได้";
        public const string BuyBonusWaitsReason = "ผลนี้ยังรอการซื้อครั้งถัดไปอยู่";
        public const string PlayChoiceReason = "ต้องเลือกเอฟเฟกต์ของการ์ด";
        public const string NothingToChooseReason = "ทำไม่ได้สักอย่าง";
        public const string PlayCellReason = "ต้องเลือกช่องว่างในฝั่งของเรา";

        /// <summary>Does using this card (an Action or an Item that is no trap) take an empty cell of the player's side, which the player picks?</summary>
        /// <param name="cid">Card ID</param>
        public static bool NeedsCell(GameState s, float cid)
        {
            var card = s.Cards[cid];
            return card.IsPlayCard && card.EffectNeedsCell && !card.Has(CardKeyword.Trap);
        }

        /// <summary>Does using this card take a choice: an On Play entry with Choose One?</summary>
        /// <param name="cid">Card ID</param>
        public static bool PlayNeedsChoice(GameState s, float cid)
        {
            var card = s.Cards[cid];
            return card.PlayChoice != null && !card.Has(CardKeyword.Trap);
        }

        /// <summary>The entries the player picks one of when using this card; empty when there is nothing to pick.</summary>
        /// <param name="cid">Card ID</param>
        public static List<EffectDo> PlayOptions(GameState s, float cid)
        {
            var e = s.Cards[cid].PlayChoice;
            return e != null ? e.does : new List<EffectDo>();
        }

        /// <summary>Why player p cannot pick this entry of the card's Choose One right now; null when they can.</summary>
        /// <param name="cid">Card ID</param>
        public static string WhyCannotChoose(GameState s, int p, float cid, int choice)
        {
            var options = PlayOptions(s, cid);
            if (choice < 0 || choice >= options.Count) return PlayChoiceReason;
            return WhyCannotDo(s, p, options[choice]);
        }

        /// <summary>Why an On Play entry could do nothing for player p right now; null when it can happen.</summary>
        public static string WhyCannotDo(GameState s, int p, EffectDo d)
        {
            if (d == null) return null;
            switch (d.kind)
            {
                case EffectDoKind.SetField:
                    if (d.card == null) return "ไม่มีการ์ด Field";
                    if (s.FieldCard != null && s.FieldCard.Cid == d.card.cardId) return d.card.cardName + " เป็นสนามอยู่แล้ว";
                    if (!s.FieldDeck.Exists(x => x.Cid == d.card.cardId)) return "ไม่มี " + d.card.cardName + " ในเด็ค Field";
                    return null;
                case EffectDoKind.GainItem:
                    if (d.card == null || !s.Cards.Contains(d.card.cardId)) return "ไม่มีไอเทมนี้ในเกม";
                    if (s.Rules.ItemShop && s.Rules.GainItemNeedsRoom && BagFull(s, p)) return BagFullReason(s);
                    return null;
                default: return null;
            }
        }

        /// <summary>
        /// Why the card could not be used by player p right now, whatever it costs and whatever the
        /// phase: its Play Condition, what its Effect Kind needs (a free cell, the shop, a heal that
        /// has happened, a unit to act on) and its On Play entries. null when nothing of that is in
        /// the way. A trap is put down whatever the board looks like.
        /// </summary>
        /// <param name="cid">Card ID</param>
        public static string WhyCannotPlay(GameState s, int p, float cid)
        {
            var card = s.Cards[cid];
            if (!card.IsPlayCard || card.Has(CardKeyword.Trap)) return null;
            if (card.playCondition == PlayCondition.OwnBossOnBoard && BossOnBoard(s, p) == null) return NeedOwnBossReason;
            if (card.playCondition == PlayCondition.AnyBossOnBoard && BossOnBoard(s, 0) == null && BossOnBoard(s, 1) == null) return NeedAnyBossReason;
            switch (card.effectKind)
            {
                case EffectKind.SummonToken:
                    if (card.effectCard == null || !s.Cards.Contains(card.effectCard.cardId)) return "ไม่มีการ์ดของโทเคน";
                    if (PlaceCells(s, p).Count == 0) return NoFreeCellReason;
                    break;
                case EffectKind.ShopBonus:
                    if (!s.Rules.ItemShop) return NoShopReason;
                    if (s.Players[p].BuyBonus > 0) return BuyBonusWaitsReason;
                    break;
                case EffectKind.AddShopItem:
                    if (!s.Rules.ItemShop) return NoShopReason;
                    if (card.effectCard == null || !s.Cards.Contains(card.effectCard.cardId)) return "ไม่มีไอเทมนี้ในเกม";
                    break;
                case EffectKind.KillGoldBonus:
                    if (!s.Rules.ItemShop) return NoShopReason;
                    break;
                case EffectKind.DamageByHeals:
                    if (s.HealCount <= 0 && s.Rules.CountDamageNeedsCount) return NoHealYetReason;
                    break;
                case EffectKind.MoveBehindBoss:
                    if (BossOnBoard(s, p) == null) return NeedOwnBossReason;
                    if (!BehindBossCell(s, p, out _, out _)) return "ช่องข้างหลัง Boss ไม่ว่าง";
                    break;
                case EffectKind.MoveBeforeSoul:
                    if (!BeforeSoulCell(s, p, out _, out _)) return "ช่องข้างหน้า Soul ไม่ว่าง";
                    break;
                // Duel (Kill or be Killed) can always be used: with nobody to fight it does nothing (the owner's ruling of 2026-12-30)
            }
            if (card.effectKind >= EffectKind.SummonToken && card.EffectNeedsTarget && ValidTargets(s, p, cid).Count == 0) return NoPlayTargetReason;
            if (card.effects != null)
            {
                foreach (var e in card.effects)
                {
                    if (e == null || e.kind != CardEffectKind.OnPlay || e.does == null) continue;
                    string first = null; bool any = false;
                    foreach (var d in e.does)
                    {
                        string why = WhyCannotDo(s, p, d);
                        if (why == null) any = true; else if (first == null) first = why;
                        if (why != null && !e.IsChoice) return why;   // every entry happens: every entry has to be possible
                    }
                    if (e.IsChoice && !any) return first ?? NothingToChooseReason;
                }
            }
            return null;
        }

        private static ActionResult AnnouncePlay(GameState s, GameAction a)
        {
            if (s.Phase != Phase.Act && s.Phase != Phase.Fight) return Fail(ActPhaseOnlyReason);
            var p = Cur(s);
            int hi = p.Hand.FindIndex(x => x.Iid == a.Iid);
            if (hi < 0) return Fail(s.Phase == Phase.Act ? "ไม่มีการ์ดใบนี้ในมือ" : ActPhaseOnlyReason);
            var card = s.Cards[p.Hand[hi].Cid];
            if (!PhaseAllows(s, card)) return Fail(ActPhaseOnlyReason);   // the Fight phase takes cards with Fast only
            if (card.cardType != CardType.Action && card.cardType != CardType.Item) return Fail("การ์ดนี้ต้องอัญเชิญ ไม่ใช่ใช้");
            if (card.cardType == CardType.Item && s.Rules.ItemShop) return Fail(ItemFromMenuReason);   // not one in the hand: UseItem, from the bag
            if (!SoulDefinition.Allows(card.tribe, p.Soul)) return Fail(SoulDefinition.TribeReason(card.tribe));
            if (card.Has(CardKeyword.Trap) && s.Rules.MaxTraps > 0 && p.Traps.Count >= s.Rules.MaxTraps) return Fail(TrapLimitReason(s.Rules.MaxTraps));
            int cost = card.Cost;
            if (p.D < cost) return Fail("D ไม่พอ (ต้องใช้ " + cost + ")");
            string cannot = WhyCannotPlay(s, p.Idx, card.cardId);
            if (cannot != null) return Fail(cannot);
            if (NeedsTarget(s, card.cardId) && !ValidTargets(s, p.Idx, card.cardId).Contains(a.Target)) return Fail("เป้าหมายไม่ถูกต้อง");
            if (NeedsCell(s, card.cardId) && (!a.HasCell || !CanPlace(s, p.Idx, a.R, a.C))) return Fail(PlayCellReason);
            if (PlayNeedsChoice(s, card.cardId))
            {
                string why = WhyCannotChoose(s, p.Idx, card.cardId, a.Choice);
                if (why != null) return Fail(why);
            }
            var inst = p.Hand[hi]; p.Hand.RemoveAt(hi);
            p.D -= cost;
            s.Pending = new PendingCard { Player = p.Idx, Inst = inst, Action = a };
            // a trap lies face down: the log does not say which card it is
            Log(s, p.Name + (card.Has(CardKeyword.Trap) ? " วางกับดัก 1 ใบ" : " ใช้ " + card.cardName) + (cost != 0 ? " (−" + cost + " D)" : ""), LogKind.Play, p.Idx);
            return Ok();
        }

        private static ActionResult ResolvePlay(GameState s, PendingCard pc)
        {
            var p = s.Players[pc.Player];
            var card = s.Cards[pc.Inst.Cid];
            if (card.Has(CardKeyword.Trap))
            {
                // keywords: Trap. Put down face down; SpringTraps makes it happen in the opponent's turn
                p.Traps.Add(pc.Inst);
                Emit(s, new GameEvent { Type = GameEventType.TrapSet, Player = p.Idx, Iid = pc.Inst.Iid });
            }
            else
            {
                p.Actived.Add(pc.Inst);
                int target = pc.Action.Target;
                // keywords: Trap. An effect aimed at a unit of the other side may turn up its trap first (Targeted)
                if (NeedsTarget(s, card.cardId) && s.Rules.RetargetOnCardEffects) target = TargetedTraps(s, target, 0);
                ApplyEffect(s, p.Idx, card, target, 0, pc.Action);
                // the On Play entries of its Effects list, the one picked of a Choose One; they happen for the Soul of its player
                if (!s.Winner.HasValue && card.HasEffects(CardEffectKind.OnPlay))
                    RunEffects(s, s.Units[p.SoulUid], card, CardEffectKind.OnPlay, pc.Action.Choice);
            }
            SpringTraps(s, 1 - p.Idx, TrapCondition.PlayCard, p.SoulUid);
            return Ok();
        }

        /// <summary>"วางกับดักได้สูงสุด 3 ใบ": why no more traps can be put down (Rules.MaxTraps).</summary>
        public static string TrapLimitReason(int max) => "วางกับดักได้สูงสุด " + max + " ใบ";

        /// <summary>How many traps player p has face down: all the other side may know of them (TRAPS.md part 6).</summary>
        public static int TrapCount(GameState s, int p) => s.Players[p].Traps.Count;

        // ---------- the item shop (Rules.ItemShop) ----------
        // No deck holds items and no player has one to begin with. A player gets G for each enemy
        // monster they kill, as much as its D cost (GiveKillGold, from ApplyDamage). A shop comes
        // with every Field card, the first one too (StockShop): Rules.ShopSize items picked at
        // random, the cheapest first. The player whose turn it is buys from it (Buy) into their bag,
        // Rules.BagSize items at most; an item sold is gone from that shop for both players. An item
        // in the bag can be thrown away (DropItem) in your own turn.
        // The item menu uses an item of the bag (UseItem): one a turn, in the Act phase, free of D;
        // the player who uses one has no Fight phase that turn (EndAct ends the turn then). It is
        // used like an Action: announced (out of the bag, ItemTurn set), then resolved by
        // ResolvePlay (Actived zone, effect, traps that wait for a card).

        public const string ItemFromMenuReason = "ไอเทมใช้จากกระเป๋า (เมนูไอเทม) ไม่ได้ใช้จากมือ";
        /// <summary>The shop is off (Rules.ItemShop): items are drawn into the hand and used from there.</summary>
        public const string ItemInHandReason = "ไอเทมใช้จากการ์ดในมือ (ไม่มีกระเป๋าไอเทม)";
        /// <summary>The shop is off (Rules.ItemShop): there is no gold, no shop and no bag.</summary>
        public const string NoShopReason = "ไม่มีร้านค้า (ไอเทมมาจากไอเทมเด็ค)";
        public const string ItemActOnlyReason = "ใช้ไอเทมได้เฉพาะใน Act phase";
        public const string OneItemReason = "เทิร์นนี้ใช้ไอเทมแล้ว (เทิร์นละ 1 ชิ้น)";   // one line under the item menu's list
        public const string NoItemTargetReason = "ไม่มีเป้าหมายที่ใช้ไอเทมนี้ได้";
        public const string NotYourTurnReason = "ยังไม่ถึงเทิร์นของคุณ";
        public const string SoldReason = "ขายไปแล้ว";

        /// <summary>"กระเป๋าเต็มแล้ว (8 ชิ้น)": why nothing can be bought while the bag is full.</summary>
        public static string BagFullReason(GameState s) => "กระเป๋าเต็มแล้ว (" + s.Rules.BagSize + " ชิ้น)";

        /// <summary>Is player p's bag full? Then they buy nothing until they use or drop an item.</summary>
        public static bool BagFull(GameState s, int p) => s.Players[p].Bag.Count >= s.Rules.BagSize;

        /// <summary>
        /// Why player p may not use an item from the item menu right now, whichever it is; null when
        /// an item can be used (that one item has its own checks: WhyCannotUseItem with its Card ID).
        /// </summary>
        public static string WhyCannotUseItem(GameState s, int p)
        {
            if (!s.Rules.ItemShop) return ItemInHandReason;
            if (s.Winner.HasValue) return "เกมจบแล้ว";
            if (s.Current != p) return NotYourTurnReason;
            if (s.Pending != null) return PendingReason;
            if (s.Phase != Phase.Act) return ItemActOnlyReason;
            if (UsedItemThisTurn(s, p)) return OneItemReason;
            return null;
        }

        /// <summary>Why player p may not use an item of this card from their bag right now; null when it can be used.</summary>
        /// <param name="cid">Card ID</param>
        public static string WhyCannotUseItem(GameState s, int p, float cid)
        {
            string why = WhyCannotUseItem(s, p);
            if (why != null) return why;
            var card = s.Cards[cid];
            if (card.cardType != CardType.Item) return "การ์ดนี้ไม่ใช่ไอเทม";
            if (!SoulDefinition.Allows(card.tribe, s.Players[p].Soul)) return SoulDefinition.TribeReason(card.tribe);
            if (NeedsTarget(s, cid) && ValidTargets(s, p, cid).Count == 0) return NoItemTargetReason;
            return WhyCannotPlay(s, p, cid);
        }

        /// <summary>Can player p use any item of their bag right now?</summary>
        public static bool CanUseAnyItem(GameState s, int p)
        {
            if (WhyCannotUseItem(s, p) != null) return false;
            var tried = new HashSet<float>();
            foreach (var inst in s.Players[p].Bag)
                if (tried.Add(inst.Cid) && WhyCannotUseItem(s, p, inst.Cid) == null) return true;
            return false;
        }

        /// <summary>The first item of player p's bag with this Card ID, or null.</summary>
        public static CardInstance FindItem(GameState s, int p, float cid)
        {
            foreach (var inst in s.Players[p].Bag) if (inst.Cid == cid) return inst;
            return null;
        }

        public static ActionResult UseItem(GameState s, int iid, int targetUid = GameAction.NoTarget) => UseCard(s, GameAction.UseItem(iid, targetUid));

        private static ActionResult AnnounceItem(GameState s, GameAction a)
        {
            var p = Cur(s);
            string why = WhyCannotUseItem(s, p.Idx);
            if (why != null) return Fail(why);
            int ii = p.Bag.FindIndex(x => x.Iid == a.Iid);
            if (ii < 0) return Fail("ไม่มีไอเทมชิ้นนี้ในกระเป๋า");
            var card = s.Cards[p.Bag[ii].Cid];
            if (card.cardType != CardType.Item) return Fail("การ์ดนี้ไม่ใช่ไอเทม");
            if (!SoulDefinition.Allows(card.tribe, p.Soul)) return Fail(SoulDefinition.TribeReason(card.tribe));
            if (NeedsTarget(s, card.cardId) && !ValidTargets(s, p.Idx, card.cardId).Contains(a.Target)) return Fail("เป้าหมายไม่ถูกต้อง");
            string cannot = WhyCannotPlay(s, p.Idx, card.cardId);
            if (cannot != null) return Fail(cannot);
            if (NeedsCell(s, card.cardId) && (!a.HasCell || !CanPlace(s, p.Idx, a.R, a.C))) return Fail(PlayCellReason);
            if (PlayNeedsChoice(s, card.cardId))
            {
                string why2 = WhyCannotChoose(s, p.Idx, card.cardId, a.Choice);
                if (why2 != null) return Fail(why2);
            }
            var inst = p.Bag[ii]; p.Bag.RemoveAt(ii);
            p.ItemTurn = s.TurnNumber;
            s.Pending = new PendingCard { Player = p.Idx, Inst = inst, Action = a };
            Log(s, p.Name + " ใช้ไอเทม " + card.cardName + " · เทิร์นนี้ไม่มี Fight phase", LogKind.Play, p.Idx);
            return Ok();
        }

        /// <summary>
        /// Why player p may not buy from the shop or drop an item of their bag right now, whatever it
        /// is; null in their own turn (any phase) while no card waits to be resolved.
        /// </summary>
        public static string WhyCannotShop(GameState s, int p)
        {
            if (!s.Rules.ItemShop) return NoShopReason;
            if (s.Winner.HasValue) return "เกมจบแล้ว";
            if (s.Current != p) return NotYourTurnReason;
            if (s.Pending != null) return PendingReason;
            return null;
        }

        /// <summary>Why player p may not buy the item in this slot of the shop right now; null when they can.</summary>
        public static string WhyCannotBuy(GameState s, int p, int slot)
        {
            string why = WhyCannotShop(s, p);
            if (why != null) return why;
            if (slot < 0 || slot >= s.Shop.Count) return "ไม่มีของชิ้นนี้ในร้าน";
            var sl = s.Shop[slot];
            if (sl.Sold) return SoldReason;
            if (BagFull(s, p)) return BagFullReason(s);
            var card = s.Cards[sl.Item.Cid];
            if (!SoulDefinition.Allows(card.tribe, s.Players[p].Soul)) return SoulDefinition.TribeReason(card.tribe);
            if (s.Players[p].Gold < sl.Price) return "G ไม่พอ (ต้องใช้ " + sl.Price + " G)";
            return null;
        }

        /// <summary>Can player p buy anything from the shop right now?</summary>
        public static bool CanBuyAny(GameState s, int p)
        {
            if (WhyCannotShop(s, p) != null) return false;
            for (int i = 0; i < s.Shop.Count; i++) if (WhyCannotBuy(s, p, i) == null) return true;
            return false;
        }

        /// <summary>The player whose turn it is buys the item in this slot of the shop (0 = the first): it goes into their bag.</summary>
        public static ActionResult Buy(GameState s, int slot)
        {
            var p = Cur(s);
            string why = WhyCannotBuy(s, p.Idx, slot);
            if (why != null) return Fail(why);
            var sl = s.Shop[slot];
            p.Gold -= sl.Price;
            sl.SoldTo = p.Idx;
            p.Bag.Add(sl.Item);
            Log(s, p.Name + " ซื้อ " + s.Cards[sl.Item.Cid].cardName + " (−" + sl.Price + " G · เหลือ " + p.Gold + " G)", LogKind.Shop, p.Idx);
            Emit(s, new GameEvent { Type = GameEventType.Bought, Player = p.Idx, Iid = sl.Item.Iid, Cid = sl.Item.Cid, Amount = sl.Price });
            if (p.BuyBonus > 0)
            {
                // Shop Bonus (Take too much): more of the same on top, as far as the bag has room; no shop stocks that item again
                var card = s.Cards[sl.Item.Cid];
                int extra = Math.Max(0, Math.Min(p.BuyBonus, s.Rules.BagSize - p.Bag.Count));
                p.BuyBonus = 0;
                s.ShopBanned.Add(card.cardId);
                for (int i = 0; i < extra; i++)
                {
                    var inst = new CardInstance(s.NextIid++, card.cardId);
                    p.Bag.Add(inst);
                    Emit(s, new GameEvent { Type = GameEventType.ItemGained, Player = p.Idx, Iid = inst.Iid, Cid = inst.Cid });
                }
                Log(s, p.Name + " ได้ " + card.cardName + " เพิ่มอีก " + extra + " ชิ้น · " + card.cardName + " จะไม่ปรากฏในร้านค้าอีก", LogKind.Shop, p.Idx);
            }
            return Ok();
        }

        /// <summary>
        /// Gain Item: player p gets one item of this card without buying it. Into the bag while it
        /// has room (a full bag: the item is lost); with the shop off (Rules.ItemShop) into the hand,
        /// where items are used from then. False when the player got nothing.
        /// </summary>
        private static bool GiveItem(GameState s, int p, CardDefinition card, string sourceName)
        {
            var pl = s.Players[p];
            if (card == null || !s.Cards.Contains(card.cardId)) return false;
            if (s.Rules.ItemShop && BagFull(s, p))
            {
                Log(s, pl.Name + " ไม่ได้รับ " + card.cardName + ": " + BagFullReason(s), LogKind.Shop, p);
                return false;
            }
            var inst = new CardInstance(s.NextIid++, card.cardId);
            (s.Rules.ItemShop ? pl.Bag : pl.Hand).Add(inst);
            if (!s.Rules.ItemShop) pl.ItemsGained++;
            Log(s, pl.Name + " ได้รับ " + card.cardName + (sourceName != null ? " จาก " + sourceName : ""), LogKind.Shop, p);
            Emit(s, new GameEvent { Type = GameEventType.ItemGained, Player = p, Iid = inst.Iid, Cid = inst.Cid });
            return true;
        }

        /// <summary>
        /// Set Field: the Field card with this Card ID comes out of the Field deck and becomes the
        /// current field; the one that was goes under the deck. It counts as a change of field: with
        /// Rules.FieldCardOpensShop a new shop comes with it. False when no such card is in the deck.
        /// </summary>
        private static bool SetFieldCard(GameState s, float cid, int player)
        {
            int at = s.FieldDeck.FindIndex(x => x.Cid == cid);
            if (at < 0) return false;
            var inst = s.FieldDeck[at];
            s.FieldDeck.RemoveAt(at);
            if (s.FieldCard != null) s.FieldDeck.Add(s.FieldCard);
            s.FieldCard = inst;
            Log(s, "Field เปลี่ยนเป็น " + s.Cards[cid].cardName, LogKind.Field, player);
            Emit(s, new GameEvent { Type = GameEventType.Field });
            if (s.Rules.ItemShop && s.Rules.FieldCardOpensShop) StockShop(s);
            return true;
        }

        /// <summary>The player whose turn it is throws the item iid out of their bag. It leaves the game; nothing is given back for it.</summary>
        public static ActionResult DropItem(GameState s, int iid)
        {
            var p = Cur(s);
            string why = WhyCannotShop(s, p.Idx);
            if (why != null) return Fail(why);
            int bi = p.Bag.FindIndex(x => x.Iid == iid);
            if (bi < 0) return Fail("ไม่มีไอเทมชิ้นนี้ในกระเป๋า");
            var inst = p.Bag[bi]; p.Bag.RemoveAt(bi);
            Log(s, p.Name + " ทิ้ง " + s.Cards[inst.Cid].cardName, LogKind.Shop, p.Idx);
            Emit(s, new GameEvent { Type = GameEventType.ItemDropped, Player = p.Idx, Iid = inst.Iid, Cid = inst.Cid });
            return Ok();
        }

        /// <summary>Every Item card of the game that the shop can sell, the cheapest first (then by Card ID).</summary>
        public static List<CardDefinition> ShopCatalogue(GameState s)
        {
            var items = new List<CardDefinition>();
            foreach (var card in s.Cards.All)
                if (card != null && card.cardType == CardType.Item && !card.notInShop && !s.ShopBanned.Contains(card.cardId)) items.Add(card);
            items.Sort(CompareByPrice);
            return items;
        }

        private static int CompareByPrice(CardDefinition a, CardDefinition b)
        {
            int c = a.Price.CompareTo(b.Price);
            return c != 0 ? c : a.cardId.CompareTo(b.cardId);
        }

        /// <summary>
        /// A new shop: Rules.ShopSize items, picked from the catalogue (cheapest first) so that they
        /// run from cheap to dear. The catalogue is cut into as many stretches as the shop has
        /// places, each a little wider so that neighbours overlap by one item, and each place takes
        /// one item at random from its own stretch: the first place a cheap one, the last a dear one,
        /// never all cheap nor all dear. The same item may be in more than one place; each place is
        /// one item to sell. What was left of the old shop is gone. The first shop, stocked while
        /// the game is made, is not an event: a new game starts with nothing to animate.
        /// </summary>
        private static void StockShop(GameState s, bool emit = true)
        {
            s.Shop.Clear();
            s.ShopAdded = 0;
            s.ShopRound++;
            var items = ShopCatalogue(s);
            int n = items.Count, k = Math.Max(0, s.Rules.ShopSize);
            var picked = new List<CardDefinition>();
            for (int i = 0; i < k && n > 0; i++)
            {
                int lo = i * n / k;
                int hi = Math.Max(lo, Math.Min(n - 1, ((i + 1) * n + k - 1) / k - 1));   // ceil((i + 1) n / k) − 1
                picked.Add(items[lo + s.ShopRng.NextInt(hi - lo + 1)]);
            }
            picked.Sort(CompareByPrice);
            var names = new List<string>();
            foreach (var card in picked)
            {
                s.Shop.Add(new ShopSlot { Item = new CardInstance(s.NextIid++, card.cardId), Price = card.Price });
                names.Add(card.cardName + " " + card.Price + " G");
            }
            Log(s, "ร้านค้ามาพร้อม Field: " + (names.Count == 0 ? "ไม่มีของขาย" : string.Join(" · ", names)), LogKind.Shop, -1);
            if (emit) Emit(s, new GameEvent { Type = GameEventType.ShopStocked, Amount = s.ShopRound });
        }

        /// <summary>
        /// Rules.ItemShop: the player who killed an enemy unit (the owner of the unit that dealt the
        /// blow, or of the card or Soul skill that did) gets as much G as the D cost of its card.
        /// Nobody gets G for a unit of their own, nor for one no unit killed (a Field card's damage).
        /// </summary>
        private static void GiveKillGold(GameState s, int killer, Unit dead)
        {
            if (!s.Rules.ItemShop || killer < 0 || killer == dead.Owner || dead.IsSoul) return;
            var pl = s.Players[killer];
            // Kill Gold Bonus (Pink spare): on top for every kill that gives G, a unit that costs 0 D too
            int gold = (s.Cards.TryGet(dead.Cid, out var card) ? card.Cost : 0) + pl.GoldPerKillBonus;
            if (gold <= 0) return;
            pl.Gold += gold;
            Log(s, pl.Name + " ได้ " + gold + " G จาก " + dead.Name + " (มี " + pl.Gold + " G)", LogKind.Shop, killer);
            Emit(s, new GameEvent { Type = GameEventType.Gold, R = dead.Row, C = dead.Col, Uid = dead.Uid, Player = killer, Amount = gold });
        }

        /// <summary>
        /// What a card does, for the player it belongs to: the effect of an Action or Item that is
        /// used, of a unit with Show off or Killed, of a trap. targetUid is the unit an effect with
        /// a target acts on; a unit that is gone by now is left alone.
        /// </summary>
        /// <param name="byUid">the unit that does it (a unit with Show off); 0 = the card itself, which stands for the Soul of its player</param>
        /// <param name="a">the action that used the card: the cell its player picked (Summon Token); null when nobody picked</param>
        private static void ApplyEffect(GameState s, int player, CardDefinition card, int targetUid, int byUid = 0, GameAction a = null)
        {
            var p = s.Players[player];
            if (card.effectKind >= EffectKind.SummonToken) { ApplyActionEffect(s, p, card, targetUid, a); return; }
            if (card.effectKind == EffectKind.Damage)
            {
                ApplyDamage(s, targetUid, card.effectAmount, card.cardName, s.GetUnit(byUid) != null ? byUid : p.SoulUid);
            }
            else if (card.effectKind == EffectKind.HealFull)
            {
                var soul = s.Units[p.SoulUid];
                int before = soul.Hp; soul.Hp = soul.MaxHp;
                Log(s, "Soul ของ " + p.Name + " ฟื้นฟู " + (soul.Hp - before) + " HP → " + soul.Hp + "/" + soul.MaxHp, LogKind.Heal, p.Idx);
                Emit(s, new GameEvent { Type = GameEventType.Heal, R = soul.Row, C = soul.Col, Amount = soul.Hp - before });
                if (soul.Hp > before) NoteHeal(s);
            }
            else if (card.effectKind == EffectKind.Heal)
            {
                var t = s.GetUnit(targetUid);
                if (t != null)
                {
                    int before = t.Hp; t.Hp = Math.Min(t.MaxHp, t.Hp + card.effectAmount);
                    Log(s, t.Name + " ของ " + p.Name + " ฟื้นฟู " + (t.Hp - before) + " HP → " + t.Hp + "/" + t.MaxHp, LogKind.Heal, p.Idx);
                    Emit(s, new GameEvent { Type = GameEventType.Heal, R = t.Row, C = t.Col, Amount = t.Hp - before });
                    if (t.Hp > before) NoteHeal(s);
                }
            }
            else if (card.effectKind == EffectKind.Root) GiveStatus(s, targetUid, CardKeyword.Root, card.cardName);
            else if (card.effectKind == EffectKind.Silence) GiveStatus(s, targetUid, CardKeyword.Silence, card.cardName);
            else if (card.effectKind == EffectKind.Stun) GiveStatus(s, targetUid, CardKeyword.Stun, card.cardName);
            else if (card.effectKind == EffectKind.DamageDownTo)
            {
                // damage, as much as leaves the monster that HP: the field bonus is not added, a trap
                // that waits for a hit may still cancel it. A unit it cannot act on (a trap sent it to
                // a Soul, or a monster with no more HP than that) is left alone
                var t = s.GetUnit(targetUid);
                if (t == null) return;
                if (t.IsSoul || t.Hp <= card.DownToHp)
                    Log(s, card.cardName + " ไม่มีผลกับ " + UnitLabel(s, t), LogKind.Play, p.Idx);
                else
                    ApplyDamage(s, targetUid, t.Hp - card.DownToHp, card.cardName, s.GetUnit(byUid) != null ? byUid : p.SoulUid, fieldBonus: false);
            }
        }

        // ---------- the effects of the heart Actions (ACTIONS.md part 4) ----------
        // What the Effect Kinds from Summon Token on do. One that acts on a unit asks LegalTargets
        // again as it happens: a trap may have sent it to a unit it cannot act on (Retarget Random),
        // and then it does nothing.
        private static void ApplyActionEffect(GameState s, PlayerState p, CardDefinition card, int targetUid, GameAction a)
        {
            int player = p.Idx;
            Unit t = null;
            if (card.EffectNeedsTarget)
            {
                t = s.GetUnit(targetUid);
                if (t == null) return;
                if (!LegalTargets(s, player, card.cardId).Contains(targetUid))
                {
                    Log(s, card.cardName + " ไม่มีผลกับ " + UnitLabel(s, t), LogKind.Play, player);
                    return;
                }
            }
            switch (card.effectKind)
            {
                case EffectKind.SummonToken:
                {
                    if (card.effectCard == null || !s.Cards.TryGet(card.effectCard.cardId, out var tokenCard) || !tokenCard.IsUnitCard) return;
                    int r, c;
                    if (a != null && a.HasCell && CanPlace(s, player, a.R, a.C)) { r = a.R; c = a.C; }
                    else
                    {
                        // nobody picked a cell: one of the free cells of the player's side, with the game's own random numbers
                        var cells = PlaceCells(s, player);
                        if (cells.Count == 0) { Log(s, card.cardName + ": " + NoFreeCellReason, LogKind.Play, player); return; }
                        var cell = cells[s.Rng.NextInt(cells.Count)];
                        r = cell.r; c = cell.c;
                    }
                    var u = MakeUnit(s, player, UnitKind.Monster, tokenCard, new CardInstance(s.NextIid++, tokenCard.cardId), r, c);
                    u.Token = tokenCard.token;
                    Log(s, tokenCard.cardName + " ของ " + p.Name + " ลงสนามที่ " + CellName(r, c), LogKind.Summon, player);
                    Emit(s, new GameEvent { Type = GameEventType.Summon, R = r, C = c });
                    EnterBoard(s, u, EnterSource.Effect, null);   // no Show off; the Field card acts on it as on any unit
                    break;
                }
                case EffectKind.ShopBonus:
                    p.BuyBonus = Math.Max(0, card.effectAmount);   // not added to one that waits
                    Log(s, "การซื้อของครั้งถัดไปของ " + p.Name + " ได้ไอเทมเพิ่มอีก " + p.BuyBonus + " ชิ้น", LogKind.Shop, player);
                    break;
                case EffectKind.AddShopItem:
                {
                    if (!s.Rules.ItemShop || card.effectCard == null || !s.Cards.TryGet(card.effectCard.cardId, out var item)) return;
                    if (s.Shop.Exists(x => !x.Sold && x.Item.Cid == item.cardId))
                    {
                        // one is on sale already: G instead
                        p.Gold += Math.Max(0, card.effectAmount);
                        var soul = s.Units[p.SoulUid];
                        Log(s, "ร้านค้ามี " + item.cardName + " อยู่แล้ว · " + p.Name + " ได้ " + card.effectAmount + " G (มี " + p.Gold + " G)", LogKind.Shop, player);
                        Emit(s, new GameEvent { Type = GameEventType.Gold, R = soul.Row, C = soul.Col, Uid = soul.Uid, Player = player, Amount = card.effectAmount });
                    }
                    else
                    {
                        // one more place in the shop that is open, past Rules.ShopSize if need be
                        var slot = new ShopSlot { Item = new CardInstance(s.NextIid++, item.cardId), Price = item.Price };
                        s.Shop.Add(slot);
                        s.ShopAdded++;
                        Log(s, p.Name + " เพิ่ม " + item.cardName + " " + item.Price + " G ลงร้านค้า", LogKind.Shop, player);
                        Emit(s, new GameEvent { Type = GameEventType.ShopSlotAdded, Player = player, Iid = slot.Item.Iid, Cid = item.cardId, Amount = item.Price });
                    }
                    break;
                }
                case EffectKind.KillGoldBonus:
                    p.GoldPerKillBonus = s.Rules.KillGoldBonusStacks ? p.GoldPerKillBonus + card.effectAmount : Math.Max(p.GoldPerKillBonus, card.effectAmount);
                    Log(s, "ตลอดเกมนี้ " + p.Name + " ได้ G เพิ่ม " + p.GoldPerKillBonus + " จากการสังหารแต่ละครั้ง", LogKind.Shop, player);
                    break;
                case EffectKind.ReturnToHand:
                    ReturnUnit(s, t, card.cardName);
                    break;
                case EffectKind.DestroyHealSoul:
                {
                    // destroyed, not hit: no trap that waits for a hit, no G. Its card goes to the Killed zone and its Killed effect happens
                    int hp = t.Hp;
                    Log(s, p.Name + " ทำลาย " + t.Name + " ด้วย " + card.cardName, LogKind.Play, player);
                    DestroyUnit(s, t, -1, p.SoulUid);
                    HealSoul(s, player, hp);
                    break;
                }
                case EffectKind.MoveBehindBoss:
                {
                    if (!BehindBossCell(s, player, out int r, out int c)) return;
                    MoveByCard(s, t, r, c, card.cardName);
                    break;
                }
                case EffectKind.MoveBeforeSoul:
                {
                    if (!BeforeSoulCell(s, player, out int r, out int c)) return;
                    MoveByCard(s, t, r, c, card.cardName);
                    break;
                }
                case EffectKind.BuffMaxHp:
                    Buff(s, t, 0, card.effectAmount);
                    if (s.Rules.BuffCountsAsHeal && card.effectAmount > 0) NoteHeal(s);
                    break;
                case EffectKind.DamageByHeals:
                    // ordinary damage (field bonus, shield, traps that wait for a hit); a Soul is left with 1 HP at least
                    ApplyDamage(s, targetUid, s.HealCount, card.cardName, p.SoulUid, soulFloor: 1);
                    break;
                case EffectKind.GainMaxD:
                {
                    int gain = Math.Max(0, card.effectAmount);
                    p.MaxDBonus += gain;
                    p.MaxD += gain;
                    int cap = MaxDCapOf(s, player);
                    if (cap > 0 && p.MaxD > cap) p.MaxD = cap;
                    if (s.Rules.MaxDGainRefills) p.D = Math.Min(p.MaxD, p.D + gain);
                    Log(s, "D สูงสุดของ " + p.Name + " เพิ่ม " + gain + " → " + p.MaxD, LogKind.Play, player);
                    break;
                }
                case EffectKind.HealRoot:
                {
                    int before = t.Hp; t.Hp = Math.Min(t.MaxHp, t.Hp + Math.Max(0, card.effectAmount));
                    Log(s, UnitLabel(s, t) + " ฟื้นฟู " + (t.Hp - before) + " HP → " + t.Hp + "/" + t.MaxHp, LogKind.Heal, player);
                    Emit(s, new GameEvent { Type = GameEventType.Heal, R = t.Row, C = t.Col, Amount = t.Hp - before, Uid = t.Uid });
                    if (t.Hp > before) NoteHeal(s);
                    GiveStatus(s, t.Uid, CardKeyword.Root, card.cardName);
                    break;
                }
                case EffectKind.Duel:
                    Duel(s, p, card);
                    break;
                // Move Randomly, Reflect Attack: what a trap does in the middle of a move or an attack; nothing anywhere else
            }
        }

        // ---------- Duel (Kill or be Killed, 2026-12-30) ----------
        // The card can be used all the same (the owner's ruling of 2026-12-30); these are the lines of the log that say why nothing happened
        public const string DuelNoMonstersNote = "ไม่มีมอนสเตอร์ครบทั้งสองฝั่ง ไม่มีอะไรเกิดขึ้น";
        public const string DuelNoAttackerNote = "ไม่มีมอนสเตอร์ที่มีพลังโจมตี";
        /// <summary>The most hits one Duel deals. A guard only: a duel in which a hit can hurt ends long before.</summary>
        public const int DuelHitLimit = 200;

        /// <summary>The monsters and bosses of player p on the board, by uid: what a Duel picks from. Never a Soul.</summary>
        public static List<Unit> MonstersOf(GameState s, int p)
        {
            var list = new List<Unit>();
            foreach (var u in s.Units.Values) if (u.Owner == p && !u.IsSoul) list.Add(u);
            list.Sort((a, b) => a.Uid.CompareTo(b.Uid));   // by uid, whatever order the units were stored in: one seed picks the same unit
            return list;
        }

        // how many monsters and bosses stand on the board: one fewer, and a monster has died
        private static int MonsterCount(GameState s)
        {
            int n = 0;
            foreach (var u in s.Units.Values) if (!u.IsSoul) n++;
            return n;
        }

        /// <summary>
        /// Duel: the two sides hit in turn, the player's own first, until a monster has died. Every
        /// hit picks a monster of the side whose hit it is and, as its target, a monster of the other
        /// side, both with the game's own random numbers (a seed replays the same; nobody picks, so
        /// Fear and Famous do not count): the owner's ruling of 2026-12-30. Without
        /// Rules.DuelRepicksEachHit the two monsters picked for the first hit fight it out.
        /// A hit is the ATK of this moment as ordinary damage from the unit (field bonus, a trap
        /// that waits for a hit, G for the kill, the Killed effect once the card is done). It is an
        /// attack for the opponent's traps (Attack, Targeted), one trap for the whole card as for any
        /// event; a trap may send it to another unit, and the duel is over as soon as any monster
        /// has died. It is not the action of the unit: one that has just been summoned, has acted or
        /// may not attack hits all the same and may still act afterwards; whatever stands between
        /// the two does not count, and a unit with Attack All hits only the one it fights.
        /// A monster whose ATK is 0 right now never attacks from this effect, whatever the field adds
        /// (the owner's ruling of 2026-12-30): it is not picked as the attacker, and a side that has
        /// only such monsters loses its hit, so the other side hits again. It can still be the
        /// target. The card can always be used: when a side has no monster, or no monster on the
        /// board has ATK, nothing happens (the owner's ruling of 2026-12-30).
        /// </summary>
        private static void Duel(GameState s, PlayerState p, CardDefinition card)
        {
            int me = p.Idx, foe = 1 - me;
            var mine = MonstersOf(s, me);
            var theirs = MonstersOf(s, foe);
            if (mine.Count == 0 || theirs.Count == 0) { Log(s, card.cardName + ": " + DuelNoMonstersNote, LogKind.Play, me); return; }
            bool repick = s.Rules.DuelRepicksEachHit;
            Unit x = null, y = null;
            if (!repick)
            {
                x = mine[s.Rng.NextInt(mine.Count)];
                y = theirs[s.Rng.NextInt(theirs.Count)];
                Log(s, card.cardName + ": " + UnitLabel(s, x) + " สู้กับ " + UnitLabel(s, y), LogKind.Play, me);
            }
            int monsters = MonsterCount(s), side = me;
            bool fought = false;
            for (int hit = 0; hit < DuelHitLimit; hit++)
            {
                // nothing has died, so both sides still have what they had. Only a monster with ATK
                // above 0 right now attacks (the owner's ruling of 2026-12-30); any monster is a target
                var from = repick ? MonstersOf(s, side) : new List<Unit> { side == me ? x : y };
                var to = repick ? MonstersOf(s, 1 - side) : new List<Unit> { side == me ? y : x };
                var able = from.FindAll(u => EffectiveAtk(s, u) > 0);
                if (able.Count == 0)
                {
                    // this side has nobody to hit with: its hit is passed over, and with nobody on the other side either it is over
                    if (!to.Exists(u => EffectiveAtk(s, u) > 0))
                    {
                        Log(s, card.cardName + ": " + DuelNoAttackerNote + (fought ? " การต่อสู้จบลง" : " ไม่มีอะไรเกิดขึ้น"), LogKind.Play, me);
                        return;
                    }
                    side = 1 - side;
                    continue;
                }
                Unit attacker = able[repick ? s.Rng.NextInt(able.Count) : 0], target = to[repick ? s.Rng.NextInt(to.Count) : 0];
                Log(s, attacker.Name + " ของ " + s.Players[attacker.Owner].Name + " โจมตี " + target.Name + " (" + s.Players[target.Owner].Name + ")", LogKind.Attack, attacker.Owner);
                Emit(s, new GameEvent { Type = GameEventType.Attack, FromR = attacker.Row, FromC = attacker.Col, ToR = target.Row, ToC = target.Col });
                fought = true;
                // keywords: Trap. As for an attack: a trap of the other side may stop the hit or send it elsewhere
                var goesOn = AttackTraps(s, attacker, target);
                if (s.Winner.HasValue) return;
                if (goesOn != null && s.GetUnit(attacker.Uid) != null && s.GetUnit(goesOn.Uid) != null)
                    ApplyDamage(s, goesOn.Uid, EffectiveAtk(s, attacker), attacker.Name, attacker.Uid);
                if (s.Winner.HasValue || MonsterCount(s) < monsters) return;
                side = 1 - side;
            }
        }

        // a card effect puts a unit on another cell: not a move of the unit (it has not acted, no trap waits for it)
        private static void MoveByCard(GameState s, Unit u, int r, int c, string sourceName)
        {
            string from = CellName(u.Row, u.Col);
            Relocate(s, u, r, c);
            Log(s, UnitLabel(s, u) + " ย้าย " + from + " → " + CellName(r, c) + " จาก " + sourceName, LogKind.Move, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.Move, R = r, C = c, Uid = u.Uid });
        }

        /// <summary>
        /// Return To Hand: the unit leaves the board and its card goes back to the hand of its owner,
        /// as new (what it had on the board is gone). A boss goes back to its zone, face up, and can
        /// be summoned again; a token is gone from the game. Not a death: no Killed zone, no Killed
        /// effect, no G.
        /// </summary>
        private static void ReturnUnit(GameState s, Unit u, string sourceName)
        {
            var owner = s.Players[u.Owner];
            int r = u.Row, c = u.Col;
            RemoveUnit(s, u.Uid);
            string where;
            if (u.Token) where = "หายไปจากเกม (โทเคน)";
            else if (u.Kind == UnitKind.Boss) { owner.Boss.Summoned = false; where = "กลับไปโซน Boss"; }
            else { owner.Hand.Add(new CardInstance(u.Iid, u.Cid)); where = "กลับขึ้นมือ"; }
            Log(s, u.Name + " ของ " + owner.Name + " " + where + " จาก " + sourceName, LogKind.Play, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.ReturnToHand, R = r, C = c, Uid = u.Uid, Player = u.Owner, Iid = u.Iid, Cid = u.Cid, Boss = u.Kind == UnitKind.Boss });
        }

        /// <summary>
        /// A monster or boss leaves the board destroyed: its card goes to the Killed zone (a token
        /// is gone from the game, Rules.TokensToKilled), the killer gets G for it and its Killed
        /// effect waits for the end of the action. Damage that takes the last HP ends here, and so
        /// does a card that destroys a unit outright.
        /// </summary>
        /// <param name="killer">the player who gets G for it; -1 = nobody</param>
        /// <param name="sourceUid">the unit that did it, for a Killed effect that acts on its killer; 0 = none</param>
        private static void DestroyUnit(GameState s, Unit u, int killer, int sourceUid)
        {
            var owner = s.Players[u.Owner];
            RemoveUnit(s, u.Uid);
            bool gone = u.Token && !s.Rules.TokensToKilled;
            if (!gone) owner.Killed.Add(new CardInstance(u.Iid, u.Cid));
            if (u.Kind == UnitKind.Boss) owner.Boss.Dead = true;
            Log(s, u.Name + " ของ " + owner.Name + (gone ? " ถูกทำลาย (โทเคน: หายไปจากเกม)" : " ถูกทำลาย → Killed zone"), LogKind.Kill, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.Kill, R = u.Row, C = u.Col, Uid = u.Uid });
            GiveKillGold(s, killer, u);
            QueueKilled(s, u, sourceUid);
        }

        // ---------- keywords: Show off, Killed, Trap — the moments a card's effect happens by itself ----------
        /// <summary>
        /// The units an effect acts on when nobody is there to pick (Killed, a trap), by the Auto
        /// Target of the card. Always units the effect can act on (LegalTargets); nobody picks, so
        /// Fear and Famous do not count. Empty when the effect needs no target, or finds none.
        /// Random draws with the game's own random numbers, so a seed replays the same.
        /// </summary>
        /// <param name="triggerUid">the unit that caused it: the one that killed the unit, the one that sprang the trap; 0 = none</param>
        private static List<int> AutoTargets(GameState s, int player, CardDefinition card, int triggerUid)
        {
            var result = new List<int>();
            if (!card.EffectNeedsTarget) return result;
            var legal = LegalTargets(s, player, card.cardId);
            if (legal.Count == 0) return result;
            int one = GameAction.NoTarget;
            switch (card.autoTarget)
            {
                case AutoTarget.TriggerUnit: one = triggerUid; break;
                case AutoTarget.EnemySoul: one = s.Players[1 - player].SoulUid; break;
                case AutoTarget.OwnSoul: one = s.Players[player].SoulUid; break;
                case AutoTarget.All: return legal;
                default: one = legal[s.Rng.NextInt(legal.Count)]; break;
            }
            if (legal.Contains(one)) result.Add(one);
            return result;
        }

        /// <summary>The effect of a card that happens by itself, on the units AutoTargets found for it. A unit that is gone by its turn is left alone.</summary>
        private static void ApplyAutoEffect(GameState s, int player, CardDefinition card, List<int> targets)
        {
            if (!card.EffectNeedsTarget) { ApplyEffect(s, player, card, GameAction.NoTarget); return; }
            foreach (int uid in targets)
            {
                if (s.Winner.HasValue) break;
                ApplyEffect(s, player, card, uid);
            }
        }

        /// <summary>
        /// Show off: the unit has just come in by a normal summon. Its player picked the target and,
        /// for a Choose one, the entry with the cell. The single effect of the card comes first
        /// (the Show off box is ticked), then the Show Off entries of its Effects list.
        /// </summary>
        private static void TriggerShowOff(GameState s, int player, CardDefinition card, Unit u, int targetUid, int choice)
        {
            if (!HasKeyword(s, u, CardKeyword.ShowOff) || s.Winner.HasValue) return;
            bool single = card.SingleEffectOn(CardKeyword.ShowOff), listed = card.HasEffects(CardEffectKind.ShowOff);
            if (!single && !listed) return;
            Emit(s, new GameEvent { Type = GameEventType.KeywordTrigger, R = u.Row, C = u.Col, Uid = u.Uid, Keyword = CardKeyword.ShowOff, Cid = u.Cid, Choice = choice });
            if (single && card.EffectNeedsTarget && !ValidTargets(s, player, card.cardId).Contains(targetUid))
            {
                Log(s, "Show off ของ " + card.cardName + ": ไม่มีเป้าหมาย", LogKind.Keyword, player);
                if (!listed) return;
                single = false;
            }
            Log(s, "Show off ของ " + card.cardName + " ทำงาน", LogKind.Keyword, player);
            if (single)
            {
                // keywords: Trap. A target picked for a Show off may turn up a trap of the other side first
                // (Targeted; the owner's ruling of 2026-12-21: Show off counts as a card effect)
                int target = targetUid;
                if (card.EffectNeedsTarget && s.Rules.RetargetOnCardEffects) target = TargetedTraps(s, target, u.Uid);
                ApplyEffect(s, player, card, target, u.Uid);
            }
            if (listed && !s.Winner.HasValue) RunEffects(s, u, card, CardEffectKind.ShowOff, choice);
        }

        /// <summary>
        /// Killed (a Deathrattle): the unit has just been destroyed and its card lies in the Killed
        /// zone. The effect of its card happens for its owner; the card's Auto Target says on whom.
        /// </summary>
        /// <remarks>
        /// Not called the moment the unit dies: the unit waits in the Killed queue until the action
        /// that destroyed it is over (GameEngine.Effects.cs). The single effect of the card comes
        /// first (the Killed box is ticked), then the On Killed entries of its Effects list.
        /// </remarks>
        /// <param name="killerUid">the unit whose damage destroyed it; the Soul of the player whose card or Soul skill did</param>
        private static void TriggerKilled(GameState s, Unit dead, int killerUid)
        {
            if (s.Winner.HasValue) return;
            // a Killed effect is an event of its own (keywords: Trap); the event it happens in goes on after it
            bool outer = s.TrapFired;
            s.TrapFired = false;
            try { TriggerKilledNow(s, dead, killerUid); }
            finally { s.TrapFired = outer; }
        }

        private static void TriggerKilledNow(GameState s, Unit dead, int killerUid)
        {
            var card = s.Cards[dead.Cid];
            bool single = card.SingleEffectOn(CardKeyword.Killed), listed = card.HasEffects(CardEffectKind.OnKilled);
            if (!single && !listed) return;
            Emit(s, new GameEvent { Type = GameEventType.KeywordTrigger, R = dead.Row, C = dead.Col, Uid = dead.Uid, Keyword = CardKeyword.Killed, Cid = dead.Cid });
            var targets = single ? AutoTargets(s, dead.Owner, card, killerUid) : null;
            if (single && card.EffectNeedsTarget && targets.Count == 0)
            {
                Log(s, "Killed ของ " + card.cardName + ": ไม่มีเป้าหมาย", LogKind.Keyword, dead.Owner);
                if (!listed) return;
                single = false;
            }
            Log(s, "Killed ของ " + card.cardName + " ทำงาน", LogKind.Keyword, dead.Owner);
            if (single) ApplyAutoEffect(s, dead.Owner, card, targets);
            if (listed && !s.Winner.HasValue) RunEffects(s, dead, card, CardEffectKind.OnKilled, GameAction.NoChoice);
        }

        // ---------- keywords: Trap ----------
        // A trap takes effect only in the turn of its owner's opponent, and one event turns up one
        // trap at most: the first of the owner's traps, in the order they were put down, that fits
        // what is happening (TRAPS.md part 2, for every trap: the owner's ruling of 2026-12-21).
        // The rest stay face down for the next event. GameState.TrapFired marks the event that has
        // had its trap; every event clears it as it begins (BeginTurn, Resolve, Attack, Move,
        // SoulSkill, TriggerKilled, a hit dealt outside an action).
        // Six conditions come after what they wait for and take the ordinary effects on the Auto
        // Target of the card (SpringTraps). Three come in the middle of it and change it, with the
        // effect kinds made for them: a hit on a monster or boss of the owner (Lethal Damage,
        // Damage, in ApplyDamage) and a unit of the owner picked as a target (Targeted: an attack,
        // the yellow Soul's shot, the purple Soul's ban, a card effect).

        /// <summary>
        /// The first trap of owner that fits, turned face up: out of the trap zone into the Actived
        /// zone (the Killed zone with Rules.SprungTrapToKilled), the TrapSprung event, the event marked
        /// as having had its trap. null when no trap may take effect now or none fits.
        /// </summary>
        private static CardInstance SpringFirst(GameState s, int owner, Func<CardDefinition, bool> fits)
        {
            if (s.Winner.HasValue || s.Current == owner || s.TrapFired) return null;
            var pl = s.Players[owner];
            foreach (var inst in pl.Traps)
            {
                if (!fits(s.Cards[inst.Cid])) continue;
                pl.Traps.Remove(inst);
                (s.Rules.SprungTrapToKilled ? pl.Killed : pl.Actived).Add(inst);
                s.TrapFired = true;
                Emit(s, new GameEvent { Type = GameEventType.TrapSprung, Player = owner, Iid = inst.Iid, Cid = inst.Cid });
                return inst;
            }
            return null;
        }

        // "กับดักของ คุณ ทำงาน: Protect from killing" — what follows says what it did
        private static string TrapWorks(GameState s, int owner, CardDefinition card) => "กับดักของ " + s.Players[owner].Name + " ทำงาน: " + card.cardName;

        // a trap whose effect has nothing to do at the moment it took effect: turned up and lost
        private static void TrapDoesNothing(GameState s, int owner, CardDefinition card)
        {
            Log(s, "กับดักของ " + s.Players[owner].Name + " เปิดออก: " + card.cardName + " (ไม่มีผล)", LogKind.Keyword, owner);
        }

        /// <summary>
        /// Trap: something has just happened in the turn of the other player. The first trap this
        /// player put down that waits for it (the Trap Condition of its card) takes effect and goes
        /// to the Actived zone; the card's Auto Target says on whom. The other traps stay face down.
        /// Nothing, when the event has had its trap already.
        /// </summary>
        /// <param name="when">what happened</param>
        /// <param name="triggerUid">the unit that did it: the one summoned, attacking or moved; for the rest the Soul of the player whose turn it is</param>
        private static void SpringTraps(GameState s, int owner, TrapCondition when, int triggerUid)
        {
            RunKilledQueue(s);   // what has just happened is settled first: the Killed effects of what it destroyed
            var inst = SpringFirst(s, owner, c => c.trapCondition == when);
            if (inst != null) TrapEffect(s, owner, inst, triggerUid);
        }

        // the effect of a trap that took effect after what it waited for: its Effect Kind on its Auto Target
        private static void TrapEffect(GameState s, int owner, CardInstance inst, int triggerUid)
        {
            var pl = s.Players[owner];
            var card = s.Cards[inst.Cid];
            if (card.EffectInterrupts) { TrapDoesNothing(s, owner, card); return; }   // nothing is left to change after the fact
            var targets = AutoTargets(s, owner, card, triggerUid);
            if (!card.HasEffect || (card.EffectNeedsTarget && targets.Count == 0))
            {
                Log(s, "กับดักของ " + pl.Name + " เปิดออก: " + card.cardName + (card.HasEffect ? " (ไม่มีเป้าหมาย)" : ""), LogKind.Keyword, owner);
                return;
            }
            Log(s, TrapWorks(s, owner, card), LogKind.Keyword, owner);
            ApplyAutoEffect(s, owner, card, targets);
            RunKilledQueue(s);   // and so is the trap, before what it came before goes on
        }

        /// <summary>
        /// Targeted: the unit targetUid has been picked as the target of what the player whose turn it
        /// is does (a card effect, the yellow Soul's shot, the purple Soul's ban; an attack goes through
        /// AttackTraps). A trap of the unit's owner that waits for that may send it elsewhere. Returns
        /// the unit it lands on: targetUid, or the one Retarget Random picked.
        /// </summary>
        /// <param name="sourceUid">the unit that does it (the Soul that uses its skill, the unit whose Show off it is); 0 = a card</param>
        private static int TargetedTraps(GameState s, int targetUid, int sourceUid)
        {
            var target = s.GetUnit(targetUid);
            if (target == null) return targetUid;
            int owner = target.Owner;
            var inst = SpringFirst(s, owner, c => TargetedFits(s, c, owner, target, sourceUid));
            return inst == null ? targetUid : Retarget(s, owner, s.Cards[inst.Cid], target, sourceUid).Uid;
        }

        /// <summary>
        /// The moment an attack has found its target, before the damage: a trap of the other side
        /// that waits for an attack (it acts after the fact on its Auto Target, Trigger Unit the
        /// attacker) or for a unit of its own to be targeted (Retarget Random), the first of them in
        /// the order they were put down. Returns the unit the attack goes on at.
        /// </summary>
        private static Unit AttackTraps(GameState s, Unit attacker, Unit target)
        {
            RunKilledQueue(s);   // as SpringTraps: what has just happened is settled first
            int owner = 1 - attacker.Owner;
            var inst = SpringFirst(s, owner, c => c.trapCondition == TrapCondition.Attack || TargetedFits(s, c, owner, target, attacker.Uid));
            if (inst == null) return target;
            var card = s.Cards[inst.Cid];
            if (card.trapCondition == TrapCondition.Targeted) return Retarget(s, owner, card, target, attacker.Uid);
            if (card.effectKind == EffectKind.ReflectAttack) { ReflectAttack(s, owner, card, attacker); return null; }
            TrapEffect(s, owner, inst, attacker.Uid);
            return target;
        }

        // Reflect Attack (It's you!): the attack does not happen. The attacker has used its action and takes
        // its own ATK of this moment as ordinary damage; the owner of the trap gets the G when it dies of it
        private static void ReflectAttack(GameState s, int owner, CardDefinition card, Unit attacker)
        {
            Log(s, TrapWorks(s, owner, card) + " · " + UnitLabel(s, attacker) + " โจมตีตัวเองแทน", LogKind.Keyword, owner);
            ApplyDamage(s, attacker.Uid, EffectiveAtk(s, attacker), attacker.Name, s.Players[owner].SoulUid);
        }

        /// <summary>
        /// Before Move (Trap hole): the unit is about to walk to (r, c), one of cells. A trap of the
        /// other side that waits for that sends it to another of those cells at random (Move Randomly):
        /// never the one it picked while there is another, with the game's own random numbers. Returns
        /// the cell it goes to. For a monster's or boss's move and the walk of a red, yellow or purple
        /// Soul (Rules.BeforeMoveTrapsOnSouls); not for the jump of the cyan Soul, nor for a card that moves a unit.
        /// </summary>
        private static (int r, int c) BeforeMoveTraps(GameState s, Unit u, int r, int c, List<(int r, int c)> cells)
        {
            if (u.IsSoul && !s.Rules.BeforeMoveTrapsOnSouls) return (r, c);
            int owner = 1 - u.Owner;
            var inst = SpringFirst(s, owner, x => x.trapCondition == TrapCondition.BeforeMove);
            if (inst == null) return (r, c);
            var card = s.Cards[inst.Cid];
            var pool = new List<(int r, int c)>(cells);
            pool.Remove((r, c));
            // nowhere else to go: the trap is turned up and lost, the unit goes where it meant to
            if (card.effectKind != EffectKind.MoveRandomly || pool.Count == 0) { TrapDoesNothing(s, owner, card); return (r, c); }
            var to = pool[s.Rng.NextInt(pool.Count)];
            Log(s, TrapWorks(s, owner, card) + " · " + UnitLabel(s, u) + " จะไป " + CellName(r, c) + " แต่ไป " + CellName(to.r, to.c) + " แทน", LogKind.Keyword, owner);
            Emit(s, new GameEvent { Type = GameEventType.MoveRedirected, Player = owner, Uid = u.Uid, R = to.r, C = to.c, FromR = r, FromC = c, ToR = to.r, ToC = to.c });
            return to;
        }

        // Targeted: a unit of the trap's owner is the target. Retarget Random needs another unit to send it to; without one the trap waits
        private static bool TargetedFits(GameState s, CardDefinition card, int owner, Unit target, int sourceUid)
        {
            if (card.trapCondition != TrapCondition.Targeted || target == null || target.Owner != owner) return false;
            return card.effectKind != EffectKind.RetargetRandom || RetargetPool(s, target.Uid, sourceUid).Count > 0;
        }

        /// <summary>
        /// The units Retarget Random picks from (TRAPS.md part 4.3): every unit on the board, both
        /// sides, both Souls, by uid; never the unit it was aimed at, and not the unit that does it
        /// (Rules.RetargetExcludesSource). Famous does not count, nor Fear unless Rules.RetargetSkipsFear:
        /// nobody picks.
        /// </summary>
        public static List<int> RetargetPool(GameState s, int fromUid, int sourceUid)
        {
            var pool = new List<int>();
            foreach (var u in s.Units.Values)
            {
                if (u.Uid == fromUid) continue;
                if (s.Rules.RetargetExcludesSource && u.Uid == sourceUid) continue;
                if (s.Rules.RetargetSkipsFear && HasKeyword(s, u, CardKeyword.Fear)) continue;
                pool.Add(u.Uid);
            }
            pool.Sort();   // by uid, whatever order the units were stored in: one seed picks the same unit
            return pool;
        }

        // Targeted has turned up the trap card of owner: Retarget Random picks the unit it goes to instead
        // (one number of the game's own random numbers, so a seed replays the same); any other effect does nothing
        private static Unit Retarget(GameState s, int owner, CardDefinition card, Unit from, int sourceUid)
        {
            var pool = card.effectKind == EffectKind.RetargetRandom ? RetargetPool(s, from.Uid, sourceUid) : null;
            if (pool == null || pool.Count == 0) { TrapDoesNothing(s, owner, card); return from; }
            var to = s.Units[pool[s.Rng.NextInt(pool.Count)]];
            Log(s, TrapWorks(s, owner, card) + " · เป้าหมายเปลี่ยนจาก " + UnitLabel(s, from) + " เป็น " + UnitLabel(s, to), LogKind.Keyword, owner);
            Emit(s, new GameEvent { Type = GameEventType.Retarget, Player = owner, Uid = to.Uid, R = to.Row, C = to.Col, FromUid = from.Uid,
                FromR = from.Row, FromC = from.Col, ToR = to.Row, ToC = to.Col });
            return to;
        }

        /// <summary>"Soul ของ บอท", "Froggit (คุณ)": a unit and its side, for a line of the log.</summary>
        public static string UnitLabel(GameState s, Unit u) => u.IsSoul ? "Soul ของ " + s.Players[u.Owner].Name : u.Name + " (" + s.Players[u.Owner].Name + ")";

        // Damage, Lethal Damage: a hit of total on u, a monster or boss of the trap's owner. A lethal one saves a boss only with Rules.TrapSavesBoss
        private static bool HitFits(GameState s, CardDefinition card, Unit u, int total)
        {
            if (card.trapCondition == TrapCondition.Damage) return true;
            return card.trapCondition == TrapCondition.LethalDamage && u.Hp - total <= 0 && (u.Kind != UnitKind.Boss || s.Rules.TrapSavesBoss);
        }

        // Cancel Damage Heal Full: the hit does nothing, and the unit gets all its HP back (max HP with what a Show off gave it)
        private static void CancelHit(GameState s, Unit u, CardDefinition card, int total)
        {
            int before = u.Hp;
            u.Hp = u.MaxHp;
            Log(s, TrapWorks(s, u.Owner, card) + " · ยกเลิกความเสียหาย " + total + " และ " + u.Name + " ฟื้นฟูเต็ม (" + u.Hp + "/" + u.MaxHp + ")", LogKind.Keyword, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.DamageCancelled, Player = u.Owner, R = u.Row, C = u.Col, Uid = u.Uid, Amount = total });
            if (u.Hp > before)
            {
                Emit(s, new GameEvent { Type = GameEventType.Heal, R = u.Row, C = u.Col, Amount = u.Hp - before, Uid = u.Uid });
                NoteHeal(s);
            }
        }

        /// <summary>
        /// Deals amount + field bonus to a unit; handles kills and the win condition. A Soul with a
        /// shield (green Soul) loses that much less. Returns the damage that reached the HP.
        /// </summary>
        /// <param name="sourceUid">the unit that dealt it, for a Killed effect that acts on its killer; 0 = none</param>
        /// <param name="fieldBonus">false: exactly amount, whatever the Field card adds (Damage Down To)</param>
        /// <param name="soulFloor">above 0: a Soul is left with that much HP at least, however much the hit is (Damage By Heals)</param>
        public static int ApplyDamage(GameState s, int uid, int amount, string sourceName, int sourceUid = 0, bool fieldBonus = true, int soulFloor = 0)
        {
            var u = s.GetUnit(uid); if (u == null) return 0;
            if (s.ActionDepth == 0) s.TrapFired = false;   // a hit dealt outside an action (a test, a tool) is an event of its own
            var source = s.GetUnit(sourceUid);
            int killer = source != null ? source.Owner : -1;   // read before the hit: the unit hit may be the source itself
            int bonus = fieldBonus ? FieldBonus(s) : 0;
            int total = amount + bonus;
            int absorbed = 0;
            if (u.Kind == UnitKind.Soul && ShieldOf(s, u) > 0 && total > 0)
            {
                absorbed = Math.Min(u.Shield, total);
                total -= absorbed;
                if (s.Rules.ShieldMode == ShieldMode.Pool) u.Shield -= absorbed;
            }
            if (u.IsSoul && soulFloor > 0) total = Math.Min(total, Math.Max(0, u.Hp - soulFloor));
            // keywords: Trap (TRAPS.md 4.1, 4.2). A hit on a monster or boss of the player whose turn it is
            // not: the first trap of its owner that waits for a hit (Damage) or a lethal one (Lethal Damage)
            // comes now, the damage known (the field bonus in it) and the HP not down yet. Never a Soul
            if (!u.IsSoul && total > 0)
            {
                var inst = SpringFirst(s, u.Owner, c => HitFits(s, c, u, total));
                var guard = inst != null ? s.Cards[inst.Cid] : null;
                if (guard != null && guard.effectKind == EffectKind.CancelDamageHealFull) { CancelHit(s, u, guard, total); return 0; }
                if (guard != null && guard.effectKind == EffectKind.SurviveAt && u.Hp - total <= 0)
                {
                    // the unit lives on with Effect Amount HP (at least 1): no Killed zone, no Killed effect, no G for the hit
                    int keep = Math.Min(u.MaxHp, Math.Max(1, guard.effectAmount));
                    Log(s, TrapWorks(s, u.Owner, guard) + " · " + u.Name + " เหลือ HP " + keep, LogKind.Keyword, u.Owner);
                    return HitAndKeep(s, u, total, keep, amount, bonus, sourceName);
                }
                if (guard != null) TrapDoesNothing(s, u.Owner, guard);
            }
            u.Hp = Math.Max(0, u.Hp - total);
            var owner = s.Players[u.Owner];
            // "1 [3 กันได้ 2]", "3 [2+1 Field]", "1 [2+1 Field กันได้ 2]"
            string detail = bonus != 0 ? amount + "+" + bonus + " Field" : (absorbed > 0 ? (total + absorbed).ToString() : "");
            if (absorbed > 0) detail += " กันได้ " + absorbed;
            Log(s, u.Name + " (" + owner.Name + ") รับความเสียหาย " + total + (detail.Length > 0 ? " [" + detail + "]" : "")
                + " จาก " + sourceName + " → HP " + u.Hp, LogKind.Damage, u.Owner);
            if (absorbed > 0)
            {
                Emit(s, new GameEvent { Type = GameEventType.Shield, R = u.Row, C = u.Col, Uid = uid, Absorbed = absorbed });
                if (u.Shield <= 0)
                {
                    // the pool is used up: gone until the skill is used again
                    u.Shield = 0; u.ShieldUntil = 0;
                    Emit(s, new GameEvent { Type = GameEventType.StatusEnd, R = u.Row, C = u.Col, Uid = uid, Status = UnitStatus.Shield });
                }
            }
            // a hit the shield took whole shows as the shield, not as "-0"
            if (total > 0 || absorbed == 0)
                Emit(s, new GameEvent { Type = GameEventType.Damage, R = u.Row, C = u.Col, Amount = total, Uid = uid });
            if (u.Hp <= 0)
            {
                if (u.Kind == UnitKind.Soul)
                {
                    s.Winner = 1 - u.Owner;
                    s.Phase = Phase.Over;
                    Log(s, "Soul ของ " + owner.Name + " แตกสลาย! " + s.Players[s.Winner.Value].Name + " ชนะ", LogKind.Over);
                }
                else DestroyUnit(s, u, killer, sourceUid);
            }
            if (total > 0) NoteHpChange(s);   // after the lines of the hit and of the kill
            if (s.ActionDepth == 0) RunKilledQueue(s);   // damage dealt outside an action (a test, a tool): nothing else follows
            return total;
        }

        // Survive At (keywords: Trap): the hit as it was dealt, its line in the log and its number over the
        // cell, and the unit left with keep HP instead of dying. Returns the HP it lost
        private static int HitAndKeep(GameState s, Unit u, int total, int keep, int amount, int bonus, string sourceName)
        {
            int before = u.Hp;
            u.Hp = keep;
            string detail = bonus != 0 ? " [" + amount + "+" + bonus + " Field]" : "";
            Log(s, u.Name + " (" + s.Players[u.Owner].Name + ") รับความเสียหาย " + total + detail + " จาก " + sourceName + " → HP " + u.Hp, LogKind.Damage, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.Damage, R = u.Row, C = u.Col, Amount = total, Uid = u.Uid });
            if (u.Hp != before) NoteHpChange(s);
            if (s.ActionDepth == 0) RunKilledQueue(s);
            return Math.Max(0, before - u.Hp);
        }

        // ---------- fight phase ----------
        public const string JustSummonedReason = "เพิ่งถูกอัญเชิญเทิร์นนี้ ยังเคลื่อนที่/โจมตีไม่ได้";

        /// <summary>
        /// "" when the unit may act now: move or attack, one of the two a turn. A unit summoned this
        /// turn may not, unless it has Swift (keywords: Swift).
        /// </summary>
        public static string WhyCannotAct(GameState s, Unit u)
        {
            if (u == null) return "ไม่พบยูนิต";
            if (u.Kind == UnitKind.Soul) return "Soul ใช้สกิล Soul แทนการเคลื่อนที่/โจมตีแบบมอนสเตอร์";
            if (u.Owner != s.Current) return "ไม่ใช่ยูนิตของผู้เล่นปัจจุบัน";
            if (s.Phase != Phase.Fight) return "ทำได้เฉพาะใน Fight phase";
            if (u.SummonedTurn == s.TurnNumber && !HasKeyword(s, u, CardKeyword.Swift)) return JustSummonedReason;
            if (u.Acted) return "ยูนิตนี้ทำการไปแล้วในเทิร์นนี้ (1 อย่างต่อเทิร์น)";
            return "";
        }

        public static bool CanUnitAct(GameState s, Unit u) => string.IsNullOrEmpty(WhyCannotAct(s, u));

        public static List<(int r, int c)> MoveCells(GameState s, int uid)
        {
            var result = new List<(int r, int c)>();
            var u = s.GetUnit(uid);
            if (u == null || u.Kind == UnitKind.Soul || !CanChangePosition(s, uid)) return result;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (s.Board[r, c] != 0) continue;
                    if (Cheb(u.Row, u.Col, r, c) > MoveRange) continue;
                    if (!s.Rules.AllowCrossing && !InOwnZone(u.Owner, r)) continue;
                    result.Add((r, c));
                }
            return result;
        }

        /// <summary>The cells the Soul of player p can walk to with its skill. The old name of SoulWalkCells.</summary>
        public static List<(int r, int c)> SoulMoveCells(GameState s, int p) => SoulWalkCells(s, p);

        public static ActionResult Move(GameState s, int uid, int r, int c)
        {
            s.TrapFired = false;   // one move is one event (keywords: Trap)
            s.ActionDepth++;
            try { return MoveNow(s, uid, r, c); }
            finally { EndAction(s); }
        }

        private static ActionResult MoveNow(GameState s, int uid, int r, int c)
        {
            var u = s.GetUnit(uid);
            if (!CanUnitAct(s, u)) return Fail(WhyCannotAct(s, u));
            if (!CanChangePosition(s, uid)) return Fail(u.Name + " " + WhyCannotChangePosition(s, uid));
            if (!MoveCells(s, uid).Contains((r, c))) return Fail("เคลื่อนที่ไปช่องนี้ไม่ได้");
            string from = CellName(u.Row, u.Col);
            (r, c) = BeforeMoveTraps(s, u, r, c, MoveCells(s, uid));   // keywords: Trap (Before Move): it may end up elsewhere
            Relocate(s, u, r, c); u.Acted = true;
            Log(s, u.Name + " ของ " + Cur(s).Name + " เคลื่อนที่ " + from + " → " + CellName(r, c), LogKind.Move, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.Move, R = r, C = c });
            SpringTraps(s, 1 - u.Owner, TrapCondition.Move, uid);
            return Ok();
        }

        /// <summary>First enemy unit straight ahead of a unit of player p standing at (r,c). Own units never block unless FriendlyBlock.</summary>
        public static Unit FindAttackTargetFrom(GameState s, int p, int r, int c)
        {
            int dir = Forward(p);
            int rr = r + dir;
            while (InBounds(rr, c))
            {
                int t = s.Board[rr, c];
                if (t != 0)
                {
                    var tu = s.Units[t];
                    if (tu.Owner != p) return tu;
                    if (s.Rules.FriendlyBlock) return null;
                }
                if (s.Rules.AttackMode == AttackMode.Adjacent) return null;
                rr += dir;
            }
            return null;
        }

        public static Unit FindAttackTarget(GameState s, int uid)
        {
            var u = s.GetUnit(uid);
            if (u == null || u.Kind == UnitKind.Soul) return null;
            return FindAttackTargetFrom(s, u.Owner, u.Row, u.Col);
        }

        /// <summary>Cells covered by the attack line of a unit, up to and including the first blocker/target.</summary>
        public static List<(int r, int c)> AttackPath(GameState s, int uid)
        {
            var cells = new List<(int r, int c)>();
            var u = s.GetUnit(uid); if (u == null) return cells;
            int dir = Forward(u.Owner);
            int rr = u.Row + dir;
            while (InBounds(rr, u.Col))
            {
                cells.Add((rr, u.Col));
                int t = s.Board[rr, u.Col];
                if (t != 0)
                {
                    var tu = s.Units[t];
                    if (tu.Owner != u.Owner || s.Rules.FriendlyBlock) break;
                }
                if (s.Rules.AttackMode == AttackMode.Adjacent) break;
                rr += dir;
            }
            return cells;
        }

        public static ActionResult Attack(GameState s, int uid)
        {
            s.TrapFired = false;   // one attack is one event, from its target to its damage (keywords: Trap)
            s.ActionDepth++;
            try { return AttackNow(s, uid); }
            finally { EndAction(s); }
        }

        private static ActionResult AttackNow(GameState s, int uid)
        {
            var u = s.GetUnit(uid);
            // the card of the unit may forbid the attack and nothing else (a Cannot Attack entry): it can still move
            string why = WhyCannotAttack(s, u);
            if (!string.IsNullOrEmpty(why)) return Fail(why);
            if (AttacksAll(s, u)) return AttackAllNow(s, u);
            var t = FindAttackTarget(s, uid);
            if (t == null) return Fail("ไม่มีเป้าหมายในแนวข้างหน้า");
            u.Acted = true;
            Log(s, u.Name + " ของ " + Cur(s).Name + " โจมตี " + t.Name + " (" + s.Players[t.Owner].Name + ")", LogKind.Attack, u.Owner);
            Emit(s, new GameEvent { Type = GameEventType.Attack, FromR = u.Row, FromC = u.Col, ToR = t.Row, ToC = t.Col });
            // keywords: Trap. A trap that waits for an attack, or for a unit of its owner to be targeted,
            // comes before the damage: the attack goes on only while the attacker and what it attacks are
            // both still there, at another unit when Retarget Random sent it there
            var goesOn = AttackTraps(s, u, t);
            if (goesOn == null) return ActionResult.Success(target: t.Uid);   // Reflect Attack: the attack did not happen
            t = goesOn;
            if (s.Winner.HasValue) return ActionResult.Success(target: t.Uid);
            if (s.GetUnit(uid) == null || s.GetUnit(t.Uid) == null)
            {
                Log(s, "การโจมตีของ " + u.Name + " ไม่เกิดขึ้น", LogKind.Attack, u.Owner);
                return ActionResult.Success(target: t.Uid);
            }
            // the ATK of this moment: its card's, what a Show off gave it, and the Atk Mods that count now
            ApplyDamage(s, t.Uid, EffectiveAtk(s, u), u.Name, uid);
            return ActionResult.Success(target: t.Uid);
        }

        public const string NothingToAttackAllReason = "ไม่มียูนิตอื่นบนสนามให้โจมตี";

        /// <summary>
        /// The attack of a unit whose card has an Attack All entry (Toriel): every other monster and
        /// boss on the board takes its ATK, those of its own side too; no Soul is hit, and it needs
        /// nothing in the line ahead of it. The ATK is the one of the moment the attack begins, the
        /// same for every unit; the Killed effects of what it destroys happen after the last hit.
        /// </summary>
        private static ActionResult AttackAllNow(GameState s, Unit u)
        {
            var targets = AttackTargets(s, u);
            if (targets.Count == 0) return Fail(NothingToAttackAllReason);
            int uid = u.Uid, first = targets[0].Uid;
            u.Acted = true;
            Log(s, u.Name + " ของ " + Cur(s).Name + " โจมตียูนิตทั้งหมดบนสนาม (" + targets.Count + " ตัว)", LogKind.Attack, u.Owner);
            foreach (var t in targets)
                Emit(s, new GameEvent { Type = GameEventType.Attack, FromR = u.Row, FromC = u.Col, ToR = t.Row, ToC = t.Col });
            // a trap that waits for an attack comes before the damage, as with any attack
            RunKilledQueue(s);
            var trap = SpringFirst(s, 1 - u.Owner, x => x.trapCondition == TrapCondition.Attack);
            if (trap != null && s.Cards[trap.Cid].effectKind == EffectKind.ReflectAttack)
            {
                // the whole attack is off: it hits only itself, once
                ReflectAttack(s, 1 - u.Owner, s.Cards[trap.Cid], u);
                return ActionResult.Success(target: first);
            }
            if (trap != null) TrapEffect(s, 1 - u.Owner, trap, uid);
            if (s.Winner.HasValue) return ActionResult.Success(target: first);
            if (s.GetUnit(uid) == null)
            {
                Log(s, "การโจมตีของ " + u.Name + " ไม่เกิดขึ้น", LogKind.Attack, u.Owner);
                return ActionResult.Success(target: first);
            }
            int atk = EffectiveAtk(s, u);
            foreach (var t in targets)
                if (s.GetUnit(t.Uid) != null) ApplyDamage(s, t.Uid, atk, u.Name, uid);
            return ActionResult.Success(target: first);
        }

        // ---------- positions and temporary states (SOULS.md part 3; keywords: Root, Silence, Stun) ----------
        public const string RootedReason = "ถูกห้ามเคลื่อนที่";
        public const string AnchoredReason = "ยึดตำแหน่งอยู่";
        public const string SilencedReason = "ถูกห้ามใช้สกิล";

        /// <summary>
        /// Does the card of the unit have this keyword (any of them, for a combination)? Never for a
        /// Soul, which is no card. Whether it counts right now is HasKeyword(state, unit, keyword):
        /// Silence switches the text of a monster off.
        /// </summary>
        public static bool HasKeyword(Unit u, CardKeyword keyword) => u != null && (u.Keywords & keyword) != 0;

        /// <summary>Is the state on the unit for a while (the purple Soul, a Root or Stun effect), as opposed to a keyword of its card?</summary>
        public static bool IsRootedForNow(GameState s, Unit u) => u != null && u.RootedUntil > 0 && u.RootedUntil >= s.TurnNumber;
        /// <summary>As IsRootedForNow, for Silence.</summary>
        public static bool IsSilencedForNow(GameState s, Unit u) => u != null && u.SilencedUntil > 0 && u.SilencedUntil >= s.TurnNumber;

        /// <summary>Is the unit forbidden to move right now: by the purple Soul or a Root / Stun effect, or because its card has Root or Stun?</summary>
        public static bool IsRooted(GameState s, Unit u) => IsRootedForNow(s, u) || HasKeyword(u, CardKeyword.Root | CardKeyword.Stun);
        /// <summary>
        /// Is the unit silenced right now: by a Silence / Stun effect, or because its card has Silence
        /// or Stun? A silenced Soul may not use its skill. A silenced monster has no text: no Show
        /// off, Killed, Famous, Fear or Swift, and nothing of its Effects list counts.
        /// </summary>
        public static bool IsSilenced(GameState s, Unit u) => IsSilencedForNow(s, u) || HasKeyword(u, CardKeyword.Silence | CardKeyword.Stun);
        /// <summary>Stun is Root and Silence together, wherever the two come from.</summary>
        public static bool IsStunned(GameState s, Unit u) => IsRooted(s, u) && IsSilenced(s, u);

        /// <summary>
        /// null when the unit may use a skill, otherwise why not (SilencedReason). The skill of a Soul
        /// asks here; a skill a monster gets later has to ask here too.
        /// </summary>
        public static string WhyCannotUseSkill(GameState s, int uid) => IsSilenced(s, s.GetUnit(uid)) ? SilencedReason : null;
        public static bool CanUseSkill(GameState s, int uid) => WhyCannotUseSkill(s, uid) == null;

        /// <summary>
        /// Puts Root, Silence or Stun (both) on a unit until the end of the next turn, the time the
        /// purple Soul keeps a unit from moving. A state the unit already has starts anew, it is not
        /// added to. False when there is no such unit or the keyword is none of the three.
        /// </summary>
        public static bool GiveStatus(GameState s, int uid, CardKeyword status, string sourceName)
        {
            var u = s.GetUnit(uid);
            bool root = (status & (CardKeyword.Root | CardKeyword.Stun)) != 0;
            bool silence = (status & (CardKeyword.Silence | CardKeyword.Stun)) != 0;
            if (u == null || (!root && !silence)) return false;
            int until = UntilEndOfNextTurn(s);
            if (root)
            {
                u.RootedUntil = until;
                Emit(s, new GameEvent { Type = GameEventType.Rooted, R = u.Row, C = u.Col, Uid = u.Uid, Until = until });
            }
            if (silence)
            {
                u.SilencedUntil = until;
                Emit(s, new GameEvent { Type = GameEventType.Silenced, R = u.Row, C = u.Col, Uid = u.Uid, Until = until });
            }
            string name = root && silence ? "Stun" : root ? "Root" : "Silence";
            Log(s, u.Name + " (" + s.Players[u.Owner].Name + ") ติด " + name + " จาก " + sourceName + " จนจบเทิร์นหน้า", LogKind.Keyword, u.Owner);
            return true;
        }
        /// <summary>Is the unit holding its position (green Soul) right now?</summary>
        public static bool IsAnchored(GameState s, Unit u) => u != null && u.AnchoredUntil > 0 && u.AnchoredUntil >= s.TurnNumber;
        /// <summary>Damage the shield of the unit still takes; 0 without a shield.</summary>
        public static int ShieldOf(GameState s, Unit u) => u != null && u.Shield > 0 && u.ShieldUntil >= s.TurnNumber ? u.Shield : 0;

        /// <summary>
        /// null when the unit may change position, otherwise why not: RootedReason or AnchoredReason.
        /// Everything that moves a unit asks here first: the move of a monster, every Soul walk,
        /// the jump of the cyan Soul, and any card effect that moves a unit.
        /// </summary>
        public static string WhyCannotChangePosition(GameState s, int uid)
        {
            var u = s.GetUnit(uid);
            if (u == null) return null;
            if (IsRooted(s, u)) return RootedReason;
            if (IsAnchored(s, u)) return AnchoredReason;
            return null;
        }

        public static bool CanChangePosition(GameState s, int uid) => WhyCannotChangePosition(s, uid) == null;

        /// <summary>Puts the unit on (r, c). The one place a position changes; callers check CanChangePosition first.</summary>
        private static void Relocate(GameState s, Unit u, int r, int c)
        {
            s.Board[u.Row, u.Col] = 0;
            u.Row = r; u.Col = c;
            s.Board[r, c] = u.Uid;
        }

        /// <summary>"Until the end of the opponent's turn", counted from the current turn.</summary>
        private static int UntilEndOfNextTurn(GameState s) => s.TurnNumber + 1;

        /// <summary>End of a turn: every temporary state that lasted until this turn is over, on both sides.</summary>
        private static void ExpireStatuses(GameState s)
        {
            foreach (var u in s.Units.Values)
            {
                if (u.RootedUntil != 0 && u.RootedUntil <= s.TurnNumber)
                {
                    u.RootedUntil = 0;
                    Emit(s, new GameEvent { Type = GameEventType.StatusEnd, R = u.Row, C = u.Col, Uid = u.Uid, Status = UnitStatus.Rooted });
                }
                if (u.AnchoredUntil != 0 && u.AnchoredUntil <= s.TurnNumber)
                {
                    u.AnchoredUntil = 0;
                    Emit(s, new GameEvent { Type = GameEventType.StatusEnd, R = u.Row, C = u.Col, Uid = u.Uid, Status = UnitStatus.Anchored });
                }
                if (u.SilencedUntil != 0 && u.SilencedUntil <= s.TurnNumber)
                {
                    u.SilencedUntil = 0;
                    Emit(s, new GameEvent { Type = GameEventType.StatusEnd, R = u.Row, C = u.Col, Uid = u.Uid, Status = UnitStatus.Silenced });
                }
                if (u.ShieldUntil != 0 && u.ShieldUntil <= s.TurnNumber)
                {
                    u.Shield = 0; u.ShieldUntil = 0;
                    Emit(s, new GameEvent { Type = GameEventType.StatusEnd, R = u.Row, C = u.Col, Uid = u.Uid, Status = UnitStatus.Shield });
                }
            }
        }

        // ---------- soul skills (SOULS.md part 2) ----------
        /// <summary>
        /// The cells the Soul of player p can walk to with its skill: red the 3x3 around it, yellow
        /// one cell up / down / left / right, purple like a rook (any distance in a straight line,
        /// not through a unit). Empty cells of its own zone only; none for green and cyan, and none
        /// for a Soul that may not change position.
        /// </summary>
        public static List<(int r, int c)> SoulWalkCells(GameState s, int p)
        {
            var result = new List<(int r, int c)>();
            var soul = s.Units[s.Players[p].SoulUid];
            if (!CanChangePosition(s, soul.Uid)) return result;
            switch (s.Players[p].Soul)
            {
                case SoulColor.Red:
                    for (int r = 0; r < Rows; r++)
                        for (int c = 0; c < Cols; c++)
                        {
                            if (s.Board[r, c] != 0) continue;
                            if (Cheb(soul.Row, soul.Col, r, c) > MoveRange) continue;
                            if (!InOwnZone(p, r)) continue;
                            result.Add((r, c));
                        }
                    break;
                case SoulColor.Yellow:
                    for (int r = 0; r < Rows; r++)
                        for (int c = 0; c < Cols; c++)
                        {
                            if (s.Board[r, c] != 0) continue;
                            if (Math.Abs(soul.Row - r) + Math.Abs(soul.Col - c) != 1) continue;
                            if (!InOwnZone(p, r)) continue;
                            result.Add((r, c));
                        }
                    break;
                case SoulColor.Purple:
                    for (int r = 0; r < Rows; r++)
                        for (int c = 0; c < Cols; c++)
                        {
                            if (s.Board[r, c] != 0 || !InOwnZone(p, r)) continue;
                            if (RookPathIsFree(s, soul.Row, soul.Col, r, c)) result.Add((r, c));
                        }
                    break;
            }
            return result;
        }

        /// <summary>Same row or same column, and every cell between the two is empty.</summary>
        private static bool RookPathIsFree(GameState s, int r1, int c1, int r2, int c2)
        {
            if ((r1 == r2) == (c1 == c2)) return false;   // the same cell, or not in a straight line
            int dr = Math.Sign(r2 - r1), dc = Math.Sign(c2 - c1);
            for (int r = r1 + dr, c = c1 + dc; r != r2 || c != c2; r += dr, c += dc)
                if (s.Board[r, c] != 0) return false;
            return true;
        }

        /// <summary>Yellow Soul: the unit its shot would hit, found the way a monster finds its target. null for the other colours and when the lane is empty.</summary>
        public static Unit SoulShootTarget(GameState s, int p)
        {
            if (s.Players[p].Soul != SoulColor.Yellow) return null;
            var soul = s.Units[s.Players[p].SoulUid];
            return FindAttackTargetFrom(s, p, soul.Row, soul.Col);
        }

        /// <summary>Purple Soul: the units its skill can forbid to move. Every unit on the board, Souls included, either side.</summary>
        public static List<int> DenyTargets(GameState s) => new List<int>(s.Units.Keys);

        /// <summary>
        /// Purple Soul: the units player p may pick to forbid to move (keywords: Fear, Famous). The
        /// skill picks a target, so it is held like a card effect: not an enemy unit with Fear, and
        /// while an enemy unit with Famous can be picked, nothing else.
        /// </summary>
        public static List<int> ValidDenyTargets(GameState s, int p) => Pickable(s, p, DenyTargets(s));

        /// <summary>Is the choice of the purple Soul of player p cut down to the opponent's Famous units right now? For a hint.</summary>
        public static bool DenyNarrowedByFamous(GameState s, int p)
        {
            var valid = ValidDenyTargets(s, p);
            return valid.Count > 0 && IsFamousTo(s, p, valid[0]);
        }

        /// <summary>Why the Soul of this player cannot pay for its skill; null when it can.</summary>
        private static string WhyCannotPaySoulCost(PlayerState p, Unit soul, SoulDefinition def)
        {
            if (def.CostD > 0 && p.D < def.CostD) return "D ไม่พอ (ต้องใช้ " + def.CostD + ")";
            if (def.CostDiscard > 0 && p.Hand.Count < def.CostDiscard) return "ไม่มีการ์ดในมือให้ทิ้ง";
            if (def.CostHp > 0 && soul.Hp <= def.CostHp) return "HP ไม่พอ";   // never down to 0: the skill may not kill its own Soul
            return null;
        }

        /// <summary>
        /// May the Soul of player p use its skill right now, in at least one of its forms? For buttons
        /// and the bot; changes nothing. The checks run in the order the skill itself runs them.
        /// </summary>
        public static SoulActionStatus SoulActionInfo(GameState s, int p)
        {
            var pl = s.Players[p];
            var soul = s.Units[pl.SoulUid];
            var def = SoulDefinition.Get(pl.Soul);
            var info = new SoulActionStatus { Color = pl.Soul, CostText = def.CostText };
            if (s.Winner.HasValue) info.Reason = "เกมจบแล้ว";
            else if (s.Current != p) info.Reason = "ไม่ใช่เทิร์นของผู้เล่นนี้";
            else if (s.Phase != Phase.Fight) info.Reason = "ใช้สกิล Soul ได้เฉพาะใน Fight phase";
            else if (soul.SkillUsed) info.Reason = "ใช้สกิล Soul ไปแล้วในเทิร์นนี้";
            else if (!CanUseSkill(s, soul.Uid)) info.Reason = "Soul " + WhyCannotUseSkill(s, soul.Uid);
            else info.Reason = WhyCannotPaySoulCost(pl, soul, def);
            if (info.Reason == null)
            {
                switch (pl.Soul)
                {
                    case SoulColor.Red:
                        if (!CanChangePosition(s, soul.Uid)) info.Reason = "Soul " + WhyCannotChangePosition(s, soul.Uid);
                        else if (SoulWalkCells(s, p).Count == 0) info.Reason = "ไม่มีช่องว่างให้ Soul เดิน";
                        break;
                    case SoulColor.Yellow:
                        if (SoulShootTarget(s, p) == null && SoulWalkCells(s, p).Count == 0)
                            info.Reason = CanChangePosition(s, soul.Uid) ? "ไม่มีเป้าหมายในแนวยิง และไม่มีช่องว่างให้เดิน"
                                : "ไม่มีเป้าหมายในแนวยิง และ Soul " + WhyCannotChangePosition(s, soul.Uid);
                        break;
                    case SoulColor.Cyan:
                        if (!HasCardToDraw(s, p)) info.Reason = "ไม่มีการ์ดเหลือให้จั่ว";   // with the shop: the main deck only
                        break;
                }
            }
            info.CanUse = info.Reason == null;
            return info;
        }

        /// <summary>Red Soul: walk to (r, c). The other colours use Apply with the action of their colour.</summary>
        public static ActionResult SoulSkill(GameState s, int r, int c) => SoulSkill(s, GameAction.SoulSkill(r, c));

        /// <summary>
        /// The Soul action of the current player, once per Fight phase. What it does goes by the
        /// colour of the Soul. The checks come first, all of them: a skill that fails changes nothing.
        /// </summary>
        public static ActionResult SoulSkill(GameState s, GameAction a)
        {
            s.TrapFired = false;   // one Soul skill is one event (keywords: Trap)
            s.ActionDepth++;
            try { return SoulSkillNow(s, a); }
            finally { EndAction(s); }
        }

        private static ActionResult SoulSkillNow(GameState s, GameAction a)
        {
            if (s.Winner.HasValue) return Fail("เกมจบแล้ว");
            if (s.Phase != Phase.Fight) return Fail("ใช้สกิล Soul ได้เฉพาะใน Fight phase");
            var p = Cur(s);
            var soul = s.Units[p.SoulUid];
            if (soul.SkillUsed) return Fail("ใช้สกิล Soul ไปแล้วในเทิร์นนี้");
            if (!CanUseSkill(s, soul.Uid)) return Fail("Soul " + WhyCannotUseSkill(s, soul.Uid));
            var def = SoulDefinition.Get(p.Soul);
            string cannotPay = WhyCannotPaySoulCost(p, soul, def);
            if (cannotPay != null) return Fail(cannotPay);
            ActionResult res;
            switch (p.Soul)
            {
                case SoulColor.Yellow:
                    if (a.Mode == SoulMode.Shoot) res = SoulShoot(s, p, soul, def);
                    else if (a.Mode == SoulMode.Walk) res = SoulWalk(s, p, soul, def, a.R, a.C);
                    else res = Fail("Soul สีเหลืองต้องเลือกว่าจะยิงหรือเดิน");
                    break;
                case SoulColor.Purple: res = SoulPurple(s, p, soul, def, a); break;
                case SoulColor.Green: res = SoulGreen(s, p, soul, def); break;
                case SoulColor.Cyan: res = SoulCyan(s, p, soul, def, a.Source); break;
                default: res = SoulWalk(s, p, soul, def, a.R, a.C); break;
            }
            if (res.Ok) SpringTraps(s, 1 - p.Idx, TrapCondition.SoulSkill, soul.Uid);   // keywords: Trap
            return res;
        }

        private static string CostNote(SoulDefinition def) => def.CostD > 0 ? " (−" + def.CostD + " D)" : "";

        /// <summary>Red (free, 3x3) and yellow (1 D, one cell in four directions): walk to an empty cell of the own zone.</summary>
        private static ActionResult SoulWalk(GameState s, PlayerState p, Unit soul, SoulDefinition def, int r, int c)
        {
            if (!CanChangePosition(s, soul.Uid)) return Fail("Soul " + WhyCannotChangePosition(s, soul.Uid));
            if (!SoulWalkCells(s, p.Idx).Contains((r, c))) return Fail("Soul เคลื่อนที่ไปช่องนี้ไม่ได้");
            string from = CellName(soul.Row, soul.Col);
            p.D -= def.CostD;
            (r, c) = BeforeMoveTraps(s, soul, r, c, SoulWalkCells(s, p.Idx));   // keywords: Trap (Before Move)
            Relocate(s, soul, r, c); soul.SkillUsed = true;
            // the red Soul keeps the line it always had
            string who = p.Soul == SoulColor.Red ? "Soul ของ " : def.Name + "ของ ";
            Log(s, who + p.Name + " เคลื่อนที่ " + from + " → " + CellName(r, c) + CostNote(def), LogKind.Move, p.Idx);
            Emit(s, new GameEvent { Type = GameEventType.Move, R = r, C = c, Uid = soul.Uid });
            return Ok();
        }

        /// <summary>Yellow: damage to the first enemy unit ahead, found the way a monster finds its target. Allowed while forbidden to move.</summary>
        private static ActionResult SoulShoot(GameState s, PlayerState p, Unit soul, SoulDefinition def)
        {
            var t = FindAttackTargetFrom(s, p.Idx, soul.Row, soul.Col);
            if (t == null) return Fail("ไม่มีเป้าหมายในแนวยิง");
            p.D -= def.CostD;
            soul.SkillUsed = true;
            Log(s, def.Name + "ของ " + p.Name + " ยิง " + t.Name + " (" + s.Players[t.Owner].Name + ")" + CostNote(def), LogKind.Attack, p.Idx);
            Emit(s, new GameEvent { Type = GameEventType.SoulShoot, Uid = soul.Uid, FromR = soul.Row, FromC = soul.Col, ToR = t.Row, ToC = t.Col });
            int hit = TargetedTraps(s, t.Uid, soul.Uid);   // keywords: Trap (Targeted): the shot may be sent elsewhere
            ApplyDamage(s, hit, def.Damage, def.Name, soul.Uid);
            return ActionResult.Success(target: hit);
        }

        /// <summary>
        /// Purple: throw away one hand card, then walk like a rook and / or forbid one unit to move
        /// until the end of the opponent's turn. At least one of the two; the walk always comes first.
        /// </summary>
        /// <summary>Purple Soul: does this card, thrown away from the hand, go to the Killed zone? (Otherwise to the Actived zone.) See Rules.DiscardZone.</summary>
        public static bool DiscardsToKilled(Rules rules, CardDefinition card)
        {
            switch (rules.DiscardZone)
            {
                case DiscardZone.Killed: return true;
                case DiscardZone.Actived: return false;
                default: return card.IsUnitCard;
            }
        }

        private static ActionResult SoulPurple(GameState s, PlayerState p, Unit soul, SoulDefinition def, GameAction a)
        {
            int hi = p.Hand.FindIndex(x => x.Iid == a.DiscardIid);
            if (hi < 0) return Fail("ไม่มีการ์ดใบนี้ในมือ");
            if (!a.HasWalk && a.DenyUid == 0) return Fail("ต้องเดินหรือห้ามยูนิตเคลื่อนที่อย่างน้อย 1 อย่าง");
            if (a.HasWalk)
            {
                if (!CanChangePosition(s, soul.Uid)) return Fail("Soul " + WhyCannotChangePosition(s, soul.Uid));
                if (!SoulWalkCells(s, p.Idx).Contains((a.R, a.C))) return Fail("Soul เคลื่อนที่ไปช่องนี้ไม่ได้");
            }
            var denied = a.DenyUid != 0 ? s.GetUnit(a.DenyUid) : null;
            if (a.DenyUid != 0 && denied == null) return Fail("ไม่พบยูนิตที่จะห้ามเคลื่อนที่");
            // keywords: Fear, Famous. The skill picks its target, as a card effect does
            if (denied != null && !ValidDenyTargets(s, p.Idx).Contains(denied.Uid))
                return Fail(denied.Owner != p.Idx && HasKeyword(denied, CardKeyword.Fear) ? FearTargetReason : FamousTargetReason);

            var inst = p.Hand[hi]; p.Hand.RemoveAt(hi);
            // a monster ends in the Killed zone, also from the hand; it was never a unit, so its Killed effect does not happen
            (DiscardsToKilled(s.Rules, s.Cards[inst.Cid]) ? p.Killed : p.Actived).Add(inst);
            Emit(s, new GameEvent { Type = GameEventType.Discard, Player = p.Idx, Iid = inst.Iid });
            string msg = def.Name + "ของ " + p.Name + " ทิ้ง " + s.Cards[inst.Cid].cardName + " แล้ว";
            if (a.HasWalk)
            {
                string from = CellName(soul.Row, soul.Col);
                var to = BeforeMoveTraps(s, soul, a.R, a.C, SoulWalkCells(s, p.Idx));   // keywords: Trap (Before Move)
                Relocate(s, soul, to.r, to.c);
                msg += "เคลื่อนที่ " + from + " → " + CellName(to.r, to.c);
                Emit(s, new GameEvent { Type = GameEventType.Move, R = to.r, C = to.c, Uid = soul.Uid });
            }
            if (denied != null)
            {
                // keywords: Trap (Targeted): the ban may be sent to another unit, whatever Fear and Famous say
                denied = s.GetUnit(TargetedTraps(s, denied.Uid, soul.Uid)) ?? denied;
                denied.RootedUntil = UntilEndOfNextTurn(s);
                msg += (a.HasWalk ? " และ" : "") + "ห้าม " + denied.Name + " ของ " + s.Players[denied.Owner].Name + " เคลื่อนที่จนจบเทิร์นหน้า";
                Emit(s, new GameEvent { Type = GameEventType.Rooted, R = denied.Row, C = denied.Col, Uid = denied.Uid, Until = denied.RootedUntil });
            }
            soul.SkillUsed = true;
            Log(s, msg, LogKind.Soul, p.Idx);
            return Ok();
        }

        /// <summary>Green: a shield and a held position, both until the end of the opponent's turn. Used again, the shield is set anew, not added to.</summary>
        private static ActionResult SoulGreen(GameState s, PlayerState p, Unit soul, SoulDefinition def)
        {
            p.D -= def.CostD;
            soul.Shield = def.Block;
            soul.ShieldUntil = UntilEndOfNextTurn(s);
            soul.AnchoredUntil = UntilEndOfNextTurn(s);
            soul.SkillUsed = true;
            Log(s, def.Name + "ของ " + p.Name + " ตั้งโล่ " + def.Block + " และยึดตำแหน่ง" + CostNote(def), LogKind.Soul, p.Idx);
            Emit(s, new GameEvent { Type = GameEventType.Shield, R = soul.Row, C = soul.Col, Uid = soul.Uid, Amount = soul.Shield });
            Emit(s, new GameEvent { Type = GameEventType.Anchored, R = soul.Row, C = soul.Col, Uid = soul.Uid, Until = soul.AnchoredUntil });
            return Ok();
        }

        /// <summary>
        /// Cyan: give up HP (not damage), draw one card from the chosen pile, then jump to a random
        /// empty cell of the own zone. Always in this order, so the game's random numbers are used
        /// the same way every time. A Soul that may not change position pays and draws, and stays.
        /// </summary>
        private static ActionResult SoulCyan(GameState s, PlayerState p, Unit soul, SoulDefinition def, DrawSource source)
        {
            if (source != DrawSource.Deck && source != DrawSource.Item) return Fail("แหล่งจั่วไม่ถูกต้อง");
            if (source == DrawSource.Item && s.Rules.ItemShop) return Fail(ItemNoDrawReason);   // items come from the shop
            var pile = source == DrawSource.Deck ? p.Deck : p.ItemDeck;
            if (pile.Count == 0) return Fail(source == DrawSource.Deck ? "เด็คหลักหมดแล้ว" : "Item deck หมดแล้ว");

            soul.Hp -= def.CostHp;
            Emit(s, new GameEvent { Type = GameEventType.HpPaid, R = soul.Row, C = soul.Col, Uid = soul.Uid, Amount = def.CostHp });
            p.Hand.Add(pile[0]); pile.RemoveAt(0);
            soul.SkillUsed = true;
            string msg = def.Name + "ของ " + p.Name + " จ่าย " + def.CostHp + " HP (" + soul.Hp + "/" + soul.MaxHp + ") "
                + (source == DrawSource.Deck ? "จั่วการ์ดจากเด็คหลัก" : "จั่วไอเทม");

            string stays = WhyCannotChangePosition(s, soul.Uid);
            if (stays != null) msg += " (" + stays + " จึงไม่วาร์ป)";
            else
            {
                // rows of the own zone from the top of the board down, columns left to right
                var cells = new List<(int r, int c)>();
                foreach (var r in OwnRows(p.Idx))
                    for (int c = 0; c < Cols; c++)
                        if (s.Board[r, c] == 0 || (!s.Rules.CyanExcludeCurrent && s.Board[r, c] == soul.Uid)) cells.Add((r, c));
                if (cells.Count == 0) msg += " (ไม่มีช่องว่างให้วาร์ป)";
                else
                {
                    var to = cells[s.Rng.NextInt(cells.Count)];
                    if (to.r == soul.Row && to.c == soul.Col) msg += " แล้วสุ่มได้ช่องเดิม";
                    else
                    {
                        int fromR = soul.Row, fromC = soul.Col;
                        Relocate(s, soul, to.r, to.c);
                        msg += " แล้ววาร์ปไป " + CellName(to.r, to.c);
                        Emit(s, new GameEvent { Type = GameEventType.Teleport, Uid = soul.Uid, R = to.r, C = to.c, FromR = fromR, FromC = fromC, ToR = to.r, ToC = to.c });
                    }
                }
            }
            Log(s, msg, LogKind.Soul, p.Idx);
            return Ok();
        }

        // ---------- threat analysis (used by bot + UI hints) ----------
        /// <summary>A Soul whose skill deals damage along its column (the yellow Soul): its lane is a line of fire like a monster's.</summary>
        public static bool SoulShoots(GameState s, Unit soul) => soul != null && soul.Kind == UnitKind.Soul && SoulDefinition.Get(soul.SoulColor).Damage > 0;

        /// <summary>
        /// Would an enemy of player p be able to hit cell (r,c) with a straight-ahead attack? The
        /// enemies are its monsters, its boss and a Soul that shoots.
        /// ignoreUid: treat that unit's cell as empty (the unit is about to move).
        /// blockAt: a cell treated as occupied by a unit of player p (hypothetical blocker).
        /// </summary>
        public static bool IsCellThreatened(GameState s, int p, int r, int c, int ignoreUid = 0, (int r, int c)? blockAt = null)
        {
            int en = 1 - p, dir = Forward(en);
            foreach (var u in UnitsOf(s, en))
            {
                if ((u.Kind == UnitKind.Soul && !SoulShoots(s, u)) || u.Col != c) continue;
                if (AttacksAll(s, u)) continue;   // its attack has no line, and never hits a Soul
                int rr = u.Row + dir;
                while (InBounds(rr, c))
                {
                    if (rr == r) return true;
                    int t = s.Board[rr, c];
                    bool blocked = blockAt.HasValue && blockAt.Value.r == rr && blockAt.Value.c == c;
                    if (!blocked && t != 0 && t != ignoreUid)
                    {
                        var tu = s.Units[t];
                        blocked = tu.Owner != en || s.Rules.FriendlyBlock;
                    }
                    if (blocked) break;
                    if (s.Rules.AttackMode == AttackMode.Adjacent) break;
                    rr += dir;
                }
            }
            return false;
        }

        /// <summary>Enemy units whose attack line currently ends on player p's Soul: monsters, the boss, and a Soul that shoots.</summary>
        public static List<Unit> ThreatsToSoul(GameState s, int p)
        {
            var soul = s.Units[s.Players[p].SoulUid];
            var result = new List<Unit>();
            foreach (var u in UnitsOf(s, 1 - p))
            {
                if (u.Kind == UnitKind.Soul && !SoulShoots(s, u)) continue;
                var t = FindAttackTargetFrom(s, u.Owner, u.Row, u.Col);
                if (t != null && t.Uid == soul.Uid) result.Add(u);
            }
            return result;
        }

        // ---------- command dispatcher ----------
        public static ActionResult Apply(GameState s, GameAction a)
        {
            if (a == null) return Fail("ไม่มี action");
            if (s.Winner.HasValue) return Fail("เกมจบแล้ว");
            if (s.Pending != null) return Fail(PendingReason);   // Resolve comes first
            switch (a.Type)
            {
                case ActionType.Draw: return Draw(s, a.Source);
                case ActionType.Summon:
                case ActionType.SummonBoss:
                case ActionType.Play:
                case ActionType.UseItem: return UseCard(s, a);
                case ActionType.EndAct: return EndAct(s);
                case ActionType.Move: return Move(s, a.Uid, a.R, a.C);
                case ActionType.Attack: return Attack(s, a.Uid);
                case ActionType.SoulSkill: return SoulSkill(s, a);
                case ActionType.EndTurn: return EndTurn(s);
                case ActionType.Buy: return Buy(s, a.Slot);
                case ActionType.DropItem: return DropItem(s, a.Iid);
                default: return Fail("action ไม่รู้จัก: " + a.Type);
            }
        }
    }
}
