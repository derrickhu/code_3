using System;
using System.Collections.Generic;

namespace Rescue.Sim
{
    public enum UnitKind { Dao, Qiang, Gong, Qi }

    /// <summary>Shovel 是鲁智深的方便铲：拖到紧挨白地的草地上开出新地。Stove 是十字坡灶，占一格慢慢出炊饼。</summary>
    public enum PieceType { Unit, HeroChar, Shovel, Stove }

    public sealed class Piece
    {
        static int _nextId = 1;

        public readonly int Id;
        public PieceType Type;
        public UnitKind Kind;
        public char Char;
        public int Level = 1;
        /// <summary>被头目定身，剩余秒数。期间不出手，仍可拖动。</summary>
        public float StunT;

        public Piece() { Id = _nextId++; }

        public static Piece Unit(UnitKind k, int level = 1) => new Piece { Type = PieceType.Unit, Kind = k, Level = level };
        public static Piece Hero(char c, int level = 1) => new Piece { Type = PieceType.HeroChar, Char = c, Level = level };
        public static Piece Shovel() => new Piece { Type = PieceType.Shovel };
        public static Piece Stove() => new Piece { Type = PieceType.Stove };

        public char Glyph => Type switch
        {
            PieceType.Unit => UnitDef.Get(Kind).Glyph,
            PieceType.HeroChar => Char,
            PieceType.Stove => '灶',
            _ => '铲',
        };
    }

    public sealed class UnitDef
    {
        public UnitKind Kind;
        public char Glyph;
        public string Role;
        public float Range, Cooldown, Damage;
        public int Pierce = 1;
        public float Splash;
        public float Knockback;

        public const int MaxLevel = 5;

        public float DamageAt(int level) => Damage * (float)Math.Pow(Tuning.LevelMul, level - 1);
        public float CooldownAt(int level) => Tuning.LevelCd(Cooldown, level);

        public string TypeLabel => Pierce > 1 ? "穿透" : Splash > 0 ? "范围" : Knockback > 0 ? "击退" : "单体";

        /// <summary>御敌千里只放大超过两格的远程。骑外沿正好两格，仍按近战，不翻倍。</summary>
        public float RangeWith(bool far) => far && Range > 2f ? Range * 2f : Range;

        static readonly UnitDef[] All =
        {
            // 圈从本格中心量。本格边在 0.5：刀再向外盖满一格，外沿 1.5；骑再向外一格半，外沿 2；弓够到三格外的格心。
            new UnitDef { Kind = UnitKind.Dao, Glyph = '刀', Role = "近战劈砍，附带小范围溅射", Range = 1.5f, Cooldown = 0.85f, Damage = 3.15f, Splash = 0.5f },
            new UnitDef { Kind = UnitKind.Qiang, Glyph = '枪', Role = "直线突刺，穿透三人", Range = 2.15f, Cooldown = 1.05f, Damage = 2.7f, Pierce = 3 },
            new UnitDef { Kind = UnitKind.Gong, Glyph = '弓', Role = "远程放箭，射程三格", Range = 3.2f, Cooldown = 1.22f, Damage = 2.7f },
            new UnitDef { Kind = UnitKind.Qi, Glyph = '骑', Role = "快速冲撞，击退敌人", Range = 2f, Cooldown = 0.42f, Damage = 1.12f, Knockback = 0.22f },
        };

        public static UnitDef Get(UnitKind k) => All[(int)k];
    }

    public enum EnemyKind { Zu, Chai, Jia, Bu, Boss }

    public sealed class EnemyDef
    {
        public EnemyKind Kind;
        public string Glyph;
        public float HpMul, Speed, Armor;
        public int LeakDamage, Reward;

        static readonly EnemyDef[] All =
        {
            new EnemyDef { Kind = EnemyKind.Zu, Glyph = "卒", HpMul = 1f, Speed = 1.0f, LeakDamage = 1, Reward = 1 },
            new EnemyDef { Kind = EnemyKind.Chai, Glyph = "差", HpMul = 0.6f, Speed = 1.55f, LeakDamage = 1, Reward = 1 },
            new EnemyDef { Kind = EnemyKind.Jia, Glyph = "甲", HpMul = 2.3f, Speed = 0.74f, Armor = 0.35f, LeakDamage = 1, Reward = 2 },
            new EnemyDef { Kind = EnemyKind.Bu, Glyph = "捕", HpMul = 9f, Speed = 0.85f, LeakDamage = 2, Reward = 5 },
            new EnemyDef { Kind = EnemyKind.Boss, Glyph = "", HpMul = 9.5f, Speed = 0.45f, LeakDamage = 2, Reward = 20 },
        };

