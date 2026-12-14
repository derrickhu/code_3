#if STUDIO_TEST_HARNESS
using System;
using System.Collections;
using System.Collections.Generic;
using Rescue;
using Rescue.Sim;
using Studio.TestHarness;
using UnityEngine;

namespace Songjiang.TestHarness
{
    /// <summary>
    /// 《营救宋江》四层 TDD 视觉与交互体验自动体检驱动（v1.2.2 数据驱动布局 + 原位原序契约）：
    /// - 仅在传入 `-studio-audit <outDir>` 且启用 `STUDIO_TEST_HARNESS` 宏时生效，正式/微信包 0 字节侵入；
    /// - 双分辨率覆盖 std_9x16 (720x1280) + tall_195_wx (585x1266 微信胶囊与底栏安全区)；
    /// - L3 契约断言：验证底栏严格为「榜(左) — 传(中) — 兵(右)」原位原序，左列严格为「设→谱→回→战→圈」且无公告，游戏圈一级显眼可见。
    /// </summary>
    public sealed class SongjiangAuditDriver : IAestheticAuditDriver
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachIfAuditMode()
        {
            if (!DualResAuditRunner.HasCliAuditFlag(out string outDir, out string profile, out bool capsule))
                return;
            DualResAuditRunner.StartAudit(new SongjiangAuditDriver(), outDir, profile, capsule);
        }

        public string ProjectName => "Songjiang";
        public float DesignWidth => Ui.DesignW;
        public float DesignHeight => Ui.DesignH;

        public ArtStyleProfile GetArtStyleProfile() => new ArtStyleProfile
        {
            styleName = "Songjiang_ShuihuInk",
            description = "水墨国潮羊皮纸风：宣纸暖黄底 + 焦墨厚边 + 丹红/鎏金强视觉层次。",
            maxPureWhiteRatio = 0.22f,
            maxNeonGlareRatio = 0.12f,
            minStageLuminanceSpan = 0.30f,
            minStageFigureGroundSep = 0.04f,
            enforceTextContrast = true,
            minBareTextContrast = 3.0f,
            minLargeTextContrast = 2.5f,
        };

        public IEnumerator WaitUntilGameReady()
        {
            for (int i = 0; i < 60 && GameFlow.AuditInstance == null; i++)
                yield return null;
            var packs = Art.BattlePacks();
            ArtPack.Ensure(packs);
            float deadline = Time.unscaledTime + 8f;
            while (Time.unscaledTime < deadline)
            {
                bool ready = true;
                foreach (var p in packs)
                    if (!ArtPack.Ready(p)) { ready = false; break; }
                if (ready) break;
                yield return null;
            }
            for (int i = 0; i < 8; i++) yield return null;
        }

        public RectTransform ResolvePhoneRoot() => Ui.Root;

        public void ConfigureResolutionProfile(string profileName, bool simulateCapsule, float simulatedCapsuleBottomPx)
        {
            float bottomPx = simulateCapsule ? Screen.height * 0.032f : 0f;
            Ui.SetAuditSafeInsets(simulateCapsule ? simulatedCapsuleBottomPx : 0f, bottomPx);
        }

