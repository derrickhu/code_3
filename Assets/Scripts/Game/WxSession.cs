#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define RESCUE_WX
#endif
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if RESCUE_WX
using WeChatWASM;
#endif

namespace Rescue
{
    /// <summary>
    /// 微信启动能力：隐私弹框、头像昵称按钮、右上角转发、屏幕常亮、系统字体。
    /// 编辑器里没有这些接口，隐私弹框仍会出，同意后按已同意记。
    /// </summary>
    public static class WxSession
    {
        const string PrivacyKey = "rescue_privacy_v1";
        const string ProfileKey = "songjiang_wx_profile";

        [Serializable]
        class WxProfile
        {
            public string nick = "";
            public string avatar = "";
        }

        static WxProfile _profile;

        static readonly string[] ShareTitles =
        {
            "摆字聚义，救宋江哥哥",
            "这一关，宋江有点危险",
            "我在梁山排到座次了",
        };

        // 发给朋友是 5:4，朋友圈是 1:1。相对代码包根目录，导出时从 tools/share 拷进 images/。
        const string ShareImage = "images/share.jpg";
        const string ShareTimelineImage = "images/share_sq.jpg";

        public static bool CanAskProfile
        {
            get
            {
#if RESCUE_WX
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>真机小游戏。编辑器和 Mac 包没有微信启动封面。</summary>
        public static bool InWeChat
        {
            get
            {
#if RESCUE_WX
                return true;
#else
                return false;
#endif
            }
        }

        public static bool PrivacyAgreed => PlayerPrefs.GetString(PrivacyKey, "") == "1";

        public static bool PrivacyChosen => PlayerPrefs.GetString(PrivacyKey, "").Length > 0;

        public static bool PrivacyShowing => _privacyOpen;

        /// <summary>微信昵称。没授权、或只拿到「微信用户」时为空。</summary>
        public static bool HasProfile
        {
            get { LoadProfile(); return _profile.nick.Length > 0; }
        }

        public static string Nick
        {
            get { LoadProfile(); return _profile.nick; }
        }

        public static string Avatar
        {
            get { LoadProfile(); return _profile.avatar ?? ""; }
        }

        /// <summary>已经有昵称、照片还是空的时候，再向微信要一次头像。</summary>
        public static void EnsureAvatar()
        {
            LoadProfile();
            if (_profile.nick.Length == 0 || _profile.avatar.Length > 0 || _avatarAsked) return;
            _avatarAsked = true;
#if RESCUE_WX
            string nick = _profile.nick;
            AskAvatar(a =>
            {
                if (string.IsNullOrEmpty(a)) return;
                SetProfile(nick, a);
            });
#endif
        }

        public static bool ProfileButtonVisible
        {
            get
            {
#if RESCUE_WX
                return _infoBtn != null;
#else
                return false;
#endif
            }
        }

        static bool _booted;
        static bool _timeline;
        static bool _privacyOpen;
        static bool _privacyBusy;
        static Action<bool> _privacyDone;
        static GameObject _privacyLayer;
        static GameObject _contractLayer;

        const string ContractText =
            "一、微信登录\n" +
            "打开游戏时使用微信登录，取得账号标识，用来保存进度、铜钱、体力和排行榜名次。标识只存在我们自己的服务器。\n\n" +
            "二、昵称和头像\n" +
            "只有你点头像并同意后，才会用你的微信昵称和头像上榜。不同意也能正常游戏，榜上用默认名字和头像。\n\n" +
            "三、省份\n" +
            "登录时根据网络来源判断所在省，只用于本省榜，不记录城市和更细的位置。\n\n" +
            "四、游戏数据\n" +
            "关卡、战绩、道具和广告观看次数存在你的设备和我们的服务器，用来接着玩、发奖励。\n\n" +
            "五、游戏圈\n" +
            "打开游戏圈福利或同步领奖时，会向微信查询你是否加入本游戏圈及当天点赞、评论、发帖次数，只用来结算任务奖励，不保存帖子或评论内容。\n\n" +
            "六、激励视频\n" +
            "补体力、双倍领取会播放微信的激励视频。看不看由你决定，不看不影响已有进度。\n\n" +
            "七、你的选择\n" +
            "点「暂不」可以先不同意。游戏照常进行。在微信里删除小游戏后，本机进度一并清除。\n\n" +
            "上述信息只用于本游戏，不出售。有疑问请通过微信小游戏的反馈入口联系运营组。";
        static bool _avatarAsked;
        static int _coverGen;

        static Font _sysFont;
        static bool _sysFontAsked;
        static bool _sysFontDone;
        static Action<Font> _sysFontWait;

        /// <summary>启动封面盖住加载。主界面画出来之后再揭，避免封面关掉后又闪一张启动图。</summary>
        public static void HideLoadingCover()
        {
#if RESCUE_WX
            try { WX.HideLoadingPage(); }
            catch (Exception e) { Debug.LogWarning("[Wx] hide loading " + e.Message); }
#endif
        }

        /// <summary>开机：常亮、转发菜单、系统字体。朋友圈回调等启动页淡出后再挂。</summary>
        public static void Boot()
        {
            if (_booted) return;
            _booted = true;
            if (Save.D != null && MergeProfileIntoSave()) Save.Remember();
            KeepAwake();
            SystemFont(null);
#if RESCUE_WX
            try
            {
                WX.OnShow(_ =>
                {
                    KeepAwake();
                    FinishShareReturn();
                    Shown?.Invoke();
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Wx] " + e.Message);
            }
#endif
        }

        public static void KeepAwake()
        {
#if RESCUE_WX
            try
            {
                WX.SetKeepScreenOn(new SetKeepScreenOnOption { keepScreenOn = true });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Wx] keepScreen " + e.Message);
            }
#endif
        }

        public static void EnableTimeline()
        {
            if (_timeline) return;
            _timeline = true;
            InstallShare();
#if RESCUE_WX
            try
            {
                WX.OnShareTimeline(done => done(new OnShareTimelineListenerResult
                {
                    title = PickTitle(),
                    imageUrl = ShareTimelineImage,
                    imagePreviewUrl = ShareTimelineImage,
                }));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Share] " + e.Message);
            }
#endif
        }

        static void InstallShare()
        {
#if RESCUE_WX
            try
            {
                WX.ShowShareMenu(new ShowShareMenuOption
                {
                    menus = new[] { "shareAppMessage", "shareTimeline" },
                });
                WX.OnShareAppMessage(new WXShareAppMessageParam
                {
                    title = PickTitle(),
                    imageUrl = ShareImage,
                }, done =>
                {
                    done(new WXShareAppMessageParam
                    {
                        title = PickTitle(),
                        imageUrl = ShareImage,
                    });
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Share] " + e.Message);
            }
#endif
        }

        static string PickTitle() => ShareTitles[UnityEngine.Random.Range(0, ShareTitles.Length)];

        /// <summary>还没选过就弹出。force 时「暂不」之后还能再问。已经同意过的不再弹。</summary>
        public static void ShowPrivacy(Action<bool> done, bool force = false)
        {
            if (Application.isBatchMode || PrivacyAgreed || (!force && PrivacyChosen))
            {
                done?.Invoke(PrivacyAgreed || Application.isBatchMode);
                return;
            }
            if (Ui.Root == null)
            {
                done?.Invoke(false);
                return;
            }
            _privacyDone += done;
            if (_privacyOpen) return;
            _privacyOpen = true;
            _privacyBusy = false;
            BuildPrivacy();
        }

        static void BuildPrivacy()
        {
            var layer = Ui.Fill(Ui.Root, new Color(0f, 0f, 0f, 0.72f), true, "privacy");
            layer.SetAsLastSibling();
            _privacyLayer = layer.gameObject;
            var card = Ui.WoodPanel(Ui.Fit(layer, 980), new Vector2(860, 900), new Vector2(0, -10), Pal.Hex("C9402E"), Pal.Hex("F3E6C6"));
            Ui.Title(card, "隐私保护提示", new Vector2(0, 340), 72);
            var body = Ui.Label(card,
                "游戏会使用微信登录，用来保存进度和排行榜座次。\n\n同意之后，再点一次头像，才会用你的微信昵称和头像上榜。\n\n可以先阅读《隐私保护指引》。",
                34, Pal.Ink, new Vector2(0, 70), new Vector2(740, 340), TextAnchor.UpperLeft);
            body.lineSpacing = 1.12f;

            var link = Ui.Label(card, "查看隐私保护指引", 36, Pal.Hex("1F5FD6"), new Vector2(0, -150), new Vector2(520, 64));
            link.raycastTarget = true;
            var underline = Ui.Box(link.transform, new Vector2(292, 3), new Vector2(0, -24), Pal.Hex("1F5FD6"), Art.White, "underline");
            underline.raycastTarget = false;
            Ui.Tap(link, OpenContract);

            Ui.CartoonBtn(card, "同意并继续", new Vector2(460, 110), new Vector2(0, -270), Ui.BtnYellow, AgreePrivacy, 46, null, Ui.Edge);
            var later = Ui.Label(card, "暂不", 34, Pal.InkSoft, new Vector2(0, -390), new Vector2(240, 56));
            later.raycastTarget = true;
            Ui.Tap(later, () =>
            {
                if (_privacyBusy) return;
                Ui.Toast("排行榜先用默认头像和名字");
                ClosePrivacy(false);
            });
            Tween.Pop(card, 0.28f);
        }

        static void AgreePrivacy()
        {
            if (_privacyBusy) return;
#if RESCUE_WX
            // 先过微信官方隐私弹窗。只记本机的话，检测会判「收集个人信息前没有提示同意隐私政策」。
            _privacyBusy = true;
            AllowPrivacyRetry();
            EnsurePrivacy(ok =>
            {
                _privacyBusy = false;
                if (!ok)
                {
                    Ui.Toast("需同意隐私保护指引后才能使用微信昵称");
                    return;
                }
                ClosePrivacy(true);
            });
#else
            ClosePrivacy(true);
#endif
        }

        /// <summary>
        /// 先在游戏里展开完整指引。微信后台配了协议时，再叠一层官方页；打不开就停在游戏内这页，不再报错。
        /// </summary>
        static void OpenContract()
        {
            ShowContract();
#if RESCUE_WX
            try
            {
                WX.OpenPrivacyContract(new OpenPrivacyContractOption
                {
                    fail = e => Debug.LogWarning("[Privacy] " + e),
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Privacy] " + e.Message);
            }
#endif
        }

        static void ShowContract()
        {
            if (_contractLayer || Ui.Root == null) return;
            var layer = Ui.Fill(Ui.Root, new Color(0f, 0f, 0f, 0.72f), true, "contract");
            layer.SetAsLastSibling();
            _contractLayer = layer.gameObject;
            var card = Ui.WoodPanel(Ui.Fit(layer, 1560), new Vector2(860, 1400), new Vector2(0, -10));
            Ui.Title(card, "隐私保护指引", new Vector2(0, 620), 68);
            Ui.CloseX(card, new Vector2(-400, 620), CloseContract);
            var content = Ui.Scroll(card, new Vector2(740, 1080), new Vector2(0, -70), 1080, "contractScroll");
            var body = Ui.Label(content, ContractText, 30, Pal.Ink, Vector2.zero, new Vector2(700, 80), TextAnchor.UpperLeft);
            body.lineSpacing = 1.02f;
            Canvas.ForceUpdateCanvases();
            int lines = 1, chars = 0;
            foreach (char c in ContractText)
            {
                if (c == '\n') { lines++; chars = 0; continue; }
                if (++chars >= 20) { lines++; chars = 0; }
            }
            float h = Mathf.Max(body.preferredHeight + 48f, lines * 38f);
            content.sizeDelta = new Vector2(740, h);
            var rt = body.rectTransform;
            rt.sizeDelta = new Vector2(700, h);
            rt.anchoredPosition = Ui.Top(content, 0, h * 0.5f);
            Tween.Pop(card, 0.25f);
        }

        static void CloseContract()
        {
            if (_contractLayer) UnityEngine.Object.Destroy(_contractLayer);
            _contractLayer = null;
        }

        /// <summary>上次官方隐私弹窗被拒绝后，允许再问一次。头像和「同意并继续」会调。</summary>
        public static void AllowPrivacyRetry() => _wxPrivacyFailed = false;

        /// <summary>微信官方隐私授权已经通过。本会话内不再弹。</summary>
        public static bool WxPrivacyOk => _wxPrivacyOk;

        static bool _wxPrivacyOk;
        static bool _wxPrivacyBusy;
        static bool _wxPrivacyFailed;
        static Action<bool> _wxPrivacyWait;

        /// <summary>
        /// 调 wx.requirePrivacyAuthorize。没注册自定义监听时，微信会弹出自己的隐私保护指引。
        /// 用户同意过则立刻成功。编辑器没有这个接口，直接当已同意。
        /// </summary>
        public static void EnsurePrivacy(Action<bool> done)
        {
#if RESCUE_WX
            if (_wxPrivacyOk)
            {
                done?.Invoke(true);
                return;
            }
            if (_wxPrivacyFailed)
            {
                done?.Invoke(false);
                return;
            }
            _wxPrivacyWait += done;
            if (_wxPrivacyBusy) return;
            _wxPrivacyBusy = true;
            try
            {
                WX.RequirePrivacyAuthorize(new RequirePrivacyAuthorizeOption
                {
                    success = _ => FinishWxPrivacy(true),
                    fail = e =>
                    {
                        Debug.LogWarning("[Privacy] " + (e != null ? e.errMsg : "fail"));
                        FinishWxPrivacy(false);
                    },
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Privacy] " + e.Message);
                FinishWxPrivacy(false);
            }
#else
            done?.Invoke(true);
#endif
        }

        static void FinishWxPrivacy(bool ok)
        {
            _wxPrivacyBusy = false;
            if (ok) _wxPrivacyOk = true;
            else _wxPrivacyFailed = true;
            Action<bool> wait = _wxPrivacyWait;
            _wxPrivacyWait = null;
            wait?.Invoke(ok);
        }

        /// <summary>官方隐私弹窗已同意。记下本机，启动时不再叠一层自己的说明。</summary>
        public static void AcceptPrivacy()
        {
            PlayerPrefs.SetString(PrivacyKey, "1");
            PlayerPrefs.Save();
        }

        static void ClosePrivacy(bool ok)
        {
            if (!_privacyOpen) return;
            _privacyOpen = false;
            _privacyBusy = false;
            PlayerPrefs.SetString(PrivacyKey, ok ? "1" : "0");
            PlayerPrefs.Save();
            CloseContract();
            if (_privacyLayer) UnityEngine.Object.Destroy(_privacyLayer);
            _privacyLayer = null;
            Action<bool> wait = _privacyDone;
            _privacyDone = null;
            wait?.Invoke(ok);
        }

        public static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 bl = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 tr = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(bl.x, tr.x), Mathf.Min(bl.y, tr.y), Mathf.Max(bl.x, tr.x), Mathf.Max(bl.y, tr.y));
        }

        /// <summary>等这块停稳再盖微信的透明按钮。弹出动画没停时盖会偏，而且盖上去就不能改位置。</summary>
        public static void Cover(MonoBehaviour host, RectTransform hit, Action<string, string, string> got)
        {
            HideProfileButton();
            if (!host || !hit || !CanAskProfile) return;
            int gen = _coverGen;
            EnsurePrivacy(ok =>
            {
                if (!ok || gen != _coverGen || !host || !hit) return;
                host.StartCoroutine(CoverSoon(gen, hit, got));
            });
        }

        static IEnumerator CoverSoon(int gen, RectTransform hit, Action<string, string, string> got)
        {
            float still = 0f;
            float start = Time.realtimeSinceStartup;
            Rect last = default;
            while (gen == _coverGen && hit && still < 0.12f && Time.realtimeSinceStartup - start < 1.5f)
            {
                yield return null;
                if (gen != _coverGen || !hit) yield break;
                Canvas.ForceUpdateCanvases();
                Rect now = ScreenRect(hit);
                bool moved = Mathf.Abs(now.x - last.x) > 0.5f || Mathf.Abs(now.y - last.y) > 0.5f
                    || Mathf.Abs(now.width - last.width) > 0.5f || Mathf.Abs(now.height - last.height) > 0.5f
                    || now.width < 4f || now.height < 4f;
                if (moved)
                {
                    last = now;
                    still = 0f;
                }
                else still += Time.unscaledDeltaTime;
            }
            if (gen != _coverGen || !hit || last.width < 4f || last.height < 4f) yield break;
            ShowProfileButton(last, got);
        }

        public static void HideProfileButton()
        {
            _coverGen++;
#if RESCUE_WX
            if (_infoBtn == null) return;
            _infoBtn.Destroy();
            _infoBtn = null;
#endif
        }

        /// <summary>游戏圈按钮盖在「去游戏圈」上，并且正在显示。微信这个按钮点下去才会进圈，不能靠自己的点击回调跳转。</summary>
        public static bool GameClubReady { get; private set; }

        /// <summary>从游戏圈或转发界面切回游戏。面板用来重查发帖数。</summary>
        public static event Action Shown;

        /// <summary>开发者工具里游戏圈按钮会直接拉起浏览器网页，真机才进圈。</summary>
        public static bool Devtools
        {
            get
            {
#if RESCUE_WX
                if (_devtools.HasValue) return _devtools.Value;
                try
                {
                    var info = WX.GetSystemInfoSync();
                    _devtools = info != null && info.platform == "devtools";
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[GameClub] " + e.Message);
                    _devtools = false;
                }
                return _devtools.Value;
#else
                return false;
#endif
            }
        }

        /// <summary>主页露出时盖上，被别的页面挡住时藏起来。微信的按钮画在画布上面，不藏的话会穿透商店和弹层。开发者工具不盖，避免点一下打开浏览器。</summary>
        public static void SyncGameClub(RectTransform hit, bool visible)
        {
#if RESCUE_WX
            if (Devtools)
            {
                CloseGameClub();
                return;
            }
            if (!visible || !hit)
            {
                if (_clubBtn != null && GameClubReady)
                {
                    _clubBtn.Hide();
                    GameClubReady = false;
                }
                return;
            }
            Rect now = ScreenRect(hit);
            if (now.width < 4f || now.height < 4f) return;
            bool moved = _clubBtn == null
                || Mathf.Abs(now.xMin - _clubRect.xMin) > 1f || Mathf.Abs(now.yMin - _clubRect.yMin) > 1f
                || Mathf.Abs(now.width - _clubRect.width) > 1f || Mathf.Abs(now.height - _clubRect.height) > 1f;
            if (!moved)
            {
                if (!GameClubReady)
                {
                    _clubBtn.Show();
                    GameClubReady = true;
                }
                return;
            }
            CloseGameClub();
            try
            {
                // 头像按钮的 JS 会自己除以像素比。游戏圈按钮不会，这里直接给逻辑像素，否则按钮落在章外面，点章没有反应。
                RectInt r = ToCss(now);
                _clubBtn = WX.CreateGameClubButton(new WXCreateGameClubButtonParam
                {
                    type = GameClubButtonType.text,
                    // 有的基础库只把文字排版盒当成热区。字号撑满按钮高度，热区才跟宽高一样。
                    text = "　　",
                    style = new GameClubButtonStyle
                    {
                        left = r.x,
                        top = r.y,
                        width = r.width,
                        height = r.height,
                        backgroundColor = "rgba(0, 0, 0, 0)",
                        borderColor = "rgba(0, 0, 0, 0)",
                        borderWidth = 0,
                        borderRadius = 0,
                        color = "rgba(0, 0, 0, 0)",
                        textAlign = GameClubButtonTextAlign.center,
                        fontSize = Mathf.Max(16, r.height),
                        lineHeight = Mathf.Max(16, r.height),
                    },
                });
                if (_clubBtn == null) return;
                _clubRect = now;
                _clubBtn.Show();
                GameClubReady = true;
                Debug.Log($"[GameClub] 盖在 {r.x},{r.y} {r.width}x{r.height}");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameClub] " + e.Message);
                _clubBtn = null;
                GameClubReady = false;
            }
#else
            _ = hit;
            _ = visible;
#endif
        }

        public static void CloseGameClub()
        {
#if RESCUE_WX
            if (_clubBtn != null)
            {
                try { _clubBtn.Destroy(); }
                catch (Exception e) { Debug.LogWarning("[GameClub] " + e.Message); }
                _clubBtn = null;
            }
#endif
            GameClubReady = false;
        }

        /// <summary>拿加密的游戏圈数据。done(encryptedData, iv, err)，err 为 null 表示拿到了。</summary>
        public static void GameClubData(int dataType, Action<string, string, string> done) =>
            GameClubData(new[] { dataType }, done);

        public static void GameClubData(int[] dataTypes, Action<string, string, string> done)
        {
#if RESCUE_WX
            try
            {
                var list = new DataType[dataTypes != null ? dataTypes.Length : 0];
                for (int i = 0; i < list.Length; i++)
                    list[i] = new DataType { type = dataTypes[i] };
                WX.GetGameClubData(new GetGameClubDataOption
                {
                    dataTypeList = list,
                    success = r => done?.Invoke(r != null ? r.encryptedData : null, r != null ? r.iv : null,
                        r == null || string.IsNullOrEmpty(r.encryptedData) ? "empty" : null),
                    fail = e => done?.Invoke(null, null, e != null ? e.errMsg : "fail"),
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameClub] " + e.Message);
                done?.Invoke(null, null, e.Message);
            }
#else
            _ = dataTypes;
            done?.Invoke(null, null, "not minigame");
#endif
        }

        /// <summary>检查微信登录态 session_key 是否仍在有效期内，失效时先重登再拉加密数据。</summary>
        public static void CheckSession(Action<bool> done)
        {
#if RESCUE_WX
            try
            {
                WX.CheckSession(new CheckSessionOption
                {
                    success = _ => done?.Invoke(true),
                    fail = _ => done?.Invoke(false),
                });
            }
            catch (Exception)
            {
                done?.Invoke(true);
            }
#else
            done?.Invoke(true);
#endif
        }

        public static void OpenWxSetting()
        {
#if RESCUE_WX
            try { WX.OpenSetting(new OpenSettingOption()); }
            catch (Exception e) { Debug.LogWarning("[GameClub] openSetting " + e.Message); }
#endif
        }

        static Action _shareOk;
        static Action _shareNo;
        static float _shareAt;

        /// <summary>
        /// 拉起一次带回调用的转发。微信不告诉有没有真发出去，回来时按离开时长判断。
        /// 编辑器没有转发界面，直接当成功。
        /// </summary>
        public static void ShareForReward(Action onOk, Action onNo)
        {
#if RESCUE_WX
            _shareOk = onOk;
            _shareNo = onNo;
            _shareAt = Time.realtimeSinceStartup;
            try
            {
                WX.ShareAppMessage(new ShareAppMessageOption
                {
                    title = PickTitle(),
                    imageUrl = ShareImage,
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Share] " + e.Message);
                Action no = _shareNo;
                _shareOk = null;
                _shareNo = null;
                no?.Invoke();
            }
#else
            onOk?.Invoke();
#endif
        }

        /// <summary>从转发界面回来。待得太短当成没发出去。</summary>
        public static void FinishShareReturn()
        {
            if (_shareOk == null && _shareNo == null) return;
            Action ok = _shareOk;
            Action no = _shareNo;
            float leftFor = Time.realtimeSinceStartup - _shareAt;
            _shareOk = null;
            _shareNo = null;
            if (leftFor >= 0.8f) ok?.Invoke();
            else no?.Invoke();
        }

#if RESCUE_WX
        static WXUserInfoButton _infoBtn;
        static WXGameClubButton _clubBtn;
        static Rect _clubRect;
        static bool? _devtools;

        static void ShowProfileButton(Rect screenRect, Action<string, string, string> got)
        {
            RectInt r = ToPhysical(screenRect);
            if (r.width < 4 || r.height < 4) return;
            _infoBtn = WX.CreateUserInfoButton(r.x, r.y, r.width, r.height, "zh_CN", false);
            if (_infoBtn == null) return;
            _infoBtn.OnTap(res =>
            {
                string nick = "";
                string avatar = "";
                string err = res == null ? "no response" : (res.errCode + " " + res.errMsg);
                if (res != null)
                {
                    try
                    {
                        nick = res.userInfo.nickName;
                        avatar = res.userInfo.avatarUrl ?? "";
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[Profile] " + e.Message);
                    }
                    if (string.IsNullOrEmpty(nick) || string.IsNullOrEmpty(avatar))
                    {
                        string fromRaw = NickFromRaw(res.userInfoRaw, ref avatar);
                        if (string.IsNullOrEmpty(nick)) nick = fromRaw;
                    }
                }
                avatar = Https(avatar);
                if (!string.IsNullOrEmpty(nick))
                {
                    if (string.IsNullOrEmpty(avatar))
                        AskAvatar(a => got?.Invoke(nick, a ?? "", null));
                    else
                        got?.Invoke(nick, avatar, null);
                    return;
                }
                Debug.LogWarning("[Profile] " + err);
                if (Denied(err))
                {
                    got?.Invoke(null, null, err);
                    return;
                }
                // 按钮这次没带昵称。已经授权过时，直接问一次还能拿到。
                WX.GetUserInfo(new GetUserInfoOption
                {
                    lang = "zh_CN",
                    withCredentials = false,
                    success = info =>
                    {
                        string n = "";
                        string a = "";
                        if (info != null)
                        {
                            try
                            {
                                n = info.userInfo.nickName;
                                a = info.userInfo.avatarUrl ?? "";
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning("[Profile] " + e.Message);
                            }
                            if (string.IsNullOrEmpty(n))
                                n = NickFromRaw(info.rawData, ref a);
                        }
                        got?.Invoke(string.IsNullOrEmpty(n) ? null : n, a ?? "", string.IsNullOrEmpty(n) ? err : null);
                    },
                    fail = _ => got?.Invoke(null, null, err),
                });
            });
            _infoBtn.Show();
        }

        static RectInt ToPhysical(Rect screenRect)
        {
            var info = WX.GetSystemInfoSync();
            float winW = Convert.ToSingle(info.windowWidth);
            float dpr = Convert.ToSingle(info.pixelRatio);
            if (dpr < 1f) dpr = 1f;
            float scale = winW > 0f && Screen.width < winW * 1.5f ? dpr : 1f;
            return new RectInt(
                Mathf.RoundToInt(screenRect.xMin * scale),
                Mathf.RoundToInt((Screen.height - screenRect.yMax) * scale),
                Mathf.Max(1, Mathf.RoundToInt(screenRect.width * scale)),
                Mathf.Max(1, Mathf.RoundToInt(screenRect.height * scale)));
        }

        /// <summary>游戏圈按钮的 left/top 是逻辑像素。头像按钮在 JS 里才除像素比，这边要自己除。</summary>
        static RectInt ToCss(Rect screenRect)
        {
            RectInt physical = ToPhysical(screenRect);
            float dpr = Convert.ToSingle(WX.GetSystemInfoSync().pixelRatio);
            if (dpr < 1f) dpr = 1f;
            return new RectInt(
                Mathf.RoundToInt(physical.x / dpr),
                Mathf.RoundToInt(physical.y / dpr),
                Mathf.Max(1, Mathf.RoundToInt(physical.width / dpr)),
                Mathf.Max(1, Mathf.RoundToInt(physical.height / dpr)));
        }

        static void AskAvatar(Action<string> done)
        {
            try
            {
                WX.GetUserInfo(new GetUserInfoOption
                {
                    lang = "zh_CN",
                    withCredentials = false,
                    success = info =>
                    {
                        string a = "";
                        if (info != null)
                        {
                            try { a = info.userInfo.avatarUrl; }
                            catch (Exception e) { Debug.LogWarning("[Profile] " + e.Message); }
                            if (string.IsNullOrEmpty(a)) NickFromRaw(info.rawData, ref a);
                        }
                        done?.Invoke(Https(a));
                    },
                    fail = _ => done?.Invoke(""),
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Profile] " + e.Message);
                done?.Invoke("");
            }
        }
#else
        static void ShowProfileButton(Rect screenRect, Action<string, string, string> got) { }
#endif

        /// <summary>拒绝过一次之后，微信不会再弹授权框，只能去设置里打开用户信息。</summary>
        public static void AskOpenSetting(string content, Action<bool> done)
        {
#if RESCUE_WX
            try
            {
                WX.ShowModal(new ShowModalOption
                {
                    title = "需要你的授权",
                    content = content,
                    confirmText = "去设置",
                    cancelText = "取消",
                    showCancel = true,
                    success = m =>
                    {
                        if (!m.confirm) { done?.Invoke(false); return; }
                        WX.OpenSetting(new OpenSettingOption
                        {
                            success = s =>
                            {
                                bool ok = s.authSetting != null && s.authSetting.ContainsKey("scope.userInfo") && s.authSetting["scope.userInfo"];
                                done?.Invoke(ok);
                            },
                            fail = _ => done?.Invoke(false),
                        });
                    },
                    fail = _ => done?.Invoke(false),
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Profile] " + e.Message);
                done?.Invoke(false);
            }
#else
            done?.Invoke(false);
#endif
        }

        /// <summary>
        /// 本机授权优先。云端旧档没有昵称时写回来；云端有、本机没有时记到本机。
        /// 返回存档字段是否被本机授权改过。
        /// </summary>
        public static bool MergeProfileIntoSave()
        {
            if (Save.D == null) return false;
            LoadProfile();
            string cloud = CleanNick(Save.D.nick);
            bool cloudOk = cloud.Length > 0 && cloud != "微信用户";
            if (_profile.nick.Length > 0)
            {
                string avatar = _profile.avatar ?? "";
                bool changed = Save.D.nick != _profile.nick || (Save.D.avatar ?? "") != avatar;
                Save.D.nick = _profile.nick;
                Save.D.avatar = avatar;
                return changed;
            }
            if (!cloudOk) return false;
            _profile.nick = cloud;
            _profile.avatar = Https(Save.D.avatar);
            SaveProfile();
            return false;
        }

        /// <summary>昵称可用就记到本机并上报。拒绝「微信用户」这种空授权。</summary>
        public static bool SetProfile(string nick, string avatar)
        {
            nick = CleanNick(nick);
            if (nick.Length == 0 || nick == "微信用户") return false;
            LoadProfile();
            _profile.nick = nick;
            _profile.avatar = Https(avatar);
            SaveProfile();
            if (Save.D != null)
            {
                Save.D.nick = _profile.nick;
                Save.D.avatar = _profile.avatar;
                Save.Write();
            }
            LiveConfig.SubmitRank(true);
            return true;
        }

        static void LoadProfile()
        {
            if (_profile != null) return;
            string raw = PlayerPrefs.GetString(ProfileKey, "");
            try { _profile = string.IsNullOrEmpty(raw) ? null : JsonUtility.FromJson<WxProfile>(raw); }
            catch (Exception) { _profile = null; }
            if (_profile == null) _profile = new WxProfile();
            _profile.nick = CleanNick(_profile.nick);
            if (_profile.nick == "微信用户") _profile.nick = "";
            _profile.avatar = Https(_profile.avatar);
        }

        static void SaveProfile()
        {
            PlayerPrefs.SetString(ProfileKey, JsonUtility.ToJson(_profile ?? new WxProfile()));
            PlayerPrefs.Save();
        }

        static string Https(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            url = url.Trim();
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                url = "https://" + url.Substring("http://".Length);
            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return "";
            return url.Length <= 2000 ? url : "";
        }

        /// <summary>昵称可用就写入存档并上报。返回是否写上了。</summary>
        public static bool TakeProfile(string nick, string avatar, string err, Action retry)
        {
            if (SetProfile(nick, avatar))
            {
                HideProfileButton();
                Ui.Toast("已用微信头像上榜");
                return true;
            }
            HideProfileButton();
            if (Denied(err))
            {
                AskOpenSetting("排行榜需要你的微信昵称和头像。可以在设置里打开「用户信息」，回来后再点一次。", ok =>
                {
                    if (ok) retry?.Invoke();
                });
                return false;
            }
            if (Gm.Allowed)
                Ui.Toast("开发者工具拿不到微信昵称，用手机预览");
            else if (nick == "微信用户")
                Ui.Toast("请先在微信里设置昵称和头像");
            else
                Ui.Toast("没拿到微信昵称，再点一次");
            return false;
        }

#if RESCUE_WX
        [Serializable]
        class WxUserBits
        {
            public string nickName;
            public string avatarUrl;
        }

        static string NickFromRaw(string raw, ref string avatar)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            WxUserBits bits = null;
            try { bits = JsonUtility.FromJson<WxUserBits>(raw); }
            catch (Exception) { bits = null; }
            if (bits == null) return "";
            if (string.IsNullOrEmpty(avatar)) avatar = bits.avatarUrl ?? "";
            return bits.nickName ?? "";
        }
#endif

        static bool Denied(string err)
        {
            if (string.IsNullOrEmpty(err)) return false;
            return err.IndexOf("auth deny", StringComparison.OrdinalIgnoreCase) >= 0
                   || err.IndexOf("auth denied", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string CleanNick(string n)
        {
            if (string.IsNullOrEmpty(n)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in n.Trim())
            {
                if (ch < 32 || ch == '<' || ch == '>') continue;
                sb.Append(ch);
                if (sb.Length >= 12) break;
            }
            return sb.ToString();
        }

        public static void ApplyNickFont(Text t)
        {
            if (!t) return;
            if (_sysFont) { t.font = _sysFont; return; }
            SystemFont(f => { if (t && f) t.font = f; });
        }

        public static void SystemFont(Action<Font> done)
        {
            if (_sysFontDone)
            {
                done?.Invoke(_sysFont);
                return;
            }
            if (done != null) _sysFontWait += done;
            if (_sysFontAsked) return;
            _sysFontAsked = true;
#if RESCUE_WX
            try
            {
                WX.GetWXFont(null, FinishFont);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Font] " + e.Message);
                FinishFont(null);
            }
#else
            try
            {
                FinishFont(Font.CreateDynamicFontFromOSFont(
                    new[] { "PingFang SC", "Heiti SC", "Noto Sans CJK SC", "Arial Unicode MS" }, 32));
            }
            catch (Exception)
            {
                FinishFont(null);
            }
#endif
        }

        static void FinishFont(Font f)
        {
            _sysFont = f;
            _sysFontDone = true;
            Action<Font> wait = _sysFontWait;
            _sysFontWait = null;
            wait?.Invoke(f);
        }
    }
}
