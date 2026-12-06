using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SecondTaskbarClock
{
    /// <summary>Settings window (Persian, right-to-left). Every change is previewed live on the taskbar.</summary>
    public sealed class SettingsForm : Form
    {
        private readonly ClockController _controller;
        private readonly AppSettings _original;
        private readonly string _exePath;
        private readonly List<string> _monitorDevices = new List<string>();
        private bool _loading;

        private readonly ComboBox _zone = NewCombo();
        private readonly ComboBox _calendar = NewCombo();
        private readonly List<string> _zoneIds = new List<string>();
        private readonly ComboBox _monitor = NewCombo();
        private readonly ComboBox _placement = NewCombo();
        private readonly ComboBox _background = NewCombo();
        private readonly ComboBox _colorMode = NewCombo();
        private readonly Button _pickColor = new Button { Text = "انتخاب رنگ…", AutoSize = true };
        private readonly Panel _swatch = new Panel { Width = 28, Height = 22, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(6, 5, 6, 3) };
        private readonly ComboBox _digits = NewCombo();
        private readonly ComboBox _align = NewCombo();
        private readonly NumericUpDown _scale = NewNumber(70, 160, 5);
        private readonly NumericUpDown _gap = NewNumber(0, 400, 1);
        private readonly NumericUpDown _offset = NewNumber(-2000, 2000, 1);
        private readonly CheckBox _seconds = new CheckBox { Text = "نمایش ثانیه", AutoSize = true };
        private readonly CheckBox _autostart = new CheckBox { Text = "اجرا هنگام ورود به ویندوز", AutoSize = true };
        private readonly Label _status = new Label { AutoSize = false, Height = 52, Dock = DockStyle.Fill, ForeColor = SystemColors.GrayText };
        private readonly Timer _statusTimer = new Timer { Interval = 500 };
        private Color _customColor;

        public SettingsForm(ClockController controller, string exePath)
        {
            _controller = controller;
            _original = controller.Settings.Clone();
            _exePath = exePath;
            _customColor = _original.CustomColor;

            Text = "تنظیمات ساعت دوم — Second Taskbar Clock";
            Font = new Font("Segoe UI", 9.5f);
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            BuildLayout();
            LoadValues(_original);
            WireEvents();

            _statusTimer.Tick += delegate { RefreshStatus(); };
            _statusTimer.Start();
            RefreshStatus();
        }

        private static ComboBox NewCombo()
        {
            return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 340, Margin = new Padding(3, 4, 3, 4) };
        }

        private static NumericUpDown NewNumber(int min, int max, int step)
        {
            return new NumericUpDown { Minimum = min, Maximum = max, Increment = step, Width = 90, Margin = new Padding(3, 4, 3, 4) };
        }

        private void BuildLayout()
        {
            var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            AddRow(grid, "منطقه‌ی زمانی (کشور / شهر):", _zone);
            AddRow(grid, "تقویم تاریخ:", _calendar);
            AddRow(grid, "مانیتور مقصد:", _monitor);
            AddRow(grid, "محل نمایش:", _placement);
            AddRow(grid, "پس‌زمینه:", _background);
            var colorRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            colorRow.Controls.Add(_colorMode);
            colorRow.Controls.Add(_pickColor);
            colorRow.Controls.Add(_swatch);
            _colorMode.Width = 200;
            AddRow(grid, "رنگ متن:", colorRow);
            AddRow(grid, "ارقام:", _digits);
            AddRow(grid, "چینش متن:", _align);
            AddRow(grid, "اندازه (درصد):", _scale);
            AddRow(grid, "فاصله تا ساعت ویندوز (px):", _gap);
            AddRow(grid, "جابه‌جایی افقی (px):", _offset);
            AddRow(grid, "", _seconds);
            AddRow(grid, "", _autostart);

            var statusTitle = new Label { Text = "وضعیت:", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
            grid.Controls.Add(statusTitle);
            grid.Controls.Add(_status);

            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 10, 0, 0) };
            var save = new Button { Text = "ذخیره", AutoSize = true, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "انصراف", AutoSize = true, DialogResult = DialogResult.Cancel };
            var defaults = new Button { Text = "بازگشت به پیش‌فرض", AutoSize = true };
            save.Click += delegate { Save(); };
            defaults.Click += delegate { LoadValues(new AppSettings()); Preview(); };
            buttons.Controls.Add(save);
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(defaults);
            AcceptButton = save;
            CancelButton = cancel;
            grid.Controls.Add(new Label());
            grid.Controls.Add(buttons);

            Controls.Add(grid);

            // Every time zone Windows knows, e.g. "(UTC+03:30) Tehran"; Windows names are left-to-right.
            _zone.RightToLeft = RightToLeft.No;
            _zone.Width = 420;
            _monitor.Width = 420;
            _monitor.DropDownWidth = 480;
            _zone.DropDownHeight = 420;
            foreach (TimeZoneInfo tz in TimeZoneInfo.GetSystemTimeZones())
            {
                _zone.Items.Add(tz.DisplayName);
                _zoneIds.Add(tz.Id);
            }
            _calendar.Items.AddRange(new object[] { "شمسی — یکشنبه ۱۵ آذر ۱۴۰۵", "میلادی — Sunday 6 December 2026" });
            _placement.Items.AddRange(new object[] { "کنار ساعت ویندوز", "دقیقاً روی ساعت ویندوز (پوشاندن آن)" });
            _background.Items.AddRange(new object[] { "کاملاً شفاف", "همرنگ Taskbar" });
            _colorMode.Items.AddRange(new object[] { "خودکار (هماهنگ با تم Taskbar)", "سفارشی" });
            _digits.Items.AddRange(new object[] { "فارسی (۱۲:۴۵)", "انگلیسی (12:45)" });
            _align.Items.AddRange(new object[] { "وسط‌چین", "راست‌چین" });
            _digits.Width = _align.Width = 200;
        }

        private static void AddRow(TableLayoutPanel grid, string label, Control control)
        {
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Right | AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) });
            grid.Controls.Add(control);
        }

        private void LoadValues(AppSettings s)
        {
            _loading = true;
            try
            {
                _monitor.Items.Clear();
                _monitorDevices.Clear();
                _monitor.Items.Add("خودکار — اولین مانیتور ثانویه");
                _monitorDevices.Add("");
                int selected = 0;
                foreach (var m in Monitors.GetAll())
                {
                    _monitor.Items.Add(m.Describe());
                    _monitorDevices.Add(m.DeviceName);
                    if (string.Equals(m.DeviceName, s.MonitorDevice, StringComparison.OrdinalIgnoreCase)) selected = _monitorDevices.Count - 1;
                }
                if (selected == 0 && !string.IsNullOrEmpty(s.MonitorDevice))
                {
                    _monitor.Items.Add(s.MonitorDevice + " — متصل نیست");
                    _monitorDevices.Add(s.MonitorDevice);
                    selected = _monitorDevices.Count - 1;
                }
                _monitor.SelectedIndex = selected;

                int zi = _zoneIds.IndexOf(s.TimeZoneId);
                if (zi < 0) zi = _zoneIds.IndexOf(ZoneClock.DefaultZoneId);
                _zone.SelectedIndex = zi >= 0 ? zi : 0;
                _calendar.SelectedIndex = s.Calendar == CalendarKind.Gregorian ? 1 : 0;
                _placement.SelectedIndex = s.Placement == Placement.OverClock ? 1 : 0;
                _background.SelectedIndex = s.MatchTaskbarBackground || s.Placement == Placement.OverClock ? 1 : 0;
                _colorMode.SelectedIndex = s.ColorMode == ColorMode.Custom ? 1 : 0;
                _customColor = s.CustomColor;
                _digits.SelectedIndex = s.PersianDigits ? 0 : 1;
                _align.SelectedIndex = s.AlignRight ? 1 : 0;
                _scale.Value = s.ScalePercent;
                _gap.Value = s.GapPx;
                _offset.Value = s.OffsetXPx;
                _seconds.Checked = s.ShowSeconds;
                try { _autostart.Checked = Autostart.IsEnabled; } catch (Exception) { }
                UpdateColorControls();
            }
            finally { _loading = false; }
        }

        private void WireEvents()
        {
            EventHandler changed = delegate { if (!_loading) { UpdateColorControls(); Preview(); } };
            _zone.SelectedIndexChanged += changed;
            _calendar.SelectedIndexChanged += changed;
            _monitor.SelectedIndexChanged += changed;
            _placement.SelectedIndexChanged += changed;
            _background.SelectedIndexChanged += changed;
            _colorMode.SelectedIndexChanged += changed;
            _digits.SelectedIndexChanged += changed;
            _align.SelectedIndexChanged += changed;
            _scale.ValueChanged += changed;
            _gap.ValueChanged += changed;
            _offset.ValueChanged += changed;
            _seconds.CheckedChanged += changed;
            _pickColor.Click += delegate
            {
                using (var dlg = new ColorDialog { Color = _customColor, FullOpen = true })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _customColor = dlg.Color;
                        _colorMode.SelectedIndex = 1;
                        UpdateColorControls();
                        Preview();
                    }
                }
            };
        }

        private void UpdateColorControls()
        {
            // Covering the Windows clock needs the taskbar-coloured background; the gap is irrelevant then.
            bool over = _placement.SelectedIndex == 1;
            if (over && _background.SelectedIndex != 1)
            {
                bool wasLoading = _loading;
                _loading = true;
                _background.SelectedIndex = 1;
                _loading = wasLoading;
            }
            _background.Enabled = !over;
            _gap.Enabled = !over;

            bool custom = _colorMode.SelectedIndex == 1;
            _pickColor.Enabled = custom;
            Color c = custom ? _customColor : TaskbarTheme.AutoTextColor();
            _swatch.BackColor = Color.FromArgb(255, c);   // panels cannot show alpha
        }

        private AppSettings Collect()
        {
            var s = new AppSettings
            {
                TimeZoneId = _zone.SelectedIndex >= 0 ? _zoneIds[_zone.SelectedIndex] : ZoneClock.DefaultZoneId,
                Calendar = _calendar.SelectedIndex == 1 ? CalendarKind.Gregorian : CalendarKind.Persian,
                MonitorDevice = _monitor.SelectedIndex >= 0 ? _monitorDevices[_monitor.SelectedIndex] : "",
                Placement = _placement.SelectedIndex == 1 ? Placement.OverClock : Placement.BesideClock,
                MatchTaskbarBackground = _background.SelectedIndex == 1,
                ColorMode = _colorMode.SelectedIndex == 1 ? ColorMode.Custom : ColorMode.Auto,
                CustomColor = _customColor,
                PersianDigits = _digits.SelectedIndex == 0,
                AlignRight = _align.SelectedIndex == 1,
                ScalePercent = (int)_scale.Value,
                GapPx = (int)_gap.Value,
                OffsetXPx = (int)_offset.Value,
                ShowSeconds = _seconds.Checked
            };
            return s;
        }

        private void Preview()
        {
            _controller.Settings = Collect();
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            _status.Text = (_controller.Status ?? "") +
                           (_controller.TargetDescription != null ? Environment.NewLine + "مانیتور " + _controller.TargetDescription : "");
        }

        private void Save()
        {
            var s = Collect();
            try
            {
                s.Save();
                Autostart.Set(_autostart.Checked, _exePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "ذخیره‌ی تنظیمات ناموفق بود:\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1,
                    MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
                DialogResult = DialogResult.None;
                return;
            }
            _controller.Settings = s;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _statusTimer.Stop();
            _statusTimer.Dispose();
            if (DialogResult != DialogResult.OK) _controller.Settings = _original;   // discard preview
            base.OnFormClosed(e);
        }
    }
}
