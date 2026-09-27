using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AislenceSetup
{
    public static class Program
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public const string AppName = "Aislence";
        public const string Clsid = "{887D3A6A-502E-4AF5-9CE6-D515E12AFE89}";
        public const string InstallDir = @"C:\Aislence";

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

        public static bool IsAdmin()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        public static void ElevateIfNeeded(string[] args)
        {
            foreach (string arg in args)
            {
                if (arg.IndexOf("noelevate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    arg.IndexOf("silent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    arg.Equals("/S", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            if (!IsAdmin())
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = Application.ExecutablePath,
                        Arguments = string.Join(" ", args),
                        Verb = "runas",
                        UseShellExecute = true
                    };
                    Process.Start(psi);
                    Environment.Exit(0);
                }
                catch { }
            }
        }

        [STAThread]
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        public static void EnableHighDpi()
        {
            try { SetProcessDpiAwarenessContext((IntPtr)(-4)); }
            catch { try { SetProcessDPIAware(); } catch { } }
        }

        public static void Main(string[] args)
        {
            EnableHighDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            ElevateIfNeeded(args);

            bool isSilent = false;
            bool isUninstall = false;

            foreach (string a in args)
            {
                if (a.Equals("/S", StringComparison.OrdinalIgnoreCase) || a.Equals("--silent", StringComparison.OrdinalIgnoreCase)) isSilent = true;
                if (a.Equals("/U", StringComparison.OrdinalIgnoreCase) || a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)) isUninstall = true;
            }

            if (isUninstall)
            {
                PerformUninstall(null);
                return;
            }

            if (isSilent)
            {
                PerformInstall(null, true, true, false);
                return;
            }

            Application.Run(new ModernInstallerForm());
        }

        public static void PerformInstall(Action<string, int> progressCallback, bool runOnLogin, bool launchNow, bool openExplorer)
        {
            Action<string, int> log = (msg, pct) => {
                if (progressCallback != null) progressCallback(msg, pct);
            };

            log("1/9 Terminating running instances & resolving mod conflicts...", 10);
            KillProcess("Aislence"); KillProcess("AeroMicaGlass");
            KillProcess("DWMBlurGlass");
            System.Threading.Thread.Sleep(400);

            // Auto-resolve Windhawk XAML diagnostics conflict
            try
            {
                string[] modKeys = new string[] {
                    @"SOFTWARE\Windhawk\Engine\Mods\windows-11-taskbar-styler\Settings",
                    @"SOFTWARE\Windhawk\Engine\Mods\windows-11-file-explorer-styler\Settings"
                };
                foreach (string subkey in modKeys)
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(subkey, true))
                    {
                        if (k != null)
                        {
                            k.SetValue("xamlDiagnosticsHandling", "allow", RegistryValueKind.String);
                        }
                    }
                }
            }
            catch { }

            // Migrate symbols from legacy C:\AeroMicaGlass if present
            try
            {
                string legacySymbols = @"C:\AeroMicaGlass\DWMBlurGlass\data\symbols";
                string newSymbols = Path.Combine(InstallDir, @"DWMBlurGlass\data\symbols");
                if (Directory.Exists(legacySymbols) && !Directory.Exists(newSymbols))
                {
                    Directory.CreateDirectory(newSymbols);
                    foreach (string dir in Directory.GetDirectories(legacySymbols, "*", SearchOption.AllDirectories))
                    {
                        Directory.CreateDirectory(dir.Replace(legacySymbols, newSymbols));
                    }
                    foreach (string file in Directory.GetFiles(legacySymbols, "*.*", SearchOption.AllDirectories))
                    {
                        File.Copy(file, file.Replace(legacySymbols, newSymbols), true);
                    }
                }
            }
            catch { }

            log("2/9 Extracting optimized payload files...", 25);
            Directory.CreateDirectory(InstallDir);

            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream("payload.zip"))
            {
                if (resStream == null)
                {
                    throw new InvalidOperationException("Embedded payload.zip was not found in installer binary.");
                }

                using (ZipArchive archive = new ZipArchive(resStream, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string targetPath = Path.Combine(InstallDir, entry.FullName.Replace('/', '\\'));
                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            Directory.CreateDirectory(targetPath);
                            continue;
                        }

                        Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                        try
                        {
                            entry.ExtractToFile(targetPath, true);
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
            }

            bool isWin11 = Environment.OSVersion.Version.Major >= 10 && Environment.OSVersion.Version.Build >= 22000;
            string dbgConfig = Path.Combine(InstallDir, @"DWMBlurGlass\data\config.ini");
            if (File.Exists(dbgConfig))
            {
                try
                {
                    string cfg = File.ReadAllText(dbgConfig);
                    if (!isWin11)
                    {
                        // On Windows 10, DWMAPI SystemBackdrop doesn't exist, we must use hooking (Method 1).
                        // Also, applyglobal must be true since ExplorerBlurMica won't work on Win10 DirectUI Explorer natively.
                        cfg = cfg.Replace("blurMethod=2", "blurMethod=1");
                        cfg = cfg.Replace("applyglobal=false", "applyglobal=true");
                        cfg = cfg.Replace("overrideDwmapi=false", "overrideDwmapi=true");
                    }
                    else
                    {
                        // Windows 11 uses native SystemBackdrop and ExplorerBlurMica handles Explorer XAML directly.
                        cfg = cfg.Replace("blurMethod=0", "blurMethod=2");
                        cfg = cfg.Replace("blurMethod=1", "blurMethod=2");
                        cfg = cfg.Replace("applyglobal=true", "applyglobal=false");
                        cfg = cfg.Replace("overrideDwmapi=true", "overrideDwmapi=false");
                    }
                    File.WriteAllText(dbgConfig, cfg);
                }
                catch { }
            }

            log("3/9 Configuring system permissions...", 40);
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "icacls",
                    Arguments = string.Format("\"{0}\" /grant Users:(OI)(CI)F /grant \"ALL APPLICATION PACKAGES\":(OI)(CI)RX /T /Q", InstallDir),
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                Process p = Process.Start(psi);
                p.WaitForExit(5000);
            }
            catch { }

            log("4/9 Registering Explorer shell extensions & macOS styling...", 55);
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Aislence"))
                {
                    if (k != null)
                    {
                        using (RegistryKey oldK = Registry.CurrentUser.OpenSubKey(@"Software\AeroMicaGlass"))
                        {
                            if (oldK != null)
                            {
                                object ob = oldK.GetValue("MacButtonsEnabled");
                                if (ob != null && k.GetValue("MacButtonsEnabled") == null) k.SetValue("MacButtonsEnabled", ob, RegistryValueKind.DWord);
                                object op = oldK.GetValue("MacButtonsPosition");
                                if (op != null && k.GetValue("MacButtonsPosition") == null) k.SetValue("MacButtonsPosition", op, RegistryValueKind.DWord);
                                object oe = oldK.GetValue("MacEdgesEnabled");
                                if (oe != null && k.GetValue("MacEdgesEnabled") == null) k.SetValue("MacEdgesEnabled", oe, RegistryValueKind.DWord);
                            }
                        }
                        if (k.GetValue("MacButtonsEnabled") == null) k.SetValue("MacButtonsEnabled", 0, RegistryValueKind.DWord);
                        if (k.GetValue("MacButtonsPosition") == null) k.SetValue("MacButtonsPosition", 0, RegistryValueKind.DWord);
                        if (k.GetValue("MacEdgesEnabled") == null) k.SetValue("MacEdgesEnabled", 1, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
            try
            {
                if (isWin11)
                {
                    string ebmDll = Path.Combine(InstallDir, @"ExplorerBlurMica\ExplorerBlurMica.dll");

                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\CLSID\" + Clsid))
                    {
                        k.SetValue("", "ExplorerBlurMica");
                    }
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\CLSID\" + Clsid + @"\InprocServer32"))
                    {
                        k.SetValue("", ebmDll);
                        k.SetValue("ThreadingModel", "Apartment");
                    }
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Drive\shellex\FolderExtensions\" + Clsid))
                    {
                        k.SetValue("DriveMask", 0xFF, RegistryValueKind.DWord);
                    }

                    try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Directory\shellex\FolderExtensions\" + Clsid); } catch { }
                    try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Folder\shellex\FolderExtensions\" + Clsid); } catch { }
                }

                // Apply LaunchTo fix regardless of OS if applicable
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", true))
                    {
                        if (k != null) k.DeleteValue("LaunchTo", false);
                    }
                }
                catch { }
            }
            catch { }

            log("5/9 Adding AeroMicaGlass to Environment PATH...", 68);
            try
            {
                string curPath = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? "";
                bool alreadyInPath = false;
                foreach (string p in curPath.Split(';'))
                {
                    if (p.Trim().Equals(InstallDir, StringComparison.OrdinalIgnoreCase))
                    {
                        alreadyInPath = true;
                        break;
                    }
                }
                if (!alreadyInPath)
                {
                    string newPath = curPath.TrimEnd(';') + ";" + InstallDir;
                    Environment.SetEnvironmentVariable("Path", newPath, EnvironmentVariableTarget.User);
                }
            }
            catch { }

            log("6/9 Registering Windows logon task & startup service...", 78);
            try
            {
                string dbgExe = Path.Combine(InstallDir, @"DWMBlurGlass\DWMBlurGlass.exe");
                string taskCmd = string.Format("\"{0}\" runhost", dbgExe);

                Process.Start(new ProcessStartInfo {
                    FileName = "schtasks",
                    Arguments = "/delete /tn \"DWMBlurGlass_Extend\" /f",
                    CreateNoWindow = true,
                    UseShellExecute = false
                }).WaitForExit(3000);

                Process.Start(new ProcessStartInfo {
                    FileName = "schtasks",
                    Arguments = string.Format("/create /tn \"DWMBlurGlass_Extend\" /tr \"{0}\" /sc onlogon /rl highest /f", taskCmd),
                    CreateNoWindow = true,
                    UseShellExecute = false
                }).WaitForExit(4000);
            }
            catch { }

            SetStartupShortcut(runOnLogin);
            CreateUninstallerScript();

            log("7/9 Starting background engine & tray manager...", 88);
            try
            {
                Process.Start(new ProcessStartInfo {
                    FileName = "schtasks",
                    Arguments = "/run /tn \"DWMBlurGlass_Extend\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch { }

            string trayExe = Path.Combine(InstallDir, "Aislence.exe");
            if (launchNow && File.Exists(trayExe))
            {
                // Launch as standard Medium Integrity user so tray icon and UIPI work flawlessly
                bool started = ShellLauncher.LaunchAsStandardUser(trayExe, "", InstallDir);
                if (!started)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo {
                            FileName = trayExe,
                            WorkingDirectory = InstallDir,
                            UseShellExecute = true
                        });
                    }
                    catch { }
                }
            }

            log("8/9 Refreshing shell thumbnails and Explorer...", 95);
            FixFolderThumbnails();

            // Purge legacy AeroMicaGlass startup link if present
            try
            {
                string oldLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "AeroMicaGlass.lnk");
                if (File.Exists(oldLnk)) File.Delete(oldLnk);
            }
            catch { }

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

            if (openExplorer)
            {
                System.Threading.Thread.Sleep(500);
                StartExplorerOnDefault(@"C:\");
            }

            log("Installation completed successfully!", 100);
        }

        public static void PerformUninstall(Action<string, int> progressCallback)
        {
            Action<string, int> log = (msg, pct) => {
                if (progressCallback != null) progressCallback(msg, pct);
            };

            log("Stopping processes...", 20);
            KillProcess("Aislence"); KillProcess("AeroMicaGlass");
            KillProcess("DWMBlurGlass");

            log("Removing scheduled task...", 40);
            try
            {
                Process.Start(new ProcessStartInfo {
                    FileName = "schtasks",
                    Arguments = "/delete /tn \"DWMBlurGlass_Extend\" /f",
                    CreateNoWindow = true,
                    UseShellExecute = false
                }).WaitForExit(3000);
            }
            catch { }

            log("Removing startup shortcut & registry extensions...", 60);
            SetStartupShortcut(false);

            try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Drive\shellex\FolderExtensions\" + Clsid); } catch { }
            try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Directory\shellex\FolderExtensions\" + Clsid); } catch { }
            try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\Folder\shellex\FolderExtensions\" + Clsid); } catch { }
            try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\CLSID\" + Clsid + @"\InprocServer32"); } catch { }
            try { Registry.CurrentUser.DeleteSubKey(@"Software\Classes\CLSID\" + Clsid); } catch { }

            // Preserving user's LaunchTo preference (non-destructive)

            log("Removing from User PATH...", 75);
            try
            {
                string curPath = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? "";
                string[] parts = curPath.Split(';');
                System.Collections.Generic.List<string> filtered = new System.Collections.Generic.List<string>();
                foreach (string p in parts)
                {
                    if (!string.IsNullOrEmpty(p) && !p.Trim().Equals(InstallDir, StringComparison.OrdinalIgnoreCase))
                    {
                        filtered.Add(p);
                    }
                }
                Environment.SetEnvironmentVariable("Path", string.Join(";", filtered.ToArray()), EnvironmentVariableTarget.User);
            }
            catch { }

            log("Restarting Explorer to release hooks...", 85);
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
            System.Threading.Thread.Sleep(500);

            log("Cleaning directory...", 95);
            try
            {
                if (Directory.Exists(InstallDir))
                {
                    Directory.Delete(InstallDir, true);
                }
            }
            catch { }

            log("Aislence uninstalled completely.", 100);
        }

        public static void SetStartupShortcut(bool enable)
        {
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Aislence.lnk");
                if (enable)
                {
                    string target = Path.Combine(InstallDir, "Aislence.exe");
                    Type t = Type.GetTypeFromProgID("WScript.Shell");
                    if (t != null)
                    {
                        dynamic shell = Activator.CreateInstance(t);
                        dynamic sc = shell.CreateShortcut(lnk);
                        sc.TargetPath = target;
                        sc.WorkingDirectory = InstallDir;
                        sc.Description = "Aislence macOS Frosted Glass";
                        sc.Save();
                    }
                }
                else
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
            }
            catch { }
        }

        public static void FixFolderThumbnails()
        {
            try
            {
                string pt = @"C:\platform-tools";
                string ini = Path.Combine(pt, "desktop.ini");
                if (Directory.Exists(pt))
                {
                    if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
                    File.WriteAllText(ini, "[.ShellClassInfo]\r\nIconResource=C:\\Windows\\System32\\imageres.dll,3\r\n[ViewState]\r\nMode=\r\nVid=\r\nFolderType=Generic\r\n");
                    File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
                    File.SetAttributes(pt, File.GetAttributes(pt) | FileAttributes.ReadOnly);
                }

                IntPtr pPt = Marshal.StringToHGlobalAuto(pt);
                IntPtr pRoot = Marshal.StringToHGlobalAuto(@"C:\");
                SHChangeNotify(0x00002000, 0x0005, pPt, IntPtr.Zero);
                SHChangeNotify(0x00001000, 0x0005, pRoot, IntPtr.Zero);
                Marshal.FreeHGlobal(pPt);
                Marshal.FreeHGlobal(pRoot);
            }
            catch { }
        }

        public static void CreateUninstallerScript()
        {
            string uninstCmd = Path.Combine(InstallDir, "uninstall.cmd");
            string content = string.Format(
@"@echo off
title Aislence Uninstaller
echo ==============================================
echo        Aislence Complete Removal
echo ==============================================
echo.
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Requesting Administrator elevation...
    powershell -Command ""Start-Process '%~f0' -Verb RunAs""
    exit /b
)

echo 1. Stopping processes...
taskkill /F /IM Aislence.exe >nul 2>&1
taskkill /F /IM AeroMicaGlass.exe >nul 2>&1
taskkill /F /IM DWMBlurGlass.exe >nul 2>&1

echo 2. Removing scheduled task...
schtasks /delete /tn ""DWMBlurGlass_Extend"" /f >nul 2>&1

echo 3. Cleaning registry keys...
reg delete ""HKCU\Software\Classes\Drive\shellex\FolderExtensions\{0}"" /f >nul 2>&1
reg delete ""HKCU\Software\Classes\CLSID\{0}"" /f >nul 2>&1
reg delete ""HKCU\Software\Aislence"" /f >nul 2>&1

echo 4. Removing startup shortcut...
del ""%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Aislence.lnk"" >nul 2>&1
del ""%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\AeroMicaGlass.lnk"" >nul 2>&1

echo 5. Restarting Explorer cleanly using WMI breakaway...
powershell -WindowStyle Hidden -Command ""Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 800; Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{{ CommandLine = 'explorer.exe' }}"" >nul 2>&1

echo 6. Removing files...
timeout /t 2 /nobreak >nul
rmdir /s /q ""{1}"" >nul 2>&1

echo.
echo Aislence has been completely removed!
pause
", Clsid, InstallDir);

            try { File.WriteAllText(uninstCmd, content); } catch { }
        }

        public static void KillProcess(string procName)
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName(procName))
                {
                    try { p.Kill(); } catch { }
                }
            }
            catch { }
        }

        private static Icon _appIcon;
        public static Icon GetAppIcon()
        {
            if (_appIcon == null)
            {
                try
                {
                    _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                }
                catch
                {
                    _appIcon = SystemIcons.Application;
                }
            }
            return _appIcon;
        }

        public static Image GetHeaderImage()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("cyber_a_preview.png"))
                {
                    if (s != null) return Image.FromStream(s);
                }
            }
            catch { }

            string fallbackPng = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cyber_a_preview.png");
            if (File.Exists(fallbackPng))
            {
                try { return Image.FromFile(fallbackPng); } catch { }
            }
            return GetAppIcon().ToBitmap();
        }
    }

    public static class ShellLauncher
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, uint processId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(IntPtr hExistingToken, uint dwDesiredAccess, IntPtr lpTokenAttributes, int ImpersonationLevel, int TokenType, out IntPtr phNewToken);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool CreateProcessWithTokenW(IntPtr hToken, uint dwLogonFlags, string lpApplicationName, string lpCommandLine, uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory, ref STARTUPINFO lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint TOKEN_DUPLICATE = 0x0002;
        private const uint TOKEN_ASSIGN_PRIMARY = 0x0001;
        private const uint TOKEN_QUERY = 0x0008;
        private const int SecurityImpersonation = 2;
        private const int TokenPrimary = 1;

        public static bool LaunchAsStandardUser(string exePath, string arguments, string workingDir)
        {
            try
            {
                IntPtr hShell = GetShellWindow();
                if (hShell == IntPtr.Zero) return false;

                uint shellPid;
                GetWindowThreadProcessId(hShell, out shellPid);
                if (shellPid == 0) return false;

                IntPtr hShellProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, shellPid);
                if (hShellProcess == IntPtr.Zero) return false;

                IntPtr hShellToken;
                if (!OpenProcessToken(hShellProcess, TOKEN_DUPLICATE | TOKEN_ASSIGN_PRIMARY | TOKEN_QUERY, out hShellToken))
                {
                    CloseHandle(hShellProcess);
                    return false;
                }

                IntPtr hNewToken;
                if (!DuplicateTokenEx(hShellToken, TOKEN_ASSIGN_PRIMARY | TOKEN_DUPLICATE | TOKEN_QUERY, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out hNewToken))
                {
                    CloseHandle(hShellToken);
                    CloseHandle(hShellProcess);
                    return false;
                }

                STARTUPINFO si = new STARTUPINFO();
                si.cb = Marshal.SizeOf(si);
                PROCESS_INFORMATION pi;

                string cmdLine = string.IsNullOrEmpty(arguments) ? string.Format("\"{0}\"", exePath) : string.Format("\"{0}\" {1}", exePath, arguments);
                bool success = CreateProcessWithTokenW(hNewToken, 0, null, cmdLine, 0, IntPtr.Zero, workingDir, ref si, out pi);

                if (success)
                {
                    CloseHandle(pi.hProcess);
                    CloseHandle(pi.hThread);
                }

                CloseHandle(hNewToken);
                CloseHandle(hShellToken);
                CloseHandle(hShellProcess);
                return success;
            }
            catch
            {
                return false;
            }
        }
    }

    public static class SetupUtils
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

    public class SetupGlassCard : Panel
    {
        public int CornerRadius = 14;
        public Color BorderColor = Color.FromArgb(40, 48, 66);
        public Color FillColor = Color.FromArgb(20, 24, 34);

        public SetupGlassCard()
        {
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.BackColor = Color.FromArgb(12, 14, 20);
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (e.Control != null) e.Control.BackColor = FillColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            Rectangle r = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = SetupUtils.GetRoundedRect(r, CornerRadius))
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

    public class SetupCurvedToggle : Control
    {
        private bool _checked = false;
        public string Title = "";
        public string Subtitle = "";
        public event EventHandler CheckedChanged;

        public SetupCurvedToggle(string title, string subtitle, bool initialChecked)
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

            using (GraphicsPath pillPath = SetupUtils.GetRoundedRect(swRect, swH / 2))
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

    public class SetupCurvedProgressBar : Control
    {
        private int _val = 0;
        public int Value
        {
            get { return _val; }
            set {
                _val = Math.Max(0, Math.Min(100, value));
                this.Invalidate();
            }
        }

        public SetupCurvedProgressBar()
        {
            this.BackColor = Color.FromArgb(12, 14, 20);
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bBg = new SolidBrush(this.BackColor))
            {
                e.Graphics.FillRectangle(bBg, this.ClientRectangle);
            }

            Rectangle r = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            int radius = this.Height / 2;

            using (GraphicsPath path = SetupUtils.GetRoundedRect(r, radius))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(24, 30, 42)))
            {
                e.Graphics.FillPath(b, path);
            }

            if (_val > 0)
            {
                int fillW = Math.Max(this.Height, (int)(r.Width * (_val / 100.0f)));
                Rectangle fillR = new Rectangle(0, 0, fillW, r.Height);
                using (GraphicsPath fPath = SetupUtils.GetRoundedRect(fillR, radius))
                using (LinearGradientBrush lgb = new LinearGradientBrush(fillR, Color.FromArgb(56, 225, 255), Color.FromArgb(140, 92, 255), LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillPath(lgb, fPath);
                }
            }
        }
    }

    public class SetupCurvedButton : Control
    {
        public bool IsPrimary = false;
        private bool _isHover = false;

        public SetupCurvedButton(string text, bool primary, Color parentBack)
        {
            this.Text = text;
            this.IsPrimary = primary;
            this.BackColor = parentBack;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI Semibold", 9.8f);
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

            using (GraphicsPath path = SetupUtils.GetRoundedRect(r, radius))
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

    public class ModernInstallerForm : Form
    {
        private Label lblStatus;
        private SetupCurvedProgressBar progressBar;
        private SetupCurvedButton btnInstall;
        private SetupCurvedButton btnUninstall;
        private SetupCurvedToggle swStartup;
        private SetupCurvedToggle swLaunch;
        private SetupCurvedToggle swOpenExp;

        public ModernInstallerForm()
        {
            this.Text = "Aislence Setup";
            this.Size = new Size(560, 520);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(12, 14, 20);
            this.ForeColor = Color.White;
            this.Font = new Font("Segoe UI", 9f);
            this.Icon = Program.GetAppIcon();

            int dark = 1;
            Program.DwmSetWindowAttribute(this.Handle, 20, ref dark, sizeof(int));
            int backdrop = 3;
            Program.DwmSetWindowAttribute(this.Handle, 38, ref backdrop, sizeof(int));
            int corner = 2;
            Program.DwmSetWindowAttribute(this.Handle, 33, ref corner, sizeof(int));
            this.Opacity = 0.96;

            BuildUi();
        }

        private void BuildUi()
        {
            // Header
            Panel hdr = new Panel { Location = new Point(0, 0), Size = new Size(560, 80), BackColor = Color.FromArgb(16, 19, 28) };
            hdr.Paint += (s, e) => {
                using (Pen p = new Pen(Color.FromArgb(32, 38, 54), 1f))
                {
                    e.Graphics.DrawLine(p, 0, 79, 560, 79);
                }
            };
            this.Controls.Add(hdr);

            PictureBox pbIcon = new PictureBox {
                Location = new Point(20, 15),
                Size = new Size(50, 50),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = Program.GetHeaderImage()
            };
            hdr.Controls.Add(pbIcon);

            Label title = new Label {
                Text = "Aislence Installer",
                Font = new Font("Segoe UI Semibold", 14f),
                ForeColor = Color.FromArgb(240, 245, 255),
                Location = new Point(80, 16),
                AutoSize = true,
                UseMnemonic = false
            };
            hdr.Controls.Add(title);

            Label subtitle = new Label {
                Text = "Frosted Glass, macOS Traffic Lights & Translucency Subsystem",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(135, 150, 175),
                Location = new Point(82, 44),
                AutoSize = true,
                UseMnemonic = false
            };
            hdr.Controls.Add(subtitle);

            // Card Options
            SetupGlassCard card = new SetupGlassCard {
                Location = new Point(20, 96),
                Size = new Size(504, 205)
            };
            this.Controls.Add(card);

            Label cardTitle = new Label {
                Text = "Installation Configuration",
                Font = new Font("Segoe UI Semibold", 10f),
                ForeColor = Color.FromArgb(56, 225, 255),
                Location = new Point(16, 12),
                AutoSize = true,
                UseMnemonic = false
            };
            card.Controls.Add(cardTitle);

            swStartup = new SetupCurvedToggle("Start Aislence on Windows Login", "Launch silently in background into System Tray", true) {
                Location = new Point(14, 42),
                Size = new Size(476, 44)
            };
            card.Controls.Add(swStartup);

            swLaunch = new SetupCurvedToggle("Launch Aislence Tray Immediately", "Starts the tray icon manager upon installation completion", true) {
                Location = new Point(14, 94),
                Size = new Size(476, 44)
            };
            card.Controls.Add(swLaunch);

            swOpenExp = new SetupCurvedToggle("Open File Explorer Window to Preview", "Launches a new File Explorer window to demonstrate glass", true) {
                Location = new Point(14, 146),
                Size = new Size(476, 44)
            };
            card.Controls.Add(swOpenExp);

            // Status Label
            lblStatus = new Label {
                Text = "Ready to install Aislence.",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(140, 155, 180),
                Location = new Point(20, 318),
                Size = new Size(504, 20),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            this.Controls.Add(lblStatus);

            // Progress Bar
            progressBar = new SetupCurvedProgressBar {
                Location = new Point(20, 345),
                Size = new Size(504, 14),
                Value = 0
            };
            this.Controls.Add(progressBar);

            // Action Buttons
            btnUninstall = new SetupCurvedButton("Uninstall", false, Color.FromArgb(12, 14, 20)) {
                Location = new Point(20, 420),
                Size = new Size(130, 40)
            };
            btnUninstall.Click += (s, e) => DoUninstall();
            this.Controls.Add(btnUninstall);

            btnInstall = new SetupCurvedButton("Install Aislence", true, Color.FromArgb(12, 14, 20)) {
                Location = new Point(344, 420),
                Size = new Size(180, 40)
            };
            btnInstall.Click += (s, e) => DoInstall();
            this.Controls.Add(btnInstall);
        }

        private void DoInstall()
        {
            btnInstall.Enabled = false;
            btnUninstall.Enabled = false;
            swStartup.Enabled = false;
            swLaunch.Enabled = false;
            swOpenExp.Enabled = false;

            bool runOnLogin = swStartup.Checked;
            bool launchNow = swLaunch.Checked;
            bool openExp = swOpenExp.Checked;

            System.Threading.ThreadPool.QueueUserWorkItem((state) => {
                try
                {
                    Program.PerformInstall((msg, pct) => {
                        this.BeginInvoke((Action)(() => {
                            lblStatus.Text = msg;
                            progressBar.Value = pct;
                        }));
                    }, runOnLogin, launchNow, openExp);

                    this.BeginInvoke((Action)(() => {
                        MessageBox.Show("Aislence installed and applied successfully!\nCheck the System Tray icon to adjust your settings anytime.", "Installation Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        this.Close();
                    }));
                }
                catch (Exception ex)
                {
                    this.BeginInvoke((Action)(() => {
                        MessageBox.Show("Installation error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        btnInstall.Enabled = true;
                        btnUninstall.Enabled = true;
                    }));
                }
            });
        }

        private void DoUninstall()
        {
            btnInstall.Enabled = false;
            btnUninstall.Enabled = false;

            System.Threading.ThreadPool.QueueUserWorkItem((state) => {
                try
                {
                    Program.PerformUninstall((msg, pct) => {
                        this.BeginInvoke((Action)(() => {
                            lblStatus.Text = msg;
                            progressBar.Value = pct;
                        }));
                    });

                    this.BeginInvoke((Action)(() => {
                        MessageBox.Show("Aislence was completely removed from your system.", "Uninstallation Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        this.Close();
                    }));
                }
                catch (Exception ex)
                {
                    this.BeginInvoke((Action)(() => {
                        MessageBox.Show("Uninstall error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        btnInstall.Enabled = true;
                        btnUninstall.Enabled = true;
                    }));
                }
            });
        }
    }
}
