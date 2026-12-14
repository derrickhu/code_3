using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Rescue.Sim;
using UnityEngine;

namespace Rescue.Tests
{
    /// <summary>
    /// v1.4.0 顶级宋风 UI 重塑与局内零重叠出兵台门禁：
    /// 1) 18 张手绘宋风 UI/9-Slice 资产齐全且像素尺寸严格契合九宫格边界契约；
    /// 2) 山寨备战槽与山寨内最高棋子顶沿严格低于战场底沿（MyBottom），彻底杜绝重叠与右侧黑洞；
    /// 3) 三排战案在 9:16 基准屏内垂直零穿插、零裁切。
    /// </summary>
    public sealed class BattleUiOverhaulV140Tests
    {
        static readonly (string name, int w, int h)[] RequiredUiAssets =
        {
            ("ui_battle_dock_bg", 1080, 440),
            ("ui_battle_top_bar", 1080, 128),
            ("ui_battle_bench", 640, 128),
            ("ui_battle_slot", 160, 160),
            ("ui_btn_crimson_3d", 384, 104),
            ("ui_btn_amber_3d", 384, 104),
            ("ui_btn_walnut_3d", 384, 104),
            ("pill_obsidian", 256, 64),
            ("pill_gold", 256, 64),
            ("pill_crimson", 256, 64),
            ("pill_jade", 256, 64),
            ("pill_ivory", 256, 64),
            ("skin_panel", 256, 256),
            ("skin_title", 400, 132),
            ("skin_slot", 256, 96),
            ("skin_btn", 192, 128),
            ("skin_btn_rim", 192, 128),
            ("skin_disc", 256, 256),
        };

        [Test]
        public void AllSongUiKitTexturesExistWithExactNineSliceDimensions()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                foreach (var (name, w, h) in RequiredUiAssets)
                {
                    string path = Path.Combine("Assets/Resources/Art", name + ".png");
                    Assert.IsTrue(File.Exists(path), $"缺少宋风 UI 资产: {path}");
                    byte[] bytes = File.ReadAllBytes(path);
                    Assert.IsTrue(tex.LoadImage(bytes, false), $"无法解码 PNG: {path}");
                    Assert.AreEqual(w, tex.width, $"{path} 宽度必须严格为 {w}（保障 9-Slice 边界契约）");
                    Assert.AreEqual(h, tex.height, $"{path} 高度必须严格为 {h}（保障 9-Slice 边界契约）");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void BattleCampBenchAndPiecesNeverOverlapBattlefieldAndEliminateRightVoid()
        {
            var bvType = Type.GetType("Rescue.BattleView, Assembly-CSharp");
            var uiType = Type.GetType("Rescue.Ui, Assembly-CSharp");
            Assert.IsNotNull(bvType, "无法反射加载 Rescue.BattleView");
            Assert.IsNotNull(uiType, "无法反射加载 Rescue.Ui");

            float myBottom = (float)bvType.GetField("MyBottom0", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            float campTrayH = (float)bvType.GetField("CampTrayH", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            float topY = (float)bvType.GetField("TopY", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            float designW = (float)uiType.GetField("DesignW", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            float designH = (float)uiType.GetField("DesignH", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var campWorldMi = bvType.GetMethod("CampWorld", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(campWorldMi, "缺少 BattleView.CampWorld");

            float campY = myBottom - 0.78f;
            float campTop = campY + campTrayH * 0.5f;
            float campBottom = campY - campTrayH * 0.5f;

            // 1) 山寨顶沿必须严格低于战场底沿 >= 0.24 世界单位，留出完整雕金铜梁硬分界
            Assert.LessOrEqual(campTop, myBottom - 0.24f,
                $"山寨顶沿 ({campTop:F2}) 与战场底沿 ({myBottom:F2}) 间距不足，会再次侵入战场或遮挡铜梁");

            // 2) 山寨内最高棋子（金字举牌兵 _bodyY=0.03, _bodyH=1.0 -> +0.53，缩至 0.74×，偏移 -0.03）仍严格收在木盘内
            float tallestCampPieceTop = (campY - 0.03f) + 0.53f * 0.74f;
            Assert.Less(tallestCampPieceTop, campTop - 0.10f,
                $"山寨内举牌金字顶沿 ({tallestCampPieceTop:F2}) 突出木盘顶沿 ({campTop:F2})");
            Assert.Less(tallestCampPieceTop, myBottom - 0.38f,
                $"山寨内棋子顶沿 ({tallestCampPieceTop:F2}) 侵入战场底沿 ({myBottom:F2})");

            // 3) 5 个备战格全宽对称排布，彻底消除右侧黑洞且相邻间距充足
            float xFirst = ((Vector2)campWorldMi.Invoke(null, new object[] { 0 })).x;
            float xLast = ((Vector2)campWorldMi.Invoke(null, new object[] { Tuning.CampSlots - 1 })).x;
            Assert.GreaterOrEqual(xLast, 3.00f, $"最右侧山寨槽 x={xLast:F2} 偏左，会留出右侧黑洞");
            Assert.LessOrEqual(xLast + 0.44f, 3.88f, "最右侧山寨槽越出木盘右沿");
            Assert.GreaterOrEqual(xFirst - 0.44f, -3.10f, "最左侧山寨槽与山寨朱印重叠");
            for (int i = 1; i < Tuning.CampSlots; i++)
            {
                float prev = ((Vector2)campWorldMi.Invoke(null, new object[] { i - 1 })).x;
                float cur = ((Vector2)campWorldMi.Invoke(null, new object[] { i })).x;
                Assert.GreaterOrEqual(cur - prev, 1.25f, $"山寨相邻格间距 ({cur - prev:F2}) 过窄");
            }

            // 4) 三排操控台在 9:16 基准屏内垂直严格不碰撞且不越底边
            float buttonY = campY - 1.08f;
            float row3Y = buttonY - 0.88f;
            float topWorld9x16 = topY + 0.30f + 0.02f;
            float bottomWorld9x16 = topWorld9x16 - Board.Cols * (designH / designW);

            Assert.Less(buttonY + 0.47f, campBottom - 0.05f, "第二排（聚义）与山寨木盘底沿碰撞");
            Assert.Less(row3Y + 0.37f, buttonY - 0.47f - 0.03f, "第三排与第二排（聚义）碰撞");
            Assert.Greater(row3Y - 0.38f, bottomWorld9x16 + 0.05f,
                $"第三排底沿 ({row3Y - 0.38f:F2}) 超出 9:16 屏底 ({bottomWorld9x16:F2})");
        }
    }
}
