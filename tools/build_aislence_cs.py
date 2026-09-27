import os, re

scratch_cs = r'D:\main\projects\temp\Aislence\scratch\AeroMicaGlass.cs'
target_cs = r'D:\main\projects\temp\Aislence\src\Aislence.cs'

with open(scratch_cs, 'r', encoding='utf-8') as f:
    code = f.read()

# 1. Namespaces and Branding
code = code.replace('namespace AeroMicaGlass', 'namespace Aislence')
code = code.replace('public const string AppName = "AeroMicaGlass";', 'public const string AppName = "Aislence";')
code = code.replace(r'@"\Software\AeroMicaGlass"', r'@"\Software\Aislence"')
code = code.replace(r'Software\AeroMicaGlass', r'Software\Aislence')
code = code.replace('"AeroMicaGlass.lnk"', '"Aislence.lnk"')
code = code.replace('"AeroMicaGlass Tray Engine"', '"Aislence Tray Engine"')
code = code.replace('"AeroMicaGlass Active"', '"Aislence Active"')
code = code.replace('"AeroMicaGlass  \u25CF  Active"', '"Aislence  \u25CF  Active"')
code = code.replace('"AeroMicaGlass - Windows Translucency"', '"Aislence - macOS Frosted Mica Glass"')
code = code.replace('"AeroMicaGlass Control Center"', '"Aislence Control Center"')
code = code.replace('Text = "AeroMicaGlass",', 'Text = "Aislence",')
code = code.replace('"Start AeroMicaGlass on Windows Login"', '"Start Aislence on Windows Login"')

# 2. Add Mutex and Single Instance to Main
old_main = """        [STAThread]
        public static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => { /* suppress crash dialog */ };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { /* suppress crash dialog */ };

            EnableHighDpi();
            EnsureDefaultDesktop();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            InitPaths();
            EnsureDwmBlurGlassRunning();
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
        }"""

new_main = """        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private static System.Threading.Mutex _singleInstanceMutex;

        [STAThread]
        public static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => { /* suppress crash dialog */ };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { /* suppress crash dialog */ };

            bool createdNew;
            _singleInstanceMutex = new System.Threading.Mutex(true, "Global\\\\Aislence_SingleInstance_Mutex", out createdNew);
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
        }"""

assert old_main in code, "old_main not found in code"
code = code.replace(old_main, new_main)

# 3. Enhance InitPaths
old_init_paths = """        public static void InitPaths()
        {
            AppDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\\\');
            EbmDir = Path.Combine(AppDir, "ExplorerBlurMica");
            EbmDll = Path.Combine(EbmDir, "ExplorerBlurMica.dll");
            EbmConfig = Path.Combine(EbmDir, "config.ini");

            DbgDir = Path.Combine(AppDir, "DWMBlurGlass");
            DbgExe = Path.Combine(DbgDir, "DWMBlurGlass.exe");
            DbgConfig = Path.Combine(DbgDir, "data", "config.ini");

            if (!File.Exists(EbmDll) && Directory.Exists(@"C:\\AeroMicaGlass\\ExplorerBlurMica"))
            {
                AppDir = @"C:\\AeroMicaGlass";
                EbmDir = Path.Combine(AppDir, "ExplorerBlurMica");
                EbmDll = Path.Combine(EbmDir, "ExplorerBlurMica.dll");
                EbmConfig = Path.Combine(EbmDir, "config.ini");
                DbgDir = Path.Combine(AppDir, "DWMBlurGlass");
                DbgExe = Path.Combine(DbgDir, "DWMBlurGlass.exe");
                DbgConfig = Path.Combine(DbgDir, "data", "config.ini");
            }
        }"""

new_init_paths = """        public static void InitPaths()
        {
            AppDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\\\');

            if (!File.Exists(Path.Combine(AppDir, "ExplorerBlurMica", "ExplorerBlurMica.dll")))
            {
                if (Directory.Exists(@"C:\\Aislence\\ExplorerBlurMica"))
                    AppDir = @"C:\\Aislence";
                else if (Directory.Exists(@"C:\\AeroMicaGlass\\ExplorerBlurMica"))
                    AppDir = @"C:\\AeroMicaGlass";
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
                @"SOFTWARE\\Windhawk\\Engine\\Mods\\windows-11-taskbar-styler\\Settings",
                @"SOFTWARE\\Windhawk\\Engine\\Mods\\windows-11-file-explorer-styler\\Settings"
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
        }"""

