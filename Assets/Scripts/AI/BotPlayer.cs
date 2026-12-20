// BotPlayer.cs — port of bot.js (heuristic opponent).
// Step(state) returns ONE action for the engine to apply, or null when the
// game is over. The UI calls it repeatedly with a delay; tests call it in a loop.
//
// The only randomness in bot.js is Math.random() * 0.01 as a tie-breaker in
// bestCell(). Here it comes from a seeded Mulberry32 so simulations are
// reproducible (and can be mirrored in JS by overriding Math.random).
//
// The Soul action goes by the colour of the bot's Soul (SOULS.md part 8), decided after the
// monsters have acted and without any randomness. bot.js knows the red Soul only.
//
// Keywords (CardKeyword.cs): the bot aims a card only at what GameEngine.ValidTargets lets it
// pick (Fear, Famous) and its purple Soul only at what ValidDenyTargets lets it pick, names a
// target when it summons a unit whose Show off effect needs one, and puts down every trap it can
// pay for, whatever the trap waits for. A unit with Swift acts in the turn it comes in like any
// other unit. With cards that have no keywords it decides exactly as before.
//
// Set 1 (CARDS.md part 7), all of it read from the Effects list of the cards, none of it by name:
// a Choose one takes ATK when the column the unit lands in has something to hit soon and HP
// otherwise; with no monster of its own on the board the bot summons one that does not need a
// friend first; Just Acting stays in the hand when what Famous leaves to pick is not worth it,
// and is not spent on killing a unit whose Killed would heal a Soul that is nearly full anyway;
// a unit that may not attack, or would deal no damage, moves instead; the purple Soul throws
// away a plain monster (no text) before anything else that could still be used.
//
// A Field card that hits what comes onto the board (Enter Damage: Ruins): the bot keeps a
// monster or its boss in the hand while that hit would destroy it at once, and takes the HP of
// a Choose one when the unit would not live through the hit without it. With any other field
// it decides exactly as before.
using System.Collections.Generic;
using System.Linq;
using UTCG.Core;

namespace UTCG.AI
{
    public sealed class BotPlayer
    {
        private readonly Mulberry32 _rng;

        // per-turn memory: units the bot decided to leave in place
        private int _memoTurn = -1;
        private readonly List<int> _skipped = new List<int>();
        // the Soul action was decided this turn: asked once a turn, so a skill the engine turns down cannot loop
        private bool _soulTried;

        /// <summary>A Soul this close to its max HP is "nearly full": healing it is not worth a card.</summary>
        public const int NearlyFull = 2;

        public BotPlayer(uint seed = 1) { _rng = new Mulberry32(seed); }

        /// <summary>
        /// Is the attack of a unit with Attack All worth it: every enemy monster or boss it hits counts
        /// 1 for us (2 when the hit destroys it), every one of our own the same against us.
        /// </summary>
        public static bool AttackAllPays(GameState s, Unit u, int fieldBonus)
        {
            int dmg = GameEngine.EffectiveAtk(s, u) + fieldBonus, score = 0;
            foreach (var t in GameEngine.AttackTargets(s, u))
                score += (t.Owner != u.Owner ? 1 : -1) * (t.Hp <= dmg ? 2 : 1);
            return dmg > 0 && score > 0;
        }

        private static CardInstance FindHand(GameState s, PlayerState pl, System.Func<CardDefinition, bool> pred)
        {
            foreach (var h in pl.Hand) if (pred(s.Cards[h.Cid])) return h;
            return null;
        }

        /// <summary>Value of a unit of player p standing at (r,c). movingUid = the unit that would move there (its old cell counts as empty).</summary>
        public static double LaneScore(GameState s, int p, int r, int c, int movingUid)
        {
            double score = 0;
            var t = GameEngine.FindAttackTargetFrom(s, p, r, c);
            if (t != null) score += t.Kind == UnitKind.Soul ? 4 : 2;
            var soul = s.Units[s.Players[p].SoulUid];
            bool without = GameEngine.IsCellThreatened(s, p, soul.Row, soul.Col, movingUid);
            bool blocks = false;
            if (without)
            {
                bool withBlock = GameEngine.IsCellThreatened(s, p, soul.Row, soul.Col, movingUid, (r, c));
                if (!withBlock) { score += 4; blocks = true; }
            }
            // standing in an enemy lane without protecting the soul just eats damage
            if (!blocks && GameEngine.IsCellThreatened(s, p, r, c, movingUid)) score -= 1;
            return score;
        }