        public static EnemyDef Get(EnemyKind k) => All[(int)k];
    }

    public static class Tuning
    {
        /// <summary>每边 8 列 5 行，和原作一样紧，摆错一格就疼。</summary>
        public const int Cols = 8;
        public const int Rows = 5;
        public const int CampSlots = 5;
        /// <summary>一颗心就是 1 点血。开局三颗，漏一只小怪掉一颗。</summary>
        public const int MaxHp = 3;
        public const int HeartHp = 1;
        /// <summary>续命丹加的心。3 + 8 = 11，第一波十个卒全放过去还剩 1 颗。</summary>
        public const int XumingHearts = 8;
        /// <summary>原作开局 20 包子、首次征兵 10：摆完第一轮手里还剩 10，第一波打完就能接上第二次。</summary>
        public const int StartBuns = 20;
        public const int StartCost = 10;
        /// <summary>杀敌入账倍率：一局大约聚义六到八次，每次都要想清楚再按。</summary>
        public const float KillGold = 0.8f;
        public const int CostStep = 3;
        /// <summary>掉一颗心至少补 10 个炊饼（若当前聚义更贵则补足一次原价），并开启 5 秒聚义半价反推窗口。</summary>
        public const int RainBuns = 10;
        public const float RainDiscountWindow = 5f;
        public const float HeroCharChance = 0.24f;
        /// <summary>带着招贤酒时好汉字的几率。保底照旧，小兵仍占大半。</summary>
        public const float WineCharChance = 0.32f;
        /// <summary>十字坡灶：一级到三级的出饼间隔、每次几个、这一局最多出多少。</summary>
        public static readonly float[] StoveGap = { 10f, 8.5f, 7f };
        public static readonly int[] StoveYield = { 1, 1, 2 };
        public static readonly int[] StoveCap = { 12, 14, 16 };
        public const int StoveMaxLevel = 3;
        /// <summary>聚义自带铲子几率微提半拍，抢斩捕头亦有概率掉铲；看完广告固定给两把。</summary>
        public const float ShovelChance = 0.065f;
        public const int AdShovels = 2;
        public const int EliteBountyBuns = 6;
        public const int TraitorBuns = 18;
        public const int GoldPity = 5;
        public const float PairBias = 0.4f;
        public const int MaxWaveCount = 24;
        /// <summary>每级伤害。比攻速陡，但不再一合成就翻两倍多，免得满级把血量曲线盖过去。</summary>
        public const double LevelMul = 1.88;
        /// <summary>每级攻速。连乘，五级大约比一级快七成半，出手节奏听得出来。</summary>
        public const float SpeedMul = 1.15f;
        public const float BossNemesisMul = 5f;
        /// <summary>出兵口草堆盖住的那段路。怪走出之前看不见，也不能被打到。</summary>
        public const float SpawnCover = 0.72f;
        /// <summary>沿路离宋江不到这么远，才算走到跟前。看剩余路程，不看直线。</summary>
        public const float GateRange = 2.2f;
        /// <summary>开局先让探马沿路走一圈，玩家趁这段时间征兵布阵，再出第一波。</summary>
        public const float FirstWaveAt = 12f;
        public const float ScoutStart = 0.8f;
        public const float ScoutWalk = 7.5f;
        /// <summary>主动道具放完要转完这一圈才能再放。攻速符和它的十二秒效果一样长，刚好接上。</summary>
        public const float CdMeng = 8f;
        public const float CdBaozi = 6f;
        public const float CdShu = 10f;
        public const float CdFu = 12f;
        public const float CdTrap = 8f;
        public const float CdPen = 10f;
        public const float CdJieLiang = 12f;
        public const float CdWarDrum = 14f;
        /// <summary>孤字助威：场上尚未成名的好汉单字不再白占格，给周围八格友军加快出手。</summary>
        public const float OrphanAura = 0.94f;
        public const float OrphanAuraFloor = 0.85f;
        /// <summary>宿命对决：本回克星好汉撞见头目时战意爆发，五秒内出手加快。</summary>
        public const float NemesisDuelT = 5f;
        public const float NemesisDuelCd = 0.8f;
        /// <summary>跨墙施压冷却（秒）与奇兵血量倍率，防连环合兵瞬间刷屏。</summary>
        public const float PressureCd = 4.5f;
        public const float PressureHpMul = 0.85f;

        /// <summary>前两波之后留口气看局面，后面逐步收紧。</summary>
        public static float WaveGap(int wave) => wave <= 2 ? 8f : wave <= 5 ? 7f : 6f;

        /// <summary>同一波里两个官兵的间隔：头几波稀疏，越往后越密。</summary>
        public static float SpawnInterval(int wave) => Math.Max(0.28f, wave <= 2 ? 1.3f - 0.1f * wave : 0.95f - 0.03f * wave);

