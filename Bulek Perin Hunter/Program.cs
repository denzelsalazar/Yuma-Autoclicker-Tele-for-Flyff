using System;
using System.Drawing;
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
    public class EquipmentItem
    {
        public bool Enabled = false;
        public string ItemName = "";
        public string ActionbarKey = "F1";
        public int Slot = 1;
    }

    [Serializable]
    public class SiegeSettings
    {
        public bool Enabled = true;
        public string AttackHotkey = "F9";
        public string HpHotkey = "F10";
        public int KeyDelayMs = 120;
        public EquipmentItem[] HpSet = CreateItems();
        public EquipmentItem[] AttackSet = CreateItems();

        public static EquipmentItem[] CreateItems()
        {
            EquipmentItem[] items = new EquipmentItem[14];
            for (int i = 0; i < items.Length; i++)
                items[i] = new EquipmentItem { Enabled = false, ItemName = "", ActionbarKey = "F1", Slot = (i % 9) + 1 };
            return items;
        }
    }

    [Serializable]
    public class AppSettings
    {
        // RepeatCount now means complete farming cycles. 0 = infinite.
        public int RepeatCount = 0;
        public bool FarmAutomationEnabled = true;
        public SiegeSettings Siege = new SiegeSettings();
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
        public int ChannelSelectSeconds = 1;
        public int FarmSiteLoadingSeconds = 2;
        public int HoldWSeconds = 5;
        public decimal HoldDSeconds = 0.5m;

        // Automatic Perin conversion runs only when enabled. The timer starts
        // when a farming session begins and is checked after a complete 4-drag cycle.
        public bool AutoPerinEnabled = false;
        public int AutoPerinIntervalSeconds = 60;

        public ClickPoint PerinPoint = new ClickPoint { X = 800, Y = 500 };
        public ClickPoint FlarisPoint = new ClickPoint { X = 500, Y = 400 };
        public ClickPoint FarmSitePoint = new ClickPoint { X = 600, Y = 400 };
        public ClickPoint ChannelPoint = new ClickPoint { X = 650, Y = 450 };
        public ClickPoint BuffPoint = new ClickPoint { X = 700, Y = 400 };
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    MessageBox.Show(e.Exception.ToString(), "raYUMA startup/runtime error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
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
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr hMod, uint threadId);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, INPUT[] inputs, int size);

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData; public uint flags; public uint time; public IntPtr dwExtraInfo; }
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        private const int WH_MOUSE_LL = 14, WM_XBUTTONDOWN = 0x020B;
        private const uint XBUTTON1 = 1, XBUTTON2 = 2;
        [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public INPUTUNION U; }
        [StructLayout(LayoutKind.Explicit)] private struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }
        [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT
        {
            public int dx, dy;
            public uint mouseData, dwFlags, time;
            public IntPtr dwExtraInfo;
        }
        [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT
        {
            public ushort wVk, wScan;
            public uint dwFlags, time;
            public IntPtr dwExtraInfo;
        }

        private const uint INPUT_MOUSE = 0, INPUT_KEYBOARD = 1;
        private const uint LEFTDOWN = 0x0002, LEFTUP = 0x0004, RIGHTDOWN = 0x0008, RIGHTUP = 0x0010, KEYUP = 0x0002;
        private const ushort VK_SHIFT = 0x10, VK_W = 0x57, VK_D = 0x44, VK_I = 0x49;
        private const int HK_TOGGLE = 1, HK_STOP = 2, HK_CAPTURE = 3, HK_ATTACK = 4, HK_HP = 5;
        private static readonly string[] actionRows = { "Helmet", "Suit", "Gauntlets", "Boots", "Ring 1", "Ring 2", "Earring 1", "Earring 2", "Necklace", "Pet", "Weapon", "Shield", "Custom Skill 1", "Custom Skill 2" };

        private readonly object inputLock = new object();
        private readonly TextBox[,] dragFields = new TextBox[4, 6];
        private readonly TextBox[,] clickFields = new TextBox[5, 2];
        private readonly string[] headers = { "Start X", "Start Y", "End X", "End Y", "Drag ms", "Pause ms" };
        private readonly string[] actions = { "SHIFT + LEFT DRAG", "RIGHT DRAG LEFT", "SHIFT + LEFT DRAG", "RIGHT DRAG RIGHT" };
        private readonly string[] clickNames = { "FLARIS TELEPORT", "FARM-SITE TELEPORT", "CHANNEL SELECTION", "BUFFS", "PERIN CONVERSION CLICK" };

        private readonly Label status = new Label();
        private readonly NumericUpDown repeat = new NumericUpDown();
        private readonly NumericUpDown farmDuration = new NumericUpDown();
        private readonly NumericUpDown breakDuration = new NumericUpDown();
        private readonly NumericUpDown flarisLoading = new NumericUpDown();
        private readonly NumericUpDown channelSelect = new NumericUpDown();
        private readonly NumericUpDown farmSiteLoading = new NumericUpDown();
        private readonly NumericUpDown holdW = new NumericUpDown();
        private readonly NumericUpDown holdD = new NumericUpDown();
        private readonly NumericUpDown autoPerinInterval = new NumericUpDown();
        private readonly CheckBox autoPerinEnabled = new CheckBox();
        private readonly CheckBox farmAutomationEnabled = new CheckBox();
        private readonly CheckBox siegeEnabled = new CheckBox();
        private readonly TextBox attackHotkey = new TextBox();
        private readonly TextBox hpHotkey = new TextBox();
        private readonly NumericUpDown siegeDelay = new NumericUpDown();
        private readonly CheckBox[,] equipmentEnabled = new CheckBox[2, 14];
                private readonly ComboBox[,] equipmentBars = new ComboBox[2, 14];
        private readonly ComboBox[,] equipmentSlots = new ComboBox[2, 14];
        private volatile bool siegeMacroStopRequested = true;
        private volatile bool siegeMacroRunning = false;
        private Thread siegeWorker;
        private IntPtr mouseHook = IntPtr.Zero;
        private LowLevelMouseProc mouseHookCallback;
        private volatile int mouseAttackButton = 0; // 1 = Mouse4, 2 = Mouse5
        private volatile int mouseHpButton = 0;

        private readonly string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "raYUMA-settings.xml");
        private AppSettings settings = new AppSettings();
        private volatile bool stopRequested = true;
        private volatile bool running = false;
        private Thread worker;

        private int captureRow = -1;
        private int captureColumn = -1;
        private int captureClickIndex = -1;

        public MainForm()
        {
            Text = "raYUMA v2.1 — Farm Edition";
            Width = 1160;
            Height = 820;
            MinimumSize = new Size(1060, 740);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(218, 229, 239);
            ForeColor = Color.FromArgb(28, 48, 70);
            Font = new Font("Segoe UI", 9F);
            BuildUi();
            LoadSettings();
            Shown += OnShown;
            FormClosing += OnFormClosing;
        }

        private void OnShown(object sender, EventArgs e)
        {
            bool a = RegisterHotKey(Handle, HK_TOGGLE, 0, (uint)Keys.F6);
            bool b = RegisterHotKey(Handle, HK_STOP, 0, (uint)Keys.F7);
            bool c = RegisterHotKey(Handle, HK_CAPTURE, 0, (uint)Keys.F8);
            if (!a || !b || !c) status.Text = "READY — a farming hotkey is unavailable";
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            EmergencyStopAll();
            UnregisterHotKey(Handle, HK_ATTACK);
            UnregisterHotKey(Handle, HK_HP);
            UnregisterHotKey(Handle, HK_TOGGLE);
            UnregisterHotKey(Handle, HK_STOP);
            UnregisterHotKey(Handle, HK_CAPTURE);
            if (mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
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
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            Controls.Add(root);

            Panel banner = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(24, 57, 91)
            };
            Label title = new Label
            {
                Text = "raYUMA",
                Font = new Font("Segoe UI", 29F, FontStyle.Bold),
                ForeColor = Color.FromArgb(246, 218, 145),
                AutoSize = true,
                Location = new Point(18, 5)
            };
            Label subtitle = new Label
            {
                Text = "BILLPOSTER EDITION  |  FARM AUTOMATION",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(218, 232, 246),
                AutoSize = true,
                Location = new Point(23, 65)
            };
            banner.Controls.Add(title);
            banner.Controls.Add(subtitle);
            root.Controls.Add(banner, 0, 0);

            TabControl tabs = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
            TabPage farmTab = new TabPage("FARM LOOP") { BackColor = Color.FromArgb(218, 229, 239), ForeColor = Color.FromArgb(28, 48, 70) };
            TabPage cycleTab = new TabPage("CYCLE SETTINGS") { BackColor = Color.FromArgb(218, 229, 239), ForeColor = Color.FromArgb(28, 48, 70) };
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
            stopButton.Click += delegate { EmergencyStopAll(); };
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
                Text = "F6 Farm Start/Stop     F7 Emergency Stop     F8 Capture",
                Location = new Point(420, 43)
            };
            footer.Controls.Add(keys);
            root.Controls.Add(footer, 0, 2);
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
            farmAutomationEnabled.Text = "FARM AUTOMATION ON (turn OFF before Siege)";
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
                RowCount = 17,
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
            AddClickRow(layout, 4, 5);

            AddSectionLabel(layout, "TELEPORT & BUFF COORDINATES", 6);
            AddClickRow(layout, 0, 7);
            AddSettingRow(layout, "Wait after Flaris teleport (seconds)", flarisLoading, 8, 0, 300, 2);
            AddClickRow(layout, 1, 9);
            AddSettingRow(layout, "Wait for channel tab to open (seconds)", channelSelect, 10, 0, 300, 1);
            AddClickRow(layout, 2, 11);
            AddSettingRow(layout, "Wait after farm-site loads (seconds)", farmSiteLoading, 12, 0, 300, 2);
            holdD.DecimalPlaces = 1;
            holdD.Increment = 0.1m;
            AddSettingRow(layout, "Hold D duration (seconds)", holdD, 13, 0, 60, 0.5m);
            AddClickRow(layout, 3, 14);

            AddSectionLabel(layout, "RETURN TO FARM", 15);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Label wSettingLabel = new Label
            {
                Text = "Hold W duration (seconds)",
                ForeColor = Color.FromArgb(28, 48, 70),
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            layout.Controls.Add(wSettingLabel, 0, 16);
            Panel wPanel = new Panel { Dock = DockStyle.Fill, Height = 42 };
            ConfigureNumber(holdW, 0, 3600, 5, 110);
            holdW.Location = new Point(0, 4);
            wPanel.Controls.Add(holdW);
            layout.Controls.Add(wPanel, 1, 16);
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

        private Control BuildEquipmentGrid(int profile)
        {
            TableLayoutPanel grid = new TableLayoutPanel
            { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = actionRows.Length + 1, CellBorderStyle = TableLayoutPanelCellBorderStyle.Single, BackColor = Color.FromArgb(190, 209, 225), Padding = new Padding(2) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            AddGridLabel(grid, "ON", 0, 0, true);
            AddGridLabel(grid, "ACTION", 1, 0, true);
            AddGridLabel(grid, "BAR", 2, 0, true);
            AddGridLabel(grid, "SLOT", 3, 0, true);
            for (int i = 0; i < actionRows.Length; i++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / actionRows.Length));
                CheckBox enabled = new CheckBox { Dock = DockStyle.Fill, CheckAlign = ContentAlignment.MiddleCenter, Margin = new Padding(2) };
                equipmentEnabled[profile, i] = enabled;
                grid.Controls.Add(enabled, 0, i + 1);
                Label label = new Label { Text = actionRows[i], Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(28, 48, 70), Font = new Font("Segoe UI", 8F, FontStyle.Bold), AutoEllipsis = true };
                grid.Controls.Add(label, 1, i + 1);
                ComboBox bar = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 8F) };
                for (int k = 1; k <= 12; k++) bar.Items.Add("F" + k);
                bar.SelectedIndex = 0; equipmentBars[profile, i] = bar; grid.Controls.Add(bar, 2, i + 1);
                ComboBox slot = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 8F) };
                for (int k = 1; k <= 9; k++) slot.Items.Add(k.ToString());
                slot.SelectedIndex = i % 9; equipmentSlots[profile, i] = slot; grid.Controls.Add(slot, 3, i + 1);
            }
            return grid;
        }

        private Label MakeSmallLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Color.FromArgb(28, 48, 70), Padding = new Padding(0, 8, 0, 0) };
        }

        private void ConfigureHotkeyBox(TextBox box, string value)
        {
            box.Width = 58; box.ReadOnly = true; box.TextAlign = HorizontalAlignment.Center; box.Text = value;
            box.BackColor = Color.FromArgb(248, 246, 237); box.ForeColor = Color.FromArgb(28, 48, 70);
            box.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; return; }
                if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu || e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin) return;
                box.Text = e.KeyCode.ToString(); e.SuppressKeyPress = true;
            };
            box.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.XButton1) { box.Text = "Mouse4"; box.SelectAll(); }
                else if (e.Button == MouseButtons.XButton2) { box.Text = "Mouse5"; box.SelectAll(); }
            };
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
            x.Width = 75; y.Width = 75;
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
            p.Controls.Add(label); p.Controls.Add(x); p.Controls.Add(y); p.Controls.Add(capture);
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
            Label label = new Label { Text = text, ForeColor = Color.FromArgb(28, 48, 70), AutoSize = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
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
                else if (id == HK_STOP) EmergencyStopAll();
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
                clickFields[captureClickIndex, 0].Text = p.X.ToString();
                clickFields[captureClickIndex, 1].Text = p.Y.ToString();
                status.Text = "Captured " + clickNames[captureClickIndex] + ": (" + p.X + ", " + p.Y + ")";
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
                try { BeginInvoke((MethodInvoker)delegate
                {
                    if (!IsDisposed) status.Text = "STOPPED — all held inputs released";
                }); } catch { }
            }
        }

        private void EmergencyStopAll()
        {
            siegeMacroStopRequested = true;
            StopAutomation();
            lock (inputLock) { ReleaseAllInputs(); }
            SetStatus("EMERGENCY STOP — farming stopped; inputs released");
        }

        private bool IsMouseHotkey(string key)
        {
            return String.Equals(key, "Mouse4", StringComparison.OrdinalIgnoreCase) || String.Equals(key, "Mouse5", StringComparison.OrdinalIgnoreCase);
        }

        private bool RegisterSiegeHotkeys()
        {
            UnregisterHotKey(Handle, HK_ATTACK);
            UnregisterHotKey(Handle, HK_HP);
            string attackText = attackHotkey.Text.Trim();
            string hpText = hpHotkey.Text.Trim();
            bool attackMouse = IsMouseHotkey(attackText);
            bool hpMouse = IsMouseHotkey(hpText);
            mouseAttackButton = String.Equals(attackText, "Mouse4", StringComparison.OrdinalIgnoreCase) ? 1 : (String.Equals(attackText, "Mouse5", StringComparison.OrdinalIgnoreCase) ? 2 : 0);
            mouseHpButton = String.Equals(hpText, "Mouse4", StringComparison.OrdinalIgnoreCase) ? 1 : (String.Equals(hpText, "Mouse5", StringComparison.OrdinalIgnoreCase) ? 2 : 0);
            if (String.IsNullOrEmpty(attackText) || String.IsNullOrEmpty(hpText) || String.Equals(attackText, hpText, StringComparison.OrdinalIgnoreCase)) return false;
            Keys attackKey = Keys.None, hpKey = Keys.None;
            if (!attackMouse && !Enum.TryParse<Keys>(attackText, true, out attackKey)) return false;
            if (!hpMouse && !Enum.TryParse<Keys>(hpText, true, out hpKey)) return false;
            if ((!attackMouse && (attackKey == Keys.F6 || attackKey == Keys.F7 || attackKey == Keys.F8)) || (!hpMouse && (hpKey == Keys.F6 || hpKey == Keys.F7 || hpKey == Keys.F8))) return false;
            bool a = attackMouse || RegisterHotKey(Handle, HK_ATTACK, 0, (uint)attackKey);
            bool b = hpMouse || RegisterHotKey(Handle, HK_HP, 0, (uint)hpKey);
            if (!a || !b)
            {
                UnregisterHotKey(Handle, HK_ATTACK); UnregisterHotKey(Handle, HK_HP);
                return false;
            }
            if (mouseHook == IntPtr.Zero)
            {
                mouseHookCallback = MouseHookProc;
                mouseHook = SetWindowsHookEx(WH_MOUSE_LL, mouseHookCallback, IntPtr.Zero, 0);
                if (mouseHook == IntPtr.Zero)
                {
                    UnregisterHotKey(Handle, HK_ATTACK); UnregisterHotKey(Handle, HK_HP);
                    return false;
                }
            }
            return true;
        }

        private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam.ToInt32() == WM_XBUTTONDOWN)
            {
                MSLLHOOKSTRUCT data = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                uint button = (data.mouseData >> 16) & 0xFFFF;
                int pressed = button == XBUTTON1 ? 1 : (button == XBUTTON2 ? 2 : 0);
                if (pressed > 0 && !IsDisposed && IsHandleCreated)
                {
                    if (pressed == mouseAttackButton)
                    { try { BeginInvoke((MethodInvoker)delegate { StartSiegeMacro(true); }); } catch { } return new IntPtr(1); }
                    if (pressed == mouseHpButton)
                    { try { BeginInvoke((MethodInvoker)delegate { StartSiegeMacro(false); }); } catch { } return new IntPtr(1); }
                }
            }
            return CallNextHookEx(mouseHook, nCode, wParam, lParam);
        }

        private void StartSiegeMacro(bool attack)
        {
            if (running) { SetStatus("STOP FARM AUTOMATION BEFORE USING SIEGE MACROS"); return; }
            if (!siegeEnabled.Checked) { SetStatus("SIEGE MACROS ARE OFF"); return; }
            if (siegeMacroRunning) { SetStatus("SIEGE MACRO ALREADY RUNNING — use Emergency Stop if needed"); return; }
            try { ReadSiegeSettings(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Invalid Siege settings", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            EquipmentItem[] items = attack ? settings.Siege.AttackSet : settings.Siege.HpSet;
            int count = 0;
            for (int i = 0; i < items.Length; i++) if (items[i] != null && items[i].Enabled) count++;
            if (count == 0) { SetStatus("NO EQUIPMENT ROWS ENABLED FOR " + (attack ? "ATTACK" : "HP") + " SET"); return; }
            siegeMacroStopRequested = false;
            siegeMacroRunning = true;
            siegeWorker = new Thread(new ThreadStart(() => RunSiegeMacro(items, attack))) { IsBackground = true };
            siegeWorker.Start();
        }

        private void RunSiegeMacro(EquipmentItem[] items, bool attack)
        {
            string profile = attack ? "ATTACK" : "HP";
            try
            {
                SetStatus("SIEGE — SWITCHING TO " + profile + " SET");
                string activeBar = "";
                for (int i = 0; i < items.Length && !siegeMacroStopRequested; i++)
                {
                    EquipmentItem item = items[i];
                    if (item == null || !item.Enabled) continue;
                    if (item.ActionbarKey != activeBar)
                    {
                        Keys barKey;
                        if (!Enum.TryParse<Keys>(item.ActionbarKey, true, out barKey)) throw new InvalidOperationException("Invalid actionbar key for " + actionRows[i]);
                        TapKey((ushort)barKey);
                        activeBar = item.ActionbarKey;
                        if (!SleepSiegeCancelable(settings.Siege.KeyDelayMs)) break;
                    }
                    TapKey((ushort)(0x30 + item.Slot));
                    if (!SleepSiegeCancelable(settings.Siege.KeyDelayMs)) break;
                }
                if (!siegeMacroStopRequested) SetStatus("SIEGE — " + profile + " SET MACRO COMPLETE");
            }
            catch (Exception ex) { SetStatus("SIEGE MACRO ERROR: " + ex.Message); }
            finally { siegeMacroRunning = false; }
        }

        private static void TapKey(ushort key)
        {
            SendKey(key, false);
            Thread.Sleep(25);
            SendKey(key, true);
        }

        private bool SleepSiegeCancelable(int milliseconds)
        {
            int waited = 0;
            while (waited < milliseconds && !siegeMacroStopRequested)
            {
                int part = Math.Min(10, milliseconds - waited); Thread.Sleep(part); waited += part;
            }
            return !siegeMacroStopRequested;
        }

        private void RunCycles()
        {
            int completedCycles = 0;
            try
            {
                while (!stopRequested && (settings.RepeatCount == 0 || completedCycles < settings.RepeatCount))
                {
                    SetStatus("CYCLE " + (completedCycles + 1) + " — FARMING");
                    if (!RunFarmForDuration(settings.FarmDurationSeconds)) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — BREAK");
                    if (!SleepCancelableSeconds(settings.BreakDurationSeconds)) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — TELEPORT TO FLARIS (1/2)");
                    if (!ClickAt(settings.FlarisPoint)) break;
                    if (!SleepCancelableSeconds(settings.FlarisLoadingSeconds)) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — TELEPORT TO FLARIS (2/2)");
                    if (!ClickAt(settings.FlarisPoint)) break;
                    if (!SleepCancelableSeconds(settings.FlarisLoadingSeconds)) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — OPEN FARM-SITE CHANNELS");
                    if (!ClickAt(settings.FarmSitePoint)) break;
                    if (!SleepCancelableSeconds(settings.ChannelSelectSeconds)) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — SELECT CHANNEL");
                    if (!ClickAt(settings.ChannelPoint)) break;
                    if (!SleepCancelableSeconds(settings.FarmSiteLoadingSeconds)) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — POSITIONING (D)");
                    if (!HoldKeyForMilliseconds(VK_D, (int)Math.Round(settings.HoldDSeconds * 1000m))) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — BUFFS");
                    if (!ClickAt(settings.BuffPoint)) break;

                    SetStatus("CYCLE " + (completedCycles + 1) + " — MOVING TO FARM SPOT");
                    if (!HoldKeyForSeconds(VK_W, settings.HoldWSeconds)) break;

                    completedCycles++;
                    SetStatus("CYCLE COMPLETED: " + completedCycles);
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
                    try { BeginInvoke((MethodInvoker)delegate
                    {
                        if (running && stopRequested)
                        {
                            running = false;
                            status.Text = "STOPPED";
                        }
                    }); } catch { }
                }
            }
        }

        private bool RunFarmForDuration(int seconds)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            DateTime nextPerinAt = DateTime.UtcNow.AddSeconds(Math.Max(1, settings.AutoPerinIntervalSeconds));

            while (!stopRequested && DateTime.UtcNow < end)
            {
                // Complete all four configured drag actions before checking the timer.
                // This prevents the inventory sequence from interrupting a drag.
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
                // If F7 is pressed during conversion, make a best effort to close the inventory.
                if (inventoryOpened) TapKey(VK_I);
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
            settings.ChannelSelectSeconds = (int)channelSelect.Value;
            settings.FarmSiteLoadingSeconds = (int)farmSiteLoading.Value;
            settings.HoldWSeconds = (int)holdW.Value;
            settings.HoldDSeconds = holdD.Value;
            settings.AutoPerinEnabled = autoPerinEnabled.Checked;
            settings.AutoPerinIntervalSeconds = (int)autoPerinInterval.Value;

            settings.PerinPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[4, 0], clickNames[4] + " X"),
                Y = ParseIntField(clickFields[4, 1], clickNames[4] + " Y")
            };
            settings.FlarisPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[0, 0], clickNames[0] + " X"),
                Y = ParseIntField(clickFields[0, 1], clickNames[0] + " Y")
            };
            settings.FarmSitePoint = new ClickPoint
            {
                X = ParseIntField(clickFields[1, 0], clickNames[1] + " X"),
                Y = ParseIntField(clickFields[1, 1], clickNames[1] + " Y")
            };
            settings.ChannelPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[2, 0], clickNames[2] + " X"),
                Y = ParseIntField(clickFields[2, 1], clickNames[2] + " Y")
            };
            settings.BuffPoint = new ClickPoint
            {
                X = ParseIntField(clickFields[3, 0], clickNames[3] + " X"),
                Y = ParseIntField(clickFields[3, 1], clickNames[3] + " Y")
            };
        }

        private void ReadSiegeSettings()
        {
            if (settings.Siege == null) settings.Siege = new SiegeSettings();
            settings.Siege.Enabled = siegeEnabled.Checked;
            settings.Siege.AttackHotkey = attackHotkey.Text.Trim();
            settings.Siege.HpHotkey = hpHotkey.Text.Trim();
            settings.Siege.KeyDelayMs = (int)siegeDelay.Value;
            settings.Siege.HpSet = ReadEquipmentProfile(0);
            settings.Siege.AttackSet = ReadEquipmentProfile(1);
        }

        private EquipmentItem[] ReadEquipmentProfile(int profile)
        {
            EquipmentItem[] items = new EquipmentItem[actionRows.Length];
            for (int i = 0; i < items.Length; i++)
            {
                int slot;
                if (!int.TryParse(Convert.ToString(equipmentSlots[profile, i].SelectedItem), out slot)) slot = i % 9 + 1;
                items[i] = new EquipmentItem
                {
                    Enabled = equipmentEnabled[profile, i].Checked,
                    ActionbarKey = Convert.ToString(equipmentBars[profile, i].SelectedItem) ?? "F1",
                    Slot = slot
                };
            }
            return items;
        }

        private void ApplySiegeSettingsToUi()
        {
            if (settings.Siege == null) settings.Siege = new SiegeSettings();
            siegeEnabled.Checked = settings.Siege.Enabled;
            attackHotkey.Text = String.IsNullOrEmpty(settings.Siege.AttackHotkey) ? "F9" : settings.Siege.AttackHotkey;
            hpHotkey.Text = String.IsNullOrEmpty(settings.Siege.HpHotkey) ? "F10" : settings.Siege.HpHotkey;
            siegeDelay.Value = Clamp(settings.Siege.KeyDelayMs, siegeDelay.Minimum, siegeDelay.Maximum);
            EquipmentItem[][] profiles = new EquipmentItem[][] { settings.Siege.HpSet, settings.Siege.AttackSet };
            for (int profile = 0; profile < 2; profile++)
            {
                if (profiles[profile] == null || profiles[profile].Length != actionRows.Length) profiles[profile] = SiegeSettings.CreateItems();
                for (int i = 0; i < actionRows.Length; i++)
                {
                    EquipmentItem item = profiles[profile][i] ?? new EquipmentItem();
                    equipmentEnabled[profile, i].Checked = item.Enabled;
                    int barIndex = 0;
                    for (int k = 0; k < equipmentBars[profile, i].Items.Count; k++) if (String.Equals(Convert.ToString(equipmentBars[profile, i].Items[k]), item.ActionbarKey, StringComparison.OrdinalIgnoreCase)) barIndex = k;
                    equipmentBars[profile, i].SelectedIndex = barIndex;
                    equipmentSlots[profile, i].SelectedIndex = Math.Max(0, Math.Min(8, item.Slot - 1));
                }
            }
            settings.Siege.HpSet = profiles[0];
            settings.Siege.AttackSet = profiles[1];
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
            channelSelect.Value = Clamp(settings.ChannelSelectSeconds, channelSelect.Minimum, channelSelect.Maximum);
            farmSiteLoading.Value = Clamp(settings.FarmSiteLoadingSeconds, farmSiteLoading.Minimum, farmSiteLoading.Maximum);
            holdW.Value = Clamp(settings.HoldWSeconds, holdW.Minimum, holdW.Maximum);
            holdD.Value = Clamp(settings.HoldDSeconds, holdD.Minimum, holdD.Maximum);
            autoPerinEnabled.Checked = settings.AutoPerinEnabled;
            autoPerinInterval.Value = Clamp(settings.AutoPerinIntervalSeconds, autoPerinInterval.Minimum, autoPerinInterval.Maximum);

            ClickPoint[] points = new ClickPoint[]
            {
                settings.FlarisPoint ?? new ClickPoint { X = 500, Y = 400 },
                settings.FarmSitePoint ?? new ClickPoint { X = 600, Y = 400 },
                settings.ChannelPoint ?? new ClickPoint { X = 650, Y = 450 },
                settings.BuffPoint ?? new ClickPoint { X = 700, Y = 400 },
                settings.PerinPoint ?? new ClickPoint { X = 800, Y = 500 }
            };

            for (int i = 0; i < 5; i++)
            {
                clickFields[i, 0].Text = points[i].X.ToString();
                clickFields[i, 1].Text = points[i].Y.ToString();
            }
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