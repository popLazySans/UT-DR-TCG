// CardDefinitionEditor.cs — the Inspector of a card asset (CardDefinition).
// Shows the fields in the groups Data / Status / Reference / Soul / Keywords / Rules / Effects and only
// the ones the chosen Card Type uses: no Determination Cost for an Item or a Field, Bonus
// Damage and Enter Damage only for a Field, Atk and HP
// only for a Monster or a Boss, one tick box for each keyword a card of that type can have,
// Trap Condition for an Action with Trap, Auto Target for a card with Killed or Trap, and the
// Effects list (CardEffect.cs) for a Monster or a Boss, each entry said in words under it.
// It also says when the Card ID is taken by another card and when the card is not in the
// Card Library yet (with a button that adds it).
// A hidden field keeps its value; the game simply does not read it for that type.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UTCG.Core;

namespace UTCG.EditorTools
{
    [CustomEditor(typeof(CardDefinition))]
    [CanEditMultipleObjects]
    public sealed class CardDefinitionEditor : Editor
    {
        /// <summary>
        /// Every serialized field of CardDefinition this Inspector draws. A test compares the list
        /// with the class, so a field added to the class cannot be forgotten here.
        /// </summary>
        public static readonly string[] FieldNames =
        {
            "cardId", "cardType", "cardName", "cardDescription",
            "determinationCost", "price", "atk", "hp", "effect",
            "art", "artAnimation", "bgSound",
            "tribe",
            "keywords", "trapCondition", "autoTarget",
            "effectKind", "effectAmount", "effectTarget", "effectCard", "playCondition", "token", "notInShop", "bonusDamage", "enterDamage", "turnStartHeal",
            "requirementKind", "requirementCard", "requirementCount",
            "effects",
        };

        private readonly Dictionary<string, SerializedProperty> _fields = new Dictionary<string, SerializedProperty>();
        private List<CardDefinition> _allCards = new List<CardDefinition>();
        private CardLibrary _library;

