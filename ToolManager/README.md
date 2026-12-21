# Tool Manager

App WPF (.NET 8) quản lý nhiều tool console trong một cửa sổ: thêm tool (tên + file exe), bấm Start / Stop / Restart, xem log, tự chạy lại khi tool crash.

![Màn hình chính](docs/screenshot-main.png)

![Form thêm / sửa tool](docs/screenshot-edit.png)

![Tab Ports](docs/screenshot-ports.png)

## Chạy

- Bản build sẵn: `publish\ToolManager.exe` (máy cần cài **.NET 8 Desktop Runtime**).
- Copy `ToolManager.exe` vào một thư mục cố định, ví dụ `E:\Source\ToolManager\`. Các file `tools.json` và `logs\` sẽ được tạo cạnh file exe.
- Tự chạy khi đăng nhập Windows: nhấn `Win + R`, gõ `shell:startup`, rồi tạo shortcut tới `ToolManager.exe` trong thư mục vừa mở. Các tool có tích "Tự chạy khi mở Tool Manager" sẽ tự start theo.

## Chức năng

| Chức năng | Ghi chú |
|---|---|
| Thêm / Sửa / Xóa tool | Double-click vào dòng để sửa. Xóa chỉ bỏ khỏi danh sách, không xóa exe hay log |
| Start / Stop / Restart | Stop sẽ kill cả tiến trình con của tool |
| Start / Stop tất cả | Trên thanh công cụ |
| Log | Hiển thị 2000 dòng gần nhất. Tô màu error, warn và thông báo hệ thống (`>>>`). Chọn dòng rồi Ctrl+C để copy |
| File log | `logs\<tên tool>\yyyy-MM-dd.log`, tự xóa file cũ hơn 30 ngày |
| Phát hiện lỗi trong log | Tool vẫn chạy nhưng log có lỗi thì hiện badge đỏ **"N lỗi"** cạnh trạng thái. Bấm vào badge để nhảy tới dòng lỗi gần nhất và đánh dấu đã xem. Dòng lỗi gồm: bắt đầu bằng `fail:` / `crit:` / `error:`, output stderr, có `Unhandled exception` hoặc `XxxException:`. Các dòng lỗi liền nhau trong 3 giây (stack trace) tính là 1 lỗi. Quy tắc nằm ở `ToolRunner.IsErrorLine` |
| Tự restart khi log có lỗi | Bật trong form Sửa tool, đặt số lỗi để restart (mặc định 1). Tool Manager chờ stack trace ghi xong (3 giây không có dòng lỗi mới) rồi mới dừng tool, sau đó chờ "N giây trước khi chạy lại" rồi start. Tối đa **3 lần trong 10 phút**; quá giới hạn thì chỉ báo lỗi, tool vẫn chạy. Bấm Start/Restart bằng tay sẽ tính lại giới hạn từ đầu |
| Tự chạy lại | Khi tool tự thoát thì chạy lại sau N giây. Nếu tool tắt **5 lần liên tiếp trong vòng 30 giây** sau khi chạy thì ngừng tự chạy lại để tránh vòng lặp |
| Chống tool "mồ côi" | Nếu Tool Manager bị tắt đột ngột (crash, End task) thì toàn bộ tool cũng dừng theo (Windows Job Object) |
| Chạy 1 bản duy nhất | Mở Tool Manager lần 2 từ cùng thư mục sẽ bị chặn |
| Port của tool | Khai báo trong form Sửa (vd `5044` hoặc `5044, 5045`). Khi bấm Start / Restart / Start tất cả mà port đang bị app khác chiếm hoặc nằm trong dải Windows giữ chỗ thì hỏi có chạy tiếp không. Tự chạy lại thì chỉ ghi cảnh báo vào log |

## Tab Ports

Chỉ xem port **trên máy đang chạy Tool Manager** (muốn xem server khác thì chạy Tool Manager trên server đó). Chỉ TCP. Tự làm mới mỗi 5 giây khi đang mở tab, chuyển tab không ảnh hưởng tool đang chạy.

| Khu vực | Ghi chú |
|---|---|
| Port trống có thể dùng ngay | 20 port nhỏ nhất còn trống trong khoảng port (mặc định `5000-5999`, nhập được nhiều khoảng). Đã loại: port < 1024, port đang mở, dải Windows giữ chỗ, port khai báo cho tool (kể cả tool đang tắt), port đặt trước. "Trống" = không có trong bảng port đang mở **và** bind thử thành công. Chỉ bind, không listen nên Windows Firewall không hỏi quyền. Nút: Copy port, Copy URL `http://<IP máy>:<port>`, Đặt trước |
| Kiểm tra nhanh 1 port | Gõ số port: Trống / Bận bởi app nào (PID, IP, có phải tool của Tool Manager) / Windows giữ chỗ / Đã đặt trước / Đã khai báo cho tool |
| Port đã đặt trước | Ghi chú port dành cho app nào, lưu trong `ports.json` cạnh exe |
| Dải Windows giữ chỗ | Hyper-V / WSL / Docker giữ cả dải port, không app nào mở được dù không ai dùng (`netsh int ipv4 show excludedportrange protocol=tcp`) |
| Port đang bị chiếm | Port, IP, app, PID, đường dẫn exe, đánh dấu tool của Tool Manager. Nút: mở thư mục exe, xem tool ở tab Tools, kết thúc app (hỏi xác nhận; tool của Tool Manager thì dừng qua Tool Manager; chặn tiến trình hệ thống / bảo mật / app trong thư mục Windows) |

