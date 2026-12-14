using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>启动入口：相机、存档、界面切换。命令行 -shots &lt;dir&gt; 进入自动截图模式。</summary>
    public sealed class GameFlow : MonoBehaviour
    {
        Camera _cam;
        Camera _backdrop;
        HomeScreen _home;
        BattleScreen _battle;
        string _shots;
        int _shotIndex;
        float _aspect;
#if STUDIO_TEST_HARNESS
        internal static GameFlow AuditInstance { get; private set; }
        internal HomeScreen AuditHome => _home;
        internal BattleScreen AuditBattle => _battle;

        internal void AuditClearAll()
        {
            if (_battle != null) { Destroy(_battle.gameObject); _battle = null; }
            if (_home != null) { Destroy(_home.gameObject); _home = null; }
            if (Ui.Root != null)
            {
                for (int i = Ui.Root.childCount - 1; i >= 0; i--)
                    Destroy(Ui.Root.GetChild(i).gameObject);
            }
        }

        internal HomeScreen AuditOpenHome()
        {
            AuditClearAll();
            ShowHome();
            return _home;
        }

        internal BattleScreen AuditOpenBattle(int chapter)
        {
            AuditClearAll();
            OpenBattle(chapter, false);
            return _battle;
        }

        internal void AuditStartBattleFlow(int chapter)
        {
            StartBattle(chapter, false);
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindObjectOfType<GameFlow>() != null) return;
            new GameObject("Game").AddComponent<GameFlow>();
        }

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Input.multiTouchEnabled = false;
            PublishBridge.Init();
            _shots = Arg("-shots");
            Save.Load();
            if (_shots != null)
            {
                Sfx.Music = false;
                Save.Volatile = true;
                Save.D.tutorial = 0;
            }
            Tween.Init(gameObject);
            Sfx.Init(gameObject);
            ArtPack.Init(gameObject);
            // 兵和官兵每局都要，开机就在后台装上；进战斗时没装完再等。
            ArtPack.Ensure(Art.BattlePacks());

            _cam = Camera.main;
            if (_cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                _cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Pal.Paper;
            _cam.transform.position = new Vector3(0, -0.1f, -10);
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 50f;

            var back = new GameObject("Backdrop");
            back.transform.SetParent(transform, false);
            _backdrop = back.AddComponent<Camera>();
            _backdrop.orthographic = true;
            _backdrop.cullingMask = 0;
            _backdrop.clearFlags = CameraClearFlags.SolidColor;
            _backdrop.backgroundColor = Pal.Paper;
            _backdrop.depth = _cam.depth - 1;
            FitCamera();

            Ui.Init(transform);
#if STUDIO_TEST_HARNESS
            AuditInstance = this;
            bool isPromoCapture = Array.IndexOf(Environment.GetCommandLineArgs(), "-promo-out") >= 0;
            if (isPromoCapture || Studio.TestHarness.DualResAuditRunner.HasCliAuditFlag(out _, out _, out _))
            {
                Sfx.Music = false;
                Save.Volatile = true;
                Save.D.tutorial = isPromoCapture ? ~0 : 0;
                Gm.Force = !isPromoCapture;
                return;
            }
#endif
            if (_shots != null)
            {
                if (Arg("-gm") != null) Gm.Force = true;
                StartCoroutine(AfterPacks(Arg("-load") != null ? LoadShots() : Arg("-tut") != null ? TutShots() : Arg("-gm") != null ? GmShots() : Arg("-ui") != null ? UiShots() : Arg("-fx") != null ? FxShots() : Arg("-units") != null ? UnitShots() : Arg("-heroes") != null ? HeroShots(Arg("-heroes")) : Arg("-range") != null ? RangeShots() : Arg("-maps") != null ? MapShots() : Arg("-drop") != null ? DropShots() : AutoShots()));
            }
            else if (Application.isBatchMode)
            {
                Analytics.Begin();
                ShowHome();
            }
            else
            {
                CloudSync.Imported += OnCloudImported;
                if (WxSession.InWeChat)
                {
                    LoadingScreen.SuppressAutoHide();
                }
                var loading = LoadingScreen.Open(transform);
                CloudSync.Startup(() =>
                {
                    LiveConfig.Refresh();
                    StartCoroutine(FinishBoot(loading));
                });
            }
        }

        void OnDestroy()
        {
            CloudSync.Imported -= OnCloudImported;
        }

        void OnCloudImported()
        {
            if (_battle != null) return;
            if (_home != null) Destroy(_home.gameObject);
            _home = null;
            if (FindObjectOfType<LoadingScreen>() != null) return;
            ShowHome();
        }

        void LateUpdate() => Ui.FitPhone();

        void Update()
        {
            float window = Screen.width / Mathf.Max(1f, Screen.height);
            if (!Mathf.Approximately(_aspect, window)) FitCamera();
        }

        void FitCamera()
        {
            _aspect = Screen.width / Mathf.Max(1f, Screen.height);
            _cam.rect = Ui.CameraViewport();
            BattleView.FitCamera(_cam);
            Ui.FitPhone();
            if (_battle != null) _battle.View.CatchLayout();
        }

        IEnumerator FinishBoot(LoadingScreen loading)
        {
            WxSession.Boot();
            bool directFirstBattle = !Save.Volatile && !Application.isBatchMode
                && Save.D.battles == 0 && Save.D.unlocked == 0 && !Save.Tut(0);
            if (WxSession.InWeChat)
            {
                if (!directFirstBattle) ShowHome();
                if (loading)
                {
                    loading.BringToFront();
                    yield return loading.WaitMin();
                    loading.SetFill(1f);
                    loading.BringToFront();
                    yield return new WaitForSecondsRealtime(0.08f);
                    yield return loading.FadeOut();
                }
                WxSession.HideLoadingCover();
                yield return null;
                // 进游戏即过微信官方隐私弹窗，确保合规后再开局或盖原生头像按钮。
                {
                    bool wait = true;
                    WxSession.EnsurePrivacy(ok =>
                    {
                        if (ok) WxSession.AcceptPrivacy();
                        wait = false;
                    }, this);
                    while (wait) yield return null;
                }
                if (!WxSession.PrivacyChosen)
                {
                    bool wait = true;
                    WxSession.ShowPrivacy(_ => wait = false);
                    while (wait) yield return null;
                }
                WxSession.EnableTimeline();
                if (directFirstBattle)
                {
                    string welcome = Save.TryGrantInvitedWelcome();
                    if (!string.IsNullOrEmpty(welcome)) Ui.Toast("好友邀约迎新礼：" + welcome);
                    StartBattle(0, false);
                }
                yield break;
            }
            if (!WxSession.PrivacyChosen)
            {
                yield return new WaitForSecondsRealtime(1.1f);
                bool wait = true;
                WxSession.ShowPrivacy(_ => wait = false);
                while (wait) yield return null;
            }
            if (loading) yield return loading.WaitMin();
            if (directFirstBattle)
            {
                string welcome = Save.TryGrantInvitedWelcome();
                if (!string.IsNullOrEmpty(welcome)) Ui.Toast("好友邀约迎新礼：" + welcome);
                StartBattle(0, false);
            }
            else ShowHome();
            if (loading)
            {
                loading.SetFill(1f);
                loading.BringToFront();
                yield return new WaitForSecondsRealtime(0.12f);
                yield return loading.FadeOut();
            }
            WxSession.EnableTimeline();
        }

        void ShowHome()
        {
            if (_battle)
            {
                Destroy(_battle.gameObject);
                // 好汉图一局一换，回主页就把它们从显存里放掉；兵和官兵每局都要，留着。
                ArtPack.Keep(Art.BattlePacks());
            }
            _battle = null;
            _home = HomeScreen.Open(transform, StartBattle);
            Sfx.PlayMenu();
        }

        void StartBattle(int chapter) => StartBattle(chapter, false);

        void StartBattle(int chapter, bool autoplay)
        {
            WxSession.KeepAwake();
            if (_home) Destroy(_home.gameObject);
            _home = null;
            _pending = Resolve(chapter);
            if (_pending.IsDaily && !autoplay) Save.NoteDailyTry();
            if (BattleScreen.Epic(_pending)) Sfx.PlayEpic();
            else Sfx.PlayStory();
            PrefetchHeroes(_pending);
            bool instantFirst = !autoplay && chapter == 0 && Save.D.battles == 0 && Save.D.unlocked == 0;
            if (autoplay) StartCoroutine(PacksThenOpen(chapter, true));
            else if (instantFirst) StartCoroutine(PacksThenOpen(chapter, false));
            else StartCoroutine(MatchThenFight(chapter));
        }

        static IEnumerator AfterPacks(IEnumerator next)
        {
            bool ready = false;
            ArtPack.Ensure(Art.BattlePacks(), () => ready = true);
            while (!ready) yield return null;
            yield return next;
        }

        /// <summary>这一回可能凑出的好汉先下到本地缓存，凑出来时装图不用等网络。</summary>
        static void PrefetchHeroes(ChapterDef ch)
        {
            if (ch?.Pool == null) return;
            var packs = new List<string>();
            foreach (var id in ch.Pool) packs.Add(Art.HeroPack(id));
            if (Save.HasPendingAssistHero)
            {
                string ap = Art.HeroPack((HeroId)Save.D.assistHero);
                if (!packs.Contains(ap)) packs.Add(ap);
            }
            ArtPack.Prefetch(packs);
        }

        IEnumerator PacksThenOpen(int chapter, bool autoplay = true)
        {
            bool ready = false;
            ArtPack.Ensure(Art.BattlePacks(), () => ready = true);
            while (!ready) yield return null;
            OpenBattle(chapter, autoplay);
        }

        ChapterDef _pending;

        /// <summary>剧情回、好汉列传（2000+）、水泊名役（3000+）、每日一战（1000）或聚义厅车轮战。</summary>
        static ChapterDef Resolve(int chapter)
        {
            if (chapter == ChapterDef.DailySlot) return ChapterDef.Daily(int.Parse(Save.Today));
            if (chapter >= ChapterDef.CampaignSlotBase && chapter < ChapterDef.CampaignSlotBase + ChapterDef.Campaigns.Length)
                return ChapterDef.Campaigns[chapter - ChapterDef.CampaignSlotBase];
            if (chapter >= ChapterDef.BioSlotBase && chapter < ChapterDef.BioSlotBase + ChapterDef.Bios.Length)
                return ChapterDef.Bios[chapter - ChapterDef.BioSlotBase];
            if (chapter == ChapterDef.CoopSlot)
            {
                string allyName = Save.HasPendingAssistHero ? $"好友·{Save.D.assistOwner}" : "";
                var allyHero = Save.HasPendingAssistHero ? (HeroId)Save.D.assistHero : HeroId.LuZhiShen;
                int allyStar = Save.HasPendingAssistHero ? Save.D.assistStar : 4;
                return ChapterDef.Coop(Save.Team(), allyName, allyHero, allyStar, (uint)Environment.TickCount);
            }
            if (chapter < ChapterDef.StoryCount) return ChapterDef.All[Mathf.Max(0, chapter)];
            // 第 11 阵起自动进入高阶双军令升压，或由玩家主动开启「炼狱天罡 · 2×重赏」
            bool inferno = Save.D.infernoMode;
            return ChapterDef.Endless(Save.D.endlessRound, Save.Team(), (uint)Environment.TickCount, Save.D.endlessRound >= 11 || inferno, inferno);
        }

        void OpenBattle(int chapter, bool autoplay)
        {
            var loadout = autoplay ? new Loadout() : Save.D.PeekLoadout();
            if (!autoplay && Save.D.revengeBuff) Save.ConsumeRevengeBuff();
            if (!autoplay && Save.HasPendingAssistHero) Save.ConsumeAssistHero();
            var ch = _pending ?? Resolve(chapter);
            _pending = null;
            _battle = BattleScreen.Open(transform, ch, _cam, loadout, autoplay, r =>
                ResultPanel.Show(r, () =>
                {
                    Save.TouchLastSeen();
                    ShowHome();
                    if (autoplay || _home == null) return;
                    if (JoinPanel.WantNextChapter >= 0)
                    {
                        int next = JoinPanel.WantNextChapter;
                        JoinPanel.WantNextChapter = -1;
                        _home.StartSlot(next);
                    }
                    else if (JoinPanel.WantChronicleTab >= 0)
                    {
                        int tab = JoinPanel.WantChronicleTab;
                        int foc = JoinPanel.WantChronicleFocus;
                        JoinPanel.WantChronicleTab = -1;
                        JoinPanel.WantChronicleFocus = -1;
                        _home.ShowChronicles(tab, foc);
                    }
                    else if (JoinPanel.WantTavern) { JoinPanel.WantTavern = false; _home.ShowShop(true); }
                    else if (JoinPanel.WantShop) { JoinPanel.WantShop = false; _home.ShowShop(false); }
                    else if (JoinPanel.WantCodex) { JoinPanel.WantCodex = false; _home.ShowCodex(); }
                    else if (Save.D.unlocked >= 3) _home.ShowShop();
                }));
        }

        IEnumerator MatchThenFight(int chapter)
        {
            var layer = BuildMatch(chapter);
            var packs = Art.BattlePacks();
            bool ready = false;
            ArtPack.Ensure(packs, () => ready = true);
            float until = Time.realtimeSinceStartup + 0.95f;
            Text hint = null;
            while (!ready || Time.realtimeSinceStartup < until)
            {
                // 头一回进战斗要从 CDN 下兵马图，慢网下给个进度，别像卡住了。
                if (!ready && Time.realtimeSinceStartup >= until && layer)
                {
                    if (hint == null)
                        hint = Ui.Label(layer, "", 40, Pal.Paper.A(0.85f), new Vector2(0, -620), new Vector2(800, 60), TextAnchor.MiddleCenter, Fonts.Kai);
                    hint.text = "整备兵马 " + Mathf.RoundToInt(ArtPack.Progress(packs) * 100f) + "%";
                }
                yield return null;
            }
            if (layer) Destroy(layer.gameObject);
            OpenBattle(chapter, false);
        }

        RectTransform BuildMatch(int chapter)
        {
            var ch = _pending ?? Resolve(chapter);
            var layer = Ui.Fill(Ui.Root, Color.white, true, "match");
            var bg = Ui.FillImage(layer);
            if (bg != null) bg.sprite = Art.Img("home_bg");
            Ui.Fill(layer, new Color(0.08f, 0.06f, 0.04f, 0.72f), false, "dim");
            string matchHead = ch.IsEndless ? "聚义演武" : ch.IsDaily ? "每日一战" : "狭路相逢";
            var title = Ui.Title(layer, matchHead, new Vector2(0, 600), 110, Pal.GoldBright);
            Tween.Pop(title.transform, 0.35f);
            float mine = Save.D.battles <= 0 ? 0f : (float)Save.D.wins / Save.D.battles;
            float rivalRate = Mathf.Clamp01(0.36f + ch.RivalSkill * 0.42f);
            int rivalTier = RankRules.Clamp(Save.D.tier + (ch.RivalSkill >= 0.95f ? 1 : 0) - (ch.RivalSkill < 0.7f ? 1 : 0));
            int rivalStars = Mathf.RoundToInt(ch.RivalSkill * RankRules.StarsAt(rivalTier));
            var me = Banner(layer, new Vector2(0, 250), "我", Save.D.tier, Save.D.stars, mine, Ui.BtnBlue, null);
            var rival = Banner(layer, new Vector2(0, -250), ch.RivalName, rivalTier, rivalStars, rivalRate,
                Pal.Hex("D9452F"), ch.RivalName.Substring(0, 1));
            SlideIn(me, -1200f);
            SlideIn(rival, 1200f);
            var vs = Ui.Icon(layer, "ui_swords", 220, new Vector2(0, 0));
            var vsText = Ui.Label(layer, "VS", 96, Pal.Hex("FFE36A"), new Vector2(0, -10), new Vector2(240, 130), TextAnchor.MiddleCenter, Fonts.Kai);
            vsText.fontStyle = FontStyle.Bold;
            Ui.Stroke(vsText, Ui.Edge, 5f);
            Tween.Pop(vs.transform, 0.35f, 0.3f);
            Tween.Pop(vsText.transform, 0.35f, 0.35f);
            Ui.Label(layer, (ch.IsEndless || ch.IsDaily ? "" : "第" + BattleView.ToCn(ch.Index + 1) + "回 · ") + ch.Name, 44, Pal.Paper.A(0.9f), new Vector2(0, -520), new Vector2(800, 70), TextAnchor.MiddleCenter, Fonts.Brush);
            return layer;
        }

        static RectTransform Banner(RectTransform layer, Vector2 pos, string name, int tier, int stars, float rate, Color bg, string glyph)
        {
            var holder = Ui.Rect(layer, "banner");
            holder.anchoredPosition = pos;
            var face = Ui.Framed(holder, new Vector2(900, 250), Vector2.zero, bg, Ui.Edge, 7f, "frame");
            var t = face.transform;
            Ui.Box(t, new Vector2(860, 30), new Vector2(0, 86), Color.white.A(0.18f), null, "gloss");
            if (glyph == null) Ui.Icon(t, "ui_avatar", 190, new Vector2(-330, 0));
            else
            {
                var av = Ui.Framed(t, new Vector2(176, 176), new Vector2(-330, 0), Pal.Tile, Ui.Edge, 5f, "avatar");
                av.pixelsPerUnitMultiplier = 1.2f;
                Ui.Label(av.transform, glyph, 120, Pal.Ink, new Vector2(0, 6), new Vector2(176, 176), TextAnchor.MiddleCenter, Fonts.Brush);
            }
            Ui.Stroke(Ui.Label(t, name, 66, Pal.Paper, new Vector2(-70, 50), new Vector2(400, 90), TextAnchor.MiddleLeft, Fonts.Brush), Ui.Edge, 3f);
            Ui.Stroke(Ui.Label(t, RankRules.Name(tier), 42, Pal.Hex("FFE36A"), new Vector2(-70, -14), new Vector2(400, 60), TextAnchor.MiddleLeft, Fonts.Brush), Ui.Edge, 2.5f);
            Ui.RankBadge(t, tier, new Vector2(300, 70), 0.55f);
            var st = Ui.Label(t, Ui.RankStars(tier, stars), 48, Color.white, new Vector2(-70, -72), new Vector2(400, 60), TextAnchor.MiddleLeft);
            st.supportRichText = true;
            Ui.Stroke(st, Ui.Edge, 2f);
            Ui.Label(t, "胜率", 32, Pal.Paper.A(0.85f), new Vector2(300, -4), new Vector2(200, 50));
            Ui.Stroke(Ui.Label(t, (rate * 100f).ToString("0.0") + "%", 56, Pal.Paper, new Vector2(300, -60), new Vector2(240, 80)), Ui.Edge, 3f).fontStyle = FontStyle.Bold;
            return holder;
        }

        static void SlideIn(RectTransform t, float from)
        {
            var end = t.anchoredPosition;
            t.anchoredPosition = end + new Vector2(from, 0);
            Tween.Run(t, 0.35f, k => { if (t) t.anchoredPosition = end + new Vector2(from * (1f - Tween.OutBack(k)), 0); });
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        // ─────────────────────────── 自动截图（验收用） ───────────────────────────

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Directory.CreateDirectory(_shots);
            ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"{_shotIndex++:00}_{name}.png"));
            yield return null;
        }

        IEnumerator AutoShots()
        {
            int chapter = int.TryParse(Arg("-chapter"), out var c) ? Mathf.Clamp(c, 0, ChapterDef.StoryCount) : 0;
            Save.D.heroes.Add((int)HeroId.WuSong);
            Save.D.heroes.Add((int)HeroId.LinChong);
            ShowHome();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("home");
            _home.ShowCodex();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("codex");
            Destroy(_home.gameObject);
            ShowHome();
            _home.ShowShop();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("shop");

            StartBattle(chapter, true);
            for (int i = 0; i < 2; i++)
            {
                yield return new WaitForSecondsRealtime(1.6f);
                yield return Shot("scout");
            }
            _battle.Coach("开出来的白地才能摆字。\n招兵偶尔会掉铲子，上方铲子按钮看广告也能领。", 3f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("hint");
            int heroShots = 0;
            _battle.View.OnEvent += ev =>
            {
                if (ev.Side == 0 && ev.Type == Ev.HeroFormed && heroShots++ < 2) StartCoroutine(DelayedShot("hero", 0.5f));
                if (ev.Type == Ev.BossSpawn) StartCoroutine(DelayedShot("boss", 0.6f));
            };
            float t = 0;
            while (_battle != null && !_battle.M.Over && t < 150f)
            {
                yield return new WaitForSecondsRealtime(5f);
                t += 5f;
                if (t % 15f < 0.1f) yield return Shot("battle");
                if (Mathf.Approximately(t, 55f) || Mathf.Approximately(t, 100f))
                    for (int i = 0; i < 6; i++)
                    {
                        yield return Shot("fx");
                        yield return new WaitForSecondsRealtime(0.06f);
                    }
                if (Mathf.Approximately(t, 20f))
                {
                    _battle.View.ShowInfoForAnyPiece();
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot("info");
                }
                if (Mathf.Approximately(t, 35f))
                {
                    _battle.View.ShowShovelOffer();
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot("shovelOffer");
                    _battle.View.ShovelAd();
                    yield return new WaitForSecondsRealtime(1.0f);
                    yield return Shot("ad");
                    yield return new WaitForSecondsRealtime(3.0f);
                    yield return Shot("shovels");
                }
                if (Mathf.Approximately(t, 70f))
                {
                    _battle.View.RescueAd();
                    yield return new WaitForSecondsRealtime(4.2f);
                    yield return Shot("rescue");
                }
            }
            if (_battle != null) _battle.ForceEnd(true);
            yield return new WaitForSecondsRealtime(2.6f);
            yield return Shot("result");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        /// <summary>点选射程对照：-shots DIR -range 1。圆画在我方棋盘中央。</summary>
        IEnumerator RangeShots()
        {
            StartBattle(0, true);
            yield return new WaitForSecondsRealtime(9f);
            var view = _battle.View;
            view.Speed = 0f;
            var at = new Vector2(0f, BattleView.MyBottom + 3.2f);
            foreach (UnitKind k in Enum.GetValues(typeof(UnitKind)))
            {
                view.PreviewRange(UnitDef.Get(k).Range, at);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("range_" + k);
            }
            view.PreviewRange(UnitDef.Get(UnitKind.Gong).Range, new Vector2(BattleView.Left + 0.5f, BattleView.MyBottom + 0.5f));
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("range_corner");
            foreach (var id in new[] { HeroId.WuSong, HeroId.LinChong, HeroId.HuSanNiang, HeroId.LuZhiShen, HeroId.HuaRong })
            {
                var d = HeroDef.Get(id);
                view.PreviewRange(d.Range, at, true, d.Disha);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("range_" + id);
            }
            Application.Quit();
        }

        /// <summary>每张地图各开一局让电脑摆一会儿再截：-shots DIR -maps 1。</summary>
        IEnumerator MapShots()
        {
            foreach (var kv in ChapterDef.Maps)
            {
                int chapter = -1;
                for (int i = 0; i < ChapterDef.StoryCount && chapter < 0; i++)
                    if (ChapterDef.All[i].Map == kv.Value) chapter = i;
                if (chapter < 0) continue;
                if (_battle) Destroy(_battle.gameObject);
                _battle = null;
                StartBattle(chapter, true);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot("map_" + kv.Key + "_open");
                _battle.View.Speed = 3f;
                yield return new WaitForSecondsRealtime(9f);
                yield return Shot("map_" + kv.Key);
            }
            Application.Quit();
        }

        /// <summary>逐个放出兵种、好汉普攻和大招特效截图：-shots DIR -fx 1。</summary>
        /// <summary>兵种和等级验收：-shots DIR -units 1。刀枪弓骑各摆 1/3/5 级，放一队官兵走过来，连拍出手和走路。</summary>
        IEnumerator UnitShots()
        {
            StartBattle(0, true);
            yield return new WaitForSecondsRealtime(1.5f);
            _battle.StopAuto();
            var view = _battle.View;
            view.Speed = 0f;
            var board = _battle.M.Player.Board;
            var groups = new[]
            {
                new[] { Piece.Unit(UnitKind.Dao, 1), Piece.Unit(UnitKind.Dao, 3), Piece.Unit(UnitKind.Dao, 5), Piece.Unit(UnitKind.Qiang, 1),
                        Piece.Unit(UnitKind.Qiang, 3), Piece.Unit(UnitKind.Qiang, 5), Piece.Unit(UnitKind.Gong, 1), Piece.Unit(UnitKind.Gong, 3) },
                new[] { Piece.Unit(UnitKind.Qi, 1), Piece.Unit(UnitKind.Qi, 3), Piece.Unit(UnitKind.Qi, 5), Piece.Unit(UnitKind.Gong, 5),
                        Piece.Unit(UnitKind.Dao, 4), Piece.Unit(UnitKind.Qiang, 2), Piece.Unit(UnitKind.Qi, 2), Piece.Unit(UnitKind.Qi, 4) },
            };
            var kinds = new[] { EnemyKind.Zu, EnemyKind.Chai, EnemyKind.Jia, EnemyKind.Bu };
            for (int g = 0; g < groups.Length; g++)
            {
                view.Speed = 0f;
                for (int c = 0; c < Board.Cols; c++)
                    for (int r = 0; r < Board.Rows; r++)
                        board.Pieces[c, r] = null;
                int placed = 0;
                for (int r = Board.Rows - 1; r >= 0 && placed < groups[g].Length; r--)
                    for (int c = 0; c < Board.Cols && placed < groups[g].Length; c++)
                        if (board.Placeable(c, r)) board.Pieces[c, r] = groups[g][placed++];
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("units_lineup" + g);
                for (int i = 0; i < 10; i++) _battle.M.SpawnOn(_battle.M.Player, kinds[i % kinds.Length], 1.5f + i * 0.9f);
                view.Speed = 1f;
                yield return new WaitForSecondsRealtime(1.2f);
                for (int i = 0; i < 20; i++)
                {
                    yield return Shot("units" + g + "_" + i.ToString("00"));
                    yield return new WaitForSecondsRealtime(0.08f);
                }
            }
            Application.Quit();
        }

        /// <summary>好汉出手：-shots DIR -heroes LiKui,LinChong,...（给 1 就用默认那一串）。每组两位各占一行，放兵进来连拍。</summary>
        IEnumerator HeroShots(string arg)
        {
            var ids = new List<HeroId>();
            foreach (var s in (arg == "1" ? "LiKui,LinChong,HuaRong,WuYong,GongSunSheng,LingZhen,ZhangQing,LuZhiShen,HuSanNiang,WuSong,GuanSheng,XuNing" : arg).Split(','))
                if (Enum.TryParse(s.Trim(), out HeroId id)) ids.Add(id);
            StartBattle(0, true);
            yield return new WaitForSecondsRealtime(1.5f);
            _battle.StopAuto();
            var view = _battle.View;
            var side = _battle.M.Player;
            var board = side.Board;
            side.Items.Rack = new List<int> { (int)HeroId.ZhuWu };
            for (int g = 0; g * 2 < ids.Count; g++)
            {
                view.Speed = 0f;
                for (int c = 0; c < Board.Cols; c++)
                    for (int r = 0; r < Board.Rows; r++)
                        board.Pieces[c, r] = null;
                side.Pool.Clear();
                int row = Board.Rows - 1;
                for (int k = g * 2; k < Math.Min(ids.Count, g * 2 + 2); k++)
                {
                    var def = HeroDef.Get(ids[k]);
                    side.Pool.Add(def);
                    for (bool done = false; !done && row >= 0; row--)
                        for (int c = 0; c + def.Name.Length <= Board.Cols && !done; c++)
                        {
                            bool fits = true;
                            for (int i = 0; i < def.Name.Length; i++) fits &= board.Placeable(c + i, row);
                            if (!fits) continue;
                            for (int i = 0; i < def.Name.Length; i++) board.Pieces[c + i, row] = Piece.Hero(def.Name[i], 3);
                            done = true;
                        }
                }
                side.RecomputeHeroes();
                yield return new WaitForSecondsRealtime(1f);
                yield return Shot("heroes_lineup" + g);
                for (int i = 0; i < 10; i++) _battle.M.SpawnOn(side, i % 3 == 0 ? EnemyKind.Jia : EnemyKind.Zu, 1.5f + i * 0.8f);
                view.Speed = 1f;
                yield return new WaitForSecondsRealtime(1.6f);
                for (int i = 0; i < 24; i++)
                {
                    yield return Shot("heroes" + g + "_" + i.ToString("00"));
                    yield return new WaitForSecondsRealtime(0.06f);
                }
                side.Enemies.Clear();
            }
            Application.Quit();
        }

        IEnumerator FxShots()
        {
            StartBattle(0, true);
            yield return new WaitForSecondsRealtime(3.5f);
            var view = _battle.View;
            view.Speed = 0f;
            foreach (UnitKind k in Enum.GetValues(typeof(UnitKind)))
            {
                view.ShowcaseUnit(k, 3);
                yield return new WaitForSecondsRealtime(k == UnitKind.Gong ? 0.1f : 0.07f);
                yield return Shot("unit_" + k);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            foreach (HeroId id in Enum.GetValues(typeof(HeroId)))
            {
                var def = HeroDef.Get(id);
                if (def.NoAttack) continue;
                view.ShowcaseHero(id, false);
                yield return new WaitForSecondsRealtime(0.12f);
                yield return Shot("atk_" + id);
                yield return new WaitForSecondsRealtime(0.6f);
            }
            view.ShowcaseHero(HeroId.YanQing, true);
            yield return new WaitForSecondsRealtime(0.12f);
            yield return Shot("atk_YanQingCrit");
            yield return new WaitForSecondsRealtime(0.6f);
            for (int i = 0; i < 7; i++) _battle.M.SpawnOn(_battle.M.Player, i == 3 ? EnemyKind.Jia : EnemyKind.Zu, 2f + i * 1.3f);
            foreach (HeroId id in Enum.GetValues(typeof(HeroId)))
            {
                if (HeroDef.Get(id).Hidden) continue;
                view.ShowcaseUlt(id);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("ult_" + id);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("ult_" + id + "_b");
                yield return new WaitForSecondsRealtime(0.8f);
            }
            var board = _battle.M.Player.Board;
            int placed = 0;
            for (int c = 0; c < Board.Cols && placed < 6; c++)
                for (int r = 0; r < Board.Rows && placed < 6; r++)
                    if (board.Placeable(c, r) && board.Pieces[c, r] == null) { board.Pieces[c, r] = Piece.Unit((UnitKind)(placed % 3), 2 + placed % 2); placed++; }
            foreach (BossSkill sk in Enum.GetValues(typeof(BossSkill)))
            {
                view.ShowcaseBoss(sk);
                yield return new WaitForSecondsRealtime(0.45f);
                yield return Shot("boss_" + sk);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("boss_" + sk + "_hold");
                yield return new WaitForSecondsRealtime(0.8f);
            }
            view.ShowcaseBoss(BossSkill.Summon, true);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shot("boss_rage");
            Application.Quit();
        }

        /// <summary>结算缴获演出：-shots DIR -drop 1。兵器正在落下，以及落地之后各一张。</summary>
        IEnumerator DropShots()
        {
            Save.D.stars = 2;
            var win = new BattleResult { Chapter = 1, Win = true, Wave = 12, Kills = 230, Rains = 2 };
            win.Formed.Add(HeroId.WuSong);
            ResultPanel.Show(win, null, HeroId.WuSong);
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("drop_result");
            if (Ui.Root.Find("result")) Destroy(Ui.Root.Find("result").gameObject);
            ResultPanel.ShowLoot(HeroDef.Get(HeroId.ZhuTong), null);
            yield return new WaitForSecondsRealtime(1.25f);
            yield return Shot("drop_common");
            if (Ui.Root.Find("loot")) Destroy(Ui.Root.Find("loot").gameObject);
            ResultPanel.ShowLoot(HeroDef.Get(HeroId.WuSong), null);
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Shot("drop_fall");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("drop_relic");
            Application.Quit();
        }

        /// <summary>GM 入口：-shots DIR -gm 1。主界面按钮，以及跳过一回之后的面板。</summary>
        IEnumerator GmShots()
        {
            Save.D.unlocked = 0;
            Save.D.joined.Clear();
            ShowHome();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("gm_home");
            _home.ShowGm();
            yield return new WaitForSecondsRealtime(0.45f);
            yield return Shot("gm_panel");
            _home.GmSkip(1);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shot("gm_skipped");

            Save.D.unlocked = ChapterDef.StoryCount;
            Save.D.endlessRound = 2;
            Destroy(_home.gameObject);
            ShowHome();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("gm_hall_home");
            _home.ShowGm();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("gm_hall");
            _home.GmSkip(1);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shot("gm_hall_skipped");

            if (_home) Destroy(_home.gameObject);
            _home = null;
            OpenBattle(0, false);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("gm_battle");
            _battle.ShowBattleGm();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("gm_battle_panel");
            _battle.GmFinish(true);
            yield return new WaitForSecondsRealtime(2.6f);
            yield return Shot("gm_result");
            Application.Quit();
        }

        /// <summary>启动页：-shots DIR -load 1。</summary>
        IEnumerator LoadShots()
        {
            var loading = LoadingScreen.Open(transform);
            loading.SetFill(0.46f);
            yield return new WaitForSecondsRealtime(0.45f);
            yield return Shot("loading");
            yield return new WaitForSecondsRealtime(0.35f);
            Application.Quit();
        }

        /// <summary>第一回新手手势：-shots DIR -tut 1。</summary>
        IEnumerator TutShots()
        {
            OpenBattle(0, false);
            yield return new WaitForSecondsRealtime(0.4f);
            _battle.ShotPlay();
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Shot("tut_recruit");
            _battle.M.Player.RefreshCamp();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("tut_gold_first");
            _battle.M.Player.CampToCell(0, 2, 3);
            _battle.View.ExternalTick();
            _battle.NotifyPlaced();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("tut_gold_second");
            _battle.M.Player.CampToCell(1, 3, 3);
            _battle.View.ExternalTick();
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("tut_shijin_formed");
            Application.Quit();
        }

        /// <summary>只截局外界面：-shots DIR -ui 1。</summary>
        IEnumerator UiShots()
        {
            Save.D.coins = 117;
            Save.D.stars = 2;
            Save.D.tier = 13;
            Save.D.claimDay = Save.Today;
            Save.D.claimTier = 12;
            Save.D.claimStars = 3;
            Save.D.claimTaken = false;
            for (int i = 0; i < 25; i++) Save.WinStory(i);
            foreach (var id in Save.D.joined) Save.D.heroes.Add(id);
            Save.D.weapons.AddRange(new[] { (int)HeroId.WuSong, (int)HeroId.WuSong, (int)HeroId.WuSong, (int)HeroId.LinChong, (int)HeroId.LiKui, (int)HeroId.LiKui, (int)HeroId.HuaRong,
                (int)HeroId.LuZhiShen, (int)HeroId.ZhangHeng, (int)HeroId.SunErNiang });
            Save.D.rack.Add((int)HeroId.WuSong);
            Save.D.rack.Add((int)HeroId.LinChong);
            ShowHome();
            _home.ShowDaily();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("daily");
            Destroy(_home.gameObject);
            Save.D.claimTaken = true;
            ShowHome();
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("home");
            Save.D.claimTaken = false;

            Save.D.region = "山东";
            yield return Page(() => _home.ShowBoard(), "board");
            yield return Page(() => _home.ShowArmory(), "armory");
            yield return Page(() => { _home.ShowArmory(); _home.SelectWeapon((int)HeroId.WuSong); }, "armory_detail");
            yield return Page(() => { _home.ShowArmory(); _home.SelectWeapon((int)HeroId.LinChong); }, "armory_move");
            yield return Page(() => { _home.ShowArmory(); _home.SelectWeapon((int)HeroId.LiKui); }, "armory_off");
            yield return Page(() => { _home.ShowArmory(); _home.ShowForge(); }, "forge");
            yield return Page(() => _home.ShowCodex(), "codex");
            yield return Page(() => _home.ShowDailyBattle(), "daily_battle");
            yield return Page(() => _home.ShowChapters(), "chapters");
            yield return Page(() => JoinPanel.Show(new System.Collections.Generic.List<HeroId> { HeroId.LinChong }, 3, false, null), "join");
            Destroy(Ui.Root.Find("join")?.gameObject);
            yield return Page(() => JoinPanel.Show(new System.Collections.Generic.List<HeroId> { HeroId.ShiJin, HeroId.ZhuWu, HeroId.ChenDa, HeroId.YangChun }, 0, false, null), "join_group");
            Destroy(Ui.Root.Find("join")?.gameObject);
            yield return Page(() => JoinPanel.Show(new System.Collections.Generic.List<HeroId>(), 0, false, null), "lore");
            Destroy(Ui.Root.Find("join")?.gameObject);

            for (int i = 25; i < ChapterDef.StoryCount; i++) Save.WinStory(i);
            Save.D.endlessRound = 7;
            Save.D.endlessBest = 12;
            yield return Page(() => _home.ShowTeam(), "team");
            yield return Page(() => JoinPanel.ShowSeats(null), "seats");
            Destroy(Ui.Root.Find("seats")?.gameObject);

            Destroy(_home.gameObject);
            ShowHome();
            Save.D.coins = 360;
            _home.ShowShop();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("shop");
            int first = Save.D.shopOffer[0];
            Save.D.coins -= ShopItem.All[first].Price;
            ShopItem.All[first].Give();
            Save.D.shopSold.Add(first);
            Save.D.shovels = 2;
            _home.ShowShop();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("shop_bought");
            _home.ShowShop(true);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("lotto");
            _home.DebugSpin();
            yield return new WaitForSecondsRealtime(3.2f);
            yield return Shot("lotto_win");
            foreach (var id in new[] { 0, 1, 2, 3, 12, 13 })
                if (!ShopItem.All[id].Owned()) ShopItem.All[id].Give();
            Destroy(_home.gameObject);
            ShowHome();
            _home.ShowShop();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("shop_passive");

            Destroy(_home.gameObject);
            _home = null;
            Save.D.battles = 38;
            Save.D.wins = 27;
            var match = BuildMatch(1);
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("match");
            Destroy(match.gameObject);

            OpenBattle(1, false);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("intro");
            _battle.ShotItem();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("item");
            _battle.View.PreviewItemDrag(4, new Vector2(0.6f, BattleView.MyBottom + 2.2f));
            yield return Shot("item_drag");
            _battle.View.PreviewItemBubble(0);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("item_bubble");
            yield return new WaitForSecondsRealtime(1.2f);
            if (_battle.View.ShotShuTarget(out var shuAt)) _battle.View.PreviewItemDrag(2, shuAt);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("item_shu");
            _battle.View.ShotStoveInfo();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("item_stove");
            _battle.ShotPause();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("pause");
            Destroy(_battle.gameObject);
            _battle = null;

            var win = new BattleResult { Chapter = 1, Win = true, Wave = 12, Kills = 230, Rains = 2 };
            win.Formed.Add(HeroId.WuSong);
            win.Formed.Add(HeroId.ZhangShun);
            win.NewHeroes.Add(HeroId.ZhangShun);
            Save.D.stars = 2;
            ResultPanel.Show(win, null);
            yield return new WaitForSecondsRealtime(2.0f);
            yield return Shot("result_win");
            Destroy(Ui.Root.Find("result").gameObject);
            Save.D.stars = 3;
            ResultPanel.Show(new BattleResult { Chapter = 1, Win = false, Wave = 7, Kills = 96 }, null);
            yield return new WaitForSecondsRealtime(2.0f);
            yield return Shot("result_lose");
            Destroy(Ui.Root.Find("result").gameObject);

            AdStub.Show("双倍铜钱", null);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("ad");
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        IEnumerator Page(Action open, string name)
        {
            Destroy(_home.gameObject);
            ShowHome();
            yield return null;
            open();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot(name);
        }

        IEnumerator DelayedShot(string name, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            yield return Shot(name);
        }
    }
}