        private void OnEnable()
        {
            _fields.Clear();
            foreach (var name in FieldNames) _fields[name] = serializedObject.FindProperty(name);
            // the Effects list opens unfolded, with what each entry does: that is what the card does in the game
            var effects = _fields["effects"];
            if (effects != null)
            {
                effects.isExpanded = true;
                for (int i = 0; i < effects.arraySize; i++) effects.GetArrayElementAtIndex(i).FindPropertyRelative("does").isExpanded = true;
            }
            _allCards = UtcgCardAssetBuilder.FindCardAssets();
            _library = UtcgCardAssetBuilder.LoadLibrary();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var typeProperty = _fields["cardType"];
            bool mixed = typeProperty.hasMultipleDifferentValues;   // several cards of different types selected: show everything
            var type = (CardType)typeProperty.intValue;
            bool paysCost = mixed || (type != CardType.Item && type != CardType.Field);
            bool isUnit = mixed || type == CardType.Monster || type == CardType.Boss;

            Group("Data");
            Field("cardId", "Card ID");
            if (!serializedObject.isEditingMultipleObjects) DuplicateIdWarning();
            Field("cardType", "Card Type");
            if (!mixed && type == CardType.None)
                EditorGUILayout.HelpBox("Choose a Card Type: the game cannot use a card of type None.", MessageType.Warning);
            Field("cardName", "Card Name");
            Field("cardDescription", "Card Description");

            Group("Status");
            if (paysCost) Field("determinationCost", "Determination Cost");
            if (mixed || type == CardType.Item) Field("price", "Price (G)");
            if (isUnit)
            {
                Field("atk", "Atk");
                Field("hp", "HP");
            }
            Field("effect", "Effect");

            Group("Reference");
            Field("art", "Art");
            Field("artAnimation", "Art Animation");
            ArtNote();
            Field("bgSound", "BG Sound");

            Group("Soul");
            Field("tribe", "Tribe");
            var tribe = _fields["tribe"];
            if (!tribe.hasMultipleDifferentValues && (CardTribe)tribe.intValue != CardTribe.None)
                EditorGUILayout.HelpBox("Only a player whose Soul has this colour can use the card, and only a deck of that Soul can hold it.", MessageType.Info);

            Group("Keywords");
            Keywords(mixed, type);

            Group("Rules (what the game applies)");
            // a unit has an effect only with a keyword that says when it happens
            bool isUnitType = type == CardType.Monster || type == CardType.Boss;
            bool unitEffect = !mixed && isUnitType && AnyCardHas(CardKeyword.ShowOff | CardKeyword.Killed);
            if (mixed || type == CardType.Action || type == CardType.Item || unitEffect) EffectRules(mixed, type);
            if (mixed || type == CardType.Action || type == CardType.Item)
            {
                Field("playCondition", "Play Condition");
                var condition = _fields["playCondition"];
                if (!condition.hasMultipleDifferentValues && (PlayCondition)condition.intValue != PlayCondition.None)
                    EditorGUILayout.HelpBox((PlayCondition)condition.intValue == PlayCondition.OwnBossOnBoard
                        ? "The card can be used only while the player's own boss is on the board."
                        : "The card can be used only while a boss of either player is on the board.", MessageType.Info);
            }
            if (mixed || type == CardType.Item)
            {
                Field("notInShop", "Not In Shop");
                var hidden = _fields["notInShop"];
                if (!hidden.hasMultipleDifferentValues && hidden.boolValue)
                    EditorGUILayout.HelpBox("The shop never picks this item when it is stocked: only a card brings it (Effect Kind Add Shop Item, or Gain Item in an Effects list).", MessageType.Info);
            }
            if (mixed || type == CardType.Monster)
            {
                Field("token", "Token");
                var token = _fields["token"];
                if (!token.hasMultipleDifferentValues && token.boolValue)
                    EditorGUILayout.HelpBox("A token: no deck can hold it. A card puts it on the board (Effect Kind Summon Token, with this card as Effect Card). " +
                        "Destroyed, it is gone from the game (no Killed zone; Rules.TokensToKilled); sent back to the hand, it is gone as well.", MessageType.Info);
            }
            if (mixed || type == CardType.Field) FieldRules(mixed);
            if (mixed || type == CardType.Boss) BossRules();
            if (!mixed && isUnitType && !unitEffect)
                EditorGUILayout.HelpBox((type == CardType.Boss ? "A boss" : "A monster") + " has no effect of its own: it is summoned with its Atk and HP, and its Effect text is shown, nothing more. "
                    + "Tick Show off or Killed above to give it one: the effect fields appear here. "
                    + "What it does besides that (ATK that changes, Cannot Attack, On Killed, Show Off with a choice) is in the Effects list below.", MessageType.Info);
            if (!mixed && type == CardType.None)
                EditorGUILayout.HelpBox("The rule fields appear once the card has a type.", MessageType.None);

            if (isUnit || type == CardType.Action || type == CardType.Item || AnyCardHasEffects()) Effects();

            serializedObject.ApplyModifiedProperties();
            if (!serializedObject.isEditingMultipleObjects) LibraryNotice();
        }

        // ---------- the Effects list ----------
        // Monster / Boss: what the card does besides its single effect. Under the list every entry
        // is said in words, and what can never work is pointed out.
        private void Effects()
        {
            Group("Effects (what the game applies)");
            Field("effects", "Effects");
            if (serializedObject.isEditingMultipleObjects) return;
            var card = (CardDefinition)target;
            string words = CardEffectNotes.DescribeAll(card);
            if (words.Length > 0) EditorGUILayout.HelpBox(words + "\nThe Effect text above is only what the card says; this list is what happens. Silence switches all of it off.", MessageType.Info);
            else EditorGUILayout.HelpBox(card.IsPlayCard
                ? "Empty: the card has no effect from this list. Add an entry of Kind On Play: what happens when the card is used (Set Field, Gain Item), with Choose One a choice of one."
                : "Empty: the card has no effect from this list. Add an entry and choose its Kind: Atk Mod, Cannot Attack, On Killed, Show Off or Attack All.", MessageType.None);
            foreach (string problem in CardEffectNotes.Problems(card)) EditorGUILayout.HelpBox(problem, MessageType.Warning);
        }