Chạy bằng quyền thường: app chạy bằng admin/SYSTEM chỉ hiện tên, không có đường dẫn exe và không kết thúc được. PID 4 "System" thường là HTTP.sys (IIS hoặc app dùng http.sys).

### Web trên máy này (đọc từ SQL Server)

![Cấu hình database](docs/screenshot-webdb.png)

- Một bảng **Tên web + URL** trên SQL Server dùng chung cho mọi server. Script tạo bảng + dữ liệu mẫu: [docs/web-registry.sql](docs/web-registry.sql) (hoặc nút "Copy script tạo bảng" trong form cấu hình).
- Tab Ports > **Web trên máy này**: chỉ hiện web có IP / tên máy trong URL trùng với máy đang chạy Tool Manager (so với mọi IP của máy). Mỗi web hiện port, trạng thái **Đang chạy / Không chạy** (port có app nào đang mở không), app đang mở port (đánh dấu nếu là tool của Tool Manager). Nút: mở web bằng trình duyệt, copy URL, xem tool.
- Không có web nào khớp: báo "Không có web nào trên máy này". Chưa cấu hình / lỗi kết nối: hiện thông báo + nút "Cấu hình database".
- Port của web trên máy này (kể cả web đang tắt) **không được gợi ý là port trống**.
- Đọc database khi mở tab Ports, sau đó tối đa 60 giây / lần (bấm "Tải lại" để đọc ngay).
- Cấu hình: nút **Cấu hình database**. Nên dùng **tài khoản Windows** (không lưu mật khẩu, tài khoản cần quyền `SELECT` trên bảng). Dùng tài khoản SQL thì mật khẩu không hiện lại trên form; chuỗi kết nối lưu trong `ports.json` đã **mã hóa Windows DPAPI** (chỉ tài khoản Windows đó trên máy đó giải mã được; copy `ports.json` sang máy khác phải cấu hình lại).
- Câu truy vấn mặc định `SELECT Name, Url FROM dbo.ToolManagerWebRegistry WHERE IsActive = 1`, sửa được. Bảng có tên cột khác thì dùng `AS Name`, `AS Url`.

## Tab Tên miền (bản thử)

