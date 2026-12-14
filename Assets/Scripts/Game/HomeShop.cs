using System;
using System.Collections.Generic;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 神秘商人（孙二娘）v1.3.0 三页签聚合中心（零新增首页图标）：
    /// - Tab 0「商店」：每日三件货（最贵看广告白拿）+ 底部军资背包（宝物永久拥有不清空，显示 Lv.X）；
    /// - Tab 1「镇寨宝物」：9 件永久被动宝物 Lv.1→Lv.10 铜钱养成 + 上阵切换；
    /// - Tab 2「忠义酒馆」：纯 IAA 十连聚义抽好汉残卷（每日免费首抽 + 开局十连券 + 每日 3 次看视频免费高爆十连 + 10 抽硬保底）。
    /// </summary>
    public sealed partial class HomeScreen
    {
        static readonly string[] MerchantLines = { "诚信为本", "好货不等人", "客官里边请", "宝物永久留存", "忠义酒馆开坛", "童叟无欺" };
        const int ActiveSlots = 4;
        const int BagCols = 7;

        static readonly Color ShopWood = Pal.Hex("8C6B4E");
        static readonly Color ShopFace = Pal.Hex("C9B48C");
        static readonly Color RelicFace = Pal.Hex("D2BE98");
        static readonly Color TavernFace = Pal.Hex("D8C49C");

        int _shopTab;
        Action _spinNow;

        /// <summary>验收截图用：在忠义酒馆页直接演练一次十连开牌。</summary>
        public void DebugSpin() => _spinNow?.Invoke();

        Text _say;
        RectTransform _bubble;

        /// <summary>结算后自动弹出，也能从主界面点孙二娘进来。</summary>
        public void ShowShop() => ShowShopTab(0);

        /// <summary>兼容旧调用：lotto=true 时直接打开「忠义酒馆」十连聚义页。</summary>
        public void ShowShop(bool lotto) => ShowShopTab(lotto ? 2 : 0);

        public void ShowShopTab(int tab)
        {
            Save.RefreshShopDay();
            _shopTab = Mathf.Clamp(tab, 0, 2);
            if (_shop) Destroy(_shop.gameObject);
            _shop = Ui.Fill(_root, Pal.Hex("120D0A").A(0.84f), true, "shop");
            var tl = Ui.Rect(_shop, "hud");
            Ui.Anchor(tl, 0f, 1f);
            BuildHud(tl, out _shopCoins, out _shopStamina, true);

            var body = Ui.Rect(Ui.Fit(_shop, 1740), "body");
            body.sizeDelta = new Vector2(960, 1500);
            body.anchoredPosition = new Vector2(0, -40);
            var bust = Ui.Icon(body, "merchant_bust", 172, new Vector2(-16, 752));
            Bob(bust.transform, 0f);
            var bubble = Ui.Framed(body, new Vector2(246, 84), new Vector2(256, 766), Pal.Paper, Edge, 3f, "bubble");
            _bubble = (RectTransform)bubble.transform.parent;
            _say = Ui.Label(bubble.transform, MerchantLines[UnityEngine.Random.Range(0, MerchantLines.Length)], 30, Pal.Ink, Vector2.zero, new Vector2(236, 78));
            _say.resizeTextForBestFit = true;
            _say.resizeTextMinSize = 22;
            _say.resizeTextMaxSize = 30;

            var panelHolder = Ui.Rect(body, "panelHolder");
            var content = Ui.Rect(body, "content");
            Ui.Title(body, "神秘商人", new Vector2(0, 590));
            Ui.CloseX(body, new Vector2(-445, 600), CloseShop);

            Text tip = Ui.Label(_shop, "", 28, Pal.Paper, new Vector2(0, -640), new Vector2(980, 56));
            tip.fontStyle = FontStyle.Bold;
            tip.resizeTextForBestFit = true;
            tip.resizeTextMinSize = 20;
            tip.resizeTextMaxSize = 28;

            RectTransform panel = null;
            void Rebuild(string line)
            {
                if (panel) Destroy(panel.gameObject);
                Color faceCol = _shopTab == 0 ? ShopFace : _shopTab == 1 ? RelicFace : TavernFace;
                panel = Ui.WoodPanel(panelHolder, new Vector2(940, 1110), new Vector2(0, 45), ShopWood, faceCol);
                for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
                if (line != null) Say(line);
                BuildTabs(content, Rebuild);
                if (_shopTab == 0)
                {
                    BuildOffers(content, Rebuild);
                    BuildBag(content, Rebuild);
                    tip.text = "打完一局换新货 · 镇寨宝物永久拥有、跨零点永不清空";
                }
                else if (_shopTab == 1)
                {
                    BuildRelics(content, Rebuild);
                    tip.text = "镇寨宝物永久生效 · 铜钱升级 Lv.1→10，一场最多上阵 4 件";
                }
                else
                {
                    BuildTavern(content, Rebuild);
                    tip.text = "10 抽硬保底必出红金天罡绝品（8–10 残卷） · 优先定向已入伙好汉";
                }
                Refresh();
            }
            Rebuild(null);
            Tween.Pop(body, 0.3f);
        }

        void CloseShop()
        {
            if (_shop) Destroy(_shop.gameObject);
            _shop = null;
            _shopCoins = _shopStamina = null;
            Refresh();
        }

        void Say(string line)
        {
            if (_say == null) return;
            _say.text = line;
            Tween.Punch(_bubble, 0.2f);
        }

        void BuildTabs(RectTransform content, Action<string> rebuild)
        {
            void Tab(string text, float x, int idx, string greet, bool redDot)
            {
                bool on = _shopTab == idx;
                var face = Ui.Framed(content, new Vector2(246, 72), new Vector2(x, 500), on ? Ui.BtnYellow : Pal.Hex("A8865F"), Edge, 4f, "framedTab");
                Ui.Stroke(Ui.Label(face.transform, text, text.Length >= 4 ? 36 : 40, on ? Edge : Pal.Paper, new Vector2(0, 2), new Vector2(236, 70), TextAnchor.MiddleCenter, Fonts.Brush),
                    on ? Pal.Hex("FFF2B8") : Pal.Hex("5E4532"), 1.5f);
                if (redDot && !on)
                {
                    var dot = Ui.Box(content, new Vector2(28, 28), new Vector2(x + 114, 530), Pal.Hex("E8392B"), Art.Circle, "redDot");
                    dot.type = Image.Type.Simple;
                }
                if (on) return;
                Ui.Tap(face, () => { _shopTab = idx; rebuild(greet); });
            }
            Tab("商店", -270, 0, "客官里边请，宝物买下永不清空", false);
            Tab("镇寨宝物", 0, 1, "宝物越养越强，永久压寨！", Save.AnyRelicUpgradeable);
            Tab("忠义酒馆", 270, 2, "开坛聚义，十连必出天罡绝品！", Save.TavernFreeLeft > 0 || Save.D.tavernTickets > 0);
        }

        /// <summary>今天三件货里最贵的那件，可以看广告白拿。</summary>
        static int FreeOfferId()
        {
            int best = -1, price = -1;
            foreach (var id in Save.D.shopOffer)
                if (ShopItem.All[id].Price > price) { price = ShopItem.All[id].Price; best = id; }
            return best;
        }

        void BuildOffers(RectTransform content, Action<string> rebuild)
        {
            int free = FreeOfferId();
            for (int i = 0; i < Save.D.shopOffer.Count; i++)
            {
                var it = ShopItem.All[Save.D.shopOffer[i]];
                float y = 360 - i * 190;
                var card = Ui.Framed(content, new Vector2(820, 172), new Vector2(0, y), Pal.Hex("F2E7CA"), Pal.Hex("5A4632"), 5f, "offer");
                var t = card.transform;
                Ui.Box(t, new Vector2(148, 148), new Vector2(-322, 0), Edge, Art.Circle, "discEdge").type = Image.Type.Simple;
                Ui.Box(t, new Vector2(138, 138), new Vector2(-322, 0), it.DiscColor, Art.Circle, "disc").type = Image.Type.Simple;
                Ui.Icon(t, it.Icon, 104, new Vector2(-322, 0));
                Ui.Stroke(Ui.Label(t, it.Rarity, 38, it.RarityColor, new Vector2(-350, 62), new Vector2(120, 50), TextAnchor.MiddleCenter, Fonts.Brush), Edge, 2.5f);
                var name = Ui.Label(t, it.Name + (it.Active ? "" : "（永久）"), 36, Pal.Ink, new Vector2(-56, 44), new Vector2(340, 54), TextAnchor.MiddleLeft);
                name.fontStyle = FontStyle.Bold;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 24;
                name.resizeTextMaxSize = 36;
                Ui.Label(t, (it.Active ? "主动:" : "镇寨宝物:") + it.Desc, 26, Pal.Hex("4A3A2C"), new Vector2(-50, -24), new Vector2(340, 90), TextAnchor.UpperLeft)
                    .lineSpacing = 1.05f;

                bool sold = Save.D.shopSold.Contains(it.Id) || Save.D.shopFree.Contains(it.Id);
                if (sold)
                {
                    var gone = Ui.Framed(t, new Vector2(212, 104), new Vector2(276, 0), Pal.Hex("4D4642"), Edge, 5f, "framedSold");
                    Ui.Label(gone.transform, "已售完", 44, Pal.Paper, Vector2.zero, new Vector2(200, 100)).fontStyle = FontStyle.Bold;
                    continue;
                }
                if (it.Id == free)
                {
                    var adBtn = Ui.CartoonBtn(t, "免费\n领取", new Vector2(212, 108), new Vector2(276, 0), Ui.BtnOrange, () =>
                    {
                        if (!CanTake(it)) return;
                        WarnPassiveFull(it, () => AdStub.Show("免费领取" + it.Name, () =>
                        {
                            it.Give();
                            Save.D.shopFree.Add(it.Id);
                            Save.Write();
                            Analytics.ShopBuy(ItemKey(it), "ad", 0);
                            Sfx.Play(Snd.Merge);
                            Toast(BoughtLine(it));
                            rebuild("白送的，客官拿好！");
                        }));
                    }, 40, "ui_video");
                    adBtn.Find("body/text").GetComponent<Text>().lineSpacing = 0.9f;
                    AdStub.Badge(adBtn, new Vector2(80, 58), "免费领取");
                    Shine(adBtn);
                    continue;
                }
                var btn = Ui.Framed(t, new Vector2(212, 104), new Vector2(276, 0), Ui.BtnYellow, Edge, 5f, "framedBuy");
                Ui.Box(btn.transform, new Vector2(196, 14), new Vector2(0, 34), Color.white.A(0.35f), null, "gloss");
                Ui.Icon(btn.transform, "coin", 70, new Vector2(-52, 0));
                var price = Ui.Label(btn.transform, it.Price.ToString(), 46, Edge, new Vector2(34, 0), new Vector2(120, 100));
                price.fontStyle = FontStyle.Bold;
                if (Save.D.coins < it.Price) price.color = Pal.Hex("A33A2A");
                Ui.Tap(btn, () =>
                {
                    if (Save.D.coins < it.Price) { Nope("铜钱不够，打一局再来"); return; }
                    if (!CanTake(it)) return;
                    WarnPassiveFull(it, () =>
                    {
                        if (Save.D.coins < it.Price) return;
                        Save.D.coins -= it.Price;
                        it.Give();
                        Save.D.shopSold.Add(it.Id);
                        Save.Write();
                        Analytics.ShopBuy(ItemKey(it), "coin", it.Price);
                        Sfx.Play(Snd.Merge);
                        Toast(BoughtLine(it));
                        rebuild("客官好眼力！");
                    });
                });
            }
        }

        static bool CanTake(ShopItem it)
        {
            if (!it.Active && it.Owned()) { Nope("这件永久宝物已经拥有了，去「镇寨宝物」升级吧"); return false; }
            if (it.Active && it.Count() == 0 && ActiveKinds() >= ActiveSlots) { Nope("背包里的主动道具最多四种"); return false; }
            if (!it.Active && it.Count() == 0 && Save.PassiveKinds >= Save.MaxPassiveBag) { Nope("背包里的镇寨宝物已满"); return false; }
            return true;
        }

        static string ItemKey(ShopItem it) => it.Icon + ":" + it.Id;

        /// <summary>被动上场已满四个时，买之前先说清楚：买下永久收藏进背包，要带上得换下一个。</summary>
        void WarnPassiveFull(ShopItem it, Action go)
        {
            if (it.Active || Save.PassiveFieldCount < Save.MaxPassiveField) { go(); return; }
            Confirm("镇寨宝物已带满四件", $"「{it.Name}」买下后永久拥有、永不清空。\n要带上场，在「镇寨宝物」换下一件即可", "照样收下", go);
        }

        /// <summary>广告按钮上一道斜光来回扫，提醒「这个免费」。</summary>
        static void Shine(RectTransform btn)
        {
            var star = Ui.Icon(btn, "ui_sparkle", 54, new Vector2(btn.sizeDelta.x * 0.5f - 6, btn.sizeDelta.y * 0.5f - 6), "sparkle");
            Tween.Run(star, 1.2f, k => { if (star) { star.transform.localScale = Vector3.one * (0.6f + Mathf.Sin(k * Mathf.PI) * 0.5f); star.transform.localRotation = Quaternion.Euler(0, 0, k * 90f); } },
                () => { if (star) { Destroy(star.gameObject); Shine(btn); } });
        }

        static int ActiveKinds()
        {
            int n = 0;
            foreach (var it in ShopItem.All) if (it.Active && it.Count() > 0) n++;
            return n;
        }

        // ─────────────────────────── Tab 1：永久镇寨宝物（Lv.1 → Lv.10） ───────────────────────────

        void BuildRelics(RectTransform content, Action<string> rebuild)
        {
            var head = Ui.Framed(content, new Vector2(820, 58), new Vector2(0, 418), Pal.Hex("EFE2C4"), Pal.Hex("B58640"), 3.5f, "relicSummary");
            Ui.Label(head.transform,
                $"已收藏 {Save.OwnedRelicCount}/{MetaGrowth.RelicIds.Length} 件  ·  已上阵 {Save.PassiveFieldCount}/{Save.MaxPassiveField} 件  ·  永久拥有永不清空",
                25, Pal.Ink, Vector2.zero, new Vector2(800, 48)).fontStyle = FontStyle.Bold;

            // 排序：已拥有（已上阵优先、等级高优先）排前面，未解锁排后面
            var ids = new List<int>(MetaGrowth.RelicIds);
            ids.Sort((a, b) =>
            {
                int la = Save.RelicLevel(a), lb = Save.RelicLevel(b);
                bool oa = la > 0, ob = lb > 0;
                if (oa != ob) return oa ? -1 : 1;
                if (oa)
                {
                    bool fa = Save.PassiveFielded(a), fb = Save.PassiveFielded(b);
                    if (fa != fb) return fa ? -1 : 1;
                    if (la != lb) return lb.CompareTo(la);
                }
                return ShopItem.All[b].Price.CompareTo(ShopItem.All[a].Price);
            });

            const float rowPitch = 178f;
            float totalH = ids.Count * rowPitch + 18f;
            var sc = Ui.Scroll(content, new Vector2(846, 818), new Vector2(0, -34), totalH, "relicScroll");
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                var it = ShopItem.All[id];
                int lv = Save.RelicLevel(id);
                bool owned = lv > 0;
                bool fielded = owned && Save.PassiveFielded(id);
                var pos = Ui.Top(sc, 0, 10 + i * rowPitch + 83f);

                Color cardBg = owned ? (fielded ? Pal.Hex("F8EED3") : Pal.Hex("EAE0C8")) : Pal.Hex("C8BFA9");
                Color cardRim = owned ? (fielded ? Pal.Hex("C88A24") : Pal.Hex("6B5642")) : Pal.Hex("6A6054");
                var card = Ui.Framed(sc, new Vector2(818, 166), pos, cardBg, cardRim, owned ? 5f : 3f, "relicCard");
                var t = card.transform;

                Ui.Box(t, new Vector2(118, 118), new Vector2(-334, 0), Edge, Art.Circle, "discEdge").type = Image.Type.Simple;
                Ui.Box(t, new Vector2(108, 108), new Vector2(-334, 0), owned ? it.DiscColor : Pal.Hex("8A8276"), Art.Circle, "disc").type = Image.Type.Simple;
                var ico = Ui.Icon(t, it.Icon, 86, new Vector2(-334, 0));
                if (!owned) ico.color = new Color(0.25f, 0.22f, 0.20f, 0.65f);

                if (fielded)
                {
                    var onTag = Ui.Box(t, new Vector2(68, 30), new Vector2(-334, 54), Pal.Hex("C0392B"), null, "fieldBadge");
                    onTag.pixelsPerUnitMultiplier = 1.6f;
                    Ui.Label(onTag.transform, "上阵中", 20, Pal.Paper, Vector2.zero, new Vector2(68, 28)).fontStyle = FontStyle.Bold;
                }

                string titleStr = owned ? $"{it.Name}  Lv.{lv}/{MetaGrowth.MaxRelicLevel}" : $"{it.Name}（未解锁）";
                var nm = Ui.Label(t, titleStr, 30, owned ? Pal.Ink : Pal.Hex("4D453B"), new Vector2(-34, 46), new Vector2(444, 42), TextAnchor.MiddleLeft);
                nm.fontStyle = FontStyle.Bold;

                string curEff = MetaGrowth.RelicEffectText(id, owned ? lv : 1);
                var effLbl = Ui.Label(t, owned ? "当前：" + curEff : "基础：" + curEff, 23, owned ? Pal.RedDeep : Pal.Hex("5A5044"), new Vector2(-34, 2), new Vector2(444, 36), TextAnchor.MiddleLeft);
                effLbl.fontStyle = FontStyle.Bold;

                string nextStr = !owned
                    ? "在「商店」购买或免费领后永久收藏"
                    : lv >= MetaGrowth.MaxRelicLevel
                        ? "已达镇寨宗师满阶 Lv.10"
                        : "下级 Lv." + (lv + 1) + "：" + MetaGrowth.RelicEffectText(id, lv + 1);
                Ui.Label(t, nextStr, 20, Pal.Hex("5A4A3A"), new Vector2(-34, -40), new Vector2(444, 34), TextAnchor.MiddleLeft);

                if (!owned)
                {
                    Ui.CartoonBtn(t, "去商店", new Vector2(180, 76), new Vector2(298, 0), Ui.BtnBlue, () =>
                    {
                        _shopTab = 0;
                        rebuild("商店里买下或免费领即可永久收藏！");
                    }, 32);
                    continue;
                }

                // 上阵/卸下按钮（右上，高度 >= 56px 满足移动端触控热区标准）
                var toggleFace = Ui.Framed(t, new Vector2(176, 56), new Vector2(296, 44), fielded ? Pal.Hex("3E6B32") : Pal.Hex("5A4636"), Edge, 3f, "toggleBtn");
                Ui.Label(toggleFace.transform, fielded ? "已上阵·点卸" : "点击上阵", 23, Pal.Paper, Vector2.zero, new Vector2(168, 48)).fontStyle = FontStyle.Bold;
                Ui.Tap(toggleFace, () =>
                {
                    if (!Save.TogglePassiveField(id, out var err)) { Nope(err); return; }
                    Sfx.Play(Snd.Tap);
                    rebuild(Save.PassiveFielded(id) ? $"「{it.Name}」已上阵助战！" : $"已暂卸「{it.Name}」");
                });

                // 铜钱快速升级钮（右下，支持连点零卡顿）
                if (lv >= MetaGrowth.MaxRelicLevel)
                {
                    var maxed = Ui.Framed(t, new Vector2(196, 68), new Vector2(296, -32), Pal.Hex("6A5742"), Pal.Hex("C89B42"), 3f, "maxed");
                    Ui.Label(maxed.transform, "已满级", 30, Pal.Hex("FFE7A8"), Vector2.zero, new Vector2(188, 60)).fontStyle = FontStyle.Bold;
                }
                else
                {
                    int cost = Save.RelicUpgradePrice(id);
                    bool afford = Save.D.coins >= cost;
                    var upBtn = Ui.Framed(t, new Vector2(196, 68), new Vector2(296, -32), afford ? Ui.BtnYellow : Pal.Hex("8A7E70"), Edge, 4f, "upgradeBtn");
                    Ui.Icon(upBtn.transform, "coin", 44, new Vector2(-60, 0));
                    var pl = Ui.Label(upBtn.transform, "升 " + cost, 28, afford ? Edge : Pal.Paper.A(0.85f), new Vector2(22, 0), new Vector2(126, 60));
                    pl.fontStyle = FontStyle.Bold;
                    Ui.Tap(upBtn, () =>
                    {
                        if (!Save.UpgradeRelic(id, out var err)) { Nope(err); return; }
                        Sfx.Play(Snd.Merge);
                        Toast($"「{it.Name}」升至 Lv.{Save.RelicLevel(id)}！{MetaGrowth.RelicEffectText(id, Save.RelicLevel(id))}");
                        rebuild($"「{it.Name}」威力大增！");
                    });
                }
            }
        }

        // ─────────────────────────── Tab 2：忠义酒馆十连聚义 ───────────────────────────

        void BuildTavern(RectTransform content, Action<string> rebuild)
        {
            Save.EnsureTavernDay();
            int freeLeft = Save.TavernFreeLeft;
            int adLeft = Save.TavernAdTenLeft;
            int tickets = Save.D.tavernTickets;
            int pityLeft = Save.TavernPityLeft;

            // 1. 顶部温润宣纸酒馆展台（复用统一 Q 版粗描边手绘酒坛 it_wine，彻底告别死黑块与违和3D塑料葫芦）
            var banner = Ui.Framed(content, new Vector2(820, 306), new Vector2(0, 286), Pal.Hex("FBF2DC"), Pal.Hex("B87E34"), 5f, "tavernBanner");
            var bt = banner.transform;
            var discRim = Ui.Box(bt, new Vector2(188, 188), new Vector2(-286, 6), Edge, Art.Circle, "wineDiscEdge");
            discRim.type = Image.Type.Simple;
            var disc = Ui.Box(bt, new Vector2(174, 174), new Vector2(-286, 6), Pal.Hex("F2D59B"), Art.Circle, "wineDisc");
            disc.type = Image.Type.Simple;
            var wineArt = Ui.Icon(bt, "it_wine", 146, new Vector2(-286, 8), "wineArt");
            Bob(wineArt.transform, 0.25f);

            Ui.Label(bt, "梁山忠义酒馆", 48, Pal.RedDeep, new Vector2(96, 98), new Vector2(540, 62), TextAnchor.MiddleLeft, Fonts.Brush);
            var sub1 = Ui.Label(bt, "十连必出红金「天罡绝品」· 8–10 片好汉残卷", 26, Pal.Ink, new Vector2(96, 38), new Vector2(540, 38), TextAnchor.MiddleLeft);
            sub1.fontStyle = FontStyle.Bold;
            sub1.resizeTextForBestFit = true;
            sub1.resizeTextMinSize = 20;
            sub1.resizeTextMaxSize = 26;
            Ui.Label(bt, "60% 优先定向已入伙好汉 · 满 20 残卷可提前拜山入伙", 22, Pal.InkSoft, new Vector2(96, -6), new Vector2(540, 34), TextAnchor.MiddleLeft);

            // 保底进度条（宣纸暖木底槽 + 朱砂红填充）
            const float barW = 520f;
            var pityBar = Ui.Framed(bt, new Vector2(barW, 40), new Vector2(88, -64), Pal.Hex("6B5642"), Edge, 3f, "pityBar");
            float fillRatio = Mathf.Clamp01((MetaGrowth.PityThreshold - pityLeft) / (float)MetaGrowth.PityThreshold);
            if (fillRatio > 0.01f)
            {
                float fillW = Mathf.Max(20f, barW * fillRatio);
                var pf = Ui.Box(pityBar.transform, new Vector2(fillW, 34), new Vector2(-barW * 0.5f + fillW * 0.5f, 0), Pal.Hex("C83726"), null, "pityFill");
                pf.pixelsPerUnitMultiplier = 1f;
            }
            Ui.Stroke(Ui.Label(pityBar.transform, $"距必出红金天罡绝品还差 {pityLeft} 抽", 23, Pal.Paper, Vector2.zero, new Vector2(barW - 12, 36)), Edge, 1.8f).fontStyle = FontStyle.Bold;

            var wallet = Ui.Label(bt, $"十连聚义券：{tickets} 张    ·    累计聚义：{Save.D.totalTavernPulls} 次", 23, Pal.Hex("8A530B"), new Vector2(96, -118), new Vector2(540, 34), TextAnchor.MiddleLeft);
            wallet.fontStyle = FontStyle.Bold;

            // 2. 品质掉率古卷签栏（去廉价红黄紫平涂塑料胶囊，改为宣纸典雅三列细线排版）
            var odds = Ui.Framed(content, new Vector2(820, 102), new Vector2(0, 58), Pal.Hex("F2E6C8"), Pal.Hex("8C6B4E"), 3.5f, "oddsStrip");
            Ui.Box(odds.transform, new Vector2(2, 62), new Vector2(-136, 0), Pal.Hex("8C6B4E").A(0.45f), Art.White, "sep1");
            Ui.Box(odds.transform, new Vector2(2, 62), new Vector2(136, 0), Pal.Hex("8C6B4E").A(0.45f), Art.White, "sep2");
            void OddCell(float x, string badge, Color col, string detail)
            {
                Ui.Label(odds.transform, badge, 26, col, new Vector2(x, 18), new Vector2(246, 36), TextAnchor.MiddleCenter, Fonts.Brush);
                Ui.Label(odds.transform, detail, 21, Pal.InkSoft, new Vector2(x, -22), new Vector2(246, 32)).fontStyle = FontStyle.Bold;
            }
            OddCell(-268, "红金 · 天罡绝品", Pal.Hex("B8291E"), "8–10 残卷 · 10抽必出");
            OddCell(0, "古金 · 天罡珍品", Pal.Hex("8A530B"), "3–5 残卷 · 27%");
            OddCell(268, "墨青 · 地煞良品", Pal.Hex("3D545E"), "2–3 残卷 · 65%");

            void ExecPull(TavernPullMode mode)
            {
                if (!Save.DoTavernPull(mode, out var drops, out var err))
                {
                    Nope(err);
                    return;
                }
                Sfx.Play(drops.Count >= 10 ? Snd.Rain : Snd.Merge);
                // 抽中已配音的核心天罡好汉时自动喝彩（优先红金绝品/天罡）
                HeroId? bestVoice = null;
                int bestTier = -1;
                for (int i = 0; i < drops.Count; i++)
                {
                    if (Sfx.HasHeroVoice(drops[i].Hero) && drops[i].Tier > bestTier)
                    {
                        bestTier = drops[i].Tier;
                        bestVoice = drops[i].Hero;
                    }
                }
                if (bestVoice.HasValue) Sfx.PlayHeroVoice(bestVoice.Value, true);
                Refresh();
                ShowTavernReveal(drops, mode, () => rebuild("好酒配好汉，快去好汉谱升星吧！"));
            }

            _spinNow = () =>
            {
                if (Save.D.tavernTickets > 0) ExecPull(TavernPullMode.TicketTen);
                else if (Save.TavernAdTenLeft > 0) ExecPull(TavernPullMode.AdTen);
                else if (Save.D.coins >= MetaGrowth.TenCoinCost) ExecPull(TavernPullMode.CoinTen);
                else ExecPull(TavernPullMode.FreeSingle);
            };

            // 3. 主推纯 IAA 按钮：看视频免费高爆十连（y = -94，宽 780 高 126）
            string adLabel = adLeft > 0
                ? $"免费十连 · 绝品+5残卷（剩 {adLeft} 次）"
                : "今日视频十连已用完";
            var adBtn = Ui.CartoonBtn(content, adLabel, new Vector2(780, 126), new Vector2(0, -94),
                adLeft > 0 ? Ui.BtnRed : Ui.BtnDark, () =>
                {
                    if (Save.TavernAdTenLeft <= 0) { Nope("今天的视频十连用完了，明天再来"); return; }
                    AdStub.Show("酒馆十连", () => ExecPull(TavernPullMode.AdTen));
                }, adLeft > 0 ? 32 : 30, "ui_video");
            if (adLeft > 0)
            {
                Shine(adBtn);
                Ui.AddSheen(adBtn.Find("body") as RectTransform, 3.6f, 0.34f);
            }

            // 4. 次排两颗对称按钮：左单抽 / 右十连（y = -250，各宽 376 高 118）
            bool hasFree = freeLeft > 0;
            var singleBtn = Ui.CartoonBtn(content,
                hasFree ? "今日免费单抽" : $"铜钱单抽 · {MetaGrowth.SingleCoinCost}",
                new Vector2(376, 118), new Vector2(-202, -250),
                hasFree ? Ui.BtnOrange : Ui.BtnYellow,
                () => ExecPull(hasFree ? TavernPullMode.FreeSingle : TavernPullMode.CoinSingle),
                34, hasFree ? null : "coin", hasFree ? Pal.Paper : Edge);
            if (hasFree)
            {
                var dot = Ui.Box(singleBtn, new Vector2(28, 28), new Vector2(174, 48), Pal.Hex("E8392B"), Art.Circle, "redDot");
                dot.type = Image.Type.Simple;
            }

            bool hasTicket = tickets > 0;
            var tenBtn = Ui.CartoonBtn(content,
                hasTicket ? $"用券十连（{tickets}张）" : $"铜钱十连 · {MetaGrowth.TenCoinCost}",
                new Vector2(376, 118), new Vector2(202, -250),
                hasTicket ? Ui.BtnOrange : Ui.BtnYellow,
                () => ExecPull(hasTicket ? TavernPullMode.TicketTen : TavernPullMode.CoinTen),
                34, hasTicket ? null : "coin", hasTicket ? Pal.Paper : Edge);
            if (hasTicket)
            {
                var dot = Ui.Box(tenBtn, new Vector2(28, 28), new Vector2(174, 48), Pal.Hex("E8392B"), Art.Circle, "redDot");
                dot.type = Image.Type.Simple;
            }

            // 5. 底部直达好汉谱升星引导条（温润宣纸金边条，与整体木漆宣纸风一致）
            var goCodex = Ui.Framed(content, new Vector2(780, 78), new Vector2(0, -378), Pal.Hex("EFE2C4"), Pal.Hex("B58640"), 3.5f, "codexBar");
            var tipTxt = Ui.Label(goCodex.transform, "集齐残卷前往「好汉谱」升星（3★ 绝技提速 · 5★ 宗师爆发）", 23, Pal.Ink, new Vector2(-118, 0), new Vector2(510, 62), TextAnchor.MiddleLeft);
            tipTxt.fontStyle = FontStyle.Bold;
            tipTxt.resizeTextForBestFit = true;
            tipTxt.resizeTextMinSize = 18;
            tipTxt.resizeTextMaxSize = 23;
            Ui.CartoonBtn(goCodex.transform, "去升星", new Vector2(204, 56), new Vector2(268, 0), Ui.BtnBlue, () =>
            {
                CloseShop();
                ShowCodex();
            }, 30);
        }

        /// <summary>忠义酒馆开牌仪式弹窗：单抽大卡展陈 / 十连 2×5 错峰弹卡。</summary>
        void ShowTavernReveal(List<TavernDrop> drops, TavernPullMode lastMode, Action onDone)
        {
            if (drops == null || drops.Count == 0) { onDone?.Invoke(); return; }
            var old = _root.Find("tavernReveal");
            if (old) Destroy(old.gameObject);

            var layer = Ui.Fill(_root, Pal.Hex("120B07").A(0.92f), true, "tavernReveal");
            var page = Ui.Rect(Ui.Fit(layer, 1840), "page");

            var wash = Ui.Box(page, new Vector2(1620, 1380), new Vector2(0, 220), Pal.Hex("F5C662").A(0.28f), Art.SoftDot, "wash");
            wash.type = Image.Type.Simple;
            var core = Ui.Box(page, new Vector2(960, 820), new Vector2(0, 220), Pal.Hex("FFF4D0").A(0.20f), Art.SoftDot, "core");
            core.type = Image.Type.Simple;

            bool isTen = drops.Count >= 10;
            var title = Ui.Title(page, isTen ? "忠义酒馆 · 十连聚义" : "忠义酒馆 · 聚义求卷", new Vector2(0, 760), 86, Pal.GoldBright);
            Tween.Pop(title.transform, 0.35f);

            int totalShards = 0;
            int redGoldCount = 0;
            foreach (var dr in drops)
            {
                totalShards += dr.Shards;
                if (dr.Tier >= 2) redGoldCount++;
            }

            if (isTen)
            {
                const int cols = 5;
                const float cw = 190f, ch = 356f;
                for (int i = 0; i < drops.Count && i < 10; i++)
                {
                    var dr = drops[i];
                    float x = -380f + (i % cols) * cw;
                    float y = i < 5 ? 350f : -36f;
                    BuildRevealCard(page, dr, new Vector2(176, 326), new Vector2(x, y), 0.045f * i, true);
                }
            }
            else
            {
                BuildRevealCard(page, drops[0], new Vector2(460, 620), new Vector2(0, 120), 0.05f, false);
            }

            string sumText = redGoldCount > 0
                ? $"红金大爆！共获残卷 {totalShards} 片（含 {redGoldCount} 份天罡绝品）· 距下次保底还差 {Save.TavernPityLeft} 抽"
                : $"共获好汉残卷 {totalShards} 片 · 距必出红金天罡绝品还差 {Save.TavernPityLeft} 抽";
            var sumBar = Ui.Framed(page, new Vector2(920, 64), new Vector2(0, -340), Pal.Hex("2A1D14"), Pal.Hex("D9A344"), 3f, "revealSummary");
            var sumLbl = Ui.Label(sumBar.transform, sumText, 26, Pal.Hex("FFE7A8"), Vector2.zero, new Vector2(890, 52));
            sumLbl.fontStyle = FontStyle.Bold;
            sumLbl.resizeTextForBestFit = true;
            sumLbl.resizeTextMinSize = 20;
            sumLbl.resizeTextMaxSize = 26;

            void CloseReveal()
            {
                if (layer) Destroy(layer.gameObject);
                onDone?.Invoke();
            }

            Ui.CartoonBtn(page, "收下", new Vector2(260, 108), new Vector2(-310, -490), Ui.BtnDark, CloseReveal, 42);
            Ui.CartoonBtn(page, "去好汉谱升星", new Vector2(310, 108), new Vector2(0, -490), Ui.BtnBlue, () =>
            {
                if (layer) Destroy(layer.gameObject);
                CloseShop();
                ShowCodex();
            }, 36);

            bool canAgain = (lastMode == TavernPullMode.TicketTen && Save.D.tavernTickets > 0)
                || (lastMode == TavernPullMode.CoinTen && Save.D.coins >= MetaGrowth.TenCoinCost)
                || (lastMode == TavernPullMode.CoinSingle && Save.D.coins >= MetaGrowth.SingleCoinCost)
                || (lastMode == TavernPullMode.AdTen && Save.TavernAdTenLeft > 0);
            if (canAgain)
            {
                string againTxt = lastMode == TavernPullMode.AdTen ? "再看视频十连"
                    : lastMode == TavernPullMode.TicketTen ? "再用券十连"
                    : lastMode == TavernPullMode.CoinTen ? "再十连 · 500" : "再单抽 · 60";
                Ui.CartoonBtn(page, againTxt, new Vector2(280, 108), new Vector2(320, -490), Ui.BtnRed, () =>
                {
                    if (lastMode == TavernPullMode.AdTen)
                    {
                        AdStub.Show("酒馆十连", () =>
                        {
                            if (!Save.DoTavernPull(TavernPullMode.AdTen, out var nextDrops, out var err)) { Nope(err); return; }
                            Sfx.Play(Snd.Rain);
                            Refresh();
                            ShowTavernReveal(nextDrops, lastMode, onDone);
                        });
                    }
                    else
                    {
                        if (!Save.DoTavernPull(lastMode, out var nextDrops, out var err)) { Nope(err); return; }
                        Sfx.Play(nextDrops.Count >= 10 ? Snd.Rain : Snd.Merge);
                        Refresh();
                        ShowTavernReveal(nextDrops, lastMode, onDone);
                    }
                }, 30, lastMode == TavernPullMode.AdTen ? "ui_video" : null);
            }
            else
            {
                Ui.CartoonBtn(page, "回酒馆", new Vector2(260, 108), new Vector2(310, -490), Ui.BtnOrange, CloseReveal, 40);
            }
        }

        static void BuildRevealCard(RectTransform parent, TavernDrop dr, Vector2 size, Vector2 pos, float delay, bool compact)
        {
            var d = HeroDef.Get(dr.Hero);
            // 统一水浒雕塑三阶品质卡：青铜地煞良品 / 鎏金天罡珍品 / 朱漆红金天罡绝品 + 旋转金芒与扫光
            Color tagBg = dr.Tier >= 2 ? Pal.Hex("B8291E") : dr.Tier == 1 ? Pal.Hex("8A530B") : Pal.Hex("4D5A62");
            Color bg = dr.Tier >= 2 ? Pal.Hex("FFF0C4") : dr.Tier == 1 ? Pal.Hex("F8EAC8") : Pal.Hex("EFE6D2");
            string tierName = dr.Tier >= 2 ? "天罡绝品" : dr.Tier == 1 ? "天罡珍品" : "地煞良品";

            var face = Ui.PrestigeCard(parent, size, pos, bg, dr.Tier, "dropCard");
            var t = face.transform;

            if (dr.Tier >= 2)
            {
                var raysClip = Ui.Rect(t, "raysClip");
                raysClip.sizeDelta = size - new Vector2(16, 16);
                raysClip.gameObject.AddComponent<RectMask2D>();
                var rays = Ui.Icon(raysClip, "ui_rays", size.x * 1.45f, new Vector2(0, compact ? 28 : 48), "goldRays");
                rays.color = Pal.Hex("FFD866").A(0.42f);
                Ui.Spin(rays.transform, 18f);
                var g = Ui.Box(t, new Vector2(size.x * 0.88f, size.x * 0.88f), new Vector2(0, compact ? 26 : 48), Pal.Hex("F5B82E").A(0.32f), Art.SoftDot, "goldGlow");
                g.type = Image.Type.Simple;
            }

            var tag = Ui.Box(t, new Vector2(size.x - 24, compact ? 28 : 46), new Vector2(0, size.y * 0.5f - (compact ? 25 : 38)), tagBg, null, "tierTag");
            tag.pixelsPerUnitMultiplier = 1.4f;
            Ui.Label(tag.transform, tierName, compact ? 19 : 31, Pal.Paper, Vector2.zero, new Vector2(size.x - 28, compact ? 26 : 42)).fontStyle = FontStyle.Bold;

            JoinPanel.Portrait(t, d.Id, new Vector2(0, compact ? 32 : 56), compact ? new Vector2(158, 162) : new Vector2(352, 336));

            var nm = Ui.Label(t, d.Name, compact ? (d.Name.Length > 2 ? 26 : 32) : 58, Pal.Ink,
                new Vector2(0, compact ? -68 : -144), new Vector2(size.x - 18, compact ? 40 : 72), TextAnchor.MiddleCenter, Fonts.Brush);
            Ui.Stroke(nm, Pal.Hex("FFF6E2"), compact ? 1.2f : 2f);

            var pill = Ui.Box(t, new Vector2(size.x - 28, compact ? 36 : 62), new Vector2(0, compact ? -116 : -222),
                dr.Tier >= 2 ? Pal.Hex("B8291E") : Pal.Hex("3B2A1E"), null, "shardPill");
            pill.pixelsPerUnitMultiplier = 1.4f;
            Ui.Label(pill.transform, $"残卷 ×{dr.Shards}", compact ? 22 : 38, Pal.GoldBright, Vector2.zero, new Vector2(size.x - 32, compact ? 34 : 56)).fontStyle = FontStyle.Bold;

            bool readyUp = Save.CanUpgradeHeroStar(dr.Hero) || Save.CanEarlyRecruit(dr.Hero);
            if (readyUp)
            {
                var up = Ui.Box(t, new Vector2(compact ? 72 : 128, compact ? 26 : 40),
                    new Vector2(size.x * 0.5f - (compact ? 42 : 74), size.y * 0.5f - (compact ? 56 : 86)),
                    Pal.Hex("2E7D32"), null, "upReady");
                up.pixelsPerUnitMultiplier = 1.6f;
                Ui.Label(up.transform, Save.CanEarlyRecruit(dr.Hero) ? "可入伙" : "可升星", compact ? 17 : 25, Pal.Paper, Vector2.zero, new Vector2(compact ? 68 : 122, compact ? 24 : 36)).fontStyle = FontStyle.Bold;
            }

            if (dr.Tier >= 2) Ui.AddSheen(face.rectTransform, 3.0f, 0.36f);
            Tween.Pop(face.transform.parent, 0.28f, delay);
        }

        static string BoughtLine(ShopItem it)
        {
            if (it.Active && !Save.ActiveFielded(it.Id)) return it.Name + "已放进背包，上场已满两个";
            if (!it.Active && !Save.PassiveFielded(it.Id)) return it.Name + "已永久收藏进「镇寨宝物」，上场已满四个";
            return it.Active ? "成功获得" + it.Name : "永久收藏镇寨宝物：" + it.Name;
        }

        /// <summary>我的道具：主动一行（上场两件，背包四种）、被动一行（永久镇寨宝物，显示 Lv.X，上场四件）。</summary>
        void BuildBag(RectTransform content, Action<string> rebuild)
        {
            Ui.Label(content, "我的军资 · 点图标看说明/升级", 30, Pal.Ink, new Vector2(-190, -186), new Vector2(480, 50), TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            var count = Ui.Label(content, $"主动 {Save.D.activeOn.Count}/{Save.MaxActiveField}　宝物 {Save.PassiveFieldCount}/{Save.MaxPassiveField}", 27, Pal.Hex("4A3A2C"),
                new Vector2(250, -186), new Vector2(320, 50), TextAnchor.MiddleRight);
            count.fontStyle = FontStyle.Bold;

            Ui.Framed(content, new Vector2(790, 248), new Vector2(26, -330), Pal.Hex("3A2A20"), Pal.Hex("5A4632"), 5f, "bag");
            var side = Pal.Hex("3A2A20");
            Ui.Label(content, "主\n动", 30, side, new Vector2(-400, -270), new Vector2(44, 90)).fontStyle = FontStyle.Bold;
            Ui.Label(content, "宝\n物", 30, side, new Vector2(-400, -390), new Vector2(44, 90)).fontStyle = FontStyle.Bold;
            for (int row = 0; row < 2; row++)
            {
                var items = new List<ShopItem>();
                foreach (var it in ShopItem.All) if (it.Active == (row == 0) && it.Count() > 0) items.Add(it);
                int slots = Mathf.Max(BagCols, items.Count);
                float step = slots <= BagCols ? 110f : 680f / (slots - 1);
                float start = slots <= BagCols ? -304f : -320f;
                float cellSize = slots <= BagCols ? 102f : Mathf.Min(96f, step - 8f);
                float itemSize = slots <= BagCols ? 96f : cellSize - 4f;
                for (int c = 0; c < slots; c++)
                {
                    var pos = new Vector2(start + c * step, row == 0 ? -270 : -390);
                    Ui.Box(content, new Vector2(cellSize, cellSize), pos, Pal.Hex("53392A"), null, "cell").pixelsPerUnitMultiplier = 1.4f;
                    if (c >= items.Count) continue;
                    var it = items[c];
                    bool fielded = it.Active ? Save.ActiveFielded(it.Id) : Save.PassiveFielded(it.Id);
                    var cell = Ui.Box(content, new Vector2(itemSize, itemSize), pos, fielded ? it.DiscColor : it.DiscColor.A(0.4f), null, "item");
                    cell.pixelsPerUnitMultiplier = 1.4f;
                    var icon = Ui.Icon(cell.transform, it.Icon, itemSize * 0.80f, Vector2.zero);
                    if (!fielded) icon.color = new Color(1f, 1f, 1f, 0.45f);
                    int n = it.Count();
                    if (it.Active && n > 1) Ui.Stroke(Ui.Label(cell.transform, "×" + n, 24, Pal.Paper, new Vector2(20, -28), new Vector2(56, 32)), Edge, 2f);
                    if (fielded)
                    {
                        var tag = Ui.Box(cell.transform, new Vector2(36, 26), new Vector2(-itemSize * 0.28f, itemSize * 0.34f), Pal.Hex("C0392B"), null, "on");
                        tag.pixelsPerUnitMultiplier = 1.4f;
                        Ui.Label(tag.transform, "上", 20, Pal.Paper, Vector2.zero, new Vector2(36, 26));
                    }
                    if (!it.Active)
                    {
                        int lv = Save.RelicLevel(it.Id);
                        var lvBadge = Ui.Box(cell.transform, new Vector2(54, 26), new Vector2(itemSize * 0.16f, -itemSize * 0.34f), Pal.Hex("231710").A(0.88f), null, "lvBadge");
                        lvBadge.pixelsPerUnitMultiplier = 1.5f;
                        Ui.Label(lvBadge.transform, "Lv." + lv, 18, Pal.GoldBright, Vector2.zero, new Vector2(52, 24)).fontStyle = FontStyle.Bold;
                    }
                    Ui.Tap(cell, () => ShowBagItem(it, rebuild));
                    // 仅允许退回当日刚买且未升级的货，避免误点丢失宝物升级铜钱
                    bool canRefund = Save.D.shopSold.Contains(it.Id) && (it.Active || Save.RelicLevel(it.Id) <= 1);
                    if (!canRefund) continue;
                    var minus = Ui.Box(cell.transform, new Vector2(40, 40), new Vector2(itemSize * 0.42f, itemSize * 0.42f), Pal.Hex("D7362B"), Art.Circle, "minus");
                    minus.type = Image.Type.Simple;
                    Ui.Box(minus.transform, new Vector2(20, 6), Vector2.zero, Color.white, Art.White, "bar").type = Image.Type.Simple;
                    Ui.Tap(minus, () =>
                    {
                        it.Take();
                        Save.D.shopSold.Remove(it.Id);
                        Save.D.coins += it.Price;
                        Save.Write();
                        Analytics.ShopBuy(ItemKey(it), "refund", -it.Price);
                        Toast($"已退回{it.Name}，铜钱 +{it.Price}");
                        rebuild("下回再来哟");
                    });
                }
                if (row == 0 && items.Count < slots)
                    NailEmptyActiveSlots(content, start + items.Count * step, start + (slots - 1) * step, cellSize);
            }
        }

        /// <summary>主动行右边没有货的空格才钉木板。有道具的格子不盖，避免挡住图标点不到。</summary>
        void NailEmptyActiveSlots(RectTransform content, float firstCenter, float lastCenter, float cellSize)
        {
            const float gap = 6f;
            float left = firstCenter - cellSize * 0.5f + gap;
            float right = lastCenter + cellSize * 0.5f - gap;
            if (right - left < 40f) return;
            float width = right - left;
            var plank = Ui.Icon(content, "ui_plank", width, new Vector2((left + right) * 0.5f, -270f), "plank");
            plank.rectTransform.sizeDelta = new Vector2(width, Mathf.Min(110f, cellSize + 8f));
            plank.preserveAspect = false;
            if (width > cellSize * 1.6f) plank.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.5f);
            Ui.Tap(plank, () => Toast("点道具图标看功能。主动一场带两个，永久宝物一场带四个"));
        }

        /// <summary>背包图标先打开说明，带不带与升级都在说明里直观操作。</summary>
        void ShowBagItem(ShopItem it, Action<string> rebuild)
        {
            bool fielded = it.Active ? Save.ActiveFielded(it.Id) : Save.PassiveFielded(it.Id);
            int lv = it.Active ? 0 : Save.RelicLevel(it.Id);
            var layer = Ui.Fill(_root, new Color(0, 0, 0, 0.72f), true, "itemRead");
            const float cardW = 860f, cardH = 860f;
            var card = Ui.WoodPanel(layer, new Vector2(cardW, cardH), Vector2.zero);
            Ui.CloseX(card, new Vector2(cardW * 0.5f - 118f, cardH * 0.5f - 112f), () => { if (layer) Destroy(layer.gameObject); }, 92f);

            const float iconX = -262f, iconY = 188f;
            Ui.Box(card, new Vector2(144, 144), new Vector2(iconX, iconY), Edge, Art.Circle, "discEdge").type = Image.Type.Simple;
            Ui.Box(card, new Vector2(130, 130), new Vector2(iconX, iconY), it.DiscColor, Art.Circle, "disc").type = Image.Type.Simple;
            Ui.Icon(card, it.Icon, 104, new Vector2(iconX, iconY));

            const float nameL = -150f;
            string headTitle = it.Active ? it.Name : $"{it.Name} Lv.{lv}";
            var name = Ui.Label(card, headTitle, 44, Pal.Ink, new Vector2(nameL + 170f, iconY + 34f), new Vector2(360, 60), TextAnchor.MiddleLeft, Fonts.Brush);
            name.fontStyle = FontStyle.Bold;
            int n = it.Count();
            Ui.Tag(card, it.Rarity, it.RarityColor, new Vector2(nameL + 62f, iconY - 32f), 124, 28);
            string kind = it.Active ? ("主动道具" + (n > 1 ? "  ×" + n : "")) : "永久镇寨宝物";
            Ui.Label(card, kind, 28, Pal.Hex("4A3A2C"), new Vector2(nameL + 245f, iconY - 32f), new Vector2(230, 44), TextAnchor.MiddleLeft);

            var head = Ui.Label(card, "功能说明", 30, Pal.Hex("8A5649"), new Vector2(-270f, 72f), new Vector2(160, 40), TextAnchor.MiddleLeft);
            head.fontStyle = FontStyle.Bold;
            Ui.Framed(card, new Vector2(700, 140), new Vector2(0, -26), Pal.Hex("F2E7CA"), Pal.Hex("5A4632"), 4f, "descPaper");
            string descStr = it.Active
                ? it.Desc
                : $"当前 Lv.{lv}：{MetaGrowth.RelicEffectText(it.Id, lv)}" +
                  (lv < MetaGrowth.MaxRelicLevel ? $"\n下级 Lv.{lv + 1}：{MetaGrowth.RelicEffectText(it.Id, lv + 1)}" : "\n已达满阶 Lv.10");
            var desc = Ui.Label(card, descStr, it.Active ? 36 : 30, Pal.Ink, new Vector2(0, -26), new Vector2(640, 118), TextAnchor.MiddleCenter);
            desc.lineSpacing = 1.15f;

            string state = fielded ? "这场已带上，进战斗就能用" : "这场还没带上，带上之后才生效";
            Ui.Label(card, state, 30, fielded ? Pal.Hex("3E6B32") : Pal.Hex("8A5649"), new Vector2(0, -154), new Vector2(700, 44));
            if (!it.Active)
                Ui.Label(card, "镇寨宝物永久拥有、跨零点永不清空，可在「镇寨宝物」页持续升级", 25, Pal.Hex("6B5A48"), new Vector2(0, -204), new Vector2(720, 40));

            if (!it.Active && lv < MetaGrowth.MaxRelicLevel)
            {
                int cost = Save.RelicUpgradePrice(it.Id);
                Ui.CartoonBtn(card, fielded ? "这场不带" : "这场带上", new Vector2(280, 96), new Vector2(-175, -300),
                    fielded ? Ui.BtnDark : Ui.BtnRed, () =>
                    {
                        if (!Save.TogglePassiveField(it.Id, out var err)) { Nope(err); return; }
                        if (layer) Destroy(layer.gameObject);
                        rebuild(fielded ? it.Name + "这场不带" : it.Name + "这场带上");
                    }, 38);
                Ui.CartoonBtn(card, $"升级 · {cost}", new Vector2(310, 96), new Vector2(175, -300),
                    Save.D.coins >= cost ? Ui.BtnYellow : Ui.BtnDark, () =>
                    {
                        if (!Save.UpgradeRelic(it.Id, out var err)) { Nope(err); return; }
                        Sfx.Play(Snd.Merge);
                        Toast($"「{it.Name}」升至 Lv.{Save.RelicLevel(it.Id)}！");
                        if (layer) Destroy(layer.gameObject);
                        rebuild($"「{it.Name}」已升至 Lv.{Save.RelicLevel(it.Id)}！");
                    }, 36, "coin", Save.D.coins >= cost ? Edge : Pal.Paper);
            }
            else
            {
                Ui.CartoonBtn(card, fielded ? "这场不带" : "这场带上", new Vector2(340, 96), new Vector2(0, -300),
                    fielded ? Ui.BtnDark : Ui.BtnRed, () =>
                    {
                        string err;
                        bool ok = it.Active ? Save.ToggleActiveField(it.Id, out err) : Save.TogglePassiveField(it.Id, out err);
                        if (!ok) { Nope(err); return; }
                        if (layer) Destroy(layer.gameObject);
                        rebuild(fielded ? it.Name + "这场不带" : it.Name + "这场带上");
                    }, 44);
            }
            Tween.Pop(card, 0.25f);
        }
    }
}
