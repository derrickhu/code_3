using System;
using System.Collections.Generic;
using System.Reflection;
using Rescue.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rescue
{
    public static class Ui
    {
        public const float DesignW = 1080f;
        public const float DesignH = 1920f;

        public static Canvas Canvas { get; private set; }
        public static RectTransform Root { get; private set; }

        static RectTransform _canvasRt;
        static CanvasScaler _scaler;
        static readonly List<RectTransform> _bleeds = new List<RectTransform>();
        static int _safeKey = int.MinValue;
        static float _safeL, _safeB, _safeR, _safeT;
        static float _barT, _menuT, _menuB, _menuL;
#if STUDIO_TEST_HARNESS
        static float _auditSafeTopPx, _auditSafeBottomPx;
        public static void SetAuditSafeInsets(float topPx, float bottomPx)
        {
            _auditSafeTopPx = Mathf.Max(0f, topPx);
            _auditSafeBottomPx = Mathf.Max(0f, bottomPx);
            _safeKey = int.MinValue;
            FitPhone();
        }
#endif

        /// <summary>当前屏幕比 9:16 更高（真机）。宽窗口仍按手机框留桌面边。</summary>
        public static bool TallScreen =>
            Screen.height / Mathf.Max(1f, Screen.width) > DesignH / DesignW + 0.02f;

        public static void Init(Transform host)
        {
            var go = new GameObject("UiCanvas");
            go.transform.SetParent(host, false);
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 100;
            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(DesignW, DesignH);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            _canvasRt = (RectTransform)go.transform;

            var phone = Rect(_canvasRt, "Phone");
            phone.anchorMin = phone.anchorMax = new Vector2(0.5f, 0.5f);
            phone.pivot = new Vector2(0.5f, 0.5f);
            phone.sizeDelta = new Vector2(DesignW, DesignH);
            Root = phone;
            FitPhone();

            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(host, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        /// <summary>
        /// 宽窗口：1080×1920 缩进正中，多出来的是桌面底。
        /// 更高的手机：宽度锁在 1080，高度跟着屏幕长，铺满；刘海和胶囊那一圈让出来。
        /// </summary>
        public static void FitPhone()
        {
            if (_canvasRt == null || Root == null || _scaler == null) return;
            bool tall = TallScreen;
            float match = tall ? 0f : 0.5f;
            if (!Mathf.Approximately(_scaler.matchWidthOrHeight, match))
            {
                _scaler.matchWidthOrHeight = match;
                typeof(CanvasScaler).GetMethod("Handle", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.Invoke(_scaler, null);
                Canvas.ForceUpdateCanvases();
            }
            var size = _canvasRt.rect.size;
            if (size.x < 1f || size.y < 1f)
            {
                Canvas.ForceUpdateCanvases();
                size = _canvasRt.rect.size;
                if (size.x < 1f || size.y < 1f) return;
            }

            if (!tall)
            {
                var mid = new Vector2(0.5f, 0.5f);
                if (Root.anchorMin != mid || Root.anchorMax != mid || Root.sizeDelta != new Vector2(DesignW, DesignH))
                {
                    Root.anchorMin = Root.anchorMax = mid;
                    Root.pivot = mid;
                    Root.sizeDelta = new Vector2(DesignW, DesignH);
                    Root.anchoredPosition = Vector2.zero;
                }
                float scale = Mathf.Min(size.x / DesignW, size.y / DesignH);
                if (Mathf.Abs(Root.localScale.x - scale) > 0.0001f)
                    Root.localScale = new Vector3(scale, scale, 1f);
                RefreshBleeds();
                return;
            }

            SafePixels(out float left, out float bottom, out float right, out float top);
            float l = left * size.x / Mathf.Max(1f, Screen.width);
            float b = bottom * size.y / Mathf.Max(1f, Screen.height);
            float r = right * size.x / Mathf.Max(1f, Screen.width);
            float t = top * size.y / Mathf.Max(1f, Screen.height);
            // 安全区太夸张就别吃掉画面
            l = Mathf.Clamp(l, 0f, size.x * 0.2f);
            r = Mathf.Clamp(r, 0f, size.x * 0.2f);
            t = Mathf.Clamp(t, 0f, size.y * 0.2f);
            b = Mathf.Clamp(b, 0f, size.y * 0.2f);

            var insetMin = new Vector2(l, b);
            var insetMax = new Vector2(-r, -t);
            if (Root.anchorMin != Vector2.zero || Root.anchorMax != Vector2.one
                || Root.localScale != Vector3.one
                || (Root.offsetMin - insetMin).sqrMagnitude > 0.01f
                || (Root.offsetMax - insetMax).sqrMagnitude > 0.01f)
            {
                Root.anchorMin = Vector2.zero;
                Root.anchorMax = Vector2.one;
                Root.pivot = new Vector2(0.5f, 0.5f);
                Root.localScale = Vector3.one;
                Root.anchoredPosition = Vector2.zero;
                Root.offsetMin = insetMin;
                Root.offsetMax = insetMax;
            }
            RefreshBleeds();
        }

        /// <summary>背景拉出安全区，铺到屏幕物理边缘。布局仍停在安全区内。</summary>
        public static void PinBleed(RectTransform rt)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            if (!_bleeds.Contains(rt)) _bleeds.Add(rt);
            ApplyBleed(rt);
        }

        static void RefreshBleeds()
        {
            for (int i = _bleeds.Count - 1; i >= 0; i--)
            {
                if (_bleeds[i] == null) { _bleeds.RemoveAt(i); continue; }
                ApplyBleed(_bleeds[i]);
            }
        }

        static void ApplyBleed(RectTransform rt)
        {
            if (Root == null) return;
            // Root 用拉伸锚点时，offset 就是安全区留白；背景按同样的量探出去。
            Vector2 min, max;
            if (Root.anchorMin == Vector2.zero && Root.anchorMax == Vector2.one)
            {
                min = new Vector2(-Root.offsetMin.x, -Root.offsetMin.y);
                max = new Vector2(-Root.offsetMax.x, -Root.offsetMax.y);
            }
            else
            {
                min = Vector2.zero;
                max = Vector2.zero;
            }
            if (rt.anchorMin != Vector2.zero || rt.anchorMax != Vector2.one
                || (rt.offsetMin - min).sqrMagnitude > 0.01f
                || (rt.offsetMax - max).sqrMagnitude > 0.01f)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = min;
                rt.offsetMax = max;
            }
        }

        static void SafePixels(out float left, out float bottom, out float right, out float top)
        {
            int key = Screen.width * 73856093 ^ Screen.height * 19349663;
            if (key != _safeKey)
            {
                _safeKey = key;
                _menuT = _menuB = 0f;
                _menuL = Screen.width;
                if (!WxSafe(out _safeL, out _safeB, out _safeR, out _safeT))
                {
                    var sa = Screen.safeArea;
                    _safeL = sa.x;
                    _safeB = sa.y;
                    _safeR = Mathf.Max(0f, Screen.width - sa.xMax);
                    _safeT = Mathf.Max(0f, Screen.height - sa.yMax);
#if STUDIO_TEST_HARNESS
                    if (_auditSafeTopPx > _safeT) _safeT = _auditSafeTopPx;
                    if (_auditSafeBottomPx > _safeB) _safeB = _auditSafeBottomPx;
#endif
                    _barT = _safeT;
                }
            }
            left = _safeL;
            bottom = _safeB;
            right = _safeR;
            top = _safeT;
        }

        /// <summary>
        /// 战场相机用的屏幕留白（Screen 像素）：bar 是顶部状态栏高度，menuTop/menuBottom/menuLeft 是微信胶囊（没有时 menuBottom 为 0），
        /// 这几个都从屏幕顶边、左边量；bottom 从底边量。
        /// </summary>
        public static void ScreenInsets(out float bar, out float menuTop, out float menuBottom, out float menuLeft, out float bottom)
        {
            SafePixels(out _, out bottom, out _, out _);
            bar = Mathf.Clamp(_barT, 0f, Screen.height * 0.15f);
            menuTop = _menuT;
            menuBottom = _menuB;
            menuLeft = _menuL;
        }

        /// <summary>微信安全区和右上角胶囊，单位换成和 Screen 一致的像素。桌面端没有这个接口。</summary>
        static bool WxSafe(out float left, out float bottom, out float right, out float top)
        {
            left = bottom = right = top = 0f;
            var wx = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX");
            if (wx == null) return false;
            var get = wx.GetMethod("GetWindowInfo", BindingFlags.Public | BindingFlags.Static);
            if (get == null) return false;
            object info;
            try { info = get.Invoke(null, null); }
            catch (Exception) { return false; }
            if (info == null) return false;
            float wxW = Num(info, "screenWidth");
            float wxH = Num(info, "screenHeight");
            if (wxW < 1f) wxW = Num(info, "windowWidth");
            if (wxH < 1f) wxH = Num(info, "windowHeight");
            if (wxW < 1f || wxH < 1f) return false;
            object area = Member(info, "safeArea");
            if (area == null) return false;
            float sx = Screen.width / wxW;
            float sy = Screen.height / wxH;
            float aTop = Num(area, "top");
            float aBottom = Num(area, "bottom");
            float aLeft = Num(area, "left");
            float aRight = Num(area, "right");
            left = aLeft * sx;
            right = Mathf.Max(0f, wxW - aRight) * sx;
            top = aTop * sy;
            bottom = Mathf.Max(0f, wxH - aBottom) * sy;
            _barT = top;

            var menu = wx.GetMethod("GetMenuButtonBoundingClientRect", BindingFlags.Public | BindingFlags.Static);
            if (menu != null)
            {
                try
                {
                    object rect = menu.Invoke(null, null);
                    float menuBottom = Num(rect, "bottom");
                    if (menuBottom > 0f)
                    {
                        top = Mathf.Max(top, (menuBottom + 6f) * sy);
                        _menuT = Num(rect, "top") * sy;
                        _menuB = menuBottom * sy;
                        _menuL = Num(rect, "left") * sx;
                    }
                }
                catch (Exception) { }
            }
            return top > 0.5f || bottom > 0.5f || left > 0.5f || right > 0.5f;
        }

        static object Member(object o, string name)
        {
            if (o == null) return null;
            var f = o.GetType().GetField(name);
            if (f != null) return f.GetValue(o);
            var p = o.GetType().GetProperty(name);
            return p != null ? p.GetValue(o) : null;
        }

        static float Num(object o, string name)
        {
            object v = Member(o, name);
            if (v == null) return 0f;
            try { return Convert.ToSingle(v); }
            catch (Exception) { return 0f; }
        }

        /// <summary>宽窗口左右留桌面边。更高的手机铺满，不再上下留黑。</summary>
        public static Rect CameraViewport()
        {
            float window = Screen.width / Mathf.Max(1f, Screen.height);
            float target = DesignW / DesignH;
            if (window > target)
            {
                float w = target / window;
                return new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            return new Rect(0f, 0f, 1f, 1f);
        }

        public static bool PointerOverUi()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = Input.mousePosition };
            var hits = new List<RaycastResult>();
            es.RaycastAll(data, hits);
            return hits.Count > 0;
        }

        public static RectTransform Rect(Transform parent, string name = "rect")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Fill(Transform parent, Color c, bool block = true, string name = "fill")
        {
            var rt = Rect(parent, name);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            // 全屏层用独立 modalScrim 拉出安全区负责视觉底色与全面屏通顶压暗；
            // 同时父节点 rt 保留透明 Image，确保所有历史调用方 GetComponent<Image>() 永不为空。
            if (CoversPhone(parent))
            {
                var scrim = Rect(rt, "modalScrim");
                scrim.SetAsFirstSibling();
                PinBleed(scrim);
                var s = scrim.gameObject.AddComponent<Image>();
                s.color = c;
                s.raycastTarget = block;
                var hostImg = rt.gameObject.AddComponent<Image>();
                hostImg.color = Color.clear;
                hostImg.raycastTarget = block;
                return rt;
            }
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = block;
            return rt;
        }

        /// <summary>获取 Ui.Fill 返回层的真实可视化底图（全面屏通顶层优先取 modalScrim）。</summary>
        public static Image FillImage(RectTransform layer)
        {
            if (layer == null) return null;
            var scrim = layer.Find("modalScrim");
            if (scrim != null)
            {
                var si = scrim.GetComponent<Image>();
                if (si != null) return si;
            }
            return layer.GetComponent<Image>();
        }

        static bool CoversPhone(Transform parent)
        {
            if (parent == Root) return true;
            var rt = parent as RectTransform;
            if (rt == null || rt.parent == null) return false;
            if (rt.anchorMin != Vector2.zero || rt.anchorMax != Vector2.one) return false;
            if (rt.offsetMin.sqrMagnitude > 0.25f || rt.offsetMax.sqrMagnitude > 0.25f) return false;
            return CoversPhone(rt.parent);
        }

        public static Image Box(Transform parent, Vector2 size, Vector2 pos, Color c, Sprite sprite = null, string name = "box")
        {
            var rt = Rect(parent, name);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite ?? Art.Rounded;
            img.type = img.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 0.35f;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string s, int size, Color c, Vector2 pos, Vector2 box,
            TextAnchor align = TextAnchor.MiddleCenter, Font font = null, string name = "label")
        {
            var rt = Rect(parent, name);
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font ?? Fonts.Kai;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.text = s;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.1f;
            return t;
        }

        // ── 界面皮：黑漆、金边、宣纸，和启动页同一套（tools/build_ui_skin.py & build_card_skins.py）──
        public static Sprite SkinPanel => Art.Skin("skin_panel", 68);
        public static Sprite SkinPaper => Art.Skin("skin_paper", 40);
        public static Sprite SkinCardPaper => Art.Skin("skin_card_paper", 34);
        public static Sprite SkinCardBronze => Art.Skin("skin_card_bronze", 34);
        public static Sprite SkinCardGold => Art.Skin("skin_card_gold", 34);
        public static Sprite SkinCardCrimson => Art.Skin("skin_card_crimson", 34);
        public static Sprite SkinBtn => Art.Skin("skin_btn", 44);
        public static Sprite SkinRim => Art.Skin("skin_btn_rim", 44);
        public static Sprite SkinSlot => Art.Skin("skin_slot", 46);
        public static Sprite SkinDisc => Art.Img("skin_disc");
        public static Sprite SkinTitle => Art.SkinH("skin_title", 110);

        public static readonly Color GoldText = Pal.Hex("F6D98E");
        public static readonly Color GoldLine = Pal.Hex("C9A060");
        public static readonly Color Lacquer = Pal.Hex("21160F");

        /// <summary>九宫格皮。贴图按两倍界面尺寸画，scale 越大边越细。</summary>
        public static Image Skin(Transform parent, Sprite sprite, Vector2 size, Vector2 pos, Color c, string name = "skin", float scale = 2f)
        {
            var img = Box(parent, size, pos, c, sprite, name);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = scale;
            return img;
        }

        /// <summary>按钮底：染色的漆面 + 不染色的金边。返回漆面。</summary>
        static Image BtnFace(Transform parent, Vector2 size, Color face, float scale = 2f)
        {
            float s = Mathf.Max(scale, 88f / Mathf.Max(1f, Mathf.Min(size.x, size.y)) * 2f);
            var img = Skin(parent, SkinBtn, size, Vector2.zero, face, "face", s);
            Skin(img.transform, SkinRim, size, Vector2.zero, Color.white, "rim", s).rectTransform.anchoredPosition = Vector2.zero;
            return img;
        }

        /// <summary>金边黑漆圆章（主界面入口、箭头按钮）。</summary>
        public static Image Medal(Transform parent, float size, Vector2 pos, string name = "medal")
        {
            var img = Box(parent, Vector2.one * size, pos, Color.white, SkinDisc, name);
            img.type = Image.Type.Simple;
            return img;
        }

        /// <summary>两颗金菱夹一道金线，作标题、分隔用。</summary>
        public static void GoldRule(Transform parent, Vector2 pos, float width, float gap = 0f)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = gap * 0.5f;
                float len = (width - gap) * 0.5f - 14f;
                if (len <= 0) continue;
                Box(parent, new Vector2(len, 3), pos + new Vector2(side * (inner + len * 0.5f), 0), GoldLine.A(0.85f), Art.White, "rule");
                var d = Box(parent, new Vector2(14, 14), pos + new Vector2(side * (inner + len + 8f), 0), GoldText, Art.White, "ruleDot");
                d.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
        }

        public static Button Btn(Transform parent, string text, Vector2 size, Vector2 pos, Color bg, Action onClick,
            int fontSize = 48, Color? fg = null, Font font = null)
        {
            var holder = Rect(parent, "btn_" + text);
            holder.sizeDelta = size;
            holder.anchoredPosition = pos;
            Box(holder, size, new Vector2(0, -8), Pal.Shadow, Art.Rounded, "shadow");
            var img = BtnFace(holder, size, bg);
            Label(img.transform, text, fontSize, fg ?? Pal.Paper, Vector2.zero, size, TextAnchor.MiddleCenter, font, "text");
            Tap(img, onClick, img.rectTransform, 7f);
            return img.GetComponent<Button>();
        }

        public static void SetText(Button b, string s) => b.transform.Find("text").GetComponent<Text>().text = s;

        /// <summary>立体宣纸描边块：柔和底影 + 深色描边 + 45°顶光纤维宣纸面。返回面色那层。</summary>
        public static Image Framed(Transform parent, Vector2 size, Vector2 pos, Color face, Color edge, float thick = 6f, string name = "framed")
        {
            var holder = Rect(parent, name);
            holder.sizeDelta = size;
            holder.anchoredPosition = pos;
            float s = Mathf.Max(2f, 80f / Mathf.Max(1f, Mathf.Min(size.x, size.y)) * 2f);
            if (size.y >= 54f)
            {
                var sh = Box(holder, size + Vector2.one * (thick * 2f), new Vector2(0, -4f), Pal.Shadow.A(0.32f), Art.Rounded, "shadow");
                sh.pixelsPerUnitMultiplier = 25f / (18f / s + thick);
            }
            // 描边圆角 = 纸面圆角 + 描边厚：Rounded 的圆角在 multiplier 1 时是 25 单位，纸面是 18/s。
            Skin(holder, Art.Rounded, size + Vector2.one * thick * 2f, Vector2.zero, edge, "edge", 25f / (18f / s + thick));
            return Skin(holder, SkinCardPaper, size, Vector2.zero, face, "face", s);
        }

        /// <summary>
        /// 三阶雕塑金漆品质卡（地煞青铜 / 天罡鎏金 / 绝品或满星朱漆红金）：
        /// 底部 AO 软阴影 + 45° 顶光立体宣纸面 + 雕塑金属九宫格边框（同源大漆金边主美体系）。
        /// 返回面色 Image（可直接挂内容与 Ui.Tap）。
        /// </summary>
        public static Image PrestigeCard(Transform parent, Vector2 size, Vector2 pos, Color bg, int tier, string name = "card")
        {
            var holder = Rect(parent, name);
            holder.sizeDelta = size;
            holder.anchoredPosition = pos;
            if (tier >= 2)
            {
                var aura = Box(holder, size + new Vector2(28f, 28f), new Vector2(0, -2f), Pal.Hex("F6B838").A(0.28f), Art.SoftDot, "aura");
                aura.type = Image.Type.Simple;
            }
            var sh = Box(holder, size + new Vector2(8f, 8f), new Vector2(0, -6f), Pal.Shadow.A(0.46f), Art.Rounded, "shadow");
            sh.pixelsPerUnitMultiplier = 1.3f;

            float scale = Mathf.Clamp(2.2f * (220f / Mathf.Max(120f, Mathf.Min(size.x, size.y))), 1.8f, 2.8f);
            var face = Skin(holder, SkinCardPaper, size, Vector2.zero, bg, "face", scale);
            var borderSprite = tier >= 2 ? SkinCardCrimson : tier == 1 ? SkinCardGold : SkinCardBronze;
            var frame = Skin(face.transform, borderSprite, size, Vector2.zero, Color.white, "frame", scale);
            frame.raycastTarget = false;
            return face;
        }

        /// <summary>为按钮或红金绝品卡添加定时斜向流光扫光（零 Shader 风险，纯 uGUI RectMask2D）。</summary>
        public static void AddSheen(RectTransform host, float interval = 4.2f, float alpha = 0.30f)
        {
            if (host == null) return;
            var clip = Rect(host, "sheenClip");
            clip.anchorMin = Vector2.zero;
            clip.anchorMax = Vector2.one;
            clip.offsetMin = new Vector2(8f, 8f);
            clip.offsetMax = new Vector2(-8f, -8f);
            clip.gameObject.AddComponent<RectMask2D>();
            var w = Mathf.Max(60f, host.sizeDelta.y * 0.62f);
            var h = Mathf.Max(160f, host.sizeDelta.y * 2.2f);
            var band = Box(clip, new Vector2(w, h), new Vector2(-host.sizeDelta.x, 0f), Pal.Hex("FFF3C4").A(alpha), Art.SoftDot, "sheen");
            band.type = Image.Type.Simple;
            band.rectTransform.localRotation = Quaternion.Euler(0, 0, -22f);
            var fx = clip.gameObject.AddComponent<UiSheenFx>();
            fx.Setup(band.rectTransform, host.sizeDelta.x, interval);
        }

        public static Text Stroke(Text t, Color c, float d = 3f)
        {
            var a = t.gameObject.AddComponent<Outline>();
            a.effectColor = c;
            a.effectDistance = new Vector2(d, -d);
            var b = t.gameObject.AddComponent<Outline>();
            b.effectColor = c;
            b.effectDistance = new Vector2(-d, d);
            return t;
        }

        public static Image Icon(Transform parent, string img, float size, Vector2 pos, string name = "icon")
        {
            var i = Box(parent, Vector2.one * size, pos, Color.white, Art.Img(img), name);
            i.type = Image.Type.Simple;
            i.preserveAspect = true;
            return i;
        }

        /// <summary>给任意一块加点击。按下就下沉变暗，松手弹回。move 是跟着动的那一层，热区自己不动，手指才不会因为按钮挪走而丢失。</summary>
        public static void Tap(Graphic g, Action onClick, Transform move = null, float sink = 0f)
        {
            if (g == null) return;
            g.raycastTarget = true;
            var b = g.gameObject.GetComponent<Button>() ?? g.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            var t = move != null ? move : g.transform;
            var fx = g.gameObject.GetComponent<PressFx>() ?? g.gameObject.AddComponent<PressFx>();
            fx.Setup(t, sink);
            b.onClick.AddListener(() =>
            {
                Sfx.Play(Snd.Tap);
                onClick?.Invoke();
            });
        }

        public static void Anchor(RectTransform rt, float x, float y)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(x, y);
        }

        public static readonly Color Edge = Pal.Hex("2E2119");
        public static readonly Color BtnRed = Pal.Hex("C9402E");
        public static readonly Color BtnDark = Pal.Hex("3A2C22");
        public static readonly Color BtnYellow = Pal.Hex("E8B84A");
        public static readonly Color BtnOrange = Pal.Hex("D9822B");
        public static readonly Color BtnBlue = Pal.Hex("3F6E9E");
        public static readonly Color BtnGreen = Pal.Hex("4E8A3E");

        /// <summary>漆面金边按钮：底影、染色漆面、金边，可在文字左边放图标（广告按钮放视频图标）。</summary>
        public static RectTransform CartoonBtn(Transform parent, string text, Vector2 size, Vector2 pos, Color face, Action onClick,
            int fontSize = 52, string icon = null, Color? fg = null, Font font = null)
        {
            var holder = Rect(parent, "framedBtn");
            holder.sizeDelta = size;
            holder.anchoredPosition = pos;
            Box(holder, size + new Vector2(8, 8), new Vector2(0, -9), Pal.Shadow.A(0.55f), null, "shadow");
            var body = Rect(holder, "body");
            body.sizeDelta = size;
            BtnFace(body, size + new Vector2(8, 8), face);
            float iconW = icon != null ? size.y * 0.62f : 0f;
            var label = Label(body, text, fontSize, fg ?? Pal.Paper, new Vector2(iconW * 0.55f, 2), new Vector2(size.x - iconW - 20, size.y),
                TextAnchor.MiddleCenter, font ?? Fonts.Brush, "text");
            var ink = fg ?? Pal.Paper;
            if (ink.grayscale < 0.45f) Stroke(label, Color.Lerp(face, Color.white, 0.55f).A(0.9f), 1.5f);
            else Stroke(label, Color.Lerp(face, Color.black, 0.72f), 2.5f);
            if (icon != null)
            {
                float textW = Mathf.Min(size.x - iconW - 20, label.preferredWidth);
                Icon(body, icon, iconW, new Vector2(iconW * 0.55f - textW * 0.5f - iconW * 0.62f, 2), "btnIcon");
            }
            var hit = Box(holder, size, Vector2.zero, new Color(0, 0, 0, 0), null, "hit");
            Tap(hit, onClick, body, Mathf.Clamp(size.y * 0.07f, 6f, 11f));
            return holder;
        }

        public static void SetBtnText(RectTransform btn, string s) => btn.Find("body/text").GetComponent<Text>().text = s;

        public static void SetBtnFace(RectTransform btn, Color c)
        {
            btn.Find("body/face").GetComponent<Image>().color = c;
        }

        /// <summary>竖向内容高 needH，屏幕矮（平板、横向留白多的机型）放不下时整体等比缩小。返回缩放层。</summary>
        public static RectTransform Fit(Transform parent, float needH, string name = "fit")
        {
            var rt = Rect(parent, name);
            float h = Root.rect.height;
            if (h > 0 && needH > h) rt.localScale = Vector3.one * (h / needH);
            return rt;
        }

        /// <summary>
        /// 漆框面板：黑漆宽边、内外金边、四角金菱，里面铺宣纸（face 染色）。返回放内容的那层（中心为原点）。
        /// wood 是旧木框的颜色，换成统一的漆框后不再用。
        /// </summary>
        public static RectTransform WoodPanel(Transform parent, Vector2 size, Vector2 pos, Color? wood = null, Color? face = null, string name = "wood")
        {
            var holder = Rect(parent, name);
            holder.sizeDelta = size;
            holder.anchoredPosition = pos;
            Box(holder, size + new Vector2(6, 6), new Vector2(0, -16), new Color(0, 0, 0, 0.5f), null, "shadow");
            Skin(holder, SkinPaper, size - new Vector2(56, 56), Vector2.zero, face ?? Pal.Hex("EFE4CC"), "inner");
            Skin(holder, SkinPanel, size, Vector2.zero, Color.white, "frame");
            return holder;
        }

        /// <summary>面板标题：黑漆金边标题牌压在面板上沿，牌上写金字。</summary>
        public static Text Title(Transform parent, string s, Vector2 pos, int size = 92, Color? c = null)
        {
            float fs = size * 0.86f;
            var t = Label(parent, s, Mathf.RoundToInt(fs), c ?? GoldText, pos + new Vector2(0, 2), new Vector2(800, size + 40), TextAnchor.MiddleCenter, Fonts.Brush, "title");
            float h = size * 1.28f;
            float w = Mathf.Clamp(t.preferredWidth + h * 1.9f, h * 3.2f, 860f);
            var plate = Skin(parent, SkinTitle, new Vector2(w, h), pos, Color.white, "titlePlate", 132f / h);
            plate.transform.SetSiblingIndex(t.transform.GetSiblingIndex());
            Stroke(t, Pal.Hex("120B07"), 2.5f);
            t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            return t;
        }

        public static Image CloseX(Transform parent, Vector2 pos, Action onClick, float size = 116)
        {
            var x = Icon(parent, "skin_close", size * 0.86f, pos, "close");
            Tap(x, onClick);
            return x;
        }

        /// <summary>小圆角标签（稀有度、兵器名）。</summary>
        public static Image Tag(Transform parent, string s, Color c, Vector2 pos, float w = 0, int font = 30)
        {
            if (w <= 0) w = s.Length * font + 34;
            var holder = Rect(parent, "tag");
            holder.anchoredPosition = pos;
            float k = 88f / (font + 22) * 2f;
            var face = Skin(holder, SkinBtn, new Vector2(w + 4, font + 22), Vector2.zero, c, "face", k);
            Skin(face.transform, SkinRim, new Vector2(w + 4, font + 22), Vector2.zero, Color.white, "rim", k);
            Stroke(Label(holder, s, font, Pal.Paper, new Vector2(0, 1), new Vector2(w + 20, font + 18)), Color.Lerp(c, Color.black, 0.55f), 2f);
            return face;
        }

        /// <summary>屏幕中下方的深色提示条，自动消失。</summary>
        /// <summary>点了但办不成：闷一下，再弹出原因。</summary>
        public static void Nope(string s, float y = -260)
        {
            Sfx.Play(Snd.Deny);
            Toast(s, y);
        }

        public static void Toast(string s, float y = -260)
        {
            int len = Mathf.Max(6, s.Length);
            var bg = Skin(Root, SkinSlot, new Vector2(Mathf.Min(1000, len * 42 + 120), 104), new Vector2(0, y), Color.white, "toast");
            Label(bg.transform, s, 42, Pal.Paper, Vector2.zero, new Vector2(980, 100));
            bg.transform.SetAsLastSibling();
            Tween.Pop(bg.transform, 0.2f);
            Tween.Run(bg, 1.6f, k => { }, () => UnityEngine.Object.Destroy(bg.gameObject));
        }

        /// <summary>转圈的光芒（结算、抽奖中奖）。</summary>
        public static void Spin(Transform t, float degPerSec)
        {
            Tween.Run(t, 6f, k => { if (t) t.localRotation = Quaternion.Euler(0, 0, -k * degPerSec * 6f); }, () => { if (t) Spin(t, degPerSec); });
        }

        public static string Stars(int n, int total, string on = "FFD84A", string off = "4A4232")
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < total; i++) sb.Append($"<color=#{(i < n ? on : off)}>★</color>");
            return sb.ToString();
        }

        /// <summary>座次星条：普通小阶按满星数画，天魁星不封顶写成「★×N」。</summary>
        public static string RankStars(int tier, int n, string on = "FFD84A", string off = "4A4232")
        {
            int cap = RankRules.StarsAt(tier);
            return cap > 0 ? Stars(n, cap, on, off) : $"<color=#{on}>★</color>×{n}";
        }

        static readonly Color[] MajorColors =
        {
            Pal.Hex("8A8076"), Pal.Hex("6FA05A"), Pal.Hex("4F9A7A"), Pal.Hex("3F86B8"), Pal.Hex("4F6BC2"), Pal.Hex("2E8FB0"),
            Pal.Hex("8A5BC4"), Pal.Hex("B0569A"), Pal.Hex("D06A2C"), Pal.Hex("7B4FA8"), Pal.Hex("C8962E"), Pal.Hex("D9452F"),
        };

        static readonly Color[] Grades = { Pal.Hex("8A8076"), Pal.Hex("4FA05A"), Pal.Hex("3F86B8"), Pal.Hex("D9822B") };

        /// <summary>兵器品级色：凡器灰、利器绿、宝器蓝、神兵橙金。</summary>
        public static Color GradeColor(int grade) => Grades[Mathf.Clamp(grade, 0, Grades.Length - 1)];

        /// <summary>大阶的徽记色：从灰绿到金红，越高越亮。</summary>
        public static Color RankColor(int tier) => MajorColors[RankRules.Major(tier)];

        static readonly string[] Seals = { "喽", "校", "都", "提", "步", "水", "马", "骠", "虎", "煞", "罡", "魁" };

        /// <summary>座次勋章：金边圆章挂两条绶带，章心写大阶的一个字，下面一到三颗金点是小阶；旁边另写全名。</summary>
        public static RectTransform RankBadge(Transform parent, int tier, Vector2 pos, float scale = 1f)
        {
            var holder = Rect(parent, "rankBadge");
            holder.anchoredPosition = pos;
            holder.localScale = Vector3.one * scale;
            var c = RankColor(tier);
            var deep = Color.Lerp(c, Color.black, 0.45f);
            foreach (float side in new[] { -1f, 1f })
            {
                var tail = Rect(holder, "ribbon");
                tail.anchoredPosition = new Vector2(side * 26, -58);
                tail.localRotation = Quaternion.Euler(0, 0, side * 18);
                Box(tail, new Vector2(40, 64), Vector2.zero, Edge, null, "edge").pixelsPerUnitMultiplier = 1f;
                Box(tail, new Vector2(30, 56), new Vector2(0, 2), deep, null, "face").pixelsPerUnitMultiplier = 1f;
            }
            Simple(Box(holder, new Vector2(136, 136), Vector2.zero, Edge, Art.Circle, "edge"));
            Simple(Box(holder, new Vector2(126, 126), Vector2.zero, Pal.Hex("E8B84A"), Art.Circle, "rim"));
            Simple(Box(holder, new Vector2(104, 104), Vector2.zero, Edge, Art.Circle, "inner"));
            Simple(Box(holder, new Vector2(98, 98), Vector2.zero, c, Art.Circle, "face"));
            int major = RankRules.Major(tier);
            Stroke(Label(holder, Seals[Mathf.Clamp(major, 0, Seals.Length - 1)], 62, Pal.Paper, new Vector2(0, 10), new Vector2(110, 80),
                TextAnchor.MiddleCenter, Fonts.Brush), Color.Lerp(c, Color.black, 0.65f), 2.5f);
            if (major < RankRules.TopMajor)
            {
                int pips = RankRules.Sub(tier) + 1;
                for (int i = 0; i < pips; i++)
                    Simple(Box(holder, new Vector2(14, 14), new Vector2((i - (pips - 1) * 0.5f) * 18, -36), Pal.Hex("FFE36A"), Art.Circle, "pip"));
            }
            else Label(holder, "★", 30, Pal.Hex("FFE36A"), new Vector2(0, -33), new Vector2(60, 40));
            return holder;
        }

        static void Simple(Image img) => img.type = Image.Type.Simple;

        /// <summary>竖向滚动区：返回放内容的 content（顶端对齐，宽同 view），高度由调用方设。</summary>
        public static RectTransform Scroll(Transform parent, Vector2 size, Vector2 pos, float contentHeight, string name = "scroll")
        {
            var view = Rect(parent, name);
            view.sizeDelta = size;
            view.anchoredPosition = pos;
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            view.gameObject.AddComponent<RectMask2D>();
            var content = Rect(view, "content");
            content.anchorMin = new Vector2(0.5f, 1f);
            content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(size.x, Mathf.Max(size.y, contentHeight));
            content.anchoredPosition = Vector2.zero;
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 40f;
            sr.decelerationRate = 0.12f;
            view.gameObject.AddComponent<ScrollHold>().Init(sr);
            return content;
        }

        /// <summary>把滚动区停在离顶 y 处（弹出动画期间也保持住）。</summary>
        public static void ScrollTo(RectTransform content, float y)
        {
            var hold = content.parent.GetComponent<ScrollHold>();
            float max = Mathf.Max(0, content.sizeDelta.y - ((RectTransform)content.parent).sizeDelta.y);
            y = Mathf.Clamp(y, 0, max);
            content.anchoredPosition = new Vector2(0, y);
            if (hold) hold.Y = y;
        }

        /// <summary>content 里按“离顶多远”摆子物体（子物体锚点在 content 中心）。</summary>
        public static Vector2 Top(RectTransform content, float x, float yFromTop) => new Vector2(x, content.sizeDelta.y * 0.5f - yFromTop);
    }

    /// <summary>
    /// 面板弹出时父节点从零缩放，ScrollRect 会按退化的边界把内容弹走；
    /// 开头这一小段时间里钉住起始位置，玩家一碰就放手。
    /// </summary>
    public sealed class ScrollHold : MonoBehaviour
    {
        public float Y;
        ScrollRect _sr;
        float _t = 0.6f;

        public void Init(ScrollRect sr) => _sr = sr;

        void LateUpdate()
        {
            if (_sr == null || _t <= 0) return;
            _t -= Time.unscaledDeltaTime;
            if (Input.GetMouseButton(0) || Input.touchCount > 0) { _t = 0; return; }
            _sr.StopMovement();
            _sr.content.anchoredPosition = new Vector2(0, Y);
        }
    }

    /// <summary>极简补间：不依赖第三方库，用不受时间缩放影响的时钟。</summary>
    public sealed class Tween : MonoBehaviour
    {
        sealed class Job
        {
            public Func<float, bool> Step;
            public float T, Dur, Delay;
            public Action Done;
            public UnityEngine.Object Owner;
        }

        static Tween _i;
        readonly List<Job> _jobs = new List<Job>();

        public static void Init(GameObject host) { if (_i == null) _i = host.AddComponent<Tween>(); }

        public static void Run(UnityEngine.Object owner, float dur, Action<float> step, Action done = null, float delay = 0)
        {
            _i._jobs.Add(new Job { Owner = owner, Dur = Mathf.Max(0.0001f, dur), Delay = delay, Done = done, Step = k => { step(k); return true; } });
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _jobs.Count - 1; i >= 0; i--)
            {
                var j = _jobs[i];
                if (j.Owner == null) { _jobs.RemoveAt(i); continue; }
                if (j.Delay > 0) { j.Delay -= dt; continue; }
                j.T += dt;
                float k = Mathf.Clamp01(j.T / j.Dur);
                j.Step(k);
                if (k >= 1f)
                {
                    _jobs.RemoveAt(i);
                    j.Done?.Invoke();
                }
            }
        }

        public static float OutBack(float k) { const float s = 1.70158f; k -= 1; return k * k * ((s + 1) * k + s) + 1; }
        public static float OutCubic(float k) { k -= 1; return k * k * k + 1; }

        public static void Pop(Transform t, float dur = 0.35f, float delay = 0)
        {
            t.localScale = Vector3.zero;
            Run(t, dur, k => t.localScale = Vector3.one * OutBack(k), null, delay);
        }

        public static void Punch(Transform t, float dur = 0.2f, float amount = 0.15f, Vector3? restScale = null)
        {
            var baseScale = restScale ?? Vector3.one;
            Run(t, dur, k => t.localScale = baseScale * (1f + Mathf.Sin(k * Mathf.PI) * amount), () => { if (t) t.localScale = baseScale; });
        }

        public static void FadeGroup(CanvasGroup g, float from, float to, float dur, Action done = null, float delay = 0)
        {
            g.alpha = from;
            Run(g, dur, k => g.alpha = Mathf.Lerp(from, to, k), done, delay);
        }
    }

    /// <summary>按下时盖子下沉、颜色变暗，松手弹回。全屏遮罩不缩，免得一点就把整页按扁。</summary>
    public sealed class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
    {
        struct Tint { public Graphic G; public Color C; }

        Transform _t;
        RectTransform _rt;
        float _sink;
        Vector3 _scale;
        Vector2 _pos;
        readonly List<Tint> _tints = new List<Tint>();
        bool _have, _down, _over, _sunk;
        int _gen;

        public void Setup(Transform target, float sink)
        {
            _t = target;
            _rt = target as RectTransform;
            _sink = sink;
        }

        bool TooBig => _rt != null && _rt.rect.width > 800f && _rt.rect.height > 800f;

        public void OnPointerDown(PointerEventData e)
        {
            _down = _over = true;
            _gen++;
            if (TooBig || _t == null) return;
            if (!_sunk)
            {
                _have = true;
                _scale = _t.localScale;
                if (_rt != null) _pos = _rt.anchoredPosition;
                _tints.Clear();
                foreach (var g in _t.GetComponentsInChildren<Graphic>(false))
                {
                    if (g.color.a < 0.2f) continue;
                    var n = g.gameObject.name;
                    if (n == "glow" || n == "hit" || n == "lip" || n == "shadow") continue;
                    _tints.Add(new Tint { G = g, C = g.color });
                }
            }
            Apply(true);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _over = true;
            if (_down) Apply(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            _over = false;
            if (_sunk) Release(false);
        }

        public void OnPointerUp(PointerEventData e)
        {
            bool back = _down && _over;
            _down = false;
            if (_sunk) Release(back);
        }

        void LateUpdate()
        {
            if (!_down) return;
            if (Input.GetMouseButton(0) || Input.touchCount > 0) return;
            _down = false;
            if (_sunk) Release(false);
        }

        void OnDisable()
        {
            _down = false;
            if (_sunk && _t != null) Restore();
            _sunk = false;
        }

        void Apply(bool sunk)
        {
            if (_t == null || TooBig || !_have) return;
            _sunk = sunk;
            float k = sunk ? (_sink > 0f ? 0.985f : 0.92f) : 1f;
            _t.localScale = new Vector3(_scale.x * k, _scale.y * k, _scale.z);
            if (_rt != null && _sink > 0f)
                _rt.anchoredPosition = _pos + (sunk ? new Vector2(0f, -_sink) : Vector2.zero);
            foreach (var tn in _tints)
                if (tn.G) tn.G.color = sunk ? tn.C * 0.82f : tn.C;
        }

        void Release(bool spring)
        {
            _sunk = false;
            RestoreColors();
            if (_t == null || !spring)
            {
                RestoreTransform();
                return;
            }
            int gen = _gen;
            var fromS = _t.localScale;
            var fromP = _rt != null ? _rt.anchoredPosition : Vector2.zero;
            Tween.Run(_t, 0.14f, k =>
            {
                if (gen != _gen || _t == null) return;
                float e = Tween.OutBack(Mathf.Clamp01(k));
                _t.localScale = Vector3.LerpUnclamped(fromS, _scale, e);
                if (_rt != null) _rt.anchoredPosition = Vector2.LerpUnclamped(fromP, _pos, e);
            }, () =>
            {
                if (gen != _gen || _t == null) return;
                RestoreTransform();
            });
        }

        void Restore()
        {
            RestoreTransform();
            RestoreColors();
            _sunk = false;
        }

        void RestoreTransform()
        {
            if (_t == null || !_have) return;
            _t.localScale = _scale;
            if (_rt != null) _rt.anchoredPosition = _pos;
        }

        /// <summary>只把还停在按下色上的图恢复。点击回调如果已经换了面色，就别盖回去。</summary>
        void RestoreColors()
        {
            foreach (var tn in _tints)
            {
                if (!tn.G) continue;
                var pressed = tn.C * 0.82f;
                if (Near(tn.G.color, pressed) || Near(tn.G.color, tn.C)) tn.G.color = tn.C;
            }
            _tints.Clear();
        }

        static bool Near(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f
            && Mathf.Abs(a.b - b.b) < 0.02f && Mathf.Abs(a.a - b.a) < 0.02f;
    }

    /// <summary>按钮与红金卡的周期性斜向暖金扫光（零 GC）。</summary>
    public sealed class UiSheenFx : MonoBehaviour
    {
        RectTransform _band;
        float _span, _interval, _t;

        public void Setup(RectTransform band, float hostWidth, float interval)
        {
            _band = band;
            _span = Mathf.Max(220f, hostWidth) * 0.72f + 120f;
            _interval = Mathf.Max(1.6f, interval);
            _t = _interval * 0.55f;
        }

        void Update()
        {
            if (_band == null) return;
            _t += Time.unscaledDeltaTime;
            if (_t >= _interval) _t -= _interval;
            const float sweep = 0.68f;
            if (_t <= sweep)
            {
                float k = _t / sweep;
                float eased = k * k * (3f - 2f * k);
                _band.anchoredPosition = new Vector2(Mathf.Lerp(-_span, _span, eased), 0f);
                if (!_band.gameObject.activeSelf) _band.gameObject.SetActive(true);
            }
            else if (_band.gameObject.activeSelf)
            {
                _band.gameObject.SetActive(false);
            }
        }
    }
}
