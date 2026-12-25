using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace RaYUMA
{
    [Serializable]
    public class DragStep
    {
        public int StartX = 500;
        public int StartY = 400;
        public int EndX = 650;
        public int EndY = 400;
        public int DurationMs = 350;
        public int DelayAfterMs = 250;
    }

    [Serializable]
    public class ClickPoint
    {
        public int X = 500;
        public int Y = 400;
    }

    [Serializable]
    public class AppSettings
    {
        // RepeatCount = complete farming cycles (0 = infinite)
        public int RepeatCount = 0;
        public bool FarmAutomationEnabled = true;

        public DragStep[] Steps = new DragStep[]
        {
            new DragStep(),
            new DragStep { StartX = 650, StartY = 400, EndX = 500, EndY = 400 },
            new DragStep(),
            new DragStep { StartX = 500, StartY = 400, EndX = 650, EndY = 400 }
        };

        public int FarmDurationSeconds = 600;
        public int BreakDurationSeconds = 60;
        public int FlarisLoadingSeconds = 2;
        public int PostFlarisWaitSeconds = 1;
        public int ChannelSelectSeconds = 1;
        public int FarmSiteLoadingSeconds = 2;
        public int HoldWSeconds = 5;
        public decimal HoldDSeconds = 0.5m;

        // Auto Perin conversion checks after a complete 4-drag loop
        public bool AutoPerinEnabled = false;
        public int AutoPerinIntervalSeconds = 60;

        public ClickPoint FlarisPoint = new ClickPoint { X = 500, Y = 400 };
        public ClickPoint FlarisSecondPoint = new ClickPoint { X = 500, Y = 400 };
        public ClickPoint FarmSitePoint = new ClickPoint { X = 600, Y = 400 };
        // ChannelPoint is Channel 1 (kept for compatibility with older settings files).
        public ClickPoint ChannelPoint = new ClickPoint { X = 650, Y = 450 };
        public ClickPoint Channel2Point = new ClickPoint { X = 650, Y = 480 };
        public ClickPoint Channel3Point = new ClickPoint { X = 650, Y = 510 };
        public bool ChannelRotationEnabled = true;
        public int StartingChannel = 1;
        public int LoopsPerChannel = 5;
        public ClickPoint BuffPoint = new ClickPoint { X = 700, Y = 400 };
        public ClickPoint PerinPoint = new ClickPoint { X = 800, Y = 500 };
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate (object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    MessageBox.Show(e.Exception.ToString(), "raYUMA startup/runtime error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e)
                {
                    Exception ex = e.ExceptionObject as Exception;
                    MessageBox.Show(ex == null ? Convert.ToString(e.ExceptionObject) : ex.ToString(),
                        "raYUMA fatal error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "raYUMA could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    public sealed class MainForm : Form
    {
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, INPUT[] inputs, int size);

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public INPUTUNION U; }
        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx, dy;
            public uint mouseData, dwFlags, time;
            public IntPtr dwExtraInfo;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk, wScan;
            public uint dwFlags, time;
            public IntPtr dwExtraInfo;
        }

        private const uint INPUT_MOUSE = 0, INPUT_KEYBOARD = 1;
        private const uint LEFTDOWN = 0x0002, LEFTUP = 0x0004, RIGHTDOWN = 0x0008, RIGHTUP = 0x0010, KEYUP = 0x0002;
        private const ushort VK_SHIFT = 0x10, VK_W = 0x57, VK_D = 0x44, VK_I = 0x49;
        private const int HK_TOGGLE = 1, HK_STOP = 2, HK_CAPTURE = 3;

        private readonly object inputLock = new object();
        private readonly TextBox[,] dragFields = new TextBox[4, 6];
        private readonly TextBox[,] clickFields = new TextBox[6, 2];
        private readonly string[] headers = { "Start X", "Start Y", "End X", "End Y", "Drag ms", "Pause ms" };
        private readonly string[] actions = { "SHIFT + LEFT DRAG", "RIGHT DRAG LEFT", "SHIFT + LEFT DRAG", "RIGHT DRAG RIGHT" };
        private readonly string[] clickNames =
        {
            "FLARIS TELEPORT",
            "FLARIS TELEPORT (AFTER LOAD)",
            "FARM-SITE TELEPORT",
            "CHANNEL SELECTION",
            "BUFFS",
            "PERIN CONVERSION CLICK"
        };

        private readonly Label status = new Label();
        private readonly NumericUpDown repeat = new NumericUpDown();
        private readonly NumericUpDown farmDuration = new NumericUpDown();
        private readonly NumericUpDown breakDuration = new NumericUpDown();
        private readonly NumericUpDown flarisLoading = new NumericUpDown();
        private readonly NumericUpDown postFlarisWait = new NumericUpDown();
        private readonly NumericUpDown channelSelect = new NumericUpDown();
        private readonly NumericUpDown farmSiteLoading = new NumericUpDown();
        private readonly NumericUpDown holdW = new NumericUpDown();
        private readonly NumericUpDown holdD = new NumericUpDown();
        private readonly NumericUpDown autoPerinInterval = new NumericUpDown();
        private readonly NumericUpDown startingChannel = new NumericUpDown();
        private readonly NumericUpDown loopsPerChannel = new NumericUpDown();
        private readonly CheckBox channelRotationEnabled = new CheckBox();
        private readonly TextBox[,] extraChannelFields = new TextBox[2, 2];
        private readonly CheckBox autoPerinEnabled = new CheckBox();
        private readonly CheckBox farmAutomationEnabled = new CheckBox();

        private readonly string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "raYUMA-settings.xml");
        private AppSettings settings = new AppSettings();
        private volatile bool stopRequested = true;
        private volatile bool running = false;
        private Thread worker;
        private Image bannerImage;

        private int captureRow = -1;
        private int captureColumn = -1;
        private int captureClickIndex = -1;

        public MainForm()
        {
            Text = "raYUMA v1.2 — CYCLE BILLPOSTER EDITION";
            Width = 1160;
            Height = 880;
            MinimumSize = new Size(1060, 760);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(218, 229, 239);
            ForeColor = Color.FromArgb(28, 48, 70);
            Font = new Font("Segoe UI", 9F);

            LoadBannerImage();
            BuildUi();
            LoadSettings();

            Shown += OnShown;
            FormClosing += OnFormClosing;
        }

        private void LoadBannerImage()
        {
            string[] candidates =
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "banner.jpeg"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "banner.jpg"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "banner.png")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (!File.Exists(candidates[i])) continue;
                try
                {
                    using (FileStream fs = new FileStream(candidates[i], FileMode.Open, FileAccess.Read))
                    using (Image temp = Image.FromStream(fs))
                    {
                        bannerImage = new Bitmap(temp);
                    }
                    return;
                }
                catch { }
            }
        }

        private void OnShown(object sender, EventArgs e)
        {
            bool a = RegisterHotKey(Handle, HK_TOGGLE, 0, (uint)Keys.F6);
            bool b = RegisterHotKey(Handle, HK_STOP, 0, (uint)Keys.F7);
            bool c = RegisterHotKey(Handle, HK_CAPTURE, 0, (uint)Keys.F8);
            if (!a || !b || !c) status.Text = "READY — one or more hotkeys are already in use";
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            StopAutomation();
            UnregisterHotKey(Handle, HK_TOGGLE);
            UnregisterHotKey(Handle, HK_STOP);
            UnregisterHotKey(Handle, HK_CAPTURE);
            if (bannerImage != null)
            {
                bannerImage.Dispose();
                bannerImage = null;
            }
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(16)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 145));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            Controls.Add(root);

            Panel banner = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(14, 25, 38)
            };
            banner.Paint += Banner_Paint;
            banner.Resize += delegate { banner.Invalidate(); };
            root.Controls.Add(banner, 0, 0);

            TabControl tabs = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
            TabPage farmTab = new TabPage("FARM LOOP") { BackColor = Color.FromArgb(218, 229, 239), ForeColor = Color.FromArgb(28, 48, 70) };
            TabPage cycleTab = new TabPage("CYCLE SETTINGS") { BackColor = Color.FromArgb(218, 229, 239), ForeColor = Color.FromArgb(28, 48, 70), AutoScroll = true };
            tabs.TabPages.Add(farmTab);
            tabs.TabPages.Add(cycleTab);
            root.Controls.Add(tabs, 0, 1);

            BuildFarmTab(farmTab);
            BuildCycleTab(cycleTab);

            Panel footer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(24, 57, 91),
                Padding = new Padding(12)
            };
            Button startButton = MakeButton("START / STOP  [F6]");
            startButton.Size = new Size(190, 36);
            startButton.Location = new Point(10, 8);
            startButton.Click += delegate { ToggleAutomation(); };
            footer.Controls.Add(startButton);

            Button stopButton = MakeButton("EMERGENCY STOP  [F7]");
            stopButton.Size = new Size(190, 36);
            stopButton.Location = new Point(210, 8);
            stopButton.BackColor = Color.FromArgb(130, 35, 48);
            stopButton.Click += delegate { StopAutomation(); };
            footer.Controls.Add(stopButton);

            status.AutoSize = true;
            status.ForeColor = Color.FromArgb(246, 218, 145);
            status.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            status.Text = "READY — F6 to start farming";
            status.Location = new Point(420, 10);
            footer.Controls.Add(status);

            Label keys = new Label
            {
                AutoSize = true,
                ForeColor = Color.Silver,
                Text = "F6 Farm Start/Stop     F7 Emergency Stop     F8 Capture selected coordinate",
                Location = new Point(420, 43)
            };
            footer.Controls.Add(keys);
            root.Controls.Add(footer, 0, 2);
        }

        private void Banner_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Control panel = (Control)sender;
            int w = panel.Width;
            int h = panel.Height;

            using (LinearGradientBrush bg = new LinearGradientBrush(
                new Point(0, 0), new Point(w, 0),
                Color.FromArgb(10, 18, 30), Color.FromArgb(24, 40, 64)))
            {
                g.FillRectangle(bg, 0, 0, w, h);
            }

            if (bannerImage != null)
            {
                float scale = Math.Max((float)w / bannerImage.Width, (float)h / bannerImage.Height);
                int drawW = (int)Math.Round(bannerImage.Width * scale);
                int drawH = (int)Math.Round(bannerImage.Height * scale);
                int drawX = (w - drawW) / 2;
                int drawY = (h - drawH) / 2;
                g.DrawImage(bannerImage, new Rectangle(drawX, drawY, drawW, drawH));
            }
            else
            {
                using (Font titleFont = new Font("Segoe UI", 30F, FontStyle.Bold))
                using (SolidBrush goldBrush = new SolidBrush(Color.FromArgb(246, 218, 145)))
                using (Font subFont = new Font("Segoe UI", 9.5F, FontStyle.Bold))
                using (SolidBrush subBrush = new SolidBrush(Color.FromArgb(215, 228, 244)))
                {
                    g.DrawString("raYUMA", titleFont, goldBrush, 24, 28);
                    g.DrawString("BILLPOSTER EDITION  |  Put banner.jpeg next to EXE for custom art", subFont, subBrush, 26, 86);
                }
            }

            using (Pen goldPen = new Pen(Color.FromArgb(200, 160, 80), 1.5f))
            {
                g.DrawRectangle(goldPen, 1, 1, w - 3, h - 3);
            }
        }

        private void BuildFarmTab(TabPage tab)
        {
            TableLayoutPanel panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(8)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            tab.Controls.Add(panel);

            Label hint = new Label
            {
                Text = "Configure the four farming drag actions. Select Set start/end, move the pointer, then press F8.",
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(45, 65, 85),
                TextAlign = ContentAlignment.MiddleLeft
            };
            panel.Controls.Add(hint, 0, 0);

            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 8,
                RowCount = 5,
                Padding = new Padding(4),
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                BackColor = Color.FromArgb(190, 209, 225)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 172));
            for (int i = 0; i < 6; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));

            AddGridLabel(grid, "ACTION", 0, 0, true);
            for (int c = 0; c < 6; c++) AddGridLabel(grid, headers[c], c + 1, 0, true);
            AddGridLabel(grid, "COORDINATES", 7, 0, true);

            for (int r = 0; r < 4; r++)
            {
                AddGridLabel(grid, actions[r], 0, r + 1, false);
                for (int c = 0; c < 6; c++)
                {
                    TextBox tb = MakeTextBox();
                    tb.Dock = DockStyle.Fill;
                    tb.TextAlign = HorizontalAlignment.Center;
                    tb.Margin = new Padding(4, 9, 4, 9);
                    dragFields[r, c] = tb;
                    grid.Controls.Add(tb, c + 1, r + 1);
                }

                FlowLayoutPanel buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    Padding = new Padding(2)
                };
                Button start = MakeButton("Set start");
                start.Width = 94;
                start.Height = 27;
                int row = r;
                start.Click += delegate { captureRow = row; captureColumn = 0; captureClickIndex = -1; status.Text = "Move pointer to START position, then press F8"; };
                Button end = MakeButton("Set end");
                end.Width = 94;
                end.Height = 27;
                end.Click += delegate { captureRow = row; captureColumn = 2; captureClickIndex = -1; status.Text = "Move pointer to END position, then press F8"; };
                buttons.Controls.Add(start);
                buttons.Controls.Add(end);
                grid.Controls.Add(buttons, 7, r + 1);
            }
            panel.Controls.Add(grid, 0, 1);

            FlowLayoutPanel options = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                Padding = new Padding(0, 8, 0, 0)
            };
            farmAutomationEnabled.Text = "FARM AUTOMATION ON";
            farmAutomationEnabled.AutoSize = true;
            farmAutomationEnabled.Checked = true;
            farmAutomationEnabled.ForeColor = Color.FromArgb(28, 48, 70);
            farmAutomationEnabled.Margin = new Padding(4, 7, 12, 0);
            farmAutomationEnabled.CheckedChanged += delegate
            {
                if (!farmAutomationEnabled.Checked && running) StopAutomation();
                farmAutomationEnabled.Text = farmAutomationEnabled.Checked ? "FARM AUTOMATION ON" : "FARM AUTOMATION OFF — drag cycle disabled";
            };
            options.Controls.Add(farmAutomationEnabled);
            AddInlineLabel(options, "Repeat cycles (0 = infinite):");
            ConfigureNumber(repeat, 0, 100000, 0, 100);
            options.Controls.Add(repeat);
            Button save = MakeButton("SAVE SETTINGS");
            save.Click += delegate { SaveSettings(); };
            options.Controls.Add(save);
            Button load = MakeButton("LOAD SETTINGS");
            load.Click += delegate { LoadSettings(); };
            options.Controls.Add(load);
            panel.Controls.Add(options, 0, 2);
        }

        private void BuildCycleTab(TabPage tab)
        {
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 25,
                Padding = new Padding(16)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tab.Controls.Add(layout);

            AddSectionLabel(layout, "FARMING & BREAK", 0);
            AddSettingRow(layout, "Farming duration (seconds)", farmDuration, 1, 1, 86400, 600);
            AddSettingRow(layout, "Break time (seconds)", breakDuration, 2, 0, 86400, 60);
            AddPerinEnabledRow(layout, 3);
            AddSettingRow(layout, "Auto Perin interval (seconds)", autoPerinInterval, 4, 1, 86400, 60);
            AddClickRow(layout, 5, 5);

            AddSectionLabel(layout, "TELEPORT & BUFF COORDINATES", 6);
            AddClickRow(layout, 0, 7);
            AddSettingRow(layout, "Flaris Loading Screen (seconds)", flarisLoading, 8, 0, 300, 2);
            AddClickRow(layout, 1, 9);
            AddSettingRow(layout, "Post-Flaris Wait (seconds)", postFlarisWait, 10, 0, 300, 1);
            AddClickRow(layout, 2, 11);
            AddSettingRow(layout, "Farm Channel Load (seconds)", channelSelect, 12, 0, 300, 1);
            AddClickRow(layout, 3, 13);
            AddSettingRow(layout, "Wait after farm-site loads (seconds)", farmSiteLoading, 14, 0, 300, 2);
            holdD.DecimalPlaces = 1;
            holdD.Increment = 0.1m;
            AddSettingRow(layout, "Hold D duration (seconds)", holdD, 15, 0, 60, 0.5m);
            AddClickRow(layout, 4, 16);

            AddSectionLabel(layout, "RETURN TO FARM", 17);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Label wSettingLabel = new Label
            {
                Text = "Hold W duration (seconds)",
                ForeColor = Color.FromArgb(28, 48, 70),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            layout.Controls.Add(wSettingLabel, 0, 18);
            Panel wPanel = new Panel { Dock = DockStyle.Fill, Height = 42 };
            ConfigureNumber(holdW, 0, 3600, 5, 110);
            holdW.Location = new Point(0, 4);
            wPanel.Controls.Add(holdW);
            layout.Controls.Add(wPanel, 1, 18);

            AddSectionLabel(layout, "AUTOMATIC CHANNEL ROTATION", 19);
            AddChannelRotationEnabledRow(layout, 20);
            AddSettingRow(layout, "Starting channel (1, 2, or 3)", startingChannel, 21, 1, 3, 1);
            AddSettingRow(layout, "Farm loops before switching channel", loopsPerChannel, 22, 1, 100000, 5);
            AddExtraChannelCaptureRow(layout, "CHANNEL 2 CAPTURE", 0, 23);
            AddExtraChannelCaptureRow(layout, "CHANNEL 3 CAPTURE", 1, 24);
        }

        private void AddChannelRotationEnabledRow(TableLayoutPanel layout, int row)
        {
            Label label = new Label
            {
                Text = "Automatic channel rotation",
                ForeColor = Color.FromArgb(28, 48, 70),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Panel panel = new Panel { Dock = DockStyle.Fill, Height = 42 };
            channelRotationEnabled.Text = "ENABLE CHANNEL ROTATION";
            channelRotationEnabled.AutoSize = true;
            channelRotationEnabled.ForeColor = Color.FromArgb(28, 48, 70);
            channelRotationEnabled.Location = new Point(0, 9);
            panel.Controls.Add(channelRotationEnabled);
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(panel, 1, row);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        }

        private void AddExtraChannelCaptureRow(TableLayoutPanel layout, string caption, int index, int row)
        {
            Panel panel = new Panel { Dock = DockStyle.Fill, Height = 42 };
            Label label = new Label
            {
                Text = caption + "  X / Y",
                ForeColor = Color.FromArgb(28, 48, 70),
                AutoSize = true,
                Location = new Point(0, 10)
            };
            TextBox x = MakeTextBox();
            TextBox y = MakeTextBox();
            x.Width = 75;
            y.Width = 75;
            x.Location = new Point(270, 5);
            y.Location = new Point(355, 5);
            Button capture = MakeButton("Capture");
            capture.Size = new Size(88, 29);
            capture.Location = new Point(440, 3);
            int capturedIndex = index + 6;
            capture.Click += delegate
            {
                captureClickIndex = capturedIndex;
                captureRow = -1;
                captureColumn = -1;
                status.Text = "Move pointer to " + caption + " position, then press F8";
            };
            extraChannelFields[index, 0] = x;
            extraChannelFields[index, 1] = y;
            panel.Controls.Add(label);
            panel.Controls.Add(x);
            panel.Controls.Add(y);
            panel.Controls.Add(capture);
            layout.Controls.Add(panel, 1, row);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        }

        private void AddPerinEnabledRow(TableLayoutPanel layout, int row)
        {
            Label label = new Label
            {
                Text = "Automatic Perin conversion",
                ForeColor = Color.FromArgb(28, 48, 70),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Panel panel = new Panel { Dock = DockStyle.Fill, Height = 42 };
            autoPerinEnabled.Text = "ENABLE AUTO PERIN CONVERSION";
            autoPerinEnabled.AutoSize = true;
            autoPerinEnabled.ForeColor = Color.FromArgb(28, 48, 70);
            autoPerinEnabled.Location = new Point(0, 9);
            panel.Controls.Add(autoPerinEnabled);
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(panel, 1, row);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        }

        private void AddClickRow(TableLayoutPanel layout, int index, int row)
        {
            Panel p = new Panel { Dock = DockStyle.Fill, Height = 42 };
            Label label = new Label
            {
                Text = clickNames[index] + "  X / Y",
                ForeColor = Color.FromArgb(28, 48, 70),
                AutoSize = true,
                Location = new Point(0, 10)
            };
            TextBox x = MakeTextBox();
            TextBox y = MakeTextBox();
            x.Width = 75;
            y.Width = 75;
            x.Location = new Point(270, 5);
            y.Location = new Point(355, 5);
            Button capture = MakeButton("Capture");
            capture.Size = new Size(88, 29);
            capture.Location = new Point(440, 3);
            int capturedIndex = index;
            capture.Click += delegate
            {
                captureClickIndex = capturedIndex;
                captureRow = -1;
                captureColumn = -1;
                status.Text = "Move pointer to " + clickNames[capturedIndex] + " position, then press F8";
            };
            clickFields[index, 0] = x;
            clickFields[index, 1] = y;
            p.Controls.Add(label);
            p.Controls.Add(x);
            p.Controls.Add(y);
            p.Controls.Add(capture);
            layout.Controls.Add(p, 1, row);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        }

        private void AddSectionLabel(TableLayoutPanel layout, string text, int row)
        {
            Label l = new Label
            {
                Text = text,
                ForeColor = Color.FromArgb(31, 73, 111),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            layout.Controls.Add(l, 0, row);
            layout.SetColumnSpan(l, 2);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        }

        private void AddSettingRow(TableLayoutPanel layout, string text, NumericUpDown control, int row, decimal min, decimal max, decimal value)
        {
            Label label = new Label
            {
                Text = text,
                ForeColor = Color.FromArgb(28, 48, 70),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            ConfigureNumber(control, min, max, value, 110);
            Panel p = new Panel { Dock = DockStyle.Fill, Height = 42 };
            control.Location = new Point(0, 4);
            p.Controls.Add(control);
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(p, 1, row);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        }

        private void ConfigureNumber(NumericUpDown n, decimal min, decimal max, decimal value, int width)
        {
            n.Minimum = min;
            n.Maximum = max;
            n.Value = Clamp(value, min, max);
            n.Width = width;
            n.BackColor = Color.FromArgb(248, 246, 237);
            n.ForeColor = Color.FromArgb(28, 48, 70);
        }

        private static decimal Clamp(decimal value, decimal min, decimal max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private TextBox MakeTextBox()
        {
            return new TextBox
            {
                BackColor = Color.FromArgb(248, 246, 237),
                ForeColor = Color.FromArgb(28, 48, 70),
                BorderStyle = BorderStyle.FixedSingle
            };
        }

        private Button MakeButton(string text)
        {
            Button b = new Button
            {
                Text = text,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(190, 151, 69),
                ForeColor = Color.FromArgb(32, 48, 64),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(239, 211, 143);
            return b;
        }

        private void AddInlineLabel(FlowLayoutPanel panel, string text)
        {
            Label label = new Label { Text = text, AutoSize = true, ForeColor = Color.FromArgb(28, 48, 70), Padding = new Padding(0, 7, 0, 0) };
            panel.Controls.Add(label);
        }

        private void AddGridLabel(TableLayoutPanel grid, string text, int col, int row, bool header)
        {
            Label l = new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = header ? Color.FromArgb(28, 61, 94) : Color.FromArgb(35, 54, 73),
                Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                AutoEllipsis = true
            };
            grid.Controls.Add(l, col, row);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                int id = m.WParam.ToInt32();
                if (id == HK_TOGGLE) ToggleAutomation();
                else if (id == HK_STOP) StopAutomation();
                else if (id == HK_CAPTURE) CapturePoint();
            }
            base.WndProc(ref m);
        }

        private void CapturePoint()
        {
            POINT p;
            if (!GetCursorPos(out p)) return;

            if (captureClickIndex >= 0)
            {
                if (captureClickIndex < 6)
                {
                    clickFields[captureClickIndex, 0].Text = p.X.ToString();
                    clickFields[captureClickIndex, 1].Text = p.Y.ToString();
                    status.Text = "Captured " + clickNames[captureClickIndex] + ": (" + p.X + ", " + p.Y + ")";
                }
                else
                {
                    int extraIndex = captureClickIndex - 6;
                    extraChannelFields[extraIndex, 0].Text = p.X.ToString();
                    extraChannelFields[extraIndex, 1].Text = p.Y.ToString();
                    status.Text = "Captured CHANNEL " + (extraIndex + 2) + ": (" + p.X + ", " + p.Y + ")";
                }
                captureClickIndex = -1;
                return;
            }

            if (captureRow < 0 || captureColumn < 0)
            {
                status.Text = "Choose a coordinate Capture / Set start / Set end button first.";
                return;
            }

            dragFields[captureRow, captureColumn].Text = p.X.ToString();
            dragFields[captureRow, captureColumn + 1].Text = p.Y.ToString();
            status.Text = "Captured coordinates: (" + p.X + ", " + p.Y + ")";
            captureRow = -1;
            captureColumn = -1;
        }

        private void ToggleAutomation()
        {
            if (running) StopAutomation();
            else StartAutomation();
        }

        private void StartAutomation()
        {
            if (!farmAutomationEnabled.Checked)
            {
                status.Text = "FARM AUTOMATION IS OFF";
                return;
            }
            try { ReadUiSettings(); }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Invalid settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            stopRequested = false;
            running = true;
            status.Text = "RUNNING — F6 or F7 to stop";
            worker = new Thread(RunCycles) { IsBackground = true };
            worker.Start();
        }

        private void StopAutomation()
        {
            stopRequested = true;
            lock (inputLock) { ReleaseAllInputs(); }
            running = false;
            if (!IsDisposed && IsHandleCreated)
            {
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (!IsDisposed) status.Text = "STOPPED — all held inputs released";
                    });
                }
                catch { }
            }
        }

        private void RunCycles()
        {
            int completedCycles = 0;
            int currentChannel = settings.StartingChannel;
            int loopsOnCurrentChannel = 0;
            try
            {
                while (!stopRequested && (settings.RepeatCount == 0 || completedCycles < settings.RepeatCount))
                {
                    int cycleNumber = completedCycles + 1;

                    SetStatus("CYCLE " + cycleNumber + " — FARMING");
                    if (!RunFarmForDuration(settings.FarmDurationSeconds)) break;

                    SetStatus("CYCLE " + cycleNumber + " — BREAK");
                    if (!SleepCancelableSeconds(settings.BreakDurationSeconds)) break;

                    SetStatus("CYCLE " + cycleNumber + " — TELEPORT TO FLARIS (1/2)");
                    if (!ClickAt(settings.FlarisPoint)) break;

                    SetStatus("CYCLE " + cycleNumber + " — FLARIS LOADING");
                    if (!SleepCancelableSeconds(settings.FlarisLoadingSeconds)) break;

                    SetStatus("CYCLE " + cycleNumber + " — TELEPORT TO FLARIS (2/2)");
                    if (!ClickAt(settings.FlarisSecondPoint)) break;

                    SetStatus("CYCLE " + cycleNumber + " — WAITING BEFORE FARM-SITE");
                    if (!SleepCancelableSeconds(settings.PostFlarisWaitSeconds)) break;

                    SetStatus("CYCLE " + cycleNumber + " — OPEN FARM-SITE CHANNELS");
                    if (!ClickAt(settings.FarmSitePoint)) break;
                    if (!SleepCancelableSeconds(settings.ChannelSelectSeconds)) break;

                    SetStatus("CYCLE " + cycleNumber + " — SELECT CHANNEL " + currentChannel);
                    if (!ClickAt(GetChannelPoint(currentChannel))) break;
                    if (!SleepCancelableSeconds(settings.FarmSiteLoadingSeconds)) break;

                    SetStatus("CYCLE " + cycleNumber + " — POSITIONING (D)");
                    if (!HoldKeyForMilliseconds(VK_D, (int)Math.Round(settings.HoldDSeconds * 1000m))) break;

                    SetStatus("CYCLE " + cycleNumber + " — BUFFS");
                    if (!ClickAt(settings.BuffPoint)) break;

                    SetStatus("CYCLE " + cycleNumber + " — MOVING TO FARM SPOT");
                    if (!HoldKeyForSeconds(VK_W, settings.HoldWSeconds)) break;

                    completedCycles++;
                    if (settings.ChannelRotationEnabled)
                    {
                        loopsOnCurrentChannel++;
                        if (loopsOnCurrentChannel >= Math.Max(1, settings.LoopsPerChannel))
                        {
                            currentChannel = (currentChannel % 3) + 1;
                            loopsOnCurrentChannel = 0;
                            SetStatus("CYCLE COMPLETED: " + completedCycles + " — NEXT CHANNEL: " + currentChannel);
                        }
                        else
                        {
                            SetStatus("CYCLE COMPLETED: " + completedCycles + " — CHANNEL " + currentChannel +
                                " (" + loopsOnCurrentChannel + "/" + settings.LoopsPerChannel + ")");
                        }
                    }
                    else
                    {
                        SetStatus("CYCLE COMPLETED: " + completedCycles);
                    }
                }

                if (!stopRequested && !IsDisposed)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        running = false;
                        status.Text = "COMPLETED — " + completedCycles + " full cycle(s)";
                    });
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    try { BeginInvoke((MethodInvoker)delegate { MessageBox.Show(ex.Message, "Automation error"); }); }
                    catch { }
                }
            }
            finally
            {
                lock (inputLock) { ReleaseAllInputs(); }
                if (!IsDisposed)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (running && stopRequested)
                            {
                                running = false;
                                status.Text = "STOPPED";
                            }
                        });
                    }
                    catch { }
                }
            }
        }

        private ClickPoint GetChannelPoint(int channel)
        {
            if (channel == 2) return settings.Channel2Point ?? settings.ChannelPoint;
            if (channel == 3) return settings.Channel3Point ?? settings.ChannelPoint;
            return settings.ChannelPoint;
        }

        private bool RunFarmForDuration(int seconds)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            DateTime nextPerinAt = DateTime.UtcNow.AddSeconds(Math.Max(1, settings.AutoPerinIntervalSeconds));

            while (!stopRequested && DateTime.UtcNow < end)
            {
                for (int i = 0; i < settings.Steps.Length; i++)
                {
                    if (stopRequested) return false;
                    DragStep step = settings.Steps[i];
                    PerformDrag(step, i == 0 || i == 2, i == 1 || i == 3);
                    if (stopRequested) return false;
                    if (!SleepCancelable(step.DelayAfterMs)) return false;
                }

                if (settings.AutoPerinEnabled && DateTime.UtcNow >= nextPerinAt)
                {
                    if (!ConvertPerin()) return false;
                    nextPerinAt = DateTime.UtcNow.AddSeconds(Math.Max(1, settings.AutoPerinIntervalSeconds));
                }
            }
            return !stopRequested;
        }

        private bool ConvertPerin()
        {
            if (stopRequested) return false;
            bool inventoryOpened = false;
            try
            {
                SetStatus("AUTO PERIN — OPENING INVENTORY");
                TapKey(VK_I);
                inventoryOpened = true;
                if (!SleepCancelable(500)) return false;

                SetStatus("AUTO PERIN — CLICKING CONVERSION");
                if (!ClickAt(settings.PerinPoint)) return false;
                if (!SleepCancelable(300)) return false;

                SetStatus("AUTO PERIN — CLOSING INVENTORY");
                TapKey(VK_I);
                inventoryOpened = false;
                if (!SleepCancelable(250)) return false;

                SetStatus("AUTO PERIN — COMPLETE; RESUMING FARM");
                return !stopRequested;
            }
            finally
            {
                if (inventoryOpened && !stopRequested)
                {
                    TapKey(VK_I);
                }
            }
        }

        private bool ClickAt(ClickPoint point)
        {
            if (stopRequested) return false;
            SetCursorPos(point.X, point.Y);
            if (!SleepCancelable(50)) return false;
            lock (inputLock)
            {
                if (stopRequested) return false;
                SendMouse(LEFTDOWN);
            }
            try
            {
                return SleepCancelable(60);
            }
            finally
            {
                lock (inputLock) { SendMouse(LEFTUP); }
            }
        }

        private bool HoldKeyForSeconds(ushort key, int seconds)
        {
            return HoldKeyForMilliseconds(key, seconds * 1000);
        }

        private bool HoldKeyForMilliseconds(ushort key, int milliseconds)
        {
            if (stopRequested) return false;
            lock (inputLock)
            {
                if (stopRequested) return false;
                SendKey(key, false);
            }
            try
            {
                return SleepCancelable(milliseconds);
            }
            finally
            {
                lock (inputLock) { SendKey(key, true); }
            }
        }

        private void PerformDrag(DragStep s, bool shift, bool right)
        {
            if (stopRequested) return;
            SetCursorPos(s.StartX, s.StartY);
            if (!SleepCancelable(40)) return;
            lock (inputLock)
            {
                if (stopRequested) return;
                if (shift) SendKey(VK_SHIFT, false);
                SendMouse(right ? RIGHTDOWN : LEFTDOWN);
            }

            try
            {
                int frames = Math.Max(1, Math.Min(500, s.DurationMs / 10));
                for (int n = 1; n <= frames; n++)
                {
                    if (stopRequested) break;
                    double t = (double)n / frames;
                    SetCursorPos(
                        (int)Math.Round(s.StartX + (s.EndX - s.StartX) * t),
                        (int)Math.Round(s.StartY + (s.EndY - s.StartY) * t));
                    if (!SleepCancelable(Math.Max(1, s.DurationMs / frames))) break;
                }
            }
            finally
            {
                lock (inputLock)
                {
                    SendMouse(right ? RIGHTUP : LEFTUP);
                    if (shift) SendKey(VK_SHIFT, true);
                }
            }
        }

        private static void TapKey(ushort key)
        {
            SendKey(key, false);
            Thread.Sleep(25);
            SendKey(key, true);
        }

        private bool SleepCancelableSeconds(int seconds)
        {
            long totalMs = (long)seconds * 1000L;
            long waited = 0;
            while (waited < totalMs && !stopRequested)
            {
                int part = (int)Math.Min(50, totalMs - waited);
                Thread.Sleep(part);
                waited += part;
            }
            return !stopRequested;
        }

        private bool SleepCancelable(int ms)
        {
            int waited = 0;
            while (waited < ms && !stopRequested)
            {
                int part = Math.Min(10, ms - waited);
                Thread.Sleep(part);
                waited += part;
            }
            return !stopRequested;
        }

        private void SetStatus(string message)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) status.Text = message; }); }
            catch { }
        }

        private static void SendMouse(uint flags)
        {
            INPUT i = new INPUT();
            i.type = INPUT_MOUSE;
            i.U.mi.dwFlags = flags;
            INPUT[] a = new INPUT[] { i };
            SendInput(1, a, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void SendKey(ushort key, bool up)
        {
            INPUT i = new INPUT();
            i.type = INPUT_KEYBOARD;
            i.U.ki.wVk = key;
            i.U.ki.dwFlags = up ? KEYUP : 0;
            INPUT[] a = new INPUT[] { i };
            SendInput(1, a, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void ReleaseAllInputs()
        {
            SendMouse(LEFTUP);
            SendMouse(RIGHTUP);
            SendKey(VK_SHIFT, true);
            SendKey(VK_W, true);
            SendKey(VK_D, true);
        }

        private static int ParseIntField(TextBox tb, string fieldName)
        {
            int val;
            if (!int.TryParse(tb.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
                throw new FormatException("Invalid integer for " + fieldName + ": \"" + tb.Text + "\"");
            return val;
        }

        private void ReadUiSettings()
        {
            if (settings.Steps == null || settings.Steps.Length != 4)
            {
                settings.Steps = new DragStep[4];
            }

            for (int r = 0; r < 4; r++)
            {
                if (settings.Steps[r] == null) settings.Steps[r] = new DragStep();
                DragStep s = settings.Steps[r];
                string rowLabel = actions[r];

                s.StartX = ParseIntField(dragFields[r, 0], rowLabel + " Start X");
                s.StartY = ParseIntField(dragFields[r, 1], rowLabel + " Start Y");
                s.EndX = ParseIntField(dragFields[r, 2], rowLabel + " End X");
                s.EndY = ParseIntField(dragFields[r, 3], rowLabel + " End Y");
                s.DurationMs = Math.Max(0, ParseIntField(dragFields[r, 4], rowLabel + " Drag ms"));
                s.DelayAfterMs = Math.Max(0, ParseIntField(dragFields[r, 5], rowLabel + " Pause ms"));
            }

            settings.FarmAutomationEnabled = farmAutomationEnabled.Checked;
            settings.RepeatCount = (int)repeat.Value;
            settings.FarmDurationSeconds = (int)farmDuration.Value;
            settings.BreakDurationSeconds = (int)breakDuration.Value;
            settings.FlarisLoadingSeconds = (int)flarisLoading.Value;
            settings.PostFlarisWaitSeconds = (int)postFlarisWait.Value;
            settings.ChannelSelectSeconds = (int)channelSelect.Value;
            settings.FarmSiteLoadingSeconds = (int)farmSiteLoading.Value;
            settings.HoldWSeconds = (int)holdW.Value;
            settings.HoldDSeconds = holdD.Value;
            settings.AutoPerinEnabled = autoPerinEnabled.Checked;
            settings.AutoPerinIntervalSeconds = (int)autoPerinInterval.Value;
            settings.ChannelRotationEnabled = channelRotationEnabled.Checked;
            settings.StartingChannel = (int)startingChannel.Value;
            settings.LoopsPerChannel = (int)loopsPerChannel.Value;

            settings.FlarisPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[0, 0], clickNames[0] + " X"),
                Y = ParseIntField(clickFields[0, 1], clickNames[0] + " Y")
            };
            settings.FlarisSecondPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[1, 0], clickNames[1] + " X"),
                Y = ParseIntField(clickFields[1, 1], clickNames[1] + " Y")
            };
            settings.FarmSitePoint = new ClickPoint
            {
                X = ParseIntField(clickFields[2, 0], clickNames[2] + " X"),
                Y = ParseIntField(clickFields[2, 1], clickNames[2] + " Y")
            };
            settings.ChannelPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[3, 0], clickNames[3] + " X"),
                Y = ParseIntField(clickFields[3, 1], clickNames[3] + " Y")
            };
            settings.Channel2Point = new ClickPoint
            {
                X = ParseIntField(extraChannelFields[0, 0], "CHANNEL 2 X"),
                Y = ParseIntField(extraChannelFields[0, 1], "CHANNEL 2 Y")
            };
            settings.Channel3Point = new ClickPoint
            {
                X = ParseIntField(extraChannelFields[1, 0], "CHANNEL 3 X"),
                Y = ParseIntField(extraChannelFields[1, 1], "CHANNEL 3 Y")
            };
            settings.BuffPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[4, 0], clickNames[4] + " X"),
                Y = ParseIntField(clickFields[4, 1], clickNames[4] + " Y")
            };
            settings.PerinPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[5, 0], clickNames[5] + " X"),
                Y = ParseIntField(clickFields[5, 1], clickNames[5] + " Y")
            };
        }

        private void ApplySettingsToUi()
        {
            if (settings.Steps == null || settings.Steps.Length != 4)
            {
                settings.Steps = new DragStep[]
                {
                    new DragStep(),
                    new DragStep { StartX = 650, StartY = 400, EndX = 500, EndY = 400 },
                    new DragStep(),
                    new DragStep { StartX = 500, StartY = 400, EndX = 650, EndY = 400 }
                };
            }

            for (int r = 0; r < 4; r++)
            {
                if (settings.Steps[r] == null) settings.Steps[r] = new DragStep();
                DragStep s = settings.Steps[r];
                dragFields[r, 0].Text = s.StartX.ToString();
                dragFields[r, 1].Text = s.StartY.ToString();
                dragFields[r, 2].Text = s.EndX.ToString();
                dragFields[r, 3].Text = s.EndY.ToString();
                dragFields[r, 4].Text = s.DurationMs.ToString();
                dragFields[r, 5].Text = s.DelayAfterMs.ToString();
            }

            repeat.Value = Clamp(settings.RepeatCount, repeat.Minimum, repeat.Maximum);
            farmDuration.Value = Clamp(settings.FarmDurationSeconds, farmDuration.Minimum, farmDuration.Maximum);
            breakDuration.Value = Clamp(settings.BreakDurationSeconds, breakDuration.Minimum, breakDuration.Maximum);
            flarisLoading.Value = Clamp(settings.FlarisLoadingSeconds, flarisLoading.Minimum, flarisLoading.Maximum);
            postFlarisWait.Value = Clamp(settings.PostFlarisWaitSeconds, postFlarisWait.Minimum, postFlarisWait.Maximum);
            channelSelect.Value = Clamp(settings.ChannelSelectSeconds, channelSelect.Minimum, channelSelect.Maximum);
            farmSiteLoading.Value = Clamp(settings.FarmSiteLoadingSeconds, farmSiteLoading.Minimum, farmSiteLoading.Maximum);
            holdW.Value = Clamp(settings.HoldWSeconds, holdW.Minimum, holdW.Maximum);
            holdD.Value = Clamp(settings.HoldDSeconds, holdD.Minimum, holdD.Maximum);
            autoPerinEnabled.Checked = settings.AutoPerinEnabled;
            autoPerinInterval.Value = Clamp(settings.AutoPerinIntervalSeconds, autoPerinInterval.Minimum, autoPerinInterval.Maximum);
            channelRotationEnabled.Checked = settings.ChannelRotationEnabled;
            startingChannel.Value = Clamp(settings.StartingChannel, startingChannel.Minimum, startingChannel.Maximum);
            loopsPerChannel.Value = Clamp(settings.LoopsPerChannel, loopsPerChannel.Minimum, loopsPerChannel.Maximum);

            ClickPoint fallbackFlaris = settings.FlarisPoint ?? new ClickPoint { X = 500, Y = 400 };
            ClickPoint[] points = new ClickPoint[]
            {
                fallbackFlaris,
                settings.FlarisSecondPoint ?? new ClickPoint { X = fallbackFlaris.X, Y = fallbackFlaris.Y },
                settings.FarmSitePoint ?? new ClickPoint { X = 600, Y = 400 },
                settings.ChannelPoint ?? new ClickPoint { X = 650, Y = 450 },
                settings.BuffPoint ?? new ClickPoint { X = 700, Y = 400 },
                settings.PerinPoint ?? new ClickPoint { X = 800, Y = 500 }
            };

            for (int i = 0; i < 6; i++)
            {
                clickFields[i, 0].Text = points[i].X.ToString();
                clickFields[i, 1].Text = points[i].Y.ToString();
            }

            ClickPoint channel2 = settings.Channel2Point ?? new ClickPoint { X = points[3].X, Y = points[3].Y };
            ClickPoint channel3 = settings.Channel3Point ?? new ClickPoint { X = points[3].X, Y = points[3].Y };
            extraChannelFields[0, 0].Text = channel2.X.ToString();
            extraChannelFields[0, 1].Text = channel2.Y.ToString();
            extraChannelFields[1, 0].Text = channel3.X.ToString();
            extraChannelFields[1, 1].Text = channel3.Y.ToString();

            farmAutomationEnabled.Checked = settings.FarmAutomationEnabled;
            farmAutomationEnabled.Text = farmAutomationEnabled.Checked ? "FARM AUTOMATION ON" : "FARM AUTOMATION OFF — drag cycle disabled";
        }

        private void SaveSettings()
        {
            try
            {
                ReadUiSettings();
                XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = File.Create(settingsPath))
                {
                    serializer.Serialize(fs, settings);
                }
                status.Text = "SAVED — " + Path.GetFileName(settingsPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadSettings()
        {
            if (!File.Exists(settingsPath))
            {
                settings = new AppSettings();
                ApplySettingsToUi();
                return;
            }

            try
            {
                XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = File.OpenRead(settingsPath))
                {
                    AppSettings loaded = serializer.Deserialize(fs) as AppSettings;
                    settings = loaded ?? new AppSettings();
                }
                ApplySettingsToUi();
                status.Text = "LOADED — " + Path.GetFileName(settingsPath);
            }
            catch (Exception ex)
            {
                settings = new AppSettings();
                ApplySettingsToUi();
                MessageBox.Show("Could not load settings, using defaults.\n\n" + ex.Message, "Load warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}