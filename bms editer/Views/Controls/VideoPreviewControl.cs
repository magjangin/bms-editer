using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using bms_editer.Services;
using Microsoft.Web.WebView2.Core;
using DrawingColorTranslator = System.Drawing.ColorTranslator;
using DrawingRectangle = System.Drawing.Rectangle;

namespace bms_editer.Views.Controls;

public sealed partial class VideoPreviewControl : Control, IDisposable
{
    private const string PreviewHostName = "bms-video-preview.local";

    private static readonly IBrush BackgroundBrush = new SolidColorBrush(Color.FromRgb(10, 10, 12)).ToImmutable();
    private static readonly IBrush StatusTextBrush = new SolidColorBrush(Color.FromArgb(150, 210, 210, 210)).ToImmutable();
    private static readonly Typeface StatusTypeface = new("Inter, Arial, sans-serif");

    private CoreWebView2Controller? _controller;
    private CoreWebView2? _webView;
    private Task? _initializationTask;
    private string? _pendingVideoPath;
    private bool _hasVideo;
    private bool _isPlaying;
    private double _lastRequestedSeconds;
    private string _statusText = "VIDEO";
    private string? _cachedStatusText;
    private FormattedText? _cachedStatusFormattedText;
    private int _videoRequestVersion;

    private ScrollViewer? _ancestorScrollViewer;
    private TopLevel? _attachedTopLevel;
    private Window? _attachedWindow;