Mở web bằng `https://kho.localhost` thay cho `http://localhost:5050`, qua [Caddy](https://caddyserver.com) chạy như 1 tool. **Chỉ máy này truy cập được.**

1. Tự tải `caddy.exe` (Windows amd64) từ trang chính thức, bấm **Chọn caddy.exe**.
2. Nhập tên + port của web, bấm **Thêm**, rồi **Áp dụng**.
3. Bấm biểu tượng quả địa cầu để mở. Trình duyệt cảnh báo chứng chỉ là đúng: bản thử không cài chứng chỉ vào Windows.

- Cấu hình luôn có: chỉ nghe `127.0.0.1:443`, chỉ nhận tên `*.localhost`, tắt cổng điều khiển của Caddy, chứng chỉ tự tạo (không liên hệ Let's Encrypt), không mở port 80. Không có tùy chọn mở ra mạng.
- **Áp dụng** nhờ `caddy validate` kiểm tra trước; lỗi thì bản đang chạy giữ nguyên. Đúng thì khởi động lại Caddy (gián đoạn vài giây).
- Sau khi áp dụng và trong lúc mở tab này, Tool Manager kiểm tra địa chỉ Caddy đang nghe; không phải chỉ máy này thì dừng Caddy.
- Bảng cảnh báo nếu web phía sau tự nghe trên mạng (`0.0.0.0`): tên miền không làm thay đổi điều đó.
- File cạnh exe: `domains.json` (danh sách), `caddy\Caddyfile` (tự tạo, đừng sửa tay), `caddy\data\` (chứng chỉ và **khóa bí mật**, không chép đi nơi khác, không đưa vào git).
- Code: `Services/ProxyService.cs`, `Models/ProxySettings.cs`, `Views/ProxyView.xaml`.

## Tạo deploy từ repo

Nút **Tạo từ repo** ở tab Tools: chọn folder đã `git clone` / `git pull` về máy này, đặt tên tool, ghi chú (không bắt buộc) rồi **Gửi yêu cầu**. Yêu cầu được ghi vào bảng `dbo.ToolManagerDeployRequest`; **DeployWorker** chạy trên cùng máy nhận yêu cầu và gọi Claude Code tạo `deploy.cmd` / `rollback.cmd`.

- Dùng chung database với danh sách web (tab Ports > **Cấu hình database**). Script tạo bảng: [docs/deploy-request.sql](docs/deploy-request.sql) (hoặc nút "Copy script tạo bảng" trong cửa sổ). Tài khoản cần quyền `SELECT, INSERT, UPDATE` trên bảng.
- Mỗi yêu cầu gắn với **tên máy** (`MachineName`): cửa sổ chỉ hiện yêu cầu của máy này, worker chỉ nhận yêu cầu của máy mình.
- Folder đã có yêu cầu đang chờ / đang tạo thì không gửi thêm. Yêu cầu **Chờ xử lý** hủy được; worker đã nhận thì không hủy được.
- Cửa sổ hiện loại project nhận ra được (pom.xml, pubspec.yaml, *.csproj, package.json...), nhánh git và folder đã có `deploy.cmd` chưa. Danh sách tự tải lại mỗi 5 giây.
- Ghi chú gửi cho Claude: không ghi mật khẩu, key hay token.

### Tự thêm tool khi yêu cầu xong

- Tool Manager kiểm tra mỗi 15 giây (kể cả khi đã đóng cửa sổ "Tạo từ repo"). Yêu cầu của máy này vừa **Xong** thì tự **thêm tool** theo cấu hình Claude gợi ý (`ResultJson`: file chạy, tham số, thư mục làm việc, port, ẩn cửa sổ). Tool được thêm ở trạng thái **Đã dừng**, không tự chạy khi mở Tool Manager, tắt "Tự restart khi log có lỗi". Tên trùng thì thêm hậu tố `(2)`, `(3)`.
- Yêu cầu vừa **Lỗi** thì hiện thông báo kèm lý do. Thông báo hiện ở thanh màu xanh trên danh sách tool (bấm X để ẩn).
- Yêu cầu đã xử lý được ghi trong `deploy-import.json` cạnh exe: tool đã xóa khỏi danh sách không bị thêm lại. Lần đầu dùng tính năng, các yêu cầu đã xong từ trước **không tự thêm**; muốn thêm thì mở "Tạo từ repo", bấm nút **+** ở dòng yêu cầu đó.
- Tool có `deploy.cmd` trong thư mục làm việc (thêm tự động hoặc thêm tay) có thêm 2 nút: **Chạy deploy** (mở cửa sổ cmd chạy `deploy.cmd`, hỏi xác nhận trước) và **Xem script** (mở `deploy.cmd` / `rollback.cmd` bằng Notepad). Chưa có `run\version.txt` (chưa deploy lần nào) thì hiện nhãn vàng **Chưa deploy**.
- Quy trình: Gửi yêu cầu → tool tự xuất hiện → Xem script → Chạy deploy → thấy `=== Xong` → Start.

### DeployWorker

Worker là project riêng ở `D:\jobs\IT\pcx\manegerLog\DeployWorker` (cách build, cài vào Tool Manager, cách xử lý yêu cầu: xem [README của DeployWorker](../../DeployWorker/README.md)). Chạy như 1 tool trong Tool Manager trên mỗi máy cần tạo deploy.

**Luôn đọc `deploy.cmd` / `rollback.cmd` Claude tạo trước khi chạy.**

## Lưu ý

- **Đóng Tool Manager = dừng tất cả tool.** Khi đóng, app sẽ hỏi xác nhận.
- Tool có `Console.ReadKey()` sẽ lỗi khi chạy ẩn. `Console.ReadLine()` sẽ treo chờ mãi. Nên bỏ các lệnh "Press any key...".
- App có giao diện (WPF/WinForms): bỏ tích "Ẩn cửa sổ cmd...". Vẫn Start/Stop được nhưng không có log.
- Log lỗi font tiếng Việt: đổi Encoding giữa UTF-8 và OEM trong form Sửa. Cách triệt để là thêm `Console.OutputEncoding = Encoding.UTF8;` vào đầu tool.
- Stop là kill ngay (không gửi Ctrl+C). Tool đang ghi dữ liệu dở sẽ bị cắt ngang.

## Build lại từ source

```bash
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

## Cấu trúc code

- `Services/ToolRunner.cs`: lõi quản lý một tool (process, trạng thái, log, tự chạy lại)
- `Services/JobObject.cs`: gom các tool vào Job Object
- `Services/ConfigStore.cs`: đọc/ghi `tools.json`, `ports.json`, dọn log cũ
- `Services/PortService.cs`: đọc port đang mở (API `GetExtendedTcpTable`, giống `netstat -ano`), PID cha/con, thử bind, tìm port trống, dải Windows giữ chỗ
- `Services/WebRegistryService.cs`: đọc danh sách web từ SQL Server, lọc web của máy này, mã hóa chuỗi kết nối (DPAPI)
- `Services/DeployRequestService.cs`: ghi / đọc / hủy yêu cầu trong `dbo.ToolManagerDeployRequest`, đọc nhanh thông tin folder, tạo cấu hình tool từ `ResultJson`
- `Models/DeployImportState.cs`: yêu cầu đã tự thêm / đã báo (`deploy-import.json`)
- `Views/DeployRequestWindow.xaml`: cửa sổ "Tạo deploy từ repo"
- Worker nhận yêu cầu: project riêng `D:\jobs\IT\pcx\manegerLog\DeployWorker`
- `Views/PortsView.xaml`: tab Ports; `Views/PortReserveWindow.xaml`: hộp thoại đặt trước port; `Views/WebDbSettingsWindow.xaml`: cấu hình database
- `Themes/Light.xaml`: toàn bộ màu sắc, font và style (nút, ô nhập, công tắc, bảng, thanh cuộn, badge trạng thái). Muốn đổi màu chủ đạo thì sửa `AccentBrush`
- `Converters/`: tô màu dòng log, tách phần giờ trong log
- `MainWindow.xaml`: màn hình chính
- `ToolEditWindow.xaml`: form thêm/sửa tool
