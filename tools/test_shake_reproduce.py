import os, subprocess, time, ctypes
from ctypes import wintypes

u32 = ctypes.windll.user32
k32 = ctypes.windll.kernel32

hdesk = u32.OpenDesktopW('Default', 0, False, 0x01FF)
if hdesk: u32.SetThreadDesktop(hdesk)

# Find or open Notepad
h_np = u32.FindWindowW('Notepad', None)
if not h_np:
    print("Opening Notepad...")
    subprocess.Popen(['notepad.exe'])
    time.sleep(1.5)
    h_np = u32.FindWindowW('Notepad', None)
print("Notepad HWND:", hex(h_np) if h_np else "None")

# Find Explorer
h_exp = u32.FindWindowW('CabinetWClass', None)
print("Explorer HWND:", hex(h_exp) if h_exp else "None")

if h_np and h_exp:
    # Position Notepad at (100, 100, 1000, 700)
    u32.SetWindowPos(h_np, 0, 100, 100, 1000, 700, 0x0040)
    # Bring Notepad to front first
    u32.ShowWindow(h_np, 9)
    u32.SetForegroundWindow(h_np)
    time.sleep(0.5)

    # Now position Explorer overlapping Notepad at (200, 150, 900, 600)
    u32.SetWindowPos(h_exp, 0, 200, 150, 900, 600, 0x0040)
    u32.ShowWindow(h_exp, 9)
    u32.BringWindowToTop(h_exp)
    u32.SetForegroundWindow(h_exp)
    time.sleep(0.5)

    print("Simulating window drag/shake...")
    start_time = time.time()
    for i in range(30):
        dx = int(30 * (1 if i % 2 == 0 else -1))
        u32.SetWindowPos(h_exp, 0, 200 + dx, 150, 900, 600, 0x0004 | 0x0001) # SWP_NOZORDER | SWP_NOSIZE
        time.sleep(0.016) # ~60fps
    print(f"Finished 30 move frames in {time.time() - start_time:.3f}s")
