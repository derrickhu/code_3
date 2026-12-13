using System;

namespace Rescue.Sim
{
    /// <summary>v1.3.7 兵器铸魂词条类型（8 大核心战斗词条，0=未铸魂）。</summary>
    public enum WeaponSoulKind
    {
        None = 0,
        DmgPct = 1,      // 神兵破军：伤害 +%
        CritPct = 2,     // 寒锋会心：暴击 +%
        AtkSpeed = 3,    // 疾风挥刃：攻速 +%
        UltHaste = 4,    // 天罡疾蓄：大招冷却 -%
        UltDmg = 5,      // 绝技震天：大招伤害 +%
        BossSlayer = 6,  // 斩首克星：对头目/捕头 +%
        RangeUp = 7,     // 千里神锋：射程 +格
        SplashUp = 8,    // 裂石震波：溅射 +格
    }

    /// <summary>
    /// v1.3.7 兵器铸魂词条洗炼规则（纯 C# 无 Unity 依赖，纯 IAA 铜钱+视频精铸，10 次硬保底绝品/天罡）：
    /// - 词条整数编码：tier * 100 + (int)kind（tier: 1=精良绿, 2=珍品蓝, 3=绝品紫, 4=天罡红金；0=未铸魂）。
    /// - 每件已缴获兵器拥有 2 条独立词条槽位，支持锁定 1 条红金/紫词条洗炼另一条。
    /// </summary>
    public static class WeaponForgeRules
    {
        public const int CoinCost = 60;
        public const int LockCoinCost = 110;
        public const int DailyAdForges = 5;
        public const int PityThreshold = 10;
        public const int KindCount = 8;

        public static int Encode(int tier, WeaponSoulKind kind)
        {
            if (tier < 1 || tier > 4 || kind == WeaponSoulKind.None) return 0;
            return tier * 100 + (int)kind;
        }

        public static int Tier(int code) => code > 0 ? Math.Min(4, Math.Max(1, code / 100)) : 0;

        public static WeaponSoulKind Kind(int code)
        {
            int k = code > 0 ? code % 100 : 0;
            return k >= 1 && k <= KindCount ? (WeaponSoulKind)k : WeaponSoulKind.None;
        }

        public static string TierName(int tier) => tier switch
        {
            1 => "精良",
            2 => "珍品",
            3 => "绝品",
            4 => "天罡",
            _ => "未铸",
        };

        public static string TierHex(int tier) => tier switch
        {
            1 => "4D9E56",
            2 => "3885C6",
            3 => "9B59D6",
            4 => "E64626",
            _ => "8C7D68",
        };

        public static string KindName(WeaponSoulKind kind) => kind switch
        {
            WeaponSoulKind.DmgPct => "破军",
            WeaponSoulKind.CritPct => "会心",
            WeaponSoulKind.AtkSpeed => "疾风",
            WeaponSoulKind.UltHaste => "疾蓄",
            WeaponSoulKind.UltDmg => "震天",
            WeaponSoulKind.BossSlayer => "斩首",
            WeaponSoulKind.RangeUp => "千里",
            WeaponSoulKind.SplashUp => "裂石",
            _ => "",
        };

        public static float Value(int tier, WeaponSoulKind kind)
        {
            int t = Math.Max(1, Math.Min(4, tier)) - 1;
            return kind switch
            {
                WeaponSoulKind.DmgPct => new[] { 0.06f, 0.10f, 0.16f, 0.24f }[t],
                WeaponSoulKind.CritPct => new[] { 0.04f, 0.07f, 0.12f, 0.18f }[t],
                WeaponSoulKind.AtkSpeed => new[] { 0.05f, 0.09f, 0.14f, 0.22f }[t],
                WeaponSoulKind.UltHaste => new[] { 0.05f, 0.09f, 0.14f, 0.20f }[t],
                WeaponSoulKind.UltDmg => new[] { 0.10f, 0.16f, 0.24f, 0.36f }[t],
                WeaponSoulKind.BossSlayer => new[] { 0.10f, 0.18f, 0.28f, 0.42f }[t],
                WeaponSoulKind.RangeUp => new[] { 0.15f, 0.25f, 0.40f, 0.60f }[t],
                WeaponSoulKind.SplashUp => new[] { 0.15f, 0.25f, 0.40f, 0.60f }[t],
                _ => 0f,
            };
        }

