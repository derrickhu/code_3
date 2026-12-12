using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Rescue.EditorTools
{
    /// <summary>
    /// 命令行：-executeMethod Rescue.EditorTools.WxMiniGame.Export
    /// 产物在 wechat-minigame/minigame/，用微信开发者工具打开这一层。
    /// </summary>
    public static class WxMiniGame
    {
        const string AppId = "wxe1acde0de051578b";
        const string ConfigPath = "Assets/WX-WASM-SDK-V2/Editor/MiniGameConfig.asset";

        public static void Export()
        {
            int code = 1;
            try
            {
                EnsureConfig();
                EnsureAlwaysIncludedShaders();
                ActivateWeChat();
                ApplyLoadingCover("--prepare-only");
                AssetDatabase.Refresh();
                long packs = ArtPacks.Build(EditorUserBuildSettings.activeBuildTarget);
                Debug.Log($"[微信] 图包 {packs / 1048576f:0.0} MB，发布前跑 node tools/upload_cdn.mjs 把 wechat-minigame/webgl/StreamingAssets 传到 CDN。");
                Debug.Log("[微信] 开始转换，第一次编 WASM 要比较久。");
                // 清理旧分包遗留，防止 WXConvertCore 增量合并 game.json 时把已切 CDN 的 data-package 留在代码包里触发 80051
                string staleDataPkg = Path.Combine(ProjectRoot, "wechat-minigame", "minigame", "data-package");
                if (Directory.Exists(staleDataPkg)) Directory.Delete(staleDataPkg, true);
                string staleGameJson = Path.Combine(ProjectRoot, "wechat-minigame", "minigame", "game.json");
                if (File.Exists(staleGameJson)) File.Delete(staleGameJson);
                object result = Invoke("WeChatWASM.WXConvertCore", "DoExport", new object[] { true });
                bool ok = result != null && result.ToString() == "SUCCEED";
                Debug.Log("[微信] 转换结果：" + (result ?? "没找到转换接口"));
                bool exported = ok && Directory.Exists(Path.Combine(ProjectRoot, "wechat-minigame", "minigame"));
                if (exported) ApplyLoadingCover();
                code = exported && CheckGameJs() ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError("[微信] 转换失败：" + e);
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(code);
        }

        static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// <summary>WebGL 防裁剪红线：导出前自动把自定义双 Pass 特效着色器登记进 GraphicsSettings.m_AlwaysIncludedShaders。</summary>
        public static void EnsureAlwaysIncludedShaders()
        {
            string[] required = { "Rescue/FxAdditive" };
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs == null || gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null || !prop.isArray) return;
            bool changed = false;
            foreach (var name in required)
            {
                var sh = Shader.Find(name);
                if (sh == null)
                {
                    Debug.LogWarning("[微信] 未找到必需着色器：" + name);
                    continue;
                }
                bool exists = false;
                for (int i = 0; i < prop.arraySize; i++)
                {
                    if (prop.GetArrayElementAtIndex(i).objectReferenceValue == sh) { exists = true; break; }
                }
                if (!exists)
                {
                    int idx = prop.arraySize;
                    prop.InsertArrayElementAtIndex(idx);
                    prop.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    changed = true;
                    Debug.Log("[微信] 已登记 WebGL 防裁剪着色器：" + name);
                }
            }
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        static void EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ConfigPath);
            if (config == null)
                throw new Exception("缺少 " + ConfigPath);
            var so = new SerializedObject(config);
            Set(so, "ProjectConf.projectName", "rescue-songjiang");
            Set(so, "ProjectConf.Appid", AppId);
            Set(so, "ProjectConf.CDN", CloudConfig.AssetCdn);
            Set(so, "ProjectConf.relativeDST", "wechat-minigame");
            Set(so, "ProjectConf.DST", Path.Combine(ProjectRoot, "wechat-minigame"));
            // 0 = 首包走 CDN。美术质量优先（ASTC 4x4 原尺寸），wasm (~3.7MB) + 首包 (~24MB) + 主包 (~2MB) 已触达微信 30MB 80051 上限，切 CDN 后代码包稳定 ~5.7MB。
            Set(so, "ProjectConf.assetLoadType", 0);
            // 保持不压缩（.webgl.data.unityweb.bin.txt），规避微信解压缓存 10MB 限制。
            Set(so, "ProjectConf.compressDataPackage", false);
            Set(so, "ProjectConf.Orientation", 0);
            var hideCover = so.FindProperty("ProjectConf")?.FindPropertyRelative("HideAfterCallMain");
            if (hideCover != null)
            {
                if (hideCover.propertyType == SerializedPropertyType.Boolean) hideCover.boolValue = false;
                else if (hideCover.propertyType == SerializedPropertyType.Integer) hideCover.intValue = 0;
            }
            var update = so.FindProperty("ProjectConf")?.FindPropertyRelative("needCheckUpdate");
            if (update != null)
            {
                if (update.propertyType == SerializedPropertyType.Boolean) update.boolValue = true;
                else if (update.propertyType == SerializedPropertyType.Integer) update.intValue = 1;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        /// <summary>调用工作室统一 Loading 封面合成脚本（loading-cover.json → compose_loading_cover.py）。</summary>
        static void ApplyLoadingCover(string extraArg = "")
        {
            string script = Path.Combine(ProjectRoot, "tools", "wechat_loading_cover.py");
            string args = string.IsNullOrEmpty(extraArg) ? "\"" + script + "\"" : "\"" + script + "\" " + extraArg;
            string py = File.Exists("/usr/bin/python3") ? "/usr/bin/python3" : "python3";
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = py,
                Arguments = args,
                WorkingDirectory = ProjectRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (!string.IsNullOrEmpty(stdout)) Debug.Log("[微信] " + stdout.Trim());
                if (p.ExitCode != 0)
                    throw new Exception($"启动封面合成失败 (exit {p.ExitCode}): {stderr}");
            }
        }

        /// <summary>
        /// 首包固定走 CDN：webgl 目录下的 {md5}.webgl.data.unityweb.bin.txt，地址是 DATA_CDN 加文件名。
        /// 图包和曲子在 StreamingAssets，同一条上传脚本 tools/upload_cdn.mjs 一起增量上传并校验 HTTP 200。
        /// </summary>
        static bool CheckGameJs()
        {
            string root = Path.Combine(ProjectRoot, "wechat-minigame");
            string js = File.ReadAllText(Path.Combine(root, "minigame", "game.js"));
            bool sub = js.Contains("loadDataPackageFromSubpackage: true");
            bool raw = js.Contains("compressDataPackage: false");
            bool cdn = js.Contains(CloudConfig.AssetCdn);
            string dataDir = Path.Combine(root, "minigame", "data-package");
            long subDataBytes = 0;
            if (Directory.Exists(dataDir))
            {
                foreach (var f in Directory.GetFiles(dataDir, "*.*", SearchOption.AllDirectories))
                {
                    var fi = new FileInfo(f);
                    if (fi.Name.Contains(".webgl.data")) subDataBytes += fi.Length;
                }
            }
            string dataFile = "";
            long dataBytes = 0;
            foreach (var file in Directory.GetFiles(Path.Combine(root, "webgl"), "*.webgl.data.unityweb.bin.txt"))
            {
                var info = new FileInfo(file);
                if (info.Length > dataBytes)
                {
                    dataBytes = info.Length;
                    dataFile = info.Name;
                }
            }
            Debug.Log($"[微信] 首包走CDN={!sub}，不压缩首包={raw}，资源CDN={cdn}，分包残留={subDataBytes / 1048576f:0.2}MB，CDN首包={dataFile}（{dataBytes / 1048576f:0.1}MB）");
            if (sub || subDataBytes > 0) Debug.LogError("[微信] 首包数据文件仍残留在 data-package 分包里，上传会触发 80051 超 30MB！");
            if (!cdn) Debug.LogError("[微信] game.js 里没有资源 CDN 地址，首包和角色图包会拉不到。");
            if (string.IsNullOrEmpty(dataFile)) Debug.LogError("[微信] 未找到 webgl/*.webgl.data.unityweb.bin.txt 首包文件。");
            if (dataBytes >= 96L * 1024 * 1024) Debug.LogError($"[微信] 首包 {dataBytes / 1048576f:0.1}MB 逼近 100MB 微信 readCompressedFile 硬限制，请将大图迁入 ArtCdn！");
            return !sub && subDataBytes == 0 && cdn && !string.IsNullOrEmpty(dataFile) && dataBytes < 96L * 1024 * 1024;
        }

        static void ActivateWeChat()
        {
            // Mac 演示包会把当前平台切走；图包按当前平台打，导出前切回微信。
            try
            {
                var group = (BuildTargetGroup)Enum.Parse(typeof(BuildTargetGroup), "MiniGame");
                var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), "WeixinMiniGame");
                if (EditorUserBuildSettings.activeBuildTarget != target)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[微信] 切换 MiniGame 平台失败，请在 Build Settings 里把微信小游戏点成 Active：" + e.Message);
            }
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings != null && settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var sub = so.FindProperty("activeSubplatform");
                if (sub != null)
                {
                    sub.intValue = 1;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            PlayerSettings.productName = "Songjiang3";
            PlayerSettings.companyName = "Luckygua";
        }

        static object Invoke(string typeName, string method, object[] args)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(typeName);
                if (t == null) continue;
                var m = t.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
                if (m == null) continue;
                return m.Invoke(null, args);
            }
            return null;
        }

        static void Set(SerializedObject so, string path, object value)
        {
            var parts = path.Split('.');
            var p = so.FindProperty(parts[0]);
            for (int i = 1; i < parts.Length && p != null; i++)
                p = p.FindPropertyRelative(parts[i]);
            if (p == null) return;
            if (value is string s) p.stringValue = s;
            else if (value is int n) p.intValue = n;
            else if (value is bool b) p.boolValue = b;
        }
    }
}
