using System.Drawing;
using DualPad.Core;
using DualPad.Core.Web;

namespace DualPad.Host;

/// <summary>
/// "Connect an iPad" (D3): a QR code for the setup page plus live progress of the iPad going through the steps,
/// so first-time setup needs no typing of addresses.
/// </summary>
internal sealed class ConnectForm : Form
{
    private readonly int _httpPort;
    private readonly Func<(SetupProgress.Step Step, string? Address)> _progress;
    private readonly Func<int> _approvedDevices;
    private readonly Func<int> _connectedClients;
    private readonly ComboBox _address = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, Margin = new Padding(3, 3, 3, 3) };
    private readonly PictureBox _qr = new() { SizeMode = PictureBoxSizeMode.Zoom, Width = 240, Height = 240, Margin = new Padding(3, 3, 16, 3), BackColor = Color.White };
    private readonly TextBox _url = new() { ReadOnly = true, Width = 300, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3, 3, 3, 3) };
    private readonly Label _state = new() { AutoSize = true, MaximumSize = new Size(380, 0), Font = new Font("Segoe UI", 10f, FontStyle.Bold), Margin = new Padding(3, 12, 3, 3) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly List<string> _ips = new();
    private readonly Func<string?> _problem;
    private readonly Func<bool> _extended;
    private readonly Label _steps = new() { AutoSize = true, MaximumSize = new Size(380, 0), Margin = new Padding(3, 0, 3, 8) };
    private readonly Label _note = new() { AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(3, 6, 3, 3), Visible = false };
    private readonly TableLayoutPanel _setupRows = new() { ColumnCount = 1, AutoSize = true, Margin = new Padding(0) };
    private readonly TableLayoutPanel _next = new() { ColumnCount = 1, AutoSize = true, Margin = new Padding(0), Visible = false };
    private bool _connectedOnce;
    private int _connectedTicks;

    /// <param name="problem">Something that will stop the picture (e.g. ffmpeg missing), shown before the iPad connects.</param>
    /// <param name="driverInstalled">False: no virtual display driver, so the iPad will mirror the main monitor.</param>
    /// <param name="extended">True while the iPad shows the virtual (extended) display rather than a mirror.</param>
    public ConnectForm(int httpPort, IReadOnlyList<NetworkInfo.LocalAddress> addresses,
        Func<(SetupProgress.Step, string?)> progress, Func<int> approvedDevices, Func<int> connectedClients,
        Func<string?>? problem = null, bool driverInstalled = true, Func<bool>? extended = null)
    {
        _httpPort = httpPort;
        _progress = progress;
        _approvedDevices = approvedDevices;
        _connectedClients = connectedClients;
        _problem = problem ?? (() => null);
        _extended = extended ?? (() => driverInstalled);
        if (!driverInstalled)
        {
            _note.Text = L.T("가상 모니터 드라이버가 없어서 iPad에 주 모니터가 그대로(미러링) 보입니다. 확장 모니터로 쓰려면 설치 프로그램을 다시 실행해 드라이버를 선택하세요.",
                "The virtual display driver is not installed, so the iPad mirrors the main monitor. To use it as an extra monitor, run the installer again and select the driver.");
            _note.Visible = true;
        }

        Text = L.T("DualPad — iPad 연결하기", "DualPad — Connect an iPad");
        Icon = AppIcons.Main;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10f);
        Padding = new Padding(16);

        // Wi-Fi / Ethernet with a router first; link-local (USB-C direct cable), then virtual adapters last.
        foreach (var a in addresses.OrderBy(NetworkInfo.Rank))
        {
            _ips.Add(a.Address.ToString());
            _address.Items.Add($"{a.Address}  ({a.InterfaceName})");
        }
        if (_ips.Count == 0) { _ips.Add("127.0.0.1"); _address.Items.Add(L.T("네트워크 연결 없음", "No network connection")); }
        _address.SelectedIndexChanged += (_, _) => UpdateQr();

        var steps = _steps;
        steps.Text = L.T(
                "1. iPad의 카메라로 QR 코드를 찍고, 뜨는 링크를 누르세요 (Safari에서 열림).\n\n" +
                "2. 페이지 안내대로 인증서를 설치하고 신뢰를 켭니다. 다 되면 페이지가 알아서 다음 단계로 넘어갑니다.\n\n" +
                "3. 디스플레이를 열어 홈 화면에 추가하고, 홈 화면의 DualPad 앱을 엽니다.\n\n" +
                "4. 이 PC에 \"새 iPad 연결 요청\" 창이 뜨면 코드를 확인하고 허용을 누르세요.",
                "1. Scan the QR code with the iPad's camera and tap the link (it opens in Safari).\n\n" +
                "2. Install the certificate and turn on trust as the page shows. The page moves on by itself when that is done.\n\n" +
                "3. Open the display, add it to the Home Screen and open the DualPad app from the Home Screen.\n\n" +
                "4. When \"New iPad wants to connect\" appears on this PC, check the code and click Allow.");
        var copy = new Button { Text = L.T("복사", "Copy"), AutoSize = true, Margin = new Padding(3, 2, 3, 3) };
        copy.Click += (_, _) => { try { Clipboard.SetText(_url.Text); } catch { } };
        var urlRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        urlRow.Controls.Add(_url);
        urlRow.Controls.Add(copy);

        // Until the iPad is connected: the setup steps. Afterwards the same place shows what to do next.
        var right = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Margin = new Padding(0) };
        _setupRows.Controls.Add(steps);
        if (_ips.Count > 1)
        {
            _setupRows.Controls.Add(new Label { Text = L.T("iPad와 같은 네트워크의 주소를 고르세요:", "Choose the address on the iPad's network:"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
            _setupRows.Controls.Add(_address);
        }
        _setupRows.Controls.Add(new Label { Text = L.T("카메라가 안 되면 iPad Safari에 이 주소를 입력하세요:", "No camera? Type this address into Safari on the iPad:"), AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 0) });
        _setupRows.Controls.Add(urlRow);
        right.Controls.Add(_setupRows);
        right.Controls.Add(_state);
        right.Controls.Add(_next);
        right.Controls.Add(_note);

        var body = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0) };
        body.Controls.Add(_qr, 0, 0);
        body.Controls.Add(right, 1, 0);

        var close = new Button { Text = L.T("닫기", "Close"), AutoSize = true, MinimumSize = new Size(90, 30), DialogResult = DialogResult.Cancel };
        close.Click += (_, _) => Close();
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.Add(close);

        var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        root.Controls.Add(body);
        root.Controls.Add(buttons);
        Controls.Add(root);
        CancelButton = close;

        _address.SelectedIndex = 0;
        UpdateQr();
        _timer.Tick += (_, _) => UpdateState();
        UpdateState();
        _timer.Start();
    }

    private string SetupUrl => $"http://{_ips[Math.Max(0, _address.SelectedIndex)]}:{_httpPort}/setup";

    private void UpdateQr()
    {
        _url.Text = SetupUrl;
        var old = _qr.Image;
        using (var ms = new MemoryStream(SetupProgress.QrPng(SetupUrl)))
            _qr.Image = new Bitmap(Image.FromStream(ms));
        old?.Dispose();
    }

    private void UpdateState()
    {
        var (step, address) = _progress();
        var at = address != null ? $" ({address})" : "";
        // Two ticks in a row, so the virtual display has been attached before "what next" says which one the iPad shows.
        _connectedTicks = _connectedClients() > 0 && _approvedDevices() > 0 ? _connectedTicks + 1 : 0;
        if (!_connectedOnce && _connectedTicks >= 2) ShowNextSteps();
        if (_connectedOnce) return; // stays on "what next" even if the iPad goes away for a moment
        if (_problem() is { } problem)
        {
            _state.ForeColor = Color.Firebrick;
            _state.Text = "⚠ " + problem;
            return;
        }
        (_state.ForeColor, _state.Text) = step switch
        {
            SetupProgress.Step.DisplayOpened => (Color.DarkOrange, L.T($"iPad가 디스플레이를 열었습니다{at}. 허용 창이 뜨면 허용을 누르세요.",
                $"The iPad opened the display{at}. Click Allow when the approval window appears.")),
            SetupProgress.Step.CertificateTrusted => (Color.DarkOrange, L.T($"인증서 설치 완료{at}. 이제 iPad에서 디스플레이를 여세요.",
                $"Certificate installed{at}. Now open the display on the iPad.")),
            SetupProgress.Step.SetupPageOpened => (Color.DarkOrange, L.T($"iPad가 설정 페이지를 열었습니다{at}. 인증서를 설치하고 신뢰를 켜세요.",
                $"The iPad opened the setup page{at}. Install the certificate and turn on trust.")),
            _ => (SystemColors.GrayText, L.T("iPad를 기다리는 중…", "Waiting for the iPad…")),
        };
    }

    /// <summary>First successful connection: the setup steps make way for what to do next. Internal for the CI screenshot.</summary>
    internal void ShowNextSteps()
    {
        _connectedOnce = true;
        _state.ForeColor = Color.ForestGreen;
        _state.Text = L.T("✓ iPad가 연결되었습니다.", "✓ The iPad is connected.");
        _setupRows.Visible = false;
        _note.Visible = false;

        Label Line(string text, bool bold = false) => new()
        {
            Text = text, AutoSize = true, MaximumSize = new Size(380, 0), Margin = new Padding(3, 8, 3, 0),
            Font = bold ? new Font(Font, FontStyle.Bold) : Font,
        };
        _next.Controls.Add(Line(L.T("다음 단계", "What next"), bold: true));
        _next.Controls.Add(Line(L.T(
            "• DualPad는 작업 표시줄 오른쪽 알림 영역에 있습니다. 안 보이면 ^를 누르세요. 아이콘을 작업 표시줄로 끌어 두면 항상 보입니다.",
            "• DualPad lives in the notification area at the right of the taskbar. If you cannot see it, click ^. Drag the icon onto the taskbar to keep it visible.")));
        if (_extended())
        {
            _next.Controls.Add(Line(L.T(
                "• iPad는 확장 모니터입니다. Windows 디스플레이 설정에서 iPad 화면을 실제로 놓은 쪽으로 끌어 맞추세요. iPad 앱을 닫으면 몇 초 뒤 가상 모니터가 꺼지고 창은 PC 화면으로 돌아옵니다.",
                "• The iPad is an extra monitor. In the Windows display settings, drag the iPad's screen to the side where the iPad actually is. When you close the iPad app, the virtual monitor turns off after a few seconds and its windows move back to the PC screen.")));
            var display = new Button { Text = L.T("디스플레이 설정 열기", "Open display settings"), AutoSize = true, Margin = new Padding(14, 4, 3, 0) };
            display.Click += (_, _) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:display") { UseShellExecute = true }); }
                catch { }
            };
            _next.Controls.Add(display);
        }
        else
        {
            _next.Controls.Add(Line(L.T(
                "• iPad에 주 모니터가 그대로 보입니다(미러링). 확장 모니터로 쓰려면 트레이 메뉴 › 설정에서 캡처할 모니터를 확인하세요.",
                "• The iPad shows the main monitor (mirroring). To use it as an extra monitor, check the monitor to capture in tray menu › Settings.")));
        }
        _next.Controls.Add(Line(L.T(
            "• iPad 터치로 PC를 조작합니다: 탭 = 클릭, 길게 누르기 = 오른쪽 클릭, 끌기 = 드래그, 두 손가락 = 스크롤. 애플 펜슬은 필압과 기울기를 아는 펜으로 동작합니다.",
            "• Touch the iPad to control the PC: tap = click, long press = right click, drag = drag, two fingers = scroll. Apple Pencil works as a pen with pressure and tilt.")));
        _next.Controls.Add(Line(L.T(
            "• 화질, 모니터, 시작 옵션은 트레이 아이콘을 더블클릭하면 나오는 설정 창에서 바꿉니다. 이 창은 닫아도 됩니다.",
            "• Picture quality, monitor and start-up options are in the settings window: double-click the tray icon. You can close this window now.")));
        _next.Visible = true;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Dispose();
        _qr.Image?.Dispose();
        base.OnFormClosed(e);
    }
}
