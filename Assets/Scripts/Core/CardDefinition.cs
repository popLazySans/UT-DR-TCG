// CardDefinition.cs — the data of one card, as a ScriptableObject asset.
// One asset per card in Assets/Cards (Create > UTCG > Card); the Card Library asset lists
// the cards the game knows, and the Game scene's GameController reads them from there.
//
// The Inspector (Assets/Editor/CardDefinitionEditor.cs) shows the fields in four groups:
//   Data       Card ID, Card Type, Card Name, Card Description
//   Status     Determination Cost (not for Item / Field), Price in G (Item), Atk and HP (Monster / Boss), Effect
//   Reference  Art, BG Sound
//   Soul       Tribe: the Soul colour the card belongs to (None = every Soul can use it)
//   Keywords   the keywords of the card (CardKeyword.cs): Show off, Killed, Famous, ...
//              and what a card says for itself about them: Trap Condition, Auto Target
//   Rules      what the engine computes with. Effect above is only the text printed on the
//              card; what the card really does comes from these fields. A Monster or a Boss
//              uses the effect fields only with Show off or Killed, which say when it happens.
//              A Field has its own three: Bonus Damage (added to every damage), Enter Damage
//              (dealt to every unit that comes onto the board) and Turn Start Heal (HP the Soul
//              of the player whose turn begins gets back), while it is the current field.
//   Effects    Monster / Boss: the list of what the card does besides that (CardEffect.cs):
//              ATK that changes with a condition, a card that may not attack, what happens
//              on Killed and on Show off (with a choice).
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UTCG.Core
{
    /// <summary>The numbers are what the card assets store: add new types at the end, never renumber.</summary>
    public enum CardType { None = 0, Monster = 1, Action = 2, Item = 3, Field = 4, Boss = 5 }
    /// <summary>
    /// The numbers are what the card assets store: add new kinds at the end, never renumber.
    /// Root, Silence and Stun put that state on the target until the end of the next turn.
    /// The last three are what a trap does in the middle of what the opponent does (TRAPS.md,
    /// KeywordDefinition.InterruptEffect), to the unit of the moment; anywhere else they do nothing:
    /// SurviveAt (Trap Condition Lethal Damage) leaves the unit Effect Amount HP (at least 1)
    /// instead of dying; CancelDamageHealFull (Damage, Lethal Damage) cancels the hit and gives
    /// the unit all its HP back; RetargetRandom (Targeted) sends what was aimed at the unit to
    /// another unit of the board at random.
    /// DamageDownTo deals damage to one monster (a boss too, never a Soul) until it has Effect
    /// Amount HP left (at least 1): as much damage as that takes, no field bonus on top. A monster
    /// that has no more HP than that already cannot be picked.
    /// The kinds from SummonToken on are what the heart Actions of ACTIONS.md do (2026-12-23); each
    /// is said in a line at its name below. "Monster" takes in a boss everywhere (the owner's ruling).
    /// </summary>
    public enum EffectKind
    {
        None = 0, Damage = 1, Heal = 2, HealFull = 3, Root = 4, Silence = 5, Stun = 6, SurviveAt = 7, CancelDamageHealFull = 8, RetargetRandom = 9, DamageDownTo = 10,
        /// <summary>Puts a unit of Effect Card (a token) on an empty cell of the player's side, which the player picks. No Show off; the Field card acts on it as on any unit.</summary>
        SummonToken = 11,
        /// <summary>The next item the player buys comes with Effect Amount more of the same, as far as the bag has room; that item is never on sale again. Not added up.</summary>
        ShopBonus = 12,
        /// <summary>Adds Effect Card (an item) to the shop that is open. When one is on sale there already: the player gets Effect Amount G instead.</summary>
        AddShopItem = 13,
        /// <summary>For the rest of the game the player gets Effect Amount more G for every kill that gives G (a unit that costs 0 D gives that much).</summary>
        KillGoldBonus = 14,
        /// <summary>
        /// An enemy monster goes back to its owner's hand (a boss: to its zone, face up; a token is gone). Only one that is the
        /// first unit ahead of the player's monster with the highest D cost, and costs less D than that monster.
        /// </summary>
        ReturnToHand = 15,
        /// <summary>Trap only, Trap Condition Before Move: the unit goes to a cell picked at random among those it could have gone to.</summary>
        MoveRandomly = 16,
        /// <summary>Destroys one monster of the player's own (no damage: no trap for a hit, no G) and gives the player's Soul as much HP back as it had.</summary>
        DestroyHealSoul = 17,
        /// <summary>Moves the player's Soul, or a monster of theirs that is no boss, to the cell behind their boss. Needs the boss on the board and that cell empty.</summary>
        MoveBehindBoss = 18,
        /// <summary>Moves a monster of the player's own that has Famous to the cell in front of their Soul. Needs that cell empty and on their side.</summary>
        MoveBeforeSoul = 19,
        /// <summary>One monster gets Effect Amount max HP and HP, for as long as it is on the board. Not a heal.</summary>
        BuffMaxHp = 20,
        /// <summary>Deals as much damage to one unit as HP has been given back in this game, counted in times (GameState.HealCount). A Soul is left with 1 HP at least.</summary>
        DamageByHeals = 21,
        /// <summary>Trap only, Trap Condition Attack: the attack does not happen; the attacker takes its own ATK as damage instead.</summary>
        ReflectAttack = 22,
        /// <summary>The player's max D goes up by Effect Amount, now and for the rest of the game, past the cap too (Rules.MaxDGainBreaksCap). No D is given.</summary>
        GainMaxD = 23,
        /// <summary>One unit gets Effect Amount HP back and may not move until the end of the next turn.</summary>
        HealRoot = 24,
        /// <summary>
        /// The two sides hit in turn, the player's own first: every hit is a monster of that side
        /// picked at random that hits a monster of the other side picked at random with its ATK (a
        /// boss is a monster, a Soul never), until a monster dies (GameEngine.Duel). A monster with
        /// ATK 0 is never the one that hits. Without a monster on each side, one of them with ATK,
        /// the card is used and nothing happens. No
        /// target is picked.
        /// </summary>
        Duel = 25,
    }
    /// <summary>What has to be true for an Action or Item to be used, besides its cost and its target. The numbers are what the card assets store: add at the end.</summary>
    public enum PlayCondition
    {
        None = 0,
        /// <summary>The player's own boss is on the board.</summary>
        OwnBossOnBoard = 1,
        /// <summary>A boss of either player is on the board.</summary>
        AnyBossOnBoard = 2,
    }
    public enum EffectTarget { None, Any, Enemy, Ally, OwnSoul }
    /// <summary>
    /// What turns a boss card face up. The numbers are what the card assets store: add new kinds at the end.
    /// SummonCount: its owner has summoned Requirement Card that many times.
    /// DamageOrHealCount: units have taken damage or got HP back that many times in this game:
    /// any unit on the board, of either player, a Soul included.
    /// </summary>
    public enum RequirementKind { None, SummonCount, DamageOrHealCount }

    [CreateAssetMenu(fileName = "New Card", menuName = "UTCG/Card", order = 0)]
    public sealed class CardDefinition : ScriptableObject
    {
        // ---------- Data ----------
        [Tooltip("The number the game knows this card by: decks, the boss condition and the bot refer to it. No two cards may share one.")]
        public float cardId;
        public CardType cardType = CardType.None;
        public string cardName = "";
        [Tooltip("What the card is, in words. Shown under the effect text in the card preview.")]
        [TextArea(2, 6)] public string cardDescription = "";

        // ---------- Status ----------
        [Tooltip("D paid to play the card. Item and Field cards cost nothing: the game ignores this for them.")]
        [Min(0)] public int determinationCost;
        [Tooltip("Item only: what the item costs in the shop, in G (gold). Players get G by killing enemy monsters (as much as the monster's Determination Cost).")]
        [Min(0)] public int price;
        [Tooltip("Monster and Boss only")]
        [Min(0)] public int atk;
        [Tooltip("Monster and Boss only")]
        [Min(0)] public int hp;
        [Tooltip("The effect as printed on the card. Text only: the Rules fields below are what the game applies.")]
        [TextArea(2, 6)] public string effect = "";

        // ---------- Reference ----------
        [Tooltip("Still picture of the card: in the hand, on the board, in the card preview. Shown when Art Animation is empty.")]
        public Sprite art;
        [Tooltip("Sprite sheet of the card: a Frame Animation asset (UTCG > GIF to Sprite Sheet... makes one, or Create > UTCG > Frame Animation). Set: the picture moves wherever the card is shown. Empty: the still picture in Art is shown.")]
        public FrameAnimation artAnimation;
        [Tooltip("Background sound of the card. Stored here for later: nothing plays it yet.")]
        public AudioClip bgSound;

        // ---------- Soul ----------
        [Tooltip("The Soul this card belongs to. None: a deck of any Soul can hold it and any Soul can use it. A colour: only a player with that Soul.")]
        public CardTribe tribe = CardTribe.None;

        // ---------- Keywords ----------
        [Tooltip("The keywords of the card (Show off, Killed, Famous, Fear, Root, Silence, Stun, Swift, Fast, Trap). " +
                 "The game reads the ones a card of this type can have: unit keywords on a Monster or a Boss, Fast and Trap on an Action.")]
        public CardKeyword keywords = CardKeyword.None;
        [Tooltip("Trap: what the card waits for in the opponent's turn before it takes effect.")]
        public TrapCondition trapCondition = TrapCondition.TurnStart;
        [Tooltip("Killed and Trap: who the effect acts on, as no player picks then. Always a unit the effect can act on (Effect Kind, Effect Target); otherwise nothing happens.")]
        public AutoTarget autoTarget = AutoTarget.Random;

        // ---------- Rules (engine) ----------
        [Tooltip("Action / Item: what playing the card does (an Action with Trap: what happens when the trap takes effect). Monster / Boss: what happens with Show off (when it is summoned) or Killed (when it dies)")]
        public EffectKind effectKind = EffectKind.None;
        public int effectAmount;
        public EffectTarget effectTarget = EffectTarget.None;
        [Tooltip("Summon Token: the card of the unit that is put on the board. Add Shop Item: the item that is added to the shop. Not read by the other Effect Kinds.")]
        public CardDefinition effectCard;
        [Tooltip("Action / Item: what has to be true for the card to be used, besides its cost and its target.")]
        public PlayCondition playCondition = PlayCondition.None;
        [Tooltip("Monster: a token. No deck can hold it; a card effect puts it on the board (Summon Token). Destroyed or sent back to the hand, it is gone from the game: no Killed zone, no hand.")]
        public bool token;
        [Tooltip("Item: the shop never picks this item when it is stocked. Only a card effect brings it (Add Shop Item, Gain Item).")]
        public bool notInShop;
        [Tooltip("Field: added to every damage dealt while this card is the current field")]
        public int bonusDamage;
        [Tooltip("Field: damage dealt to every unit (Monster or Boss, of either player) that comes onto the board while this card is the current field. " +
                 "After the Show off of the unit. Bonus Damage is added, as to any damage. 0 = none.")]
        [Min(0)] public int enterDamage;
        [Tooltip("Field: HP the Soul of the player whose turn begins gets back, at the start of every turn (of either player) while this card is the current field. " +
                 "Never above the max HP of the Soul. 0 = none.")]
        [Min(0)] public int turnStartHeal;
        [Tooltip("Boss: what turns the boss card face up")]
        public RequirementKind requirementKind = RequirementKind.None;
        [Tooltip("Boss, SummonCount: the monster that has to be summoned")]
        public CardDefinition requirementCard;
        [Tooltip("Boss: how many times. SummonCount: summons of Requirement Card by the owner. " +
                 "DamageOrHealCount: times a unit (Monster, Boss or Soul, of either player) took damage or got HP back")]
        public int requirementCount;

        // ---------- Effects (engine) ----------
        [Tooltip("Monster / Boss: what the card does besides its single effect above (CardEffect.cs). " +
                 "An On Killed or Show Off entry gives the card that keyword by itself. Action / Item: On Play entries, what happens when the card is used (with Choose One: the player picks one).")]
        public List<CardEffect> effects = new List<CardEffect>();

        /// <summary>Item and Field cards are free; every other type pays its Determination cost.</summary>
        public bool HasCost => cardType != CardType.Item && cardType != CardType.Field;
        /// <summary>D the engine takes for this card (0 for the types without a cost).</summary>
        public int Cost => HasCost ? determinationCost : 0;
        /// <summary>What an Item costs in the shop, in G (Rules.ItemShop); 0 for every other type, which the shop does not sell.</summary>
        public int Price => cardType == CardType.Item ? price : 0;
        public bool HasEffect => effectKind != EffectKind.None;
        /// <summary>Does the effect act on one unit that has to be named: damage, heal, or a state put on it?</summary>
        public bool EffectNeedsTarget => effectKind == EffectKind.Damage || effectKind == EffectKind.Heal
            || effectKind == EffectKind.Root || effectKind == EffectKind.Silence || effectKind == EffectKind.Stun
            || effectKind == EffectKind.DamageDownTo || effectKind == EffectKind.ReturnToHand || effectKind == EffectKind.DestroyHealSoul
            || effectKind == EffectKind.MoveBehindBoss || effectKind == EffectKind.MoveBeforeSoul || effectKind == EffectKind.BuffMaxHp
            || effectKind == EffectKind.DamageByHeals || effectKind == EffectKind.HealRoot;
        /// <summary>Does using the card take an empty cell of the player's side, which the player picks (Summon Token)?</summary>
        public bool EffectNeedsCell => effectKind == EffectKind.SummonToken;
        /// <summary>
        /// Action / Item: the On Play entry the player picks one thing of when using the card (Choose
        /// One); null when the card has none. Only the first such entry of the list is a choice.
        /// </summary>
        public CardEffect PlayChoice
        {
            get
            {
                if (!IsPlayCard || effects == null) return null;
                foreach (var e in effects) if (e != null && e.kind == CardEffectKind.OnPlay && e.IsChoice) return e;
                return null;
            }
        }
        /// <summary>Damage Down To: the HP the monster is left with, Effect Amount and at least 1.</summary>
        public int DownToHp => effectAmount < 1 ? 1 : effectAmount;
        /// <summary>Is the effect one a trap does in the middle of what the opponent does (Survive At, Cancel Damage Heal Full, Retarget Random)? It acts on the unit of that moment and needs no target.</summary>
        public bool EffectInterrupts => effectKind == EffectKind.SurviveAt || effectKind == EffectKind.CancelDamageHealFull || effectKind == EffectKind.RetargetRandom
            || effectKind == EffectKind.MoveRandomly || effectKind == EffectKind.ReflectAttack;
        /// <summary>Action or Item: the cards that are used, not summoned.</summary>
        public bool IsPlayCard => cardType == CardType.Action || cardType == CardType.Item;
        /// <summary>
        /// The keywords the game reads on this card: the ticked ones, and Show off / Killed for a
        /// card whose Effects list has such an entry, as far as a card of its type can have them.
        /// </summary>
        public CardKeyword Keywords => (keywords | EffectKeywords) & KeywordDefinition.AllowedOn(cardType);
        /// <summary>The keywords the Effects list brings without a tick: Show off for a Show Off entry, Killed for an On Killed entry.</summary>
        public CardKeyword EffectKeywords
        {
            get
            {
                var found = CardKeyword.None;
                if (effects == null) return found;
                foreach (var e in effects)
                {
                    if (e == null) continue;
                    if (e.kind == CardEffectKind.ShowOff) found |= CardKeyword.ShowOff;
                    else if (e.kind == CardEffectKind.OnKilled) found |= CardKeyword.Killed;
                }
                return found;
            }
        }
        /// <summary>Does the Effects list have an entry of this kind?</summary>
        public bool HasEffects(CardEffectKind kind)
        {
            if (effects == null) return false;
            foreach (var e in effects) if (e != null && e.kind == kind) return true;
            return false;
        }
        /// <summary>
        /// Does the single effect of the card (Effect Kind) happen at this moment: is the box of
        /// Show off or Killed ticked, and is there an effect? The Effects list is not asked.
        /// </summary>
        public bool SingleEffectOn(CardKeyword moment) => HasEffect && (keywords & KeywordDefinition.AllowedOn(cardType) & moment) != 0;
        /// <summary>
        /// Monster / Boss: the Show Off entry the player picks one thing of when summoning (Choose
        /// One); null when the card has none. Only the first such entry of the list is a choice.
        /// </summary>
        public CardEffect ShowOffChoice
        {
            get
            {
                if (!IsUnitCard || effects == null) return null;
                foreach (var e in effects) if (e != null && e.kind == CardEffectKind.ShowOff && e.IsChoice) return e;
                return null;
            }
        }
        /// <summary>Does the card have this keyword (any of them, for a combination)?</summary>
        public bool Has(CardKeyword keyword) => (Keywords & keyword) != 0;
        public bool HasRequirement => requirementKind != RequirementKind.None;
        /// <summary>The card has a sprite sheet with at least one frame: its picture moves.</summary>
        public bool HasArtAnimation => artAnimation != null && artAnimation.FrameCount > 0;
        /// <summary>
        /// The picture of the card when it stands still: Art, or the first frame of the sprite
        /// sheet for a card that has only that. Null: the card has no picture.
        /// </summary>
        public Sprite StillArt
        {
            get
            {
                if (art != null) return art;
                if (artAnimation == null) return null;
                foreach (var frame in artAnimation.frames) if (frame.sprite != null) return frame.sprite;
                return null;
            }
        }
        /// <summary>
        /// The other cards this card has to do with, each once, in the order the card names them:
        /// the token it summons or the item it adds to the shop (Effect Card, for the Effect Kinds
        /// that read it), the field it brings and the items it gives (the Effects list), and the
        /// monster a boss waits for (Requirement Card). Shown beside the card when it is looked at
        /// in the deck builder (CardZoomView).
        /// </summary>
        public List<CardDefinition> RelatedCards
        {
            get
            {
                var found = new List<CardDefinition>();
                if (effectKind == EffectKind.SummonToken || effectKind == EffectKind.AddShopItem) AddRelated(found, effectCard);
                if (effects != null)
                    foreach (var e in effects)
                    {
                        if (e == null || e.does == null) continue;
                        foreach (var d in e.does)
                            if (d != null && (d.kind == EffectDoKind.SetField || d.kind == EffectDoKind.GainItem)) AddRelated(found, d.card);
                    }
                if (requirementKind == RequirementKind.SummonCount) AddRelated(found, requirementCard);
                return found;
            }
        }

        private void AddRelated(List<CardDefinition> found, CardDefinition other)
        {
            if (other != null && other != this && !found.Contains(other)) found.Add(other);
        }

        /// <summary>Monster or Boss: the cards that become a unit with ATK and HP.</summary>
        public bool IsUnitCard => cardType == CardType.Monster || cardType == CardType.Boss;

        /// <summary>A Card ID the way it is written in messages: 1, 2.5, ...</summary>
        public static string FormatId(float cardId) => cardId.ToString(CultureInfo.InvariantCulture);

        /// <summary>Builds a card in memory (CardDatabase.CreateDefault, tests). Not an asset until it is saved as one.</summary>
        public static CardDefinition Create(float cardId, CardType cardType, string cardName, string effect)
        {
            var c = CreateInstance<CardDefinition>();
            c.name = cardName;
            c.cardId = cardId;
            c.cardType = cardType;
            c.cardName = cardName;
            c.effect = effect ?? "";
            return c;
        }
    }
}
