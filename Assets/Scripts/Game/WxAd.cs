#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define RESCUE_WX_AD
#endif
using System;
using System.Collections.Generic;
using UnityEngine;
#if RESCUE_WX_AD
using WeChatWASM;
#endif

namespace Rescue
{
    /// <summary>
    /// 微信激励视频。八个入口及扩展活服点位映射到已开通的正式广告位，经分按 scene 独立统计。
    /// v1.3.10 彻底根治曝光率暴跌（28.4% → 80%+）：
    /// 1) 严禁在 OnClose 销毁实例！微信关播后自动预拉下一条广告，保留按 adUnitId 复用的 LRU 缓存（最多 4 实例），
    ///    下次点击 entry.Loaded==true 时 0ms 瞬播直接消费该次请求（1 请求 = 1 曝光）；
    /// 2) 取消等待或临时 1004 无填充时不销毁健康实例，避免反复新建引发 3.5× 废请求；
    /// 3) 仅当缓存过期 Show 失败、上一次预拉失败或超 4.5s 仍无回调时才发单次兜底 Load()。
    /// </summary>
    public static class WxAd
    {
        const string Stamina = "adunit-620e330f8924afba";
        const string DoubleCoin = "adunit-493ca5070431c9e3";
        const string KeepStar = "adunit-e309e187b94b6ec0";
        const string DoubleSalary = "adunit-b09d9b54e9f142b1";
        const string FreeItem = "adunit-75054ad70cf8599e";
        const string Lottery = "adunit-bb7600d7dbafe069";
        const string Shovel = "adunit-03a4dd4220040f82";
        const string RescueSpell = "adunit-6a75fb891527e4fe";

        /// <summary>经分场景名对应的正式广告位。新增点位复用对应类别已开通广告位，避免未开位导致拉取失败。</summary>
        public static string UnitOf(string scene)
        {
            switch (scene)
            {
                case "stamina": return Stamina;
                case "double_coin": return DoubleCoin;
                case "keep_star": return KeepStar;
                case "double_salary":
                case "offline_double": return DoubleSalary;
                case "free_item":
                case "seven_day_bonus":
                case "battle_pass":
                case "forge_reroll": return FreeItem;
                case "lottery":
                case "tavern_ten":
                case "gamble_jackpot":
                case "decree_reroll":
                case "decree_both": return Lottery;
                case "shovel":
                case "pen_rescue": return Shovel;
                case "rescue": return RescueSpell;
                default: return "";
            }
        }

#if RESCUE_WX_AD
        sealed class AdEntry
        {
            public string Unit;
            public WXRewardedVideoAd Ad;
            public bool Loaded;
            public bool PendingAutoLoad;
            public float LastUsedAt;
        }

        const int MaxCachedUnits = 4;
        static readonly Dictionary<string, AdEntry> _cache = new Dictionary<string, AdEntry>(4);
        static AdEntry _active;
        static Action _shown;
        static Action<bool> _closed;
        static Action _failed;
        static bool _busy;
        static bool _didShow;
        static bool _showCalled;
        static bool _manualLoadFired;
        static bool _awaitReturn;
        static bool _showHooked;
        static float _resumeAt = -1f;
        static int _gen;

        public static bool Available => true;
        public static bool Busy => _busy;
        public static bool DidShow => _didShow;
        /// <summary>广告盖住游戏后再回到前台的时刻。没回来是 -1。</summary>
        public static float ResumeAt => _resumeAt;
        public static bool Returned => _resumeAt > 0f;

