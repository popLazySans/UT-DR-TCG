// CardDatabase.cs — the cards of one game, looked up by Card ID.
//
// The Game scene builds it from the card assets: CardLibrary.CreateDatabase() (the Card
// Library asset in Assets/Cards lists the CardDefinition assets).
// CreateDefault() is the set of cards written in code: the seven mock cards of cards.js, the
// eleven monsters of set 1 (CARDS.md), the Field cards Ruins and Toriel's Home, the Boss Toriel
// and the three heart traps of TRAPS.md. It is what the card assets were first created from
// (UTCG > Create Missing Card Assets) and the fixed set the engine tests run on; the game
// itself does not use it, so editing a card asset changes the game and leaves these numbers alone.
// Unlike cards.js the cards carry no move stat: every monster moves the same way
// (GameEngine.MoveRange).
using System;
using System.Collections.Generic;

namespace UTCG.Core
{
    public sealed class CardDatabase
    {
        // Card IDs of the starter set. The starter decks (DeckList.CreateDefault) and the bot's
        // card-specific moves (BotPlayer) refer to cards by these numbers: a card asset can be
        // renamed freely, but changing its Card ID means changing the number here as well.
        public const float AnnoyingDog = 1f;
        public const float JustActing = 2f;
        public const float StrangeForest = 3f;
        public const float Blank = 4f;
        public const float Pie = 5f;
        public const float DogBone = 6f;
        public const float BiggerAnnoyingDog = 7f;

        // Set 1 (CARDS.md part 1): eleven monsters. Their numbers start at 101 so that the mock
        // cards above and the cards of a later set each keep a block of their own.
        public const float Froggit = 101f;
        public const float Whimsun = 102f;
        public const float Moldsmal = 103f;
        public const float Loox = 104f;
        public const float Vegetoid = 105f;
        public const float Migosp = 106f;
        public const float Napstablook = 107f;
        public const float Moldessa = 108f;
        public const float Parsnik = 109f;
        public const float Migospel = 110f;
        public const float Rock = 111f;

        // The first Field card that is not a mock: the place the monsters of set 1 live in. It takes
        // the next number of their block; it is no monster, so it is not part of Set1 below.
        public const float Ruins = 112f;
        // The Field card after it, with the next number.
        public const float TorielsHome = 113f;
        // The boss of that place.
        public const float Toriel = 114f;

        // The first heart cards (TRAPS.md part 1): Actions that belong to one Soul. They take the next
        // numbers of the block. You idiot. was a trap until the owner's ruling of 2026-12-23; now it
        // is an Action that is used on a monster.
        public const float YouIdiot = 115f;
        public const float ProtectFromKilling = 116f;
        public const float WrongSwitch = 117f;

        // The heart Actions of ACTIONS.md (2026-12-23), in the order of that file: purple, cyan, green,
        // red, yellow. Then what they bring: the token Dummy and three items.
        public const float PracticeWithDummy = 118f;
        public const float TakeTooMuch = 119f;
        public const float SpiderShop = 120f;
        public const float PinkSpare = 121f;
        public const float NotNow = 122f;
        public const float TrapHole = 123f;
        public const float Devour = 124f;
        public const float TakeMyHand = 125f;
        public const float ZzzBlockTheWay = 126f;
        public const float FillYourDetermination = 127f;
        public const float DapperBlook = 128f;
        public const float ToTheTorielsHome = 129f;
        public const float TorielsGift = 130f;
        public const float PawSweep = 131f;
        public const float ItsYou = 132f;
        public const float Education = 133f;
        public const float Dummy = 134f;
        public const float ToyKnife = 135f;
        public const float ButterscotchPie = 136f;
        public const float SpiderDonut = 137f;
        // A heart Action the owner added after ACTIONS.md (2026-12-30): green.
        public const float KillOrBeKilled = 138f;

        /// <summary>
        /// The Card IDs of the heart Actions: the sixteen of ACTIONS.md, in the order of that file,
        /// then the ones added since (Kill or be Killed).
        /// </summary>
        public static readonly float[] HeartActions =
        {
            PracticeWithDummy, TakeTooMuch, SpiderShop, PinkSpare, NotNow, TrapHole, Devour, TakeMyHand, ZzzBlockTheWay,
            FillYourDetermination, DapperBlook, ToTheTorielsHome, TorielsGift, PawSweep, ItsYou, Education,
            KillOrBeKilled,
        };