        private bool AnyCardHasEffects()
        {
            foreach (var selected in targets)
            {
                var card = (CardDefinition)selected;
                if (card.effects != null && card.effects.Count > 0) return true;
            }
            return false;
        }

        // ---------- keywords ----------
        // One tick box for each keyword a card of this type can have (all of them while cards of
        // different types are selected). The field is a set of bits: a box changes its own bit and
        // leaves the others as they are, on every selected card.
        private void Keywords(bool mixed, CardType type)
        {
            var allowed = mixed ? KeywordDefinition.Known : KeywordDefinition.AllowedOn(type);
            if (allowed == CardKeyword.None)
            {
                EditorGUILayout.HelpBox("A card of this type has no keywords. A Monster or a Boss can have Show off, Killed, Famous, Fear, Root, Silence, Stun and Swift; "
                    + "an Action can have Fast and Trap. An Item or a Field has none.", MessageType.None);
            }
            foreach (var definition in KeywordDefinition.All)
            {
                if ((allowed & definition.Keyword) == 0) continue;
                bool all = true, any = false;
                foreach (var selected in targets)
                {
                    bool has = (((CardDefinition)selected).keywords & definition.Keyword) != 0;
                    all &= has; any |= has;
                }
                EditorGUI.showMixedValue = any && !all;
                EditorGUI.BeginChangeCheck();
                bool on = EditorGUILayout.ToggleLeft(new GUIContent(definition.Name, definition.Rule), all);
                bool changed = EditorGUI.EndChangeCheck();
                EditorGUI.showMixedValue = false;
                if (changed) SetKeyword(definition.Keyword, on);
                else if (any) EditorGUILayout.HelpBox(definition.Rule, MessageType.None);
            }
            // Show off / Killed that come from the Effects list: the card has them without a tick
            var fromEffects = CardKeyword.None;
            foreach (var selected in targets) fromEffects |= ((CardDefinition)selected).EffectKeywords & allowed;
            if (fromEffects != CardKeyword.None)
                EditorGUILayout.HelpBox("From the Effects list below, without a tick: " + KeywordDefinition.Names(fromEffects, ", ")
                    + ". The tick box is only for the single effect of the Rules group.", MessageType.Info);
            if (mixed) return;
            // ticked while the card had another type: kept, not read
            var ignored = CardKeyword.None;
            foreach (var selected in targets) ignored |= ((CardDefinition)selected).keywords & KeywordDefinition.Known & ~allowed;
            if (ignored != CardKeyword.None)
            {
                EditorGUILayout.HelpBox("Also ticked, but not read for a card of type " + type + ": " + KeywordDefinition.Names(ignored, ", ") + ".", MessageType.Warning);
                if (GUILayout.Button("Remove " + KeywordDefinition.Names(ignored, ", "))) SetKeyword(ignored, false);
            }
        }

        private void SetKeyword(CardKeyword keyword, bool on)
        {
            serializedObject.ApplyModifiedProperties();   // what was typed into other fields in this pass first
            SetKeyword(targets, keyword, on);
            serializedObject.Update();
        }

        /// <summary>Every one of the cards gets (on) or loses these keyword bits and keeps its other ones. Can be undone.</summary>
        public static void SetKeyword(Object[] cards, CardKeyword keyword, bool on)
        {
            foreach (var card in cards)
            {
                var one = new SerializedObject(card);
                var property = one.FindProperty("keywords");
                property.intValue = on ? property.intValue | (int)keyword : property.intValue & ~(int)keyword;
                one.ApplyModifiedProperties();
            }
        }

