using System;
using System.Collections;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// 微信游戏圈数据同步服务：
    /// 调用 wx.getGameClubData 一次拉取 type 1(入圈时间)、4(当日点赞)、5(当日评论)、6(当日发帖)，
    /// 经云函数 /gameclub/sync 用 session_key 解密后写入 Save.D.club，驱动入圈礼、累计链与日常任务。
    /// </summary>
    public sealed class GameClubService : MonoBehaviour
    {
        static readonly int[] SyncTypes = { 1, 4, 5, 6 };

        [Serializable]
        sealed class SyncBody
        {
            public string encryptedData;
            public string iv;
        }

        static GameClubService _it;
        static bool _bgHooked;
        static bool _syncing;
        static bool _resyncQueued;

        public static event Action Synced;
        public static bool IsSyncing => _syncing;

        static GameClubService It
        {
            get
            {
                if (_it != null) return _it;
                var go = new GameObject("GameClubService");
                DontDestroyOnLoad(go);
                _it = go.AddComponent<GameClubService>();
                return _it;
            }
        }

        /// <summary>主界面挂载时注册切回前台自动同步钩子（仅真实微信环境生效）。</summary>
        public static void EnsureBackgroundHook()
        {
            if (!WxSession.InWeChat || WxSession.Devtools || _bgHooked) return;
            _bgHooked = true;
            WxSession.Shown += () =>
            {
                if (Save.D == null) return;
                if (Save.D.club.seen != 0 || Save.D.club.joined != 0 || GameClubPanel.Active != null)
                    Sync(false, null);
            };
            if (Save.D != null && (Save.D.club.seen != 0 || Save.D.club.joined != 0))
                Sync(false, null);
        }

        /// <summary>真机点「去完成」时先主动查一次最新游戏圈数据；仍未达标再执行回调提示跳转。</summary>
        public static bool TryManualSync(Action onStillIncomplete)
        {
            if (!WxSession.InWeChat || WxSession.Devtools) return false;
            int before = Save.ClubClaimableCount;
            Sync(true, (_, __) =>
            {
                if (Save.ClubClaimableCount <= before)
                    onStillIncomplete?.Invoke();
            });
            return true;
        }

        public static void Sync(bool interactivePrivacy, Action<bool, string> done)
        {
            if (!WxSession.InWeChat || WxSession.Devtools)
            {
                done?.Invoke(false, null);
                return;
            }
            It.StartCoroutine(It.SyncRoutine(interactivePrivacy, done));
        }

        IEnumerator SyncRoutine(bool interactivePrivacy, Action<bool, string> done)
        {
            if (_syncing)
            {
                _resyncQueued = true;
                done?.Invoke(false, null);
                yield break;
            }
            _syncing = true;
            bool anyChanged = false;
            string lastErr = null;
            try
            {
                do
                {
                    _resyncQueued = false;
                    if (!WxSession.WxPrivacyOk && !WxSession.PrivacyAgreed)
                    {
                        if (!interactivePrivacy)
                        {
                            lastErr = "需同意隐私协议后才能同步游戏圈";
                            break;
                        }
                        bool settled = false, agreed = false;
                        WxSession.AllowPrivacyRetry();
                        WxSession.EnsurePrivacy(ok => { agreed = ok; settled = true; });
                        float privacyUntil = Time.realtimeSinceStartup + 20f;
                        while (!settled && Time.realtimeSinceStartup < privacyUntil) yield return null;
                        if (!agreed)
                        {
                            lastErr = "需同意隐私协议后才能同步游戏圈";
                            break;
                        }
                    }

                    bool sessBack = false, sessOk = true;
                    WxSession.CheckSession(ok => { sessOk = ok; sessBack = true; });
                    float sessUntil = Time.realtimeSinceStartup + 3f;
                    while (!sessBack && Time.realtimeSinceStartup < sessUntil) yield return null;
                    if (!sessOk)
                    {
                        Backend.ClearToken();
                        string preErr = null;
                        yield return Backend.EnsureToken(e => preErr = e);
                        if (preErr != null) { lastErr = preErr; break; }
                    }

                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        string enc = null, iv = null, wxErr = null;
                        bool back = false;
                        WxSession.GameClubData(SyncTypes, (e, i, x) => { enc = e; iv = i; wxErr = x; back = true; });
                        float until = Time.realtimeSinceStartup + CloudConfig.RequestTimeoutSec;
                        while (!back && Time.realtimeSinceStartup < until) yield return null;
                        if (!back || wxErr != null)
                        {
                            lastErr = !back ? "getGameClubData timeout" : wxErr;
                            if (wxErr != null)
                            {
                                Debug.LogWarning("[GameClub] getGameClubData: " + wxErr);
                                if (interactivePrivacy && (wxErr.IndexOf("auth deny", StringComparison.OrdinalIgnoreCase) >= 0
                                    || wxErr.IndexOf("authorize", StringComparison.OrdinalIgnoreCase) >= 0))
                                {
                                    Ui.Toast("请在设置中允许读取游戏圈数据后领奖");
                                    WxSession.OpenWxSetting();
                                }
                            }
                            break;
                        }

                        long httpStatus = 0;
                        CloudReply reply = null;
                        string callErr = null;
                        string json = JsonUtility.ToJson(new SyncBody { encryptedData = enc, iv = iv });
                        yield return Backend.Call(CloudConfig.GameClubSyncPath, json, (s, r, e) =>
                        {
                            httpStatus = s;
                            reply = r;
                            callErr = e;
                        });

                        if (callErr == null && reply != null && reply.data != null)
                        {
                            lastErr = null;
                            var d = reply.data;
                            int beforeClaimable = Save.ClubClaimableCount;
                            if (Save.SyncClub(d.joined, d.dayLikes, d.dayComments, d.dayPosts))
                            {
                                anyChanged = true;
                                Synced?.Invoke();
                                if (GameClubPanel.Active != null && Save.ClubClaimableCount > beforeClaimable)
                                    Ui.Toast("已同步微信游戏圈进度，快领取赏赐吧！");
                            }
                            break;
                        }

                        string code = reply != null ? reply.code : null;
                        bool stale = code == "NO_WX_SESSION" || code == "DECRYPT_FAIL" || httpStatus == 400;
                        if (!stale || attempt > 0)
                        {
                            lastErr = callErr;
                            if (callErr != null) Debug.LogWarning("[GameClub] sync failed: " + callErr);
                            break;
                        }

                        Backend.ClearToken();
                        string loginErr = null;
                        yield return Backend.EnsureToken(e => loginErr = e);
                        if (loginErr != null) { lastErr = loginErr; break; }
                    }
                } while (_resyncQueued);
            }
            finally
            {
                _syncing = false;
            }
            done?.Invoke(anyChanged, lastErr);
        }
    }
}