        /// <summary>
        /// Where the text of a card shows a number of the game that is going on: the times HP has been
        /// given back (GameState.HealCount). KeywordText.CardText puts the number in; a card shown
        /// outside a game shows 0.
        /// </summary>
        public const string HealCountMark = "{heal}";

        /// <summary>The Card IDs of the heart cards, in the order of TRAPS.md.</summary>
        public static readonly float[] HeartCards = { YouIdiot, ProtectFromKilling, WrongSwitch };
        /// <summary>The heart cards with Trap.</summary>
        public static readonly float[] HeartTraps = { ProtectFromKilling, WrongSwitch };

        /// <summary>The Card IDs of set 1, in the order of CARDS.md.</summary>
        public static readonly float[] Set1 = { Froggit, Whimsun, Moldsmal, Loox, Vegetoid, Migosp, Napstablook, Moldessa, Parsnik, Migospel, Rock };

        private readonly Dictionary<float, CardDefinition> _cards = new Dictionary<float, CardDefinition>();

        public CardDefinition this[float cardId] => Get(cardId);

        public CardDefinition Get(float cardId)
        {
            if (!_cards.TryGetValue(cardId, out var c))
                throw new KeyNotFoundException("ไม่พบการ์ดที่มี Card ID " + CardDefinition.FormatId(cardId) + " ใน CardDatabase");
            return c;
        }

        public bool Contains(float cardId) => _cards.ContainsKey(cardId);
        public bool TryGet(float cardId, out CardDefinition card) => _cards.TryGetValue(cardId, out card);
        /// <summary>In the order the cards were added.</summary>
        public IEnumerable<CardDefinition> All => _cards.Values;
        public int Count => _cards.Count;

        /// <summary>Two different cards with one Card ID are an error: the game could not tell them apart.</summary>
        public void Add(CardDefinition def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (_cards.TryGetValue(def.cardId, out var other) && !ReferenceEquals(other, def))
                throw new ArgumentException("Card ID " + CardDefinition.FormatId(def.cardId) + " is used by two cards: \""
                    + other.cardName + "\" and \"" + def.cardName + "\"");
            _cards[def.cardId] = def;
        }

        public static CardDatabase FromDefinitions(IEnumerable<CardDefinition> defs)
        {
            var db = new CardDatabase();
            foreach (var d in defs) db.Add(d);
            return db;
        }

        // One monster of set 1. The effect text is the owner's wording (CARDS.md part 1); the
        // quote goes into Card Description, which the card shows under its effect.
        private static CardDefinition Monster(CardDatabase db, float id, string name, int cost, int atk, int hp, string effect, string quote,
            CardKeyword keywords = CardKeyword.None, params CardEffect[] effects)
        {
            var c = CardDefinition.Create(id, CardType.Monster, name, effect);
            c.determinationCost = cost; c.atk = atk; c.hp = hp;
            c.cardDescription = "\"" + quote + "\"";
            c.keywords = keywords;
            c.effects.AddRange(effects);
            db.Add(c);
            return c;
        }

