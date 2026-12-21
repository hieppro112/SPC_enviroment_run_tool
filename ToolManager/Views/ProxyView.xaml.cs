using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ToolManager.Models;
using ToolManager.Services;

namespace ToolManager.Views;

/// <summary>1 dòng trong bảng tên miền.</summary>
public sealed class ProxySiteItem : ObservableObject
{
    public required ProxySite Site { get; init; }
    public string Url => $"https://{Site.Domain}";
    public string Target => $"127.0.0.1:{Site.Port}";

    private string _status = "Đang kiểm tra...";
    public string Status { get => _status; set => SetField(ref _status, value); }

    private bool _isWarning;
    public bool IsWarning { get => _isWarning; set => SetField(ref _isWarning, value); }
}

/// <summary>Tab Tên miền (bản thử): mở web bằng https://ten.localhost qua Caddy, chỉ trên máy này.</summary>
public partial class ProxyView : UserControl
{
    public ObservableCollection<ProxySiteItem> Sites { get; } = new();

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private ProxySettings _settings = new();
    private IList<ToolRunner> _runners = Array.Empty<ToolRunner>();
    private Action _saveTools = () => { };
    private Action<ToolRunner> _navigateToTool = _ => { };
    private bool _refreshing;
    private bool _applying;

    public ProxyView()
    {
        InitializeComponent();
        DataContext = this;
        _timer.Tick += async (_, _) => await RefreshAsync();
    }

    /// <summary>Gọi 1 lần từ MainWindow.</summary>
    public void Initialize(IList<ToolRunner> runners, Action saveTools, Action<ToolRunner> navigateToTool)
    {
        _runners = runners;
        _saveTools = saveTools;
        _navigateToTool = navigateToTool;
        _settings = ConfigStore.LoadProxySettings();
        CaddyPathBox.Text = _settings.CaddyPath;
        foreach (var s in _settings.Sites) Sites.Add(new ProxySiteItem { Site = s });
        UpdateButtons();
    }

    public async void Activate()
    {
        _timer.Start();
        await RefreshAsync();
    }

    public void Deactivate() => _timer.Stop();

    private ToolRunner? Caddy => _runners.FirstOrDefault(r => r.Config.Id == ProxyService.ToolId);

    // ================== Trạng thái ==================

    private void UpdateButtons()
    {
        var caddy = Caddy;
        CaddyStatus.Content = caddy;
        CaddyStatus.Visibility = LogButton.Visibility = caddy != null ? Visibility.Visible : Visibility.Collapsed;
        StopButton.IsEnabled = caddy?.CanStop == true && !_applying;
        ApplyButton.IsEnabled = !_applying && _settings.CaddyPath.Length > 0;
        EmptyText.Visibility = Sites.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task RefreshAsync()
    {
        UpdateButtons();
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            var snap = await Task.Run(PortService.TakeSnapshot);
            foreach (var item in Sites)
            {
                var listeners = snap.Listeners.Where(l => l.Port == item.Site.Port).ToList();
                var open = listeners.Any(l => !ProxyService.IsLoopback(l.Address));
                item.IsWarning = listeners.Count == 0 || open;
                item.Status = listeners.Count == 0 ? "Chưa chạy: không có app nào mở port này"
                    : open ? $"Đang chạy, nhưng web này tự nghe trên mạng: máy khác có thể vào thẳng port {item.Site.Port} nếu firewall cho phép"
                    : "Đang chạy, chỉ nghe trên máy này";
            }
            StopIfExposed(snap);
        }
        catch
        {
            // Không đọc được bảng port: lần sau thử lại
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>Lớp an toàn cuối: Caddy mà nghe ở địa chỉ ngoài 127.0.0.1 (vd Caddyfile bị sửa tay) thì dừng ngay.</summary>
    private bool StopIfExposed(PortSnapshot snap)
    {
        if (Caddy is not { Pid: { } pid } caddy) return false;
        var exposed = snap.Listeners.FirstOrDefault(l => snap.IsInTree(l.Pid, pid) && !ProxyService.IsLoopback(l.Address));
        if (exposed == null) return false;
        caddy.Stop();
        var message = $"Đã dừng Caddy: đang nghe ở {exposed.Address}:{exposed.Port}, không phải chỉ máy này. Bấm Áp dụng để tạo lại cấu hình.";
        caddy.Note(message);
        ShowMessage(message, "DangerTextBrush");
        return true;
    }

    private void ShowMessage(string text, string brush)
    {
        MessageText.Text = text;
        MessageText.Foreground = (Brush)FindResource(brush);
    }

    // ================== Danh sách ==================

    private bool SaveSettings()
    {
        try
        {
            _settings.Sites = Sites.Select(s => s.Site).ToList();
            ConfigStore.SaveProxySettings(_settings);
            return true;
        }
        catch (Exception ex)
        {
            ShowMessage($"Không lưu được domains.json: {ex.Message}", "DangerTextBrush");
            return false;
        }
    }

    private void AddBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Add_Click(sender, e);
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var domain = ProxyService.NormalizeDomain(DomainBox.Text, out var error);
        if (domain == null) { ShowMessage(error!, "DangerTextBrush"); DomainBox.Focus(); return; }
        if (!int.TryParse(PortBox.Text.Trim(), out var port))
        {
            ShowMessage("Port phải là số.", "DangerTextBrush");
            PortBox.Focus();
            return;
        }

        var site = new ProxySite { Domain = domain, Port = port };
        if (ProxyService.Validate(Sites.Select(s => s.Site).Append(site).ToList()) is { } invalid)
        {
            ShowMessage(invalid, "DangerTextBrush");
            return;
        }

        Sites.Add(new ProxySiteItem { Site = site });
        if (!SaveSettings()) return;
        DomainBox.Text = PortBox.Text = "";
        ShowMessage($"Đã thêm {domain}. Bấm Áp dụng để dùng.", "AccentBrush");
        await RefreshAsync();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ProxySiteItem item) return;
        if (MessageBox.Show($"Xóa tên miền {item.Site.Domain}?\n(Web ở port {item.Site.Port} không bị ảnh hưởng.)", "Tool Manager",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Sites.Remove(item);
        if (SaveSettings()) ShowMessage($"Đã xóa {item.Site.Domain}. Bấm Áp dụng để có hiệu lực.", "AccentBrush");
        UpdateButtons();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ProxySiteItem item) return;
        // domains.json có thể bị sửa tay: chỉ mở địa chỉ đã kiểm tra
        if (ProxyService.Validate(new[] { item.Site }) is { } error) { ShowMessage(error, "DangerTextBrush"); return; }
        Process.Start(new ProcessStartInfo(item.Url) { UseShellExecute = true });
    }

    // ================== Caddy ==================

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Chọn caddy.exe", Filter = "Caddy (*.exe)|*.exe" };
        if (File.Exists(_settings.CaddyPath)) dlg.InitialDirectory = Path.GetDirectoryName(_settings.CaddyPath);
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
        _settings.CaddyPath = CaddyPathBox.Text = dlg.FileName;
        SaveSettings();
        UpdateButtons();
    }

