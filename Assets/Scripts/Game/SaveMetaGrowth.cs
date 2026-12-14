using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;

namespace Rescue
{
    public enum TavernPullMode
    {
        FreeSingle = 0,
        CoinSingle = 1,
        TicketTen = 2,
        CoinTen = 3,
        AdTen = 4,
    }

    /// <summary>
    /// v1.3.0 纯 IAA 长线养成存档与业务接口：
    /// 1. 9 件永久镇寨宝物（Lv.1–Lv.10 铜钱养成，彻底废除零点清空）；
    /// 2. 108 将残卷与 1★–5★ 升星 + 20 残卷提前拜山入伙；
    /// 3. 忠义酒馆十连聚义（免费首抽 / 赠券十连 / 每日 3 次看视频免费高爆十连 / 铜钱抽 + 10 抽硬保底）；
    /// 4. 对局结算残卷掉落（胜 4–5 片，打到第 2 波及以上败北保底 2 片）。
    /// </summary>
    public static partial class Save
    {
        static void EnsureMetaArrays()
        {
            if (D == null) return;
            if (D.relicLv == null) D.relicLv = new List<int>();
            while (D.relicLv.Count < ShopItem.All.Length) D.relicLv.Add(0);

            if (D.heroShards == null) D.heroShards = new List<int>();
            while (D.heroShards.Count < HeroDef.All.Length) D.heroShards.Add(0);

            if (D.heroStars == null) D.heroStars = new List<int>();
            while (D.heroStars.Count < HeroDef.All.Length) D.heroStars.Add(1);

            if (D.tavernDay == null) D.tavernDay = "";
        }

        public static void NormalizeMetaGrowth(int prevVer)
        {
            EnsureMetaArrays();
            SyncRelicFlagsFromOwned();

            for (int i = 0; i < D.heroShards.Count; i++)
                if (D.heroShards[i] < 0) D.heroShards[i] = 0;
            for (int i = 0; i < D.heroStars.Count; i++)
                D.heroStars[i] = MetaGrowth.ClampStar(D.heroStars[i]);

            D.tavernPity = Mathf.Clamp(D.tavernPity, 0, MetaGrowth.PityThreshold - 1);
            if (D.tavernTickets < 0) D.tavernTickets = 0;

            // 首次迁移至 v7（含全新档与老玩家升级档）即赠 1 张免费十连聚义券，进店首日就能体验高爆十连！
            if (prevVer < 7)
                D.tavernTickets = Mathf.Max(D.tavernTickets, MetaGrowth.StarterTickets);
        }

        static void SyncRelicFlagsFromOwned()
        {
            EnsureMetaArrays();
            foreach (var rid in MetaGrowth.RelicIds)
            {
                bool flagOwned = PassiveOwned(rid);
                int lv = rid < D.relicLv.Count ? D.relicLv[rid] : 0;
                if (flagOwned || lv > 0)
                {
                    int clamped = Mathf.Clamp(Mathf.Max(1, lv), 1, MetaGrowth.MaxRelicLevel);
                    D.relicLv[rid] = clamped;
                    if (!flagOwned) SetRelicOwnedFlag(rid, true);
                }
            }
        }

        static void SetRelicOwnedFlag(int rid, bool owned)
        {
            switch (rid)
            {
                case 0: D.gang = owned; break;
                case 1: D.flag = owned; break;
                case 2: D.marsh = owned; break;
                case 3: D.stele = owned; break;
                case 7: D.xuming = owned; break;
                case 8: D.shovels = owned ? Mathf.Max(2, D.shovels) : 0; break;
                case 10: D.far = owned; break;
                case 12: D.stove = owned; break;
                case 13: D.wine = owned; break;
            }
        }

        public static void EnsureRelicUnlocked(int id)
        {
            if (!MetaGrowth.IsRelic(id)) return;
            EnsureMetaArrays();
            if (D.relicLv[id] < 1) D.relicLv[id] = 1;
        }

        public static void ClearRelicLevelIfUnowned(int id)
        {
            if (!MetaGrowth.IsRelic(id)) return;
            EnsureMetaArrays();
            if (!PassiveOwned(id) && D.relicLv[id] <= 1) D.relicLv[id] = 0;
        }

        public static int RelicLevel(int id)
        {
            if (!MetaGrowth.IsRelic(id) || D == null) return 0;
            EnsureMetaArrays();
            if (!PassiveOwned(id)) return 0;
            return Mathf.Clamp(Mathf.Max(1, D.relicLv[id]), 1, MetaGrowth.MaxRelicLevel);
        }

