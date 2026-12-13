using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.3.9 官兵 8 帧自然行走循环资产与对齐门禁：
    /// 1) 6 类官兵 × 3 方向（walk/front/back）× 8 帧（0..7）共 144 张图齐全且归入唯一 CDN 图包；
    /// 2) 全方向身高严格统一在 Art.EnemyFigure（340/512≈0.664）附近，杜绝转弯 +24% 突涨与单帧突缩；
    /// 3) 脚底紧贴 Art.FigureFoot（0.86），且 8 帧具备真实步态变化（杜绝静态平移雕像）。
    /// </summary>
    public sealed class EnemyAnimV139Tests
    {
        static readonly string[] Enemies = { "en_zu", "en_zu2", "en_chai", "en_jia", "en_bu", "en_xianwei" };
        static readonly string[] Facings = { "walk", "front", "back" };

        [Test]
        public void AllSixEnemiesHaveEightFramesPerDirectionMappedToCdnPacks()
        {
            foreach (var en in Enemies)
            {
                foreach (var dir in Facings)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        string spriteName = $"{en}_{dir}_{i}";
                        string path = Path.Combine("Assets/ArtCdn", spriteName + ".png");
                        Assert.IsTrue(File.Exists(path), $"缺少官兵 8 帧行走资源: {path}");
                    }
                }
            }
        }

        [Test]
        public void AllEnemyFramesShareConsistentHeightFootLockAndRealMotion()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                foreach (var en in Enemies)
                {
                    float minGroupH = 1f, maxGroupH = 0f;
                    foreach (var dir in Facings)
                    {
                        Color32[] firstFrame = null;
                        int changedFrames = 0;
                        for (int i = 0; i < 8; i++)
                        {
                            string path = Path.Combine("Assets/ArtCdn", $"{en}_{dir}_{i}.png");
                            byte[] bytes = File.ReadAllBytes(path);
                            Assert.IsTrue(tex.LoadImage(bytes, false), $"无法解码 PNG: {path}");
                            Assert.AreEqual(512, tex.width, $"{path} 宽度必须为 512");
                            Assert.AreEqual(512, tex.height, $"{path} 高度必须为 512");

                            var px = tex.GetPixels32();
                            int minY = 512, maxY = -1;
                            for (int y = 0; y < 512; y++)
                            {
                                int row = y * 512;
                                for (int x = 0; x < 512; x++)
                                {
                                    if (px[row + x].a >= 24)
                                    {
                                        if (y < minY) minY = y;
                                        if (y > maxY) maxY = y;
                                    }
                                }
                            }
                            Assert.Greater(maxY, minY, $"{path} 为空白图");

                            // Unity Texture2D y=0 在底部，换算为离顶部的脚底比例 footFromTop = 1 - minY / 512
                            float hRatio = (maxY - minY + 1) / 512f;
                            float footFromTop = (512f - minY) / 512f;
                            Assert.That(hRatio, Is.InRange(0.58f, 0.72f),
                                $"{path} 人物身高占比 {hRatio:F3} 越界（应统一在 ~0.664，防止转弯忽大忽小）");
                            Assert.That(footFromTop, Is.InRange(0.83f, 0.89f),
                                $"{path} 脚底基准 {footFromTop:F3} 偏离 Art.FigureFoot (0.86)");

                            if (hRatio < minGroupH) minGroupH = hRatio;
                            if (hRatio > maxGroupH) maxGroupH = hRatio;

                            if (firstFrame == null) firstFrame = px;
                            else
                            {
                                int diff = 0;
                                // 抽样比较下半身（含双脚，Unity y=0..250）确认真实迈步差异
                                for (int y = 40; y < 240; y += 2)
                                {
                                    int row = y * 512;
                                    for (int x = 128; x < 384; x += 2)
                                    {
                                        if ((px[row + x].a >= 24) != (firstFrame[row + x].a >= 24)) diff++;
                                    }
                                }
                                if (diff >= 15) changedFrames++;
                            }
                        }
                        Assert.GreaterOrEqual(changedFrames, 4,
                            $"{en}_{dir} 8 帧步态几乎无腿部运动，疑似静态平移雕像（仅 {changedFrames}/7 帧有变化）");
                    }
                    Assert.LessOrEqual(maxGroupH - minGroupH, 0.10f,
                        $"{en} 三方向（侧/正/背）身高极差过大: {minGroupH:F3}..{maxGroupH:F3}");
                }
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }
    }
}