        private struct CellPick { public int R, C; public double Score; }

        private CellPick? BestCell(GameState s, int p, List<(int r, int c)> cells, int movingUid)
        {
            bool found = false;
            int bestR = 0, bestC = 0;
            double bestS = double.NegativeInfinity;
            foreach (var (r, c) in cells)
            {
                double sc = LaneScore(s, p, r, c, movingUid) + _rng.NextDouble() * 0.01;
                if (sc > bestS) { bestS = sc; bestR = r; bestC = c; found = true; }
            }
            if (!found) return null;
            return new CellPick { R = bestR, C = bestC, Score = bestS };
        }

        private GameAction DecideDraw(GameState s, PlayerState me)
        {
            var soul = s.Units[me.SoulUid];
            bool hasItem = FindHand(s, me, c => c.cardType == CardType.Item) != null;
            if (me.ItemDeck.Count > 0 && !hasItem && soul.Hp * 2 <= soul.MaxHp) return GameAction.Draw(DrawSource.Item);
            if (me.Deck.Count > 0) return GameAction.Draw(DrawSource.Deck);
            if (me.ItemDeck.Count > 0) return GameAction.Draw(DrawSource.Item);
            return GameAction.Draw(DrawSource.None);
        }

        private GameAction DecideAct(GameState s, PlayerState me, PlayerState en)
        {
            int bonus = GameEngine.FieldBonus(s);
            var mySoul = s.Units[me.SoulUid];
            var enSoul = s.Units[en.SoulUid];
            // cost and damage come from the card in hand, so the bot follows what the card asset says
            var ja = FindHand(s, me, c => c.cardId == CardDatabase.JustActing);
            var jaCard = ja != null ? s.Cards[ja.Cid] : null;
            int jaCost = jaCard != null ? jaCard.Cost : 0;
            int jaDmg = (jaCard != null ? jaCard.effectAmount : 0) + bonus;
            // what Just Acting may be aimed at: every unit, unless a keyword of the enemy's says otherwise
            var jaTargets = ja != null ? GameEngine.ValidTargets(s, me.Idx, ja.Cid) : new List<int>();
            // D the Soul will want in the Fight phase stays unspent, except for a kill on the enemy Soul
            int spend = me.D - SoulReserve(s, me);

            // 1. lethal (a shield on the enemy Soul takes its share first)
            if (ja != null && me.D >= jaCost && jaTargets.Contains(enSoul.Uid) && enSoul.Hp + GameEngine.ShieldOf(s, enSoul) <= jaDmg) return GameAction.Play(ja.Iid, enSoul.Uid);

            // 2. boss
            if (me.Boss.Revealed && !me.Boss.Summoned)
            {
                var bossCard = s.Cards[me.Boss.Inst.Cid];
                if (spend >= bossCard.Cost && !GameEngine.DiesEntering(s, bossCard.cardId))
                {
                    var cell = BestCell(s, me.Idx, GameEngine.PlaceCells(s, me.Idx), 0);
                    if (cell.HasValue) return GameAction.SummonBoss(cell.Value.R, cell.Value.C, ShowOffTarget(s, me, me.Boss.Inst.Cid),
                        ShowOffChoice(s, me, me.Boss.Inst.Cid, cell.Value.R, cell.Value.C));
                }
            }

            // 3. healing items (cost 0)
            var pie = FindHand(s, me, c => c.cardId == CardDatabase.Pie);
            if (pie != null && mySoul.Hp <= mySoul.MaxHp - 8) return GameAction.Play(pie.Iid, GameAction.NoTarget);
            var bone = FindHand(s, me, c => c.cardId == CardDatabase.DogBone);
            if (bone != null)
            {
                var targets = GameEngine.ValidTargets(s, me.Idx, bone.Cid);
                if (targets.Count > 0)
                {
                    int pick = targets.Contains(mySoul.Uid) ? mySoul.Uid : targets[0];
                    return GameAction.Play(bone.Iid, pick);
                }
            }

            // 4. Just Acting to kill a monster (prefer the one aiming at our soul)
            if (ja != null && spend >= jaCost)
            {
                var threats = GameEngine.ThreatsToSoul(s, me.Idx).Select(u => u.Uid).ToList();
                // not one whose Killed heals the bot's Soul while that Soul is nearly full: the heal would be lost
                bool nearlyFull = mySoul.Hp >= mySoul.MaxHp - NearlyFull;
                var killable = GameEngine.UnitsOf(s, en.Idx)
                    .Where(u => u.Kind != UnitKind.Soul && u.Hp <= jaDmg && jaTargets.Contains(u.Uid))
                    .Where(u => !(nearlyFull && HealsEnemySoulWhenKilled(s, u)))
                    .OrderByDescending(u => threats.Contains(u.Uid) ? 1 : 0)   // stable, like Array.prototype.sort
                    .ThenByDescending(u => GameEngine.EffectiveAtk(s, u))
                    .ToList();
                if (killable.Count > 0) return GameAction.Play(ja.Iid, killable[0].Uid);
            }

            // 4b. a trap goes down as soon as it can be paid for: it takes effect in the opponent's turn
            var trap = FindHand(s, me, c => c.IsPlayCard && c.Has(CardKeyword.Trap) && c.Cost <= spend);
            if (trap != null) return GameAction.Play(trap.Iid, GameAction.NoTarget);

            // 5. summon monsters
            var mon = MonsterToSummon(s, me, spend);
            if (mon != null)
            {
                var cell = BestCell(s, me.Idx, GameEngine.PlaceCells(s, me.Idx), 0);
                if (cell.HasValue) return GameAction.Summon(mon.Iid, cell.Value.R, cell.Value.C, ShowOffTarget(s, me, mon.Cid),
                    ShowOffChoice(s, me, mon.Cid, cell.Value.R, cell.Value.C));
            }

            // 6. Just Acting as chip damage: hit a soul-threatening monster, else the enemy soul
            if (ja != null && spend >= jaCost)
            {
                var threats = GameEngine.ThreatsToSoul(s, me.Idx).Where(u => jaTargets.Contains(u.Uid)).ToList();
                int target = threats.Count > 0 ? threats.OrderBy(u => u.Hp).First().Uid : enSoul.Uid;
                // Fear / Famous: the unit the bot would hit is not always one it may pick. What is left
                // then (a Famous unit that neither dies nor stands in the Soul's lane) is not worth the
                // card: it stays in the hand
                if (jaTargets.Contains(target)) return GameAction.Play(ja.Iid, target);
            }

            return GameAction.EndAct();
        }

