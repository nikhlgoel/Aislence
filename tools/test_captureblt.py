import os, ctypes, time, struct, subprocess
from ctypes import wintypes
from PIL import Image

u32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32
k32 = ctypes.windll.kernel32

hdesk = u32.OpenDesktopW('Default', 0, False, 0x01FF)
if hdesk: u32.SetThreadDesktop(hdesk)

# Find or open Explorer
h_exp = u32.FindWindowW('CabinetWClass', None)
if not h_exp:
    subprocess.run(['powershell', '-Command', "Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = 'explorer.exe C:\\' }"], capture_output=True)
    time.sleep(2.5)
    h_exp = u32.FindWindowW('CabinetWClass', None)

print('Explorer HWND:', hex(h_exp) if h_exp else 'None')
if h_exp:
    fg = u32.GetForegroundWindow()
    cur_tid = k32.GetCurrentThreadId()
    fg_tid = u32.GetWindowThreadProcessId(fg, None)
    exp_tid = u32.GetWindowThreadProcessId(h_exp, None)

    u32.AttachThreadInput(cur_tid, fg_tid, True)
    u32.AttachThreadInput(cur_tid, exp_tid, True)

    u32.ShowWindow(h_exp, 9)
    u32.BringWindowToTop(h_exp)
    u32.SetForegroundWindow(h_exp)

    u32.AttachThreadInput(cur_tid, fg_tid, False)
    u32.AttachThreadInput(cur_tid, exp_tid, False)

    time.sleep(0.6)

    wr = wintypes.RECT()
    u32.GetWindowRect(h_exp, ctypes.byref(wr))
    w_cap = 200
    h_cap = 40
    x_cap = wr.right - w_cap
    y_cap = wr.top

    hdc_src = u32.GetDC(0)
    hdc_mem = gdi32.CreateCompatibleDC(hdc_src)
    hbmp = gdi32.CreateCompatibleBitmap(hdc_src, w_cap, h_cap)
    gdi32.SelectObject(hdc_mem, hbmp)

    # 0x40CC0020 = SRCCOPY | CAPTUREBLT
    gdi32.BitBlt(hdc_mem, 0, 0, w_cap, h_cap, hdc_src, x_cap, y_cap, 0x40CC0020)

    bmpinfo = bytearray(40)
    struct.pack_into('<IiiHHIIIIII', bmpinfo, 0, 40, w_cap, -h_cap, 1, 32, 0, w_cap*h_cap*4, 0, 0, 0, 0)
    buf = bytearray(w_cap * h_cap * 4)
    gdi32.GetDIBits(hdc_mem, hbmp, 0, h_cap, (ctypes.c_char * len(buf)).from_buffer(buf), (ctypes.c_char * 40).from_buffer(bmpinfo), 0)
    im = Image.frombuffer('RGBA', (w_cap, h_cap), bytes(buf), 'raw', 'BGRA', 0, 1)
    
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'verified_captureblt.png')
    im.save(out)
    print('Saved CAPTUREBLT image to:', out)

    gdi32.DeleteObject(hbmp)
    gdi32.DeleteDC(hdc_mem)
    u32.ReleaseDC(0, hdc_src)
