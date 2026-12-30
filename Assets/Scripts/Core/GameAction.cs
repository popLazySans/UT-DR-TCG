// GameAction.cs — the command objects accepted by GameEngine.Apply, mirroring
// the nine action types of applyAction(state, action) in engine.js, and three of the item shop
// (Rules.ItemShop), which engine.js does not have: UseItem (an item used from the bag, through the
// item menu), Buy (an item bought from the shop) and DropItem (an item thrown out of the bag).
namespace UTCG.Core
{
    public enum ActionType { Draw, Summon, SummonBoss, Play, EndAct, Move, Attack, SoulSkill, EndTurn,
        /// <summary>An item of the bag, used from the item menu (Rules.ItemShop): Iid, and Target when its effect needs one.</summary>
        UseItem,
        /// <summary>The item on sale in slot Slot of the shop (GameState.Shop) goes into the bag of the player whose turn it is (Rules.ItemShop).</summary>
        Buy,
        /// <summary>The item Iid is thrown out of the bag (Rules.ItemShop).</summary>
        DropItem }
    public enum DrawSource { Deck, Item, None }
    /// <summary>What a soulSkill action asks for. The engine goes by the colour of the player's Soul; None is the red walk as it always was.</summary>
    public enum SoulMode { None, Shoot, Walk, Discard, Shield, Draw }

    public sealed class GameAction
    {
        /// <summary>Play with no target (JS: target: null). Unit ids start at 1 so 0 is never a unit.</summary>
        public const int NoTarget = 0;
        public const int NoChoice = -1;

        public ActionType Type;
        public DrawSource Source;   // draw
        public int Iid;             // summon, play, useItem, dropItem (an item of the bag)
        public int Slot;            // buy: the place of the item in the shop (0 = the first)
        public int Uid;             // move, attack
        public int R, C;            // summon, summonBoss, move, soulSkill (red, yellow walk, purple walk); play of a card that needs a cell (Summon Token)
        public int Target = NoTarget; // play, useItem; summon and summonBoss of a card whose Show off effect needs a target
        public SoulMode Mode;       // soulSkill: yellow shoot or walk; set by the factories of the other colours as well
        public int DiscardIid;      // soulSkill, purple: the hand card thrown away
        public bool HasWalk;        // soulSkill, purple: the Soul walks to (R, C)
        public int DenyUid;         // soulSkill, purple: the unit that may not move; 0 = none
        public int Choice = NoChoice; // summon, summonBoss of a card whose Show off is a Choose one: the entry picked (0, 1, ...); play of an Action with a Choose one
        public bool HasCell;        // play: the card lands on (R, C) (Summon Token)

        public static GameAction Draw(DrawSource source) => new GameAction { Type = ActionType.Draw, Source = source };
        /// <param name="target">the unit a Show off effect with a target is aimed at (GameEngine.SummonNeedsTarget)</param>
        public static GameAction Summon(int iid, int r, int c, int target = NoTarget, int choice = NoChoice) => new GameAction { Type = ActionType.Summon, Iid = iid, R = r, C = c, Target = target, Choice = choice };
        /// <param name="target">as for Summon</param>
        public static GameAction SummonBoss(int r, int c, int target = NoTarget, int choice = NoChoice) => new GameAction { Type = ActionType.SummonBoss, R = r, C = c, Target = target, Choice = choice };
        public static GameAction Play(int iid, int target = NoTarget) => new GameAction { Type = ActionType.Play, Iid = iid, Target = target };
        /// <summary>An Action that puts a unit on a cell the player picks (Effect Kind Summon Token).</summary>
        public static GameAction PlayAt(int iid, int r, int c) => new GameAction { Type = ActionType.Play, Iid = iid, R = r, C = c, HasCell = true };
        /// <summary>An Action whose On Play is a Choose one (GameEngine.PlayOptions): the entry picked.</summary>
        public static GameAction PlayChoice(int iid, int choice) => new GameAction { Type = ActionType.Play, Iid = iid, Choice = choice };
        /// <summary>The item iid of the bag, from the item menu; target = the unit its effect acts on, when it needs one.</summary>
        public static GameAction UseItem(int iid, int target = NoTarget) => new GameAction { Type = ActionType.UseItem, Iid = iid, Target = target };
        /// <summary>Buy the item in this slot of the shop (0 = the first).</summary>
        public static GameAction Buy(int slot) => new GameAction { Type = ActionType.Buy, Slot = slot };
        /// <summary>Throw the item iid out of the bag.</summary>
        public static GameAction DropItem(int iid) => new GameAction { Type = ActionType.DropItem, Iid = iid };
        /// <summary>Play or UseItem: a card that is used, not summoned. It lands on no cell.</summary>
        public bool IsUse => Type == ActionType.Play || Type == ActionType.UseItem;
        /// <summary>The action puts a unit on (R, C): a summon, a boss summon, or a card that is used on a cell.</summary>
        public bool LandsOnCell => Type == ActionType.Summon || Type == ActionType.SummonBoss || (IsUse && HasCell);
        public static GameAction EndAct() => new GameAction { Type = ActionType.EndAct };
        public static GameAction Move(int uid, int r, int c) => new GameAction { Type = ActionType.Move, Uid = uid, R = r, C = c };
        public static GameAction Attack(int uid) => new GameAction { Type = ActionType.Attack, Uid = uid };
        /// <summary>Red Soul: walk to (r, c).</summary>
        public static GameAction SoulSkill(int r, int c) => new GameAction { Type = ActionType.SoulSkill, R = r, C = c };
        /// <summary>Yellow Soul: shoot the first enemy unit ahead.</summary>
        public static GameAction SoulShoot() => new GameAction { Type = ActionType.SoulSkill, Mode = SoulMode.Shoot };
        /// <summary>Yellow Soul: walk one cell up, down, left or right.</summary>
        public static GameAction SoulWalk(int r, int c) => new GameAction { Type = ActionType.SoulSkill, Mode = SoulMode.Walk, R = r, C = c };
        /// <summary>Purple Soul: throw away a hand card, then walk and / or forbid a unit to move. At least one of the two.</summary>
        public static GameAction SoulPurple(int discardIid, (int r, int c)? walk = null, int denyUid = 0)
        {
            var a = new GameAction { Type = ActionType.SoulSkill, Mode = SoulMode.Discard, DiscardIid = discardIid, DenyUid = denyUid };
            if (walk.HasValue) { a.HasWalk = true; a.R = walk.Value.r; a.C = walk.Value.c; }
            return a;
        }
        /// <summary>Green Soul: raise the shield and hold the position.</summary>
        public static GameAction SoulGreen() => new GameAction { Type = ActionType.SoulSkill, Mode = SoulMode.Shield };
        /// <summary>Cyan Soul: draw one card from the deck or the item deck, then jump to a random cell.</summary>
        public static GameAction SoulCyan(DrawSource source) => new GameAction { Type = ActionType.SoulSkill, Mode = SoulMode.Draw, Source = source };
        public static GameAction EndTurn() => new GameAction { Type = ActionType.EndTurn };

