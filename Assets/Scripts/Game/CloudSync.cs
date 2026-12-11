using System;
using System.Collections;
using Gp.PublishSdk;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// 云存档，逻辑照花花的 CloudSyncManager。
    /// 启动先登录再拉云：云端更新就覆盖本地，本地更新才上行；
    /// 登录或拉云失败进入 cacheOnly，禁止上行，避免空档盖掉云端。
    /// 服务端 409 说明云端又更新了，改为下行覆盖。
    /// </summary>
    public sealed class CloudSync : MonoBehaviour
    {
        enum Authority { Unknown, Confirmed, CacheOnly }

        [Serializable]
        sealed class SyncMeta
        {
            public long updatedAt;
            public long baseRemote;
            public bool dirty;
        }

        public static event Action Imported;

        static CloudSync _it;
        static bool _armed;

        Authority _auth = Authority.Unknown;
        SyncMeta _m;
        bool _booted;
        bool _initDone;
        bool _ready;
        bool _syncing;
        bool _pending;
        bool _disabled;
        bool _hideHooked;
        int _fail;
        float _pushAt = -1f;
        float _retryAt = -1f;
        int _loginRetryCount;
        float _loginRetryAt = -1f;
        bool _loginRetrying;
        static readonly float[] LoginRetryDelays = { 3f, 8f, 20f, 45f };

        static CloudSync It
        {
            get
            {
                if (_it != null) return _it;
                var go = new GameObject("CloudSync");
                DontDestroyOnLoad(go);
                _it = go.AddComponent<CloudSync>();
                _it.LoadMeta();
                return _it;
            }
        }

        public static string StatusText
        {
            get
            {
                if (!_armed || _it == null) return "本地模式（双槽已保护）";
                if (_it._syncing) return "正在与云端同步...";
                if (_it._auth == Authority.CacheOnly || !_it._ready) return "离线缓存（本地双槽已保护）";
                if (_it._m != null && _it._m.dirty) return "有本地变更待同步";
                return "云端已同步";
            }
        }

        public static bool IsOnline => _armed && _it != null && _it._ready && _it._auth == Authority.Confirmed;

        public static void Startup(Action ready)
        {
            _armed = true;
            It.StartCoroutine(It.RunStartup(ready));
        }

        /// <summary>设置页「立即同步」：离线时尝试重登拉云，在线时立刻双向校准并汇报结果。</summary>
        public static void ManualSync(Action<bool, string> done)
        {
            if (Save.Volatile || Application.isBatchMode)
            {
                done?.Invoke(true, "本地验收模式已就绪");
                return;
            }
            _armed = true;
            It.StartCoroutine(It.RunManualSync(done));
        }

        /// <summary>GM 一键清档专用：强制以本地新档覆盖云端，避免清本地后重启又被旧云档拉回。</summary>
        public static void ForcePushWipe(Action<bool> done = null)
        {
            if (Save.Volatile || Application.isBatchMode)
            {
                done?.Invoke(true);
                return;
            }
            _armed = true;
            It.StartCoroutine(It.RunForceWipe(done));
        }

        public static void Touch()
        {
            if (!_armed || Save.Volatile) return;
            var s = It;
            s._m.updatedAt = Math.Max(Backend.NowMs(), s._m.updatedAt + 1);
            s._m.dirty = true;
            s.WriteMeta();
            s.Schedule("dirty");
        }

        public static void FlushNow(string reason)
        {
            if (!_armed) return;
            var s = It;
            if (!s._ready || s._auth == Authority.CacheOnly) return;
            s._pushAt = -1f;
            s.StartCoroutine(s.Push(reason, true));
        }

        IEnumerator RunStartup(Action ready)
        {
            HookHide();
            bool done = false;
            StartCoroutine(Initialize(() => done = true));
            float until = Time.realtimeSinceStartup + CloudConfig.StartupTimeout;
            while (!done && Time.realtimeSinceStartup < until) yield return null;
            if (!done)
            {
                EnterCacheOnly("startup-timeout");
                ScheduleLoginRetry();
            }
            Analytics.BindUser(_ready ? Backend.UserId : Backend.KnownUserId);
            _booted = true;
            ready?.Invoke();
        }

        IEnumerator Initialize(Action done)
        {
            string err = null;
            yield return Backend.EnsureToken(e => err = e);
            _ready = err == null && !string.IsNullOrEmpty(Backend.UserId);
            if (!_ready)
            {
                Debug.LogWarning("[CloudSync] login failed, keep local save: " + err);
                EnterCacheOnly("login-failed");
                ScheduleLoginRetry();
            }
            else
            {
                _loginRetryCount = 0;
                _loginRetryAt = -1f;
                Analytics.BindUser(Backend.UserId);
                yield return PullOnStartup();
            }

            _initDone = true;
            done();
            if (_pending && _ready)
            {
                _pending = false;
                Schedule("pending-after-init");
            }
        }

        void ScheduleLoginRetry()
        {
            if (Save.Volatile || Application.isBatchMode) return;
            if (_ready && !string.IsNullOrEmpty(Backend.UserId)) return;
            if (_loginRetryCount >= LoginRetryDelays.Length) return;
            float delay = LoginRetryDelays[_loginRetryCount];
            _loginRetryAt = Time.realtimeSinceStartup + delay;
        }

        IEnumerator RetryLoginInBackground()
        {
            _loginRetrying = true;
            _loginRetryCount++;
            string err = null;
            yield return Backend.EnsureToken(e => err = e);
            bool ok = err == null && !string.IsNullOrEmpty(Backend.UserId);
            if (ok)
            {
                _ready = true;
                _loginRetryCount = 0;
                _loginRetryAt = -1f;
                Analytics.BindUser(Backend.UserId);
                if (_auth == Authority.CacheOnly)
                    yield return PullOnStartup();
                if (_pending && _auth == Authority.Confirmed)
                {
                    _pending = false;
                    Schedule("pending-after-bg-login");
                }
            }
            else
            {
                Debug.LogWarning($"[CloudSync] background login retry {_loginRetryCount}/{LoginRetryDelays.Length} failed: {err}");
                ScheduleLoginRetry();
            }
            _loginRetrying = false;
        }

        IEnumerator PullOnStartup()
        {
            CloudReply reply = null;
            string err = null;
            yield return Backend.Call(CloudConfig.PullPath, "{}", (s, r, e) => { reply = r; err = e; });
            if (err != null)
            {
                Debug.LogWarning("[CloudSync] startup pull failed, keep local save: " + err);
                EnterCacheOnly("startup-pull-failed");
                yield break;
            }

            CloudData d = reply.data;
            bool hasLocal = Save.HasLocal;
            string raw = d != null && d.payload != null ? d.payload.save : null;
            long remoteAt = d != null ? d.updatedAt : 0L;
            if (d == null || !d.exists || string.IsNullOrEmpty(raw))
            {
                Confirm();
                if (!hasLocal) yield break;
                if (!_m.dirty) Touch();
                else Schedule("startup-no-remote");
                yield break;
            }

            if (!hasLocal || remoteAt > _m.updatedAt)
            {
                Import(remoteAt, raw, "startup");
                yield break;
            }

            Confirm();
            if (_m.updatedAt > remoteAt && !_m.dirty) Touch();
            else if (_m.dirty) Schedule("startup-local-newer");
        }

        void Schedule(string reason)
        {
            if (_auth == Authority.CacheOnly || !_initDone)
            {
                _pending = true;
                return;
            }
            if (!_ready || _disabled) return;
            float delay = _fail > 0
                ? Mathf.Min(CloudConfig.BaseDelay * Mathf.Pow(2f, _fail - 1), CloudConfig.MaxBackoff)
                : CloudConfig.Debounce;
            _pushAt = Time.realtimeSinceStartup + delay;
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (_loginRetryAt > 0f && now >= _loginRetryAt && !_loginRetrying)
            {
                _loginRetryAt = -1f;
                if (!_ready || string.IsNullOrEmpty(Backend.UserId))
                    StartCoroutine(RetryLoginInBackground());
            }
            if (_pushAt > 0f && now >= _pushAt)
            {
                _pushAt = -1f;
                StartCoroutine(Push("debounce", false));
            }
            if (_disabled && _retryAt > 0f && now >= _retryAt)
            {
                _retryAt = now + CloudConfig.RetryInterval;
                if (!_syncing && _m.dirty) StartCoroutine(Push("retry-interval", true));
            }
        }

        IEnumerator Push(string reason, bool force)
        {
            if (!_ready || (!force && _disabled)) yield break;
            if (_auth == Authority.CacheOnly || _syncing)
            {
                _pending = true;
                yield break;
            }
            if (!_m.dirty) yield break;
            string raw = Save.Raw;
            if (string.IsNullOrEmpty(raw)) yield break;

            _syncing = true;
            long sent = _m.updatedAt;
            var body = new PushBody
            {
                schemaVersion = CloudConfig.SchemaVersion,
                updatedAt = sent,
                baseRemoteUpdatedAt = _m.baseRemote,
                clientFingerprint = Fingerprint(),
                payload = new CloudPayload { save = raw }
            };
            CloudReply reply = null;
            string err = null;
            yield return Backend.Call(CloudConfig.PushPath, JsonUtility.ToJson(body), (s, r, e) => { reply = r; err = e; });

            if (err == null)
            {
                _m.baseRemote = reply.data != null && reply.data.updatedAt > 0L ? reply.data.updatedAt : sent;
                if (_m.updatedAt == sent) _m.dirty = false;
                WriteMeta();
                PlayerPrefs.Save();
                Confirm();
                _fail = 0;
                _disabled = false;
                _retryAt = -1f;
            }
            else if (reply != null && reply.code == "STALE_UPDATE" && reply.data != null && reply.data.remote != null)
            {
                CloudRemote remote = reply.data.remote;
                string meta = remote.payload != null ? remote.payload.save : null;
                _fail = 0;
                _disabled = false;
                if (string.IsNullOrEmpty(meta))
                    Debug.LogWarning("[CloudSync] STALE_UPDATE with empty remote, keep local");
                else
                {
                    Debug.LogWarning("[CloudSync] remote is newer, overwrite local");
                    Import(remote.updatedAt > 0L ? remote.updatedAt : Backend.NowMs(), meta, "stale-update");
                }
            }
            else
            {
                _fail++;
                if (_fail <= 3) Debug.LogWarning($"[CloudSync] push failed ({_fail}/{CloudConfig.MaxFail}) {reason}: {err}");
                if (_fail >= CloudConfig.MaxFail)
                {
                    _disabled = true;
                    _retryAt = Time.realtimeSinceStartup + CloudConfig.RetryInterval;
                }
                else if (_m.dirty) Schedule("retry-after-fail");
            }

            _syncing = false;
            if (_pending && !_disabled)
            {
                _pending = false;
                Schedule("pending-resume");
            }
        }

        void Import(long remoteAt, string raw, string reason)
        {
            if (!Save.ApplyCloud(raw))
            {
                Debug.LogWarning("[CloudSync] remote save rejected, keep local");
                Confirm();
                return;
            }
            _m.updatedAt = remoteAt;
            _m.baseRemote = remoteAt;
            _m.dirty = false;
            WriteMeta();
            PlayerPrefs.Save();
            Confirm();
            Debug.Log("[CloudSync] save restored from cloud reason=" + reason);
            if (_booted && Imported != null) Imported();
        }

        IEnumerator RunManualSync(Action<bool, string> done)
        {
            if (_syncing)
            {
                done?.Invoke(false, "正在同步中，请稍候");
                yield break;
            }
            if (!_ready || _auth == Authority.CacheOnly)
            {
                string err = null;
                yield return Backend.EnsureToken(e => err = e);
                _ready = err == null && !string.IsNullOrEmpty(Backend.UserId);
                if (!_ready)
                {
                    EnterCacheOnly("manual-login-failed");
                    done?.Invoke(false, "云端连接失败，已保留本地双槽存档");
                    yield break;
                }
                Analytics.BindUser(Backend.UserId);
                yield return PullOnStartup();
                if (_auth == Authority.CacheOnly)
                {
                    done?.Invoke(false, "云端拉取失败，请检查网络");
                    yield break;
                }
                if (_m.dirty) yield return Push("manual-after-pull", true);
                done?.Invoke(!_m.dirty, _m.dirty ? "云端暂不可达，已保留本地存档" : "云端存档同步成功");
                yield break;
            }

            if (_m.dirty)
            {
                yield return Push("manual", true);
                done?.Invoke(!_m.dirty, _m.dirty ? "上传失败，请稍后重试" : "云端存档同步成功");
                yield break;
            }

            yield return PullOnStartup();
            done?.Invoke(_auth == Authority.Confirmed, _auth == Authority.Confirmed ? "云端存档已是最新" : "同步异常，请稍后重试");
        }

        IEnumerator RunForceWipe(Action<bool> done)
        {
            _pushAt = -1f;
            float waitUntil = Time.realtimeSinceStartup + 4f;
            while (_syncing && Time.realtimeSinceStartup < waitUntil) yield return null;

            string err = null;
            if (!_ready || string.IsNullOrEmpty(Backend.UserId))
            {
                yield return Backend.EnsureToken(e => err = e);
                _ready = err == null && !string.IsNullOrEmpty(Backend.UserId);
            }
            if (!_ready)
            {
                done?.Invoke(false);
                yield break;
            }

            _syncing = true;
            long sent = Math.Max(Backend.NowMs(), Math.Max(_m.updatedAt, _m.baseRemote) + 1L);
            _m.updatedAt = sent;
            _m.dirty = true;
            WriteMeta();

            string raw = Save.Raw;
            var body = new PushBody
            {
                schemaVersion = CloudConfig.SchemaVersion,
                updatedAt = sent,
                baseRemoteUpdatedAt = _m.baseRemote,
                force = true,
                clientFingerprint = Fingerprint(),
                payload = new CloudPayload { save = raw }
            };
            CloudReply reply = null;
            err = null;
            yield return Backend.Call(CloudConfig.PushPath, JsonUtility.ToJson(body), (s, r, e) => { reply = r; err = e; });
            if (err == null)
            {
                long remoteAt = reply != null && reply.data != null && reply.data.updatedAt > 0L ? reply.data.updatedAt : sent;
                _m.updatedAt = remoteAt;
                _m.baseRemote = remoteAt;
                _m.dirty = false;
                _fail = 0;
                _disabled = false;
                _retryAt = -1f;
                Confirm();
                WriteMeta();
                PlayerPrefs.Save();
            }
            else
            {
                Debug.LogWarning("[CloudSync] force wipe push failed: " + err);
            }
            _syncing = false;
            done?.Invoke(err == null);
        }

        void Confirm() => _auth = Authority.Confirmed;

        void EnterCacheOnly(string reason)
        {
            if (_auth == Authority.CacheOnly) return;
            _auth = Authority.CacheOnly;
            Debug.LogWarning("[CloudSync] cacheOnly, push disabled reason=" + reason);
        }

        void HookHide()
        {
            if (_hideHooked) return;
            _hideHooked = Backend.HookHide(() =>
            {
                Analytics.OnHide("wx-hide");
                FlushNow("hide");
            });
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (!_hideHooked)
                {
                    Analytics.OnHide("app-pause");
                    FlushNow("pause");
                }
            }
            else
            {
                PublishSdk.Manage.OnForeground();
            }
        }

        void LoadMeta()
        {
            string raw = PlayerPrefs.GetString(CloudConfig.SyncMetaKey, "");
            _m = null;
            if (!string.IsNullOrEmpty(raw))
            {
                try { _m = JsonUtility.FromJson<SyncMeta>(raw); }
                catch (Exception) { _m = null; }
            }
            if (_m == null) _m = new SyncMeta();
        }

        void WriteMeta() => PlayerPrefs.SetString(CloudConfig.SyncMetaKey, JsonUtility.ToJson(_m));

        static string Fingerprint()
        {
            string s = SystemInfo.deviceModel + "|" + SystemInfo.operatingSystem;
            return s.Length > 160 ? s.Substring(0, 160) : s;
        }
    }
}