        private GameAction DecideFight(GameState s, PlayerState me, PlayerState en)
        {
            var mine = GameEngine.UnitsOf(s, me.Idx)
                .Where(u => u.Kind != UnitKind.Soul && GameEngine.CanUnitAct(s, u) && !_skipped.Contains(u.Uid))
                .OrderByDescending(u => GameEngine.EffectiveAtk(s, u))
                .ToList();
            int bonus = GameEngine.FieldBonus(s);
            foreach (var u in mine)
            {
                // an attack that is allowed and deals damage; otherwise the unit may still move
                bool hits = GameEngine.AttackRestriction(s, u) == null && GameEngine.EffectiveAtk(s, u) + bonus > 0;
                // a unit that hits every monster on the board (Attack All) attacks when that costs the enemy more than us
                bool all = GameEngine.AttacksAll(s, u);
                if (hits && (all ? AttackAllPays(s, u, bonus) : GameEngine.FindAttackTarget(s, u.Uid) != null)) return GameAction.Attack(u.Uid);
                double here = LaneScore(s, me.Idx, u.Row, u.Col, u.Uid);
                var cell = BestCell(s, me.Idx, GameEngine.MoveCells(s, u.Uid), u.Uid);
                if (cell.HasValue && cell.Value.Score > here + 0.5) return GameAction.Move(u.Uid, cell.Value.R, cell.Value.C);
                _skipped.Add(u.Uid);
            }
            // the Soul comes last, once the monsters are done
            var soul = s.Units[me.SoulUid];
            if (!soul.SkillUsed && !_soulTried)
            {
                _soulTried = true;
                var skill = DecideSoul(s, me, en, soul);
                if (skill != null) return skill;
            }
            return GameAction.EndTurn();
        }

