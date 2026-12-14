using System.Drawing;
using DualPad.Core;
using DualPad.Core.Capture;
using DualPad.Core.Config;
using DualPad.Core.Security;

namespace DualPad.Host;

/// <summary>What changed when the user pressed Apply.</summary>
internal sealed record SettingsApplied(bool CaptureChanged, bool FrameRateChanged, bool StartupChanged);

/// <summary>
/// P4 settings window: quality preset, frame rate (120 Hz experiment), codec, capture monitor, virtual display,
/// input and start-up. Edits a copy and writes it into the live options on Apply.
/// </summary>
internal sealed class SettingsForm : Form
{
    private readonly HostOptions _options;
    private readonly Func<IReadOnlyList<DisplayOutput>> _displays;
    private readonly Func<string> _status;
    private readonly Action<SettingsApplied> _applied;
    private readonly Func<IReadOnlyList<PairedDevice>>? _devices;
    private readonly Func<string, bool>? _revoke;
    private readonly ListView _deviceList = new()
    {
        View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, MultiSelect = false,
        Width = 520, Height = 96, Margin = new Padding(3, 3, 3, 3),
    };
    private readonly Button _revokeButton = new() { Text = L.T("허용 해제", "Remove"), AutoSize = true, Enabled = false, Margin = new Padding(3, 3, 3, 3) };