        private bool AnyCardHas(CardKeyword keyword)
        {
            foreach (var selected in targets)
                if ((((CardDefinition)selected).keywords & keyword) != 0) return true;
            return false;
        }

        private void EffectRules(bool mixed, CardType type)
        {
            Field("effectKind", "Effect Kind");
            Field("effectAmount", "Effect Amount");
            Field("effectTarget", "Effect Target");
            var kindNow = _fields["effectKind"];
            if (mixed || kindNow.hasMultipleDifferentValues || (EffectKind)kindNow.intValue == EffectKind.SummonToken || (EffectKind)kindNow.intValue == EffectKind.AddShopItem
                || _fields["effectCard"].objectReferenceValue != null)
                Field("effectCard", "Effect Card");
            // what a card says for itself when its effect happens with no player there to pick
            bool trap = mixed || (type == CardType.Action && AnyCardHas(CardKeyword.Trap));
            bool killed = mixed || ((type == CardType.Monster || type == CardType.Boss) && AnyCardHas(CardKeyword.Killed));
            if (trap) Field("trapCondition", "Trap Condition");
            if (trap || killed) Field("autoTarget", "Auto Target");
            var kind = _fields["effectKind"];
            if (kind.hasMultipleDifferentValues) return;
            bool needsTarget = true;
            string does;
            switch ((EffectKind)kind.intValue)
            {
                case EffectKind.Damage:
                    does = "Deals Effect Amount damage (plus the field bonus) to one unit: any unit when Effect Target is Any, otherwise an enemy unit.";
                    break;
                case EffectKind.Heal:
                    does = "Restores Effect Amount HP to one of the player's own wounded units.";
                    break;
                case EffectKind.HealFull:
                    does = "Restores the player's own Soul to full HP. Effect Amount and Effect Target are not used.";
                    needsTarget = false;
                    break;
                case EffectKind.Root:
                    does = "One unit may not move until the end of the next turn. " + StateTargets;
                    break;
                case EffectKind.Silence:
                    does = "One unit is silenced until the end of the next turn: a Soul may not use its skill, a monster or boss has no text (keywords, Effects list). " + StateTargets;
                    break;
                case EffectKind.Stun:
                    does = "Root and Silence together: one unit may not move and is silenced until the end of the next turn. " + StateTargets;
                    break;
                case EffectKind.SurviveAt:
                    does = "Trap only, Trap Condition Lethal Damage: the unit that would die keeps Effect Amount HP (at least 1) instead; it does not go to the Killed zone " +
                           "and its Killed effect does not happen. Effect Target and Auto Target are not used.";
                    needsTarget = false;
                    break;
                case EffectKind.CancelDamageHealFull:
                    does = "Trap only, Trap Condition Damage or Lethal Damage: the hit is cancelled and the unit gets all its HP back. " +
                           "Effect Amount, Effect Target and Auto Target are not used.";
                    needsTarget = false;
                    break;
                case EffectKind.RetargetRandom:
                    does = "Trap only, Trap Condition Targeted: the attack, shot, ban on moving or card effect goes to another unit picked at random " +
                           "(not the one it was aimed at, not the one that made it; Rules.RetargetExcludesSource). Effect Amount, Effect Target and Auto Target are not used.";
                    needsTarget = false;
                    break;
                case EffectKind.DamageDownTo:
                    does = "Deals damage to one monster (a boss too, never a Soul) until it has Effect Amount HP left (at least 1); the field bonus is not added. " +
                           "A monster with no more HP than that cannot be picked. An enemy monster; one of the player's own when Effect Target is Ally; any monster when it is Any.";
                    break;
                case EffectKind.SummonToken:
                    does = "Puts one unit of Effect Card (a Monster marked Token) on an empty cell of the player's side, which the player picks like a summon's. " +
                           "No Show off; the current Field card acts on it as on any unit. Effect Amount and Effect Target are not used.";
                    needsTarget = false;
                    break;
                case EffectKind.ShopBonus:
                    does = "The next item the player buys comes with Effect Amount more of the same, as far as the bag has room, and no shop of this game stocks that item again. " +
                           "Cannot be used while one such effect still waits. Needs the shop (Rules.ItemShop). Effect Target is not used.";
                    needsTarget = false;
                    break;
                case EffectKind.AddShopItem:
                    does = "Adds Effect Card (an Item) to the shop that is open, as one more place. When one is on sale there already, the player gets Effect Amount G instead. " +
                           "Needs the shop (Rules.ItemShop). Effect Target is not used.";
                    needsTarget = false;
                    break;
                case EffectKind.KillGoldBonus:
                    does = "For the rest of the game the player gets Effect Amount more G for every enemy unit they kill, one that costs 0 D too. Used again, it adds up (Rules.KillGoldBonusStacks). " +
                           "Needs the shop (Rules.ItemShop). Effect Target is not used.";
                    needsTarget = false;
                    break;
                case EffectKind.ReturnToHand:
                    does = "One enemy monster goes back to its owner's hand (a boss to its zone, face up; a token is gone). Only one that stands ahead of the player's monster with the highest D cost, " +
                           "as the first unit of its attack line, and costs less D than it (Rules.BounceAdjacentOnly, Rules.BounceBoss). Effect Amount and Effect Target are not used.";
                    break;
                case EffectKind.MoveRandomly:
                    does = "Trap only, Trap Condition Before Move: the unit that is about to move goes to another of the cells it could have gone to, picked at random. " +
                           "Effect Amount, Effect Target and Auto Target are not used.";
                    needsTarget = false;
                    break;
                case EffectKind.DestroyHealSoul:
                    does = "Destroys one monster of the player's own (a boss too: Rules.DestroyTargetsBoss) and gives the player's Soul as much HP back as it had. " +
                           "Not damage: no trap that waits for a hit, no G; its card goes to the Killed zone and its Killed effect happens. Effect Amount and Effect Target are not used.";
                    break;
                case EffectKind.MoveBehindBoss:
                    does = "Moves the player's Soul, or one monster of theirs that is no boss, to the cell behind their boss. Needs the boss on the board, that cell empty, and a unit that may change position. " +
                           "Effect Amount and Effect Target are not used.";
                    break;
                case EffectKind.MoveBeforeSoul:
                    does = "Moves one monster of the player's own that has Famous to the cell in front of their Soul. Needs that cell empty and on the player's side, and a unit that may change position. " +
                           "Effect Amount and Effect Target are not used.";
                    break;
                case EffectKind.BuffMaxHp:
                    does = "One monster (a boss too, never a Soul) gets Effect Amount max HP and HP for as long as it is on the board. Not a heal (Rules.BuffCountsAsHeal). " +
                           "Any monster when Effect Target is Any; one of the player's own when it is Ally; otherwise an enemy's.";
                    break;
                case EffectKind.DamageByHeals:
                    does = "Deals as much damage to one unit as HP has been given back in this game, counted in times (plus the field bonus). A Soul is left with 1 HP at least. " +
                           "Cannot be used while the count is 0 (Rules.CountDamageNeedsCount). In the Effect text, " + CardDatabase.HealCountMark + " is shown as the count. " +
                           "Any unit when Effect Target is Any; one of the player's own when it is Ally; otherwise an enemy's. Effect Amount is not used.";
                    break;
                case EffectKind.ReflectAttack:
                    does = "Trap only, Trap Condition Attack: the attack does not happen; the attacker takes its own ATK as damage instead and has used its action. " +
                           "Effect Amount, Effect Target and Auto Target are not used.";
                    needsTarget = false;
                    break;
                case EffectKind.GainMaxD:
                    does = "The player's max D goes up by Effect Amount, now and for the rest of the game, past the cap too (Rules.MaxDGainBreaksCap). No D is given (Rules.MaxDGainRefills). Effect Target is not used.";
                    needsTarget = false;
                    break;
                case EffectKind.HealRoot:
                    does = "One unit gets Effect Amount HP back and may not move until the end of the next turn. " +
                           "Any unit when Effect Target is Any; one of the player's own when it is Ally; otherwise an enemy's.";
                    break;
                case EffectKind.Duel:
                    does = "The two sides hit in turn, the player's own first, until a monster dies: every hit is a monster of that side picked at random that hits " +
                           "a monster of the other side picked at random with its ATK (a boss too, never a Soul; Rules.DuelRepicksEachHit off: the first two fight it out). A monster with ATK 0 never hits. Without a monster on each side, one of them with ATK, the card is used and nothing happens. " +
                           "Effect Amount and Effect Target are not used.";
                    needsTarget = false;
                    break;
                default:
                    does = "The card does nothing.";
                    needsTarget = false;
                    break;
            }
            if (!mixed) does += "\n" + WhenAndWho(type, needsTarget);
            EditorGUILayout.HelpBox(does + "\nThe Effect text above is only what the card says; these fields are what happens.", MessageType.Info);
            if (!mixed) InterruptWarning(type, (EffectKind)kind.intValue);
            if (mixed || !needsTarget || !(trap || killed)) return;
            var target = _fields["effectTarget"];
            var auto = _fields["autoTarget"];
            if (target.hasMultipleDifferentValues || auto.hasMultipleDifferentValues) return;
            if (!AutoTargetCanWork((EffectKind)kind.intValue, (EffectTarget)target.intValue, (AutoTarget)auto.intValue))
                EditorGUILayout.HelpBox("With this Effect Kind and Effect Target the effect can never act on the unit Auto Target names (" + Shown((AutoTarget)auto.intValue)
                    + "): nothing will happen. Change Effect Target or Auto Target.", MessageType.Warning);
        }

