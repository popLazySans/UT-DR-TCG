// GameAction.cs — the command objects accepted by GameEngine.Apply, mirroring
// the nine action types of applyAction(state, action) in engine.js.
namespace UTCG.Core
{
    public enum ActionType { Draw, Summon, SummonBoss, Play, EndAct, Move, Attack, SoulSkill, EndTurn }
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
        public int Iid;             // summon, play
        public int Uid;             // move, attack
        public int R, C;            // summon, summonBoss, move, soulSkill (red, yellow walk, purple walk)
        public int Target = NoTarget; // play; summon and summonBoss of a card whose Show off effect needs a target
        public SoulMode Mode;       // soulSkill: yellow shoot or walk; set by the factories of the other colours as well
        public int DiscardIid;      // soulSkill, purple: the hand card thrown away
        public bool HasWalk;        // soulSkill, purple: the Soul walks to (R, C)
        public int DenyUid;         // soulSkill, purple: the unit that may not move; 0 = none
        public int Choice = NoChoice; // summon, summonBoss of a card whose Show off is a Choose one: the entry picked (0, 1, ...)

        public static GameAction Draw(DrawSource source) => new GameAction { Type = ActionType.Draw, Source = source };
        /// <param name="target">the unit a Show off effect with a target is aimed at (GameEngine.SummonNeedsTarget)</param>
        public static GameAction Summon(int iid, int r, int c, int target = NoTarget, int choice = NoChoice) => new GameAction { Type = ActionType.Summon, Iid = iid, R = r, C = c, Target = target, Choice = choice };
        /// <param name="target">as for Summon</param>
        public static GameAction SummonBoss(int r, int c, int target = NoTarget, int choice = NoChoice) => new GameAction { Type = ActionType.SummonBoss, R = r, C = c, Target = target, Choice = choice };
        public static GameAction Play(int iid, int target = NoTarget) => new GameAction { Type = ActionType.Play, Iid = iid, Target = target };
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
                case ActionType.Play: return "play(iid " + Iid + (Target != NoTarget ? ", target " + Target : "") + ")";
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
