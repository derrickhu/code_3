using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// 活服全套状态与发奖逻辑：
    /// 1. 七日聚义梁山（D1–D7 登录 + 目标积分 + 150分永久祝福）
    /// 2. 聚义宝箱（每日看广告 3 / 6 / 10 次里程碑）
    /// 3. 山寨离线粮饷（1× 免费 / 2.5× 激励 + 昨日俸禄合并）
    /// 4. 14 天纯 IAA「替天行道战令」（义士免费轨 + 天罡广告轨）
    /// 5. 周末 20 人同段位聚义冲阵小榜
    /// 6. 社交求助互助（每日首免广告）+ 桌面/我的小程序复访每日礼 + 好友受邀迎新礼
    /// </summary>
    public static partial class Save
    {
        public static void NormalizeLiveOps()
        {
            if (D == null) return;
            if (D.firstDay == null) D.firstDay = "";
            if (string.IsNullOrEmpty(D.firstDay)) D.firstDay = Today;
            if (D.adMileDay == null) D.adMileDay = "";
            if (D.shareAssistDay == null) D.shareAssistDay = "";
            if (D.shortcutDay == null) D.shortcutDay = "";
            if (D.lastSeenAt <= 0) D.lastSeenAt = LiveConfig.Now.ToUnixTimeSeconds();
            EnsurePassSeason();
            EnsureWeekendWeek();
        }

        public static void TouchLastSeen()
        {
            if (D == null || Volatile) return;
            D.lastSeenAt = LiveConfig.Now.ToUnixTimeSeconds();
            Remember();
        }

        /// <summary>消耗一次保星复仇借兵 Buff（进局时调用）。</summary>
        public static void ConsumeRevengeBuff()
        {
            if (D == null || !D.revengeBuff) return;
            D.revengeBuff = false;
            Write();
        }

        /// <summary>统一发放 LiveGift 并返回人类可读摘要。</summary>
        public static string GrantLiveGifts(IList<LiveGift> gifts)
        {
            if (gifts == null || gifts.Count == 0) return "";
            var parts = new List<string>();
            foreach (var g in gifts)
            {
                switch (g.Kind)
                {
                    case LiveGiftKind.Coins:
                        D.coins += Mathf.Max(0, g.Count);
                        parts.Add($"铜钱×{g.Count}");
                        break;
                    case LiveGiftKind.Stamina:
                        Stamina.AddBonus(g.Count);
                        parts.Add($"体力×{g.Count}");
                        break;
                    case LiveGiftKind.ShopItem:
                        if (g.Id >= 0 && g.Id < ShopItem.All.Length)
                        {
                            var it = ShopItem.All[g.Id];
                            for (int k = 0; k < g.Count; k++) it.Give();
                            parts.Add($"{it.Name}×{g.Count}");
                        }
                        break;
                    case LiveGiftKind.WeaponBox:
                        for (int k = 0; k < g.Count; k++) parts.Add(GrantLiveWeapon(false));
                        break;
                    case LiveGiftKind.LegendWeaponBox:
                        for (int k = 0; k < g.Count; k++) parts.Add(GrantLiveWeapon(true));
                        break;
                    case LiveGiftKind.SevenDayBlessing:
                        D.sevenBlessing = true;
                        parts.Add("永久「梁山聚义祝福」(开局+15炊饼)");
                        break;
                }
            }
            return string.Join("、", parts);
        }

        static string GrantLiveWeapon(bool preferHighGrade)
        {
            var cands = new List<HeroId>();
            foreach (var id in D.joined)
            {
                var h = (HeroId)id;
                var def = HeroDef.Get(h);
                if (string.IsNullOrEmpty(def.Weapon)) continue;
                if (Weapons.IsSealedInCampaign(h, CampaignCleared, WeaponCount(id))) continue;
                if (WeaponCount(id) >= MaxWeaponTier) continue;
                cands.Add(h);
            }
            if (preferHighGrade && cands.Count > 0)
            {
                var high = cands.FindAll(h => HeroDef.Get(h).WGrade >= 2);
                if (high.Count > 0) cands = high;
            }
            if (cands.Count > 0 && D.weapons.Count < MaxWeapons)
            {
                HeroId pick = cands[UnityEngine.Random.Range(0, cands.Count)];
                D.weapons.Add((int)pick);
                if (!OnRack((int)pick) && RackCount < D.rackSlots) D.rack.Add((int)pick);
                return HeroDef.Get(pick).Weapon;
            }
            int fallback = preferHighGrade ? 160 : 90;
            D.coins += fallback;
            return $"铜钱×{fallback}(兵器折银)";
        }

        // ───────────── 1. 七日聚义梁山 ─────────────

        public static int SevenDayCurrent => SevenDayRules.CurrentDay(D.firstDay, Today);
        public static bool SevenLoginClaimed(int dayIdx) => (D.sevenDaysMask & (1 << dayIdx)) != 0;
        public static bool SevenLoginCanClaim(int dayIdx) => dayIdx >= 0 && dayIdx < SevenDayRules.Logins.Length && (dayIdx + 1) <= SevenDayCurrent && !SevenLoginClaimed(dayIdx);

        public static string ClaimSevenLogin(int dayIdx, bool adDouble = false)
        {
            if (!SevenLoginCanClaim(dayIdx)) return null;
            D.sevenDaysMask |= 1 << dayIdx;
            var def = SevenDayRules.Logins[dayIdx];
            string got = GrantLiveGifts(def.Gifts);
            if (adDouble)
            {
                // 视频双倍：额外追加一份铜钱与萧让代笔×1，感知清晰且不爆仓
                D.coins += 120;
                ShopItem.All[14].Give();
                got += " + 视频加赏(铜钱×120、萧让代笔×1)";
            }
            Write();
            Analytics.LiveOpsClaim("seven_day_login", "day_" + (dayIdx + 1), adDouble);
            return got;
        }

        public static int SevenMissionValue(int idx) =>
            SevenDayRules.MissionProgress(idx, D.unlocked, JoinedCount, D.dailyWinsTotal, D.weapons != null ? D.weapons.Count : 0, D.totalAdsWatched, D.decreesPickedTotal, D.endlessBest);

        public static bool SevenMissionClaimed(int idx) => (D.sevenMissionMask & (1 << idx)) != 0;

        public static bool SevenMissionCanClaim(int idx)
        {
            if (idx < 0 || idx >= SevenDayRules.Missions.Length) return false;
            var m = SevenDayRules.Missions[idx];
            return m.UnlockDay <= SevenDayCurrent && !SevenMissionClaimed(idx) && SevenMissionValue(idx) >= m.Need;
        }

        public static string ClaimSevenMission(int idx)
        {
            if (!SevenMissionCanClaim(idx)) return null;
            D.sevenMissionMask |= 1 << idx;
            string got = GrantLiveGifts(new[] { SevenDayRules.Missions[idx].Gift });
            Write();
            Analytics.LiveOpsClaim("seven_day_mission", "m_" + idx, false);
            return got;
        }

        public static int SevenPoints => SevenDayRules.TotalPoints(D.sevenMissionMask);
        public static bool SevenMilestoneClaimed(int idx) => (D.sevenMileMask & (1 << idx)) != 0;
        public static bool SevenMilestoneCanClaim(int idx) =>
            idx >= 0 && idx < SevenDayRules.Milestones.Length && !SevenMilestoneClaimed(idx) && SevenPoints >= SevenDayRules.Milestones[idx].NeedPoints;

        public static string ClaimSevenMilestone(int idx)
        {
            if (!SevenMilestoneCanClaim(idx)) return null;
            D.sevenMileMask |= 1 << idx;
            string got = GrantLiveGifts(SevenDayRules.Milestones[idx].Gifts);
            Write();
            Analytics.LiveOpsClaim("seven_day_milestone", "ms_" + idx, false);
            return got;
        }

        public static int SevenDayPendingCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < SevenDayRules.Logins.Length; i++) if (SevenLoginCanClaim(i)) n++;
                for (int i = 0; i < SevenDayRules.Missions.Length; i++) if (SevenMissionCanClaim(i)) n++;
                for (int i = 0; i < SevenDayRules.Milestones.Length; i++) if (SevenMilestoneCanClaim(i)) n++;
                return n;
            }
        }

        // ───────────── 2. 聚义宝箱（每日看广告 3 / 6 / 10 次） ─────────────

        public static int TodayAdTotal
        {
            get
            {
                if (D.adDay != Today || D.adCount == null) return 0;
                int sum = 0;
                foreach (var c in D.adCount) sum += Mathf.Max(0, c);
                return sum;
            }
        }

        public static bool AdMilestoneClaimed(int idx) => D.adMileDay == Today && (D.adMileMask & (1 << idx)) != 0;
        public static bool AdMilestoneCanClaim(int idx) =>
            idx >= 0 && idx < AdMilestoneRules.Tiers.Length && !AdMilestoneClaimed(idx) && TodayAdTotal >= AdMilestoneRules.Tiers[idx].NeedAds;

        public static int AdMilestonePendingCount =>
            AdMilestoneRules.ClaimableCount(TodayAdTotal, D.adMileDay == Today ? D.adMileMask : 0);

        public static string ClaimAdMilestone(int idx)
        {
            if (!AdMilestoneCanClaim(idx)) return null;
            if (D.adMileDay != Today) { D.adMileDay = Today; D.adMileMask = 0; }
            D.adMileMask |= 1 << idx;
            string got = GrantLiveGifts(AdMilestoneRules.Tiers[idx].Gifts);
            Write();
            Analytics.LiveOpsClaim("ad_milestone", "tier_" + AdMilestoneRules.Tiers[idx].NeedAds, false);
            return got;
        }

        // ───────────── 3. 山寨离线粮饷 ─────────────

        public static long OfflineElapsedSeconds
        {
            get
            {
                if (D == null || D.lastSeenAt <= 0) return 0;
                long now = LiveConfig.Now.ToUnixTimeSeconds();
                return Math.Max(0, now - D.lastSeenAt);
            }
        }

        public static int OfflineBaseCoins => OfflineRules.BaseCoins(OfflineElapsedSeconds, D.unlocked);
        public static int OfflineAdCoins => OfflineRules.AdCoins(OfflineElapsedSeconds, D.unlocked);
        public static bool OfflineReady => OfflineBaseCoins > 0;
        public static bool OfflineShouldAutoPop => OfflineElapsedSeconds >= OfflineRules.AutoPopSeconds && OfflineBaseCoins > 0;

        public static string ClaimOffline(bool adBoost, bool includeSalary)
        {
            long elapsed = OfflineElapsedSeconds;
            int offCoins = adBoost ? OfflineRules.AdCoins(elapsed, D.unlocked) : OfflineRules.BaseCoins(elapsed, D.unlocked);
            int salaryCoins = 0;
            if (includeSalary && !D.claimTaken && D.claimDay == Today)
            {
                salaryCoins = DailyCoins * (adBoost ? 2 : 1);
                D.claimTaken = true;
            }
            int totalCoins = offCoins + salaryCoins;
            if (totalCoins <= 0) return null;
            D.coins += totalCoins;
            bool bonusPen = adBoost && OfflineRules.AdGrantsPen(elapsed);
            if (bonusPen) ShopItem.All[14].Give();
            D.lastSeenAt = LiveConfig.Now.ToUnixTimeSeconds();
            Write();
            Analytics.LiveOpsClaim("offline_earnings", adBoost ? "ad_25x" : "free_1x", adBoost);
            return bonusPen ? $"铜钱×{totalCoins}、萧让代笔×1" : $"铜钱×{totalCoins}";
        }

        // ───────────── 4. 14 天纯 IAA「替天行道战令」 ─────────────

        public static void EnsurePassSeason()
        {
            int cur = BattlePassRules.SeasonId(LiveConfig.Now);
            if (D.passSeason == cur) return;
            D.passSeason = cur;
            D.passXp = 0;
            D.passFreeMask = 0;
            D.passAdMask = 0;
            D.passAdUnlockCount = 0;
        }

        public static int PassLevel { get { EnsurePassSeason(); return BattlePassRules.LevelOf(D.passXp); } }
        public static bool PassAllAdUnlocked { get { EnsurePassSeason(); return D.passAdUnlockCount >= BattlePassRules.FullUnlockAds; } }

        public static void AddPassXp(int xp, bool save = true)
        {
            if (D == null || xp <= 0) return;
            EnsurePassSeason();
            if (WeeklyThemeDef.Current(LiveConfig.Now).Index == 3) xp = Mathf.RoundToInt(xp * 1.15f);
            D.passXp = Mathf.Min(BattlePassRules.MaxLevel * BattlePassRules.XpPerLevel, D.passXp + xp);
            if (save) Write();
        }

        public static bool PassFreeClaimed(int tierIdx) { EnsurePassSeason(); return (D.passFreeMask & (1 << tierIdx)) != 0; }
        public static bool PassAdClaimed(int tierIdx) { EnsurePassSeason(); return (D.passAdMask & (1 << tierIdx)) != 0; }
        public static bool PassFreeCanClaim(int tierIdx) => tierIdx >= 0 && tierIdx < BattlePassRules.Tiers.Length && PassLevel >= (tierIdx + 1) && !PassFreeClaimed(tierIdx);
        public static bool PassAdCanClaim(int tierIdx) => tierIdx >= 0 && tierIdx < BattlePassRules.Tiers.Length && PassLevel >= (tierIdx + 1) && !PassAdClaimed(tierIdx);

        public static int PassPendingCount { get { EnsurePassSeason(); return BattlePassRules.ClaimableFreeCount(D.passXp, D.passFreeMask); } }

        public static string ClaimPassFree(int tierIdx)
        {
            if (!PassFreeCanClaim(tierIdx)) return null;
            D.passFreeMask |= 1 << tierIdx;
            string got = GrantLiveGifts(new[] { BattlePassRules.Tiers[tierIdx].FreeGift });
            Write();
            Analytics.LiveOpsClaim("battle_pass_free", "lv_" + (tierIdx + 1), false);
            return got;
        }

        public static string ClaimPassAd(int tierIdx, bool watchedAd)
        {
            if (!PassAdCanClaim(tierIdx)) return null;
            D.passAdMask |= 1 << tierIdx;
            if (watchedAd) D.passAdUnlockCount++;
            var list = new List<LiveGift> { BattlePassRules.Tiers[tierIdx].AdGift };
            if (tierIdx == BattlePassRules.Tiers.Length - 1) list.Add(LiveGift.Coins(400));
            string got = GrantLiveGifts(list);
            Write();
            Analytics.LiveOpsClaim("battle_pass_ad", "lv_" + (tierIdx + 1), watchedAd);
            return got;
        }

        // ───────────── 5. 周末 20 人同段位聚义冲阵小榜 ─────────────

        public static void EnsureWeekendWeek()
        {
            int cur = WeeklyThemeDef.WeekId(LiveConfig.Now);
            if (D.wkId == cur) return;
            D.wkId = cur;
            D.wkScore = 0;
            D.wkMileMask = 0;
            D.wkRankClaimed = 0;
        }

        public static void AddWeekendScore(int delta, bool save = true)
        {
            if (D == null || delta <= 0) return;
            EnsureWeekendWeek();
            if (WeekendBracketRules.IsWeekendPeak(LiveConfig.Now)) delta = Mathf.RoundToInt(delta * 1.25f);
            D.wkScore += delta;
            if (save) Write();
        }

        public static bool WeekendMileClaimed(int idx) { EnsureWeekendWeek(); return (D.wkMileMask & (1 << idx)) != 0; }
        public static bool WeekendMileCanClaim(int idx)
        {
            EnsureWeekendWeek();
            return idx >= 0 && idx < WeekendBracketRules.Milestones.Length && !WeekendMileClaimed(idx) && D.wkScore >= WeekendBracketRules.Milestones[idx].NeedScore;
        }

        public static int WeekendPendingCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < WeekendBracketRules.Milestones.Length; i++)
                    if (WeekendMileCanClaim(i)) n++;
                return n;
            }
        }

        public static string ClaimWeekendMilestone(int idx)
        {
            if (!WeekendMileCanClaim(idx)) return null;
            D.wkMileMask |= 1 << idx;
            string got = GrantLiveGifts(WeekendBracketRules.Milestones[idx].Gifts);
            Write();
            Analytics.LiveOpsClaim("weekend_bracket", "ms_" + idx, false);
            return got;
        }

        // ───────────── 6. 社交求助互助 + 桌面/收藏复访 + 受邀迎新礼 ─────────────

        public static bool ShareAssistAvailableToday => D.shareAssistDay != Today || D.shareAssistUsed < 1;

        public static string ClaimShareAssist(bool giveStamina)
        {
            if (!ShareAssistAvailableToday) return null;
            if (D.shareAssistDay != Today) { D.shareAssistDay = Today; D.shareAssistUsed = 0; }
            D.shareAssistUsed++;
            var gifts = giveStamina
                ? new[] { LiveGift.Stamina(5), LiveGift.Item(14, 1) }
                : new[] { LiveGift.Item(14, 1), LiveGift.Coins(60) };
            string got = GrantLiveGifts(gifts);
            Write();
            Analytics.LiveOpsClaim("share_assist", giveStamina ? "stamina_pen" : "pen_coins", false);
            return got;
        }

        public static bool ShortcutClaimedToday => D.shortcutDay == Today;
        public static bool ShortcutCanClaim => !ShortcutClaimedToday && (WxSession.LaunchedFromShortcut || Application.isEditor || Gm.Allowed);

        public static string ClaimShortcutGift()
        {
            if (!ShortcutCanClaim) return null;
            D.shortcutDay = Today;
            string got = GrantLiveGifts(new[] { LiveGift.Coins(100), LiveGift.Stamina(5) });
            Write();
            Analytics.LiveOpsClaim("shortcut_revisit", "scene_" + WxSession.LaunchScene, false);
            return got;
        }

        /// <summary>受好友分享链接邀请进入游戏时自动发放一次新人/回流迎新礼。</summary>
        public static string TryGrantInvitedWelcome()
        {
            if (D == null || Volatile || D.invitedRewarded || string.IsNullOrEmpty(WxSession.LaunchInviter)) return null;
            D.invitedRewarded = true;
            string got = GrantLiveGifts(new[] { LiveGift.Item(14, 2), LiveGift.Coins(100) });
            Write();
            Analytics.LiveOpsClaim("invite_welcome", "inviter", false);
            return got;
        }

        public static void NoteDecreePicked()
        {
            if (D == null) return;
            D.decreesPickedTotal++;
            Write();
        }

        public static int SevenLoginPendingCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < SevenDayRules.Logins.Length; i++) if (SevenLoginCanClaim(i)) n++;
                return n;
            }
        }

        public static int SevenMissionAndMilePendingCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < SevenDayRules.Missions.Length; i++) if (SevenMissionCanClaim(i)) n++;
                for (int i = 0; i < SevenDayRules.Milestones.Length; i++) if (SevenMilestoneCanClaim(i)) n++;
                return n;
            }
        }

        public static int LiveOpsBadgeTotal =>
            SevenDayPendingCount + AdMilestonePendingCount + (ShortcutCanClaim ? 1 : 0);
    }
}
