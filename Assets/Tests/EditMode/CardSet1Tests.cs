// CardSet1Tests.cs — the eleven monsters of set 1 (CARDS.md) and what the engine needs for
// them: the numbers the owner of the game decided, ATK that is worked out from the board each
// time, the card that may not attack, Killed (heal a Soul, back into the deck) and the order
// Killed effects happen in, Show off with a choice, Famous in front of the Soul, Silence that
// switches the text of a monster off, what the bot does with all of it, and whole games on the
// test deck with the invariants of CARDS.md part 7. The mock deck still plays move for move as
// it did before set 1.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UTCG.AI;
using UTCG.Core;
using UTCG.EditorTools;

namespace UTCG.Tests.EditMode
{
    public class CardSet1Tests
    {
        // cards made for these tests
        private const float Bomb = 601f, HealerA = 602f, HealerB = 603f, HealerC = 604f, SoulKiller = 605f, FearMon = 606f, SwiftMon = 607f,
            SilenceShot = 608f, Weak = 609f, DoubleShow = 610f, PlainShow = 611f;

        private static CardDefinition Monster(CardDatabase db, float id, string name, int atk, int hp, CardKeyword keywords = CardKeyword.None, params CardEffect[] effects)
        {
            var c = CardDefinition.Create(id, CardType.Monster, name, "");
            c.determinationCost = 1; c.atk = atk; c.hp = hp; c.keywords = keywords;
            c.effects.AddRange(effects);
            db.Add(c);
            return c;
        }

        /// <summary>The cards written in code, untouched, and a few made for these tests.</summary>
        private static CardDatabase Cards()
        {
            var db = CardDatabase.CreateDefault();
            // dies and deals 9 to every unit: several units die at once
            var bomb = Monster(db, Bomb, "Bomb", 0, 1, CardKeyword.Killed);
            bomb.effectKind = EffectKind.Damage; bomb.effectAmount = 9; bomb.effectTarget = EffectTarget.Any; bomb.autoTarget = AutoTarget.All;
            Monster(db, HealerA, "Healer A", 1, 2, CardKeyword.None, CardEffect.OnKilled(EffectDo.HealSoul(SoulSide.Own, 1)));
            Monster(db, HealerB, "Healer B", 1, 2, CardKeyword.None, CardEffect.OnKilled(EffectDo.HealSoul(SoulSide.Own, 1)));
            Monster(db, HealerC, "Healer C", 1, 2, CardKeyword.None, CardEffect.OnKilled(EffectDo.HealSoul(SoulSide.Own, 1)));
            var killer = Monster(db, SoulKiller, "Soul Killer", 1, 2, CardKeyword.Killed);
            killer.effectKind = EffectKind.Damage; killer.effectAmount = 99; killer.effectTarget = EffectTarget.Enemy; killer.autoTarget = AutoTarget.EnemySoul;
            Monster(db, FearMon, "Fear Mon", 1, 5, CardKeyword.Fear);
            Monster(db, SwiftMon, "Swift Mon", 2, 5, CardKeyword.Swift);
            var silence = CardDefinition.Create(SilenceShot, CardType.Action, "Silence Shot", "");
            silence.determinationCost = 0; silence.effectKind = EffectKind.Silence; silence.effectTarget = EffectTarget.Any;
            db.Add(silence);
            Monster(db, Weak, "Weak", 3, 5, CardKeyword.None, CardEffect.AtkMod(-9, EffectCondition.Always));
            // a single effect with a target, a Show Off entry without a choice and one with: all three happen
            var twice = Monster(db, DoubleShow, "Double Show", 1, 3, CardKeyword.ShowOff,
                CardEffect.ShowOff(EffectDo.HealSoul(SoulSide.Own, 2)), CardEffect.ShowOffChooseOne(EffectDo.Buff(1, 0), EffectDo.Buff(0, 1), EffectDo.Buff(1, 1)));
            twice.effectKind = EffectKind.Damage; twice.effectAmount = 2; twice.effectTarget = EffectTarget.Enemy;
            Monster(db, PlainShow, "Plain Show", 1, 3, CardKeyword.None, CardEffect.ShowOff(EffectDo.Buff(1, 1), EffectDo.HealSoul(SoulSide.Enemy, 1)));
            return db;
        }

        private static void Do(GameState st, GameAction a)
        {
            var res = GameEngine.Apply(st, a);
            Assert.IsTrue(res.Ok, a + ": " + res.Reason);
        }

        /// <summary>Everything an action could touch, as text.</summary>
        private static string Snapshot(GameState st)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(st.TurnNumber).Append(' ').Append(st.Phase).Append(' ').Append(st.Current).Append(" log ").Append(st.Log.Count).Append(" ev ").Append(st.Events.Count)
                .Append(" pending ").Append(st.Pending != null);
            foreach (var p in st.Players)
                sb.Append(" | D ").Append(p.D).Append(" hand ").Append(string.Join(",", p.Hand.Select(h => h.Iid))).Append(" deck ").Append(string.Join(",", p.Deck.Select(h => h.Iid)))
                    .Append(" kill ").Append(p.Killed.Count).Append(" act ").Append(p.Actived.Count);
            foreach (var u in st.Units.Values)
                sb.Append(" | ").Append(u.Uid).Append('@').Append(u.Row).Append(',').Append(u.Col).Append(" hp ").Append(u.Hp).Append('/').Append(u.MaxHp)
                    .Append(" +").Append(u.BonusAtk).Append(" acted ").Append(u.Acted);
            return sb.ToString();
        }

        private static void Refused(GameState st, GameAction a, string reason)
        {
            string before = Snapshot(st);
            var res = GameEngine.Apply(st, a);
            Assert.IsFalse(res.Ok, a + " must be refused");
            Assert.AreEqual(reason, res.Reason, a.ToString());
            Assert.AreEqual(before, Snapshot(st), "a refused action changes nothing: " + a);
        }

