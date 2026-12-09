using System;
using System.Collections;
using Gp.PublishSdk;
using UnityEngine;

namespace Rescue
{
    /// <summary>
    /// 《营救宋江》统一合规启动页（薄壳委托 com.gp.publish-sdk 内置 PublishLoadingView，严格对齐 loading-screen-standard v2.0）：
    /// - 底图、官方 T/CADPA 蓝底 12+ 徽章、墨金雕塑槽与微信封面版本号均由 loading-cover.json + compose_loading_cover.py 生成；
    /// - 全屏 noBorder 铺满、RectMask2D 流光进度条、底部正中动态版本号 AppVersionInfo.Display、首帧 WxLoadingPage.Hide()
    ///   86%→100% 无缝接管与 SetProgressForInspect 软著/审计定帧契约，全部由基础包 PublishLoadingView 统一承载。
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        public const float MinSeconds = PublishLoadingView.DefaultMinSeconds;
        public const float WeChatHandoffMinSeconds = PublishLoadingView.DefaultWeChatHandoffMinSeconds;

        // 单一合规元数据与 1080×1920 精确坐标契约（供 LoadingScreenStandardTests 与 Base Kit 审计核验）
        public const string CopyrightOwner = "深圳幸运呱科技有限公司";
        public const string AgeRatingLabel = ComplianceConstants.CadpaAge12;
        public const string HealthAdviceText = ComplianceConstants.HealthGameNotice;
        public static string CopyrightNoticeText => $"著作权人：{CopyrightOwner}  |  适龄提示：{AgeRatingLabel}  |  {AppVersionInfo.Display}";

        public const float ArtW = PublishLoadingView.ArtW;
        public const float ArtH = PublishLoadingView.ArtH;
        public const float BarW = PublishLoadingView.DefaultBarW;
        public const float BarH = PublishLoadingView.DefaultBarH;
        public const float BarBottom = PublishLoadingView.DefaultBarBottom;
        public const float TextBottom = PublishLoadingView.DefaultTextBottom;
        public const float TextHeight = PublishLoadingView.DefaultTextHeight;
        public const float VersionCenterBottom = PublishLoadingView.DefaultVersionCenterBottom;

        private PublishLoadingView _view;

        public static void SuppressAutoHide() => PublishLoadingView.SuppressAutoHide();

        public static void HideWeChatCover() => PublishLoadingView.HideWeChatCover();

        public static LoadingScreen Open(Transform host, bool boot = true)
        {
            var go = new GameObject("Loading");
            if (host != null) go.transform.SetParent(host, false);
            var screen = go.AddComponent<LoadingScreen>();
            screen._view = PublishLoadingView.Open(new PublishLoadingOptions
            {
                ParentRoot = Ui.Root,
                UseFullCanvas = true,
                Boot = boot,
                AutoHideWeChatCover = true,
                CoverResourcePath = "Art/loading",
                BarFillResourcePath = "Art/loading_bar_fill",
                BarHeadResourcePath = "Art/loading_bar_head",
                CopyrightOwner = CopyrightOwner,
                AgeRatingLabel = AgeRatingLabel,
                CompleteText = "开始游戏",
                DefaultPhaseText = "正在加载资源",
                WeChatHandoffPhaseText = "正在同步云端存档...",
                StatusFont = Fonts.Kai,
                VersionFont = Fonts.Kai,
                BarW = BarW,
                BarH = BarH,
                BarBottom = BarBottom,
                TextBottom = TextBottom,
                TextHeight = TextHeight,
                VersionCenterBottom = VersionCenterBottom,
                MinSeconds = MinSeconds,
                WeChatHandoffMinSeconds = WeChatHandoffMinSeconds,
            }, go.transform);
            return screen;
        }

        public void SetFill(float p, string phaseLabel = null) => _view?.SetFill(p, phaseLabel);

        public void SetProgressProvider(Func<float> provider, string phaseLabel = null) =>
            _view?.SetProgressProvider(provider, phaseLabel);

        public void SetProgressForInspect(float progress, string phaseLabel = null, string fixedTip = null) =>
            _view?.SetProgressForInspect(progress, phaseLabel, fixedTip);

        public void HideImmediate()
        {
            if (_view != null) _view.HideImmediate();
            Destroy(gameObject);
        }

        public void BringToFront() => _view?.BringToFront();

        public IEnumerator WaitMin()
        {
            if (_view != null) yield return _view.WaitMin();
        }

        public IEnumerator FadeOut()
        {
            if (_view != null) yield return _view.FadeOut();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_view != null) Destroy(_view.gameObject);
        }
    }
}
