#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define RESCUE_WX
#endif
using System;
using System.Collections;
using System.Threading.Tasks;
using Gp.PublishSdk;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// 统一基础能力底座（com.gp.publish-sdk）极薄业务接入桥：
    /// - 显式强引用并注册 WxRuntimeDriver，彻底避免 WeChat IL2CPP 构建被 UnityLinker 裁剪；
    /// - 初始化统一包（PublishAuthClient / CloudBaseHttpClient / PublishAnalyticsClient / GameManageClient）；
    /// - 兼容 songjiang-api 独立托管 session_key（游戏圈解密 + 现有云存档），登录后同步会话并输出标准 [Identity] 日志。
    /// </summary>
    public static class PublishBridge
    {
        static bool _inited;

        public static bool Initialized => _inited;

        public static void Init()
        {
            if (_inited) return;
            _inited = true;

#if RESCUE_WX
            // 建立显式强引用防止 UnityLinker 裁剪 Gp.PublishSdk.WeChat 程序集
            Gp.PublishSdk.WeChat.WxRuntimeDriver.EnsureRegistered();
#endif

            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = CloudConfig.GameKey,
                AppVersion = AppVersionInfo.RawVersion,
                PrimaryOrigin = PublishSdkConfig.DefaultCloudBaseOrigin,
                FallbackOrigin = PublishSdkConfig.FallbackCloudBaseOrigin,
                ManageIdentityCacheKey = CloudConfig.ManageIdentityKey,
                IsDevtoolsProvider = () => Gm.IsDevEnv,
                IsWeChatProvider = () => WxSession.InWeChat,
                PlatformNameProvider = DetectPlatformName,
                UserIdProvider = () => Backend.KnownUserId,
                OpenIdProvider = () => Backend.KnownOpenId,
                UnionIdProvider = () => Backend.UnionId,
                EnsureIdentityAsync = EnsureIdentityForManageAsync,
            });

            string cachedUid = Backend.WarmupCachedUserId();
            if (!string.IsNullOrEmpty(cachedUid))
            {
                Analytics.SeedCachedUser(cachedUid);
            }

            if (!Application.isEditor && !Application.isBatchMode)
            {
                PublishSdk.Analytics.InstallUnityErrorHook();
            }
        }

        /// <summary>将 songjiang-api 换取的会话同步回统一包单一身份源，并触发标准 [Identity] 日志与旁路 GameManage 同步。</summary>
        public static void SyncIdentity(
            string userId,
            string platform,
            string openId,
            string unionId,
            string token,
            long expiresAt,
            string source)
        {
            Init();
            if (string.IsNullOrEmpty(userId)) return;

            string normPlatform = platform == "wx" ? "wechat"
                : (platform == "dy" ? "douyin" : (string.IsNullOrEmpty(platform) ? DetectPlatformName() : platform));

            var session = new PublishSession
            {
                gameKey = CloudConfig.GameKey,
                platform = normPlatform,
                userId = userId,
                openId = !string.IsNullOrEmpty(openId) ? openId : StripPrefix(userId),
                unionId = unionId ?? "",
                unionReady = !string.IsNullOrEmpty(unionId),
                token = token ?? "",
                expiresAt = expiresAt,
            };

            PublishAuthClient.SyncSession(session, persist: true);
            PublishAuthClient.LogIdentity(string.IsNullOrEmpty(source) ? "login" : source, session);
            Analytics.SyncResolvedUser(userId);

            if (!Save.Volatile && !Application.isBatchMode)
            {
                PublishSdk.Manage.OnAccountResolved(userId);
            }
        }

        static Task EnsureIdentityForManageAsync(bool forceRefresh)
        {
            var tcs = new TaskCompletionSource<bool>();
            if (!Application.isPlaying)
            {
                tcs.TrySetResult(false);
                return tcs.Task;
            }
            PublishCoroutineRunner.Run(EnsureIdentityRoutine(forceRefresh, tcs));
            return tcs.Task;
        }

        static IEnumerator EnsureIdentityRoutine(bool forceRefresh, TaskCompletionSource<bool> tcs)
        {
            string err = null;
            yield return Backend.EnsureToken(e => err = e, forceRefresh);
            tcs.TrySetResult(err == null && !string.IsNullOrEmpty(Backend.UserId));
        }

        static string DetectPlatformName()
        {
#if RESCUE_WX
            return "wechat";
#elif MINIGAME_SUBPLATFORM_DOUYIN
            return "douyin";
#else
            return Application.isEditor ? "editor" : "h5";
#endif
        }

        static string StripPrefix(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return "";
            int idx = userId.IndexOf(':');
            return idx >= 0 && idx + 1 < userId.Length ? userId.Substring(idx + 1) : userId;
        }
    }
}