        static void SeedState(int unlockedChapters, bool offlineReady)
        {
            Gm.Force = false;
            Save.Volatile = true;
            Save.Wipe();
            Save.D.coins = 368;
            Save.D.stars = 2;
            Save.D.tier = unlockedChapters >= 10 ? 13 : 2;
            Save.D.region = "山东";
            Save.D.claimDay = Save.Today;
            Save.D.claimTier = Save.D.tier;
            Save.D.claimStars = 2;
            Save.D.claimTaken = !offlineReady;
            Save.D.lastSeenAt = offlineReady
                ? LiveConfig.Now.ToUnixTimeSeconds() - 16000L
                : LiveConfig.Now.ToUnixTimeSeconds() - 60L;
            Save.D.battles = Mathf.Max(1, unlockedChapters);
            Save.D.wins = unlockedChapters;
            if (unlockedChapters > 0)
            {
                Save.SkipStory(unlockedChapters);
                Save.D.battles = unlockedChapters;
                foreach (var id in Save.D.joined)
                    if (!Save.D.heroes.Contains(id)) Save.D.heroes.Add(id);
            }
            if (unlockedChapters >= 1)
            {
                Save.D.weapons.AddRange(new[]
                {
                    (int)HeroId.WuSong, (int)HeroId.LinChong, (int)HeroId.LiKui,
                    (int)HeroId.LuZhiShen, (int)HeroId.HuaRong
                });
                Save.D.rack.Add((int)HeroId.WuSong);
                Save.D.rack.Add((int)HeroId.LinChong);
            }
            if (unlockedChapters >= ChapterDef.StoryCount)
            {
                Save.D.endlessRound = 12;
                Save.D.endlessBest = 11;
            }
            if (unlockedChapters >= 4)
            {
                Save.D.coins = 880;
                ShopItem.All[0].Give(); // 生辰纲
                ShopItem.All[1].Give(); // 替天行道旗
                ShopItem.All[2].Give(); // 水泊
                ShopItem.All[12].Give(); // 十字坡灶
                Save.UpgradeRelic(1, out _);
                Save.UpgradeRelic(1, out _);
                Save.UpgradeRelic(0, out _);
                Save.AddHeroShards(HeroId.ShiJin, 14, false);
                Save.AddHeroShards(HeroId.LuZhiShen, 22, false);
                Save.UpgradeHeroStar(HeroId.ShiJin, out _);
                Save.AddHeroShards(HeroId.ShiJin, 20, false);
                Save.D.tavernTickets = 1;
            }
            Save.D.adDay = Save.Today;
            Save.D.adCount = new List<int> { 2 };
            Save.D.totalAdsWatched = 5;
            Save.D.dailyWinsTotal = 1;
            PlayerPrefs.SetInt("rescue_l2_shortcut_tip", 1);
        }

        static LoadingScreen _auditLoading;

        static HomeScreen OpenHomeWith(int unlockedChapters, bool offlineReady)
        {
            if (_auditLoading != null)
            {
                _auditLoading.HideImmediate();
                _auditLoading = null;
            }
            SeedState(unlockedChapters, offlineReady);
            return GameFlow.AuditInstance.AuditOpenHome();
        }