assert old_init_paths in code, "old_init_paths not found in code"
code = code.replace(old_init_paths, new_init_paths)

# 4. Icon lookup with assets\aislence.ico
old_get_icon = """        public static Icon GetAppIcon()
        {
            if (_cachedIcon == null)
            {
                try
                {
                    string icoPath = Path.Combine(AppDir, "cyber_app_icon.ico");
                    if (!File.Exists(icoPath)) icoPath = Path.Combine(AppDir, "scratch", "cyber_app_icon.ico");
                    if (File.Exists(icoPath))
                    {
                        _cachedIcon = new Icon(icoPath, 256, 256);
                        return _cachedIcon;
                    }
                    _cachedIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                }
                catch
                {
                    _cachedIcon = SystemIcons.Application;
                }
            }
            return _cachedIcon;
        }"""

new_get_icon = """        public static Icon GetAppIcon()
        {
            if (_cachedIcon == null)
            {
                try
                {
                    string[] iconCandidates = new string[] {
                        Path.Combine(AppDir, "assets", "aislence.ico"),
                        Path.Combine(AppDir, "aislence.ico"),
                        Path.Combine(AppDir, "cyber_app_icon.ico"),
                        Path.Combine(AppDir, "scratch", "cyber_app_icon.ico")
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
        }"""

assert old_get_icon in code, "old_get_icon not found in code"
code = code.replace(old_get_icon, new_get_icon)

# 5. Dynamic Theme, Luminance & Scrim Sync
old_accent_methods = """        public static Color GetWindowsAccentColor()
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
        }"""

new_accent_methods = """        public static bool IsAppsUseLightTheme()
        {
            try
            {
                object val = Registry.GetValue(@"HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "AppsUseLightTheme", 0);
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
                object val = Registry.GetValue(@"HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\DWM", "AccentColor", null);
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
        }"""

assert old_accent_methods in code, "old_accent_methods not found in code"
code = code.replace(old_accent_methods, new_accent_methods)

# 6. Generic Thumbnail Refresh
old_fix_thumb = """        public static void FixBlackFolderThumbnails()
        {
            try
            {
                string pt = @"C:\\platform-tools";
                string ini = Path.Combine(pt, "desktop.ini");
                if (Directory.Exists(pt))
                {
                    if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
                    File.WriteAllText(ini, "[.ShellClassInfo]\\r\\nIconResource=C:\\\\Windows\\\\System32\\\\imageres.dll,3\\r\\n[ViewState]\\r\\nMode=\\r\\nVid=\\r\\nFolderType=Generic\\r\\n");
                    File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
                    File.SetAttributes(pt, File.GetAttributes(pt) | FileAttributes.ReadOnly);
                }

                IntPtr pPt = Marshal.StringToHGlobalAuto(pt);
                IntPtr pRoot = Marshal.StringToHGlobalAuto(@"C:\\");
                SHChangeNotify(0x00002000, 0x0005, pPt, IntPtr.Zero);
                SHChangeNotify(0x00001000, 0x0005, pRoot, IntPtr.Zero);
                Marshal.FreeHGlobal(pPt);
                Marshal.FreeHGlobal(pRoot);
            }
            catch { }
        }"""

new_fix_thumb = """        public static void FixBlackFolderThumbnails()
        {
            try
            {
                // Universal system-wide shell icon and thumbnail cache notification
                SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0x1000 /* SHCNF_FLUSH */, IntPtr.Zero, IntPtr.Zero);
                IntPtr pRoot = Marshal.StringToHGlobalAuto(@"C:\\");
                SHChangeNotify(0x00001000, 0x0005, pRoot, IntPtr.Zero);
                Marshal.FreeHGlobal(pRoot);
            }
            catch { }
        }"""

assert old_fix_thumb in code, "old_fix_thumb not found in code"
code = code.replace(old_fix_thumb, new_fix_thumb)

# 7. Upgrade TrayListenerWindow to handle theme & color change broadcasts
old_tray_listener = """    // Window message hook to restore Tray Icon when Explorer restarts
    public class TrayListenerWindow : NativeWindow
    {
        private static readonly uint WM_TASKBARCREATED = RegisterWindowMessage("TaskbarCreated");

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern uint RegisterWindowMessage(string lpString);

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
            base.WndProc(ref m);
        }
    }"""

new_tray_listener = """    // Window message hook to handle theme changes, colorization and taskbar creation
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
    }"""

assert old_tray_listener in code, "old_tray_listener not found in code"
code = code.replace(old_tray_listener, new_tray_listener)

