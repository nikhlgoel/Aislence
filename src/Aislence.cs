using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Reflection;
using Microsoft.Win32;

namespace Aislence
{
    public static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr OpenDesktop(string lpszDesktop, uint dwFlags, bool fInherit, uint dwDesiredAccess);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetThreadDesktop(IntPtr hDesktop);

        public static void EnsureDefaultDesktop()
        {
            try
            {
                IntPtr hDesk = OpenDesktop("Default", 0, false, 0x01FF);
                if (hDesk != IntPtr.Zero)
                {
                    SetThreadDesktop(hDesk);
                }
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public const string AppName = "Aislence";
        public const string Clsid = "{887D3A6A-502E-4AF5-9CE6-D515E12AFE89}";

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        public static void EnableHighDpi()
        {
            try { SetProcessDpiAwarenessContext((IntPtr)(-4)); }
            catch { try { SetProcessDPIAware(); } catch { } }
        }

        public static string AppDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static string EbmDir { get; private set; }
        public static string EbmDll { get; private set; }
        public static string EbmConfig { get; private set; }
        public static string DbgDir { get; private set; }
        public static string DbgExe { get; private set; }
        public static string DbgConfig { get; private set; }

        public static NotifyIcon TrayIcon;
        public static ContextMenuStrip TrayMenu;
        public static SettingsForm SettingsWin;
        private static Icon _cachedIcon;
        private static Icon _cachedSmallIcon;
        private static TrayListenerWindow _listenerWindow;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private static System.Threading.Mutex _singleInstanceMutex;

        [STAThread]
        public static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => { /* suppress crash dialog */ };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { /* suppress crash dialog */ };

            bool createdNew;
            _singleInstanceMutex = new System.Threading.Mutex(true, "Global\\Aislence_SingleInstance_Mutex", out createdNew);
            if (!createdNew)
            {
                if (args.Length > 0 && (args[0] == "--open-settings" || args[0] == "/settings"))
                {
                    uint msg = TrayListenerWindow.WM_AISLENCE_OPEN_SETTINGS;
                    if (msg != 0)
                    {
                        PostMessage((IntPtr)0xFFFF /* HWND_BROADCAST */, msg, IntPtr.Zero, IntPtr.Zero);
                    }
                }
                return;
            }

            EnableHighDpi();
            EnsureDefaultDesktop();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            InitPaths();
            ResolveWindhawkConflicts();
            EnsureDwmBlurGlassRunning();
            AutoSyncWallpaperAndThemeColors();
            FixBlackFolderThumbnails();
            SymbolManager.CheckAndUpdateSymbolsAsync();

            _listenerWindow = new TrayListenerWindow();
            SetupTray();
            MacCaptionManager.Init();

            if (args.Length > 0 && (args[0] == "--open-settings" || args[0] == "/settings"))
            {
                ShowSettings();
            }

            Application.Run(new ApplicationContext());
        }

        public static void InitPaths()
        {
            AppDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');

            if (!File.Exists(Path.Combine(AppDir, "ExplorerBlurMica", "ExplorerBlurMica.dll")))
            {
                if (Directory.Exists(@"C:\Aislence\ExplorerBlurMica"))
                    AppDir = @"C:\Aislence";
                else if (Directory.Exists(@"C:\AeroMicaGlass\ExplorerBlurMica"))
                    AppDir = @"C:\AeroMicaGlass";
            }

            EbmDir = Path.Combine(AppDir, "ExplorerBlurMica");
            EbmDll = Path.Combine(EbmDir, "ExplorerBlurMica.dll");
            EbmConfig = Path.Combine(EbmDir, "config.ini");

            DbgDir = Path.Combine(AppDir, "DWMBlurGlass");
            DbgExe = Path.Combine(DbgDir, "DWMBlurGlass.exe");
            DbgConfig = Path.Combine(DbgDir, "data", "config.ini");
        }

        public static void ResolveWindhawkConflicts()
        {
            string[] modKeys = new string[] {
                @"SOFTWARE\Windhawk\Engine\Mods\windows-11-taskbar-styler\Settings",
                @"SOFTWARE\Windhawk\Engine\Mods\windows-11-file-explorer-styler\Settings"
            };
            foreach (string subkey in modKeys)
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(subkey, true))
                    {
                        if (k != null)
                        {
                            object cur = k.GetValue("xamlDiagnosticsHandling");
                            if (cur == null || !cur.ToString().Equals("allow", StringComparison.OrdinalIgnoreCase))
                            {
                                k.SetValue("xamlDiagnosticsHandling", "allow", RegistryValueKind.String);
                            }
                        }
                    }
                }
                catch { }
            }
        }

        public static Icon GetAppIcon()
        {
            if (_cachedIcon == null)
            {
                try
                {
                    string[] iconCandidates = new string[] {
                        Path.Combine(AppDir, "assets", "aislence.ico"),
                        Path.Combine(AppDir, "aislence.ico"),
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "aislence.ico"),
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "aislence.ico"),
                        @"C:\Aislence\aislence.ico",
                        @"C:\AeroMicaGlass\aislence.ico"
                    };
                    foreach (string icoPath in iconCandidates)
                    {
                        if (File.Exists(icoPath))
                        {
                            _cachedIcon = new Icon(icoPath, 256, 256);
                            return _cachedIcon;
                        }
                    }
                    _cachedIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                }
                catch
                {
                    _cachedIcon = SystemIcons.Application;
                }
            }
            return _cachedIcon;
        }

        public static Icon GetSmallIcon()
        {
            if (_cachedSmallIcon == null)
            {
                try
                {
                    int w = SystemInformation.SmallIconSize.Width;
                    int h = SystemInformation.SmallIconSize.Height;
                    string[] smallCandidates = new string[] {
                        Path.Combine(AppDir, "assets", "aislence.ico"),
                        Path.Combine(AppDir, "aislence.ico"),
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "aislence.ico"),
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "aislence.ico"),
                        @"C:\Aislence\aislence.ico",
                        @"C:\AeroMicaGlass\aislence.ico"
                    };
                    foreach (string icoPath in smallCandidates)
                    {
                        if (File.Exists(icoPath))
                        {
                            _cachedSmallIcon = new Icon(icoPath, w, h);
                            return _cachedSmallIcon;
                        }
                    }
                    _cachedSmallIcon = new Icon(GetAppIcon(), w, h);
                }
                catch
                {
                    _cachedSmallIcon = SystemIcons.Application;
                }
            }
            return _cachedSmallIcon;
        }

        public static void ClearNotifyIconSettingsCache()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings", true))
                {
                    if (k != null)
                    {
                        System.Collections.Generic.List<string> toDel = new System.Collections.Generic.List<string>();
                        foreach (string sub in k.GetSubKeyNames())
                        {
                            using (RegistryKey subk = k.OpenSubKey(sub))
                            {
                                if (subk != null)
                                {
                                    object v = subk.GetValue("ExecutablePath");
                                    if (v != null)
                                    {
                                        string pathStr = v.ToString().ToLowerInvariant();
                                        if (pathStr.Contains("aislence") || pathStr.Contains("aeromicaglass"))
                                        {
                                            toDel.Add(sub);
                                        }
                                    }
                                }
                            }
                        }
                        foreach (string sub in toDel)
                        {
                            try { k.DeleteSubKeyTree(sub); } catch { }
                        }
                    }
                }
            }
            catch { }
        }

        public static void SetupTray()
        {
            ClearNotifyIconSettingsCache();
            TrayMenu = new ContextMenuStrip();
            TrayMenu.ShowImageMargin = true;
            TrayMenu.ShowCheckMargin = true;
            TrayMenu.Renderer = new ModernGlassMenuRenderer();
            TrayMenu.Font = new Font("Segoe UI", 9.5f);

            TrayIcon = new NotifyIcon();
            TrayIcon.Icon = GetSmallIcon();
            TrayIcon.Text = "Aislence - macOS Frosted Mica Glass";
            TrayIcon.Visible = true;

            TrayIcon.DoubleClick += (s, e) => ShowSettings();
            RebuildMenu();
            TrayIcon.ContextMenuStrip = TrayMenu;

            try
            {
                TrayIcon.BalloonTipTitle = "Aislence Active";
                TrayIcon.BalloonTipText = "Running in system tray. Double-click or right-click to configure glass.";
                TrayIcon.BalloonTipIcon = ToolTipIcon.Info;
                TrayIcon.ShowBalloonTip(2500);
            }
            catch { }
        }

        public static void RebuildMenu()
        {
            TrayMenu.Items.Clear();

            ToolStripMenuItem titleItem = new ToolStripMenuItem("Aislence  \u25CF  Active");
            titleItem.Font = new Font("Segoe UI Semibold", 10f);
            titleItem.ForeColor = Color.FromArgb(56, 225, 255);
            titleItem.BackColor = Color.FromArgb(20, 24, 34);
            TrayMenu.Items.Add(titleItem);

            TrayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem openExp = new ToolStripMenuItem("Open File Explorer", null, (s, e) => OpenExplorer());
            openExp.Font = new Font("Segoe UI Semibold", 9.5f);
            TrayMenu.Items.Add(openExp);

            ToolStripMenuItem toggleTrans = new ToolStripMenuItem("Explorer Translucency", null, (s, e) => {
                bool newState = !IsTranslucencyEnabled();
                SetTranslucency(newState);
                RebuildMenu();
                RestartExplorer();
            });
            toggleTrans.Checked = IsTranslucencyEnabled();
            TrayMenu.Items.Add(toggleTrans);

            ToolStripMenuItem toggleMacBtn = new ToolStripMenuItem("macOS Traffic Light Buttons", null, (s, e) => {
                MacCaptionManager.Enabled = !MacCaptionManager.Enabled;
                RebuildMenu();
            });
            toggleMacBtn.Checked = MacCaptionManager.Enabled;
            TrayMenu.Items.Add(toggleMacBtn);

            // Material Submenu
            string curEffect = ReadEbmEffect();
            ToolStripMenuItem matMenu = new ToolStripMenuItem("Backdrop Material");
            ToolStripDropDownMenu matDrop = matMenu.DropDown as ToolStripDropDownMenu;
            if (matDrop != null)
            {
                matDrop.Renderer = new ModernGlassMenuRenderer();
                matDrop.ShowImageMargin = true;
                matDrop.ShowCheckMargin = true;
            }
            
            Action<string> setMat = (eff) => {
                WriteEbmEffect(eff);
                RebuildMenu();
                RestartExplorer();
            };

            ToolStripMenuItem m1 = new ToolStripMenuItem("Mica (Smooth Frosted)", null, (s, e) => setMat("2")) { Checked = (curEffect == "2") };
            ToolStripMenuItem m2 = new ToolStripMenuItem("MicaAlt (Deep Tabbed)", null, (s, e) => setMat("4")) { Checked = (curEffect == "4") };
            ToolStripMenuItem m3 = new ToolStripMenuItem("Fluent Acrylic (Soft Blur)", null, (s, e) => setMat("1")) { Checked = (curEffect == "1") };
            ToolStripMenuItem m4 = new ToolStripMenuItem("Clear Glass (Pure Crystal)", null, (s, e) => setMat("3")) { Checked = (curEffect == "3") };

            matMenu.DropDownItems.AddRange(new ToolStripItem[] { m1, m2, m3, m4 });
            TrayMenu.Items.Add(matMenu);

            // Opacity Submenu
            EbmSettings curCfg = ReadEbmFullConfig();
            ToolStripMenuItem opacMenu = new ToolStripMenuItem("Frosted Opacity");
            ToolStripDropDownMenu opacDrop = opacMenu.DropDown as ToolStripDropDownMenu;
            if (opacDrop != null)
            {
                opacDrop.Renderer = new ModernGlassMenuRenderer();
                opacDrop.ShowImageMargin = true;
                opacDrop.ShowCheckMargin = true;
            }

            Action<int> setAlpha = (a) => {
                EbmSettings s = ReadEbmFullConfig();
                s.DarkAlpha = a;
                WriteEbmFullConfig(s);
                RebuildMenu();
                RestartExplorer();
            };

            ToolStripMenuItem o1 = new ToolStripMenuItem("Deep Frost (140)", null, (s, e) => setAlpha(140)) { Checked = (curCfg.DarkAlpha >= 130 && curCfg.DarkAlpha <= 150) };
            ToolStripMenuItem o2 = new ToolStripMenuItem("Balanced Frost (100)", null, (s, e) => setAlpha(100)) { Checked = (curCfg.DarkAlpha >= 90 && curCfg.DarkAlpha <= 110) };
            ToolStripMenuItem o3 = new ToolStripMenuItem("Light Diffusion (60)", null, (s, e) => setAlpha(60)) { Checked = (curCfg.DarkAlpha >= 50 && curCfg.DarkAlpha <= 70) };
            ToolStripMenuItem o4 = new ToolStripMenuItem("Pure Glass (0)", null, (s, e) => setAlpha(0)) { Checked = (curCfg.DarkAlpha == 0) };

            opacMenu.DropDownItems.AddRange(new ToolStripItem[] { o1, o2, o3, o4 });
            TrayMenu.Items.Add(opacMenu);

            // Accent Color Toggle
            bool useAccent = GetUseAccentColor();
            ToolStripMenuItem accentItem = new ToolStripMenuItem("Windows Accent Tint", null, (s, e) => {
                SetUseAccentColor(!useAccent);
                RebuildMenu();
            });
            accentItem.Checked = useAccent;
            TrayMenu.Items.Add(accentItem);

            TrayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem settingsItem = new ToolStripMenuItem("Control Center & Settings...", null, (s, e) => ShowSettings());
            settingsItem.Font = new Font("Segoe UI Semibold", 9.5f);
            settingsItem.ForeColor = Color.FromArgb(160, 140, 255);
            TrayMenu.Items.Add(settingsItem);

            TrayMenu.Items.Add(new ToolStripMenuItem("Restart File Explorer", null, (s, e) => RestartExplorer()));
            TrayMenu.Items.Add(new ToolStripMenuItem("Fix Folder Thumbnails", null, (s, e) => FixBlackFolderThumbnails()));

            ToolStripMenuItem startupItem = new ToolStripMenuItem("Start with Windows", null, (s, e) => {
                SetStartupEnabled(!IsStartupEnabled());
                RebuildMenu();
            });
            startupItem.Checked = IsStartupEnabled();
            TrayMenu.Items.Add(startupItem);

            TrayMenu.Items.Add(new ToolStripSeparator());

            TrayMenu.Items.Add(new ToolStripMenuItem("Exit", null, (s, e) => {
                TrayIcon.Visible = false;
                Application.Exit();
            }));
        }

        public static bool IsTranslucencyEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Drive\shellex\FolderExtensions\" + Clsid))
                {
                    if (k != null)
                    {
                        object val = k.GetValue("DriveMask");
                        if (val is int && ((int)val) == 0xFF) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static void SetTranslucency(bool enable)
        {
            try
            {
                if (enable)
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\CLSID\" + Clsid))
                    {
                        k.SetValue("", "ExplorerBlurMica");
                    }
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\CLSID\" + Clsid + @"\InprocServer32"))
                    {
                        k.SetValue("", EbmDll);
                        k.SetValue("ThreadingModel", "Apartment");
                    }
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Drive\shellex\FolderExtensions\" + Clsid))
                    {
                        k.SetValue("DriveMask", 0xFF, RegistryValueKind.DWord);
                    }
                }
                else
                {
                    try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Drive\shellex\FolderExtensions\" + Clsid); } catch { }
                }

                try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Directory\shellex\FolderExtensions\" + Clsid); } catch { }
                try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Folder\shellex\FolderExtensions\" + Clsid); } catch { }
            }
            catch { }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Aislence.lnk");
                return File.Exists(lnk);
            }
            catch { return false; }
        }

        public static void SetStartupEnabled(bool enable)
        {
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Aislence.lnk");
                if (enable)
                {
                    Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                    if (shellType != null)
                    {
                        dynamic shell = Activator.CreateInstance(shellType);
                        dynamic shortcut = shell.CreateShortcut(lnk);
                        shortcut.TargetPath = Application.ExecutablePath;
                        shortcut.WorkingDirectory = AppDir;
                        shortcut.Description = "Aislence Tray Engine";
                        shortcut.Save();
                    }
                }
                else
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
            }
            catch { }
        }

        public static string ReadEbmEffect()
        {
            if (File.Exists(EbmConfig))
            {
                try
                {
                    string[] lines = File.ReadAllLines(EbmConfig);
                    bool inConfig = false;
                    foreach (string l in lines)
                    {
                        string t = l.Trim();
                        if (t.StartsWith("[") && t.EndsWith("]"))
                        {
                            inConfig = (t.ToLower() == "[config]");
                        }
                        else if (inConfig && t.StartsWith("effect=", StringComparison.OrdinalIgnoreCase))
                        {
                            return t.Substring(7).Trim();
                        }
                    }
                }
                catch { }
            }
            return "2";
        }

        public static void WriteEbmEffect(string effectVal)
        {
            EbmSettings s = ReadEbmFullConfig();
            s.Effect = effectVal;
            WriteEbmFullConfig(s);
        }

        public class EbmSettings
        {
            public string Effect = "2";
            public bool ClearAddress = true;
            public bool ClearBarBg = false;
            public bool ClearWinUIBg = true;
            public bool ShowLine = false;
            public int LightAlpha = 200;
            public int DarkAlpha = 120;
            public int DarkR = 0;
            public int DarkG = 0;
            public int DarkB = 0;
        }

        public static EbmSettings ReadEbmFullConfig()
        {
            EbmSettings s = new EbmSettings();
            if (File.Exists(EbmConfig))
            {
                try
                {
                    string[] lines = File.ReadAllLines(EbmConfig);
                    string curSec = "";
                    foreach (string l in lines)
                    {
                        string t = l.Trim();
                        if (t.StartsWith("[") && t.EndsWith("]"))
                        {
                            curSec = t.Substring(1, t.Length - 2).ToLower();
                        }
                        else if (t.Contains("="))
                        {
                            string[] p = t.Split(new char[] { '=' }, 2);
                            string k = p[0].Trim().ToLower();
                            string v = p[1].Trim();
                            if (curSec == "config")
                            {
                                if (k == "effect") s.Effect = v;
                                else if (k == "clearaddress") s.ClearAddress = (v.ToLower() == "true");
                                else if (k == "clearbarbg") s.ClearBarBg = (v.ToLower() == "true");
                                else if (k == "clearwinuibg") s.ClearWinUIBg = (v.ToLower() == "true");
                                else if (k == "showline") s.ShowLine = (v.ToLower() == "true");
                            }
                            else if (curSec == "dark")
                            {
                                if (k == "a") int.TryParse(v, out s.DarkAlpha);
                                else if (k == "r") int.TryParse(v, out s.DarkR);
                                else if (k == "g") int.TryParse(v, out s.DarkG);
                                else if (k == "b") int.TryParse(v, out s.DarkB);
                            }
                            else if (curSec == "light")
                            {
                                if (k == "a") int.TryParse(v, out s.LightAlpha);
                            }
                        }
                    }
                }
                catch { }
            }
            return s;
        }

        public static void WriteEbmFullConfig(EbmSettings s)
        {
            try
            {
                string content = string.Format(
@"[config]
effect={0}
clearAddress={1}
clearBarBg={2}
clearWinUIBg={3}
showLine={4}

[light]
r=255
g=255
b=255
a={5}

[dark]
r={6}
g={7}
b={8}
a={9}
", s.Effect, s.ClearAddress ? "true" : "false", s.ClearBarBg ? "true" : "false", s.ClearWinUIBg ? "true" : "false", s.ShowLine ? "true" : "false", s.LightAlpha, s.DarkR, s.DarkG, s.DarkB, s.DarkAlpha);

                File.WriteAllText(EbmConfig, content);
            }
            catch { }
        }

        public class DwmSettings
        {
            public bool UseAccentColor = false;
            public int BlurAmount = 45;
            public bool Reflection = false;
            public bool HighRefreshRate = true;
            public bool OcclusionCulling = true;
        }

        public static DwmSettings ReadDwmConfig()
        {
            DwmSettings s = new DwmSettings();
            if (File.Exists(DbgConfig))
            {
                try
                {
                    string[] lines = File.ReadAllLines(DbgConfig);
                    foreach (string l in lines)
                    {
                        string line = l.Trim();
                        if (line.Contains("="))
                        {
                            string[] parts = line.Split(new char[] { '=' }, 2);
                            string k = parts[0].Trim();
                            string v = parts[1].Trim();
                            if (k.Equals("useAccentColor", StringComparison.OrdinalIgnoreCase)) s.UseAccentColor = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                            else if (k.Equals("blurAmount", StringComparison.OrdinalIgnoreCase)) {
                                float b;
                                if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b)) s.BlurAmount = (int)b;
                            }
                            else if (k.Equals("reflection", StringComparison.OrdinalIgnoreCase)) s.Reflection = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                            else if (k.Equals("disableFramerateLimit", StringComparison.OrdinalIgnoreCase)) s.HighRefreshRate = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                            else if (k.Equals("occlusionCulling", StringComparison.OrdinalIgnoreCase)) s.OcclusionCulling = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                        }
                    }
                }
                catch { }
            }
            return s;
        }

        public static void WriteDwmConfig(DwmSettings s)
        {
            if (File.Exists(DbgConfig))
            {
                try
                {
                    string[] lines = File.ReadAllLines(DbgConfig);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.StartsWith("useAccentColor=", StringComparison.OrdinalIgnoreCase)) lines[i] = "useAccentColor=" + (s.UseAccentColor ? "true" : "false");
                        else if (line.StartsWith("blurAmount=", StringComparison.OrdinalIgnoreCase)) lines[i] = string.Format(System.Globalization.CultureInfo.InvariantCulture, "blurAmount={0:0.000000}", (float)s.BlurAmount);
                        else if (line.StartsWith("reflection=", StringComparison.OrdinalIgnoreCase)) lines[i] = "reflection=" + (s.Reflection ? "true" : "false");
                        else if (line.StartsWith("disableFramerateLimit=", StringComparison.OrdinalIgnoreCase)) lines[i] = "disableFramerateLimit=" + (s.HighRefreshRate ? "true" : "false");
                        else if (line.StartsWith("occlusionCulling=", StringComparison.OrdinalIgnoreCase)) lines[i] = "occlusionCulling=" + (s.OcclusionCulling ? "true" : "false");
                    }
                    File.WriteAllLines(DbgConfig, lines);
                }
                catch { }
            }
        }

        public static bool IsAppsUseLightTheme()
        {
            try
            {
                object val = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0);
                if (val is int) return ((int)val != 0);
            }
            catch { }
            return false;
        }

        public static float CalculateLuminance(Color c)
        {
            return (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255.0f;
        }

        public static Color GetWindowsAccentColor()
        {
            try
            {
                object val = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null);
                if (val is int)
                {
                    int col = (int)val;
                    byte r = (byte)(col & 0xFF);
                    byte g = (byte)((col >> 8) & 0xFF);
                    byte b = (byte)((col >> 16) & 0xFF);
                    return Color.FromArgb(r, g, b);
                }
            }
            catch { }
            return Color.FromArgb(56, 120, 225);
        }

        public static void AutoSyncWallpaperAndThemeColors()
        {
            try
            {
                Color accent = GetWindowsAccentColor();
                float lum = CalculateLuminance(accent);
                bool lightTheme = IsAppsUseLightTheme();

                EbmSettings es = ReadEbmFullConfig();

                if (lightTheme)
                {
                    es.LightAlpha = 210;
                    es.DarkR = (int)Math.Min(255, 235 * 0.88f + accent.R * 0.12f);
                    es.DarkG = (int)Math.Min(255, 235 * 0.88f + accent.G * 0.12f);
                    es.DarkB = (int)Math.Min(255, 235 * 0.88f + accent.B * 0.12f);
                }
                else
                {
                    // Adaptive Contrast Floor: If backdrop or accent is bright,
                    // enforce alpha >= 195 to guarantee white text contrast (> 7:1)
                    es.DarkAlpha = lum > 0.40f ? 205 : 180;
                    es.DarkR = (int)(accent.R * 0.16f);
                    es.DarkG = (int)(accent.G * 0.16f);
                    es.DarkB = (int)(accent.B * 0.16f);
                }

                WriteEbmFullConfig(es);

                DwmSettings ds = ReadDwmConfig();
                ds.UseAccentColor = true;
                WriteDwmConfig(ds);

                Color titleBg = lightTheme ? Color.FromArgb(242, 242, 242) : Color.FromArgb(28, 28, 30);
                MacCaptionManager.BroadcastTitleBarColor(titleBg);
            }
            catch { }
        }

        public static bool GetUseAccentColor()
        {
            return ReadDwmConfig().UseAccentColor;
        }

        public static void SetUseAccentColor(bool useAccent)
        {
            try
            {
                DwmSettings ds = ReadDwmConfig();
                ds.UseAccentColor = useAccent;
                WriteDwmConfig(ds);

                EbmSettings es = ReadEbmFullConfig();
                if (useAccent)
                {
                    Color c = GetWindowsAccentColor();
                    es.DarkR = c.R;
                    es.DarkG = c.G;
                    es.DarkB = c.B;
                }
                else
                {
                    es.DarkR = 0;
                    es.DarkG = 0;
                    es.DarkB = 0;
                }
                WriteEbmFullConfig(es);
            }
            catch { }
        }

        public static void EnsureDwmBlurGlassRunning()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("DWMBlurGlass");
                if (procs.Length == 0 && File.Exists(DbgExe))
                {
                    Process.Start(new ProcessStartInfo {
                        FileName = "schtasks",
                        Arguments = "/run /tn \"DWMBlurGlass_Extend\"",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
            }
            catch { }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CreateProcess(
            string lpApplicationName, string lpCommandLine, IntPtr lpProcessAttributes,
            IntPtr lpThreadAttributes, bool bInheritHandles, uint dwCreationFlags,
            IntPtr lpEnvironment, string lpCurrentDirectory, ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        public static void StartExplorerOnDefault(string path = null)
        {
            string cmd = @"C:\Windows\explorer.exe" + (string.IsNullOrEmpty(path) ? "" : (" \"" + path + "\""));

            // Tier 1: WMI Win32_Process.Create (Bypasses all Job Objects and attaches directly to interactive user desktop)
            try
            {
                using (var processClass = new System.Management.ManagementClass("Win32_Process"))
                {
                    var inParams = processClass.GetMethodParameters("Create");
                    inParams["CommandLine"] = cmd;
                    var outParams = processClass.InvokeMethod("Create", inParams, null);
                    if (outParams != null && Convert.ToUInt32(outParams["ReturnValue"]) == 0)
                    {
                        return;
                    }
                }
            }
            catch { }

            // Tier 2: CreateProcess with CREATE_BREAKAWAY_FROM_JOB on WinSta0\Default
            try
            {
                STARTUPINFO si = new STARTUPINFO();
                si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
                si.lpDesktop = @"WinSta0\Default";
                PROCESS_INFORMATION pi;
                uint flags = 0x01000000; // CREATE_BREAKAWAY_FROM_JOB
                if (CreateProcess(null, cmd, IntPtr.Zero, IntPtr.Zero, false, flags, IntPtr.Zero, @"C:\Windows", ref si, out pi))
                {
                    CloseHandle(pi.hProcess);
                    CloseHandle(pi.hThread);
                    return;
                }
                if (CreateProcess(null, cmd, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, @"C:\Windows", ref si, out pi))
                {
                    CloseHandle(pi.hProcess);
                    CloseHandle(pi.hThread);
                    return;
                }
            }
            catch { }

            // Tier 3: Process.Start fallback
            try { Process.Start("explorer.exe", string.IsNullOrEmpty(path) ? "" : path); } catch { }
        }

        public static void OpenExplorer()
        {
            StartExplorerOnDefault();
        }

        public static void RestartExplorer()
        {
            try
            {
                Process.Start(new ProcessStartInfo {
                    FileName = "taskkill",
                    Arguments = "/f /im explorer.exe",
                    CreateNoWindow = true,
                    UseShellExecute = false
                }).WaitForExit(3000);
            }
            catch { }
            System.Threading.Thread.Sleep(800);
            StartExplorerOnDefault();
        }

        public static void FixBlackFolderThumbnails()
        {
            try
            {
                // Universal system-wide shell icon and thumbnail cache notification
                SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0x1000 /* SHCNF_FLUSH */, IntPtr.Zero, IntPtr.Zero);
                IntPtr pRoot = Marshal.StringToHGlobalAuto(@"C:\");
                SHChangeNotify(0x00001000, 0x0005, pRoot, IntPtr.Zero);
                Marshal.FreeHGlobal(pRoot);
            }
            catch { }
        }

        public static void ShowSettings()
        {
            if (SettingsWin != null && !SettingsWin.IsDisposed)
            {
                SettingsWin.BringToFront();
                SettingsWin.Activate();
                return;
            }

            SettingsWin = new SettingsForm();
            SettingsWin.Show();
        }
    }

    // Window message hook to handle theme changes, colorization and taskbar creation
    public class TrayListenerWindow : NativeWindow
    {
        public static readonly uint WM_TASKBARCREATED = RegisterWindowMessage("TaskbarCreated");
        public static readonly uint WM_AISLENCE_OPEN_SETTINGS = RegisterWindowMessage("WM_AISLENCE_OPEN_SETTINGS");
        private const int WM_SETTINGCHANGE = 0x001A;
        private const int WM_DWMCOLORIZATIONCOLORCHANGED = 0x0320;
        private const int WM_THEMECHANGED = 0x031A;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern uint RegisterWindowMessage(string lpString);

        public TrayListenerWindow()
        {
            CreateParams cp = new CreateParams();
            CreateHandle(cp);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_TASKBARCREATED && WM_TASKBARCREATED != 0)
            {
                if (Program.TrayIcon != null)
                {
                    Program.TrayIcon.Visible = false;
                    Program.TrayIcon.Icon = Program.GetSmallIcon();
                    Program.TrayIcon.Visible = true;
                }
            }
            else if (m.Msg == WM_AISLENCE_OPEN_SETTINGS && WM_AISLENCE_OPEN_SETTINGS != 0)
            {
                Program.ShowSettings();
            }
            else if (m.Msg == WM_DWMCOLORIZATIONCOLORCHANGED || m.Msg == WM_SETTINGCHANGE || m.Msg == WM_THEMECHANGED)
            {
                Program.AutoSyncWallpaperAndThemeColors();
            }
            base.WndProc(ref m);
        }
    }

    // Modern Curved Glass Context Menu Renderer
    public class ModernGlassMenuRenderer : ToolStripProfessionalRenderer
    {
        public ModernGlassMenuRenderer() : base(new ModernGlassColorTable()) { }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen p = new Pen(Color.FromArgb(45, 52, 70), 1.2f))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawRectangle(p, new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1));
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (e.Item.Selected || e.Item.Pressed)
            {
                Rectangle r = new Rectangle(4, 2, e.Item.Width - 8, e.Item.Height - 4);
                using (GraphicsPath path = UIUtils.GetRoundedRect(r, 6))
                using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(34, 42, 58), Color.FromArgb(28, 34, 48), LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillPath(b, path);
                }
            }
            else
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(16, 18, 25)))
                {
                    e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
                }
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = Color.FromArgb(95, 105, 125);
            }
            else if (e.Item.Selected)
            {
                e.TextColor = Color.FromArgb(56, 225, 255);
            }
            else
            {
                e.TextColor = Color.FromArgb(230, 235, 245);
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            Rectangle rect = new Rectangle(12, e.Item.Height / 2, e.Item.Width - 24, 1);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(32, 38, 52)))
            {
                e.Graphics.FillRectangle(b, rect);
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(Color.FromArgb(56, 225, 255), 2.2f))
            {
                int cx = e.ImageRectangle.X + e.ImageRectangle.Width / 2;
                int cy = e.ImageRectangle.Y + e.ImageRectangle.Height / 2;
                Point[] pts = new Point[] {
                    new Point(cx - 5, cy),
                    new Point(cx - 1, cy + 4),
                    new Point(cx + 6, cy - 4)
                };
                e.Graphics.DrawLines(pen, pts);
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(16, 18, 25)))
            {
                e.Graphics.FillRectangle(b, e.AffectedBounds);
            }
        }
    }

    public class ModernGlassColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(16, 18, 25); } }
        public override Color MenuBorder { get { return Color.FromArgb(45, 52, 70); } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(16, 18, 25); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(16, 18, 25); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(16, 18, 25); } }
        public override Color SeparatorDark { get { return Color.FromArgb(32, 38, 52); } }
        public override Color SeparatorLight { get { return Color.FromArgb(32, 38, 52); } }
    }

    // UI Utilities for Smooth Curves
    public static class UIUtils
    {
        public static GraphicsPath GetRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int d = radius * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // Curved Modern Glass Card Container
    public class GlassCard : Panel
    {
        public int CornerRadius = 14;
        public Color BorderColor = Color.FromArgb(40, 48, 66);
        public Color FillColor = Color.FromArgb(20, 24, 34);

        public GlassCard()
        {
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.BackColor = Color.FromArgb(12, 14, 20);
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (e.Control != null)
            {
                e.Control.BackColor = FillColor;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            Rectangle r = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = UIUtils.GetRoundedRect(r, CornerRadius))
            {
                using (SolidBrush b = new SolidBrush(FillColor))
                {
                    e.Graphics.FillPath(b, path);
                }
                using (Pen p = new Pen(BorderColor, 1.2f))
                {
                    e.Graphics.DrawPath(p, path);
                }
            }
            base.OnPaint(e);
        }
    }

    // Modern Curved Segmented Pill Selector
    public class SegmentedPillBar : Control
    {
        private string[] _items;
        private int _selectedIndex = 0;
        public event EventHandler SelectedIndexChanged;

        public SegmentedPillBar(string[] items)
        {
            _items = items;
            this.BackColor = Color.FromArgb(20, 24, 34);
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI Semibold", 9f);
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set {
                if (_selectedIndex != value && value >= 0 && value < _items.Length) {
                    _selectedIndex = value;
                    this.Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (_items.Length == 0) return;
            int itemW = this.Width / _items.Length;
            int idx = Math.Max(0, Math.Min(_items.Length - 1, e.X / itemW));
            SelectedIndex = idx;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            Rectangle r = new Rectangle(0, 0, this.Width - 1, this.Height - 1);

            using (GraphicsPath bgPath = UIUtils.GetRoundedRect(r, 16))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(14, 17, 24)))
                {
                    e.Graphics.FillPath(b, bgPath);
                }
                using (Pen p = new Pen(Color.FromArgb(36, 44, 60), 1f))
                {
                    e.Graphics.DrawPath(p, bgPath);
                }
            }

            int itemW = this.Width / _items.Length;
            for (int i = 0; i < _items.Length; i++)
            {
                Rectangle pillRect = new Rectangle(i * itemW + 3, 3, itemW - 6, this.Height - 6);
                bool sel = (i == _selectedIndex);

                if (sel)
                {
                    using (GraphicsPath pPath = UIUtils.GetRoundedRect(pillRect, 13))
                    {
                        using (LinearGradientBrush lgb = new LinearGradientBrush(pillRect, Color.FromArgb(30, 52, 78), Color.FromArgb(24, 38, 58), LinearGradientMode.Vertical))
                        {
                            e.Graphics.FillPath(lgb, pPath);
                        }
                        using (Pen p = new Pen(Color.FromArgb(56, 225, 255), 1.3f))
                        {
                            e.Graphics.DrawPath(p, pPath);
                        }
                    }
                }

                Color textColor = sel ? Color.FromArgb(56, 225, 255) : Color.FromArgb(145, 160, 185);
                TextRenderer.DrawText(e.Graphics, _items[i], this.Font, pillRect, textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // Modern Curved Fluent Style Toggle Switch
    public class CurvedToggleSwitch : Control
    {
        private bool _checked = false;
        public string Title = "";
        public string Subtitle = "";
        public event EventHandler CheckedChanged;

        public CurvedToggleSwitch(string title, string subtitle, bool initialChecked)
        {
            this.Title = title;
            this.Subtitle = subtitle;
            this._checked = initialChecked;
            this.BackColor = Color.FromArgb(20, 24, 34);
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get { return _checked; }
            set {
                if (_checked != value) {
                    _checked = value;
                    this.Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            int swW = 44;
            int swH = 22;
            int swX = this.Width - swW - 10;
            int swY = (this.Height - swH) / 2;
            Rectangle swRect = new Rectangle(swX, swY, swW, swH);

            // Text layout
            Rectangle titleRect = new Rectangle(12, 4, swX - 20, 18);
            using (Font fTitle = new Font("Segoe UI Semibold", 9.2f))
            {
                TextRenderer.DrawText(e.Graphics, this.Title, fTitle, titleRect, Color.FromArgb(230, 235, 248),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            if (!string.IsNullOrEmpty(this.Subtitle))
            {
                Rectangle subRect = new Rectangle(12, 22, swX - 20, 16);
                using (Font fSub = new Font("Segoe UI", 8.2f))
                {
                    TextRenderer.DrawText(e.Graphics, this.Subtitle, fSub, subRect, Color.FromArgb(135, 148, 172),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }

            // Pill toggle background
            using (GraphicsPath pillPath = UIUtils.GetRoundedRect(swRect, swH / 2))
            {
                if (_checked)
                {
                    using (LinearGradientBrush b = new LinearGradientBrush(swRect, Color.FromArgb(56, 225, 255), Color.FromArgb(110, 140, 255), LinearGradientMode.Horizontal))
                    {
                        e.Graphics.FillPath(b, pillPath);
                    }
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(32, 38, 54)))
                    {
                        e.Graphics.FillPath(b, pillPath);
                    }
                    using (Pen p = new Pen(Color.FromArgb(54, 64, 88), 1.2f))
                    {
                        e.Graphics.DrawPath(p, pillPath);
                    }
                }
            }

            // Circular thumb
            int thumbD = swH - 6;
            int thumbX = _checked ? (swX + swW - thumbD - 3) : (swX + 3);
            int thumbY = swY + 3;
            Rectangle thumbRect = new Rectangle(thumbX, thumbY, thumbD, thumbD);

            using (SolidBrush bThumb = new SolidBrush(_checked ? Color.FromArgb(12, 16, 24) : Color.FromArgb(180, 195, 220)))
            {
                e.Graphics.FillEllipse(bThumb, thumbRect);
            }
        }
    }

    // Modern Curved Slider with Glowing Thumb
    public class CurvedSlider : Control
    {
        private int _min = 0;
        private int _max = 255;
        private int _value = 120;
        private bool _isDragging = false;
        public event EventHandler ValueChanged;

        public CurvedSlider(int min, int max, int value)
        {
            _min = min;
            _max = max;
            _value = Math.Max(min, Math.Min(max, value));
            this.BackColor = Color.FromArgb(20, 24, 34);
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.Cursor = Cursors.Hand;
        }

        public int Value
        {
            get { return _value; }
            set {
                int newVal = Math.Max(_min, Math.Min(_max, value));
                if (_value != newVal) {
                    _value = newVal;
                    this.Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _isDragging = true;
            UpdateFromMouse(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging) UpdateFromMouse(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isDragging = false;
        }

        private void UpdateFromMouse(int mouseX)
        {
            int pad = 12;
            int trackW = this.Width - (pad * 2);
            if (trackW <= 0) return;
            float ratio = (float)(mouseX - pad) / trackW;
            ratio = Math.Max(0f, Math.Min(1f, ratio));
            Value = _min + (int)(ratio * (_max - _min));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            int pad = 12;
            int trackH = 6;
            int trackW = this.Width - (pad * 2);
            int trackY = (this.Height - trackH) / 2;
            Rectangle bgTrack = new Rectangle(pad, trackY, trackW, trackH);

            using (GraphicsPath bgPath = UIUtils.GetRoundedRect(bgTrack, 3))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(32, 38, 52)))
            {
                e.Graphics.FillPath(b, bgPath);
            }

            float ratio = (float)(_value - _min) / (_max - _min);
            int fillW = Math.Max(6, (int)(ratio * trackW));
            Rectangle fillTrack = new Rectangle(pad, trackY, fillW, trackH);

            using (GraphicsPath fillPath = UIUtils.GetRoundedRect(fillTrack, 3))
            using (LinearGradientBrush lgb = new LinearGradientBrush(bgTrack, Color.FromArgb(56, 225, 255), Color.FromArgb(140, 92, 255), LinearGradientMode.Horizontal))
            {
                e.Graphics.FillPath(lgb, fillPath);
            }

            int knobD = 18;
            int knobX = pad + (int)(ratio * trackW) - (knobD / 2);
            int knobY = (this.Height - knobD) / 2;
            Rectangle knobRect = new Rectangle(knobX, knobY, knobD, knobD);

            using (SolidBrush bGlow = new SolidBrush(Color.FromArgb(70, 56, 225, 255)))
            {
                e.Graphics.FillEllipse(bGlow, new Rectangle(knobX - 3, knobY - 3, knobD + 6, knobD + 6));
            }
            using (SolidBrush bKnob = new SolidBrush(Color.White))
            {
                e.Graphics.FillEllipse(bKnob, knobRect);
            }
            using (SolidBrush bCenter = new SolidBrush(Color.FromArgb(56, 225, 255)))
            {
                e.Graphics.FillEllipse(bCenter, new Rectangle(knobX + 5, knobY + 5, knobD - 10, knobD - 10));
            }
        }
    }

    // Modern Curved Navigation Tab Bar
    public class CurvedNavTabBar : Control
    {
        private string[] _tabs = new string[] { "Material & Tint", "Explorer Layout", "DWM Glass Engine" };
        private int _selectedTab = 0;
        public event EventHandler TabChanged;

        public CurvedNavTabBar()
        {
            this.BackColor = Color.FromArgb(12, 14, 20);
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI Semibold", 9.5f);
        }

        public int SelectedTab
        {
            get { return _selectedTab; }
            set {
                if (_selectedTab != value && value >= 0 && value < _tabs.Length) {
                    _selectedTab = value;
                    this.Invalidate();
                    if (TabChanged != null) TabChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int tabW = this.Width / _tabs.Length;
            int idx = Math.Max(0, Math.Min(_tabs.Length - 1, e.X / tabW));
            SelectedTab = idx;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            Rectangle r = new Rectangle(0, 0, this.Width - 1, this.Height - 1);

            using (GraphicsPath path = UIUtils.GetRoundedRect(r, 16))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(16, 20, 28)))
                {
                    e.Graphics.FillPath(b, path);
                }
                using (Pen p = new Pen(Color.FromArgb(36, 44, 60), 1f))
                {
                    e.Graphics.DrawPath(p, path);
                }
            }

            int tabW = this.Width / _tabs.Length;
            for (int i = 0; i < _tabs.Length; i++)
            {
                Rectangle pillRect = new Rectangle(i * tabW + 3, 3, tabW - 6, this.Height - 6);
                bool sel = (i == _selectedTab);

                if (sel)
                {
                    using (GraphicsPath pPath = UIUtils.GetRoundedRect(pillRect, 13))
                    {
                        using (LinearGradientBrush lgb = new LinearGradientBrush(pillRect, Color.FromArgb(32, 42, 60), Color.FromArgb(24, 32, 46), LinearGradientMode.Vertical))
                        {
                            e.Graphics.FillPath(lgb, pPath);
                        }
                        using (Pen p = new Pen(Color.FromArgb(56, 225, 255), 1.2f))
                        {
                            e.Graphics.DrawPath(p, pPath);
                        }
                    }
                }

                Color textCol = sel ? Color.FromArgb(56, 225, 255) : Color.FromArgb(140, 155, 180);
                TextRenderer.DrawText(e.Graphics, _tabs[i], this.Font, pillRect, textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // Modern Curved Action Pill Button
    public class CurvedPillButton : Control
    {
        public bool IsPrimary = false;
        private bool _isHover = false;

        public CurvedPillButton(string text, bool primary, Color parentBack)
        {
            this.Text = text;
            this.IsPrimary = primary;
            this.BackColor = parentBack;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI Semibold", 9.5f);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHover = true; this.Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHover = false; this.Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            Rectangle r = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            int radius = this.Height / 2;

            using (GraphicsPath path = UIUtils.GetRoundedRect(r, radius))
            {
                if (IsPrimary)
                {
                    Color c1 = _isHover ? Color.FromArgb(70, 235, 255) : Color.FromArgb(56, 225, 255);
                    Color c2 = _isHover ? Color.FromArgb(110, 155, 255) : Color.FromArgb(92, 140, 255);
                    using (LinearGradientBrush b = new LinearGradientBrush(r, c1, c2, LinearGradientMode.Horizontal))
                    {
                        e.Graphics.FillPath(b, path);
                    }
                    TextRenderer.DrawText(e.Graphics, this.Text, this.Font, r, Color.FromArgb(10, 14, 22),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                else
                {
                    Color fill = _isHover ? Color.FromArgb(32, 40, 56) : Color.FromArgb(22, 28, 40);
                    using (SolidBrush b = new SolidBrush(fill))
                    {
                        e.Graphics.FillPath(b, path);
                    }
                    using (Pen p = new Pen(_isHover ? Color.FromArgb(60, 75, 105) : Color.FromArgb(42, 52, 74), 1.2f))
                    {
                        e.Graphics.DrawPath(p, path);
                    }
                    TextRenderer.DrawText(e.Graphics, this.Text, this.Font, r, Color.FromArgb(220, 230, 245),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
        }
    }

    // MAIN REDESIGNED CONTROL CENTER SETTINGS FORM
    public class SettingsForm : Form
    {
        public CurvedNavTabBar TabBar;
        public Panel PageContainer;
        public Panel Page1;
        public Panel Page2;
        public Panel Page3;

        // Page 1 Controls
        public SegmentedPillBar MatSelector;
        public CurvedSlider DarkAlphaSlider;
        public Label LblDarkValBadge;
        public CurvedSlider LightAlphaSlider;
        public Label LblLightValBadge;
        public CurvedToggleSwitch SwAccentColor;

        // Page 2 Controls
        public CurvedToggleSwitch SwMacButtons;
        public SegmentedPillBar PillMacPos;
        public CurvedToggleSwitch SwMacEdges;
        public CurvedToggleSwitch SwWinUI;
        public CurvedToggleSwitch SwAddress;
        public CurvedToggleSwitch SwLine;
        public CurvedToggleSwitch SwBar;
        public CurvedToggleSwitch SwStartup;

        // Page 3 Controls
        public CurvedSlider BlurSlider;
        public Label LblBlurBadge;
        public CurvedToggleSwitch SwGlare;
        public CurvedToggleSwitch SwFramerate;
        public CurvedToggleSwitch SwOcclusion;

        public SettingsForm()
        {
            this.Text = "Aislence Control Center";
            this.Size = new Size(600, 710);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(12, 14, 20);
            this.ForeColor = Color.White;
            this.Font = new Font("Segoe UI", 9f);
            this.Icon = Program.GetAppIcon();

            // Enable Windows 11 Dark Mode, Acrylic Translucent Backdrop, and Rounded Corners
            int dark = 1;
            Program.DwmSetWindowAttribute(this.Handle, 20, ref dark, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
            
            int backdrop = 3; // 3 = Acrylic, 2 = Mica
            Program.DwmSetWindowAttribute(this.Handle, 38, ref backdrop, sizeof(int)); // DWMWA_SYSTEMBACKDROP_TYPE

            int corner = 2; // 2 = DWMWCP_ROUND
            Program.DwmSetWindowAttribute(this.Handle, 33, ref corner, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE

            this.Opacity = 0.96;

            BuildAestheticUi();
        }

        private void BuildAestheticUi()
        {
            // 1. Header Banner
            Panel hdr = new Panel { Location = new Point(0, 0), Size = new Size(600, 78), BackColor = Color.FromArgb(16, 19, 28) };
            hdr.Paint += (s, e) => {
                using (Pen p = new Pen(Color.FromArgb(32, 38, 54), 1f))
                {
                    e.Graphics.DrawLine(p, 0, 77, 600, 77);
                }
            };
            this.Controls.Add(hdr);

            PictureBox pbIcon = new PictureBox {
                Location = new Point(20, 14),
                Size = new Size(50, 50),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };
            try {
                string png = Path.Combine(Program.AppDir, "cyber_a_preview.png");
                if (File.Exists(png)) pbIcon.Image = Image.FromFile(png);
                else {
                    string scrPng = Path.Combine(Program.AppDir, "cyber_a_preview.png");
                    if (File.Exists(scrPng)) pbIcon.Image = Image.FromFile(scrPng);
                    else pbIcon.Image = Program.GetAppIcon().ToBitmap();
                }
            } catch { }
            hdr.Controls.Add(pbIcon);

            Label title = new Label {
                Text = "Aislence",
                Font = new Font("Segoe UI Semibold", 14f),
                ForeColor = Color.FromArgb(240, 245, 255),
                Location = new Point(80, 16),
                AutoSize = true,
                UseMnemonic = false
            };
            hdr.Controls.Add(title);

            Label subtitle = new Label {
                Text = "Fluid Windows 11 Translucency & Frosted Glass Subsystem",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(135, 150, 175),
                Location = new Point(82, 43),
                AutoSize = true,
                UseMnemonic = false
            };
            hdr.Controls.Add(subtitle);

            // 2. Floating Capsule Tab Bar
            TabBar = new CurvedNavTabBar {
                Location = new Point(20, 90),
                Size = new Size(544, 38)
            };
            TabBar.TabChanged += (s, e) => SwitchPage(TabBar.SelectedTab);
            this.Controls.Add(TabBar);

            // 3. Page Container
            PageContainer = new Panel {
                Location = new Point(20, 136),
                Size = new Size(544, 490),
                BackColor = Color.Transparent
            };
            this.Controls.Add(PageContainer);

            Program.EbmSettings cfg = Program.ReadEbmFullConfig();
            Program.DwmSettings dwmCfg = Program.ReadDwmConfig();

            // ================= PAGE 1: Material & Tint =================
            Page1 = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            PageContainer.Controls.Add(Page1);

            // Card 1: Material Engine Selector
            GlassCard cardMat = new GlassCard {
                Location = new Point(0, 0),
                Size = new Size(544, 98)
            };
            Page1.Controls.Add(cardMat);

            Label lblMatTitle = new Label {
                Text = "Backdrop Compositor Material",
                Font = new Font("Segoe UI Semibold", 10f),
                ForeColor = Color.FromArgb(56, 225, 255),
                Location = new Point(16, 10),
                AutoSize = true,
                UseMnemonic = false
            };
            cardMat.Controls.Add(lblMatTitle);

            Label lblMatDesc = new Label {
                Text = "Select your preferred real-time glass diffusion shader",
                Font = new Font("Segoe UI", 8.3f),
                ForeColor = Color.FromArgb(130, 142, 165),
                Location = new Point(17, 30),
                AutoSize = true,
                UseMnemonic = false
            };
            cardMat.Controls.Add(lblMatDesc);

            string[] matNames = new string[] { "Mica (Frosted)", "MicaAlt (Tabbed)", "Acrylic (Blur)", "Clear Glass" };
            MatSelector = new SegmentedPillBar(matNames) {
                Location = new Point(16, 52),
                Size = new Size(512, 34)
            };
            int initialMatIdx = 0;
            if (cfg.Effect == "4") initialMatIdx = 1;
            else if (cfg.Effect == "1") initialMatIdx = 2;
            else if (cfg.Effect == "3") initialMatIdx = 3;
            MatSelector.SelectedIndex = initialMatIdx;
            cardMat.Controls.Add(MatSelector);

            // Card 2: Frosted Diffusion & Opacity
            GlassCard cardAlpha = new GlassCard {
                Location = new Point(0, 108),
                Size = new Size(544, 315)
            };
            Page1.Controls.Add(cardAlpha);

            Label lblAlphaTitle = new Label {
                Text = "Frosted Diffusion & Tint Controls",
                Font = new Font("Segoe UI Semibold", 10f),
                ForeColor = Color.FromArgb(56, 225, 255),
                Location = new Point(16, 10),
                AutoSize = true,
                UseMnemonic = false
            };
            cardAlpha.Controls.Add(lblAlphaTitle);

            // Dark Frosted Alpha Slider
            Label lblDarkHdr = new Label {
                Text = "Dark Frosted Diffusion Layer (Alpha):",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(220, 228, 242),
                Location = new Point(16, 34),
                AutoSize = true,
                UseMnemonic = false
            };
            cardAlpha.Controls.Add(lblDarkHdr);

            LblDarkValBadge = new Label {
                Text = string.Format("{0} \u2022 {1}", cfg.DarkAlpha, cfg.DarkAlpha > 90 ? "Frosted Glass" : "High Reflection"),
                Font = new Font("Segoe UI Semibold", 8.8f),
                ForeColor = Color.FromArgb(56, 225, 255),
                Location = new Point(340, 34),
                AutoSize = true,
                UseMnemonic = false
            };
            cardAlpha.Controls.Add(LblDarkValBadge);

            DarkAlphaSlider = new CurvedSlider(0, 255, cfg.DarkAlpha) {
                Location = new Point(16, 54),
                Size = new Size(512, 26)
            };
            DarkAlphaSlider.ValueChanged += (s, e) => {
                LblDarkValBadge.Text = string.Format("{0} \u2022 {1}", DarkAlphaSlider.Value, DarkAlphaSlider.Value > 90 ? "Frosted Glass" : "High Reflection");
            };
            cardAlpha.Controls.Add(DarkAlphaSlider);

            // Light Alpha Slider
            Label lblLightHdr = new Label {
                Text = "Light Mode Tint Diffusion:",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(220, 228, 242),
                Location = new Point(16, 88),
                AutoSize = true,
                UseMnemonic = false
            };
            cardAlpha.Controls.Add(lblLightHdr);

            LblLightValBadge = new Label {
                Text = string.Format("{0}", cfg.LightAlpha),
                Font = new Font("Segoe UI Semibold", 8.8f),
                ForeColor = Color.FromArgb(160, 140, 255),
                Location = new Point(480, 88),
                AutoSize = true,
                UseMnemonic = false
            };
            cardAlpha.Controls.Add(LblLightValBadge);

            LightAlphaSlider = new CurvedSlider(0, 255, cfg.LightAlpha) {
                Location = new Point(16, 108),
                Size = new Size(512, 26)
            };
            LightAlphaSlider.ValueChanged += (s, e) => {
                LblLightValBadge.Text = string.Format("{0}", LightAlphaSlider.Value);
            };
            cardAlpha.Controls.Add(LightAlphaSlider);

            // System Accent Tint vs Neutral Frosted Toggle
            SwAccentColor = new CurvedToggleSwitch("Windows System Accent Color Tint", "Infuses system accent color into glass (off = pure neutral effect)", dwmCfg.UseAccentColor) {
                Location = new Point(16, 142),
                Size = new Size(512, 42)
            };
            cardAlpha.Controls.Add(SwAccentColor);

            // Quick Presets Pills
            Label lblPresetsHdr = new Label {
                Text = "Curated Glass Presets:",
                Font = new Font("Segoe UI Semibold", 8.8f),
                ForeColor = Color.FromArgb(135, 148, 172),
                BackColor = Color.FromArgb(20, 24, 34),
                Location = new Point(16, 192),
                AutoSize = true,
                UseMnemonic = false
            };
            cardAlpha.Controls.Add(lblPresetsHdr);

            CurvedPillButton pFrost = new CurvedPillButton("Cyber Frost (120)", false, Color.FromArgb(20, 24, 34)) {
                Location = new Point(16, 216),
                Size = new Size(160, 34)
            };
            pFrost.Click += (s, e) => { MatSelector.SelectedIndex = 0; DarkAlphaSlider.Value = 120; };
            cardAlpha.Controls.Add(pFrost);

            CurvedPillButton pAcrylic = new CurvedPillButton("Fluent Acrylic (90)", false, Color.FromArgb(20, 24, 34)) {
                Location = new Point(190, 216),
                Size = new Size(160, 34)
            };
            pAcrylic.Click += (s, e) => { MatSelector.SelectedIndex = 2; DarkAlphaSlider.Value = 90; };
            cardAlpha.Controls.Add(pAcrylic);

            CurvedPillButton pPure = new CurvedPillButton("Pure Glass (0)", false, Color.FromArgb(20, 24, 34)) {
                Location = new Point(364, 216),
                Size = new Size(160, 34)
            };
            pPure.Click += (s, e) => { MatSelector.SelectedIndex = 0; DarkAlphaSlider.Value = 0; };
            cardAlpha.Controls.Add(pPure);


            // ================= PAGE 2: Explorer Layout =================
            Page2 = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Visible = false };
            PageContainer.Controls.Add(Page2);

            GlassCard cardLayout = new GlassCard {
                Location = new Point(0, 0),
                Size = new Size(544, 480)
            };
            Page2.Controls.Add(cardLayout);

            Label lblExpTitle = new Label {
                Text = "File Explorer Interface & macOS Styling",
                Font = new Font("Segoe UI Semibold", 10.5f),
                ForeColor = Color.FromArgb(56, 225, 255),
                Location = new Point(18, 10),
                AutoSize = true,
                UseMnemonic = false
            };
            cardLayout.Controls.Add(lblExpTitle);

            SwMacButtons = new CurvedToggleSwitch("macOS Traffic Light Buttons", "Replaces standard caption controls with Red, Yellow, Green circles", MacCaptionManager.Enabled) {
                Location = new Point(18, 36),
                Size = new Size(508, 42)
            };
            cardLayout.Controls.Add(SwMacButtons);

            string[] posOptions = new string[] { "Top-Right (Windows Layout)", "Top-Left (macOS Layout)" };
            PillMacPos = new SegmentedPillBar(posOptions) {
                Location = new Point(18, 82),
                Size = new Size(508, 32)
            };
            PillMacPos.SelectedIndex = MacCaptionManager.Position;
            cardLayout.Controls.Add(PillMacPos);

            SwMacEdges = new CurvedToggleSwitch("macOS Curved Window Edges", "Applies smooth rounded curvature and sleek borders to Explorer", MacCaptionManager.EdgesEnabled) {
                Location = new Point(18, 118),
                Size = new Size(508, 42)
            };
            cardLayout.Controls.Add(SwMacEdges);

            SwWinUI = new CurvedToggleSwitch("Clear WinUI Modern Background", "Unblocks the modern XAML layer for seamless glass view", cfg.ClearWinUIBg) {
                Location = new Point(18, 164),
                Size = new Size(508, 42)
            };
            cardLayout.Controls.Add(SwWinUI);

            SwAddress = new CurvedToggleSwitch("Translucent Address & Search Bar", "Renders breadcrumbs and address bar in frosted glass", cfg.ClearAddress) {
                Location = new Point(18, 210),
                Size = new Size(508, 42)
            };
            cardLayout.Controls.Add(SwAddress);

            SwLine = new CurvedToggleSwitch("Hide Sidebar Dividing Line", "Creates seamless edge-to-edge flow between navigation and content", !cfg.ShowLine) {
                Location = new Point(18, 256),
                Size = new Size(508, 42)
            };
            cardLayout.Controls.Add(SwLine);

            SwBar = new CurvedToggleSwitch("Translucent Command Bar", "Experimental glass toggle for upper command ribbon", cfg.ClearBarBg) {
                Location = new Point(18, 302),
                Size = new Size(508, 42)
            };
            cardLayout.Controls.Add(SwBar);

            SwStartup = new CurvedToggleSwitch("Start Aislence on Windows Login", "Silent background launch in system tray", Program.IsStartupEnabled()) {
                Location = new Point(18, 348),
                Size = new Size(508, 42)
            };
            cardLayout.Controls.Add(SwStartup);


            // ================= PAGE 3: DWM Engine Tuning =================
            Page3 = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Visible = false };
            PageContainer.Controls.Add(Page3);

            GlassCard cardDwm = new GlassCard {
                Location = new Point(0, 0),
                Size = new Size(544, 320)
            };
            Page3.Controls.Add(cardDwm);

            Label lblDwmTitle = new Label {
                Text = "Desktop Window Manager (DWM) Hook Engine",
                Font = new Font("Segoe UI Semibold", 10.5f),
                ForeColor = Color.FromArgb(56, 225, 255),
                Location = new Point(18, 14),
                AutoSize = true,
                UseMnemonic = false
            };
            cardDwm.Controls.Add(lblDwmTitle);

            Label lblRadiusTitle = new Label {
                Text = "Global Gaussian Blur Radius:",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(220, 228, 242),
                Location = new Point(18, 46),
                AutoSize = true,
                UseMnemonic = false
            };
            cardDwm.Controls.Add(lblRadiusTitle);

            LblBlurBadge = new Label {
                Text = string.Format("{0}px \u2022 Smooth Diffusion", dwmCfg.BlurAmount),
                Font = new Font("Segoe UI Semibold", 8.8f),
                ForeColor = Color.FromArgb(56, 225, 255),
                Location = new Point(360, 46),
                AutoSize = true,
                UseMnemonic = false
            };
            cardDwm.Controls.Add(LblBlurBadge);

            BlurSlider = new CurvedSlider(10, 90, dwmCfg.BlurAmount) {
                Location = new Point(18, 70),
                Size = new Size(508, 28)
            };
            BlurSlider.ValueChanged += (s, e) => {
                LblBlurBadge.Text = string.Format("{0}px \u2022 Smooth Diffusion", BlurSlider.Value);
            };
            cardDwm.Controls.Add(BlurSlider);

            SwGlare = new CurvedToggleSwitch("Zero Artificial Glare", "Eliminates synthetic reflection highlights for pure frosted glass", !dwmCfg.Reflection) {
                Location = new Point(18, 116),
                Size = new Size(508, 44)
            };
            cardDwm.Controls.Add(SwGlare);

            SwFramerate = new CurvedToggleSwitch("High Refresh Rate Support", "Disables DComp framerate cap for 144Hz+ silky smooth motion", dwmCfg.HighRefreshRate) {
                Location = new Point(18, 172),
                Size = new Size(508, 44)
            };
            cardDwm.Controls.Add(SwFramerate);

            SwOcclusion = new CurvedToggleSwitch("GPU Occlusion Culling", "Powers down blur shaders when windows are occluded to save battery", dwmCfg.OcclusionCulling) {
                Location = new Point(18, 228),
                Size = new Size(508, 44)
            };
            cardDwm.Controls.Add(SwOcclusion);


            // 4. Bottom Action Bar
            CurvedPillButton btnRestartExp = new CurvedPillButton("Restart Explorer", false, Color.FromArgb(12, 14, 20)) {
                Location = new Point(20, 636),
                Size = new Size(140, 38)
            };
            btnRestartExp.Click += (s, e) => Program.RestartExplorer();
            this.Controls.Add(btnRestartExp);

            CurvedPillButton btnFixThumbs = new CurvedPillButton("Fix Thumbnails", false, Color.FromArgb(12, 14, 20)) {
                Location = new Point(170, 636),
                Size = new Size(130, 38)
            };
            btnFixThumbs.Click += (s, e) => {
                Program.FixBlackFolderThumbnails();
                MessageBox.Show("Folder thumbnails refreshed successfully!", "Aislence", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            this.Controls.Add(btnFixThumbs);

            CurvedPillButton btnApply = new CurvedPillButton("Apply Settings", true, Color.FromArgb(12, 14, 20)) {
                Location = new Point(414, 636),
                Size = new Size(150, 38)
            };
            btnApply.Click += (s, e) => {
                string selEff = "2";
                if (MatSelector.SelectedIndex == 1) selEff = "4";
                else if (MatSelector.SelectedIndex == 2) selEff = "1";
                else if (MatSelector.SelectedIndex == 3) selEff = "3";

                Program.EbmSettings newCfg = new Program.EbmSettings {
                    Effect = selEff,
                    ClearAddress = SwAddress.Checked,
                    ClearBarBg = SwBar.Checked,
                    ClearWinUIBg = SwWinUI.Checked,
                    ShowLine = !SwLine.Checked,
                    DarkAlpha = DarkAlphaSlider.Value,
                    LightAlpha = LightAlphaSlider.Value
                };

                if (SwAccentColor.Checked)
                {
                    Color c = Program.GetWindowsAccentColor();
                    newCfg.DarkR = c.R;
                    newCfg.DarkG = c.G;
                    newCfg.DarkB = c.B;
                }
                else
                {
                    newCfg.DarkR = 0;
                    newCfg.DarkG = 0;
                    newCfg.DarkB = 0;
                }

                Program.WriteEbmFullConfig(newCfg);

                // Write DWM config
                Program.DwmSettings newDwm = new Program.DwmSettings {
                    UseAccentColor = SwAccentColor.Checked,
                    BlurAmount = BlurSlider.Value,
                    Reflection = !SwGlare.Checked,
                    HighRefreshRate = SwFramerate.Checked,
                    OcclusionCulling = SwOcclusion.Checked
                };
                Program.WriteDwmConfig(newDwm);

                MacCaptionManager.Enabled = SwMacButtons.Checked;
                MacCaptionManager.Position = PillMacPos.SelectedIndex;
                MacCaptionManager.EdgesEnabled = SwMacEdges.Checked;
                Program.SetStartupEnabled(SwStartup.Checked);
                Program.EnsureDwmBlurGlassRunning();
                Program.RebuildMenu();

                // Automatically restart Explorer cleanly so changes take effect immediately!
                Program.RestartExplorer();
                MessageBox.Show("Settings applied successfully!\nFile Explorer has been refreshed with your new material & diffusion.", "Aislence", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            this.Controls.Add(btnApply);
        }

        public void SwitchPage(int pageIdx)
        {
            Page1.Visible = (pageIdx == 0);
            Page2.Visible = (pageIdx == 1);
            Page3.Visible = (pageIdx == 2);
        }
    }

    // =========================================================================
    // MACOS TRAFFIC LIGHT CAPTION MANAGER & OVERLAY SYSTEM
    // =========================================================================
    public static class MacCaptionManager
    {
        public static void BroadcastTitleBarColor(Color c)
        {
            foreach (var kvp in _activeOverlays)
            {
                if (kvp.Value != null && !kvp.Value.IsDisposed)
                {
                    kvp.Value.SetTitleBarColor(c);
                }
            }
        }
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hWnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        private const uint WINEVENT_OUTOFCONTEXT = 0;
        private static IntPtr _fgHook = IntPtr.Zero;
        private static WinEventDelegate _fgDelegate;
        private static IntPtr _locHook = IntPtr.Zero;
        private static WinEventDelegate _locDelegate;

        private static bool _enabled = false; // Optional macOS traffic light buttons (OFF by default)
        private static int _position = 0; // 0 = Top-Right (Standard), 1 = Top-Left (macOS)
        private static bool _edgesEnabled = true;
        private static System.Windows.Forms.Timer _pollTimer;
        private static readonly System.Collections.Generic.Dictionary<IntPtr, MacOverlayForm> _activeOverlays = 
            new System.Collections.Generic.Dictionary<IntPtr, MacOverlayForm>();

        public static void EnsureHooksInstalled()
        {
            try
            {
                if (_fgHook == IntPtr.Zero)
                {
                    _fgDelegate = new WinEventDelegate(OnForegroundChanged);
                    _fgHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _fgDelegate, 0, 0, WINEVENT_OUTOFCONTEXT);
                }
                if (_locHook == IntPtr.Zero)
                {
                    _locDelegate = new WinEventDelegate(OnLocationChanged);
                    _locHook = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _locDelegate, 0, 0, WINEVENT_OUTOFCONTEXT);
                }
            }
            catch { }
        }

        public static bool Enabled
        {
            get { return _enabled; }
            set {
                if (_enabled != value)
                {
                    _enabled = value;
                    SaveSettings();
                    if (!_enabled)
                    {
                        CloseAllOverlays();
                    }
                    else
                    {
                        EnsureHooksInstalled();
                        ScanAndAttach();
                    }
                }
            }
        }

        public static int Position
        {
            get { return _position; }
            set {
                if (_position != value)
                {
                    _position = value;
                    SaveSettings();
                    foreach (MacOverlayForm form in _activeOverlays.Values)
                    {
                        form.SetPositionMode(_position);
                    }
                }
            }
        }

        public static bool EdgesEnabled
        {
            get { return _edgesEnabled; }
            set {
                if (_edgesEnabled != value)
                {
                    _edgesEnabled = value;
                    SaveSettings();
                    if (_edgesEnabled) ApplyEdgesToAll();
                }
            }
        }

        public static void Init()
        {
            LoadSettings();

            if (_enabled)
            {
                EnsureHooksInstalled();
            }

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = 250;
            _pollTimer.Tick += (s, e) => {
                if (_enabled) ScanAndAttach();
                CleanupDeadOverlays();
            };
            _pollTimer.Start();

            if (_enabled) ScanAndAttach();
        }

        private static void OnLocationChanged(IntPtr hWinEventHook, uint eventType, IntPtr hWnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (idObject != 0) return; // OBJID_WINDOW = 0
            try
            {
                MacOverlayForm overlay;
                if (_activeOverlays.TryGetValue(hWnd, out overlay))
                {
                    if (overlay != null && !overlay.IsDisposed)
                    {
                        overlay.SyncPosition();
                    }
                }
            }
            catch { }
        }

        private static void OnForegroundChanged(IntPtr hWinEventHook, uint eventType, IntPtr hWnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            try
            {
                // When focus switches between windows, update macOS caption buttons
                // so active window gets vibrant traffic lights and inactive window gets subtle macOS dots.
                foreach (var kvp in _activeOverlays)
                {
                    if (kvp.Value != null && !kvp.Value.IsDisposed)
                    {
                        kvp.Value.Invalidate();
                    }
                }
            }
            catch { }
        }

        public static void LoadSettings()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Aislence") ?? Registry.CurrentUser.OpenSubKey(@"Software\AeroMicaGlass"))
                {
                    if (k != null)
                    {
                        object vBtn = k.GetValue("MacButtonsEnabled");
                        if (vBtn is int) _enabled = ((int)vBtn != 0);

                        object vPos = k.GetValue("MacButtonsPosition");
                        if (vPos is int) _position = (int)vPos;

                        object vEdge = k.GetValue("MacEdgesEnabled");
                        if (vEdge is int) _edgesEnabled = ((int)vEdge != 0);
                    }
                }
            }
            catch { }
        }

        public static void SaveSettings()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Aislence"))
                {
                    if (k != null)
                    {
                        k.SetValue("MacButtonsEnabled", _enabled ? 1 : 0, RegistryValueKind.DWord);
                        k.SetValue("MacButtonsPosition", _position, RegistryValueKind.DWord);
                        k.SetValue("MacEdgesEnabled", _edgesEnabled ? 1 : 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        public static void ScanAndAttach()
        {
            Program.EnsureDefaultDesktop();
            EnumWindows((hWnd, lParam) => {
                if (IsWindowVisible(hWnd))
                {
                    System.Text.StringBuilder sb = new System.Text.StringBuilder(256);
                    GetClassName(hWnd, sb, 256);
                    if (sb.ToString() == "CabinetWClass")
                    {
                        if (_edgesEnabled)
                        {
                            int corner = 2; // DWMWCP_ROUND
                            DwmSetWindowAttribute(hWnd, 33, ref corner, sizeof(int));
                        }

                        if (_enabled && !_activeOverlays.ContainsKey(hWnd))
                        {
                            try
                            {
                                MacOverlayForm overlay = new MacOverlayForm(hWnd, _position);
                                _activeOverlays[hWnd] = overlay;
                                if (!overlay.Visible)
                                {
                                    overlay.Show();
                                }
                            }
                            catch { }
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);
        }

        public static void ApplyEdgesToAll()
        {
            EnumWindows((hWnd, lParam) => {
                if (IsWindowVisible(hWnd))
                {
                    System.Text.StringBuilder sb = new System.Text.StringBuilder(256);
                    GetClassName(hWnd, sb, 256);
                    if (sb.ToString() == "CabinetWClass")
                    {
                        int corner = 2;
                        DwmSetWindowAttribute(hWnd, 33, ref corner, sizeof(int));
                    }
                }
                return true;
            }, IntPtr.Zero);
        }

        public static void CleanupDeadOverlays()
        {
            System.Collections.Generic.List<IntPtr> toRemove = new System.Collections.Generic.List<IntPtr>();
            foreach (var kvp in _activeOverlays)
            {
                if (kvp.Value.IsDisposed || !MacOverlayForm.IsWindow(kvp.Key))
                {
                    toRemove.Add(kvp.Key);
                }
            }
            foreach (IntPtr h in toRemove)
            {
                try
                {
                    if (!_activeOverlays[h].IsDisposed) _activeOverlays[h].Close();
                }
                catch { }
                _activeOverlays.Remove(h);
            }
        }

        public static void CloseAllOverlays()
        {
            if (_fgHook != IntPtr.Zero)
            {
                try { UnhookWinEvent(_fgHook); } catch { }
                _fgHook = IntPtr.Zero;
            }
            if (_locHook != IntPtr.Zero)
            {
                try { UnhookWinEvent(_locHook); } catch { }
                _locHook = IntPtr.Zero;
            }
            foreach (MacOverlayForm overlay in _activeOverlays.Values)
            {
                try { if (!overlay.IsDisposed) overlay.Close(); } catch { }
            }
            _activeOverlays.Clear();
        }
    }

    // =========================================================================
    // MICROSOFT SYMBOLS AUTOMATIC CHECKER & DOWNLOADER
    // =========================================================================
    public static class SymbolManager
    {
        public static string SymbolStatus = "Checking symbols...";

        public static void CheckAndUpdateSymbolsAsync()
        {
            System.Threading.ThreadPool.QueueUserWorkItem((state) => {
                try { CheckAndUpdateSymbols(true); } catch { }
            });
        }

        public static bool CheckAndUpdateSymbols(bool silent)
        {
            string symbolsDir = Path.Combine(Program.DbgDir, "data", "symbols");
            if (!Directory.Exists(symbolsDir))
            {
                try { Directory.CreateDirectory(symbolsDir); } catch { }
            }

            string[] targets = new string[] {
                Path.Combine(Environment.SystemDirectory, "dwmcore.dll"),
                Path.Combine(Environment.SystemDirectory, "uDWM.dll")
            };

            bool anyMissing = false;
            bool anyDownloaded = false;

            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= 
                    System.Net.SecurityProtocolType.Tls12 | (System.Net.SecurityProtocolType)12288;
            }
            catch { }

            foreach (string dll in targets)
            {
                if (!File.Exists(dll)) continue;
                string pdbName, guidSig;
                if (GetPdbSignature(dll, out pdbName, out guidSig))
                {
                    string targetFolder = Path.Combine(symbolsDir, pdbName, guidSig);
                    string targetFile = Path.Combine(targetFolder, pdbName);

                    if (!File.Exists(targetFile) || new FileInfo(targetFile).Length < 102400)
                    {
                        anyMissing = true;
                        SymbolStatus = "Downloading " + pdbName + "...";
                        string tmpFile = targetFile + ".tmp";
                        try
                        {
                            if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);
                            string url = string.Format("https://msdl.microsoft.com/download/symbols/{0}/{1}/{0}", pdbName, guidSig);
                            
                            using (System.Net.WebClient wc = new System.Net.WebClient())
                            {
                                wc.Headers.Add("User-Agent", "Microsoft-Symbol-Server/10.0.0.0");
                                wc.DownloadFile(url, tmpFile);
                            }

                            if (File.Exists(tmpFile) && new FileInfo(tmpFile).Length > 102400)
                            {
                                if (File.Exists(targetFile)) File.Delete(targetFile);
                                File.Move(tmpFile, targetFile);
                                anyDownloaded = true;
                            }
                            else
                            {
                                if (File.Exists(tmpFile)) File.Delete(tmpFile);
                            }
                        }
                        catch
                        {
                            if (File.Exists(tmpFile)) try { File.Delete(tmpFile); } catch { }
                        }
                    }
                }
            }

            if (anyDownloaded)
            {
                SymbolStatus = "Symbols updated successfully!";
                try
                {
                    // Restart DWMBlurGlass if running
                    Process[] procs = Process.GetProcessesByName("DWMBlurGlass");
                    foreach (var p in procs) { try { p.Kill(); } catch { } }
                    Program.EnsureDwmBlurGlassRunning();
                }
                catch { }
            }
            else
            {
                SymbolStatus = "All Microsoft symbols are up to date for this Windows build.";
            }

            if (!silent)
            {
                MessageBox.Show(SymbolStatus, "Microsoft Symbols Status", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            return !anyMissing || anyDownloaded;
        }

        public static bool GetPdbSignature(string dllPath, out string pdbName, out string guidSig)
        {
            pdbName = null;
            guidSig = null;
            try
            {
                using (FileStream fs = new FileStream(dllPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    fs.Seek(0x3C, SeekOrigin.Begin);
                    int e_lfanew = br.ReadInt32();

                    fs.Seek(e_lfanew + 6, SeekOrigin.Begin);
                    ushort numSections = br.ReadUInt16();

                    fs.Seek(e_lfanew + 20, SeekOrigin.Begin);
                    ushort optHdrSize = br.ReadUInt16();

                    int secStart = e_lfanew + 24 + optHdrSize;

                    // Debug directory offset in optional header for 64-bit PE (offset 112 + 6*8)
                    fs.Seek(e_lfanew + 24 + 112 + 48, SeekOrigin.Begin);
                    uint dbgRva = br.ReadUInt32();
                    uint dbgSize = br.ReadUInt32();

                    if (dbgRva == 0 || dbgSize == 0) return false;

                    // Map dbgRva to file offset
                    uint dbgOff = 0;
                    for (int i = 0; i < numSections; i++)
                    {
                        fs.Seek(secStart + i * 40 + 8, SeekOrigin.Begin);
                        uint vSize = br.ReadUInt32();
                        uint vRva = br.ReadUInt32();
                        uint rSize = br.ReadUInt32();
                        uint rOff = br.ReadUInt32();

                        if (dbgRva >= vRva && dbgRva < vRva + vSize)
                        {
                            dbgOff = rOff + (dbgRva - vRva);
                            break;
                        }
                    }

                    if (dbgOff == 0) return false;

                    int numEntries = (int)(dbgSize / 28);
                    for (int i = 0; i < numEntries; i++)
                    {
                        fs.Seek(dbgOff + i * 28 + 12, SeekOrigin.Begin);
                        uint typ = br.ReadUInt32();
                        uint sz = br.ReadUInt32();
                        uint rvaData = br.ReadUInt32();
                        uint ptrRaw = br.ReadUInt32();

                        if (typ == 2) // CODEVIEW
                        {
                            fs.Seek(ptrRaw, SeekOrigin.Begin);
                            uint sig = br.ReadUInt32();
                            if (sig == 0x53445352) // RSDS
                            {
                                byte[] guidBytes = br.ReadBytes(16);
                                uint age = br.ReadUInt32();

                                System.Collections.Generic.List<byte> nameBytes = new System.Collections.Generic.List<byte>();
                                byte b;
                                while ((b = br.ReadByte()) != 0) nameBytes.Add(b);
                                string fullPdb = System.Text.Encoding.UTF8.GetString(nameBytes.ToArray());
                                pdbName = Path.GetFileName(fullPdb);

                                uint d1 = BitConverter.ToUInt32(guidBytes, 0);
                                ushort d2 = BitConverter.ToUInt16(guidBytes, 4);
                                ushort d3 = BitConverter.ToUInt16(guidBytes, 6);
                                string d4 = "";
                                for (int k = 8; k < 16; k++) d4 += guidBytes[k].ToString("X2");

                                guidSig = string.Format("{0:X8}{1:X4}{2:X4}{3}{4:X}", d1, d2, d3, d4, age);
                                return true;
                            }
                        }
                    }
                }
            }
            catch { }
            return false;
        }
    }

    public class NativeWindowWrapper : IWin32Window
    {
        public IntPtr Handle { get; private set; }
        public NativeWindowWrapper(IntPtr handle) { Handle = handle; }
    }

    public class MacOverlayForm : Form
    {
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        {
            if (IntPtr.Size == 8) return SetWindowLongPtr64(hWnd, nIndex, dwNewLong);
            return new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));
        }

                [DllImport("user32.dll")]
        public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
                [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
                [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hWnd);
        [DllImport("gdi32.dll")]
        public static extern uint GetPixel(IntPtr hdc, int nXPos, int nYPos);
        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        public const uint WM_SYSCOMMAND = 0x0112;
        public const int SC_CLOSE = 0xF060;
        public const int SC_MINIMIZE = 0xF020;
        public const int SC_MAXIMIZE = 0xF030;
        public const int SC_RESTORE = 0xF120;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        private IntPtr _targetHwnd;
        private int _posMode; // 0 = Top-Right, 1 = Top-Left
        private System.Windows.Forms.Timer _syncTimer;
        private int _hoveredButton = 0; // 0 = none, 1 = red, 2 = yellow, 3 = green
        private int _pressedButton = 0;
        private Color _sampledBg = Color.FromArgb(32, 32, 32);

        private int _lastColorSampleTick = 0;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { SetWindowLongPtr(this.Handle, -8 /* GWLP_HWNDPARENT */, _targetHwnd); } catch { }
        }

        public MacOverlayForm(IntPtr targetHwnd, int posMode)
        {
            _targetHwnd = targetHwnd;
            _posMode = posMode;

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.Manual;
            this.DoubleBuffered = true;

            float scale = GetCurrentScale();
            int initW = _posMode == 0 ? (int)Math.Round(126.0f * scale) : (int)Math.Round(72.0f * scale);
            int initH = _posMode == 0 ? (int)Math.Round(34.0f * scale) : (int)Math.Round(28.0f * scale);
            this.Size = new Size(initW, initH);

            if (_posMode == 0)
            {
                this.BackColor = _sampledBg;
                SetLayeredWindowAttributes(this.Handle, 0, 255, 2 /* LWA_ALPHA */);
            }
            else
            {
                this.BackColor = Color.Fuchsia;
                this.TransparencyKey = Color.Fuchsia;
            }

            try
            {
                SetWindowLongPtr(this.Handle, -8 /* GWLP_HWNDPARENT */, _targetHwnd);
            }
            catch { }

            _syncTimer = new System.Windows.Forms.Timer();
            _syncTimer.Interval = 16; // 60 FPS smooth tracking
            _syncTimer.Tick += (s, e) => SyncPosition();
            _syncTimer.Start();

            this.MouseMove += OnMouseMoveEv;
            this.MouseLeave += (s, e) => { _hoveredButton = 0; Invalidate(); };
            this.MouseDown += OnMouseDownEv;
            this.MouseUp += OnMouseUpEv;

            SyncPosition();
        }

        public float GetCurrentScale()
        {
            try
            {
                uint dpi = GetDpiForWindow(_targetHwnd);
                if (dpi > 0) return (float)dpi / 96.0f;
            }
            catch { }
            return 1.0f;
        }

        public void SetTitleBarColor(Color c)
        {
            _sampledBg = c;
            if (_posMode == 0)
            {
                this.BackColor = _sampledBg;
            }
            Invalidate();
        }

        public void SetPositionMode(int mode)
        {
            _posMode = mode;
            if (_posMode == 0)
            {
                this.TransparencyKey = Color.Empty;
                this.BackColor = _sampledBg;
                SetLayeredWindowAttributes(this.Handle, 0, 255, 2 /* LWA_ALPHA */);
            }
            else
            {
                this.BackColor = Color.Fuchsia;
                this.TransparencyKey = Color.Fuchsia;
            }
            SyncPosition();
            Invalidate();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style = unchecked((int)0x80000000); // WS_POPUP (strictly borderless)
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED (eliminates DWM window frame border)
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return cp;
            }
        }

        public void SyncPosition()
        {
            if (!IsWindow(_targetHwnd) || !IsWindowVisible(_targetHwnd) || IsIconic(_targetHwnd))
            {
                if (this.Visible) this.Hide();
                if (!IsWindow(_targetHwnd)) this.Close();
                return;
            }

            // Window is owned by _targetHwnd (GWLP_HWNDPARENT) so OS manages Z-order automatically.
            // When Explorer is behind another app, Windows keeps this overlay behind that app.
            // On inactive focus, we render authentic macOS muted monochrome dots.

            RECT rWin;
            if (!GetWindowRect(_targetHwnd, out rWin))
            {
                this.Close();
                return;
            }

            bool isMax = IsZoomed(_targetHwnd);
            RECT r = new RECT();
            if (isMax)
            {
                r = rWin;
            }
            else
            {
                r.Left = rWin.Left + 7;
                r.Top = rWin.Top;
                r.Right = rWin.Right - 7;
                r.Bottom = rWin.Bottom - 7;
            }

            int winW = r.Right - r.Left;
            int winH = r.Bottom - r.Top;
            if (winW <= 120 || winH <= 80)
            {
                if (this.Visible) this.Hide();
                return;
            }

            float scale = GetCurrentScale();
            int formW, formH, x, y;
            if (_posMode == 0) // Top-Right (replaces standard caption area)
            {
                formW = (int)Math.Round(118.0f * scale);
                formH = isMax ? (int)Math.Round(32.0f * scale) : (int)Math.Round(28.0f * scale);
                x = isMax ? (r.Right - formW) : (r.Right - formW - (int)Math.Round(2.0f * scale));
                y = isMax ? r.Top : (r.Top + (int)Math.Round(1.0f * scale));

                // Sample titlebar color periodically (not on every movement frame to prevent CPU/GPU stalls)
                if (Environment.TickCount - _lastColorSampleTick > 1500)
                {
                    _lastColorSampleTick = Environment.TickCount;
                    try
                    {
                        IntPtr hdc = GetDC(IntPtr.Zero);
                        if (hdc != IntPtr.Zero)
                        {
                            uint pix = GetPixel(hdc, x - (int)Math.Round(6.0f * scale), y + formH / 2);
                            ReleaseDC(IntPtr.Zero, hdc);
                            if (pix != 0xFFFFFFFF)
                            {
                                int red = (int)(pix & 0xFF);
                                int green = (int)((pix >> 8) & 0xFF);
                                int blue = (int)((pix >> 16) & 0xFF);
                                if (red > 0 || green > 0 || blue > 0)
                                {
                                    Color c = Color.FromArgb(red, green, blue);
                                    if (c != _sampledBg)
                                    {
                                        _sampledBg = c;
                                        Invalidate();
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            else // Top-Left (authentic macOS layout)
            {
                formW = (int)Math.Round(72.0f * scale);
                formH = (int)Math.Round(28.0f * scale);
                x = r.Left + (isMax ? (int)Math.Round(10.0f * scale) : (int)Math.Round(14.0f * scale));
                y = r.Top + (isMax ? (int)Math.Round(8.0f * scale) : (int)Math.Round(11.0f * scale));
            }

            // Avoid redundant SetWindowPos calls when position and dimensions have not changed
            if (this.Left == x && this.Top == y && this.Width == formW && this.Height == formH && this.Visible)
            {
                return;
            }

            if (this.Width != formW || this.Height != formH)
            {
                this.Size = new Size(formW, formH);
            }

            // High-Performance Smooth Compositing Fix:
            // Use SWP_NOZORDER (0x0004) so Windows user32/DWM does NOT re-index the desktop
            // Z-order stack on every pixel of movement! Without SWP_NOZORDER, DWM invalidates
            // background applications on every frame, causing background text to stutter and jitter!
            uint flags = 0x0010 | 0x0004; // SWP_NOACTIVATE | SWP_NOZORDER
            if (this.Width == formW && this.Height == formH)
            {
                flags |= 0x0001; // SWP_NOSIZE
            }
            if (!this.Visible)
            {
                flags |= 0x0040; // SWP_SHOWWINDOW
            }

            SetWindowPos(this.Handle, IntPtr.Zero, x, y, formW, formH, flags);
            if (!this.Visible) this.Show();

        }

        private int HitTestButton(int mouseX, int mouseY)
        {
            float scale = GetCurrentScale();
            int d = (int)Math.Round(12.5f * scale);
            int r = d / 2 + (int)Math.Round(3.5f * scale);
            int cy = this.Height / 2;

            int spacing = (int)Math.Round(20.0f * scale);
            int startX = _posMode == 0 ? (this.Width - spacing * 2 - d - (int)Math.Round(16.0f * scale)) : (int)Math.Round(6.0f * scale);

            int cx1 = startX + d / 2;
            int cx2 = startX + spacing + d / 2;
            int cx3 = startX + spacing * 2 + d / 2;

            int d1 = (mouseX - cx1) * (mouseX - cx1) + (mouseY - cy) * (mouseY - cy);
            if (d1 <= r * r) return 1;

            int d2 = (mouseX - cx2) * (mouseX - cx2) + (mouseY - cy) * (mouseY - cy);
            if (d2 <= r * r) return 2;

            int d3 = (mouseX - cx3) * (mouseX - cx3) + (mouseY - cy) * (mouseY - cy);
            if (d3 <= r * r) return 3;

            return 0;
        }

        private void OnMouseMoveEv(object sender, MouseEventArgs e)
        {
            int old = _hoveredButton;
            _hoveredButton = HitTestButton(e.X, e.Y);
            if (old != _hoveredButton) Invalidate();
        }

        private void OnMouseDownEv(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _pressedButton = _hoveredButton;
                Invalidate();
            }
        }

        private void OnMouseUpEv(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _pressedButton == _hoveredButton && _pressedButton > 0)
            {
                if (_pressedButton == 1) // Close
                {
                    PostMessage(_targetHwnd, WM_SYSCOMMAND, (IntPtr)SC_CLOSE, IntPtr.Zero);
                }
                else if (_pressedButton == 2) // Minimize
                {
                    PostMessage(_targetHwnd, WM_SYSCOMMAND, (IntPtr)SC_MINIMIZE, IntPtr.Zero);
                }
                else if (_pressedButton == 3) // Maximize / Restore
                {
                    bool max = IsZoomed(_targetHwnd);
                    PostMessage(_targetHwnd, WM_SYSCOMMAND, (IntPtr)(max ? SC_RESTORE : SC_MAXIMIZE), IntPtr.Zero);
                }
            }
            _pressedButton = 0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = GetCurrentScale();

            if (_posMode == 0) // Top-Right: fill with seamlessly sampled background matching window corner
            {
                bool isMax = IsZoomed(_targetHwnd);
                int rad = isMax ? 0 : (int)Math.Round(7.0f * scale);
                Rectangle rBox = this.ClientRectangle;

                using (GraphicsPath path = new GraphicsPath())
                {
                    if (rad > 0)
                    {
                        path.AddLine(0, 0, this.Width - rad, 0);
                        path.AddArc(this.Width - rad * 2, 0, rad * 2, rad * 2, 270, 90);
                        path.AddLine(this.Width, rad, this.Width, this.Height);
                        path.AddLine(this.Width, this.Height, 0, this.Height);
                        path.CloseFigure();
                    }
                    else
                    {
                        path.AddRectangle(rBox);
                    }

                    try { this.Region = new Region(path); } catch { }

                    using (SolidBrush b = new SolidBrush(_sampledBg))
                    {
                        g.FillPath(b, path);
                    }
                }
            }
            else // Top-Left: 100% transparent
            {
                if (this.Region != null) { try { this.Region = null; } catch { } }
                g.Clear(Color.Fuchsia);
            }

            // ZERO borders, ZERO outlines!
            // Directly draw the 3 macOS circular buttons!
            int d = (int)Math.Round(12.5f * scale);
            int cy = (this.Height - d) / 2;
            int spacing = (int)Math.Round(20.0f * scale);
            int startX = _posMode == 0 ? (this.Width - spacing * 2 - d - (int)Math.Round(16.0f * scale)) : (int)Math.Round(6.0f * scale);

            int x1 = startX;
            int x2 = startX + spacing;
            int x3 = startX + spacing * 2;

            bool isFg = (_targetHwnd == GetForegroundWindow());
            if (isFg)
            {
                // Active window: Vibrant Apple Traffic Lights with Hover Glyphs
                DrawMacButton(g, x1, cy, d, Color.FromArgb(255, 95, 86), Color.FromArgb(224, 68, 62), Color.FromArgb(191, 59, 54),
                    _hoveredButton == 1, _pressedButton == 1, 1, scale);

                DrawMacButton(g, x2, cy, d, Color.FromArgb(255, 189, 46), Color.FromArgb(222, 161, 35), Color.FromArgb(189, 133, 26),
                    _hoveredButton == 2, _pressedButton == 2, 2, scale);

                DrawMacButton(g, x3, cy, d, Color.FromArgb(39, 201, 63), Color.FromArgb(26, 171, 41), Color.FromArgb(20, 140, 32),
                    _hoveredButton == 3, _pressedButton == 3, 3, scale);
            }
            else
            {
                // Inactive window: Authentic subtle macOS desaturated dots with ZERO flickering!
                Color inactiveDot = Program.IsAppsUseLightTheme() ? Color.FromArgb(205, 205, 205) : Color.FromArgb(68, 68, 68);
                DrawMacButton(g, x1, cy, d, inactiveDot, inactiveDot, inactiveDot, false, false, 1, scale);
                DrawMacButton(g, x2, cy, d, inactiveDot, inactiveDot, inactiveDot, false, false, 2, scale);
                DrawMacButton(g, x3, cy, d, inactiveDot, inactiveDot, inactiveDot, false, false, 3, scale);
            }
        }

        private void DrawMacButton(Graphics g, int x, int y, int d, Color normal, Color hover, Color press, bool isHover, bool isPress, int btnType, float scale)
        {
            Rectangle r = new Rectangle(x, y, d, d);
            Color fill = isPress ? press : (isHover ? hover : normal);

            // Subtle hover glow
            if (isHover)
            {
                int glowPad = (int)Math.Round(2.0f * scale);
                using (SolidBrush bGlow = new SolidBrush(Color.FromArgb(60, fill)))
                {
                    g.FillEllipse(bGlow, new Rectangle(x - glowPad, y - glowPad, d + glowPad * 2, d + glowPad * 2));
                }
            }

            // Circle body
            using (SolidBrush b = new SolidBrush(fill))
            {
                g.FillEllipse(b, r);
            }

            // Subtle boundary definition
            using (Pen p = new Pen(Color.FromArgb(80, 0, 0, 0), 1f))
            {
                g.DrawEllipse(p, r);
            }

            // Vector symbols rendered cleanly on hover - NO font/codepage dependencies!
            if (_hoveredButton > 0)
            {
                float cx = x + d / 2.0f;
                float cy = y + d / 2.0f;
                float arm = 2.4f * scale;

                if (btnType == 1) // Close: Cross
                {
                    using (Pen penGlyph = new Pen(Color.FromArgb(180, 70, 0, 0), 1.25f * scale))
                    {
                        penGlyph.StartCap = LineCap.Round;
                        penGlyph.EndCap = LineCap.Round;
                        g.DrawLine(penGlyph, cx - arm, cy - arm, cx + arm, cy + arm);
                        g.DrawLine(penGlyph, cx - arm, cy + arm, cx + arm, cy - arm);
                    }
                }
                else if (btnType == 2) // Minimize: Dash
                {
                    using (Pen penGlyph = new Pen(Color.FromArgb(180, 90, 50, 0), 1.35f * scale))
                    {
                        penGlyph.StartCap = LineCap.Round;
                        penGlyph.EndCap = LineCap.Round;
                        g.DrawLine(penGlyph, cx - (arm + 0.5f), cy, cx + (arm + 0.5f), cy);
                    }
                }
                else if (btnType == 3) // Maximize / Fullscreen: Two opposing diagonal triangles
                {
                    using (SolidBrush brushGlyph = new SolidBrush(Color.FromArgb(180, 0, 70, 10)))
                    {
                        PointF[] t1 = new PointF[] {
                            new PointF(cx + 0.3f, cy - arm),
                            new PointF(cx + arm, cy - arm),
                            new PointF(cx + arm, cy - 0.3f)
                        };
                        g.FillPolygon(brushGlyph, t1);
                        PointF[] t2 = new PointF[] {
                            new PointF(cx - 0.3f, cy + arm),
                            new PointF(cx - arm, cy + arm),
                            new PointF(cx - arm, cy + 0.3f)
                        };
                        g.FillPolygon(brushGlyph, t2);
                    }
                }
            }
        }
    }
}
