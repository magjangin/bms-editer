using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using bms_editer.Services;
using Microsoft.Web.WebView2.Core;
using DrawingColorTranslator = System.Drawing.ColorTranslator;
using DrawingRectangle = System.Drawing.Rectangle;

namespace bms_editer.Views.Controls;

public sealed partial class VideoPreviewControl
{
    private int _initGeneration;

    private async Task EnsureWebViewAsync()
    {
        if (_disposed || _controller is not null)
            return;

        if (_initializationTask is not null)
        {
            await _initializationTask;
            if (_disposed || _controller is not null)
                return;

            _initializationTask = null;
        }

        _initializationTask = InitializeWebViewAsync();
        await _initializationTask;
        if (!_disposed && _controller is null)
            _initializationTask = null;
    }

    private async Task InitializeWebViewAsync()
    {
        var generation = ++_initGeneration;
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            var handle = topLevel?.TryGetPlatformHandle();
            if (handle is null || handle.Handle == IntPtr.Zero)
                return;

            var userDataFolder = Path.Combine(AppDataPaths.Root, "WebView2");

            var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            if (_disposed || generation != _initGeneration)
                return;

            var controller = await environment.CreateCoreWebView2ControllerAsync(handle.Handle);

            // 만드는 사이에 떼어냈거나 재초기화가 시작됐으면 여기서 닫는다. 안 그러면 WebView2 프로세스가 남는다.
            if (_disposed || generation != _initGeneration || _controller is not null)
            {
                try
                {
                    controller.Close();
                }
                catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
                {
                }
                return;
            }

            _controller = controller;

            // 새 컨트롤러는 크기가 0 이다. 앞 컨트롤러에 마지막으로 준 크기가 남아 있으면 UpdateBounds 가
            // "바뀐 게 없다"고 건너뛰어, 엔진이 다시 떠도 영상이 보이지 않았다.
            _lastAppliedBounds = null;
            _controller.DefaultBackgroundColor = DrawingColorTranslator.FromHtml("#0A0A0C");
            _controller.BoundsMode = CoreWebView2BoundsMode.UseRawPixels;
            _controller.IsVisible = IsEffectivelyVisible;

            _webView = _controller.CoreWebView2;
            _webView.ProcessFailed += OnWebViewProcessFailed;
            _webView.Settings.AreDefaultContextMenusEnabled = false;
            _webView.Settings.AreDevToolsEnabled = false;
            _webView.NavigateToString(BuildEmptyHtml());

            if (_pendingVideoPath is not null)
            {
                MapVideoFolder(_pendingVideoPath);
                _webView.NavigateToString(BuildVideoHtml(_pendingVideoPath, _lastRequestedSeconds));
            }

            UpdateBounds();
            InvalidateVisual();
        }
        catch (Exception ex)
        {
            if (_disposed || generation != _initGeneration)
                return;

            _statusText = $"비디오 엔진 오류: {ex.Message}";
            InvalidateVisual();
        }
    }

    private void OnLayoutUpdated(object? sender, EventArgs e) => UpdateBounds();

    private void OnAncestorScrollChanged(object? sender, ScrollChangedEventArgs e) => UpdateBounds();

    private void OnScalingChanged(object? sender, EventArgs e) => UpdateBounds();

    private void OnWindowPositionChanged(object? sender, PixelPointEventArgs e)
    {
        if (_controller is null)
            return;

        try
        {
            _controller.NotifyParentWindowPositionChanged();
        }
        catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
        {
            // 컨트롤러가 닫힌 상태면 무시한다.
        }
    }

    internal enum EngineRecovery
    {
        // WebView2 가 스스로 되살리고 화면에도 영향이 없다.
        None,

        // 엔진은 살아 있지만 화면이 날아갔다. 영상만 다시 연다.
        ReloadVideo,

        // 엔진이 죽었다. 컨트롤러부터 새로 만든다.
        RestartEngine,
    }

    // 프로세스가 죽었을 때 무엇을 해야 하는지. 실제 앱에서 프로세스를 하나씩 끊어 보고 정했다.
    //
    // GPU 프로세스(그래픽 드라이버가 되살아날 때 같이 죽는다)는 WebView2 가 다시 띄우지만, 멈춰 있던 영상은
    // 다음 탐색 때까지 검게 남았다. 예전에는 종류를 안 가리고 컨트롤러를 닫기만 해서 영상이 꺼진 채였다.
    internal static EngineRecovery GetRecovery(CoreWebView2ProcessFailedKind kind) => kind switch
    {
        CoreWebView2ProcessFailedKind.BrowserProcessExited => EngineRecovery.RestartEngine,
        CoreWebView2ProcessFailedKind.RenderProcessExited => EngineRecovery.RestartEngine,
        CoreWebView2ProcessFailedKind.GpuProcessExited => EngineRecovery.ReloadVideo,
        _ => EngineRecovery.None,
    };

    // 엔진이 죽으면 보던 영상으로 다시 띄운다. 띄우자마자 또 죽는 영상이면 되풀이하지 않는다.
    private static readonly TimeSpan EngineRecoveryInterval = TimeSpan.FromSeconds(10);
    private long? _lastEngineRecovery;

    private void OnWebViewProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (_disposed || !ReferenceEquals(sender, _webView))
            return;

        var recovery = GetRecovery(e.ProcessFailedKind);
        if (recovery == EngineRecovery.None)
            return;

        if (recovery == EngineRecovery.RestartEngine)
            CloseFailedEngine();

        if (_disposed || !_hasVideo || _pendingVideoPath is not { } path)
            return;

        if (_lastEngineRecovery is { } last && System.Diagnostics.Stopwatch.GetElapsedTime(last) < EngineRecoveryInterval)
            return;

        _lastEngineRecovery = System.Diagnostics.Stopwatch.GetTimestamp();

        // 이벤트 처리 중에는 새 컨트롤러를 만들지 않는다. 이 호출이 끝난 뒤에 띄운다.
        var version = _videoRequestVersion;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && version == _videoRequestVersion)
                _ = LoadVideoAsync(path);
        });
    }

    private void CloseFailedEngine()
    {
        _initGeneration++;
        if (_webView is not null)
        {
            _webView.ProcessFailed -= OnWebViewProcessFailed;
            _webView = null;
        }

        if (_controller is not null)
        {
            try
            {
                _controller.Close();
            }
            catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
            {
            }
            _controller = null;
        }

        _initializationTask = null;
        _statusText = "비디오 엔진이 중단되었습니다";
        InvalidateVisual();
    }

    private void UpdateBounds()
    {
        if (_controller is null)
            return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is not Visual topLevelVisual)
            return;

        var origin = this.TranslatePoint(new Point(0, 0), topLevelVisual);
        if (origin is null)
            return;

        // WebView2 HWND 는 Avalonia ClipToBounds 의 영향을 받지 않으므로,
        // 조상 ScrollViewer 뷰포트 및 창 클라이언트 영역과 교차한 사각형으로 직접 잘라낸다. (25-2)
        var visibleRect = new Rect(origin.Value, Bounds.Size);
        if (_ancestorScrollViewer is not null)
        {
            var scrollOrigin = _ancestorScrollViewer.TranslatePoint(new Point(0, 0), topLevelVisual);
            if (scrollOrigin is not null)
            {
                var scrollRect = new Rect(scrollOrigin.Value, _ancestorScrollViewer.Bounds.Size);
                visibleRect = visibleRect.Intersect(scrollRect);
            }
        }

        visibleRect = visibleRect.Intersect(new Rect(new Point(0, 0), topLevel.Bounds.Size));

        var scale = topLevel.RenderScaling;
        var isVisible = IsEffectivelyVisible && visibleRect.Width > 0 && visibleRect.Height > 0;
        var bounds = isVisible
            ? new DrawingRectangle(
                (int)Math.Round(visibleRect.X * scale),
                (int)Math.Round(visibleRect.Y * scale),
                Math.Max(1, (int)Math.Round(visibleRect.Width * scale)),
                Math.Max(1, (int)Math.Round(visibleRect.Height * scale)))
            : new DrawingRectangle(0, 0, 1, 1);

        // LayoutUpdated 는 창 어디서든 배치가 돌면 불린다. 바뀐 게 없으면 COM 호출을 보내지 않는다.
        if (bounds == _lastAppliedBounds && isVisible == _lastAppliedVisibility)
            return;

        _lastAppliedBounds = bounds;
        _lastAppliedVisibility = isVisible;

        try
        {
            _controller.IsVisible = isVisible;
            if (isVisible)
            {
                _controller.Bounds = bounds;
                _controller.NotifyParentWindowPositionChanged();
            }
        }
        catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
        {
            _controller = null;
            _webView = null;
        }
    }

    private DrawingRectangle? _lastAppliedBounds;
    private bool _lastAppliedVisibility;

    private void ExecuteVideoScript(string script)
    {
        if (!_hasVideo || _webView is null)
            return;

        try
        {
            var task = _webView.ExecuteScriptAsync(script);
            _ = task.ContinueWith(
                static t => _ = t.Exception,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
        }
        catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
        {
            // 컨트롤러 종료 중 스크립트 실패는 무시한다.
        }
    }

    private void MapVideoFolder(string filePath)
    {
        if (_webView is null)
            return;

        var directory = TryGetVideoFolder(filePath);
        if (directory is null)
            throw new DirectoryNotFoundException($"영상 폴더를 찾을 수 없습니다: {filePath}");

        _webView.SetVirtualHostNameToFolderMapping(
            PreviewHostName,
            directory,
            CoreWebView2HostResourceAccessKind.Allow);
    }

    // WebView2 에 매핑할 영상 폴더. 경로가 잘못됐거나 폴더가 사라졌으면 null.
    // SetVirtualHostNameToFolderMapping 은 없는 폴더에 ArgumentException 을 던진다.
    internal static string? TryGetVideoFolder(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return null;

        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory) ? directory : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
        {
            return null;
        }
    }

    private static string SetTimeScript(double seconds, double tolerance, bool play, double playbackRate)
    {
        var secondsText = seconds.ToString("0.###", CultureInfo.InvariantCulture);
        var toleranceText = tolerance.ToString("0.###", CultureInfo.InvariantCulture);
        var rateText = Math.Clamp(playbackRate, 0.05, 4.0).ToString("0.###", CultureInfo.InvariantCulture);
        var action = play ? "v.play().catch(()=>{});" : "v.pause();";
        return
            "(() => {" +
            "const v = document.getElementById('previewVideo');" +
            "if (!v) return;" +
            "v.playbackRate = " + rateText + ";" +
            "const t = " + secondsText + ";" +
            "if (Number.isFinite(v.duration) && t > v.duration) { v.pause(); return; }" +
            "if (Math.abs(v.currentTime - t) > " + toleranceText + ") v.currentTime = t;" +
            action +
            "})()";
    }

    private static string BuildVideoHtml(string filePath, double initialSeconds)
    {
        var fileName = Uri.EscapeDataString(Path.GetFileName(filePath));
        var uri = JsonSerializer.Serialize($"https://{PreviewHostName}/{fileName}");
        var initialSecondsText = Math.Max(0, initialSeconds).ToString("0.###", CultureInfo.InvariantCulture);
        return
            "<!doctype html><html><head><meta charset=\"utf-8\">" +
            "<style>html,body{margin:0;width:100%;height:100%;overflow:hidden;background:#0a0a0c}" +
            "video{width:100%;height:100%;object-fit:contain;background:#0a0a0c;display:block}" +
            "#msg{position:absolute;inset:0;display:flex;align-items:center;justify-content:center;color:#cfcfcf;" +
            "font:13px Inter,Arial,sans-serif;text-align:center;padding:14px;box-sizing:border-box}</style></head>" +
            "<body><video id=\"previewVideo\" src=" + uri + " muted playsinline preload=\"auto\"></video>" +
            "<div id=\"msg\">비디오 로딩 중</div><script>" +
            "const v=document.getElementById('previewVideo');const msg=document.getElementById('msg');" +
            "const initial=" + initialSecondsText + ";" +
            "v.addEventListener('loadedmetadata',()=>{msg.style.display='none';try{v.currentTime=initial;}catch(e){}});" +
            "v.addEventListener('canplay',()=>{msg.style.display='none';});" +
            "v.addEventListener('error',()=>{msg.textContent='이 비디오 형식/코덱은 현재 프리뷰에서 지원되지 않습니다. MP4(H.264) 또는 WebM을 권장합니다.';});" +
            "</script></body></html>";
    }

    private static string BuildEmptyHtml() =>
        "<!doctype html><html><head><meta charset=\"utf-8\">" +
        "<style>html,body{margin:0;width:100%;height:100%;background:#0a0a0c}</style></head><body></body></html>";
}
