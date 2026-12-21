using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ToolManager.Models;

namespace ToolManager.Services;

/// <summary>
/// Tạo cấu hình Caddy cho tab Tên miền.
/// BẢN THỬ: luôn chỉ nghe 127.0.0.1 và chỉ nhận tên *.localhost, không có tùy chọn mở ra mạng.
/// </summary>
public static partial class ProxyService
{
    public const string ToolId = "caddy-proxy";
    public const int HttpsPort = 443;
    private const string Suffix = ".localhost";

    public static string Folder => Path.Combine(ConfigStore.BaseDir, "caddy");
    public static string CaddyfilePath => Path.Combine(Folder, "Caddyfile");

    // Mỗi nhãn: chữ thường, số, gạch ngang. Chặn luôn khoảng trắng, ngoặc, xuống dòng (chèn thêm cấu hình Caddy).
    [GeneratedRegex(@"\A([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+localhost\z")]
    private static partial Regex DomainRegex();

    /// <summary>"Kho" hoặc "kho.localhost" => "kho.localhost". null + error nếu không hợp lệ.</summary>
    public static string? NormalizeDomain(string text, out string? error)
    {
        error = null;
        var d = text.Trim().ToLowerInvariant();
        if (d.Length == 0) { error = "Chưa nhập tên miền."; return null; }
        if (!d.Contains('.') && d != "localhost") d += Suffix;
        if (d.Length <= 253 && DomainRegex().IsMatch(d)) return d;
        error = "Bản thử chỉ nhận tên dạng ten.localhost (chữ không dấu, số, dấu gạch ngang).";
        return null;
    }

    /// <summary>Kiểm tra lại toàn bộ danh sách (domains.json có thể bị sửa tay). null = hợp lệ.</summary>
    public static string? Validate(IReadOnlyCollection<ProxySite> sites)
    {
        foreach (var s in sites)
        {
            if (NormalizeDomain(s.Domain, out var error) != s.Domain)
                return $"Tên miền “{s.Domain}”: {error ?? "phải viết thường, đủ đuôi .localhost."}";
            if (s.Port is < 1 or > 65535 || s.Port == HttpsPort)
                return $"Port {s.Port} của {s.Domain} không hợp lệ.";
        }
        var dup = sites.GroupBy(s => s.Domain).FirstOrDefault(g => g.Count() > 1);
        return dup == null ? null : $"Tên miền {dup.Key} bị trùng.";
    }

    public static string BuildCaddyfile(IReadOnlyCollection<ProxySite> sites, string dataDir)
    {
        if (Validate(sites) is { } error) throw new ArgumentException(error);
        if (dataDir.IndexOfAny(new[] { '"', '{', '}', '\r', '\n' }) >= 0)
            throw new ArgumentException("Đường dẫn thư mục Tool Manager có ký tự { } không dùng được cho Caddy.");

        var sb = new StringBuilder();
        sb.Append($$"""
            # Tool Manager tự tạo, bấm Áp dụng ở tab Tên miền sẽ ghi đè file này.
            {
            	# Chỉ máy này truy cập được
            	default_bind 127.0.0.1
            	# Không mở cổng điều khiển của Caddy
            	admin off
            	persist_config off
            	# Không cài chứng chỉ gốc vào Windows
            	skip_install_trust
            	# Không mở thêm port 80
            	auto_https disable_redirects
            	storage file_system "{{dataDir.Replace('\\', '/')}}"
            	servers {
            		protocols h1 h2
            	}
            }

            """);

        foreach (var s in sites)
        {
            sb.Append($$"""

                https://{{s.Domain}} {
                	# Chứng chỉ tự tạo, không liên hệ dịch vụ ngoài Internet
                	tls internal
                	@ngoai not remote_ip 127.0.0.1
                	abort @ngoai
                	reverse_proxy 127.0.0.1:{{s.Port}}
                }

                """);
        }
        return sb.ToString().Replace("\r\n", "\n");
    }

    /// <summary>
    /// Ghi cấu hình ra file tạm, nhờ Caddy kiểm tra, đúng mới thay file đang dùng.
    /// null = thành công, ngược lại là lý do lỗi (file đang dùng không đổi).
    /// </summary>
    public static async Task<string?> WriteConfigAsync(string caddyPath, IReadOnlyCollection<ProxySite> sites)
    {
        if (!File.Exists(caddyPath)) return "Không tìm thấy caddy.exe. Hãy chọn lại file.";

        var temp = CaddyfilePath + ".new";
        try
        {
            Directory.CreateDirectory(Folder);
            await File.WriteAllTextAsync(temp, BuildCaddyfile(sites, Path.Combine(Folder, "data")), new UTF8Encoding(false));

            var psi = new ProcessStartInfo(caddyPath)
            {
                WorkingDirectory = Folder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var a in new[] { "validate", "--config", temp, "--adapter", "caddyfile" }) psi.ArgumentList.Add(a);

            using var p = Process.Start(psi)!;
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            try
            {
                await p.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                p.Kill(entireProcessTree: true);
                return "Caddy kiểm tra cấu hình quá 20 giây nên đã dừng.";
            }

            var output = await stdout + "\n" + await stderr;
            if (p.ExitCode != 0)
            {
                var last = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
                return $"Caddy báo cấu hình lỗi: {last ?? $"mã {p.ExitCode}"}";
            }

            File.Move(temp, CaddyfilePath, overwrite: true);
            return null;
        }
        catch (Exception ex)
        {
            return $"Không tạo được cấu hình: {ex.Message}";
        }
        finally
        {
            try { File.Delete(temp); } catch { /* lần sau ghi đè */ }
        }
    }

    /// <summary>Cấu hình tool Caddy. Giữ lại lựa chọn tự chạy của người dùng nếu tool đã có.</summary>
    public static ToolConfig BuildToolConfig(string caddyPath, ToolConfig? existing)
    {
        var cfg = existing?.Clone() ?? new ToolConfig { Id = ToolId, Name = "Caddy (tên miền)" };
        cfg.ExePath = caddyPath;
        cfg.Arguments = $"run --config \"{CaddyfilePath}\" --adapter caddyfile";
        cfg.WorkingDirectory = Folder;
        cfg.Ports = new List<int> { HttpsPort };
        cfg.HideWindow = true;
        cfg.OutputEncoding = "utf-8";
        cfg.RestartOnError = false; // web phía sau tắt thì Caddy cũng ghi lỗi, restart Caddy không giúp được
        cfg.StderrIsLog = true;
        return cfg;
    }

    /// <summary>"127.0.0.1" / "[::1]" (định dạng của PortSnapshot) => true.</summary>
    public static bool IsLoopback(string address) =>
        IPAddress.TryParse(address.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip);
}
