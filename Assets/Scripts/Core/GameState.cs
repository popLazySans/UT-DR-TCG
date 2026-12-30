// GameState.cs — port of the state object built by createGame() in engine.js.
// Plain C# (no UnityEngine). The presentation layer reads it and redraws
// everything after each action, exactly like render() in ui.js.
// Cards are named by their Card ID (a number, CardDefinition.cardId) where engine.js
// used the string keys of cards.js.
using System.Collections.Generic;

namespace UTCG.Core
{
    public enum Phase { Setup, Draw, Act, Fight, Over }
    public enum UnitKind { Soul, Monster, Boss }

    /// <summary>log().kind in engine.js (used by the UI to colour log lines).</summary>
    public enum LogKind { None, Field, Turn, Draw, Phase, Summon, Boss, Play, Heal, Damage, Over, Kill, Move, Attack, Soul,
        /// <summary>A keyword at work: Show off, Killed, a trap, a state put on a unit.</summary>
        Keyword,
        /// <summary>Rules.ItemShop: G got for a kill, a new shop, an item bought or dropped.</summary>
        Shop }

    /// <summary>state.events[] in engine.js — things the UI should animate, cleared after each render.</summary>
    public enum GameEventType
    {
        Field, BossReveal, Summon, Heal, Damage, Kill, Move, Attack,
        /// <summary>Yellow Soul: the shot, FromR/FromC to ToR/ToC. The Damage event of the hit follows.</summary>
        SoulShoot,
        /// <summary>Cyan Soul: Uid jumped from FromR/FromC to ToR/ToC.</summary>
        Teleport,
        /// <summary>Purple Soul: Player threw away the hand card Iid.</summary>
        Discard,
        /// <summary>Uid (at R, C) may not change position until the end of turn Until.</summary>
        Rooted,
        /// <summary>Uid (at R, C) holds its position until the end of turn Until.</summary>
        Anchored,
        /// <summary>A shield on Uid (at R, C): Amount when it is raised, Absorbed when it takes damage.</summary>
        Shield,
        /// <summary>The Status of Uid (at R, C) is over.</summary>
        StatusEnd,
        /// <summary>Cyan Soul: Uid (at R, C) gave up Amount HP to use its skill. Not damage.</summary>
        HpPaid,
        /// <summary>Uid (at R, C) may not use its skill until the end of turn Until.</summary>
        Silenced,
        /// <summary>The Keyword of the card of Uid did its work at (R, C): Show off as the unit came in, Killed where it died.</summary>
        KeywordTrigger,
        /// <summary>Player put the card Iid down as a trap, face down.</summary>
        TrapSet,
        /// <summary>The trap Iid of Player (the card Cid) takes effect. The events of its effect follow.</summary>
        TrapSprung,
        /// <summary>Killed: the card of a dead monster went from the Killed zone back into its owner's deck (Player, Iid; R, C where it died).</summary>
        ReturnToDeck,
        /// <summary>Show off: a unit got ATK / HP (Uid, BuffAtk, BuffHp).</summary>
        Buff,
        /// <summary>
        /// The current Field card (Cid, Name) acts on Uid at (R, C): on a unit as it comes onto the board
        /// (the Damage event of its hit follows), or on the Soul of the player whose turn begins (the Heal event follows).
        /// </summary>
        FieldTrigger,
        /// <summary>Player got Amount G for killing the enemy unit Uid, which died at (R, C).</summary>
        Gold,
        /// <summary>A new shop came with the Field card (GameState.Shop, GameState.ShopRound).</summary>
        ShopStocked,
        /// <summary>Player bought the item Iid (the card Cid) from the shop for Amount G.</summary>
        Bought,
        /// <summary>Player threw the item Iid (the card Cid) out of their bag.</summary>
        ItemDropped,
        /// <summary>
        /// A trap of Player (Retarget Random, Wrong switch) sent what was aimed at FromUid (at FromR, FromC)
        /// to Uid (at R, C, also ToR, ToC). What that does to Uid follows.
        /// </summary>
        Retarget,
        /// <summary>A trap of Player (Cancel Damage Heal Full) cancelled a hit of Amount on Uid (at R, C). The Heal event follows when it got HP back.</summary>
        DamageCancelled,
        /// <summary>
        /// A card effect (Return To Hand) took Uid off the board at (R, C): its card is back in the hand of Player, its owner
        /// (a boss: in its zone, face up; a token: gone). Not a death.
        /// </summary>
        ReturnToHand,
        /// <summary>A card effect put one more item on sale in the shop that is open: the card Cid, the item Iid, for Amount G. Player did it.</summary>
        ShopSlotAdded,
        /// <summary>Player got the item Iid (the card Cid) into their bag without buying it: from a card, or with what they bought (Shop Bonus).</summary>
        ItemGained,
        /// <summary>A trap of Player (Move Randomly) sent Uid, which was about to walk to (FromR, FromC), to (ToR, ToC) instead. The Move event follows.</summary>
        MoveRedirected,
    }

