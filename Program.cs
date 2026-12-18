using System.Net.Sockets;

namespace Lab05;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        // Khởi tạo cấu hình WinForms.
        ApplicationConfiguration.Initialize();
        // Mở cửa sổ Home và bắt đầu xử lý các sự kiện giao diện.
        Application.Run(new Home());
    }
}

internal class LabForm : Form
{
    protected static readonly Color Ink = Color.FromArgb(23, 46, 72);
    protected static readonly Color Teal = Color.FromArgb(0, 105, 99);
    protected LabForm(string title, int w, int h)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        ForeColor = Ink;
        BackColor = Color.FromArgb(244, 248, 251);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(w,h);
        AutoScroll = true;
    }

    protected T Place<T>(T ctl, int x, int y, int w, int h) where T : Control
    {
        ctl.SetBounds(x,y,w,h);
        Controls.Add(ctl);
        return ctl;
    }
    protected Label Caption(string text, int x, int y, int width) =>
        Place(new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft }, x,y,width,31);
    protected Button ActionButton(string text, int x, int y, int width, EventHandler click)
    {
        var button = Place(new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = Teal,
            ForeColor = Color.White, Cursor = Cursors.Hand }, x,y,width,38);
        button.FlatAppearance.BorderSize = 0;
        button.Click += click;
        return button;
    }
    protected void Heading(string text)
    {
        Place(new Label { Text = text, Font = new Font("Segoe UI", 16, FontStyle.Bold) },24,18,510,40);
    }
}

internal sealed class Home : LabForm
{
    public Home() : base("NT106  •  Lab 05", 556, 396)
    {
        Heading("Lab 05   /   Email nội bộ");
        Caption("MDaemon trên máy này    •    127.0.0.1",24,58,505);
        // Bài 1 mở form gửi thư nội bộ qua SMTP.
        ActionButton("01     Gửi thư qua SMTP",24,106,508, (_,_) => Open(new Lab05_Bai01()));
        // Bài 2 mở form đọc thư trên MDaemon qua IMAP.
        ActionButton("02     Đọc hộp thư qua IMAP",24,156,508, (_,_) => Open(new Lab05_Bai02()));
        // Bài 3 kết hợp đăng nhập, đọc thư và gửi thư trong một Mail Client.
        ActionButton("03     Email Client  ·  Đăng nhập, đọc và gửi",24,206,508, (_,_) => Open(new Lab05_Bai03()));
        var status = Caption("Kiểm tra cổng trước khi đăng nhập.",24,322,510);
        var test = ActionButton("Kiểm tra kết nối",24,271,208, async (sender,_) =>
        {
            var button = (Button)sender!;
            button.Enabled = false;
            status.Text = "Đang kiểm tra…";
            // Kiểm tra đồng thời hai cổng TCP của MDaemon, SMTP 25 để gửi và IMAP 143 để đọc thư.
            // await Task.WhenAll chờ cả hai tác vụ hoàn tất mà vẫn cho giao diện xử lý sự kiện.
            var results = await Task.WhenAll(Check(25), Check(143));
            // Kết quả theo thứ tự truyền vào WhenAll, [0] là SMTP và [1] là IMAP.
            status.Text = $"SMTP 25   {results[0]}      •      IMAP 143   {results[1]}";
            button.Enabled = true;
        });
        // Tự động chạy kiểm tra khi cửa sổ Home hiển thị lần đầu.
        Shown += (_,_) => test.PerformClick();
    }
    void Open(Form form) { using (form) form.ShowDialog(this); }
    // Kiểm tra khả năng kết nối TCP đến cổng được chỉ định.
    static async Task<string> Check(int port)
    {
        // Mỗi lần kiểm tra tạo một TCP client riêng. using đóng kết nối khi hàm kết thúc.
        using var tcp = new TcpClient();
        // Yêu cầu hủy thao tác nếu sau 2 giây vẫn chưa kết nối được.
        using var timeout = new CancellationTokenSource(2000);
        // MDaemon chạy cùng máy nên dùng địa chỉ loopback 127.0.0.1.
        // ConnectAsync nhận timeout.Token để có thể hủy trong lúc chờ bắt tay TCP.
        // “Đã mở” chỉ xác nhận kết nối TCP thành công. Chưa kiểm tra đăng nhập hay gửi nhận thư.
        try { await tcp.ConnectAsync("127.0.0.1", port, timeout.Token); return "đã mở"; }
        // SocketException báo lỗi mạng, ví dụ cổng từ chối kết nối.
        // OperationCanceledException xảy ra khi hết thời gian chờ và thao tác bị hủy.
        catch (Exception ex) when (ex is SocketException or OperationCanceledException) { return "không kết nối được"; }
    }
}