        public static int RelicUpgradePrice(int id)
        {
            int lv = RelicLevel(id);
            return MetaGrowth.RelicUpgradeCost(id, lv);
        }

        public static bool CanUpgradeRelic(int id)
        {
            int lv = RelicLevel(id);
            if (lv < 1 || lv >= MetaGrowth.MaxRelicLevel) return false;
            int cost = MetaGrowth.RelicUpgradeCost(id, lv);
            return cost > 0 && D.coins >= cost;
        }

        public static bool AnyRelicUpgradeable
        {
            get
            {
                if (D == null) return false;
                foreach (var rid in MetaGrowth.RelicIds)
                    if (CanUpgradeRelic(rid)) return true;
                return false;
            }
        }

        public static int OwnedRelicCount
        {
            get
            {
                int n = 0;
                foreach (var rid in MetaGrowth.RelicIds)
                    if (RelicLevel(rid) > 0) n++;
                return n;
            }
        }

        public static bool UpgradeRelic(int id, out string err)
        {
            err = null;
            if (!MetaGrowth.IsRelic(id)) { err = "该道具不可升级"; return false; }
            int lv = RelicLevel(id);
            if (lv <= 0) { err = "请先在「商店」购买或免费领取此宝物"; return false; }
            if (lv >= MetaGrowth.MaxRelicLevel) { err = "已达满级 Lv.10"; return false; }
            int cost = MetaGrowth.RelicUpgradeCost(id, lv);
            if (D.coins < cost) { err = $"铜钱不足，需要 {cost} 铜钱"; return false; }
            D.coins -= cost;
            D.relicLv[id] = lv + 1;
            Write();
            Analytics.ShopBuy("relic:" + id + ":lv" + (lv + 1), "relic_upgrade", cost);
            return true;
        }

        public static Dictionary<int, int> BuildRelicLevelMap()
        {
            var map = new Dictionary<int, int>();
            if (D == null) return map;
            foreach (var rid in MetaGrowth.RelicIds)
            {
                int lv = RelicLevel(rid);
                if (lv > 0) map[rid] = lv;
            }
            return map;
        }

        // ─────────────────────────── 108 将残卷与升星 ───────────────────────────

        public static int HeroStar(HeroId id)
        {
            if (D == null) return 1;
            EnsureMetaArrays();
            int idx = (int)id;
            if (idx < 0 || idx >= D.heroStars.Count) return 1;
            return MetaGrowth.ClampStar(D.heroStars[idx]);
        }

        public static int HeroShards(HeroId id)
        {
            if (D == null) return 0;
            EnsureMetaArrays();
            int idx = (int)id;
            if (idx < 0 || idx >= D.heroShards.Count) return 0;
            return Mathf.Max(0, D.heroShards[idx]);
        }

        public static void AddHeroShards(HeroId id, int amount, bool write = true)
        {
            if (D == null || amount <= 0) return;
            EnsureMetaArrays();
            int idx = (int)id;
            if (idx < 0 || idx >= D.heroShards.Count) return;
            D.heroShards[idx] += amount;
            if (write) Write();
        }

        public static bool CanUpgradeHeroStar(HeroId id)
        {
            if (D == null || !Joined(id)) return false;
            int st = HeroStar(id);
            if (st >= MetaGrowth.MaxHeroStar) return false;
            return HeroShards(id) >= MetaGrowth.StarShardCost(st) && D.coins >= MetaGrowth.StarCoinCost(st);
        }

        public static bool HasShardsForHeroStar(HeroId id)
        {
            if (D == null || !Joined(id)) return false;
            int st = HeroStar(id);
            if (st >= MetaGrowth.MaxHeroStar) return false;
            return HeroShards(id) >= MetaGrowth.StarShardCost(st);
        }

        public static bool CanEarlyRecruit(HeroId id)
        {
            if (D == null || Joined(id)) return false;
            var d = HeroDef.Get(id);
            if (d.Hidden || d.Rank <= 0) return false;
            return HeroShards(id) >= MetaGrowth.EarlyRecruitShards;
        }

        public static bool AnyHeroStarUpgradeable
        {
            get
            {
                if (D == null) return false;
                foreach (var d in HeroDef.All)
                {
                    if (d.Hidden) continue;
                    if (CanUpgradeHeroStar(d.Id) || CanEarlyRecruit(d.Id)) return true;
                }
                return false;
            }
        }