        // TRAPS.md: the three effects that change what the opponent is doing work only on a trap,
        // at the moment of their own condition; at another condition, or on another card, the trap
        // turns up and does nothing (or the card does nothing)
        private void InterruptWarning(CardType type, EffectKind kind)
        {
            bool isTrap = type == CardType.Action && AnyCardHas(CardKeyword.Trap);
            bool interruptKind = kind == EffectKind.SurviveAt || kind == EffectKind.CancelDamageHealFull || kind == EffectKind.RetargetRandom
                || kind == EffectKind.MoveRandomly || kind == EffectKind.ReflectAttack;
            if (!isTrap)
            {
                if (interruptKind)
                    EditorGUILayout.HelpBox("Effect Kind " + Shown(kind) + " works only on an Action card with the keyword Trap: this card does nothing.", MessageType.Warning);
                return;
            }
            var condition = _fields["trapCondition"];
            if (kind == EffectKind.None || condition.hasMultipleDifferentValues) return;
            var when = (TrapCondition)condition.intValue;
            if (KeywordDefinition.EffectWorksAt(when, kind)) return;
            string say = KeywordDefinition.Interrupts(when)
                ? "At Trap Condition " + Shown(when) + " only Effect Kind " + Shown(KeywordDefinition.InterruptEffect(when)) +
                  (when == TrapCondition.LethalDamage ? " (or " + Shown(EffectKind.CancelDamageHealFull) + ")" : "") + " does something"
                : "Effect Kind " + Shown(kind) + " does something only at Trap Condition " +
                  (kind == EffectKind.SurviveAt ? Shown(TrapCondition.LethalDamage) : kind == EffectKind.RetargetRandom ? Shown(TrapCondition.Targeted)
                      : kind == EffectKind.MoveRandomly ? Shown(TrapCondition.BeforeMove) : kind == EffectKind.ReflectAttack ? Shown(TrapCondition.Attack)
                      : Shown(TrapCondition.Damage) + " or " + Shown(TrapCondition.LethalDamage));
            EditorGUILayout.HelpBox(say + ": this trap will turn up and do nothing.", MessageType.Warning);
        }

