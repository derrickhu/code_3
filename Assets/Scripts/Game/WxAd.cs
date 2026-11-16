#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define RESCUE_WX_AD
#endif
using System;
using UnityEngine;
#if RESCUE_WX_AD
using WeChatWASM;
#endif

namespace Rescue
{
    /// <summary>
    /// 微信激励视频。八个入口各用一个广告位，流量主后台能分开看。
    /// 同时只留一个实例：换入口先拆掉上一个。multiton 必须开，否则微信只认第一次的广告位，看完不发奖。
    /// 编辑器和截图不走这里，AdStub 用演示片。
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

        /// <summary>经分场景名对应的广告位。没有这个入口时返回空串。</summary>
        public static string UnitOf(string scene)
        {
            switch (scene)
            {
                case "stamina": return Stamina;
                case "double_coin": return DoubleCoin;
                case "keep_star": return KeepStar;
                case "double_salary": return DoubleSalary;
                case "free_item": return FreeItem;
                case "lottery": return Lottery;
                case "shovel": return Shovel;
                case "rescue": return RescueSpell;
                default: return "";
            }
        }

#if RESCUE_WX_AD
        static WXRewardedVideoAd _ad;
        static string _unit;
        static Action _shown;
        static Action<bool> _closed;
        static Action _failed;
        static bool _busy;
        static bool _didShow;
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
            if (string.IsNullOrEmpty(unit))
            {
                failed?.Invoke();
                return;
            }
            if (_busy)
            {
                failed?.Invoke();
                return;
            }
            HookShow();
            try
            {
                Ensure(unit);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WxAd] create failed " + e.Message);
                failed?.Invoke();
                return;
            }
            _busy = true;
            _didShow = false;
            _awaitReturn = false;
            _resumeAt = -1f;
            _shown = shown;
            _closed = closed;
            _failed = failed;
            int gen = ++_gen;
            _ad.Show(_ => Shown(), _ => LoadThenShow(gen));
        }

        /// <summary>还没播出来就放弃。播着的广告不从这里砍。</summary>
        public static bool AbortUnshown()
        {
            if (!_busy || _didShow) return false;
            Fail(_gen);
            return true;
        }

        /// <summary>人已经回到游戏，关闭回调却没来。把这一次收掉，避免遮罩一直吃点击。</summary>
        public static void ForceEnd(bool ended)
        {
            if (!_busy) return;
            int gen = _gen;
            var closed = _closed;
            Settle(gen);
            Drop();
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

        /// <summary>multiton 实例看完一次再 show，微信经常既不播也不回调。每次现建，看完就拆。</summary>
        static void Ensure(string unit)
        {
            Drop();
            _unit = unit;
            _ad = WX.CreateRewardedVideoAd(new WXCreateRewardedVideoAdParam { adUnitId = unit, multiton = true });
            _ad.OnClose(OnClose);
            _ad.OnError(e =>
            {
                Debug.LogWarning("[WxAd] " + (e != null ? e.errCode + " " + e.errMsg : "?"));
                if (_busy && !_didShow) Fail(_gen);
            });
        }

        static void Drop()
        {
            var ad = _ad;
            _ad = null;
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

        /// <summary>还没加载好时 show 会失败，补拉一次再播。</summary>
        static void LoadThenShow(int gen)
        {
            if (!_busy || gen != _gen || _ad == null) return;
            _ad.Load(
                _ =>
                {
                    if (!_busy || gen != _gen || _ad == null) return;
                    _ad.Show(__ => Shown(), __ => Fail(gen));
                },
                _ => Fail(gen));
        }

        static void OnClose(WXRewardedVideoAdOnCloseResponse r)
        {
            if (!_busy)
            {
                Drop();
                return;
            }
            int gen = _gen;
            bool ended = r == null || r.isEnded;
            var closed = _closed;
            Settle(gen);
            closed?.Invoke(ended);
            Drop();
        }

        static void Fail(int gen)
        {
            if (!_busy || gen != _gen) return;
            var failed = _failed;
            Settle(gen);
            Drop();
            failed?.Invoke();
        }

        static void Settle(int gen)
        {
            if (!_busy || gen != _gen) return;
            _busy = false;
            _didShow = false;
            _awaitReturn = false;
            _resumeAt = -1f;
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
        public static bool AbortUnshown() => false;
        public static void ForceEnd(bool ended) { }
#endif
    }
}
