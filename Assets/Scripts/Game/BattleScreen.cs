using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    public sealed class BattleResult
    {
        public int Chapter;
        /// <summary>聚义厅第几阵；0 是剧情回。</summary>
        public int Round;
        /// <summary>是否为聚义厅高难「天罡试炼」模式。</summary>
        public bool TiangangTrial;
        /// <summary>v1.3.7 炼狱天罡双倍重赏与双人结义共守模式标记。</summary>
        public bool Inferno;
        public bool Coop;
        public HeroId[] Pool;
        public bool Win;
        public bool Quit;
        public int Wave, Kills, Rains;
        /// <summary>GM 跳过时一定缴获兵器，方便看结算掉落。</summary>
        public bool GmDrop;
        /// <summary>每日一战：不动座次，当天首胜给铜钱。</summary>
        public bool Daily;
        public int BioIndex = -1;
        public int CampaignIndex = -1;
        /// <summary>这一局一定缴获兵器（每日一战首胜）。</summary>
        public bool SureDrop;
        public List<HeroId> Formed = new List<HeroId>();
        public List<HeroId> NewHeroes = new List<HeroId>();
    }

    /// <summary>一局战斗：对局、对手 AI、界面浮层（横幅、引导、暂停、结算）。</summary>
    public sealed class BattleScreen : MonoBehaviour
    {
        enum Tut { Recruit, Place, Merge, Gold, Hero, Rain, Dismiss, Dig, Danger, GoldSecond }

        public Match M { get; private set; }
        public BattleView View { get; private set; }
        public bool Autoplay;

        Action<BattleResult> _done;
        RivalAI _rival, _auto;
        /// <summary>截图摆好的阵不让自动下棋的 AI 去动。</summary>
        public void StopAuto() => _auto = null;
        RectTransform _overlay, _bannerLayer, _hint, _intro;
        Text _hintText;
        CanvasGroup _hintGroup;
        bool _hintWant;
        readonly Queue<Action> _banners = new Queue<Action>();
        float _bannerCd;
        bool _started, _ending, _hot;
        float _calm;
        Tut? _tut;
        float _tutT;
        float _bossSay;
        bool _tutorialRun;
        enum Aim { None, Recruit, Place, Merge, Gold, GoldSecond, Rescue, Dismiss }
        Aim _aim;
        float _handT;
        RectTransform _handRoot;
        Image _handImg, _handRing;
        RectTransform _penRescueBtn;
        Text _penRescueText;
        int _penRescueCount;
        float _penRescueCd;
        float _orphanSince = -1f;
        string _penLastTarget = "";
        bool _l1SafetyUsed;
        bool _gambleOfferUsed;
        RectTransform _gambleOfferLayer;

        public static BattleScreen Open(Transform host, ChapterDef ch, Camera cam, Loadout items, bool autoplay, Action<BattleResult> done)
        {
            var go = new GameObject("Battle");
            go.transform.SetParent(host, false);
            var s = go.AddComponent<BattleScreen>();
            s.Autoplay = autoplay;
            s._done = done;
            s.Init(ch, cam, items);
            return s;
        }

        void Init(ChapterDef ch, Camera cam, Loadout items)
        {
            uint seed = ch.IsDaily ? ch.Seed : (uint)(DateTime.Now.Ticks & 0x7fffffff);
            M = new Match(ch, seed, items);
            M.Hold = true;
            M.AutoPauseOnDecree = !Autoplay;
            bool onboarding = ch.MaxWaves > 0;
            M.Rival.IncomeMul = ch.RivalIncome + (onboarding ? 0f : Mathf.Min(0.1f, Save.Major * 0.012f));
            float skill = Mathf.Clamp01(ch.RivalSkill + (onboarding ? 0f : Save.Major * 0.015f));
            _rival = new RivalAI(M.Rival, skill, seed + 99);
            if (Autoplay) _auto = new RivalAI(M.Player, 0.9f, seed + 7);

            View = gameObject.AddComponent<BattleView>();
            View.Build(M, cam);
            Sfx.PreloadBattleVoices(M.Player.Pool);
            View.OnEvent += OnSimEvent;
            View.OnPauseClicked += ShowPause;
            View.OnPlaced += OnPiecePlaced;
            View.OnGambleNeedOffer += TryOpenGambleJackpotOffer;
            if (Autoplay) { View.InputEnabled = false; View.Speed = 2f; }

            _overlay = Ui.Rect(Ui.Root, "BattleOverlay");
            _overlay.anchorMin = Vector2.zero;
            _overlay.anchorMax = Vector2.one;
            _overlay.offsetMin = _overlay.offsetMax = Vector2.zero;
            _bannerLayer = Ui.Rect(_overlay, "banners");
            BuildHint();

            _tutorialRun = ch.Index == 0 && !ch.IsDaily && !ch.IsEndless && !ch.IsBio && !ch.IsCampaign && !Save.Tut((int)Tut.Hero) && !Autoplay;
            if (_tutorialRun) M.Player.TutorialScript = true;
            // 前两回新手爽感护航：未自带代笔时赠 1 支体验版「萧让代笔」，首回额外赠 10 炊饼，消除新人前期卡字挫败
            if (!Autoplay && !ch.IsDaily && !ch.IsEndless && !ch.IsBio && !ch.IsCampaign && ch.Index <= 1)
            {
                if (M.Player.Items.Pen <= 0) M.Player.Items.Pen = 1;
                if (ch.Index == 0) M.Player.Buns += 10;
            }
            bool storyReplay = !Autoplay && !ch.IsDaily && !ch.IsEndless && !ch.IsBio && !ch.IsCampaign && !_tutorialRun && ch.Index < Save.D.unlocked;
            if (Autoplay) Begin();
            else if (_tutorialRun)
            {
                // 第一回新手跳过大段文字墙，3 秒直达棋盘招兵拼出「九纹龙史进」
                Begin();
                Banner("第一回 · 史家村", "点「聚义」凑出九纹龙史进，一枪横扫官兵！", Pal.Gold, 1.35f);
            }
            else if (storyReplay)
            {
                Begin();
                var nem = HeroDef.Get(ch.Boss.Nemesis).Name;
                Banner($"第{BattleView.ToCn(ch.Index + 1)}回 · {ch.Name}", $"头目 {ch.Boss.Name} · 克星 {nem}（伤×5）", Pal.Gold, 1.15f);
            }
            else ShowIntro(ch, items);
            BuildBattleGm();
        }

        bool _gmDrop;

        /// <summary>右上角 GM。开场盖住棋盘时也在最上层，点了就能结束这一局。</summary>
        void BuildBattleGm()
        {
            if (!Gm.Allowed) return;
            var btn = Ui.CartoonBtn(_overlay, "GM", new Vector2(112, 60), Vector2.zero, Ui.BtnRed, ShowBattleGm, 34);
            Ui.Anchor(btn, 1f, 1f);
            btn.anchoredPosition = new Vector2(-80, -50);
            btn.SetAsLastSibling();
        }

        public void ShowBattleGm()
        {
            if (M.Over || _ending) return;
            View.Paused = true;
            var layer = Ui.Fill(_overlay, new Color(0, 0, 0, 0.72f), true, "gm");
            var card = Ui.WoodPanel(layer, new Vector2(820, 920), new Vector2(0, 40));
            Ui.Title(card, "GM", new Vector2(0, 440));
            Ui.CloseX(card, new Vector2(-404, 446), () =>
            {
                View.Paused = false;
                Destroy(layer.gameObject);
            });
            Ui.Label(card, "直接结束这一局，或一键实测「萧让代笔 + 宿命对决」。", 30, Pal.InkSoft,
                new Vector2(0, 290), new Vector2(720, 80));
            Ui.CartoonBtn(card, "实测代笔与宿命", new Vector2(560, 114), new Vector2(0, 140), Ui.BtnOrange, () =>
            {
                Destroy(layer.gameObject);
                View.Paused = false;
                GmSetupPenAndNemesis();
            }, 44);
            Ui.CartoonBtn(card, "胜利结算", new Vector2(560, 114), new Vector2(0, -4), Ui.BtnRed, () =>
            {
                Destroy(layer.gameObject);
                GmFinish(true);
            }, 46);
            Ui.CartoonBtn(card, "失败结算", new Vector2(560, 114), new Vector2(0, -148), Ui.BtnDark, () =>
            {
                Destroy(layer.gameObject);
                GmFinish(false);
            }, 46);
            Ui.CartoonBtn(card, "查看军情密报", new Vector2(560, 100), new Vector2(0, -286), Ui.BtnYellow, () =>
            {
                Destroy(layer.gameObject);
                View.Paused = false;
                View.ShowChapterIntel();
            }, 40, null, Pal.Ink);
            layer.SetAsLastSibling();
            Tween.Pop(card, 0.25f);
        }

        /// <summary>GM 一键布置反痛点验收现场：发2支萧让代笔、摆出克星前半孤字与邻格小兵、放出本回头目。</summary>
        void GmSetupPenAndNemesis()
        {
            if (_intro) { Destroy(_intro.gameObject); _intro = null; }
            if (!_started) Begin();
            M.Hold = false;
            var s = M.Player;
            s.Items.Pen = Mathf.Max(2, s.Items.Pen + 2);
            s.PenCd = 0f;
            var nemDef = HeroDef.Get(M.Chapter.Boss.Nemesis);
            // 找两格并排可放地，左放克星首字（孤字助威），右放1级刀兵（既可拖代笔点孤字，也可点小兵当场化字成将）
            bool placed = false;
            for (int r = Board.Rows - 1; r >= 0 && !placed; r--)
                for (int c = 0; c + 1 < Board.Cols && !placed; c++)
                {
                    if (!s.Board.Placeable(c, r) || !s.Board.Placeable(c + 1, r)) continue;
                    s.Board.Pieces[c, r] = Piece.Hero(nemDef.Name[0], 2);
                    s.Board.Pieces[c + 1, r] = Piece.Unit(UnitKind.Dao, 2);
                    placed = true;
                }
            s.RecomputeHeroes();
            bool hasBoss = false;
            foreach (var e in s.Enemies) if (!e.Dead && e.Boss != null) hasBoss = true;
            if (!hasBoss) M.SpawnOn(s, EnemyKind.Boss, Tuning.SpawnCover + 0.6f);
            ShowHint($"已发「萧让代笔×2」并摆好「{nemDef.Name[0]}」字与头目！\n把左下角代笔拖到「{nemDef.Name[0]}」或右边刀兵上即可成将并触发宿命对决！", 8f);
        }

        public void GmFinish(bool win)
        {
            if (M.Over || _ending) return;
            if (_intro) Destroy(_intro.gameObject);
            View.Paused = false;
            if (win)
            {
                if (M.Wave < 4) M.Wave = 4;
                _gmDrop = true;
            }
            else if (M.Wave < 1) M.Wave = 1;
            M.Over = true;
            M.Winner = win ? 0 : 1;
            OnEnd(win);
        }

        void OnDestroy()
        {
            if (_overlay) Destroy(_overlay.gameObject);
        }

        void Begin()
        {
            PlayCalm();
            _started = true;
            M.Hold = false;
            Analytics.LevelStart(M.Chapter.Index + 1, M.Chapter.Name);
            if (!Autoplay) LogLoadout(M.Player.Items);
            if (_tutorialRun && !Save.Tut((int)Tut.Recruit))
            {
                M.Hold = true;
                StartTut(Tut.Recruit);
            }
            if (!Autoplay && M.Player.Items != null && SocialAssistRules.IsValidBorrowHero(M.Player.Items.AssistHero))
            {
                var adef = HeroDef.Get((HeroId)M.Player.Items.AssistHero);
                int astar = SocialAssistRules.ClampAssistStar(M.Player.Items.AssistStar);
                string owner = string.IsNullOrEmpty(M.Player.Items.AssistOwner) ? "梁山义兄" : M.Player.Items.AssistOwner;
                Banner("义兄跨山驰援！", $"{owner}的 {astar}★{adef.Name} 已携2级金字+12炊饼进寨助阵！", Pal.GoldBright, 1.45f);
            }
        }

        /// <summary>截图用：跳过开场，直接进第一回引导。</summary>
        public void ShotPlay()
        {
            if (_intro) Destroy(_intro.gameObject);
            _intro = null;
            if (!_started) Begin();
        }

        void Update()
        {
            TickHint();
            if (!_started || M.Over || _ending) { HideHand(); UpdateBanners(); return; }
            if (!View.Paused && !M.Hold)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.1f) * View.Speed;
                if (Autoplay && M.Player.ComboReady && M.Player.HasVisibleEnemy())
                    M.Player.CastComboUlt();
                _rival.Tick(dt);
                _auto?.Tick(dt);
            }
            UpdateTutorial();
            UpdateL1SafetyNet();
            UpdatePenRescueOffer();
            TickHand();
            UpdateBanners();
            UpdateMusic();
        }

        /// <summary>头目还在场，或宋江只剩最后一颗心、官兵摸到跟前，就换成「大闹」。险情过去四秒再回到「聚义」，避免来回切。</summary>
        void UpdateMusic()
        {
            bool hot = M.Player.InDanger || BossAlive();
            if (hot) { _hot = true; _calm = 0f; }
            else if (_hot) _calm += Time.unscaledDeltaTime;
            if (hot || (_hot && _calm < 4f)) Sfx.PlayCrisis();
            else { _hot = false; PlayCalm(); }
        }

        /// <summary>聚义厅车轮战和终章「蓼儿洼」平时放「百八聚义」，其余各回放「聚义」。</summary>
        void PlayCalm()
        {
            if (Epic(M.Chapter)) Sfx.PlayEpic();
            else Sfx.PlayBattle();
        }

        public static bool Epic(ChapterDef ch) => ch.IsEndless || ch.Index == ChapterDef.StoryCount - 1;

        bool BossAlive()
        {
            foreach (var s in new[] { M.Player, M.Rival })
                foreach (var e in s.Enemies)
                    if (!e.Dead && e.Def.Kind == EnemyKind.Boss) return true;
            return false;
        }

        // ─────────────────────────── 开场 ───────────────────────────

        void ShowIntro(ChapterDef ch, Loadout items)
        {
            var layer = Ui.Fill(_overlay, new Color(0.08f, 0.06f, 0.04f, 0.78f), true, "intro");
            _intro = layer;
            var card = Ui.WoodPanel(Ui.Fit(layer, 1420), new Vector2(940, 1240), new Vector2(0, 40), Pal.Hex("8C6B4E"), Pal.Paper);
            string head = ch.IsDaily ? "每日一战 · 今天人人同一阵"
                : ch.IsBio ? $"好汉列传 · 第{BattleView.ToCn((ch.BioIndex % 3) + 1)}折"
                : ch.IsCampaign ? $"水泊名役 · 第{BattleView.ToCn(ch.CampaignIndex + 1)}幕"
                : ch.IsEndless ? "聚义厅 · 车轮战"
                : $"第{BattleView.ToCn(ch.Index + 1)}回 · {ch.Act}";
            Ui.Label(card.transform, head, 42, Pal.InkSoft, new Vector2(0, 500), new Vector2(800, 64));
            Ui.Label(card.transform, ch.Name, 140, Pal.Ink, new Vector2(0, 385), new Vector2(860, 170), TextAnchor.MiddleCenter, Fonts.Brush);
            if (!string.IsNullOrEmpty(ch.Hui))
                Ui.Label(card.transform, "《水浒传》" + ch.Hui, 32, Pal.Hex("9A6A1E"), new Vector2(0, 285), new Vector2(860, 50));
            Ui.Label(card.transform, ch.Story, 38, Pal.InkSoft, new Vector2(0, 160), new Vector2(800, 200), TextAnchor.MiddleLeft);

            var names = new List<string>();
            int guestId = items != null ? items.GuestHero : -1;
            int assistId = items != null && SocialAssistRules.IsValidBorrowHero(items.AssistHero) ? items.AssistHero : -1;
            foreach (var d in M.Player.Pool)
            {
                if (!d.Hidden)
                {
                    string suffix = (int)d.Id == assistId ? "(义兄)" : (int)d.Id == guestId ? "(亲兵)" : "";
                    names.Add(d.Name + suffix);
                }
            }
            Ui.Label(card.transform, "本回好汉：" + string.Join("  ", names), 38, Pal.Gold, new Vector2(0, 20), new Vector2(820, 70));
            if (ch.IsDaily)
                Ui.Label(card.transform, Save.DailyWonToday ? $"今日军令：{ch.RuleDesc}" : $"今日首胜：铜钱 ×{Save.DailyCoinsReward}，必掉兵器　{ch.RuleTitle}（好汉伤+25%）",
                    32, Save.DailyWonToday ? Pal.InkSoft : Pal.Red, new Vector2(0, -55), new Vector2(840, 90));
            else if (ch.IsCampaign)
            {
                var wpHero = HeroDef.Get(ChapterDef.CampaignMetas[ch.CampaignIndex].RewardWeaponHero);
                string camLine = Save.CampaignCleared(ch.CampaignIndex)
                    ? $"战场天象【{ch.RuleTitle}】{ch.ShortRuleDesc}"
                    : $"【{ch.RuleTitle}】{ch.ShortRuleDesc}\n破阵开锋必夺{Weapons.Grades[Mathf.Clamp(wpHero.WGrade, 0, 3)]}「{wpHero.Weapon}」+ 铜钱 ×{Save.CampaignFirstRewardCoins}";
                Ui.Label(card.transform, camLine, 28, Save.CampaignCleared(ch.CampaignIndex) ? Pal.InkSoft : Pal.Red, new Vector2(0, -55), new Vector2(840, 90));
            }
            else if (ch.IsBio)
            {
                var bioHero = HeroDef.Get(ChapterDef.BioHeroes[ch.BioIndex / 3].Hero);
                bool willFull = (ch.BioIndex % 3) == 2;
                string bioGain = willFull
                    ? $"折子戏（免体力）· 首通钤「{bioHero.Star}金印」启定场诗 + 铜钱 ×{Save.BioFirstRewardCoins}"
                    : $"折子戏（免体力）· 首通钤折子印鉴 + 赏铜钱 ×{Save.BioFirstRewardCoins}";
                Ui.Label(card.transform, Save.BioCleared(ch.BioIndex)
                    ? $"此折已钤印 · 重温{bioHero.Name}水浒名场面（不记座次）"
                    : bioGain,
                    29, Save.BioCleared(ch.BioIndex) ? Pal.InkSoft : Pal.Red, new Vector2(0, -55), new Vector2(840, 90));
            }
            else if (ch.Joins.Length > 0)
            {
                var j = new List<string>();
                foreach (var id in ch.Joins) j.Add(HeroDef.Get(id).Nick + HeroDef.Get(id).Name);
                bool done = Save.Joined(ch.Joins[0]);
                Ui.Label(card.transform, (done ? "已入伙：" : "胜后入伙：") + string.Join("、", j), 34, done ? Pal.InkSoft : Pal.Red,
                    new Vector2(0, -55), new Vector2(840, 90));
            }
            var nem = HeroDef.Get(ch.Boss.Nemesis).Name;
            Ui.Label(card.transform, $"头目：{ch.Boss.Title}{ch.Boss.Name}（{ch.Boss.SkillText}）\n克星：{nem}，对他伤害 ×5", 34, Pal.RedDeep,
                new Vector2(0, -170), new Vector2(820, 120));
            string goalLine = ch.MaxWaves > 0
                ? $"本回共 {BattleView.ToCn(ch.MaxWaves)} 波 · 守住宋江并击退{ch.Boss.Name}即胜"
                : $"宿敌：{ch.RivalName}（战法：{ch.RivalStyleLabel}）";
            Ui.Label(card.transform, goalLine, 32, Pal.InkSoft, new Vector2(0, -260), new Vector2(840, 56));
            if (items != null && ItemSummary(items).Length > 0)
                Ui.Label(card.transform, "随身：" + ItemSummary(items), 32, Pal.Willow, new Vector2(0, -320), new Vector2(800, 56));
            if (items != null && GearSummary(items).Length > 0)
            {
                string rack = "兵器架：" + GearSummary(items) + "（凑出好汉就自动发）";
                Ui.Label(card.transform, rack, rack.Length > 24 ? 28 : 32, Pal.Willow, new Vector2(0, -378), new Vector2(860, 48));
            }

            if (!Autoplay) Analytics.IntroShow(ch.Index + 1, ch.Name);
            var startBtn = Ui.CartoonBtn(card.transform, "开  战", new Vector2(480, 140), new Vector2(0, -470), Ui.BtnRed, () =>
            {
                Destroy(layer.gameObject);
                Begin();
                Banner("官军探马", "看清来路，趁官兵未到先征兵布阵", Pal.Gold, 1.1f);
            }, 68);
            Tween.Run(startBtn, 999f, k =>
            {
                if (startBtn) startBtn.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(k * 999f * 4.5f));
            });
            Tween.Pop(card.transform, 0.4f);
        }

        static void LogLoadout(Loadout l)
        {
            var passives = new List<string>();
            var actives = new List<string>();
            if (l.Gang) passives.Add("gang");
            if (l.Flag) passives.Add("flag");
            if (l.Marsh) passives.Add("marsh");
            if (l.Stele) passives.Add("stele");
            if (l.Xuming) passives.Add("xuming");
            if (l.Shovels > 0) passives.Add("shovel");
            if (l.Far) passives.Add("far");
            if (l.Stove) passives.Add("stove");
            if (l.Wine) passives.Add("wine");
            if (l.MengHan > 0) actives.Add("menghan");
            if (l.TianShu > 0) actives.Add("tianshu");
            if (l.Baozi > 0) actives.Add("baozi");
            if (l.Fu > 0) actives.Add("fu");
            if (l.Trap > 0) actives.Add("trap");
            if (l.Pen > 0) actives.Add("pen");
            if (l.JieLiang > 0) actives.Add("jieliang");
            if (l.WarDrum > 0) actives.Add("wardrum");
            Analytics.Loadout(string.Join(",", passives), string.Join(",", actives), l.Rack != null ? l.Rack.Count : 0);
        }

        public static string ItemSummary(Loadout l)
        {
            var parts = new List<string>();
            if (l.Gang) parts.Add("生辰纲");
            if (l.Flag) parts.Add("替天行道旗");
            if (l.Marsh) parts.Add("水泊");
            if (l.Stele) parts.Add("石碣");
            if (l.MengHan > 0) parts.Add("蒙汗药×" + l.MengHan);
            if (l.TianShu > 0) parts.Add("天书×" + l.TianShu);
            if (l.Baozi > 0) parts.Add("包子×" + l.Baozi);
            if (l.Xuming) parts.Add("续命丹");
            if (l.Shovels > 0) parts.Add("铲子×" + l.Shovels);
            if (l.Fu > 0) parts.Add("攻速符×" + l.Fu);
            if (l.Trap > 0) parts.Add("陷阱×" + l.Trap);
            if (l.Pen > 0) parts.Add("代笔×" + l.Pen);
            if (l.JieLiang > 0) parts.Add("借粮×" + l.JieLiang);
            if (l.WarDrum > 0) parts.Add("战鼓×" + l.WarDrum);
            if (l.Far) parts.Add("御敌千里");
            if (l.Stove) parts.Add("十字坡灶");
            if (l.Wine) parts.Add("招贤酒");
            return string.Join("、", parts);
        }

        /// <summary>兵器架上按顺序的兵器名。长名字只留最后两字，跟棋盘角标一样。</summary>
        public static string GearSummary(Loadout l)
        {
            if (l == null || l.Rack == null) return "";
            var parts = new List<string>();
            foreach (var w in l.Rack)
            {
                if (w < 0 || w >= HeroDef.All.Length) continue;
                var weapon = HeroDef.Get((HeroId)w);
                if (string.IsNullOrEmpty(weapon.Weapon)) continue;
                parts.Add(weapon.Weapon.Length <= 4 ? weapon.Weapon : weapon.Weapon.Substring(weapon.Weapon.Length - 2));
            }
            return string.Join("、", parts);
        }

        // ─────────────────────────── 事件 → 横幅 ───────────────────────────

        void OnSimEvent(SimEvent ev)
        {
            bool mine = ev.Side == 0;
            switch (ev.Type)
            {
                case Ev.HeroFormed when mine:
                {
                    var d = HeroDef.Get((HeroId)ev.B);
                    bool fresh = !Save.D.heroes.Contains((int)d.Id);
                    if (ev.Flag == 0) HeroBanner(d, fresh);
                    if (_tutorialRun) Analytics.TutorialStep("hero_formed");
                    if (_tut == Tut.Gold || _tut == Tut.GoldSecond || _tut == Tut.Hero) CompleteTut();
                    if (_tutorialRun)
                    {
                        Save.SetTut((int)Tut.Gold);
                        Save.SetTut((int)Tut.GoldSecond);
                        Save.SetTut((int)Tut.Hero);
                        M.Hold = false;
                        if (!Save.Tut((int)Tut.Place)) StartTut(Tut.Place);
                    }
                    break;
                }
                case Ev.WaveStart when ev.A == 1:
                    Sfx.Play(Snd.Warn, 0.7f);
                    Banner("官兵来了！", "守住宋江，别让他们碰到哥哥", Pal.Red, 0.9f);
                    break;
                case Ev.Rain when mine:
                    Banner("及时雨宋公明！", $"撒钱炊饼 +{ev.Val:0} · 5秒内下回聚义半价（仅{ev.Flag}饼）！", Pal.Gold, 1.15f);
                    if (!Save.Tut((int)Tut.Rain)) { Save.SetTut((int)Tut.Rain); ShowHint("宋江每掉一颗心就会撒钱（及时雨），\n且5秒内聚义半价，赶紧爆兵反推！", 4.5f); }
                    break;
                case Ev.TraitorFlee when mine:
                    Sfx.Play(Snd.Rain, 0.9f, 1.15f);
                    Banner(ev.Text + " 抱头鼠窜！", $"奸贼吓破苦胆，丢下买命钱 +{ev.Val:0} 炊饼逃之夭夭！", Pal.Gold, 1.25f);
                    break;
                case Ev.EliteBounty:
                    if (mine)
                    {
                        Sfx.Play(Snd.Join, 0.75f);
                        string extra = ev.Flag > 0 ? " + 方便铲×1" : "";
                        Banner("先登斩捕头！", $"抢在宿敌前诛杀捕头，夺悬赏炊饼 +{ev.Val:0}{extra}", Pal.Gold, 1.0f);
                    }
                    break;
                case Ev.EasterCombo when mine:
                {
                    var hd = HeroDef.Get((HeroId)ev.B);
                    Sfx.Play(Snd.Hero, 0.85f);
                    string sub = ev.Flag == 1 ? (ev.Val > 0 ? "义兄震退群敌，鲁智深赠方便铲×1！" : "义兄震退群敌，同护梁山！")
                        : ev.Flag == 2 ? "武松护兄怒斩强敌，炊饼额外 +2！"
                        : "矮脚虎助威抢攻，宋江喜获护盾！";
                    Banner($"{hd.Name}：{ev.Text}", sub, Pal.Red, 1.15f);
                    break;
                }
                case Ev.BossSpawn:
                {
                    var nem = HeroDef.Get(M.Chapter.Boss.Nemesis).Name;
                    Banner(M.Chapter.Boss.Name + " 来了！", $"{M.Chapter.Boss.SkillText} · 克星：{nem}", Pal.RedDeep, 1.1f);
                    break;
                }
                case Ev.Bond when mine:
                {
                    Bond b = null;
                    foreach (var x in Bond.All) if (x.Name == ev.Text) b = x;
                    Sfx.Play(Snd.Join, 0.8f);
                    string sub = b != null
                        ? $"伤+{Mathf.RoundToInt(ev.Val * 100)}% · 【{Bond.TraitName(b.Trait)}】{Bond.TraitDesc(b.Trait)}"
                        : $"伤害 +{Mathf.RoundToInt(ev.Val * 100)}%";
                    Banner("羁绊　" + ev.Text, sub, Pal.Hex("B5651D"), 1.25f);
                    break;
                }
                case Ev.NemesisDuel when mine:
                {
                    var hd = HeroDef.Get((HeroId)ev.B);
                    Sfx.Play(Snd.Hero, 0.9f);
                    Banner($"宿命对决　{hd.Name}！", $"{ev.Text}", Pal.Red, 1.35f);
                    break;
                }
                case Ev.EliteWarn:
                    Banner("捕头来袭", "戴面具的捕头血厚，集中火力", Pal.Hex("3B2050"), 0.8f);
                    break;
                case Ev.ItemUsed when mine:
                {
                    string sub = ev.Flag == 3 ? "十二秒内全军出手快四成"
                        : ev.Flag == 4 ? "官兵跌进去，一时爬不上来"
                        : ev.Flag == 5 ? "圣手书生挥毫补字，好汉应召而来"
                        : ev.Flag == 6 ? $"顺走宿敌粮草 +{ev.Val:0} 炊饼，对面阵地迷雾四起"
                        : ev.Flag == 7 ? "双军战鼓齐鸣攻速暴涨，我军好汉绝技提速！" : "";
                    Banner(ev.Text + "！", sub, ev.Flag == 3 || ev.Flag == 5 || ev.Flag == 6 || ev.Flag == 7 ? Pal.Gold : Pal.Willow, 0.95f);
                    break;
                }
                case Ev.Ult when ev.Flag == 1 && mine:
                {
                    if (Time.unscaledTime < _bossSay) break;
                    _bossSay = Time.unscaledTime + 3f;
                    var skill = (BossSkill)ev.B;
                    Banner(M.Chapter.Boss.Name + "·" + BossDef.SkillName(skill), BossDef.SkillDesc(skill, M.Chapter.Boss.Nemesis), Pal.RedDeep, 0.8f);
                    break;
                }
                case Ev.BossRage when mine:
                    _bossSay = Time.unscaledTime + 2f;
                    Banner(ev.Text + " 狂暴了！", "血量过半：脚步更快，绝技放得更勤", Pal.Red, 0.9f);
                    break;
                case Ev.Shovels when mine && ev.Val == 1:
                    Banner("方便铲！", "鲁智深送来一把铲子，拖到草地上开荒", Pal.Willow, 0.8f);
                    break;
                case Ev.Rescue when mine:
                    Banner("公孙胜仗剑作法！", "狂风卷退官兵，炊饼+12，在场兵丁升阶助阵！", Pal.Red, 1.3f);
                    break;
                case Ev.Dig when mine && !Save.Tut((int)Tut.Dig):
                    Save.SetTut((int)Tut.Dig);
                    ShowHint("开出来的白地才能摆字。\n招兵偶尔会掉铲子，上方铲子按钮看广告也能领。", 5f);
                    break;
                case Ev.Merge when mine:
                    if (_tut == Tut.Merge) { Analytics.TutorialStep("merge_unit"); CompleteTut(); }
                    break;
                case Ev.Recruit when mine:
                    if (_tut == Tut.Recruit)
                    {
                        Analytics.TutorialStep("recruit");
                        CompleteTut();
                        if (_tutorialRun && !Save.Tut((int)Tut.Hero) && HasGoldPairInCamp(M.Player))
                        {
                            M.Hold = true;
                            StartTut(Tut.Gold);
                        }
                        else StartTut(Tut.Place);
                    }
                    break;
                case Ev.DecreeOffer:
                    if (Autoplay) M.PickDecree(0);
                    else ShowDecreeModal();
                    break;
                case Ev.DecreePicked when ev.Flag == 1:
                {
                    var rd = RivalDecreeDef.Get((RivalDecreeId)ev.A);
                    Banner($"宿敌颁令 · {rd.Name}", rd.Desc, Pal.RedDeep, 1.15f);
                    break;
                }
                case Ev.Gamble when mine:
                    Analytics.BattleGamble(ev.Flag, ev.B == 2 ? 0 : GambleRules.Cost, ev.B >= 1);
                    if (ev.Flag >= GambleRules.TierJackpot)
                    {
                        string title = ev.B == 2 ? "豪赌直通大吉！" : ev.B == 1 ? "保底大吉！" : "欧皇爆将！";
                        Banner(title, $"{ev.Text} · 额外返还 +{ev.Val:0} 炊饼！", Pal.Gold, 1.05f);
                    }
                    break;
                case Ev.ComboUlt when mine:
                {
                    var combo = ComboDef.Get(ev.A);
                    Analytics.BattleComboUlt(combo.Id, combo.Name, Mathf.RoundToInt(ev.Val));
                    ComboBanner(combo);
                    break;
                }
                case Ev.End:
                    OnEnd(ev.A == 0);
                    break;
            }
        }

        RectTransform _decreeLayer;

        bool TryOpenGambleJackpotOffer()
        {
            if (Autoplay || _tutorialRun || _gambleOfferUsed || M.Over || _ending || _gambleOfferLayer != null) return false;
            if (!M.Player.CanGambleJackpotFree || AdStub.Left("豪赌大吉") == 0) return false;
            ShowGambleJackpotOffer(false);
            return true;
        }

        /// <summary>v1.3.2 主动决策式高质感 IAA 卡（&lt;30字 · 唯一全宽主焦CTA + 体面次级退路 + 静默宝箱联动）。</summary>
        public void ShowGambleJackpotOffer(bool forAudit = false)
        {
            if (_gambleOfferLayer) Destroy(_gambleOfferLayer.gameObject);
            if (!forAudit && (M.Over || _ending)) return;
            View.Paused = true;
            M.Hold = true;

            var layer = Ui.Fill(_overlay, new Color(0.06f, 0.04f, 0.03f, 0.76f), true, "gambleOffer");
            _gambleOfferLayer = layer;
            var card = Ui.WoodPanel(Ui.Fit(layer, 920), new Vector2(820, 680), new Vector2(0, 10), Pal.Hex("B83227"), Pal.Hex("F4E7C8"));

            void Dismiss()
            {
                if (_gambleOfferLayer) Destroy(_gambleOfferLayer.gameObject);
                _gambleOfferLayer = null;
                View.Paused = false;
                M.Hold = false;
            }

            Ui.Title(card, "豪赌直通大吉", new Vector2(0, 326), 74);
            Ui.CloseX(card, new Vector2(-404, 326), Dismiss);

            var glow = Ui.Box(card, new Vector2(204, 204), new Vector2(0, 158), Pal.Hex("F6C531").A(0.42f), Art.SoftDot, "glow");
            glow.type = Image.Type.Simple;
            Ui.Icon(card, "ui_chest", 126, new Vector2(0, 158));

            Ui.Label(card, "免15炊饼 · 直出2级紧缺金字", 42, Pal.Ink, new Vector2(0, 38), new Vector2(740, 56), TextAnchor.MiddleCenter, Fonts.Brush);
            var sub = Ui.Label(card, "精准听牌凑将 · 额外返还 +5 炊饼", 28, Pal.RedDeep, new Vector2(0, -18), new Vector2(720, 44));
            sub.fontStyle = FontStyle.Bold;

            var cta = Ui.CartoonBtn(card, "直通大吉", new Vector2(560, 112), new Vector2(0, -118), Ui.BtnRed, () =>
            {
                AdStub.Show("豪赌大吉", () =>
                {
                    _gambleOfferUsed = true;
                    Dismiss();
                    if (M.Player.GambleJackpotFree())
                        Sfx.Play(Snd.Hero, 0.9f, 1.15f);
                });
            }, 48, "ui_video");
            AdStub.Badge(cta, new Vector2(248, 52), "豪赌大吉");

            var laterHit = Ui.Box(card, new Vector2(360, 58), new Vector2(0, -206), Color.clear, null, "laterHit");
            laterHit.raycastTarget = true;
            Ui.Label(laterHit.transform, "稍后再说", 30, Pal.InkSoft, Vector2.zero, new Vector2(340, 48)).fontStyle = FontStyle.Bold;
            Ui.Tap(laterHit, Dismiss);

            int curAds = Save.TodayAdTotal;
            string chestHint;
            if (Save.AdMilestonePendingCount > 0)
            {
                chestHint = $"★ 聚义宝箱已达标（今日{curAds}次）· 回寨直接开箱";
            }
            else
            {
                int nextNeed = 10;
                for (int i = 0; i < AdMilestoneRules.Tiers.Length; i++)
                    if (!Save.AdMilestoneClaimed(i)) { nextNeed = AdMilestoneRules.Tiers[i].NeedAds; break; }
                chestHint = $"聚义宝箱 {curAds}/{nextNeed} · 观影同步累计";
            }
            Ui.Label(card, chestHint, 23, Pal.Hex("6B4F32"), new Vector2(0, -264), new Vector2(720, 34));

            layer.SetAsLastSibling();
            Tween.Pop(card, 0.24f);
        }

        /// <summary>v1.3.6 局内「梁山军令三选一」流派构筑弹窗：宋风黑漆鎏金卡框 + 4大流派层数进度 + 3层天罡质变高光预告。</summary>
        void ShowDecreeModal()
        {
            if (_decreeLayer) Destroy(_decreeLayer.gameObject);
            if (!M.HasPendingDecree || M.Over || _ending) return;
            View.Paused = true;
            M.Hold = true;

            var layer = Ui.Fill(_overlay, new Color(0.06f, 0.04f, 0.03f, 0.80f), true, "decreeModal");
            _decreeLayer = layer;
            var card = Ui.WoodPanel(Ui.Fit(layer, 1520), new Vector2(950, 1340), new Vector2(0, 12), Pal.Hex("8C6B4E"), Pal.Hex("F3E6C6"));
            Ui.Title(card, "梁山军令", new Vector2(0, 646), 92);
            Ui.Label(card, $"第 {M.Wave} 波 · 叠满同流派 3 层触发【天罡质变】满屏绝技", 29, Pal.InkSoft, new Vector2(0, 548), new Vector2(860, 44)).fontStyle = FontStyle.Bold;

            // 4 大流派当前层数总览栏
            var bar = Ui.Skin(card, Ui.SkinSlot, new Vector2(866, 62), new Vector2(0, 480), Color.white, "buildPathBar");
            for (int i = 0; i < 4; i++)
            {
                var bp = BuildPathDef.All[i];
                int cur = M.Player.BuildTier(bp.Path);
                float x = -315f + i * 210f;
                string dots = cur >= 3 ? "★★★" : cur == 2 ? "★★☆" : cur == 1 ? "★☆☆" : "☆☆☆";
                var col = cur >= 3 ? Pal.Hex("FFE285") : cur > 0 ? Pal.Hex("F6D98E") : Pal.Hex("9E9180");
                var lbl = Ui.Label(bar.transform, $"{bp.ShortName} {dots}", 23, col, new Vector2(x, 0), new Vector2(204, 46));
                lbl.fontStyle = cur > 0 ? FontStyle.Bold : FontStyle.Normal;
            }

            bool hasRival = M.PendingRivalDecree != RivalDecreeId.None;
            if (hasRival)
            {
                var rd = RivalDecreeDef.Get(M.PendingRivalDecree);
                var warn = Ui.Framed(card, new Vector2(866, 76), new Vector2(0, 400), Pal.Hex("F7DCD6"), Pal.Hex("B83227"), 3.5f, "rivalDecreeWarn");
                var wl = Ui.Label(warn.transform, $"⚠ 宿敌同步颁令【{rd.Name}】：{rd.Desc}", 24, Pal.RedDeep, Vector2.zero, new Vector2(830, 64));
                wl.fontStyle = FontStyle.Bold;
                wl.resizeTextForBestFit = true;
                wl.resizeTextMinSize = 19;
                wl.resizeTextMaxSize = 24;
            }

            var body = Ui.Rect(card, "decreeChoices");
            void FillChoices()
            {
                for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
                var offers = M.PendingDecrees;
                if (offers == null) return;
                float topY = hasRival ? 226f : 272f;
                float stepY = 246f;
                for (int i = 0; i < offers.Length; i++)
                {
                    int idx = i;
                    var def = DecreeDef.Get(offers[i]);
                    var bp = BuildPathDef.Get(def.Path);
                    var pathCol = Pal.Hex(bp.ColorHex);
                    int curTier = M.Player.BuildTier(def.Path);
                    int nextTier = Mathf.Min(3, curTier + 1);
                    bool hitsBreakthrough = curTier == 2 && nextTier == 3;
                    float y = topY - i * stepY;

                    int cardTier = hitsBreakthrough ? 3 : curTier >= 1 ? 2 : 0;
                    var cardBg = hitsBreakthrough ? Pal.Hex("3E1A16") : curTier >= 1 ? Pal.Hex("322419") : Pal.Hex("FBF3DE");
                    var face = Ui.PrestigeCard(body, new Vector2(866, 220), new Vector2(0, y), cardBg, cardTier, "decree_" + i);
                    var t = face.transform;
                    if (hitsBreakthrough) Ui.AddSheen(face.rectTransform, 2.8f, 0.36f);

                    bool darkCard = cardTier >= 2;
                    var titleCol = darkCard ? Pal.Hex("FFF2CC") : Pal.Ink;
                    var bodyCol = darkCard ? Pal.Hex("E8DAC0") : Pal.Hex("4A3A2C");
                    var perkCol = hitsBreakthrough ? Pal.Hex("FFE27A") : darkCard ? Pal.Hex("F6C96E") : Pal.RedDeep;

                    var iconBg = darkCard
                        ? Ui.Skin(t, Ui.SkinSlot, new Vector2(132, 132), new Vector2(-342, 0), Color.white, "icBg")
                        : Ui.Framed(t, new Vector2(132, 132), new Vector2(-342, 0), Pal.Hex("EFE0BC"), Pal.Hex("A67E45"), 3.5f, "icBg");
                    Ui.Icon(iconBg.transform, def.Icon, 98, Vector2.zero);

                    Ui.Label(t, def.Name, 46, titleCol, new Vector2(-68, 56), new Vector2(360, 62), TextAnchor.MiddleLeft, Fonts.Brush);
                    string badgeTxt = hitsBreakthrough ? $"{bp.ShortName} · 质变！" : $"{bp.ShortName} {curTier}→{nextTier}层";
                    Ui.Tag(t, badgeTxt, hitsBreakthrough ? Pal.Hex("C8281E") : pathCol, new Vector2(134, 58), 186, 22);

                    var desc = Ui.Label(t, def.Desc, 25, bodyCol, new Vector2(8, -2), new Vector2(534, 58), TextAnchor.MiddleLeft);
                    desc.resizeTextForBestFit = true;
                    desc.resizeTextMinSize = 20;
                    desc.resizeTextMaxSize = 25;

                    string tierPerk = nextTier == 1 ? bp.Tier1 : nextTier == 2 ? bp.Tier2 : bp.Tier3;
                    var perkLbl = Ui.Label(t, "★ " + tierPerk, 22, perkCol, new Vector2(8, -62), new Vector2(534, 42), TextAnchor.MiddleLeft);
                    perkLbl.fontStyle = FontStyle.Bold;
                    perkLbl.resizeTextForBestFit = true;
                    perkLbl.resizeTextMinSize = 18;
                    perkLbl.resizeTextMaxSize = 22;

                    var pickBtn = Ui.Skin(t, Ui.SkinBtn, new Vector2(134, 118), new Vector2(348, 0), hitsBreakthrough ? Pal.Hex("D63022") : Ui.BtnRed, "pickBtn");
                    Ui.Skin(pickBtn.transform, Ui.SkinRim, new Vector2(134, 118), Vector2.zero, Color.white, "rim");
                    Ui.Label(pickBtn.transform, hitsBreakthrough ? "质变" : "颁令", 38, Pal.Hex("FFF6DC"), Vector2.zero, new Vector2(124, 96), TextAnchor.MiddleCenter, Fonts.Brush);

                    Ui.Tap(face, () =>
                    {
                        Sfx.Play(Snd.Hero, 0.85f, hitsBreakthrough ? 1.25f : 1.1f);
                        if (_decreeLayer) Destroy(_decreeLayer.gameObject);
                        _decreeLayer = null;
                        View.Paused = false;
                        M.PickDecree(idx);
                        Save.NoteDecreePicked();
                        Analytics.DecreePick(def.Name, false);
                        if (hitsBreakthrough) Banner($"天罡质变 · {bp.Name}！", bp.Tier3, Pal.GoldBright, 1.5f);
                        else Banner($"军令 · {def.Name}", $"{bp.ShortName} {nextTier}/3层 · {def.Desc}", Pal.Gold, 1.15f);
                    });
                }

                if (!M.DecreeRerolled)
                {
                    var reroll = Ui.CartoonBtn(body, "换一批军令", new Vector2(360, 102), new Vector2(-206, -548), Ui.BtnBlue, () =>
                    {
                        AdStub.Show("重摇军令", () =>
                        {
                            if (M.RerollDecrees())
                            {
                                Sfx.Play(Snd.Recruit);
                                FillChoices();
                            }
                        });
                    }, 38, "ui_video");
                    AdStub.Badge(reroll, new Vector2(160, 48), "重摇军令");
                }
                if (offers.Length >= 2)
                {
                    var both = Ui.CartoonBtn(body, "双令齐发!", new Vector2(360, 102), new Vector2(M.DecreeRerolled ? 0 : 206, -548), Ui.BtnRed, () =>
                    {
                        AdStub.Show("双令齐发", () =>
                        {
                            var d0 = DecreeDef.Get(offers[0]);
                            var d1 = DecreeDef.Get(offers[1]);
                            if (M.PickTwoDecrees(0, 1))
                            {
                                Sfx.Play(Snd.Hero, 0.9f, 1.15f);
                                if (_decreeLayer) Destroy(_decreeLayer.gameObject);
                                _decreeLayer = null;
                                View.Paused = false;
                                Save.NoteDecreePicked();
                                Analytics.DecreePick(d0.Name + "+" + d1.Name, true);
                                Banner("双令齐发！", $"{d0.Name} + {d1.Name} 同步生效！", Pal.GoldBright, 1.35f);
                            }
                        });
                    }, 38, "ui_video");
                    AdStub.Badge(both, new Vector2(160, 48), "双令齐发");
                }
            }
            FillChoices();
            layer.SetAsLastSibling();
            Tween.Pop(card, 0.28f);
        }