    /// <summary>The temporary states a Soul skill puts on a unit.</summary>
    public enum UnitStatus { None, Rooted, Anchored, Shield, Silenced }

    /// <summary>A physical card: { iid, cid } in the JS prototype. Cid is the Card ID of its CardDefinition.</summary>
    public sealed class CardInstance
    {
        public int Iid;
        public float Cid;
        public CardInstance(int iid, float cid) { Iid = iid; Cid = cid; }
        public override string ToString() => CardDefinition.FormatId(Cid) + "#" + Iid;
    }

    /// <summary>One place in the shop (Rules.ItemShop): an item on sale, its price, and who bought it.</summary>
    public sealed class ShopSlot
    {
        /// <summary>The item on sale. Bought, this very card goes into the buyer's bag.</summary>
        public CardInstance Item;
        /// <summary>What it costs, in G: the Price of its card when the shop was stocked.</summary>
        public int Price;
        /// <summary>The player who bought it; -1 while it is on sale.</summary>
        public int SoldTo = -1;
        public bool Sold => SoldTo >= 0;
        public override string ToString() => Item + " " + Price + "G" + (Sold ? " sold to " + SoldTo : "");
    }

    public sealed class Unit
    {
        public int Uid;
        public int Owner;
        public UnitKind Kind;
        public int Row;
        public int Col;
        /// <summary>Card ID of the card this unit came from. Not used for the Soul, which is no card (check IsSoul).</summary>
        public float Cid;
        /// <summary>0 for the Soul.</summary>
        public int Iid;
        public string Name;
        /// <summary>The ATK of its card. What it attacks with is GameEngine.EffectiveAtk: this, BonusAtk and the Atk Mods of its card that count right now.</summary>
        public int Atk;
        public int Hp;
        public int MaxHp;
        /// <summary>ATK a Show off gave it, for as long as it is on the board.</summary>
        public int BonusAtk;
        /// <summary>HP a Show off gave it (already part of Hp and MaxHp); kept to tell where the HP came from.</summary>
        public int BonusHp;
        public int SummonedTurn;
        public bool Acted;
        public bool SkillUsed;
        /// <summary>The colour of a Soul (PlayerState.Soul of its owner). Not used for monsters and bosses.</summary>
        public SoulColor SoulColor;
        /// <summary>The keywords of the card the unit came from, as they were when it was summoned. None for the Soul.</summary>
        public CardKeyword Keywords;
        /// <summary>A token (CardDefinition.token): destroyed or sent back to the hand, it is gone from the game.</summary>
        public bool Token;

        // Temporary states (SOULS.md part 3). "Until" is a turn number: the state lasts to the
        // end of that turn, GameEngine.EndTurn clears it there. 0 = the unit does not have it.
        /// <summary>Purple Soul, or a Root / Stun effect: may not change position, whatever tries to move it.</summary>
        public int RootedUntil;
        /// <summary>A Silence / Stun effect: may not use its skill.</summary>
        public int SilencedUntil;
        /// <summary>Green Soul: holds its position, whatever tries to move it.</summary>
        public int AnchoredUntil;
        /// <summary>Green Soul: damage the shield still takes. Souls only.</summary>
        public int Shield;
        public int ShieldUntil;

        public bool IsSoul => Kind == UnitKind.Soul;
        public override string ToString() => Name + "#" + Uid + "@" + GameEngine.CellName(Row, Col);
    }

    public sealed class BossState
    {
        public CardInstance Inst;
        public bool Revealed;
        public bool Summoned;
        public bool Dead;
    }

