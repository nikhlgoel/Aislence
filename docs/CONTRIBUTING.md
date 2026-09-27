# Contributing to Project Aislence

Thank you for your interest in contributing to **Aislence**!

## Development Guidelines

1. **Architecture Integrity**:
   - Changes to the C# tray engine must be made in `src\Aislence.cs`.
   - Changes to the installer must be made in `installer\Aislence_Setup.cs`.
   - Rebuilding and packaging must be verified using `py -3.12 tools\rebuild_all.py`.

2. **Critical Safety Rules**:
   - **Never kill `explorer.exe` without WMI breakaway**: All restarts must use `Invoke-CimMethod -ClassName Win32_Process -MethodName Create` or `Program.RestartExplorer()`.
   - **Respect native window ownership**: Overlay caption windows must maintain `GWLP_HWNDPARENT` binding to ensure Windows OS manages Z-ordering cleanly.
   - **Throttled GDI Calls**: Do not execute GDI pixel sampling (`GetPixel`) during rapid drag loops (`EVENT_OBJECT_LOCATIONCHANGE`).

3. **Code Style**:
   - Keep P/Invoke declarations clean and explicit with correct Win32 types.
   - Guard against null references and handle external COM/registry exceptions gracefully.
   - Do not include co-author metadata trailers in git commit messages.