        /// <summary>
        /// Set 1 (CARDS.md part 1): the numbers and effects the owner of the game decided. A card
        /// names its keyword in the first line of its text by itself, so the effect text here
        /// starts after it ("Famous", "Show off").
        /// </summary>
        private static void AddSet1(CardDatabase db)
        {
            Monster(db, Froggit, "Froggit", 0, 1, 1, "", "Ribbit, ribbit");
            Monster(db, Whimsun, "Whimsun", 0, 2, 1, "เมื่อไม่มีมอนสเตอร์ตัวอื่น บนสนามเรา ATK −2", "I can't handle this...",
                CardKeyword.None, CardEffect.AtkMod(-2, EffectCondition.NoOtherAlly));
            Monster(db, Moldsmal, "Moldsmal", 1, 2, 1, "", "Burble burb...");
            Monster(db, Loox, "Loox", 1, 1, 2, "เมื่อพลังชีวิตไม่เต็ม ATK +2", "Please don't pick on me.",
                CardKeyword.None, CardEffect.AtkMod(2, EffectCondition.Damaged));
            Monster(db, Vegetoid, "Vegetoid", 1, 1, 3, "Killed: ฟื้นฟูพลังชีวิต Soul ของศัตรู 4", "Eat Your Greens",
                CardKeyword.None, CardEffect.OnKilled(EffectDo.HealSoul(SoulSide.Enemy, 4)));
            Monster(db, Migosp, "Migosp", 1, 0, 2, "เมื่อมีมอนสเตอร์ตัวอื่น บนสนามเรา ATK +2", "LEGION! WE ARE LEGION",
                CardKeyword.None, CardEffect.AtkMod(2, EffectCondition.OtherAlly));
            Monster(db, Napstablook, "Napstablook", 3, 1, 5, "Killed: นำการ์ดใบนี้กลับเข้าเด็ค", "REALLY NOT FEELIN UP TO IT RIGHT NOW. SORRY.",
                CardKeyword.Famous, CardEffect.OnKilled(EffectDo.ReturnToDeck()));
            Monster(db, Moldessa, "Moldessa", 2, 2, 1, "Choose one: ATK +2 หรือ HP +2", "Shh...",
                CardKeyword.None, CardEffect.ShowOffChooseOne(EffectDo.Buff(2, 0), EffectDo.Buff(0, 2)));
            Monster(db, Parsnik, "Parsnik", 3, 2, 4, "Killed: ฟื้นฟูพลังชีวิต Soul ของทั้งสองฝ่าย 4", "Eat Your Green Tasty Snakes",
                CardKeyword.None, CardEffect.OnKilled(EffectDo.HealSoul(SoulSide.Both, 4)));
            Monster(db, Migospel, "Migospel", 3, 4, 4, "ไม่สามารถโจมตีได้ ถ้าไม่มีมอนสเตอร์ตัวอื่น บนสนามเรา", "Laughter hides the pain.",
                CardKeyword.None, CardEffect.CannotAttack(EffectCondition.NoOtherAlly));
            Monster(db, Rock, "Rock", 2, 0, 5, "", "WHOA there, pardner! Who said you could push me around?",
                CardKeyword.Famous);
        }

        /// <summary>
        /// The seven mock cards of cards.js (cost, ATK, HP and effects copied 1:1), the eleven
        /// monsters of set 1 and the Field cards Ruins and Toriel's Home, built in memory.
        /// </summary>
        public static CardDatabase CreateDefault()
        {
            var db = new CardDatabase();

            // no effect of its own: the old text only described the move stat
            var dog = CardDefinition.Create(AnnoyingDog, CardType.Monster, "Annoying Dog", "");
            dog.determinationCost = 1; dog.atk = 1; dog.hp = 5;
            db.Add(dog);

            var ja = CardDefinition.Create(JustActing, CardType.Action, "Just Acting",
                "สร้างความเสียหาย 2 ให้เป้าหมายใดก็ได้ (มอนสเตอร์หรือ Soul ฝ่ายใดก็ได้)");
            ja.determinationCost = 2; ja.effectKind = EffectKind.Damage; ja.effectAmount = 2; ja.effectTarget = EffectTarget.Any;
            db.Add(ja);

            var forest = CardDefinition.Create(StrangeForest, CardType.Field, "Strange Forest", "ความเสียหายจากทุกแหล่ง +1");
            forest.bonusDamage = 1;
            db.Add(forest);

            var blank = CardDefinition.Create(Blank, CardType.Field, "Blank", "ไม่มีผลใด ๆ");
            db.Add(blank);

            var pie = CardDefinition.Create(Pie, CardType.Item, "Pie", "ฟื้นฟู HP ของ Soul ฝ่ายเราจนเต็ม");
            pie.effectKind = EffectKind.HealFull; pie.effectTarget = EffectTarget.OwnSoul;
            pie.price = 4;   // the owner's ruling of 2026-12-21: what it costs in the shop
            db.Add(pie);

            var bone = CardDefinition.Create(DogBone, CardType.Item, "Dog Bone",
                "ฟื้นฟู HP 1 ให้ยูนิตฝ่ายเรา 1 ตัว (Soul หรือมอนสเตอร์ที่บาดเจ็บ)");
            bone.effectKind = EffectKind.Heal; bone.effectAmount = 1; bone.effectTarget = EffectTarget.Ally;
            bone.price = 1;   // the owner's ruling of 2026-12-21
            db.Add(bone);

            var boss = CardDefinition.Create(BiggerAnnoyingDog, CardType.Boss, "Bigger Annoying Dog",
                "เงื่อนไข: อัญเชิญ Annoying Dog ครบ 2 ตัว");
            boss.determinationCost = 2; boss.atk = 2; boss.hp = 10;
            boss.requirementKind = RequirementKind.SummonCount; boss.requirementCard = dog; boss.requirementCount = 2;
            db.Add(boss);

            AddSet1(db);

            // the owner's wording (2026-12-20); what it does is Enter Damage
            var ruins = CardDefinition.Create(Ruins, CardType.Field, "Ruins", "เมื่อมียูนิตลงสนาม ทำความเสียหายมัน 1 หน่วย");
            ruins.enterDamage = 1;
            db.Add(ruins);

            // the owner's wording (2026-12-20); what it does is Turn Start Heal
            var home = CardDefinition.Create(TorielsHome, CardType.Field, "Toriel's Home", "เมื่อเริ่มต้นเทิร์นของแต่ละฝ่าย Soul ของเจ้าของจะได้ฟื้นฟูพลังชีวิต 1 หน่วย");
            home.turnStartHeal = 1;
            db.Add(home);

            // the owner's wording (2026-12-20), the condition first as on the mock boss, and a space
            // before the bracket so the line breaks there and not inside a word; what it does is the
            // requirement and an Attack All entry
            var toriel = CardDefinition.Create(Toriel, CardType.Boss, "Toriel",
                "เงื่อนไข: ยูนิตได้รับความเสียหายหรือฟื้นฟูครบ 5 ครั้ง\nเมื่อโจมตี จะทำโจมตียูนิตทั้งหมดบนสนาม (รวมถึงฝั่งเดียวกันด้วย) แต่จะไม่ทำความเสียหาย Soul ของทั้งสองฝ่าย");
            toriel.determinationCost = 3; toriel.atk = 1; toriel.hp = 6;
            toriel.requirementKind = RequirementKind.DamageOrHealCount; toriel.requirementCount = 5;
            toriel.effects.Add(CardEffect.AttackAll());
            db.Add(toriel);

            AddHeartTraps(db);
            AddHeartActions(db, home);
            return db;
        }

