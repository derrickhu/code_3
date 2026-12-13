using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>主界面的剧情页：水浒讲堂「百二十回立体章回」（72 回主线 + 36 折好汉列传 + 12 幕水泊名役）和聚义厅点将。</summary>
    public sealed partial class HomeScreen
    {
        int _chronicleTab;

        // ─────────────────────────── 水浒讲堂（72 回主线章回 + 书场考校） ───────────────────────────

        public void ShowChapters()
        {
            var layer = Panel("水浒讲堂", out var card, new Vector2(1000, 1700));
            var holder = Ui.Rect(card, "storyBody");
            void BuildList()
            {
                for (int i = holder.childCount - 1; i >= 0; i--) Destroy(holder.GetChild(i).gameObject);
                int done = Mathf.Min(Save.D.unlocked, ChapterDef.StoryCount);
                int pending = Save.LoreQuizPending;
                int mastered = Save.LoreAnsweredCount;
                string scholar = ShuihuLore.ScholarTitle(mastered);

                var sumLabel = Ui.Label(holder,
                    $"主线平定 {done}/{ChapterDef.StoryCount}回　书场：{scholar}（{mastered}/{ChapterDef.StoryCount}卷）",
                    27, Pal.InkSoft, new Vector2(pending > 0 ? -115 : 0, 725), new Vector2(pending > 0 ? 670 : 900, 48));
                sumLabel.fontStyle = FontStyle.Bold;
                sumLabel.resizeTextForBestFit = true;
                sumLabel.resizeTextMinSize = 20;
                sumLabel.resizeTextMaxSize = 27;
                if (pending > 0)
                {
                    int target = Save.FirstPendingLoreChapter();
                    Ui.CartoonBtn(holder, $"考校 +{pending * ShuihuLore.QuizRewardCoins}", new Vector2(216, 62), new Vector2(345, 725), Ui.BtnYellow, () =>
                    {
                        JoinPanel.ShowLoreModal(_root, target, () => { Refresh(); BuildList(); });
                    }, 28, "coin", Edge);
                }

                const float rowH = 150f, actH = 80f;
                var rows = new List<(string act, int index)>();
                string last = null;
                for (int i = 0; i < ChapterDef.StoryCount; i++)
                {
                    var ch = ChapterDef.All[i];
                    if (ch.Act != last) { rows.Add((ch.Act, -1)); last = ch.Act; }
                    rows.Add((null, i));
                }
                rows.Add(("终章之后", -1));
                rows.Add((null, ChapterDef.StoryCount));

                float h = 20;
                foreach (var r in rows) h += r.index < 0 ? actH : rowH;
                var content = Ui.Scroll(holder, new Vector2(940, 1360), new Vector2(0, -45), h + 20, "chapters");
                float y = 20;
                RectTransform focus = null;
                foreach (var r in rows)
                {
                    if (r.index < 0)
                    {
                        var p = Ui.Top(content, 0, y + actH * 0.5f);
                        Ui.Box(content, new Vector2(880, 4), p + new Vector2(0, -2), Pal.Hex("8C6B4E").A(0.6f), null, "rule").pixelsPerUnitMultiplier = 1f;
                        var plate = Ui.Framed(content, new Vector2(300, 60), p, Pal.Hex("7A2E22"), Edge, 4f, "framedAct");
                        Ui.Label(plate.transform, r.act, 36, Pal.Paper, new Vector2(0, 2), new Vector2(300, 60), TextAnchor.MiddleCenter, Fonts.Brush);
                        y += actH;
                        continue;
                    }
                    var row = ChapterRow(layer, content, r.index, Ui.Top(content, 0, y + rowH * 0.5f), BuildList);
                    if (r.index == Mathf.Min(Save.D.unlocked, ChapterDef.StoryCount)) focus = row;
                    y += rowH;
                }
                if (focus)
                {
                    float view = ((RectTransform)content.parent).sizeDelta.y;
                    float from = content.sizeDelta.y * 0.5f - focus.anchoredPosition.y;
                    Ui.ScrollTo(content, from - view * 0.4f);
                }
            }
            BuildList();
        }

        // ─────────────────────────── 列传名役（水浒绣像折子戏 + 破阵开锋夺神兵） ───────────────────────────

        /// <summary>tab: 0=好汉列传, 1=水泊名役, -1=优先打开有新解锁未通的一栏。focusIndex: 定位到指定好汉列传组(0..11)或名役幕(0..11)。</summary>
        public void ShowChronicles(int tab = -1, int focusIndex = -1)
        {
            bool bioNew = Save.FirstOpenUnreadBio() >= 0;
            bool camNew = Save.FirstOpenUnreadCampaign() >= 0;
            if (tab >= 0) _chronicleTab = Mathf.Clamp(tab, 0, 1);
            else if (camNew && !bioNew) _chronicleTab = 1;
            else if (bioNew && !camNew) _chronicleTab = 0;

            var layer = Panel("列传名役", out var card, new Vector2(1000, 1700), () => ArtPack.Keep(Art.BattlePacks()));
            var holder = Ui.Rect(card, "chronicleBody");
            int pendingFocus = focusIndex;

            void BuildBody()
            {
                for (int i = holder.childCount - 1; i >= 0; i--) Destroy(holder.GetChild(i).gameObject);
                bool hasBioNew = Save.FirstOpenUnreadBio() >= 0;
                bool hasCamNew = Save.FirstOpenUnreadCampaign() >= 0;

                string headSummary = _chronicleTab == 0
                    ? $"水浒折子戏 · 未通折免体力　已钤星宿金印 {Save.BioFullHeroCount}/{ChapterDef.BioHeroes.Length} 尊"
                    : $"十二名仗 · 破阵开锋夺镇场神兵　已破阵 {Save.CampaignClearedCount}/{ChapterDef.Campaigns.Length} 幕";
                var sumL = Ui.Label(holder, headSummary, 26, Pal.RedDeep, new Vector2(0, 730), new Vector2(910, 44));
                sumL.fontStyle = FontStyle.Bold;
                sumL.resizeTextForBestFit = true;
                sumL.resizeTextMinSize = 20;
                sumL.resizeTextMaxSize = 26;

                string[] tabNames =
                {
                    $"好汉列传　{Save.BioClearedCount}/{ChapterDef.Bios.Length}",
                    $"水泊名役　{Save.CampaignClearedCount}/{ChapterDef.Campaigns.Length}",
                };
                bool[] tabDots = { hasBioNew, hasCamNew };
                for (int t = 0; t < 2; t++)
                {
                    int ti = t;
                    bool on = _chronicleTab == ti;
                    var tabFace = Ui.Framed(holder, new Vector2(442, 74), new Vector2(-228 + ti * 456, 656),
                        on ? Pal.Hex("C0392B") : Pal.Hex("EADBC0"), on ? Pal.Hex("FFE39A") : Edge, on ? 5.5f : 4f, "chronTab_" + ti);
                    var tl = Ui.Label(tabFace.transform, tabNames[ti], 36, on ? Pal.Paper : Pal.Ink, new Vector2(0, 2), new Vector2(416, 60), TextAnchor.MiddleCenter, Fonts.Brush);
                    tl.resizeTextForBestFit = true;
                    tl.resizeTextMinSize = 24;
                    tl.resizeTextMaxSize = 36;
                    if (tabDots[ti])
                    {
                        var dot = Ui.Box(tabFace.transform, new Vector2(28, 28), new Vector2(202f, 24f), Pal.Hex("E8392B"), Art.Circle, "tabDot");
                        dot.type = Image.Type.Simple;
                    }
                    Ui.Tap(tabFace, () =>
                    {
                        if (_chronicleTab == ti) return;
                        Sfx.Play(Snd.Tap, 0.7f);
                        _chronicleTab = ti;
                        pendingFocus = -1;
                        BuildBody();
                    });
                }

                int f = pendingFocus;
                pendingFocus = -1;
                if (_chronicleTab == 0) BuildBioTab(layer, holder, f);
                else BuildCampaignTab(layer, holder, f);
            }
            BuildBody();
        }

        void BuildBioTab(RectTransform layer, RectTransform holder, int focusGroup)
        {
            const float blockH = 268f;
            int groups = ChapterDef.BioHeroes.Length;
            float totalH = groups * blockH + 30f;
            var content = Ui.Scroll(holder, new Vector2(940, 1280), new Vector2(0, -85), totalH, "bios");
            float y = 16f;
            RectTransform focusRow = null;
            string[] heroShorts = { "花和尚鲁智深传", "豹子头林冲传", "行者武松传", "青面兽杨志传", "呼保义宋江传", "小李广花荣传", "黑旋风李逵传", "浪里白条张顺传", "入云龙公孙胜传", "一丈青扈三娘传", "玉麒麟卢俊义传", "浪子燕青传" };

            for (int g = 0; g < groups; g++)
            {
                var ep = ChapterDef.BioHeroes[g];
                var hd = HeroDef.Get(ep.Hero);
                bool heroJoined = Save.Joined((int)ep.Hero);
                int clearedActs = Save.HeroBioTiers(ep.Hero);
                bool full = clearedActs >= 3;
                bool hasOpenNow = false;
                for (int a = 0; a < 3; a++)
                    if (Save.BioOpen(g * 3 + a) && !Save.BioCleared(g * 3 + a)) { hasOpenNow = true; break; }

                var pos = Ui.Top(content, 0, y + (blockH - 14f) * 0.5f);
                var box = Ui.Framed(content, new Vector2(908, blockH - 14f), pos,
                    heroJoined ? Pal.Hex("F3E6C6") : Pal.Hex("BEB6AA"),
                    full ? Pal.Hex("C8962E") : hasOpenNow ? Pal.Hex("C0392B") : Edge,
                    full || hasOpenNow ? 5.5f : 4f, "bioHero_" + g);
                var bt = box.transform;
                if (g == focusGroup || (focusGroup < 0 && focusRow == null && hasOpenNow))
                    focusRow = (RectTransform)bt.parent;

                if (heroJoined)
                {
                    var pFrame = Ui.Framed(bt, new Vector2(100, 102), new Vector2(-382, 60), Pal.Hex("EFE0BE"), full ? Pal.Hex("C8962E") : Edge, 3.5f, "portraitBox");
                    JoinPanel.Portrait(pFrame.transform, ep.Hero, new Vector2(0, -2), new Vector2(92, 94));
                    if (full)
                    {
                        var stamp = Ui.Box(pFrame.transform, new Vector2(34, 34), new Vector2(38, -36), Pal.Hex("B83227"), Art.Circle, "starStamp");
                        stamp.type = Image.Type.Simple;
                        Ui.Label(stamp.transform, "印", 20, Pal.GoldBright, Vector2.zero, new Vector2(34, 34), TextAnchor.MiddleCenter, Fonts.Brush);
                    }
                }
                else
                {
                    var seal = Ui.Framed(bt, new Vector2(96, 96), new Vector2(-382, 60), Pal.Hex("6E665C"), Edge, 3.5f, "seal");
                    Ui.Label(seal.transform, "？", 54, Pal.Paper.A(0.75f), new Vector2(0, 2), new Vector2(96, 96), TextAnchor.MiddleCenter, Fonts.Brush);
                }

                Ui.Label(bt, heroShorts[g], 38, heroJoined ? Pal.Ink : Pal.InkSoft, new Vector2(-130, 82), new Vector2(360, 50), TextAnchor.MiddleLeft, Fonts.Brush);

                int joinCh = ChapterDef.JoinChapter(ep.Hero);
                if (full)
                    Ui.Tag(bt, $"{hd.Star}金印 · 已钤", Pal.Hex("B83227"), new Vector2(276, 82), 288, 22);
                else if (heroJoined)
                    Ui.Tag(bt, $"{hd.Star} · 已演 {clearedActs}/3 折", clearedActs > 0 ? Pal.Hex("C8871E") : Pal.Willow, new Vector2(276, 82), 288, 22);
                else
                    Ui.Tag(bt, $"{hd.Star} · 第{joinCh + 1}回入伙", Pal.Hex("6E665C"), new Vector2(276, 82), 288, 22);

                string sub = heroJoined
                    ? "「" + ep.ShortPoem + "」"
                    : $"平定主线第{BattleView.ToCn(joinCh + 1)}回「{ChapterDef.All[Mathf.Max(0, joinCh)].Name}」请{hd.Name}上山后开演";
                var subL = Ui.Label(bt, sub, 22, heroJoined ? Pal.Hex("6E2B1E") : Pal.InkSoft, new Vector2(46, 30), new Vector2(744, 38), TextAnchor.MiddleLeft);
                subL.resizeTextForBestFit = true;
                subL.resizeTextMinSize = 17;
                subL.resizeTextMaxSize = 22;

                for (int a = 0; a < 3; a++)
                {
                    int bioIdx = g * 3 + a;
                    var ch = ChapterDef.Bios[bioIdx];
                    bool open = Save.BioOpen(bioIdx);
                    bool done = Save.BioCleared(bioIdx);
                    bool storyOk = Save.BioStoryReached(bioIdx);
                    float ax = -292f + a * 292f;
                    Color ac = !open && !done ? Pal.Hex("9E968B") : done ? Pal.Hex("D6EAD0") : Pal.Hex("FFE9A8");
                    Color ar = !open && !done ? Edge : done ? Pal.Willow : Pal.Hex("C0392B");
                    var actCard = Ui.Framed(bt, new Vector2(276, 102), new Vector2(ax, -58), ac, ar, open && !done ? 5f : 3.5f, "act_" + a);
                    var at = actCard.transform;
                    Ui.Label(at, $"第{BattleView.ToCn(a + 1)}折　{ch.Name}", 27, (open || done) ? Pal.Ink : Pal.InkSoft, new Vector2(0, 20), new Vector2(258, 40), TextAnchor.MiddleCenter, Fonts.Brush);
                    string tag = done
                        ? (a == 2 ? "金印圆满 · 定场诗" : "已演 · 折子钤印")
                        : open
                            ? (a == 2 ? "免体力 · 钤星宿印" : $"免体力 · 赏{Save.BioFirstRewardCoins}钱")
                            : !heroJoined
                                ? "待好汉入伙"
                                : !storyOk
                                    ? $"通「{ChapterDef.All[ch.UnlockStoryIndex].Name}」开"
                                    : "先演上一折";
                    var tl = Ui.Label(at, tag, 20, done ? Pal.Willow : open ? Pal.RedDeep : Pal.InkSoft, new Vector2(0, -22), new Vector2(262, 30));
                    tl.fontStyle = FontStyle.Bold;
                    tl.resizeTextForBestFit = true;
                    tl.resizeTextMinSize = 15;
                    tl.resizeTextMaxSize = 20;
                    Ui.Tap(actCard, () =>
                    {
                        if (!open && !done)
                        {
                            if (!heroJoined)
                                Nope($"先在主线赢下「{ChapterDef.All[Mathf.Max(0, joinCh)].Name}」请{hd.Name}入伙");
                            else if (!storyOk)
                                Nope($"平定主线第{BattleView.ToCn(ch.UnlockStoryIndex + 1)}回「{ChapterDef.All[ch.UnlockStoryIndex].Name}」后开演此折");
                            else
                                Nope("先演完上一折列传");
                            return;
                        }
                        Destroy(layer.gameObject);
                        ArtPack.Keep(Art.BattlePacks());
                        Fight(ChapterDef.BioSlotBase + bioIdx);
                    });
                }
                y += blockH;
            }
            if (focusRow)
            {
                float view = ((RectTransform)content.parent).sizeDelta.y;
                float from = content.sizeDelta.y * 0.5f - focusRow.anchoredPosition.y;
                Ui.ScrollTo(content, from - view * 0.35f);
            }
        }

        void BuildCampaignTab(RectTransform layer, RectTransform holder, int focusCam)
        {
            const float rowH = 194f;
            int n = ChapterDef.Campaigns.Length;
            var content = Ui.Scroll(holder, new Vector2(940, 1280), new Vector2(0, -85), n * rowH + 28f, "campaigns");
            float y = 16f;
            RectTransform focusRow = null;
            for (int i = 0; i < n; i++)
            {
                int camIdx = i;
                var ch = ChapterDef.Campaigns[i];
                var meta = ChapterDef.CampaignMetas[i];
                var wpHero = HeroDef.Get(meta.RewardWeaponHero);
                bool open = Save.CampaignOpen(i);
                bool done = Save.CampaignCleared(i);
                var gCol = Ui.GradeColor(wpHero.WGrade);
                string gradeName = Weapons.Grades[Mathf.Clamp(wpHero.WGrade, 0, 3)];

                var pos = Ui.Top(content, 0, y + (rowH - 14f) * 0.5f);
                var face = Ui.Framed(content, new Vector2(908, rowH - 14f), pos,
                    !open ? Pal.Hex("A8A096") : done ? Pal.Hex("EFE3C5") : Pal.Hex("FFE9A8"),
                    !open ? Edge : done ? Pal.Willow : Pal.Hex("C0392B"), open && !done ? 5.5f : 4f, "cam_" + i);
                var t = face.transform;
                if (i == focusCam || (focusCam < 0 && focusRow == null && open && !done))
                    focusRow = (RectTransform)t.parent;

                // 左侧：镇场神兵展台（品阶彩带 + 武器图标 + 兵器名）
                var wpBox = Ui.Framed(t, new Vector2(136, 152), new Vector2(-368, 0),
                    open ? Pal.Hex("F6EEDA") : Pal.Hex("8A8176"), open ? gCol : Edge, 4f, "wpBox");
                var wt = wpBox.transform;
                Ui.Box(wt, new Vector2(130, 26), new Vector2(0, 60), gCol.A(open ? 1f : 0.55f), null, "gradeBand").pixelsPerUnitMultiplier = 1f;
                Ui.Label(wt, gradeName, 20, Pal.Paper, new Vector2(0, 60), new Vector2(126, 26)).fontStyle = FontStyle.Bold;
                if (open) Ui.Box(wt, new Vector2(82, 82), new Vector2(0, 6), gCol.A(0.22f), Art.Circle, "halo").type = Image.Type.Simple;
                var wIcon = Ui.Icon(wt, Weapons.Icon(wpHero.WKind), 80, new Vector2(0, 6));
                if (!open) wIcon.color = new Color(0.22f, 0.19f, 0.16f, 0.65f);
                var wName = Ui.Label(wt, wpHero.Weapon, wpHero.Weapon.Length > 4 ? 22 : 26, open ? Pal.Ink : Pal.Paper.A(0.85f), new Vector2(0, -52), new Vector2(128, 34), TextAnchor.MiddleCenter, Fonts.Brush);
                wName.resizeTextForBestFit = true;
                wName.resizeTextMinSize = 18;
                wName.resizeTextMaxSize = 26;

                // 中区：仅保留「标题 + 一句话战况 + 一句话镇场神兵绝活」，干净利落绝不折行
                Ui.Label(t, $"{ch.Name}　「{ch.RuleTitle}」", 36, open ? Pal.Ink : Pal.InkSoft, new Vector2(-10, 46), new Vector2(544, 46), TextAnchor.MiddleLeft, Fonts.Brush);
                string ruleLine = open
                    ? ch.ShortRuleDesc
                    : $"平定主线第{BattleView.ToCn(meta.UnlockStoryIndex + 1)}回「{ChapterDef.All[meta.UnlockStoryIndex].Name}」后开启";
                var rl = Ui.Label(t, ruleLine, 21, open ? Pal.Hex("4A3A2C") : Pal.InkSoft, new Vector2(-10, 2), new Vector2(544, 34), TextAnchor.MiddleLeft);
                rl.resizeTextForBestFit = true;
                rl.resizeTextMinSize = 16;
                rl.resizeTextMaxSize = 21;

                string wpBenefit = done
                    ? "已破阵开锋收入武库 · 主线后续可缴获同款升阶"
                    : ChapterDef.CampaignWeaponBrief(i);
                var bl = Ui.Label(t, wpBenefit, 21, done ? Pal.Willow : open ? Pal.RedDeep : Pal.Hex("5A4A3A"), new Vector2(-10, -40), new Vector2(544, 34), TextAnchor.MiddleLeft);
                bl.fontStyle = FontStyle.Bold;
                bl.resizeTextForBestFit = true;
                bl.resizeTextMinSize = 16;
                bl.resizeTextMaxSize = 21;

                // 右侧：破阵夺兵按钮
                var btn = Ui.Framed(t, new Vector2(168, 120), new Vector2(354, 0),
                    !open ? Pal.Hex("7C746B") : done ? Pal.Hex("D6EAD0") : Ui.BtnRed, Edge, 4f, "camGo");
                Ui.Label(btn.transform, !open ? "未开启" : done ? "已开锋" : "破阵夺兵", 30,
                    done ? Pal.Willow : Pal.Paper, new Vector2(0, 18), new Vector2(158, 42), TextAnchor.MiddleCenter, Fonts.Brush);
                string sub = !open ? $"第{meta.UnlockStoryIndex + 1}回开" : done ? "再战演武" : "首通必得";
                var sl = Ui.Label(btn.transform, sub, 20, done ? Pal.InkSoft : Pal.GoldBright, new Vector2(0, -24), new Vector2(158, 30));
                sl.fontStyle = FontStyle.Bold;

                Ui.Tap(face, () =>
                {
                    if (!open)
                    {
                        Nope($"先赢下第{BattleView.ToCn(meta.UnlockStoryIndex + 1)}回「{ChapterDef.All[meta.UnlockStoryIndex].Name}」");
                        return;
                    }
                    Destroy(layer.gameObject);
                    ArtPack.Keep(Art.BattlePacks());
                    Fight(ChapterDef.CampaignSlotBase + camIdx);
                });
                y += rowH;
            }
            if (focusRow)
            {
                float view = ((RectTransform)content.parent).sizeDelta.y;
                float from = content.sizeDelta.y * 0.5f - focusRow.anchoredPosition.y;
                Ui.ScrollTo(content, from - view * 0.35f);
            }
        }

        RectTransform ChapterRow(RectTransform layer, RectTransform content, int i, Vector2 pos, System.Action onChanged)
        {
            bool endless = i >= ChapterDef.StoryCount;
            bool open = endless ? Save.EndlessOpen : i <= Save.D.unlocked;
            bool cleared = !endless && i < Save.D.unlocked;
            bool current = i == Mathf.Min(Save.D.unlocked, ChapterDef.StoryCount);
            bool sel = i == _selected;
            Color bg = !open ? Pal.Hex("A39C92") : current ? Pal.Hex("FFE9A8") : Pal.Hex("F3E6C6");
            Color rim = sel ? Pal.Hex("D9822B") : current ? Pal.Hex("C0392B") : Edge;
            var face = Ui.Framed(content, new Vector2(900, 136), pos, bg, rim, sel || current ? 6f : 4f, "framedChapter");
            var t = face.transform;
            var rt = (RectTransform)t.parent;

            var seal = Ui.Framed(t, new Vector2(104, 104), new Vector2(-385, 0), endless ? Pal.Hex("7A2E22") : open ? Pal.Hex("C0392B") : Pal.Hex("6E665C"), Edge, 4f, "seal");
            var num = endless ? "义" : BattleView.ToCn(i + 1);
            Ui.Label(seal.transform, num, num.Length > 2 ? 34 : num.Length > 1 ? 44 : 60, Pal.Paper, new Vector2(0, 2), new Vector2(104, 104), TextAnchor.MiddleCenter, Fonts.Brush);

            if (endless)
            {
                Ui.Label(t, "聚义厅 · 车轮战", 46, open ? Pal.Ink : Pal.InkSoft, new Vector2(-50, 28), new Vector2(520, 64), TextAnchor.MiddleLeft, Fonts.Brush);
                Ui.Label(t, open ? $"自选五将（每阵轮换天象）　第{BattleView.ToCn(Save.D.endlessRound)}阵　最好 {Save.D.endlessBest} 阵" : $"打通第{Save.EndlessUnlock}回「智取生辰纲」开放：已入伙好汉任你点将",
                    24, Pal.InkSoft, new Vector2(-40, -28), new Vector2(560, 40), TextAnchor.MiddleLeft);
            }
            else
            {
                var ch = ChapterDef.All[i];
                Ui.Label(t, open ? ch.Name : "？？？", 46, open ? Pal.Ink : Pal.InkSoft, new Vector2(-50, 28), new Vector2(520, 64), TextAnchor.MiddleLeft, Fonts.Brush);
                var sub = open ? ch.Hui : "赢下上一回才能翻开";
                var hui = Ui.Label(t, sub, 24, Pal.InkSoft, new Vector2(-40, -28), new Vector2(540, 40), TextAnchor.MiddleLeft);
                hui.resizeTextForBestFit = true;
                hui.resizeTextMinSize = 16;
                hui.resizeTextMaxSize = 24;
                if (ch.Joins.Length > 0)
                {
                    var sb = new System.Text.StringBuilder();
                    for (int k = 0; k < ch.Joins.Length && k < 4; k++)
                    {
                        var d = HeroDef.Get(ch.Joins[k]);
                        sb.Append(Save.Joined(d.Id) ? d.Name : "？").Append(k + 1 < Mathf.Min(4, ch.Joins.Length) ? "·" : "");
                    }
                    float rightX = cleared ? 135f : 215f;
                    var jl = Ui.Label(t, sb.ToString(), 28, cleared ? Pal.Willow : Pal.RedDeep, new Vector2(rightX, 22), new Vector2(260, 44), TextAnchor.MiddleRight, Fonts.Brush);
                    jl.resizeTextForBestFit = true;
                    jl.resizeTextMinSize = 18;
                    jl.resizeTextMaxSize = 28;
                    Ui.Label(t, cleared ? "已入伙" : $"{ch.Joins.Length}人入伙", 22, Pal.InkSoft, new Vector2(cleared ? 165f : 255f, -26), new Vector2(200, 34), TextAnchor.MiddleRight);
                }
                else Ui.Label(t, cleared ? "已平定" : "征战", 26, Pal.InkSoft, new Vector2(cleared ? 165f : 255f, 0), new Vector2(200, 40), TextAnchor.MiddleRight);
            }
            if (cleared)
            {
                bool answered = Save.LoreAnswered(i);
                var loreBtn = Ui.Framed(t, new Vector2(138, 86), new Vector2(362, 0),
                    answered ? Pal.Hex("EFE2C4") : Pal.Hex("F6C531"), answered ? Pal.Hex("8C6B4E") : Edge, 4f, "loreBtn");
                loreBtn.raycastTarget = true;
                Ui.Label(loreBtn.transform, answered ? "讲古" : "小课堂", 28, Edge, new Vector2(0, 14), new Vector2(128, 40), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Label(loreBtn.transform, answered ? "已通晓" : $"+{ShuihuLore.QuizRewardCoins}铜钱", 20,
                    answered ? Pal.Willow : Pal.RedDeep, new Vector2(0, -20), new Vector2(128, 30)).fontStyle = FontStyle.Bold;
                int chIdx = i;
                Ui.Tap(loreBtn, () =>
                {
                    JoinPanel.ShowLoreModal(_root, chIdx, () => { Refresh(); onChanged?.Invoke(); });
                });
            }
            Ui.Tap(face, () =>
            {
                if (!open) { Nope(endless ? $"打通第{Save.EndlessUnlock}回「智取生辰纲」，聚义厅即刻开张" : "先赢下上一回才能解锁"); return; }
                _selected = i;
                Destroy(layer.gameObject);
                RefreshChapter();
                Tween.Punch(_chapterName.transform, 0.15f);
                if (endless) ShowTeam();
            });
            return rt;
        }

        // ─────────────────────────── 主线亲兵点将 ───────────────────────────

        public void ShowGuestPicker()
        {
            if (!Save.GuestOpen) { Nope("先招揽至少 5 名好汉入伙，即可点选亲兵随征主线"); return; }
            var layer = Panel("亲兵点将 · 随征主线", out var card, new Vector2(980, 1520));
            var body = Ui.Rect(card, "guestBody");
            void Fill()
            {
                for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
                int cur = Save.D.guestHero;
                string topLine = cur >= 0 && cur < HeroDef.All.Length
                    ? $"当前亲兵：{HeroDef.Get((HeroId)cur).Nick} {HeroDef.Get((HeroId)cur).Name}（自动编入主线我方卡池，不占克星位）"
                    : "选 1 位已入伙好汉作为亲兵，随你出征主线各回（可随时更换或卸下）";
                var info = Ui.Label(body, topLine, 26, cur >= 0 ? Pal.RedDeep : Pal.InkSoft, new Vector2(0, 626), new Vector2(880, 72));
                info.fontStyle = FontStyle.Bold;
                if (cur >= 0)
                    Ui.CartoonBtn(body, "不带亲兵（用本回原池）", new Vector2(460, 86), new Vector2(0, 526), Ui.BtnDark, () =>
                    {
                        Save.SetGuestHero(-1);
                        Refresh();
                        Toast("已卸下主线亲兵");
                        Fill();
                    }, 34);

                var list = new List<HeroDef>();
                foreach (var d in HeroDef.All) if (Save.Joined(d.Id) && !d.Hidden) list.Add(d);
                list.Sort((a, b) => a.Rank.CompareTo(b.Rank));
                const int cols = 4;
                const float cw = 228f, ch = 270f;
                float scrollH = cur >= 0 ? 1020f : 1120f;
                float scrollY = cur >= 0 ? -70f : -20f;
                var content = Ui.Scroll(body, new Vector2(940, scrollH), new Vector2(0, scrollY), Mathf.Ceil(list.Count / (float)cols) * ch + 20, "guestList");
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i];
                    bool on = (int)d.Id == cur;
                    var pos = Ui.Top(content, -342 + (i % cols) * cw, 10 + (i / cols) * ch + ch * 0.5f);
                    int star = Save.HeroStar(d.Id);
                    int cardTier = on ? 2 : MetaGrowth.HeroCardTier(d.Disha, d.Rank, star, Save.HeroBioFull(d.Id), true);
                    Color tone = on ? Pal.Hex("B8291E") : d.Disha ? Pal.Hex("535D66") : Pal.Hex("9B6A18");
                    Color bg = on ? Pal.Hex("FFF0C4") : (d.Disha ? Pal.Hex("EFE6D2") : Pal.Hex("F8EAC5"));
                    var face = Ui.PrestigeCard(content, new Vector2(216, 258), pos, bg, cardTier, "guest_" + i);
                    var t = face.transform;
                    Ui.Tag(t, d.Rank > 0 ? d.Star : "好汉", tone, new Vector2(0, 101), 108, 19);
                    JoinPanel.Portrait(t, d.Id, new Vector2(0, 18), new Vector2(180, 134));
                    var nm = Ui.Label(t, d.Name, d.Name.Length > 2 ? 34 : 42, Pal.Ink, new Vector2(0, -69), new Vector2(198, 42), TextAnchor.MiddleCenter, Fonts.Brush);
                    Ui.Stroke(nm, Pal.Hex("FFF6E2"), 1.5f);
                    string extra = Save.HeroBioFull(d.Id) ? $"<color=#B5651D>金印·{d.TypeLabel}</color>" : $"<color=#6B5744>{d.TypeLabel}</color>";
                    var sub = Ui.Label(t, $"<color=#9B2418><b>{d.Nick}</b></color> {extra}", 20, Pal.InkSoft, new Vector2(0, -108), new Vector2(204, 30), TextAnchor.MiddleCenter);
                    sub.supportRichText = true;
                    sub.horizontalOverflow = HorizontalWrapMode.Overflow;
                    if (on)
                    {
                        var dot = Ui.Box(t, new Vector2(38, 38), new Vector2(84, 104), Pal.Hex("C0392B"), Art.Circle, "on");
                        dot.type = Image.Type.Simple;
                        Ui.Label(dot.transform, "亲", 21, Pal.Paper, Vector2.zero, new Vector2(38, 38), TextAnchor.MiddleCenter, Fonts.Brush);
                    }
                    int id = (int)d.Id;
                    Ui.Tap(face, () =>
                    {
                        Save.SetGuestHero(on ? -1 : id);
                        Refresh();
                        Toast(on ? "已卸下亲兵" : $"已点选「{d.Name}」作为主线亲兵！");
                        Fill();
                    });
                }
            }
            Fill();
        }

        // ─────────────────────────── 聚义厅点将 ───────────────────────────

        List<HeroId> _team;

        public void ShowTeam()
        {
            if (!Save.EndlessOpen) { Nope($"打通第{Save.EndlessUnlock}回「智取生辰纲」，聚义厅即刻开张"); return; }
            _team ??= Save.Team();
            Sfx.PlayEpic();
            var layer = Panel("聚义厅 · 点将", out var card, new Vector2(960, 1700), Sfx.PlayMenu);
            var body = Ui.Rect(card, "body");
            void Fill()
            {
                for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
                TeamBody(layer, body, Fill);
            }
            Fill();
        }

        void TeamBody(RectTransform layer, RectTransform body, System.Action refill)
        {
            Ui.Label(body, $"第{BattleView.ToCn(Save.D.endlessRound)}阵　最好战绩 {Save.D.endlessBest} 阵　败一阵从头再来", 28, Pal.InkSoft,
                new Vector2(0, 744), new Vector2(900, 40)).fontStyle = FontStyle.Bold;

            // v1.3.7 聚义厅双引擎顶栏：左「炼狱天罡 · 双倍重赏」高难开关，右「双人结义共守 50 波」协作裂变入口
            int roundNow = Save.D.endlessRound;
            bool inferno = Save.D.infernoMode;
            bool highTier = inferno || roundNow >= 11;
            var infBar = Ui.Framed(body, new Vector2(442, 68), new Vector2(-224, 682),
                inferno ? Pal.Hex("6B1912") : Pal.Hex("E9D9B8"),
                inferno ? Pal.Hex("F6C543") : Edge, inferno ? 4f : 3f, "infernoToggleBar");
            string infText = inferno
                ? "★ 炼狱天罡已启 · 2×双倍重赏（点关）"
                : (highTier ? $"★ 天罡段第{roundNow}阵 · 点此启炼狱2×" : "点此开启【炼狱天罡 · 2×双倍重赏】");
            var infLbl = Ui.Label(infBar.transform, infText, 21, inferno ? Pal.Hex("FFE699") : Pal.RedDeep, Vector2.zero, new Vector2(418, 56));
            infLbl.fontStyle = FontStyle.Bold;
            infLbl.resizeTextForBestFit = true; infLbl.resizeTextMinSize = 16; infLbl.resizeTextMaxSize = 21;
            Ui.Tap(infBar, () =>
            {
                bool on = Save.ToggleInfernoMode();
                Sfx.Play(on ? Snd.Hero : Snd.Tap);
                Toast(on ? "炼狱天罡已开启！敌血×1.45双反制，胜场铜钱/残卷×2！" : "已切回常规聚义厅车轮战");
                refill();
            });

            var coopBar = Ui.Framed(body, new Vector2(432, 68), new Vector2(226, 682),
                Pal.Hex("293848"), Pal.Hex("F2B83A"), 4f, "coopEntryBar");
            string coopText = Save.D.coopBestWave > 0
                ? $"★ 结义共守 50 波（最高{Save.D.coopBestWave}波）▶"
                : "★ 双人结义共守 50 波 · 赢十连券 ▶";
            var coopLbl = Ui.Label(coopBar.transform, coopText, 21, Pal.Hex("FFE8A0"), Vector2.zero, new Vector2(408, 56));
            coopLbl.fontStyle = FontStyle.Bold;
            coopLbl.resizeTextForBestFit = true; coopLbl.resizeTextMinSize = 16; coopLbl.resizeTextMaxSize = 21;
            Ui.Tap(coopBar, () =>
            {
                if (_team.Count < ChapterDef.TeamSize) { Nope($"先点满{ChapterDef.TeamSize}位好汉再进共守"); return; }
                int fighters = 0;
                foreach (var id in _team) if (!HeroDef.Get(id).NoAttack) fighters++;
                if (fighters < 3) { Nope("至少带三位能出手的好汉"); return; }
                Save.D.team.Clear();
                foreach (var id in _team) Save.D.team.Add((int)id);
                Save.Write();
                Sfx.Play(Snd.Hero);
                Destroy(layer.gameObject);
                StartSlot(ChapterDef.CoopSlot);
            });

            for (int i = 0; i < ChapterDef.TeamSize; i++)
            {
                var pos = new Vector2(-376 + i * 188, 542);
                bool has = i < _team.Count;
                var d = has ? HeroDef.Get(_team[i]) : null;
                int cardTier = !has ? 0 : MetaGrowth.HeroCardTier(d.Disha, d.Rank, Save.HeroStar(d.Id), Save.HeroBioFull(d.Id), true);
                Color tone = !has ? Pal.Hex("6D6457") : cardTier >= 2 ? Pal.Hex("B8291E") : d.Disha ? Pal.Hex("535D66") : Pal.Hex("9B6A18");
                Color bg = !has ? Pal.Hex("5E5246") : cardTier >= 2 ? Pal.Hex("FFF0C4") : d.Disha ? Pal.Hex("EFE6D2") : Pal.Hex("F8EAC5");
                var face = Ui.PrestigeCard(body, new Vector2(174, 208), pos, bg, cardTier, "framedSlot");
                var t = face.transform;
                if (has)
                {
                    Ui.Tag(t, d.Disha ? "地煞" : "天罡", tone, new Vector2(0, 79), 84, 18);
                    JoinPanel.Portrait(t, d.Id, new Vector2(0, 12), new Vector2(142, 104));
                    var nm = Ui.Label(t, d.Name, d.Name.Length > 2 ? 30 : 36, Pal.Ink, new Vector2(0, -58), new Vector2(164, 38), TextAnchor.MiddleCenter, Fonts.Brush);
                    Ui.Stroke(nm, Pal.Hex("FFF6E2"), 1.5f);
                    var sub = Ui.Label(t, $"<color=#9B2418><b>{d.Nick}</b></color> <color=#6B5744>{d.TypeLabel}</color>", 19, Pal.InkSoft, new Vector2(0, -89), new Vector2(166, 26), TextAnchor.MiddleCenter);
                    sub.supportRichText = true;
                    sub.horizontalOverflow = HorizontalWrapMode.Overflow;
                    var id = d.Id;
                    Ui.Tap(face, () => { _team.Remove(id); refill(); });
                }
                else Ui.Label(t, "空位", 36, Pal.Paper.A(0.6f), Vector2.zero, new Vector2(166, 60), TextAnchor.MiddleCenter, Fonts.Brush);
            }

            var bonds = new List<string>();
            foreach (var b in Bond.All)
            {
                int n = 0;
                foreach (var id in b.Members) if (_team.Contains(id)) n++;
                if (n >= b.Need) bonds.Add($"{b.Name}+{Mathf.RoundToInt(b.Dmg * 100)}%");
            }
            int letters = 0;
            foreach (var id in _team) letters += HeroDef.Get(id).Name.Length;
            var info = Ui.Label(body, (bonds.Count > 0 ? "羁绊：" + string.Join("　", bonds) : "羁绊：无（同场凑齐有渊源的好汉可加伤害）") + $"\n池里共 {letters} 个金字，越少越好凑", 24,
                bonds.Count > 0 ? Pal.Hex("B5651D") : Pal.InkSoft, new Vector2(0, 386), new Vector2(900, 64));
            info.fontStyle = FontStyle.Bold;

            Ui.CartoonBtn(body, "随机五将", new Vector2(270, 78), new Vector2(-310, 304), Ui.BtnBlue, () => { _team = Save.RandomTeam(); refill(); }, 36);
            Ui.CartoonBtn(body, "羁绊推荐", new Vector2(270, 78), new Vector2(0, 304), Ui.BtnOrange, () => { _team = BondTeam(); refill(); }, 36);
            Ui.CartoonBtn(body, "出征", new Vector2(270, 78), new Vector2(310, 304), Ui.BtnRed, () =>
            {
                if (_team.Count < ChapterDef.TeamSize) { Nope($"要点满{ChapterDef.TeamSize}位好汉"); return; }
                int fighters = 0;
                foreach (var id in _team) if (!HeroDef.Get(id).NoAttack) fighters++;
                if (fighters < 3) { Nope("至少带三位能出手的好汉"); return; }
                Save.D.team.Clear();
                foreach (var id in _team) Save.D.team.Add((int)id);
                Save.Write();
                Destroy(layer.gameObject);
                _selected = ChapterDef.StoryCount;
                RefreshChapter();
                Fight();
            }, 40, "ui_bolt");

            var list = new List<HeroDef>();
            foreach (var d in HeroDef.All) if (Save.Joined(d.Id) && !d.Hidden) list.Add(d);
            list.Sort((a, b) => a.Rank.CompareTo(b.Rank));
            const int cols = 4;
            const float cw = 228f, ch = 270f;
            var content = Ui.Scroll(body, new Vector2(940, 1082), new Vector2(0, -292), Mathf.Ceil(list.Count / (float)cols) * ch + 20, "joined");
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                bool on = _team.Contains(d.Id);
                var pos = Ui.Top(content, -342 + (i % cols) * cw, 10 + (i / cols) * ch + ch * 0.5f);
                int cardTier = on ? 2 : MetaGrowth.HeroCardTier(d.Disha, d.Rank, Save.HeroStar(d.Id), Save.HeroBioFull(d.Id), true);
                Color tone = on ? Pal.Hex("B8291E") : d.Disha ? Pal.Hex("535D66") : Pal.Hex("9B6A18");
                Color bg = on ? Pal.Hex("FFF0C4") : (d.Disha ? Pal.Hex("EFE6D2") : Pal.Hex("F8EAC5"));
                var face = Ui.PrestigeCard(content, new Vector2(216, 258), pos, bg, cardTier, "framedPick");
                var t = face.transform;
                Ui.Tag(t, d.Rank > 0 ? d.Star : "好汉", tone, new Vector2(0, 101), 108, 19);
                JoinPanel.Portrait(t, d.Id, new Vector2(0, 18), new Vector2(180, 134));
                var nm = Ui.Label(t, d.Name, d.Name.Length > 2 ? 34 : 42, Pal.Ink, new Vector2(0, -69), new Vector2(198, 42), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Stroke(nm, Pal.Hex("FFF6E2"), 1.5f);
                var sub = Ui.Label(t, $"<color=#9B2418><b>{d.Nick}</b></color> <color=#6B5744>{d.Rank108}·{d.TypeLabel}</color>", 20, Pal.InkSoft, new Vector2(0, -108), new Vector2(204, 30), TextAnchor.MiddleCenter);
                sub.supportRichText = true;
                sub.horizontalOverflow = HorizontalWrapMode.Overflow;
                if (on)
                {
                    var dot = Ui.Box(t, new Vector2(38, 38), new Vector2(84, 104), Pal.Hex("D7362B"), Art.Circle, "on");
                    dot.type = Image.Type.Simple;
                    Ui.Label(dot.transform, "阵", 21, Pal.Paper, Vector2.zero, new Vector2(38, 38), TextAnchor.MiddleCenter, Fonts.Brush);
                }
                var id = d.Id;
                Ui.Tap(face, () =>
                {
                    if (_team.Contains(id)) _team.Remove(id);
                    else if (_team.Count >= ChapterDef.TeamSize) { Nope($"最多点{ChapterDef.TeamSize}将，先点上面的好汉换下"); return; }
                    else _team.Add(id);
                    refill();
                });
            }
        }

        /// <summary>挑一组成员都已入伙的羁绊，凑满后随机补齐；每次点换一组。</summary>
        int _bondPick = -1;

        List<HeroId> BondTeam()
        {
            var ready = new List<Bond>();
            foreach (var b in Bond.All)
            {
                int n = 0;
                foreach (var id in b.Members) if (Save.Joined(id)) n++;
                if (n >= b.Need && b.Need <= ChapterDef.TeamSize) ready.Add(b);
            }
            if (ready.Count == 0) return Save.RandomTeam();
            _bondPick = (_bondPick + 1) % ready.Count;
            var bond = ready[_bondPick];
            var t = new List<HeroId>();
            foreach (var id in bond.Members) if (Save.Joined(id) && t.Count < ChapterDef.TeamSize) t.Add(id);
            Toast("推荐羁绊：" + bond.Name);
            return Save.RandomTeam(t);
        }
    }
}
