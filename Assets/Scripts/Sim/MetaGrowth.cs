using System;
using System.Collections.Generic;

namespace Rescue.Sim
{
    /// <summary>单次忠义酒馆抽卡掉落结果。</summary>
    public sealed class TavernDrop
    {
        public HeroId Hero;
        public int Shards;
        /// <summary>0=地煞良品(紫), 1=天罡珍品(金), 2=天罡绝品(红金保底/大爆)。</summary>
        public int Tier;
        public bool WasPity;
    }

    /// <summary>14 天三画像长线经济仿真快照。</summary>
    public sealed class GrowthSimSnapshot
    {
        public string Archetype;
        public int Day;
        public int CoinsBalance;
        public int TotalCoinsEarned;
        public int TotalCoinsSpent;
        public int RelicLevelsTotal;
        public int MaxRelicLevel;
        public int TotalTavernPulls;
        public int TotalShardsEarned;
        public int HeroesAt2StarPlus;
        public int HeroesAt3StarPlus;
        public int HeroesAt5Star;
        public float FlagMul;
        public float TopHeroMul;
    }

    /// <summary>
    /// v1.3.0 纯 IAA 长线养成单一真相源（纯 C# 无 Unity 依赖，供战斗与 14 天仿真共用）：
    /// 1. 9 件梁山镇寨宝物永久拥有（废除零点清空）+ 铜钱 1–10 级成长（全部有硬上限防通膨）；
    /// 2. 108 将 1★–5★ 升星体系（3★ 绝技冷却-15%+首招提速30%，5★ 绝技冷却-25%+成将返8炊饼+全军震慑1.5s）；
    /// 3. 忠义酒馆十连聚义（纯 IAA：每日首抽免费 + 每日 3 次看视频免费高爆十连 + 铜钱抽 + 10 抽硬保底天罡绝品）。
    /// </summary>
    public static class MetaGrowth
    {
        public const int MaxRelicLevel = 10;
        public const int MaxHeroStar = 5;
        public const int EarlyRecruitShards = 20;
        /// <summary>v1.3.8 局外加区伤害总增幅硬上限（替天旗 + 升星 + 兵器 + 铸魂 + 列传合计封顶 +125%，即最高 2.25×，杜绝 15× 乘区爆炸）。</summary>
        public const float MaxMetaDmgAdd = 1.25f;
        /// <summary>宿敌对玩家完整局外综合战力的跟随比例（56%：养成永有明显正反馈，同时防止高回宿敌早夭导致挂机躺赢）。</summary>
        public const float RivalMetaFollow = 0.56f;

        public const int SingleCoinCost = 60;
        public const int TenCoinCost = 500;
        public const int DailyFreePulls = 1;
        public const int DailyAdTenLimit = 3;
        public const int PityThreshold = 10;
        public const int StarterTickets = 1;

        /// <summary>全部 9 件永久镇寨宝物（对应 ShopItem.All 的被动 ID）。</summary>
        public static readonly int[] RelicIds = { 0, 1, 2, 3, 7, 8, 10, 12, 13 };

        public static bool IsRelic(int itemId)
        {
            for (int i = 0; i < RelicIds.Length; i++)
                if (RelicIds[i] == itemId) return true;
            return false;
        }

        public static int ClampRelicLv(int lv) => lv <= 0 ? 0 : (lv > MaxRelicLevel ? MaxRelicLevel : lv);
        public static int ClampStar(int star) => star <= 1 ? 1 : (star > MaxHeroStar ? MaxHeroStar : star);

        // ─────────────────────────── 镇寨宝物 Lv.1–10 数值与费用 ───────────────────────────