        // One heart Action: an Action of one Soul. What it does is set by the caller
        private static CardDefinition ActionCard(CardDatabase db, float id, string name, CardTribe tribe, int cost, string effect,
            EffectKind kind = EffectKind.None, int amount = 0, EffectTarget target = EffectTarget.None)
        {
            var c = CardDefinition.Create(id, CardType.Action, name, effect);
            c.determinationCost = cost;
            c.tribe = tribe;
            c.effectKind = kind; c.effectAmount = amount; c.effectTarget = target;
            db.Add(c);
            return c;
        }

        private static CardDefinition ItemCard(CardDatabase db, float id, string name, int price, string effect, EffectKind kind, int amount, EffectTarget target)
        {
            var c = CardDefinition.Create(id, CardType.Item, name, effect);
            c.price = price;
            c.effectKind = kind; c.effectAmount = amount; c.effectTarget = target;
            db.Add(c);
            return c;
        }

        /// <summary>
        /// ACTIONS.md (2026-12-23): the sixteen heart Actions, the token Dummy and three items, and
        /// Kill or be Killed, which the owner added on 2026-12-30. Names,
        /// costs, Souls, words and prices are the owner's; the words have spaces where a line may
        /// break. A card names Fast and Trap in the first line of its text by itself, so the effect
        /// text starts after it.
        /// </summary>
        private static void AddHeartActions(CardDatabase db, CardDefinition torielsHome)
        {
            // what the cards bring
            var dummy = CardDefinition.Create(Dummy, CardType.Monster, "Dummy", "");
            dummy.determinationCost = 0; dummy.atk = 0; dummy.hp = 2;
            dummy.token = true;
            db.Add(dummy);
            var knife = ItemCard(db, ToyKnife, "Toy Knife", 6, "สร้างความเสียหาย 3 ให้ยูนิต 1 ตัว", EffectKind.Damage, 3, EffectTarget.Any);
            var pie = ItemCard(db, ButterscotchPie, "Butterscotch-cinnamon pie", 15, "ฟื้นฟู HP 8 ให้ยูนิตฝ่ายเรา 1 ตัว", EffectKind.Heal, 8, EffectTarget.Ally);
            var donut = ItemCard(db, SpiderDonut, "Spider donut", 7, "ฟื้นฟู HP 5 ให้ยูนิต 1 ตัว แล้วยูนิตนั้นติด Root", EffectKind.HealRoot, 5, EffectTarget.Any);
            donut.notInShop = true;   // only Spider shop brings it

            // purple
            var practice = ActionCard(db, PracticeWithDummy, "Practice with dummy", CardTribe.Purple, 1, "อัญเชิญ Dummy 1 ตัวลงสนาม", EffectKind.SummonToken);
            practice.effectCard = dummy;
            ActionCard(db, TakeTooMuch, "Take too much", CardTribe.Purple, 4,
                "การซื้อของครั้งถัดไปของเรา ได้ไอเทมเพิ่มอีก 2 ชิ้น แต่ไอเทมนั้น จะไม่ปรากฏในร้านค้าอีก", EffectKind.ShopBonus, 2);
            var spider = ActionCard(db, SpiderShop, "Spider shop", CardTribe.Purple, 1, "เพิ่ม Spider donut ลงร้านค้า หากมีอยู่แล้ว ได้รับ 3 G", EffectKind.AddShopItem, 3);
            spider.effectCard = donut;
            ActionCard(db, PinkSpare, "Pink spare", CardTribe.Purple, 3, "ตลอดเกมนี้ เราได้รับ G เพิ่ม 1 จากการสังหารยูนิตแต่ละครั้ง", EffectKind.KillGoldBonus, 1);

            // cyan
            var notNow = ActionCard(db, NotNow, "Not now", CardTribe.Cyan, 2,
                "Fast: หากมอนสเตอร์ฝั่งเรา ที่มีค่า D สูงสุด อยู่ข้างหน้ามอนสเตอร์ศัตรู ที่มีค่า D น้อยกว่า ให้นำมอนสเตอร์ศัตรูตัวนั้น ขึ้นมือเจ้าของ", EffectKind.ReturnToHand, 0, EffectTarget.Enemy);
            notNow.keywords = CardKeyword.Fast;
            var hole = ActionCard(db, TrapHole, "Trap hole", CardTribe.Cyan, 2, "Trap: เมื่อยูนิตศัตรูเคลื่อนที่ จะเคลื่อนที่แบบสุ่มแทน", EffectKind.MoveRandomly);
            hole.keywords = CardKeyword.Trap; hole.trapCondition = TrapCondition.BeforeMove; hole.autoTarget = AutoTarget.TriggerUnit;
            ActionCard(db, Devour, "Devour", CardTribe.Cyan, 1,
                "ทำลายมอนสเตอร์ฝั่งเรา 1 ตัว ฟื้นฟูพลังชีวิต Soul ของเรา เท่ากับ HP ของมอนสเตอร์ตัวนั้น", EffectKind.DestroyHealSoul, 0, EffectTarget.Ally);

            // green
            ActionCard(db, TakeMyHand, "Take my hand", CardTribe.Green, 1,
                "หากมีบอสอยู่บนสนามเรา เลือก Soul หรือมอนสเตอร์ที่ไม่ใช่บอส 1 ตัว ย้ายไปอยู่ข้างหลังบอส", EffectKind.MoveBehindBoss, 0, EffectTarget.Ally);
            ActionCard(db, ZzzBlockTheWay, "ZZZ block the way", CardTribe.Green, 2, "นำมอนสเตอร์ที่มี Famous มาไว้ข้างหน้า Soul", EffectKind.MoveBeforeSoul, 0, EffectTarget.Ally);

            // red
            ActionCard(db, FillYourDetermination, "Fill your DETERMINATION", CardTribe.Red, 10, "ฟื้นฟูพลังชีวิตของ Soul จนเต็ม", EffectKind.HealFull, 0, EffectTarget.OwnSoul);
            ActionCard(db, DapperBlook, "Dapper blook", CardTribe.Red, 1, "เพิ่มพลังชีวิตสูงสุด ให้มอนสเตอร์ 2 หน่วย", EffectKind.BuffMaxHp, 2, EffectTarget.Any);
            var toHome = ActionCard(db, ToTheTorielsHome, "To the Toriel's home", CardTribe.Red, 2,
                "เลือกหนึ่งอย่าง: เปลี่ยนสนามเป็น Toriel's Home (ถ้ามี) หรือ ได้รับ Toy Knife");
            toHome.effects.Add(CardEffect.OnPlayChooseOne(EffectDo.SetField(torielsHome), EffectDo.GainItem(knife)));
            var gift = ActionCard(db, TorielsGift, "Toriel's gift", CardTribe.Red, 4, "หากมีบอสอยู่บนสนาม ได้รับ Butterscotch-cinnamon pie");
            gift.playCondition = PlayCondition.OwnBossOnBoard;
            gift.effects.Add(CardEffect.OnPlay(EffectDo.GainItem(pie)));
            ActionCard(db, PawSweep, "Paw sweep", CardTribe.Red, 7,
                "ทำความเสียหายยูนิต 1 ตัว เท่ากับจำนวนครั้ง ที่มีการฟื้นฟูในเกมนี้ ไม่สามารถฆ่า Soul ได้ (ตอนนี้ " + HealCountMark + ")", EffectKind.DamageByHeals, 0, EffectTarget.Any);

            // yellow
            var itsYou = ActionCard(db, ItsYou, "It's you!", CardTribe.Yellow, 2, "Trap: เมื่อยูนิตศัตรูโจมตี ให้มันโจมตีตัวเองแทน", EffectKind.ReflectAttack);
            itsYou.keywords = CardKeyword.Trap; itsYou.trapCondition = TrapCondition.Attack; itsYou.autoTarget = AutoTarget.TriggerUnit;
            ActionCard(db, Education, "Education", CardTribe.Yellow, 3, "เพิ่ม D สูงสุด 1 หน่วย", EffectKind.GainMaxD, 1);

            // green, the owner's card of 2026-12-30 (name, Soul, cost and words as given). It comes last
            // so that the cards above keep their place in the set
            ActionCard(db, KillOrBeKilled, "Kill or be Killed", CardTribe.Green, 5,
                "ให้มอนสเตอร์เราอย่างสุ่ม โจมตีมอนสเตอร์ศัตรูอย่างสุ่ม และผลัดฝั่งกันตี จนกว่าจะมีมอนสเตอร์ตาย", EffectKind.Duel);
        }

