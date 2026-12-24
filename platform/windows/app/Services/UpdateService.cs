using System.ComponentModel;
using System.IO;
using Velopack;
using Velopack.Sources;

namespace Key84.Services;

/// <summary>
/// Checks for, downloads and applies updates (Velopack). Counterpart of
/// UpdaterController.swift (Sparkle) on macOS.
///
/// Only an installed copy can update itself. A copy run straight from a folder
/// (a developer build, the CI artifact) says so instead of pretending to check.
/// </summary>
public sealed class UpdateService : INotifyPropertyChanged
{
    /// <summary>
    /// A fixed GitHub release whose assets are the update feed. Not "latest":
    /// the repository's latest release is often a macOS one.
    /// </summary>
    public const string DefaultFeed = "https://github.com/nghialuong/84Key/releases/download/windows-feed/";

    private readonly UpdateManager? _manager;
    private UpdateInfo? _downloaded;
    private bool _busy;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Called right before the app is replaced and restarted.</summary>
    public Action? BeforeRestart { get; set; }

    public bool IsInstalled => _manager?.IsInstalled == true;
    public string Status { get; private set; }
    public bool CanCheck => IsInstalled && !_busy && _downloaded is null;
    public bool CanApply => _downloaded is not null && !_busy;
    /// <summary>Offer "check" only while there is nothing downloaded to install.</summary>
    public bool ShowCheck => IsInstalled && _downloaded is null;
    public string? PendingVersion => _downloaded?.TargetFullRelease.Version.ToString();

    public UpdateService()
    {
        try
        {
            // KEY84_UPDATE_FEED points at another feed (a folder or a URL), to
            // rehearse an update without publishing anything.
            string feed = Environment.GetEnvironmentVariable("KEY84_UPDATE_FEED") is { Length: > 0 } custom
                ? custom
                : DefaultFeed;
            IUpdateSource source = feed.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? new SimpleWebSource(feed)
                : new SimpleFileSource(new DirectoryInfo(feed));
            _manager = new UpdateManager(source);
        }
        catch (Exception)
        {
            _manager = null;
        }
        Status = IsInstalled
            ? "Bấm để kiểm tra bản mới."
            : "Bản này chạy trực tiếp từ thư mục nên không tự cập nhật. Hãy cài 84Key bằng bộ cài để nhận bản mới.";
    }

    /// <summary>Look for a newer version and, if there is one, download it.</summary>
    public async Task CheckAsync()
    {
        if (_manager is null || !CanCheck) return;
        Set(busy: true, "Đang kiểm tra…");
        try
        {
            UpdateInfo? update = await _manager.CheckForUpdatesAsync();
            if (update is null)
            {
                Set(busy: false, "Bạn đang dùng bản mới nhất.");
                return;
            }
            string version = update.TargetFullRelease.Version.ToString();
            Set(busy: true, $"Đang tải bản {version}…");
            await _manager.DownloadUpdatesAsync(update);
            _downloaded = update;
            Set(busy: false, $"Bản {version} đã sẵn sàng. Khởi động lại 84Key để cập nhật.");
        }
        catch (Exception)
        {
            // No network, feed not reachable, download interrupted: all the user
            // can do is try again later.
            Set(busy: false, "Không kiểm tra được bản mới. Hãy kiểm tra kết nối mạng rồi thử lại.");
        }
    }

    /// <summary>Install the downloaded update and start the new version.</summary>
    public void ApplyAndRestart()
    {
        if (_manager is null || _downloaded is null) return;
        BeforeRestart?.Invoke();
        _manager.ApplyUpdatesAndRestart(_downloaded);
    }

    private void Set(bool busy, string status)
    {
        _busy = busy;
        Status = status;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