        /// <summary>Does the card have an Atk Mod or a Cannot Attack that asks whether another monster of its side is on the board?</summary>
        private static bool AsksForAFriend(CardDefinition card)
        {
            if (card.effects == null) return false;
            foreach (var e in card.effects)
                if ((e.kind == CardEffectKind.AtkMod || e.kind == CardEffectKind.CannotAttack)
                    && (e.when == EffectCondition.NoOtherAlly || e.when == EffectCondition.OtherAlly)) return true;
            return false;
        }

        /// <summary>
        /// The monster of the hand to summon with the D that can be spent: the first one. With no
        /// monster or boss of its own on the board, the first one that does not ask for a friend
        /// (Froggit, Moldsmal before Whimsun, Migosp, Migospel), if there is one. Never one the
        /// current Field card would destroy as it comes in (Enter Damage): it waits for another field.
        /// </summary>
        private static CardInstance MonsterToSummon(GameState s, PlayerState me, int spend)
        {
            bool alone = !GameEngine.UnitsOf(s, me.Idx).Any(u => u.Kind != UnitKind.Soul);
            System.Func<CardDefinition, bool> can = c => c.cardType == CardType.Monster && c.Cost <= spend && !GameEngine.DiesEntering(s, c.cardId);
            var plain = alone ? FindHand(s, me, c => can(c) && !AsksForAFriend(c)) : null;
            return plain ?? FindHand(s, me, can);
        }