        /// <summary>将已拥有的宝物从 curLv 升到 curLv+1 所需铜钱；满级或未拥有返回 0。</summary>
        public static int RelicUpgradeCost(int itemId, int curLv)
        {
            if (!IsRelic(itemId) || curLv < 1 || curLv >= MaxRelicLevel) return 0;
            int basePrice = itemId >= 0 && itemId < Economy.ItemPrices.Length ? Economy.ItemPrices[itemId] : 180;
            double raw = basePrice * (0.45 + 0.35 * curLv) * (1.0 + 0.12 * (curLv - 1));
            int rounded = (int)(Math.Round(raw / 10.0) * 10);
            return Math.Max(60, rounded);
        }

        public static int GangBuns(int lv) => lv <= 0 ? 0 : 10 + (ClampRelicLv(lv) - 1);
        public static float FlagDamageMul(int lv) => lv <= 0 ? 1f : 1.08f + (ClampRelicLv(lv) - 1) * 0.02f;
        public static float MarshSpeedMul(int lv) => lv <= 0 ? 1f : Math.Max(0.82f, 0.92f - (ClampRelicLv(lv) - 1) * 0.011f);
        public static float SteleDamageMul(int lv) => lv <= 0 ? 0f : 1f + (ClampRelicLv(lv) - 1) * 0.10f;
        public static float SteleCooldown(int lv) => lv <= 0 ? 18f : Math.Max(12f, 18f - (ClampRelicLv(lv) - 1) * 0.65f);
        public static int XumingHearts(int lv) => lv <= 0 ? 0 : (ClampRelicLv(lv) >= 7 ? 2 : 1);
        public static int ShovelCount(int lv) => lv <= 0 ? 0 : (ClampRelicLv(lv) >= 9 ? 3 : ClampRelicLv(lv) >= 5 ? 2 : 1);
        public static float FarRangedDmgMul(int lv) => lv <= 0 ? 1f : 1f + (ClampRelicLv(lv) - 1) * 0.02f;
        public static float StoveCapMul(int lv) => lv <= 0 ? 1f : 1f + (ClampRelicLv(lv) - 1) * 0.08f;
        public static float WineCharChance(int lv) => lv <= 0
            ? Tuning.HeroCharChance
            : Math.Min(0.36f, Tuning.WineCharChance + (ClampRelicLv(lv) - 1) * 0.006f);

        /// <summary>估算玩家本局超出基础 1 级宝物以上的进阶局外综合战力（供 1V1 宿敌配平：既让刚买 1 级宝物立竿见影，又绝不允许高养成号挂机躺赢）。</summary>
        public static float ComputePlayerMetaPower(Loadout l)
        {
            if (l == null) return 0f;
            float add = 0f;
            if (l.Flag)
            {
                int lv = l.RelicLv(1, true);
                if (lv > 1) add += FlagDamageMul(lv) - FlagDamageMul(1);
            }
            if (l.Marsh)
            {
                int lv = l.RelicLv(2, true);
                if (lv > 1) add += (1f / MarshSpeedMul(lv) - 1f / MarshSpeedMul(1)) * 1.4f;
            }
            if (l.Xuming) add += XumingHearts(l.RelicLv(7, true)) * 0.22f;
            if (l.Stele)
            {
                int lv = l.RelicLv(3, true);
                if (lv > 1) add += (lv - 1) * 0.025f;
            }
            if (l.HeroStars != null && l.HeroStars.Count > 0)
            {
                float sum = 0f;
                int cnt = 0;
                foreach (var kv in l.HeroStars)
                {
                    if (kv.Value > 1) { sum += StarDamageMul(kv.Value) - 1f; cnt++; }
                }
                if (cnt > 0) add += sum / cnt;
            }
            if (l.WeaponSouls != null && l.WeaponSouls.Count > 0)
            {
                float sum = 0f;
                int cnt = 0;
                foreach (var kv in l.WeaponSouls)
                {
                    if (kv.Value == null || kv.Value.Length < 2) continue;
                    var aff = WeaponAffix.Bare;
                    WeaponForgeRules.ApplySouls(ref aff, kv.Value[0], kv.Value[1], out _);
                    float eff = (aff.Dmg - 1f) + (1f / Math.Max(0.5f, aff.Cd) - 1f) * 0.8f;
                    sum += eff;
                    cnt++;
                }
                if (cnt > 0) add += sum / cnt;
            }
            return Math.Min(MaxMetaDmgAdd, Math.Max(0f, add));
        }

