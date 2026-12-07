using System;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 精简版「聚义豪礼」（v1.2.0 减法重构：原 5 页签套娃 → 单屏直达！）：
    /// 1. 首屏顶部常驻「今日聚义宝箱（3 / 6 / 10 次视频进度条）」——直接撬动 63% 零广告用户首曝；
    /// 2. 中部极简条：「桌面/我的小程序复访礼」+「好友助力领代笔」；
    /// 3. 下部滚动区：「七日聚义豪礼（D1–D7 登录即领）」。
    /// 同时保留高转化的「山寨离线粮饷（合并昨日俸禄 · 2.5× 激励）」独立浮层。
    /// </summary>
    public sealed partial class HomeScreen
    {
        public void ShowLiveOps(int initialTab = -1)
        {
            _ = initialTab;
            var old = _root.Find("liveops");
            if (old != null) Destroy(old.gameObject);

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.75f), true, "liveops");
            var card = Ui.WoodPanel(Ui.Fit(layer, 1740), new Vector2(940, 1560), new Vector2(0, -16));
            Ui.Title(card, "聚义豪礼", new Vector2(0, 770), 88);
            Ui.CloseX(card, new Vector2(-464, 770), () => { Destroy(layer.gameObject); Refresh(); });

            var body = Ui.Rect(card, "body");

            void Rebuild()
            {
                for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
                BuildUnifiedLiveOpsBody(body, layer, Rebuild);
                Refresh();
            }

            Rebuild();
            Tween.Pop(card, 0.24f);
        }

        void BuildUnifiedLiveOpsBody(RectTransform body, RectTransform layer, Action rebuild)
        {
            // ── 1. 顶部核心：今日视频进度宝箱（3 / 6 / 10 次，零翻页直达！） ──
            int adsToday = Save.TodayAdTotal;
            var adBox = Ui.Framed(body, new Vector2(860, 290), new Vector2(0, 520), Pal.Hex("FFF4D8"), Pal.Hex("D9822B"), 5f, "adChestBox");
            Ui.Label(adBox.transform, $"今日聚义宝箱 · 已看视频 {adsToday}/10 次", 34, Pal.RedDeep,
                new Vector2(0, 108), new Vector2(800, 44), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Label(adBox.transform, "局内铲子、双令齐发、萧让补字、三倍铜钱、离线双倍都自动计次！", 22, Pal.InkSoft,
                new Vector2(0, 68), new Vector2(810, 32));

            for (int i = 0; i < AdMilestoneRules.Tiers.Length; i++)
            {
                int idx = i;
                var tier = AdMilestoneRules.Tiers[i];
                bool taken = Save.AdMilestoneClaimed(i);
                bool can = Save.AdMilestoneCanClaim(i);
                float x = -270f + i * 270f;
                Color bg = taken ? Pal.Hex("DDD2BC") : can ? Pal.Hex("FFE285") : Pal.Hex("F6EEDA");
                Color bd = can ? Pal.Hex("D63B2F") : Edge;
                var cell = Ui.Framed(adBox.transform, new Vector2(246, 152), new Vector2(x, -38), bg, bd, can ? 5f : 3f, "adTier_" + i);
                Ui.Icon(cell.transform, i == 2 ? "ui_crown1" : "ui_chest", 58, new Vector2(-78, 22));
                Ui.Label(cell.transform, $"满 {tier.NeedAds} 次", 30, Pal.Ink, new Vector2(36, 36), new Vector2(146, 40), TextAnchor.MiddleLeft, Fonts.Brush);
                string shortPrize = i == 0 ? "萧让代笔×1 + 150铜钱" : i == 1 ? "好汉兵器匣 + 10体力" : "神兵秘匣 + 代笔 + 300钱";
                var sub = Ui.Label(cell.transform, shortPrize, 20, Pal.InkSoft, new Vector2(0, -14), new Vector2(226, 44));
                sub.resizeTextForBestFit = true;
                sub.resizeTextMinSize = 15;
                sub.resizeTextMaxSize = 20;
                string btnLbl = taken ? "✓ 已领" : can ? "点我领取！" : $"还差 {Mathf.Max(0, tier.NeedAds - adsToday)} 次";
                var st = Ui.Label(cell.transform, btnLbl, 24, taken ? Pal.InkSoft : can ? Pal.RedDeep : Pal.Hex("8C6B4E"),
                    new Vector2(0, -54), new Vector2(220, 34));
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
            var scBtn = Ui.CartoonBtn(body,
                scDone ? "✓ 今日复访礼已领" : scCan ? "领复访礼(+100钱+5体)" : "我的小程序复访礼",
                new Vector2(416, 92), new Vector2(-222, 306),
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
            _ = scBtn;

            bool shareAvail = Save.ShareAssistAvailableToday;
            Ui.CartoonBtn(body,
                shareAvail ? "叫好友助阵(领代笔+60钱)" : "邀好友一起救宋江",
                new Vector2(416, 92), new Vector2(222, 306),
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

            // ── 3. 下部核心：七日聚义签到礼（单列直白、零套娃） ──
            int curDay = Save.SevenDayCurrent;
            Ui.Label(body, $"【七日聚义豪礼】第 {curDay}/7 天 · 天天上线领神兵、代笔与大把铜钱", 27, Pal.Ink,
                new Vector2(0, 224), new Vector2(860, 42)).fontStyle = FontStyle.Bold;

            const float rowH = 128f;
            float totalH = SevenDayRules.Logins.Length * rowH + 24f;
            var content = Ui.Scroll(body, new Vector2(868, 920), new Vector2(0, -264), totalH, "sevenScroll");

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
            _ = layer;
        }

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
