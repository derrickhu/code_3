using UnityEditor;

namespace Rescue.EditorTools
{
    /// <summary>
    /// Resources/Art（首包）和 ArtCdn（按需图包）下的图一律按 Sprite 导入：
    /// 不缩放到 2 的幂，1 个世界单位 = 图片长边。
    /// </summary>
    public sealed class ArtImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 5;

        void OnPreprocessTexture()
        {
            bool cdn = assetPath.StartsWith(ArtPacks.Src + "/");
            if (!assetPath.Contains("/Resources/Art/") && !cdn) return;
            var file = System.IO.Path.GetFileName(assetPath);
            bool isSkin = file.StartsWith("skin_") || file.StartsWith("ui_battle_") || file.StartsWith("ui_btn_") || file.StartsWith("pill_");
            bool isTex = file.StartsWith("tex_");
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            // 角色/好汉/道具在 UI 卡片与小屏上存在 2–5× 缩采样：开启 Mipmap + 轻负偏移可彻底消除锯齿像素化，
            // 同时保持 9-Slice skin_* 与地表拼砖 tex_* 的像素边线零渗透。
            bool useMip = !isSkin && !isTex;
            ti.mipmapEnabled = useMip;
            ti.filterMode = useMip ? UnityEngine.FilterMode.Trilinear : UnityEngine.FilterMode.Bilinear;
            ti.mipMapBias = useMip ? -0.35f : 0f;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = UnityEngine.SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.GetSourceTextureWidthAndHeight(out int w, out int h);
            if (w > 0) ti.spritePixelsPerUnit = System.Math.Max(w, h);
            if (cdn || file.StartsWith("pc_") || file.StartsWith("hr_") || file.StartsWith("en_") || file.StartsWith("vfx_")) ti.SetPlatformTextureSettings(Figure());
            if (file.StartsWith("loading."))
            {
                ti.maxTextureSize = 2048;
                ti.SetPlatformTextureSettings(Figure());
            }
        }

        /// <summary>
        /// 人物图：微信上 ASTC 4x4（ASTC 里最清楚的一档）、原尺寸、编码器最高质量。
        /// 不为包体降分辨率：角色帧走 CDN 图包，一局只装这一局要用的。
        /// </summary>
        static TextureImporterPlatformSettings Figure() => new TextureImporterPlatformSettings
        {
            name = "WeixinMiniGame",
            overridden = true,
            maxTextureSize = 2048,
            format = TextureImporterFormat.ASTC_4x4,
            textureCompression = TextureImporterCompression.CompressedHQ,
            compressionQuality = 100,
        };
    }
}