#if STUDIO_TEST_HARNESS
        public void AuditShowDecreeModal() => ShowDecreeModal();
#endif

        /// <summary>第一回新手防劝退软保护：宋江危急（≤2心）时鲁提辖自动震退一次并赠炊饼与代笔，稳住首关通过率。</summary>
        void UpdateL1SafetyNet()
        {
            if (_l1SafetyUsed || Autoplay || M.Over || M.Hold || View.Paused) return;
            var ch = M.Chapter;
            if (ch.Index != 0 || ch.IsDaily || ch.IsEndless || ch.IsBio || ch.IsCampaign) return;
            var p = M.Player;
            if (p.Hp > 2 || p.Hp <= 0 || p.Enemies.Count == 0) return;

            _l1SafetyUsed = true;
            foreach (var e in p.Enemies)
            {
                if (e.Dead) continue;
                e.Progress = Mathf.Max(Tuning.SpawnCover + 0.1f, e.Progress - 2.6f);
                e.Pos = p.Board.PosAt(e.Progress);
                e.StunT = Mathf.Max(e.StunT, 2.0f);
                e.Hp = Mathf.Max(1f, e.Hp * 0.55f);
            }
            p.ShieldT = Mathf.Max(p.ShieldT, 4.5f);
            p.Buns += 16;
            if (p.Items.Pen <= 0) p.Items.Pen = 1;
            p.PenCd = 0f;
            Sfx.Play(Snd.Hero, 0.9f, 1.05f);
            View.Shake(0.45f);
            Banner("鲁提辖路见不平！", "禅杖震退官兵！赠炊饼+16与萧让代笔，快聚义凑将反击！", Pal.GoldBright, 1.45f);
        }

        /// <summary>卡字救急·精准提示「缺『X』? 补出YY」：孤字等待满 6 秒或已聚义≥5 次时侧边轻浮提示看视频请萧让代笔（每局最多 2 次，冷却 35s）。</summary>
        void UpdatePenRescueOffer()
        {
            if (Autoplay || _tutorialRun || _penRescueCount >= 2 || Time.unscaledTime < _penRescueCd || _decreeLayer != null || M.Hold || View.Paused)
            {
                if (_penRescueBtn) _penRescueBtn.gameObject.SetActive(false);
                return;
            }
            var p = M.Player;
            char missingChar = '\0';
            string heroName = null;
            bool hasOrphan = p.Recruits >= 3 && p.Items.Pen <= 0 && FindBestOrphanHero(p, out missingChar, out heroName);
            if (!hasOrphan)
            {
                _orphanSince = -1f;
                if (_penRescueBtn) _penRescueBtn.gameObject.SetActive(false);
                return;
            }
            if (_orphanSince < 0f) _orphanSince = Time.unscaledTime;
            bool ready = p.Recruits >= 5 || (Time.unscaledTime - _orphanSince >= 6f);
            if (!ready)
            {
                if (_penRescueBtn) _penRescueBtn.gameObject.SetActive(false);
                return;
            }
            string btnLabel = string.IsNullOrEmpty(heroName) ? "缺字?\n请代笔" : $"缺「{missingChar}」?\n补出{heroName}";
            if (_penRescueBtn == null)
            {
                _penRescueBtn = Ui.CartoonBtn(_overlay, btnLabel, new Vector2(182, 106), Vector2.zero, Ui.BtnOrange, () =>
                {
                    View.Paused = true;
                    string snapHero = _penLastTarget;
                    AdStub.Show("萧让救急", () =>
                    {
                        View.Paused = false;
                        _penRescueCount++;
                        _penRescueCd = Time.unscaledTime + 35f;
                        _orphanSince = -1f;
                        M.Player.Items.Pen++;
                        M.Player.PenCd = 0f;
                        if (_penRescueBtn) _penRescueBtn.gameObject.SetActive(false);
                        Sfx.Play(Snd.Hero, 0.85f, 1.1f);
                        string tip = string.IsNullOrEmpty(snapHero)
                            ? "已得「萧让代笔×1」，拖到单字或小兵上即可凑将！"
                            : $"已得「萧让代笔×1」，拖到单字上立刻补出「{snapHero}」！";
                        Banner("萧让挥毫救急！", tip, Pal.GoldBright, 1.3f);
                    }, () => { View.Paused = false; });
                }, 24, "ui_video");
                Ui.Anchor(_penRescueBtn, 1f, 0.42f);
                _penRescueBtn.anchoredPosition = new Vector2(-102, 0);
                _penRescueText = _penRescueBtn.Find("body/text")?.GetComponent<Text>();
                if (_penRescueText)
                {
                    _penRescueText.lineSpacing = 0.92f;
                    _penRescueText.resizeTextForBestFit = true;
                    _penRescueText.resizeTextMinSize = 18;
                    _penRescueText.resizeTextMaxSize = 24;
                }
            }
            _penLastTarget = heroName ?? "";
            if (_penRescueText && _penRescueText.text != btnLabel) _penRescueText.text = btnLabel;
            if (!_penRescueBtn.gameObject.activeSelf) _penRescueBtn.gameObject.SetActive(true);
        }

        /// <summary>识别棋盘/营寨上「只差最后一字即可成将」的孤字好汉，优先推荐本回克星或 2 字名将。</summary>
        static bool FindBestOrphanHero(Side p, out char missingChar, out string heroName)
        {
            missingChar = '\0';
            heroName = "";
            var orphanChars = new HashSet<char>();
            for (int i = 0; i < p.Camp.Length; i++)
                if (p.Camp[i] != null && p.Camp[i].Type == PieceType.HeroChar) orphanChars.Add(p.Camp[i].Char);
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var piece = p.Board.Pieces[c, r];
                    if (piece == null || piece.Type != PieceType.HeroChar) continue;
                    bool paired = false;
                    foreach (var h in p.Heroes)
                        foreach (var cell in h.Cells)
                            if (cell.c == c && cell.r == r) { paired = true; break; }
                    if (!paired) orphanChars.Add(piece.Char);
                }
            if (orphanChars.Count == 0) return false;

            int bestScore = -1;
            foreach (var hd in p.Pool)
            {
                if (hd == null || string.IsNullOrEmpty(hd.Name) || hd.Name.Length < 2) continue;
                int matched = 0;
                char miss = '\0';
                for (int k = 0; k < hd.Name.Length; k++)
                {
                    if (orphanChars.Contains(hd.Name[k])) matched++;
                    else miss = hd.Name[k];
                }
                if (matched == 0 || miss == '\0') continue;
                int score = (hd.Name.Length - matched == 1 ? 100 : 20) + (p.M.Chapter.Boss != null && hd.Id == p.M.Chapter.Boss.Nemesis ? 50 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    missingChar = miss;
                    heroName = hd.Name;
                }
            }
            return true;
        }

        void HeroBanner(HeroDef d, bool fresh)
        {
            Enqueue(() =>
            {
                int bioGrp = ChapterDef.BioGroupOf(d.Id);
                bool bioFull = bioGrp >= 0 && Save.HeroBioFull(d.Id);
                var layer = Ui.Rect(_bannerLayer, "heroBanner");
                var g = layer.gameObject.AddComponent<CanvasGroup>();
                g.blocksRaycasts = false;
                Ui.Box(layer, new Vector2(1250, 880), new Vector2(0, 180), Pal.Ink.A(0.9f), Art.Blob);
                string topSub = (d.Rank > 0 ? d.Star + " · " : "") + d.Nick + (bioFull ? " · 星宿金印" : "");
                Ui.Label(layer, topSub, 50, Pal.GoldBright, new Vector2(0, 390), new Vector2(940, 80));
                var name = Ui.Label(layer, d.Name, 230, Pal.Paper, new Vector2(0, 230), new Vector2(1000, 280), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Label(layer, d.Skill, 40, Pal.Paper.A(0.9f), new Vector2(0, 70), new Vector2(900, 70));
                RectTransform sealRt;
                if (bioFull)
                {
                    var starSeal = Ui.Framed(layer, new Vector2(158, 158), new Vector2(330, 320), Pal.Hex("B83227"), Pal.GoldBright, 6f, "starSeal");
                    string stampTxt = !string.IsNullOrEmpty(d.Star) && d.Star.Length >= 2 ? d.Star.Substring(0, 2) + "\n金印" : "星宿\n金印";
                    Ui.Label(starSeal.transform, stampTxt, 44, Pal.GoldBright, Vector2.zero, new Vector2(150, 150), TextAnchor.MiddleCenter, Fonts.Brush);
                    sealRt = (RectTransform)starSeal.transform.parent;
                }
                else
                {
                    var seal = Ui.Box(layer, new Vector2(150, 150), new Vector2(330, 320), Pal.Red);
                    Ui.Label(seal.transform, "替天\n行道", 44, Pal.Paper, Vector2.zero, new Vector2(150, 150), TextAnchor.MiddleCenter, Fonts.Brush);
                    sealRt = seal.rectTransform;
                }
                sealRt.localRotation = Quaternion.Euler(0, 0, -12);
                if (fresh) Ui.Label(layer, "— 初次聚义 —", 40, Pal.GoldBright, new Vector2(0, 5), new Vector2(900, 60));
                string quote = bioFull ? ChapterDef.BioHeroes[bioGrp].Chant : d.Quote;
                var qLbl = Ui.Label(layer, "「" + quote + "」", bioFull ? 38 : 36, bioFull ? Pal.GoldBright : Pal.Paper.A(0.75f), new Vector2(0, -50), new Vector2(940, 64));
                if (bioFull) qLbl.fontStyle = FontStyle.Bold;

                Tween.Pop(name.transform, 0.35f);
                sealRt.localScale = Vector3.one * 3f;
                Tween.Run(sealRt, 0.25f, k => sealRt.localScale = Vector3.one * Mathf.Lerp(3f, 1f, k * k), () => View.Shake(0.5f), 0.3f);
                Tween.FadeGroup(g, 0, 1, 0.15f);
                Tween.FadeGroup(g, 1, 0, 0.35f, () => Destroy(layer.gameObject), 1.9f);
            }, 2.0f);
        }

        void ComboBanner(ComboDef combo)
        {
            if (combo == null) return;
            Enqueue(() =>
            {
                var accent = Pal.Hex(combo.ColorHex);
                var layer = Ui.Rect(_bannerLayer, "comboBanner");
                layer.anchoredPosition = new Vector2(0, 260);
                var g = layer.gameObject.AddComponent<CanvasGroup>();
                g.blocksRaycasts = false;
                Ui.Box(layer, new Vector2(1020, 340), new Vector2(0, -12), Pal.Shadow.A(0.62f), null, "shadow");
                Ui.Framed(layer, new Vector2(1000, 324), Vector2.zero, Pal.Hex("231710"), Pal.GoldBright, 7f, "frame");
                Ui.Box(layer, new Vector2(22, 268), new Vector2(-478, 0), accent, null, "ribbonL").pixelsPerUnitMultiplier = 1f;
                Ui.Box(layer, new Vector2(22, 268), new Vector2(478, 0), accent, null, "ribbonR").pixelsPerUnitMultiplier = 1f;

                var pair = Ui.Label(layer, $"双将合体绝技 · {combo.PairLabel}", 34, Pal.GoldBright, new Vector2(0, 108), new Vector2(900, 46));
                pair.fontStyle = FontStyle.Bold;
                var title = Ui.Label(layer, combo.Name, 118, Pal.Hex("FFF6DC"), new Vector2(0, 12), new Vector2(920, 148), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Stroke(title, accent, 4f);
                var desc = Ui.Label(layer, combo.Desc, 30, Pal.Hex("FFE7A8"), new Vector2(0, -104), new Vector2(920, 48));
                desc.fontStyle = FontStyle.Bold;

                var seal = Ui.Framed(layer, new Vector2(118, 118), new Vector2(390, 90), Pal.Hex("B83227"), Pal.GoldBright, 5f, "comboSeal");
                Ui.Label(seal.transform, "合体\n绝技", 34, Pal.GoldBright, Vector2.zero, new Vector2(110, 110), TextAnchor.MiddleCenter, Fonts.Brush);
                var sealRt = (RectTransform)seal.transform.parent;
                sealRt.localRotation = Quaternion.Euler(0, 0, -12);
                sealRt.localScale = Vector3.one * 2.4f;

                Tween.Pop(title.transform, 0.32f);
                Tween.Run(sealRt, 0.22f, k => sealRt.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, k * k), () => View.Shake(0.6f), 0.12f);
                Tween.FadeGroup(g, 0, 1, 0.12f);
                Tween.FadeGroup(g, 1, 0, 0.35f, () => Destroy(layer.gameObject), 1.45f);
            }, 1.55f);
        }

        void Banner(string title, string sub, Color color, float hold)
        {
            Enqueue(() =>
            {
                // 精简高级的大漆金边卷轴横幅（176px 瘦身高度，不再像旧版巨型宣纸块盖住半个战场）
                var layer = Ui.Rect(_bannerLayer, "banner");
                layer.anchoredPosition = new Vector2(0, 260);
                var g = layer.gameObject.AddComponent<CanvasGroup>();
                g.blocksRaycasts = false;
                Ui.Box(layer, new Vector2(900, 190), new Vector2(0, -10), Pal.Shadow.A(0.62f), null, "shadow");
                Ui.Skin(layer, Ui.SkinSlot, new Vector2(888, 178), Vector2.zero, Color.white, "frame", 1.8f);
                Ui.GoldRule(layer, new Vector2(0, 68), 640f, 0f);
                Ui.GoldRule(layer, new Vector2(0, -68), 640f, 0f);
                int size = Mathf.Min(78, 760 / Mathf.Max(1, title.Length));
                Color titleCol = color.grayscale < 0.45f ? Ui.GoldText : color;
                var t = Ui.Label(layer, title, size, titleCol, new Vector2(0, string.IsNullOrEmpty(sub) ? 4 : 24), new Vector2(840, 96), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Stroke(t, Pal.Hex("120B07"), 2.5f);
                if (!string.IsNullOrEmpty(sub))
                {
                    var s = Ui.Label(layer, sub, 30, Pal.Paper, new Vector2(0, -40), new Vector2(820, 44));
                    s.resizeTextForBestFit = true;
                    s.resizeTextMinSize = 22;
                    s.resizeTextMaxSize = 30;
                }
                Tween.Pop(t.transform, 0.28f);
                Tween.FadeGroup(g, 0, 1, 0.12f);
                Tween.FadeGroup(g, 1, 0, 0.28f, () => Destroy(layer.gameObject), hold);
            }, hold * 0.8f + 0.2f);
        }

        void Enqueue(Action show, float duration)
        {
            if (_banners.Count > 3) _banners.Dequeue();
            _banners.Enqueue(() => { show(); _bannerCd = duration; });
        }

        void UpdateBanners()
        {
            _bannerCd -= Time.unscaledDeltaTime;
            if (_bannerCd <= 0 && _banners.Count > 0) _banners.Dequeue()();
        }

        // ─────────────────────────── 新手引导 ───────────────────────────

        /// <summary>
        /// 军师小贴士：贴在对手半区顶上（自己的棋盘一格不挡），整块不吃触摸，底下照常拖字；
        /// 点一下贴士就收起，到时也自己淡出。分步引导的「点这/放这」不受影响。
        /// </summary>
        void BuildHint()
        {
            _hint = Ui.Rect(_overlay, "hint");
            Ui.Anchor(_hint, 0.5f, 0.5f);
            _hint.sizeDelta = new Vector2(HintW, HintH);
            _hintGroup = _hint.gameObject.AddComponent<CanvasGroup>();
            _hintGroup.blocksRaycasts = false;
            _hintGroup.interactable = false;
            Ui.Box(_hint, new Vector2(HintW + 10, HintH + 10), new Vector2(0, -6), Pal.Shadow.A(0.55f));
            Ui.Skin(_hint, Ui.SkinSlot, new Vector2(HintW, HintH), Vector2.zero, Color.white, "hintBg", 1.8f);
            var disc = Ui.Medal(_hint, 114f, new Vector2(-HintW * 0.5f + 80, 0), "wuyongMedal");
            JoinPanel.Portrait(disc.transform, HeroId.WuYong, new Vector2(0, 4), new Vector2(92, 92));
            _hintText = Ui.Label(_hint, "", 33, Pal.Paper, new Vector2(64, 8), new Vector2(HintW - 196, HintH - 36), TextAnchor.MiddleLeft);
            _hintText.resizeTextForBestFit = true;
            _hintText.resizeTextMinSize = 24;
            _hintText.resizeTextMaxSize = 33;
            Ui.Label(_hint, "军师吴用 · 轻点收起", 22, Ui.GoldText.A(0.75f), new Vector2(HintW * 0.5f - 144, -HintH * 0.5f + 24), new Vector2(240, 30), TextAnchor.MiddleRight);
            _hint.gameObject.SetActive(false);
        }

        const float HintW = 960f, HintH = 154f;

        void ShowHint(string text, float dur)
        {
            _hintText.text = text;
            _hint.gameObject.SetActive(true);
            _hintWant = true;
            _hintGroup.alpha = 0f;
            PlaceHint();
            Tween.Pop(_hint, 0.25f);
            _tutT = dur;
        }

        public void Coach(string text, float dur) => ShowHint(text, dur);

        void HideHint(bool now = false)
        {
            _hintWant = false;
            if (now) _hint.gameObject.SetActive(false);
            if (_aim == Aim.Rescue || _aim == Aim.Dismiss) SetAim(Aim.None);
        }

        void PlaceHint()
        {
            var screen = View.HintScreenTop;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlay, screen, null, out var local))
            {
                float maxY = _overlay.rect.height * 0.5f - HintH * 0.5f - 32f;
                _hint.anchoredPosition = new Vector2(0f, Mathf.Min(local.y - HintH * 0.5f, maxY));
            }
        }

        void TickHint()
        {
            if (!_hint.gameObject.activeSelf) return;
            PlaceHint();
            if (_hintWant && Input.GetMouseButtonDown(0)
                && RectTransformUtility.RectangleContainsScreenPoint(_hint, Input.mousePosition, null))
                _hintWant = false;
            // 中央回目/合体横幅播报期间自动退让军师贴士，彻底杜绝首波双浮层叠压
            bool bannerBusy = _bannerLayer != null && _bannerLayer.childCount > 0;
            float target = (_hintWant && !bannerBusy) ? 1f : 0f;
            _hintGroup.alpha = Mathf.MoveTowards(_hintGroup.alpha, target, Time.unscaledDeltaTime * 6f);
            if (!_hintWant && _hintGroup.alpha <= 0f) _hint.gameObject.SetActive(false);
        }

        public void NotifyPlaced() => OnPiecePlaced();

        void OnPiecePlaced()
        {
            if (_tut == Tut.Place)
            {
                Analytics.TutorialStep("place_unit");
                CompleteTut();
                return;
            }
            if (_tut == Tut.Gold && _tutorialRun)
            {
                if (M.Player.Heroes.Count > 0) return;
                if (TryFindHeroSecondStep(out _, out _))
                {
                    Analytics.TutorialStep("gold_first");
                    Save.SetTut((int)Tut.Gold);
                    StartTut(Tut.GoldSecond);
                }
            }
        }

        void StartTut(Tut t)
        {
            _tut = t;
            switch (t)
            {
                case Tut.Recruit:
                    ShowHint("军师吴用：哥哥被押在路尽头了！\n点下面的「聚义」，招来好汉与义军。", 999);
                    SetAim(Aim.Recruit);
                    break;
                case Tut.Place:
                    ShowHint("把山寨里的兵丁拖到路边的石板上，\n他们会自动迎击路上的官兵。", _tutorialRun && Save.Tut((int)Tut.Hero) ? 10f : 999f);
                    SetAim(Aim.Place);
                    break;
                case Tut.Merge:
                    ShowHint("两个同兵种、同级的兵拖到一起，\n就能合成升阶，攻速伤害暴涨！", 8f);
                    SetAim(Aim.Merge);
                    break;
                case Tut.Gold:
                {
                    if (_tutorialRun && HasCharAvailable('史'))
                    {
                        ShowHint("黄牌是好汉名讳！先把「史」字\n拖到路边的石板上（右边留出空位）。", 24f);
                        SetAim(Aim.Gold);
                    }
                    else
                    {
                        var names = new List<string>();
                        foreach (var h in M.Player.Pool) if (!h.Hidden) names.Add(h.Name);
                        ShowHint("黄牌是好汉名讳！按顺序紧挨摆好\n（左→右或上→下）就能召唤：" + string.Join("、", names), 9f);
                        SetAim(Aim.Gold);
                    }
                    break;
                }
                case Tut.GoldSecond:
                    ShowHint("再把「进」字紧挨着摆到「史」的右边（左→右），\n立刻召唤天微星·九纹龙史进（克制县尉 5 倍伤害）！", 24f);
                    SetAim(Aim.GoldSecond);
                    break;
            }
        }

        void CompleteTut()
        {
            if (_tut == null) return;
            var done = _tut.Value;
            Save.SetTut((int)done);
            if (done == Tut.Place || done == Tut.Gold || done == Tut.GoldSecond) M.Hold = false;
            _tut = null;
            SetAim(Aim.None);
            HideHint();
        }

        void UpdateTutorial()
        {
            if (_tut != null)
            {
                _tutT -= Time.deltaTime;
                if (_tutT <= 0) CompleteTut();
            }
            else if (_hint.gameObject.activeSelf)
            {
                _tutT -= Time.deltaTime;
                if (_tutT <= 0) HideHint();
            }

            if (_tut != null || M.Hold || Autoplay) return;
            var p = M.Player;
            if (!Save.Tut((int)Tut.Danger) && p.AtTheGate && !p.RescueUsed)
            {
                Save.SetTut((int)Tut.Danger);
                ShowHint(View.FreeRescue
                    ? "宋江危急！快点山寨右边的「救」，\n请公孙胜免费仗剑作法退敌！"
                    : "宋江危急！点山寨右边的「救」，\n请公孙胜作法退敌并助全军升阶！", 5f);
                SetAim(Aim.Rescue);
                return;
            }
            if (!Save.Tut((int)Tut.Dismiss) && Save.Tut((int)Tut.Place) && p.EmptyCampSlots == 0 && p.Buns >= p.RecruitCost)
            {
                Save.SetTut((int)Tut.Dismiss);
                ShowHint("再点聚义，底下这一排全部换新。\n不想花炊饼，就把棋子拖到按钮上遣散。", 5f);
                SetAim(Aim.Dismiss);
                return;
            }
            if (!_tutorialRun) return;
            if (!Save.Tut((int)Tut.Place) && Save.Tut((int)Tut.Hero)) StartTut(Tut.Place);
            else if (!Save.Tut((int)Tut.Merge) && HasMergePair(p)) StartTut(Tut.Merge);
            else if (!Save.Tut((int)Tut.Gold) && HasGoldInCamp(p)) StartTut(Tut.Gold);
        }

        static bool HasMergePair(Side p)
        {
            var all = new List<Piece>();
            foreach (var c in p.Camp) if (c != null) all.Add(c);
            foreach (var c in p.Board.Pieces) if (c != null) all.Add(c);
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (all[i].Type == PieceType.Unit && Side.CanMerge(all[i], all[j])) return true;
            return false;
        }

        static bool HasGoldInCamp(Side p)
        {
            foreach (var c in p.Camp) if (c != null && c.Type == PieceType.HeroChar) return true;
            return false;
        }

        static bool HasGoldPairInCamp(Side p)
        {
            bool shi = false, jin = false;
            foreach (var c in p.Camp)
            {
                if (c == null || c.Type != PieceType.HeroChar) continue;
                if (c.Char == '史') shi = true;
                if (c.Char == '进') jin = true;
            }
            return shi && jin;
        }

        bool HasCharAvailable(char ch) => TryFindCharSource(ch, out _);

        bool TryFindCharSource(char ch, out Vector2 from)
        {
            var p = M.Player;
            for (int i = 0; i < p.Camp.Length; i++)
                if (p.Camp[i] != null && p.Camp[i].Type == PieceType.HeroChar && p.Camp[i].Char == ch)
                {
                    from = BattleView.CampWorld(i);
                    return true;
                }
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var q = p.Board.Pieces[c, r];
                    if (q != null && q.Type == PieceType.HeroChar && q.Char == ch && p.HeroAt(c, r) == null)
                    {
                        from = BattleView.CellWorld(0, c, r);
                        return true;
                    }
                }
            from = default;
            return false;
        }

        bool TryFindHeroSecondStep(out Vector2 from, out Vector2 to)
        {
            from = to = default;
            var b = M.Player.Board;
            // 优先找场上已放下的「史」，引导把「进」拖到它右边或下边紧邻格
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var q = b.Pieces[c, r];
                    if (q == null || q.Type != PieceType.HeroChar) continue;
                    if (q.Char == '史' && TryFindCharSource('进', out from))
                    {
                        if (b.Placeable(c + 1, r) && (b.Pieces[c + 1, r] == null || b.Pieces[c + 1, r].Type != PieceType.HeroChar))
                        {
                            to = BattleView.CellWorld(0, c + 1, r);
                            return true;
                        }
                        if (b.Placeable(c, r - 1) && (b.Pieces[c, r - 1] == null || b.Pieces[c, r - 1].Type != PieceType.HeroChar))
                        {
                            to = BattleView.CellWorld(0, c, r - 1);
                            return true;
                        }
                    }
                    if (q.Char == '进' && TryFindCharSource('史', out from))
                    {
                        if (b.Placeable(c - 1, r) && (b.Pieces[c - 1, r] == null || b.Pieces[c - 1, r].Type != PieceType.HeroChar))
                        {
                            to = BattleView.CellWorld(0, c - 1, r);
                            return true;
                        }
                        if (b.Placeable(c, r + 1) && (b.Pieces[c, r + 1] == null || b.Pieces[c, r + 1].Type != PieceType.HeroChar))
                        {
                            to = BattleView.CellWorld(0, c, r + 1);
                            return true;
                        }
                    }
                }
            return false;
        }

        // ─────────────────────────── 白手套（抄 code_2） ───────────────────────────

        void SetAim(Aim a)
        {
            if (_aim == a) return;
            _aim = a;
            _handT = 0f;
        }

        void HideHand()
        {
            if (_handRoot) _handRoot.gameObject.SetActive(false);
        }

        /// <summary>指尖对准目标。点按：按下、缩一下、松开时冒白圈。拖拽：沿两点来回，玩家自己在拖时先躲开。</summary>
        void TickHand()
        {
            if (_aim == Aim.None || View.Dragging || View.Paused)
            {
                HideHand();
                return;
            }
            bool drag = false;
            Vector2 from = default, to = default;
            switch (_aim)
            {
                case Aim.Recruit: from = View.RecruitButtonPos; break;
                case Aim.Rescue: from = View.RescueWorld; break;
                case Aim.Place:
                    drag = true;
                    if (!CampAt(PieceType.Unit, true, out from) && !CampAt(null, true, out from)) { HideHand(); return; }
                    if (!View.TryFindEmptyCell(from, out to)) { HideHand(); return; }
                    break;
                case Aim.Gold:
                    drag = true;
                    if (_tutorialRun && TryFindCharSource('史', out from) && View.TryFindEmptyPair(out to, out _)) break;
                    if (!CampAt(PieceType.HeroChar, false, out from) || !View.TryFindEmptyCell(from, out to)) { HideHand(); return; }
                    break;
                case Aim.GoldSecond:
                    drag = true;
                    if (!TryFindHeroSecondStep(out from, out to)) { HideHand(); return; }
                    break;
                case Aim.Merge:
                    drag = true;
                    if (!MergeEnds(out from, out to)) { HideHand(); return; }
                    break;
                case Aim.Dismiss:
                    drag = true;
                    if (!CampAt(null, false, out from)) { HideHand(); return; }
                    to = View.RecruitButtonPos;
                    break;
            }
            if (!View.OverlayOf(_overlay, from, out var a)) { HideHand(); return; }
            var b = a;
            if (drag && !View.OverlayOf(_overlay, to, out b)) { HideHand(); return; }

            if (_handRoot == null)
            {
                _handRoot = Ui.Rect(_overlay, "guideHand");
                _handRoot.anchorMin = Vector2.zero;
                _handRoot.anchorMax = Vector2.one;
                _handRoot.offsetMin = _handRoot.offsetMax = Vector2.zero;
                var cg = _handRoot.gameObject.AddComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                cg.interactable = false;
                _handRing = Ui.Box(_handRoot, new Vector2(170, 170), Vector2.zero, Color.white.A(0), Art.Ring, "ripple");
                _handRing.raycastTarget = false;
                _handImg = Ui.Icon(_handRoot, "ic_hand", 150, Vector2.zero, "hand");
                _handImg.raycastTarget = false;
                _handImg.rectTransform.pivot = new Vector2(0.13f, 0.93f);
            }
            _handRoot.gameObject.SetActive(true);
            _handRoot.SetAsLastSibling();
            _handT += Time.unscaledDeltaTime;
            if (drag) PlayDrag(a, b);
            else PlayTap(a);
        }

        void PlayTap(Vector2 at)
        {
            float t = Mathf.Repeat(_handT, 1.2f) / 1.2f;
            float press = t < 0.35f ? Tween.OutCubic(t / 0.35f) : t < 0.6f ? 1f : 1f - Tween.OutCubic((t - 0.6f) / 0.4f);
            var rt = _handImg.rectTransform;
            rt.anchoredPosition = at + new Vector2(50, -50) * (1 - press);
            rt.localScale = Vector3.one * (t > 0.35f && t < 0.6f ? 0.9f : 1f);
            _handImg.color = Color.white;
            float rr = t < 0.35f ? 0f : (t - 0.35f) / 0.65f;
            var rp = _handRing.rectTransform;
            rp.anchoredPosition = at;
            rp.localScale = Vector3.one * (0.25f + 0.9f * rr);
            _handRing.color = Color.white.A(t < 0.35f ? 0 : (1 - rr) * 0.9f);
        }

        void PlayDrag(Vector2 a, Vector2 b)
        {
            float k = Mathf.Repeat(_handT, 1.8f);
            float move = Mathf.Clamp01((k - 0.35f) / 0.9f);
            float alpha = k < 0.25f ? k / 0.25f : k > 1.45f ? 1f - (k - 1.45f) / 0.35f : 1f;
            var p = Vector2.Lerp(a, b, Tween.OutCubic(move));
            var rt = _handImg.rectTransform;
            rt.anchoredPosition = p + new Vector2(8, -8);
            rt.localScale = Vector3.one * 0.92f;
            _handImg.color = Color.white.A(Mathf.Clamp01(alpha));
            _handRing.color = Color.white.A(0);
        }

        bool CampAt(PieceType? only, bool skipShovel, out Vector2 pos)
        {
            var camp = M.Player.Camp;
            for (int i = 0; i < camp.Length; i++)
            {
                var c = camp[i];
                if (c == null) continue;
                if (only != null && c.Type != only.Value) continue;
                if (only == null && skipShovel && c.Type == PieceType.Shovel) continue;
                pos = BattleView.CampWorld(i);
                return true;
            }
            if (only == null && skipShovel)
            {
                for (int i = 0; i < camp.Length; i++)
                    if (camp[i] != null) { pos = BattleView.CampWorld(i); return true; }
            }
            pos = default;
            return false;
        }

        bool MergeEnds(out Vector2 a, out Vector2 b)
        {
            var found = new List<(Piece p, Vector2 w)>();
            var side = M.Player;
            for (int i = 0; i < side.Camp.Length; i++)
                if (side.Camp[i] != null && side.Camp[i].Type == PieceType.Unit)
                    found.Add((side.Camp[i], BattleView.CampWorld(i)));
            for (int c = 0; c < Board.Cols; c++)
                for (int r = 0; r < Board.Rows; r++)
                {
                    var pc = side.Board.Pieces[c, r];
                    if (pc != null && pc.Type == PieceType.Unit) found.Add((pc, BattleView.CellWorld(0, c, r)));
                }
            for (int i = 0; i < found.Count; i++)
                for (int j = i + 1; j < found.Count; j++)
                    if (Side.CanMerge(found[i].p, found[j].p))
                    {
                        a = found[i].w;
                        b = found[j].w;
                        return true;
                    }
            a = b = default;
            return false;
        }

        // ─────────────────────────── 暂停 / 结束 ───────────────────────────

        void ShowPause()
        {
            if (M.Over || !_started) return;
            View.Paused = true;
            var layer = Ui.Fill(_overlay, new Color(0, 0, 0, 0.62f), true, "pause");
            var card = Ui.WoodPanel(Ui.Fit(layer, 1200), new Vector2(840, 920), new Vector2(0, 80), Pal.Hex("8C6B4E"), Pal.Hex("F3E6C6"));
            Ui.Title(card, "暂停", new Vector2(0, 450), 90);
            var gear = Ui.Icon(card, "ui_gear", 96, new Vector2(330, 370));
            bool audioOn = Sfx.On || Sfx.Music;
            var gearState = Ui.Label(card, audioOn ? "声音开" : "声音关", 26, Pal.InkSoft, new Vector2(330, 305), new Vector2(160, 40));
            gearState.fontStyle = FontStyle.Bold;
            Ui.Tap(gear, () =>
            {
                bool next = !(Sfx.On || Sfx.Music);
                Sfx.On = next;
                Sfx.Music = next;
                Save.D.sfx = next;
                Save.D.bgmMuted = !next;
                Save.Write();
                if (Sfx.On) Sfx.Play(Snd.Tap);
                gearState.text = next ? "声音开" : "声音关";
            });

            string mine = ItemSummary(M.Player.Items);
            string worn = GearSummary(M.Player.Items);
            string yours = mine.Length > 0 ? "你身上的：" + mine : "无";
            if (worn.Length > 0) yours = (mine.Length > 0 ? yours + "\n" : "") + "兵器架：" + worn;
            int winCoins = M.Chapter.IsDaily ? ResultPanel.DailyWinCoins : ResultPanel.WinCoins(M.Chapter);
            SpoilBox(card, new Vector2(0, 205), "本局随身军资：", yours);
            string spoilText = M.Chapter.IsDaily && !Save.DailyWonToday
                ? $"今日首胜 铜钱 ×{winCoins}　必掉一件兵器"
                : M.Chapter.IsBio
                    ? (!Save.BioCleared(M.Chapter.BioIndex) ? $"首通赏铜钱 ×{Save.BioFirstRewardCoins}　点亮折子戏印鉴" : "重温水浒折子戏")
                    : M.Chapter.IsCampaign
                        ? (!Save.CampaignCleared(M.Chapter.CampaignIndex) ? $"破阵开锋必得镇场兵器 + 铜钱 ×{Save.CampaignFirstRewardCoins}" : "再战水泊名役演武")
                        : $"铜钱 ×{winCoins}　兵器（撑过四波有机会）";
            SpoilBox(card, new Vector2(0, -45), "战利品：", spoilText);

            Ui.CartoonBtn(card, "耻辱撤退", new Vector2(340, 120), new Vector2(-190, -240), Ui.BtnBlue, () =>
            {
                Destroy(layer.gameObject);
                View.Paused = false;
                M.Over = true;
                M.Winner = 1;
                OnEnd(false, true);
            }, 54);
            Ui.Label(card, "投降没有战利品", 28, Pal.InkSoft, new Vector2(-190, -330), new Vector2(340, 44));
            Ui.CartoonBtn(card, "死战不休", new Vector2(340, 120), new Vector2(190, -240), Ui.BtnRed, () => { View.Paused = false; Destroy(layer.gameObject); }, 54);
            Ui.Label(card, "守住宋江即赢本回铜钱与兵器", 28, Pal.InkSoft, new Vector2(190, -330), new Vector2(360, 44));
            Tween.Pop(card, 0.25f);
        }

        static void SpoilBox(RectTransform card, Vector2 pos, string title, string body)
        {
            var box = Ui.Box(card, new Vector2(720, 210), pos, Pal.Hex("E2D2AE"), null, "spoil");
            box.pixelsPerUnitMultiplier = 1f;
            Ui.Stroke(Ui.Label(card, title, 40, Pal.Hex("D9822B"), pos + new Vector2(0, 62), new Vector2(700, 56), TextAnchor.MiddleCenter, Fonts.Brush), Pal.Hex("FFF6E2"), 2f);
            Ui.Label(card, body, 34, Pal.Ink, pos + new Vector2(0, -24), new Vector2(680, 110));
        }

        /// <summary>验收截图用：跳过开场，塞一张攻速符和一个陷阱，立刻用掉攻速符。</summary>
        public void ShotItem()
        {
            if (_intro) Destroy(_intro.gameObject);
            if (!_started) Begin();
            M.Player.Items.Fu = 1;
            M.Player.Items.Trap = 1;
            M.Player.Items.MengHan = 2;
            M.Player.UseFu();
        }

        /// <summary>验收截图用：跳过开场直接打开暂停面板。</summary>
        public void ShotPause()
        {
            if (_intro) Destroy(_intro.gameObject);
            if (!_started) Begin();
            ShowPause();
        }

        /// <summary>验收截图用：直接判定结局。</summary>
        public void ForceEnd(bool win)
        {
            if (M.Over) return;
            M.Over = true;
            M.Winner = win ? 0 : 1;
            OnEnd(win);
        }

        void OnEnd(bool win, bool quit = false)
        {
            if (_ending) return;
            _ending = true;
            HideHint(true);
            HideHand();
            if (win) Sfx.PlayVictory();
            else Sfx.PlayDefeat();
            var r = new BattleResult
            {
                Chapter = M.Chapter.Index, Round = M.Chapter.Round, TiangangTrial = M.Chapter.TiangangTrial, Inferno = M.Chapter.Inferno, Coop = M.Chapter.IsCoop, Pool = M.Chapter.Pool, Win = win, Quit = quit, Wave = M.Wave, Kills = M.Player.Kills, Rains = M.Player.Rains,
                GmDrop = _gmDrop, Daily = M.Chapter.IsDaily, BioIndex = M.Chapter.BioIndex, CampaignIndex = M.Chapter.CampaignIndex,
            };
            foreach (var id in M.Player.FormedEver)
            {
                r.Formed.Add(id);
                if (!Save.D.heroes.Contains((int)id)) r.NewHeroes.Add(id);
            }
            if (quit) Analytics.LevelFail("quit", M.Wave, M.Player.Kills);
            else if (win) Analytics.LevelClear(M.Wave, M.Player.Kills);
            else Analytics.LevelFail("lose", M.Wave, M.Player.Kills);
            string bTitle = M.Chapter.IsCoop ? (win ? "五十波共守大捷！" : $"梁山共守至第 {M.Wave} 波") : (win ? "对手的宋江倒了！" : "宋江被押走了");
            string bSub = M.Chapter.IsCoop ? (win ? "双人齐心，威震水泊！" : "里程碑重赏即刻结算！") : (win ? "这一阵，赢了" : "再来！");
            Banner(bTitle, bSub, win ? Pal.Gold : Pal.Ink, 1.2f);
            Tween.Run(this, 1.6f, k => { }, () => _done?.Invoke(r));
        }
    }
}
