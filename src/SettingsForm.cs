using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace WinPanel
{
    public class SettingsForm : Form, IMessageFilter
    {
        private Settings settings;
        private string settingsPath;

        private NumericUpDown numWidth;
        private NumericUpDown numHeight;
        private NumericUpDown numX;
        private NumericUpDown numY;
        private CheckBox chkMinimizeToTray;
        private ComboBox cmbFolders;
        private NumericUpDown numFolderPopupCols;
        private ComboBox cmbOpenContaining;
        private ComboBox cmbShowTab;
        private TextBox txtHotkey;        // click-and-press hotkey capture field
        private string hotkeyValue;       // canonical "Ctrl+Alt+F5" / "None"
        private bool hotkeyTextLock;
        private Label lblLive;
        private Rectangle liveRect;

        private NumericUpDown numGridTransparency;
        private NumericUpDown numAuraTransparency;
        private NumericUpDown numActiveTabHighlight;
        private NumericUpDown numGridCols;
        private NumericUpDown numGridRows;
        private NumericUpDown numGridExtraRows;
        private NumericUpDown numDefaultItemSize;
        private CheckBox chkEditMode;
        private CheckBox chkMiniExplorer;
        // Tile label display options (see Settings.Label*).
        private CheckBox chkTwoRows;
        private CheckBox chkTrimShortcut;
        private CheckBox chkTrimExt;
        private CheckBox chkCtrlNames;
        private ComboBox cmbLabelAlign;
        private CheckBox chkShowHelp;
        private CheckBox chkSavedPos;

        private NumericUpDown numIconScale;
        private NumericUpDown numFuzzy, numSearchBoxFont, numSearchResultsFont;
        private Button btnSearchBoxFontColor, btnSearchResultsFontColor;
        private ComboBox cmbSearchBoxFont, cmbSearchResultsFont;
        private NumericUpDown numSearchPastLimit, numSearchRegularLimit;
        private CheckBox chkSearchMeta, chkSearchPaths, chkSearchDesc, chkSearchStart;
        private ComboBox cmbTileOpen, cmbSearchOpen;
        private NumericUpDown numFolderExit;
    private ComboBox cmbFolderOpen;
    private TextBox txtFolderOpenProgram;
    private TextBox txtFolderOpenArgs;
    private Button btnPickFm;
    private Label lblFolderOpenExe, lblFolderOpenArgs, lblFolderOpenStatus;
    private System.Windows.Forms.Timer folderOpenStatusTimer;
    private bool loadingFolderOpen;
    private static readonly string[] FolderOpenPresetKeys = new string[] { "explorer", "totalcmd", "custom" };
    private ComboBox cmbFolderConsole;
    private TextBox txtFolderConsoleExe;
    private TextBox txtFolderConsoleArgs;
    private Button btnPickConsole;
    private Label lblFolderConsoleExe, lblFolderConsoleArgs, lblFolderConsoleStatus;
    private System.Windows.Forms.Timer folderConsoleStatusTimer;
    private bool loadingFolderConsole;
    private static readonly string[] FolderConsolePresetKeys = new string[] { "mini", "cmd", "powershell", "wt", "totalcmd", "custom" };
    private CheckBox chkWinClick;
    private CheckBox chkMoveToDesktop;

    // A bold section subtitle: the settings are split into blocks. Returns the
    // y for the first row of the section. UseMnemonic=false keeps the "&" of
    // e.g. "Panel & hotkeys" visible instead of hiding it as a shortcut prefix.
    private int AddSection(string en, string ru, int y)
    {
        var lbl = new Label { Text = Loc.S(en, ru), Left = 20, Top = y, Width = 480, ForeColor = textColor, Font = new Font(this.Font, FontStyle.Bold), UseMnemonic = false };
        scrollPanel.Controls.Add(lbl);
        sectionLabels.Add(lbl);
        return y + 26;
    }
        private ComboBox cmbLang, cmbSearchPair;
        private CheckBox chkAutoStart, chkAutoStartMin, chkTrayAlways, chkKeepTab;

        private NumericUpDown numFontItemsSize;
        private Button btnFontItemsColor;
        private ComboBox cmbFontItems;

        private NumericUpDown numFontTabsSize;
        private Button btnFontTabsColor;
        private ComboBox cmbFontTabs;

        private NumericUpDown numFontUiSize;
        private Button btnFontUiColor;
        private ComboBox cmbFontUi;

        private NumericUpDown numFontGroupsSize;
        private Button btnFontGroupsColor;
        private ComboBox cmbFontGroups;
        private ComboBox cmbFontGroupsStyle;
        private ComboBox cmbFontGroupsAlign;
        private Button btnGroupBgColor;
        private string pickedGroupBgColor = "";
        private NumericUpDown numGroupBgTransparency;
        private NumericUpDown numGroupBorderWidth;
        private NumericUpDown numGroupCornerRadius;
        private CheckBox chkGroupCoverTiles;

        private Button btnSave;
        private Button btnCancel;
        private Button btnBackup;
        private Button btnRestore;

        // New in v2: skin picker, scheduled backup + Start Menu sync, search
        // history, Win-key capture. Flags tell MainForm to run things "now".
        private ComboBox cmbSkin;
        private NumericUpDown numBackupDays;
        private NumericUpDown numSyncHours;
        private CheckBox chkSaveHistory;
        private CheckBox chkWinKey;
        // Updates section (v0.5): check is live, install is a stub.
        private CheckBox chkUpdateCheck;
        private NumericUpDown numUpdateDays;
        private CheckBox chkAutoInstall;
        public bool RunBackupNow { get; private set; }
        public bool RunSyncNow { get; private set; }
        // "Sync user Start": copies the user's pinned Start tiles into the
        // "User Start" tab (rebuilding it).
        public bool RunSyncUserStartNow { get; private set; }
        // Maintenance: re-check tile paths, drop the icon cache, re-extract icons.
        public bool RebuildIconsNow { get; private set; }
        // "Do it now" flags for the update section: a manual GitHub check and a
        // replay of the first-start welcome window.
        public bool RunCheckNow { get; private set; }
        public bool RunWelcomeAgain { get; private set; }

        private Color bgColor;
        private Color panelColor;
        private Color hoverColor;
        private Color textColor;

        private Panel scrollPanel;
        private Panel bottomBar;
        private ToolTip tips = new ToolTip();
        private System.Collections.Generic.Dictionary<Control, string> tipMap = new System.Collections.Generic.Dictionary<Control, string>();
        private System.Collections.Generic.HashSet<Control> sectionLabels = new System.Collections.Generic.HashSet<Control>();
        private Button btnCopyAll;
        private System.Windows.Forms.Timer copyFeedbackTimer;
        private bool wheelFilterInstalled;

        // Set when the user picked a backup zip in "Restore archive"; MainForm
        // unpacks it right after the dialog closes and reloads everything.
        public string RestoreZipPath { get; private set; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        // AutoScroll pulls a newly focused control into view: clicking a
        // checkbox near the fold used to yank the whole content, the mouse-up
        // landed elsewhere and the tick was lost. This panel keeps the current
        // scroll position on focus changes; the scrollbar and wheel still work.
        private class NoJumpPanel : Panel
        {
            public NoJumpPanel() { DoubleBuffered = true; }
            protected override Point ScrollToControl(Control activeControl)
            {
                return DisplayRectangle.Location;
            }
        }

        // Note: WS_EX_COMPOSITED is intentionally NOT set on SettingsForm.
        // With ~100 child controls inside an AutoScroll Panel, WS_EX_COMPOSITED
        // conflicts with ScrollWindowEx and causes unnatural smeared/ghosted
        // text rendering and ClearType artifacts during scrolling. Native GDI
        // scrolling keeps text crisp and responsive.

        // Intercept mouse wheel over ComboBox / NumericUpDown / TrackBar inside
        // scrollPanel so scrolling the settings page never accidentally changes
        // a setting. Open ComboBox dropdowns keep normal wheel scrolling.
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A) return false; // WM_MOUSEWHEEL
            if (!this.Visible || !this.Enabled || this.IsDisposed || scrollPanel == null || scrollPanel.IsDisposed) return false;
            Control target = Control.FromHandle(m.HWnd);
            if (target == null) return false;

            bool insideScroll = false;
            bool insidePicker = false;
            Control cur = target;
            while (cur != null)
            {
                if (ReferenceEquals(cur, scrollPanel))
                {
                    insideScroll = true;
                    break;
                }
                var cb = cur as ComboBox;
                if (cb != null)
                {
                    if (cb.DroppedDown) return false;
                    insidePicker = true;
                }
                else if (cur is UpDownBase || cur is TrackBar)
                {
                    insidePicker = true;
                }
                cur = cur.Parent;
            }
            if (!insideScroll || !insidePicker) return false;

            int delta = unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF));
            int step = SystemInformation.MouseWheelScrollLines > 0 ? SystemInformation.MouseWheelScrollLines * 18 : 54;
            int move = (int)Math.Round(delta / 120.0 * step);
            int curY = -scrollPanel.AutoScrollPosition.Y;
            int maxY = Math.Max(0, scrollPanel.VerticalScroll.Maximum - scrollPanel.VerticalScroll.LargeChange + 1);
            int nextY = Math.Max(0, Math.Min(maxY, curY - move));
            if (nextY != curY)
            {
                scrollPanel.AutoScrollPosition = new Point(-scrollPanel.AutoScrollPosition.X, nextY);
            }
            return true;
        }

        public SettingsForm(Settings settings, string settingsPath, Rectangle liveWindowRect,
            System.Collections.Generic.List<string> tabNames)
        {
            this.SuspendLayout();
            this.settings = settings;
            this.settingsPath = settingsPath;
            this.liveRect = liveWindowRect;

            // Follow the active skin when one is on, otherwise the classic
            // light/dark theme (see UiPalette): the dialog used to be classic
            // gray even with a decorative skin active.
            bgColor = UiPalette.Bg;
            panelColor = UiPalette.Panel;
            hoverColor = UiPalette.Hover;
            textColor = UiPalette.Text;

            this.Text = "Settings";
            this.Width = 588;
            // The content is ~1000px tall; on small monitors the window is capped
            // at 2/3 of the screen height and everything below the fold stays
            // reachable through the scrollbar of the content panel.
            this.Height = Math.Min(1058, (Screen.PrimaryScreen.WorkingArea.Height * 2) / 3);
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;

            this.ForeColor = textColor;
            this.BackColor = bgColor; // labels/checkboxes inherit it: no white-on-white text
            this.Font = new Font("Segoe UI", 9f);
            this.DoubleBuffered = true;

            tips.AutoPopDelay = 20000;
            tips.InitialDelay = 350;
            tips.ReshowDelay = 120;
            tips.ShowAlways = true;

            Application.AddMessageFilter(this);
            wheelFilterInstalled = true;
            this.FormClosed += (s, e) =>
            {
                if (wheelFilterInstalled)
                {
                    wheelFilterInstalled = false;
                    try { Application.RemoveMessageFilter(this); } catch { }
                }
                try { if (copyFeedbackTimer != null) { copyFeedbackTimer.Stop(); copyFeedbackTimer.Dispose(); copyFeedbackTimer = null; } } catch { }
                try { if (tips != null) { tips.Dispose(); } } catch { }
            };

            GdiRegion.ApplyRoundRect(this, 15, 15);

            // All settings rows live in a scrollable panel; Save/Cancel sit on a
            // fixed bottom bar, so they are reachable at any window height.
            scrollPanel = new NoJumpPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = bgColor };
            scrollPanel.SuspendLayout();
            bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = panelColor };
            var titleBar = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = panelColor };
            var titleLbl = new Label { Text = "Settings", ForeColor = textColor, AutoSize = true, Location = new Point(10, 7) };
            titleBar.Controls.Add(titleLbl);
            // App version in the top-right corner (next to the close button).
            var verLbl = new Label
            {
                Text = "v" + AppInfo.AppVersion,
                ForeColor = UiPalette.Dim,
                AutoSize = true
            };
            titleBar.Controls.Add(verLbl);
            titleBar.Resize += (s, e) => { verLbl.Location = new Point(titleBar.Width - verLbl.Width - 40, 8); };
            verLbl.Location = new Point(400, 8);
            var closeBtn = new Button { Text = "X", Width = 30, Height = 30, Dock = DockStyle.Right, FlatStyle = FlatStyle.Flat, ForeColor = textColor, BackColor = panelColor };
            closeBtn.FlatAppearance.BorderSize = 0;
            closeBtn.Click += (s, e) => this.Close();
            titleBar.Controls.Add(closeBtn);
            titleBar.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, 0x2, 0);
                }
            };
            // Docking lays out children from the LAST one backwards: titleBar is
            // added last so its Top strip does not consume the whole client area.
            this.Controls.Add(scrollPanel);
            this.Controls.Add(bottomBar);
            this.Controls.Add(titleBar);

            // Borderless form: a 6px strip along the very bottom acts as a resize
            // grip — dragging it resizes the window height via the native loop.
            var resizeGrip = new Panel { Dock = DockStyle.Bottom, Height = 6, BackColor = panelColor, Cursor = Cursors.SizeNS };
            resizeGrip.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, 0x0F, 0); // WM_NCLBUTTONDOWN, HTBOTTOM
                }
            };
            Tip(resizeGrip, "Drag to resize the window vertically", "Потяните, чтобы менять высоту окна");
            bottomBar.Controls.Add(resizeGrip);
            this.MinimumSize = new Size(588, 320);

            int y = 42;

            y = AddSection("Window", "Окно", y);

            // Startup size on one row, fields labelled x/y: [900] x [800] y
            var lblSize = new Label { Text = Loc.S("Startup Size:", "Размер при запуске:"), Left = 20, Top = y, Width = 130 };
            numWidth = new NumericUpDown { Left = 155, Top = y - 2, Width = 70, Maximum = 4000, Minimum = 200, Value = settings.StartupWidth, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblMul = new Label { Text = "x", Left = 228, Top = y, Width = 16 };
            numHeight = new NumericUpDown { Left = 246, Top = y - 2, Width = 70, Maximum = 4000, Minimum = 200, Value = settings.StartupHeight, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblSizeY = new Label { Text = "y", Left = 319, Top = y, Width = 16 };
            Tip(numWidth, "Window width at startup", "Ширина окна при запуске");
            Tip(numHeight, "Window height at startup", "Высота окна при запуске");
            y += 30;

            // Window position on one row: [X] x [Y]
            var lblPos = new Label { Text = Loc.S("Window Position:", "Положение окна:"), Left = 20, Top = y, Width = 130 };
            numX = new NumericUpDown { Left = 155, Top = y - 2, Width = 70, Maximum = 4000, Minimum = -4000, Value = settings.WindowX, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblMul2 = new Label { Text = "x", Left = 228, Top = y, Width = 16 };
            numY = new NumericUpDown { Left = 246, Top = y - 2, Width = 70, Maximum = 4000, Minimum = -4000, Value = settings.WindowY, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblPosY = new Label { Text = "y", Left = 319, Top = y, Width = 16 };
            Tip(numX, "Window position: distance from the left screen edge", "Положение окна: отступ от левого края экрана");
            Tip(numY, "Window position: distance from the top screen edge", "Положение окна: отступ от верхнего края экрана");
            y += 30;

            chkSavedPos = new CheckBox { Text = Loc.S("Always open at the position from settings", "Всегда открывать в положении из настроек"), Left = 20, Top = y, Width = 540, Checked = settings.AlwaysOpenAtSavedPos, ForeColor = textColor };
            Tip(chkSavedPos,
                "Every open/restore puts the window exactly at the X/Y above; while ticked, dragging the window is temporary (untick, drag and tick again to re-anchor)",
                "Каждое открытие/разворот ставит окно точно в позицию X/Y выше; пока включено, перетаскивание временное (снимите галочку, перетащите и включите снова, чтобы закрепить новую позицию)");
            scrollPanel.Controls.Add(chkSavedPos);
            y += 28;

            // The tab every panel show lands on ("always open on tab ...");
            // empty selection = the last used tab, the classic behavior.
            var lblShowTab = new Label { Text = Loc.S("Open tab on show:", "Вкладка при показе:"), Left = 20, Top = y, Width = 130 };
            cmbShowTab = new ComboBox { Left = 155, Top = y - 2, Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = panelColor, ForeColor = textColor, FlatStyle = FlatStyle.Flat };
            cmbShowTab.Items.Add(Loc.S("Last used", "Последняя использованная"));
            if (tabNames != null)
                foreach (var tn in tabNames) cmbShowTab.Items.Add(tn ?? "");
            int preselect = 0;
            if (!string.IsNullOrEmpty(settings.ShowTabName))
            {
                int at = cmbShowTab.Items.IndexOf(settings.ShowTabName);
                if (at >= 0) preselect = at;
            }
            cmbShowTab.SelectedIndex = preselect;
            Tip(cmbShowTab,
                "The tab the panel opens on: hotkey, start-button click, un-minimize, first start. \"Last used\" keeps the previous behavior.",
                "Вкладка, на которой открывается панель: хоткей, клик по кнопке Пуск, разворот из свёрнутого, первый старт. «Последняя использованная» — прежнее поведение.");
            y += 30;

            chkShowHelp = new CheckBox { Text = Loc.S("Show the Help button in the panel", "Показывать кнопку «Справка» на панели"), Left = 20, Top = y, Width = 540, Checked = settings.ShowHelpButton, ForeColor = textColor };
            Tip(chkShowHelp,
                "The leftmost \"?\" button in the top-right row opens a short help message box; untick to remove the button",
                "Крайняя левая кнопка «?» в правом верхнем ряду открывает краткую справку; снимите галочку, чтобы убрать кнопку");
            scrollPanel.Controls.Add(chkShowHelp);
            y += 28;

            var lblTrans = new Label { Text = Loc.S("Grid Transp. (0-255):", "Прозрачность сетки (0-255):"), Left = 20, Top = y, Width = 130 };
            numGridTransparency = new NumericUpDown { Left = 155, Top = y - 2, Width = 120, Maximum = 255, Minimum = 0, Value = settings.GridTransparency, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numGridTransparency, "Grid line opacity: 0 = invisible, 255 = solid", "Насыщенность линий сетки: 0 = невидима, 255 = сплошные");
            y += 30;

            var lblAuraTr = new Label { Text = Loc.S("Aura Transp. (%):", "Прозрачность ауры (%):"), Left = 20, Top = y, Width = 130 };
            numAuraTransparency = new NumericUpDown { Left = 155, Top = y - 2, Width = 120, Maximum = 100, Minimum = 0, Value = Math.Max(0, Math.Min(100, settings.AuraTransparency)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numAuraTransparency,
                "Aura transparency of all tiles (0 = solid color, 100 = almost invisible). A single tile can set its own in the aura color dialog.",
                "Прозрачность ауры всех плиток (0 = сплошной цвет, 100 = почти невидима). Свою прозрачность для одной плитки можно задать в диалоге цвета ауры.");
            y += 30;

            var lblTabHi = new Label { Text = Loc.S("Active tab highlight (%):", "Выделение активной вкладки (%):"), Left = 20, Top = y, Width = 190 };
            numActiveTabHighlight = new NumericUpDown { Left = 215, Top = y - 2, Width = 100, Maximum = 100, Minimum = 0, Value = Math.Max(0, Math.Min(100, settings.ActiveTabHighlight)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numActiveTabHighlight,
                "Extra highlight intensity for the active tab (0 = default, 100 = vivid accent)",
                "Насыщенность выделения активной вкладки (0 = по умолчанию, 100 = яркий акцент)");
            y += 30;

            // Columns and rows share one row, each field labelled.
            var lblGrid = new Label { Text = Loc.S("Grid:", "Сетка:"), Left = 20, Top = y, Width = 130 };
            numGridCols = new NumericUpDown { Left = 155, Top = y - 2, Width = 60, Maximum = 100, Minimum = 1, Value = settings.GridColumns, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblColsCap = new Label { Text = Loc.S("columns x", "столбцов ×"), Left = 220, Top = y, Width = 85 };
            numGridRows = new NumericUpDown { Left = 307, Top = y - 2, Width = 60, Maximum = 100, Minimum = 1, Value = settings.GridRows, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblRowsCap = new Label { Text = Loc.S("rows", "строк"), Left = 372, Top = y, Width = 60 };
            Tip(numGridCols, "Grid cells horizontally", "Клеток сетки по горизонтали");
            Tip(numGridRows, "Grid cells vertically", "Клеток сетки по вертикали");
            y += 30;

            // Extra tile rows below the visible grid, reached by scrolling down.
            var lblExtraRows = new Label { Text = Loc.S("Extra rows below:", "Рядов ниже сетки:"), Left = 20, Top = y, Width = 130 };
            numGridExtraRows = new NumericUpDown { Left = 155, Top = y - 2, Width = 60, Maximum = 500, Minimum = 0, Value = Math.Max(0, Math.Min(500, settings.GridExtraRows)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numGridExtraRows, "Extra tile rows under the visible grid, same cell size; scroll down to reach them (0 = off)",
                "Дополнительные ряды плиток под видимой сеткой, того же размера; добраться до них можно прокруткой вниз (0 = выкл)");
            y += 30;

            var lblDefSize = new Label { Text = "Def. Item Size:", Left = 20, Top = y, Width = 120 };
            numDefaultItemSize = new NumericUpDown { Left = 150, Top = y - 2, Width = 120, Maximum = 6, Minimum = 1, Value = settings.DefaultItemSize, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numDefaultItemSize, "Size of newly added tiles (1x1 ... 6x6)", "Размер новых плиток (1x1 ... 6x6)");
            y += 30;

            // Icon scale, percent (100 = default)
            var lblIconScale = new Label { Text = "Icon Scale (%):", Left = 20, Top = y, Width = 120 };
            numIconScale = new NumericUpDown { Left = 150, Top = y - 2, Width = 120, Maximum = 400, Minimum = 25, Value = Math.Max(25, Math.Min(400, settings.IconScale)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numIconScale, "Icon size inside a tile, percent of the designed size", "Размер значка внутри плитки, процентов от стандартного");
            y += 30;

            // ---- Tile labels: two rows + alignment, display-only trimming ----
            y = AddSection("Tile labels", "Подписи плиток", y);
            chkTwoRows = new CheckBox { Text = Loc.S("Tile label: two rows", "Подпись плитки: две строки"), Left = 20, Top = y, Width = 260, Checked = settings.LabelTwoRows, ForeColor = textColor };
            Tip(chkTwoRows, "Tall tiles wrap the label onto two rows (the icon shrinks a bit); untick for one row",
                "Высокие плитки переносят подпись на две строки (значок чуть уменьшается); снимите галочку для одной строки");
            var lblAlign2 = new Label { Text = Loc.S("2 rows align:", "Выравнивание 2 строк:"), Left = 290, Top = y, Width = 130 };
            cmbLabelAlign = new ComboBox { Left = 425, Top = y - 2, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbLabelAlign.Items.AddRange(new object[] { Loc.S("Left", "Слева"), Loc.S("Center", "По центру"), Loc.S("Right", "Справа") });
            cmbLabelAlign.SelectedIndex = Math.Max(0, Math.Min(2, settings.LabelAlign2Rows));
            Tip(cmbLabelAlign, "Horizontal alignment of the two-row label", "Выравнивание двухстрочной подписи по горизонтали");
            scrollPanel.Controls.Add(chkTwoRows);
            scrollPanel.Controls.Add(lblAlign2);
            scrollPanel.Controls.Add(cmbLabelAlign);
            y += 30;

            chkTrimShortcut = new CheckBox { Text = Loc.S("Hide shortcut suffix ( - Shortcut)", "Скрывать суффикс ярлыка ( — ярлык)"), Left = 20, Top = y, Width = 540, Checked = settings.LabelTrimShortcut, ForeColor = textColor };
            Tip(chkTrimShortcut, "Display only: dash variants and several languages; the stored name and search are untouched, untick to bring it back",
                "Только отображение: варианты тире и несколько языков; сохранённое имя и поиск не трогаются, снятие галочки возвращает суффикс");
            scrollPanel.Controls.Add(chkTrimShortcut);
            y += 28;

            chkTrimExt = new CheckBox { Text = Loc.S("Hide file extension (.mp4)", "Скрывать расширение файла (.mp4)"), Left = 20, Top = y, Width = 540, Checked = settings.LabelTrimExtension, ForeColor = textColor };
            Tip(chkTrimExt, "Display only: hides the real extension of the item's path on the label; untick to bring it back",
                "Только отображение: скрывает на подписи реальное расширение пути элемента; снятие галочки возвращает расширение");
            scrollPanel.Controls.Add(chkTrimExt);
            y += 28;

            chkCtrlNames = new CheckBox { Text = Loc.S("Hold Ctrl — show full names on tiles", "Зажать Ctrl — полные названия на плитках"), Left = 20, Top = y, Width = 540, Checked = settings.LabelCtrlFullNames, ForeColor = textColor };
            Tip(chkCtrlNames, "While Ctrl is held the tiles show their full untruncated names (smaller font); tooltips also show the full name and full paths",
                "Пока Ctrl зажат, плитки показывают полные названия (шрифт уменьшается); в подсказках тоже полное название и полные пути");
            scrollPanel.Controls.Add(chkCtrlNames);
            y += 30;

            y = AddSection("Folders", "Папки", y);
            // 1) Virtual folder groups on the Tilettes panel (not disk folders).
            var lblFolders = new Label { Text = Loc.S("Folder groups:", "Группы-папки:"), Left = 20, Top = y, Width = 145, AutoEllipsis = true };
            cmbFolders = new ComboBox { Left = 170, Top = y - 2, Width = 175, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbFolders.Items.Add(Loc.S("Same window"));
            cmbFolders.Items.Add(Loc.S("Popup window"));
            cmbFolders.SelectedIndex = settings.OpenFoldersInPopup ? 1 : 0;
            numFolderExit = new NumericUpDown { Left = 352, Top = y - 2, Width = 54, Maximum = 600, Minimum = 0, Value = Math.Max(0, Math.Min(600, settings.FolderAutoExitSeconds)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblExit = new Label { Text = Loc.S("sec idle", "сек простоя"), Left = 412, Top = y, Width = 120 };
            Tip(cmbFolders, "Where virtual folder groups on the Tilettes panel open their contents", "Где открывать содержимое папок-групп на панели Плиточек");
            Tip(numFolderExit, "Return from a folder after this many seconds without activity (0 = off)", "Выходить из папки после стольких секунд без активности (0 = выкл)");
            y += 30;

            var lblPopupCols = new Label { Text = Loc.S("Popup width (cols):", "Ширина вспл. окна (столб.):"), Left = 20, Top = y, Width = 145, AutoEllipsis = true };
            numFolderPopupCols = new NumericUpDown
            {
                Left = 170,
                Top = y - 2,
                Width = 60,
                Minimum = 1,
                Maximum = 12,
                Value = Math.Max(1, Math.Min(12, settings.FolderPopupColumns > 0 ? settings.FolderPopupColumns : 4)),
                BackColor = panelColor,
                ForeColor = textColor,
                BorderStyle = BorderStyle.FixedSingle
            };
            Tip(numFolderPopupCols,
                "Maximum number of tile columns in a folder popup window (global setting, default 4)",
                "Максимальное число столбцов во всплывающем окне папки (глобально, по умолчанию 4)");
            Action syncPopupColsEnabled = () =>
            {
                bool isPopup = cmbFolders.SelectedIndex == 1;
                numFolderPopupCols.Enabled = isPopup;
                lblPopupCols.ForeColor = isPopup ? textColor : UiPalette.Dim;
            };
            cmbFolders.SelectedIndexChanged += (s, e) => syncPopupColsEnabled();
            syncPopupColsEnabled();
            scrollPanel.Controls.Add(lblPopupCols);
            scrollPanel.Controls.Add(numFolderPopupCols);
            y += 30;

            var lblOpenContaining = new Label { Text = Loc.S("Open containing:", "Содержащая папка:"), Left = 20, Top = y, Width = 145, AutoEllipsis = true };
            cmbOpenContaining = new ComboBox { Left = 170, Top = y - 2, Width = 290, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbOpenContaining.Items.Add(Loc.S("Tile file (in ico folder)", "Файл плитки (в папке ico)"));
            cmbOpenContaining.Items.Add(Loc.S("Source shortcut (skip ico folder)", "Исходный ярлык (минуя ico)"));
            cmbOpenContaining.Items.Add(Loc.S("Final target file (end of chain)", "Целевой файл (конец цепочки)"));
            cmbOpenContaining.SelectedIndex = Math.Max(0, Math.Min(2, settings.OpenContainingFolderMode));
            Tip(cmbOpenContaining,
                "Which file to reveal for \"Open containing folder\": the panel's copy in ico\\, the next shortcut/file after ico\\ (default), or the final target at the end of the .lnk chain.",
                "Какой файл показывать по «Открыть содержащую папку»: копию в ico\\, следующий ярлык/файл после ico\\ (по умолчанию) или конечный целевой файл в конце цепочки .lnk.");
            scrollPanel.Controls.Add(lblOpenContaining);
            scrollPanel.Controls.Add(cmbOpenContaining);
            y += 30;

            // 2) File manager for opening disk folders on left-click / "Open containing folder".
            var lblOpenWith = new Label { Text = Loc.S("Folder manager:", "Файлы (ЛКМ):"), Left = 20, Top = y, Width = 145, AutoEllipsis = true };
            cmbFolderOpen = new ComboBox { Left = 170, Top = y - 2, Width = 215, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbFolderOpen.Items.Add(Loc.S("Windows Explorer (default)", "Проводник Windows"));
            cmbFolderOpen.Items.Add("Total Commander");
            cmbFolderOpen.Items.Add(Loc.S("Custom program...", "Своя программа..."));
            Tip(cmbFolderOpen,
                "Program that opens disk folder tiles on normal click and \"Open containing folder\".",
                "Программа, открывающая папки диска по обычному клику и «Открыть содержащую папку».");
            scrollPanel.Controls.Add(lblOpenWith);
            scrollPanel.Controls.Add(cmbFolderOpen);
            y += 28;

            lblFolderOpenExe = new Label { Text = Loc.S("Executable:", "Путь к .exe:"), Left = 20, Top = y, Width = 145, ForeColor = UiPalette.Dim, AutoEllipsis = true };
            txtFolderOpenProgram = new TextBox { Left = 170, Top = y - 2, Width = 360, BorderStyle = BorderStyle.FixedSingle, BackColor = panelColor, ForeColor = textColor };
            btnPickFm = new Button { Text = "...", Left = 536, Top = y - 3, Width = 32, Height = txtFolderOpenProgram.Height + 2, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor, Cursor = Cursors.Hand };
            btnPickFm.FlatAppearance.BorderSize = 0;
            btnPickFm.Click += (s, e) => PickFolderOpenExecutable();
            Tip(txtFolderOpenProgram,
                "Total Commander etc.: path to the .exe that opens disk folders. Use \"...\" to browse.",
                "Total Commander и т.п.: путь к .exe для открытия папок. Нажмите «...», чтобы выбрать файл.");
            scrollPanel.Controls.Add(lblFolderOpenExe);
            scrollPanel.Controls.Add(txtFolderOpenProgram);
            scrollPanel.Controls.Add(btnPickFm);
            y += 28;

            lblFolderOpenArgs = new Label { Text = Loc.S("Folder args:", "Аргументы папки:"), Left = 20, Top = y, Width = 145, ForeColor = UiPalette.Dim, AutoEllipsis = true };
            txtFolderOpenArgs = new TextBox { Left = 170, Top = y - 2, Width = 360, BorderStyle = BorderStyle.FixedSingle, BackColor = panelColor, ForeColor = textColor };
            Tip(txtFolderOpenArgs,
                "Arguments passed to the folder manager. %1 = folder path, e.g. /O \"%1\" for Total Commander.",
                "Аргументы запуска. %1 — путь к папке, например /O \"%1\" для Total Commander.");
            scrollPanel.Controls.Add(lblFolderOpenArgs);
            scrollPanel.Controls.Add(txtFolderOpenArgs);
            y += 24;

            lblFolderOpenStatus = new Label { Left = 170, Top = y, Width = 398, Height = 18, AutoEllipsis = true, ForeColor = UiPalette.Dim };
            scrollPanel.Controls.Add(lblFolderOpenStatus);
            y += 26;

            loadingFolderOpen = true;
            try
            {
                string fmExe = "", fmArgs = "";
                string savedFm = settings.FolderOpenProgram ?? "";
                if (!string.IsNullOrWhiteSpace(savedFm))
                    MainForm.SplitCommandTemplate(savedFm, out fmExe, out fmArgs);
                string fmPreset = (settings.FolderOpenPreset ?? "").Trim().ToLowerInvariant();
                if (Array.IndexOf(FolderOpenPresetKeys, fmPreset) < 0)
                    fmPreset = string.IsNullOrWhiteSpace(savedFm) ? "explorer" : MainForm.DetectFolderOpenPreset(fmExe);
                int fmIdx = Array.IndexOf(FolderOpenPresetKeys, fmPreset);
                if (fmIdx < 0) fmIdx = 0;
                cmbFolderOpen.SelectedIndex = fmIdx;
                if (fmPreset != "explorer")
                {
                    if (string.IsNullOrWhiteSpace(fmExe) && fmPreset == "totalcmd")
                    {
                        string tcFound = MainForm.ResolveTotalCommanderExecutable();
                        txtFolderOpenProgram.Text = !string.IsNullOrEmpty(tcFound) ? tcFound : @"C:\totalcmd\TOTALCMD64.EXE";
                        txtFolderOpenArgs.Text = MainForm.DefaultFolderOpenArgs("totalcmd");
                    }
                    else
                    {
                        txtFolderOpenProgram.Text = fmExe ?? "";
                        txtFolderOpenArgs.Text = fmArgs ?? "";
                    }
                }
            }
            finally { loadingFolderOpen = false; }

            folderOpenStatusTimer = new System.Windows.Forms.Timer { Interval = 250 };
            folderOpenStatusTimer.Tick += (s, e) =>
            {
                folderOpenStatusTimer.Stop();
                UpdateFolderOpenStatus();
            };
            this.FormClosed += (s, e) =>
            {
                try { if (folderOpenStatusTimer != null) { folderOpenStatusTimer.Stop(); folderOpenStatusTimer.Dispose(); folderOpenStatusTimer = null; } } catch { }
            };

            cmbFolderOpen.SelectedIndexChanged += (s, e) =>
            {
                if (loadingFolderOpen) return;
                if (folderOpenStatusTimer != null) folderOpenStatusTimer.Stop();
                string key = GetFolderOpenPresetKey();
                if (key == "explorer")
                {
                    txtFolderOpenProgram.Text = "";
                    txtFolderOpenArgs.Text = "";
                }
                else if (key == "totalcmd")
                {
                    string tcFound = MainForm.ResolveTotalCommanderExecutable();
                    txtFolderOpenProgram.Text = !string.IsNullOrEmpty(tcFound) ? tcFound : @"C:\totalcmd\TOTALCMD64.EXE";
                    txtFolderOpenArgs.Text = MainForm.DefaultFolderOpenArgs("totalcmd");
                }
                UpdateFolderOpenUiState();
            };
            txtFolderOpenProgram.TextChanged += (s, e) =>
            {
                if (loadingFolderOpen || folderOpenStatusTimer == null) return;
                folderOpenStatusTimer.Stop();
                folderOpenStatusTimer.Start();
            };
            UpdateFolderOpenUiState();

            // 3) Ctrl + click (left or right) on a folder tile (and "New window" in Mini Explorer):
            // Mini Explorer or a chosen console preset with customizable path and %1 args.
            var lblFolderConsole = new Label { Text = Loc.S("Ctrl+click console:", "Консоль (Ctrl+клик):"), Left = 20, Top = y, Width = 145, AutoEllipsis = true };
            cmbFolderConsole = new ComboBox { Left = 170, Top = y - 2, Width = 215, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbFolderConsole.Items.Add("Mini Explorer");
            cmbFolderConsole.Items.Add("CMD");
            cmbFolderConsole.Items.Add("PowerShell");
            cmbFolderConsole.Items.Add("Windows Terminal");
            cmbFolderConsole.Items.Add("Total Commander");
            cmbFolderConsole.Items.Add(Loc.S("Custom console...", "Своя консоль..."));
            Tip(cmbFolderConsole,
                "Opens on Ctrl+click (left or right) on a folder tile and on \"New window\" in Mini Explorer. External consoles always launch as a standard (non-admin) user.",
                "Открывается по Ctrl+клику (ЛКМ или ПКМ) по плитке папки и по кнопке «Новое окно» в Mini Explorer. Внешние консоли всегда запускаются от обычного пользователя (без прав админа).");
            scrollPanel.Controls.Add(lblFolderConsole);
            scrollPanel.Controls.Add(cmbFolderConsole);
            y += 28;

            lblFolderConsoleExe = new Label { Text = Loc.S("Executable:", "Путь к .exe:"), Left = 20, Top = y, Width = 145, ForeColor = UiPalette.Dim, AutoEllipsis = true };
            txtFolderConsoleExe = new TextBox { Left = 170, Top = y - 2, Width = 360, BorderStyle = BorderStyle.FixedSingle, BackColor = panelColor, ForeColor = textColor };
            btnPickConsole = new Button { Text = "...", Left = 536, Top = y - 3, Width = 32, Height = txtFolderConsoleExe.Height + 2, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor, Cursor = Cursors.Hand };
            btnPickConsole.FlatAppearance.BorderSize = 0;
            btnPickConsole.Click += (s, e) => PickConsoleExecutable();
            Tip(txtFolderConsoleExe,
                "Console executable name (found via PATH) or full path. Use \"...\" for a custom or portable installation.",
                "Имя .exe (ищется в PATH) или полный путь к консоли. Нажмите «...», чтобы указать нестандартный или портативный путь.");
            scrollPanel.Controls.Add(lblFolderConsoleExe);
            scrollPanel.Controls.Add(txtFolderConsoleExe);
            scrollPanel.Controls.Add(btnPickConsole);
            y += 28;

            lblFolderConsoleArgs = new Label { Text = Loc.S("Folder args:", "Аргументы папки:"), Left = 20, Top = y, Width = 145, ForeColor = UiPalette.Dim, AutoEllipsis = true };
            txtFolderConsoleArgs = new TextBox { Left = 170, Top = y - 2, Width = 360, BorderStyle = BorderStyle.FixedSingle, BackColor = panelColor, ForeColor = textColor };
            Tip(txtFolderConsoleArgs,
                "Arguments passed to the console. %1 = folder path, e.g. /K cd /d \"%1\" (CMD), -NoExit -Command \"Set-Location -LiteralPath '%1'\" (PowerShell), -d \"%1\" (Windows Terminal).",
                "Аргументы запуска консоли. %1 — путь к папке, например: /K cd /d \"%1\" (CMD), -NoExit -Command \"Set-Location -LiteralPath '%1'\" (PowerShell), -d \"%1\" (Windows Terminal).");
            scrollPanel.Controls.Add(lblFolderConsoleArgs);
            scrollPanel.Controls.Add(txtFolderConsoleArgs);
            y += 24;

            lblFolderConsoleStatus = new Label { Left = 170, Top = y, Width = 398, Height = 18, AutoEllipsis = true, ForeColor = UiPalette.Dim };
            scrollPanel.Controls.Add(lblFolderConsoleStatus);
            y += 24;

            // Load current FolderConsole / preset without triggering preset reset.
            loadingFolderConsole = true;
            try
            {
                string initExe = "", initArgs = "";
                string savedCmd = settings.FolderConsole ?? "";
                if (!string.IsNullOrWhiteSpace(savedCmd))
                    MainForm.SplitCommandTemplate(savedCmd, out initExe, out initArgs);
                string initPreset = (settings.FolderConsolePreset ?? "").Trim().ToLowerInvariant();
                if (Array.IndexOf(FolderConsolePresetKeys, initPreset) < 0)
                    initPreset = string.IsNullOrWhiteSpace(savedCmd) ? "mini" : MainForm.DetectFolderConsolePreset(initExe);
                int initIdx = Array.IndexOf(FolderConsolePresetKeys, initPreset);
                if (initIdx < 0) initIdx = 0;
                cmbFolderConsole.SelectedIndex = initIdx;
                if (initPreset != "mini")
                {
                    if (string.IsNullOrWhiteSpace(initExe) && (initPreset == "cmd" || initPreset == "powershell" || initPreset == "wt" || initPreset == "totalcmd"))
                    {
                        if (initPreset == "totalcmd")
                        {
                            string tcFound = MainForm.ResolveTotalCommanderExecutable();
                            txtFolderConsoleExe.Text = !string.IsNullOrEmpty(tcFound) ? tcFound : @"C:\totalcmd\TOTALCMD64.EXE";
                        }
                        else
                        {
                            txtFolderConsoleExe.Text = MainForm.DefaultFolderConsoleExe(initPreset);
                        }
                        txtFolderConsoleArgs.Text = MainForm.DefaultFolderConsoleArgs(initPreset);
                    }
                    else
                    {
                        txtFolderConsoleExe.Text = initExe ?? "";
                        txtFolderConsoleArgs.Text = initArgs ?? "";
                    }
                }
            }
            finally { loadingFolderConsole = false; }

            folderConsoleStatusTimer = new System.Windows.Forms.Timer { Interval = 250 };
            folderConsoleStatusTimer.Tick += (s, e) =>
            {
                folderConsoleStatusTimer.Stop();
                UpdateFolderConsoleStatus();
            };
            this.FormClosed += (s, e) =>
            {
                try { if (folderConsoleStatusTimer != null) { folderConsoleStatusTimer.Stop(); folderConsoleStatusTimer.Dispose(); folderConsoleStatusTimer = null; } } catch { }
            };

            cmbFolderConsole.SelectedIndexChanged += (s, e) =>
            {
                if (loadingFolderConsole) return;
                if (folderConsoleStatusTimer != null) folderConsoleStatusTimer.Stop();
                string key = GetFolderConsolePresetKey();
                if (key == "mini")
                {
                    txtFolderConsoleExe.Text = "";
                    txtFolderConsoleArgs.Text = "";
                }
                else if (key == "totalcmd")
                {
                    string tcFound = MainForm.ResolveTotalCommanderExecutable();
                    txtFolderConsoleExe.Text = !string.IsNullOrEmpty(tcFound) ? tcFound : @"C:\totalcmd\TOTALCMD64.EXE";
                    txtFolderConsoleArgs.Text = MainForm.DefaultFolderConsoleArgs("totalcmd");
                }
                else if (key == "cmd" || key == "powershell" || key == "wt")
                {
                    // Keep the portable command name (e.g. wt.exe survives Store updates);
                    // the status line below displays the resolved full path.
                    txtFolderConsoleExe.Text = MainForm.DefaultFolderConsoleExe(key);
                    txtFolderConsoleArgs.Text = MainForm.DefaultFolderConsoleArgs(key);
                }
                UpdateFolderConsoleUiState();
            };
            txtFolderConsoleExe.TextChanged += (s, e) =>
            {
                if (loadingFolderConsole || folderConsoleStatusTimer == null) return;
                folderConsoleStatusTimer.Stop();
                folderConsoleStatusTimer.Start();
            };
            UpdateFolderConsoleUiState();

            y = AddSection("Panel & hotkeys", "Панель и клавиши", y);
            chkEditMode = new CheckBox { Text = Loc.S("Allow adding icons", "Разрешать добавлять значки"), Left = 20, Top = y, Width = 280, Checked = settings.EditMode, ForeColor = textColor };
            Tip(chkEditMode, "New tiles can be added by dropping files onto the panel", "Новые плитки можно добавлять перетаскиванием файлов на панель");
            y += 30;

            // Tile open mode (settings): single click (classic) or double click.
            var lblTileOpen = new Label { Text = Loc.S("Open tiles:", "Открытие плиток:"), Left = 20, Top = y, Width = 130 };
            cmbTileOpen = new ComboBox { Left = 150, Top = y - 2, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbTileOpen.Items.Add(Loc.S("Single click", "Одиночный клик"));
            cmbTileOpen.Items.Add(Loc.S("Double click", "Двойной клик"));
            cmbTileOpen.SelectedIndex = settings.TilesOpenByDoubleClick ? 1 : 0;
            Tip(cmbTileOpen, "How tiles open: a single click launches right away, a double click needs two clicks",
                "Как открывать плитки: одиночный клик запускает сразу, двойной — по двум кликам");
            scrollPanel.Controls.Add(lblTileOpen);
            scrollPanel.Controls.Add(cmbTileOpen);
            y += 30;

            var lblHotkey = new Label { Text = "Show window hotkey:", Left = 20, Top = y, Width = 130 };
            // Click-and-press capture: the user presses the combination right
            // here and it becomes the hotkey (letters, digits, F1-F24, Space,
            // with Ctrl/Alt/Shift/Win). Esc or the "x" button sets None.
            txtHotkey = new TextBox { Left = 150, Top = y - 2, Width = 148, BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle, Cursor = Cursors.Hand };
            hotkeyValue = string.IsNullOrEmpty(settings.HotkeyShow) ? "Ctrl+Q" : settings.HotkeyShow;
            hotkeyTextLock = true; txtHotkey.Text = hotkeyValue; hotkeyTextLock = false;
            txtHotkey.PreviewKeyDown += (s, e) =>
            {
                // Route Esc/Back into KeyDown instead of closing the dialog.
                if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete) e.IsInputKey = true;
            };
            txtHotkey.KeyDown += HotkeyCaptureKeyDown;
            txtHotkey.Enter += (s, e) => { MainForm.IsCapturingHotkey = true; };
            txtHotkey.Leave += (s, e) => { MainForm.IsCapturingHotkey = false; };
            this.FormClosed += (s, e) => { MainForm.IsCapturingHotkey = false; };
            txtHotkey.TextChanged += (s, e) =>
            {
                if (hotkeyTextLock) return;
                SetHotkeyValue(hotkeyValue); // revert paste and other foreign text
            };
            Tip(txtHotkey,
                "Click here and press the key combination: a letter, digit, F1-F24 or Space, with Ctrl/Alt/Shift/Win. Esc or x = None.",
                "Кликните сюда и нажмите сочетание: буква, цифра, F1-F24 или пробел, с Ctrl/Alt/Shift/Win. Esc или × = None.");
            var btnHotkeyClear = new Button { Text = "×", Left = 302, Top = y - 3, Width = 26, Height = 24, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor, Cursor = Cursors.Hand };
            btnHotkeyClear.FlatAppearance.BorderSize = 0;
            btnHotkeyClear.FlatAppearance.MouseOverBackColor = UiPalette.Hover;
            btnHotkeyClear.Click += (s, e) => SetHotkeyValue("None");
            Tip(btnHotkeyClear, "No global hotkey (None)", "Без горячей клавиши (None)");
            chkWinKey = new CheckBox
            {
                Text = Loc.S("Capture the Win key", "Захват клавиши Win"),
                Left = 345,
                Top = y,
                Width = 225,
                Checked = settings.HotkeyWin,
                ForeColor = textColor
            };
            Tip(chkWinKey, "Pressing the Win key opens the panel instead of the Start menu",
                "Клавиша Win открывает панель вместо меню Пуск");
            scrollPanel.Controls.Add(chkWinKey);
            y += 30;
            // The Start button CLICK capture is a separate setting: some users
            // want only the key, others only the corner click.
            chkWinClick = new CheckBox
            {
                Text = Loc.S("Capture Start button click", "Захват клика по кнопке Пуск"),
                Left = 345,
                Top = y,
                Width = 225,
                Checked = settings.HotkeyStartClick,
                ForeColor = textColor
            };
            Tip(chkWinClick, "A left click on the Start button (screen corner) opens the panel instead of the Start menu",
                "Левый клик по кнопке Пуск в углу экрана открывает панель вместо меню Пуск");
            scrollPanel.Controls.Add(chkWinClick);
            y += 30;
            // Moving the panel to the current virtual desktop is opt-in: on
            // systems without the desktop COM component the re-home falls
            // back to recreating the window handle on every show, so the
            // checkbox carries a visible warning about the occasional
            // repaint glitch.
            chkMoveToDesktop = new CheckBox
            {
                Text = Loc.S("Virtual desktops - move the panel when shown", "Виртуальные рабочие столы — переставлять панель при показе"),
                Left = 20,
                Top = y,
                Width = 460,
                Checked = settings.MoveToCurrentDesktopOnShow,
                ForeColor = textColor
            };
            scrollPanel.Controls.Add(chkMoveToDesktop);
            y += 30;
            var lblMtdHint = new Label
            {
                Text = Loc.S("When the desktop COM component is unavailable, the window is recreated on every show - this can occasionally cause a repaint glitch. Leave off unless you use several virtual desktops.",
                    "Если COM-компонента рабочих столов недоступна, окно пересоздаётся при каждом показе — изредка это может давать баг перерисовки. Держите выключенным, если не пользуетесь несколькими виртуальными столами."),
                Left = 20,
                Top = y,
                Width = 480,
                ForeColor = settings.IsLightTheme ? Color.FromArgb(120, 120, 120) : Color.FromArgb(150, 150, 155)
            };
            // Measure inside the label's padded box and add half a line of
            // headroom: MeasureText with WordBreak underreports by one line
            // when the wrap lands on the boundary (clipped hints on scaled
            // DPI machines).
            lblMtdHint.Height = TextRenderer.MeasureText(lblMtdHint.Text, lblMtdHint.Font,
                new Size(lblMtdHint.Width - 8, int.MaxValue), TextFormatFlags.WordBreak).Height + lblMtdHint.Font.Height / 2;
            scrollPanel.Controls.Add(lblMtdHint);
            y += lblMtdHint.Height + 8;

            y = AddSection("Fonts", "Шрифты", y);
            // Font rows: [size] [color] [family] — one row per group
            AddFontRow("Tiles Font:", y, settings.FontItemsSize, settings.FontItemsColor, settings.FontItemsName,
                out numFontItemsSize, out btnFontItemsColor, out cmbFontItems);
            y += 30;
            AddFontRow("Tabs Font:", y, settings.FontTabsSize, settings.FontTabsColor, settings.FontTabsName,
                out numFontTabsSize, out btnFontTabsColor, out cmbFontTabs);
            y += 30;
            AddFontRow("UI Font:", y, settings.FontUiSize, settings.FontUiColor, settings.FontUiName,
                out numFontUiSize, out btnFontUiColor, out cmbFontUi);
            y += 34;

            y = AddSection("Groups", "Группы", y);
            var lblGrpBg = new Label { Text = Loc.S("Default background:", "Фон по умолчанию:"), Left = 20, Top = y + 3, Width = 145 };
            pickedGroupBgColor = settings.GroupDefaultBgColor ?? "";
            Color initGrpBg = string.IsNullOrEmpty(pickedGroupBgColor) ? panelColor : Settings.ParseColor(pickedGroupBgColor, panelColor);
            btnGroupBgColor = new Button
            {
                Text = string.IsNullOrEmpty(pickedGroupBgColor) ? Loc.S("None", "Нет") : Loc.S("Change...", "Изменить..."),
                Left = 170,
                Top = y - 2,
                Width = 140,
                Height = 25,
                Padding = new Padding(0),
                FlatStyle = FlatStyle.Flat,
                BackColor = initGrpBg,
                ForeColor = string.IsNullOrEmpty(pickedGroupBgColor) ? textColor : (initGrpBg.GetBrightness() > 0.55f ? Color.FromArgb(24, 24, 24) : Color.White),
                Cursor = Cursors.Hand
            };
            btnGroupBgColor.FlatAppearance.BorderSize = 0;
            btnGroupBgColor.Click += (s, e) =>
            {
                using (var cd = new ColorDialog { FullOpen = true, Color = Settings.ParseColor(pickedGroupBgColor, panelColor) })
                {
                    if (cd.ShowDialog(this) == DialogResult.OK)
                    {
                        pickedGroupBgColor = string.Format("{0:X2}{1:X2}{2:X2}", cd.Color.R, cd.Color.G, cd.Color.B);
                        btnGroupBgColor.BackColor = cd.Color;
                        btnGroupBgColor.ForeColor = cd.Color.GetBrightness() > 0.55f ? Color.FromArgb(24, 24, 24) : Color.White;
                        btnGroupBgColor.Text = Loc.S("Change...", "Изменить...");
                    }
                }
            };
            var btnGroupBgReset = new Button
            {
                Text = Loc.S("Clear", "Убрать"),
                Left = 318,
                Top = y - 2,
                Width = 90,
                Height = 25,
                Padding = new Padding(0),
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor,
                Cursor = Cursors.Hand
            };
            btnGroupBgReset.FlatAppearance.BorderSize = 0;
            btnGroupBgReset.Click += (s, e) =>
            {
                pickedGroupBgColor = "";
                btnGroupBgColor.BackColor = panelColor;
                btnGroupBgColor.ForeColor = textColor;
                btnGroupBgColor.Text = Loc.S("None", "Нет");
            };
            scrollPanel.Controls.Add(lblGrpBg);
            scrollPanel.Controls.Add(btnGroupBgColor);
            scrollPanel.Controls.Add(btnGroupBgReset);
            y += 30;

            var lblGrpTr = new Label { Text = Loc.S("Bg transparency (%):", "Прозрачность фона (%):"), Left = 20, Top = y, Width = 170 };
            numGroupBgTransparency = new NumericUpDown { Left = 195, Top = y - 2, Width = 80, Minimum = 0, Maximum = 100, Value = Math.Max(0, Math.Min(100, settings.GroupDefaultBgTransparency)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            scrollPanel.Controls.Add(lblGrpTr);
            scrollPanel.Controls.Add(numGroupBgTransparency);
            y += 30;

            var lblGrpBw = new Label { Text = Loc.S("Border (px):", "Толщина рамки (px):"), Left = 20, Top = y, Width = 145 };
            numGroupBorderWidth = new NumericUpDown { Left = 170, Top = y - 2, Width = 80, Minimum = 0, Maximum = 12, Value = Math.Max(0, Math.Min(12, settings.GroupDefaultBorderWidth)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblGrpRad = new Label { Text = Loc.S("Corner radius (px):", "Скругление (px):"), Left = 265, Top = y, Width = 135 };
            numGroupCornerRadius = new NumericUpDown { Left = 405, Top = y - 2, Width = 75, Minimum = 0, Maximum = 40, Value = Math.Max(0, Math.Min(40, settings.GroupDefaultCornerRadius)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            scrollPanel.Controls.Add(lblGrpBw);
            scrollPanel.Controls.Add(numGroupBorderWidth);
            scrollPanel.Controls.Add(lblGrpRad);
            scrollPanel.Controls.Add(numGroupCornerRadius);
            y += 30;

            chkGroupCoverTiles = new CheckBox
            {
                Text = Loc.S("Group background covers tile background", "Фон группы перекрывает фон плиток"),
                Left = 20,
                Top = y,
                AutoSize = true,
                Checked = settings.GroupDefaultCoverTiles,
                ForeColor = textColor
            };
            scrollPanel.Controls.Add(chkGroupCoverTiles);
            y += 28;

            AddFontRow(Loc.S("Groups Font:", "Шрифт групп:"), y, settings.FontGroupsSize, settings.FontGroupsColor, settings.FontGroupsName,
                out numFontGroupsSize, out btnFontGroupsColor, out cmbFontGroups);
            y += 30;
            var lblGrpStyle = new Label { Text = Loc.S("Group style & align:", "Стиль и выравн. групп:"), Left = 20, Top = y, Width = 130 };
            cmbFontGroupsStyle = new ComboBox { Left = 155, Top = y - 3, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = panelColor, ForeColor = textColor, FlatStyle = FlatStyle.Flat };
            cmbFontGroupsStyle.Items.AddRange(new object[] {
                Loc.S("Regular", "Обычный"),
                Loc.S("Bold", "Жирный"),
                Loc.S("Italic", "Курсив"),
                Loc.S("Bold Italic", "Жирный курсив")
            });
            cmbFontGroupsStyle.SelectedIndex = Math.Max(0, Math.Min(3, settings.FontGroupsStyle));
            cmbFontGroupsAlign = new ComboBox { Left = 295, Top = y - 3, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = panelColor, ForeColor = textColor, FlatStyle = FlatStyle.Flat };
            cmbFontGroupsAlign.Items.AddRange(new object[] {
                Loc.S("Left", "Слева"),
                Loc.S("Center", "По центру"),
                Loc.S("Right", "Справа")
            });
            cmbFontGroupsAlign.SelectedIndex = Math.Max(0, Math.Min(2, settings.FontGroupsAlign));
            scrollPanel.Controls.Add(lblGrpStyle);
            scrollPanel.Controls.Add(cmbFontGroupsStyle);
            scrollPanel.Controls.Add(cmbFontGroupsAlign);
            y += 34;
            // ---- Search section ----
            y = AddSection("Search", "Поиск", y);
            var lblFuzzy = new Label { Text = "Fuzzy accuracy (0-3):", Left = 20, Top = y, Width = 150 };
            numFuzzy = new NumericUpDown { Left = 175, Top = y - 2, Width = 45, Minimum = 0, Maximum = 3, Value = Math.Max(0, Math.Min(3, settings.SearchFuzzyLevel)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numFuzzy, "0 = exact matches only, 1-3 = increasingly loose fuzzy matching", "0 = только точные совпадения, 1-3 = всё более свободный поиск");
            y += 26;
            chkSearchMeta = new CheckBox { Text = "Search in metadata (exe, product)", Left = 20, Top = y, Width = 530, Checked = settings.SearchInMeta, ForeColor = textColor };
            Tip(chkSearchMeta, "Also search in program name, version and company from the exe", "Искать также в имени программы, версии и компании из exe");
            y += 24;
            chkSearchPaths = new CheckBox { Text = "Search in full paths", Left = 20, Top = y, Width = 530, Checked = settings.SearchInPaths, ForeColor = textColor };
            Tip(chkSearchPaths, "Also search in the full file and folder paths", "Искать также в полных путях файлов и папок");
            y += 24;
            chkSearchDesc = new CheckBox { Text = "Search in descriptions", Left = 20, Top = y, Width = 530, Checked = settings.SearchInDesc, ForeColor = textColor };
            Tip(chkSearchDesc, "Also search in the user descriptions of the tiles", "Искать также в описаниях плиток");
            y += 24;
            chkSearchStart = new CheckBox { Text = Loc.S("Search in the Start Menu tab", "Искать во вкладке Пуск"), Left = 20, Top = y, Width = 530, Checked = settings.SearchInStart, ForeColor = textColor };
            Tip(chkSearchStart, "Include the mirrored Start Menu tab in panel search", "Включать зеркальную вкладку Пуск в поиск по панели");
            y += 26;
            chkSaveHistory = new CheckBox
            {
                Text = Loc.S("Save search history", "Сохранять историю поиска"),
                Left = 20,
                Top = y,
                Width = 250,
                Checked = settings.SearchSaveHistory,
                ForeColor = textColor
            };
            var btnClearHistory = new Button
            {
                Text = Loc.S("Clear history", "Очистить историю"),
                Left = 290,
                Top = y - 3,
                Width = 130,
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor
            };
            btnClearHistory.FlatAppearance.BorderSize = 0;
            btnClearHistory.Click += (s, e) => { SearchHistoryStore.Clear(); ConfirmDialog.ShowInfo(this, Loc.S("Search history cleared.", "История поиска очищена.")); };
            Tip(chkSaveHistory, "Remember queries and clicks into the past-search section", "Помнить запросы и клики для раздела «Прошлый поиск»");
            Tip(btnClearHistory, "Erase all saved search history", "Стереть всю сохранённую историю поиска");
            scrollPanel.Controls.Add(chkSaveHistory);
            scrollPanel.Controls.Add(btnClearHistory);
            y += 26;
            scrollPanel.Controls.Add(lblFuzzy);
            scrollPanel.Controls.Add(numFuzzy);
            scrollPanel.Controls.Add(chkSearchMeta);
            scrollPanel.Controls.Add(chkSearchPaths);
            scrollPanel.Controls.Add(chkSearchDesc);
            scrollPanel.Controls.Add(chkSearchStart);

            var lblSearchPastLimit = new Label { Text = Loc.S("Past search limit:", "Лимит прошлого поиска:"), Left = 20, Top = y, Width = 180 };
            numSearchPastLimit = new NumericUpDown { Left = 205, Top = y - 2, Width = 55, Minimum = 1, Maximum = 200, Value = Math.Max(1, Math.Min(200, settings.SearchPastResultsLimit)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numSearchPastLimit, "Maximum number of past-search entries shown above results", "Максимальное число записей «прошлого поиска» над результатами");
            var lblSearchRegularLimit = new Label { Text = Loc.S("Regular search limit:", "Лимит обычного поиска:"), Left = 20, Top = y + 28, Width = 180 };
            numSearchRegularLimit = new NumericUpDown { Left = 205, Top = y + 26, Width = 55, Minimum = 1, Maximum = 500, Value = Math.Max(1, Math.Min(500, settings.SearchRegularResultsLimit)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numSearchRegularLimit, "Maximum number of regular search results shown", "Максимальное число обычных результатов поиска");
            scrollPanel.Controls.Add(lblSearchPastLimit);
            scrollPanel.Controls.Add(numSearchPastLimit);
            scrollPanel.Controls.Add(lblSearchRegularLimit);
            scrollPanel.Controls.Add(numSearchRegularLimit);

            y += 66; // the search limits row must not overlap the controls below

            // Search result open mode (settings): double click (classic) or single click.
            var lblSearchOpen = new Label { Text = Loc.S("Open results:", "Открытие результатов:"), Left = 20, Top = y, Width = 150 };
            cmbSearchOpen = new ComboBox { Left = 175, Top = y - 2, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbSearchOpen.Items.Add(Loc.S("Single click", "Одиночный клик"));
            cmbSearchOpen.Items.Add(Loc.S("Double click", "Двойной клик"));
            cmbSearchOpen.SelectedIndex = settings.SearchOpenByDoubleClick ? 1 : 0;
            Tip(cmbSearchOpen, "How search results open: by a single click or a double click",
                "Как открывать результаты поиска: одиночным или двойным кликом");
            scrollPanel.Controls.Add(lblSearchOpen);
            scrollPanel.Controls.Add(cmbSearchOpen);
            y += 30;

            y = AddSection("Search fonts", "Шрифты поиска", y);
            AddFontRow(Loc.S("Search box:", "Поле поиска:"), y,
                settings.SearchBoxFontSize, settings.SearchBoxFontColor, settings.SearchBoxFontName,
                out numSearchBoxFont, out btnSearchBoxFontColor, out cmbSearchBoxFont);
            Tip(numSearchBoxFont, "Font size of the search box", "Размер шрифта строки поиска");
            y += 30;
            AddFontRow(Loc.S("Results:", "Результаты:"), y,
                settings.SearchResultsFontSize, settings.SearchResultsFontColor, settings.SearchResultsFontName,
                out numSearchResultsFont, out btnSearchResultsFontColor, out cmbSearchResultsFont);
            Tip(numSearchResultsFont, "Font size of the search results list", "Размер шрифта списка результатов");
            y += 34;

            y = AddSection("File types & explorer", "Типы файлов и проводник", y);
            var lblTypes = new Label { Text = "File types:", Left = 20, Top = y, Width = 92 };
            var btnTypeIcons = new Button { Text = "Icons by type...", Left = 115, Top = y - 3, Width = 140, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnTypeIcons.FlatAppearance.BorderSize = 0;
            btnTypeIcons.Click += (s, e) => { using (var ft = new FileTypesForm(FileTypesForm.Mode.Icons, FileTypes.DefaultFilePath)) ft.ShowDialog(this); };
            Tip(btnTypeIcons, "Assign a custom icon per file type", "Назначить свой значок для типа файлов");
            var btnTypeOpen = new Button { Text = "Open with by type...", Left = 260, Top = y - 3, Width = 150, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnTypeOpen.FlatAppearance.BorderSize = 0;
            btnTypeOpen.Click += (s, e) => { using (var ft = new FileTypesForm(FileTypesForm.Mode.OpenWith, FileTypes.DefaultFilePath)) ft.ShowDialog(this); };
            Tip(btnTypeOpen, "Choose the program that opens each file type", "Выбрать программу, открывающую каждый тип файлов");
            y += 36;

            chkMiniExplorer = new CheckBox { Text = Loc.S("Ctrl+Click a folder opens Mini Explorer (when selected above)", "Ctrl+клик по папке открывает Mini Explorer (если выбран выше)"), Left = 20, Top = y, Width = 530, Checked = settings.MiniExplorerCtrlClick, ForeColor = textColor };
            Tip(chkMiniExplorer, "When Mini Explorer is selected in \"Ctrl+click console\", Ctrl+Click on a folder tile opens it. When another console is selected, Ctrl+Click opens that console directly.", "Если в «Консоль (Ctrl+клик)» выбран Mini Explorer — Ctrl+клик открывает его. Если выбрана другая консоль — Ctrl+клик сразу открывает её в папке.");
            y += 30;

            y = AddSection("Autostart & tray", "Автозапуск и трей", y);
            chkAutoStart = new CheckBox { Text = "Autostart with Windows", Left = 20, Top = y, Width = 205, Checked = settings.AutoStart, ForeColor = textColor };
            Tip(chkAutoStart, "Start Tilettes automatically when Windows starts", "Запускать Плиточки автоматически при старте Windows");
            chkAutoStartMin = new CheckBox { Text = "After autostart - go to tray", Left = 240, Top = y, Width = 225, Checked = settings.AutoStartMinimized, ForeColor = textColor };
            Tip(chkAutoStartMin, "After autostart only the tray icon is shown", "После автозапуска показывать только значок в трее");
            y += 28;
            var btnAutoStartAdmin = new Button
            {
                Text = Loc.S("Install autostart task as Admin...", "Установить задачу с правами админа..."),
                Left = 20,
                Top = y,
                Width = 340,
                Height = 26,
                Padding = new Padding(0),
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor,
                Cursor = Cursors.Hand
            };
            btnAutoStartAdmin.FlatAppearance.BorderSize = 0;
            btnAutoStartAdmin.FlatAppearance.MouseOverBackColor = UiPalette.Hover;
            Tip(btnAutoStartAdmin,
                "Register the autostart task with administrator rights (UAC prompt once; app will start elevated on logon)",
                "Установить задачу автозапуска с правами администратора (запрос UAC один раз; программа будет запускаться с правами админа)");
            btnAutoStartAdmin.Click += (s, e) =>
            {
                bool cancelled;
                bool ok = AutoStart.InstallElevatedTask(chkAutoStartMin.Checked, out cancelled);
                if (ok)
                {
                    chkAutoStart.Checked = true;
                    ConfirmDialog.ShowInfo(this, Loc.S("Autostart task installed with administrator rights.", "Задача автозапуска установлена с правами администратора."));
                }
                else if (!cancelled)
                {
                    ConfirmDialog.ShowInfo(this, Loc.S("Failed to install autostart task as administrator. See log.txt.", "Не удалось установить задачу с правами администратора. Подробности в log.txt."));
                }
            };
            scrollPanel.Controls.Add(btnAutoStartAdmin);
            y += 32;
            chkMinimizeToTray = new CheckBox { Text = "Minimize instead of close", Left = 20, Top = y, Width = 215, Checked = settings.MinimizeToTray, ForeColor = textColor };
            Tip(chkMinimizeToTray, "The close button hides the panel to the tray instead of exiting", "Кнопка закрытия прячет панель в трей вместо выхода");
            chkTrayAlways = new CheckBox { Text = "Always keep tray icon", Left = 240, Top = y, Width = 225, Checked = settings.TrayIconAlways, ForeColor = textColor };
            Tip(chkTrayAlways, "Show the tray icon even when the panel is open", "Показывать значок в трее даже при открытой панели");
            y += 26;
            chkKeepTab = new CheckBox { Text = "Remember active tab", Left = 20, Top = y, Width = 330, Checked = settings.KeepActiveTab, ForeColor = textColor };
            Tip(chkKeepTab, "Reopen the same tab on the next launch", "Открывать ту же вкладку при следующем запуске");
            y += 30;
            var lblLang = new Label { Text = "Language:", Left = 20, Top = y, Width = 90 };
            cmbLang = new ComboBox { Left = 110, Top = y - 2, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            foreach (var code in Loc.Languages) cmbLang.Items.Add(Loc.NativeName(code));
            int langIdx = 0;
            for (int i = 0; i < Loc.Languages.Length; i++)
                if (string.Equals(Loc.Languages[i], settings.Language, StringComparison.OrdinalIgnoreCase)) { langIdx = i; break; }
            cmbLang.SelectedIndex = langIdx;
            Tip(cmbLang, "Interface language", "Язык интерфейса");
            var lblSearchPair = new Label { Text = Loc.S("Search pair:", "Связка поиска:"), Left = 250, Top = y, Width = 110 };
            cmbSearchPair = new ComboBox { Left = 365, Top = y - 2, Width = 95, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            foreach (var code in Loc.Languages) cmbSearchPair.Items.Add(SearchCore.PairLabel(code));
            string pairCode = string.IsNullOrEmpty(settings.SearchLangPair) ? settings.Language : settings.SearchLangPair;
            int pairIdx = 0;
            for (int i = 0; i < Loc.Languages.Length; i++)
                if (string.Equals(Loc.Languages[i], pairCode, StringComparison.OrdinalIgnoreCase)) { pairIdx = i; break; }
            cmbSearchPair.SelectedIndex = pairIdx;
            Tip(cmbSearchPair, "Bilingual keyboard-layout search pair (with English)", "Двуязычная связка раскладок для поиска (с английским)");
            y += 30;

            // ---- Maintenance: skin, scheduled backup, Start Menu sync ----
            y = AddSection("Maintenance & Start Menu", "Обслуживание и Пуск", y);

            // One control for both theme and skin: the first two items are the
            // classic looks without a decorative skin (dark / light), the rest
            // are the real skins. This replaces the removed Light Theme checkbox.
            var lblSkin = new Label { Text = Loc.S("Skin & theme:", "Шкурка и тема:"), Left = 20, Top = y, Width = 130, UseMnemonic = false };
            cmbSkin = new ComboBox { Left = 155, Top = y - 2, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            cmbSkin.Items.Add(Loc.S("None (dark)", "Отключено (тёмная)"));
            cmbSkin.Items.Add(Loc.S("Light", "Светлая"));
            for (int i = 0; i < Skin.All.Count; i++)
            {
                if (ReferenceEquals(Skin.All[i], Skin.None)) continue;
                cmbSkin.Items.Add(Skin.All[i].DisplayName);
            }
            int skinIdx = settings.IsLightTheme ? 1 : 0;
            if (!string.IsNullOrEmpty(settings.SkinName))
            {
                for (int i = 0; i < Skin.All.Count; i++)
                    if (!ReferenceEquals(Skin.All[i], Skin.None) && string.Equals(Skin.All[i].Id, settings.SkinName, StringComparison.OrdinalIgnoreCase))
                    {
                        skinIdx = i + 1; // item 0/1 are the classic themes
                        break;
                    }
            }
            cmbSkin.SelectedIndex = skinIdx;
            Tip(cmbSkin, "Color look of the window: skins change colors and add a border, the first two items are the classic theme without a skin",
                "Цветовой облик окна: шкурки меняют цвета и добавляют рамку, первые два пункта — классическая тема без шкурки");
            y += 28;

            var lblBackupDays = new Label { Text = Loc.S("Backup every N days (0 = off):", "Бэкап раз в N дней (0 = выкл):"), Left = 20, Top = y, Width = 210 };
            numBackupDays = new NumericUpDown { Left = 235, Top = y - 2, Width = 50, Maximum = 365, Minimum = 0, Value = Math.Max(0, Math.Min(365, settings.BackupDays)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            var lblSyncHours = new Label { Text = Loc.S("Sync Start Menu every N h (0 = off):", "Синхр. Пуска раз в N ч (0 = выкл):"), Left = 300, Top = y, Width = 190 };
            numSyncHours = new NumericUpDown { Left = 492, Top = y - 2, Width = 50, Maximum = 8760, Minimum = 0, Value = Math.Max(0, Math.Min(8760, settings.StartMenuSyncHours)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numBackupDays, "Full backup (settings + shortcuts + bookmarks) into autoBackup\\; runs 3 minutes after launch when due",
                "Полный бэкап (настройки + ярлыки + закладки) в autoBackup\\; делается через 3 минуты после запуска, когда подошёл срок");
            Tip(numSyncHours, "Rebuild the mirrored Start Menu tab every N hours (0 = off)", "Перестраивать зеркальную вкладку Пуск раз в N часов (0 = выкл)");
            y += 30;

            var btnRunBackup = new Button
            {
                Text = Loc.S("Backup now", "Бэкап сейчас"),
                Left = 20,
                Top = y - 3,
                Width = 130,
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor
            };
            btnRunBackup.FlatAppearance.BorderSize = 0;
            btnRunBackup.Click += (s, e) => { RunBackupNow = true; this.DialogResult = DialogResult.OK; this.Close(); };
            Tip(btnRunBackup, "Create a full backup zip in autoBackup right now", "Создать полный zip-бэкап в autoBackup прямо сейчас");
            var btnRunSync = new Button
            {
                Text = Loc.S("Sync Start Menu now", "Синхронизировать Пуск"),
                Left = 165,
                Top = y - 3,
                Width = 185,
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor
            };
            btnRunSync.FlatAppearance.BorderSize = 0;
            btnRunSync.Click += (s, e) => { RunSyncNow = true; this.DialogResult = DialogResult.OK; this.Close(); };
            Tip(btnRunSync, "Re-scan the system Start Menu and update the mirror tab now", "Пересканировать системный Пуск и обновить зеркальную вкладку");
            var btnRebuildIcons = new Button
            {
                Text = Loc.S("Rebuild icons & paths", "Пересобрать иконки и пути"),
                UseMnemonic = false,
                Left = 365,
                Top = y - 3,
                Width = 185,
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor
            };
            btnRebuildIcons.FlatAppearance.BorderSize = 0;
            btnRebuildIcons.Click += (s, e) => { RebuildIconsNow = true; this.DialogResult = DialogResult.OK; this.Close(); };
            Tip(btnRebuildIcons, "Re-check every tile's path, drop the icon cache and re-extract all icons",
                "Перепроверить пути всех плиток, сбросить кеш иконок и извлечь все значки заново");
            // Own row: the four captions together are wider than the window.
            y += 30;
            var btnSyncUserStart = new Button
            {
                Text = Loc.S("Sync user Start", "Синхронизировать пользовательский Пуск"),
                UseMnemonic = false,
                Left = 20,
                Top = y - 3,
                Width = 280,
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor
            };
            btnSyncUserStart.FlatAppearance.BorderSize = 0;
            btnSyncUserStart.Click += (s, e) => { RunSyncUserStartNow = true; this.DialogResult = DialogResult.OK; this.Close(); };
            Tip(btnSyncUserStart, "Copy the pinned Start menu tiles (groups, sizes, positions) into the \"User Start\" tab; re-running rebuilds it",
                "Скопировать закреплённые плитки Пуска (группы, размеры, позиции) во вкладку «Пользовательский Пуск»; повторный запуск пересобирает её");
            scrollPanel.Controls.Add(lblSkin);
            scrollPanel.Controls.Add(cmbSkin);
            scrollPanel.Controls.Add(lblBackupDays);
            scrollPanel.Controls.Add(numBackupDays);
            scrollPanel.Controls.Add(lblSyncHours);
            scrollPanel.Controls.Add(numSyncHours);
            scrollPanel.Controls.Add(btnRunBackup);
            scrollPanel.Controls.Add(btnRunSync);
            scrollPanel.Controls.Add(btnRebuildIcons);
            scrollPanel.Controls.Add(btnSyncUserStart);
            y += 60;

            btnBackup = new Button { Text = Loc.S("Save backup (zip)", "Сохранить бэкап (zip)"), Left = 20, Top = y, Width = 190, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnBackup.FlatAppearance.BorderSize = 0;
            btnBackup.Click += BtnBackup_Click;
            Tip(btnBackup, "Save a full backup zip (settings, tiles, icons, bookmarks) to a chosen file - the same format Restore archive expects",
                "Сохранить полный zip-бэкап (настройки, плитки, значки, закладки) в выбранный файл — тот же формат, что ждёт «Восстановить из архива»");

            btnRestore = new Button { Text = Loc.S("Restore archive...", "Восстановить из архива..."), Left = 220, Top = y, Width = 190, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnRestore.FlatAppearance.BorderSize = 0;
            btnRestore.Click += BtnRestore_Click;
            Tip(btnRestore, "Expects a .zip created by \"Backup now\" / scheduled backup; files are unpacked into the working folder, Tilettes.exe is not replaced",
                "Ожидается .zip, созданный «Бэкапом сейчас» или по расписанию; файлы распаковываются в рабочую папку, Tilettes.exe не заменяется");

            y += 44;

            // ---- Updates: check = live (GitHub Releases), install = TODO stub ----
            y = AddSection("Updates", "Обновления", y);
            chkUpdateCheck = new CheckBox { Text = Loc.S("Check for updates automatically", "Проверять обновления автоматически"), Left = 20, Top = y, Width = 260, Checked = settings.UpdateCheckEnabled, ForeColor = textColor };
            Tip(chkUpdateCheck, "Ask GitHub Releases for a newer version once every N days (never runs when unchecked)", "Спрашивать GitHub Releases о новой версии раз в N дней (при выключенной галочке не запускается никогда)");
            scrollPanel.Controls.Add(chkUpdateCheck);
            y += 26;

            var lblUpdateDays = new Label { Text = Loc.S("Check every N days:", "Проверять раз в N дней:"), Left = 20, Top = y, Width = 210 };
            numUpdateDays = new NumericUpDown { Left = 235, Top = y - 2, Width = 50, Minimum = 1, Maximum = 365, Value = Math.Max(1, Math.Min(365, settings.UpdateCheckDays)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numUpdateDays, "How often to check for a new version, in days", "Как часто проверять новую версию, в днях");
            var btnCheckNow = new Button { Text = Loc.S("Check now", "Проверить сейчас"), Left = 300, Top = y - 3, Width = 140, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnCheckNow.FlatAppearance.BorderSize = 0;
            btnCheckNow.FlatAppearance.MouseOverBackColor = hoverColor;
            btnCheckNow.Click += (s, e) => { RunCheckNow = true; this.DialogResult = DialogResult.OK; this.Close(); };
            Tip(btnCheckNow, "Ask GitHub Releases right now (manual check works even with the automatic one off)", "Спросить GitHub Releases прямо сейчас (ручная проверка работает даже при выключенной автопроверке)");
            scrollPanel.Controls.Add(lblUpdateDays);
            scrollPanel.Controls.Add(numUpdateDays);
            scrollPanel.Controls.Add(btnCheckNow);
            y += 28;

            chkAutoInstall = new CheckBox { Text = Loc.S("Install updates automatically", "Автоустановка обновлений"), Left = 20, Top = y, Width = 260, Checked = settings.UpdateAutoInstall, ForeColor = textColor };
            Tip(chkAutoInstall, "Not implemented yet (stub): for now the corner button only opens the releases page", "Пока не реализовано (заглушка): кнопка в углу лишь открывает страницу загрузок");
            scrollPanel.Controls.Add(chkAutoInstall);
            y += 26;

            // Donate line: the button simply opens the GitHub donate section.
            var lblDonate = new Label { Text = Loc.S("Like Tilettes? Support the author:", "Понравились Плиточки? Поддержите автора:"), Left = 20, Top = y, Width = 420 };
            scrollPanel.Controls.Add(lblDonate);
            y += 26;

            var btnDonate = new Button { Text = Loc.S("♥ Donate", "♥ Донат"), Left = 20, Top = y - 3, Width = 130, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleCenter };
            btnDonate.FlatAppearance.BorderSize = 0;
            btnDonate.FlatAppearance.MouseOverBackColor = hoverColor;
            btnDonate.Click += (s2, e2) => { try { ShellLauncher.Start(AppInfo.DonateUrl); } catch { } };
            Tip(btnDonate, "Opens the donate section on GitHub", "Открывает раздел доната на GitHub");
            var lblDonateHint = new Label { Text = "github.com/AlexNoVibe/Tilettes#donate", Left = 160, Top = y + 3, Width = 300, ForeColor = settings.IsLightTheme ? Color.FromArgb(120, 120, 120) : Color.FromArgb(150, 150, 155) };
            scrollPanel.Controls.Add(btnDonate);
            scrollPanel.Controls.Add(lblDonateHint);
            y += 32;

            var btnWelcome = new Button { Text = Loc.S("Show the welcome window again", "Показать приветственное окно"), Left = 20, Top = y - 3, Width = 230, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnWelcome.FlatAppearance.BorderSize = 0;
            btnWelcome.FlatAppearance.MouseOverBackColor = hoverColor;
            btnWelcome.Click += (s, e) => { RunWelcomeAgain = true; this.DialogResult = DialogResult.OK; this.Close(); };
            Tip(btnWelcome, "Replay the first-start window: thanks, beta note, language and update-check questions, example tiles",
                "Повторить окно первого запуска: приветствие, о бете, язык и вопрос об обновлениях, примеры плиток");
            scrollPanel.Controls.Add(btnWelcome);

            btnCopyAll = new Button
            {
                Text = Loc.S("Copy all settings", "Скопировать всё"),
                Left = 388,
                Top = y - 3,
                Width = 166,
                FlatStyle = FlatStyle.Flat,
                BackColor = panelColor,
                ForeColor = textColor,
                Cursor = Cursors.Hand
            };
            btnCopyAll.FlatAppearance.BorderSize = 0;
            btnCopyAll.FlatAppearance.MouseOverBackColor = hoverColor;
            btnCopyAll.Click += BtnCopyAll_Click;
            Tip(btnCopyAll,
                "Copy all settings sections, options, current values, and tooltips to the clipboard (you can feed this to an LLM to find the right setting)",
                "Скопировать все разделы настроек, пункты, текущие значения и подсказки в буфер обмена (можно скормить LLM для поиска нужной настройки)");
            scrollPanel.Controls.Add(btnCopyAll);
            y += 32;

            // Save/Cancel live on the fixed bottom bar (outside the scroll), so
            // they are visible at any window height.
            btnSave = new Button { Text = "Save", Left = 378, Top = 11, Width = 90, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.FlatAppearance.MouseOverBackColor = hoverColor;
            btnSave.FlatAppearance.MouseDownBackColor = panelColor;
            btnSave.Click += BtnSave_Click;

            btnCancel = new Button { Text = "Cancel", Left = 478, Top = 11, Width = 90, FlatStyle = FlatStyle.Flat, BackColor = panelColor, ForeColor = textColor };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.FlatAppearance.MouseOverBackColor = hoverColor;
            btnCancel.FlatAppearance.MouseDownBackColor = panelColor;
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            scrollPanel.Controls.Add(lblSize);
            scrollPanel.Controls.Add(numWidth);
            scrollPanel.Controls.Add(lblMul);
            scrollPanel.Controls.Add(numHeight);
            scrollPanel.Controls.Add(lblSizeY);
            scrollPanel.Controls.Add(lblPos);
            scrollPanel.Controls.Add(numX);
            scrollPanel.Controls.Add(lblMul2);
            scrollPanel.Controls.Add(numY);
            scrollPanel.Controls.Add(lblPosY);
            scrollPanel.Controls.Add(lblShowTab);
            scrollPanel.Controls.Add(cmbShowTab);
            scrollPanel.Controls.Add(lblTrans);
            scrollPanel.Controls.Add(numGridTransparency);
            scrollPanel.Controls.Add(lblAuraTr);
            scrollPanel.Controls.Add(numAuraTransparency);
            scrollPanel.Controls.Add(lblTabHi);
            scrollPanel.Controls.Add(numActiveTabHighlight);
            scrollPanel.Controls.Add(lblGrid);
            scrollPanel.Controls.Add(numGridCols);
            scrollPanel.Controls.Add(lblColsCap);
            scrollPanel.Controls.Add(numGridRows);
            scrollPanel.Controls.Add(lblRowsCap);
            scrollPanel.Controls.Add(lblExtraRows);
            scrollPanel.Controls.Add(numGridExtraRows);
            scrollPanel.Controls.Add(lblDefSize);
            scrollPanel.Controls.Add(numDefaultItemSize);
            scrollPanel.Controls.Add(lblIconScale);
            scrollPanel.Controls.Add(numIconScale);
            scrollPanel.Controls.Add(chkMinimizeToTray);
            scrollPanel.Controls.Add(lblFolders);
            scrollPanel.Controls.Add(cmbFolders);
            scrollPanel.Controls.Add(chkEditMode);
            scrollPanel.Controls.Add(chkMiniExplorer);
            scrollPanel.Controls.Add(numFolderExit);
            scrollPanel.Controls.Add(lblExit);
            scrollPanel.Controls.Add(chkAutoStart);
            scrollPanel.Controls.Add(chkAutoStartMin);
            scrollPanel.Controls.Add(chkTrayAlways);
            scrollPanel.Controls.Add(chkKeepTab);
            scrollPanel.Controls.Add(lblLang);
            scrollPanel.Controls.Add(cmbLang);
            scrollPanel.Controls.Add(lblSearchPair);
            scrollPanel.Controls.Add(cmbSearchPair);
            scrollPanel.Controls.Add(lblHotkey);
            scrollPanel.Controls.Add(txtHotkey);
            scrollPanel.Controls.Add(btnHotkeyClear);
            scrollPanel.Controls.Add(lblTypes);
            scrollPanel.Controls.Add(btnTypeIcons);
            scrollPanel.Controls.Add(btnTypeOpen);
            scrollPanel.Controls.Add(btnBackup);
            scrollPanel.Controls.Add(btnRestore);
            bottomBar.Controls.Add(btnSave);
            bottomBar.Controls.Add(btnCancel);

            // Bottom info: the real window position/size — shown only when it differs
            // from the values entered above (numbers only, no separate button).
            lblLive = new Label
            {
                Left = 20,
                Top = 17,
                Width = 350,
                Height = 20,
                ForeColor = settings.IsLightTheme ? Color.FromArgb(90, 90, 90) : Color.FromArgb(170, 170, 170)
            };
            bottomBar.Controls.Add(lblLive);
            numWidth.ValueChanged += (s2, e2) => UpdateLiveLabel();
            numHeight.ValueChanged += (s2, e2) => UpdateLiveLabel();
            numX.ValueChanged += (s2, e2) => UpdateLiveLabel();
            numY.ValueChanged += (s2, e2) => UpdateLiveLabel();
            scrollPanel.AutoScrollMargin = new Size(0, 14);
            scrollPanel.ResumeLayout(false);
            this.ResumeLayout(false);
            Loc.Walk(this);
            UpdateLiveLabel();
        }

        // Tooltip helper: EN/RU through Loc, wrapped cleanly to avoid WinForms
        // single-line truncation on long text / Cyrillic / high-DPI displays.
        private void Tip(Control c, string en, string ru)
        {
            string raw = Loc.S(en, ru);
            if (c == null || string.IsNullOrEmpty(raw)) return;
            tipMap[c] = raw;
            tips.SetToolTip(c, WrapTooltip(raw, 64));
        }

        private static string WrapTooltip(string text, int maxLine)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLine) return text;
            var sb = new System.Text.StringBuilder(text.Length + 16);
            string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');
            for (int p = 0; p < paragraphs.Length; p++)
            {
                if (p > 0) sb.Append('\n');
                string line = paragraphs[p];
                if (line.Length <= maxLine) { sb.Append(line); continue; }
                string[] words = line.Split(' ');
                int curLen = 0;
                for (int w = 0; w < words.Length; w++)
                {
                    string word = words[w];
                    if (curLen == 0)
                    {
                        sb.Append(word);
                        curLen = word.Length;
                    }
                    else if (curLen + 1 + word.Length <= maxLine)
                    {
                        sb.Append(' ').Append(word);
                        curLen += 1 + word.Length;
                    }
                    else
                    {
                        sb.Append('\n').Append(word);
                        curLen = word.Length;
                    }
                }
            }
            return sb.ToString();
        }

        private void BtnCopyAll_Click(object sender, EventArgs e)
        {
            string dump = BuildSettingsDump();
            try
            {
                Clipboard.SetText(dump);
            }
            catch (Exception ex)
            {
                ConfirmDialog.ShowInfo(this, Loc.S("Failed to copy to clipboard: ", "Не удалось скопировать в буфер обмена: ") + ex.Message);
                return;
            }
            if (btnCopyAll == null) return;
            string origText = Loc.S("Copy all settings", "Скопировать всё");
            btnCopyAll.Text = Loc.S("Copied!", "Скопировано!");
            if (copyFeedbackTimer == null)
            {
                copyFeedbackTimer = new System.Windows.Forms.Timer { Interval = 1800 };
                copyFeedbackTimer.Tick += (s2, e2) =>
                {
                    copyFeedbackTimer.Stop();
                    if (btnCopyAll != null && !btnCopyAll.IsDisposed)
                        btnCopyAll.Text = origText;
                };
            }
            copyFeedbackTimer.Stop();
            copyFeedbackTimer.Start();
        }

        private string BuildSettingsDump()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# Tilettes Settings (v" + AppInfo.AppVersion + ")");
            sb.AppendLine("Language: " + Loc.Lang);

            var controls = new System.Collections.Generic.List<Control>();
            foreach (Control c in scrollPanel.Controls)
            {
                if (c != null) controls.Add(c);
            }
            controls.Sort((a, b) =>
            {
                int dy = a.Top.CompareTo(b.Top);
                if (dy != 0) return dy;
                return a.Left.CompareTo(b.Left);
            });

            int i = 0;
            while (i < controls.Count)
            {
                Control first = controls[i];
                int rowTop = first.Top;
                var row = new System.Collections.Generic.List<Control>();
                while (i < controls.Count && Math.Abs(controls[i].Top - rowTop) <= 8)
                {
                    row.Add(controls[i]);
                    i++;
                }
                row.Sort((a, b) => a.Left.CompareTo(b.Left));

                if (row.Count == 1 && sectionLabels.Contains(row[0]))
                {
                    sb.AppendLine();
                    sb.AppendLine("## " + row[0].Text);
                    continue;
                }

                var parts = new System.Collections.Generic.List<string>();
                var rowTips = new System.Collections.Generic.List<string>();
                for (int r = 0; r < row.Count; r++)
                {
                    Control c = row[r];
                    if (sectionLabels.Contains(c))
                    {
                        sb.AppendLine();
                        sb.AppendLine("## " + c.Text);
                        continue;
                    }
                    string tip;
                    if (tipMap.TryGetValue(c, out tip) && !string.IsNullOrEmpty(tip) && !rowTips.Contains(tip))
                        rowTips.Add(tip);

                    var chk = c as CheckBox;
                    if (chk != null)
                    {
                        parts.Add((chk.Checked ? "[x] " : "[ ] ") + chk.Text);
                        continue;
                    }
                    var cmb = c as ComboBox;
                    if (cmb != null)
                    {
                        string val = cmb.SelectedItem != null ? cmb.SelectedItem.ToString() : cmb.Text;
                        parts.Add("[" + (val ?? "") + "]");
                        continue;
                    }
                    var num = c as NumericUpDown;
                    if (num != null)
                    {
                        parts.Add(num.Value.ToString());
                        continue;
                    }
                    var txt = c as TextBox;
                    if (txt != null)
                    {
                        parts.Add("\"" + (txt.Text ?? "") + "\"");
                        continue;
                    }
                    var btn = c as Button;
                    if (btn != null)
                    {
                        if (btn.Text == "...") continue;
                        if (btn.Text.Length == 0 && btn.Tag != null) continue;
                        parts.Add(string.IsNullOrEmpty(btn.Text) ? "[color]" : "[Button: " + btn.Text + "]");
                        continue;
                    }
                    var lbl = c as Label;
                    if (lbl != null)
                    {
                        string t = (lbl.Text ?? "").Trim();
                        if (t.Length == 0) continue;
                        parts.Add(t);
                    }
                }

                if (parts.Count > 0)
                {
                    sb.AppendLine("- " + string.Join(" ", parts.ToArray()));
                    for (int t = 0; t < rowTips.Count; t++)
                        sb.AppendLine("  Hint: " + rowTips[t]);
                }
            }
            return sb.ToString();
        }

        // ---- Hotkey capture field ----

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        // Every key press inside the field becomes the new hotkey value; bare
        // modifiers wait for the actual key, Esc/Back/Delete set None.
        private void HotkeyCaptureKeyDown(object sender, KeyEventArgs e)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            Keys k = e.KeyCode;
            if (k == Keys.Escape || k == Keys.Back || k == Keys.Delete) { SetHotkeyValue("None"); return; }
            if (k == Keys.ControlKey || k == Keys.LControlKey || k == Keys.RControlKey
                || k == Keys.ShiftKey || k == Keys.LShiftKey || k == Keys.RShiftKey
                || k == Keys.Menu || k == Keys.LMenu || k == Keys.RMenu
                || k == Keys.LWin || k == Keys.RWin)
                return;
            string keyName = HotkeyKeyName(k);
            if (keyName == null) return; // unsupported key: keep the previous value
            bool win = (GetKeyState(0x5B) & 0x8000) != 0 || (GetKeyState(0x5C) & 0x8000) != 0;
            string combo = (e.Control ? "Ctrl+" : "") + (e.Alt ? "Alt+" : "") +
                           (e.Shift ? "Shift+" : "") + (win ? "Win+" : "") + keyName;
            SetHotkeyValue(combo);
        }

        private string GetFolderOpenPresetKey()
        {
            if (cmbFolderOpen == null) return "explorer";
            int idx = cmbFolderOpen.SelectedIndex;
            if (idx < 0 || idx >= FolderOpenPresetKeys.Length) return "explorer";
            return FolderOpenPresetKeys[idx];
        }

        private void PickFolderOpenExecutable()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = Loc.S("Program that opens folders", "Программа для открытия папок");
                ofd.Filter = Loc.S("Programs (*.exe)|*.exe|All files (*.*)|*.*", "Программы (*.exe)|*.exe|Все файлы (*.*)|*.*");
                try
                {
                    string cur = (txtFolderOpenProgram.Text ?? "").Trim().Trim('"');
                    string resolved = MainForm.ResolveConsoleExecutable(cur);
                    if (!string.IsNullOrEmpty(resolved))
                        ofd.InitialDirectory = Path.GetDirectoryName(resolved);
                    else if (cur.Length > 0 && Directory.Exists(Path.GetDirectoryName(cur)))
                        ofd.InitialDirectory = Path.GetDirectoryName(cur);
                    else if (Directory.Exists(@"C:\Program Files"))
                        ofd.InitialDirectory = @"C:\Program Files";
                }
                catch { }
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    txtFolderOpenProgram.Text = ofd.FileName;
                    if (folderOpenStatusTimer != null) folderOpenStatusTimer.Stop();
                    UpdateFolderOpenStatus();
                }
            }
        }

        private void UpdateFolderOpenUiState()
        {
            bool custom = GetFolderOpenPresetKey() != "explorer";
            if (lblFolderOpenExe != null) lblFolderOpenExe.Enabled = custom;
            if (txtFolderOpenProgram != null) txtFolderOpenProgram.Enabled = custom;
            if (btnPickFm != null) btnPickFm.Enabled = custom;
            if (lblFolderOpenArgs != null) lblFolderOpenArgs.Enabled = custom;
            if (txtFolderOpenArgs != null) txtFolderOpenArgs.Enabled = custom;
            UpdateFolderOpenStatus();
        }

        private void UpdateFolderOpenStatus()
        {
            if (lblFolderOpenStatus == null) return;
            string key = GetFolderOpenPresetKey();
            bool light = UiPalette.IsLight;
            if (key == "explorer")
            {
                lblFolderOpenStatus.ForeColor = UiPalette.Dim;
                lblFolderOpenStatus.Text = Loc.S("System Windows Explorer opens folders.", "Папки открываются системным проводником Windows.");
                return;
            }
            string exe = (txtFolderOpenProgram != null ? txtFolderOpenProgram.Text : "") ?? "";
            exe = exe.Trim();
            if (exe.Length == 0)
            {
                lblFolderOpenStatus.ForeColor = light ? Color.FromArgb(190, 60, 20) : Color.FromArgb(235, 130, 80);
                lblFolderOpenStatus.Text = Loc.S("Specify the executable path (use \"...\").", "Укажите путь к .exe (кнопка «...»).");
                return;
            }
            string resolved = MainForm.ResolveConsoleExecutable(exe);
            if (!string.IsNullOrEmpty(resolved))
            {
                lblFolderOpenStatus.ForeColor = light ? Color.FromArgb(35, 125, 55) : Color.FromArgb(120, 200, 135);
                lblFolderOpenStatus.Text = Loc.S("Found: ", "Найдено: ") + resolved;
            }
            else
            {
                string presetLabel = (cmbFolderOpen != null && cmbFolderOpen.SelectedItem != null)
                    ? cmbFolderOpen.SelectedItem.ToString()
                    : key;
                lblFolderOpenStatus.ForeColor = light ? Color.FromArgb(190, 60, 20) : Color.FromArgb(235, 130, 80);
                lblFolderOpenStatus.Text = Loc.S("Not found for ", "Не найдено для ") + presetLabel + ": " + exe + Loc.S(" — pick via \"...\"", " — укажите через «...»");
            }
        }

        private string GetFolderConsolePresetKey()
        {
            if (cmbFolderConsole == null) return "mini";
            int idx = cmbFolderConsole.SelectedIndex;
            if (idx < 0 || idx >= FolderConsolePresetKeys.Length) return "mini";
            return FolderConsolePresetKeys[idx];
        }

        private void PickConsoleExecutable()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = Loc.S("Choose console executable", "Выберите файл консоли");
                ofd.Filter = Loc.S("Programs (*.exe)|*.exe|All files (*.*)|*.*", "Программы (*.exe)|*.exe|Все файлы (*.*)|*.*");
                try
                {
                    string cur = (txtFolderConsoleExe.Text ?? "").Trim().Trim('"');
                    string resolved = MainForm.ResolveConsoleExecutable(cur);
                    if (!string.IsNullOrEmpty(resolved))
                        ofd.InitialDirectory = Path.GetDirectoryName(resolved);
                    else if (cur.Length > 0 && Directory.Exists(Path.GetDirectoryName(cur)))
                        ofd.InitialDirectory = Path.GetDirectoryName(cur);
                    else if (Directory.Exists(@"C:\Program Files"))
                        ofd.InitialDirectory = @"C:\Program Files";
                }
                catch { }
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    txtFolderConsoleExe.Text = ofd.FileName;
                    if (folderConsoleStatusTimer != null) folderConsoleStatusTimer.Stop();
                    UpdateFolderConsoleStatus();
                }
            }
        }

        private void UpdateFolderConsoleUiState()
        {
            bool custom = GetFolderConsolePresetKey() != "mini";
            if (lblFolderConsoleExe != null) lblFolderConsoleExe.Enabled = custom;
            if (txtFolderConsoleExe != null) txtFolderConsoleExe.Enabled = custom;
            if (btnPickConsole != null) btnPickConsole.Enabled = custom;
            if (lblFolderConsoleArgs != null) lblFolderConsoleArgs.Enabled = custom;
            if (txtFolderConsoleArgs != null) txtFolderConsoleArgs.Enabled = custom;
            UpdateFolderConsoleStatus();
        }

        private void UpdateFolderConsoleStatus()
        {
            if (lblFolderConsoleStatus == null) return;
            string key = GetFolderConsolePresetKey();
            bool light = UiPalette.IsLight;
            if (key == "mini")
            {
                lblFolderConsoleStatus.ForeColor = UiPalette.Dim;
                lblFolderConsoleStatus.Text = Loc.S("Built-in Mini Explorer opens on the folder.", "По папке открывается встроенный мини-проводник.");
                return;
            }
            string exe = (txtFolderConsoleExe != null ? txtFolderConsoleExe.Text : "") ?? "";
            exe = exe.Trim();
            if (exe.Length == 0)
            {
                lblFolderConsoleStatus.ForeColor = light ? Color.FromArgb(190, 60, 20) : Color.FromArgb(235, 130, 80);
                lblFolderConsoleStatus.Text = Loc.S("Specify the executable path (use \"...\").", "Укажите путь к .exe (кнопка «...»).");
                return;
            }
            string resolved = MainForm.ResolveConsoleExecutable(exe);
            if (!string.IsNullOrEmpty(resolved))
            {
                lblFolderConsoleStatus.ForeColor = light ? Color.FromArgb(35, 125, 55) : Color.FromArgb(120, 200, 135);
                lblFolderConsoleStatus.Text = Loc.S("Found: ", "Найдено: ") + resolved;
            }
            else
            {
                string presetLabel = (cmbFolderConsole != null && cmbFolderConsole.SelectedItem != null)
                    ? cmbFolderConsole.SelectedItem.ToString()
                    : key;
                lblFolderConsoleStatus.ForeColor = light ? Color.FromArgb(190, 60, 20) : Color.FromArgb(235, 130, 80);
                lblFolderConsoleStatus.Text = Loc.S("Not found for ", "Не найдено для ") + presetLabel + ": " + exe + Loc.S(" — pick via \"...\"", " — укажите через «...»");
            }
        }

        private void SetHotkeyValue(string value)
        {
            hotkeyValue = value;
            hotkeyTextLock = true;
            txtHotkey.Text = value;
            hotkeyTextLock = false;
        }

        // Printable name of a capturable key; null when the key is not offered
        // (only letters, digits and F1-F24/Space are - the same set ParseHotkey
        // understands).
        private static string HotkeyKeyName(Keys k)
        {
            int kc = (int)k;
            if (kc >= (int)Keys.F1 && kc <= (int)Keys.F24) return k.ToString();
            if (k == Keys.Space) return "Space";
            if (k >= Keys.A && k <= Keys.Z) return k.ToString();
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (kc - (int)Keys.D0))).ToString();
            return null;
        }

        // Shows the actual (current) window numbers at the bottom, but only when at
        // least one of them differs from the values in the fields.
        private void UpdateLiveLabel()
        {
            if (lblLive == null) return;
            bool differs = liveRect.X != (int)numX.Value || liveRect.Y != (int)numY.Value ||
                           liveRect.Width != (int)numWidth.Value || liveRect.Height != (int)numHeight.Value;
            lblLive.Visible = differs;
            if (differs)
                lblLive.Text = Loc.S("Current window: ", "Текущее окно: ") + liveRect.Width + " x " + liveRect.Height +
                               Loc.S(" at (", " в (") + liveRect.X + ", " + liveRect.Y + ")";
        }

        // One settings row for a font group: [size] [color swatch] [family]
        private void AddFontRow(string labelText, int y, int size, string colorHex, string family,
            out NumericUpDown numSize, out Button colorBtn, out ComboBox combo)
        {
            var lbl = new Label { Text = labelText, Left = 20, Top = y, Width = 102, AutoEllipsis = true };
            numSize = new NumericUpDown { Left = 125, Top = y - 2, Width = 45, Maximum = 24, Minimum = 6, Value = Math.Max(6, Math.Min(24, size)), BackColor = panelColor, ForeColor = textColor, BorderStyle = BorderStyle.FixedSingle };
            Tip(numSize, "Caption size", "Размер подписей");

            colorBtn = new Button
            {
                Left = 175,
                Top = y - 2,
                Width = 40,
                Height = 23,
                FlatStyle = FlatStyle.Flat,
                BackColor = Settings.ParseColor(colorHex, textColor),
                ForeColor = textColor
            };
            colorBtn.FlatAppearance.BorderSize = 1;
            Tip(colorBtn, "Caption color; empty button = theme default", "Цвет подписей; пустая кнопка = цвет темы");
            var btn = colorBtn; // lambdas cannot capture out parameters
            colorBtn.Click += (s, e) =>
            {
                using (var cd = new ColorDialog { FullOpen = true, Color = btn.BackColor })
                {
                    if (cd.ShowDialog(this) == DialogResult.OK)
                    {
                        btn.BackColor = cd.Color;
                        btn.Tag = "custom";
                    }
                }
            };

            combo = new ComboBox
            {
                Left = 220,
                Top = y - 2,
                Width = 185,
                DropDownStyle = ComboBoxStyle.DropDown,
                BackColor = panelColor,
                ForeColor = textColor,
                FlatStyle = FlatStyle.Flat
            };
            try
            {
                string[] installed = Settings.GetInstalledFontNames();
                var names = new System.Collections.Generic.List<string>(installed.Length + 1);
                names.AddRange(installed);
                if (!string.IsNullOrEmpty(family) && !names.Contains(family)) names.Insert(0, family);
                combo.Items.AddRange(names.ToArray());
            }
            catch { }
            combo.Text = family;
            Tip(combo, "Font family", "Шрифт");

            scrollPanel.Controls.Add(lbl);
            scrollPanel.Controls.Add(numSize);
            scrollPanel.Controls.Add(colorBtn);
            scrollPanel.Controls.Add(combo);
        }

        private string ColorValue(Button colorBtn, string original)
        {
            if (colorBtn.Tag == null) return original == null ? "" : original;
            try { return ColorTranslator.ToHtml(colorBtn.BackColor); }
            catch { return original == null ? "" : original; }
        }

        private string FamilyValue(ComboBox combo, string original)
        {
            string name = (combo.Text ?? "").Trim();
            return name.Length > 0 ? name : original;
        }

        // The window can be resized by the bottom grip: re-fit the rounded
        // contour (and the drawn border, which uses Width/Height) to the new size.
        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            try
            {
                GdiRegion.ApplyRoundRect(this, 15, 15);
            }
            catch { }
        }

        // The dialog gets its own slightly darker gradient so its contour is visible
        // against the main window behind it.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (this.ClientRectangle.Width <= 0 || this.ClientRectangle.Height <= 0) return;
            using (var brush = new LinearGradientBrush(this.ClientRectangle, bgColor, ControlPaint.Dark(bgColor, 0.08f), LinearGradientMode.Vertical))
            {
                e.Graphics.FillRectangle(brush, this.ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Color.FromArgb(120, textColor)))
            using (var path = GetRoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 15))
            {
                e.Graphics.DrawPath(pen, path);
            }
        }

        private GraphicsPath GetRoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (bounds.Width < d || bounds.Height < d)
            {
                path.AddRectangle(bounds);
                return path;
            }
            Rectangle arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            settings.StartupWidth = (int)numWidth.Value;
            settings.StartupHeight = (int)numHeight.Value;
            settings.WindowX = (int)numX.Value;
            settings.WindowY = (int)numY.Value;
            settings.AlwaysOpenAtSavedPos = chkSavedPos.Checked;
            settings.ShowHelpButton = chkShowHelp.Checked;
            settings.ShowTabName = cmbShowTab != null && cmbShowTab.SelectedIndex > 0
                ? (string)cmbShowTab.Items[cmbShowTab.SelectedIndex]
                : "";
            settings.MinimizeToTray = chkMinimizeToTray.Checked;
            settings.OpenFoldersInPopup = cmbFolders.SelectedIndex == 1;
            settings.FolderPopupColumns = (int)numFolderPopupCols.Value;
            settings.OpenContainingFolderMode = Math.Max(0, Math.Min(2, cmbOpenContaining.SelectedIndex));
            string fmPreset = GetFolderOpenPresetKey();
            if (fmPreset == "explorer")
            {
                settings.FolderOpenProgram = "";
                settings.FolderOpenPreset = "explorer";
            }
            else
            {
                string fmExe = (txtFolderOpenProgram.Text ?? "").Trim();
                string fmArgs = (txtFolderOpenArgs.Text ?? "").Trim();
                string fmResolved = MainForm.ResolveConsoleExecutable(fmExe);
                if (string.IsNullOrEmpty(fmResolved))
                {
                    string presetLabel = cmbFolderOpen.SelectedItem != null ? cmbFolderOpen.SelectedItem.ToString() : fmPreset;
                    string msg = string.IsNullOrEmpty(fmExe)
                        ? Loc.S("No executable specified for \"", "Не указан путь к .exe для «") + presetLabel + Loc.S("\". Choose the program executable?", "». Указать файл программы?")
                        : Loc.S("Executable not found for \"", "Для «") + presetLabel + Loc.S("\":\n", "» не найден исполняемый файл:\n") + fmExe + "\n\n" + Loc.S("Choose the right executable path?", "Указать правильный путь к .exe?");
                    if (ConfirmDialog.ShowConfirm(this, Loc.S("Program path not found", "Путь к программе не найден"), msg, null, Loc.S("Choose path...", "Указать путь...")))
                    {
                        PickFolderOpenExecutable();
                    }
                    try { txtFolderOpenProgram.Focus(); } catch { }
                    return;
                }
                settings.FolderOpenProgram = MainForm.ComposeFolderConsoleCommand(fmExe, fmArgs);
                settings.FolderOpenPreset = fmPreset;
            }
            string conPreset = GetFolderConsolePresetKey();
            if (conPreset == "mini")
            {
                settings.FolderConsole = "";
                settings.FolderConsolePreset = "mini";
            }
            else
            {
                string conExe = (txtFolderConsoleExe.Text ?? "").Trim();
                string conArgs = (txtFolderConsoleArgs.Text ?? "").Trim();
                string conResolved = MainForm.ResolveConsoleExecutable(conExe);
                if (string.IsNullOrEmpty(conResolved))
                {
                    string presetLabel = cmbFolderConsole.SelectedItem != null ? cmbFolderConsole.SelectedItem.ToString() : conPreset;
                    string msg = string.IsNullOrEmpty(conExe)
                        ? Loc.S("No executable specified for \"", "Не указан путь к .exe для «") + presetLabel + Loc.S("\". Choose the console executable?", "». Указать файл консоли?")
                        : Loc.S("Executable not found for \"", "Для «") + presetLabel + Loc.S("\":\n", "» не найден исполняемый файл:\n") + conExe + "\n\n" + Loc.S("Choose the right executable path?", "Указать правильный путь к .exe?");
                    if (ConfirmDialog.ShowConfirm(this, Loc.S("Console path not found", "Путь к консоли не найден"), msg, null, Loc.S("Choose path...", "Указать путь...")))
                    {
                        PickConsoleExecutable();
                    }
                    try { txtFolderConsoleExe.Focus(); } catch { }
                    return;
                }
                settings.FolderConsole = MainForm.ComposeFolderConsoleCommand(conExe, conArgs);
                settings.FolderConsolePreset = conPreset;
            }
            settings.MiniExplorerCtrlClick = chkMiniExplorer.Checked;
            // Any Mod+Key combination typed into the editable dropdown; invalid
            // input keeps the dialog open with an explanation.
            string hotkey = (hotkeyValue ?? "").Trim();
            if (hotkey.Length == 0) hotkey = "None";
            if (!hotkey.Equals("None", StringComparison.OrdinalIgnoreCase) && !MainForm.TryParseHotkey(hotkey))
            {
                ConfirmDialog.ShowInfo(this,
                    Loc.S("Cannot parse the hotkey \"", "Не удалось разобрать комбинацию \"") + hotkey +
                    Loc.S("\". Use Ctrl/Alt/Shift/Win + a letter, digit or F-key (or None).",
                          "\". Формат: Ctrl/Alt/Shift/Win + буква, цифра или F-клавиша (или None)."));
                return;
            }
            settings.HotkeyShow = hotkey;
            settings.GridTransparency = (int)numGridTransparency.Value;
            settings.AuraTransparency = (int)numAuraTransparency.Value;
            settings.ActiveTabHighlight = (int)numActiveTabHighlight.Value;
            settings.GridColumns = (int)numGridCols.Value;
            settings.GridRows = (int)numGridRows.Value;
            settings.GridExtraRows = (int)numGridExtraRows.Value;
            settings.DefaultItemSize = (int)numDefaultItemSize.Value;
            settings.EditMode = chkEditMode.Checked;
            settings.LabelTwoRows = chkTwoRows.Checked;
            settings.LabelTrimShortcut = chkTrimShortcut.Checked;
            settings.LabelTrimExtension = chkTrimExt.Checked;
            settings.LabelCtrlFullNames = chkCtrlNames.Checked;
            settings.LabelAlign2Rows = cmbLabelAlign.SelectedIndex < 0 ? 1 : cmbLabelAlign.SelectedIndex;
            // The 3rd (red, multi-select) state changes only from the panel button;
            // this checkbox just switches it on/off preserving state 2.
            if (!chkEditMode.Checked) settings.EditModeState = 0;
            else if (settings.EditModeState == 0) settings.EditModeState = 1;
            settings.FolderAutoExitSeconds = (int)numFolderExit.Value;
            settings.SearchFuzzyLevel = (int)numFuzzy.Value;
            settings.SearchInMeta = chkSearchMeta.Checked;
            settings.SearchInPaths = chkSearchPaths.Checked;
            settings.SearchInDesc = chkSearchDesc.Checked;
            settings.SearchInStart = chkSearchStart.Checked;
            settings.SearchBoxFontSize = (int)numSearchBoxFont.Value;
            settings.SearchBoxFontColor = ColorValue(btnSearchBoxFontColor, settings.SearchBoxFontColor);
            settings.SearchBoxFontName = FamilyValue(cmbSearchBoxFont, settings.SearchBoxFontName);
            settings.SearchResultsFontSize = (int)numSearchResultsFont.Value;
            settings.SearchResultsFontColor = ColorValue(btnSearchResultsFontColor, settings.SearchResultsFontColor);
            settings.SearchResultsFontName = FamilyValue(cmbSearchResultsFont, settings.SearchResultsFontName);
            settings.FolderAutoExitSeconds = (int)numFolderExit.Value;
            settings.Language = Loc.Languages[Math.Max(0, Math.Min(Loc.Languages.Length - 1, cmbLang.SelectedIndex))];
            settings.SearchLangPair = Loc.Languages[Math.Max(0, Math.Min(Loc.Languages.Length - 1, cmbSearchPair.SelectedIndex))];
            settings.AutoStart = chkAutoStart.Checked;
            settings.AutoStartMinimized = chkAutoStartMin.Checked;
            settings.TrayIconAlways = chkTrayAlways.Checked;
            settings.KeepActiveTab = chkKeepTab.Checked;

            settings.IconScale = (int)numIconScale.Value;

            settings.FontItemsSize = (int)numFontItemsSize.Value;
            settings.FontItemsColor = ColorValue(btnFontItemsColor, settings.FontItemsColor);
            settings.FontItemsName = FamilyValue(cmbFontItems, settings.FontItemsName);

            settings.FontTabsSize = (int)numFontTabsSize.Value;
            settings.FontTabsColor = ColorValue(btnFontTabsColor, settings.FontTabsColor);
            settings.FontTabsName = FamilyValue(cmbFontTabs, settings.FontTabsName);

            settings.FontUiSize = (int)numFontUiSize.Value;
            settings.FontUiColor = ColorValue(btnFontUiColor, settings.FontUiColor);
            settings.FontUiName = FamilyValue(cmbFontUi, settings.FontUiName);

            settings.FontGroupsSize = (int)numFontGroupsSize.Value;
            settings.FontGroupsColor = ColorValue(btnFontGroupsColor, settings.FontGroupsColor);
            settings.FontGroupsName = FamilyValue(cmbFontGroups, settings.FontGroupsName);
            settings.FontGroupsStyle = Math.Max(0, Math.Min(3, cmbFontGroupsStyle.SelectedIndex));
            settings.FontGroupsAlign = Math.Max(0, Math.Min(2, cmbFontGroupsAlign.SelectedIndex));
            settings.GroupDefaultBgColor = pickedGroupBgColor ?? "";
            settings.GroupDefaultBgTransparency = (int)numGroupBgTransparency.Value;
            settings.GroupDefaultBorderWidth = (int)numGroupBorderWidth.Value;
            settings.GroupDefaultCornerRadius = (int)numGroupCornerRadius.Value;
            settings.GroupDefaultCoverTiles = chkGroupCoverTiles.Checked;

            settings.HotkeyWin = chkWinKey.Checked;
            settings.HotkeyStartClick = chkWinClick.Checked;
            settings.MoveToCurrentDesktopOnShow = chkMoveToDesktop.Checked;
            settings.TilesOpenByDoubleClick = cmbTileOpen.SelectedIndex == 1;
            settings.SearchOpenByDoubleClick = cmbSearchOpen.SelectedIndex == 1;
            settings.SearchSaveHistory = chkSaveHistory.Checked;
            settings.SearchPastResultsLimit = (int)numSearchPastLimit.Value;
            settings.SearchRegularResultsLimit = (int)numSearchRegularLimit.Value;
            settings.BackupDays = (int)numBackupDays.Value;
            settings.StartMenuSyncHours = (int)numSyncHours.Value;
            settings.UpdateCheckEnabled = chkUpdateCheck.Checked;
            settings.UpdateCheckDays = (int)numUpdateDays.Value;
            settings.UpdateAutoInstall = chkAutoInstall.Checked;
            // Items 0/1 are the classic themes (dark/light, no skin), the rest
            // map back to Skin.All entries (Skin.All[0] is None itself).
            int si = cmbSkin.SelectedIndex;
            if (si <= 0) { settings.SkinName = ""; settings.IsLightTheme = false; }
            else if (si == 1) { settings.SkinName = ""; settings.IsLightTheme = true; }
            else
            {
                // A skin owns the palette: derive the light/dark flag from it so
                // the settings dialog, welcome and mini explorer follow the skin
                // instead of keeping the previous classic theme.
                var chosen = Skin.All[si - 1];
                settings.SkinName = chosen.Id;
                settings.IsLightTheme = !chosen.IsDark;
            }

            settings.Save(settingsPath);
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        // Saves a full backup zip (settings, tiles/records, bookmarks, file types,
        // search history, the ico folder and the exe) to a user-chosen file —
        // the same archive the "Restore archive..." button accepts.
        private void BtnBackup_Click(object sender, EventArgs e)
        {
            string created = BackupManager.RunBackup(null, settings, BackupNotify.None);
            if (created == null)
            {
                ConfirmDialog.ShowInfo(this, Loc.S("Backup failed - see log.txt", "Бэкап не удался — подробности в log.txt"));
                return;
            }
            using (var sfd = new SaveFileDialog())
            {
                sfd.Filter = Loc.S("Tilettes backup archives (*.zip)|*.zip|All files (*.*)|*.*",
                                   "Архивы бэкапа Tilettes (*.zip)|*.zip|Все файлы (*.*)|*.*");
                sfd.FileName = "Tilettes_backup_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".zip";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        File.Copy(created, sfd.FileName, true);
                        ConfirmDialog.ShowInfo(this, Loc.S("Backup saved: ", "Бэкап сохранён: ") + sfd.FileName);
                    }
                    catch (Exception ex)
                    {
                        ConfirmDialog.ShowInfo(this, Loc.S("Save failed: ", "Сохранить не удалось: ") + ex.Message);
                    }
                }
            }
        }

        // Picks a backup zip created by this app ("Backup now" or the scheduled
        // backup). The archive is unpacked by MainForm right after the dialog
        // closes, so the restored files take effect immediately.
        private void BtnRestore_Click(object sender, EventArgs e)
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Filter = Loc.S("Tilettes backup archives (*.zip)|*.zip|All files (*.*)|*.*",
                                   "Архивы бэкапа Tilettes (*.zip)|*.zip|Все файлы (*.*)|*.*");
                ofd.Title = Loc.S("Restore from a backup archive", "Восстановление из архива бэкапа");
                try
                {
                    string bd = BackupManager.BackupDir();
                    if (Directory.Exists(bd)) ofd.InitialDirectory = bd;
                }
                catch { }
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    string reject = BackupManager.ValidateBackupZip(ofd.FileName);
                    if (reject != null)
                    {
                        ConfirmDialog.ShowInfo(this, reject);
                        return;
                    }
                    RestoreZipPath = ofd.FileName;
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
        }
    }
}
