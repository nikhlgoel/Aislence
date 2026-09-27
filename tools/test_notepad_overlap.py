import os, subprocess, time, ctypes, struct
from ctypes import wintypes
from PIL import Image

u32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32
k32 = ctypes.windll.kernel32

hdesk = u32.OpenDesktopW('Default', 0, False, 0x01FF)
if hdesk: u32.SetThreadDesktop(hdesk)

h_np = u32.FindWindowW('Notepad', None)
if not h_np:
    subprocess.Popen(['notepad.exe'])
    time.sleep(1.5)
    h_np = u32.FindWindowW('Notepad', None)

h_exp = u32.FindWindowW('CabinetWClass', None)
print("Notepad:", hex(h_np), "Explorer:", hex(h_exp))

if h_np and h_exp:
    # Position Notepad at (100, 100, 1000, 700)
    u32.SetWindowPos(h_np, 0, 100, 100, 1000, 700, 0x0040)
    u32.ShowWindow(h_np, 9)

    # Bring Explorer in front overlapping Notepad at (250, 180, 850, 550)
    fg = u32.GetForegroundWindow()
    cur_tid = k32.GetCurrentThreadId()
    fg_tid = u32.GetWindowThreadProcessId(fg, None)
    exp_tid = u32.GetWindowThreadProcessId(h_exp, None)
    u32.AttachThreadInput(cur_tid, fg_tid, True)
    u32.AttachThreadInput(cur_tid, exp_tid, True)

    u32.SetWindowPos(h_exp, 0, 250, 180, 850, 550, 0x0040)
    u32.ShowWindow(h_exp, 9)
    u32.BringWindowToTop(h_exp)
    u32.SetForegroundWindow(h_exp)

    u32.AttachThreadInput(cur_tid, fg_tid, False)
    u32.AttachThreadInput(cur_tid, exp_tid, False)
    time.sleep(0.5)

    # Capture right now while overlapping Notepad
    wr = wintypes.RECT()
    u32.GetWindowRect(h_exp, ctypes.byref(wr))
    w = wr.right - wr.left
    h = wr.bottom - wr.top

    hdc_src = u32.GetDC(0)
    hdc_mem = gdi32.CreateCompatibleDC(hdc_src)
    hbmp = gdi32.CreateCompatibleBitmap(hdc_src, w, h)
    gdi32.SelectObject(hdc_mem, hbmp)
    gdi32.BitBlt(hdc_mem, 0, 0, w, h, hdc_src, wr.left, wr.top, 0x40CC0020)

    bmpinfo = bytearray(40)
    struct.pack_into('<IiiHHIIIIII', bmpinfo, 0, 40, w, -h, 1, 32, 0, w * h * 4, 0, 0, 0, 0)
    buf = bytearray(w * h * 4)
    gdi32.GetDIBits(hdc_mem, hbmp, 0, h, (ctypes.c_char * len(buf)).from_buffer(buf), (ctypes.c_char * 40).from_buffer(bmpinfo), 0)
    im = Image.frombuffer('RGBA', (w, h), bytes(buf), 'raw', 'BGRA', 0, 1)
    im.save('tools/explorer_over_notepad.png')
    print('Saved tools/explorer_over_notepad.png')

    gdi32.DeleteObject(hbmp)
    gdi32.DeleteDC(hdc_mem)
    u32.ReleaseDC(0, hdc_src)
