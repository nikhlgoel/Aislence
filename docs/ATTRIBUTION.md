# Open-Source Attribution & Technical Credits

Project **Aislence** is built as a unified 4-tier desktop customization subsystem for Windows 11. To ensure complete transparency, academic integrity, and respect for the open-source community, this document provides comprehensive attribution for the foundational open-source technologies integrated into and leveraged by this project.

---

## 1. Upstream Projects & Core Technologies

### **A. ExplorerBlurMica**
- **Original Author**: Maplespe ([GitHub Repository](https://github.com/Maplespe/ExplorerBlurMica))
- **License**: GNU General Public License v3.0 (GPL-3.0)
- **Role in Aislence**: Serves as the Tier 2 in-process native 64-bit shell extension (`ExplorerBlurMica.dll`). It is registered under `HKCU\Software\Classes\Drive\shellex\FolderExtensions\{887D3A6A-502E-4AF5-9CE6-D515E12AFE89}`.
- **Mechanism**: Attaches to `explorer.exe` and hooks the Windows Runtime XAML Diagnostics API (`IXamlDiagnostics`, `IVisualTreeService3`, `InitializeXamlDiagnosticsEx`) to clear the opaque XAML modern background layer and apply translucent acrylic/mica effects to the tab bar, navigation pane, and address bar.

### **B. DWMBlurGlass**
- **Original Author**: Maplespe ([GitHub Repository](https://github.com/Maplespe/DWMBlurGlass))
- **License**: GNU General Public License v3.0 (GPL-3.0)
- **Role in Aislence**: Serves as the Tier 3 Desktop Window Manager compositor hook host (`DWMBlurGlass.exe runhost` / `DWMBlurGlassExt.dll`).
- **Mechanism**: Injects into `dwm.exe` using dynamically resolved Microsoft PDB debug symbols (`dwmcore.dll`, `uDWM.dll`) to hook DirectComposition shaders and render GPU-accelerated backdrop blur, high refresh-rate (120Hz/144Hz) compositing, and custom frame border diffusion.

### **C. TranslucentTB & ExplorerTAP**
- **Original Authors**: TranslucentTB Team ([GitHub Repository](https://github.com/TranslucentTB/TranslucentTB))
- **License**: GNU General Public License v3.0 (GPL-3.0)
- **Contribution**: The foundational architectural patterns for WinUI visual tree navigation and TAP (Test Automation Platform) diagnostics consumer handling originated within the TranslucentTB / ExplorerTAP implementation.

### **D. Windhawk & Windows 11 Stylers**
- **Original Authors**: Ramen Software ([Windhawk Repository](https://github.com/ramensoftware/windhawk-mods))
- **License**: Community / Open Source
- **Contribution**: Reference implementations for `InitializeXamlDiagnosticsEx` multi-consumer handling (`xamlDiagnosticsHandling`) and WinUI modern theme resource manipulation.

---

## 2. Aislence Custom Engineering & Unification

While utilizing upstream native components for deep compositor and shell hooks, **Aislence** introduces extensive original architecture authored by Nikhil Goel (`nikhlgoel`):

1. **System Tray & Window Tracking Engine (`src\Aislence.cs`)**:
   - High-performance C# WinForms background subsystem with named mutex lifecycle management.
   - Low-latency `EVENT_OBJECT_LOCATIONCHANGE` (`0x800B`) kernel event hook providing 0-drift attachment during mouse dragging and window shaking.
   - Native Win32 window ownership integration (`GWLP_HWNDPARENT`) ensuring the OS automatically manages Z-order relative to File Explorer.
   - Zero-flicker inactive window state rendering (authentic macOS monochrome soft dots).

2. **Adaptive Backdrop Scrim & Contrast Guard**:
   - Mathematical perceived luminance calculation ($L = 0.299R + 0.587G + 0.114B$) preventing white text washout over bright wallpapers or backdrops.
   - Dynamic real-time wallpaper accent color synchronization hooking `WM_DWMCOLORIZATIONCOLORCHANGED` and `WM_SETTINGCHANGE`.

3. **Self-Healing Microsoft Symbols Engine (`SymbolManager`)**:
   - In-app parsing of CodeView `RSDS` GUID headers from `dwmcore.dll` and `uDWM.dll`.
   - Atomic staged downloading over TLS 1.2/1.3 with size verification from Microsoft's public symbol servers.

4. **Safe Lifecycle & Installer System (`installer\Aislence_Setup.cs`)**:
   - WMI breakaway Explorer process spawning (`Win32_Process.Create`) to prevent Windows 11 black screen lockouts.
   - Automated migration and cleanup from legacy installations.
   - Embedded single-file deployment package.
