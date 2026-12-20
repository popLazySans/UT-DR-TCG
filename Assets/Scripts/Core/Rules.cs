// Rules.cs — port of DEFAULT_RULES in engine.js. Every assumption the web
// prototype made is a toggle here (see RULES.md). One value differs from the prototype:
// max D stops at 10 (MaxDCap), where the prototype had no cap.
// DiscardZone, ShieldMode and CyanExcludeCurrent are the choices SOULS.md leaves open (part 11).
using System;

namespace UTCG.Core
{
    public enum AttackMode
    {
        /// <summary>Hits the first enemy unit straight ahead, any distance.</summary>
        Line,
        /// <summary>Only the cell directly in front.</summary>
        Adjacent,
    }

    /// <summary>Where the card a purple Soul throws away goes.</summary>
    public enum DiscardZone
    {
        /// <summary>Every card to the Actived zone (what SOULS.md proposed, the rule until 2026-12-19).</summary>
        Actived,
        /// <summary>Every card to the Killed zone.</summary>
        Killed,
        /// <summary>
        /// By the card: a Monster or Boss to the Killed zone, where every monster ends; an Action
        /// or Item to the Actived zone, where they go when used. The owner's ruling of 2026-12-19.
        /// </summary>
        ByCardType,
    }

    public enum ShieldMode
    {
        /// <summary>The shield is a pool: it takes that much damage in all, then it is gone.</summary>
        Pool,
        /// <summary>The shield takes that much off every hit while it lasts.</summary>
        PerHit,
    }

    [Serializable]
    public sealed class Rules
    {
        public int SoulHp = 20;
        public int StartHand = 5;
        public int StartItems = 1;
        public AttackMode AttackMode = AttackMode.Line;
        /// <summary>May monsters move into the enemy's board zone?</summary>
        public bool AllowCrossing = false;
        /// <summary>Do your own units block your attack line?</summary>
        public bool FriendlyBlock = false;
        public bool RotateFieldEachRound = true;
        /// <summary>The most D a player can have: max D grows by 1 a turn up to this. 0 = no cap.</summary>
        public int MaxDCap = 10;
        /// <summary>Purple Soul: the zone its discarded card goes to.</summary>
        public DiscardZone DiscardZone = DiscardZone.ByCardType;
        /// <summary>Green Soul: how the shield takes damage.</summary>
        public ShieldMode ShieldMode = ShieldMode.Pool;
        /// <summary>Cyan Soul: the random cell is never the one the Soul stands on.</summary>
        public bool CyanExcludeCurrent = true;

        public static Rules Default => new Rules();
        public Rules Clone() => (Rules)MemberwiseClone();
    }
}
