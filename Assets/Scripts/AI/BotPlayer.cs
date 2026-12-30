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
// target when it summons a unit whose Show off effect needs one. A unit with Swift acts in the
// turn it comes in like any other unit. With cards that have no keywords it decides exactly as before.
// Traps (TRAPS.md part 7): the bot puts one down after its monsters, with the D they left, when it
// is worth it (TrapWorthSetting): a trap that guards its monsters once it has one worth 1 D, one
// that waits for a target once its Soul is threatened or the enemy has two monsters; it never puts
// down a card of another Soul. It never looks at the enemy's traps, only at how many there are:
// while there are any, its weakest unit acts first, to spring them cheaply.
// A card that leaves a monster with little HP (Damage Down To: You idiot.) goes on the enemy monster
// that loses the most by it, when that is DownToWorth HP or more.
//
// Set 1 (CARDS.md part 7), all of it read from the Effects list of the cards, none of it by name:
// a Choose one takes ATK when the column the unit lands in has something to hit soon and HP
// otherwise; with no monster of its own on the board the bot summons one that does not need a
// friend first; Just Acting stays in the hand when what Famous leaves to pick is not worth it,
// and is not spent on killing a unit whose Killed would heal a Soul that is nearly full anyway;
// a unit that may not attack, or would deal no damage, moves instead; the purple Soul throws
// away a plain monster (no text) before anything else that could still be used.
//
// The shop (Rules.ItemShop, on by default): the bot draws from the main deck only. In its Act and
// Fight phases it first buys what it wants from the shop (ItemToBuy): the dearest item it can pay
// for, or nothing while it saves up for a dearer one and has an item already; it never drops one.
// An item costs the Fight phase of the turn, so the bot decides on using one from its bag last in
// its Act phase: it heals its Soul in full when it is down to half its HP, and uses any other heal
// only in a turn in which none of its units would attack and its Soul would not act anyway
// (ItemToUse). With the shop off it plays items from the hand as before.
//
// The heart Actions of ACTIONS.md (HeartAction), read from the Effect Kind of the cards, never
// their names. Before its monsters: a full heal of its Soul (Fill your DETERMINATION) when the Soul
// is FullHealWorth HP short; more max D or more G for kills (Education, Pink spare) as soon as its
// Soul is in no attack line; damage by the number of heals (Paw sweep) when that kills an enemy
// monster of CountDamageKillCost D or more, or the count is CountDamageWorth or more; its own
// monster eaten for HP (Devour) when the Soul misses at least that monster's HP, one that comes
// back to the deck first, never its boss nor the unit that stands between its Soul and an attack;
// an enemy monster sent back to the hand (Not now), the one with the highest D; its Soul or a
// weak monster out of an attack line behind its boss (Take my hand); a Famous monster in front
// of its Soul while that is in an attack line (ZZZ block the way); a token as a blocker then, too;
// a fight between monsters picked at random (Duel: Kill or be Killed) when, played in the head,
// a monster of the enemy dies at least twice for every time one of its own does (DuelPays).
// After its monsters and its traps, with the D that is left: a token, more max HP for its dearest
// monster, an item for the shop, a card that gives an item or changes the field (the item first).
// A card that gives more of what it buys next (Take too much) comes before it buys. It never uses
// a card that gives an item while its bag is full: the engine does not let it (WhyCannotPlay).
// Items it has no other use for: one that deals damage on the enemy Soul when that ends the game,
// otherwise, like a heal, in a turn in which its Fight phase would bring nothing.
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
        /// <summary>HP an enemy monster has to lose for a Damage Down To card (You idiot.) to be worth playing on it.</summary>
        public const int DownToWorth = 2;
        /// <summary>HP the bot's Soul has to miss for an Action that heals it in full (Fill your DETERMINATION) to be worth its D.</summary>
        public const int FullHealWorth = 10;
        /// <summary>Damage By Heals (Paw sweep): the D cost an enemy monster has to have for killing it to be worth the card.</summary>
        public const int CountDamageKillCost = 3;
        /// <summary>Damage By Heals (Paw sweep): the count from which the card is used whatever it kills.</summary>
        public const int CountDamageWorth = 5;
        /// <summary>Duel (Kill or be Killed): the pairings the bot's monster has to win for every one it loses.</summary>
        public const int DuelWinsPerLoss = 2;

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
            // with the shop there is no item deck: only the main deck to draw from
            if (s.Rules.ItemShop) return GameAction.Draw(me.Deck.Count > 0 ? DrawSource.Deck : DrawSource.None);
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

            // 3. healing items (cost 0) from the hand (the prototype's rule). From the bag they come
            // last (7.): one costs the Fight phase, so the rest of the Act phase is played first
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

            // 4b. a card that leaves a monster with little HP (Damage Down To: You idiot.), read from the
            // effect of the card: on the enemy monster that loses the most by it, one aiming at the
            // bot's Soul first, and only when that is at least what Just Acting deals for the same D
            var down = FindHand(s, me, c => c.cardType == CardType.Action && c.effectKind == EffectKind.DamageDownTo && !c.Has(CardKeyword.Trap)
                && c.Cost <= spend && SoulDefinition.Allows(c.tribe, me.Soul));
            if (down != null)
            {
                int keep = s.Cards[down.Cid].DownToHp;
                var threats = GameEngine.ThreatsToSoul(s, me.Idx).Select(u => u.Uid).ToList();
                var worst = GameEngine.ValidTargets(s, me.Idx, down.Cid).Select(uid => s.Units[uid])
                    .Where(u => u.Owner != me.Idx && u.Hp - keep >= DownToWorth)
                    .OrderByDescending(u => threats.Contains(u.Uid) ? 1 : 0)
                    .ThenByDescending(u => u.Hp - keep)
                    .FirstOrDefault();
                if (worst != null) return GameAction.Play(down.Iid, worst.Uid);
            }

            // 4c. the heart Actions that come before the monsters (ACTIONS.md part 7)
            var heart = HeartAction(s, me, en, spend, true);
            if (heart != null) return heart;

            // 5. summon monsters
            var mon = MonsterToSummon(s, me, spend);
            if (mon != null)
            {
                var cell = BestCell(s, me.Idx, GameEngine.PlaceCells(s, me.Idx), 0);
                if (cell.HasValue) return GameAction.Summon(mon.Iid, cell.Value.R, cell.Value.C, ShowOffTarget(s, me, mon.Cid),
                    ShowOffChoice(s, me, mon.Cid, cell.Value.R, cell.Value.C));
            }

            // 5b. a trap, with the D the monsters left (TRAPS.md part 7): it takes effect in the opponent's turn
            var trap = FindHand(s, me, c => c.IsPlayCard && c.Has(CardKeyword.Trap) && c.Cost <= spend
                && SoulDefinition.Allows(c.tribe, me.Soul) && TrapWorthSetting(s, me, en, c));
            if (trap != null) return GameAction.Play(trap.Iid, GameAction.NoTarget);

            // 5c. the heart Actions that take what D is left
            heart = HeartAction(s, me, en, spend, false);
            if (heart != null) return heart;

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

            // 7. an item of the bag, once nothing else is left to do in the Act phase
            if (s.Rules.ItemShop)
            {
                var use = ItemToUse(s, me);
                if (use != null) return use;
            }

            return GameAction.EndAct();
        }

        /// <summary>
        /// The heart Action of the hand to use now (ACTIONS.md part 7), or null: an Action that is no
        /// trap, of the bot's Soul, that it can pay for and the engine lets it use. Decided by the
        /// Effect Kind of the card. first: the ones that come before the monsters; otherwise the ones
        /// that take the D the monsters and traps left.
        /// </summary>
        private GameAction HeartAction(GameState s, PlayerState me, PlayerState en, int spend, bool first)
        {
            var soul = s.Units[me.SoulUid];
            bool threatened = GameEngine.IsCellThreatened(s, me.Idx, soul.Row, soul.Col);
            int missing = soul.MaxHp - soul.Hp, bonus = GameEngine.FieldBonus(s);
            foreach (var h in me.Hand)
            {
                var card = s.Cards[h.Cid];
                if (card.cardType != CardType.Action || card.Has(CardKeyword.Trap) || card.Cost > spend) continue;
                if (!SoulDefinition.Allows(card.tribe, me.Soul) || GameEngine.WhyCannotPlay(s, me.Idx, h.Cid) != null) continue;
                var targets = card.EffectNeedsTarget ? GameEngine.ValidTargets(s, me.Idx, h.Cid).Select(uid => s.Units[uid]).ToList() : new List<Unit>();
                switch (card.effectKind)
                {
                    case EffectKind.HealFull:
                        if (first && missing >= FullHealWorth) return GameAction.Play(h.Iid, GameAction.NoTarget);
                        break;
                    case EffectKind.GainMaxD:
                    case EffectKind.KillGoldBonus:
                        if (first && !threatened) return GameAction.Play(h.Iid, GameAction.NoTarget);
                        break;
                    case EffectKind.Duel:
                        if (first && DuelPays(s, me.Idx)) return GameAction.Play(h.Iid, GameAction.NoTarget);
                        break;
                    case EffectKind.DamageByHeals:
                    {
                        if (!first) break;
                        int dmg = s.HealCount + bonus;
                        var foes = targets.Where(u => u.Owner != me.Idx).ToList();
                        var kill = foes.Where(u => !u.IsSoul && u.Hp <= dmg).OrderByDescending(u => s.Cards[u.Cid].Cost).ThenByDescending(u => GameEngine.EffectiveAtk(s, u)).FirstOrDefault();
                        if (kill != null && (s.Cards[kill.Cid].Cost >= CountDamageKillCost || s.HealCount >= CountDamageWorth)) return GameAction.Play(h.Iid, kill.Uid);
                        if (s.HealCount < CountDamageWorth) break;
                        // nothing to kill: the enemy Soul (it keeps 1 HP), else the enemy monster with the most HP
                        var pick = foes.FirstOrDefault(u => u.IsSoul && u.Hp > 1) ?? foes.Where(u => !u.IsSoul).OrderByDescending(u => u.Hp).FirstOrDefault();
                        if (pick != null) return GameAction.Play(h.Iid, pick.Uid);
                        break;
                    }
                    case EffectKind.DestroyHealSoul:
                    {
                        if (!first || missing <= 0) break;
                        var food = targets
                            .Where(u => u.Kind == UnitKind.Monster && u.Hp <= missing)
                            // not the unit that stands between the Soul and an attack
                            .Where(u => threatened || !GameEngine.IsCellThreatened(s, me.Idx, soul.Row, soul.Col, u.Uid))
                            .OrderByDescending(u => ReturnsToDeckWhenKilled(s, u) ? 1 : 0)
                            .ThenByDescending(u => u.Hp)
                            .FirstOrDefault();
                        if (food != null) return GameAction.Play(h.Iid, food.Uid);
                        break;
                    }
                    case EffectKind.ReturnToHand:
                    {
                        if (!first) break;
                        var back = targets.OrderByDescending(u => s.Cards[u.Cid].Cost).ThenByDescending(u => GameEngine.EffectiveAtk(s, u)).FirstOrDefault();
                        if (back != null) return GameAction.Play(h.Iid, back.Uid);
                        break;
                    }
                    case EffectKind.MoveBehindBoss:
                    {
                        if (!first || !GameEngine.BehindBossCell(s, me.Idx, out int r, out int c)) break;
                        // its Soul out of an attack line first, else its weakest monster that stands in one
                        var moved = targets
                            .Where(u => GameEngine.IsCellThreatened(s, me.Idx, u.Row, u.Col) && !GameEngine.IsCellThreatened(s, me.Idx, r, c, u.Uid))
                            .OrderByDescending(u => u.IsSoul ? 1 : 0).ThenBy(u => u.Hp).FirstOrDefault();
                        if (moved != null) return GameAction.Play(h.Iid, moved.Uid);
                        break;
                    }
                    case EffectKind.MoveBeforeSoul:
                    {
                        if (!first || !threatened) break;
                        var wall = targets.OrderByDescending(u => u.Hp).FirstOrDefault();
                        if (wall != null) return GameAction.Play(h.Iid, wall.Uid);
                        break;
                    }
                    case EffectKind.SummonToken:
                    {
                        if (card.effectCard == null || GameEngine.DiesEntering(s, card.effectCard.cardId)) break;
                        if (first && !threatened) break;   // before the monsters only as a blocker
                        var cell = BestCell(s, me.Idx, GameEngine.PlaceCells(s, me.Idx), 0);
                        if (cell.HasValue && (!first || cell.Value.Score >= 4)) return GameAction.PlayAt(h.Iid, cell.Value.R, cell.Value.C);
                        break;
                    }
                    case EffectKind.BuffMaxHp:
                    {
                        if (first) break;
                        var mine = targets.Where(u => u.Owner == me.Idx).OrderByDescending(u => s.Cards[u.Cid].Cost).ThenByDescending(u => u.Hp).FirstOrDefault();
                        if (mine != null) return GameAction.Play(h.Iid, mine.Uid);
                        break;
                    }
                    case EffectKind.AddShopItem:
                        if (!first) return GameAction.Play(h.Iid, GameAction.NoTarget);
                        break;
                    case EffectKind.None:
                    {
                        if (!card.HasEffects(CardEffectKind.OnPlay)) break;
                        var options = GameEngine.PlayOptions(s, h.Cid);
                        if (options.Count == 0)
                        {
                            // every entry happens (Toriel's gift): as soon as it can be used
                            if (first) return GameAction.Play(h.Iid, GameAction.NoTarget);
                            break;
                        }
                        if (first) break;
                        // a Choose one: the item when it can be had, else the first entry that can happen
                        int choice = -1;
                        for (int i = 0; i < options.Count; i++)
                        {
                            if (GameEngine.WhyCannotChoose(s, me.Idx, h.Cid, i) != null) continue;
                            if (choice < 0 || (options[i].kind == EffectDoKind.GainItem && options[choice].kind != EffectDoKind.GainItem)) choice = i;
                        }
                        if (choice >= 0) return GameAction.PlayChoice(h.Iid, choice);
                        break;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Duel (Kill or be Killed): is the card worth it for player p? Nobody picks who fights, so
        /// the fight is played in the head on the ATK and HP of now and the field bonus, p's side
        /// first: DuelTrials times with every hit drawn again (the rule of the game), or once for
        /// every pairing of two monsters when the first two fight it out (Rules.DuelRepicksEachHit
        /// off). Worth it when a monster of the opponent dies at least DuelWinsPerLoss times for
        /// every time one of p's own dies, and once at least.
        /// </summary>
        public static bool DuelPays(GameState s, int p)
        {
            if (s.Rules.DuelRepicksEachHit) return DuelPaysRepicking(s, p);
            int bonus = GameEngine.FieldBonus(s), wins = 0, losses = 0;
            foreach (var m in GameEngine.MonstersOf(s, p))
                foreach (var e in GameEngine.MonstersOf(s, 1 - p))
                {
                    // a monster with ATK 0 does not attack, whatever the field adds
                    int a = GameEngine.EffectiveAtk(s, m), b = GameEngine.EffectiveAtk(s, e);
                    a = a > 0 ? a + bonus : 0; b = b > 0 ? b + bonus : 0;
                    if (a <= 0 && b <= 0) continue;   // neither attacks: nothing happens
                    // the hits each needs; p's monster hits first, so it wins when they need the same
                    int mine = a > 0 ? (e.Hp + a - 1) / a : int.MaxValue, theirs = b > 0 ? (m.Hp + b - 1) / b : int.MaxValue;
                    if (mine <= theirs) wins++; else losses++;
                }
            return wins > 0 && wins >= DuelWinsPerLoss * losses;
        }

        /// <summary>Duel, every hit picking its monsters again: the fights DuelPays plays in the head.</summary>
        public const int DuelTrials = 60;

        // Rules.DuelRepicksEachHit (the rule of the game): who hits whom is drawn for every hit, so the
        // fight is played DuelTrials times on the ATK and HP of now, with random numbers of its own
        // that begin the same every time: the same board gives the same answer, and the numbers of
        // the bot and of the game are not touched. Worth it by the same measure as above.
        private static bool DuelPaysRepicking(GameState s, int p)
        {
            int bonus = GameEngine.FieldBonus(s);
            var mine = GameEngine.MonstersOf(s, p);
            var theirs = GameEngine.MonstersOf(s, 1 - p);
            if (mine.Count == 0 || theirs.Count == 0) return false;
            // a monster with ATK 0 does not attack; the others deal their ATK and the field bonus
            int[] atkMine = mine.Select(u => GameEngine.EffectiveAtk(s, u)).ToArray();
            int[] atkTheirs = theirs.Select(u => GameEngine.EffectiveAtk(s, u)).ToArray();
            int[] ableMine = Enumerable.Range(0, mine.Count).Where(i => atkMine[i] > 0).ToArray();
            int[] ableTheirs = Enumerable.Range(0, theirs.Count).Where(i => atkTheirs[i] > 0).ToArray();
            if (ableMine.Length == 0 && ableTheirs.Length == 0) return false;   // nobody attacks: the engine does not take the card
            var rng = new Mulberry32(1);
            int wins = 0, losses = 0;
            for (int trial = 0; trial < DuelTrials; trial++)
            {
                int[] hpMine = mine.Select(u => u.Hp).ToArray(), hpTheirs = theirs.Select(u => u.Hp).ToArray();
                bool myHit = true;
                for (int hit = 0; hit < GameEngine.DuelHitLimit; hit++)
                {
                    var able = myHit ? ableMine : ableTheirs;
                    if (able.Length > 0)   // a side with nobody to hit with loses its hit
                    {
                        int i = able[rng.NextInt(able.Length)];
                        if (myHit) { int j = rng.NextInt(hpTheirs.Length); hpTheirs[j] -= atkMine[i] + bonus; if (hpTheirs[j] <= 0) { wins++; break; } }
                        else { int j = rng.NextInt(hpMine.Length); hpMine[j] -= atkTheirs[i] + bonus; if (hpMine[j] <= 0) { losses++; break; } }
                    }
                    myHit = !myHit;
                }
            }
            return wins > 0 && wins >= DuelWinsPerLoss * losses;
        }

        /// <summary>Does the card of this unit go back to its owner's deck when it is destroyed (an On Killed with Return To Deck), unless it is silenced?</summary>
        private static bool ReturnsToDeckWhenKilled(GameState s, Unit u)
        {
            if (u.IsSoul || GameEngine.IsSilenced(s, u) || !s.Cards.TryGet(u.Cid, out var card) || card.effects == null) return false;
            foreach (var e in card.effects)
            {
                if (e == null || e.kind != CardEffectKind.OnKilled || e.does == null) continue;
                foreach (var d in e.does) if (d != null && d.kind == EffectDoKind.ReturnToDeck) return true;
            }
            return false;
        }

        /// <summary>
        /// Shop Bonus (Take too much), before the bot buys: the card of its hand to use now, or null.
        /// In the Act phase, when it can pay for the card, something it could buy is on sale and its
        /// bag has room for that item and what comes on top.
        /// </summary>
        private static GameAction ShopBonusFirst(GameState s, PlayerState me)
        {
            if (s.Phase != Phase.Act || !s.Rules.ItemShop || GameEngine.WhyCannotShop(s, me.Idx) != null) return null;
            foreach (var h in me.Hand)
            {
                var card = s.Cards[h.Cid];
                if (card.cardType != CardType.Action || card.effectKind != EffectKind.ShopBonus || card.Has(CardKeyword.Trap) || card.Cost > me.D) continue;
                if (!SoulDefinition.Allows(card.tribe, me.Soul) || GameEngine.WhyCannotPlay(s, me.Idx, h.Cid) != null) continue;
                if (me.Bag.Count + 1 + card.effectAmount > s.Rules.BagSize) continue;
                for (int i = 0; i < s.Shop.Count; i++)
                    if (GameEngine.WhyCannotBuy(s, me.Idx, i) == null) return GameAction.Play(h.Iid, GameAction.NoTarget);
            }
            return null;
        }

        /// <summary>
        /// Is a trap worth putting down now (TRAPS.md part 7)? One that guards the monsters against hits
        /// (Lethal Damage, Damage) once the bot has a monster or boss worth 1 D or more on the board; one
        /// that waits for a target (Targeted) once its Soul is threatened or the enemy has two monsters or
        /// more; any other as soon as it can be paid for.
        /// </summary>
        public static bool TrapWorthSetting(GameState s, PlayerState me, PlayerState en, CardDefinition trap)
        {
            switch (trap.trapCondition)
            {
                case TrapCondition.LethalDamage:
                case TrapCondition.Damage:
                    return GameEngine.UnitsOf(s, me.Idx).Any(u => !u.IsSoul && s.Cards[u.Cid].Cost >= 1);
                case TrapCondition.Targeted:
                    return GameEngine.ThreatsToSoul(s, me.Idx).Count > 0 || GameEngine.UnitsOf(s, en.Idx).Count(u => !u.IsSoul) >= 2;
                default:
                    return true;
            }
        }

        private GameAction DecideFight(GameState s, PlayerState me, PlayerState en)
        {
            // the enemy has traps face down (only how many is known): the weakest unit acts first, to spring them cheaply
            bool baited = GameEngine.TrapCount(s, en.Idx) > 0;
            var ready = GameEngine.UnitsOf(s, me.Idx)
                .Where(u => u.Kind != UnitKind.Soul && GameEngine.CanUnitAct(s, u) && !_skipped.Contains(u.Uid));
            var mine = (baited ? ready.OrderBy(u => GameEngine.EffectiveAtk(s, u)) : ready.OrderByDescending(u => GameEngine.EffectiveAtk(s, u)))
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

        /// <summary>
        /// Shop (Rules.ItemShop): the item to buy now, or null. Only with room in the bag: the bot
        /// never drops an item. It buys the dearest item it can pay for, unless something dearer is
        /// on sale and it holds an item already: then it keeps its G for that one. Read from the
        /// prices, not the names.
        /// </summary>
        private static GameAction ItemToBuy(GameState s, PlayerState me)
        {
            if (GameEngine.WhyCannotShop(s, me.Idx) != null || GameEngine.BagFull(s, me.Idx)) return null;
            int best = -1, dearer = -1;
            for (int i = 0; i < s.Shop.Count; i++)
            {
                var sl = s.Shop[i];
                if (sl.Sold || !SoulDefinition.Allows(s.Cards[sl.Item.Cid].tribe, me.Soul)) continue;
                if (GameEngine.WhyCannotBuy(s, me.Idx, i) == null) { if (best < 0 || sl.Price > s.Shop[best].Price) best = i; }
                else if (sl.Price > me.Gold) dearer = i;
            }
            if (best < 0) return null;
            if (dearer >= 0 && s.Shop[dearer].Price > s.Shop[best].Price && me.Bag.Count > 0) return null;   // saving up
            return GameAction.Buy(best);
        }

        /// <summary>
        /// Item menu (Rules.ItemShop): the item of the bag to use now, or null. An item costs the Fight phase of
        /// the turn, so the bot weighs it against what that phase would bring. A full heal of its Soul
        /// (Pie) when the Soul is down to half its HP, whatever the Fight phase holds, or 8 HP short when
        /// the Fight phase would bring nothing anyway (no unit of its would attack, its Soul would not
        /// act); a heal (Dog Bone) only then, on its own Soul first. Read from the effect of the cards,
        /// not their names.
        /// </summary>
        private static GameAction ItemToUse(GameState s, PlayerState me)
        {
            if (GameEngine.WhyCannotUseItem(s, me.Idx) != null) return null;
            var soul = s.Units[me.SoulUid];
            bool nothingToLose = !GameEngine.HasFightPhase(s) || (!WouldAttack(s, me) && !SoulWouldAct(s, me));
            var full = FindItem(s, me, c => c.effectKind == EffectKind.HealFull);
            if (full != null && soul.Hp < soul.MaxHp && (soul.Hp * 2 <= soul.MaxHp || (nothingToLose && soul.Hp <= soul.MaxHp - 8)))
                return GameAction.UseItem(full.Iid);
            // an item that deals damage (Toy Knife): on the enemy Soul when that ends the game, whatever the Fight phase holds
            var enSoul = s.Units[s.Players[1 - me.Idx].SoulUid];
            var hit = FindItem(s, me, c => c.effectKind == EffectKind.Damage);
            var hitTargets = hit != null ? GameEngine.ValidTargets(s, me.Idx, hit.Cid) : new List<int>();
            int hitDmg = hit != null ? s.Cards[hit.Cid].effectAmount + GameEngine.FieldBonus(s) : 0;
            if (hit != null && hitTargets.Contains(enSoul.Uid) && enSoul.Hp + GameEngine.ShieldOf(s, enSoul) <= hitDmg) return GameAction.UseItem(hit.Iid, enSoul.Uid);
            if (!nothingToLose) return null;
            var heal = FindItem(s, me, c => c.effectKind == EffectKind.Heal);
            if (heal != null)
            {
                var targets = GameEngine.ValidTargets(s, me.Idx, heal.Cid);
                if (targets.Count > 0) return GameAction.UseItem(heal.Iid, targets.Contains(soul.Uid) ? soul.Uid : targets[0]);
            }
            // a heal that roots what it heals (Spider donut): on its own Soul, when the Soul misses that much
            var donut = FindItem(s, me, c => c.effectKind == EffectKind.HealRoot);
            if (donut != null && soul.MaxHp - soul.Hp >= s.Cards[donut.Cid].effectAmount && GameEngine.ValidTargets(s, me.Idx, donut.Cid).Contains(soul.Uid))
                return GameAction.UseItem(donut.Iid, soul.Uid);
            if (hit != null)
            {
                // the strongest enemy monster the hit kills, else the enemy Soul
                var foes = hitTargets.Select(uid => s.Units[uid]).Where(u => u.Owner != me.Idx).ToList();
                var pick = foes.Where(u => !u.IsSoul && u.Hp <= hitDmg).OrderByDescending(u => GameEngine.EffectiveAtk(s, u)).FirstOrDefault()
                    ?? foes.FirstOrDefault(u => u.IsSoul);
                if (pick != null) return GameAction.UseItem(hit.Iid, pick.Uid);
            }
            return null;
        }

        /// <summary>The first item of the bag that the bot may use right now and that fits; null when there is none.</summary>
        private static CardInstance FindItem(GameState s, PlayerState me, System.Func<CardDefinition, bool> pred)
        {
            var tried = new HashSet<float>();
            foreach (var inst in me.Bag)
            {
                if (!tried.Add(inst.Cid)) continue;
                var card = s.Cards[inst.Cid];
                if (pred(card) && GameEngine.WhyCannotUseItem(s, me.Idx, inst.Cid) == null) return inst;
            }
            return null;
        }

        /// <summary>
        /// Would a unit of the bot's attack in this turn's Fight phase, as the board is now? A monster or
        /// boss that is not new this turn (or has Swift), may attack and deals damage, with something to hit.
        /// </summary>
        private static bool WouldAttack(GameState s, PlayerState me)
        {
            int bonus = GameEngine.FieldBonus(s);
            foreach (var u in GameEngine.UnitsOf(s, me.Idx))
            {
                if (u.IsSoul || u.Acted) continue;
                if (u.SummonedTurn == s.TurnNumber && !GameEngine.HasKeyword(s, u, CardKeyword.Swift)) continue;
                if (GameEngine.AttackRestriction(s, u) != null || GameEngine.EffectiveAtk(s, u) + bonus <= 0) continue;
                if (GameEngine.AttacksAll(s, u) ? AttackAllPays(s, u, bonus) : GameEngine.FindAttackTarget(s, u.Uid) != null) return true;
            }
            return false;
        }

        /// <summary>
        /// Would the bot's Soul use its skill in this turn's Fight phase, as the board is now? When it
        /// stands in an enemy attack line (every colour has an answer to that), or, yellow, when it has
        /// something to shoot. Roughly what DecideSoul looks at.
        /// </summary>
        private static bool SoulWouldAct(GameState s, PlayerState me)
        {
            var soul = s.Units[me.SoulUid];
            if (GameEngine.IsCellThreatened(s, me.Idx, soul.Row, soul.Col)) return true;
            return me.Soul == SoulColor.Yellow && GameEngine.SoulShootTarget(s, me.Idx) != null;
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
            if (def.CostD <= 0 || !GameEngine.HasFightPhase(s)) return 0;   // turn 1, or a turn with an item, has no Fight phase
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
            // the shop first, in the Act phase and again in the Fight phase (G from a kill there):
            // the other player may buy what is on sale before the bot's next turn
            var more = ShopBonusFirst(s, me);   // a card that gives more of what is bought next comes before the purchase
            if (more != null) return more;
            var buy = ItemToBuy(s, me);
            if (buy != null) return buy;
            if (s.Phase == Phase.Act) return DecideAct(s, me, en);
            if (s.Phase == Phase.Fight) return DecideFight(s, me, en);
            return null;
        }

        /// <summary>The recovery the web UI applies when a bot action is rejected: advance the phase.</summary>
        public static GameAction FallbackAction(GameState s)
        {
            var pl = s.Players[s.Current];
            if (s.Phase == Phase.Draw)
                return GameAction.Draw(pl.Deck.Count > 0 ? DrawSource.Deck : (GameEngine.HasCardToDraw(s, pl.Idx) ? DrawSource.Item : DrawSource.None));
            if (s.Phase == Phase.Act) return GameAction.EndAct();
            return GameAction.EndTurn();
        }
    }
}