        /// <summary>
        /// The entry the bot picks for a card whose Show off is a Choose one; NoChoice for any other
        /// card. ATK when the column the unit lands in has something to hit soon (the enemy Soul in
        /// its line, or an enemy unit with 4 HP or less), HP otherwise. HP always when the current
        /// Field card would destroy the unit as it comes in without it (Enter Damage).
        /// </summary>
        private static int ShowOffChoice(GameState s, PlayerState me, float cid, int r, int c)
        {
            var options = GameEngine.ShowOffOptions(s, cid);
            if (options.Count == 0) return GameAction.NoChoice;
            var ahead = GameEngine.FindAttackTargetFrom(s, me.Idx, r, c);
            bool hit = (ahead != null && ahead.IsSoul)
                || GameEngine.UnitsOf(s, 1 - me.Idx).Any(u => !u.IsSoul && u.Col == c && u.Hp <= 4);
            int enter = GameEngine.FieldEnterDamage(s);
            if (enter > 0 && s.Cards[cid].hp <= enter) hit = false;   // it has to live through the field first
            int best = 0, bestScore = int.MinValue;
            for (int i = 0; i < options.Count; i++)
            {
                var d = options[i];
                int score = d.kind != EffectDoKind.Buff ? 0 : hit ? d.atk * 2 + d.hp : d.hp * 2 + d.atk;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary>Would the death of this unit heal the Soul of its owner's opponent (an On Killed with Heal Soul: Enemy or Both), unless it is silenced?</summary>
        private static bool HealsEnemySoulWhenKilled(GameState s, Unit u)
        {
            if (u.IsSoul || GameEngine.IsSilenced(s, u) || !s.Cards.TryGet(u.Cid, out var card) || card.effects == null) return false;
            foreach (var e in card.effects)
            {
                if (e.kind != CardEffectKind.OnKilled || e.does == null) continue;
                foreach (var d in e.does)
                    if (d.kind == EffectDoKind.HealSoul && d.who != SoulSide.Own && d.amount > 0) return true;
            }
            return false;
        }

        /// <summary>A monster with nothing but numbers: no keyword, no effect, nothing in its Effects list.</summary>
        private static bool IsPlainMonster(CardDefinition card)
        {
            return card.cardType == CardType.Monster && card.Keywords == CardKeyword.None && !card.HasEffect
                && (card.effects == null || card.effects.Count == 0);
        }

        /// <summary>
        /// The target the bot names when it summons this card: NoTarget unless the card has Show off
        /// with an effect that acts on one unit and there is one to pick. Always a unit the engine
        /// lets the bot pick. Damage: the enemy Soul if that ends the game, else the strongest enemy
        /// monster it kills, else the enemy Soul, else the weakest enemy unit. A heal: its own Soul
        /// first. Root / Silence / Stun: the enemy monster with the most ATK.
        /// </summary>
        private static int ShowOffTarget(GameState s, PlayerState me, float cid)
        {
            if (!GameEngine.SummonNeedsTarget(s, me.Idx, cid)) return GameAction.NoTarget;
            var card = s.Cards[cid];
            var valid = GameEngine.ValidTargets(s, me.Idx, cid).Select(uid => s.Units[uid]).ToList();
            var foes = valid.Where(u => u.Owner != me.Idx).ToList();
            Unit pick = null;
            if (card.effectKind == EffectKind.Damage)
            {
                int dmg = card.effectAmount + GameEngine.FieldBonus(s);
                var soul = foes.FirstOrDefault(u => u.IsSoul);
                if (soul != null && soul.Hp + GameEngine.ShieldOf(s, soul) <= dmg) pick = soul;
                if (pick == null) pick = foes.Where(u => !u.IsSoul && u.Hp <= dmg).OrderByDescending(u => u.Atk).FirstOrDefault();
                if (pick == null) pick = soul ?? foes.OrderBy(u => u.Hp).FirstOrDefault();
            }
            else if (card.effectKind == EffectKind.Heal)
                pick = valid.FirstOrDefault(u => u.IsSoul && u.Owner == me.Idx);
            else
                pick = foes.Where(u => !u.IsSoul).OrderByDescending(u => u.Atk).FirstOrDefault() ?? foes.FirstOrDefault();
            return (pick ?? valid[0]).Uid;
        }

        /// <summary>
        /// D to keep through the Act phase for the Soul action of the coming Fight phase: the cost of
        /// the skill when the bot can already see a use for it (yellow: its Soul is in an attack line
        /// or has something to shoot; green: its Soul is in an attack line), otherwise nothing.
        /// </summary>
        private static int SoulReserve(GameState s, PlayerState me)
        {
            var def = SoulDefinition.Get(me.Soul);
            if (def.CostD <= 0 || s.TurnNumber == 1) return 0;   // turn 1 has no Fight phase
            var soul = s.Units[me.SoulUid];
            bool threatened = GameEngine.IsCellThreatened(s, me.Idx, soul.Row, soul.Col);
            bool wanted = me.Soul == SoulColor.Yellow ? threatened || GameEngine.SoulShootTarget(s, me.Idx) != null
                : me.Soul == SoulColor.Green && GameEngine.ThreatsToSoul(s, me.Idx).Count > 0;
            return wanted ? System.Math.Min(def.CostD, me.D) : 0;
        }

        /// <summary>A cell out of every enemy attack line the Soul can walk to, the one nearest its back row; null when there is none.</summary>
        private static (int r, int c)? SafeWalk(GameState s, PlayerState me, Unit soul)
        {
            var safe = GameEngine.SoulWalkCells(s, me.Idx)
                .Where(cell => !GameEngine.IsCellThreatened(s, me.Idx, cell.r, cell.c, soul.Uid))
                .ToList();
            if (safe.Count == 0) return null;
            // prefer the row farthest from the enemy (back row)
            int back = me.Idx == 0 ? 5 : 0;
            return safe.OrderBy(cell => System.Math.Abs(cell.r - back)).First();
        }

        /// <summary>The Soul action of this turn, by colour; null = the Soul does nothing.</summary>
        private static GameAction DecideSoul(GameState s, PlayerState me, PlayerState en, Unit soul)
        {
            if (!GameEngine.SoulActionInfo(s, me.Idx).CanUse) return null;
            bool threatened = GameEngine.IsCellThreatened(s, me.Idx, soul.Row, soul.Col);
            switch (me.Soul)
            {
                case SoulColor.Yellow:
                {
                    // out of the line of fire first, otherwise shoot what is ahead
                    var to = threatened ? SafeWalk(s, me, soul) : null;
                    if (to.HasValue) return GameAction.SoulWalk(to.Value.r, to.Value.c);
                    return GameEngine.SoulShootTarget(s, me.Idx) != null ? GameAction.SoulShoot() : null;
                }
                case SoulColor.Purple:
                {
                    // (a) a red enemy Soul standing where one of our units hits it: keep it there
                    // (unless a Famous unit of the enemy's is the only thing the skill may pick)
                    var enSoul = s.Units[en.SoulUid];
                    bool pin = en.Soul == SoulColor.Red && GameEngine.UnitsOf(s, me.Idx).Any(u =>
                        u.Kind != UnitKind.Soul && !GameEngine.AttacksAll(s, u) && GameEngine.FindAttackTarget(s, u.Uid) == enSoul)
                        && GameEngine.ValidDenyTargets(s, me.Idx).Contains(enSoul.Uid);
                    // (b) our Soul in an attack line and a safe cell along a row or column: walk
                    var to = threatened ? SafeWalk(s, me, soul) : null;
                    if (!pin && !to.HasValue) return null;
                    if (!pin && me.Hand.Count <= 1) return null;   // the last card is worth more than a walk
                    return GameAction.SoulPurple(CardToDiscard(s, me).Iid, to, pin ? enSoul.Uid : 0);
                }
                case SoulColor.Green:
                    return GameEngine.ThreatsToSoul(s, me.Idx).Count > 0 ? GameAction.SoulGreen() : null;
                case SoulColor.Cyan:
                {
                    if (soul.Hp < 8 || !(threatened || me.Hand.Count <= 2)) return null;
                    return GameAction.SoulCyan(me.Deck.Count > 0 ? DrawSource.Deck : DrawSource.Item);
                }
                default:
                {
                    // red: dodge
                    var to = threatened ? SafeWalk(s, me, soul) : null;
                    return to.HasValue ? GameAction.SoulSkill(to.Value.r, to.Value.c) : null;
                }
            }
        }

        /// <summary>
        /// Purple Soul: the hand card to throw away. A card that could not be used anyway comes
        /// first (it costs more than the bot's max D, or it needs a target and has none); then a
        /// plain monster, one with nothing but numbers (Annoying Dog, Froggit), the cheapest of
        /// them; otherwise the cheapest card. The first such card in the hand wins a tie.
        /// </summary>
        private static CardInstance CardToDiscard(GameState s, PlayerState me)
        {
            CardInstance cheapest = null, plain = null;
            foreach (var h in me.Hand)
            {
                var card = s.Cards[h.Cid];
                bool dead = card.Cost > me.MaxD
                    || (GameEngine.NeedsTarget(s, h.Cid) && GameEngine.ValidTargets(s, me.Idx, h.Cid).Count == 0);
                if (dead) return h;
                if (cheapest == null || card.Cost < s.Cards[cheapest.Cid].Cost) cheapest = h;
                if (IsPlainMonster(card) && (plain == null || card.Cost < s.Cards[plain.Cid].Cost)) plain = h;
            }
            return plain ?? cheapest;
        }

        /// <summary>One decision for the current phase; null when the game is over.</summary>
        public GameAction Step(GameState s)
        {
            if (s.Winner.HasValue || s.Phase == Phase.Over) return null;
            if (_memoTurn != s.TurnNumber) { _memoTurn = s.TurnNumber; _skipped.Clear(); _soulTried = false; }
            var me = s.Players[s.Current];
            var en = s.Players[1 - s.Current];
            if (s.Phase == Phase.Draw) return DecideDraw(s, me);
            if (s.Phase == Phase.Act) return DecideAct(s, me, en);
            if (s.Phase == Phase.Fight) return DecideFight(s, me, en);
            return null;
        }

        /// <summary>The recovery the web UI applies when a bot action is rejected: advance the phase.</summary>
        public static GameAction FallbackAction(GameState s)
        {
            var pl = s.Players[s.Current];
            if (s.Phase == Phase.Draw)
                return GameAction.Draw(pl.Deck.Count > 0 ? DrawSource.Deck : (pl.ItemDeck.Count > 0 ? DrawSource.Item : DrawSource.None));
            if (s.Phase == Phase.Act) return GameAction.EndAct();
            return GameAction.EndTurn();
        }
    }
}