        public static float ComputeRivalFollowBonus(Loadout playerItems) =>
            ComputePlayerMetaPower(playerItems) * 0.68f;

        public static string RelicEffectText(int itemId, int lv)
        {
            int l = Math.Max(1, ClampRelicLv(lv));
            switch (itemId)
            {
                case 0: return $"开局多 {GangBuns(l)} 炊饼";
                case 1: return $"全军伤害 +{Math.Round((FlagDamageMul(l) - 1f) * 100)}%";
                case 2: return $"官兵减速 {Math.Round((1f - MarshSpeedMul(l)) * 100)}%";
                case 3: return $"石碣伤害 {SteleDamageMul(l):0.00}× · 冷却 {SteleCooldown(l):0.0}s";
                case 7: return $"宋江开局多 {XumingHearts(l)} 颗心";
                case 8: return $"开局自带 {ShovelCount(l)} 把方便铲";
                case 10: return l <= 1 ? "弓枪射程翻倍" : $"弓枪射程翻倍 · 远程伤 +{Math.Round((FarRangedDmgMul(l) - 1f) * 100)}%";
                case 12: return $"开局摆灶 · 产能 {Math.Round(StoveCapMul(l) * 100)}%";
                case 13: return $"聚义出金字概率 {Math.Round(WineCharChance(l) * 100, 1)}%";
                default: return "";
            }
        }

        // ─────────────────────────── 108 将 1★–5★ 升星与质变天赋 ───────────────────────────

        public static int StarShardCost(int curStar)
        {
            switch (ClampStar(curStar))
            {
                case 1: return 10;
                case 2: return 20;
                case 3: return 35;
                case 4: return 55;
                default: return 0;
            }
        }

        public static int StarCoinCost(int curStar)
        {
            switch (ClampStar(curStar))
            {
                case 1: return 120;
                case 2: return 260;
                case 3: return 480;
                case 4: return 800;
                default: return 0;
            }
        }

        /// <summary>好汉星阶伤害倍率（v1.3.8 受控加区：1★=1.00, 2★=1.06, 3★=1.13, 4★=1.21, 5★=1.30）。</summary>
        public static float StarDamageMul(int star)
        {
            switch (ClampStar(star))
            {
                case 2: return 1.06f;
                case 3: return 1.13f;
                case 4: return 1.21f;
                case 5: return 1.30f;
                default: return 1.00f;
            }
        }

        /// <summary>好汉星阶绝技冷却倍率（3★质变 -8%，5★宗师质变 -15%）。</summary>
        public static float StarUltCdMul(int star)
        {
            int s = ClampStar(star);
            if (s >= 5) return 0.85f;
            if (s >= 3) return 0.92f;
            return 1.00f;
        }

        /// <summary>3★ 质变：首次拼出好汉时绝技立即预充能 20%。</summary>
        public static bool HasFastFirstUlt(int star) => ClampStar(star) >= 3;

        /// <summary>5★ 宗师质变：拼出该好汉瞬间返还 +4 炊饼并全军震慑减速 0.8s。</summary>
        public static bool HasMasterSummonBurst(int star) => ClampStar(star) >= 5;
        public const int MasterSummonBuns = 4;
        public const float MasterSummonSlowSec = 0.8f;

        /// <summary>首通第 1 回迎新赠礼：赠送 1 张免费十连聚义券，直接打通首次抽卡体验闭环。</summary>
        public const int FirstClearL1Tickets = 1;

