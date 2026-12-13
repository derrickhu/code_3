using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Rescue.Sim;
using UnityEngine;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.3.0 长线留存与纯 IAA 核心引擎验证：
    /// 1. 忠义酒馆图标 Sprite 入库校验；
    /// 2. 9 件永久镇寨宝物 Lv.1→Lv.10 单调递增且有硬上限；
    /// 3. 忠义酒馆十连聚义 10 抽硬保底必出红金天罡绝品 + 60% 反稀释定向；
    /// 4. 战斗 Side 层真实生效宝物等级与 3★/5★ 好汉质变天赋；
    /// 5. 14 天三画像（0广告休闲 / 标准IAA / 活跃IAA）长线经济仿真无负余额/无3天毕业/差异健康；
    /// 6. Save v7 迁移彻底废除零点清空 + 赠送十连券 + 宝物升级/升星/提前拜山/微信广告位映射。
    /// </summary>
    public sealed class MetaGrowthV130Tests
    {
        [Test]
        public void TavernWineIcon_LoadsAsHandDrawnSprite()
        {
            var sp = Resources.Load<Sprite>("Art/it_wine");
            Assert.IsNotNull(sp, "缺少忠义酒馆手绘酒坛图标 Resources/Art/it_wine");
            Assert.GreaterOrEqual(sp.texture.width, 64, "it_wine 宽度应有效");
            Assert.GreaterOrEqual(sp.texture.height, 64, "it_wine 高度应有效");
        }

        [Test]
        public void RelicScaling_AllNineRelicsMonotonicAndBounded()
        {
            Assert.AreEqual(9, MetaGrowth.RelicIds.Length);
            foreach (var rid in MetaGrowth.RelicIds)
            {
                int prevCost = 0;
                for (int lv = 1; lv < MetaGrowth.MaxRelicLevel; lv++)
                {
                    int cost = MetaGrowth.RelicUpgradeCost(rid, lv);
                    Assert.Greater(cost, prevCost, $"宝物 {rid} Lv.{lv} 升级费应单调递增");
                    prevCost = cost;
                    Assert.IsFalse(string.IsNullOrEmpty(MetaGrowth.RelicEffectText(rid, lv)));
                }
                Assert.AreEqual(0, MetaGrowth.RelicUpgradeCost(rid, MetaGrowth.MaxRelicLevel));
            }

            Assert.AreEqual(10, MetaGrowth.GangBuns(1));
            Assert.AreEqual(19, MetaGrowth.GangBuns(10));
            Assert.AreEqual(1.08f, MetaGrowth.FlagDamageMul(1), 0.001f);
            Assert.AreEqual(1.26f, MetaGrowth.FlagDamageMul(10), 0.001f);
            Assert.GreaterOrEqual(MetaGrowth.MarshSpeedMul(10), 0.80f);
            Assert.Greater(MetaGrowth.WineCharChance(10), Tuning.WineCharChance);
            Assert.LessOrEqual(MetaGrowth.WineCharChance(10), 0.37f);
            Assert.AreEqual(3, MetaGrowth.ShovelCount(10));
        }

        [Test]
        public void TavernRollTen_HardPityGuaranteesRedGoldAndAntiDilution()
        {
            var preferred = new List<HeroId>
            {
                HeroId.ShiJin, HeroId.LuZhiShen, HeroId.WuSong, HeroId.LinChong, HeroId.HuaRong, HeroId.WuYong,
            };
            var prefSet = new HashSet<HeroId>(preferred);
            var rng = new Rng(20261211u);
            int pity = 0;
            int totalDrops = 0;
            int prefHits = 0;

            for (int batch = 0; batch < 200; batch++)
            {
                var drops = MetaGrowth.RollTen(rng, preferred, ref pity);
                Assert.AreEqual(10, drops.Count);
                int redGold = 0;
                foreach (var dr in drops)
                {
                    totalDrops++;
                    var def = HeroDef.Get(dr.Hero);
                    Assert.IsFalse(def.Hidden, "忠义酒馆不应抽出隐藏好汉");
                    Assert.Greater(def.Rank, 0);
                    Assert.GreaterOrEqual(dr.Shards, 2);
                    if (dr.Tier == 2)
                    {
                        redGold++;
                        Assert.IsFalse(def.Disha, "天罡绝品应为天罡好汉");
                        Assert.That(dr.Shards, Is.InRange(8, 10));
                    }
                    if (prefSet.Contains(dr.Hero)) prefHits++;
                }
                Assert.GreaterOrEqual(redGold, 1, $"第 {batch + 1} 次十连未触发红金天罡绝品保底");
            }

            // 60% 定向天罡偏好（地煞随机池占比约 65% 的 40%，天罡绝品与珍品优先命中 preferred）
            double hitRate = (double)prefHits / totalDrops;
            Assert.Greater(hitRate, 0.22, $"反稀释定向命中率过低: {hitRate:P1}");
        }

        [Test]
        public void SideCombat_AppliesRelicLevelsAndHeroStarPerks()
        {
            var ch = ChapterDef.All[0];
            var baseLoadout = new Loadout
            {
                Gang = true,
                Xuming = true,
                Flag = true,
                RelicLevels = new Dictionary<int, int> { [0] = 1, [7] = 1, [1] = 1 },
                HeroStars = new Dictionary<HeroId, int> { [HeroId.ShiJin] = 1 },
            };
            var maxLoadout = new Loadout
            {
                Gang = true,
                Xuming = true,
                Flag = true,
                RelicLevels = new Dictionary<int, int> { [0] = 10, [7] = 10, [1] = 10 },
                HeroStars = new Dictionary<HeroId, int> { [HeroId.ShiJin] = 5 },
            };

            var mBase = new Match(ch, 1001u, baseLoadout);
            var mMax = new Match(ch, 1001u, maxLoadout);

            Assert.AreEqual(MetaGrowth.GangBuns(10) - MetaGrowth.GangBuns(1), mMax.Player.Buns - mBase.Player.Buns,
                "生辰纲 Lv.10 应比 Lv.1 多出 9 个开局炊饼");
            Assert.AreEqual(MetaGrowth.XumingHearts(10) - MetaGrowth.XumingHearts(1), mMax.Player.Hearts - mBase.Player.Hearts,
                "续命丹 Lv.10 应比 Lv.1 多出 2 颗开局红心（封顶防挂机）");

            // 验证 v1.3.8 受控升星曲线与 3★/5★ 质变天赋
            Assert.AreEqual(1.30f, MetaGrowth.StarDamageMul(5), 0.001f);
            Assert.AreEqual(0.85f, MetaGrowth.StarUltCdMul(5), 0.001f);
            Assert.IsTrue(MetaGrowth.HasFastFirstUlt(3));
            Assert.IsTrue(MetaGrowth.HasMasterSummonBurst(5));
        }

        [Test]
        public void Simulate14Days_ThreeArchetypesBalancedAndHealthy()
        {
            var zero = MetaGrowth.Simulate14Days("ZeroAdCasual", 20261211u);
            var std = MetaGrowth.Simulate14Days("StandardIAA", 20261211u);
            var act = MetaGrowth.Simulate14Days("ActiveIAA", 20261211u);

            Assert.AreEqual(4, zero.Count);
            Assert.AreEqual(4, std.Count);
            Assert.AreEqual(4, act.Count);

            foreach (var list in new[] { zero, std, act })
            {
                int prevRelic = -1, prevShards = -1;
                foreach (var s in list)
                {
                    Debug.Log($"[v1.3.0 Sim] {s.Archetype,-12} D{s.Day,-2} | Coins={s.CoinsBalance,5} (Earn={s.TotalCoinsEarned,5} Spend={s.TotalCoinsSpent,5}) | RelicSum={s.RelicLevelsTotal,2} MaxLv={s.MaxRelicLevel,2} | Pulls={s.TotalTavernPulls,3} Shards={s.TotalShardsEarned,4} | 2★+={s.HeroesAt2StarPlus} 3★+={s.HeroesAt3StarPlus} 5★={s.HeroesAt5Star} | Flag={s.FlagMul:0.00}x TopHero={s.TopHeroMul:0.00}x");
                    Assert.GreaterOrEqual(s.CoinsBalance, 0, "铜钱余额绝不可为负");
                    Assert.GreaterOrEqual(s.RelicLevelsTotal, prevRelic, "宝物总等级应单调递增");
                    Assert.Greater(s.TotalShardsEarned, prevShards, "残卷获取应持续递增");
                    Assert.LessOrEqual(s.FlagMul, 1.60f, "宝物倍率不得越界膨胀");
                    Assert.LessOrEqual(s.TopHeroMul, 1.66f, "好汉星阶倍率不得越界膨胀");
                    prevRelic = s.RelicLevelsTotal;
                    prevShards = s.TotalShardsEarned;
                }
                // 防 3 天毕业
                var d3 = list[1];
                Assert.Less(d3.MaxRelicLevel, MetaGrowth.MaxRelicLevel, $"{d3.Archetype} 不应在第 3 天就满级宝物");
                Assert.AreEqual(0, d3.HeroesAt5Star, $"{d3.Archetype} 不应在第 3 天就出 5★ 宗师");
            }

            // 第 14 天梯度健康分化：活跃 IAA > 标准 IAA > 0 广告休闲
            var z14 = zero[3];
            var s14 = std[3];
            var a14 = act[3];
            Assert.Greater(s14.TotalShardsEarned, z14.TotalShardsEarned, "标准 IAA 14 天残卷应显著高于 0 广告");
            Assert.Greater(a14.TotalShardsEarned, s14.TotalShardsEarned, "活跃 IAA 14 天残卷应显著高于标准 IAA");
            Assert.GreaterOrEqual(s14.HeroesAt3StarPlus, 1, "标准 IAA 14 天内至少应养成 1 名 3★ 质变核心好汉");
            Assert.GreaterOrEqual(a14.RelicLevelsTotal, z14.RelicLevelsTotal, "活跃 IAA 14 天宝物养成应领先 0 广告");
        }

        [Test]
        public void SaveV7Migration_AbolishesMidnightWipeAndSupportsRelicStarTavern()
        {
            var tSave = Type.GetType("Rescue.Save, Assembly-CSharp");
            var tData = Type.GetType("Rescue.SaveData, Assembly-CSharp");
            var tMode = Type.GetType("Rescue.TavernPullMode, Assembly-CSharp");
            var tAnalytics = Type.GetType("Rescue.Analytics, Assembly-CSharp");
            var tWxAd = Type.GetType("Rescue.WxAd, Assembly-CSharp");
            Assert.IsNotNull(tSave);
            Assert.IsNotNull(tData);
            Assert.IsNotNull(tMode);
            Assert.IsNotNull(tAnalytics);
            Assert.IsNotNull(tWxAd);

            // 1. 校验酒馆十连广告位与经分场景映射（真机不断链）
            string scene = tAnalytics.GetMethod("Scene", BindingFlags.Public | BindingFlags.Static)
                ?.Invoke(null, new object[] { "酒馆十连" }) as string;
            Assert.AreEqual("tavern_ten", scene);
            string unit = tWxAd.GetMethod("UnitOf", BindingFlags.Public | BindingFlags.Static)
                ?.Invoke(null, new object[] { "tavern_ten" }) as string;
            Assert.IsFalse(string.IsNullOrEmpty(unit), "tavern_ten 必须映射到已开通的微信激励视频广告位");

            // 2. 校验 Save.Version == 7
            int ver = (int)tSave.GetField("Version", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            Assert.AreEqual(7, ver);

            // 3. 内存态测试（Volatile = true，不污染本地磁盘）
            var volField = tSave.GetField("Volatile", BindingFlags.Public | BindingFlags.Static);
            bool prevVol = (bool)volField.GetValue(null);
            try
            {
                volField.SetValue(null, true);
                tSave.GetMethod("Wipe", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);

                var dProp = tSave.GetProperty("D", BindingFlags.Public | BindingFlags.Static);
                object d = dProp.GetValue(null);

                // 模拟老存档拥有 3 件被动 + 2 瓶蒙汗药，并给予铜钱
                tData.GetField("gang").SetValue(d, true);
                tData.GetField("flag").SetValue(d, true);
                tData.GetField("marsh").SetValue(d, true);
                tData.GetField("menghan").SetValue(d, 2);
                tData.GetField("coins").SetValue(d, 2000);
                tData.GetField("joined").SetValue(d, new List<int> { (int)HeroId.ShiJin, (int)HeroId.LuZhiShen });

                // 执行旧跨零点入口 RolloverItemsForNewDay：v1.3.0 起必须 0 清空！
                tSave.GetMethod("RolloverItemsForNewDay", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
                Assert.IsTrue((bool)tData.GetField("gang").GetValue(d), "跨零点不得清空生辰纲");
                Assert.IsTrue((bool)tData.GetField("flag").GetValue(d), "跨零点不得清空替天行道旗");
                Assert.IsTrue((bool)tData.GetField("marsh").GetValue(d), "跨零点不得清空水泊");
                Assert.AreEqual(2, (int)tData.GetField("menghan").GetValue(d), "跨零点不得清空蒙汗药");

                // 校验初始赠券 >= 1，并测试永久宝物升级
                Assert.GreaterOrEqual((int)tData.GetField("tavernTickets").GetValue(d), 1, "首次进入 v7 应赠 1 张十连聚义券");
                var relicLvFn = tSave.GetMethod("RelicLevel", BindingFlags.Public | BindingFlags.Static);
                Assert.AreEqual(1, (int)relicLvFn.Invoke(null, new object[] { 1 }));

                var upArgs = new object[] { 1, null };
                bool upOk = (bool)tSave.GetMethod("UpgradeRelic", BindingFlags.Public | BindingFlags.Static).Invoke(null, upArgs);
                Assert.IsTrue(upOk, "升级替天行道旗应成功: " + upArgs[1]);
                Assert.AreEqual(2, (int)relicLvFn.Invoke(null, new object[] { 1 }));

                // 验证 PeekLoadout 带出 RelicLevels[1] == 2
                var loadout = tData.GetMethod("PeekLoadout").Invoke(d, null) as Loadout;
                Assert.IsNotNull(loadout);
                Assert.AreEqual(2, loadout.RelicLv(1, true));

                // 验证忠义酒馆用券十连 + 升星 + 提前拜山入伙
                object ticketMode = Enum.Parse(tMode, "TicketTen");
                var pullArgs = new object[] { ticketMode, null, null };
                bool pullOk = (bool)tSave.GetMethod("DoTavernPull", BindingFlags.Public | BindingFlags.Static).Invoke(null, pullArgs);
                Assert.IsTrue(pullOk, "用券十连应成功: " + pullArgs[2]);
                var drops = pullArgs[1] as List<TavernDrop>;
                Assert.IsNotNull(drops);
                Assert.AreEqual(10, drops.Count);

                // 给史进发 10 残卷并升 2★，给林冲发 20 残卷并提前拜山入伙
                var addShards = tSave.GetMethod("AddHeroShards", BindingFlags.Public | BindingFlags.Static);
                addShards.Invoke(null, new object[] { HeroId.ShiJin, 10, false });
                var starArgs = new object[] { HeroId.ShiJin, null };
                bool starOk = (bool)tSave.GetMethod("UpgradeHeroStar", BindingFlags.Public | BindingFlags.Static).Invoke(null, starArgs);
                Assert.IsTrue(starOk, "史进升 2★ 应成功: " + starArgs[1]);
                Assert.AreEqual(2, (int)tSave.GetMethod("HeroStar", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { HeroId.ShiJin }));

                addShards.Invoke(null, new object[] { HeroId.LinChong, 20, false });
                var recArgs = new object[] { HeroId.LinChong, null };
                bool recOk = (bool)tSave.GetMethod("EarlyRecruitHero", BindingFlags.Public | BindingFlags.Static).Invoke(null, recArgs);
                Assert.IsTrue(recOk, "林冲满 20 残卷提前拜山入伙应成功: " + recArgs[1]);
            }
            finally
            {
                volField.SetValue(null, prevVol);
            }
        }
    }
}