    private readonly ComboBox _preset = Combo();
    private readonly NumericUpDown _quality = Number(10, 35);
    private readonly NumericUpDown _bitrate = Number(5, 150);
    private readonly ComboBox _fps = Combo();
    private readonly ComboBox _codec = Combo();
    private readonly ComboBox _display = Combo();
    private readonly CheckBox _manageVirtual = Check(L.T("iPad가 연결된 동안에만 가상 모니터 사용", "Use the virtual monitor only while an iPad is connected"));
    private readonly NumericUpDown _offDelay = Number(0, 300);
    private readonly CheckBox _autoRes = Check(L.T("가상 모니터 해상도를 iPad에 자동으로 맞춤", "Match the virtual monitor's resolution to the iPad"));
    private readonly CheckBox _keepAlive = Check(L.T("화면이 멈춰 있어도 계속 전송 (반응이 빠름, iPad 배터리 조금 더 씀)",
        "Keep sending while the screen is still (faster response, slightly more iPad battery)"));
    private readonly CheckBox _input = Check(L.T("iPad 터치로 PC 조작", "Control the PC with iPad touch"));
    private readonly CheckBox _pen = Check(L.T("애플 펜슬을 펜으로 (필압·기울기)", "Use Apple Pencil as a pen (pressure, tilt)"));
    private readonly CheckBox _startup = Check(L.T("Windows 시작 시 자동 실행", "Start with Windows"));
    private readonly CheckBox _updates = Check(L.T("새 버전이 나오면 알림 (하루 한 번 GitHub 확인)", "Tell me about new versions (checks GitHub once a day)"));
    private readonly ComboBox _language = Combo();
    private readonly Label _statusLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 8, 3, 3) };
    private readonly TableLayoutPanel _content = new() { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Top };
    private readonly Panel _scroll = new() { Dock = DockStyle.Fill, AutoScroll = true, Margin = new Padding(0) };
    private readonly FlowLayoutPanel _buttons = new()
        { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };

    private static readonly (string Key, string Text)[] PresetItems =
    {
        ("sharp", L.T("선명 — 글자 우선 (유선·좋은 Wi-Fi, 최대 60 Mbit/s)", "Sharp — text first (wired or strong Wi-Fi, up to 60 Mbit/s)")),
        ("balanced", L.T("균형 — 기본 (최대 30 Mbit/s)", "Balanced — default (up to 30 Mbit/s)")),
        ("saver", L.T("절약 — Wi-Fi가 약할 때 (최대 12 Mbit/s)", "Saver — for weak Wi-Fi (up to 12 Mbit/s)")),
        ("custom", L.T("직접 설정", "Custom")),
    };

    private static readonly (int Fps, string Text)[] FpsItems = { (60, "60 fps"), (120, L.T("120 fps (실험)", "120 fps (experimental)")) };
    private static readonly (string Key, string Text)[] CodecItems = { ("auto", L.T("자동 (HEVC 우선)", "Auto (HEVC first)")), ("hevc", "HEVC"), ("h264", "H.264") };
    // Each language in its own words, so it can be found whichever language the window is in.
    private static readonly (string Key, string Text)[] LanguageItems =
        { ("auto", L.T("자동 (Windows 언어)", "Auto (Windows language)")), ("ko", "한국어"), ("en", "English") };
    private readonly List<string> _displayKeys = new();

    public SettingsForm(HostOptions options, Func<IReadOnlyList<DisplayOutput>> displays, Func<string> status, Action<SettingsApplied> applied,
        Func<IReadOnlyList<PairedDevice>>? devices = null, Func<string, bool>? revoke = null)
    {
        _devices = devices;
        _revoke = revoke;
        _options = options;
        _displays = displays;
        _status = status;
        _applied = applied;

        Text = L.T("DualPad 설정", "DualPad Settings");
        Icon = AppIcons.Main;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        // Sized in FitToScreen: as tall as the content, but never taller than the screen (a 1080p laptop at 150 %
        // has about 700 px); then the groups scroll while the status line and the buttons stay visible.
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.5f);
        Padding = new Padding(12);

        foreach (var (_, text) in PresetItems) _preset.Items.Add(text);
        foreach (var (_, text) in FpsItems) _fps.Items.Add(text);
        foreach (var (_, text) in CodecItems) _codec.Items.Add(text);
        foreach (var (_, text) in LanguageItems) _language.Items.Add(text);
        _preset.SelectedIndexChanged += (_, _) => SyncPresetFields();
        _manageVirtual.CheckedChanged += (_, _) => _offDelay.Enabled = _manageVirtual.Checked;

        var root = _content;
        root.Controls.Add(Group(L.T("화면 품질", "Picture quality"),
            Row(L.T("화질", "Quality"), _preset),
            Row(L.T("화질 값 (낮을수록 선명)", "Quality value (lower = sharper)"), _quality),
            Row(L.T("비트레이트 상한 (Mbit/s)", "Bitrate cap (Mbit/s)"), _bitrate),
            Row(L.T("프레임레이트", "Frame rate"), _fps),
            Row(L.T("코덱", "Codec"), _codec),
            Full(_keepAlive)));
        root.Controls.Add(Group(L.T("모니터", "Monitor"),
            Row(L.T("캡처할 모니터", "Monitor to capture"), _display),
            Full(_manageVirtual),
            Row(L.T("iPad가 끊긴 뒤 끄기까지 (초)", "Turn off after the iPad leaves (s)"), _offDelay),
            Full(_autoRes)));
        root.Controls.Add(Group(L.T("입력", "Input"), Full(_input), Full(_pen)));
        if (devices != null)
        {
            _deviceList.Columns.Add("iPad", 200);
            _deviceList.Columns.Add(L.T("허용한 날", "Allowed on"), 130);
            _deviceList.Columns.Add(L.T("마지막 연결", "Last connected"), 170);
            _deviceList.SelectedIndexChanged += (_, _) => _revokeButton.Enabled = _deviceList.SelectedItems.Count == 1;
            _revokeButton.Click += (_, _) => RevokeSelected();
            var hint = new Label
            {
                Text = L.T("처음 연결하는 iPad는 이 PC에서 허용해야 화면을 보거나 조작할 수 있습니다.",
                    "A new iPad must be allowed on this PC before it can view or control the screen."),
                AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 3, 3, 3),
            };
            root.Controls.Add(Group(L.T("허용한 iPad", "Allowed iPads"), Full(hint), Full(_deviceList), Full(_revokeButton)));
            LoadDevices();
        }
        root.Controls.Add(Group(L.T("시작", "General"), Full(_startup), Full(_updates), Row(L.T("언어 (Language)", "Language (언어)"), _language)));
        var buttons = _buttons;
        // Shown modeless (Show, not ShowDialog), so DialogResult alone would not close it.
        var close = new Button { Text = L.T("닫기", "Close"), AutoSize = true };
        close.Click += (_, _) => Close();
        var apply = new Button { Text = L.T("적용", "Apply"), AutoSize = true };
        var defaults = new Button { Text = L.T("기본값", "Defaults"), AutoSize = true };
        apply.Click += (_, _) => Apply();
        defaults.Click += (_, _) => LoadValues(new HostOptions().Normalize());
        buttons.Controls.Add(close);
        buttons.Controls.Add(apply);
        buttons.Controls.Add(defaults);
        _scroll.Controls.Add(root);
        var outer = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = new Padding(0) };
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.Controls.Add(_scroll, 0, 0);
        outer.Controls.Add(_statusLabel, 0, 1);
        outer.Controls.Add(buttons, 0, 2);
        Controls.Add(outer);
        AcceptButton = apply;
        CancelButton = close;

        LoadValues(options);
        _timer.Tick += (_, _) =>
        {
            var lines = _statusLabel.Text.Split('\n').Length;
            _statusLabel.Text = _status();
            if (_statusLabel.Text.Split('\n').Length != lines) FitToScreen(); // a warning line came or went
        };
        _statusLabel.Text = _status();
        _timer.Start();
    }

    private void LoadValues(HostOptions o)
    {
        _preset.SelectedIndex = Math.Max(0, Array.FindIndex(PresetItems, p => p.Key == o.QualityPreset));
        _quality.Value = Math.Clamp(o.Quality, (int)_quality.Minimum, (int)_quality.Maximum);
        _bitrate.Value = Math.Clamp(o.BitrateMbps, (int)_bitrate.Minimum, (int)_bitrate.Maximum);
        _fps.SelectedIndex = o.FrameRate >= 100 ? 1 : 0;
        _codec.SelectedIndex = Math.Max(0, Array.FindIndex(CodecItems, c => c.Key == o.Codec));
        _keepAlive.Checked = o.KeepStreamAlive;

        _display.Items.Clear();
        _displayKeys.Clear();
        void AddDisplay(string key, string text) { _displayKeys.Add(key); _display.Items.Add(text); }
        AddDisplay("auto", L.T("자동 (가상 모니터 우선, 없으면 주 모니터)", "Auto (virtual monitor, else the main monitor)"));
        AddDisplay("primary", L.T("주 모니터 (미러링)", "Main monitor (mirroring)"));
        IReadOnlyList<DisplayOutput> list;
        try { list = _displays(); } catch { list = Array.Empty<DisplayOutput>(); }
        foreach (var d in list)
            AddDisplay(d.ShortName, $"{d.ShortName}  {d.Width}x{d.Height}@{d.RefreshHz}Hz" +
                (d.IsVirtual ? L.T("  가상", "  virtual") : "") + (d.Primary ? L.T("  주 모니터", "  main") : ""));
        var idx = _displayKeys.FindIndex(k => string.Equals(k, o.Display, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) { AddDisplay(o.Display, o.Display + L.T(" (지금 없음)", " (not present)")); idx = _displayKeys.Count - 1; }
        _display.SelectedIndex = idx;

        _manageVirtual.Checked = o.ManageVirtualDisplay;
        _offDelay.Value = Math.Clamp(o.VirtualDisplayOffDelaySeconds, (int)_offDelay.Minimum, (int)_offDelay.Maximum);
        _offDelay.Enabled = o.ManageVirtualDisplay;
        _autoRes.Checked = o.AutoResolution;
        _input.Checked = o.AllowInput;
        _pen.Checked = o.PenMode == "pen";
        _startup.Checked = o.StartWithWindows;
        _updates.Checked = o.CheckForUpdates;
        _language.SelectedIndex = Math.Max(0, Array.FindIndex(LanguageItems, l => l.Key == o.Language));
        SyncPresetFields();
    }

    /// <summary>Preset selected: show its values read-only; "custom": make them editable.</summary>
    private void SyncPresetFields()
    {
        var key = PresetItems[Math.Max(0, _preset.SelectedIndex)].Key;
        var custom = key == "custom";
        _quality.Enabled = _bitrate.Enabled = custom;
        if (!custom && HostOptions.Presets.TryGetValue(key, out var p))
        {
            _quality.Value = p.Quality;
            _bitrate.Value = p.BitrateMbps;
        }
    }

    private void Apply()
    {
        var o = _options;
        var before = (o.EffectiveQuality, o.EffectiveBitrateMbps, o.FrameRate, o.Codec, o.Display, o.KeepStreamAlive);
        var startupBefore = o.StartWithWindows;
        var languageBefore = o.Language;

        o.QualityPreset = PresetItems[_preset.SelectedIndex].Key;
        if (o.QualityPreset == "custom")
        {
            o.Quality = (int)_quality.Value;
            o.BitrateMbps = (int)_bitrate.Value;
        }
        o.FrameRate = FpsItems[_fps.SelectedIndex].Fps;
        o.Codec = CodecItems[_codec.SelectedIndex].Key;
        o.KeepStreamAlive = _keepAlive.Checked;
        o.Display = _displayKeys[_display.SelectedIndex];
        o.ManageVirtualDisplay = _manageVirtual.Checked;
        o.VirtualDisplayOffDelaySeconds = (int)_offDelay.Value;
        o.AutoResolution = _autoRes.Checked;
        o.AllowInput = _input.Checked;
        o.PenMode = _pen.Checked ? "pen" : "mouse";
        o.StartWithWindows = _startup.Checked;
        o.CheckForUpdates = _updates.Checked;
        o.Language = LanguageItems[_language.SelectedIndex].Key;
        o.Normalize();

        var after = (o.EffectiveQuality, o.EffectiveBitrateMbps, o.FrameRate, o.Codec, o.Display, o.KeepStreamAlive);
        _applied(new SettingsApplied(before != after, before.FrameRate != after.FrameRate, startupBefore != o.StartWithWindows));
        _statusLabel.Text = L.T("적용했습니다. ", "Applied. ") + _status();
        // Told in the language just chosen, since that is the one the user reads.
        var korean = L.IsKorean(o.Language, System.Globalization.CultureInfo.CurrentUICulture);
        if (o.Language != languageBefore && korean != L.Korean)
            MessageBox.Show(this, korean
                    ? "언어는 DualPad를 다시 시작하면 바뀝니다 (트레이 메뉴 › 종료 후 다시 실행)."
                    : "The language changes when DualPad is restarted (tray menu › Exit, then start it again).",
                "DualPad", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void LoadDevices()
    {
        if (_devices == null) return;
        _deviceList.Items.Clear();
        IReadOnlyList<PairedDevice> list;
        try { list = _devices(); } catch { list = Array.Empty<PairedDevice>(); }
        foreach (var d in list)
        {
            var item = new ListViewItem(new[] { d.Name, d.ApprovedAt.ToString("yyyy-MM-dd"), d.LastSeenAt.ToString("yyyy-MM-dd HH:mm") }) { Tag = d.Id };
            _deviceList.Items.Add(item);
        }
        if (list.Count == 0) _deviceList.Items.Add(new ListViewItem(new[] { L.T("(아직 없음)", "(none yet)"), "", "" }) { ForeColor = SystemColors.GrayText });
        _revokeButton.Enabled = false;
    }

    private void RevokeSelected()
    {
        if (_deviceList.SelectedItems.Count != 1 || _deviceList.SelectedItems[0].Tag is not string id) return;
        var name = _deviceList.SelectedItems[0].Text;
        var answer = MessageBox.Show(this, L.T($"{name}의 연결 허용을 해제할까요?\n\n연결되어 있으면 바로 끊기고, 다시 쓰려면 PC에서 다시 허용해야 합니다.",
                $"Remove {name} from the allowed iPads?\n\nIf it is connected it is disconnected right away; to use it again it has to be allowed on the PC again."),
            "DualPad", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
        _revoke?.Invoke(id);
        LoadDevices();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FitToScreen();
        if (StartPosition == FormStartPosition.CenterScreen) CenterToScreen();
    }

    /// <summary>Content height if it fits on the screen, else the screen's height with the groups scrolling.</summary>
    private void FitToScreen()
    {
        if (!IsHandleCreated) return;
        var content = _content.GetPreferredSize(Size.Empty);
        _statusLabel.MaximumSize = new Size(content.Width - _statusLabel.Margin.Horizontal, 0); // long warnings wrap
        var bottom = _statusLabel.GetPreferredSize(new Size(content.Width, 0)).Height + _statusLabel.Margin.Vertical
                     + _buttons.GetPreferredSize(Size.Empty).Height + _buttons.Margin.Vertical;
        var area = Screen.FromControl(this).WorkingArea;
        var frame = Size - ClientSize;
        var wanted = content.Height + bottom + Padding.Vertical;
        var max = area.Height - frame.Height;
        var scrolls = wanted > max;
        ClientSize = new Size(content.Width + Padding.Horizontal + (scrolls ? SystemInformation.VerticalScrollBarWidth : 0),
            Math.Min(wanted, max));
        if (Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Dispose();
        base.OnFormClosed(e);
    }

    // ---------------------------------------------------------------- layout helpers

    private static ComboBox Combo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360, Margin = new Padding(3, 3, 3, 3) };

    private static NumericUpDown Number(int min, int max) => new() { Minimum = min, Maximum = max, Width = 80, Margin = new Padding(3, 3, 3, 3) };

    private static CheckBox Check(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 4, 3, 4) };

    private static Control[] Row(string label, Control field) =>
        new Control[] { new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 12, 3) }, field };

    private static Control[] Full(Control c) => new[] { c };

    private static GroupBox Group(string title, params Control[][] rows)
    {
        var table = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(4, 2, 4, 4) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foreach (var row in rows)
        {
            var r = table.RowCount++;
            if (row.Length == 1)
            {
                table.Controls.Add(row[0], 0, r);
                table.SetColumnSpan(row[0], 2);
            }
            else
            {
                table.Controls.Add(row[0], 0, r);
                table.Controls.Add(row[1], 1, r);
            }
        }
        var box = new GroupBox { Text = title, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 6), Margin = new Padding(0, 0, 0, 8) };
        box.Controls.Add(table);
        return box;
    }
}
