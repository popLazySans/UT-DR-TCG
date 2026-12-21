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
    /// </summary>
    public enum EffectKind { None = 0, Damage = 1, Heal = 2, HealFull = 3, Root = 4, Silence = 5, Stun = 6, SurviveAt = 7, CancelDamageHealFull = 8, RetargetRandom = 9 }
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
                 "An On Killed or Show Off entry gives the card that keyword by itself.")]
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
            || effectKind == EffectKind.Root || effectKind == EffectKind.Silence || effectKind == EffectKind.Stun;
        /// <summary>Is the effect one a trap does in the middle of what the opponent does (Survive At, Cancel Damage Heal Full, Retarget Random)? It acts on the unit of that moment and needs no target.</summary>
        public bool EffectInterrupts => effectKind == EffectKind.SurviveAt || effectKind == EffectKind.CancelDamageHealFull || effectKind == EffectKind.RetargetRandom;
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
                foreach (var e in effects) if (e != null && e.IsChoice) return e;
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
