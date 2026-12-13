using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// v1.3.7 战役三持久化扩展（partial Save）：
    /// 1. 兵器铸魂双词条洗炼（铜钱 / 每日 5 次视频精铸 + 10 次必出紫/红金硬保底 + 单槽锁定）；
    /// 2. 结义共守 50 波最高战绩与 10/20/30/50 波里程碑首通重赏；
    /// 3. 聚义厅「炼狱天罡」高难双倍重赏开关。
    /// </summary>
    public static partial class Save
    {
        static void EnsureForgeArrays()
        {
            if (D == null) return;
            if (D.weaponSoul0 == null) D.weaponSoul0 = new List<int>();
            while (D.weaponSoul0.Count < HeroDef.All.Length) D.weaponSoul0.Add(0);
            if (D.weaponSoul1 == null) D.weaponSoul1 = new List<int>();
            while (D.weaponSoul1.Count < HeroDef.All.Length) D.weaponSoul1.Add(0);
            if (D.coopMilestones == null) D.coopMilestones = new List<int>();
            if (D.forgeAdDay == null) D.forgeAdDay = "";
        }

        public static int WeaponSoul(int weaponHeroId, int slot)
        {
            if (D == null || weaponHeroId < 0 || weaponHeroId >= HeroDef.All.Length) return 0;
            EnsureForgeArrays();
            return slot == 0 ? D.weaponSoul0[weaponHeroId] : D.weaponSoul1[weaponHeroId];
        }

        public static int ForgeAdLeft
        {
            get
            {
                if (D == null) return 0;
                EnsureForgeArrays();
                if (D.forgeAdDay != Today) return WeaponForgeRules.DailyAdForges;
                return Mathf.Max(0, WeaponForgeRules.DailyAdForges - D.forgeAdUsed);
            }
        }

        public static int ForgePityLeft
        {
            get
            {
                if (D == null) return WeaponForgeRules.PityThreshold;
                return Mathf.Max(1, WeaponForgeRules.PityThreshold - Mathf.Clamp(D.forgePity, 0, WeaponForgeRules.PityThreshold - 1));
            }
        }

        /// <summary>执行一次兵器铸魂洗炼：支持铜钱或每日免费视频精铸，支持锁定其一槽位洗炼另一槽。</summary>
        public static bool ForgeWeapon(int weaponHeroId, bool lock0, bool lock1, bool premiumAd, out int out0, out int out1, out string err)
        {
            out0 = out1 = 0;
            err = null;
            if (D == null || weaponHeroId < 0 || weaponHeroId >= HeroDef.All.Length) { err = "无效兵器"; return false; }
            if (WeaponCount(weaponHeroId) <= 0) { err = "请先缴获这件兵器再行铸魂"; return false; }
            EnsureForgeArrays();
            if (lock0 && lock1) { err = "至少留一条词条不锁定才能洗炼"; return false; }
            if (lock0 && D.weaponSoul0[weaponHeroId] <= 0) lock0 = false;
            if (lock1 && D.weaponSoul1[weaponHeroId] <= 0) lock1 = false;

            if (premiumAd)
            {
                if (D.forgeAdDay != Today) { D.forgeAdDay = Today; D.forgeAdUsed = 0; }
                if (D.forgeAdUsed >= WeaponForgeRules.DailyAdForges) { err = "今日免费精铸次数已用完，可用铜钱洗炼"; return false; }
                D.forgeAdUsed++;
            }
            else
            {
                int cost = (lock0 || lock1) ? WeaponForgeRules.LockCoinCost : WeaponForgeRules.CoinCost;
                if (D.coins < cost) { err = $"铜钱不足，需要 {cost} 铜钱"; return false; }
                D.coins -= cost;
            }

            uint seed = (uint)(Environment.TickCount ^ (weaponHeroId * 1315423911) ^ ((D.forgePity + 17) * 2654435761));
            int s0 = D.weaponSoul0[weaponHeroId];
            int s1 = D.weaponSoul1[weaponHeroId];
            int pity = Mathf.Clamp(D.forgePity, 0, WeaponForgeRules.PityThreshold - 1);

            if (!lock0)
            {
                var avoid = lock1 ? WeaponForgeRules.Kind(s1) : WeaponSoulKind.None;
                s0 = WeaponForgeRules.RollOne(seed + 11u, premiumAd, pity, out pity, avoid);
            }
            if (!lock1)
            {
                var avoid = WeaponForgeRules.Kind(s0);
                s1 = WeaponForgeRules.RollOne(seed * 3u + 97u, premiumAd, pity, out pity, avoid);
            }

            D.weaponSoul0[weaponHeroId] = s0;
            D.weaponSoul1[weaponHeroId] = s1;
            D.forgePity = pity;
            out0 = s0;
            out1 = s1;
            Write();
            return true;
        }

        /// <summary>记录「双人结义共守 50 波」战绩，并发放首次达成的 10/20/30/50 波里程碑重赏。</summary>
        public static void RecordCoopResult(int wave, out int bonusCoins, out int bonusTickets, out int topMilestone)
        {
            bonusCoins = 0;
            bonusTickets = 0;
            topMilestone = 0;
            if (D == null) return;
            EnsureForgeArrays();
            if (wave > D.coopBestWave) D.coopBestWave = wave;
            for (int i = 0; i < CoopRules.MilestoneWaves.Length; i++)
            {
                int mw = CoopRules.MilestoneWaves[i];
                if (wave < mw || D.coopMilestones.Contains(mw)) continue;
                D.coopMilestones.Add(mw);
                bonusCoins += CoopRules.MilestoneCoins[i];
                bonusTickets += CoopRules.MilestoneTickets[i];
                topMilestone = mw;
            }
            if (bonusCoins > 0) D.coins += bonusCoins;
            if (bonusTickets > 0) D.tavernTickets += bonusTickets;
            Write();
        }

        public static bool ToggleInfernoMode()
        {
            if (D == null) return false;
            D.infernoMode = !D.infernoMode;
            Write();
            return D.infernoMode;
        }
    }
}