    public sealed class PlayerState
    {
        public int Idx;
        public string Name;
        public List<CardInstance> Deck = new List<CardInstance>();
        public List<CardInstance> ItemDeck = new List<CardInstance>();
        public List<CardInstance> Hand = new List<CardInstance>();
        public List<CardInstance> Killed = new List<CardInstance>();
        public List<CardInstance> Actived = new List<CardInstance>();
        /// <summary>
        /// The traps this player has put down, the oldest first: face down, known to their owner only.
        /// Each takes effect in the opponent's turn, when what its card waits for happens (Trap Condition), and then goes to Actived.
        /// One event turns up one of them at most, the first that fits in this order.
        /// </summary>
        public List<CardInstance> Traps = new List<CardInstance>();
        public int MaxD;
        public int D;
        /// <summary>
        /// Rules.ItemShop: the items this player has bought and not used or dropped yet, in the order
        /// they were bought (Rules.BagSize at most). The item menu uses them from here.
        /// </summary>
        public List<CardInstance> Bag = new List<CardInstance>();
        /// <summary>Rules.ItemShop: the G (gold) this player has: earned by killing enemy monsters, spent in the shop.</summary>
        public int Gold;
        /// <summary>G on top for every kill that gives this player G (Effect Kind Kill Gold Bonus: Pink spare).</summary>
        public int GoldPerKillBonus;
        /// <summary>How much max D cards have given this player (Effect Kind Gain Max D: Education). Their cap is Rules.MaxDCap and this (Rules.MaxDGainBreaksCap).</summary>
        public int MaxDBonus;
        /// <summary>With the shop off (Rules.ItemShop): the items a card gave this player into the hand (Gain Item), which no deck brought.</summary>
        public int ItemsGained;
        /// <summary>Items that come on top with the next item this player buys (Effect Kind Shop Bonus: Take too much); 0 = none waits.</summary>
        public int BuyBonus;
        /// <summary>
        /// The turn (GameState.TurnNumber) in which this player last used an item from the item menu
        /// (Rules.ItemShop); 0 = never. That turn has no Fight phase for them, and no second item.
        /// </summary>
        public int ItemTurn;
        /// <summary>How many times each card (by Card ID) was summoned by this player.</summary>
        public Dictionary<float, int> SummonCounts = new Dictionary<float, int>();
        public BossState Boss;
        public int SoulUid;
        /// <summary>The colour of this player's Soul: decides the Soul action (SoulDefinition).</summary>
        public SoulColor Soul;

        public int SummonCountOf(float cid) => SummonCounts.TryGetValue(cid, out var n) ? n : 0;

        public CardInstance FindInHand(int iid)
        {
            for (int i = 0; i < Hand.Count; i++) if (Hand[i].Iid == iid) return Hand[i];
            return null;
        }
    }

    /// <summary>
    /// A card that has been announced (GameEngine.Announce) and not resolved yet: it has left the
    /// hand or the boss zone and its cost is paid, but it is no unit yet and has had no effect.
    /// </summary>
    public sealed class PendingCard
    {
        public int Player;
        public CardInstance Inst;
        /// <summary>The summon, boss summon or play that announced it: where it lands, what it is aimed at.</summary>
        public GameAction Action;
    }

    public sealed class LogEntry
    {
        public int Turn;
        /// <summary>state.current at the time, unless the entry overrides it (e.g. damage → victim owner).</summary>
        public int Player;
        public string Msg;
        public LogKind Kind;
        public override string ToString() => "[T" + Turn + "] " + Msg;
    }

    public sealed class GameEvent
    {
        public GameEventType Type;
        public int R, C;
        public int Amount;
        public int Uid;
        public int Player;
        public bool Boss;
        public int FromR, FromC, ToR, ToC;
        /// <summary>Discard: the card that left the hand.</summary>
        public int Iid;
        /// <summary>Rooted, Anchored: the turn at whose end the state is over.</summary>
        public int Until;
        /// <summary>Shield: damage the shield took.</summary>
        public int Absorbed;
        /// <summary>StatusEnd: the state that is over.</summary>
        public UnitStatus Status;
        /// <summary>KeywordTrigger: the keyword that did its work.</summary>
        public CardKeyword Keyword;
        /// <summary>TrapSprung: the Card ID of the trap. KeywordTrigger: the Card ID of the unit.</summary>
        public float Cid;
        /// <summary>KeywordTrigger of a Show off with a Choose one: the entry that was picked; GameAction.NoChoice otherwise.</summary>
        public int Choice = GameAction.NoChoice;
        /// <summary>Buff: what the unit got.</summary>
        public int BuffAtk, BuffHp;
        /// <summary>FieldTrigger: the name of the Field card, for the word over the cell.</summary>
        public string Name;
        /// <summary>Retarget: the unit it was aimed at before.</summary>
        public int FromUid;
    }

    /// <summary>A unit with Killed that has been destroyed and waits for its effect (GameState.KilledQueue).</summary>
    public sealed class KilledEntry
    {
        /// <summary>The unit as it was when it died: off the board, its card in the Killed zone.</summary>
        public Unit Dead;
        /// <summary>The unit whose damage destroyed it; the Soul of the player whose card or Soul skill did; 0 = none.</summary>
        public int KillerUid;
    }

    public sealed class GameState
    {
        public const int Rows = 6;   // rows 0-2 = player 1 (top), rows 3-5 = player 0 (bottom)
        public const int Cols = 5;

