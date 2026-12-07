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
    /// 《营救宋江》四层 TDD 视觉与交互体验自动体检驱动（com.studio.test-harness v2.5）：
    /// - 仅在传入 `-studio-audit <outDir>` 且启用 `STUDIO_TEST_HARNESS` 宏时生效，正式/微信包 0 字节侵入；
    /// - 双分辨率覆盖 std_9x16 (720x1280) + tall_195_wx (585x1266 微信胶囊与底栏安全区)；
    /// - 内置 L3 契约断言：验证关卡全开后「排行榜 / 好汉兵库 / 演武挑战 / 聚义豪礼 / 回目讲堂」100% 可见可点。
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
            // 等待基础兵种图包加载完成，确保战斗与界面无缺图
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
            Gm.Force = false; // 体检正式玩家态，确保无 GM 泄露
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
            // 今日已看 2 次视频，便于验收「2/3 再看 1 次开宝箱」的转化呈现
            Save.D.adDay = Save.Today;
            Save.D.adCount = new List<int> { 2 };
            PlayerPrefs.SetInt("rescue_l2_shortcut_tip", 1);
        }

        static HomeScreen OpenHomeWith(int unlockedChapters, bool offlineReady)
        {
            SeedState(unlockedChapters, offlineReady);
            return GameFlow.AuditInstance.AuditOpenHome();
        }

        public IReadOnlyList<AuditScenario> BuildScenarios() => new List<AuditScenario>
        {
            new AuditScenario
            {
                Id = "home_newbie",
                Label = "主界面（首关后新手渐进态）",
                IsFtueStart = true,
                EnterRoutine = () => Enter(() => OpenHomeWith(1, false)),
                SettleFrames = 12,
                ExtraWaitSec = 0.55f,
                VerifyFlowContract = () => AssertHomeEntries(expectRank: true, expectHeroHub: true, expectLiveOps: false, expectChallenge: false),
            },
            new AuditScenario
            {
                Id = "home_full",
                Label = "主界面（关卡全开 · 8入口+排行榜回归）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, true)),
                SettleFrames = 12,
                ExtraWaitSec = 0.55f,
                VerifyFlowContract = () => AssertHomeEntries(expectRank: true, expectHeroHub: true, expectLiveOps: true, expectChallenge: true),
            },
            new AuditScenario
            {
                Id = "board",
                Label = "排行榜（省榜与总榜）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowBoard()),
                SettleFrames = 10,
                ExtraWaitSec = 0.45f,
            },
            new AuditScenario
            {
                Id = "hero_hub",
                Label = "好汉兵库（兵器+好汉谱+亲兵）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowHeroHub()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "challenge_hub",
                Label = "演武挑战（每日+聚义厅+列传+回目讲堂）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowChallengeHub()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
                VerifyFlowContract = AssertChallengeHubHasAllFour,
            },
            new AuditScenario
            {
                Id = "liveops",
                Label = "聚义豪礼（单屏置顶聚义宝箱+七日礼）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowLiveOps()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "offline",
                Label = "山寨离线粮饷（2.5倍暴击）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, true).ShowOfflineBox()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "settings",
                Label = "设置中心（公告+游戏圈+隐私+版本号）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowSettings()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "team",
                Label = "聚义厅备战（自动阶梯升压横幅）",
                EnterRoutine = () => Enter(() => OpenHomeWith(ChapterDef.StoryCount, false).ShowTeam()),
                SettleFrames = 10,
                ExtraWaitSec = 0.40f,
            },
            new AuditScenario
            {
                Id = "result_win",
                Label = "胜利结算（实时聚义宝箱条+三倍铜钱）",
                EnterRoutine = () => Enter(() =>
                {
                    SeedState(4, false);
                    GameFlow.AuditInstance.AuditClearAll();
                    var win = new BattleResult { Chapter = 1, Win = true, Wave = 12, Kills = 230, Rains = 2 };
                    win.Formed.Add(HeroId.WuSong);
                    win.Formed.Add(HeroId.LinChong);
                    ResultPanel.Show(win, null);
                }),
                SettleFrames = 12,
                ExtraWaitSec = 1.4f,
            },
            new AuditScenario
            {
                Id = "result_lose",
                Label = "失败结算（保星借兵+聚义宝箱条）",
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
        };

        static IEnumerator Enter(Action act)
        {
            act?.Invoke();
            yield return null;
        }

        static List<AuditIssue> AssertHomeEntries(bool expectRank, bool expectHeroHub, bool expectLiveOps, bool expectChallenge)
        {
            var issues = new List<AuditIssue>();
            var home = Ui.Root != null ? Ui.Root.Find("Home") : null;
            if (home == null)
            {
                issues.Add(ContractFail("HOME_MISSING", "未找到 Home 根节点", "UiCanvas/Phone/Home"));
                return issues;
            }
            CheckActive(home, "rankEntry/medal", expectRank, "排行榜按钮", issues);
            CheckActive(home, "heroHubEntry/medal", expectHeroHub, "好汉兵库按钮", issues);
            CheckActive(home, "challengeHubEntry/medal", expectChallenge, "演武挑战按钮", issues);
            // topRight 下查找聚义豪礼
            var tr = home.Find("topRight");
            if (tr != null)
            {
                bool foundLive = false;
                for (int i = 0; i < tr.childCount; i++)
                {
                    var ch = tr.GetChild(i);
                    var txt = ch.GetComponentInChildren<UnityEngine.UI.Text>(true);
                    if (txt != null && txt.text == "礼")
                    {
                        foundLive = ch.gameObject.activeInHierarchy;
                        break;
                    }
                }
                if (foundLive != expectLiveOps)
                    issues.Add(ContractFail("LIVEOPS_VISIBILITY_MISMATCH", $"聚义豪礼按钮可见状态异常: actual={foundLive} expected={expectLiveOps}", "Home/topRight/礼"));
            }
            return issues;
        }

        static List<AuditIssue> AssertChallengeHubHasAllFour()
        {
            var issues = new List<AuditIssue>();
            var hub = Ui.Root != null ? Ui.Root.Find("Home/hub") : null;
            if (hub == null)
            {
                issues.Add(ContractFail("CHALLENGE_HUB_MISSING", "演武挑战面板未打开", "Home/hub"));
                return issues;
            }
            string[] expected = { "hubCard_战", "hubCard_义", "hubCard_传", "hubCard_回" };
            foreach (var name in expected)
            {
                var found = FindDeep(hub, name);
                if (found == null || !found.gameObject.activeInHierarchy)
                    issues.Add(ContractFail("CHALLENGE_CARD_MISSING", $"演武挑战缺少卡片 {name}", $"Home/hub/{name}"));
            }
            return issues;
        }

        static void CheckActive(Transform root, string rel, bool expected, string label, List<AuditIssue> issues)
        {
            var t = root.Find(rel);
            bool active = t != null && t.gameObject.activeInHierarchy;
            if (active != expected)
                issues.Add(ContractFail("HOME_ENTRY_VISIBILITY", $"{label}({rel}) 可见态不符: actual={active} expected={expected}", $"Home/{rel}"));
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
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
