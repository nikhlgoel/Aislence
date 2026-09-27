@echo off
reg add "HKLM\SOFTWARE\Windhawk\Engine\Mods\windows-11-taskbar-styler\Settings" /v "xamlDiagnosticsHandling" /t REG_SZ /d "allow" /f >nul 2>&1
reg add "HKLM\SOFTWARE\Windhawk\Engine\Mods\windows-11-file-explorer-styler\Settings" /v "xamlDiagnosticsHandling" /t REG_SZ /d "allow" /f >nul 2>&1