        /// <summary>
        /// 好汉卡面品质阶梯（供好汉谱/点将/亲兵共享）：
        /// 0 = 地煞/未入伙青铜素纹框；1 = 天罡鎏金祥云框；2 = 5★宗师或金印圆满朱漆红金框。
        /// </summary>
        public static int HeroCardTier(bool disha, int rank, int star, bool bioFull, bool owned = true)
        {
            if (!owned) return 0;
            if (ClampStar(star) >= MaxHeroStar || bioFull) return 2;
            if (rank > 0 && !disha) return 1;
            return 0;
        }

        public static string StarGlyphs(int star)
        {
            int s = ClampStar(star);
            return new string('★', s) + new string('☆', MaxHeroStar - s);
        }

        public static string StarPerkText(int star)
        {
            switch (ClampStar(star))
            {
                case 1: return "1★ 初入梁山 · 基础威势";
                case 2: return "2★ 初露锋芒 · 伤害 +6%";
                case 3: return "3★【质变】伤害 +13% · 绝技冷却 -8% · 首招提速 20%";
                case 4: return "4★ 威震水泊 · 伤害 +21% · 绝技冷却 -8%";
                default: return "5★【宗师】伤害 +30% · 冷却 -15% · 成将返4炊饼+减速0.8s";
            }
        }

        // ─────────────────────────── 忠义酒馆十连聚义抽卡与保底 ───────────────────────────

        static HeroId[] _tiangangPool;
        static HeroId[] _dishaPool;
        static HeroId[] _allNormalPool;

        static void EnsurePools()
        {
            if (_allNormalPool != null) return;
            var tg = new List<HeroId>();
            var ds = new List<HeroId>();
            var all = new List<HeroId>();
            foreach (var d in HeroDef.All)
            {
                if (d.Hidden || d.Rank <= 0) continue;
                all.Add(d.Id);
                if (d.Disha) ds.Add(d.Id);
                else tg.Add(d.Id);
            }
            _tiangangPool = tg.ToArray();
            _dishaPool = ds.ToArray();
            _allNormalPool = all.ToArray();
        }

        static HeroId PickHero(Rng rng, IList<HeroId> preferred, bool wantTiangang)
        {
            EnsurePools();
            // 反稀释权重：60% 优先定向给玩家已入伙/主力池里的对应星宿好汉，确保首日/3日就能真正升星！
            if (preferred != null && preferred.Count > 0 && rng.Chance(0.60f))
            {
                var matching = new List<HeroId>();
                for (int i = 0; i < preferred.Count; i++)
                {
                    var d = HeroDef.Get(preferred[i]);
                    if (d.Hidden || d.Rank <= 0) continue;
                    if (wantTiangang != d.Disha) matching.Add(d.Id);
                }
                if (matching.Count > 0)
                    return matching[rng.Range(0, matching.Count)];
            }
            var fallback = wantTiangang ? _tiangangPool : _dishaPool;
            return fallback[rng.Range(0, fallback.Length)];
        }

        /// <summary>单抽一次：每满 10 抽硬保底出天罡绝品（8–10 片残卷）。</summary>
        public static TavernDrop RollSingle(Rng rng, IList<HeroId> preferred, ref int pity)
        {
            EnsurePools();
            bool hitPity = pity >= PityThreshold - 1;
            int tier;
            if (hitPity)
            {
                tier = 2;
                pity = 0;
            }
            else
            {
                float r = rng.Next01();
                if (r < 0.08f)
                {
                    tier = 2;
                    pity = 0;
                }
                else if (r < 0.35f)
                {
                    tier = 1;
                    pity++;
                }
                else
                {
                    tier = 0;
                    pity++;
                }
            }

            bool wantTiangang = tier >= 1;
            var hero = PickHero(rng, preferred, wantTiangang);
            int shards = tier == 2
                ? rng.Range(8, 11)   // 8..10
                : tier == 1
                    ? rng.Range(3, 6) // 3..5
                    : rng.Range(2, 4); // 2..3

            return new TavernDrop
            {
                Hero = hero,
                Shards = shards,
                Tier = tier,
                WasPity = hitPity,
            };
        }