        /// <summary>
        /// Can an effect of this kind, aimed by this Effect Target, ever act on the unit this Auto
        /// Target names? The Soul of the other side is never healed and is given a state only when
        /// Effect Target is not Ally; the owner's own Soul is damaged only when Effect Target is Any
        /// and is given a state only when it is Any or Ally.
        /// </summary>
        public static bool AutoTargetCanWork(EffectKind kind, EffectTarget target, AutoTarget auto)
        {
            bool state = kind == EffectKind.Root || kind == EffectKind.Silence || kind == EffectKind.Stun;
            if (kind == EffectKind.DamageDownTo) return auto != AutoTarget.EnemySoul && auto != AutoTarget.OwnSoul;   // monsters and bosses, no Soul
            if (auto == AutoTarget.EnemySoul) return kind == EffectKind.Damage || (state && target != EffectTarget.Ally);
            if (auto == AutoTarget.OwnSoul)
                return kind == EffectKind.Heal || (kind == EffectKind.Damage && target == EffectTarget.Any)
                    || (state && (target == EffectTarget.Any || target == EffectTarget.Ally));
            return true;
        }

        private const string StateTargets = "An enemy unit; one of the player's own when Effect Target is Ally; any unit when it is Any. Effect Amount is not used.";

        // when the effect happens and who picks the unit it acts on: decided by the type and the keywords
        private string WhenAndWho(CardType type, bool needsTarget)
        {
            if (type == CardType.Action || type == CardType.Item)
            {
                if (type == CardType.Action && AnyCardHas(CardKeyword.Trap))
                {
                    var condition = _fields["trapCondition"];
                    string when = condition.hasMultipleDifferentValues ? "Trap: it happens in the opponent's turn, when what Trap Condition names happens."
                        : "Trap Condition " + Shown((TrapCondition)condition.intValue) + ": " + KeywordDefinition.TrapRule((TrapCondition)condition.intValue);
                    return when + (needsTarget ? "\n" + WhoWithoutAPlayer() : "");
                }
                return "It happens when the card is used" + (needsTarget ? "; the player picks the unit (keywords of the units: Fear, Famous)." : ".");
            }
            var lines = new List<string>();
            if (AnyCardHas(CardKeyword.ShowOff))
                lines.Add("Show off: it happens when the unit is summoned" + (needsTarget ? "; the player picks the unit together with the cell (Fear, Famous)." : "."));
            if (AnyCardHas(CardKeyword.Killed))
                lines.Add("Killed: it happens when the unit dies" + (needsTarget ? ". " + WhoWithoutAPlayer() : "."));
            return string.Join("\n", lines);
        }

