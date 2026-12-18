namespace Lab05;

// === UI DÙNG CHUNG CHO BÀI 1, 2 VÀ 3 ===
// MailForm kế thừa LabForm để dùng lại bố cục và các hàm tạo nút, nhãn.
// Bài 1 và 2 kế thừa trực tiếp MailForm. Bài 3 dùng lại qua Bài 2.
internal abstract class MailForm : LabForm
{
    protected readonly TextBox email, password;
    protected readonly Label status;
    readonly CancellationTokenSource lifetime = new();
    bool busy;

    protected MailForm(string title, string heading) : base(title, 920, 610)
    {
        Heading(heading);
        Caption("Email MDaemon",24,65,300);
        Caption("Mật khẩu",360,65,200);
        email = Place(new TextBox { PlaceholderText = "an@nhom01.nt106" },24,98,314,30);
        password = Place(new TextBox { UseSystemPasswordChar = true },360,98,210,30);
        status = Caption("Chỉ dùng tài khoản lab trên máy này.",24,555,870);
        // Đóng form thì yêu cầu hủy tác vụ đang chạy và xóa ô mật khẩu.
        FormClosed += (_,_) => { lifetime.Cancel(); password.Clear(); };
    }

    // Credentials() chỉ kiểm tra đầu vào và tạo Account.
    // MDaemon xác thực tài khoản khi MailService gọi AuthenticateAsync.
    protected Account Credentials()
    {
        string address = MailService.Address(email.Text);
        if (password.TextLength == 0) throw new ArgumentException("Hãy nhập mật khẩu MDaemon.");
        return new Account(address, password.Text);
    }

    // Run dùng chung cho gửi thư, tải danh sách và đọc nội dung.
    // Tham số work là hàm mà từng nút hoặc sự kiện truyền vào.
    protected async Task Run(string progress, Func<CancellationToken,Task<string>> work)
    {
        // Chặn thao tác lặp, chẳng hạn bấm Gửi thư hai lần liên tiếp.
        if (busy) return;
        busy = true;
        status.Text = progress;
        status.ForeColor = Ink;
        var active = Controls.Cast<Control>().Where(c => c.Enabled && c != status).ToArray();
        foreach (var c in active) c.Enabled = false;
        // Yêu cầu hủy khi form đóng hoặc thao tác kéo dài quá 25 giây.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        try
        {
            // await cho phép giao diện tiếp tục xử lý sự kiện trong lúc chờ mạng.
            var result = await work(timeout.Token);
            if (!IsDisposed) { status.ForeColor = Teal; status.Text = result; }
        }
        catch (Exception ex) when (!IsDisposed)
        {
            status.ForeColor = Color.Firebrick;
            // Phân biệt lỗi nhập liệu, sai tài khoản, lỗi kết nối và quá thời gian.
            // Nếu gửi bị timeout, thư vẫn có thể đã tới server. Kiểm tra trước khi gửi lại.
            status.Text = ex switch
            {
                ArgumentException => ex.Message,
                MailKit.Security.AuthenticationException => "Đăng nhập thất bại. Kiểm tra email đầy đủ, mật khẩu và quyền SMTP/IMAP.",
                System.Net.Sockets.SocketException => "Không thể kết nối. Kiểm tra dịch vụ MDaemon và cổng trên màn hình chính.",
                OperationCanceledException => "Quá thời gian. Kiểm tra hộp thư trước khi thử gửi lại.",
                _ => "Lỗi máy chủ hoặc dữ liệu. " + ex.Message
            };
        }
        catch (Exception) when (IsDisposed) { }
        finally
        {
            // Khôi phục các điều khiển đã bật trước đó, kể cả khi thao tác gặp lỗi.
            if (!IsDisposed) foreach (var c in active) c.Enabled = true;
            busy = false;
        }
    }
}

// === UI BÀI 1 — GỬI THƯ QUA SMTP ===
// Form này cũng là cửa sổ soạn thư khi mở từ Bài 3.
internal sealed class Lab05_Bai01 : MailForm
{
    public Lab05_Bai01(Account? session = null) : base("Lab05-Bai01", "01   /   Gửi thư   ·   SMTP")
    {
        // Bài 1 mở riêng thì người gửi tự nhập tài khoản.
        // Khi Bài 3 truyền Account vào, điền sẵn và khóa hai ô để giữ đúng người gửi.
        if (session != null)
        {
            email.Text = session.Email;
            password.Text = session.Password;
            email.ReadOnly = password.ReadOnly = true;
        }
        Caption("Đến",24,148,90);
        var to = Place(new TextBox { PlaceholderText = "binh@nhom01.nt106" },125,150,770,30);
        Caption("Tiêu đề",24,192,96);
        var subject = Place(new TextBox(),125,194,770,30);
        Caption("Nội dung",24,237,120);
        var body = Place(new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical,
            AcceptsReturn = true, MaxLength = 100000 },24,272,871,217);
        // Nút Gửi thư lấy thông tin từ form rồi gọi MailService.Send.
        ActionButton("Gửi thư",711,504,184, async (_,_) =>
            await Run("Đang gửi…", async token =>
            {
                // Credentials() lấy tài khoản gửi. Ba ô còn lại chứa người nhận, tiêu đề và nội dung.
                // Trong MailService.cs, Send kết nối SMTP cổng 25, xác thực rồi gửi thư cho MDaemon.
                await MailService.Send(Credentials(), to.Text, subject.Text, body.Text, token);
                token.ThrowIfCancellationRequested();
                subject.Clear();
                body.Clear();
                // SMTP chấp nhận thư chưa chứng minh người nhận đã đọc thư.
                return "MDaemon đã nhận thư gửi đến " + to.Text.Trim() + ".";
            }));
    }
}

