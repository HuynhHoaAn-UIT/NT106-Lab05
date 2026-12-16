# NT106 · Lab 05 — Gửi và nhận email bằng C#

**Chạy nhanh trên Windows x64** — Giải nén toàn bộ ZIP. Mở `START.cmd` hoặc trực tiếp `Windows\Lab05.exe`. Bản EXE đi kèm .NET. Nếu chỉ lấy mã nguồn từ Git, cài [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) và chạy `START.cmd` để NuGet tự tải MailKit. VS Code dùng để đọc và sửa mã.

## 1. Chuẩn bị MDaemon và thử bằng Outlook (trang 4–9)

1. Cài [MDaemon Email Server 64-bit](https://mdaemon.com/pages/downloads-mdaemon-mail-server-free-trial), kích hoạt trial nếu cần. Chỉ cần một máy Windows. Dùng môi trường lab cô lập, không mở cổng ra Internet.
2. Đặt domain **nhomX.nt106** theo nhóm, ví dụ `nhom01.nt106`, IMAP/POP host `mail.nhom01.nt106`. Tạo admin theo trang 5 trong đề. Không dùng tài khoản thật hoặc mật khẩu dùng lại.
3. Trong MDaemon Remote Administration → Accounts → New, tạo hộp thư tương ứng thành viên nhóm. Để thử hai chiều dùng ít nhất hai địa chỉ, ví dụ `an@nhom01.nt106` và `binh@nhom01.nt106`. Dùng mật khẩu riêng của từng hộp thư. Hoàn tất đổi mật khẩu lần đầu nếu được yêu cầu.
4. Mở ứng dụng. Cả hai cổng phải báo **đã mở**. Kiểm tra này chỉ thử TCP. Nếu lỗi, xem MDaemon đã chạy chưa, đối chiếu cổng SMTP 25 và IMAP 143. Nếu dịch vụ bắt buộc TLS, cấu hình theo đề sẽ không hoạt động. Không hạ yêu cầu TLS trên máy dùng chung hoặc máy thật.
5. Outlook classic → File → Add Account → cấu hình thủ công → IMAP. Hai máy chủ đều là `127.0.0.1`, IMAP 143, SMTP 25, Encryption None theo trang 8. SMTP dùng xác thực cùng tài khoản. Nhập email đầy đủ và mật khẩu MDaemon. Gửi từ A sang B, mở Inbox B, chụp kết quả. Không cần MDaemon Connector.

## 2. Thao tác Telnet (trang 9–11)

Bật một lần trong PowerShell quản trị nếu chưa có Telnet.

```powershell
Enable-WindowsOptionalFeature -Online -FeatureName TelnetClient -All
```

Chỉ thử trên loopback. Telnet và Base64 không bảo mật. Không đưa mật khẩu lên website. Trong PowerShell riêng, tạo hai dòng Base64 cho A bằng lệnh sau. Đóng cửa sổ khi xong và che cả hai dòng cùng mật khẩu trong ảnh.

```powershell
$cred = Get-Credential -UserName 'an@nhom01.nt106' -Message 'Tai khoan lab A'
[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($cred.UserName))
[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($cred.GetNetworkCredential().Password))
Remove-Variable cred
```

Trong CMD chạy `telnet 127.0.0.1 25`. Gõ từng dòng, thay các phần trong ngoặc vuông. Sau AUTH LOGIN chờ từng phản hồi 334. Sau DATA chờ 354, giữ dòng trống trước nội dung, kết thúc bằng dấu chấm riêng một dòng. Chờ 250 trước QUIT.

```text
EHLO nhom01.nt106
AUTH LOGIN
[Base64 email A]
[Base64 mat khau A]
MAIL FROM:<an@nhom01.nt106>
RCPT TO:<binh@nhom01.nt106>
DATA
From: an@nhom01.nt106
To: binh@nhom01.nt106
Subject: Lab05 Telnet

Thu gui tu Telnet
.
QUIT
```

Chạy `telnet 127.0.0.1 143`, dùng B. Thay mật khẩu trong dấu nháy. Đọc số N từ phản hồi `* N EXISTS`, thay N ở dòng a4 bằng số đó nếu N > 0.

```text
a1 LOGIN "binh@nhom01.nt106" "[mat khau B]"
a2 LIST "" "*"
a3 EXAMINE INBOX
a4 FETCH N BODY[TEXT]
a5 LOGOUT
```

## 3–5. Chạy ba form (trang 11–13)

| Màn hình | Thao tác | Kiểm tra |
|---|---|---|
| Lab05-Bai01 | Email A, mật khẩu A, Đến = email B, tiêu đề và nội dung → Gửi thư | Máy chủ nhận thư, sau đó kiểm tra bên B |
| Lab05-Bai02 | Email B, mật khẩu B → Đăng nhập → chọn dòng | Tổng, RECENT, tiêu đề, người gửi, ngày giờ và nội dung. RECENT có thể bằng 0 kể cả khi có thư |
| Lab05-Bai03 | Đăng nhập B → Soạn thư gửi về A → đóng cửa sổ soạn → Đăng xuất → đăng nhập A | Đọc thư vừa nhận, thử Làm mới |

Ứng dụng giữ thông tin đăng nhập trong bộ nhớ của form. Không sửa code hay lưu mật khẩu vào repo. Nội dung HTML thuần được hiển thị dạng mã. Nếu đăng nhập lỗi, kiểm tra domain, quyền SMTP AUTH/IMAP, yêu cầu đổi mật khẩu và nhật ký MDaemon. Nếu gửi được nhưng chưa thấy thư, kiểm tra đúng người nhận, hàng đợi và bấm Làm mới.

## Nộp bài và mã nguồn

Mở `BaoCao.html` bằng Edge hoặc Chrome, sửa thông tin nhóm, điền kết quả thật và chọn ảnh đã che thông tin nhạy cảm. In thành PDF **trước khi đóng trang**. Nộp mã nguồn và báo cáo theo mẫu `[Mã lớp]-Lab5-NhómX-MSSVNhómTrưởng.zip` (trang 14). Không cần nộp .git, Windows, bin, obj.

`Program.cs` chứa form chính, `Exercises.cs` chứa ba bài và xử lý giao diện, `MailService.cs` xử lý SMTP/IMAP. Để build lại bản chạy độc lập từ PowerShell tại thư mục repo dùng

```powershell
dotnet publish Lab05.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o Windows
```

Nếu muốn đưa mã nguồn lên GitHub riêng tư, mở terminal tại thư mục có .git và chạy sau khi cài Git và GitHub CLI. Bản EXE được loại khỏi Git.

```powershell
gh auth login
gh repo create NT106-Lab05 --private --source=. --remote=origin --push
```