    private void ViewLog_Click(object sender, RoutedEventArgs e)
    {
        if (Caddy is { } caddy) _navigateToTool(caddy);
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        Caddy?.Stop();
        UpdateButtons();
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_applying) return;
        _applying = true;
        UpdateButtons();
        try
        {
            await ApplyAsync();
        }
        catch (Exception ex)
        {
            ShowMessage($"Không áp dụng được: {ex.Message}", "DangerTextBrush");
        }
        finally
        {
            _applying = false;
            await RefreshAsync();
        }
    }

    private async Task ApplyAsync()
    {
        var sites = Sites.Select(s => s.Site).ToList();
        if (sites.Count == 0)
        {
            Caddy?.Stop();
            ShowMessage("Không có tên miền nào nên Caddy đã dừng.", "TextMutedBrush");
            return;
        }

        var conflicts = PortService.FindConflicts(new[] { ProxyService.HttpsPort }, Caddy?.Pid);
        if (conflicts.Count > 0)
        {
            ShowMessage($"{conflicts[0].Message}. Caddy cần port này.", "DangerTextBrush");
            return;
        }

        ShowMessage("Đang kiểm tra cấu hình...", "TextMutedBrush");
        if (await ProxyService.WriteConfigAsync(_settings.CaddyPath, sites) is { } error)
        {
            ShowMessage(error, "DangerTextBrush");
            return;
        }

        var caddy = Caddy;
        var cfg = ProxyService.BuildToolConfig(_settings.CaddyPath, caddy?.Config);
        if (caddy == null)
        {
            caddy = new ToolRunner(cfg, Dispatcher);
            _runners.Add(caddy);
        }
        else caddy.Config = cfg;
        _saveTools();

        var oldPid = caddy.Pid;
        caddy.ResetErrorRestartLimit();
        caddy.Restart();

        // Chờ Caddy mở port rồi xác nhận nó chỉ nghe trên máy này
        for (int i = 0; i < 20; i++)
        {
            await Task.Delay(500);
            if (caddy.Pid is not { } pid || pid == oldPid) continue;
            var snap = await Task.Run(PortService.TakeSnapshot);
            if (StopIfExposed(snap)) return;
            if (!snap.Listeners.Any(l => l.Port == ProxyService.HttpsPort && snap.IsInTree(l.Pid, pid))) continue;
            ShowMessage("Đã áp dụng. Caddy chỉ nghe 127.0.0.1. Trình duyệt sẽ cảnh báo chứng chỉ vì bản thử không cài chứng chỉ vào Windows.",
                "SuccessTextBrush");
            return;
        }
        ShowMessage("Caddy chưa mở được port 443 sau 10 giây. Bấm Xem log để kiểm tra.", "DangerTextBrush");
    }
}