        /// <summary>等级换算后的出手间隔。一级用基础值，之后每级按 SpeedMul 加快。</summary>
        public static float LevelCd(float cooldown, int level)
        {
            if (level < 1) level = 1;
            if (level > UnitDef.MaxLevel) level = UnitDef.MaxLevel;
            return cooldown / (float)Math.Pow(SpeedMul, level - 1);
        }

        /// <summary>普通官兵的基础血。前四波缓一缓，之后每波另加一截，第八波是开局的三倍半，一波比一波难。</summary>
        public static float WaveHp(int wave)
        {
            if (wave < 1) wave = 1;
            float grow = (float)Math.Pow(1.15, wave - 1);
            float extra = 1f + 0.075f * Math.Max(0, wave - 4);
            return 8.4f * grow * extra;
        }
    }

    /// <summary>
    /// 梁山座次：十一个大阶各分叁、贰、壹三小阶，顶上是不封顶的「天魁星」。
    /// 每一小阶都是五星，集满五星升下一小阶；败了掉一星，没星再败降一小阶，但不会跌出当前大阶。
    /// </summary>
    public static class RankRules
    {
        public static readonly string[] Majors =
            { "喽啰", "小校", "都头", "提辖", "步军头领", "水军头领", "马军头领", "八骠骑", "五虎将", "地煞星", "天罡星", "天魁星" };

        public static readonly string[] MajorTips =
        {
            "山寨里跑腿的小兵", "带十来个喽啰的小头目", "县里的都头，如武松、朱仝、雷横",
            "军中提辖，如鲁达、杨志", "梁山步军头领，如鲁智深、武松", "梁山水军头领，如李俊、阮氏三雄",
            "梁山马军头领，如史进、穆弘", "马军八骠骑兼先锋使", "马军五虎上将",
            "七十二地煞之列", "三十六天罡之列", "天魁星呼保义，梁山之主",
        };

        static readonly string[] Subs = { "叁", "贰", "壹" };

        public const int SubPerMajor = 3;
        public const int TopMajor = 11;
        /// <summary>天魁星的扁平序号，也是最后一阶。</summary>
        public const int Top = TopMajor * SubPerMajor;
        public const int Count = Top + 1;
        /// <summary>界面上星条最多画几颗；天魁星的星数改成数字。</summary>
        public const int MaxStars = 5;

        public static int Major(int flat) => Clamp(flat) >= Top ? TopMajor : Clamp(flat) / SubPerMajor;
        public static int Sub(int flat) => Clamp(flat) >= Top ? 0 : Clamp(flat) % SubPerMajor;

        public static int Clamp(int flat) => flat < 0 ? 0 : flat > Top ? Top : flat;

        /// <summary>这一小阶集满几颗星就升；天魁星不封顶返回 0。对标原作，每一小阶都是五星。</summary>
        public static int StarsAt(int flat) => Major(flat) >= TopMajor ? 0 : MaxStars;

        public static string Name(int flat)
        {
            int m = Major(flat);
            return m >= TopMajor ? Majors[m] : Majors[m] + "·" + Subs[Sub(flat)];
        }

        public static string MajorName(int flat) => Majors[Major(flat)];

        /// <summary>
        /// 局外排名分：没到天魁星时，升一小阶比满星都高。
        /// 天魁星不封顶，星数照实计入；九千颗是分数上限，避免撑破服务器。
        /// </summary>
        public static int Score(int flat, int stars)
        {
            flat = Clamp(flat);
            if (stars < 0) stars = 0;
            int cap = flat >= Top ? 9000 : 99;
            if (stars > cap) stars = cap;
            return flat * 100 + stars * 10;
        }

        public static void Apply(ref int tier, ref int stars, bool win, out bool promoted, out bool demoted)
        {
            promoted = demoted = false;
            tier = Clamp(tier);
            if (stars < 0) stars = 0;
            int cap = StarsAt(tier);
            if (cap > 0 && stars > cap) stars = cap;
            if (win)
            {
                if (cap > 0 && stars + 1 >= cap)
                {
                    tier++;
                    stars = 0;
                    promoted = true;
                }
                else stars++;
                return;
            }
            if (stars > 0) { stars--; return; }
            if (tier < Top && Sub(tier) > 0)
            {
                tier--;
                int back = StarsAt(tier);
                stars = back > 0 ? back - 1 : 0;
                demoted = true;
            }
        }

