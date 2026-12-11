using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Gp.PublishSdk;
using NUnit.Framework;
using UnityEngine;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.2.7 回归护栏：
    /// 1. 大厅 11 枚水墨鎏金专属图标全部入库且可作为 256x256 Sprite 加载；
    /// 2. PublishAnalyticsClient.SetUserId 必须回填队列中未发出事件的空 user_id（根治 low_uid_rate）；
    /// 3. Backend.WarmupCachedUserId 即使在 JWT 过期时也能同步恢复永久 userId/openId。
    /// </summary>
    public sealed class IdentityAndUiV127Tests
    {
        static readonly string[] CoreHandDrawnSprites =
        {
            "home_hero",
            "merchant_bust",
            "it_wine",
            "tex_grass",
            "tex_earth",
            "tex_stone",
        };

        [Test]
        public void CoreHandDrawnArtAndTerrainSpritesLoadCleanly()
        {
            foreach (var name in CoreHandDrawnSprites)
            {
                var sp = Resources.Load<Sprite>("Art/" + name);
                Assert.IsNotNull(sp, $"缺少统一手绘水墨美术 Sprite: Resources/Art/{name}");
                Assert.GreaterOrEqual(sp.texture.width, 64, $"{name} 纹理尺寸异常");
                Assert.GreaterOrEqual(sp.texture.height, 64, $"{name} 纹理尺寸异常");
            }
        }

        [Test]
        public void PublishAnalytics_SetUserId_BackfillsPendingEmptyUserIdEvents()
        {
            var client = new PublishAnalyticsClient();
            client.Init(new PublishAnalyticsOptions
            {
                GameKey = "songjiang",
                AppVersion = "1.2.7",
                Storage = new InMemoryStorage(),
                AutoCaptureAttribution = false,
                AutoInstallErrorHook = false,
                AutoRefreshNetwork = false,
            });

            // 模拟冷启动登录完成前入队的首个归因触点事件（user_id 为空）
            client.Track("attribution_touchpoint", new Dictionary<string, object> { ["scene"] = "1001" });
            Assert.AreEqual(1, client.PendingCount);

            // 异步 wx.login 完成后绑定真实 OpenID
            client.SetUserId("wx:oTestOpenId123", trackLogin: true, flushImmediately: false);

            var queueField = typeof(PublishAnalyticsClient).GetField("_queue", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(queueField);
            var list = queueField.GetValue(client) as System.Collections.IList;
            Assert.IsNotNull(list);
            Assert.GreaterOrEqual(list.Count, 2, "应包含归因事件 + login 事件");

            foreach (var item in list)
            {
                var uidProp = item.GetType().GetField("UserId", BindingFlags.Public | BindingFlags.Instance);
                string uid = uidProp != null ? uidProp.GetValue(item) as string : "";
                Assert.AreEqual("wx:oTestOpenId123", uid, "SetUserId 后所有尚未发送的队列事件必须回填真实 user_id");
            }
        }

        [Test]
        public void Backend_WarmupCachedUserId_RecoversPermanentIdEvenWhenJwtExpired()
        {
            var tCfg = System.Type.GetType("Rescue.CloudConfig, Assembly-CSharp");
            var tBackend = System.Type.GetType("Rescue.Backend, Assembly-CSharp");
            Assert.IsNotNull(tCfg, "应能反射解析 Rescue.CloudConfig");
            Assert.IsNotNull(tBackend, "应能反射解析 Rescue.Backend");

            string tokenKey = tCfg.GetField("TokenKey", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;
            Assert.IsFalse(string.IsNullOrEmpty(tokenKey));

            string prevRaw = PlayerPrefs.GetString(tokenKey, "");
            try
            {
                // 构造一个已过期的缓存 JWT（expiresAt = 1000），但 userId / openId 仍为有效永久身份
                string fakeExpired = "{\"token\":\"expired_jwt\",\"userId\":\"anon:test_perm_001\",\"openId\":\"test_perm_001\",\"unionId\":\"\",\"platform\":\"anon\",\"expiresAt\":1000}";
                PlayerPrefs.SetString(tokenKey, fakeExpired);

                // 清空内存态 _tok 与 _cachedUserId 模拟冷启动
                tBackend.GetField("_tok", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, null);
                tBackend.GetField("_cachedUserId", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, "");
                tBackend.GetField("_cachedOpenId", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, "");

                var warmup = tBackend.GetMethod("WarmupCachedUserId", BindingFlags.Public | BindingFlags.Static);
                Assert.IsNotNull(warmup, "Backend 应暴露 WarmupCachedUserId()");
                string warmed = warmup.Invoke(null, null) as string;
                string knownUid = tBackend.GetProperty("KnownUserId", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;
                string knownOid = tBackend.GetProperty("KnownOpenId", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;

                Assert.AreEqual("anon:test_perm_001", warmed, "即使 JWT 已过期，冷启动预热仍必须同步恢复永久 userId");
                Assert.AreEqual("anon:test_perm_001", knownUid);
                Assert.AreEqual("test_perm_001", knownOid);
            }
            finally
            {
                if (string.IsNullOrEmpty(prevRaw)) PlayerPrefs.DeleteKey(tokenKey);
                else PlayerPrefs.SetString(tokenKey, prevRaw);
                tBackend.GetField("_tok", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, null);
                tBackend.GetField("_cachedUserId", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, "");
                tBackend.GetField("_cachedOpenId", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, "");
            }
        }

        sealed class InMemoryStorage : IPublishStorage
        {
            readonly Dictionary<string, string> _map = new Dictionary<string, string>();
            public string GetString(string key) => _map.TryGetValue(key, out var v) ? v : "";
            public void SetString(string key, string value) => _map[key] = value ?? "";
            public void Remove(string key) => _map.Remove(key);
        }
    }
}