        /// <summary>
        /// The three heart cards of TRAPS.md (part 1 and 5): the owner's names, costs, Souls and words. The
        /// words are cards.js's of part 5, with spaces where a line may break (Thai has none between
        /// words); what a trap does is its Trap Condition and Effect Kind, on the unit of that moment.
        /// </summary>
        private static void AddHeartTraps(CardDatabase db)
        {
            // the owner's ruling of 2026-12-23: no trap any more. Used on one monster of either side,
            // which is left with 1 HP; the rest of the card as it was (red, 2 D)
            var idiot = CardDefinition.Create(YouIdiot, CardType.Action, "You idiot.", "ทำความเสียหายให้มอนสเตอร์ 1 ตัว จนพลังชีวิตเหลือ 1");
            idiot.determinationCost = 2;
            idiot.tribe = CardTribe.Red;
            idiot.effectKind = EffectKind.DamageDownTo; idiot.effectAmount = 1; idiot.effectTarget = EffectTarget.Any;
            db.Add(idiot);
            Trap(db, ProtectFromKilling, "Protect from killing", CardTribe.Red, TrapCondition.Damage, EffectKind.CancelDamageHealFull, 0,
                "Trap: เมื่อมอนสเตอร์หรือบอสฝั่งเรา โดนความเสียหาย ยกเลิกความเสียหายนั้น และฟื้นฟูพลังชีวิตจนเต็ม");
            Trap(db, WrongSwitch, "Wrong switch", CardTribe.Yellow, TrapCondition.Targeted, EffectKind.RetargetRandom, 0,
                "Trap: เมื่อยูนิตฝั่งเรา ตกเป็นเป้าหมายการโจมตีหรือสกิล สุ่มเป้าหมายใหม่ จากยูนิตอื่นทั้งกระดาน");
        }

        // An Action with Trap that belongs to one Soul, 2 D (the owner: the traps of one Soul cost the same,
        // so the D paid does not tell which one lies face down). It acts on the unit of its moment: Trigger Unit
        private static void Trap(CardDatabase db, float id, string name, CardTribe tribe, TrapCondition when, EffectKind kind, int amount, string effect)
        {
            var c = CardDefinition.Create(id, CardType.Action, name, effect);
            c.determinationCost = 2;
            c.tribe = tribe;
            c.keywords = CardKeyword.Trap;
            c.trapCondition = when;
            c.effectKind = kind; c.effectAmount = amount; c.effectTarget = EffectTarget.Ally;
            c.autoTarget = AutoTarget.TriggerUnit;
            db.Add(c);
        }
    }
}
