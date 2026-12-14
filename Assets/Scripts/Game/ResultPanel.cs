using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>结算：胜利是红旗+光芒+卷轴星+众人起舞+双倍金币；失败是乌云+掉星+被围的宋江，可看广告保星。缴获的兵器不铺在这一页上，领完再单独呈上。</summary>
    public static class ResultPanel
    {
        static readonly Color Edge = Ui.Edge;

        public static int WinCoins(ChapterDef ch) => WinCoins(ch.Index, ch.Round);

        public static int WinCoins(int chapter, int round) => Economy.WinCoins(chapter, round);

        /// <summary>每日一战：当天首胜给大头，之后再赢只给一点。</summary>
        public static int DailyWinCoins => Save.DailyWonToday ? 15 : Save.DailyCoinsReward;

        /// <summary>preview 有值时，结算一定演出这件兵器落下。截图用，正式对局不传。</summary>
        public static void Show(BattleResult r, System.Action onClose, HeroId? preview = null)
        {
            JoinPanel.WantChronicleTab = -1;
            JoinPanel.WantChronicleFocus = -1;
            JoinPanel.WantTavern = false;
            JoinPanel.WantShop = false;
            bool dailyFirst = false;
            bool bioFirst = false;
            bool camFirst = false;
            int coopBonusCoins = 0, coopBonusTickets = 0, coopMilestone = 0;
            bool specialMode = r.Daily || r.Coop || r.BioIndex >= 0 || r.CampaignIndex >= 0;
            int prevUnlocked = Save.D.unlocked;
            int coins;
            if (r.Coop)
            {
                coins = r.Quit ? 0 : Mathf.Max(20, r.Wave * 12);
                if (!r.Quit) Save.RecordCoopResult(r.Wave, out coopBonusCoins, out coopBonusTickets, out coopMilestone);
            }
            else if (r.Daily)
            {
                coins = r.Quit ? 0 : r.Win ? (Save.DailyWonToday ? 15 : 0) : Economy.LoseCoins(r.Wave);
                if (r.Win) dailyFirst = Save.WinDaily();
                if (dailyFirst) r.SureDrop = true;
                if (!r.Quit) Analytics.DailyBattle(r.Win, dailyFirst);
            }
            else if (r.BioIndex >= 0)
            {
                bool wasBioCleared = Save.BioCleared(r.BioIndex);
                coins = r.Quit ? 0 : (r.Win ? (wasBioCleared ? 18 : 0) : (wasBioCleared ? Economy.LoseCoins(r.Wave) : 0));
                if (r.Win) bioFirst = Save.WinBio(r.BioIndex);
            }
            else if (r.CampaignIndex >= 0)
            {
                coins = r.Quit ? 0 : (r.Win ? (Save.CampaignCleared(r.CampaignIndex) ? 24 : 0) : Economy.LoseCoins(r.Wave));
                if (r.Win) camFirst = Save.WinCampaign(r.CampaignIndex);
            }
            else coins = r.Quit ? 0 : (r.Win ? WinCoins(r.Chapter, r.Round) : Economy.LoseCoins(r.Wave));
            if (r.Win && r.Round > 0 && r.Inferno)
                coins = Mathf.RoundToInt(coins * CoopRules.InfernoRewardMul);
            else if (r.Win && r.Round > 0 && r.TiangangTrial)
                coins = Mathf.RoundToInt(coins * EndlessEscalationRules.CoinMultiplier(true));
            // 结算自动累计 14 天替天行道战令经验与周末 20 人冲阵榜积分
            if (!r.Quit)
            {
                int passXp = r.Daily ? (r.Win ? 80 : 20)
                    : r.Round > 0 ? (r.Win ? EndlessEscalationRules.PassXpOnWin(r.TiangangTrial) : 20)
                    : (r.Win ? 45 : 15);
                Save.AddPassXp(passXp, false);
                if (r.Win)
                {
                    int wkDelta = r.Daily ? 120
                        : r.Round > 0 ? EndlessEscalationRules.WeekendScoreOnWin(r.TiangangTrial)
                        : 40;
                    Save.AddWeekendScore(wkDelta, false);
                }
            }
            var rank = r.Quit || specialMode
                ? new Save.RankDelta { OldTier = Save.D.tier, OldStars = Save.D.stars }
                : Save.ApplyResult(r.Win);
            if (!r.Quit && !specialMode) Analytics.RankChange(rank.OldTier, rank.OldStars, Save.D.tier, Save.D.stars, r.Win);
            bool firstStoryClear = r.Win && !specialMode && r.Round == 0 && !Save.LoreAnswered(r.Chapter);
            var joined = new List<HeroId>();
            if (specialMode) joined.Clear();
            else if (r.Round > 0)
            {
                if (r.Win)
                {
                    Save.D.endlessBest = Mathf.Max(Save.D.endlessBest, r.Round);
                    Save.D.endlessRound = r.Round + 1;
                }
                else if (!r.Quit) Save.D.endlessRound = 1;
            }
            else if (r.Win) joined = Save.WinStory(r.Chapter);
            bool newlyClearedStory = r.Win && !specialMode && r.Round == 0 && r.Chapter >= prevUnlocked;
            int newlyOpenedCam = newlyClearedStory ? ChapterDef.CampaignUnlockedByStory(r.Chapter) : -1;
            int newlyOpenedBio = -1;
            foreach (var hid in joined)
            {
                int bg = ChapterDef.BioGroupOf(hid);
                if (bg >= 0) { newlyOpenedBio = bg; break; }
            }
            if (newlyOpenedBio < 0 && newlyClearedStory)
                newlyOpenedBio = Save.BioGroupUnlockedByStory(r.Chapter);
            bool seatNow = joined.Count > 0 && !Save.D.seated && Save.AllSeated;
            if (seatNow) Save.D.seated = true;
            foreach (var id in r.Formed) if (!Save.D.heroes.Contains((int)id)) Save.D.heroes.Add((int)id);
            Save.D.coins += coins;
            if (dailyFirst) coins += Save.DailyCoinsReward;
            if (bioFirst) coins += Save.BioFirstRewardCoins;
            if (camFirst) coins += Save.CampaignFirstRewardCoins;
            bool firstClearL1Welcome = newlyClearedStory && r.Chapter == 0;
            int starterCoinBonus = newlyClearedStory && r.Chapter <= 2 ? 80 + r.Chapter * 20 : 0;
            if (starterCoinBonus > 0)
            {
                Save.D.coins += starterCoinBonus;
                coins += starterCoinBonus;
            }
            if (firstClearL1Welcome)
            {
                r.SureDrop = true;
                Save.D.tavernTickets += MetaGrowth.FirstClearL1Tickets;
            }
            var loot = camFirst
                ? Save.GrantCampaignWeapon(ChapterDef.CampaignMetas[r.CampaignIndex].RewardWeaponHero)
                : (!r.GmDrop && (r.BioIndex >= 0 || r.CampaignIndex >= 0))
                    ? default
                    : Save.RollWeapon(r);
            if (!string.IsNullOrEmpty(loot.Text)) Analytics.WeaponDrop(HeroDef.Get(loot.Hero).Weapon, HeroDef.Get(loot.Hero).WGrade, !loot.IsWeapon);
            bool gotShards = Save.GrantBattleShards(r, out var shardHero, out var shardCount);
            bool showWeapon = loot.IsWeapon;
            HeroId dropped = loot.Hero;
            if (preview is HeroId forced)
            {
                showWeapon = true;
                dropped = forced;
            }
            Save.Write();
            LiveConfig.SubmitRank();

            // 富氛围宋画远山底图（彻底告别 Day-1 灰蓝单色塑料背景）：胜为晨曦暖金、败为暮色墨青
            var layer = Ui.Fill(Ui.Root, r.Win ? Pal.Hex("261910") : Pal.Hex("141C24"), true, "result");
            var bgArt = Ui.Rect(layer, "resultBg");
            Ui.PinBleed(bgArt);
            var bgImg = bgArt.gameObject.AddComponent<Image>();
            bgImg.sprite = Art.Img("home_bg");
            bgImg.raycastTarget = false;
            var bgFit = bgArt.gameObject.AddComponent<AspectRatioFitter>();
            bgFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            bgFit.aspectRatio = Ui.DesignW / Ui.DesignH;
            var veil = Ui.Rect(layer, "resultVeil");
            Ui.PinBleed(veil);
            var veilImg = veil.gameObject.AddComponent<Image>();
            veilImg.color = r.Win ? Pal.Hex("2A1B10").A(0.56f) : Pal.Hex("161F28").A(0.78f);
            veilImg.raycastTarget = false;

            var c = Ui.Rect(Ui.Fit(layer, 1880), "c");
            var topGlow = Ui.Box(c, new Vector2(1400, 900), new Vector2(0, 460),
                r.Win ? Pal.Hex("FFD878").A(0.30f) : Pal.Hex("7C9DB5").A(0.18f), Art.SoftDot, "topGlow");
            topGlow.type = Image.Type.Simple;

            bool claimed = false;
            void Close()
            {
                if (claimed) return;
                claimed = true;
                Object.Destroy(layer.gameObject);
                void Next()
                {
                    if (joined.Count > 0 || firstStoryClear) JoinPanel.Show(joined, r.Chapter, seatNow, onClose, newlyOpenedCam);
                    else onClose?.Invoke();
                }
                if (showWeapon) ShowLoot(HeroDef.Get(dropped), Next);
                else Next();
            }

            if (r.Win) Victory(c, rank);
            else Defeat(c, rank, r.Quit);

            var banner = BuildScroll(c, rank, r.Win, out var stars);

            var tags = new List<(string, Color)>();
            if (firstClearL1Welcome) tags.Add(("首通赠 · 十连聚义券×1", Pal.Hex("B8291E")));
            if (starterCoinBonus > 0) tags.Add(($"新寨军资赏 · +{starterCoinBonus}铜钱", Pal.Hex("8A530B")));
            bool suggestBuyRelic = !r.Win && !r.Quit && !specialMode && r.Chapter >= 3 && Save.OwnedRelicCount == 0 && Save.D.coins >= 100;
            if (suggestBuyRelic) tags.Add(("未配镇寨宝物 · 去商店购永久增益", Pal.Hex("B8291E")));
            else if (newlyClearedStory && r.Chapter == 1 && Save.OwnedRelicCount == 0 && Save.D.coins >= 100)
                tags.Add(("铜钱充足 · 可购首件永久宝物", Pal.Hex("2E6F40")));
            if (r.Inferno && r.Win) tags.Add(("炼狱天罡 · 2×双倍重赏", Pal.Hex("B8291E")));
            else if (r.TiangangTrial && r.Win) tags.Add(("天罡试炼 · 1.5×重赏", Pal.Hex("B83227")));
            if (r.Coop)
            {
                tags.Add(($"结义共守 · 第 {r.Wave} 波", Pal.Hex("294C74")));
                if (coopMilestone > 0)
                    tags.Add(($"首达 {coopMilestone} 波 · +{coopBonusCoins}钱" + (coopBonusTickets > 0 ? $" +{coopBonusTickets}十连券" : ""), Pal.Hex("B8291E")));
            }
            if (dailyFirst) tags.Add(("每日一战 首胜", Pal.Hex("C0392B")));
            else if (r.Daily) tags.Add(("每日一战 不动座次", Pal.Hex("6E5D45")));
            if (bioFirst)
            {
                var bioHero = HeroDef.Get(ChapterDef.BioHeroes[r.BioIndex / 3].Hero);
                int tiers = Save.HeroBioTiers(bioHero.Id);
                tags.Add((tiers >= 3 ? $"钤印圆满 · {bioHero.Star}金印" : $"折子钤印 · {bioHero.Name}传 {tiers}/3", Pal.Hex("B83227")));
            }
            if (camFirst) tags.Add(("破阵开锋 · 夺镇场兵器", Pal.Hex("B5651D")));
            if (showWeapon) tags.Add(("缴获 " + HeroDef.Get(dropped).Weapon, Ui.GradeColor(HeroDef.Get(dropped).WGrade)));
            else if (!string.IsNullOrEmpty(loot.Text)) tags.Add((loot.Text, Pal.Hex("6A4E8E")));
            if (gotShards) tags.Add(($"{HeroDef.Get(shardHero).Name}残卷×{shardCount}", Pal.Hex("B85D19")));
            if (joined.Count > 0) tags.Add(($"{joined.Count} 位好汉入伙", Pal.Hex("C0392B")));
            if (newlyOpenedCam >= 0)
            {
                var cWp = HeroDef.Get(ChapterDef.CampaignMetas[newlyOpenedCam].RewardWeaponHero);
                tags.Add(($"新开名役 · 可夺{cWp.Weapon}", Pal.Hex("B5651D")));
            }
            else if (newlyOpenedBio >= 0)
            {
                var bHero = HeroDef.Get(ChapterDef.BioHeroes[newlyOpenedBio].Hero);
                tags.Add(($"新开 · {bHero.Name}列传", Pal.Hex("2E6F40")));
            }
            foreach (var id in r.NewHeroes) tags.Add(("初次聚义 " + HeroDef.Get(id).Name, Pal.Hex("C8962E")));

            int defeatOpenCam = (!r.Win && !r.Quit && !specialMode) ? Save.FirstOpenUnreadCampaign() : -1;
            int defeatOpenBio = (!r.Win && !r.Quit && !specialMode && defeatOpenCam < 0) ? Save.FirstOpenUnreadBio() : -1;

            // 中央战报主卡（大漆金边宣纸面板：左 Q 版英雄立绘 + 右战况/克星破局/战利品/铜钱/宝箱进度，彻底淘汰简笔画宋与兵）
            var stage = BuildDebriefCard(c, r, tags, coins, defeatOpenCam, defeatOpenBio, out var coinText, out var adProgLbl);

            // 下部清爽 3 层行动区：Row1 核心三倍暴击 CTA / Row2 保星+借义兄并排双核 / Row3 导航收口
            bool showKeep = !r.Win && !r.Quit && (rank.DroppedStar || rank.Demoted);
            bool canBorrowRevenge = !r.Win && !r.Quit && Save.BorrowAssistLeftToday > 0;
            bool canRetry = !r.Win && !r.Quit && !specialMode && Stamina.Current >= Stamina.Cost;
            int retrySlot = r.Round > 0 ? ChapterDef.StoryCount : r.Chapter;
            bool canDirectWinNext = r.Win && !specialMode && joined.Count == 0 && !firstStoryClear && Stamina.Current >= Stamina.Cost
                && (r.Round > 0 || r.Chapter + 1 < ChapterDef.StoryCount);

            float y = -316f;
            if (coins > 0)
            {
                RectTransform dbl = null;
                string shardHeroName = gotShards ? HeroDef.Get(shardHero).Name : "";
                string dblLabel = gotShards && shardCount > 0
                    ? $"三倍钱 + {shardHeroName}残卷×{shardCount * 2}"
                    : "三倍铜钱";
                int dblFont = gotShards && shardCount > 0 ? 38 : 50;
                string adReason = gotShards && shardCount > 0 ? "三倍双卷" : "三倍铜钱";
                dbl = Ui.CartoonBtn(c, dblLabel, new Vector2(820, 120), new Vector2(0, y), Ui.BtnRed, () =>
                    AdStub.Show(adReason, () =>
                    {
                        Save.D.coins += coins * 2;
                        bool canUpAfter = false;
                        if (gotShards && shardCount > 0)
                        {
                            Save.AddHeroShards(shardHero, shardCount, false);
                            canUpAfter = Save.CanUpgradeHeroStar(shardHero) || Save.CanEarlyRecruit(shardHero);
                        }
                        Save.Write();
                        if (coinText)
                        {
                            coinText.text = "×" + coins * 3;
                            Tween.Pop(coinText.transform, 0.3f);
                        }
                        if (adProgLbl) adProgLbl.text = FormatAdChestBar();
                        CoinBurst(c, new Vector2(120, -24), 0f);
                        Sfx.Play(Snd.Rain);
                        string extra = gotShards && shardCount > 0
                            ? $" + {shardHeroName}残卷×{shardCount * 2}" + (canUpAfter ? "（残卷已满可升星！）" : "")
                            : "";
                        Ui.Toast($"超级暴击！共得铜钱 ×{coins * 3}{extra}");
                        if (dbl) dbl.gameObject.SetActive(false);
                        Tween.Run(c, 1.0f, k => { }, Close);
                    }), dblFont, "ui_video");
                AdStub.Badge(dbl, new Vector2(368, 52), adReason);
                Ui.AddSheen(dbl.Find("body") as RectTransform, 3.6f, 0.34f);
                Breathe(dbl);
                y -= 142f;
            }

            // Row 2：保星借兵 + 借义兄复仇/战绩炫耀（有两项时并排展示，彻底消灭 7 排冗长叠压！）
            var myShowcase = Save.PickMyShareShowcaseHero(out int myStar);
            string shareTitle = r.Win
                ? (r.Round > 0
                    ? $"我在梁山聚义厅攻破第{r.Round}阵！派{myStar}星{myShowcase.Name}助阵，点开即借并领十连券！"
                    : SocialAssistRules.BuildShareTitle(myShowcase, myStar, false, r.Wave))
                : SocialAssistRules.BuildShareTitle(myShowcase, myStar, true, r.Wave);

            void DoShareOrBorrow(RectTransform shareBtn)
            {
                WxSession.ShareBorrowHero(canBorrowRevenge ? "result_borrow" : (r.Win ? "result_win" : "result_lose"),
                    myShowcase, myStar, shareTitle,
                    () =>
                    {
                        Sfx.Play(Snd.Rain);
                        if (canBorrowRevenge && Save.BorrowAssistLeftToday > 0)
                        {
                            var borrowed = Save.ActivateBorrowedHero(r.Chapter, "result_defeat_borrow");
                            string extra = Save.ShareAssistAvailableToday ? Save.ClaimShareAssist(false) : null;
                            string heroName = HeroDef.Get(borrowed).Name;
                            Ui.Toast(string.IsNullOrEmpty(extra)
                                ? $"义兄驰援！3★{heroName} 下局携2级金字+12炊饼助阵！"
                                : $"借到 3★{heroName} 下局助阵 + 分享礼：{extra}");
                            if (shareBtn) Ui.SetBtnText(shareBtn, $"已借 3星{heroName}");
                        }
                        else
                        {
                            string got = Save.ClaimShareAssist(false);
                            Ui.Toast(string.IsNullOrEmpty(got) ? $"已派出 {myStar}★{myShowcase.Name} 战报，好友点开即可借阵领十连券！" : "分享好礼：" + got);
                        }
                    },
                    () => Ui.Nope("发给微信好友后再回来即可生效"));
            }

            if (showKeep && !r.Quit)
            {
                RectTransform keep = null;
                keep = Ui.CartoonBtn(c, "保星+复仇借兵", new Vector2(400, 106), new Vector2(-210, y), Ui.BtnOrange, () =>
                    AdStub.Show("保星借兵", () =>
                    {
                        Save.D.tier = rank.OldTier;
                        Save.D.stars = rank.OldStars;
                        Save.D.revengeBuff = true;
                        Save.Write();
                        stars.text = Ui.RankStars(Save.D.tier, Save.D.stars);
                        if (adProgLbl) adProgLbl.text = FormatAdChestBar();
                        Tween.Pop(stars.transform, 0.35f);
                        Sfx.Play(Snd.Merge);
                        Ui.Toast("星星保住！下局开局自带 +30炊饼 + 萧让代笔×1！");
                        if (keep) keep.gameObject.SetActive(false);
                    }), 34, "ui_video");
                AdStub.Badge(keep, new Vector2(168, 46), "保星借兵");

                string rightLbl = canBorrowRevenge
                    ? $"借义兄3星复仇({Save.BorrowAssistLeftToday})"
                    : (Save.ShareAssistAvailableToday ? "好友求助领代笔" : "求助好友救宋江");
                RectTransform borrowBtn = null;
                borrowBtn = Ui.CartoonBtn(c, rightLbl, new Vector2(400, 106), new Vector2(210, y), Ui.BtnBlue,
                    () => DoShareOrBorrow(borrowBtn), 30);
                y -= 130f;
            }
            else if (showKeep)
            {
                RectTransform keep = null;
                keep = Ui.CartoonBtn(c, "保星+复仇借兵", new Vector2(640, 108), new Vector2(0, y), Ui.BtnOrange, () =>
                    AdStub.Show("保星借兵", () =>
                    {
                        Save.D.tier = rank.OldTier;
                        Save.D.stars = rank.OldStars;
                        Save.D.revengeBuff = true;
                        Save.Write();
                        stars.text = Ui.RankStars(Save.D.tier, Save.D.stars);
                        if (adProgLbl) adProgLbl.text = FormatAdChestBar();
                        Tween.Pop(stars.transform, 0.35f);
                        Sfx.Play(Snd.Merge);
                        Ui.Toast("星星保住！下局开局自带 +30炊饼 + 萧让代笔×1！");
                        if (keep) keep.gameObject.SetActive(false);
                    }), 42, "ui_video");
                AdStub.Badge(keep, new Vector2(280, 48), "保星借兵");
                y -= 132f;
            }
            else if (!r.Quit)
            {
                string shareBtnText = canBorrowRevenge
                    ? $"借义兄3星强将复仇（今日剩{Save.BorrowAssistLeftToday}次）"
                    : r.Win
                        ? (Save.ShareAssistAvailableToday ? "派名将炫耀战绩（首享领代笔+钱）" : "派名将炫耀给好友")
                        : (Save.ShareAssistAvailableToday ? "发给好友求助（免费领代笔×1）" : "求助好友一起救宋江");
                RectTransform shareBtn = null;
                shareBtn = Ui.CartoonBtn(c, shareBtnText, new Vector2(820, 92), new Vector2(0, y), canBorrowRevenge ? Ui.BtnOrange : Ui.BtnBlue,
                    () => DoShareOrBorrow(shareBtn), 30);
                y -= 118f;
            }

            // Row 3：清爽导航收口行
            if (defeatOpenCam >= 0 || defeatOpenBio >= 0)
            {
                if (canRetry)
                {
                    Ui.CartoonBtn(c, "回山寨", new Vector2(232, 108), new Vector2(-294, y), Ui.BtnDark, Close, 36);
                    Ui.CartoonBtn(c, "再战一局", new Vector2(272, 112), new Vector2(-24, y), Ui.BtnOrange, () =>
                    {
                        JoinPanel.WantNextChapter = retrySlot;
                        Close();
                    }, 40);
                }
                else
                {
                    Ui.CartoonBtn(c, coins > 0 ? "领钱回寨" : "回山寨", new Vector2(320, 108), new Vector2(-246, y), Ui.BtnDark, Close, 40);
                }
                if (defeatOpenCam >= 0)
                {
                    var camWp = HeroDef.Get(ChapterDef.CampaignMetas[defeatOpenCam].RewardWeaponHero);
                    int targetCam = defeatOpenCam;
                    Ui.CartoonBtn(c, canRetry ? "去夺神兵" : $"去夺「{camWp.Weapon}」", new Vector2(canRetry ? 286 : 460, 112), new Vector2(canRetry ? 267 : 180, y), Ui.BtnRed, () =>
                    {
                        JoinPanel.WantChronicleTab = 1;
                        JoinPanel.WantChronicleFocus = targetCam;
                        Close();
                    }, canRetry ? 38 : (camWp.Weapon.Length > 4 ? 34 : 38));
                }
                else
                {
                    int bioGrp = defeatOpenBio / 3;
                    var bioHero = HeroDef.Get(ChapterDef.BioHeroes[bioGrp].Hero);
                    Ui.CartoonBtn(c, canRetry ? $"看{bioHero.Name}传" : $"赏玩{bioHero.Name}列传", new Vector2(canRetry ? 286 : 460, 112), new Vector2(canRetry ? 267 : 180, y), Ui.BtnRed, () =>
                    {
                        JoinPanel.WantChronicleTab = 0;
                        JoinPanel.WantChronicleFocus = bioGrp;
                        Close();
                    }, 34);
                }
            }
            else if (canDirectWinNext)
            {
                int nextSlot = r.Round > 0 ? ChapterDef.StoryCount : r.Chapter + 1;
                string nextLabel = r.Round > 0
                    ? $"聚义第{BattleView.ToCn(Save.D.endlessRound)}阵"
                    : $"下一回　{ChapterDef.All[r.Chapter + 1].Name}";
                Ui.CartoonBtn(c, "回山寨", new Vector2(270, 112), new Vector2(-275, y), Ui.BtnDark, Close, 42);
                var goNext = Ui.CartoonBtn(c, nextLabel, new Vector2(520, 116), new Vector2(150, y), Ui.BtnRed, () =>
                {
                    JoinPanel.WantNextChapter = nextSlot;
                    Close();
                }, nextLabel.Length > 7 ? 38 : 44);
                Breathe(goNext);
            }
            else if (suggestBuyRelic)
            {
                if (canRetry)
                {
                    Ui.CartoonBtn(c, "回山寨", new Vector2(226, 108), new Vector2(-296, y), Ui.BtnDark, Close, 36);
                    Ui.CartoonBtn(c, "再战一局", new Vector2(256, 112), new Vector2(-36, y), Ui.BtnOrange, () =>
                    {
                        JoinPanel.WantNextChapter = retrySlot;
                        Close();
                    }, 38);
                    var goShop = Ui.CartoonBtn(c, "去购镇寨宝物", new Vector2(310, 116), new Vector2(262, y), Ui.BtnRed, () =>
                    {
                        JoinPanel.WantShop = true;
                        Close();
                    }, 36);
                    Ui.AddSheen(goShop.Find("body") as RectTransform, 3.2f, 0.34f);
                    Breathe(goShop);
                }
                else
                {
                    Ui.CartoonBtn(c, "回山寨", new Vector2(290, 112), new Vector2(-265, y), Ui.BtnDark, Close, 42);
                    var goShop = Ui.CartoonBtn(c, "去购镇寨宝物", new Vector2(500, 116), new Vector2(160, y), Ui.BtnRed, () =>
                    {
                        JoinPanel.WantShop = true;
                        Close();
                    }, 42);
                    Ui.AddSheen(goShop.Find("body") as RectTransform, 3.2f, 0.34f);
                    Breathe(goShop);
                }
            }
            else if (canRetry)
            {
                Ui.CartoonBtn(c, "回山寨", new Vector2(290, 112), new Vector2(-265, y), Ui.BtnDark, Close, 42);
                Ui.CartoonBtn(c, "再战一局", new Vector2(500, 116), new Vector2(160, y), Ui.BtnRed, () =>
                {
                    JoinPanel.WantNextChapter = retrySlot;
                    Close();
                }, 46);
            }
            else if (firstClearL1Welcome)
            {
                Ui.CartoonBtn(c, "领取", new Vector2(260, 112), new Vector2(-278, y), Ui.BtnDark, Close, 42);
                var goTavern = Ui.CartoonBtn(c, "去酒馆免费十连", new Vector2(530, 116), new Vector2(145, y), Ui.BtnRed, () =>
                {
                    JoinPanel.WantTavern = true;
                    Close();
                }, 40);
                Ui.AddSheen(goTavern.Find("body") as RectTransform, 3.2f, 0.34f);
                Breathe(goTavern);
            }
            else
            {
                Ui.CartoonBtn(c, r.Win ? "领取" : (coins > 0 ? "领取" : "关闭"), new Vector2(440, 112), new Vector2(0, y), Ui.BtnDark, Close, 48);
            }

            Tween.Pop(banner, 0.4f, 0.15f);
            Tween.Pop(stage, 0.4f, 0.25f);
        }

        /// <summary>缴获单独一页。兵器本身是主体，背后只留胜利同款的光，不再套方框圆框。</summary>
        public static void ShowLoot(HeroDef d, System.Action done)
        {
            int grade = Mathf.Clamp(d.WGrade, 0, 3);
            var g = Ui.GradeColor(grade);
            bool relic = grade >= 3;
            var layer = Ui.Fill(Ui.Root, Pal.Hex("F3EAD6"), true, "loot");
            var page = Ui.Rect(Ui.Fit(layer, 1860), "page");
            const float land = 130f;
            float iconSize = relic ? 860f : 780f;

            // 没有描边的光。ui_rays 外圈是黑线，整圆露出来就像劣质徽章。
            var wash = Ui.Box(page, Vector2.one * (relic ? 1680f : 1500f), new Vector2(0, land + 30f), Pal.Hex("F6C531").A(relic ? 0.5f : 0.34f), Art.SoftDot, "wash");
            wash.type = Image.Type.Simple;
            var core = Ui.Box(page, Vector2.one * (relic ? 980f : 860f), new Vector2(0, land + 10f), Pal.Hex("FFF8E4").A(relic ? 0.85f : 0.62f), Art.SoftDot, "core");
            core.type = Image.Type.Simple;

            var flag = Ui.Icon(page, "ui_flag", 440, new Vector2(6, 820), "flag");
            var ft = Ui.Label(flag.transform, "缴获", 78, Pal.Paper, new Vector2(6, 12), new Vector2(320, 110), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(ft, Pal.Hex("7A1F12"), 4f);
            Wave(flag.transform);
            Tween.Pop(flag.transform, 0.4f);

            var shadow = Ui.Box(page, new Vector2(520, 520), new Vector2(0, land - 340f), new Color(0.25f, 0.16f, 0.08f, 0f), Art.SoftDot, "shadow");
            shadow.type = Image.Type.Simple;
            shadow.rectTransform.localScale = new Vector3(0.3f, 0.12f, 1f);

            var icon = Ui.Icon(page, Weapons.Icon(d.WKind), iconSize, new Vector2(0, land + 240f), "weapon");
            int nameSize = d.Weapon.Length > 5 ? 76 : 112;
            var name = Ui.Label(page, d.Weapon, nameSize, Pal.Ink, new Vector2(0, -400), new Vector2(980, 150), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(name, relic ? Pal.Hex("F2C14E") : Pal.Hex("FFF6E2"), relic ? 4f : 3f);
            name.transform.localScale = Vector3.zero;
            string who = string.IsNullOrEmpty(d.Nick) ? d.Name : d.Nick + " · " + d.Name;
            string hex = ColorUtility.ToHtmlStringRGB(g);
            var owner = Ui.Label(page, who + "　<color=#" + hex + ">" + Weapons.Grades[grade] + "</color>", 40, Pal.InkSoft, new Vector2(0, -510), new Vector2(900, 56), TextAnchor.MiddleCenter, Fonts.Brush);
            owner.supportRichText = true;
            owner.transform.localScale = Vector3.zero;
            var move = Weapons.MoveOf(d);
            string affixText = Weapons.AffixText(d.WKind);
            if (move != WeaponMove.None) affixText += $"\n<color=#B0451F>名兵招式·{Weapons.MoveName(move)}</color>：{Weapons.MoveText(move)}";
            var affix = Ui.Label(page, affixText, move != WeaponMove.None ? 32 : 36, Pal.Ink, new Vector2(0, -590), new Vector2(940, 100));
            affix.supportRichText = true;
            affix.transform.localScale = Vector3.zero;
            var give = Ui.Label(page, "挂上兵器架，凑出好汉就自动领", 32, Pal.InkSoft, new Vector2(0, -670), new Vector2(860, 48));
            give.transform.localScale = Vector3.zero;

            Ui.CartoonBtn(page, "收入囊中", new Vector2(460, 128), new Vector2(0, -820), relic ? Ui.BtnOrange : Ui.BtnRed, () =>
            {
                Object.Destroy(layer.gameObject);
                done?.Invoke();
            }, 52);

            Tween.Run(icon, 0.48f, k =>
            {
                if (!icon) return;
                float e = k * k;
                float y = Mathf.Lerp(land + 240f, land, e);
                float sway = Mathf.Sin(k * Mathf.PI * 2f) * 16f * (1f - k);
                icon.rectTransform.anchoredPosition = new Vector2(sway, y);
                icon.rectTransform.localRotation = Quaternion.Euler(0, 0, sway * 0.45f);
                icon.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.72f, 1f, e);
                if (shadow)
                {
                    shadow.rectTransform.localScale = new Vector3(Mathf.Lerp(0.35f, 1.15f, e), 0.12f, 1f);
                    shadow.color = new Color(0.25f, 0.16f, 0.08f, Mathf.Lerp(0f, 0.45f, e));
                }
            }, () =>
            {
                if (!icon) return;
                icon.rectTransform.anchoredPosition = new Vector2(0, land);
                icon.rectTransform.localRotation = Quaternion.identity;
                Tween.Run(icon, 0.22f, k =>
                {
                    if (!icon) return;
                    float hop = Mathf.Sin(k * Mathf.PI);
                    icon.rectTransform.anchoredPosition = new Vector2(0, land + hop * 22f);
                    icon.rectTransform.localScale = new Vector3(1f + hop * 0.06f, 1f - hop * 0.1f, 1);
                }, () =>
                {
                    if (!icon) return;
                    icon.rectTransform.localScale = Vector3.one;
                    icon.rectTransform.anchoredPosition = new Vector2(0, land);
                });
                Tween.Pop(name.transform, 0.32f, 0.02f);
                Tween.Pop(owner.transform, 0.28f, 0.08f);
                Tween.Pop(affix.transform, 0.28f, 0.14f);
                Tween.Pop(give.transform, 0.28f, 0.18f);
                Sfx.Play(relic ? Snd.RankUp : Snd.Hero, 0.9f);
                int n = relic ? 12 : 8;
                for (int i = 0; i < n; i++)
                {
                    float ang = i / (float)n * Mathf.PI * 2f;
                    var sp = Ui.Icon(page, "ui_sparkle", relic ? 80 : 60, new Vector2(0, land), "sp");
                    var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (relic ? 260f : 200f);
                    Tween.Run(sp, 0.45f, k =>
                    {
                        if (!sp) return;
                        sp.rectTransform.anchoredPosition = new Vector2(0, land) + dir * Tween.OutCubic(k);
                        sp.color = Color.white.A(1f - k);
                    }, () => { if (sp) Object.Destroy(sp.gameObject); });
                }
            }, 0.2f);
        }

        static void Breathe(RectTransform t)
        {
            Tween.Run(t, 1.2f, k => { if (t) t.localScale = Vector3.one * (1f + Mathf.Sin(k * Mathf.PI * 2) * 0.04f); }, () => { if (t) Breathe(t); });
        }

        static void Victory(RectTransform c, Save.RankDelta rank)
        {
            var clip = Ui.Rect(c, "raysClip");
            clip.anchoredPosition = new Vector2(0, 680);
            clip.sizeDelta = new Vector2(1080, 480);
            clip.gameObject.AddComponent<RectMask2D>();
            var rays = Ui.Icon(clip, "ui_rays", 860, new Vector2(0, -180), "rays");
            rays.color = Pal.Hex("FFE288").A(0.65f);
            Ui.Spin(rays.transform, 14f);
            Tween.Pop(rays.transform, 0.5f);

            var flag = Ui.Icon(c, "ui_flag", 520, new Vector2(10, 796), "flag");
            var ft = Ui.Label(flag.transform, "胜利", 88, Pal.Paper, new Vector2(10, 18), new Vector2(400, 126), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(ft, Pal.Hex("7A1F12"), 4f);
            Wave(flag.transform);
            Tween.Pop(flag.transform, 0.45f);

            string head = rank.Promoted ? "恭喜晋升" : Save.D.stars > rank.OldStars ? "升  星" : "大  胜";
            var h = Ui.Label(c, head, 60, Pal.Hex("FFE36A"), new Vector2(0, 658), new Vector2(700, 86), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(h, Edge, 3.5f);
            Tween.Pop(h.transform, 0.4f, 0.3f);
        }

        static void Defeat(RectTransform c, Save.RankDelta rank, bool quit)
        {
            // 庄重沉稳的大漆青铜牌匾头标（彻底告别廉价灰卡通乌云图）
            var title = Ui.Title(c, quit ? "暂退山寨" : "败阵休整", new Vector2(0, 760), 96, Ui.GoldText);
            Tween.Pop(title.transform, 0.42f);
            string sub = quit ? "兵马无损，整备齐全随时再战" : "胜败兵家常事 · 找准克星与神兵即刻翻盘";
            var subLbl = Ui.Label(c, sub, 29, Pal.Hex("D6C8B0"), new Vector2(0, 656), new Vector2(860, 44));
            Ui.Stroke(subLbl, Pal.Hex("120B07"), 2f);
        }

        /// <summary>挂在顶部下沿的黑布座次卷轴：座次名 + 五颗星。</summary>
        static RectTransform BuildScroll(RectTransform c, Save.RankDelta rank, bool win, out Text stars)
        {
            var holder = Ui.Rect(c, "scroll");
            holder.anchoredPosition = new Vector2(0, 486);
            var sc = Ui.Icon(holder, "ui_scroll", 780, new Vector2(0, -14), "scrollBg");
            sc.rectTransform.sizeDelta = new Vector2(780, 224);
            var plate = Ui.Framed(holder, new Vector2(360, 62), new Vector2(0, 126), Pal.Hex("2B2622"), Ui.RankColor(Save.D.tier), 4f, "plate");
            Ui.Stroke(Ui.Label(plate.transform, Save.RankName, 40, Pal.Hex("FFE36A"), new Vector2(0, 2), new Vector2(356, 60), TextAnchor.MiddleCenter, Fonts.Brush), Edge, 2f);

            bool tierChanged = rank.Promoted || rank.Demoted;
            int cap = Mathf.Max(1, RankRules.StarsAt(Save.D.tier));
            int from = tierChanged ? (rank.Promoted ? 0 : cap) : rank.OldStars;
            int to = Save.D.stars;
            int tierNow = Save.D.tier;
            stars = Ui.Label(holder, Ui.RankStars(tierNow, from), cap >= 5 ? 84 : 94, Color.white, new Vector2(0, -24), new Vector2(680, 102));
            stars.supportRichText = true;
            Ui.Stroke(stars, Edge, 3f);
            var st = stars;
            if (from != to)
            {
                Tween.Run(st, 0.01f, k => { }, () =>
                {
                    if (!st) return;
                    st.text = Ui.RankStars(tierNow, to);
                    Tween.Punch(st.transform, 0.35f, 0.18f);
                    Sfx.Play(win ? Snd.Merge : Snd.Lose, 0.6f);
                }, 0.9f);
                int changed = win ? Mathf.Clamp(to - 1, 0, cap - 1) : Mathf.Clamp(from - 1, 0, cap - 1);
                float step = cap >= 5 ? 84 : 94;
                float sx = (changed - (cap - 1) * 0.5f) * step;
                if (win)
                {
                    var spark = Ui.Icon(holder, "ui_sparkle", 124, new Vector2(sx, -24), "spark");
                    spark.transform.localScale = Vector3.zero;
                    Tween.Run(spark, 0.6f, k => { if (spark) { spark.transform.localScale = Vector3.one * Mathf.Sin(k * Mathf.PI) * 1.2f; spark.transform.localRotation = Quaternion.Euler(0, 0, k * 120f); } }, null, 0.9f);
                }
                else
                {
                    var arrow = Ui.Label(holder, "↓", 40, Pal.Hex("E8392B"), new Vector2(sx + 44, 52), new Vector2(44, 44));
                    Ui.Stroke(arrow, Pal.Paper, 2f);
                    arrow.color = Color.clear;
                    var a0 = arrow.rectTransform.anchoredPosition;
                    Tween.Run(arrow, 0.8f, k =>
                    {
                        if (!arrow) return;
                        arrow.color = Pal.Hex("E8392B");
                        arrow.rectTransform.anchoredPosition = a0 + new Vector2(0, -Mathf.Repeat(k * 2f, 1f) * 8f);
                    }, null, 0.9f);
                }
            }
            return holder;
        }

        /// <summary>
        /// 商业级大漆金边战报复盘主卡（替代旧版灰盒简笔画宋/兵与凌乱浮字）：
        /// 左侧 Q 版高清名将雕塑卡（胜示本局功臣 / 败示本回破局克星），右侧结构化战绩 + 破局策 + 战利品 + 铜钱 + 宝箱条。
        /// </summary>
        static RectTransform BuildDebriefCard(RectTransform c, BattleResult r, List<(string, Color)> tags, int coins,
            int defeatOpenCam, int defeatOpenBio, out Text coinText, out Text adProgLbl)
        {
            coinText = null;
            adProgLbl = null;
            var card = Ui.WoodPanel(c, new Vector2(900, 520), new Vector2(0, 48), null, Pal.Hex("F2E6CB"), "debriefCard");

            // 1. 选出主展示英雄：胜局优先本局拼出好汉，败局优先本回 Boss 宿命克星（直接指明破局方向！）
            HeroId showcaseId = HeroId.SongJiang;
            if (r.Win && r.Formed != null && r.Formed.Count > 0)
                showcaseId = r.Formed[r.Formed.Count - 1];
            else if (r.Chapter >= 0 && r.Chapter < ChapterDef.All.Length)
                showcaseId = ChapterDef.All[r.Chapter].Boss.Nemesis;
            var shHero = HeroDef.Get(showcaseId);

            // 左侧高清雕塑名将展卡
            var heroCard = Ui.PrestigeCard(card, new Vector2(244, 304), new Vector2(-282, 54),
                r.Win ? Pal.Hex("FFF0C4") : Pal.Hex("F6E9CE"), r.Win ? 2 : 1, "debriefHeroCard");
            var ht = heroCard.transform;
            var badgeBg = Ui.Box(ht, new Vector2(214, 34), new Vector2(0, 122), r.Win ? Pal.Hex("B8291E") : Pal.Hex("8A530B"), null, "heroRoleTag");
            badgeBg.pixelsPerUnitMultiplier = 1.4f;
            Ui.Label(badgeBg.transform, r.Win ? "本局功臣" : "破局克星 · 伤×5", 21, Pal.Paper, Vector2.zero, new Vector2(210, 32)).fontStyle = FontStyle.Bold;
            JoinPanel.Portrait(ht, showcaseId, new Vector2(0, 14), new Vector2(212, 178));
            var hName = Ui.Label(ht, shHero.Name, shHero.Name.Length > 2 ? 32 : 40, Pal.Ink, new Vector2(0, -96), new Vector2(220, 46), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(hName, Pal.Hex("FFF6E2"), 1.5f);
            Ui.Label(ht, shHero.Nick, 21, Pal.RedDeep, new Vector2(0, -130), new Vector2(220, 28)).fontStyle = FontStyle.Bold;

            // 右侧结构化战况复盘
            string statStr = r.Quit ? "撤回山寨 · 不扣座次星级" : $"撑到第 {r.Wave} 波   ·   斩敌 {r.Kills}   ·   及时雨 {r.Rains} 次";
            var statLbl = Ui.Label(card, statStr, 27, Pal.Ink, new Vector2(138, 168), new Vector2(540, 42), TextAnchor.MiddleLeft);
            statLbl.fontStyle = FontStyle.Bold;
            statLbl.resizeTextForBestFit = true;
            statLbl.resizeTextMinSize = 21;
            statLbl.resizeTextMaxSize = 27;

            // 破局秘策 / 大胜评语条
            string advice;
            if (r.Win) advice = "梁山好汉齐心破阵，斩将夺旗声威大振！";
            else if (defeatOpenCam >= 0)
            {
                var camCh = ChapterDef.Campaigns[defeatOpenCam];
                var camWp = HeroDef.Get(ChapterDef.CampaignMetas[defeatOpenCam].RewardWeaponHero);
                advice = $"破局策：通名役「{camCh.Name}」必得「{camWp.Weapon}」助阵！";
            }
            else if (defeatOpenBio >= 0)
            {
                var bHero = HeroDef.Get(ChapterDef.BioHeroes[defeatOpenBio / 3].Hero);
                advice = $"破局策：「{bHero.Name}列传」免体力，通晓立得赏银强化！";
            }
            else advice = $"破局策：局内优先凑齐「{shHero.Name}」对本回头目伤害 ×5！";
            var advBox = Ui.Framed(card, new Vector2(540, 56), new Vector2(138, 108),
                r.Win ? Pal.Hex("FFF2CC") : Pal.Hex("F6E2C8"), Pal.Hex("B57C28"), 3f, "adviceBar");
            var advLbl = Ui.Label(advBox.transform, advice, 23, Pal.RedDeep, Vector2.zero, new Vector2(516, 46), TextAnchor.MiddleCenter);
            advLbl.fontStyle = FontStyle.Bold;
            advLbl.resizeTextForBestFit = true;
            advLbl.resizeTextMinSize = 18;
            advLbl.resizeTextMaxSize = 23;

            // 战利品标签（最多 2 枚整齐并排在右侧）
            int shownTags = Mathf.Min(tags.Count, 2);
            for (int i = 0; i < shownTags; i++)
            {
                float tx = shownTags == 1 ? 138f : (i == 0 ? 4f : 272f);
                var tag = Ui.Tag(card, tags[i].Item1, tags[i].Item2, new Vector2(tx, 34), 246, 23);
                Tween.Pop(tag.transform.parent, 0.28f, 0.65f + i * 0.1f);
            }

            // 铜钱收益醒目行
            if (coins > 0)
            {
                var row = Ui.Rect(card, "coins");
                row.anchoredPosition = new Vector2(138, -50);
                Ui.Icon(row, "coin", 74, new Vector2(-92, 0));
                coinText = Ui.Label(row, "×" + coins, 54, Pal.Hex("E89A1C"), new Vector2(64, 0), new Vector2(220, 74), TextAnchor.MiddleLeft);
                coinText.fontStyle = FontStyle.Bold;
                Ui.Stroke(coinText, Edge, 2.5f);
                Tween.Pop(row, 0.35f, 0.75f);
                CoinBurst(c, new Vector2(138, -4), 0.35f);
            }

            // 底部聚义宝箱进度条收进主卡内，杜绝游离浮条
            if (!r.Quit)
            {
                var progPill = Ui.Framed(card, new Vector2(812, 54), new Vector2(0, -166), Pal.Hex("FFF3CE"), Pal.Hex("C88628"), 3f, "adChestProg");
                adProgLbl = Ui.Label(progPill.transform, FormatAdChestBar(), 24, Pal.RedDeep, Vector2.zero, new Vector2(786, 46));
                adProgLbl.fontStyle = FontStyle.Bold;
                adProgLbl.resizeTextForBestFit = true;
                adProgLbl.resizeTextMinSize = 19;
                adProgLbl.resizeTextMaxSize = 24;
            }
            return card;
        }

        static void Wave(Transform t)
        {
            Tween.Run(t, 1.6f, k => { if (t) t.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * Mathf.PI * 2) * 3f); }, () => { if (t) Wave(t); });
        }

        static void Hop(Transform t, float phase, float h)
        {
            var rt = (RectTransform)t;
            var p0 = rt.anchoredPosition;
            Tween.Run(t, 0.7f, k => { if (t) rt.anchoredPosition = p0 + new Vector2(0, Mathf.Abs(Mathf.Sin((k + phase) * Mathf.PI)) * h); },
                () => { if (t) { rt.anchoredPosition = p0; Hop(t, phase, h); } });
        }

        static void Dance(Transform t, float phase, int dir)
        {
            var rt = (RectTransform)t;
            var p0 = rt.anchoredPosition;
            Tween.Run(t, 0.9f, k =>
            {
                if (!t) return;
                float s = Mathf.Sin((k + phase) * Mathf.PI * 2);
                rt.anchoredPosition = p0 + new Vector2(s * 10f * dir, Mathf.Abs(s) * 22f);
                rt.localRotation = Quaternion.Euler(0, 0, s * 16f * dir);
            }, () => { if (t) { rt.anchoredPosition = p0; Dance(t, phase, dir); } });
        }

        static void Jitter(Transform t, float phase)
        {
            var rt = (RectTransform)t;
            var p0 = rt.anchoredPosition;
            Tween.Run(t, 0.5f, k =>
            {
                if (!t) return;
                float s = Mathf.Sin((k + phase) * Mathf.PI * 2);
                rt.anchoredPosition = p0 + new Vector2(s * 6f, 0);
                rt.localRotation = Quaternion.Euler(0, 0, s * 6f);
            }, () => { if (t) { rt.anchoredPosition = p0; Jitter(t, phase); } });
        }

        /// <summary>铜钱从中间往外蹦一圈再落回数字。</summary>
        static void CoinBurst(RectTransform c, Vector2 at, float delay)
        {
            for (int i = 0; i < 12; i++)
            {
                var coin = Ui.Icon(c, "coin", 56, at, "burst");
                coin.transform.localScale = Vector3.zero;
                float ang = i / 12f * Mathf.PI * 2f + 0.3f;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.65f + 0.25f) * (110 + (i % 3) * 32);
                var cc = coin;
                Tween.Run(cc, 0.62f, k =>
                {
                    if (!cc) return;
                    float up = k < 0.45f ? Tween.OutCubic(k / 0.45f) : 1f - (k - 0.45f) / 0.55f;
                    cc.rectTransform.anchoredPosition = at + dir * up;
                    cc.transform.localScale = Vector3.one * (k < 0.85f ? 1f : (1f - k) / 0.15f);
                    cc.transform.localRotation = Quaternion.Euler(0, 0, k * 540f);
                }, () => { if (cc) Object.Destroy(cc.gameObject); }, delay + i * 0.02f);
            }
        }

        static string FormatAdChestBar()
        {
            int cur = Save.TodayAdTotal;
            int pending = Save.AdMilestonePendingCount;
            if (pending > 0) return $"★ 今日聚义宝箱已达标({cur}次) · 回山寨直接开箱！";
            for (int i = 0; i < AdMilestoneRules.Tiers.Length; i++)
            {
                if (!Save.AdMilestoneClaimed(i))
                {
                    var t = AdMilestoneRules.Tiers[i];
                    int need = Mathf.Max(0, t.NeedAds - cur);
                    string prize = i == 0 ? "首映礼:代笔+100钱"
                        : i == 1 ? "十连券+150钱"
                        : i == 2 ? "兵器匣+10体力"
                        : "神兵匣+300钱";
                    return $"今日宝箱 {cur}/{t.NeedAds} · 再看{need}次领【{prize}】";
                }
            }
            return $"★ 今日聚义宝箱 10/10 圆满（已看{cur}次）";
        }
    }
}