        public IReadOnlyList<AuditScenario> BuildScenarios() => new List<AuditScenario>
        {
            new AuditScenario
            {
                Id = "00_loading_screen",
                Label = "统一合规启动页（v2.0 套件 + PublishLoadingView + 底部动态版本号）",
                EnterRoutine = () => Enter(() =>
                {
                    if (_auditLoading != null) _auditLoading.HideImmediate();
                    _auditLoading = LoadingScreen.Open(GameFlow.AuditInstance.transform);
                    _auditLoading.SetProgressForInspect(0.72f, "正在连接云端存档...");
                }),
                SettleFrames = 8,
                ExtraWaitSec = 0.25f,
                VerifyFlowContract = () =>
                {
                    var issues = new List<AuditIssue>();
                    if (_auditLoading == null)
                    {
                        issues.Add(ContractFail("LOADING_NOT_OPEN", "LoadingScreen 未成功打开", "Loading"));
                        return issues;
                    }
                    var canvas = Ui.Root != null ? Ui.Root.GetComponentInParent<Canvas>()?.rootCanvas : null;
                    var verObj = canvas != null ? canvas.transform.Find("Loading/frame/art/versionWatermark") : null;
                    var verTxt = verObj != null ? verObj.GetComponent<UnityEngine.UI.Text>() : null;
                    if (verTxt == null || string.IsNullOrEmpty(verTxt.text) || !verTxt.text.StartsWith("v"))
                        issues.Add(ContractFail("LOADING_VERSION_MISSING", "启动页底部正中动态版本号 versionWatermark 缺失或格式非法: " + (verTxt != null ? verTxt.text : "null"), "Loading/frame/art/versionWatermark"));
                    return issues;
                },
            },
            new AuditScenario
            {
                Id = "home_newbie",
                Label = "主界面（首关后渐进态 · 含游戏圈与原序入口）",
                IsFtueStart = true,
                EnterRoutine = () => Enter(() => OpenHomeWith(1, false)),
                SettleFrames = 12,
                ExtraWaitSec = 0.55f,
                VerifyFlowContract = () => AssertHomeLayout(fullUnlocked: false),
            },
            new AuditScenario
            {
                Id = "home_full",
                Label = "主界面（关卡全开 · 原位原序+游戏圈+极简右列）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, true)),
                SettleFrames = 12,
                ExtraWaitSec = 0.55f,
                VerifyFlowContract = () => AssertHomeLayout(fullUnlocked: true),
            },
            new AuditScenario
            {
                Id = "board",
                Label = "排行榜（底栏左原位直达）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowBoard()),
                SettleFrames = 10,
                ExtraWaitSec = 0.45f,
            },
            new AuditScenario
            {
                Id = "codex",
                Label = "好汉谱（含亲兵点将快捷入口与 1★–5★ 星阶标识）",
                EnterRoutine = () => Enter(() =>
                {
                    var h = OpenHomeWith(ChapterDef.StoryCount, false);
                    Save.ClaimAllCodex();
                    h.ShowCodex();
                }),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "shop_relics",
                Label = "神秘商人 Tab2 · 永久镇寨宝物（Lv.1→10 养成）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowShopTab(1)),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "shop_tavern",
                Label = "神秘商人 Tab3 · 忠义酒馆十连聚义（纯 IAA + 硬保底）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowShopTab(2)),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "tavern_reveal",
                Label = "忠义酒馆 · 十连聚义开牌仪式（2×5 错峰弹卡）",
                EnterRoutine = () => Enter(() =>
                {
                    var h = OpenHomeWith(ChapterDef.StoryCount, false);
                    h.ShowShopTab(2);
                    h.DebugSpin();
                }),
                SettleFrames = 16,
                ExtraWaitSec = 0.85f,
            },
            new AuditScenario
            {
                Id = "club",
                Label = "微信游戏圈福利（主界面左列显眼直达 · 原生按钮顶层校验）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowGameClub()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
                VerifyFlowContract = () =>
                {
                    var issues = new List<AuditIssue>();
                    if (GameClubPanel.Active == null)
                        issues.Add(ContractFail("CLUB_PANEL_MISSING", "游戏圈面板未成功激活", "Home/clubPanel"));
                    else if (!GameClubPanel.Active.IsPanelTopMost())
                        issues.Add(ContractFail("CLUB_NATIVE_BTN_HIDDEN", "IsPanelTopMost() 返回 false（会导致真机微信原生 GameClubButton 被永久隐藏！）", "Home/clubPanel"));
                    return issues;
                },
            },
            new AuditScenario
            {
                Id = "liveops_chest",
                Label = "聚义豪礼 Tab1（置顶聚义宝箱+复访/助力+七日签到）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowLiveOps(0)),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "liveops_7day",
                Label = "聚义豪礼 Tab2（七日积分里程碑+成长任务）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowLiveOps(1)),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "offline",
                Label = "山寨离线粮饷（2.5倍暴击 · 按需浮现）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, true).ShowOfflineBox()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "settings",
                Label = "设置中心（收口公告+隐私指引+v1.2.2）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowSettings()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "cross_promo",
                Label = "梁山新作跨游互推卡（远程可配+MAT01+直跳宋江别慌张）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowCrossPromo()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "team",
                Label = "聚义厅备战（108将水墨立绘点将+自动阶梯升压横幅）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowTeam()),
                SettleFrames = 14,
                ExtraWaitSec = 0.65f,
            },
            new AuditScenario
            {
                Id = "result_lose",
                Label = "失败结算（实时宝箱条+保星借兵+零裁切求助钮）",
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(4, false);
                    Save.D.stars = 3;
                    GameFlow.AuditInstance.AuditClearAll();
                    ResultPanel.Show(new BattleResult { Chapter = 1, Win = false, Wave = 7, Kills = 96 }, null);
                }),
                SettleFrames = 12,
                ExtraWaitSec = 1.4f,
            },
            new AuditScenario
            {
                Id = "match_to_battle",
                Label = "老存档点开始游戏→完整走通匹配页进战（v1.2.4 P0 回归门禁）",
                IsGameplayStage = true,
                EnterRoutine = () => Enter(() =>
                {
                    OpenHomeWith(12, false);
                    GameFlow.AuditInstance.AuditStartBattleFlow(11);
                }),
                SettleFrames = 15,
                ExtraWaitSec = 1.65f,
                VerifyFlowContract = AssertMatchToBattleAndUiFillContract,
            },
            new AuditScenario
            {
                Id = "battle_live",
                Label = "实机战斗（L3 战场舞台与动画活力）",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(3, false);
                    var b = GameFlow.AuditInstance.AuditOpenBattle(1);
                    if (b != null) b.Autoplay = true;
                }),
                SettleFrames = 15,
                ExtraWaitSec = 1.5f,
            },
            new AuditScenario
            {
                Id = "battle_combo_gamble",
                Label = "实机战斗 v1.3.1（豪赌聚义 + 4被动 + 史进朱武双将合体绝技）",
                IsGameplayStage = true,
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(5, false);
                    var b = GameFlow.AuditInstance.AuditOpenBattle(0);
                    if (b != null)
                    {
                        b.ShotPlay();
                        b.StopAuto();
                        var s = b.M.Player;
                        s.Buns = 68;
                        s.GambleFailStreak = GambleRules.PityFails; // 展示「必出大吉」红金态
                        // 放「史进」+「朱武」激活【少华龙蛇阵】
                        int placed = 0;
                        string[] names = { "史进", "朱武" };
                        for (int r = 0; r < Board.Rows && placed < 2; r++)
                            for (int c = 0; c + 2 <= Board.Cols && placed < 2; c++)
                            {
                                if (!s.Board.Placeable(c, r) || !s.Board.Placeable(c + 1, r)) continue;
                                if (s.Board.Pieces[c, r] != null || s.Board.Pieces[c + 1, r] != null) continue;
                                s.Board.Pieces[c, r] = Piece.Hero(names[placed][0], 2);
                                s.Board.Pieces[c + 1, r] = Piece.Hero(names[placed][1], 2);
                                placed++;
                            }
                        s.RecomputeHeroes();
                        for (int k = 0; k < 3; k++)
                            b.M.SpawnOn(s, EnemyKind.Jia, Tuning.SpawnCover + 0.9f + k * 0.5f);
                        s.GambleRecruit();
                    }
                }),
                SettleFrames = 14,
                ExtraWaitSec = 0.75f,
            },
            new AuditScenario
            {
                Id = "social_borrow_welcome",
                Label = "好友裂变 v1.3.2（梁山结义迎新礼 · 4星义兄驰援零摩擦落地卡）",
                EnterRoutine = () => Enter(() =>
                {
                    var h = OpenHomeWith(ChapterDef.StoryCount, false);
                    h.ShowFriendLandingCard(true, "十连聚义券×1、萧让代笔×2、铜钱×150", HeroId.WuSong, 4, "梁山好汉");
                }),
                SettleFrames = 10,
                ExtraWaitSec = 0.45f,
            },
            new AuditScenario
            {
                Id = "battle_gamble_offer",
                Label = "局内 IAA 决策卡 v1.3.2（豪赌直通大吉 · 少字高质感主焦CTA）",
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(5, false);
                    var b = GameFlow.AuditInstance.AuditOpenBattle(1);
                    if (b != null)
                    {
                        b.ShotPlay();
                        b.StopAuto();
                        b.ShowGambleJackpotOffer(true);
                    }
                }),
                SettleFrames = 10,
                ExtraWaitSec = 0.45f,
            },
            new AuditScenario
            {
                Id = "battle_vfx_combo_v138",
                Label = "实机战斗 v1.3.8（纯净棋盘博弈 · 零不明闪电 · 2×2双Pass手绘双将合体绝技）",
                IsGameplayStage = true,
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(5, false);
                    var b = GameFlow.AuditInstance.AuditOpenBattle(0);
                    if (b != null)
                    {
                        b.ShotPlay();
                        b.StopAuto();
                        var s = b.M.Player;
                        s.Buns = 48;
                        int placed = 0;
                        string[] names = { "史进", "朱武" };
                        for (int r = 0; r < Board.Rows && placed < 2; r++)
                            for (int c = 0; c + 2 <= Board.Cols && placed < 2; c++)
                            {
                                if (!s.Board.Placeable(c, r) || !s.Board.Placeable(c + 1, r)) continue;
                                if (s.Board.Pieces[c, r] != null || s.Board.Pieces[c + 1, r] != null) continue;
                                s.Board.Pieces[c, r] = Piece.Hero(names[placed][0], 2);
                                s.Board.Pieces[c + 1, r] = Piece.Hero(names[placed][1], 2);
                                placed++;
                            }
                        s.RecomputeHeroes();
                        for (int k = 0; k < 5; k++)
                            b.M.SpawnOn(s, EnemyKind.Jia, Tuning.SpawnCover + 0.7f + k * 0.45f);
                        s.CastComboUlt();
                    }
                }),
                SettleFrames = 6,
                ExtraWaitSec = 0.16f,
            },
            new AuditScenario
            {
                Id = "battle_intel_v138",
                Label = "实机战斗 v1.3.8（军情密报 · 头目克星与破阵提示 · 无打断肉鸽弹窗）",
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(8, false);
                    var b = GameFlow.AuditInstance.AuditOpenBattle(6);
                    if (b != null)
                    {
                        b.ShotPlay();
                        b.StopAuto();
                        b.M.Wave = 6;
                        b.View.ShowChapterIntel();
                    }
                }),
                SettleFrames = 10,
                ExtraWaitSec = 0.35f,
            },
            new AuditScenario
            {
                Id = "weapon_forge_v137",
                Label = "战役三 v1.3.7（兵器铸魂 · 双词条洗炼黑漆鎏金槽 + 红金/紫词条锁）",
                EnterRoutine = () => Enter(() =>
                {
                    var h = OpenHomeWith(ChapterDef.StoryCount, false);
                    int wid = (int)HeroId.LinChong;
                    Save.GrantCampaignWeapon(HeroId.LinChong);
                    Save.GrantCampaignWeapon(HeroId.LinChong);
                    Save.PutOnRack(wid, out _);
                    Save.D.coins = 1280;
                    // 预置 1 条天罡红金破军 + 1 条绝品紫疾蓄供视觉检视
                    while (Save.D.weaponSoul0.Count <= wid) Save.D.weaponSoul0.Add(0);
                    while (Save.D.weaponSoul1.Count <= wid) Save.D.weaponSoul1.Add(0);
                    Save.D.weaponSoul0[wid] = WeaponForgeRules.Encode(4, WeaponSoulKind.DmgPct);
                    Save.D.weaponSoul1[wid] = WeaponForgeRules.Encode(3, WeaponSoulKind.UltHaste);
                    Save.D.forgePity = 7;
                    h.SelectWeapon(wid);
                }),
                SettleFrames = 10,
                ExtraWaitSec = 0.45f,
            },
            new AuditScenario
            {
                Id = "battle_coop50_v137",
                Label = "战役三 v1.3.7（双人结义共守 50 波 · 6心共享防线 + 跨墙赠饼实机）",
                IsGameplayStage = true,
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(ChapterDef.StoryCount, false);
                    var b = GameFlow.AuditInstance.AuditOpenBattle(ChapterDef.CoopSlot);
                    if (b != null)
                    {
                        b.ShotPlay();
                        b.StopAuto();
                        b.M.Wave = 10;
                        b.M.Player.Buns = 72;
                        b.M.Player.SendCoopBuns();
                    }
                }),
                SettleFrames = 10,
                ExtraWaitSec = 0.30f,
            },
            new AuditScenario
            {
                Id = "battle_tut_drag_guide",
                Label = "新手拖拽强联动引导 v1.3.10（源人物金环 + 弧形流光引线 + 落点牌位）",
                IsGameplayStage = true,
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(0, false);
                    Save.D.tutorial = 0;
                    var b = GameFlow.AuditInstance.AuditOpenBattle(0);
                    if (b != null)
                    {
                        b.StopAuto();
                        b.M.Player.Recruit();
                    }
                }),
                SettleFrames = 14,
                ExtraWaitSec = 1.65f,
            },
        };

        static List<AuditIssue> AssertMatchToBattleAndUiFillContract()
        {
            var issues = new List<AuditIssue>();
            if (GameFlow.AuditInstance == null || GameFlow.AuditInstance.AuditBattle == null)
                issues.Add(ContractFail("MATCH_FREEZE_NO_BATTLE", "老存档点开始游戏后未进入战斗（BuildMatch 卡死或异常）", "GameFlow/Battle"));
            if (Ui.Root != null && Ui.Root.Find("match") != null)
                issues.Add(ContractFail("MATCH_LAYER_STUCK", "匹配过渡层 match 未销毁，存在白屏死机风险", "UiCanvas/Phone/match"));
            // 同步校验 Ui.Fill 父节点 Image 契约与 Ui.FillImage/Ui.Tap 不空指针
            if (Ui.Root != null)
            {
                var probe = Ui.Fill(Ui.Root, new Color(0, 0, 0, 0.5f), true, "_probeFill");
                if (probe.GetComponent<UnityEngine.UI.Image>() == null)
                    issues.Add(ContractFail("UI_FILL_NO_HOST_IMAGE", "Ui.Fill 父节点缺失 Image 组件，将导致历史调用方空指针", "UiCanvas/Phone/_probeFill"));
                var vis = Ui.FillImage(probe);
                if (vis == null)
                    issues.Add(ContractFail("UI_FILL_NO_VISUAL_IMAGE", "Ui.FillImage 返回空", "UiCanvas/Phone/_probeFill"));
                else
                    Ui.Tap(vis, () => { });
                Ui.Tap(null, () => { });
                UnityEngine.Object.Destroy(probe.gameObject);
            }
            return issues;
        }

        static IEnumerator Enter(Action act)
        {
            act?.Invoke();
            yield return null;
        }

        static List<AuditIssue> AssertHomeLayout(bool fullUnlocked)
        {
            var issues = new List<AuditIssue>();
            var home = Ui.Root != null ? Ui.Root.Find("Home") : null;
            if (home == null)
            {
                issues.Add(ContractFail("HOME_MISSING", "未找到 Home 根节点", "UiCanvas/Phone/Home"));
                return issues;
            }

            // 1. 验证底栏原位原序：左「排行榜」 < 中「列传名役」 < 右「武器背包」
            var rank = home.Find("rankEntry/medal") as RectTransform;
            var chron = home.Find("chronicleEntry/medal") as RectTransform;
            var bag = home.Find("bagEntry/medal") as RectTransform;
            if (rank == null || !rank.gameObject.activeInHierarchy)
                issues.Add(ContractFail("RANK_MISSING", "底栏左侧「排行榜」不可见", "Home/rankEntry/medal"));
            if (bag == null || !bag.gameObject.activeInHierarchy)
                issues.Add(ContractFail("BAG_MISSING", "底栏右侧「武器背包」不可见", "Home/bagEntry/medal"));
            if (fullUnlocked && (chron == null || !chron.gameObject.activeInHierarchy))
                issues.Add(ContractFail("CHRON_MISSING", "关卡全开后底栏中间「列传名役」不可见", "Home/chronicleEntry/medal"));
            if (rank != null && chron != null && bag != null && fullUnlocked)
            {
                if (!(rank.position.x < chron.position.x && chron.position.x < bag.position.x))
                    issues.Add(ContractFail("BOTTOM_ORDER_MISMATCH", "底栏三锚顺序不是原序「榜—传—兵」", "Home/bottom"));
            }

            // 2. 验证左列原序「设 → 谱 → 回 → (战) → 圈」且「圈 / 游戏圈」必显眼可见、无「告」
            var tl = home.Find("topLeft");
            if (tl != null)
            {
                var activeLeft = new List<(string label, bool hasVisual, float y)>();
                for (int i = 0; i < tl.childCount; i++)
                {
                    var ch = tl.GetChild(i);
                    if (!ch.gameObject.activeInHierarchy || ch.name != "medal") continue;
                    var lbl = ch.Find("labelText")?.GetComponent<UnityEngine.UI.Text>()
                        ?? ch.Find("glyph")?.GetComponent<UnityEngine.UI.Text>();
                    var ico = ch.Find("icon")?.GetComponent<UnityEngine.UI.Image>();
                    var gly = ch.Find("glyph")?.GetComponent<UnityEngine.UI.Text>();
                    bool hasVis = (ico != null && ico.sprite != null) || (gly != null && !string.IsNullOrEmpty(gly.text));
                    if (lbl != null) activeLeft.Add((lbl.text, hasVis, ((RectTransform)ch).anchoredPosition.y));
                }
                activeLeft.Sort((a, b) => b.y.CompareTo(a.y)); // 由上到下
                string seq = string.Join("|", activeLeft.ConvertAll(x => x.label));
                string expectSeq = fullUnlocked ? "设置|好汉谱|回目讲堂|每日一战|游戏圈" : "设置|好汉谱|回目讲堂|游戏圈";
                if (seq != expectSeq)
                    issues.Add(ContractFail("LEFT_COLUMN_ORDER", $"左列入口序列异常: actual='{seq}' expected='{expectSeq}'", "Home/topLeft"));
                foreach (var entry in activeLeft)
                {
                    if (!entry.hasVisual)
                        issues.Add(ContractFail("HOME_NAV_VISUAL_MISSING", $"左列入口「{entry.label}」未渲染图标或毛笔印字", "Home/topLeft"));
                }
            }
            return issues;
        }

        static AuditIssue ContractFail(string code, string msg, string path) => new AuditIssue
        {
            id = "CONTRACT_" + code,
            severity = "P0",
            code = code,
            category = "experience",
            message = msg,
            nodePath = path,
        };
    }
}
#endif
