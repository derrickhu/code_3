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
            bool dailyFirst = false;
            bool bioFirst = false;
            bool camFirst = false;
            bool specialMode = r.Daily || r.BioIndex >= 0 || r.CampaignIndex >= 0;
            int prevUnlocked = Save.D.unlocked;
            int coins;
            if (r.Daily)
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
            if (r.Win && r.Round > 0 && r.TiangangTrial)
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

            var layer = Ui.Fill(Ui.Root, r.Win ? Pal.Hex("F3EAD6") : Pal.Hex("C9D6DC"), true, "result");
            var c = Ui.Rect(Ui.Fit(layer, 1880), "c");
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
            var stage = BuildStage(c, r.Win);

            var tags = new List<(string, Color)>();
            if (firstClearL1Welcome) tags.Add(("首通赠 · 十连聚义券×1", Pal.Hex("B8291E")));
            if (r.TiangangTrial && r.Win) tags.Add(("天罡试炼 · 1.5×重赏", Pal.Hex("B83227")));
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
            else if (!string.IsNullOrEmpty(loot.Text)) tags.Add((loot.Text, Pal.Hex("8A54C0")));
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
            int shownTags = Mathf.Min(tags.Count, 3);
            float tx = -(shownTags - 1) * 170f;
            for (int i = 0; i < shownTags; i++)
            {
                var tag = Ui.Tag(c, tags[i].Item1, tags[i].Item2, new Vector2(tx + i * 340, -262), 0, 30);
                Tween.Pop(tag.transform.parent, 0.3f, 1.0f + i * 0.12f);
            }

            Ui.Label(c, r.Quit ? "撤回山寨，不记座次" : $"撑到第 {r.Wave} 波　斩敌 {r.Kills}　及时雨 {r.Rains} 次", 32, Pal.InkSoft, new Vector2(0, -195), new Vector2(900, 50));

            Text coinText = null;
            if (coins > 0)
            {
                var row = Ui.Rect(c, "coins");
                row.anchoredPosition = new Vector2(0, -340);
                Ui.Icon(row, "coin", 84, new Vector2(-84, 0));
                coinText = Ui.Label(row, "×" + coins, 62, Pal.Hex("F2B53A"), new Vector2(82, 0), new Vector2(220, 86), TextAnchor.MiddleLeft);
                coinText.fontStyle = FontStyle.Bold;
                Ui.Stroke(coinText, Edge, 3f);
                Tween.Pop(row, 0.35f, 1.1f);
                CoinBurst(c, new Vector2(0, -340), 0.35f);
            }

            Text adProgLbl = null;
            bool showKeep = !r.Win && !r.Quit && (rank.DroppedStar || rank.Demoted);
            if (!r.Quit)
            {
                var progPill = Ui.Framed(c, new Vector2(760, 48), new Vector2(0, showKeep ? -406 : -414), Pal.Hex("FFF3CE"), Pal.Hex("D9822B"), 2.5f, "adChestProg");
                adProgLbl = Ui.Label(progPill.transform, FormatAdChestBar(), 23, Pal.RedDeep, Vector2.zero, new Vector2(744, 44));
                adProgLbl.fontStyle = FontStyle.Bold;
                adProgLbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            float y = showKeep ? -492 : -506;
            if (coins > 0)
            {
                RectTransform dbl = null;
                float dblH = showKeep ? 110f : 128f;
                string shardHeroName = gotShards ? HeroDef.Get(shardHero).Name : "";
                string dblLabel = gotShards && shardCount > 0
                    ? $"三倍钱+{shardHeroName}残卷×{shardCount * 2}"
                    : "三倍铜钱";
                int dblFont = gotShards && shardCount > 0
                    ? (showKeep ? 34 : 40)
                    : (showKeep ? 48 : 54);
                string adReason = gotShards && shardCount > 0 ? "三倍双卷" : "三倍铜钱";
                dbl = Ui.CartoonBtn(c, dblLabel, new Vector2(600, dblH), new Vector2(0, y), Ui.BtnRed, () =>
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
                        coinText.text = "×" + coins * 3;
                        if (adProgLbl) adProgLbl.text = FormatAdChestBar();
                        Tween.Pop(coinText.transform, 0.3f);
                        CoinBurst(c, new Vector2(0, -340), 0f);
                        Sfx.Play(Snd.Rain);
                        string extra = gotShards && shardCount > 0
                            ? $" + {shardHeroName}残卷×{shardCount * 2}" + (canUpAfter ? "（残卷已满可升星！）" : "")
                            : "";
                        Ui.Toast($"超级暴击！共得铜钱 ×{coins * 3}{extra}");
                        if (dbl) dbl.gameObject.SetActive(false);
                        Tween.Run(coinText, 1.0f, k => { }, Close);
                    }), dblFont, "ui_video");
                AdStub.Badge(dbl, new Vector2(270, showKeep ? 48 : 56), adReason);
                Breathe(dbl);
                y -= showKeep ? 128 : 152;
            }
            if (showKeep)
            {
                RectTransform keep = null;
                keep = Ui.CartoonBtn(c, "保星+复仇借兵", new Vector2(560, 108), new Vector2(0, y), Ui.BtnOrange, () =>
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
                    }), 44, "ui_video");
                AdStub.Badge(keep, new Vector2(250, 48), "保星借兵");
                Breathe(keep);
                y -= 126;
            }
            int defeatOpenCam = (!r.Win && !r.Quit && !specialMode) ? Save.FirstOpenUnreadCampaign() : -1;
            int defeatOpenBio = (!r.Win && !r.Quit && !specialMode && defeatOpenCam < 0) ? Save.FirstOpenUnreadBio() : -1;
            bool canRetry = !r.Win && !r.Quit && !specialMode && Stamina.Current >= Stamina.Cost;
            int retrySlot = r.Round > 0 ? ChapterDef.StoryCount : r.Chapter;
            bool canDirectWinNext = r.Win && !specialMode && joined.Count == 0 && !firstStoryClear && Stamina.Current >= Stamina.Cost
                && (r.Round > 0 || r.Chapter + 1 < ChapterDef.StoryCount);
            if (defeatOpenCam >= 0 || defeatOpenBio >= 0)
            {
                if (canRetry)
                {
                    Ui.CartoonBtn(c, "回山寨", new Vector2(210, 108), new Vector2(-335, y), Ui.BtnDark, Close, 36);
                    Ui.CartoonBtn(c, "再战一局", new Vector2(270, 112), new Vector2(-65, y), Ui.BtnOrange, () =>
                    {
                        JoinPanel.WantNextChapter = retrySlot;
                        Close();
                    }, 40);
                }
                else
                {
                    Ui.CartoonBtn(c, coins > 0 ? "领钱回寨" : "回山寨", new Vector2(290, 108), new Vector2(-220, y), Ui.BtnDark, Close, 42);
                }
                if (defeatOpenCam >= 0)
                {
                    var camCh = ChapterDef.Campaigns[defeatOpenCam];
                    var camWp = HeroDef.Get(ChapterDef.CampaignMetas[defeatOpenCam].RewardWeaponHero);
                    string grade = Weapons.Grades[Mathf.Clamp(camWp.WGrade, 0, 3)];
                    int targetCam = defeatOpenCam;
                    Ui.CartoonBtn(c, canRetry ? "去夺神兵" : $"去夺「{camWp.Weapon}」", new Vector2(canRetry ? 340 : 420, 112), new Vector2(canRetry ? 270 : 165, y), Ui.BtnRed, () =>
                    {
                        JoinPanel.WantChronicleTab = 1;
                        JoinPanel.WantChronicleFocus = targetCam;
                        Close();
                    }, canRetry ? 40 : (camWp.Weapon.Length > 4 ? 36 : 40));
                    Ui.Label(c, $"打不过？水泊名役「{camCh.Name}」首通必得{grade}「{camWp.Weapon}」助阵！", 25, Pal.RedDeep, new Vector2(0, y - (showKeep ? 78 : 90)), new Vector2(880, 42)).fontStyle = FontStyle.Bold;
                }
                else
                {
                    int bioGrp = defeatOpenBio / 3;
                    var bioHero = HeroDef.Get(ChapterDef.BioHeroes[bioGrp].Hero);
                    Ui.CartoonBtn(c, canRetry ? $"看{bioHero.Name}传" : $"赏玩{bioHero.Name}列传", new Vector2(canRetry ? 340 : 420, 112), new Vector2(canRetry ? 270 : 165, y), Ui.BtnRed, () =>
                    {
                        JoinPanel.WantChronicleTab = 0;
                        JoinPanel.WantChronicleFocus = bioGrp;
                        Close();
                    }, 38);
                    Ui.Label(c, $"休整一下？「{bioHero.Name}列传」未通折免体力，通晓立得赏银购军资！", 25, Pal.RedDeep, new Vector2(0, y - (showKeep ? 78 : 90)), new Vector2(880, 42)).fontStyle = FontStyle.Bold;
                }
            }
            else if (canDirectWinNext)
            {
                int nextSlot = r.Round > 0 ? ChapterDef.StoryCount : r.Chapter + 1;
                string nextLabel = r.Round > 0
                    ? $"聚义第{BattleView.ToCn(Save.D.endlessRound)}阵"
                    : $"下一回　{ChapterDef.All[r.Chapter + 1].Name}";
                Ui.CartoonBtn(c, "回山寨", new Vector2(280, 112), new Vector2(-240, y), Ui.BtnDark, Close, 44);
                var goNext = Ui.CartoonBtn(c, nextLabel, new Vector2(440, 118), new Vector2(150, y), Ui.BtnRed, () =>
                {
                    JoinPanel.WantNextChapter = nextSlot;
                    Close();
                }, nextLabel.Length > 7 ? 38 : 44);
                Breathe(goNext);
            }
            else if (canRetry)
            {
                Ui.CartoonBtn(c, "回山寨", new Vector2(290, 112), new Vector2(-220, y), Ui.BtnDark, Close, 44);
                Ui.CartoonBtn(c, "再战一局", new Vector2(400, 116), new Vector2(160, y), Ui.BtnRed, () =>
                {
                    JoinPanel.WantNextChapter = retrySlot;
                    Close();
                }, 46);
            }
            else if (firstClearL1Welcome)
            {
                Ui.CartoonBtn(c, "领取", new Vector2(260, 112), new Vector2(-235, y), Ui.BtnDark, Close, 44);
                var goTavern = Ui.CartoonBtn(c, "去酒馆免费十连", new Vector2(440, 116), new Vector2(145, y), Ui.BtnRed, () =>
                {
                    JoinPanel.WantTavern = true;
                    Close();
                }, 40);
                Ui.AddSheen(goTavern.Find("body") as RectTransform, 3.2f, 0.34f);
                Breathe(goTavern);
                Ui.Label(c, "首通迎新豪礼：已赠十连聚义券×1，回山寨即可在忠义酒馆免费十连！", 26, Pal.RedDeep, new Vector2(0, y - 90), new Vector2(840, 44)).fontStyle = FontStyle.Bold;
            }
            else
            {
                Ui.CartoonBtn(c, r.Win ? "领取" : (coins > 0 ? "领取" : "关闭"), new Vector2(380, 112), new Vector2(0, y), Ui.BtnDark, Close, 52);
                string next = showWeapon && joined.Count > 0 ? "领完铜钱，鉴赏兵器、好汉拜山，再听水浒小课堂"
                    : showWeapon ? "领完铜钱，再看缴获的兵器"
                    : joined.Count > 0 ? "领完铜钱，好汉拜山入伙，再进水浒小课堂"
                    : firstStoryClear ? "领完铜钱，翻开本回水浒小课堂讲古"
                    : Save.D.unlocked >= 3 ? "领完铜钱，孙二娘的摊子就摆开"
                    : "领完铜钱，回山寨准备下一战";
                Ui.Label(c, next, 28, Pal.InkSoft.A(0.8f), new Vector2(0, y - 92), new Vector2(800, 44));
            }

            if (!r.Quit)
            {
                var myShowcase = Save.PickMyShareShowcaseHero(out int myStar);
                bool canBorrowRevenge = !r.Win && Save.BorrowAssistLeftToday > 0;
                string shareTitle = r.Win
                    ? (r.Round > 0
                        ? $"我在梁山聚义厅攻破第{r.Round}阵！派{myStar}星{myShowcase.Name}助阵，点开即借并领十连券！"
                        : SocialAssistRules.BuildShareTitle(myShowcase, myStar, false, r.Wave))
                    : SocialAssistRules.BuildShareTitle(myShowcase, myStar, true, r.Wave);
                string shareBtnText = canBorrowRevenge
                    ? $"借义兄3星强将复仇（今日剩{Save.BorrowAssistLeftToday}次）"
                    : r.Win
                        ? (Save.ShareAssistAvailableToday ? "派名将炫耀战绩（首享领代笔+钱）" : "派名将炫耀给好友")
                        : (Save.ShareAssistAvailableToday ? "发给好友求助（免费领代笔×1）" : "求助好友一起救宋江");
                float shareY = Mathf.Max(y - (showKeep ? 142f : 164f), -890f);
                RectTransform shareBtn = null;
                shareBtn = Ui.CartoonBtn(c, shareBtnText, new Vector2(600, 76), new Vector2(0, shareY), canBorrowRevenge ? Ui.BtnOrange : Ui.BtnBlue, () =>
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
                                if (shareBtn) Ui.SetBtnText(shareBtn, $"已借 3星{heroName}（下局开战生效）");
                            }
                            else
                            {
                                string got = Save.ClaimShareAssist(false);
                                Ui.Toast(string.IsNullOrEmpty(got) ? $"已派出 {myStar}★{myShowcase.Name} 战报，好友点开即可借阵领十连券！" : "分享好礼：" + got);
                            }
                        },
                        () => Ui.Nope("发给微信好友后再回来即可生效"));
                }, 28);
            }

            Tween.Pop(banner, 0.4f, 0.15f);
            Tween.Pop(stage, 0.4f, 0.3f);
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
            clip.anchoredPosition = new Vector2(0, 620);
            clip.sizeDelta = new Vector2(1080, 480);
            clip.gameObject.AddComponent<RectMask2D>();
            var rays = Ui.Icon(clip, "ui_rays", 860, new Vector2(0, -240), "rays");
            Ui.Spin(rays.transform, 14f);
            Tween.Pop(rays.transform, 0.5f);

            var flag = Ui.Icon(c, "ui_flag", 560, new Vector2(10, 760), "flag");
            var ft = Ui.Label(flag.transform, "胜利", 92, Pal.Paper, new Vector2(10, 20), new Vector2(400, 130), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(ft, Pal.Hex("7A1F12"), 4f);
            Wave(flag.transform);
            Tween.Pop(flag.transform, 0.45f);

            string head = rank.Promoted ? "恭喜晋升" : Save.D.stars > rank.OldStars ? "升  星" : "大  胜";
            var h = Ui.Label(c, head, 70, Pal.Hex("FFE36A"), new Vector2(0, 602), new Vector2(700, 100), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(h, Edge, 4f);
            Tween.Pop(h.transform, 0.4f, 0.3f);
        }

        static void Defeat(RectTransform c, Save.RankDelta rank, bool quit)
        {
            var cloud = Ui.Icon(c, "ui_cloud", 560, new Vector2(0, 700), "cloud");
            var ct = Ui.Label(cloud.transform, quit ? "撤退" : "失败", 96, Pal.Paper, new Vector2(0, 30), new Vector2(400, 130), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(ct, Edge, 4f);
            Tween.Pop(cloud.transform, 0.45f);
            var basePos = cloud.rectTransform.anchoredPosition;
            Tween.Run(cloud, 3f, k => { if (cloud) cloud.rectTransform.anchoredPosition = basePos + new Vector2(Mathf.Sin(k * Mathf.PI * 2) * 14f, 0); });
        }

        /// <summary>挂在中间的黑布卷轴：座次名 + 五颗星。掉的那颗星先亮着再碎成灰，旁边红箭头往下。</summary>
        static RectTransform BuildScroll(RectTransform c, Save.RankDelta rank, bool win, out Text stars)
        {
            var holder = Ui.Rect(c, "scroll");
            holder.anchoredPosition = new Vector2(0, 410);
            var sc = Ui.Icon(holder, "ui_scroll", 820, Vector2.zero);
            sc.rectTransform.sizeDelta = new Vector2(820, 300);
            var plate = Ui.Framed(holder, new Vector2(380, 68), new Vector2(0, 128), Pal.Hex("2B2622"), Ui.RankColor(Save.D.tier), 4f, "plate");
            Ui.Stroke(Ui.Label(plate.transform, Save.RankName, 44, Pal.Hex("FFE36A"), new Vector2(0, 2), new Vector2(380, 68), TextAnchor.MiddleCenter, Fonts.Brush), Edge, 2f);

            bool tierChanged = rank.Promoted || rank.Demoted;
            int cap = Mathf.Max(1, RankRules.StarsAt(Save.D.tier));
            int from = tierChanged ? (rank.Promoted ? 0 : cap) : rank.OldStars;
            int to = Save.D.stars;
            int tierNow = Save.D.tier;
            stars = Ui.Label(holder, Ui.RankStars(tierNow, from), cap >= 5 ? 96 : 108, Color.white, new Vector2(0, -34), new Vector2(720, 118));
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
                float step = cap >= 5 ? 96 : 108;
                float sx = (changed - (cap - 1) * 0.5f) * step;
                if (win)
                {
                    var spark = Ui.Icon(holder, "ui_sparkle", 140, new Vector2(sx, -34), "spark");
                    spark.transform.localScale = Vector3.zero;
                    Tween.Run(spark, 0.6f, k => { if (spark) { spark.transform.localScale = Vector3.one * Mathf.Sin(k * Mathf.PI) * 1.2f; spark.transform.localRotation = Quaternion.Euler(0, 0, k * 120f); } }, null, 0.9f);
                }
                else
                {
                    // 放在座次牌底边(y=94)与星条顶边(y=25)之间的安全空带，彻底杜绝压字
                    var arrow = Ui.Label(holder, "↓", 44, Pal.Hex("E8392B"), new Vector2(sx + 48, 60), new Vector2(48, 48));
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

        /// <summary>中间的草席小台：胜了宋江戴着幞头，周围一圈「舞」字蹦跳；输了宋江歪倒，被「兵」字围着。</summary>
        static RectTransform BuildStage(RectTransform c, bool win)
        {
            var holder = Ui.Rect(c, "stage");
            holder.anchoredPosition = new Vector2(0, 60);
            var mat = Ui.Icon(holder, "home_board", 520, new Vector2(0, -60), "stageBg");
            mat.rectTransform.sizeDelta = new Vector2(520, 270);
            if (!win) mat.color = Pal.Hex("B9C3C8");
            var song = Ui.Label(holder, "宋", 164, Pal.Ink, new Vector2(0, -10), new Vector2(200, 200), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(song, Pal.Paper, 2.5f);
            var hat = Ui.Icon(holder, "hat", 104, new Vector2(4, 120), "hatBg");
            if (win)
            {
                Hop(song.transform, 0f, 16f);
                Hop(hat.transform, 0.05f, 16f);
                var spots = new[] { new Vector2(-315, 92), new Vector2(315, 92), new Vector2(-285, -138), new Vector2(285, -138) };
                for (int i = 0; i < spots.Length; i++)
                {
                    var w = Ui.Label(holder, "舞", 104, Pal.Ink, spots[i], new Vector2(132, 132), TextAnchor.MiddleCenter, Fonts.Brush);
                    Ui.Stroke(w, Pal.Paper, 2f);
                    Dance(w.transform, i * 0.25f, i % 2 == 0 ? 1 : -1);
                    var ribbon = Ui.Box(holder, new Vector2(110, 10), spots[i] + new Vector2(i % 2 == 0 ? 70 : -70, 30), Pal.Hex("E05A8A"), Art.Stroke, "ribbon");
                    ribbon.type = Image.Type.Simple;
                    ribbon.transform.SetSiblingIndex(1);
                    Dance(ribbon.transform, i * 0.25f + 0.1f, i % 2 == 0 ? -1 : 1);
                }
            }
            else
            {
                song.color = Pal.InkSoft;
                song.rectTransform.localRotation = Quaternion.Euler(0, 0, -16);
                hat.rectTransform.anchoredPosition = new Vector2(140, -118);
                hat.rectTransform.localRotation = Quaternion.Euler(0, 0, 70);
                var spots = new[] { new Vector2(-320, 88), new Vector2(320, 88), new Vector2(-295, -138), new Vector2(305, -138), new Vector2(-78, 152) };
                for (int i = 0; i < spots.Length; i++)
                {
                    var b = Ui.Label(holder, "兵", 90, Pal.Ink, spots[i], new Vector2(114, 114), TextAnchor.MiddleCenter, Fonts.Brush);
                    Ui.Stroke(b, Pal.Paper, 2f);
                    Jitter(b.transform, i * 0.2f);
                }
                var sweat = Ui.Label(holder, "；", 52, Pal.Hex("5A8FC0"), new Vector2(144, 84), new Vector2(56, 58));
                Hop(sweat.transform, 0.3f, 6f);
            }
            return holder;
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