        public static string Format(int code)
        {
            int tier = Tier(code);
            var kind = Kind(code);
            if (tier <= 0 || kind == WeaponSoulKind.None) return "尚未铸魂 · 洗炼开启词条";
            float v = Value(tier, kind);
            string stat = kind switch
            {
                WeaponSoulKind.DmgPct => $"伤害+{Math.Round(v * 100)}%",
                WeaponSoulKind.CritPct => $"暴击+{Math.Round(v * 100)}%",
                WeaponSoulKind.AtkSpeed => $"攻速+{Math.Round(v * 100)}%",
                WeaponSoulKind.UltHaste => $"绝技冷却-{Math.Round(v * 100)}%",
                WeaponSoulKind.UltDmg => $"绝技伤害+{Math.Round(v * 100)}%",
                WeaponSoulKind.BossSlayer => $"对头目捕头+{Math.Round(v * 100)}%",
                WeaponSoulKind.RangeUp => $"射程+{v:0.##}格",
                WeaponSoulKind.SplashUp => $"溅射+{v:0.##}格",
                _ => "",
            };
            return $"【{TierName(tier)}·{KindName(kind)}】{stat}";
        }

        /// <summary>洗炼单条词条：含 10 次绝品/天罡硬保底；视频精铸必出珍品以上且红金概率 3 倍。</summary>
        public static int RollOne(uint seed, bool premiumAd, int pity, out int nextPity, WeaponSoulKind avoidKind = WeaponSoulKind.None)
        {
            var rng = new Rng(seed == 0 ? 20261213u : seed);
            bool hitPity = pity + 1 >= PityThreshold;
            int tier;
            if (hitPity)
            {
                tier = rng.Chance(premiumAd ? 0.45f : 0.35f) ? 4 : 3;
            }
            else if (premiumAd)
            {
                float r = rng.Next01();
                tier = r < 0.12f ? 4 : r < 0.48f ? 3 : 2;
            }
            else
            {
                float r = rng.Next01();
                tier = r < 0.04f ? 4 : r < 0.18f ? 3 : r < 0.52f ? 2 : 1;
            }
            nextPity = tier >= 3 ? 0 : pity + 1;

            int k = rng.Range(1, KindCount + 1);
            if ((WeaponSoulKind)k == avoidKind) k = (k % KindCount) + 1;
            return Encode(tier, (WeaponSoulKind)k);
        }

        /// <summary>把两槽铸魂词条叠加到兵器 WeaponAffix 与对头目/捕头增伤倍率中。</summary>
        public static void ApplySouls(ref WeaponAffix affix, int code0, int code1, out float bossBonus)
        {
            bossBonus = 1f;
            ApplySingle(ref affix, code0, ref bossBonus);
            ApplySingle(ref affix, code1, ref bossBonus);
        }

        static void ApplySingle(ref WeaponAffix affix, int code, ref float bossBonus)
        {
            int tier = Tier(code);
            var kind = Kind(code);
            if (tier <= 0 || kind == WeaponSoulKind.None) return;
            float v = Value(tier, kind);
            switch (kind)
            {
                case WeaponSoulKind.DmgPct: affix.Dmg *= 1f + v; break;
                case WeaponSoulKind.CritPct: affix.Crit += v; break;
                case WeaponSoulKind.AtkSpeed: affix.Cd /= 1f + v; break;
                case WeaponSoulKind.UltHaste: affix.UltCd *= Math.Max(0.45f, 1f - v); break;
                case WeaponSoulKind.UltDmg: affix.UltMul *= 1f + v; break;
                case WeaponSoulKind.BossSlayer: bossBonus *= 1f + v; break;
                case WeaponSoulKind.RangeUp: affix.Range += v; break;
                case WeaponSoulKind.SplashUp: affix.Splash += v; break;
            }
        }
    }

    /// <summary>v1.3.7 「双人结义共守 50 波」与「炼狱天罡」规则常量（纯 C#）。</summary>
    public static class CoopRules
    {
        public const int MaxWaves = 50;
        public const int SharedHearts = 6;
        public const int GiftCostBuns = 12;
        public const int GiftAllyBuns = 18;
        public const float GiftCooldown = 12f;
        public const float GiftHasteSec = 5.0f;
        public const float AllyAutoGiftInterval = 26f;
        public const int AllyAutoGiftBuns = 6;

        public const float InfernoHpMul = 1.45f;
        public const float InfernoRewardMul = 2.0f;

        public static readonly int[] MilestoneWaves = { 10, 20, 30, 50 };
        public static readonly int[] MilestoneCoins = { 120, 240, 420, 880 };
        public static readonly int[] MilestoneTickets = { 0, 1, 1, 2 };
    }
}