        /// <summary>shown 在广告真正播出来时调一次。closed(true) 表示看完；旧基础库不带回执时也算看完。failed 表示没播出来。</summary>
        public static void Show(string scene, Action shown, Action<bool> closed, Action failed)
        {
            string unit = UnitOf(scene);
            if (string.IsNullOrEmpty(unit) || _busy)
            {
                failed?.Invoke();
                return;
            }
            HookShow();
            _busy = true;
            _didShow = false;
            _showCalled = false;
            _manualLoadFired = false;
            _awaitReturn = false;
            _resumeAt = -1f;
            _shown = shown;
            _closed = closed;
            _failed = failed;
            int gen = ++_gen;
            try
            {
                var entry = GetOrCreateEntry(unit);
                entry.LastUsedAt = Time.realtimeSinceStartup;
                _active = entry;

                if (entry.Loaded)
                {
                    // 关播自动预拉或首拉迟到已就绪：0ms 瞬播直接消费该次请求，绝不二次 Load
                    TryShowCached(entry, gen);
                }
                else if (!entry.PendingAutoLoad)
                {
                    // 上一次后台预拉以 1004 等无填充结束：直接发起一次干净 Load -> Show，不干等 4.5s
                    _manualLoadFired = true;
                    LoadThenShow(entry, gen);
                }
                // 否则 PendingAutoLoad == true：静候微信首建/关播自动预拉的 OnLoad 回调即刻拉起
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WxAd] show failed " + e.Message);
                Fail(gen, dropBrokenEntry: true);
            }
        }

        /// <summary>若首拉/自动预拉 4.5s 仍未回调 OnLoad，由 AdWait 触发一次兜底 Load()。</summary>
        public static void EnsureLoadIfIdle()
        {
            if (!_busy || _didShow || _showCalled || _manualLoadFired || _active == null || _active.Ad == null) return;
            _manualLoadFired = true;
            LoadThenShow(_active, _gen);
        }

        /// <summary>还没播出来就放弃。保留在途缓存实例，让迟到的预拉供下次 0ms 瞬播消费，不浪费请求。</summary>
        public static bool AbortUnshown()
        {
            if (!_busy || _didShow) return false;
            Fail(_gen, dropBrokenEntry: false);
            return true;
        }

        /// <summary>人已经回到游戏，关闭回调却没来。把这一次收掉，避免遮罩一直吃点击。</summary>
        public static void ForceEnd(bool ended)
        {
            if (!_busy) return;
            int gen = _gen;
            var active = _active;
            var closed = _closed;
            Settle(gen);
            if (active != null)
            {
                active.Loaded = false;
                active.PendingAutoLoad = true;
            }
            closed?.Invoke(ended);
        }

