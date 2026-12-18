using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Lab05;

// === 1. Dữ liệu trao đổi giữa Exercises.cs và MailService.cs ===
// Bài 1, 2, 3 dùng Account để truyền thông tin đăng nhập. Account không giữ kết nối mạng.
internal record Account(string Email, string Password);
// Bài 2 và 3 dùng Letter cho một dòng trong danh sách. Id là UID dùng để tải đúng thư khi bấm vào dòng đó.
internal record Letter(UniqueId Id, string Subject, string From, string Date);
// Inbox chứa số liệu của hộp thư và danh sách các Letter để RefreshInbox() hiển thị.
internal record Inbox(int Total, int RecentCount, List<Letter> Items);

internal static class MailService
{
    // === 2. Địa chỉ máy chủ và kiểm tra đầu vào | Bài 1, 2, 3 ===
    // MDaemon và WinForms chạy trên cùng máy. Cả SMTP và IMAP trong lab đều dùng loopback, không bật TLS.
    // Unencrypted lab traffic must stay on this computer.
    const string Host = "127.0.0.1";

    // Credentials() của cả ba bài gọi Address để kiểm tra email tài khoản.
    // Khi gửi, Bài 1 và 3 còn kiểm tra địa chỉ người nhận. Đúng định dạng chưa có nghĩa hộp thư tồn tại.
    public static string Address(string value)
    {
        value = value.Trim();
        if (!System.Net.Mail.MailAddress.TryCreate(value, out var address)
            || address.Address != value || !address.Host.Contains('.')
            || value.Any(char.IsWhiteSpace))
            throw new ArgumentException("Nhập địa chỉ đầy đủ, ví dụ an@nhom01.nt106.");
        return value;
    }

    // === 3. Gửi thư qua SMTP | Bài 1 và 3 ===
    // Bài 1 gọi Send khi bấm Gửi thư. Bài 3 mở lại form Bài 1 với tài khoản đang đăng nhập.
    // Bài 2 chỉ đọc hộp thư nên không gọi Send.
    public static async Task Send(Account user, string recipient, string subject, string body, CancellationToken token)
    {
        // MimeKit tạo thư gồm người gửi, người nhận, tiêu đề và nội dung văn bản thuần.
        // Kiểm tra đầu vào trước khi mở kết nối để tránh gửi thư thiếu dữ liệu.
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(user.Email));
        message.To.Add(MailboxAddress.Parse(Address(recipient)));
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Cần nhập cả tiêu đề và nội dung.");
        message.Subject = subject.Trim();
        message.Body = new TextPart("plain") { Text = body };
        // MailKit đảm nhiệm việc truyền thư. using giải phóng client kể cả khi có lỗi.
        using var smtp = new SmtpClient();
        // Mở kết nối đến dịch vụ SMTP của MDaemon qua TCP 25. Kết nối thành công chưa phải là đăng nhập.
        await smtp.ConnectAsync(Host, 25, SecureSocketOptions.None, token);
        // MDaemon xác thực tài khoản gửi bằng email và mật khẩu.
        await smtp.AuthenticateAsync(user.Email, user.Password, token);
        // SendAsync thành công nghĩa là máy chủ SMTP đã chấp nhận thư, chưa xác nhận người nhận đã đọc.
        await smtp.SendAsync(message, token);
        // Nếu lệnh QUIT gặp lỗi sau khi máy chủ đã nhận thư, tránh báo gửi thất bại khiến người dùng gửi trùng.
        // Once accepted, a QUIT failure must not prompt a duplicate send.
        try { await smtp.DisconnectAsync(true, token); } catch (Exception ex) when (ex is IOException or OperationCanceledException or ProtocolException or CommandException) { }
    }

    // === 4. Mở Inbox qua IMAP | Dùng chung cho Bài 2 và 3 ===
    // List và Read đều cần kết nối, xác thực và mở Inbox. WithInbox gom các bước này vào một hàm.
    // Mỗi lần gọi tạo một kết nối mới, dù form vẫn lưu Account trong session.
    static async Task<T> WithInbox<T>(Account user, Func<IMailFolder,Task<T>> action, CancellationToken token)
    {
        using var client = new ImapClient();
        // Kết nối IMAP qua TCP 143 rồi xác thực tài khoản sở hữu hộp thư.
        await client.ConnectAsync(Host, 143, SecureSocketOptions.None, token);
        await client.AuthenticateAsync(user.Email, user.Password, token);
        // Mở Inbox ở chế độ chỉ đọc vì ứng dụng chỉ cần xem thư.
        await client.Inbox.OpenAsync(FolderAccess.ReadOnly, token);
        // action là phần xử lý do hàm gọi truyền vào. Kiểu kết quả T là Inbox với List và string với Read.
        var result = await action(client.Inbox);
        // Sau khi lấy được kết quả, gửi lệnh đăng xuất IMAP rồi trả dữ liệu về cho form.
        await client.DisconnectAsync(true, token);
        return result;
    }

    // === 5. Đăng nhập hoặc làm mới danh sách thư | Bài 2 và 3 ===
    // RefreshInbox() trong Exercises.cs gọi List. Bài 3 kế thừa chức năng này từ Bài 2.
    public static Task<Inbox> List(Account user, CancellationToken token) =>
        WithInbox(user, async folder =>
        {
            var items = new List<Letter>();
            if (folder.Count > 0)
            {
                // FetchAsync lấy từ thư đầu (0) đến thư cuối (-1). Chỉ lấy UID và thông tin tóm tắt
                // để hiển thị danh sách mà chưa cần tải nội dung và tệp đính kèm của từng thư.
                var rows = await folder.FetchAsync(0, -1,
                    MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope, token);
                // Đảo thứ tự kết quả để thư ở cuối hộp thư xuất hiện trước trên giao diện.
                foreach (var row in rows.Reverse())
                {
                    var e = row.Envelope;
                    items.Add(new Letter(row.UniqueId, e?.Subject ?? "(Không tiêu đề)",
                        e?.From?.ToString() ?? "", e?.Date?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? ""));
                }
            }
            // Count là tổng số thư. Recent là số thư có cờ RECENT do IMAP báo, khác với số thư chưa đọc.
            return new Inbox(folder.Count, folder.Recent, items);
        }, token);

    // === 6. Đọc nội dung thư được chọn | Bài 2 và 3 ===
    // Khi người dùng chọn một dòng, SelectedIndexChanged lấy Letter từ Tag rồi truyền item.Id vào Read.
    public static Task<string> Read(Account user, UniqueId id, CancellationToken token) =>
        WithInbox(user, async folder =>
        {
            // Lấy thư theo UID trong Inbox thay vì số thứ tự dòng vì danh sách có thể đã sắp xếp lại.
            var mail = await folder.GetMessageAsync(id, token);
            // Ghép phần đầu thư với nội dung để hiển thị trong ô preview. Ưu tiên văn bản thuần,
            // nếu chỉ có HTML thì trả về chuỗi HTML để TextBox hiển thị.
            return $"Từ: {mail.From}\r\nĐến: {mail.To}\r\nTiêu đề: {mail.Subject}\r\n\r\n"
                + (mail.TextBody ?? mail.HtmlBody ?? "(Không có nội dung văn bản)");
        }, token);
}
