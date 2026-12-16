using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Lab05;

internal record Account(string Email, string Password);
internal record Letter(UniqueId Id, string Subject, string From, string Date);
internal record Inbox(int Total, int RecentCount, List<Letter> Items);

internal static class MailService
{
    // Unencrypted lab traffic must stay on this computer.
    const string Host = "127.0.0.1";

    public static string Address(string value)
    {
        value = value.Trim();
        if (!System.Net.Mail.MailAddress.TryCreate(value, out var address)
            || address.Address != value || !address.Host.Contains('.')
            || value.Any(char.IsWhiteSpace))
            throw new ArgumentException("Nhập địa chỉ đầy đủ, ví dụ an@nhom01.nt106.");
        return value;
    }

    public static async Task Send(Account user, string recipient, string subject, string body, CancellationToken token)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(user.Email));
        message.To.Add(MailboxAddress.Parse(Address(recipient)));
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Cần nhập cả tiêu đề và nội dung.");
        message.Subject = subject.Trim();
        message.Body = new TextPart("plain") { Text = body };
        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(Host, 25, SecureSocketOptions.None, token);
        await smtp.AuthenticateAsync(user.Email, user.Password, token);
        await smtp.SendAsync(message, token);
        // Once accepted, a QUIT failure must not prompt a duplicate send.
        try { await smtp.DisconnectAsync(true, token); } catch (Exception ex) when (ex is IOException or OperationCanceledException or ProtocolException or CommandException) { }
    }

    static async Task<T> WithInbox<T>(Account user, Func<IMailFolder,Task<T>> action, CancellationToken token)
    {
        using var client = new ImapClient();
        await client.ConnectAsync(Host, 143, SecureSocketOptions.None, token);
        await client.AuthenticateAsync(user.Email, user.Password, token);
        await client.Inbox.OpenAsync(FolderAccess.ReadOnly, token);
        var result = await action(client.Inbox);
        await client.DisconnectAsync(true, token);
        return result;
    }

    public static Task<Inbox> List(Account user, CancellationToken token) =>
        WithInbox(user, async folder =>
        {
            var items = new List<Letter>();
            if (folder.Count > 0)
            {
                var rows = await folder.FetchAsync(0, -1,
                    MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope, token);
                foreach (var row in rows.Reverse())
                {
                    var e = row.Envelope;
                    items.Add(new Letter(row.UniqueId, e?.Subject ?? "(Không tiêu đề)",
                        e?.From?.ToString() ?? "", e?.Date?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? ""));
                }
            }
            return new Inbox(folder.Count, folder.Recent, items);
        }, token);

    public static Task<string> Read(Account user, UniqueId id, CancellationToken token) =>
        WithInbox(user, async folder =>
        {
            var mail = await folder.GetMessageAsync(id, token);
            return $"Từ: {mail.From}\r\nĐến: {mail.To}\r\nTiêu đề: {mail.Subject}\r\n\r\n"
                + (mail.TextBody ?? mail.HtmlBody ?? "(Không có nội dung văn bản)");
        }, token);
}