        /// <summary>
        /// A game on the mock deck in the Act phase of player 0's second turn (turn 3) with 9 D for
        /// both sides, only the two Souls on the board (mine on (4,2), the other on (1,2)) and no
        /// field bonus.
        /// </summary>
        private static GameState Act(SoulColor soul0 = SoulColor.Red, uint seed = 1)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = seed, FirstPlayer = 0, Cards = Cards(), Souls = new[] { soul0, SoulColor.Red } });
            st.FieldCard = new CardInstance(9000, CardDatabase.Blank);
            st.FieldDeck.Clear();
            Do(st, GameAction.EndAct());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck));
            foreach (var p in st.Players) { p.MaxD = 9; p.D = 9; }
            Assert.AreEqual(Phase.Act, st.Phase);
            Assert.AreEqual(0, st.Current);
            Assert.AreEqual(2, st.Units.Count);
            st.Events.Clear();
            return st;
        }

        private static GameState Fight(SoulColor soul0 = SoulColor.Red)
        {
            var st = Act(soul0);
            Do(st, GameAction.EndAct());
            return st;
        }

        /// <summary>The other side's whole turn passes without a move; back in the Fight phase of the player who just ended the turn.</summary>
        private static void NextFightOfMine(GameState st)
        {
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct());
        }

        private static int Give(GameState st, int player, float cid)
        {
            var inst = new CardInstance(st.NextIid++, cid);
            st.Players[player].Hand.Add(inst);
            return inst.Iid;
        }

        /// <summary>A unit of this card on the board that may act this turn. Not summoned: no Show off.</summary>
        private static Unit Put(GameState st, int owner, int r, int c, float cid, UnitKind kind = UnitKind.Monster)
        {
            var card = st.Cards[cid];
            var u = new Unit
            {
                Uid = st.NextUid++, Owner = owner, Kind = kind, Row = r, Col = c, Cid = cid, Iid = st.NextIid++,
                Name = card.cardName, Atk = card.atk, Hp = card.hp, MaxHp = card.hp, SummonedTurn = 0, Keywords = card.Keywords,
            };
            st.Units[u.Uid] = u;
            st.Board[r, c] = u.Uid;
            if (kind == UnitKind.Monster) AddToCount(st, owner);
            return u;
        }

        // a unit put on the board by hand is one card more than the decks held: the conservation check of the simulation is not used here
        private static void AddToCount(GameState st, int owner) { }

        private static List<string> KeywordLog(GameState st) => st.Log.Where(l => l.Kind == LogKind.Keyword).Select(l => l.Msg).ToList();
        private static string LastLog(GameState st) => st.Log[st.Log.Count - 1].Msg;

        // ---------- the cards ----------
        private struct Row
        {
            public float Id; public string Name; public int Cost, Atk, Hp; public CardKeyword Keywords; public string Quote;
            public Row(float id, string name, int cost, int atk, int hp, CardKeyword keywords, string quote)
            { Id = id; Name = name; Cost = cost; Atk = atk; Hp = hp; Keywords = keywords; Quote = quote; }
        }

        // CARDS.md part 1, as the owner of the game decided it
        private static readonly Row[] Table =
        {
            new Row(CardDatabase.Froggit, "Froggit", 0, 1, 1, CardKeyword.None, "Ribbit, ribbit"),
            new Row(CardDatabase.Whimsun, "Whimsun", 0, 2, 1, CardKeyword.None, "I can't handle this..."),
            new Row(CardDatabase.Moldsmal, "Moldsmal", 1, 2, 1, CardKeyword.None, "Burble burb..."),
            new Row(CardDatabase.Loox, "Loox", 1, 1, 2, CardKeyword.None, "Please don't pick on me."),
            new Row(CardDatabase.Vegetoid, "Vegetoid", 1, 1, 3, CardKeyword.Killed, "Eat Your Greens"),
            new Row(CardDatabase.Migosp, "Migosp", 1, 0, 2, CardKeyword.None, "LEGION! WE ARE LEGION"),
            new Row(CardDatabase.Napstablook, "Napstablook", 3, 1, 5, CardKeyword.Famous | CardKeyword.Killed, "REALLY NOT FEELIN UP TO IT RIGHT NOW. SORRY."),
            new Row(CardDatabase.Moldessa, "Moldessa", 2, 2, 1, CardKeyword.ShowOff, "Shh..."),
            new Row(CardDatabase.Parsnik, "Parsnik", 3, 2, 4, CardKeyword.Killed, "Eat Your Green Tasty Snakes"),
            new Row(CardDatabase.Migospel, "Migospel", 3, 4, 4, CardKeyword.None, "Laughter hides the pain."),
            new Row(CardDatabase.Rock, "Rock", 2, 0, 5, CardKeyword.Famous, "WHOA there, pardner! Who said you could push me around?"),
        };

        /// <summary>The Effects list of a card as one line, to compare two cards by.</summary>
        public static string EffectsAsText(CardDefinition card)
        {
            var parts = new List<string>();
            foreach (var e in card.effects)
            {
                string does = string.Join(",", e.does.Select(d => d.kind + ":" + d.who + ":" + d.amount + ":" + d.atk + ":" + d.hp));
                parts.Add(e.kind + "/" + e.when + "/" + e.amount + "/" + e.chooseOne + "[" + does + "]");
            }
            return string.Join(" ; ", parts);
        }

        [Test]
        public void Set1_IsElevenMonsters_WithTheNumbersTheOwnerDecided()
        {
            var db = CardDatabase.CreateDefault();
            Assert.AreEqual(11, CardDatabase.Set1.Length);
            Assert.AreEqual(Table.Select(r => r.Id).ToArray(), CardDatabase.Set1, "in the order of CARDS.md");
            Assert.AreEqual(45, db.Count, "the seven mock cards, the eleven of set 1, the Field cards Ruins and Toriel's Home, the Boss Toriel, the three heart traps, the twenty cards of ACTIONS.md and Kill or be Killed");
            foreach (var row in Table)
            {
                var c = db[row.Id];
                Assert.AreEqual(CardType.Monster, c.cardType, row.Name);
                Assert.AreEqual(row.Name, c.cardName);
                Assert.AreEqual(row.Cost, c.Cost, row.Name + " D");
                Assert.AreEqual(row.Atk, c.atk, row.Name + " ATK");
                Assert.AreEqual(row.Hp, c.hp, row.Name + " HP");
                Assert.AreEqual(row.Keywords, c.Keywords, row.Name + " keywords");
                Assert.AreEqual("\"" + row.Quote + "\"", c.cardDescription, row.Name + ": its quote is shown under the effect");
                Assert.AreEqual(CardTribe.None, c.tribe, row.Name + ": every Soul can use it");
                Assert.IsFalse(c.HasEffect, row.Name + ": nothing of set 1 uses the single effect");
            }
            // the three rulings on numbers: Vegetoid 1/3, Parsnik 2/4, Moldsmal 2/1, none with a keyword that is not in the table
            Assert.AreEqual("", EffectsAsText(db[CardDatabase.Froggit]));
            Assert.AreEqual("", EffectsAsText(db[CardDatabase.Moldsmal]));
            Assert.AreEqual("", EffectsAsText(db[CardDatabase.Rock]));
            Assert.AreEqual("AtkMod/NoOtherAlly/-2/False[]", EffectsAsText(db[CardDatabase.Whimsun]));
            Assert.AreEqual("AtkMod/Damaged/2/False[]", EffectsAsText(db[CardDatabase.Loox]));
            Assert.AreEqual("AtkMod/OtherAlly/2/False[]", EffectsAsText(db[CardDatabase.Migosp]));
            Assert.AreEqual("CannotAttack/NoOtherAlly/0/False[]", EffectsAsText(db[CardDatabase.Migospel]));
            Assert.AreEqual("OnKilled/Always/0/False[HealSoul:Enemy:4:0:0]", EffectsAsText(db[CardDatabase.Vegetoid]));
            Assert.AreEqual("OnKilled/Always/0/False[HealSoul:Both:4:0:0]", EffectsAsText(db[CardDatabase.Parsnik]));
            Assert.AreEqual("OnKilled/Always/0/False[ReturnToDeck:Own:0:0:0]", EffectsAsText(db[CardDatabase.Napstablook]));
            Assert.AreEqual("ShowOff/Always/0/True[Buff:Own:0:2:0,Buff:Own:0:0:2]", EffectsAsText(db[CardDatabase.Moldessa]));
            // Famous is ticked; Killed and Show off come from the Effects list, without a tick
            Assert.AreEqual(CardKeyword.Famous, db[CardDatabase.Napstablook].keywords);
            Assert.AreEqual(CardKeyword.Killed, db[CardDatabase.Napstablook].EffectKeywords);
            Assert.AreEqual(CardKeyword.None, db[CardDatabase.Moldessa].keywords);
            Assert.AreEqual(CardKeyword.ShowOff, db[CardDatabase.Moldessa].EffectKeywords);
            Assert.IsNotNull(db[CardDatabase.Moldessa].ShowOffChoice);
            Assert.IsNull(db[CardDatabase.Vegetoid].ShowOffChoice);
            // the text on the card is the owner's wording
            StringAssert.Contains("ATK −2", db[CardDatabase.Whimsun].effect);
            StringAssert.Contains("ATK +2", db[CardDatabase.Loox].effect);
            StringAssert.Contains("ATK +2", db[CardDatabase.Migosp].effect);
            StringAssert.StartsWith("Killed: ", db[CardDatabase.Vegetoid].effect);
            StringAssert.Contains("Soul ของศัตรู 4", db[CardDatabase.Vegetoid].effect);
            StringAssert.Contains("Soul ของทั้งสองฝ่าย 4", db[CardDatabase.Parsnik].effect);
            Assert.AreEqual("Killed: นำการ์ดใบนี้กลับเข้าเด็ค", db[CardDatabase.Napstablook].effect, "the owner's wording of 2026-12-19: no \"(ตำแหน่งสุ่ม)\" on the card");
            Assert.AreEqual("Choose one: ATK +2 หรือ HP +2", db[CardDatabase.Moldessa].effect);
            StringAssert.StartsWith("ไม่สามารถโจมตีได้", db[CardDatabase.Migospel].effect);
        }

        [Test]
        public void TheMockCards_KeepTheirNumbers()
        {
            // ruling 9 of CARDS.md: the cards that are not of set 1 stay as they are
            var db = CardDatabase.CreateDefault();
            var dog = db[CardDatabase.AnnoyingDog];
            Assert.AreEqual("1/1/5", dog.Cost + "/" + dog.atk + "/" + dog.hp);
            var ja = db[CardDatabase.JustActing];
            Assert.AreEqual("2 Damage 2 Any", ja.Cost + " " + ja.effectKind + " " + ja.effectAmount + " " + ja.effectTarget);
            Assert.AreEqual(1, db[CardDatabase.StrangeForest].bonusDamage);
            Assert.AreEqual(0, db[CardDatabase.Blank].bonusDamage);
            Assert.AreEqual(EffectKind.HealFull, db[CardDatabase.Pie].effectKind);
            var bone = db[CardDatabase.DogBone];
            Assert.AreEqual("Heal 1 Ally", bone.effectKind + " " + bone.effectAmount + " " + bone.effectTarget);
            var boss = db[CardDatabase.BiggerAnnoyingDog];
            Assert.AreEqual("2/2/10", boss.Cost + "/" + boss.atk + "/" + boss.hp);
            Assert.AreSame(dog, boss.requirementCard);
            Assert.AreEqual(2, boss.requirementCount);
            foreach (float id in new[] { CardDatabase.AnnoyingDog, CardDatabase.JustActing, CardDatabase.StrangeForest, CardDatabase.Blank, CardDatabase.Pie, CardDatabase.DogBone, CardDatabase.BiggerAnnoyingDog })
            {
                Assert.AreEqual(CardKeyword.None, db[id].Keywords, db[id].cardName);
                Assert.AreEqual(0, db[id].effects.Count, db[id].cardName);
            }
        }

        [Test]
        public void TestDeck_IsTwoOfEachMonsterOfSet1_TwoDogsAndSixJustActing()
        {
            var deck = DeckList.CreateTest1();
            Assert.AreEqual(DeckList.MainSize, deck.MainCount);
            Assert.AreEqual(DeckList.ItemSize, deck.ItemCount);
            foreach (float id in CardDatabase.Set1) Assert.AreEqual(2, deck.main.Where(e => e.cid == id).Sum(e => e.count), "Card ID " + id);
            Assert.AreEqual(2, deck.main.Where(e => e.cid == CardDatabase.AnnoyingDog).Sum(e => e.count));
            Assert.AreEqual(6, deck.main.Where(e => e.cid == CardDatabase.JustActing).Sum(e => e.count));
            Assert.AreEqual(13, deck.main.Count, "nothing else");
            var mock = DeckList.CreateDefault();
            Assert.AreEqual(mock.item.Select(e => e.cid + "x" + e.count).ToArray(), deck.item.Select(e => e.cid + "x" + e.count).ToArray(), "the item deck of the mock deck");
            Assert.AreEqual(mock.fieldPlayer0, deck.fieldPlayer0);
            Assert.AreEqual(mock.fieldPlayer1, deck.fieldPlayer1);
            Assert.AreEqual(CardDatabase.BiggerAnnoyingDog, deck.boss);

            Assert.AreEqual(13, DeckList.Create(StarterDeckKind.Test1).main.Count);
            Assert.AreEqual(2, DeckList.Create(StarterDeckKind.Mock).main.Count);
            Assert.AreEqual(18, mock.main[0].count, "the mock deck is as it was: 18 Annoying Dog");
            Assert.AreEqual(12, mock.main[1].count);

            // the engine plays the mock deck when it is given none, and the test deck when it is given that
            var plain = GameEngine.CreateGame(new GameOptions { Seed = 3 });
            Assert.AreEqual(2, plain.Decks.main.Count);
            var st = GameEngine.CreateGame(new GameOptions { Seed = 3, Decks = DeckList.CreateTest1() });
            foreach (var p in st.Players)
            {
                var main = p.Deck.Concat(p.Hand).Where(c => st.Cards[c.Cid].cardType != CardType.Item).ToList();
                Assert.AreEqual(30, main.Count);
                foreach (float id in CardDatabase.Set1) Assert.AreEqual(2, main.Count(c => c.Cid == id), "P" + p.Idx + " Card ID " + id);
            }
            // every card the test deck names is in the cards written in code
            var library = UnityEngine.ScriptableObject.CreateInstance<CardLibrary>();
            library.cards.AddRange(CardDatabase.CreateDefault().All);
            Assert.AreEqual(0, library.FindProblems(deck).Count, string.Join("\n", library.FindProblems(deck)));
            foreach (var c in library.cards) UnityEngine.Object.DestroyImmediate(c);
            UnityEngine.Object.DestroyImmediate(library);
        }

        // ---------- ATK that follows the board ----------
        [Test]
        public void Whimsun_HasNoAtkAlone_AndItsOwnAtkBesideAnotherMonster()
        {
            var st = Fight();
            var whim = Put(st, 0, 3, 0, CardDatabase.Whimsun);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Assert.AreEqual(2, whim.Atk, "the unit keeps the ATK of its card");
            Assert.IsFalse(GameEngine.OtherAllyOnBoard(st, whim), "its own Soul and the enemy's monster are no friends");
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, whim));
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, whim.Uid));
            Do(st, GameAction.Attack(whim.Uid));
            Assert.AreEqual(5, foe.Hp, "an attack with 0 ATK deals nothing");
            StringAssert.Contains("รับความเสียหาย 0", LastLog(st));

            // a friend arrives: the ATK is back without anything being stored
            NextFightOfMine(st);
            var friend = Put(st, 0, 5, 4, CardDatabase.Froggit);
            Assert.IsTrue(GameEngine.OtherAllyOnBoard(st, whim));
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, whim));
            Do(st, GameAction.Attack(whim.Uid));
            Assert.AreEqual(3, foe.Hp);
            Assert.AreEqual(2, whim.Atk);

            // a boss is a friend too ("monster" in a text takes in a Boss); the friend gone, the ATK is gone
            GameEngine.ApplyDamage(st, friend.Uid, 9, "test");
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, whim));
            Put(st, 0, 5, 3, CardDatabase.BiggerAnnoyingDog, UnitKind.Boss);
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, whim));

            // never below 0, whatever the card says
            var weak = Put(st, 0, 3, 4, Weak);
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, weak));
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, null));
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, st.SoulOf(0)));
        }

        [Test]
        public void Migosp_GainsAtkBesideAnotherMonster_AsOfTheMomentItAttacks()
        {
            var st = Fight();
            var migosp = Put(st, 0, 3, 0, CardDatabase.Migosp);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, migosp));
            var friend = Put(st, 0, 3, 4, CardDatabase.Froggit);
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, migosp));
            Assert.AreEqual(1, GameEngine.EffectiveAtk(st, friend), "a card without an Atk Mod has the ATK of its card");
            Do(st, GameAction.Attack(migosp.Uid));
            Assert.AreEqual(3, foe.Hp);
            // the friend dies before the next attack: 0 again
            NextFightOfMine(st);
            GameEngine.ApplyDamage(st, friend.Uid, 9, "test");
            Do(st, GameAction.Attack(migosp.Uid));
            Assert.AreEqual(3, foe.Hp);
            // the field bonus is added to every damage, a 0 ATK attack as well
            st.FieldCard = new CardInstance(9001, CardDatabase.StrangeForest);
            NextFightOfMine(st);
            Do(st, GameAction.Attack(migosp.Uid));
            Assert.AreEqual(2, foe.Hp);
        }

        [Test]
        public void Loox_GainsAtkWhileItIsHurt()
        {
            var st = Fight();
            var loox = Put(st, 0, 3, 0, CardDatabase.Loox);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Assert.AreEqual(1, GameEngine.EffectiveAtk(st, loox));
            GameEngine.ApplyDamage(st, loox.Uid, 1, "test");
            Assert.AreEqual(1, loox.Hp);
            Assert.AreEqual(3, GameEngine.EffectiveAtk(st, loox));
            Do(st, GameAction.Attack(loox.Uid));
            Assert.AreEqual(2, foe.Hp);
            // healed to full: back to the ATK of its card
            loox.Hp = loox.MaxHp;
            Assert.AreEqual(1, GameEngine.EffectiveAtk(st, loox));
        }

        // ---------- the card that may not attack ----------
        [Test]
        public void Migospel_MayNotAttackAlone_ButMoves()
        {
            const string reason = "โจมตีไม่ได้เมื่อไม่มีมอนสเตอร์ตัวอื่น";
            var st = Fight();
            var mig = Put(st, 0, 3, 0, CardDatabase.Migospel);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Assert.IsTrue(GameEngine.CanUnitAct(st, mig), "it may act: only the attack is forbidden");
            Assert.AreEqual(reason, GameEngine.AttackRestriction(st, mig));
            Assert.AreEqual(reason, GameEngine.WhyCannotAttack(st, mig));
            Assert.IsFalse(GameEngine.CanAttack(st, mig));
            Assert.AreEqual(4, GameEngine.EffectiveAtk(st, mig), "its ATK is what its card says");
            Refused(st, GameAction.Attack(mig.Uid), reason);
            Assert.IsFalse(mig.Acted);
            Do(st, GameAction.Move(mig.Uid, 3, 1));
            Assert.AreEqual(1, mig.Col);

            // with a friend it attacks
            NextFightOfMine(st);
            Put(st, 0, 5, 4, CardDatabase.Froggit);
            Do(st, GameAction.Move(mig.Uid, 3, 0));
            NextFightOfMine(st);
            Assert.IsNull(GameEngine.AttackRestriction(st, mig));
            Assert.AreEqual("", GameEngine.WhyCannotAttack(st, mig));
            Do(st, GameAction.Attack(mig.Uid));
            Assert.AreEqual(1, foe.Hp);
            Assert.AreEqual("ยูนิตนี้ทำการไปแล้วในเทิร์นนี้ (1 อย่างต่อเทิร์น)", GameEngine.WhyCannotAttack(st, mig), "the general reason comes first");
            // a card without the entry is never restricted
            Assert.IsNull(GameEngine.AttackRestriction(st, foe));
            Assert.IsNull(GameEngine.AttackRestriction(st, st.SoulOf(0)));
        }

        // ---------- Killed ----------
        [Test]
        public void Vegetoid_HealsTheSoulOfItsOwnersOpponent_WhateverKilledIt()
        {
            // killed by an attack of the other side
            var st = Fight();
            var veg = Put(st, 1, 2, 0, CardDatabase.Vegetoid);
            veg.Hp = 1;
            var dog = Put(st, 0, 3, 0, CardDatabase.AnnoyingDog);
            st.SoulOf(0).Hp = 15; st.SoulOf(1).Hp = 15;
            st.Events.Clear();
            Do(st, GameAction.Attack(dog.Uid));
            Assert.IsNull(st.GetUnit(veg.Uid));
            Assert.AreEqual(19, st.SoulOf(0).Hp, "the Soul of the opponent of Vegetoid's owner");
            Assert.AreEqual(15, st.SoulOf(1).Hp);
            Assert.AreEqual(1, st.Players[1].Killed.Count(c => c.Iid == veg.Iid), "its card stays in the Killed zone");
            CollectionAssert.AreEqual(new[] { "Killed ของ Vegetoid ทำงาน" }, KeywordLog(st));
            StringAssert.Contains("ฟื้นฟู 4 HP → 19/20", LastLog(st));
            var triggers = st.Events.Where(e => e.Type == GameEventType.KeywordTrigger).ToList();
            Assert.AreEqual(1, triggers.Count);
            Assert.AreEqual(CardKeyword.Killed, triggers[0].Keyword);
            Assert.AreEqual(veg.Uid, triggers[0].Uid);
            Assert.AreEqual(CardDatabase.Vegetoid, triggers[0].Cid);
            var heal = st.Events.Single(e => e.Type == GameEventType.Heal);
            Assert.AreEqual(4, heal.Amount);
            Assert.AreEqual(st.SoulOf(0).Uid, heal.Uid);

            // never above max HP: what is too much is lost, and a full Soul gets nothing
            st = Fight();
            veg = Put(st, 1, 2, 0, CardDatabase.Vegetoid);
            st.SoulOf(0).Hp = 18;
            GameEngine.ApplyDamage(st, veg.Uid, 9, "test");
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            StringAssert.Contains("ฟื้นฟู 2 HP → 20/20", LastLog(st));
            veg = Put(st, 1, 2, 1, CardDatabase.Vegetoid);
            GameEngine.ApplyDamage(st, veg.Uid, 9, "test");
            Assert.AreEqual(20, st.SoulOf(0).Hp);
            StringAssert.Contains("ฟื้นฟู 0 HP → 20/20", LastLog(st));

            // killed by a card of its own owner: the same (every cause of death counts)
            st = Act();
            veg = Put(st, 0, 3, 0, CardDatabase.Vegetoid);
            veg.Hp = 2;
            st.SoulOf(1).Hp = 10; st.SoulOf(0).Hp = 10;
            int ja = Give(st, 0, CardDatabase.JustActing);
            Do(st, GameAction.Play(ja, veg.Uid));
            Assert.AreEqual(14, st.SoulOf(1).Hp, "my own Vegetoid, killed by my own card, heals the other side");
            Assert.AreEqual(10, st.SoulOf(0).Hp);
        }

        [Test]
        public void Parsnik_HealsBothSouls()
        {
            var st = Fight();
            var par = Put(st, 1, 2, 0, CardDatabase.Parsnik);
            st.SoulOf(0).Hp = 5; st.SoulOf(1).Hp = 18;
            st.Events.Clear();
            GameEngine.ApplyDamage(st, par.Uid, 9, "test");
            Assert.AreEqual(9, st.SoulOf(0).Hp);
            Assert.AreEqual(20, st.SoulOf(1).Hp, "up to its max HP");
            Assert.AreEqual(2, st.Events.Count(e => e.Type == GameEventType.Heal));
            Assert.AreEqual(1, st.Events.Count(e => e.Type == GameEventType.KeywordTrigger && e.Keyword == CardKeyword.Killed), "one Killed, two heals");
        }

        [Test]
        public void Napstablook_GoesBackIntoItsOwnersDeck_AtARandomPlace()
        {
            var st = Fight();
            var nap = Put(st, 1, 2, 0, CardDatabase.Napstablook);
            var owner = st.Players[1];
            int deck = owner.Deck.Count, killed = owner.Killed.Count;
            var order = owner.Deck.Select(c => c.Iid).ToList();
            st.Events.Clear();
            GameEngine.ApplyDamage(st, nap.Uid, 9, "test");
            Assert.IsNull(st.GetUnit(nap.Uid));
            Assert.AreEqual(killed, owner.Killed.Count, "it left the Killed zone again");
            Assert.AreEqual(deck + 1, owner.Deck.Count);
            int at = owner.Deck.FindIndex(c => c.Iid == nap.Iid);
            Assert.GreaterOrEqual(at, 0);
            Assert.AreEqual(CardDatabase.Napstablook, owner.Deck[at].Cid);
            owner.Deck.RemoveAt(at);
            Assert.AreEqual(order, owner.Deck.Select(c => c.Iid).ToList(), "the other cards keep their order");
            Assert.AreEqual("Napstablook ของ " + owner.Name + " กลับเข้าเด็ค", LastLog(st));
            var ev = st.Events.Single(e => e.Type == GameEventType.ReturnToDeck);
            Assert.AreEqual(1, ev.Player);
            Assert.AreEqual(nap.Iid, ev.Iid);
            Assert.AreEqual(0, st.Players[0].Deck.Count(c => c.Iid == nap.Iid), "not into the other side's deck");

            // the place comes from the game's own random numbers: the same seed, the same place; over many seeds, every part of the deck
            var places = new HashSet<int>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                int first = PlaceAfterDeath(seed, out int size), second = PlaceAfterDeath(seed, out _);
                Assert.AreEqual(first, second, "seed " + seed);
                Assert.That(first, Is.InRange(0, size), "seed " + seed + ": anywhere from the top to the bottom");
                places.Add(first);
            }
            Assert.Greater(places.Count, 8, "the place is not always the same");

            // an empty deck: it is the only card there
            st = Fight();
            nap = Put(st, 1, 2, 0, CardDatabase.Napstablook);
            st.Players[1].Deck.Clear();
            GameEngine.ApplyDamage(st, nap.Uid, 9, "test");
            Assert.AreEqual(1, st.Players[1].Deck.Count);
            Assert.AreEqual(nap.Iid, st.Players[1].Deck[0].Iid);

            // drawn again, it is summoned again like any card
            st = Act();
            nap = Put(st, 0, 3, 0, CardDatabase.Napstablook);
            GameEngine.ApplyDamage(st, nap.Uid, 9, "test");
            var me = st.Players[0];
            var back = me.Deck.First(c => c.Iid == nap.Iid);
            me.Deck.Remove(back); me.Hand.Add(back);
            Do(st, GameAction.Summon(back.Iid, 3, 1));
            Assert.AreEqual("Napstablook", st.UnitAt(3, 1).Name);
            Assert.AreEqual(5, st.UnitAt(3, 1).Hp);
        }

        private static int PlaceAfterDeath(uint seed, out int deckSize)
        {
            var st = GameEngine.CreateGame(new GameOptions { Seed = seed, FirstPlayer = 0, Cards = Cards() });
            var nap = Put(st, 1, 2, 0, CardDatabase.Napstablook);
            deckSize = st.Players[1].Deck.Count;
            GameEngine.ApplyDamage(st, nap.Uid, 9, "test");
            return st.Players[1].Deck.FindIndex(c => c.Iid == nap.Iid);
        }

        [Test]
        public void KilledEffects_WaitForTheEndOfWhatKilled_AndHappenInOrder()
        {
            // three units with Killed die at once, from the Killed of a fourth. Player 0's turn.
            var st = Act();
            var bomb = Put(st, 1, 2, 4, Bomb);
            var b1 = Put(st, 1, 2, 0, HealerA);          // the other side's, lowest uid
            var mine = Put(st, 0, 3, 0, HealerB);        // the current player's, in the middle
            var b2 = Put(st, 1, 2, 1, HealerC);          // the other side's, highest uid
            st.SoulOf(0).Hp = 20; st.SoulOf(1).Hp = 20;
            int ja = Give(st, 0, CardDatabase.JustActing);
            st.Events.Clear();
            Do(st, GameAction.Play(ja, bomb.Uid));
            Assert.AreEqual(2, st.Units.Count, "only the Souls are left");
            var log = st.Log.Select(l => l.Msg).ToList();
            int IndexOf(string text) { int i = log.FindIndex(m => m.Contains(text)); Assert.GreaterOrEqual(i, 0, text); return i; }
            int bombRuns = IndexOf("Killed ของ Bomb ทำงาน");
            int diesA = IndexOf("Healer A ของ"), diesB = IndexOf("Healer B ของ"), diesC = IndexOf("Healer C ของ");
            int runsA = IndexOf("Killed ของ Healer A ทำงาน"), runsB = IndexOf("Killed ของ Healer B ทำงาน"), runsC = IndexOf("Killed ของ Healer C ทำงาน");
            // a queue, not one inside the other: all three are destroyed before the first of their effects
            Assert.Less(bombRuns, diesA);
            Assert.Less(System.Math.Max(diesA, System.Math.Max(diesB, diesC)), System.Math.Min(runsA, System.Math.Min(runsB, runsC)));
            // the units of the player whose turn it is first, then by uid
            Assert.Less(runsB, runsA, "the current player's unit comes first, although its uid is higher than Healer A's");
            Assert.Less(runsA, runsC, "then by uid");
            Assert.Less(b1.Uid, mine.Uid); Assert.Less(mine.Uid, b2.Uid);
            // each of them once: 20 − 9 from the bomb, +1 for each healer of that side
            Assert.AreEqual(12, st.SoulOf(0).Hp);
            Assert.AreEqual(13, st.SoulOf(1).Hp);
            Assert.AreEqual(4, st.Events.Count(e => e.Type == GameEventType.KeywordTrigger && e.Keyword == CardKeyword.Killed));
            Assert.AreEqual(0, st.KilledQueue.Count);
            Assert.AreEqual(0, st.ActionDepth);
            Assert.IsFalse(st.KilledRunning);
        }

        [Test]
        public void ASoulThatBreaksWhileKilledEffectsRun_EndsTheGame_AndTheRestIsDropped()
        {
            var st = Act();
            var bomb = Put(st, 1, 2, 4, Bomb);
            var healer = Put(st, 1, 2, 0, HealerA);       // lower uid, but the other side's
            var killer = Put(st, 0, 3, 0, SoulKiller);    // the current player's: first
            st.SoulOf(1).Hp = 20;
            int ja = Give(st, 0, CardDatabase.JustActing);
            Do(st, GameAction.Play(ja, bomb.Uid));
            Assert.AreEqual(0, st.Winner, "the Killed of player 0's unit broke the Soul of player 1");
            Assert.AreEqual(Phase.Over, st.Phase);
            Assert.IsFalse(st.Log.Any(l => l.Msg.Contains("Killed ของ Healer A")), "nothing happens after the game is over");
            Assert.AreEqual(0, st.KilledQueue.Count, "the queue is dropped");
            Assert.AreEqual(0, st.ActionDepth);
            Assert.Less(healer.Uid, killer.Uid);
        }

        // ---------- Show off with a choice ----------
        [Test]
        public void Moldessa_IsSummonedWithAChoice_AtkOrHp()
        {
            var st = Act();
            int a = Give(st, 0, CardDatabase.Moldessa), b = Give(st, 0, CardDatabase.Moldessa), c = Give(st, 0, CardDatabase.Moldessa);
            Assert.IsTrue(GameEngine.SummonNeedsChoice(st, CardDatabase.Moldessa));
            Assert.IsFalse(GameEngine.SummonNeedsChoice(st, CardDatabase.Froggit));
            Assert.IsFalse(GameEngine.SummonNeedsTarget(st, 0, CardDatabase.Moldessa), "a choice, not a target");
            var options = GameEngine.ShowOffOptions(st, CardDatabase.Moldessa);
            Assert.AreEqual(new[] { "ATK +2", "HP +2" }, options.Select(CardEffectText.Label).ToArray());
            Assert.AreEqual(0, GameEngine.ShowOffOptions(st, CardDatabase.Froggit).Count);

            // without a choice, or with one the card does not have: refused before anything changes
            Refused(st, GameAction.Summon(a, 3, 0), GameEngine.ShowOffChoiceReason);
            Refused(st, GameAction.Summon(a, 3, 0, GameAction.NoTarget, 2), GameEngine.ShowOffChoiceReason);
            Refused(st, GameAction.Summon(a, 3, 0, GameAction.NoTarget, -5), GameEngine.ShowOffChoiceReason);
            Assert.AreEqual("ต้องเลือกเอฟเฟกต์ Show off", GameEngine.ShowOffChoiceReason);
            string before = Snapshot(st);
            Assert.IsFalse(GameEngine.Announce(st, GameAction.Summon(a, 3, 0)).Ok, "the first half of a summon checks it as well");
            Assert.AreEqual(before, Snapshot(st));
            Assert.IsNull(st.Pending);

            // ATK +2
            st.Events.Clear();
            Do(st, GameAction.Summon(a, 3, 0, GameAction.NoTarget, 0));
            var atk = st.UnitAt(3, 0);
            Assert.AreEqual(2, atk.Atk, "the ATK of its card is not touched");
            Assert.AreEqual(2, atk.BonusAtk);
            Assert.AreEqual(4, GameEngine.EffectiveAtk(st, atk));
            Assert.AreEqual("1/1", atk.Hp + "/" + atk.MaxHp);
            var trigger = st.Events.Single(e => e.Type == GameEventType.KeywordTrigger);
            Assert.AreEqual(CardKeyword.ShowOff, trigger.Keyword);
            Assert.AreEqual(0, trigger.Choice);
            Assert.AreEqual(atk.Uid, trigger.Uid);
            var buff = st.Events.Single(e => e.Type == GameEventType.Buff);
            Assert.AreEqual("2/0", buff.BuffAtk + "/" + buff.BuffHp);
            CollectionAssert.AreEqual(new[] { "Show off ของ Moldessa ทำงาน", "Moldessa ของ " + st.Players[0].Name + " ได้ ATK +2 → ATK 4 HP 1/1" }, KeywordLog(st));

            // HP +2: HP and max HP together
            st.Events.Clear();
            Do(st, GameAction.Summon(b, 3, 1, GameAction.NoTarget, 1));
            var hp = st.UnitAt(3, 1);
            Assert.AreEqual(0, hp.BonusAtk);
            Assert.AreEqual(2, hp.BonusHp);
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, hp));
            Assert.AreEqual("3/3", hp.Hp + "/" + hp.MaxHp);
            Assert.AreEqual(1, st.Events.Single(e => e.Type == GameEventType.KeywordTrigger).Choice);
            StringAssert.Contains("ได้ HP +2 → ATK 2 HP 3/3", LastLog(st));

            // the two halves of a summon carry the choice too
            Assert.IsTrue(GameEngine.Announce(st, GameAction.Summon(c, 3, 3, GameAction.NoTarget, 0)).Ok);
            Assert.AreEqual(0, st.Pending.Action.Choice);
            Assert.IsTrue(GameEngine.Resolve(st).Ok);
            Assert.AreEqual(4, GameEngine.EffectiveAtk(st, st.UnitAt(3, 3)));
            Assert.AreEqual("summon(iid " + c + " → D4, choice 0)", GameAction.Summon(c, 3, 3, GameAction.NoTarget, 0).ToString());

            // a unit that is put on the board without being summoned has no Show off (and a card without a choice takes any)
            var put = Put(st, 0, 5, 0, CardDatabase.Moldessa);
            Assert.AreEqual(0, put.BonusAtk + put.BonusHp);
            int frog = Give(st, 0, CardDatabase.Froggit);
            Do(st, GameAction.Summon(frog, 5, 1, GameAction.NoTarget, 7));
        }

        [Test]
        public void ShowOffEntries_AllHappen_NextToTheSingleEffectOfTheCard()
        {
            // the single effect on the target picked, the entry without a choice, the entry that was picked
            var st = Act();
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            st.SoulOf(0).Hp = 10;
            int iid = Give(st, 0, DoubleShow);
            Assert.IsTrue(GameEngine.SummonNeedsTarget(st, 0, DoubleShow));
            Assert.IsTrue(GameEngine.SummonNeedsChoice(st, DoubleShow));
            Refused(st, GameAction.Summon(iid, 3, 0, foe.Uid), GameEngine.ShowOffChoiceReason);
            Refused(st, GameAction.Summon(iid, 3, 0, GameAction.NoTarget, 2), GameEngine.ShowOffTargetReason);
            st.Events.Clear();
            Do(st, GameAction.Summon(iid, 3, 0, foe.Uid, 2));
            var u = st.UnitAt(3, 0);
            Assert.AreEqual(3, foe.Hp, "the single effect: 2 damage to the target");
            Assert.AreEqual(12, st.SoulOf(0).Hp, "the entry without a choice");
            Assert.AreEqual("2 4/4", GameEngine.EffectiveAtk(st, u) + " " + u.Hp + "/" + u.MaxHp, "the third thing to pick: ATK +1 HP +1");
            Assert.AreEqual(1, st.Events.Count(e => e.Type == GameEventType.KeywordTrigger), "one Show off");
            Assert.AreEqual(1, KeywordLog(st).Count(m => m == "Show off ของ Double Show ทำงาน"));

            // entries without a choice: everything in order, no choice asked
            int plain = Give(st, 0, PlainShow);
            st.SoulOf(1).Hp = 10;
            Assert.IsFalse(GameEngine.SummonNeedsChoice(st, PlainShow));
            Do(st, GameAction.Summon(plain, 3, 4));
            var p = st.UnitAt(3, 4);
            Assert.AreEqual("2 4/4", GameEngine.EffectiveAtk(st, p) + " " + p.Hp + "/" + p.MaxHp);
            Assert.AreEqual(11, st.SoulOf(1).Hp);
            Assert.AreEqual(CardKeyword.ShowOff, st.Cards[PlainShow].Keywords, "Show off comes from the list");
        }

        // ---------- Famous ----------
        [Test]
        public void Famous_StandsInFrontOfItsOwnersSoul_ForTheOtherSideOnly()
        {
            var st = Act();
            var rock = Put(st, 1, 2, 0, CardDatabase.Rock);
            var dog = Put(st, 1, 2, 1, CardDatabase.AnnoyingDog);
            var mine = Put(st, 0, 3, 0, CardDatabase.Froggit);
            int enemySoul = st.SoulOf(1).Uid;
            // Just Acting may hit anything; with a Famous unit of the other side, only that
            Assert.AreEqual(5, GameEngine.LegalTargets(st, 0, CardDatabase.JustActing).Count);
            CollectionAssert.AreEqual(new[] { rock.Uid }, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing));
            Assert.IsTrue(GameEngine.TargetsNarrowedByFamous(st, 0, CardDatabase.JustActing));
            int ja = Give(st, 0, CardDatabase.JustActing);
            Refused(st, GameAction.Play(ja, enemySoul), "เป้าหมายไม่ถูกต้อง");
            Refused(st, GameAction.Play(ja, dog.Uid), "เป้าหมายไม่ถูกต้อง");
            Refused(st, GameAction.Play(ja, mine.Uid), "เป้าหมายไม่ถูกต้อง");
            // the owner of the Famous unit picks freely
            Assert.AreEqual(5, GameEngine.ValidTargets(st, 1, CardDatabase.JustActing).Count);
            // several Famous units: any of them
            var nap = Put(st, 1, 2, 4, CardDatabase.Napstablook);
            CollectionAssert.AreEquivalent(new[] { rock.Uid, nap.Uid }, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing));
            Do(st, GameAction.Play(ja, nap.Uid));
            Assert.AreEqual(3, nap.Hp);
            // an attack picks nothing: the line decides
            Do(st, GameAction.EndAct());
            var hitter = Put(st, 0, 3, 1, CardDatabase.AnnoyingDog);
            Do(st, GameAction.Attack(hitter.Uid));
            Assert.AreEqual(4, dog.Hp);
        }

        // ---------- Silence ----------
        [Test]
        public void Silence_SwitchesOffTheTextOfAMonster()
        {
            var st = Fight();
            var rock = Put(st, 1, 2, 0, CardDatabase.Rock);
            var fear = Put(st, 1, 2, 1, FearMon);
            int all = GameEngine.LegalTargets(st, 0, CardDatabase.JustActing).Count;

            // Famous: a silenced Famous unit does not count
            CollectionAssert.AreEqual(new[] { rock.Uid }, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing));
            Assert.IsTrue(GameEngine.GiveStatus(st, rock.Uid, CardKeyword.Silence, "test"));
            Assert.IsTrue(GameEngine.HasKeyword(rock, CardKeyword.Famous), "its card still says Famous");
            Assert.IsFalse(GameEngine.HasKeyword(st, rock, CardKeyword.Famous), "but it does not count while silenced");
            Assert.AreEqual(all - 1, GameEngine.ValidTargets(st, 0, CardDatabase.JustActing).Count, "everything but the unit with Fear");
            Assert.IsFalse(GameEngine.TargetsNarrowedByFamous(st, 0, CardDatabase.JustActing));
            // Fear: a silenced unit can be picked
            Assert.IsFalse(GameEngine.ValidTargets(st, 0, CardDatabase.JustActing).Contains(fear.Uid));
            GameEngine.GiveStatus(st, fear.Uid, CardKeyword.Silence, "test");
            Assert.IsTrue(GameEngine.ValidTargets(st, 0, CardDatabase.JustActing).Contains(fear.Uid));

            // Atk Mod: Whimsun alone has its 2 ATK while silenced; Migosp with a friend loses its +2
            var whim = Put(st, 0, 3, 0, CardDatabase.Whimsun);
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, whim));
            GameEngine.GiveStatus(st, whim.Uid, CardKeyword.Silence, "test");
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, whim));
            var migosp = Put(st, 0, 3, 1, CardDatabase.Migosp);
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, migosp));
            GameEngine.GiveStatus(st, migosp.Uid, CardKeyword.Silence, "test");
            Assert.AreEqual(0, GameEngine.EffectiveAtk(st, migosp));

            // what a Show off gave stays (it has happened), with or without Silence
            var mold = Put(st, 0, 3, 3, CardDatabase.Moldessa);
            mold.BonusAtk = 2;
            GameEngine.GiveStatus(st, mold.Uid, CardKeyword.Silence, "test");
            Assert.AreEqual(4, GameEngine.EffectiveAtk(st, mold));

            // Silence is over at the end of the next turn: the text is back
            Do(st, GameAction.EndTurn());
            Do(st, GameAction.Draw(DrawSource.Deck)); Do(st, GameAction.EndAct()); Do(st, GameAction.EndTurn());
            Assert.IsFalse(GameEngine.IsSilenced(st, rock));
            Assert.IsTrue(GameEngine.HasKeyword(st, rock, CardKeyword.Famous));
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, migosp));
            Assert.AreEqual(2, GameEngine.EffectiveAtk(st, whim), "it has friends now");

            // Root, Silence and Stun of a card are states of the unit: Silence does not take them away
            var st2 = Fight();
            var held = Put(st2, 0, 3, 0, CardDatabase.AnnoyingDog);
            held.Keywords = CardKeyword.Root;
            GameEngine.GiveStatus(st2, held.Uid, CardKeyword.Silence, "test");
            Assert.IsTrue(GameEngine.HasKeyword(st2, held, CardKeyword.Root));
            Assert.IsTrue(GameEngine.IsRooted(st2, held));
        }

        [Test]
        public void Silence_SwitchesOffCannotAttack_Killed_AndSwift()
        {
            // Migospel alone, silenced: it attacks
            var st = Fight();
            var mig = Put(st, 0, 3, 0, CardDatabase.Migospel);
            var foe = Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Assert.IsNotNull(GameEngine.AttackRestriction(st, mig));
            GameEngine.GiveStatus(st, mig.Uid, CardKeyword.Silence, "test");
            Assert.IsNull(GameEngine.AttackRestriction(st, mig));
            Do(st, GameAction.Attack(mig.Uid));
            Assert.AreEqual(1, foe.Hp);

            // Killed: a unit that is silenced as it dies has none
            st = Fight();
            var veg = Put(st, 1, 2, 0, CardDatabase.Vegetoid);
            st.SoulOf(0).Hp = 10;
            GameEngine.GiveStatus(st, veg.Uid, CardKeyword.Silence, "test");
            st.Events.Clear();
            GameEngine.ApplyDamage(st, veg.Uid, 9, "test");
            Assert.IsNull(st.GetUnit(veg.Uid));
            Assert.AreEqual(10, st.SoulOf(0).Hp);
            Assert.AreEqual(0, st.Events.Count(e => e.Type == GameEventType.KeywordTrigger));
            Assert.IsFalse(st.Log.Any(l => l.Msg.Contains("Killed ของ Vegetoid")));
            var nap = Put(st, 1, 2, 1, CardDatabase.Napstablook);
            GameEngine.GiveStatus(st, nap.Uid, CardKeyword.Silence, "test");
            GameEngine.ApplyDamage(st, nap.Uid, 9, "test");
            Assert.AreEqual(1, st.Players[1].Killed.Count(c => c.Iid == nap.Iid), "silenced, it stays in the Killed zone");

            // Swift: a unit summoned this turn acts; silenced, it waits like any other
            st = Act();
            int swift = Give(st, 0, SwiftMon);
            Do(st, GameAction.Summon(swift, 3, 0));
            Do(st, GameAction.EndAct());
            var s = st.UnitAt(3, 0);
            Assert.IsTrue(GameEngine.CanUnitAct(st, s));
            GameEngine.GiveStatus(st, s.Uid, CardKeyword.Silence, "test");
            Assert.AreEqual(GameEngine.JustSummonedReason, GameEngine.WhyCannotAct(st, s));

            // a card that silences, used on a unit: the same through the cards
            st = Act();
            var rock = Put(st, 1, 2, 0, CardDatabase.Rock);
            int shot = Give(st, 0, SilenceShot);
            CollectionAssert.AreEqual(new[] { rock.Uid }, GameEngine.ValidTargets(st, 0, SilenceShot), "Famous holds the card that silences it, too");
            Do(st, GameAction.Play(shot, rock.Uid));
            Assert.IsTrue(GameEngine.IsSilenced(st, rock));
            Assert.Greater(GameEngine.ValidTargets(st, 0, CardDatabase.JustActing).Count, 1);
        }

        // ---------- the bot ----------
        private static GameAction BotStep(GameState st) => new BotPlayer(1).Step(st);

        [Test]
        public void Bot_PicksAtkForMoldessaWhenItsColumnHasSomethingToHit_OtherwiseHp()
        {
            // nothing on the board but the Souls: the best cell is in the column of the enemy Soul, which is in its line: ATK
            var st = Act();
            st.Players[0].Hand.Clear();
            int iid = Give(st, 0, CardDatabase.Moldessa);
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Summon, a.Type);
            Assert.AreEqual(iid, a.Iid);
            Assert.AreEqual(2, a.C, "in the lane of the enemy Soul");
            Assert.AreEqual(0, a.Choice, "ATK +2");
            Do(st, a);

            // only one free cell, with nothing ahead of it: HP
            st = Act();
            st.Players[0].Hand.Clear();
            iid = Give(st, 0, CardDatabase.Moldessa);
            FillOwnSide(st, 0, keepFree: (5, 0));
            a = BotStep(st);
            Assert.AreEqual(ActionType.Summon, a.Type);
            Assert.AreEqual("5,0", a.R + "," + a.C);
            Assert.AreEqual(1, a.Choice, "HP +2");
            Do(st, a);

            // the same cell with an enemy unit of 4 HP or less in its column: ATK
            st = Act();
            st.Players[0].Hand.Clear();
            iid = Give(st, 0, CardDatabase.Moldessa);
            FillOwnSide(st, 0, keepFree: (5, 0));
            var weak = Put(st, 1, 0, 0, CardDatabase.AnnoyingDog);
            weak.Hp = 4;
            a = BotStep(st);
            Assert.AreEqual(0, a.Choice);
            // with 5 HP it is not worth it
            weak.Hp = 5;
            a = BotStep(st);
            Assert.AreEqual(1, a.Choice);
        }

        // every free cell of the player's side gets a Rock, but one
        private static void FillOwnSide(GameState st, int player, (int r, int c) keepFree)
        {
            foreach (int r in GameEngine.OwnRows(player))
                for (int c = 0; c < GameState.Cols; c++)
                    if (st.Board[r, c] == 0 && (r, c) != keepFree) Put(st, player, r, c, CardDatabase.Rock);
        }

        [Test]
        public void Bot_SummonsAMonsterThatNeedsNoFriendFirst_WhenItHasNoneOnTheBoard()
        {
            foreach (float needy in new[] { CardDatabase.Whimsun, CardDatabase.Migosp, CardDatabase.Migospel })
            {
                // the needy one is first in the hand; alone on the board the bot takes the plain one
                var st = Act();
                st.Players[0].Hand.Clear();
                int first = Give(st, 0, needy), plain = Give(st, 0, CardDatabase.Froggit);
                var a = BotStep(st);
                Assert.AreEqual(ActionType.Summon, a.Type);
                Assert.AreEqual(plain, a.Iid, st.Cards[needy].cardName + ": Froggit first");
                Do(st, a);
                // then, in the same turn, the one that needs a friend
                a = BotStep(st);
                Assert.AreEqual(first, a.Iid);
                Do(st, a);

                // with a monster of its own on the board already: the first of the hand, as always
                st = Act();
                st.Players[0].Hand.Clear();
                Put(st, 0, 5, 4, CardDatabase.Moldsmal);
                first = Give(st, 0, needy); Give(st, 0, CardDatabase.Froggit);
                Assert.AreEqual(first, BotStep(st).Iid);

                // nothing else to summon: the needy one all the same
                st = Act();
                st.Players[0].Hand.Clear();
                first = Give(st, 0, needy);
                Assert.AreEqual(first, BotStep(st).Iid);
            }
        }

        [Test]
        public void Bot_KeepsJustActing_WhenTheHealOfAKilledVegetoidWouldBeLost()
        {
            // an enemy Vegetoid that Just Acting kills, the bot's Soul nearly full: the card is not spent on the kill
            var st = Act();
            st.Players[0].Hand.Clear();
            int ja = Give(st, 0, CardDatabase.JustActing);
            var veg = Put(st, 1, 2, 0, CardDatabase.Vegetoid);
            veg.Hp = 2;
            st.SoulOf(0).Hp = 20 - BotPlayer.NearlyFull;
            var a = BotStep(st);
            Assert.AreNotEqual(veg.Uid, a.Target, "nearly full: no kill");
            Assert.AreEqual(st.SoulOf(1).Uid, a.Target, "the card goes to the enemy Soul as chip damage instead");

            // the Soul hurt: the kill is worth it, the heal comes with it
            st.SoulOf(0).Hp = 20 - BotPlayer.NearlyFull - 1;
            a = BotStep(st);
            Assert.AreEqual(ja, a.Iid);
            Assert.AreEqual(veg.Uid, a.Target);
            Do(st, a);
            Assert.AreEqual(20, st.SoulOf(0).Hp, "17 + 4, up to its max HP");

            // a unit without such a Killed is killed whatever the Soul's HP
            st = Act();
            st.Players[0].Hand.Clear();
            ja = Give(st, 0, CardDatabase.JustActing);
            var frog = Put(st, 1, 2, 0, CardDatabase.Froggit);
            Assert.AreEqual(frog.Uid, BotStep(st).Target);
        }

        [Test]
        public void Bot_KeepsJustActing_WhenFamousLeavesNothingWorthHitting()
        {
            // Rock (5 HP) is all it may pick: the card stays in the hand
            var st = Act();
            st.Players[0].Hand.Clear();
            Give(st, 0, CardDatabase.JustActing);
            var rock = Put(st, 1, 2, 0, CardDatabase.Rock);
            Assert.AreEqual(ActionType.EndAct, BotStep(st).Type);
            // a Famous unit it can kill is worth it
            rock.Hp = 2;
            var a = BotStep(st);
            Assert.AreEqual(ActionType.Play, a.Type);
            Assert.AreEqual(rock.Uid, a.Target);
            // and whatever it plays, it is something it may pick
            Assert.IsTrue(GameEngine.ValidTargets(st, 0, CardDatabase.JustActing).Contains(a.Target));
        }

        [Test]
        public void Bot_MovesAUnitThatMayNotAttack_AndDoesNotAttackForNoDamage()
        {
            // Migospel alone with an enemy ahead: no attack (the engine would refuse it)
            var st = Fight();
            var mig = Put(st, 0, 3, 0, CardDatabase.Migospel);
            Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            var bot = new BotPlayer(1);
            for (int i = 0; i < 6 && st.Current == 0; i++)
            {
                var a = bot.Step(st);
                Assert.AreNotEqual(ActionType.Attack, a.Type, "Migospel alone does not attack");
                Do(st, a);
            }
            Assert.AreEqual(1, st.Current, "the turn ended without an action the engine refused");

            // Whimsun alone (0 ATK): no attack either; beside a friend it attacks
            st = Fight();
            var whim = Put(st, 0, 3, 0, CardDatabase.Whimsun);
            Put(st, 1, 2, 0, CardDatabase.AnnoyingDog);
            Assert.AreNotEqual(ActionType.Attack, BotStep(st).Type);
            Put(st, 0, 5, 4, CardDatabase.Froggit);
            var attack = BotStep(st);
            Assert.AreEqual(ActionType.Attack, attack.Type);
            Assert.AreEqual(whim.Uid, attack.Uid, "the unit with the most ATK right now goes first");
        }

        [Test]
        public void Bot_PurpleSoul_ThrowsAwayAPlainMonsterFirst()
        {
            // the Soul in an attack line with somewhere safe to walk: the skill is used, and a card is thrown away
            foreach (float plain in new[] { CardDatabase.AnnoyingDog, CardDatabase.Froggit })
            {
                var st = Fight(SoulColor.Purple);
                st.Players[0].Hand.Clear();
                Give(st, 0, CardDatabase.Pie);
                Give(st, 0, CardDatabase.Whimsun);
                int keep = Give(st, 0, CardDatabase.JustActing);
                int throwAway = Give(st, 0, plain);
                Put(st, 1, 2, 2, CardDatabase.AnnoyingDog);   // aims at the Soul on (4,2)
                var a = BotStep(st);
                Assert.AreEqual(ActionType.SoulSkill, a.Type, st.Cards[plain].cardName);
                Assert.AreEqual(throwAway, a.DiscardIid, st.Cards[plain].cardName + " goes before Pie, Whimsun and Just Acting");
                Assert.AreNotEqual(keep, a.DiscardIid);
                Do(st, a);
            }
            // two plain monsters: the cheaper one
            var both = Fight(SoulColor.Purple);
            both.Players[0].Hand.Clear();
            Give(both, 0, CardDatabase.AnnoyingDog);
            int frog = Give(both, 0, CardDatabase.Froggit);
            Put(both, 1, 2, 2, CardDatabase.AnnoyingDog);
            Assert.AreEqual(frog, BotStep(both).DiscardIid);
        }

        // ---------- whole games on the test deck ----------
        // the ATK a unit of set 1 must have, worked out here from the board by the rules of CARDS.md, not by the engine
        private static int ExpectedAtk(GameState st, Unit u)
        {
            bool friend = st.Units.Values.Any(o => o.Owner == u.Owner && o.Uid != u.Uid && o.Kind != UnitKind.Soul);
            int atk = st.Cards[u.Cid].atk + u.BonusAtk;
            if (u.Cid == CardDatabase.Whimsun && !friend) atk -= 2;
            if (u.Cid == CardDatabase.Migosp && friend) atk += 2;
            if (u.Cid == CardDatabase.Loox && u.Hp < u.MaxHp) atk += 2;
            return System.Math.Max(0, atk);
        }

        private sealed class Tally
        {
            public int Attacks, KilledTriggers, Returns, Buffs, Heals, MoldessaAtk, MoldessaHp, JustActing, ConditionalAttacks, HeartTraps;
        }

        /// <summary>One bot-vs-bot game on the test deck, with the invariants of CARDS.md part 7 checked around every action.</summary>
        private static GameState PlayTest1(uint seed, SoulColor[] souls, SimulationStats stats, Tally tally)
        {
            Dictionary<int, float> cardOf = null;
            int expectedDamage = -1, attackTarget = 0;
            return BotVsBotSimulation.PlayGame(seed, stats, souls: souls, decks: DeckList.CreateTest1(),
                before: (st, a) =>
                {
                    cardOf = st.Units.Values.Where(u => !u.IsSoul).ToDictionary(u => u.Uid, u => u.Cid);
                    expectedDamage = -1;
                    if (a.Type == ActionType.Attack)
                    {
                        var u = st.GetUnit(a.Uid);
                        bool friend = st.Units.Values.Any(o => o.Owner == u.Owner && o.Uid != u.Uid && o.Kind != UnitKind.Soul);
                        if (u.Cid == CardDatabase.Migospel && !friend) throw new InvariantViolation("seed " + seed + ": Migospel attacks alone");
                        Assert.AreEqual(ExpectedAtk(st, u), GameEngine.EffectiveAtk(st, u), "seed " + seed + " T" + st.TurnNumber + ": the ATK of " + u);
                        var target = GameEngine.FindAttackTarget(st, a.Uid);
                        if (target != null) { expectedDamage = ExpectedAtk(st, u) + GameEngine.FieldBonus(st); attackTarget = target.Uid; }
                        tally.Attacks++;
                        if (u.Cid == CardDatabase.Whimsun || u.Cid == CardDatabase.Migosp || u.Cid == CardDatabase.Loox) tally.ConditionalAttacks++;
                    }
                    if (a.Type == ActionType.Play)
                    {
                        var inst = st.Players[st.Current].FindInHand(a.Iid);
                        if (inst != null && inst.Cid == CardDatabase.JustActing)
                        {
                            tally.JustActing++;
                            if (!GameEngine.ValidTargets(st, st.Current, inst.Cid).Contains(a.Target))
                                throw new InvariantViolation("seed " + seed + ": the bot aims Just Acting at a unit it may not pick: " + a);
                        }
                    }
                    if (a.Type == ActionType.Summon)
                    {
                        var inst = st.Players[st.Current].FindInHand(a.Iid);
                        if (inst != null && inst.Cid == CardDatabase.Moldessa) { if (a.Choice == 0) tally.MoldessaAtk++; else tally.MoldessaHp++; }
                    }
                },
                after: (st, a, res) =>
                {
                    if (!res.Ok) return;
                    // Killed happens once for every death of a unit that has it (nothing silences in these games)
                    int deaths = 0, naps = 0;
                    foreach (var e in st.Events)
                    {
                        if (e.Type != GameEventType.Kill) continue;
                        if (!cardOf.TryGetValue(e.Uid, out float cid)) throw new InvariantViolation("seed " + seed + ": a unit died that was not on the board");
                        if (st.Cards[cid].Has(CardKeyword.Killed)) deaths++;
                        if (cid == CardDatabase.Napstablook) naps++;
                    }
                    int triggers = st.Events.Count(e => e.Type == GameEventType.KeywordTrigger && e.Keyword == CardKeyword.Killed);
                    int returns = st.Events.Count(e => e.Type == GameEventType.ReturnToDeck);
                    // a game that ends in the middle of the queue drops the rest
                    if (!st.Winner.HasValue && triggers != deaths) throw new InvariantViolation("seed " + seed + " " + a + ": " + deaths + " death(s) with Killed, " + triggers + " Killed effect(s)");
                    if (triggers > deaths) throw new InvariantViolation("seed " + seed + " " + a + ": more Killed effects than deaths");
                    if (!st.Winner.HasValue && returns != naps) throw new InvariantViolation("seed " + seed + " " + a + ": " + naps + " Napstablook died, " + returns + " went back");
                    tally.KilledTriggers += triggers; tally.Returns += returns;
                    tally.Buffs += st.Events.Count(e => e.Type == GameEventType.Buff);
                    tally.Heals += st.Events.Count(e => e.Type == GameEventType.Heal);
                    // the damage of an attack is the ATK of that moment (plus the field), part of it on a shield.
                    // The heart traps of the test deck (TRAPS.md): Wrong switch sends it to another unit,
                    // Protect from killing makes it nothing
                    tally.HeartTraps += st.Events.Count(e => e.Type == GameEventType.TrapSprung && System.Array.IndexOf(CardDatabase.HeartTraps, e.Cid) >= 0);
                    if (a.Type == ActionType.Attack && expectedDamage >= 0)
                    {
                        var moved = st.Events.FirstOrDefault(e => e.Type == GameEventType.Retarget);
                        if (moved != null) attackTarget = moved.Uid;
                        bool cancelled = st.Events.Any(e => e.Type == GameEventType.DamageCancelled && e.Uid == attackTarget);
                        int dealt = st.Events.Where(e => e.Uid == attackTarget && e.Type == GameEventType.Damage).Sum(e => e.Amount)
                            + st.Events.Where(e => e.Uid == attackTarget && e.Type == GameEventType.Shield).Sum(e => e.Absorbed);
                        if (cancelled ? dealt != 0 : dealt != expectedDamage)
                            throw new InvariantViolation("seed " + seed + " T" + st.TurnNumber + " " + a + ": dealt " + dealt + ", the board says " + (cancelled ? 0 : expectedDamage));
                    }
                    // a Soul is never healed above its max HP
                    foreach (var p in st.Players)
                        if (st.SoulOf(p.Idx).Hp > st.Rules.SoulHp) throw new InvariantViolation("seed " + seed + ": the Soul of P" + p.Idx + " has " + st.SoulOf(p.Idx).Hp + " HP");
                    // the 40 cards of each side are all somewhere (BotVsBotSimulation.CheckInvariants), a Napstablook that went back included
                });
        }

        public const int RedGames = 200, GamesPerOtherPair = 30;

        [Test]
        public void BotAgainstBot_OnTheTestDeck_HoldsTheInvariantsOfSet1()
        {
            var pairs = new List<SoulColor[]>
            {
                new[] { SoulColor.Red, SoulColor.Red },
                new[] { SoulColor.Yellow, SoulColor.Purple }, new[] { SoulColor.Purple, SoulColor.Green },
                new[] { SoulColor.Green, SoulColor.Cyan }, new[] { SoulColor.Cyan, SoulColor.Yellow },
            };
            var tally = new Tally();
            int games = 0;
            foreach (var souls in pairs)
            {
                int n = souls[0] == SoulColor.Red && souls[1] == SoulColor.Red ? RedGames : GamesPerOtherPair;
                string what = souls[0] + " vs " + souls[1];
                var stats = new SimulationStats();
                for (int g = 0; g < n; g++) PlayTest1(BotVsBotTests.FirstSeed + (uint)g, souls, stats, tally);
                foreach (var line in stats.ErrorLines) TestContext.WriteLine(what + ": " + line);
                Assert.AreEqual(n, stats.Games, what);
                Assert.AreEqual(0, stats.ActionErrors, what + ": the bot must never produce an action the engine rejects");
                TestContext.WriteLine(what + ": " + stats.Wins[0] + "-" + stats.Wins[1] + "-" + stats.NoWinner + " (P0-P1-no winner), turns min " + stats.MinTurns
                    + " median " + stats.MedianTurns + " max " + stats.MaxTurns + " avg " + stats.AvgTurns.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                    + ", boss summoned in " + stats.BossSummonedGames);
                games += stats.Games;
            }
            Assert.GreaterOrEqual(games, 300, "CARDS.md part 7 asks for 300 games or more");
            TestContext.WriteLine(games + " games: " + tally.Attacks + " attacks (" + tally.ConditionalAttacks + " by Whimsun / Migosp / Loox), " + tally.KilledTriggers
                + " Killed effects, " + tally.Returns + " Napstablook back into the deck, " + tally.Heals + " heals, Moldessa ATK " + tally.MoldessaAtk + " / HP " + tally.MoldessaHp
                + ", Just Acting " + tally.JustActing + ", heart traps turned up " + tally.HeartTraps);
            // the cards of set 1 really did their work in these games
            Assert.Greater(tally.ConditionalAttacks, 0);
            Assert.Greater(tally.KilledTriggers, 0);
            Assert.Greater(tally.Returns, 0);
            Assert.Greater(tally.Buffs, 0);
            Assert.AreEqual(tally.MoldessaAtk + tally.MoldessaHp, tally.Buffs, "every Moldessa that was summoned got what was picked for it");
            Assert.Greater(tally.JustActing, 0);
        }

        [Test]
        public void TheTestDeck_PlaysTheSameGameForTheSameSeed()
        {
            var a = BotVsBotSimulation.PlayGame(1003, decks: DeckList.CreateTest1());
            var b = BotVsBotSimulation.PlayGame(1003, decks: DeckList.CreateTest1());
            Assert.AreEqual(a.Log.Select(l => l.Msg).ToList(), b.Log.Select(l => l.Msg).ToList());
            Assert.IsTrue(a.Log.Any(l => l.Msg.Contains("Napstablook") || l.Msg.Contains("Moldessa") || l.Msg.Contains("Vegetoid")), "it is the test deck that was played");
        }

        // ---------- the mock deck plays as before ----------
        private static uint LogHash(GameState st)
        {
            uint hash = 2166136261;
            foreach (var l in st.Log)
            {
                foreach (char ch in l.Msg) { hash ^= ch; hash *= 16777619; }
                hash ^= (uint)l.Kind; hash *= 16777619;
            }
            return hash;
        }

        // red against red on the mock deck, seeds 1000..1007: turns, winner, lines of the log and a hash over every
        // line, as the code played them before keywords and set 1 existed (taken from that code on 2026-12-19)
        private static readonly string[] MockGamesBefore =
        {
            "1000 turns 400 winner - log 2562 hash 1066289376",
            "1001 turns 71 winner 1 log 750 hash 3840736215",
            "1002 turns 89 winner 1 log 832 hash 313309017",
            "1003 turns 31 winner 0 log 390 hash 3222107238",
            "1004 turns 53 winner 1 log 532 hash 2527409167",
            "1005 turns 51 winner 1 log 527 hash 832088173",
            "1006 turns 400 winner - log 2664 hash 976852676",
            "1007 turns 73 winner 0 log 745 hash 181161449",
        };

        [Test]
        public void TheMockDeck_RedAgainstRed_PlaysLineForLineAsBeforeSet1()
        {
            for (int i = 0; i < MockGamesBefore.Length; i++)
            {
                uint seed = 1000 + (uint)i;
                // the games of that engine had the items in the hand: the item shop off
                var st = BotVsBotSimulation.PlayGame(seed, souls: new[] { SoulColor.Red, SoulColor.Red }, rules: new Rules { ItemShop = false });
                string now = seed + " turns " + st.TurnNumber + " winner " + (st.Winner.HasValue ? st.Winner.Value.ToString() : "-") + " log " + st.Log.Count + " hash " + LogHash(st);
                Assert.AreEqual(MockGamesBefore[i], now);
            }
        }

        // ---------- the Inspector ----------
        [Test]
        public void CardInspector_DrawsEveryFieldOfAnEffect_ForSomeKind()
        {
            // CardEffect: every serialized field is Kind or drawn for at least one kind
            var drawn = new HashSet<string> { "kind" };
            foreach (CardEffectKind kind in System.Enum.GetValues(typeof(CardEffectKind)))
                foreach (string f in CardEffectDrawer.FieldsOf(kind)) drawn.Add(f);
            var fields = typeof(CardEffect).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Select(f => f.Name).ToList();
            CollectionAssert.AreEquivalent(fields, drawn);
            drawn = new HashSet<string> { "kind" };
            foreach (EffectDoKind kind in System.Enum.GetValues(typeof(EffectDoKind)))
                foreach (string f in EffectDoDrawer.FieldsOf(kind)) drawn.Add(f);
            fields = typeof(EffectDo).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Select(f => f.Name).ToList();
            CollectionAssert.AreEquivalent(fields, drawn);
            // the numbers the assets store
            Assert.AreEqual(new[] { 0, 1, 2, 3 }, new[] { (int)CardEffectKind.AtkMod, (int)CardEffectKind.CannotAttack, (int)CardEffectKind.OnKilled, (int)CardEffectKind.ShowOff });
            Assert.AreEqual(new[] { 0, 1, 2, 3 }, new[] { (int)EffectCondition.Always, (int)EffectCondition.NoOtherAlly, (int)EffectCondition.OtherAlly, (int)EffectCondition.Damaged });
            Assert.AreEqual(new[] { 0, 1, 2 }, new[] { (int)EffectDoKind.HealSoul, (int)EffectDoKind.ReturnToDeck, (int)EffectDoKind.Buff });
            Assert.AreEqual(new[] { 0, 1, 2 }, new[] { (int)SoulSide.Own, (int)SoulSide.Enemy, (int)SoulSide.Both });
            Assert.AreEqual(new[] { 0, 1 }, new[] { (int)StarterDeckKind.Test1, (int)StarterDeckKind.Mock });
        }

        [Test]
        public void CardInspector_SaysEachEffectInWords_AndWhatCanNeverWork()
        {
            var db = Cards();
            // the cards of set 1 have nothing wrong with them, and every entry has its sentence
            foreach (float id in CardDatabase.Set1)
            {
                var card = db[id];
                Assert.AreEqual(0, CardEffectNotes.Problems(card).Count, card.cardName + ": " + string.Join(" | ", CardEffectNotes.Problems(card)));
                Assert.AreEqual(card.effects.Count, CardEffectNotes.DescribeAll(card).Split('\n').Count(l => l.Length > 0), card.cardName);
            }
            StringAssert.Contains("ATK -2 while its side has no other monster", CardEffectNotes.DescribeAll(db[CardDatabase.Whimsun]));
            StringAssert.Contains("may not attack while its side has no other monster", CardEffectNotes.DescribeAll(db[CardDatabase.Migospel]));
            StringAssert.Contains("the opponent's Soul gets 4 HP back", CardEffectNotes.DescribeAll(db[CardDatabase.Vegetoid]));
            StringAssert.Contains("both Souls get 4 HP back", CardEffectNotes.DescribeAll(db[CardDatabase.Parsnik]));
            StringAssert.Contains("goes back into its owner's deck", CardEffectNotes.DescribeAll(db[CardDatabase.Napstablook]));
            StringAssert.Contains("Choose one", CardEffectNotes.DescribeAll(db[CardDatabase.Moldessa]));
            StringAssert.Contains("ATK +2", CardEffectNotes.DescribeAll(db[CardDatabase.Moldessa]));

            // what can never work is said
            var bad = CardDefinition.Create(699f, CardType.Monster, "Bad", "");
            bad.effects.Add(CardEffect.OnKilled(EffectDo.Buff(1, 1)));
            bad.effects.Add(CardEffect.ShowOff(EffectDo.ReturnToDeck()));
            bad.effects.Add(CardEffect.ShowOffChooseOne(EffectDo.Buff(1, 0)));
            bad.effects.Add(CardEffect.AtkMod(0, EffectCondition.Always));
            bad.effects.Add(CardEffect.OnKilled());
            bad.effects.Add(CardEffect.ShowOffChooseOne(EffectDo.Buff(1, 0), EffectDo.Buff(0, 1)));
            bad.effects.Add(CardEffect.ShowOffChooseOne(EffectDo.Buff(1, 0), EffectDo.Buff(0, 1), EffectDo.Buff(1, 1), EffectDo.Buff(2, 2)));
            var problems = CardEffectNotes.Problems(bad);
            Assert.IsTrue(problems.Any(p => p.StartsWith("Entry 1") && p.Contains("Buff on Killed")), string.Join(" | ", problems));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Entry 2") && p.Contains("Return To Deck on Show off")));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Entry 3") && p.Contains("at least two")));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Entry 4") && p.Contains("Amount is 0")));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Entry 5") && p.Contains("Does is empty")));
            Assert.IsFalse(problems.Any(p => p.StartsWith("Entry 6")), "the first Choose One is fine");
            Assert.IsTrue(problems.Any(p => p.StartsWith("Entry 7") && p.Contains("one choice only")));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Entry 7") && p.Contains("three buttons")));
            // an Action reads the On Play entries of the list (ACTIONS.md), no other
            bad.cardType = CardType.Action;
            Assert.AreEqual(7, CardEffectNotes.Problems(bad).Count);
            Assert.IsTrue(CardEffectNotes.Problems(bad).All(p => p.Contains("reads On Play entries only")), "an Action reads On Play entries, and none of these is one");
            Assert.AreEqual(CardKeyword.None, bad.Keywords, "Show off and Killed from the list are keywords of a unit only");
            Assert.IsNull(bad.ShowOffChoice);
            UnityEngine.Object.DestroyImmediate(bad);
            // the Inspector draws the list
            CollectionAssert.Contains(CardDefinitionEditor.FieldNames, "effects");
        }
    }
}
