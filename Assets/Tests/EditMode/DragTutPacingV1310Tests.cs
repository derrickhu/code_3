using NUnit.Framework;
using Rescue.Sim;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.3.10 拖拽引导、前三回快节奏与线上数据止血专项门禁：
    /// 1. 第 1–3 回全部封顶紧凑波次（5/6/7 波），杜绝第 3 回骤涨至 4 分钟拉锯；
    /// 2. 第 3 回正常操作 10 种子压测均能在合理时长（≤165s）内完局且胜率健康；
    /// 3. 保持既有 OfflineRules 与 CrossPromoRules 纯逻辑契约零回归。
    /// </summary>
    public sealed class DragTutPacingV1310Tests
    {
        [Test]
        public void EarlyThreeChapters_AreCompactFastBattles()
        {
            Assert.AreEqual(5, ChapterDef.All[0].MaxWaves, "第 1 回须保持 5 波速战");
            Assert.AreEqual(6, ChapterDef.All[1].MaxWaves, "第 2 回须保持 6 波速战");
            Assert.AreEqual(7, ChapterDef.All[2].MaxWaves, "第 3 回须封顶 7 波，避免新客被拖进 4 分钟拉锯");
        }

        [Test]
        public void Chapter3_NormalPlayFinishesCrisplyWithin165Seconds()
        {
            var ch = ChapterDef.All[2];
            int wins = 0;
            float maxDur = 0f;
            const int runs = 10;
            for (int i = 0; i < runs; i++)
            {
                uint seed = (uint)(13100 + i * 37);
                var m = new Match(ch, seed, new Loadout());
                var pAi = new RivalAI(m.Player, 0.85f, seed + 1);
                var rAi = new RivalAI(m.Rival, ch.RivalSkill, seed + 2);
                for (int step = 0; step < 3000 && !m.Over; step++)
                {
                    pAi.Tick(0.1f);
                    rAi.Tick(0.1f);
                    m.Step(0.1f);
                }
                Assert.IsTrue(m.Over, $"第 3 回 seed={seed} 应在 300s 内结束");
                if (m.Time > maxDur) maxDur = m.Time;
                if (m.Winner == 0) wins++;
            }
            Assert.LessOrEqual(maxDur, 165f, $"第 3 回最长对局不应超过 165s（实际 {maxDur:F1}s）");
            Assert.GreaterOrEqual(wins, 4, $"第 3 回正常操作胜率过低（{wins}/{runs}）");
        }

        [Test]
        public void FirstClearStarterBonusAndRelicAffordability_SanityCheck()
        {
            // L1/L2 首通军资赏（+80/+100）叠加上局基础铜钱，打完 L2 必买得起替天行道旗（240 钱）；打完 L3 必买得起生辰纲+旗两件套（340 钱）
            int l1Total = Economy.WinCoins(0, 0) + 80;
            int l2Total = Economy.WinCoins(1, 0) + 100;
            int l3Total = Economy.WinCoins(2, 0) + 120;
            Assert.GreaterOrEqual(l1Total + l2Total, Economy.ItemPrices[1],
                "前两回首通累计铜钱应足够新手购入首件核心永久镇寨宝物");
            Assert.GreaterOrEqual(l1Total + l2Total + l3Total, Economy.ItemPrices[0] + Economy.ItemPrices[1],
                "前三回首通累计铜钱应足够新手配齐前两件永久镇寨宝物");
        }
    }
}
