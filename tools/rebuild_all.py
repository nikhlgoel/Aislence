import os, sys, zipfile, subprocess, shutil

base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
src_dir = os.path.join(base_dir, 'src')
installer_dir = os.path.join(base_dir, 'installer')
payload_dir = os.path.join(base_dir, 'payload')
assets_dir = os.path.join(base_dir, 'assets')
bin_dir = os.path.join(base_dir, 'bin')
os.makedirs(bin_dir, exist_ok=True)

csc_exe = r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
icon_path = os.path.join(assets_dir, 'aislence.ico')
preview_path = os.path.join(assets_dir, 'aislence_preview.png')

# 1. Compile Main Application: Aislence.exe
print("[1/4] Compiling Aislence.exe...")
aislence_cs = os.path.join(src_dir, 'Aislence.cs')
aislence_exe = os.path.join(bin_dir, 'Aislence.exe')

cmd_aislence = [
    csc_exe,
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    f'/win32icon:{icon_path}',
    '/r:System.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Management.dll',
    f'/out:{aislence_exe}',
    aislence_cs
]
subprocess.run(cmd_aislence, check=True)
print(f"Compiled: {aislence_exe} ({os.path.getsize(aislence_exe)} bytes)")

# 2. Update payload directory
print("[2/4] Updating payload staging...")
shutil.copy2(aislence_exe, os.path.join(payload_dir, 'Aislence.exe'))
if os.path.exists(icon_path):
    shutil.copy2(icon_path, os.path.join(payload_dir, 'aislence.ico'))
if os.path.exists(preview_path):
    shutil.copy2(preview_path, os.path.join(payload_dir, 'aislence_preview.png'))

payload_zip = os.path.join(bin_dir, 'payload.zip')
if os.path.exists(payload_zip): os.remove(payload_zip)

with zipfile.ZipFile(payload_zip, 'w', zipfile.ZIP_DEFLATED) as zf:
    for root, dirs, files in os.walk(payload_dir):
        for f in files:
            full = os.path.join(root, f)
            rel = os.path.relpath(full, payload_dir)
            zf.write(full, rel)
print(f"Created payload archive: {payload_zip} ({os.path.getsize(payload_zip)} bytes)")

# 3. Compile Installer: Aislence_Setup.exe
print("[3/4] Compiling Aislence_Setup.exe...")
setup_cs = os.path.join(installer_dir, 'Aislence_Setup.cs')
setup_exe = os.path.join(bin_dir, 'Aislence_Setup.exe')

cmd_setup = [
    csc_exe,
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    f'/win32icon:{icon_path}',
    f'/resource:{payload_zip},payload.zip',
    '/r:System.dll,System.Windows.Forms.dll,System.Drawing.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll',
    f'/out:{setup_exe}',
    setup_cs
]
subprocess.run(cmd_setup, check=True)
print(f"Compiled: {setup_exe} ({os.path.getsize(setup_exe)} bytes)")

# 4. Package distribution archives
print("[4/4] Creating distribution archives...")
dist_dir = os.path.join(bin_dir, 'dist_pkg')
if os.path.exists(dist_dir): shutil.rmtree(dist_dir)
os.makedirs(dist_dir)

shutil.copy2(setup_exe, os.path.join(dist_dir, 'Aislence_Setup.exe'))
shutil.copy2(icon_path, os.path.join(dist_dir, 'aislence.ico'))

readme_text = """========================================================================
  Aislence - macOS Frosted Mica Glass & Translucency for Windows 11
========================================================================

FEATURES:
1. Authentic macOS Acrylic, Mica, & Crystal Glass for Windows 11 File Explorer
2. Zero-latency macOS Traffic Light Caption Buttons (Red, Yellow, Green)
3. Adaptive Scrim Engine: Dynamic luminance balancing for guaranteed text readability
4. Zero-Flicker Focus Guard: Subtle monochrome dot rendering when unfocused
5. Real-Time Wallpaper Accent Color Synchronization
6. Hardware-Accelerated 120Hz/144Hz Backdrop Compositing
7. Self-Healing Microsoft Symbol Resolution across monthly Windows Updates

INSTALLATION:
1. Run "Aislence_Setup.exe".
2. Click "Install Aislence".
3. The background tray engine and compositor will initialize automatically.

UNINSTALLATION:
Run "Aislence_Setup.exe /U" or use the Settings dialog in the System Tray.
========================================================================
"""
with open(os.path.join(dist_dir, 'README.txt'), 'w', encoding='utf-8') as f:
    f.write(readme_text)

targets = [
    os.path.join(bin_dir, 'Aislence_Setup.zip'),
    r'C:\Users\datan\Desktop\Aislence_Setup.zip',
    r'D:\ext\Aislence_Setup.zip'
]

for t in targets:
    try:
        os.makedirs(os.path.dirname(t), exist_ok=True)
        if os.path.exists(t): os.remove(t)
        with zipfile.ZipFile(t, 'w', zipfile.ZIP_DEFLATED) as zf:
            for f in os.listdir(dist_dir):
                fp = os.path.join(dist_dir, f)
                zf.write(fp, f)
        print(f"Created package: {t} ({os.path.getsize(t)} bytes)")
    except Exception as ex:
        print(f"Note: Could not write {t}: {ex}")

shutil.rmtree(dist_dir)
print("Build and distribution packaging completed successfully.")