        public override string ToString()
        {
            switch (Type)
            {
                case ActionType.Draw: return "draw(" + Source.ToString().ToLowerInvariant() + ")";
                case ActionType.Summon: return "summon(iid " + Iid + " → " + GameEngine.CellName(R, C) + (Target != NoTarget ? ", target " + Target : "") + (Choice != NoChoice ? ", choice " + Choice : "") + ")";
                case ActionType.SummonBoss: return "summonBoss(" + GameEngine.CellName(R, C) + (Target != NoTarget ? ", target " + Target : "") + (Choice != NoChoice ? ", choice " + Choice : "") + ")";
                case ActionType.Play: return "play(iid " + Iid + (Target != NoTarget ? ", target " + Target : "") + (HasCell ? " → " + GameEngine.CellName(R, C) : "") + (Choice != NoChoice ? ", choice " + Choice : "") + ")";
                case ActionType.UseItem: return "useItem(iid " + Iid + (Target != NoTarget ? ", target " + Target : "") + ")";
                case ActionType.Buy: return "buy(slot " + Slot + ")";
                case ActionType.DropItem: return "dropItem(iid " + Iid + ")";
                case ActionType.Move: return "move(uid " + Uid + " → " + GameEngine.CellName(R, C) + ")";
                case ActionType.Attack: return "attack(uid " + Uid + ")";
                case ActionType.SoulSkill:
                    switch (Mode)
                    {
                        case SoulMode.Shoot: return "soulSkill(shoot)";
                        case SoulMode.Walk: return "soulSkill(walk " + GameEngine.CellName(R, C) + ")";
                        case SoulMode.Discard:
                            return "soulSkill(discard iid " + DiscardIid + (HasWalk ? ", walk " + GameEngine.CellName(R, C) : "")
                                + (DenyUid != 0 ? ", deny uid " + DenyUid : "") + ")";
                        case SoulMode.Shield: return "soulSkill(shield)";
                        case SoulMode.Draw: return "soulSkill(draw " + Source.ToString().ToLowerInvariant() + ")";
                        default: return "soulSkill(" + GameEngine.CellName(R, C) + ")";
                    }
                default: return Type.ToString();
            }
        }
    }

    /// <summary>{ ok, reason } returned by every engine command; Uid/Target carry the extras of ok({ uid }) / ok({ target }).</summary>
    public readonly struct ActionResult
    {
        public readonly bool Ok;
        public readonly string Reason;
        public readonly int Uid;
        public readonly int Target;

        private ActionResult(bool ok, string reason, int uid, int target)
        {
            Ok = ok; Reason = reason; Uid = uid; Target = target;
        }

        public static ActionResult Success(int uid = 0, int target = 0) => new ActionResult(true, null, uid, target);
        public static ActionResult Fail(string reason) => new ActionResult(false, reason, 0, 0);

        public override string ToString() => Ok ? "ok" : "fail: " + Reason;
    }
}