// === UI BÀI 2 — ĐĂNG NHẬP VÀ ĐỌC HỘP THƯ QUA IMAP ===
// Bài 3 kế thừa cả danh sách thư, khung xem nội dung và thao tác đăng xuất.
internal class Lab05_Bai02 : MailForm
{
    readonly ListView list;
    readonly TextBox preview;
    readonly Label totals;
    readonly Button login, logout;
    readonly Button? compose;
    // session lưu thông tin tài khoản trong bộ nhớ. Mỗi lần List hoặc Read,
    // MailService mở kết nối IMAP riêng, xác thực rồi đóng sau khi thao tác xong.
    Account? session;

    public Lab05_Bai02(bool combined = false) : base(combined ? "Lab05-Bai03" : "Lab05-Bai02",
        combined ? "03   /   Email Client" : "02   /   Hộp thư   ·   IMAP")
    {
        // Nút Đăng nhập và nút Làm mới cùng gọi RefreshInbox().
        login = ActionButton("Đăng nhập",588,92,148, async (_,_) => await RefreshInbox());
        AcceptButton = login;
        logout = ActionButton("Đăng xuất",748,92,147, (_,_) => ResetSession());
        logout.Visible = false;
        totals = Caption("Tổng thư   —       Gần đây   —",24,145,600);
        // CHỈ BÀI 3 — combined = true mới tạo nút Soạn thư.
        if (combined)
        {
            compose = ActionButton("Soạn thư",748,141,147, (_,_) =>
            {
                if (session == null) return;
                // Dùng lại form Bài 1 và truyền tài khoản đang đăng nhập để gửi qua SMTP.
                using var form = new Lab05_Bai01(session);
                form.ShowDialog(this);
            });
            compose.Visible = false;
        }
        // BÀI 2 VÀ 3 — Danh sách hiển thị thông tin tóm tắt, khung dưới hiển thị nội dung.
        list = Place(new ListView { View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false },24,190,871,166);
        list.Columns.Add("Tiêu đề",340);
        list.Columns.Add("Người gửi",305);
        list.Columns.Add("Thời gian",180);
        preview = Place(new TextBox { Multiline = true, ReadOnly = true, BackColor = Color.White,
            ScrollBars = ScrollBars.Vertical },24,369,871,180);
        // Chỉ tải nội dung khi người dùng chọn một dòng có dữ liệu thư và đã đăng nhập.
        list.SelectedIndexChanged += async (_,_) =>
        {
            if (list.SelectedItems.Count != 1 || session is not Account user
                || list.SelectedItems[0].Tag is not Letter item) return;
            preview.Clear();
            await Run("Đang đọc thư…", async token =>
            {
                // Read dùng UID của thư trong Inbox để lấy đúng nội dung qua IMAP.
                // Vị trí dòng có thể thay đổi khi làm mới danh sách, nên không dùng số thứ tự dòng.
                var text = await MailService.Read(user, item.Id, token);
                token.ThrowIfCancellationRequested();
                preview.Text = text.ReplaceLineEndings();
                return "Đã đọc thư. Chọn dòng khác để xem nội dung.";
            });
        };
    }

    // BÀI 2 VÀ 3 — Đăng nhập lần đầu hoặc làm mới hộp thư.
    Task RefreshInbox() => Run("Đang tải hộp thư…", async token =>
    {
        // Nếu đã có session thì dùng lại Account, nếu chưa thì đọc hai ô đăng nhập.
        var user = session ?? Credentials();
        // List kết nối IMAP cổng 143, xác thực và mở Inbox ở chế độ chỉ đọc.
        // Lần này chỉ lấy thông tin tóm tắt. Khi chọn thư mới gọi Read.
        var inbox = await MailService.List(user, token);
        token.ThrowIfCancellationRequested();
        // Chỉ lưu tài khoản và mở các chức năng sau khi tải hộp thư thành công.
        session = user;
        email.ReadOnly = password.ReadOnly = true;
        login.Text = "Làm mới";
        logout.Visible = true;
        if (compose != null) compose.Visible = true;
        // RECENT do IMAP server báo, có thể khác số thư chưa đọc.
        totals.Text = $"Tổng thư   {inbox.Total}       Gần đây (RECENT)   {inbox.RecentCount}";
        preview.Clear();
        list.Items.Clear();
        // Tag gắn đối tượng Letter chứa UID vào từng dòng để dùng lại khi chọn thư.
        foreach (var item in inbox.Items)
            list.Items.Add(new ListViewItem(new[] { item.Subject, item.From, item.Date }) { Tag = item });
        return inbox.Total == 0 ? "Hộp thư trống." : "Chọn một dòng để đọc thư.";
    });

    // Đăng xuất xóa tài khoản và dữ liệu hiển thị trên máy, thư vẫn nằm trên MDaemon.
    void ResetSession()
    {
        session = null;
        password.Clear();
        email.Clear();
        email.ReadOnly = password.ReadOnly = false;
        list.Items.Clear();
        preview.Clear();
        totals.Text = "Tổng thư   —       Gần đây   —";
        login.Text = "Đăng nhập";
        logout.Visible = false;
        if (compose != null) compose.Visible = false;
        status.Text = "Đã đăng xuất.";
        email.Focus();
    }
}

// === UI BÀI 3 — EMAIL CLIENT KẾT HỢP IMAP VÀ SMTP ===
internal sealed class Lab05_Bai03 : Lab05_Bai02
{
    // base(true) gọi constructor Bài 2 với combined = true để thêm nút Soạn thư.
    // Đọc thư dùng lại Bài 2, gửi thư mở Bài 1 với cùng tài khoản.
    public Lab05_Bai03() : base(true) { }
}
