import os

scratch_setup_cs = r'D:\main\projects\temp\Aislence\scratch\AeroMicaGlass_Setup.cs'
target_setup_cs = r'D:\main\projects\temp\Aislence\installer\Aislence_Setup.cs'

with open(scratch_setup_cs, 'r', encoding='utf-8') as f:
    code = f.read()

# 1. Namespaces and Branding
code = code.replace('namespace AeroMicaGlassSetup', 'namespace AislenceSetup')
code = code.replace('public const string AppName = "AeroMicaGlass";', 'public const string AppName = "Aislence";')
code = code.replace(r'public const string InstallDir = @"C:\AeroMicaGlass";', r'public const string InstallDir = @"C:\Aislence";')
code = code.replace(r'@"\Software\AeroMicaGlass"', r'@"\Software\Aislence"')
code = code.replace(r'Software\AeroMicaGlass', r'Software\Aislence')
code = code.replace('KillProcess("AeroMicaGlass");', 'KillProcess("Aislence"); KillProcess("AeroMicaGlass");')
code = code.replace('trayExe = Path.Combine(InstallDir, "AeroMicaGlass.exe");', 'trayExe = Path.Combine(InstallDir, "Aislence.exe");')
code = code.replace('"AeroMicaGlass.exe"', '"Aislence.exe"')
code = code.replace('"AeroMicaGlass.lnk"', '"Aislence.lnk"')
code = code.replace('"AeroMicaGlass Windows Translucency"', '"Aislence macOS Frosted Glass"')
code = code.replace('"AeroMicaGlass Setup"', '"Aislence Setup"')
code = code.replace('"AeroMicaGlass Installer"', '"Aislence Installer"')
code = code.replace('"Install AeroMicaGlass"', '"Install Aislence"')
code = code.replace('"Start AeroMicaGlass on Windows Login"', '"Start Aislence on Windows Login"')
code = code.replace('"Launch AeroMicaGlass Tray Immediately"', '"Launch Aislence Tray Immediately"')
code = code.replace('"Ready to install AeroMicaGlass."', '"Ready to install Aislence."')
code = code.replace('"AeroMicaGlass installed and applied successfully!', '"Aislence installed and applied successfully!')
code = code.replace('"AeroMicaGlass was completely removed from your system."', '"Aislence was completely removed from your system."')
code = code.replace('"AeroMicaGlass uninstalled completely."', '"Aislence uninstalled completely."')
code = code.replace('AeroMicaGlass Complete Removal', 'Aislence Complete Removal')
code = code.replace('title AeroMicaGlass Uninstaller', 'title Aislence Uninstaller')
code = code.replace('echo AeroMicaGlass has been completely removed!', 'echo Aislence has been completely removed!')

# 2. Add Windhawk Fix and AeroMicaGlass Migration into Install()
old_kill_step = """            log("1/9 Terminating running instances...", 10);
            KillProcess("Aislence"); KillProcess("AeroMicaGlass");
            KillProcess("DWMBlurGlass");
            System.Threading.Thread.Sleep(400);

            log("2/9 Extracting optimized payload files...", 25);
            Directory.CreateDirectory(InstallDir);"""

new_kill_step = """            log("1/9 Terminating running instances & resolving mod conflicts...", 10);
            KillProcess("Aislence"); KillProcess("AeroMicaGlass");
            KillProcess("DWMBlurGlass");
            System.Threading.Thread.Sleep(400);

            // Auto-resolve Windhawk XAML diagnostics conflict
            try
            {
                string[] modKeys = new string[] {
                    @"SOFTWARE\\Windhawk\\Engine\\Mods\\windows-11-taskbar-styler\\Settings",
                    @"SOFTWARE\\Windhawk\\Engine\\Mods\\windows-11-file-explorer-styler\\Settings"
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

            // Migrate symbols from legacy C:\\AeroMicaGlass if present
            try
            {
                string legacySymbols = @"C:\\AeroMicaGlass\\DWMBlurGlass\\data\\symbols";
                string newSymbols = Path.Combine(InstallDir, @"DWMBlurGlass\\data\\symbols");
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
            Directory.CreateDirectory(InstallDir);"""

assert old_kill_step in code, "old_kill_step not found in code"
code = code.replace(old_kill_step, new_kill_step)

# 3. Clean up legacy C:\AeroMicaGlass shortcut and safe restart in Step 8
old_step_8 = """            log("8/9 Refreshing shell thumbnails and Explorer...", 95);
            FixFolderThumbnails();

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
            StartExplorerOnDefault();"""

new_step_8 = """            log("8/9 Refreshing shell thumbnails and Explorer...", 95);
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
            StartExplorerOnDefault();"""

assert old_step_8 in code, "old_step_8 not found"
code = code.replace(old_step_8, new_step_8)

# 4. In Uninstall(): remove destructive LaunchTo deletion
old_launch_to = """            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", true))
                {
                    if (k != null) k.DeleteValue("LaunchTo", false);
                }
            }
            catch { }"""

new_launch_to = """            // Preserving user's LaunchTo preference (non-destructive)"""

assert old_launch_to in code, "old_launch_to not found"
code = code.replace(old_launch_to, new_launch_to)

# 5. In uninstall.cmd: enforce WMI breakaway for explorer restart
old_uninst_cmd = """echo 5. Restarting Explorer to unload DLLs...
taskkill /f /im explorer.exe >nul 2>&1
timeout /t 1 /nobreak >nul
start explorer.exe"""

new_uninst_cmd = """echo 5. Restarting Explorer cleanly using WMI breakaway...
powershell -WindowStyle Hidden -Command "Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 800; Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = 'explorer.exe' }" >nul 2>&1"""

assert old_uninst_cmd in code, "old_uninst_cmd not found"
code = code.replace(old_uninst_cmd, new_uninst_cmd)

# Also remove LaunchTo deletion from uninstall.cmd string
code = code.replace('reg delete "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced" /v "LaunchTo" /f >nul 2>&1\r\n', '')
code = code.replace('reg delete "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced" /v "LaunchTo" /f >nul 2>&1\n', '')

with open(target_setup_cs, 'w', encoding='utf-8') as f:
    f.write(code)

print('Successfully generated installer\\Aislence_Setup.cs!')
