import os, sys, time, ctypes, struct, subprocess
from ctypes import wintypes
from PIL import Image

u32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32
k32 = ctypes.windll.kernel32

hdesk = u32.OpenDesktopW('Default', 0, False, 0x01FF)
if hdesk: u32.SetThreadDesktop(hdesk)

# Check if Aislence.exe is running, launch if not
proc = subprocess.run(['powershell', '-Command', "Get-Process -Name Aislence -ErrorAction SilentlyContinue"], capture_output=True, text=True)
if 'Aislence' not in proc.stdout:
    base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    exe_path = os.path.join(base_dir, 'bin', 'Aislence.exe')
    print("Launching Aislence.exe:", exe_path)
    subprocess.Popen([exe_path])
    time.sleep(2.0)

# Find Explorer window
h_exp = u32.FindWindowW('CabinetWClass', None)
if not h_exp:
    print("Launching Explorer...")
    subprocess.run(['powershell', '-Command', "Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = 'explorer.exe C:\\' }"], capture_output=True)
    time.sleep(2.5)
    h_exp = u32.FindWindowW('CabinetWClass', None)

print("Explorer HWND:", hex(h_exp) if h_exp else "None")
if not h_exp:
    print("Error: Could not find or open Explorer window.")
    sys.exit(1)

fg = u32.GetForegroundWindow()
cur_tid = k32.GetCurrentThreadId()
fg_tid = u32.GetWindowThreadProcessId(fg, None)
exp_tid = u32.GetWindowThreadProcessId(h_exp, None)

u32.AttachThreadInput(cur_tid, fg_tid, True)
u32.AttachThreadInput(cur_tid, exp_tid, True)

u32.ShowWindow(h_exp, 9) # SW_RESTORE
u32.BringWindowToTop(h_exp)
u32.SetForegroundWindow(h_exp)

u32.AttachThreadInput(cur_tid, fg_tid, False)
u32.AttachThreadInput(cur_tid, exp_tid, False)
time.sleep(1.0)

wr = wintypes.RECT()
u32.GetWindowRect(h_exp, ctypes.byref(wr))
win_w = wr.right - wr.left
win_h = wr.bottom - wr.top
print(f"Explorer Rect: left={wr.left}, top={wr.top}, right={wr.right}, bottom={wr.bottom} (w={win_w}, h={win_h})")

def capture_rect(x, y, w, h, outfile):
    hdc_src = u32.GetDC(0)
    hdc_mem = gdi32.CreateCompatibleDC(hdc_src)
    hbmp = gdi32.CreateCompatibleBitmap(hdc_src, w, h)
    gdi32.SelectObject(hdc_mem, hbmp)
    # 0x40CC0020 = SRCCOPY | CAPTUREBLT
    gdi32.BitBlt(hdc_mem, 0, 0, w, h, hdc_src, x, y, 0x40CC0020)
    bmpinfo = bytearray(40)
    struct.pack_into('<IiiHHIIIIII', bmpinfo, 0, 40, w, -h, 1, 32, 0, w * h * 4, 0, 0, 0, 0)
    buf = bytearray(w * h * 4)
    gdi32.GetDIBits(hdc_mem, hbmp, 0, h, (ctypes.c_char * len(buf)).from_buffer(buf), (ctypes.c_char * 40).from_buffer(bmpinfo), 0)
    im = Image.frombuffer('RGBA', (w, h), bytes(buf), 'raw', 'BGRA', 0, 1)
    im.save(outfile)
    print(f"Captured ({w}x{h}) from ({x},{y}) -> {outfile}")
    gdi32.DeleteObject(hbmp)
    gdi32.DeleteDC(hdc_mem)
    u32.ReleaseDC(0, hdc_src)

tools_dir = os.path.dirname(os.path.abspath(__file__))
# Capture Top-Left
capture_rect(wr.left, wr.top, 220, 50, os.path.join(tools_dir, 'explorer_top_left.png'))

# Capture Top-Right
capture_rect(wr.right - 220, wr.top, 220, 50, os.path.join(tools_dir, 'explorer_top_right.png'))

# Capture Explorer center/client area to check text readability
capture_rect(wr.left + 50, wr.top + 100, 400, 250, os.path.join(tools_dir, 'explorer_client_text.png'))

print("All captures completed successfully.")