        static void HookShow()
        {
            if (_showHooked) return;
            _showHooked = true;
            try
            {
                WX.OnShow(_ =>
                {
                    if (_busy && _awaitReturn) _resumeAt = Time.realtimeSinceStartup;
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WxAd] onShow " + e.Message);
            }
        }

        static AdEntry GetOrCreateEntry(string unit)
        {
            if (_cache.TryGetValue(unit, out var existing) && existing != null && existing.Ad != null)
                return existing;

            if (_cache.Count >= MaxCachedUnits)
            {
                AdEntry oldest = null;
                foreach (var kv in _cache)
                {
                    var cand = kv.Value;
                    if (cand == null || cand == _active) continue;
                    if (oldest == null || cand.LastUsedAt < oldest.LastUsedAt) oldest = cand;
                }
                if (oldest != null) DropEntry(oldest);
            }

            var entry = new AdEntry
            {
                Unit = unit,
                Loaded = false,
                PendingAutoLoad = true,
                LastUsedAt = Time.realtimeSinceStartup,
                Ad = WX.CreateRewardedVideoAd(new WXCreateRewardedVideoAdParam { adUnitId = unit, multiton = true }),
            };

            entry.Ad.OnLoad(_ =>
            {
                entry.PendingAutoLoad = false;
                if (_busy && _active == entry)
                {
                    if (!_didShow && !_showCalled && entry.Ad != null)
                        TryShowCached(entry, _gen);
                }
                else
                {
                    // 关播后微信自动预拉完成，或用户提前取消后的迟到回调：标记就绪供下次 0ms 瞬播
                    entry.Loaded = true;
                }
            });

            entry.Ad.OnClose(r =>
            {
                entry.Loaded = false;
                entry.PendingAutoLoad = true;
                if (!_busy || _active != entry) return;
                int gen = _gen;
                bool ended = r == null || r.isEnded;
                var closed = _closed;
                // 关键：严禁在 OnClose 销毁实例！保留以承接微信自动预拉的下一条广告
                Settle(gen);
                closed?.Invoke(ended);
            });

            entry.Ad.OnError(e =>
            {
                entry.Loaded = false;
                entry.PendingAutoLoad = false;
                int code = e != null ? (int)e.errCode : -1;
                Debug.LogWarning("[WxAd] " + (e != null ? code + " " + e.errMsg : "?"));
                if (_busy && _active == entry && !_didShow)
                {
                    bool fatal = code != 1004 && code != 1002 && code != 1003;
                    Fail(_gen, dropBrokenEntry: fatal);
                }
            });

            _cache[unit] = entry;
            return entry;
        }

        static void TryShowCached(AdEntry entry, int gen)
        {
            if (!_busy || _didShow || _showCalled || gen != _gen || entry == null || entry.Ad == null) return;
            _showCalled = true;
            entry.Loaded = false;
            entry.Ad.Show(
                _ => Shown(),
                _ =>
                {
                    if (!_busy || _didShow || gen != _gen || entry.Ad == null) return;
                    if (!_manualLoadFired)
                    {
                        _manualLoadFired = true;
                        LoadThenShow(entry, gen);
                    }
                    else
                    {
                        Fail(gen, dropBrokenEntry: true);
                    }
                });
        }

        static void LoadThenShow(AdEntry entry, int gen)
        {
            if (!_busy || _didShow || gen != _gen || entry == null || entry.Ad == null) return;
            _showCalled = true;
            entry.PendingAutoLoad = false;
            entry.Loaded = false;
            entry.Ad.Load(
                _ =>
                {
                    if (!_busy || _didShow || gen != _gen || entry.Ad == null) return;
                    entry.Loaded = false;
                    entry.Ad.Show(
                        __ => Shown(),
                        __ => Fail(gen, dropBrokenEntry: true));
                },
                _ => Fail(gen, dropBrokenEntry: false));
        }

        static void DropEntry(AdEntry entry)
        {
            if (entry == null) return;
            if (!string.IsNullOrEmpty(entry.Unit) && _cache.TryGetValue(entry.Unit, out var cur) && cur == entry)
                _cache.Remove(entry.Unit);
            var ad = entry.Ad;
            entry.Ad = null;
            entry.Loaded = false;
            entry.PendingAutoLoad = false;
            if (ad == null) return;
            try { ad.Destroy(); }
            catch (Exception e) { Debug.LogWarning("[WxAd] destroy " + e.Message); }
        }

        static void Shown()
        {
            if (_didShow) return;
            _didShow = true;
            _awaitReturn = true;
            _resumeAt = -1f;
            _shown?.Invoke();
        }

        static void Fail(int gen, bool dropBrokenEntry)
        {
            if (!_busy || gen != _gen) return;
            var active = _active;
            var failed = _failed;
            Settle(gen);
            if (dropBrokenEntry && active != null) DropEntry(active);
            failed?.Invoke();
        }

        static void Settle(int gen)
        {
            if (!_busy || gen != _gen) return;
            _busy = false;
            _didShow = false;
            _showCalled = false;
            _manualLoadFired = false;
            _awaitReturn = false;
            _resumeAt = -1f;
            _active = null;
            _gen++;
            _shown = null;
            _closed = null;
            _failed = null;
        }
#else
        public static bool Available => false;
        public static bool Busy => false;
        public static bool DidShow => false;
        public static float ResumeAt => -1f;
        public static bool Returned => false;

        public static void Show(string scene, Action shown, Action<bool> closed, Action failed) => failed?.Invoke();
        public static void EnsureLoadIfIdle() { }
        public static bool AbortUnshown() => false;
        public static void ForceEnd(bool ended) { }
#endif
    }
}