        /// <summary>十连聚义：保证至少 1 张红金天罡绝品（8–10 片）。</summary>
        public static List<TavernDrop> RollTen(Rng rng, IList<HeroId> preferred, ref int pity)
        {
            var list = new List<TavernDrop>(10);
            for (int i = 0; i < 10; i++)
                list.Add(RollSingle(rng, preferred, ref pity));
            return list;
        }

        /// <summary>对局结算残卷产出：赢必掉 4–5 片，打到第 2 波及以上败北也保底掉 2 片安慰残卷。</summary>
        public static int BattleShardCount(bool win, int wave, bool endlessOrDaily)
        {
            if (win) return endlessOrDaily ? 5 : 4;
            return wave >= 2 ? 2 : 0;
        }

        // ─────────────────────────── 14 天三画像确定性长线经济仿真 ───────────────────────────

        /// <summary>
        /// 确定性 14 天三画像长线仿真：
        /// - ZeroAdCasual: 每日 3 局，0 广告（只用每日免费 1 抽 + 开局 1 张十连券）
        /// - StandardIAA:  每日 5 局，看 6 次广告（含 2 次酒馆高爆十连 + 结算双倍）
        /// - ActiveIAA:    每日 7 局，看 10 次广告（拉满每日 3 次酒馆高爆十连 + 离线/结算双倍）
        /// </summary>
        public static List<GrowthSimSnapshot> Simulate14Days(string archetype, uint seed = 20261211)
        {
            var rng = new Rng(seed);
            int matchesPerDay = archetype == "ZeroAdCasual" ? 3 : archetype == "StandardIAA" ? 5 : 7;
            int adTensPerDay = archetype == "ZeroAdCasual" ? 0 : archetype == "StandardIAA" ? 2 : 3;
            float coinAdMul = archetype == "ZeroAdCasual" ? 1.0f : archetype == "StandardIAA" ? 1.55f : 2.0f;

            var relicLv = new Dictionary<int, int>();
            foreach (var id in RelicIds) relicLv[id] = 0;
            var shards = new Dictionary<HeroId, int>();
            var stars = new Dictionary<HeroId, int>();
            var preferred = new List<HeroId> { HeroId.ShiJin, HeroId.LuZhiShen, HeroId.WuSong, HeroId.LinChong, HeroId.HuaRong, HeroId.WuYong };
            foreach (var h in preferred) { shards[h] = 0; stars[h] = 1; }

            int coins = 60;
            int totalEarned = 60;
            int totalSpent = 0;
            int pity = 0;
            int totalPulls = 0;
            int totalShards = 0;
            int tickets = StarterTickets;
            var snaps = new List<GrowthSimSnapshot>();

            void AddShard(HeroId h, int n)
            {
                shards.TryGetValue(h, out int cur);
                shards[h] = cur + n;
                if (!stars.ContainsKey(h)) stars[h] = 1;
                totalShards += n;
            }

            for (int day = 1; day <= 14; day++)
            {
                // 1. 每日对局收益 + 俸禄 + 签到/离线基础铜钱
                int chapterApprox = Math.Min(45, day * 2);
                int dayCoins = Economy.DailyCoins(Math.Min(12, day), 3) + 60; // 俸禄 + 离线/签到基础
                for (int m = 0; m < matchesPerDay; m++)
                {
                    bool win = m < matchesPerDay - 1;
                    dayCoins += win ? Economy.WinCoins(chapterApprox, 0) : Economy.LoseCoins(5);
                    int sDrop = BattleShardCount(win, 5, false);
                    if (sDrop > 0) AddShard(preferred[(day + m) % preferred.Count], sDrop);
                }
                dayCoins = (int)Math.Round(dayCoins * coinAdMul);
                coins += dayCoins;
                totalEarned += dayCoins;

                // 2. 酒馆免费单抽 + 券十连 + 每日视频十连
                if (tickets > 0)
                {
                    tickets--;
                    var drops = RollTen(rng, preferred, ref pity);
                    totalPulls += 10;
                    foreach (var dr in drops) AddShard(dr.Hero, dr.Shards);
                }
                for (int f = 0; f < DailyFreePulls; f++)
                {
                    var dr = RollSingle(rng, preferred, ref pity);
                    totalPulls++;
                    AddShard(dr.Hero, dr.Shards);
                }
                for (int a = 0; a < adTensPerDay; a++)
                {
                    var drops = RollTen(rng, preferred, ref pity);
                    totalPulls += 10;
                    foreach (var dr in drops) AddShard(dr.Hero, dr.Shards);
                }

                // 3. 玩家理性花铜钱：优先解锁核心宝物 → 升主力好汉星阶 → 升永久宝物
                // 3a. 每天至多解锁 1 件未拥有的核心宝物
                foreach (var rid in new[] { 1, 0, 2, 12, 13, 8, 7, 10, 3 })
                {
                    if (relicLv[rid] == 0 && coins >= Economy.ItemPrices[rid])
                    {
                        coins -= Economy.ItemPrices[rid];
                        totalSpent += Economy.ItemPrices[rid];
                        relicLv[rid] = 1;
                        break;
                    }
                }
                // 3b. 给残卷足够的主力好汉升星
                foreach (var h in preferred)
                {
                    int st = stars[h];
                    while (st < MaxHeroStar)
                    {
                        int sc = StarShardCost(st);
                        int cc = StarCoinCost(st);
                        if (shards[h] >= sc && coins >= cc)
                        {
                            shards[h] -= sc;
                            coins -= cc;
                            totalSpent += cc;
                            st++;
                            stars[h] = st;
                        }
                        else break;
                    }
                }
                // 3c. 用剩余铜钱升级已拥有的永久宝物（挑选性价比最高/最便宜的升）
                for (int step = 0; step < 5; step++)
                {
                    int bestId = -1, bestCost = int.MaxValue;
                    foreach (var rid in RelicIds)
                    {
                        int lv = relicLv[rid];
                        if (lv < 1 || lv >= MaxRelicLevel) continue;
                        int cost = RelicUpgradeCost(rid, lv);
                        if (cost < bestCost) { bestCost = cost; bestId = rid; }
                    }
                    if (bestId >= 0 && coins >= bestCost)
                    {
                        coins -= bestCost;
                        totalSpent += bestCost;
                        relicLv[bestId]++;
                    }
                    else break;
                }

                if (day == 1 || day == 3 || day == 7 || day == 14)
                {
                    int rSum = 0, rMax = 0;
                    foreach (var lv in relicLv.Values) { rSum += lv; if (lv > rMax) rMax = lv; }
                    int s2 = 0, s3 = 0, s5 = 0;
                    float topMul = 1f;
                    foreach (var st in stars.Values)
                    {
                        if (st >= 2) s2++;
                        if (st >= 3) s3++;
                        if (st >= 5) s5++;
                        float m = StarDamageMul(st);
                        if (m > topMul) topMul = m;
                    }
                    snaps.Add(new GrowthSimSnapshot
                    {
                        Archetype = archetype,
                        Day = day,
                        CoinsBalance = coins,
                        TotalCoinsEarned = totalEarned,
                        TotalCoinsSpent = totalSpent,
                        RelicLevelsTotal = rSum,
                        MaxRelicLevel = rMax,
                        TotalTavernPulls = totalPulls,
                        TotalShardsEarned = totalShards,
                        HeroesAt2StarPlus = s2,
                        HeroesAt3StarPlus = s3,
                        HeroesAt5Star = s5,
                        FlagMul = FlagDamageMul(relicLv[1]),
                        TopHeroMul = topMul,
                    });
                }
            }
            return snaps;
        }
    }
}