        public uint Seed;
        public Rules Rules;
        public CardDatabase Cards;
        public DeckList Decks;
        /// <summary>The deck each player was dealt from (GameOptions.PlayerDecks, or Decks for both).</summary>
        public DeckList[] PlayerDecks = new DeckList[2];
        public PlayerState[] Players = new PlayerState[2];
        /// <summary>
        /// How many times a unit (Monster, Boss or Soul, of either player) has taken damage or got
        /// HP back since the game began; a hit or a heal that changed no HP is not counted. What a
        /// boss with Requirement Kind Damage Or Heal Count waits for (GameEngine.BossProgress).
        /// </summary>
        public int HpChangeCount;
        /// <summary>
        /// How many times a unit (Monster, Boss or Soul, of either player) has got HP back since the game
        /// began; a heal that changed no HP is not counted. What Effect Kind Damage By Heals deals (Paw sweep).
        /// </summary>
        public int HealCount;
        /// <summary>board[r][c] in JS; 0 = empty (uids start at 1).</summary>
        public int[,] Board = new int[Rows, Cols];
        /// <summary>Sorted by uid so iteration order matches Object.values(state.units) in JS.</summary>
        public SortedDictionary<int, Unit> Units = new SortedDictionary<int, Unit>();
        public int NextUid = 1;
        public int NextIid = 1;
        public List<CardInstance> FieldDeck = new List<CardInstance>();
        public CardInstance FieldCard;
        public int TurnNumber = 0;
        public int Round = 1;
        public int FirstPlayer = 0;
        public int Current = 0;
        public Phase Phase = Phase.Setup;
        /// <summary>null while the game is running (JS: winner === null).</summary>
        public int? Winner;
        public List<LogEntry> Log = new List<LogEntry>();
        public List<GameEvent> Events = new List<GameEvent>();
        /// <summary>The card on the table between GameEngine.Announce and Resolve; null the rest of the time.</summary>
        public PendingCard Pending;
        /// <summary>
        /// Units with Killed that died in the action that is going on, in the order they died. Their
        /// effects happen when the action is over (GameEngine.RunKilledQueue); empty between actions.
        /// </summary>
        public List<KilledEntry> KilledQueue = new List<KilledEntry>();
        /// <summary>How many actions of the engine are going on inside each other; 0 between actions. The Killed queue runs when it is back at 0.</summary>
        public int ActionDepth;
        /// <summary>The Killed queue is being run right now.</summary>
        public bool KilledRunning;
        /// <summary>
        /// A trap has taken effect in the event going on (TRAPS.md part 4.4: trapFiredThisEvent): no
        /// other trap does until the next one. An event is one attack, one Soul skill, one card that is
        /// used or summoned (its Show off included), one move, the start of a turn, one Killed effect.
        /// </summary>
        public bool TrapFired;
        /// <summary>The seeded RNG used for setup (same sequence as the JS prototype).</summary>
        public Mulberry32 Rng;
        /// <summary>
        /// Rules.ItemShop: the items on sale now, Rules.ShopSize of them, the cheapest first. A new shop
        /// comes with every Field card (the first one included); an item sold stays in its place, marked sold.
        /// </summary>
        public List<ShopSlot> Shop = new List<ShopSlot>();
        /// <summary>Rules.ItemShop: how many shops there have been in this game; 1 = the shop of the first Field card. 0 without the shop.</summary>
        public int ShopRound;
        /// <summary>
        /// Rules.ItemShop: the RNG the shop picks its items with, seeded from Seed. A stream of its own,
        /// so that the shop takes no number from Rng and the rest of a seeded game stays as it was.
        /// </summary>
        public Mulberry32 ShopRng;
        /// <summary>Places a card effect added to the shop that is open, at its end (Effect Kind Add Shop Item: Spider shop); 0 again with the next shop.</summary>
        public int ShopAdded;
        /// <summary>Rules.ItemShop: the items (Card IDs) no shop of this game puts on sale any more (Effect Kind Shop Bonus: Take too much).</summary>
        public HashSet<float> ShopBanned = new HashSet<float>();

        public bool IsOver => Winner.HasValue;
        public PlayerState CurrentPlayer => Players[Current];

        public Unit GetUnit(int uid) => uid != 0 && Units.TryGetValue(uid, out var u) ? u : null;

        public Unit UnitAt(int r, int c)
        {
            int uid = Board[r, c];
            return uid == 0 ? null : Units[uid];
        }

        public Unit SoulOf(int player) => Units[Players[player].SoulUid];
        public bool IsEmpty(int r, int c) => Board[r, c] == 0;
    }
}
