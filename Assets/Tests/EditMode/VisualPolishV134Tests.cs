using System.IO;
using NUnit.Framework;
using Rescue.Sim;
using UnityEngine;

namespace Rescue.Tests
{
    public sealed class VisualPolishV134Tests
    {
        [Test]
        public void HeroPortraitRectsCoverAllHeroesWithTightBounds()
        {
            Assert.GreaterOrEqual(HeroPortraitRects.Count, HeroDef.All.Length,
                "每位好汉都必须具备紧裁切立绘包围盒，避免 640×640 透明留白在 UI 卡片中缩采样锯齿");

            foreach (var d in HeroDef.All)
            {
                string key = d.Id.ToString().ToLowerInvariant();
                Assert.IsTrue(HeroPortraitRects.TryGet(key, out var r), $"缺少好汉紧裁切表项: {key}");
                Assert.Greater(r.W, 100f, $"{key} 裁切宽度异常");
                Assert.Greater(r.H, 180f, $"{key} 裁切高度异常");
                Assert.LessOrEqual(r.XMax, 640f, $"{key} xMax 越界");
                Assert.LessOrEqual(r.YMax, 640f, $"{key} yMax 越界");
                float areaRatio = (r.W * r.H) / (640f * 640f);
                Assert.Less(areaRatio, 0.55f, $"{key} 未有效裁除透明留白，占比={areaRatio:P1}");
            }
        }

        [Test]
        public void HeroPortraitRectResolveClampsAndOffsetsSafely()
        {
            var resolved = HeroPortraitRects.Resolve("wusong", 100f, 50f, 640f, 640f);
            Assert.GreaterOrEqual(resolved.X, 100f);
            Assert.GreaterOrEqual(resolved.Y, 50f);
            Assert.LessOrEqual(resolved.XMax, 740f);
            Assert.LessOrEqual(resolved.YMax, 690f);

            var fallback = HeroPortraitRects.Resolve("nonexistent_hero", 100f, 50f, 640f, 640f);
            Assert.AreEqual(100f, fallback.X);
            Assert.AreEqual(50f, fallback.Y);
            Assert.AreEqual(640f, fallback.W);
            Assert.AreEqual(640f, fallback.H);
        }

        [Test]
        public void HeroCardTierEscalatesBronzeGoldCrimsonDeterministically()
        {
            Assert.AreEqual(0, MetaGrowth.HeroCardTier(false, 1, 5, true, owned: false), "未入伙应为青铜素纹档");
            Assert.AreEqual(0, MetaGrowth.HeroCardTier(true, 40, 1, false, owned: true), "普通地煞应为青铜素纹档");
            Assert.AreEqual(1, MetaGrowth.HeroCardTier(false, 6, 3, false, owned: true), "天罡应为鎏金祥云档");
            Assert.AreEqual(2, MetaGrowth.HeroCardTier(true, 40, MetaGrowth.MaxHeroStar, false, owned: true), "5★ 满星地煞跃升朱漆红金档");
            Assert.AreEqual(2, MetaGrowth.HeroCardTier(false, 1, 1, true, owned: true), "金印圆满跃升朱漆红金档");
        }

        [Test]
        public void FirstClearL1WelcomeTicketsAndCardSkinAssetsExist()
        {
            Assert.GreaterOrEqual(MetaGrowth.FirstClearL1Tickets, 1);
            string[] skins =
            {
                "Assets/Resources/Art/skin_card_paper.png",
                "Assets/Resources/Art/skin_card_bronze.png",
                "Assets/Resources/Art/skin_card_gold.png",
                "Assets/Resources/Art/skin_card_crimson.png",
            };
            foreach (var path in skins)
                Assert.IsTrue(File.Exists(path), $"缺少统一金漆九宫格卡片皮肤: {path}");
        }
    }
}
