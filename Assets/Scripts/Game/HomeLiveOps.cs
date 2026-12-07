using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 精简版「聚义豪礼」（v1.2.2 数据驱动 2 页签：砍掉 0 转化的战令与周末小榜，完整保留玩家真实高频领取的模块）：
    /// - Tab 0「聚义宝箱」：顶部置顶 3/6/10 次视频进度宝箱 + 我的小程序复访礼/好友助力 + 七日聚义签到礼；
    /// - Tab 1「七日目标」：5 档七日积分里程碑（20/45/75/110/150 分）+ 10 项七日成长任务（可领自动置顶）。
    /// 同时保留全活服第一转化的「山寨离线粮饷（合并昨日俸禄 · 2.5× 激励）」独立浮层。
    /// </summary>
    public sealed partial class HomeScreen
    {
        public void ShowLiveOps(int initialTab = -1)
        {
            var old = _root.Find("liveops");
            if (old != null) Destroy(old.gameObject);

            int tab = initialTab;
            if (tab < 0)
            {
                bool tab0Ready = Save.AdMilestonePendingCount > 0 || Save.SevenLoginPendingCount > 0 || Save.ShortcutCanClaim;
                bool tab1Ready = Save.SevenMissionAndMilePendingCount > 0;
                tab = (!tab0Ready && tab1Ready) ? 1 : 0;
            }
            tab = Mathf.Clamp(tab, 0, 1);

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.75f), true, "liveops");
            var card = Ui.WoodPanel(Ui.Fit(layer, 1740), new Vector2(940, 1560), new Vector2(0, -16));
            Ui.Title(card, "聚义豪礼", new Vector2(0, 770), 88);
            Ui.CloseX(card, new Vector2(-464, 770), () => { Destroy(layer.gameObject); Refresh(); });

            var tabBar = Ui.Rect(card, "tabs");
            var body = Ui.Rect(card, "body");

            void Rebuild()
            {
                for (int i = tabBar.childCount - 1; i >= 0; i--) Destroy(tabBar.GetChild(i).gameObject);
                for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);

                bool dot0 = Save.AdMilestonePendingCount > 0 || Save.SevenLoginPendingCount > 0 || Save.ShortcutCanClaim;
                bool dot1 = Save.SevenMissionAndMilePendingCount > 0;
                LiveOpsTabBtn(tabBar, "聚义宝箱 · 签到", -216f, tab == 0, dot0, () => { tab = 0; Rebuild(); });
                LiveOpsTabBtn(tabBar, "七日目标 · 赏银", 216f, tab == 1, dot1, () => { tab = 1; Rebuild(); });

                if (tab == 0) BuildChestAndLoginTab(body, Rebuild);
                else BuildSevenMissionTab(body, Rebuild);
                Refresh();
            }

            Rebuild();
            Tween.Pop(card, 0.24f);
        }

        static void LiveOpsTabBtn(RectTransform parent, string label, float x, bool active, bool redDot, Action onClick)
        {
            var face = Ui.Framed(parent, new Vector2(414, 76), new Vector2(x, 652),
                active ? Pal.Hex("E9C46A") : Pal.Hex("3B2A1E"),
                active ? Pal.Hex("B83227") : Pal.Hex("9B7A4A"), active ? 4.5f : 3f, "liveTab");
            Ui.Label(face.transform, label, 34, active ? Edge : Pal.Paper, new Vector2(0, 2), new Vector2(390, 68), TextAnchor.MiddleCenter, Fonts.Brush);
            if (redDot)
            {
                var dot = Ui.Box(face.transform, new Vector2(24, 24), new Vector2(182, 22), Pal.Hex("E8392B"), Art.Circle, "dot");
                dot.type = Image.Type.Simple;
            }
            if (!active) Ui.Tap(face, onClick);
        }

        void BuildChestAndLoginTab(RectTransform body, Action rebuild)
        {
            // ── 1. 顶部核心：今日视频进度宝箱（3 / 6 / 10 次，零翻页直达！） ──
            int adsToday = Save.TodayAdTotal;
            var adBox = Ui.Framed(body, new Vector2(860, 306), new Vector2(0, 444), Pal.Hex("FFF4D8"), Pal.Hex("D9822B"), 5f, "adChestBox");
            Ui.Label(adBox.transform, $"今日聚义宝箱 · 已看视频 {adsToday}/10 次", 34, Pal.RedDeep,
                new Vector2(0, 118), new Vector2(800, 44), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Label(adBox.transform, "局内铲子、双令齐发、萧让补字、三倍铜钱、离线双倍都自动计次！", 22, Pal.InkSoft,
                new Vector2(0, 80), new Vector2(810, 32));

            for (int i = 0; i < AdMilestoneRules.Tiers.Length; i++)
            {
                int idx = i;
                var tier = AdMilestoneRules.Tiers[i];
                bool taken = Save.AdMilestoneClaimed(i);
                bool can = Save.AdMilestoneCanClaim(i);
                float x = -270f + i * 270f;
                Color bg = taken ? Pal.Hex("DDD2BC") : can ? Pal.Hex("FFE285") : Pal.Hex("F6EEDA");
                Color bd = can ? Pal.Hex("D63B2F") : Edge;
                var cell = Ui.Framed(adBox.transform, new Vector2(250, 168), new Vector2(x, -44), bg, bd, can ? 5f : 3f, "adTier_" + i);
                Ui.Icon(cell.transform, i == 2 ? "ui_crown1" : "ui_chest", 46, new Vector2(-64, 50));
                Ui.Label(cell.transform, $"满 {tier.NeedAds} 次", 28, Pal.Ink, new Vector2(28, 50), new Vector2(130, 38), TextAnchor.MiddleLeft, Fonts.Brush);
                string shortPrize = i == 0 ? "萧让代笔×1\n+150铜钱" : i == 1 ? "好汉兵器匣\n+10体力" : "神兵秘匣\n+代笔+300钱";
                var sub = Ui.Label(cell.transform, shortPrize, 21, Pal.InkSoft, new Vector2(0, -6), new Vector2(226, 56));
                sub.lineSpacing = 1.05f;
                string btnLbl = taken ? "✓ 已领" : can ? "点我领取！" : $"还差 {Mathf.Max(0, tier.NeedAds - adsToday)} 次";
                var st = Ui.Label(cell.transform, btnLbl, 24, taken ? Pal.InkSoft : can ? Pal.RedDeep : Pal.Hex("8C6B4E"),
                    new Vector2(0, -58), new Vector2(220, 34));
                st.fontStyle = FontStyle.Bold;
                if (can)
                {
                    Ui.Tap(cell, () =>
                    {
                        string got = Save.ClaimAdMilestone(idx);
                        if (string.IsNullOrEmpty(got)) return;
                        Sfx.Play(Snd.Hero, 0.85f, 1.1f);
                        Toast("聚义宝箱：" + got);
                        rebuild();
                    });
                }
            }

            // ── 2. 中部极简行：快捷复访礼 + 好友助力领代笔 ──
            bool scDone = Save.ShortcutClaimedToday;
            bool scCan = Save.ShortcutCanClaim;
            Ui.CartoonBtn(body,
                scDone ? "✓ 今日复访礼已领" : scCan ? "领复访礼(+100钱+5体)" : "我的小程序复访礼",
                new Vector2(416, 84), new Vector2(-222, 234),
                scDone ? Ui.BtnDark : scCan ? Ui.BtnYellow : Ui.BtnBlue, () =>
                {
                    if (scDone) { Toast("明日从「我的小程序/桌面」进入再领！"); return; }
                    if (!scCan) { Toast("点微信右上角「…」→「添加到我的小程序」，下次从下拉进入即领 +100 铜钱 + 5 体力！"); return; }
                    string got = Save.ClaimShortcutGift();
                    if (string.IsNullOrEmpty(got)) return;
                    Sfx.Play(Snd.Rain);
                    Toast("复访厚礼：" + got);
                    rebuild();
                }, 28, null, scCan ? Edge : Pal.Paper);

            bool shareAvail = Save.ShareAssistAvailableToday;
            Ui.CartoonBtn(body,
                shareAvail ? "叫好友助阵(领代笔+60钱)" : "邀好友一起救宋江",
                new Vector2(416, 84), new Vector2(222, 234),
                shareAvail ? Ui.BtnOrange : Ui.BtnGreen, () =>
                {
                    WxSession.ShareForReward("home_invite",
                        "就差一字拼出好汉！点开帮我助阵救宋江，双方各领萧让代笔！",
                        () =>
                        {
                            string got = Save.ClaimShareAssist(false);
                            Toast(string.IsNullOrEmpty(got) ? "已发出梁山传书，好友点开立得迎新礼！" : "好友助力礼：" + got);
                            rebuild();
                        },
                        () => Nope("发给好友后再回来即可领礼"));
                }, 28, null, shareAvail ? Pal.Paper : Pal.Ink);

            // ── 3. 下部核心：七日聚义签到礼 ──
            int curDay = Save.SevenDayCurrent;
            Ui.Label(body, $"【七日聚义签到】第 {curDay}/7 天 · 天天上线领神兵、代笔与大把铜钱", 27, Pal.Ink,
                new Vector2(0, 158), new Vector2(860, 42)).fontStyle = FontStyle.Bold;

            const float rowH = 128f;
            float totalH = SevenDayRules.Logins.Length * rowH + 24f;
            var content = Ui.Scroll(body, new Vector2(868, 844), new Vector2(0, -300), totalH, "sevenScroll");

            for (int i = 0; i < SevenDayRules.Logins.Length; i++)
            {
                int idx = i;
                var def = SevenDayRules.Logins[i];
                bool taken = Save.SevenLoginClaimed(i);
                bool can = Save.SevenLoginCanClaim(i);
                bool locked = (i + 1) > curDay;
                var row = Ui.Framed(content, new Vector2(844, 114), Ui.Top(content, 0, 12f + i * rowH + 57f),
                    taken ? Pal.Hex("DDD2BC") : can ? Pal.Hex("FFF3CE") : Pal.Hex("EFE4CC"),
                    can ? Pal.Hex("D9822B") : Edge, can ? 5f : 3f, "login_" + i);
                var t = row.transform;
                var dayBadge = Ui.Framed(t, new Vector2(106, 78), new Vector2(-346, 0), locked ? Pal.Hex("8A7E70") : Pal.Hex("B83227"), Edge, 3f, "dTag");
                Ui.Label(dayBadge.transform, $"第{def.Day}天", 30, Pal.Paper, Vector2.zero, new Vector2(102, 74), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Label(t, def.Title, 32, Pal.Ink, new Vector2(-92, 22), new Vector2(360, 44), TextAnchor.MiddleLeft, Fonts.Brush);
                Ui.Label(t, def.Sub, 24, Pal.InkSoft, new Vector2(-92, -24), new Vector2(390, 38), TextAnchor.MiddleLeft);

                if (taken)
                {
                    Ui.Label(t, "✓ 已领取", 28, Pal.InkSoft, new Vector2(286, 0), new Vector2(200, 50)).fontStyle = FontStyle.Bold;
                }
                else if (locked)
                {
                    Ui.Label(t, def.Day == curDay + 1 ? "明天上线领" : $"第{def.Day}天解锁", 24, Pal.InkSoft, new Vector2(276, 0), new Vector2(220, 50));
                }
                else
                {
                    Ui.CartoonBtn(t, "领取", new Vector2(142, 78), new Vector2(142, 0), Ui.BtnYellow, () =>
                    {
                        string got = Save.ClaimSevenLogin(idx, false);
                        if (string.IsNullOrEmpty(got)) return;
                        Sfx.Play(Snd.Rain);
                        Toast("领到：" + got);
                        rebuild();
                    }, 32, null, Edge);
                    Ui.CartoonBtn(t, "双倍领", new Vector2(174, 78), new Vector2(316, 0), Ui.BtnRed, () =>
                        AdStub.Show("七日双倍", () =>
                        {
                            string got = Save.ClaimSevenLogin(idx, true);
                            if (string.IsNullOrEmpty(got)) return;
                            Sfx.Play(Snd.Hero, 0.85f, 1.1f);
                            Toast("双倍豪礼：" + got);
                            rebuild();
                        }), 28, "ui_video");
                }
            }
        }

        void BuildSevenMissionTab(RectTransform body, Action rebuild)
        {
            int curDay = Save.SevenDayCurrent;
            int pts = Save.SevenPoints;

            // ── 1. 顶部：七日积分总里程碑（20 / 45 / 75 / 110 / 150 分） ──
            var mileBox = Ui.Framed(body, new Vector2(860, 306), new Vector2(0, 444), Pal.Hex("FFF4D8"), Pal.Hex("D9822B"), 5f, "mileBox");
            Ui.Label(mileBox.transform, $"七日积分里程碑 · 当前 {pts}/150 分", 34, Pal.RedDeep,
                new Vector2(0, 118), new Vector2(800, 44), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Label(mileBox.transform, "完成下方七日成长任务攒积分，连领好汉兵器匣与终极神兵！", 22, Pal.InkSoft,
                new Vector2(0, 80), new Vector2(810, 32));

            string[] mileShorts = { "代笔×1\n120钱", "兵器匣\n10体力", "天书×1\n240钱", "神兵匣\n代笔×2", "终极神兵\n500钱" };
            for (int i = 0; i < SevenDayRules.Milestones.Length; i++)
            {
                int idx = i;
                var ms = SevenDayRules.Milestones[i];
                bool taken = Save.SevenMilestoneClaimed(i);
                bool can = Save.SevenMilestoneCanClaim(i);
                float x = -332f + i * 166f;
                Color bg = taken ? Pal.Hex("DDD2BC") : can ? Pal.Hex("FFE285") : Pal.Hex("F6EEDA");
                Color bd = can ? Pal.Hex("D63B2F") : Edge;
                var cell = Ui.Framed(mileBox.transform, new Vector2(154, 168), new Vector2(x, -44), bg, bd, can ? 5f : 3f, "mile_" + i);
                Ui.Label(cell.transform, $"{ms.NeedPoints}分", 28, Pal.RedDeep, new Vector2(0, 56), new Vector2(140, 36), TextAnchor.MiddleCenter, Fonts.Brush);
                var sub = Ui.Label(cell.transform, i < mileShorts.Length ? mileShorts[i] : ms.Label, 20, Pal.Ink, new Vector2(0, 2), new Vector2(140, 58));
                sub.lineSpacing = 1.05f;
                string stTxt = taken ? "✓ 已领" : can ? "点我领！" : $"差{Mathf.Max(0, ms.NeedPoints - pts)}分";
                var st = Ui.Label(cell.transform, stTxt, 22, taken ? Pal.InkSoft : can ? Pal.RedDeep : Pal.Hex("8C6B4E"),
                    new Vector2(0, -56), new Vector2(140, 32));
                st.fontStyle = FontStyle.Bold;
                if (can)
                {
                    Ui.Tap(cell, () =>
                    {
                        string got = Save.ClaimSevenMilestone(idx);
                        if (string.IsNullOrEmpty(got)) return;
                        Sfx.Play(Snd.Hero, 0.85f, 1.1f);
                        Toast("积分里程碑：" + got);
                        rebuild();
                    });
                }
            }

            // ── 2. 下部：七日成长目标列表（可领项自动置顶） ──
            Ui.Label(body, $"【七日成长任务】已解锁至第 {curDay} 天 · 完成即领赏银与积分", 27, Pal.Ink,
                new Vector2(0, 244), new Vector2(860, 42)).fontStyle = FontStyle.Bold;

            var order = new List<int>(SevenDayRules.Missions.Length);
            for (int i = 0; i < SevenDayRules.Missions.Length; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int ra = Save.SevenMissionCanClaim(a) ? 0 : Save.SevenMissionClaimed(a) ? 3 : (SevenDayRules.Missions[a].UnlockDay <= curDay ? 1 : 2);
                int rb = Save.SevenMissionCanClaim(b) ? 0 : Save.SevenMissionClaimed(b) ? 3 : (SevenDayRules.Missions[b].UnlockDay <= curDay ? 1 : 2);
                return ra != rb ? ra.CompareTo(rb) : a.CompareTo(b);
            });

            const float rowH = 122f;
            float totalH = order.Count * rowH + 24f;
            var content = Ui.Scroll(body, new Vector2(868, 932), new Vector2(0, -256), totalH, "missionScroll");

            for (int rowIdx = 0; rowIdx < order.Count; rowIdx++)
            {
                int idx = order[rowIdx];
                var m = SevenDayRules.Missions[idx];
                bool taken = Save.SevenMissionClaimed(idx);
                bool can = Save.SevenMissionCanClaim(idx);
                bool locked = m.UnlockDay > curDay;
                int val = Mathf.Min(m.Need, Save.SevenMissionValue(idx));
                var row = Ui.Framed(content, new Vector2(844, 110), Ui.Top(content, 0, 12f + rowIdx * rowH + 55f),
                    taken ? Pal.Hex("DDD2BC") : can ? Pal.Hex("FFF3CE") : Pal.Hex("EFE4CC"),
                    can ? Pal.Hex("D9822B") : Edge, can ? 5f : 3f, "mission_" + idx);
                var t = row.transform;
                var ptTag = Ui.Framed(t, new Vector2(102, 74), new Vector2(-346, 0), locked ? Pal.Hex("8A7E70") : Pal.Hex("B83227"), Edge, 3f, "pTag");
                Ui.Label(ptTag.transform, $"+{m.Points}分", 26, Pal.Paper, Vector2.zero, new Vector2(96, 68), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Label(t, m.Title, 29, Pal.Ink, new Vector2(-56, 20), new Vector2(440, 40), TextAnchor.MiddleLeft, Fonts.Brush);
                string giftDesc = DescribeGift(m.Gift);
                Ui.Label(t, $"进度 {val}/{m.Need} · 赏 {giftDesc}", 23, Pal.InkSoft, new Vector2(-56, -24), new Vector2(440, 34), TextAnchor.MiddleLeft);

                if (taken)
                {
                    Ui.Label(t, "✓ 已完成", 26, Pal.InkSoft, new Vector2(292, 0), new Vector2(180, 48)).fontStyle = FontStyle.Bold;
                }
                else if (locked)
                {
                    Ui.Label(t, $"第{m.UnlockDay}天解锁", 24, Pal.InkSoft, new Vector2(292, 0), new Vector2(180, 48));
                }
                else if (can)
                {
                    Ui.CartoonBtn(t, "领取", new Vector2(168, 76), new Vector2(296, 0), Ui.BtnYellow, () =>
                    {
                        string got = Save.ClaimSevenMission(idx);
                        if (string.IsNullOrEmpty(got)) return;
                        Sfx.Play(Snd.Rain);
                        Toast($"任务达成(+{m.Points}分)：{got}");
                        rebuild();
                    }, 34, null, Edge);
                }
                else
                {
                    Ui.Label(t, "进行中", 24, Pal.Hex("8C6B4E"), new Vector2(292, 0), new Vector2(180, 48)).fontStyle = FontStyle.Bold;
                }
            }
        }

        static string DescribeGift(LiveGift g) => g.Kind switch
        {
            LiveGiftKind.Coins => $"铜钱×{g.Count}",
            LiveGiftKind.Stamina => $"体力×{g.Count}",
            LiveGiftKind.ShopItem => (g.Id >= 0 && g.Id < ShopItem.All.Length ? ShopItem.All[g.Id].Name : "军资") + $"×{g.Count}",
            LiveGiftKind.WeaponBox => $"好汉兵器匣×{g.Count}",
            LiveGiftKind.LegendWeaponBox => $"神兵秘匣×{g.Count}",
            _ => "聚义厚礼",
        };

        // ───────────── 山寨离线粮饷（合并昨日俸禄 · 2.5× 激励翻倍） ─────────────

        public void ShowOfflineBox()
        {
            var old = _root.Find("offline");
            if (old != null) Destroy(old.gameObject);

            long elapsed = Save.OfflineElapsedSeconds;
            int offBase = Save.OfflineBaseCoins;
            int offAd = Save.OfflineAdCoins;
            bool hasSalary = !Save.D.claimTaken && Save.D.claimDay == Save.Today;
            int salBase = hasSalary ? Save.DailyCoins : 0;
            int salAd = hasSalary ? Save.DailyCoins * 2 : 0;
            bool bonusPen = OfflineRules.AdGrantsPen(elapsed);

            int totalBase = offBase + salBase;
            int totalAd = offAd + salAd;

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.74f), true, "offline");
            var card = Ui.WoodPanel(Ui.Fit(layer, 1180), new Vector2(880, 1020), new Vector2(0, -16), Pal.Hex("C9402E"), Pal.Hex("F3E6C6"));
            Ui.Title(card, hasSalary ? "粮饷与俸禄" : "山寨离线粮饷", new Vector2(0, 496), 82);
            Ui.CloseX(card, new Vector2(-432, 496), () => Destroy(layer.gameObject));

            int mins = (int)Math.Min(OfflineRules.CapSeconds, elapsed) / 60;
            string timeLine = mins >= 60 ? $"已累计离线 {mins / 60} 小时 {mins % 60} 分（上限 12 小时）" : $"已累计离线 {mins} 分钟（满 10 分钟可领）";
            Ui.Label(card, timeLine, 30, Pal.InkSoft, new Vector2(0, 360), new Vector2(800, 48));
            Ui.Label(card, $"当前山寨产率：{OfflineRules.CoinsPerHour(Save.D.unlocked)} 铜钱/小时（推进主线越高产越多）", 25, Pal.Hex("6E5D45"), new Vector2(0, 310), new Vector2(800, 42));

            var box = Ui.Framed(card, new Vector2(760, 290), new Vector2(0, 106), Pal.Hex("FFF4D6"), Pal.Hex("D9822B"), 5f, "offBox");
            var bt = box.transform;
            Ui.Icon(bt, "ui_coins", 128, new Vector2(-264, 34));
            Ui.Label(bt, totalBase > 0 ? $"可领基础铜钱 ×{totalBase}" : "山寨正在备粮，10 分钟后再来！", 40, Pal.Ink, new Vector2(54, 62), new Vector2(490, 56), TextAnchor.MiddleLeft, Fonts.Brush);
            string detail = hasSalary
                ? $"含离线粮饷 {offBase} + 昨日「{RankRules.Name(Save.D.claimTier)}」俸禄 {salBase}"
                : $"山寨离线挂机累计产出 {offBase} 铜钱";
            Ui.Label(bt, detail, 24, Pal.InkSoft, new Vector2(54, 6), new Vector2(490, 42), TextAnchor.MiddleLeft);
            string boostHint = bonusPen
                ? $"★ 看视频暴击领取 ×{totalAd} 铜钱 + 额外赠「萧让代笔 ×1」！"
                : $"★ 看视频 2.5 倍暴击领取 ×{totalAd} 铜钱（离线满 4 小时更赠萧让代笔！）";
            Ui.Label(bt, boostHint, 24, Pal.RedDeep, new Vector2(0, -88), new Vector2(710, 62)).fontStyle = FontStyle.Bold;

            if (totalBase > 0)
            {
                var adBtn = Ui.CartoonBtn(card, bonusPen ? $"2.5倍领 {totalAd} + 代笔" : $"2.5倍暴击领 {totalAd}", new Vector2(600, 122), new Vector2(0, -158), Ui.BtnRed, () =>
                    AdStub.Show("离线粮饷", () =>
                    {
                        string got = Save.ClaimOffline(true, hasSalary);
                        if (!string.IsNullOrEmpty(got))
                        {
                            Sfx.Play(Snd.Hero, 0.85f, 1.1f);
                            Toast("暴击领取：" + got);
                        }
                        Destroy(layer.gameObject);
                        Refresh();
                    }), 46, "ui_video");
                Breathe(adBtn);

                Ui.CartoonBtn(card, $"普通领取 {totalBase} 铜钱", new Vector2(420, 96), new Vector2(0, -304), Ui.BtnDark, () =>
                {
                    string got = Save.ClaimOffline(false, hasSalary);
                    if (!string.IsNullOrEmpty(got))
                    {
                        Sfx.Play(Snd.Rain);
                        Toast("领到粮饷：" + got);
                    }
                    Destroy(layer.gameObject);
                    Refresh();
                }, 38);
            }
            else
            {
                Ui.CartoonBtn(card, "去闯关提产率", new Vector2(420, 106), new Vector2(0, -210), Ui.BtnYellow, () => Destroy(layer.gameObject), 42, null, Edge);
            }

            Ui.Label(card, "看视频领粮饷同样计入「聚义宝箱」3/6/10 次进度！", 23, Pal.InkSoft, new Vector2(0, -424), new Vector2(780, 40));
            Tween.Pop(card, 0.25f);
        }
    }
}
