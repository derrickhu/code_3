using System;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 主界面减法收口中心（v1.2.0）：
    /// 1. 「好汉兵库」：合并 好汉谱 + 武器背包/兵器铺 + 亲兵点将，所有局外养成收敛至底栏左翼；
    /// 2. 「演武挑战」：合并 每日一战 + 聚义厅无尽 + 好汉列传/水泊名役，所有副本挑战收敛至底栏右翼。
    /// </summary>
    public sealed partial class HomeScreen
    {
        public void ShowHeroHub()
        {
            var old = _root.Find("hub");
            if (old != null) Destroy(old.gameObject);

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.74f), true, "hub");
            var card = Ui.WoodPanel(Ui.Fit(layer, 1280), new Vector2(900, 1140), new Vector2(0, -16));
            Ui.Title(card, "好汉兵库", new Vector2(0, 558), 86);
            Ui.CloseX(card, new Vector2(-444, 558), () => { Destroy(layer.gameObject); Refresh(); });

            string guestName = Save.D.guestHero >= 0 && Save.D.guestHero < HeroDef.All.Length
                ? HeroDef.Get((HeroId)Save.D.guestHero).Name : "未点选";
            Ui.Label(card, $"已入伙 {Save.JoinedCount}/108 将 · 兵器架 {Save.RackCount}/{Save.D.rackSlots} 格 · 亲兵：{guestName}",
                28, Pal.InkSoft, new Vector2(0, 444), new Vector2(820, 44)).fontStyle = FontStyle.Bold;

            // 卡片 1：武器背包 & 兵器铺
            HubCard(card, new Vector2(0, 240), "兵", "武器背包 · 兵器铺",
                Save.D.weapons.Count > 0
                    ? $"已藏兵器 {Save.D.weapons.Count} 件 · 已挂兵器架 {Save.RackCount}/{Save.D.rackSlots} 格，升阶锻造即刻加战力"
                    : "闯关缴获成名兵器，自动挂上兵器架，凑出好汉立享神兵威能",
                Pal.Hex("FFF3D2"), Pal.Hex("C88A2E"), false, () =>
                {
                    Destroy(layer.gameObject);
                    ShowArmory();
                });

            // 卡片 2：好汉谱（含入伙赏钱红点）
            int codexPend = Save.CodexPending;
            HubCard(card, new Vector2(0, -32), "谱", "梁山好汉谱",
                codexPend > 0
                    ? $"现有{codexPend}位好汉的入伙赏钱可领！点此一键领银并查108将绝技"
                    : $"已结识{Save.JoinedCount}位梁山好汉 · 查阅星宿、绝技、宿命克星与羁绊",
                codexPend > 0 ? Pal.Hex("FFF0C6") : Pal.Hex("F2E6CC"), codexPend > 0 ? Pal.Hex("D63B2F") : Edge, codexPend > 0, () =>
                {
                    Destroy(layer.gameObject);
                    ShowCodex();
                });

            // 卡片 3：亲兵点将
            bool guestNeed = Save.GuestOpen && Save.D.guestHero < 0;
            HubCard(card, new Vector2(0, -304), "将", "亲兵点将",
                Save.GuestOpen
                    ? (Save.D.guestHero >= 0
                        ? $"当前亲兵：【{guestName}】已编入主线卡池，点此随时换将助阵"
                        : "已解锁！挑选 1 位心仪已入伙好汉带入主线卡池，大幅提高凑将胜率")
                    : $"入伙满 5 位好汉开启（当前 {Save.JoinedCount}/5），可自选 1 位好汉随征主线",
                Save.GuestOpen ? (guestNeed ? Pal.Hex("FFF0C6") : Pal.Hex("EFE4CC")) : Pal.Hex("DDD4C2"),
                guestNeed ? Pal.Hex("D63B2F") : Edge, guestNeed, () =>
                {
                    Destroy(layer.gameObject);
                    ShowGuestPicker();
                });

            Ui.Label(card, "提示：主界面点击「随身配装条」亦可一键换亲兵", 24, Pal.InkSoft.A(0.85f), new Vector2(0, -490), new Vector2(800, 40));
            Tween.Pop(card, 0.24f);
        }

        public void ShowChallengeHub()
        {
            var old = _root.Find("hub");
            if (old != null) Destroy(old.gameObject);

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.74f), true, "hub");
            var card = Ui.WoodPanel(Ui.Fit(layer, 1460), new Vector2(900, 1280), new Vector2(0, -16));
            Ui.Title(card, "演武挑战", new Vector2(0, 628), 86);
            Ui.CloseX(card, new Vector2(-444, 628), () => { Destroy(layer.gameObject); Refresh(); });

            var theme = WeeklyThemeDef.Current(LiveConfig.Now);
            var banner = Ui.Framed(card, new Vector2(800, 76), new Vector2(0, 504), Pal.Hex("EFE0BE"), Pal.Hex("B5823A"), 3f, "themeBar");
            Ui.Label(banner.transform, $"本周主题【{theme.Name}】· {theme.Desc}", 24, Pal.RedDeep, Vector2.zero, new Vector2(770, 64)).fontStyle = FontStyle.Bold;

            // 卡片 1：每日一战
            bool dailyDot = Save.DailyOpen && !Save.DailyWonToday;
            HubCard(card, new Vector2(0, 336), "战", "每日一战",
                Save.DailyOpen
                    ? (Save.DailyWonToday
                        ? "今日首胜厚礼已领 · 全服同一阵型，可随时重刷磨练手速"
                        : $"今日首局免体力！首胜立得 铜钱×{Save.DailyCoinsReward} + 必掉一件成名兵器")
                    : $"打通第 {Save.DailyUnlock} 回后开启 · 每日全服同阵、首局免体力必掉神兵",
                Save.DailyOpen ? (dailyDot ? Pal.Hex("FFF0C6") : Pal.Hex("F2E6CC")) : Pal.Hex("DDD4C2"),
                dailyDot ? Pal.Hex("D63B2F") : Edge, dailyDot, () =>
                {
                    Destroy(layer.gameObject);
                    ShowDailyBattle();
                }, 200f);

            // 卡片 2：聚义厅无尽车轮战（自动每 5 阵叠词缀升压，无多余开关）
            bool endlessDot = Save.EndlessOpen && Save.D.endlessBest == 0;
            HubCard(card, new Vector2(0, 114), "义", "聚义厅 · 无尽车轮战",
                Save.EndlessOpen
                    ? $"当前第 {Save.D.endlessRound} 阵 · 最好战绩 {Save.D.endlessBest} 阵 · 自选五将出战，第 6 阵起逐阶升压"
                    : $"打通第 {Save.EndlessUnlock} 回「智取生辰纲」开启 · 自选五将冲阵，验证最强羁绊",
                Save.EndlessOpen ? (endlessDot ? Pal.Hex("FFF0C6") : Pal.Hex("F2E6CC")) : Pal.Hex("DDD4C2"),
                endlessDot ? Pal.Hex("D63B2F") : Edge, endlessDot, () =>
                {
                    Destroy(layer.gameObject);
                    ShowTeam();
                }, 200f);

            // 卡片 3：好汉列传 & 水泊名役
            bool chronDot = Save.FirstOpenUnreadBio() >= 0 || Save.FirstOpenUnreadCampaign() >= 0;
            HubCard(card, new Vector2(0, -108), "传", "好汉列传 · 水泊名役",
                $"列传已通 {Save.BioClearedCount}/{ChapterDef.Bios.Length} 折（免体力领金印） · 名役破阵 {Save.CampaignClearedCount}/{ChapterDef.Campaigns.Length} 幕（必夺神兵）",
                chronDot ? Pal.Hex("FFF0C6") : Pal.Hex("F2E6CC"), chronDot ? Pal.Hex("D63B2F") : Edge, chronDot, () =>
                {
                    Destroy(layer.gameObject);
                    ShowChronicles();
                }, 200f);

            // 卡片 4：回目讲堂 & 水浒小课堂（关卡全开后依然一键直达）
            int lorePend = Save.LoreQuizPending;
            HubCard(card, new Vector2(0, -330), "回", "回目讲堂 · 水浒小课堂",
                lorePend > 0
                    ? $"有{lorePend}卷水浒小课堂免费考校赏钱可领！可总览全部{ChapterDef.StoryCount}回并随时重温"
                    : $"已通{Mathf.Min(Save.D.unlocked, ChapterDef.StoryCount)}/{ChapterDef.StoryCount}回 · 查看全卷回目进度、克星提示与水浒讲古",
                lorePend > 0 ? Pal.Hex("FFF0C6") : Pal.Hex("F2E6CC"), lorePend > 0 ? Pal.Hex("D63B2F") : Edge, lorePend > 0, () =>
                {
                    Destroy(layer.gameObject);
                    ShowChapters();
                }, 200f);

            Ui.Label(card, "提示：主界面底部「排行榜」与顶部「座次牌」均可随时查看省榜与总榜", 24, Pal.InkSoft.A(0.85f), new Vector2(0, -522), new Vector2(820, 40));
            Tween.Pop(card, 0.24f);
        }

        void HubCard(RectTransform parent, Vector2 pos, string glyph, string title, string desc, Color bg, Color border, bool redDot, Action onClick, float cardH = 236f)
        {
            var face = Ui.Framed(parent, new Vector2(800, cardH), pos, bg, border, redDot ? 5f : 4f, "hubCard_" + glyph);
            var t = face.transform;
            float iconSize = cardH < 210f ? 116f : 134f;
            var medal = Ui.Medal(t, iconSize, new Vector2(-300, 0), "icon");
            Ui.Label(medal.transform, glyph, Mathf.RoundToInt(iconSize * 0.5f), Ui.GoldText, new Vector2(0, 2), Vector2.one * iconSize, TextAnchor.MiddleCenter, Fonts.Brush);
            if (redDot)
            {
                var dot = Ui.Box(medal.transform, new Vector2(30, 30), new Vector2(iconSize * 0.35f, iconSize * 0.35f), Pal.Hex("E8392B"), Art.Circle, "dot");
                dot.type = Image.Type.Simple;
            }
            Ui.Label(t, title, cardH < 210f ? 38 : 42, Pal.Ink, new Vector2(68, cardH < 210f ? 42 : 52), new Vector2(540, 52), TextAnchor.MiddleLeft, Fonts.Brush);
            var dLbl = Ui.Label(t, desc, cardH < 210f ? 24 : 25, Pal.InkSoft, new Vector2(68, cardH < 210f ? -26 : -28), new Vector2(540, cardH < 210f ? 88 : 108), TextAnchor.UpperLeft);
            dLbl.lineSpacing = 1.12f;
            Ui.Label(t, "›", 56, Pal.Hex("8C6B4E"), new Vector2(362, 0), new Vector2(48, 80));
            Ui.Tap(face, onClick);
        }

        const string L2ShortcutTipKey = "rescue_l2_shortcut_tip";

        /// <summary>打通第 2 回「拳打镇关西」回山寨时弹出一次轻量复访钩子：引导添加到我的小程序并种下明日领礼锚点。</summary>
        void TryShowL2ShortcutHook()
        {
            if (Save.D.unlocked != 2 || Save.ShortcutClaimedToday) return;
            if (PlayerPrefs.GetInt(L2ShortcutTipKey, 0) != 0) return;
            PlayerPrefs.SetInt(L2ShortcutTipKey, 1);
            PlayerPrefs.Save();

            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.72f), true, "hub");
            var card = Ui.WoodPanel(Ui.Fit(layer, 960), new Vector2(860, 760), Vector2.zero, Pal.Hex("C9402E"), Pal.Hex("F3E6C6"));
            Ui.Title(card, "连捷两回 · 明日厚礼", new Vector2(0, 366), 72);
            Ui.CloseX(card, new Vector2(-422, 366), () => Destroy(layer.gameObject));

            Ui.Icon(card, "ui_hongbao", 148, new Vector2(0, 178));
            Ui.Label(card,
                "点微信右上角「…」→「添加到我的小程序」\n\n明天从微信下拉进入，立领 铜钱×100 + 体力×5，\n还能翻倍领取山寨离线粮饷与七日次日兵器匣！",
                32, Pal.Ink, new Vector2(0, -10), new Vector2(740, 210));
            Ui.CartoonBtn(card, "去领今日聚义豪礼", new Vector2(460, 102), new Vector2(0, -196), Ui.BtnRed, () =>
            {
                Destroy(layer.gameObject);
                ShowLiveOps();
            }, 40);
            var later = Ui.Label(card, "知道了，稍后再加", 28, Pal.InkSoft, new Vector2(0, -304), new Vector2(340, 48));
            later.raycastTarget = true;
            Ui.Tap(later, () => Destroy(layer.gameObject));
            Tween.Pop(card, 0.25f);
        }
    }
}
