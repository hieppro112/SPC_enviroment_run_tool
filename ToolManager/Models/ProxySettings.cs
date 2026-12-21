namespace ToolManager.Models;

/// <summary>Cấu hình tab Tên miền, được lưu vào domains.json.</summary>
public class ProxySettings
{
    /// <summary>Đường dẫn caddy.exe do người dùng tự tải và chọn.</summary>
    public string CaddyPath { get; set; } = "";

    public List<ProxySite> Sites { get; set; } = new();
}

/// <summary>1 tên miền chuyển tiếp tới 1 web trên máy này.</summary>
public class ProxySite
{
    public string Domain { get; set; } = "";

    /// <summary>Port của web trên 127.0.0.1.</summary>
    public int Port { get; set; }
}