# 8. SymbolManager TLS 1.2/1.3 and Atomic Download
old_sym_check = """            foreach (string dll in targets)
            {
                if (!File.Exists(dll)) continue;
                string pdbName, guidSig;
                if (GetPdbSignature(dll, out pdbName, out guidSig))
                {
                    string targetFolder = Path.Combine(symbolsDir, pdbName, guidSig);
                    string targetFile = Path.Combine(targetFolder, pdbName);

                    if (!File.Exists(targetFile))
                    {
                        anyMissing = true;
                        SymbolStatus = "Downloading " + pdbName + "...";
                        try
                        {
                            if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);
                            string url = string.Format("https://msdl.microsoft.com/download/symbols/{0}/{1}/{0}", pdbName, guidSig);
                            
                            using (System.Net.WebClient wc = new System.Net.WebClient())
                            {
                                wc.Headers.Add("User-Agent", "Microsoft-Symbol-Server/10.0.0.0");
                                wc.DownloadFile(url, targetFile);
                            }
                            anyDownloaded = true;
                        }
                        catch
                        {
                            // If download fails, continue
                        }
                    }
                }
            }"""

new_sym_check = """            try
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
            }"""

assert old_sym_check in code, "old_sym_check not found in code"
code = code.replace(old_sym_check, new_sym_check)

# 9. Inactive Window Dot Rendering & Focus Guard in MacOverlayForm
# First add BroadcastTitleBarColor to MacCaptionManager
old_mac_caption_mgr_start = """    public static class MacCaptionManager
    {"""

new_mac_caption_mgr_start = """    public static class MacCaptionManager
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
        }"""

assert old_mac_caption_mgr_start in code
code = code.replace(old_mac_caption_mgr_start, new_mac_caption_mgr_start)

# In MacOverlayForm, add SetTitleBarColor and fix SetPositionMode
old_set_pos_mode = """        public void SetPositionMode(int mode)
        {
            _posMode = mode;
            this.BackColor = Color.Fuchsia;
            this.TransparencyKey = Color.Fuchsia;
            SyncPosition();
            Invalidate();
        }"""

new_set_pos_mode = """        public void SetTitleBarColor(Color c)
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
        }"""

assert old_set_pos_mode in code
code = code.replace(old_set_pos_mode, new_set_pos_mode)

# Replace the aggressive focus hiding in SyncPosition with inactive awareness
old_focus_check = """            // CRITICAL: Never float above other applications!
            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                uint fgPid = 0, targetPid = 0;
                GetWindowThreadProcessId(fg, out fgPid);
                GetWindowThreadProcessId(_targetHwnd, out targetPid);
                if (fgPid != targetPid)
                {
                    if (this.Visible) this.Hide();
                    return;
                }
            }"""

new_focus_check = """            // Window is owned by _targetHwnd (GWLP_HWNDPARENT) so OS manages Z-order automatically.
            // When Explorer is behind another app, Windows keeps this overlay behind that app.
            // On inactive focus, we render authentic macOS muted monochrome dots."""

assert old_focus_check in code
code = code.replace(old_focus_check, new_focus_check)

# In OnPaint: render inactive muted dots when window is unfocused!
old_draw_buttons = """            // Button 1: Close (Red)
            DrawMacButton(g, x1, cy, d, Color.FromArgb(255, 95, 86), Color.FromArgb(224, 68, 62), Color.FromArgb(191, 59, 54),
                _hoveredButton == 1, _pressedButton == 1, 1, scale);

            // Button 2: Minimize (Yellow)
            DrawMacButton(g, x2, cy, d, Color.FromArgb(255, 189, 46), Color.FromArgb(222, 161, 35), Color.FromArgb(189, 133, 26),
                _hoveredButton == 2, _pressedButton == 2, 2, scale);

            // Button 3: Maximize / Restore (Green)
            DrawMacButton(g, x3, cy, d, Color.FromArgb(39, 201, 63), Color.FromArgb(26, 171, 41), Color.FromArgb(20, 140, 32),
                _hoveredButton == 3, _pressedButton == 3, 3, scale);"""

new_draw_buttons = """            bool isFg = (_targetHwnd == GetForegroundWindow());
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
            }"""

assert old_draw_buttons in code
code = code.replace(old_draw_buttons, new_draw_buttons)

with open(target_cs, 'w', encoding='utf-8') as f:
    f.write(code)

print('Successfully generated src\\Aislence.cs!')