        // who an effect with a target acts on when nobody picks: the Auto Target of the card, in words
        private string WhoWithoutAPlayer()
        {
            var auto = _fields["autoTarget"];
            if (auto.hasMultipleDifferentValues) return "Nobody picks then: Auto Target says who it acts on.";
            return "Nobody picks then. Auto Target " + Shown((AutoTarget)auto.intValue) + ": " + KeywordDefinition.AutoTargetRule((AutoTarget)auto.intValue)
                + " Always a unit the effect can act on (Effect Target), otherwise nothing happens.";
        }

        // a value as its dropdown shows it: "Trigger Unit" for TriggerUnit
        private static string Shown(System.Enum value) => ObjectNames.NicifyVariableName(value.ToString());

        // a Field card: what it does while it is the current field, said in words under its two numbers
        private void FieldRules(bool mixed)
        {
            Field("bonusDamage", "Bonus Damage");
            Field("enterDamage", "Enter Damage");
            Field("turnStartHeal", "Turn Start Heal");
            var bonus = _fields["bonusDamage"];
            var enter = _fields["enterDamage"];
            var heal = _fields["turnStartHeal"];
            if (mixed || bonus.hasMultipleDifferentValues || enter.hasMultipleDifferentValues || heal.hasMultipleDifferentValues) return;
            var lines = new List<string>();
            if (bonus.intValue != 0)
                lines.Add("Every damage dealt is " + (bonus.intValue > 0 ? "raised by " + bonus.intValue : "lowered by " + -bonus.intValue) + ", whatever deals it.");
            if (enter.intValue > 0)
                lines.Add("Every unit that comes onto the board (Monster or Boss, of either player) takes " + (enter.intValue + bonus.intValue)
                    + " damage" + (bonus.intValue != 0 ? " (Enter Damage and Bonus Damage)" : "") + ", after its Show off. A unit it destroys goes to the Killed zone and its Killed effect happens.");
            if (heal.intValue > 0)
                lines.Add("At the start of every turn the Soul of the player whose turn it is gets " + heal.intValue + " HP back, never above its max HP. Each player on their own turns.");
            if (lines.Count == 0) lines.Add("The card does nothing while it is the current field.");
            EditorGUILayout.HelpBox(string.Join("\n", lines) + "\nOnly while this card is the current field. The Effect text above is only what the card says; these fields are what happens.", MessageType.Info);
        }

