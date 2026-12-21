// Rules.cs — port of DEFAULT_RULES in engine.js. Every assumption the web
// prototype made is a toggle here (see RULES.md). One value differs from the prototype:
// max D stops at 10 (MaxDCap), where the prototype had no cap.
// DiscardZone, ShieldMode and CyanExcludeCurrent are the choices SOULS.md leaves open (part 11).
// ItemShop (on) is the shop, the gold and the bag that replaced the prototype's item deck; off plays as the prototype did.
// The trap knobs at the end are the defaults TRAPS.md part 9 leaves open.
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
        /// <summary>Items dealt into the hand at the start. Only with ItemShop off: with the shop no player has an item to begin with.</summary>
        public int StartItems = 1;
        /// <summary>
        /// Items come from the shop (the owner's ruling of 2026-12-21, second version): no deck holds
        /// items and no player has one to begin with. A player gets G (gold) for each enemy monster
        /// they kill, as much as its D cost; a shop of ShopSize items comes with every Field card
        /// (the first one too) and the player whose turn it is buys from it into their bag (BagSize
        /// at most). An item sold is gone from that shop for both players. Items are used from the
        /// bag through the item menu: one a turn, in the Act phase, and the player who uses one has
        /// no Fight phase that turn. An item in the bag can be dropped (thrown away) in your own turn.
        /// false = the prototype's rule: items come from the item deck, are drawn into the hand
        /// (StartItems at the start, or in the Draw phase instead of a main deck card) and used from
        /// there like an Action, as many as you like; there is no gold and no shop.
        /// </summary>
        public bool ItemShop = true;
        /// <summary>ItemShop: how many items a bag holds. A player with a full bag buys nothing until they use or drop one.</summary>
        public int BagSize = 8;
        /// <summary>ItemShop: how many items each shop puts on sale.</summary>
        public int ShopSize = 5;
        /// <summary>ItemShop: the G each player has when the game begins.</summary>
        public int StartGold = 0;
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

        // ---------- traps (TRAPS.md part 9: the spec writer's defaults, each one a knob) ----------
        /// <summary>How many traps a player may have face down at once. 0 = no limit.</summary>
        public int MaxTraps = 0;
        /// <summary>A trap that has taken effect goes to the Killed zone instead of the Actived zone.</summary>
        public bool SprungTrapToKilled = false;
        /// <summary>A trap that waits for a lethal hit (Trap Condition Lethal Damage, You idiot.) also saves a boss. false = monsters only.</summary>
        public bool TrapSavesBoss = true;
        /// <summary>Retarget Random (Wrong switch) never picks the unit that attacks or the Soul that uses the skill. false = it may.</summary>
        public bool RetargetExcludesSource = true;
        /// <summary>
        /// A trap that waits for a target (Trap Condition Targeted) also takes effect for a card effect
        /// the opponent aims at a unit: an Action, an item, a Show off (the owner's ruling of 2026-12-21
        /// for the last two). false = attacks and Soul skills only.
        /// </summary>
        public bool RetargetOnCardEffects = true;
        /// <summary>Retarget Random never picks a unit with Fear. false = Fear does not count, as Famous does not (nobody picks).</summary>
        public bool RetargetSkipsFear = false;

        public static Rules Default => new Rules();
        public Rules Clone() => (Rules)MemberwiseClone();
    }
}
