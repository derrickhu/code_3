using System;
using System.Collections.Generic;
using Gp.PublishSdk;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// 经分业务薄适配层：全量委托统一包 com.gp.publish-sdk 的 PublishSdk.Analytics（PublishAnalyticsClient v0.4），
    /// 不再重复维护域名、队列、信封与 HTTP 上报。编辑器与批量截图模式保持静默。
    /// </summary>
    public static class Analytics
    {
        static bool _ready;
        static bool _sessionStarted;
        static string _userId = "";
        static int _levelId;
        static string _levelName = "";
        static float _levelAt;
        static bool _levelOpen;
        static float _lastEndAt = -10f;
        static float _hideAt = -1f;
        static bool _attributionSent;
        static Pump _pump;

        static bool Silent => Application.isEditor || Application.isBatchMode || Save.Volatile;

        public static void Begin() => BindUser(Backend.KnownUserId);

        /// <summary>冷启动零毫秒同步注入本地缓存 OpenID，提前回填首个归因事件，避免 user_id 为空。</summary>
        public static void SeedCachedUser(string userId)
        {
            if (Silent || string.IsNullOrEmpty(userId)) return;
            Ensure();
            if (string.IsNullOrEmpty(_userId))
            {
                _userId = userId;
                PublishSdk.Analytics.SetUserId(_userId, trackLogin: false, flushImmediately: false);
            }
        }

        /// <summary>任意异步登录/重连/后台补登拿到真实 userId 后立刻回填经分，杜绝匿名会话残留。</summary>
        public static void SyncResolvedUser(string userId)
        {
            if (Silent || string.IsNullOrEmpty(userId)) return;
            Ensure();
            if (_userId == userId) return;
            _userId = userId;
            PublishSdk.Analytics.SetUserId(_userId, trackLogin: _sessionStarted, flushImmediately: _sessionStarted);
        }

        /// <summary>云登录结束后调用：严格遵守 SetUserId → TrackSessionStart 时序。</summary>
        public static void BindUser(string userId)
        {
            Ensure();
            if (Silent)
            {
                _sessionStarted = true;
                return;
            }

            string effectiveId = !string.IsNullOrEmpty(userId) ? userId : Backend.KnownUserId;
            if (!string.IsNullOrEmpty(effectiveId) && _userId != effectiveId)
            {
                _userId = effectiveId;
                PublishSdk.Analytics.SetUserId(_userId, trackLogin: true, flushImmediately: false);
            }
            if (_sessionStarted)
            {
                Flush();
                return;
            }
            _sessionStarted = true;
            PublishSdk.Analytics.TrackSessionStart("main_boot", string.IsNullOrEmpty(_userId) ? "anon" : "ok");
            Flush();
        }

        /// <summary>归因触点埋点：委托统一包 CaptureLaunchAttribution，消除 missing_attribution 盲区。</summary>
        public static void Attribution(string source, int wxScene, string inviter, string shareScene, int heroId = -1, int heroStar = 0)
        {
            Ensure();
            if (Silent || !_sessionStarted) return;
            if (_attributionSent && (string.IsNullOrEmpty(source) || source == "organic")) return;
            bool isReengage = _attributionSent;
            _attributionSent = true;

            var opts = new PublishLaunchOptions
            {
                Scene = wxScene > 0 ? wxScene.ToString() : "",
                Query = new Dictionary<string, string>(),
            };
            if (!string.IsNullOrEmpty(source) && source != "organic") opts.Query["source"] = source;
            if (!string.IsNullOrEmpty(inviter)) opts.Query["inviter"] = inviter;
            if (!string.IsNullOrEmpty(shareScene)) opts.Query["share_scene"] = shareScene;
            if (heroId >= 0) opts.Query["hero"] = heroId.ToString();
            if (heroStar > 0) opts.Query["star"] = heroStar.ToString();
            PublishSdk.Analytics.CaptureLaunchAttribution(opts, isReengage);
            Flush();
        }

        public static void OnResume()
        {
            if (!_ready || Silent) return;
            long bgMs = _hideAt > 0f ? Mathf.Max(0, Mathf.RoundToInt((Time.realtimeSinceStartup - _hideAt) * 1000f)) : 0L;
            _hideAt = -1f;
            if (bgMs > 0L) PublishSdk.Analytics.TrackAppShow(bgMs);
        }

        public static void ShareTrigger(string scene)
        {
            if (Silent || !_sessionStarted) return;
            string sc = string.IsNullOrEmpty(scene) ? "menu" : scene;
            PublishSdk.Analytics.TrackShare(sc, new Dictionary<string, object> { ["stage"] = "trigger" });
            Flush();
        }

        public static void ShareReturn(string scene, bool ok)
        {
            if (Silent || !_sessionStarted) return;
            Track("share", new Dictionary<string, object>
            {
                ["scene"] = string.IsNullOrEmpty(scene) ? "menu" : scene,
                ["success"] = ok,
            }, true);
        }

        /// <summary>工作室跨游矩阵互推曝光。</summary>
        public static void CrossPromoExpose(string targetGame, string slotId, string creativeId)
        {
            if (Silent || !_sessionStarted) return;
            Track("cross_promo_expose", new Dictionary<string, object>
            {
                ["target_game"] = targetGame ?? "",
                ["slot_id"] = slotId ?? "",
                ["creative_id"] = creativeId ?? "",
                ["from_game"] = CloudConfig.GameKey,
            });
        }

        /// <summary>工作室跨游矩阵互推点击（立即 Flush，防切出小程序丢埋点）。</summary>
        public static void CrossPromoClick(string targetGame, string slotId, string creativeId, string action)
        {
            if (Silent || !_sessionStarted) return;
            Track("cross_promo_click", new Dictionary<string, object>
            {
                ["target_game"] = targetGame ?? "",
                ["slot_id"] = slotId ?? "",
                ["creative_id"] = creativeId ?? "",
                ["action"] = action ?? "jump",
                ["from_game"] = CloudConfig.GameKey,
            }, true);
        }

        public static void ClubOpen()
        {
            if (Silent || !_sessionStarted) return;
            Track("club_open", new Dictionary<string, object>
            {
                ["joined"] = Save.D != null && Save.D.club != null && Save.D.club.joined != 0,
            });
        }

        public static void ClubClaim(int taskIdx)
        {
            if (Silent || !_sessionStarted) return;
            Track("club_claim", new Dictionary<string, object> { ["task_idx"] = taskIdx }, true);
        }

        public static void DecreePick(string name, bool both)
        {
            if (Silent || !_sessionStarted) return;
            Track("decree_pick", new Dictionary<string, object>
            {
                ["decree"] = name ?? "",
                ["both"] = both,
                ["level_id"] = _levelId,
            });
        }

        public static void BattleSpeed(float speed)
        {
            if (Silent || !_sessionStarted) return;
            Track("battle_speed", new Dictionary<string, object>
            {
                ["speed_x10"] = Mathf.RoundToInt(speed * 10f),
                ["level_id"] = _levelId,
            });
        }

        public static void BattleGamble(int tier, int cost, bool hitPity)
        {
            if (Silent || !_sessionStarted) return;
            Track("battle_gamble", new Dictionary<string, object>
            {
                ["tier"] = tier,
                ["cost"] = cost,
                ["pity"] = hitPity,
                ["level_id"] = _levelId,
            });
        }

        public static void BattleComboUlt(int comboId, string comboName, int hits)
        {
            if (Silent || !_sessionStarted) return;
            Track("battle_combo_ult", new Dictionary<string, object>
            {
                ["combo_id"] = comboId,
                ["combo_name"] = comboName ?? "",
                ["hits"] = hits,
                ["level_id"] = _levelId,
            }, true);
        }

        public static void SocialBorrow(int heroId, int star, string source)
        {
            if (Silent || !_sessionStarted) return;
            Track("social_borrow_hero", new Dictionary<string, object>
            {
                ["hero_id"] = heroId,
                ["star"] = star,
                ["source"] = source ?? "",
            }, true);
        }

        public static void LiveOpsClaim(string module, string rewardId, bool isAd)
        {
            if (Silent || !_sessionStarted) return;
            Track("liveops_claim", new Dictionary<string, object>
            {
                ["module"] = module ?? "",
                ["reward_id"] = rewardId ?? "",
                ["is_ad"] = isAd,
            }, true);
        }

        public static void TiangangToggle(bool on)
        {
            if (Silent || !_sessionStarted) return;
            Track("tiangang_toggle", new Dictionary<string, object> { ["enabled"] = on });
        }

        public static void IntroShow(int levelId, string name)
        {
            if (Silent || !_sessionStarted) return;
            Track("level_intro", new Dictionary<string, object>
            {
                ["level_id"] = levelId,
                ["level_name"] = name ?? "",
            }, true);
        }

        public static void TutorialStep(string step)
        {
            if (Silent || !_sessionStarted || string.IsNullOrEmpty(step)) return;
            PublishSdk.Analytics.TrackTutorialStep(step, new Dictionary<string, object>
            {
                ["step"] = step,
                ["level_id"] = _levelId,
            }, dedupeOnce: false);
            Flush();
        }

        public static void LoreEvent(int chapterId, string action, bool solved)
        {
            if (Silent || !_sessionStarted) return;
            Track("shuihu_lore", new Dictionary<string, object>
            {
                ["chapter_id"] = chapterId,
                ["action"] = action ?? "",
                ["solved"] = solved,
            }, true);
        }

        public static void LevelStart(int levelId, string name)
        {
            if (Silent || !_sessionStarted) return;
            if (_levelOpen) LevelFail("quit", 0, 0);
            _levelOpen = true;
            _levelId = levelId;
            _levelName = name ?? "";
            _levelAt = Time.realtimeSinceStartup;
            PublishSdk.Analytics.TrackLevelStart(levelId.ToString(), new Dictionary<string, object>
            {
                ["level_id"] = levelId,
                ["level_name"] = _levelName,
                ["mode"] = "chapter",
            });
            Flush();
        }

        public static void LevelClear(int wave, int kills)
        {
            if (Silent || !_sessionStarted || !_levelOpen) return;
            _levelOpen = false;
            long durMs = Mathf.Max(0, Mathf.RoundToInt((Time.realtimeSinceStartup - _levelAt) * 1000f));
            PublishSdk.Analytics.TrackLevelClear(_levelId.ToString(), durMs, new Dictionary<string, object>
            {
                ["level_id"] = _levelId,
                ["level_name"] = _levelName,
                ["mode"] = "chapter",
                ["wave"] = wave,
                ["kills"] = kills,
            });
            Flush();
        }

        public static void LevelFail(string reason, int wave, int kills)
        {
            if (Silent || !_sessionStarted || !_levelOpen) return;
            _levelOpen = false;
            long durMs = Mathf.Max(0, Mathf.RoundToInt((Time.realtimeSinceStartup - _levelAt) * 1000f));
            PublishSdk.Analytics.TrackLevelFail(_levelId.ToString(), string.IsNullOrEmpty(reason) ? "lose" : reason, durMs, new Dictionary<string, object>
            {
                ["level_id"] = _levelId,
                ["level_name"] = _levelName,
                ["mode"] = "chapter",
                ["wave"] = wave,
                ["kills"] = kills,
            });
            Flush();
        }

        /// <summary>商店买、看广告白拿、抽奖抽中。how 是 coin / ad / lotto / refund。</summary>
        public static void ShopBuy(string item, string how, int price)
        {
            if (Silent || !_sessionStarted) return;
            Track("shop_buy", new Dictionary<string, object>
            {
                ["item"] = item ?? "",
                ["how"] = how ?? "",
                ["price"] = price,
            });
        }

        /// <summary>开局带了什么：被动、主动、兵器。</summary>
        public static void Loadout(string passives, string actives, int armed)
        {
            if (Silent || !_sessionStarted) return;
            Track("battle_loadout", new Dictionary<string, object>
            {
                ["passives"] = passives ?? "",
                ["actives"] = actives ?? "",
                ["armed"] = armed,
                ["level_id"] = _levelId,
            });
        }

        public static void WeaponDrop(string weapon, int grade, bool recycled)
        {
            if (Silent || !_sessionStarted) return;
            Track("weapon_drop", new Dictionary<string, object>
            {
                ["weapon"] = weapon ?? "",
                ["grade"] = grade,
                ["recycled"] = recycled,
            });
        }

        public static void RankChange(int oldTier, int oldStars, int tier, int stars, bool win)
        {
            if (Silent || !_sessionStarted) return;
            Track("rank_change", new Dictionary<string, object>
            {
                ["old_tier"] = oldTier,
                ["old_stars"] = oldStars,
                ["tier"] = tier,
                ["stars"] = stars,
                ["win"] = win,
            });
        }

        public static void DailyBattle(bool win, bool first)
        {
            if (Silent || !_sessionStarted) return;
            Track("daily_battle", new Dictionary<string, object>
            {
                ["win"] = win,
                ["first_win"] = first,
            });
        }

        public static void AdRequest(string scene, string unit = null)
        {
            if (Silent || !_sessionStarted) return;
            PublishSdk.Analytics.TrackAdRequest(
                string.IsNullOrEmpty(scene) ? "unknown" : scene,
                "reward",
                string.IsNullOrEmpty(unit) ? "reward" : unit,
                AdExtra());
            Flush();
        }

        public static void AdShow(string scene, string unit = null)
        {
            if (Silent || !_sessionStarted) return;
            PublishSdk.Analytics.TrackAdShow(
                string.IsNullOrEmpty(scene) ? "unknown" : scene,
                "reward",
                string.IsNullOrEmpty(unit) ? "reward" : unit,
                AdExtra());
            Flush();
        }

        public static void AdClose(string scene, bool ended, string unit = null)
        {
            if (Silent || !_sessionStarted) return;
            var extra = AdExtra() ?? new Dictionary<string, object>();
            extra["is_ended"] = ended;
            PublishSdk.Analytics.TrackAdClose(
                string.IsNullOrEmpty(scene) ? "unknown" : scene,
                ended,
                "reward",
                string.IsNullOrEmpty(unit) ? "reward" : unit,
                extra);
            Flush();
        }

        public static string Scene(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "unknown";
            if (reason == "补充体力") return "stamina";
            if (reason == "双倍铜钱" || reason == "三倍铜钱" || reason == "三倍双卷") return "double_coin";
            if (reason == "保星" || reason == "保星借兵") return "keep_star";
            if (reason == "双倍俸禄") return "double_salary";
            if (reason == "离线粮饷") return "offline_double";
            if (reason == "抽奖") return "lottery";
            if (reason == "酒馆十连") return "tavern_ten";
            if (reason == "豪赌大吉") return "gamble_jackpot";
            if (reason == "鲁智深送铲子") return "shovel";
            if (reason == "公孙胜作法") return "rescue";
            if (reason == "重摇军令") return "decree_reroll";
            if (reason == "双令齐发") return "decree_both";
            if (reason == "萧让救急") return "pen_rescue";
            if (reason == "七日双倍") return "seven_day_bonus";
            if (reason == "天罡战令") return "battle_pass";
            if (reason == "重铸兵器铺") return "forge_reroll";
            if (reason.StartsWith("免费领取")) return "free_item";
            return "unknown";
        }

        static Dictionary<string, object> AdExtra()
        {
            if (!_levelOpen) return null;
            return new Dictionary<string, object> { ["level_id"] = _levelId };
        }

        static void Ensure()
        {
            PublishBridge.Init();
            if (_ready) return;
            _ready = true;
            if (!Application.isPlaying) return;
            var go = new GameObject("Analytics");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _pump = go.AddComponent<Pump>();
        }

        public static void OnHide(string reason)
        {
            if (Silent || !_ready || !_sessionStarted) return;
            _hideAt = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - _lastEndAt >= 1f)
            {
                _lastEndAt = Time.realtimeSinceStartup;
                PublishSdk.Analytics.TrackSessionEnd(string.IsNullOrEmpty(reason) ? "app-hide" : reason);
            }
            else
            {
                PublishSdk.Analytics.PersistQueue();
                Flush();
            }
        }

        static void Track(string name, Dictionary<string, object> param, bool urgent = false)
        {
            if (Silent || !_ready || string.IsNullOrEmpty(name)) return;
            PublishSdk.Analytics.Track(name, param);
            if (urgent) Flush();
        }

        public static void Flush()
        {
            if (Silent || !_ready || !Application.isPlaying) return;
            _ = PublishSdk.Analytics.FlushAsync("manual");
        }

        sealed class Pump : MonoBehaviour
        {
            float _next;

            void Update()
            {
                if (Time.realtimeSinceStartup < _next) return;
                _next = Time.realtimeSinceStartup + 15f;
                Flush();
            }

            void OnApplicationPause(bool paused)
            {
                if (paused) OnHide("app-hide");
            }

            void OnApplicationQuit()
            {
                OnHide("quit");
            }
        }
    }
}