        private void BossRules()
        {
            Field("requirementKind", "Requirement Kind");
            Field("requirementCard", "Requirement Card");
            Field("requirementCount", "Requirement Count");
            var kind = _fields["requirementKind"];
            if (kind.hasMultipleDifferentValues) return;
            if ((RequirementKind)kind.intValue == RequirementKind.SummonCount)
                EditorGUILayout.HelpBox("The boss lies face down until its owner has summoned Requirement Card that many times.", MessageType.Info);
            else if ((RequirementKind)kind.intValue == RequirementKind.DamageOrHealCount)
                EditorGUILayout.HelpBox("The boss lies face down until units have taken damage or got HP back Requirement Count times in this game: any unit on the board, "
                    + "of either player, a Soul included. A hit or a heal that changes no HP is not counted. Requirement Card is not read.", MessageType.Info);
            else
                EditorGUILayout.HelpBox("Without a requirement the boss is never turned face up, so it can never be summoned.", MessageType.Warning);
        }

        private void DuplicateIdWarning()
        {
            var card = (CardDefinition)target;
            float id = _fields["cardId"].floatValue;
            foreach (var other in _allCards)
            {
                if (other == null || other == card || other.cardId != id) continue;
                EditorGUILayout.HelpBox("Card ID " + CardDefinition.FormatId(id) + " is already used by \"" + other.name
                    + "\". Two cards with one Card ID cannot be in the same Card Library.", MessageType.Error);
                return;
            }
        }

        private void LibraryNotice()
        {
            var card = (CardDefinition)target;
            if (_library == null || _library.cards.Contains(card)) return;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("This card is not in \"" + _library.name + "\", so the game does not know it.", MessageType.Info);
            if (GUILayout.Button("Add to " + _library.name))
            {
                Undo.RecordObject(_library, "Add card to library");
                _library.cards.Add(card);
                EditorUtility.SetDirty(_library);
            }
        }

        private static void Group(string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        // which of the two pictures the game shows, said under the fields
        private void ArtNote()
        {
            var animation = _fields["artAnimation"];
            if (animation.hasMultipleDifferentValues) return;
            var asset = animation.objectReferenceValue as FrameAnimation;
            if (asset == null) return;
            bool hasStill = _fields["art"].hasMultipleDifferentValues || _fields["art"].objectReferenceValue != null;
            if (asset.FrameCount == 0)
                EditorGUILayout.HelpBox("Art Animation has no frames: the game shows " + (hasStill ? "the still picture in Art." : "no picture."), MessageType.Warning);
            else
                EditorGUILayout.HelpBox("The picture moves: " + asset.FrameCount + " frames, " + asset.TotalSeconds.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                    + " s" + (asset.loop ? ", looping" : ", played once") + ". Art is not shown while Art Animation is set.", MessageType.None);
        }

        private void Field(string name, string label)
        {
            var property = _fields[name];
            EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);
        }
    }
}
