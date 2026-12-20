// SoulDefinition.cs — the five Soul colours and the numbers of their skills (SOULS.md).
// Every player picks one colour for a game (GameOptions.Souls); the colour decides what the
// Soul can do once in its owner's Fight phase (GameEngine.SoulSkill).
//
// The table below is the one place the numbers live: the engine, the bot and the screens read
// cost, damage and block from here. To rebalance a Soul, change its row.
using System.Collections.Generic;

namespace UTCG.Core
{
    /// <summary>The numbers are what deck files and scenes store: add new colours at the end, never renumber.</summary>
    public enum SoulColor { Red = 0, Yellow = 1, Purple = 2, Green = 3, Cyan = 4 }

    /// <summary>Which Soul a card belongs to. None = every Soul can use it.</summary>
    public enum CardTribe { None = 0, Red = 1, Yellow = 2, Purple = 3, Green = 4, Cyan = 5 }

    public sealed class SoulDefinition
    {
        public SoulColor Color { get; private set; }
        /// <summary>The name used in deck files: "red", "yellow", ...</summary>
        public string Id { get; private set; }
        /// <summary>The colour in Thai, as it ends a sentence: "แดง".</summary>
        public string ColorName { get; private set; }
        /// <summary>"Soul สีแดง": the name in the log and on the screens.</summary>
        public string Name { get; private set; }
        /// <summary>What the Soul action does, in one line.</summary>
        public string Skill { get; private set; }
        /// <summary>D paid when the skill is used.</summary>
        public int CostD { get; private set; }
        /// <summary>Hand cards thrown away when the skill is used.</summary>
        public int CostDiscard { get; private set; }
        /// <summary>HP the Soul gives up when the skill is used (not damage: no field bonus, no shield).</summary>
        public int CostHp { get; private set; }
        /// <summary>Yellow: damage of the shot, before the field bonus.</summary>
        public int Damage { get; private set; }
        /// <summary>Green: damage the shield takes.</summary>
        public int Block { get; private set; }

        /// <summary>The cost the way a button or a label writes it: "ฟรี", "1 D", "ทิ้ง 1 ใบ", "2 HP".</summary>
        public string CostText
        {
            get
            {
                if (CostD > 0) return CostD + " D";
                if (CostDiscard > 0) return "ทิ้ง " + CostDiscard + " ใบ";
                if (CostHp > 0) return CostHp + " HP";
                return "ฟรี";
            }
        }

        private static readonly SoulDefinition[] Table =
        {
            new SoulDefinition { Color = SoulColor.Red, Id = "red", ColorName = "แดง", Name = "Soul สีแดง",
                Skill = "เดิน 8 ทิศ 1 ช่อง" },
            new SoulDefinition { Color = SoulColor.Yellow, Id = "yellow", ColorName = "เหลือง", Name = "Soul สีเหลือง",
                Skill = "ยิง 1 ดาเมจตามแนว หรือ เดิน 4 ทิศ 1 ช่อง", CostD = 1, Damage = 1 },
            new SoulDefinition { Color = SoulColor.Purple, Id = "purple", ColorName = "ม่วง", Name = "Soul สีม่วง",
                Skill = "ทิ้งการ์ด 1 ใบ: เดินแบบเรือ และ/หรือ ห้ามยูนิต 1 ตัวเคลื่อนที่", CostDiscard = 1 },
            new SoulDefinition { Color = SoulColor.Green, Id = "green", ColorName = "เขียว", Name = "Soul สีเขียว",
                Skill = "กัน 2 ดาเมจ และยึดตำแหน่ง", CostD = 1, Block = 2 },
            new SoulDefinition { Color = SoulColor.Cyan, Id = "cyan", ColorName = "ฟ้า", Name = "Soul สีฟ้า",
                Skill = "จั่ว 1 ใบ แล้วสุ่มตำแหน่ง", CostHp = 2 },
        };

        /// <summary>Red, yellow, purple, green, cyan: the order of SoulColor.</summary>
        public static IReadOnlyList<SoulDefinition> All => Table;
        public const int Count = 5;

        public static SoulDefinition Get(SoulColor color)
        {
            int i = (int)color;
            return i >= 0 && i < Table.Length ? Table[i] : Table[0];
        }

        public static bool IsValid(SoulColor color) => (int)color >= 0 && (int)color < Table.Length;

        /// <summary>The colour a deck file names ("red"); false when the text is no Soul id.</summary>
        public static bool TryParse(string id, out SoulColor color)
        {
            foreach (var d in Table)
                if (string.Equals(d.Id, id, System.StringComparison.OrdinalIgnoreCase)) { color = d.Color; return true; }
            color = SoulColor.Red;
            return false;
        }

        /// <summary>The Soul a tribe card belongs to. Call only for a tribe other than None.</summary>
        public static SoulColor ColorOf(CardTribe tribe) => (SoulColor)((int)tribe - 1);
        public static CardTribe TribeOf(SoulColor color) => (CardTribe)((int)color + 1);

        /// <summary>May a player whose Soul has this colour use a card of this tribe?</summary>
        public static bool Allows(CardTribe tribe, SoulColor soul) => tribe == CardTribe.None || ColorOf(tribe) == soul;

        /// <summary>What the engine answers when the card belongs to another Soul.</summary>
        public static string TribeReason(CardTribe tribe) => "การ์ดนี้ใช้ได้เฉพาะ Soul สี" + Get(ColorOf(tribe)).ColorName;
    }
}
