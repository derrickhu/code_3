using System.Collections.Generic;
using Gp.PublishSdk;
using NUnit.Framework;

namespace Rescue.Tests
{
    public sealed class PublishSdkIntegrationTests
    {
        sealed class MemoryStorage : IPublishStorage
        {
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
            public string GetString(string key) => Data.TryGetValue(key, out var v) ? v : null;
            public void SetString(string key, string value) => Data[key] = value ?? "";
            public void Remove(string key) => Data.Remove(key);
        }

        [SetUp]
        public void SetUp() => PublishSdk.ResetForTest();

        [TearDown]
        public void TearDown() => PublishSdk.ResetForTest();

        [Test]
        public void DualSlotStore_RotatesBackupAndRecoversCorruptedPrimary()
        {
            var store = new MemoryStorage();
            const string key = "rescue_save_v1";
            const string bak = "rescue_save_v1_bak";

            LocalDualSlotStore.WriteWithBackupRotation(store, key, bak, "{\"coins\":100,\"unlocked\":3}");
            LocalDualSlotStore.WriteWithBackupRotation(store, key, bak, "{\"coins\":240,\"unlocked\":5}");

            Assert.AreEqual("{\"coins\":240,\"unlocked\":5}", LocalDualSlotStore.ReadWithBackupFallback(store, key, bak));
            Assert.AreEqual("{\"coins\":100,\"unlocked\":3}", store.GetString(bak));

            // 模拟主槽半写损坏 → 自动无缝回退备份槽
            store.SetString(key, "{\"coins\":240,BROKEN");
            Assert.AreEqual("{\"coins\":100,\"unlocked\":3}", LocalDualSlotStore.ReadWithBackupFallback(store, key, bak));

            // 模拟一键清档 → 主备双槽一并清空
            LocalDualSlotStore.RemoveBoth(store, key, bak);
            Assert.IsNull(LocalDualSlotStore.ReadWithBackupFallback(store, key, bak));
        }

        [Test]
        public void GameManage_DualTrackGateIsFailClosedAndHonorsRemoteWhitelist()
        {
            var store = new MemoryStorage();
            bool devEnv = false;
            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = "songjiang",
                AppVersion = "1.1.1",
                Storage = store,
                IsDevtoolsProvider = () => devEnv,
                IsWeChatProvider = () => true,
                PlatformNameProvider = () => "wechat",
            });

            Assert.IsFalse(PublishSdk.Manage.GmAllowed, "默认必须 fail-closed 禁止 GM");
            Assert.IsFalse(PublishSdk.Manage.HasPermission("wipe"));

            PublishSdk.Manage.ApplyRemote(true, "global", "super_gm", "验收号", new[] { "*" }, "unionid");
            Assert.IsTrue(PublishSdk.Manage.GmAllowed);
            Assert.IsTrue(PublishSdk.Manage.HasPermission("wipe"));
            StringAssert.Contains("UnionID", PublishSdk.Manage.GmSourceSummary);

            PublishSdk.Manage.ClearRemote();
            Assert.IsFalse(PublishSdk.Manage.GmAllowed);

            devEnv = true;
            Assert.IsTrue(PublishSdk.Manage.GmAllowed);
            Assert.IsTrue(PublishSdk.Manage.HasPermission("wipe"));
        }

        [Test]
        public void FiveTapTrigger_FiresOnFifthTapWithinWindowAndResetsAfterTimeout()
        {
            var trigger = new FiveTapTrigger(5, 3f);
            Assert.IsFalse(trigger.RecordTap(10.0f));
            Assert.IsFalse(trigger.RecordTap(10.4f));
            Assert.IsFalse(trigger.RecordTap(10.8f));
            Assert.IsFalse(trigger.RecordTap(11.2f));
            Assert.IsTrue(trigger.RecordTap(11.6f));

            // 超时重置
            Assert.IsFalse(trigger.RecordTap(20.0f));
            Assert.IsFalse(trigger.RecordTap(20.5f));
            Assert.IsFalse(trigger.RecordTap(25.0f));
            Assert.IsFalse(trigger.RecordTap(25.4f));
            Assert.IsFalse(trigger.RecordTap(25.8f));
            Assert.IsFalse(trigger.RecordTap(26.2f));
            Assert.IsTrue(trigger.RecordTap(26.6f));
        }

        [Test]
        public void ComplianceAndVersionConstants_UseUnifiedPackageSingleSource()
        {
            StringAssert.Contains("抵制不良游戏", ComplianceConstants.HealthGameNotice);
            Assert.AreEqual("12+", ComplianceConstants.CadpaAge12);
            StringAssert.StartsWith("营救宋江 v", AppVersionInfo.FormatFooter("营救宋江", "SJ889900"));
            StringAssert.Contains("短码 SJ889900", AppVersionInfo.FormatFooter("营救宋江", "SJ889900"));
        }
    }
}
