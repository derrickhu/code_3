using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>主界面的二级页：排行榜、武器装备、好汉谱、昨日俸禄。</summary>
    public sealed partial class HomeScreen
    {
        // ─────────────────────────── 排行榜 ───────────────────────────

        static readonly Color[] RowColors = { Pal.Hex("E9C477"), Pal.Hex("D8D3C6"), Pal.Hex("DDAE80"), Pal.Hex("EFE4CC") };
        const float RowPitch = 146f;
        bool _boardProvince = true;

        /// <summary>省榜 / 总榜：真实数据，从云端拉前五十名；连不上时只显示自己这一行。</summary>
        public void ShowBoard()
        {
            _boardOwns = true;
            _homeArmed = false;
            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.55f), true, "board");
            var b = Ui.Rect(Ui.Fit(layer, 1880), "b");
            b.anchoredPosition = new Vector2(0, -20);

            Ui.WoodPanel(b, new Vector2(960, 1290), new Vector2(0, -40), null, Pal.Hex("3A2A20"), "body");
            Ui.Title(b, "排行榜", new Vector2(0, 600), 92);
            Ui.CloseX(b, new Vector2(-470, 600), () =>
            {
                _reloadBoard = null;
                _authHit = null;
                _boardOwns = false;
                _homeArmed = false;
                WxSession.HideProfileButton();
                Destroy(layer.gameObject);
            });

            var list = Ui.Rect(b, "list");
            int ticket = 0;
            void Fill()
            {
                int mine = ++ticket;
                _authHit = null;
                WxSession.HideProfileButton();
                for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
                string region = LiveConfig.MyRegion;
                BoardTab(list, LiveConfig.RegionKnown ? region + "榜" : "本省榜", -140, 260, _boardProvince, () => { _boardProvince = true; Fill(); });
                BoardTab(list, "总榜", 140, 260, !_boardProvince, () => { _boardProvince = false; Fill(); });
                if (WxSession.CanAskProfile && !LiveConfig.HasNick) AuthButton(list);

                var status = Ui.Label(list, "正在打听各路好汉……", 38, Pal.Paper.A(0.8f), new Vector2(0, 0), new Vector2(800, 60));
                MyRowAt(list, -552, 0, LiveConfig.MyScore, false);
                ArmBoard();
                LiveConfig.LoadRank(!_boardProvince, data =>
                {
                    if (!list || mine != ticket) return;
                    if (LiveConfig.MyRegion != region) { Fill(); return; }
                    WxSession.HideProfileButton();
                    for (int i = list.childCount - 1; i >= 0; i--)
                    {
                        var child = list.GetChild(i);
                        if (child.name == "myRow" || child.name == "framedMine") Destroy(child.gameObject);
                    }
                    if (status) Destroy(status.gameObject);
                    var top = data != null && data.top != null ? data.top : new LiveConfig.RankRow[0];
                    if (data == null)
                    {
                        Ui.Label(list, "连不上山寨，先看看自己的座次", 36, Pal.Paper.A(0.8f), new Vector2(0, 120), new Vector2(800, 60));
                        Ui.Label(list, "联网后再打开就能看到各路好汉", 30, Pal.Paper.A(0.6f), new Vector2(0, 60), new Vector2(800, 50));
                    }
                    else if (top.Length == 0)
                        Ui.Label(list, _boardProvince ? $"{region}还没人上榜，你就是头一个" : "还没人上榜", 36, Pal.Paper.A(0.8f), new Vector2(0, 120), new Vector2(800, 60));
                    else BoardRows(list, top);
                    // 人就在这页榜上时，底下「我」用他在列表里的名次，避免同分时和上面对不上。
                    int mineRank = data != null ? data.rank : 0;
                    for (int i = 0; i < top.Length; i++)
                        if (top[i].me) { mineRank = i + 1; break; }
                    MyRowAt(list, -552, mineRank, LiveConfig.MyScore, data != null);
                    _authHit = list.Find("authBtn") as RectTransform;
                    ArmBoard();
                    if (data != null && data.total > 0)
                        Ui.Label(list, $"共 {data.total} 位好汉", 26, Pal.Paper.A(0.6f), new Vector2(330, -640), new Vector2(240, 36), TextAnchor.MiddleRight);
                });
            }
            _reloadBoard = Fill;
            Fill();
            if (WxSession.CanAskProfile && !LiveConfig.HasNick && !WxSession.PrivacyAgreed)
                WxSession.ShowPrivacy(ok => { if (ok && _authHit) ArmBoard(); }, true);

            BuildClaimStrip(b);
            Tween.Pop(b, 0.28f);
        }

        void AuthButton(RectTransform list)
        {
            var btn = Ui.CartoonBtn(list, "使用微信昵称头像上榜", new Vector2(720, 78), new Vector2(0, 368), Ui.BtnYellow, OnAuthTap, 32, null, Edge);
            btn.name = "authBtn";
            var label = btn.Find("body/text").GetComponent<Text>();
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 22;
            label.resizeTextMaxSize = 32;
            _authHit = btn;
        }

        void OnAuthTap()
        {
            WxSession.AllowPrivacyRetry();
            if (WxSession.PrivacyAgreed) ArmBoard();
            else WxSession.ShowPrivacy(ok => { if (ok && _authHit) ArmBoard(); }, true);
        }

        void BoardRows(RectTransform list, LiveConfig.RankRow[] top)
        {
            bool ask = WxSession.CanAskProfile && !LiveConfig.HasNick;
            float viewH = (ask ? 5 : 6) * RowPitch - 16f;
            float topY = ask ? 300f : 405f;
            var content = Ui.Scroll(list, new Vector2(860, viewH), new Vector2(0, topY - viewH * 0.5f), top.Length * RowPitch, "rows");
            for (int i = 0; i < top.Length; i++)
            {
                var r = top[i];
                var pos = Ui.Top(content, 0, i * RowPitch + 65f);
                if (r.me)
                {
                    MyRowAt(content, pos.y, i + 1, r.score, true, "framedMine");
                    continue;
                }
                var face = Ui.Framed(content, new Vector2(840, 130), pos, RowColors[Mathf.Min(i, 3)], Edge, 5f, "row");
                var t = face.transform;
                RankBadge(t, i);
                Portrait(t, r.avatar, new Vector2(-236, 0));
                NickLabel(t, r.name, 30, Pal.Ink, new Vector2(-60, 26), new Vector2(240, 40), TextAnchor.MiddleLeft);
                Ui.Label(t, r.region, 40, Pal.Ink, new Vector2(-60, -20), new Vector2(220, 56), TextAnchor.MiddleLeft, Fonts.Brush);
                Ui.Stroke(Ui.Label(t, RankRules.Name(RankRules.Clamp(r.tier)), 36, Pal.Hex("FFE36A"), new Vector2(246, 26), new Vector2(290, 50), TextAnchor.MiddleRight, Fonts.Brush), Edge, 2.5f);
                var st = Ui.Label(t, Ui.RankStars(RankRules.Clamp(r.tier), r.stars, "FFD84A", "6B5D4A"), 34, Pal.Paper, new Vector2(266, -24), new Vector2(250, 50), TextAnchor.MiddleRight);
                st.supportRichText = true;
                Ui.Stroke(st, Edge, 1.5f);
            }
        }

        void BoardTab(RectTransform parent, string text, float x, float w, bool on, Action onClick)
        {
            var face = Ui.Framed(parent, new Vector2(w, 84), new Vector2(x, 470), on ? Pal.Hex("E9C46A") : Pal.Hex("2A1C13"), Pal.Hex("B8913C"), 4f, "framedTab");
            Ui.Stroke(Ui.Label(face.transform, text, text.Length > 3 ? 42 : 50, on ? Edge : Pal.Paper, new Vector2(0, 2), new Vector2(w, 84), TextAnchor.MiddleCenter, Fonts.Brush),
                on ? Pal.Hex("FFF2B8") : Edge, 1.5f);
            if (!on) Ui.Tap(face, onClick);
        }

        static void RankBadge(Transform t, int i)
        {
            if (i < 3)
            {
                Ui.Icon(t, "ui_crown" + (i + 1), 104, new Vector2(-352, 6));
                var n = Ui.Label(t, (i + 1).ToString(), 38, Edge, new Vector2(-352, -2), new Vector2(60, 60));
                n.fontStyle = FontStyle.Bold;
                return;
            }
            Ui.Box(t, new Vector2(78, 78), new Vector2(-352, 0), Edge, Art.Circle, "ringEdge").type = Image.Type.Simple;
            Ui.Box(t, new Vector2(68, 68), new Vector2(-352, 0), Pal.Tile, Art.Circle, "ring").type = Image.Type.Simple;
            var label = Ui.Label(t, (i + 1).ToString(), i >= 99 ? 26 : 38, Edge, new Vector2(-352, 0), new Vector2(72, 60));
            label.fontStyle = FontStyle.Bold;
        }

        /// <summary>自己这一行。rank 从 1 起；0 表示没拿到名次。</summary>
        void MyRowAt(RectTransform parent, float y, int rank, int score, bool online, string name = "myRow")
        {
            var face = Ui.Framed(parent, new Vector2(840, 130), new Vector2(0, y), Pal.Hex("B8342A"), Ui.GoldText, 6f, name);
            var t = face.transform;
            if (rank > 0) RankBadge(t, rank - 1);
            else Ui.Stroke(Ui.Label(t, online ? "未上榜" : "离线", 30, Pal.Paper, new Vector2(-352, 0), new Vector2(110, 60)), Edge, 2f).fontStyle = FontStyle.Bold;
            Portrait(t, WxSession.Avatar, new Vector2(-236, 0));
            NickLabel(t, "我 · " + LiveConfig.MyName, 30, Pal.Paper, new Vector2(-50, 26), new Vector2(250, 40), TextAnchor.MiddleLeft);
            Ui.Stroke(Ui.Label(t, LiveConfig.MyRegion, 40, Pal.Paper, new Vector2(-60, -20), new Vector2(220, 56), TextAnchor.MiddleLeft, Fonts.Brush), Edge, 2f);
            Ui.Stroke(Ui.Label(t, Save.RankName, 36, Pal.Hex("FFE36A"), new Vector2(246, 26), new Vector2(290, 50), TextAnchor.MiddleRight, Fonts.Brush), Edge, 2.5f);
            var st = Ui.Label(t, Ui.RankStars(Save.D.tier, Save.D.stars, "FFD84A", "6B2A20"), 36, Pal.Paper, new Vector2(266, -24), new Vector2(250, 50), TextAnchor.MiddleRight);
            st.supportRichText = true;
            Ui.Stroke(st, Edge, 1.5f);
        }

        void ArmBoard()
        {
            if (!_authHit || !WxSession.CanAskProfile || !WxSession.PrivacyAgreed || LiveConfig.HasNick) return;
            WxSession.Cover(this, _authHit, OnProfile);
        }

        void OnProfile(string nick, string avatar, string err)
        {
            _homeArmed = false;
            if (!WxSession.TakeProfile(nick, avatar, err, () =>
            {
                if (_boardOwns && _authHit) ArmBoard();
                else ArmHome();
            })) return;
            Refresh();
            _reloadBoard?.Invoke();
        }

        static void Portrait(Transform parent, string url, Vector2 pos) => CirclePortrait(parent, url, pos, 96f, out _);

        /// <summary>圆头像。微信照片铺满圆，没有地址时用默认立绘。</summary>
        static Image CirclePortrait(Transform parent, string url, Vector2 pos, float size, out RectTransform hit)
        {
            var ring = Ui.Box(parent, Vector2.one * (size * 1.2f), pos, Color.white, Ui.SkinDisc, "avatarRing");
            ring.type = Image.Type.Simple;
            ring.raycastTarget = false;
            var maskGo = new GameObject("avatarMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            var rt = (RectTransform)maskGo.transform;
            rt.SetParent(ring.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.one * size;
            rt.anchoredPosition = Vector2.zero;
            var maskImg = maskGo.GetComponent<Image>();
            maskImg.sprite = Art.Circle;
            maskImg.type = Image.Type.Simple;
            maskImg.color = Color.white;
            maskImg.raycastTarget = false;
            maskGo.GetComponent<Mask>().showMaskGraphic = false;
            var face = Ui.Icon(rt, "ui_avatar", size, Vector2.zero, "avatar");
            face.raycastTarget = true;
            Portraits.Set(face, url, true);
            hit = ring.rectTransform;
            return face;
        }

        static Text NickLabel(Transform parent, string text, int size, Color c, Vector2 pos, Vector2 box, TextAnchor align)
        {
            var label = Ui.Label(parent, text, size, c, pos, box, align);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 22;
            label.resizeTextMaxSize = size;
            WxSession.ApplyNickFont(label);
            return label;
        }

        /// <summary>榜单下方：昨日座次发的俸禄，没领就亮着。</summary>
        void BuildClaimStrip(RectTransform b)
        {
            var face = Ui.Framed(b, new Vector2(860, 150), new Vector2(0, -790), Pal.Hex("A8321F"), Ui.GoldLine, 5f, "claim");
            var t = face.transform;
            Ui.Label(t, "昨日座次", 28, Pal.Paper.A(0.85f), new Vector2(-280, 36), new Vector2(240, 40));
            Ui.Stroke(Ui.Label(t, RankRules.Name(Save.D.claimTier), 38, Pal.Hex("FFE36A"), new Vector2(-280, -16), new Vector2(260, 60), TextAnchor.MiddleCenter, Fonts.Brush), Edge, 2f);
            var seal = Ui.Framed(t, new Vector2(84, 84), new Vector2(-70, 0), Pal.Hex("F6C531"), Edge, 4f, "seal");
            Ui.Label(seal.transform, "赏", 60, Pal.RedDeep, new Vector2(0, 2), new Vector2(84, 84), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Icon(t, "coin", 70, new Vector2(26, 0));
            Ui.Stroke(Ui.Label(t, "×" + Save.DailyCoins, 44, Pal.Paper, new Vector2(142, 0), new Vector2(140, 60), TextAnchor.MiddleLeft), Edge, 2f).fontStyle = FontStyle.Bold;
            bool can = !Save.D.claimTaken && Save.D.claimDay == Save.Today;
            RectTransform btn = null;
            btn = Ui.CartoonBtn(t, can ? "领取" : "已领取", new Vector2(190, 96), new Vector2(310, 0), can ? Ui.BtnYellow : Ui.BtnDark, () =>
            {
                if (Save.D.claimTaken || Save.D.claimDay != Save.Today) { Nope("明天按今天的座次再发俸禄"); return; }
                Save.D.coins += Save.DailyCoins;
                Save.D.claimTaken = true;
                Save.Write();
                Refresh();
                Sfx.Play(Snd.Rain);
                Toast("领到俸禄 铜钱 +" + Save.DailyCoins);
                Ui.SetBtnText(btn, "已领取");
                Ui.SetBtnFace(btn, Ui.BtnDark);
            }, 42, null, can ? Edge : Pal.Paper);
        }

        // ─────────────────────────── 昨日俸禄弹窗 ───────────────────────────

        public void ShowDaily()
        {
            int coins = Save.DailyCoins;
            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.72f), true, "daily");
            // 框稍加高并下移，上沿仍让标题压住。领取整颗落在米色面里，不再骑在红框下沿。
            const float panelH = 880f;
            var card = Ui.WoodPanel(Ui.Fit(layer, 1040), new Vector2(860, panelH), new Vector2(0, -20f), Pal.Hex("C9402E"), Pal.Hex("F3E6C6"));
            Ui.Title(card, "昨日俸禄", new Vector2(0, 428), 86);
            Ui.Label(card, "昨日座次", 40, Pal.InkSoft, new Vector2(0, 300), new Vector2(760, 56));
            Ui.RankBadge(card, Save.D.claimTier, new Vector2(-300, 200), 0.9f);
            Ui.Stroke(Ui.Label(card, RankRules.Name(Save.D.claimTier), 76, Pal.Hex("C0392B"), new Vector2(0, 200),
                new Vector2(760, 110), TextAnchor.MiddleCenter, Fonts.Brush), Pal.Hex("FFF6E2"), 3f);
            var st = Ui.Label(card, Ui.RankStars(Save.D.claimTier, Save.D.claimStars), 70, Pal.Gold, new Vector2(0, 90), new Vector2(760, 90));
            st.supportRichText = true;
            Ui.Stroke(st, Edge, 3f);
            var seal = Ui.Framed(card, new Vector2(120, 120), new Vector2(-170, -30), Pal.Hex("F6C531"), Edge, 5f, "seal");
            Ui.Label(seal.transform, "赏", 86, Pal.RedDeep, new Vector2(0, 4), new Vector2(120, 120), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Icon(card, "coin", 100, new Vector2(-20, -30));
            var amount = Ui.Label(card, "×" + coins, 64, Pal.Gold, new Vector2(130, -30), new Vector2(240, 100), TextAnchor.MiddleLeft);
            amount.fontStyle = FontStyle.Bold;
            Ui.Stroke(amount, Edge, 2f);
            void Take(int mul)
            {
                if (!Save.D.claimTaken)
                {
                    Save.D.coins += coins * mul;
                    Save.D.claimTaken = true;
                    Save.Write();
                    Refresh();
                    Sfx.Play(Snd.Rain);
                    Toast("领到俸禄 铜钱 +" + coins * mul);
                }
                Destroy(layer.gameObject);
            }
            Ui.CartoonBtn(card, "双倍领取", new Vector2(520, 118), new Vector2(0, -176), Ui.BtnRed, () => AdStub.Show("双倍俸禄", () => Take(2)), 54, "ui_video");
            Ui.CartoonBtn(card, "领取", new Vector2(360, 100), new Vector2(0, -318), Ui.BtnDark, () => Take(1), 46);
            Tween.Pop(card, 0.28f);
        }

        // ─────────────────────────── 兵器谱 ───────────────────────────

        RectTransform _armory;
        int _armSel = -1;
        int _armFilter;
        static readonly string[] ArmTabs = { "全部", "已缴获", "神兵", "宝器", "利器", "凡器" };

        static List<HeroDef> WeaponHeroes()
        {
            var list = new List<HeroDef>();
            foreach (var d in HeroDef.All) if (!string.IsNullOrEmpty(d.Weapon)) list.Add(d);
            list.Sort((a, b) =>
            {
                int g = b.WGrade.CompareTo(a.WGrade);
                return g != 0 ? g : (a.Rank <= 0 ? 999 : a.Rank).CompareTo(b.Rank <= 0 ? 999 : b.Rank);
            });
            return list;
        }

        bool ArmPass(HeroDef d)
        {
            switch (_armFilter)
            {
                case 1: return Save.WeaponCount((int)d.Id) > 0;
                case 2: return d.WGrade == 3;
                case 3: return d.WGrade == 2;
                case 4: return d.WGrade == 1;
                case 5: return d.WGrade == 0;
                default: return true;
            }
        }

        public void ShowArmory()
        {
            if (_armory) Destroy(_armory.gameObject);
            _armory = Ui.Fill(_root, Pal.Hex("1A110B"), true, "armory");
            var a = _armory;
            PageBg(a, 0.45f);
            var top = Ui.Rect(a, "top");
            Ui.Anchor(top, 0.5f, 1f);
            const float headH = 570f;
            Ui.Box(top, new Vector2(1600, 140), new Vector2(0, -headH - 70), Pal.Hex("120B07").A(0.5f), Art.White, "headShade").type = Image.Type.Simple;
            Ui.Box(top, new Vector2(1600, 3), new Vector2(0, -headH), Ui.GoldLine, Art.White, "headLine").type = Image.Type.Simple;
            Ui.Skin(top, Ui.SkinSlot, new Vector2(260, 72), new Vector2(-330, -80), Color.white, "coinBar");
            Ui.Icon(top, "coin", 90, new Vector2(-450, -80));
            Ui.Label(top, Save.D.coins.ToString(), 44, Ui.GoldText, new Vector2(-300, -80), new Vector2(180, 76)).fontStyle = FontStyle.Bold;
            var back = Ui.Medal(top, 96, new Vector2(-470, -200), "back");
            Ui.Label(back.transform, "◀", 40, Ui.GoldText, new Vector2(-3, 0), new Vector2(96, 96));
            Ui.Tap(back, () => { if (_armory) Destroy(_armory.gameObject); _armory = null; Refresh(); });
            Ui.Title(top, "兵器谱", new Vector2(0, -200), 84);

            if (_armSel >= 0 && string.IsNullOrEmpty(HeroDef.Get((HeroId)_armSel).Weapon)) _armSel = -1;

            // 兵器架：局里凑出好汉就按顺序领。起步三格，后两格花铜钱扩。
            for (int i = 0; i < Save.RackMax; i++)
            {
                var pos = new Vector2(-400 + i * 200, -372);
                bool open = i < Save.D.rackSlots;
                bool has = open && i < Save.D.rack.Count;
                var wpn = has ? HeroDef.Get((HeroId)Save.D.rack[i]) : null;
                var g = has ? Ui.GradeColor(wpn.WGrade) : Pal.Hex("8C8478");
                var face = Ui.Framed(top, new Vector2(184, 176), pos, has ? Pal.Hex("F6EEDA") : open ? Pal.Hex("5E5246") : Pal.Hex("3F352C"), g, has ? 6f : 4f, "framedSlot");
                var t = face.transform;
                if (open)
                {
                    var num = Ui.Box(t, new Vector2(40, 40), new Vector2(-66, 62), has ? g : Pal.Hex("8C8478"), Art.Circle, "num");
                    num.type = Image.Type.Simple;
                    Ui.Label(num.transform, (i + 1).ToString(), 26, Pal.Paper, Vector2.zero, new Vector2(40, 40)).fontStyle = FontStyle.Bold;
                }
                if (has)
                {
                    Ui.Box(t, new Vector2(96, 96), new Vector2(0, 24), g.A(0.22f), Art.Circle, "halo").type = Image.Type.Simple;
                    Ui.Icon(t, Weapons.Icon(wpn.WKind), 88, new Vector2(0, 24));
                    Ui.Label(t, wpn.Weapon, wpn.Weapon.Length > 3 ? 24 : 30, Pal.Ink, new Vector2(0, -38), new Vector2(178, 40), TextAnchor.MiddleCenter, Fonts.Brush);
                    Ui.Label(t, Weapons.Grades[wpn.WGrade] + "·" + Mathf.Min(5, Save.WeaponCount((int)wpn.Id)) + "阶", 22, g, new Vector2(0, -68), new Vector2(178, 30)).fontStyle = FontStyle.Bold;
                    int id = (int)wpn.Id;
                    Ui.Tap(face, () => { _armSel = id; ShowArmory(); });
                }
                else if (open)
                {
                    int openCam = Save.FirstOpenUnreadCampaign();
                    bool suggestCam = openCam >= 0 && Save.D.weapons.Count <= Save.RackCount;
                    Ui.Label(t, "＋", 64, Pal.Paper.A(0.5f), new Vector2(0, 14), new Vector2(160, 80));
                    Ui.Label(t, suggestCam ? "名役夺神兵" : "点兵器挂上", 23,
                        suggestCam ? Pal.GoldBright : Pal.Paper.A(0.7f), new Vector2(0, -56), new Vector2(178, 36)).fontStyle = suggestCam ? FontStyle.Bold : FontStyle.Normal;
                    Ui.Tap(face, () =>
                    {
                        if (Save.D.weapons.Count > Save.RackCount) { Toast("点下方列表里的兵器即可挂上架"); return; }
                        int cam = Save.FirstOpenUnreadCampaign();
                        if (cam >= 0)
                        {
                            var camCh = ChapterDef.Campaigns[cam];
                            var wpHero = HeroDef.Get(ChapterDef.CampaignMetas[cam].RewardWeaponHero);
                            Confirm("去水泊名役夺兵", $"「{camCh.Name}」已开启\n首通必夺{Weapons.Grades[Mathf.Clamp(wpHero.WGrade, 0, 3)]}「{wpHero.Weapon}」！", "去夺神兵", () =>
                            {
                                if (_armory) Destroy(_armory.gameObject);
                                _armory = null;
                                ShowChronicles(1, cam);
                            });
                        }
                        else Toast("打仗撑过四波或解锁「水泊名役」即可缴获兵器");
                    });
                }
                else if (i == Save.D.rackSlots)
                {
                    int price = Save.RackSlotPrice;
                    Ui.Label(t, "扩一格", 30, Pal.Paper, new Vector2(0, 40), new Vector2(178, 44), TextAnchor.MiddleCenter, Fonts.Brush);
                    var btn = Ui.Framed(t, new Vector2(156, 62), new Vector2(0, -36), Ui.BtnYellow, Edge, 4f, "framedBuy");
                    Ui.Icon(btn.transform, "coin", 46, new Vector2(-46, 0));
                    var pl = Ui.Label(btn.transform, price.ToString(), 30, Edge, new Vector2(22, 0), new Vector2(100, 60));
                    pl.fontStyle = FontStyle.Bold;
                    if (Save.D.coins < price) pl.color = Pal.Hex("A33A2A");
                    Ui.Tap(face, () =>
                    {
                        if (Save.D.coins < price) { Nope("铜钱不够，扩这一格要 " + price); return; }
                        Confirm("扩兵器架", $"花 {price} 铜钱，兵器架多一格\n局里多一位好汉能领兵器", "扩一格", () =>
                        {
                            if (!Save.BuyRackSlot(out var err)) { Nope(err); return; }
                            Sfx.Play(Snd.Merge);
                            Toast("兵器架扩到 " + Save.D.rackSlots + " 格");
                            Refresh();
                            ShowArmory();
                        });
                    });
                }
                else
                {
                    Ui.Label(t, "先扩前一格", 24, Pal.Paper.A(0.5f), new Vector2(0, 0), new Vector2(178, 40));
                }
            }
            Ui.Stroke(Ui.Label(top, "凑出好汉按顺序领，原主必领自己那件", 26, Pal.Paper,
                new Vector2(-235, -488), new Vector2(530, 40), TextAnchor.MiddleLeft), Edge, 2f);
            int topOpenCam = Save.FirstOpenUnreadCampaign();
            string subRack = topOpenCam >= 0
                ? $"架上 {Save.RackCount}/{Save.D.rackSlots} · 水泊名役可夺「{HeroDef.Get(ChapterDef.CampaignMetas[topOpenCam].RewardWeaponHero).Weapon}」"
                : $"架上 {Save.RackCount}/{Save.D.rackSlots}　已缴获 {Save.D.weapons.Count}/{Save.MaxWeapons} 件";
            var subRackLbl = Ui.Label(top, subRack, 25, topOpenCam >= 0 ? Pal.GoldBright : Pal.Paper,
                new Vector2(-235, -528), new Vector2(530, 40), TextAnchor.MiddleLeft);
            subRackLbl.resizeTextForBestFit = true;
            subRackLbl.resizeTextMinSize = 18;
            subRackLbl.resizeTextMaxSize = 25;
            Ui.Stroke(subRackLbl, Edge, 2f);
            Ui.CartoonBtn(top, "兵器铺", new Vector2(200, 80), new Vector2(170, -508), Ui.BtnRed, ShowForge, 38);
            Ui.CartoonBtn(top, "一键回收", new Vector2(200, 80), new Vector2(400, -508), Ui.BtnYellow, () =>
            {
                if (!RecycleSpare()) { Nope("没有多余的兵器可回收"); return; }
                ShowArmory();
            }, 34, null, Edge);

            for (int i = 0; i < ArmTabs.Length; i++)
            {
                int k = i;
                bool on = _armFilter == i;
                var tab = Ui.Framed(top, new Vector2(156, 70), new Vector2(-415 + i * 166, -625), on ? Pal.Hex("E9C46A") : Pal.Hex("4A3628"), Pal.Hex("B8913C"), 4f, "framedTab");
                Ui.Label(tab.transform, ArmTabs[i], 34, on ? Edge : Pal.Paper, new Vector2(0, 2), new Vector2(156, 70), TextAnchor.MiddleCenter, Fonts.Brush);
                if (!on) Ui.Tap(tab, () => { _armFilter = k; ShowArmory(); });
            }

            var list = new List<HeroDef>();
            foreach (var d in WeaponHeroes()) if (ArmPass(d)) list.Add(d);
            const int cols = 4;
            const float cw = 240f, ch = 232f;
            float h = Mathf.Ceil(list.Count / (float)cols) * ch + 30;
            const float listTop = 675f;
            float screenH = Mathf.Max(1400f, Ui.Root.rect.height);
            float viewH = screenH - listTop - 30f;
            var content = Ui.Scroll(a, new Vector2(1000, viewH), new Vector2(0, screenH / 2 - listTop - viewH / 2), h, "weapons");
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                var pos = Ui.Top(content, -360 + (i % cols) * cw, 20 + (i / cols) * ch + ch * 0.5f);
                WeaponCard(content, d, pos);
            }
            if (list.Count == 0)
                Ui.Stroke(Ui.Label(content, "这一类还没有兵器\n打仗撑过四波，就有机会缴获", 40, Pal.Paper, Ui.Top(content, 0, 200), new Vector2(900, 160)), Edge, 2f);

            if (_armSel >= 0) WeaponDetail(a, HeroDef.Get((HeroId)_armSel));
        }

        void WeaponCard(RectTransform parent, HeroDef d, Vector2 pos)
        {
            int k = (int)d.Id;
            int n = Mathf.Min(5, Save.WeaponCount(k));
            bool own = n > 0;
            int slot = Save.D.rack.IndexOf(k);
            bool on = slot >= 0;
            var g = Ui.GradeColor(d.WGrade);
            var face = Ui.Framed(parent, new Vector2(222, 214), pos, own ? Pal.Hex("F6EEDA") : Pal.Hex("8F8577"), own ? g : Edge, own ? 6f : 4f, "framedWeapon");
            var t = face.transform;
            Ui.Box(t, new Vector2(222, 30), new Vector2(0, 92), g.A(own ? 1f : 0.45f), null, "gradeBand").pixelsPerUnitMultiplier = 1f;
            Ui.Label(t, Weapons.Grades[d.WGrade], 22, Pal.Paper, new Vector2(0, 92), new Vector2(200, 30)).fontStyle = FontStyle.Bold;
            if (own) Ui.Box(t, new Vector2(110, 110), new Vector2(0, 22), g.A(0.2f), Art.Circle, "halo").type = Image.Type.Simple;
            var icon = Ui.Icon(t, Weapons.Icon(d.WKind), 100, new Vector2(0, 22));
            if (!own) icon.color = new Color(0.2f, 0.18f, 0.15f, 0.55f);
            Ui.Label(t, d.Weapon, d.Weapon.Length > 4 ? 24 : 30, own ? Pal.Ink : Pal.Paper.A(0.8f), new Vector2(0, -50), new Vector2(214, 40), TextAnchor.MiddleCenter, Fonts.Brush);
            int camIdx = ChapterDef.CampaignForWeapon(d.Id);
            bool camReady = !own && camIdx >= 0 && !Save.CampaignCleared(camIdx) && Save.CampaignOpen(camIdx);
            bool camFuture = !own && camIdx >= 0 && !Save.CampaignCleared(camIdx) && !Save.CampaignOpen(camIdx);
            string sub = own
                ? (on ? "架上第" + (slot + 1) + "格 · " + n + "阶" : d.Name + " · " + n + "阶")
                : camReady ? d.Name + " · 破阵开锋！"
                : camFuture ? d.Name + " · 镇守名役"
                : d.Name + " · 未缴获";
            var subL = Ui.Label(t, sub, 21, own ? Pal.InkSoft : camReady ? Pal.GoldBright : Pal.Paper.A(0.75f), new Vector2(0, -84), new Vector2(214, 30));
            if (camReady) subL.fontStyle = FontStyle.Bold;
            if (on)
            {
                var dot = Ui.Box(t, new Vector2(46, 46), new Vector2(86, 62), Pal.Hex("D7362B"), Art.Circle, "on");
                dot.type = Image.Type.Simple;
                Ui.Label(dot.transform, "架", 26, Pal.Paper, Vector2.zero, new Vector2(46, 46), TextAnchor.MiddleCenter, Fonts.Brush);
            }
            else if (camReady)
            {
                var dot = Ui.Box(t, new Vector2(46, 46), new Vector2(86, 62), Pal.Hex("D9822B"), Art.Circle, "camMark");
                dot.type = Image.Type.Simple;
                Ui.Label(dot.transform, "夺", 26, Pal.Paper, Vector2.zero, new Vector2(46, 46), TextAnchor.MiddleCenter, Fonts.Brush);
            }
            Ui.Tap(face, () => { _armSel = k; ShowArmory(); });
        }

        bool _forgeLock0, _forgeLock1;
        int _forgeLockWeapon = -1;

        public void SelectWeapon(int hero)
        {
            _armSel = hero;
            ShowArmory();
        }

        void WeaponDetail(RectTransform a, HeroDef d)
        {
            int k = (int)d.Id;
            if (_forgeLockWeapon != k) { _forgeLockWeapon = k; _forgeLock0 = false; _forgeLock1 = false; }
            int n = Mathf.Min(5, Save.WeaponCount(k));
            bool own = n > 0;
            int slot = Save.D.rack.IndexOf(k);
            var g = Ui.GradeColor(d.WGrade);
            var shade = Ui.Fill(a, new Color(0, 0, 0, 0.62f), true, "detail");
            var move = Weapons.MoveOf(d);
            bool hasMove = move != WeaponMove.None;
            // 已缴获兵器嵌入「兵器铸魂 · 双词条洗炼」模块，收紧底部留白至黄金比例，确保双分辨率零裁切
            float extraForge = own ? 344f : 0f;
            float moveH = hasMove ? 112f : 0f;
            float panelH = 886f + moveH + extraForge;
            var holder = Ui.Rect(Ui.Fit(shade, panelH + 140f), "holder");
            holder.anchoredPosition = Vector2.zero;
            float topY = panelH * 0.5f;
            Ui.Framed(holder, new Vector2(846, panelH), Vector2.zero, Pal.Hex("F6EEDA"), g, 8f, "framedDetail");
            var t = holder;
            Ui.CloseX(holder, new Vector2(-406, topY - 14f), () => { _armSel = -1; ShowArmory(); }, 96);

            var clip = Ui.Rect(t, "raysClip");
            clip.anchoredPosition = new Vector2(0, topY - 165f);
            clip.sizeDelta = new Vector2(780, 310);
            clip.gameObject.AddComponent<RectMask2D>();
            var rays = Ui.Icon(clip, "ui_rays", 540, Vector2.zero, "rays");
            rays.color = g.A(own ? 0.52f : 0.2f);
            Ui.Spin(rays.transform, 12f);
            var icon = Ui.Icon(t, Weapons.Icon(d.WKind), 206, new Vector2(0, topY - 165f));
            if (!own) icon.color = new Color(0.25f, 0.22f, 0.18f, 0.6f);
            Tween.Pop(icon.transform, 0.35f, 0.05f);
            Ui.Tag(t, Weapons.Grades[d.WGrade], g, new Vector2(316, topY - 56f), 134, 30);
            Ui.Stroke(Ui.Label(t, d.Weapon, 68, Pal.Hex("B23A22"), new Vector2(0, topY - 308f), new Vector2(760, 88), TextAnchor.MiddleCenter, Fonts.Brush), Pal.Hex("FFF6E2"), 2.5f);
            string carry = !own ? "还没缴获" : slot < 0 ? "没挂上兵器架" : "挂在兵器架第" + (slot + 1) + "格";
            Ui.Label(t, "出自" + d.Name + "　" + carry, 30, Pal.InkSoft, new Vector2(0, topY - 368f), new Vector2(760, 42));

            float statY = topY - 538f;
            var box = Ui.Box(t, new Vector2(766, 274), new Vector2(0, statY), Pal.Hex("E6D9BC"), null, "statBox");
            box.pixelsPerUnitMultiplier = 1f;
            Ui.Label(t, "特性：", 28, Pal.Ink, new Vector2(-290, statY + 94f), new Vector2(120, 42), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            var affLbl = Ui.Label(t, Weapons.AffixText(d.WKind), 27, Pal.RedDeep, new Vector2(54, statY + 94f), new Vector2(586, 42), TextAnchor.MiddleLeft);
            affLbl.resizeTextForBestFit = true; affLbl.resizeTextMinSize = 20; affLbl.resizeTextMaxSize = 27;
            Ui.Label(t, "阶数：", 28, Pal.Ink, new Vector2(-290, statY + 34f), new Vector2(120, 42), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            for (int i = 0; i < 5; i++)
            {
                var seg = Ui.Box(t, new Vector2(70, 26), new Vector2(-120 + i * 78, statY + 34f), g.A(i < n ? 1f : 0.25f), null, "seg");
                seg.pixelsPerUnitMultiplier = 2f;
            }
            Ui.Label(t, "伤害：", 28, Pal.Ink, new Vector2(-290, statY - 28f), new Vector2(120, 42), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            int pct = Mathf.RoundToInt((HeroDef.ArmedMul(Mathf.Max(1, n), d.WGrade) - 1f) * 100f);
            int next = Mathf.RoundToInt((HeroDef.ArmedMul(Mathf.Min(5, n + 1), d.WGrade) - 1f) * 100f);
            var val = Ui.Label(t, "+" + pct + "%", 46, Pal.Hex("C0392B"), new Vector2(-84, statY - 28f), new Vector2(180, 60), TextAnchor.MiddleLeft);
            val.fontStyle = FontStyle.Bold;
            Ui.Label(t, n >= 5 ? "已满阶" : own ? $"再升一阶 → +{next}%" : "未缴获", 26, Pal.InkSoft, new Vector2(180, statY - 28f), new Vector2(340, 42), TextAnchor.MiddleLeft);
            Ui.Label(t, "凡器+25% 利器+32% 宝器+40% 神兵+50%，每阶+10% · 原主佩戴再+10%", 22, Pal.InkSoft, new Vector2(0, statY - 96f), new Vector2(740, 34));

            float curY = statY - 150f;
            if (hasMove)
            {
                var mv = Ui.Framed(t, new Vector2(766, 98), new Vector2(0, curY - 49f), Pal.Hex("FBE3CF"), Pal.Hex("B0451F"), 4f, "move");
                Ui.Tag(mv.transform, "名兵招式", Pal.Hex("B0451F"), new Vector2(-290, 22), 132, 22);
                Ui.Stroke(Ui.Label(mv.transform, Weapons.MoveName(move), 34, Pal.Hex("B0451F"), new Vector2(12, 22), new Vector2(400, 44), TextAnchor.MiddleLeft, Fonts.Brush), Pal.Hex("FFF6E2"), 2f);
                Ui.Label(mv.transform, Weapons.MoveText(move), 25, Pal.Ink, new Vector2(0, -24), new Vector2(720, 38), TextAnchor.MiddleLeft);
                curY -= 112f;
            }

            if (own)
            {
                // v1.3.7 兵器铸魂 · 双词条洗炼（黑漆鎏金尊享槽）
                int s0 = Save.WeaponSoul(k, 0);
                int s1 = Save.WeaponSoul(k, 1);
                if (s0 <= 0) _forgeLock0 = false;
                if (s1 <= 0) _forgeLock1 = false;
                bool anyLock = _forgeLock0 || _forgeLock1;
                int forgeCost = anyLock ? WeaponForgeRules.LockCoinCost : WeaponForgeRules.CoinCost;
                int adForgeLeft = Save.ForgeAdLeft;

                float forgeY = curY - 168f;
                var fCard = Ui.PrestigeCard(t, new Vector2(766, 326), new Vector2(0, forgeY), Pal.Hex("2B1E14"), 2, "weaponForgeBox");
                var ft = fCard.transform;
                Ui.Label(ft, "兵器铸魂 · 双词条洗炼", 34, Pal.Hex("FFE7A0"), new Vector2(-150, 128), new Vector2(420, 44), TextAnchor.MiddleLeft, Fonts.Brush);
                Ui.Label(ft, $"再洗 {Save.ForgePityLeft} 次必出绝品/天罡", 22, Pal.Hex("F2B96E"), new Vector2(210, 128), new Vector2(310, 38), TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;

                void SoulRow(int slotIdx, int code, bool locked, float ry)
                {
                    int tier = WeaponForgeRules.Tier(code);
                    var row = Ui.Skin(ft, Ui.SkinSlot, new Vector2(716, 68), new Vector2(0, ry), Color.white, "soulRow_" + slotIdx);
                    var rt = row.transform;
                    Ui.Tag(rt, WeaponForgeRules.TierName(tier), Pal.Hex(WeaponForgeRules.TierHex(tier)), new Vector2(-282, 0), 96, 22);
                    var txtCol = tier >= 4 ? Pal.Hex("FFD878") : tier == 3 ? Pal.Hex("E3B8FF") : tier == 2 ? Pal.Hex("9ED6FF") : tier == 1 ? Pal.Hex("A8E6A3") : Pal.Hex("A89B88");
                    var sl = Ui.Label(rt, WeaponForgeRules.Format(code), 24, txtCol, new Vector2(-16, 0), new Vector2(436, 48), TextAnchor.MiddleLeft);
                    sl.fontStyle = tier >= 3 ? FontStyle.Bold : FontStyle.Normal;
                    sl.resizeTextForBestFit = true; sl.resizeTextMinSize = 18; sl.resizeTextMaxSize = 24;

                    if (code > 0)
                    {
                        var lockBg = Ui.Framed(rt, new Vector2(118, 46), new Vector2(284, 0), locked ? Pal.Hex("C8281E") : Pal.Hex("46372B"), locked ? Pal.GoldBright : Pal.Hex("8C7659"), 3f, "lockBtn_" + slotIdx);
                        Ui.Label(lockBg.transform, locked ? "已锁定" : "锁定", 22, Pal.Hex("FFF4D8"), Vector2.zero, new Vector2(108, 40)).fontStyle = FontStyle.Bold;
                        Ui.Tap(lockBg, () =>
                        {
                            if (slotIdx == 0) _forgeLock0 = !_forgeLock0;
                            else _forgeLock1 = !_forgeLock1;
                            if (_forgeLock0 && _forgeLock1)
                            {
                                if (slotIdx == 0) _forgeLock1 = false;
                                else _forgeLock0 = false;
                            }
                            Sfx.Play(Snd.Tap);
                            ShowArmory();
                        });
                    }
                }
                SoulRow(0, s0, _forgeLock0, 56f);
                SoulRow(1, s1, _forgeLock1, -22f);

                bool canCoinForge = Save.D.coins >= forgeCost;
                Ui.CartoonBtn(ft, $"铜钱洗炼 {forgeCost}", new Vector2(340, 82), new Vector2(-180, -108),
                    canCoinForge ? Ui.BtnYellow : Ui.BtnDark, () =>
                    {
                        if (!Save.ForgeWeapon(k, _forgeLock0, _forgeLock1, false, out int r0, out int r1, out var err)) { Nope(err); return; }
                        int bestT = Mathf.Max(WeaponForgeRules.Tier(r0), WeaponForgeRules.Tier(r1));
                        Sfx.Play(bestT >= 3 ? Snd.Join : Snd.Merge);
                        Toast(bestT >= 4 ? "铸出【天罡红金】神魂词条！" : bestT == 3 ? "铸出【绝品紫】词条！" : "铸魂洗炼完成，战中自动生效");
                        Refresh();
                        ShowArmory();
                    }, 30, "coin", canCoinForge ? Edge : Pal.Paper);

                string adForgeLabel = adForgeLeft > 0 ? $"免费精铸 (剩{adForgeLeft})" : "今日精铸已满";
                var adBtn = Ui.CartoonBtn(ft, adForgeLabel, new Vector2(340, 82), new Vector2(180, -108),
                    adForgeLeft > 0 ? Ui.BtnRed : Ui.BtnDark, () =>
                    {
                        if (Save.ForgeAdLeft <= 0) { Nope("今日免费精铸已用完，可用铜钱洗炼"); return; }
                        AdStub.Show("兵器精铸", () =>
                        {
                            if (!Save.ForgeWeapon(k, _forgeLock0, _forgeLock1, true, out int r0, out int r1, out var err)) { Nope(err); return; }
                            int bestT = Mathf.Max(WeaponForgeRules.Tier(r0), WeaponForgeRules.Tier(r1));
                            Sfx.Play(bestT >= 3 ? Snd.Join : Snd.Merge);
                            Toast(bestT >= 4 ? "精铸大吉！出【天罡红金】神魂词条！" : "精铸必出珍品以上词条！");
                            Refresh();
                            ShowArmory();
                        });
                    }, 28, "ui_video");
                if (adForgeLeft > 0) Ui.AddSheen(adBtn.Find("body") as RectTransform, 3.2f, 0.34f);
                curY -= 344f;
            }

            int camIdx = ChapterDef.CampaignForWeapon(d.Id);
            bool camAvail = camIdx >= 0 && !Save.CampaignCleared(camIdx);
            bool camOpen = camAvail && Save.CampaignOpen(camIdx);
            string tip;
            if (!own && camAvail)
            {
                var camCh = ChapterDef.Campaigns[camIdx];
                var camMeta = ChapterDef.CampaignMetas[camIdx];
                tip = camOpen
                    ? $"镇守于水泊名役「{camCh.Name}」，破阵开锋必夺真品（开锋后主线可掉同款升阶）"
                    : $"封存于水泊名役「{camCh.Name}」，平定第{BattleView.ToCn(camMeta.UnlockStoryIndex + 1)}回后可破阵开锋！";
            }
            else if (own && n < 5 && camOpen)
                tip = $"水泊名役「{ChapterDef.Campaigns[camIdx].Name}」首通还能再夺一把直升 {n + 1} 阶！";
            else
                tip = !own ? "入伙之后，凑出他的名字或在他出场的回目里撑过四波，才有机会缴获"
                    : "特性、名兵招式与铸魂双词条全部随兵器生效，挂上兵器架即可进战。";
            var tipL = Ui.Label(t, tip, 24, (!own && camOpen) ? Pal.RedDeep : Pal.Willow, new Vector2(0, -topY + 146f), new Vector2(760, 44));
            tipL.resizeTextForBestFit = true;
            tipL.resizeTextMinSize = 18;
            tipL.resizeTextMaxSize = 24;

            float btnY = -topY + 68f;
            if (own)
            {
                int value = Save.RecycleValue(k);
                string sell = value > 0 ? "回收+" + value : "回收";
                if (slot < 0)
                {
                    Ui.CartoonBtn(t, "挂上兵器架", new Vector2(320, 92), new Vector2(-170, btnY), Ui.BtnRed, () =>
                    {
                        if (!Save.PutOnRack(k, out var err)) { Nope(err); return; }
                        Sfx.Play(Snd.Merge);
                        _armSel = -1;
                        ShowArmory();
                    }, 40);
                    Ui.CartoonBtn(t, sell, new Vector2(260, 92), new Vector2(180, btnY), Ui.BtnYellow, () => { Recycle(d.Id); ShowArmory(); }, 36, null, Edge);
                }
                else
                {
                    Ui.CartoonBtn(t, "取下", new Vector2(226, 92), new Vector2(-254, btnY), Ui.BtnDark, () =>
                    {
                        Save.TakeOffRack(k);
                        _armSel = -1;
                        ShowArmory();
                    }, 38);
                    Ui.CartoonBtn(t, slot == 0 ? "已在第一格" : "放第一格", new Vector2(236, 92), new Vector2(0, btnY), slot == 0 ? Ui.BtnDark : Ui.BtnRed, () =>
                    {
                        if (slot == 0) return;
                        Save.RackToFront(k);
                        Sfx.Play(Snd.Merge);
                        ShowArmory();
                    }, slot == 0 ? 30 : 38);
                    Ui.CartoonBtn(t, sell, new Vector2(226, 92), new Vector2(254, btnY), Ui.BtnYellow, () => { Recycle(d.Id); ShowArmory(); }, 34, null, Edge);
                }
            }
            else if (camAvail)
            {
                var camCh = ChapterDef.Campaigns[camIdx];
                int targetCam = camIdx;
                Ui.CartoonBtn(t, camOpen ? $"去「{camCh.Name}」夺取" : "查看水泊名役", new Vector2(500, 96), new Vector2(0, btnY),
                    camOpen ? Ui.BtnRed : Ui.BtnBlue, () =>
                    {
                        _armSel = -1;
                        if (_armory) Destroy(_armory.gameObject);
                        _armory = null;
                        ShowChronicles(1, targetCam);
                    }, camOpen && camCh.Name.Length > 4 ? 34 : 38);
            }
            Tween.Pop(holder, 0.22f);
        }

        void Recycle(HeroId id)
        {
            int k = (int)id;
            int at = Save.D.weapons.IndexOf(k);
            if (at < 0) return;
            int value = Save.RecycleValue(k);
            Save.D.weapons.RemoveAt(at);
            Save.TidyRack();
            Save.D.coins += value;
            Save.Write();
            Refresh();
            Sfx.Play(Snd.Merge);
            Toast(value > 0 ? "回收得铜钱 " + value : "回收了，腾出一格");
        }

        /// <summary>超过五阶的多余件、和兵器架以外的凡器回收掉。返回有没有回收。</summary>
        bool RecycleSpare()
        {
            int gained = 0, removed = 0;
            var list = Save.D.weapons;
            var seen = new Dictionary<int, int>();
            foreach (var id in list)
            {
                seen.TryGetValue(id, out var c);
                seen[id] = c + 1;
            }
            for (int i = list.Count - 1; i >= 0; i--)
            {
                int id = list[i];
                bool extra = seen[id] > Save.MaxWeaponTier;
                bool common = !Save.OnRack(id) && HeroDef.Get((HeroId)id).WGrade == 0;
                if (!extra && !common) continue;
                list.RemoveAt(i);
                seen[id]--;
                removed++;
                gained += Save.RecycleValue(id);
            }
            Save.TidyRack();
            if (removed <= 0) return false;
            Save.D.coins += gained;
            Save.Write();
            Refresh();
            Sfx.Play(Snd.Merge);
            Toast(gained > 0 ? "一键回收得铜钱 " + gained : "回收了 " + removed + " 件");
            return true;
        }

        // ─────────────────────────── 兵器铺 ───────────────────────────

        public void ShowForge()
        {
            var old = _root.Find("forge");
            if (old) Destroy(old.gameObject);
            var layer = Panel("兵器铺", out var card, new Vector2(900, 1080));
            layer.name = "forge";
            Ui.Label(card, "今天随机三件，打一件升一阶", 32, Pal.InkSoft, new Vector2(0, 410), new Vector2(820, 50));
            var offers = Save.ForgeOffers();
            if (offers.Count == 0)
            {
                Ui.Label(card, Save.D.weapons.Count == 0 ? "还没缴获兵器\n打仗撑过四波，就有机会缴获" : "手里的兵器都满五阶了", 38, Pal.Ink, new Vector2(0, 40), new Vector2(800, 200));
                return;
            }
            for (int i = 0; i < offers.Count; i++)
            {
                int k = offers[i];
                var d = HeroDef.Get((HeroId)k);
                var g = Ui.GradeColor(d.WGrade);
                int n = Mathf.Min(Save.MaxWeaponTier, Save.WeaponCount(k));
                bool done = Save.D.forgeSold.Contains(k);
                float y = 250 - i * 250;
                var row = Ui.Framed(card, new Vector2(820, 226), new Vector2(0, y), Pal.Hex("F2E7CA"), g, 6f, "offer");
                var t = row.transform;
                Ui.Box(t, new Vector2(160, 160), new Vector2(-312, 6), g.A(0.22f), Art.Circle, "halo").type = Image.Type.Simple;
                Ui.Icon(t, Weapons.Icon(d.WKind), 140, new Vector2(-312, 6));
                Ui.Tag(t, Weapons.Grades[d.WGrade], g, new Vector2(-312, -84), 120, 26);
                Ui.Label(t, d.Weapon, d.Weapon.Length > 4 ? 40 : 48, Pal.Ink, new Vector2(-30, 60), new Vector2(380, 64), TextAnchor.MiddleLeft, Fonts.Brush);
                Ui.Label(t, "出自" + d.Name + (Save.OnRack(k) ? "　在兵器架上" : ""), 26, Pal.InkSoft, new Vector2(-30, 16), new Vector2(380, 40), TextAnchor.MiddleLeft);
                int now = Mathf.RoundToInt((HeroDef.ArmedMul(Mathf.Max(1, n), d.WGrade) - 1f) * 100f);
                int next = Mathf.RoundToInt((HeroDef.ArmedMul(Mathf.Min(Save.MaxWeaponTier, n + (done ? 0 : 1)), d.WGrade) - 1f) * 100f);
                string line = done ? $"{n}阶　伤害+{now}%" : $"{n}阶→{n + 1}阶　伤害+{now}%→+{next}%";
                Ui.Label(t, line, 26, Pal.RedDeep, new Vector2(-30, -30), new Vector2(380, 40), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
                for (int s = 0; s < Save.MaxWeaponTier; s++)
                {
                    var seg = Ui.Box(t, new Vector2(56, 22), new Vector2(-192 + s * 62, -78), g.A(s < n ? 1f : 0.22f), null, "seg");
                    seg.pixelsPerUnitMultiplier = 2f;
                }
                if (done)
                {
                    var gone = Ui.Framed(t, new Vector2(212, 104), new Vector2(286, 0), Pal.Hex("4D4642"), Edge, 5f, "framedSold");
                    Ui.Label(gone.transform, "已打造", 42, Pal.Paper, Vector2.zero, new Vector2(200, 100)).fontStyle = FontStyle.Bold;
                    continue;
                }
                int price = Save.ForgePrice(k);
                var btn = Ui.Framed(t, new Vector2(212, 104), new Vector2(286, 0), Ui.BtnYellow, Edge, 5f, "framedBuy");
                Ui.Box(btn.transform, new Vector2(196, 14), new Vector2(0, 34), Color.white.A(0.35f), null, "gloss");
                Ui.Icon(btn.transform, "coin", 64, new Vector2(-60, 0));
                var pl = Ui.Label(btn.transform, price.ToString(), 42, Edge, new Vector2(28, 0), new Vector2(130, 100));
                pl.fontStyle = FontStyle.Bold;
                if (Save.D.coins < price) pl.color = Pal.Hex("A33A2A");
                Ui.Tap(btn, () =>
                {
                    if (!Save.BuyForge(k, out var err)) { Nope(err); return; }
                    Sfx.Play(Snd.Merge);
                    Toast(d.Weapon + "升到 " + Save.WeaponCount(k) + " 阶");
                    Refresh();
                    if (_armory) ShowArmory();
                    ShowForge();
                });
            }
            Ui.Stroke(Ui.Label(card, "铜钱 " + Save.D.coins, 34, Pal.Paper, new Vector2(0, -470), new Vector2(600, 50)), Edge, 2f);
        }

        // ─────────────────────────── 好汉谱 ───────────────────────────

        int _codexTab;
        static readonly string[] CodexTabs = { "全部", "天罡", "地煞", "羁绊" };

        public void ShowCodex()
        {
            var layer = Panel("好汉谱", out var card, new Vector2(960, 1700), () => ArtPack.Keep(Art.BattlePacks()));
            int got = Save.JoinedCount;
            // 有赏钱或已解锁亲兵时进度条让出右边，摆「领赏」或「亲兵点将」按钮。
            bool hasRightBtn = Save.CodexPending > 0 || Save.GuestOpen;
            float barW = hasRightBtn ? 540f : 620f;
            var bar = Ui.Framed(card, new Vector2(barW, 44), new Vector2(hasRightBtn ? -110 : 0, 720), Pal.Hex("5E4532"), Edge, 4f, "progress");
            float ratio = got / 108f;
            var fill = Ui.Box(bar.transform, new Vector2(Mathf.Max(30, barW * ratio), 44), new Vector2(-barW / 2 + Mathf.Max(30, barW * ratio) / 2, 0), Pal.Hex("E9B53A"), null, "fill");
            fill.pixelsPerUnitMultiplier = 1f;
            Ui.Stroke(Ui.Label(bar.transform, $"已入伙 {Mathf.Min(got, 108)}/108", 30, Pal.Paper, Vector2.zero, new Vector2(barW, 44)), Edge, 2f).fontStyle = FontStyle.Bold;

            var body = Ui.Rect(card, "body");
            RectTransform claimAll = null;
            void Fill()
            {
                if (claimAll) Destroy(claimAll.gameObject);
                int pending = Save.CodexPending;
                if (pending > 0)
                {
                    int sum = 0;
                    foreach (var id in Save.D.joined) if (Save.CodexClaimable(id)) sum += Save.CodexCoins(HeroDef.Get((HeroId)id));
                    claimAll = Ui.CartoonBtn(card, $"领赏 {sum}", new Vector2(240, 76), new Vector2(315, 720), Ui.BtnYellow, () =>
                    {
                        int got2 = Save.ClaimAllCodex();
                        if (got2 <= 0) return;
                        Sfx.Play(Snd.Rain);
                        Toast($"好汉入伙赏钱 铜钱 +{got2}");
                        Refresh();
                        Fill();
                    }, 34, "coin", Edge);
                    Tween.Pop(claimAll, 0.25f);
                }
                else if (Save.GuestOpen)
                {
                    string gLabel = Save.D.guestHero >= 0 && Save.D.guestHero < HeroDef.All.Length
                        ? $"亲兵·{HeroDef.Get((HeroId)Save.D.guestHero).Name}" : "点选亲兵";
                    claimAll = Ui.CartoonBtn(card, gLabel, new Vector2(240, 72), new Vector2(315, 720), Ui.BtnOrange, () =>
                    {
                        Destroy(layer.gameObject);
                        ShowGuestPicker();
                    }, gLabel.Length > 5 ? 28 : 32);
                }
                for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
                for (int i = 0; i < CodexTabs.Length; i++)
                {
                    int k = i;
                    bool on = _codexTab == i;
                    var tab = Ui.Framed(body, new Vector2(200, 72), new Vector2(-330 + i * 220, 630), on ? Pal.Hex("E9C46A") : Pal.Hex("8C6B4E"), Edge, 4f, "framedTab");
                    Ui.Label(tab.transform, CodexTabs[i], 38, on ? Edge : Pal.Paper, new Vector2(0, 2), new Vector2(200, 72), TextAnchor.MiddleCenter, Fonts.Brush);
                    if (!on) Ui.Tap(tab, () => { _codexTab = k; Fill(); });
                }
                if (_codexTab == 3) BondList(body);
                else HeroGrid(layer, body, Fill);
            }
            Fill();
        }

        void HeroGrid(RectTransform layer, RectTransform body, Action refill)
        {
            var list = new List<HeroDef>();
            foreach (var d in HeroDef.All)
            {
                if (_codexTab == 1 && (d.Rank <= 0 || d.Disha)) continue;
                if (_codexTab == 2 && !d.Disha) continue;
                list.Add(d);
            }
            list.Sort((a, b) => (a.Rank <= 0 ? 999 : a.Rank).CompareTo(b.Rank <= 0 ? 999 : b.Rank));
            const int cols = 4;
            const float cw = 228f, ch = 368f;
            float h = Mathf.Ceil(list.Count / (float)cols) * ch + 20;
            var content = Ui.Scroll(body, new Vector2(940, 1290), new Vector2(0, -50), h, "heroes");
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                bool have = Save.Joined(d.Id) || (d.Hidden && Save.D.heroes.Contains((int)d.Id));
                var pos = Ui.Top(content, -342 + (i % cols) * cw, 10 + (i / cols) * ch + ch * 0.5f);
                int star = have ? Save.HeroStar(d.Id) : 1;
                bool bioFull = have && Save.HeroBioFull(d.Id);
                int cardTier = MetaGrowth.HeroCardTier(d.Disha, d.Rank, star, bioFull, have);
                Color tone = !have ? Pal.Hex("6D6457")
                    : cardTier >= 2 ? Pal.Hex("B8291E")
                    : cardTier == 1 ? Pal.Hex("9B6A18")
                    : Pal.Hex("535D66");
                Color bg = !have ? Pal.Hex("BEB4A1")
                    : cardTier >= 2 ? Pal.Hex("FFF0C4")
                    : cardTier == 1 ? Pal.Hex("F8EAC5")
                    : Pal.Hex("EFE6D2");
                var face = Ui.PrestigeCard(content, new Vector2(214, 352), pos, bg, cardTier, "framedHero");
                var t = face.transform;
                if (have)
                {
                    if (cardTier >= 2)
                    {
                        var glow = Ui.Box(t, new Vector2(180, 180), new Vector2(0, 34), Pal.Hex("F6B838").A(0.28f), Art.SoftDot, "goldGlow");
                        glow.type = Image.Type.Simple;
                    }
                    JoinPanel.Portrait(t, d.Id, new Vector2(0, 34), new Vector2(198, 174));
                    bool owed = Save.CodexClaimable((int)d.Id);
                    bool canUp = Save.CanUpgradeHeroStar(d.Id);
                    if (!owed && bioFull)
                    {
                        var seal = Ui.Box(t, new Vector2(40, 40), new Vector2(-74, 102), Pal.Hex("B83227"), Art.Circle, "bioFullMark");
                        seal.type = Image.Type.Simple;
                        Ui.Label(seal.transform, "传", 23, Pal.GoldBright, Vector2.zero, new Vector2(40, 40), TextAnchor.MiddleCenter, Fonts.Brush);
                    }
                    if (!owed && canUp)
                    {
                        var upDot = Ui.Box(t, new Vector2(28, 28), new Vector2(88, 156), Pal.Hex("E8392B"), Art.Circle, "redDot");
                        upDot.type = Image.Type.Simple;
                    }
                    string starStr = canUp
                        ? $"<color=#2A6F2B><b>★{star} 可升星</b></color>"
                        : $"<color=#C98212>{new string('★', star)}</color><color=#A3937D>{new string('☆', MetaGrowth.MaxHeroStar - star)}</color>";
                    var starLbl = Ui.Label(t, starStr, 20, Pal.Ink, new Vector2(0, owed ? -64 : -70), new Vector2(194, 26), TextAnchor.MiddleCenter);
                    starLbl.supportRichText = true;
                    var nm = Ui.Label(t, d.Name, d.Name.Length > 2 ? 34 : 44, Pal.Ink, new Vector2(0, owed ? -98 : -108), new Vector2(194, 46), TextAnchor.MiddleCenter, Fonts.Brush);
                    Ui.Stroke(nm, Pal.Hex("FFF6E2"), 1.5f);
                    if (owed) CodexClaimChip(t, d, refill);
                    else
                    {
                        string subLine = d.Rank > 0
                            ? $"<color=#9B2418><b>{d.Nick}</b></color> <color=#6B5744>{d.Rank108}</color>"
                            : $"<color=#9B2418><b>{d.Nick}</b></color>";
                        var sub = Ui.Label(t, subLine, 21, Pal.InkSoft, new Vector2(0, -148), new Vector2(194, 32), TextAnchor.MiddleCenter);
                        sub.supportRichText = true;
                        sub.resizeTextForBestFit = true;
                        sub.resizeTextMinSize = 18;
                        sub.resizeTextMaxSize = 21;
                    }
                }
                else
                {
                    Ui.Label(t, d.Hidden ? "隐" : "？", 104, Pal.Ink.A(0.25f), new Vector2(0, 8), new Vector2(200, 140), TextAnchor.MiddleCenter, Fonts.Brush);
                    int jc = ChapterDef.JoinChapter(d.Id);
                    int sh = Save.HeroShards(d.Id);
                    bool canRecruit = Save.CanEarlyRecruit(d.Id);
                    Ui.Label(t, d.Hidden ? "隐藏好汉" : $"第{BattleView.ToCn(jc + 1)}回入伙", 22, Pal.Paper, new Vector2(0, sh > 0 ? -110 : -124), new Vector2(200, 32)).fontStyle = FontStyle.Bold;
                    if (canRecruit)
                    {
                        var recPill = Ui.Box(t, new Vector2(174, 34), new Vector2(0, -148), Pal.Hex("2E7D32"), null, "recruitPill");
                        recPill.pixelsPerUnitMultiplier = 1.5f;
                        Ui.Label(recPill.transform, "残卷满 · 拜山", 20, Pal.Paper, Vector2.zero, new Vector2(168, 30)).fontStyle = FontStyle.Bold;
                        var recDot = Ui.Box(t, new Vector2(28, 28), new Vector2(88, 156), Pal.Hex("E8392B"), Art.Circle, "redDot");
                        recDot.type = Image.Type.Simple;
                    }
                    else if (sh > 0 && !d.Hidden)
                    {
                        Ui.Label(t, $"残卷 {sh}/{MetaGrowth.EarlyRecruitShards}", 20, Pal.Hex("FFE7A8"), new Vector2(0, -148), new Vector2(196, 28)).fontStyle = FontStyle.Bold;
                    }
                }
                Ui.Tag(t, d.Rank > 0 ? d.Star : "隐藏", tone, new Vector2(0, 140), 124, 21);
                Ui.Tap(face, () => HeroDetail(layer, d, have, refill));
            }
        }

        /// <summary>入伙赏钱：卡片底下一块金签，点了就领，不用进详情。</summary>
        void CodexClaimChip(Transform card, HeroDef d, Action refill)
        {
            int coins = Save.CodexCoins(d);
            var chip = Ui.Framed(card, new Vector2(176, 46), new Vector2(0, -144), Pal.Hex("F6C531"), Edge, 4f, "claimChip");
            chip.raycastTarget = true;
            Ui.Icon(chip.transform, "coin", 42, new Vector2(-52, 0));
            Ui.Label(chip.transform, "领 " + coins, 28, Edge, new Vector2(22, 0), new Vector2(110, 44)).fontStyle = FontStyle.Bold;
            var dot = Ui.Box(card, new Vector2(30, 30), new Vector2(90, 158), Pal.Hex("E8392B"), Art.Circle, "redDot");
            dot.type = Image.Type.Simple;
            Ui.Tap(chip, () =>
            {
                int got = Save.ClaimCodex((int)d.Id);
                if (got <= 0) return;
                Sfx.Play(Snd.Rain, 0.7f);
                Toast($"{d.Name}入伙赏钱 铜钱 +{got}");
                Refresh();
                refill();
            });
        }

        void BondList(RectTransform body)
        {
            const float rowH = 190f;
            var content = Ui.Scroll(body, new Vector2(940, 1290), new Vector2(0, -50), Bond.All.Length * rowH + 20, "bonds");
            for (int i = 0; i < Bond.All.Length; i++)
            {
                var b = Bond.All[i];
                int have = 0;
                foreach (var id in b.Members) if (Save.Joined(id)) have++;
                bool ready = have >= b.Need;
                var face = Ui.Framed(content, new Vector2(900, 172), Ui.Top(content, 0, 10 + i * rowH + rowH * 0.5f),
                    ready ? Pal.Hex("F6E7C2") : Pal.Hex("D8CDB8"), ready ? Pal.Hex("D9822B") : Edge, ready ? 6f : 4f, "framedBond");
                var t = face.transform;
                Ui.Stroke(Ui.Label(t, b.Name, 44, ready ? Pal.Hex("B5651D") : Pal.InkSoft, new Vector2(-300, 46), new Vector2(280, 62), TextAnchor.MiddleCenter, Fonts.Brush), Pal.Hex("FFF6E2"), 2f);
                Ui.Label(t, $"{b.Need}人同场 · 伤+{Mathf.RoundToInt(b.Dmg * 100)}% · {Bond.TraitName(b.Trait)}", 22, Pal.RedDeep, new Vector2(-300, -4), new Vector2(288, 32)).fontStyle = FontStyle.Bold;
                Ui.Label(t, $"{b.Story}\n<color=#7A1F12>【{Bond.TraitName(b.Trait)}】{Bond.TraitDesc(b.Trait)}</color>", 23, Pal.Ink, new Vector2(145, 36), new Vector2(576, 76), TextAnchor.MiddleLeft).supportRichText = true;
                var sb = new System.Text.StringBuilder();
                foreach (var id in b.Members)
                {
                    var d = HeroDef.Get(id);
                    bool j = Save.Joined(id);
                    sb.Append(j ? $"<color=#1E1A16>{d.Name}</color>  " : "<color=#9A9080>？？</color>  ");
                }
                var m = Ui.Label(t, sb.ToString(), 30, Pal.Ink, new Vector2(140, -30), new Vector2(580, 80), TextAnchor.MiddleLeft, Fonts.Brush);
                m.supportRichText = true;
                Ui.Label(t, $"{have}/{b.Members.Length}", 26, Pal.InkSoft, new Vector2(-300, -52), new Vector2(200, 34));
            }
        }

        void HeroDetail(RectTransform layer, HeroDef d, bool have, Action onChanged = null)
        {
            if (have) Sfx.PlayHeroVoice(d.Id);
            var shade = Ui.Fill(layer, new Color(0, 0, 0, 0.65f), true, "heroDetail");
            Ui.Tap(Ui.FillImage(shade), () => Destroy(shade.gameObject));
            int bioGrp = ChapterDef.BioGroupOf(d.Id);
            if (have)
            {
                var fit = Ui.Fit(shade, 1840);
                var sheet = JoinPanel.HeroSheet(fit, d, true, new Vector2(0, 186));
                sheet.localScale = Vector3.one * 0.84f;
                var block = Ui.Box(sheet, new Vector2(880, 1220), Vector2.zero, Color.clear, null, "block");
                block.raycastTarget = true;
                block.transform.SetAsFirstSibling();
                Ui.CloseX(sheet, new Vector2(-430, 600), () => Destroy(shade.gameObject), 100);

                // v1.3.0 好汉 1★→5★ 升星面板（位于 HeroSheet 正下方，零重叠）
                int star = Save.HeroStar(d.Id);
                int shards = Save.HeroShards(d.Id);
                int needShards = MetaGrowth.StarShardCost(star);
                int needCoins = MetaGrowth.StarCoinCost(star);
                bool isMax = star >= MetaGrowth.MaxHeroStar;

                var starCard = Ui.Framed(fit, new Vector2(840, 230), new Vector2(0, -468), Pal.Hex("F6EEDA"), Pal.Hex("C8962E"), 6f, "starUpgradeBox");
                starCard.raycastTarget = true;
                var st = starCard.transform;

                int dmgPct = Mathf.RoundToInt((MetaGrowth.StarDamageMul(star) - 1f) * 100f);
                var starHead = Ui.Label(st, $"{MetaGrowth.StarGlyphs(star)}  {star}★（伤害 +{dmgPct}%）", 28, Pal.Ink, new Vector2(-150, 76), new Vector2(490, 42), TextAnchor.MiddleLeft);
                starHead.fontStyle = FontStyle.Bold;
                starHead.resizeTextForBestFit = true;
                starHead.resizeTextMinSize = 20;
                starHead.resizeTextMaxSize = 28;

                var shardPill = Ui.Box(st, new Vector2(260, 40), new Vector2(266, 76), Pal.Hex("3B2A1E"), null, "shardCountPill");
                shardPill.pixelsPerUnitMultiplier = 1.4f;
                Ui.Label(shardPill.transform, isMax ? "已达 5★ 宗师" : $"残卷 {shards}/{needShards}", 23, Pal.GoldBright, Vector2.zero, new Vector2(248, 36)).fontStyle = FontStyle.Bold;

                string perkLine = isMax
                    ? MetaGrowth.StarPerkText(MetaGrowth.MaxHeroStar)
                    : "下阶：" + MetaGrowth.StarPerkText(star + 1);
                var perkLbl = Ui.Label(st, perkLine, 23, Pal.RedDeep, new Vector2(0, 18), new Vector2(780, 44), TextAnchor.MiddleLeft);
                perkLbl.fontStyle = FontStyle.Bold;
                perkLbl.resizeTextForBestFit = true;
                perkLbl.resizeTextMinSize = 18;
                perkLbl.resizeTextMaxSize = 23;

                if (isMax)
                {
                    var maxed = Ui.Framed(st, new Vector2(460, 74), new Vector2(0, -56), Pal.Hex("5A4632"), Pal.Hex("D9A344"), 4f, "starMaxed");
                    Ui.Label(maxed.transform, "梁山宗师 · 满阶圆满", 30, Pal.GoldBright, Vector2.zero, new Vector2(440, 66)).fontStyle = FontStyle.Bold;
                }
                else if (shards >= needShards)
                {
                    bool afford = Save.D.coins >= needCoins;
                    Ui.CartoonBtn(st, $"升至 {star + 1}星 · {needCoins}", new Vector2(480, 82), new Vector2(0, -58),
                        afford ? Ui.BtnYellow : Ui.BtnDark, () =>
                        {
                            if (!Save.UpgradeHeroStar(d.Id, out var err)) { Nope(err); return; }
                            Sfx.Play(Snd.Rain);
                            Toast($"{d.Name}升至 {Save.HeroStar(d.Id)}★！{MetaGrowth.StarPerkText(Save.HeroStar(d.Id))}");
                            Destroy(shade.gameObject);
                            Refresh();
                            onChanged?.Invoke();
                            HeroDetail(layer, d, true, onChanged);
                        }, 36, "coin", afford ? Edge : Pal.Paper);
                }
                else
                {
                    Ui.Label(st, $"还差 {needShards - shards} 片残卷 · 酒馆十连定向获取", 24, Pal.InkSoft, new Vector2(-174, -58), new Vector2(440, 44), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
                    Ui.CartoonBtn(st, "去酒馆抽卷", new Vector2(310, 78), new Vector2(236, -58), Ui.BtnOrange, () =>
                    {
                        Destroy(shade.gameObject);
                        Destroy(layer.gameObject);
                        ArtPack.Keep(Art.BattlePacks());
                        ShowShopTab(2);
                    }, 34);
                }

                if (bioGrp >= 0)
                {
                    int tiers = Save.HeroBioTiers(d.Id);
                    string bioBtn = tiers >= 3 ? $"重温{d.Name}列传（已钤{d.Star}金印）" : $"赏玩{d.Name}列传（{tiers}/3折·免体力）";
                    int targetGrp = bioGrp;
                    Ui.CartoonBtn(fit, bioBtn, new Vector2(560, 96), new Vector2(0, -666), tiers >= 3 ? Ui.BtnBlue : Ui.BtnRed, () =>
                    {
                        Destroy(shade.gameObject);
                        Destroy(layer.gameObject);
                        ArtPack.Keep(Art.BattlePacks());
                        ShowChronicles(0, targetGrp);
                    }, 34);
                }
                Tween.Pop(sheet, 0.22f);
                return;
            }
            var card = Ui.Framed(shade, new Vector2(820, 860), new Vector2(0, 10), Pal.Hex("F6EEDA"), Edge, 8f, "framedDetail");
            card.raycastTarget = true;
            var t = card.transform;
            Ui.CloseX(shade, new Vector2(-400, 430), () => Destroy(shade.gameObject), 100);
            if (d.Rank > 0) Ui.Tag(t, d.Star, d.Disha ? Pal.Hex("8A54C0") : Pal.Hex("C8962E"), new Vector2(0, 350), 180, 32);
            Ui.Label(t, d.Nick, 46, Pal.RedDeep, new Vector2(0, 270), new Vector2(700, 60), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Label(t, d.Hidden ? "隐" : "？", 190, Pal.Ink.A(0.25f), new Vector2(0, 120), new Vector2(400, 220), TextAnchor.MiddleCenter, Fonts.Brush);
            int jc = ChapterDef.JoinChapter(d.Id);
            string body = d.Hidden ? "据说在某一回凑出他的名字……\n他卖的炊饼特别香。"
                : $"第{BattleView.ToCn(jc + 1)}回「{ChapterDef.All[jc].Name}」\n赢下这一回，{d.Nick}便来入伙";
            Ui.Label(t, body, 38, Pal.Ink, new Vector2(0, -78), new Vector2(720, 150));
            if (bioGrp >= 0)
                Ui.Label(t, $"入伙后开演「{d.Name}列传」折子戏（免体力 · 集三折钤{d.Star}金印）", 25, Pal.RedDeep, new Vector2(0, -182), new Vector2(740, 40)).fontStyle = FontStyle.Bold;
            if (!d.Hidden && jc <= Save.D.unlocked) Ui.Label(t, "这一回已经解锁，去打吧！", 28, Pal.Willow, new Vector2(0, -230), new Vector2(700, 40));

            if (!d.Hidden && d.Rank > 0)
            {
                int sh = Save.HeroShards(d.Id);
                if (Save.CanEarlyRecruit(d.Id))
                {
                    Ui.CartoonBtn(t, $"提前拜山入伙（耗 {MetaGrowth.EarlyRecruitShards} 残卷）", new Vector2(560, 96), new Vector2(0, -330), Ui.BtnRed, () =>
                    {
                        if (!Save.EarlyRecruitHero(d.Id, out var err)) { Nope(err); return; }
                        Sfx.Play(Snd.Join);
                        Toast($"{d.Nick}·{d.Name} 提前拜山入伙！");
                        Destroy(shade.gameObject);
                        Refresh();
                        onChanged?.Invoke();
                        HeroDetail(layer, d, true, onChanged);
                    }, 36);
                }
                else
                {
                    Ui.Label(t, $"残卷 {sh}/{MetaGrowth.EarlyRecruitShards}（集满 20 片可跳过主线提前拜山）", 24, Pal.InkSoft, new Vector2(0, -284), new Vector2(740, 38)).fontStyle = FontStyle.Bold;
                    Ui.CartoonBtn(t, "去忠义酒馆抽残卷", new Vector2(420, 82), new Vector2(0, -356), Ui.BtnOrange, () =>
                    {
                        Destroy(shade.gameObject);
                        Destroy(layer.gameObject);
                        ArtPack.Keep(Art.BattlePacks());
                        ShowShopTab(2);
                    }, 34);
                }
            }
            Tween.Pop(card.transform.parent, 0.22f);
        }
    }
}