        public static bool UpgradeHeroStar(HeroId id, out string err)
        {
            err = null;
            if (!Joined(id)) { err = "请先让这位好汉入伙"; return false; }
            int st = HeroStar(id);
            if (st >= MetaGrowth.MaxHeroStar) { err = "已达 5★ 宗师满阶"; return false; }
            int needShards = MetaGrowth.StarShardCost(st);
            int needCoins = MetaGrowth.StarCoinCost(st);
            if (HeroShards(id) < needShards) { err = $"残卷不足，还差 {needShards - HeroShards(id)} 片（可在忠义酒馆获取）"; return false; }
            if (D.coins < needCoins) { err = $"铜钱不足，需要 {needCoins} 铜钱"; return false; }
            EnsureMetaArrays();
            D.heroShards[(int)id] -= needShards;
            D.coins -= needCoins;
            D.heroStars[(int)id] = st + 1;
            Write();
            Analytics.ShopBuy($"hero:{(int)id}:star{st + 1}", "star_upgrade", needCoins);
            return true;
        }

        public static bool EarlyRecruitHero(HeroId id, out string err)
        {
            err = null;
            if (Joined(id)) { err = "该好汉已入伙"; return false; }
            var d = HeroDef.Get(id);
            if (d.Hidden || d.Rank <= 0) { err = "隐藏好汉需在回目中结识"; return false; }
            if (HeroShards(id) < MetaGrowth.EarlyRecruitShards)
            {
                err = $"还差 {MetaGrowth.EarlyRecruitShards - HeroShards(id)} 片残卷才可提前拜山";
                return false;
            }
            EnsureMetaArrays();
            D.heroShards[(int)id] -= MetaGrowth.EarlyRecruitShards;
            D.joined.Add((int)id);
            D.heroStars[(int)id] = Mathf.Max(1, D.heroStars[(int)id]);
            Write();
            Analytics.ShopBuy($"hero:{(int)id}:early_recruit", "early_recruit", 0);
            return true;
        }

        public static Dictionary<HeroId, int> BuildHeroStarMap()
        {
            var map = new Dictionary<HeroId, int>();
            if (D == null) return map;
            EnsureMetaArrays();
            for (int i = 0; i < HeroDef.All.Length && i < D.heroStars.Count; i++)
            {
                int st = MetaGrowth.ClampStar(D.heroStars[i]);
                if (st > 1) map[(HeroId)i] = st;
            }
            return map;
        }

        // ─────────────────────────── 忠义酒馆十连聚义 ───────────────────────────

        public static void EnsureTavernDay()
        {
            if (D == null) return;
            if (D.tavernDay == Today) return;
            D.tavernDay = Today;
            D.tavernFreeUsed = 0;
            D.tavernAdUsed = 0;
        }

        public static int TavernFreeLeft
        {
            get
            {
                if (D == null) return 0;
                int used = D.tavernDay == Today ? D.tavernFreeUsed : 0;
                return Mathf.Max(0, MetaGrowth.DailyFreePulls - used);
            }
        }

        public static int TavernAdTenLeft
        {
            get
            {
                if (D == null) return 0;
                int used = D.tavernDay == Today ? D.tavernAdUsed : 0;
                return Mathf.Max(0, MetaGrowth.DailyAdTenLimit - used);
            }
        }

        public static int TavernPityLeft => D == null ? MetaGrowth.PityThreshold : Mathf.Max(1, MetaGrowth.PityThreshold - D.tavernPity);

        // 红点严控可领态：仅免费单抽或持有十连券时提醒，不因铜钱够升级常亮骚扰
        public static bool HasShopBadge => D != null && (TavernFreeLeft > 0 || D.tavernTickets > 0);

        static List<HeroId> TavernPreferredPool()
        {
            var list = new List<HeroId>();
            foreach (var id in D.joined)
            {
                if (id < 0 || id >= HeroDef.All.Length) continue;
                var d = HeroDef.Get((HeroId)id);
                if (!d.Hidden && d.Rank > 0 && !list.Contains(d.Id)) list.Add(d.Id);
            }
            // 新手前两关已入伙人少，自动补齐开局招牌天罡核心，避免首抽十连碎片被稀释
            if (list.Count < 6)
            {
                HeroId[] starters = { HeroId.ShiJin, HeroId.LuZhiShen, HeroId.WuSong, HeroId.LinChong, HeroId.HuaRong, HeroId.WuYong };
                foreach (var h in starters)
                    if (!list.Contains(h)) list.Add(h);
            }
            return list;
        }