        /// <summary>旧版七阶存档（喽啰…天罡星）换算到新座次。</summary>
        public static int FromLegacy(int oldTier)
        {
            int[] map = { 0, 1, 4, 6, 7, 8, 10 };
            if (oldTier < 0) oldTier = 0;
            if (oldTier >= map.Length) oldTier = map.Length - 1;
            return map[oldTier] * SubPerMajor;
        }
    }

    /// <summary>局内「梁山军令三选一」：在关键波次弹出，塑造每局迥异的兵种/拼字/经济流派。</summary>
    public enum DecreeId
    {
        DaoCrit,
        SpearPierce,
        BowVolley,
        QiCharge,
        HeroHaste,
        GoldLuck,
        OrphanBoost,
        RainFavor,
        KillBounty,
        PromoteUnits,
    }

    public sealed class DecreeDef
    {
        public readonly DecreeId Id;
        public readonly string Name;
        public readonly string Tag;
        public readonly string Desc;
        public readonly string Icon;

        public DecreeDef(DecreeId id, string name, string tag, string desc, string icon)
        {
            Id = id; Name = name; Tag = tag; Desc = desc; Icon = icon;
        }

        public static readonly DecreeDef[] All =
        {
            new DecreeDef(DecreeId.DaoCrit, "斩马刀令", "刀兵流", "刀兵获得25%暴击（1.8倍伤），且刀兵伤害+15%", "wp_blade"),
            new DecreeDef(DecreeId.SpearPierce, "长枪贯阵", "枪兵流", "枪兵穿透+1人，且枪兵伤害+18%", "wp_spear"),
            new DecreeDef(DecreeId.BowVolley, "连珠神箭", "弓兵流", "弓兵攻速+22%，且射程+0.5格", "wp_bow"),
            new DecreeDef(DecreeId.QiCharge, "铁骑踏阵", "骑兵流", "骑兵击退翻倍，且骑兵伤害+18%", "wp_whip"),
            new DecreeDef(DecreeId.HeroHaste, "天罡神威", "好汉流", "全体好汉绝技蓄力快20%，普攻伤害+10%", "ui_swords"),
            new DecreeDef(DecreeId.GoldLuck, "招贤纳士", "拼字流", "聚义出好汉字几率+10%，立赠炊饼+10", "it_wine"),
            new DecreeDef(DecreeId.OrphanBoost, "义士同心", "光环流", "场上孤字助威攻速加成翻倍（最高快24%）", "it_flag"),
            new DecreeDef(DecreeId.RainFavor, "及时甘霖", "运营流", "立刻获方便铲×1（地满则+12炊饼），及时雨半价延至8秒", "shovel"),
            new DecreeDef(DecreeId.KillBounty, "斩将犒军", "炊饼流", "每斩6名官兵多赏1炊饼，立赠炊饼+8", "bun"),
            new DecreeDef(DecreeId.PromoteUnits, "沙场点兵", "爆兵流", "场上最多2名最低阶兵立刻升1阶（不足补炊饼+12）", "it_tianshu"),
        };

        public static DecreeDef Get(DecreeId id) => All[(int)id];
    }

    /// <summary>宿敌同步颁布的反制军令：中后期及名役/聚义厅中随玩家军令同步升级挑战，防成长后闭眼碾压。</summary>
    public enum RivalDecreeId
    {
        None = 0,
        IronArmor = 1,
        SwiftMarch = 2,
        RivalReinforce = 3,
        BossFury = 4,
        CrossPressure = 5,
    }

    public sealed class RivalDecreeDef
    {
        public readonly RivalDecreeId Id;
        public readonly string Name;
        public readonly string Desc;

        public RivalDecreeDef(RivalDecreeId id, string name, string desc)
        {
            Id = id; Name = name; Desc = desc;
        }

        public static readonly RivalDecreeDef[] All =
        {
            new RivalDecreeDef(RivalDecreeId.None, "", ""),
            new RivalDecreeDef(RivalDecreeId.IronArmor, "铁甲督战", "官兵护甲+12%，优先凑好汉破甲或长枪穿透"),
            new RivalDecreeDef(RivalDecreeId.SwiftMarch, "急行军令", "官兵移速+12%，善用骑兵击退与控制稳住防线"),
            new RivalDecreeDef(RivalDecreeId.RivalReinforce, "宿敌奇兵", "宿敌收入+10%，并立刻跨墙突袭一名重甲与一名急差"),
            new RivalDecreeDef(RivalDecreeId.BossFury, "贼首增援", "捕头与头目血量+18%，务必凑出克星好汉速斩"),
            new RivalDecreeDef(RivalDecreeId.CrossPressure, "连营压阵", "宿敌全军攻速+12%，此后每波额外向我方混入重甲兵"),
        };

        public static RivalDecreeDef Get(RivalDecreeId id) => All[(int)id];
    }
}
