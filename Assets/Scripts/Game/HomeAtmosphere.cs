using UnityEngine;
using UnityEngine.UI;

namespace Rescue
{
    /// <summary>
    /// 主界面轻量化水墨活景氛围层（零 GC、零自定义 Shader、零点击阻挡）：
    /// 1. 远山三朵低不透明度暖宣纸飘云缓慢横移；
    /// 2. 庭院七片秋枫落叶/金色光尘随微风斜向飘荡；
    /// 让静态大厅立刻具备商业级呼吸感而不抢主视觉焦点。
    /// </summary>
    public sealed class HomeAtmosphere : MonoBehaviour
    {
        struct Cloud
        {
            public RectTransform Rt;
            public float Speed;
            public float BaseY;
            public float Phase;
            public float HalfW;
        }

        struct Mote
        {
            public RectTransform Rt;
            public Image Img;
            public float Vx, Vy;
            public float Phase;
            public float BaseAlpha;
            public float Spin;
        }

        Cloud[] _clouds;
        Mote[] _motes;
        float _t;

        public static RectTransform Attach(RectTransform homeRoot)
        {
            var layer = Ui.Rect(homeRoot, "atmosphere");
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            var atm = layer.gameObject.AddComponent<HomeAtmosphere>();
            atm.Build(layer);
            return layer;
        }

        void Build(RectTransform layer)
        {
            // 1. 远山烟岚薄雾（用 SoftDot 柔羽椭圆叠出宋画水墨流云，绝不复用战败乌云雨滴图）
            var cloudSpecs = new[]
            {
                (x: -360f, y: 540f, w: 560f, h: 120f, spd: 11f, a: 0.22f, ph: 0.2f),
                (x: 240f,  y: 650f, w: 620f, h: 136f, spd: 8f,  a: 0.18f, ph: 2.1f),
                (x: 40f,   y: 410f, w: 460f, h: 102f, spd: 14f, a: 0.16f, ph: 4.3f),
            };
            _clouds = new Cloud[cloudSpecs.Length];
            for (int i = 0; i < cloudSpecs.Length; i++)
            {
                var sp = cloudSpecs[i];
                var grp = Ui.Rect(layer, "mist_" + i);
                grp.anchoredPosition = new Vector2(sp.x, sp.y);
                grp.sizeDelta = new Vector2(sp.w, sp.h);
                var mainWisp = Ui.Box(grp, new Vector2(sp.w, sp.h), Vector2.zero,
                    Pal.Hex("FFF6E2").A(sp.a), Art.SoftDot, "wispA");
                mainWisp.type = Image.Type.Simple;
                var subWisp = Ui.Box(grp, new Vector2(sp.w * 0.62f, sp.h * 0.72f),
                    new Vector2(sp.w * 0.22f, sp.h * 0.18f),
                    Pal.Hex("FFF9EC").A(sp.a * 0.85f), Art.SoftDot, "wispB");
                subWisp.type = Image.Type.Simple;
                _clouds[i] = new Cloud
                {
                    Rt = grp,
                    Speed = sp.spd,
                    BaseY = sp.y,
                    Phase = sp.ph,
                    HalfW = sp.w * 0.55f,
                };
            }

            // 2. 庭院微风落叶与日光微尘（暖枫红 + 柔金尘）
            var moteSpecs = new[]
            {
                (x: 420f,  y: 320f, w: 18f, h: 9f,  vx: -26f, vy: -18f, a: 0.50f, leaf: true,  ph: 0.4f, spin: 38f),
                (x: 160f,  y: 520f, w: 15f, h: 8f,  vx: -20f, vy: -14f, a: 0.42f, leaf: true,  ph: 1.9f, spin: -44f),
                (x: -140f, y: 240f, w: 16f, h: 8f,  vx: -24f, vy: -16f, a: 0.44f, leaf: true,  ph: 3.1f, spin: 32f),
                (x: 340f,  y: -40f, w: 14f, h: 7f,  vx: -22f, vy: -12f, a: 0.38f, leaf: true,  ph: 4.7f, spin: -28f),
                (x: -280f, y: 120f, w: 11f, h: 11f, vx: -10f, vy: 12f,  a: 0.46f, leaf: false, ph: 1.1f, spin: 0f),
                (x: 90f,   y: -120f,w: 10f, h: 10f, vx: 8f,   vy: 15f,  a: 0.42f, leaf: false, ph: 2.8f, spin: 0f),
                (x: 260f,  y: 160f, w: 12f, h: 12f, vx: -7f,  vy: 11f,  a: 0.38f, leaf: false, ph: 5.0f, spin: 0f),
            };
            _motes = new Mote[moteSpecs.Length];
            for (int i = 0; i < moteSpecs.Length; i++)
            {
                var m = moteSpecs[i];
                Color col = m.leaf ? Pal.Hex("C94A29").A(m.a) : Pal.Hex("FFE69E").A(m.a);
                var img = Ui.Box(layer, new Vector2(m.w, m.h), new Vector2(m.x, m.y), col, Art.SoftDot, "mote_" + i);
                img.type = Image.Type.Simple;
                img.raycastTarget = false;
                _motes[i] = new Mote
                {
                    Rt = img.rectTransform,
                    Img = img,
                    Vx = m.vx,
                    Vy = m.vy,
                    Phase = m.ph,
                    BaseAlpha = m.a,
                    Spin = m.spin,
                };
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _t += dt;

            if (_clouds != null)
            {
                for (int i = 0; i < _clouds.Length; i++)
                {
                    var c = _clouds[i];
                    if (c.Rt == null) continue;
                    var p = c.Rt.anchoredPosition;
                    p.x += c.Speed * dt;
                    if (p.x > 640f + c.HalfW) p.x = -640f - c.HalfW;
                    p.y = c.BaseY + Mathf.Sin(_t * 0.45f + c.Phase) * 8f;
                    c.Rt.anchoredPosition = p;
                }
            }

            if (_motes != null)
            {
                for (int i = 0; i < _motes.Length; i++)
                {
                    var m = _motes[i];
                    if (m.Rt == null) continue;
                    var p = m.Rt.anchoredPosition;
                    p.x += (m.Vx + Mathf.Sin(_t * 1.4f + m.Phase) * 9f) * dt;
                    p.y += m.Vy * dt;
                    if (p.x < -600f) p.x = 600f;
                    else if (p.x > 600f) p.x = -600f;
                    if (p.y < -420f) p.y = 660f;
                    else if (p.y > 700f) p.y = -340f;
                    m.Rt.anchoredPosition = p;
                    if (Mathf.Abs(m.Spin) > 0.1f)
                        m.Rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_t * 1.8f + m.Phase) * 28f + _t * m.Spin * 0.25f);
                    if (m.Img != null)
                    {
                        var col = m.Img.color;
                        col.a = m.BaseAlpha * (0.68f + 0.32f * Mathf.Sin(_t * 2.1f + m.Phase));
                        m.Img.color = col;
                    }
                }
            }
        }
    }
}
