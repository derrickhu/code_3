using System;
using System.IO;
using System.Reflection;
using Gp.PublishSdk;
using NUnit.Framework;
using UnityEngine;

namespace Rescue.Tests
{
    /// <summary>
    /// 《营救宋江》工作室启动 Loading 页 v2.0 与统一基础包组件（PublishLoadingView / PublishDiagnosticDialog）回归护栏。
    /// </summary>
    public sealed class LoadingScreenStandardTests
    {
        static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [Test]
        public void LoadingCoverConfig_AndSourceArt_MatchStudioStandardV2()
        {
            string cfgPath = Path.Combine(ProjectRoot, "loading-cover.json");
            Assert.IsTrue(File.Exists(cfgPath), "缺少项目根目录 loading-cover.json");
            string json = File.ReadAllText(cfgPath);

            StringAssert.Contains("\"theme\": \"gold\"", json);
            StringAssert.Contains("\"ageRating\": \"12+\"", json);
            StringAssert.Contains("\"copyrightOwner\": \"深圳幸运呱科技有限公司\"", json);
            StringAssert.Contains("\"kvPath\": \"Assets/Editor/Loading/loading_kv.jpg\"", json);
            StringAssert.Contains("\"logoPath\": \"Assets/Editor/Loading/loading_logo.png\"", json);
            StringAssert.Contains("\"barW\": 400", json);
            StringAssert.Contains("\"barH\": 12", json);
            StringAssert.Contains("\"barBottom\": 246", json);
            StringAssert.Contains("\"completeText\": \"开始游戏\"", json);
            StringAssert.Contains("\"versionSource\": \"ProjectSettings/ProjectSettings.asset\"", json);

            Assert.IsTrue(File.Exists(Path.Combine(ProjectRoot, "Assets/Editor/Loading/loading_kv.jpg")), "缺少自包含高分辨率 KV");
            Assert.IsTrue(File.Exists(Path.Combine(ProjectRoot, "Assets/Editor/Loading/loading_logo.png")), "缺少自包含清边印章 Logo");
        }

        [Test]
        public void LoadingKitResources_LoadCleanSpritesWithExpectedDimensions()
        {
            var bg = Resources.Load<Sprite>("Art/loading");
            Assert.IsNotNull(bg, "Resources/Art/loading 应可作为 Sprite 加载");
            Assert.AreEqual(1080, bg.texture.width, "启动底图宽度应为标准 1080");
            Assert.AreEqual(1920, bg.texture.height, "启动底图高度应为标准 1920");

            var fill = Resources.Load<Sprite>("Art/loading_bar_fill");
            Assert.IsNotNull(fill, "缺少团队进度填充贴图 Art/loading_bar_fill");
            Assert.Greater(fill.texture.width, 64);

            var head = Resources.Load<Sprite>("Art/loading_bar_head");
            Assert.IsNotNull(head, "缺少团队进度前端流光贴图 Art/loading_bar_head");
            Assert.Greater(head.texture.width, 32);
        }

        [Test]
        public void UnifiedPublishSdkUiComponents_MatchStudioV2Contracts()
        {
            Assert.AreEqual(1080f, PublishLoadingView.ArtW);
            Assert.AreEqual(1920f, PublishLoadingView.ArtH);
            Assert.AreEqual(600f, PublishLoadingView.DefaultBarW, "DefaultBarW 应严格等于 barW(400) × 1.5");
            Assert.AreEqual(18f, PublishLoadingView.DefaultBarH, "DefaultBarH 应严格等于 barH(12) × 1.5");
            Assert.AreEqual(369f, PublishLoadingView.DefaultBarBottom, "DefaultBarBottom 应严格等于 barBottom(246) × 1.5");
            Assert.AreEqual(40f, PublishLoadingView.DefaultVersionCenterBottom);
            StringAssert.Contains("谨防受骗上当", PublishLoadingView.HealthAdviceText);

            Assert.IsNotNull(typeof(PublishLoadingView).GetMethod("SetProgressForInspect", BindingFlags.Public | BindingFlags.Instance));
            Assert.IsNotNull(typeof(PublishLoadingView).GetMethod("HideImmediate", BindingFlags.Public | BindingFlags.Instance));
            Assert.IsNotNull(typeof(PublishDiagnosticDialog).GetMethod("Show", BindingFlags.Public | BindingFlags.Static));
        }

        [Test]
        public void GameLoadingScreenWrapper_MatchesCoordinateAndComplianceContracts()
        {
            Type loadingType = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                loadingType = asm.GetType("Rescue.LoadingScreen");
                if (loadingType != null) break;
            }
            Assert.IsNotNull(loadingType, "未找到 Rescue.LoadingScreen");

            Assert.AreEqual(1080f, GetConst<float>(loadingType, "ArtW"));
            Assert.AreEqual(1920f, GetConst<float>(loadingType, "ArtH"));
            Assert.AreEqual(600f, GetConst<float>(loadingType, "BarW"));
            Assert.AreEqual(18f, GetConst<float>(loadingType, "BarH"));
            Assert.AreEqual(369f, GetConst<float>(loadingType, "BarBottom"));
            Assert.AreEqual(40f, GetConst<float>(loadingType, "VersionCenterBottom"));

            Assert.AreEqual("深圳幸运呱科技有限公司", GetConst<string>(loadingType, "CopyrightOwner"));
            Assert.AreEqual("12+", GetConst<string>(loadingType, "AgeRatingLabel"));
            StringAssert.Contains("谨防受骗上当", GetConst<string>(loadingType, "HealthAdviceText"));

            Assert.IsNotNull(loadingType.GetMethod("SetProgressForInspect", BindingFlags.Public | BindingFlags.Instance));
            Assert.IsNotNull(loadingType.GetMethod("HideImmediate", BindingFlags.Public | BindingFlags.Instance));
        }

        static T GetConst<T>(Type t, string name)
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(f, $"缺少常量字段 {t.Name}.{name}");
            return (T)f.GetRawConstantValue();
        }
    }
}