        public static bool DoTavernPull(TavernPullMode mode, out List<TavernDrop> drops, out string err)
        {
            drops = null;
            err = null;
            EnsureMetaArrays();
            EnsureTavernDay();

            int count = 1;
            int coinCost = 0;
            switch (mode)
            {
                case TavernPullMode.FreeSingle:
                    if (TavernFreeLeft <= 0) { err = "今日免费单抽已用完"; return false; }
                    D.tavernFreeUsed++;
                    count = 1;
                    break;
                case TavernPullMode.CoinSingle:
                    if (D.coins < MetaGrowth.SingleCoinCost) { err = $"铜钱不足，单抽需 {MetaGrowth.SingleCoinCost} 铜钱"; return false; }
                    D.coins -= MetaGrowth.SingleCoinCost;
                    coinCost = MetaGrowth.SingleCoinCost;
                    count = 1;
                    break;
                case TavernPullMode.TicketTen:
                    if (D.tavernTickets <= 0) { err = "暂无十连聚义券"; return false; }
                    D.tavernTickets--;
                    count = 10;
                    break;
                case TavernPullMode.CoinTen:
                    if (D.coins < MetaGrowth.TenCoinCost) { err = $"铜钱不足，十连需 {MetaGrowth.TenCoinCost} 铜钱"; return false; }
                    D.coins -= MetaGrowth.TenCoinCost;
                    coinCost = MetaGrowth.TenCoinCost;
                    count = 10;
                    break;
                case TavernPullMode.AdTen:
                    if (TavernAdTenLeft <= 0) { err = "今日视频十连次数已用完，明日再来"; return false; }
                    D.tavernAdUsed++;
                    count = 10;
                    break;
                default:
                    err = "未知的聚义方式";
                    return false;
            }

            uint seed = (uint)(Environment.TickCount ^ (D.totalTavernPulls * 2654435761u) ^ 0x5A3C19u);
            if (seed == 0) seed = 0x13579BDFu;
            var rng = new Rng(seed);
            var pref = TavernPreferredPool();
            int pity = D.tavernPity;

            if (count == 10)
            {
                drops = MetaGrowth.RollTen(rng, pref, ref pity);
                // 视频十连专属加成：最高品阶主将额外加赠 +5 残卷，让铜钱充裕的老客也有强劲动机优先看视频十连
                if (mode == TavernPullMode.AdTen && drops.Count > 0)
                {
                    int bestIdx = 0;
                    for (int i = 1; i < drops.Count; i++)
                        if (drops[i].Tier > drops[bestIdx].Tier) bestIdx = i;
                    var top = drops[bestIdx];
                    top.Shards += 5;
                    drops[bestIdx] = top;
                }
            }
            else
            {
                drops = new List<TavernDrop>(1) { MetaGrowth.RollSingle(rng, pref, ref pity) };
            }

            D.tavernPity = pity;
            D.totalTavernPulls += drops.Count;
            foreach (var dr in drops)
                AddHeroShards(dr.Hero, dr.Shards, false);
            AddPassXp(count == 10 ? 30 : 5, false);
            Write();
            Analytics.ShopBuy("tavern:" + mode.ToString().ToLowerInvariant(), mode == TavernPullMode.AdTen ? "ad" : coinCost > 0 ? "coin" : "free", coinCost);
            return true;
        }

        // ─────────────────────────── 对局残卷保底掉落 ───────────────────────────

        public static bool GrantBattleShards(BattleResult r, out HeroId hero, out int count)
        {
            hero = HeroId.ShiJin;
            count = 0;
            if (D == null || r == null || r.Quit) return false;
            count = MetaGrowth.BattleShardCount(r.Win, r.Wave, r.Daily || r.Round > 0);
            if (count <= 0) return false;

            var cands = new List<HeroId>();
            if (r.Formed != null)
            {
                foreach (var h in r.Formed)
                    if (!HeroDef.Get(h).Hidden && HeroDef.Get(h).Rank > 0 && !cands.Contains(h)) cands.Add(h);
            }
            if (cands.Count == 0 && r.Pool != null)
            {
                foreach (var h in r.Pool)
                    if (!HeroDef.Get(h).Hidden && HeroDef.Get(h).Rank > 0 && !cands.Contains(h)) cands.Add(h);
            }
            if (cands.Count == 0 && D.joined != null)
            {
                foreach (var id in D.joined)
                {
                    if (id < 0 || id >= HeroDef.All.Length) continue;
                    var d = HeroDef.Get((HeroId)id);
                    if (!d.Hidden && d.Rank > 0) cands.Add(d.Id);
                }
            }
            hero = cands.Count > 0 ? cands[UnityEngine.Random.Range(0, cands.Count)] : HeroId.ShiJin;
            AddHeroShards(hero, count, false);
            return true;
        }
    }
}