    public VideoPreviewControl()
    {
        ClipToBounds = true;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(BackgroundBrush, new Rect(Bounds.Size));
        if (!_hasVideo || _webView is null)
        {
            if (_cachedStatusFormattedText is null || _cachedStatusText != _statusText)
            {
                _cachedStatusText = _statusText;
                _cachedStatusFormattedText = new FormattedText(
                    _statusText,
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    StatusTypeface,
                    13,
                    StatusTextBrush);
            }

            var text = _cachedStatusFormattedText;
            context.DrawText(text, new Point((Bounds.Width - text.Width) / 2, (Bounds.Height - text.Height) / 2));
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // 떼어냈다가 다시 붙이면 새로 만든다. 예전에는 Dispose 표시가 영영 남아서
        // 다시 붙인 컨트롤에서는 영상이 다시는 뜨지 않았다. 새 컨트롤러가 크기를 받도록 기록도 비운다.
        _disposed = false;
        _lastAppliedBounds = null;

        LayoutUpdated += OnLayoutUpdated;

        _ancestorScrollViewer = this.FindAncestorOfType<ScrollViewer>();
        if (_ancestorScrollViewer is not null)
            _ancestorScrollViewer.ScrollChanged += OnAncestorScrollChanged;

        _attachedTopLevel = TopLevel.GetTopLevel(this);
        if (_attachedTopLevel is not null)
            _attachedTopLevel.ScalingChanged += OnScalingChanged;

        _attachedWindow = _attachedTopLevel as Window;
        if (_attachedWindow is not null)
            _attachedWindow.PositionChanged += OnWindowPositionChanged;

        _ = EnsureWebViewAsync();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LayoutUpdated -= OnLayoutUpdated;

        if (_ancestorScrollViewer is not null)
        {
            _ancestorScrollViewer.ScrollChanged -= OnAncestorScrollChanged;
            _ancestorScrollViewer = null;
        }

        if (_attachedTopLevel is not null)
        {
            _attachedTopLevel.ScalingChanged -= OnScalingChanged;
            _attachedTopLevel = null;
        }

        if (_attachedWindow is not null)
        {
            _attachedWindow.PositionChanged -= OnWindowPositionChanged;
            _attachedWindow = null;
        }

        Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    public async void LoadVideo(string filePath) => await LoadVideoAsync(filePath);

    // 예외를 밖으로 내보내지 않는다. async void 인 LoadVideo 와 엔진 재시작이 같이 쓴다.
    private async Task LoadVideoAsync(string filePath)
    {
        var version = ++_videoRequestVersion;
        _pendingVideoPath = filePath;
        _hasVideo = true;
        _statusText = "비디오 로딩 중";
        InvalidateVisual();

        try
        {
            await EnsureWebViewAsync();
            if (_disposed || version != _videoRequestVersion)
                return;

            if (_webView is null)
            {
                _statusText = "비디오 엔진 초기화 실패";
                InvalidateVisual();
                return;
            }

            MapVideoFolder(filePath);
            _webView.NavigateToString(BuildVideoHtml(filePath, _lastRequestedSeconds));
            UpdateBounds();

            // 재생 중에 불렸으면(엔진 재시작, 재생 중 영상 교체) 멈추지 않고 지금 커서 자리에서 이어 튼다.
            if (_isPlaying)
                PlayFrom(_lastRequestedSeconds);
            else
                PauseAt(_lastRequestedSeconds);
        }
        catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
        {
            _statusText = "비디오 로드 오류";
            InvalidateVisual();
        }
        catch (Exception ex)
        {
            // async void 로 불리므로 여기서 새면 앱 전체 오류 창으로 번진다. 영상은 덤이므로 기록만 남기고
            // 편집은 계속하게 한다. (경로 문자·권한·WebView2 런타임 갱신 직후의 낯선 예외 등)
            ErrorLog.Write(ex, "영상 불러오기");
            _statusText = "비디오 로드 오류";
            InvalidateVisual();
        }
    }

    public async void ClearVideo()
    {
        var version = ++_videoRequestVersion;
        _pendingVideoPath = null;
        _hasVideo = false;
        _isPlaying = false;
        _statusText = "VIDEO";
        InvalidateVisual();

        try
        {
            await EnsureWebViewAsync();
            if (_disposed || version != _videoRequestVersion)
                return;

            _webView?.NavigateToString(BuildEmptyHtml());
        }
        catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
        {
            // 컨트롤러가 이미 닫힌 경우 무시한다.
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex, "영상 비우기");
        }
    }

    private double _playbackRate = 1.0;

    public void SetPlaybackRate(double rate)
    {
        _playbackRate = double.IsFinite(rate) ? Math.Clamp(rate, 0.05, 4.0) : 1.0;
        var rateText = _playbackRate.ToString("0.###", CultureInfo.InvariantCulture);
        ExecuteVideoScript($"(() => {{ const v = document.getElementById('previewVideo'); if (v) v.playbackRate = {rateText}; }})()");
    }

    public void PlayFrom(double seconds)
    {
        _isPlaying = true;
        _lastSyncedSeconds = double.NegativeInfinity;
        _lastRequestedSeconds = double.IsFinite(seconds) ? Math.Max(0, seconds) : 0.0;
        ExecuteVideoScript(SetTimeScript(_lastRequestedSeconds, 0.12, play: true, _playbackRate));
    }

    public void PauseAt(double seconds)
    {
        _isPlaying = false;
        _lastSyncedSeconds = double.NegativeInfinity;
        _lastRequestedSeconds = double.IsFinite(seconds) ? Math.Max(0, seconds) : 0.0;
        ExecuteVideoScript(SetTimeScript(_lastRequestedSeconds, 0.06, play: false, _playbackRate));
    }

    // 마지막으로 WebView2 에 실제로 보낸 시각. 너무 자주 보내지 않으려고 기억해 둔다.
    private double _lastSyncedSeconds = double.NegativeInfinity;

    // 재생 중 커서 위치가 바뀔 때마다 불린다(33ms마다, 초당 30번).
    //
    // 예전에는 그때마다 ExecuteScriptAsync 를 보내서 초당 30번 IPC 왕복이 돌았다.
    // 오차 검사는 어차피 JS 안에서 하므로 **보낼 필요 없는 호출까지 전부 나갔다.**
    // 0.2초에 한 번이면 영상 동기화에 충분하다.
    private const double VideoSyncIntervalSeconds = 0.2;

    public void SyncTo(double seconds)
    {
        _lastRequestedSeconds = double.IsFinite(seconds) ? Math.Max(0, seconds) : 0.0;

        // 영상이 없으면 스크립트 문자열을 만들 필요도 없다. 재생 중 매 프레임 불리는 자리다.
        if (!_hasVideo || _webView is null)
            return;

        // 뒤로 감았거나(스크럽) 충분히 시간이 지났을 때만 보낸다.
        if (Math.Abs(_lastRequestedSeconds - _lastSyncedSeconds) < VideoSyncIntervalSeconds)
            return;

        _lastSyncedSeconds = _lastRequestedSeconds;

        if (_isPlaying)
            ExecuteVideoScript(SetTimeScript(_lastRequestedSeconds, 0.25, play: true, _playbackRate));
        else
            ExecuteVideoScript(SetTimeScript(_lastRequestedSeconds, 0.06, play: false, _playbackRate));
    }

    // 이미 떼어냈는지. 초기화가 끝나기 전에 떼어내면 이 표시를 보고 바로 정리한다.
    //
    // 예전에는 Dispose 가 먼저 돌고 뒤늦게 CreateCoreWebView2ControllerAsync 가 완료되면
    // _controller 에 살아 있는 컨트롤러가 대입되고 아무도 Close() 하지 않았다.
    // WebView2 프로세스가 그대로 남았다.
    private bool _disposed;

    public void Dispose()
    {
        _disposed = true;
        _initGeneration++;
        _initializationTask = null;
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
                // 종료 중 WebView2 COM 해제 오류는 무시한다.
            }
            _controller = null;
        }
    }
}
