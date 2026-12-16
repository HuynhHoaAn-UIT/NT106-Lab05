namespace Lab05;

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
        FormClosed += (_,_) => { lifetime.Cancel(); password.Clear(); };
    }

    protected Account Credentials()
    {
        string address = MailService.Address(email.Text);
        if (password.TextLength == 0) throw new ArgumentException("Hãy nhập mật khẩu MDaemon.");
        return new Account(address, password.Text);
    }

    protected async Task Run(string progress, Func<CancellationToken,Task<string>> work)
    {
        if (busy) return;
        busy = true;
        status.Text = progress;
        status.ForeColor = Ink;
        var active = Controls.Cast<Control>().Where(c => c.Enabled && c != status).ToArray();
        foreach (var c in active) c.Enabled = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        try
        {
            var result = await work(timeout.Token);
            if (!IsDisposed) { status.ForeColor = Teal; status.Text = result; }
        }
        catch (Exception ex) when (!IsDisposed)
        {
            status.ForeColor = Color.Firebrick;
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
            if (!IsDisposed) foreach (var c in active) c.Enabled = true;
            busy = false;
        }
    }
}

internal sealed class Lab05_Bai01 : MailForm
{
    public Lab05_Bai01(Account? session = null) : base("Lab05-Bai01", "01   /   Gửi thư   ·   SMTP")
    {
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
        ActionButton("Gửi thư",711,504,184, async (_,_) =>
            await Run("Đang gửi…", async token =>
            {
                await MailService.Send(Credentials(), to.Text, subject.Text, body.Text, token);
                token.ThrowIfCancellationRequested();
                subject.Clear();
                body.Clear();
                return "MDaemon đã nhận thư gửi đến " + to.Text.Trim() + ".";
            }));
    }
}

internal class Lab05_Bai02 : MailForm
{
    readonly ListView list;
    readonly TextBox preview;
    readonly Label totals;
    readonly Button login, logout;
    readonly Button? compose;
    Account? session;

    public Lab05_Bai02(bool combined = false) : base(combined ? "Lab05-Bai03" : "Lab05-Bai02",
        combined ? "03   /   Email Client" : "02   /   Hộp thư   ·   IMAP")
    {
        login = ActionButton("Đăng nhập",588,92,148, async (_,_) => await RefreshInbox());
        AcceptButton = login;
        logout = ActionButton("Đăng xuất",748,92,147, (_,_) => ResetSession());
        logout.Visible = false;
        totals = Caption("Tổng thư   —       Gần đây   —",24,145,600);
        if (combined)
        {
            compose = ActionButton("Soạn thư",748,141,147, (_,_) =>
            {
                if (session == null) return;
                using var form = new Lab05_Bai01(session);
                form.ShowDialog(this);
            });
            compose.Visible = false;
        }
        list = Place(new ListView { View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false },24,190,871,166);
        list.Columns.Add("Tiêu đề",340);
        list.Columns.Add("Người gửi",305);
        list.Columns.Add("Thời gian",180);
        preview = Place(new TextBox { Multiline = true, ReadOnly = true, BackColor = Color.White,
            ScrollBars = ScrollBars.Vertical },24,369,871,180);
        list.SelectedIndexChanged += async (_,_) =>
        {
            if (list.SelectedItems.Count != 1 || session is not Account user
                || list.SelectedItems[0].Tag is not Letter item) return;
            preview.Clear();
            await Run("Đang đọc thư…", async token =>
            {
                var text = await MailService.Read(user, item.Id, token);
                token.ThrowIfCancellationRequested();
                preview.Text = text.ReplaceLineEndings();
                return "Đã đọc thư. Chọn dòng khác để xem nội dung.";
            });
        };
    }

    Task RefreshInbox() => Run("Đang tải hộp thư…", async token =>
    {
        var user = session ?? Credentials();
        var inbox = await MailService.List(user, token);
        token.ThrowIfCancellationRequested();
        session = user;
        email.ReadOnly = password.ReadOnly = true;
        login.Text = "Làm mới";
        logout.Visible = true;
        if (compose != null) compose.Visible = true;
        totals.Text = $"Tổng thư   {inbox.Total}       Gần đây (RECENT)   {inbox.RecentCount}";
        preview.Clear();
        list.Items.Clear();
        foreach (var item in inbox.Items)
            list.Items.Add(new ListViewItem(new[] { item.Subject, item.From, item.Date }) { Tag = item });
        return inbox.Total == 0 ? "Hộp thư trống." : "Chọn một dòng để đọc thư.";
    });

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

internal sealed class Lab05_Bai03 : Lab05_Bai02
{
    public Lab05_Bai03() : base(true) { }
}
