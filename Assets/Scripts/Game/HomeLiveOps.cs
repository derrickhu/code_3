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
            // ── 1. 顶部核心：今日视频进度宝箱（1 / 3 / 6 / 10 四档破零结构，首看即开首映礼！） ──
            int adsToday = Save.TodayAdTotal;
            var adBox = Ui.Framed(body, new Vector2(860, 314), new Vector2(0, 444), Pal.Hex("FFF4D8"), Pal.Hex("D9822B"), 5f, "adChestBox");
            Ui.Label(adBox.transform, $"今日聚义宝箱 · 已看视频 {adsToday}/10 次", 34, Pal.RedDeep,
                new Vector2(0, 122), new Vector2(800, 44), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Label(adBox.transform, "首看1次即开首映礼！局内救急、双令、三倍钱、直通大吉均计次", 22, Pal.InkSoft,
                new Vector2(0, 84), new Vector2(820, 32));

            string[] tierPrizes =
            {
                "萧让代笔×1\n+100铜钱",
                "十连聚义券×1\n+150铜钱",
                "好汉兵器匣\n+10体力",
                "神兵秘匣\n+300铜钱",
            };
            string[] tierIcons = { "wp_fan", "it_wine", "ui_chest", "ui_crown1" };
            int[] tierStyles = { 0, 1, 1, 2 };
            for (int i = 0; i < AdMilestoneRules.Tiers.Length; i++)
            {
                int idx = i;
                var tier = AdMilestoneRules.Tiers[i];
                bool taken = Save.AdMilestoneClaimed(i);
                bool can = Save.AdMilestoneCanClaim(i);
                float x = -312f + i * 208f;
                Color bg = taken ? Pal.Hex("DDD2BC") : can ? Pal.Hex("FFF0BC") : Pal.Hex("F6EEDA");
                int styleTier = can ? 2 : (i < tierStyles.Length ? tierStyles[i] : 0);
                var cell = Ui.PrestigeCard(adBox.transform, new Vector2(196, 174), new Vector2(x, -44), bg, styleTier, "adTier_" + i);
                Ui.Icon(cell.transform, i < tierIcons.Length ? tierIcons[i] : "ui_chest", 40, new Vector2(-62, 52));
                Ui.Label(cell.transform, i == 0 ? "首看1次" : $"满 {tier.NeedAds} 次", 23, Pal.Ink, new Vector2(22, 52), new Vector2(120, 34), TextAnchor.MiddleLeft, Fonts.Brush);
                string shortPrize = i < tierPrizes.Length ? tierPrizes[i] : tier.Title;
                var sub = Ui.Label(cell.transform, shortPrize, 20, Pal.InkSoft, new Vector2(0, -6), new Vector2(176, 56));
                sub.lineSpacing = 1.04f;
                string btnLbl = taken ? "✓ 已领" : can ? "点我领取！" : $"还差 {Mathf.Max(0, tier.NeedAds - adsToday)} 次";
                var st = Ui.Label(cell.transform, btnLbl, 21, taken ? Pal.InkSoft : can ? Pal.RedDeep : Pal.Hex("8C6B4E"),
                    new Vector2(0, -58), new Vector2(178, 32));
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

            // ── 2. 中部极简行：快捷复访礼 + 借义兄3★助阵 ──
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
                }, 26, null, scCan ? Edge : Pal.Paper);

            bool hasAssist = Save.HasPendingAssistHero;
            int borrowLeft = Save.BorrowAssistLeftToday;
            string borrowBtnText = hasAssist
                ? $"已备 {Save.D.assistStar}星{HeroDef.Get((HeroId)Save.D.assistHero).Name}(下局助阵)"
                : borrowLeft > 0
                    ? $"借义兄3星助阵(今日剩{borrowLeft}次)"
                    : "派名将邀友领十连券";
            Ui.CartoonBtn(body, borrowBtnText,
                new Vector2(416, 84), new Vector2(222, 234),
                hasAssist ? Ui.BtnGreen : (borrowLeft > 0 ? Ui.BtnOrange : Ui.BtnBlue), () =>
                {
                    var myShowcase = Save.PickMyShareShowcaseHero(out int myStar);
                    string title = SocialAssistRules.BuildShareTitle(myShowcase, myStar, false);
                    WxSession.ShareBorrowHero("home_borrow", myShowcase, myStar, title,
                        () =>
                        {
                            Sfx.Play(Snd.Rain);
                            if (Save.BorrowAssistLeftToday > 0)
                            {
                                var borrowed = Save.ActivateBorrowedHero(_selected, "liveops_borrow");
                                string extra = Save.ShareAssistAvailableToday ? Save.ClaimShareAssist(false) : null;
                                string nm = HeroDef.Get(borrowed).Name;
                                Toast(string.IsNullOrEmpty(extra)
                                    ? $"义兄驰援！3★{nm} 已就位，下局携2级金字+12炊饼入阵！"
                                    : $"借到 3★{nm} 下局助阵 + 分享礼：{extra}");
                            }
                            else
                            {
                                string got = Save.ClaimShareAssist(false);
                                Toast(string.IsNullOrEmpty(got) ? $"已派出 {myStar}★{myShowcase.Name}，好友点开立领十连聚义券！" : "好友助力礼：" + got);
                            }
                            rebuild();
                        },
                        () => Nope("发给好友后再回来即可借义兄助阵"));
                }, 25, null, hasAssist ? Pal.Ink : Pal.Paper);

            // ── 3. 下部核心：七日聚义签到礼 ──
            int curDay = Save.SevenDayCurrent;
            Ui.Label(body, $"【七日聚义签到】第 {curDay}/7 天 · 天天上线领神兵、代笔与大把铜钱", 27, Pal.Ink,
                new Vector2(0, 158), new Vector2(860, 42)).fontStyle = FontStyle.Bold;

            const float rowH = 128f;
            float totalH = SevenDayRules.Logins.Length * rowH + 24f;
            var content = Ui.Scroll(body, new Vector2(868, 844), new Vector2(0, -300), totalH, "sevenScroll");

            string[] dayIcons = { "wp_fan", "ui_chest", "it_tianshu", "shovel", "it_menghan", "ui_bolt", "ui_crown1" };
            for (int i = 0; i < SevenDayRules.Logins.Length; i++)
            {
                int idx = i;
                var def = SevenDayRules.Logins[i];
                bool taken = Save.SevenLoginClaimed(i);
                bool can = Save.SevenLoginCanClaim(i);
                bool locked = (i + 1) > curDay;
                var row = Ui.Framed(content, new Vector2(844, 114), Ui.Top(content, 0, 12f + i * rowH + 57f),
                    taken ? Pal.Hex("DDD2BC") : can ? Pal.Hex("FFF3CE") : Pal.Hex("EFE4CC"),
                    can ? Pal.Hex("C88628") : Edge, can ? 5f : 3f, "login_" + i);
                var t = row.transform;
                var dayBadge = Ui.Framed(t, new Vector2(96, 76), new Vector2(-354, 0), locked ? Pal.Hex("6D6457") : Pal.Hex("B83227"), Edge, 3f, "dTag");
                Ui.Label(dayBadge.transform, $"第{def.Day}天", 28, Pal.Paper, Vector2.zero, new Vector2(92, 72), TextAnchor.MiddleCenter, Fonts.Brush);
                // 补齐实感道具图标圆章（告别纯文字签到表）
                var medal = Ui.Medal(t, 82f, new Vector2(-248, 0), "rewardMedal");
                var ico = Ui.Icon(medal.transform, i < dayIcons.Length ? dayIcons[i] : "coin", 52f, Vector2.zero, "rewardIcon");
                if (taken) ico.color = new Color(0.75f, 0.72f, 0.68f, 0.75f);
                Ui.Label(t, def.Title, 30, Pal.Ink, new Vector2(-42, 22), new Vector2(310, 42), TextAnchor.MiddleLeft, Fonts.Brush);
                var sub = Ui.Label(t, def.Sub, 23, Pal.InkSoft, new Vector2(-42, -22), new Vector2(310, 36), TextAnchor.MiddleLeft);
                sub.resizeTextForBestFit = true;
                sub.resizeTextMinSize = 18;
                sub.resizeTextMaxSize = 23;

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
            LiveGiftKind.TavernTicket => $"十连聚义券×{g.Count}",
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
                ? $"★ 看视频 2.5 倍领 ×{totalAd} 铜钱 + 萧让代笔×1 + 好汉残卷×3！"
                : $"★ 看视频 2.5 倍领 ×{totalAd} 铜钱 + 好汉残卷×3（满 4 小时再赠代笔）！";
            Ui.Label(bt, boostHint, 24, Pal.RedDeep, new Vector2(0, -88), new Vector2(710, 62)).fontStyle = FontStyle.Bold;

            if (totalBase > 0)
            {
                var adBtn = Ui.CartoonBtn(card, bonusPen ? $"2.5倍领 {totalAd} + 代笔残卷" : $"2.5倍领 {totalAd} + 好汉残卷×3", new Vector2(680, 130), new Vector2(0, -162), Ui.BtnRed, () =>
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
                    }), 38, "ui_video");
                Ui.AddSheen(adBtn.Find("body") as RectTransform, 3.2f, 0.36f);
                Breathe(adBtn);

                var plainHit = Ui.Box(card, new Vector2(540, 64), new Vector2(0, -292), Color.clear, null, "plainClaimHit");
                plainHit.raycastTarget = true;
                var plainLbl = Ui.Label(plainHit.transform, $"仅领基础 {totalBase} 铜钱（放弃 2.5 倍与残卷）", 26, Pal.InkSoft.A(0.78f), Vector2.zero, new Vector2(530, 52));
                plainLbl.fontStyle = FontStyle.Bold;
                Ui.Tap(plainHit, () =>
                {
                    string got = Save.ClaimOffline(false, hasSalary);
                    if (!string.IsNullOrEmpty(got))
                    {
                        Sfx.Play(Snd.Rain);
                        Toast("领到粮饷：" + got);
                    }
                    Destroy(layer.gameObject);
                    Refresh();
                });
            }
            else
            {
                Ui.CartoonBtn(card, "去闯关提产率", new Vector2(420, 106), new Vector2(0, -210), Ui.BtnYellow, () => Destroy(layer.gameObject), 42, null, Edge);
            }

            Ui.Label(card, "看视频领粮饷同步计入「聚义宝箱」1/3/6/10 进度！", 23, Pal.InkSoft, new Vector2(0, -402), new Vector2(780, 36));
            var subHit = Ui.Box(card, new Vector2(560, 48), new Vector2(0, -456), Color.clear, null, "subRemindHit");
            subHit.raycastTarget = true;
            Ui.Label(subHit.transform, "开启满仓提醒（微信通知 / 添加我的小程序） >", 24, Pal.Hex("235D96"), Vector2.zero, new Vector2(550, 42)).fontStyle = FontStyle.Bold;
            Ui.Tap(subHit, () =>
            {
                var tmpls = LiveConfig.SubscribeTmplIds;
                if (tmpls != null && tmpls.Length > 0)
                {
                    WxSession.RequestSubscribe(tmpls, ok =>
                        Toast(ok ? "已开启粮饷满仓与复访提醒！" : "可点右上角「…」添加到我的小程序，回访领复访礼！"));
                }
                else
                {
                    Toast("点微信右上角「…」→「添加到我的小程序」，下拉进入每日领 +100 铜钱 + 5 体力！");
                }
            });
            Tween.Pop(card, 0.25f);
        }

        // ───────────── v1.3.2 好友裂变「梁山义兄驰援」零摩擦落地卡 ─────────────

        public void ShowFriendLandingCard(bool isNewWelcome, string rewardSummary, HeroId assistHero, int assistStar, string inviterNick)
        {
            var old = _root.Find("friendLanding");
            if (old != null) Destroy(old.gameObject);

            var def = HeroDef.Get(assistHero);
            string fromName = string.IsNullOrEmpty(inviterNick) ? "梁山好友" : inviterNick;
            int st = SocialAssistRules.ClampAssistStar(assistStar);

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.76f), true, "friendLanding");
            var card = Ui.WoodPanel(Ui.Fit(layer, 1180), new Vector2(860, 960), new Vector2(0, -10), Pal.Hex("B83227"), Pal.Hex("F4E7C8"));
            Ui.Title(card, isNewWelcome ? "梁山结义迎新礼" : "义兄跨山驰援", new Vector2(0, 466), 76);
            Ui.CloseX(card, new Vector2(-422, 466), () => { Destroy(layer.gameObject); Refresh(); });

            Ui.Label(card, $"「{fromName}」派麾下大将前来助阵！", 30, Pal.InkSoft, new Vector2(0, 344), new Vector2(760, 44)).fontStyle = FontStyle.Bold;

            var heroBox = Ui.Framed(card, new Vector2(740, 286), new Vector2(0, 148), Pal.Hex("FFF4D6"), Pal.Hex("D9822B"), 5f, "assistHeroBox");
            var ht = heroBox.transform;
            var seal = Ui.Framed(ht, new Vector2(168, 168), new Vector2(-246, 0), Pal.Hex("B83227"), Pal.GoldBright, 6f, "heroCharSeal");
            Ui.Label(seal.transform, def.Name.Substring(0, 1), 110, Pal.GoldBright, new Vector2(0, 4), new Vector2(158, 158), TextAnchor.MiddleCenter, Fonts.Brush);

            Ui.Label(ht, $"{def.Nick} · {def.Name}", 46, Pal.Ink, new Vector2(106, 76), new Vector2(468, 56), TextAnchor.MiddleLeft, Fonts.Brush);
            var stLbl = Ui.Label(ht, $"{MetaGrowth.StarGlyphs(st)}  {st}★ 助战义兄（不占亲兵）", 23, Pal.RedDeep, new Vector2(106, 16), new Vector2(468, 36), TextAnchor.MiddleLeft);
            stLbl.fontStyle = FontStyle.Bold;
            stLbl.resizeTextForBestFit = true;
            stLbl.resizeTextMinSize = 18;
            stLbl.resizeTextMaxSize = 23;
            var perk = Ui.Label(ht, "下局开场直接进卡池，山寨空降 2 级金将首字 + 12 炊饼！", 24, Pal.InkSoft, new Vector2(106, -54), new Vector2(468, 68), TextAnchor.UpperLeft);
            perk.lineSpacing = 1.14f;

            var giftBox = Ui.Framed(card, new Vector2(740, 126), new Vector2(0, -84), Pal.Hex("EFE3C6"), Edge, 3.5f, "giftStrip");
            Ui.Label(giftBox.transform, isNewWelcome ? "迎新厚礼已入囊中" : "仗义相助回礼已入囊中", 24, Pal.Hex("8A530B"), new Vector2(0, 32), new Vector2(700, 34)).fontStyle = FontStyle.Bold;
            Ui.Label(giftBox.transform, rewardSummary, 28, Pal.Ink, new Vector2(0, -18), new Vector2(700, 44)).fontStyle = FontStyle.Bold;

            var fightBtn = Ui.CartoonBtn(card, $"带 {st}星{def.Name} 立即出征", new Vector2(580, 118), new Vector2(0, -252), Ui.BtnRed, () =>
            {
                Destroy(layer.gameObject);
                Refresh();
                Fight();
            }, 44);
            Breathe(fightBtn);

            var laterHit = Ui.Box(card, new Vector2(360, 58), new Vector2(0, -356), Color.clear, null, "laterHit");
            laterHit.raycastTarget = true;
            Ui.Label(laterHit.transform, "先回山寨看看", 28, Pal.InkSoft, Vector2.zero, new Vector2(340, 48)).fontStyle = FontStyle.Bold;
            Ui.Tap(laterHit, () => { Destroy(layer.gameObject); Refresh(); });

            Tween.Pop(card, 0.25f);
        }
    }
}
