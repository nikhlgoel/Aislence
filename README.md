# Aislence

> High-performance Windows 11 customization subsystem delivering authentic macOS-inspired frosted glass aesthetics, zero-drift traffic light caption buttons, and real-time dynamic theming.

![Aislence Icon](assets/aislence_preview.png)

---

## Overview

**Aislence** transforms the Windows 11 desktop and File Explorer experience. By uniting low-level Desktop Window Manager (DWM) DirectComposition hooks, in-process XAML Diagnostics tree manipulation, and a hardware-accelerated WinForms tray engine, Aislence achieves fluid macOS aesthetics without compromising system stability or battery performance.

---

## Key Features

- **Authentic macOS Frosted Acrylic & Mica Glass**: GPU-accelerated backdrop blur and custom frame diffusion with 120Hz/144Hz high refresh-rate support.
- **Zero-Drift Traffic Light Buttons**: Responsive macOS Red, Yellow, and Green buttons attached via kernel `EVENT_OBJECT_LOCATIONCHANGE` hooks, maintaining zero-pixel drift during rapid window dragging.
- **Adaptive Scrim & Contrast Guard**: Perceived luminance analysis ensures white text and folder names in File Explorer remain legible over bright backgrounds.
- **Zero-Flicker Focus Guard**: Unfocused Explorer windows render subtle macOS-style muted dots, eliminating jarring button pop-ins when switching between apps.
- **Real-Time Wallpaper Accent Synchronization**: Listens to system colorization broadcasts (`WM_DWMCOLORIZATIONCOLORCHANGED` / `WM_SETTINGCHANGE`) to infuse your wallpaper's palette into the glass backdrop.
- **Self-Healing Microsoft Symbols**: In-app parsing of CodeView `RSDS` GUID headers to download matching `.pdb` files from Microsoft symbol servers across monthly Windows Updates.
- **Safe Explorer Lifecycle Management**: WMI breakaway process creation prevents black screen lockouts during restarts.

---

## Architecture (4-Tier System)

```
Aislence Subsystem
├── Tier 1: System Tray & Overlay Engine (src/Aislence.cs - C# .NET 4.8)
├── Tier 2: In-Process Shell Extension (payload/ExplorerBlurMica/ - Native C++)
├── Tier 3: DWM Compositor Host (payload/DWMBlurGlass/ - Native DirectComposition Hook)
└── Tier 4: One-Click Installer (installer/Aislence_Setup.cs - Embedded Single-File Setup)
```

---

## Installation & Usage

1. Download or compile `Aislence_Setup.exe`.
2. Run the installer and click **Install Aislence**.
3. The background tray engine and compositor will initialize automatically.
4. Access settings anytime via the System Tray icon.

To uninstall:
Run `Aislence_Setup.exe /U` or use the Uninstall option within the Control Center.

---

## Technical Attribution & Credits

Aislence coordinates several foundational open-source technologies:
- **ExplorerBlurMica** by Maplespe (GPL-3.0) — In-process XAML diagnostics hook for File Explorer.
- **DWMBlurGlass** by Maplespe (GPL-3.0) — DWM DirectComposition backdrop compositor.
- **TranslucentTB & Windhawk** — Reference architectures for modern WinUI visual tree management.

For full disclosure and detailed technical attributions, see [ATTRIBUTION.md](docs/ATTRIBUTION.md).

---

## License

This project is licensed under the **GNU General Public License v3.0 (GPL-3.0)**. See the [LICENSE](LICENSE) file for details.
