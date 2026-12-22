"""在真的 Windows 桌面上，把主要功能用一遍，每一步都拍照。用法：run.py 安裝程式 輸出資料夾"""
import atexit
import ctypes
import json
import os
import pathlib
import subprocess
import sys
import time
import warnings
import winreg
from ctypes import wintypes

from PIL import Image, ImageChops, ImageGrab
from pywinauto import Desktop

warnings.filterwarnings("ignore", category=DeprecationWarning)
user32 = ctypes.windll.user32
ctypes.windll.shcore.SetProcessDpiAwareness(2)
HERE = pathlib.Path(__file__).parent
INSTALLER, OUT = pathlib.Path(sys.argv[1]).resolve(), pathlib.Path(sys.argv[2]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
APP = pathlib.Path(os.environ["LOCALAPPDATA"], "Programs", "CursorTutor", "CursorTutor.exe")
SETTINGS = pathlib.Path(os.environ["APPDATA"], "CursorTutor", "settings.json")
ERRORS = pathlib.Path(os.environ["LOCALAPPDATA"], "CursorTutor", "errors.txt")
RUN_KEY = r"Software\Microsoft\Windows\CurrentVersion\Run"
CTRL, SHIFT, ALT, ENTER, ESC, SPACE = 0x11, 0x10, 0x12, 0x0D, 0x1B, 0x20
failures = 0


def check(name, passed, detail=""):
    global failures
    print(("PASS " if passed else "FAIL ") + name + (f"（{detail}）" if detail != "" else ""), flush=True)
    failures += not passed


def shot(name):
    image = ImageGrab.grab()
    image.convert("RGB").save(OUT / f"{name}.jpg", quality=80)
    return image.convert("RGB")


class KeyInput(ctypes.Structure):
    _fields_ = [("vk", wintypes.WORD), ("scan", wintypes.WORD), ("flags", wintypes.DWORD), ("time", wintypes.DWORD), ("extra", ctypes.c_size_t)]


class Input(ctypes.Structure):
    class Body(ctypes.Union):
        _fields_ = [("key", KeyInput), ("pad", ctypes.c_byte * 32)]
    _fields_ = [("type", wintypes.DWORD), ("body", Body)]


def key(vk=0, scan=0, flags=0):
    event = Input(type=1)
    event.body.key = KeyInput(vk, scan, flags, 0, 0)
    user32.SendInput(1, ctypes.byref(event), ctypes.sizeof(Input))


def press(*keys):
    for vk in keys:
        key(vk)
        time.sleep(0.02)
    for vk in reversed(keys):
        key(vk, flags=2)
        time.sleep(0.02)


def write(text):
    for letter in text:
        key(scan=ord(letter), flags=4)
        key(scan=ord(letter), flags=6)
        time.sleep(0.01)


def click(x, y):
    user32.SetCursorPos(int(x), int(y))
    time.sleep(0.2)
    user32.mouse_event(2, 0, 0, 0, 0)
    time.sleep(0.05)
    user32.mouse_event(4, 0, 0, 0, 0)


def front():
    text = ctypes.create_unicode_buffer(200)
    user32.GetWindowTextW(user32.GetForegroundWindow(), text, 200)
    return text.value


def windows():
    """游標助教現在看得到的視窗大小。"""
    found = []
    pids = set(processes())

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)
    def each(handle, _):
        pid = wintypes.DWORD()
        user32.GetWindowThreadProcessId(handle, ctypes.byref(pid))
        if pid.value in pids and user32.IsWindowVisible(handle):
            rect = wintypes.RECT()
            user32.GetWindowRect(handle, ctypes.byref(rect))
            if rect.right > rect.left and rect.bottom > rect.top:
                found.append((rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top))
        return True

    user32.EnumWindows(each, 0)
    return found


def processes():
    listing = subprocess.run(["tasklist", "/fi", "imagename eq CursorTutor.exe", "/fo", "csv", "/nh"], capture_output=True, text=True, errors="replace").stdout
    return [int(line.split('","')[1]) for line in listing.splitlines() if line.startswith('"CursorTutor')]


def cpu_seconds():
    script = "(Get-Process CursorTutor | Measure-Object CPU -Sum).Sum"
    return float(subprocess.run(["powershell", "-NoProfile", "-Command", script], capture_output=True, text=True).stdout.strip().replace(",", ".") or 0)


def memory():
    script = "[int]((Get-Process CursorTutor | Measure-Object PrivateMemorySize64 -Sum).Sum / 1MB)"
    return int(subprocess.run(["powershell", "-NoProfile", "-Command", script], capture_output=True, text=True).stdout.strip() or 0)


def asked():
    log = OUT / "server.txt"
    return log.read_text(encoding="utf-8").splitlines() if log.exists() else []


def yellow_around(image, box, scale=1):
    """圈有沒有真的包住按鈕：四個邊外面一點點，都要找得到黃色。"""
    left, top, right, bottom = box
    middle_x, middle_y = (left + right) // 2, (top + bottom) // 2

    def has(x0, y0, x1, y1):
        part = image.crop((max(0, x0), max(0, y0), x1, y1))
        return sum(1 for r, g, b in part.getdata() if r > 215 and 150 < g < 215 and b < 110) >= 3

    far = round(14 * scale)
    return (has(left - far, middle_y - 2, left + 2, middle_y + 2), has(right - 2, middle_y - 2, right + far, middle_y + 2),
            has(middle_x - 2, top - far, middle_x + 2, top + 2), has(middle_x - 2, bottom - 2, middle_x + 2, bottom + far))


def ask(question):
    press(CTRL, ALT, ENTER)
    time.sleep(1)
    write(question)
    time.sleep(0.3)
    press(ENTER)


def open_app(*arguments):
    subprocess.Popen([str(APP), *arguments])
    time.sleep(6)


def startup_value():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY) as opened:
            return winreg.QueryValueEx(opened, "CursorTutor")[0]
    except OSError:
        return None


def show_target(place):
    subprocess.Popen([sys.executable, str(HERE / "target.py"), str(OUT), place])
    time.sleep(3)
    x, y, w, h = json.load(open(OUT / "target.json"))
    return round(x * WIDE), round(y * HIGH), round((x + w) * WIDE), round((y + h) * HIGH)


subprocess.run(["powershell", "-NoProfile", "-Command", "Set-DisplayResolution -Width 1920 -Height 1080 -Force"], capture_output=True)
subprocess.run(["powershell", "-NoProfile", "-Command", "(New-Object -ComObject Shell.Application).MinimizeAll()"], capture_output=True)
time.sleep(3)
WIDE, HIGH = user32.GetSystemMetrics(0), user32.GetSystemMetrics(1)
print("螢幕", WIDE, HIGH)
server = subprocess.Popen([sys.executable, str(HERE.parent.parent / "android" / "e2e" / "server.py"), str(OUT)], env={**os.environ, "PYTHONUTF8": "1"})

# 中途出錯也要把旁邊的程式關掉，不然會一直等下去。
atexit.register(lambda: subprocess.run(["taskkill", "/f", "/im", "CursorTutor.exe"], capture_output=True))
atexit.register(lambda: subprocess.run(["taskkill", "/f", "/fi", "windowtitle eq Target"], capture_output=True))
atexit.register(server.kill)

# 安裝
subprocess.run([str(INSTALLER), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"], timeout=180)
check("裝得起來", APP.exists())
SETTINGS.parent.mkdir(parents=True, exist_ok=True)
SETTINGS.write_text(json.dumps({"Provider": "custom", "BaseUrl": "http://127.0.0.1:8000/v1", "Models": {"custom": "test-model"}}), encoding="utf-8")
open_app("--hidden")
check("開機模式打開時，畫面上什麼都沒有", len(processes()) >= 1 and windows() == [], windows())

# 圈在一般位置
box = show_target("middle")
before = cpu_seconds()
time.sleep(10)
idle = (cpu_seconds() - before) / 10 * 100
check("待命時幾乎不吃電腦", idle < 1, f"CPU {idle:.2f}%，記憶體 {memory()} MB")
clean = shot("01_ready")
user32.SetCursorPos(box[2] + 60, box[1] - 80)
press(CTRL, ALT, ENTER)
time.sleep(1.2)
shot("02_ask_box")
check("打字框拿得到鍵盤", front() == "游標助教", front())
write("計時器在哪裡")
time.sleep(0.3)
shot("03_typed")
press(ENTER)
time.sleep(3.5)
answer = shot("04_answer")
check("有送出問題和截圖", len(asked()) == 1 and "計時器在哪裡 | 圖 1 張" in asked()[0], asked())
sent = Image.open(OUT / "sent1.jpg").convert("RGB").resize(clean.size)
box_area = (WIDE // 2 - 320, int(HIGH * 0.15), WIDE // 2 + 320, int(HIGH * 0.36))
difference = ImageChops.difference(sent.crop(box_area), clean.crop(box_area)).convert("L")
check("截圖裡沒有拍到自己", sum(1 for value in difference.getdata() if value > 60) < 400)
check("圈剛好包住按鈕", all(yellow_around(answer, box)), yellow_around(answer, box))
check("回答時沒有搶走原本的視窗", front() == "Target", front())
click((box[0] + box[2]) / 2, (box[1] + box[3]) / 2)
time.sleep(0.7)
check("圈底下的按鈕按得到", (OUT / "pressed.txt").exists())
click(300, 160)
write("abc")
time.sleep(0.5)
check("回答時照樣能打字", (OUT / "typed.txt").exists() and "abc" in (OUT / "typed.txt").read_text(encoding="utf-8"))
time.sleep(4)
shot("05_choices")
time.sleep(16)
check("過一會自己收乾淨", windows() == [], windows())

# 講到一半喊停
ask("慢慢說")
time.sleep(3)
shot("06_speaking")
speaking = windows()
press(CTRL, ALT, SPACE)
time.sleep(0.8)
check("按快捷鍵馬上停", len(speaking) > 0 and windows() == [], f"{len(speaking)} → {len(windows())}")

# 沒有麥克風的電腦，改用打的
press(CTRL, ALT, SPACE)
time.sleep(4)
shot("07_no_microphone")
check("不能用說的，就改成打字框", front() == "游標助教", front())
press(ESC)
time.sleep(0.6)
check("按 Esc 收起來", windows() == [], windows())
press(CTRL, ALT, ENTER)
time.sleep(1)
opened = len(windows())
time.sleep(21)
check("打字框沒用會自己收起來", opened > 0 and windows() == [], f"{opened} → {len(windows())}")
subprocess.run(["taskkill", "/f", "/fi", "windowtitle eq Target"], capture_output=True)

# 圈在最上面，字幕要讓開
box = show_target("top")
ask("計時器在哪裡")
time.sleep(3)
top = shot("08_top")
check("圈在上面也準", all(yellow_around(top, box)), yellow_around(top, box))
check("圈在上面時，字幕讓到下面", any(y > HIGH / 2 and h < 200 for _, y, _, h in windows()), windows())
time.sleep(22)
subprocess.run(["taskkill", "/f", "/fi", "windowtitle eq Target"], capture_output=True)

# 再開一次，叫出設定
open_app()
check("再點一次圖示只會叫出設定", len(set(processes())) <= 2 and front() == "游標助教", f"{processes()} {front()}")
window = Desktop(backend="uia").window(auto_id="Settings")
shot("09_settings")
window.child_window(auto_id="Test").click_input()
time.sleep(3)
result = window.child_window(auto_id="TestResult").window_text()
check("測試連線", "有 2 個模型" in result, result)
field = window.child_window(auto_id="Key")
field.click_input()
write("secret-123")
time.sleep(1.5)
shot("10_settings_tested")
stored = SETTINGS.read_text(encoding="utf-8")
check("鑰匙有加密", "secret-123" not in stored and '"custom"' in stored and len(json.loads(stored)["Keys"].get("custom", "")) > 100)
window.set_focus()
user32.SetCursorPos(WIDE // 2, HIGH // 2)
for _ in range(12):
    user32.mouse_event(0x0800, 0, 0, ctypes.c_ulong(-120).value, 0)
    time.sleep(0.05)
time.sleep(0.8)
shot("11_settings_wheel")
for pane in window.descendants(control_type="Pane"):
    try:
        pane.iface_scroll.SetScrollPercent(-1, 100)
    except Exception:
        pass
time.sleep(0.8)
shot("11_settings_bottom")
startup = window.child_window(auto_id="Startup")
startup.click_input()
time.sleep(0.8)
check("開機自己打開", startup_value() == f'"{APP}" --hidden', startup_value())
window.close()
time.sleep(1.5)
shot("12_closed")
time.sleep(6)
check("關掉設定後還在待命", len(processes()) >= 1 and windows() == [], windows())
ask("計時器在哪裡")
time.sleep(4)
check("用新的鑰匙連線", asked()[-1].endswith("Bearer secret-123"), asked()[-1][-20:])

# 連問很多次
start_memory = memory()
for _ in range(12):
    ask("計時器在哪裡")
    time.sleep(2.2)
time.sleep(20)
check("連問十幾次不會越來越肥", memory() < start_memory + 80, f"{start_memory} → {memory()} MB")
check("連問之後收得乾淨", windows() == [], windows())

# 筆電常見的 150% 顯示比例，而且是用到一半才改
user32.SystemParametersInfoW(0x009F, 2, None, 1)
time.sleep(4)
print("顯示比例", user32.GetDpiForSystem(), [window for window in windows()])
box = show_target("middle")
ask("計時器在哪裡")
time.sleep(3.5)
big = shot("12b_scaled")
check("150% 時圈也準", all(yellow_around(big, box, 1.5)), yellow_around(big, box, 1.5))
time.sleep(2)
open_app()
shot("12c_scaled_settings")
bounds = windows()
check("150% 時設定畫面放得下，圈有收掉", len(bounds) == 1 and bounds[0][2] > 700 and bounds[0][1] >= -12 and bounds[0][1] + bounds[0][3] <= HIGH + 12, bounds)
Desktop(backend="uia").window(auto_id="Settings").close()
subprocess.run(["taskkill", "/f", "/fi", "windowtitle eq Target"], capture_output=True)
user32.SystemParametersInfoW(0x009F, 0, None, 1)
time.sleep(24)

# 模型沒開
server.kill()
time.sleep(1)
ask("有人在嗎")
time.sleep(3.5)
shot("13_offline")
check("連不上時會說，不會卡住", len(windows()) == 1, windows())
time.sleep(6)
check("說完自己收掉", windows() == [], windows())

# 快捷鍵被別的程式用走
subprocess.run(["taskkill", "/f", "/im", "CursorTutor.exe"], capture_output=True)
time.sleep(1)
user32.RegisterHotKey(None, 1, 2 | 1, SPACE)
open_app("--hidden")
shot("14_taken")
texts = [item.window_text() for item in Desktop(backend="uia").window(auto_id="Settings").descendants(control_type="Text")]
check("快捷鍵被用走會說", any("已經被別的程式用走了" in text for text in texts))
user32.UnregisterHotKey(None, 1)

check("沒有錯誤紀錄", not ERRORS.exists(), ERRORS.read_text(encoding="utf-8")[:3000] if ERRORS.exists() else "")
events = subprocess.run(["powershell", "-NoProfile", "-Command", "Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='Application Error','.NET Runtime','Application Hang'} -ErrorAction SilentlyContinue | Where-Object Message -Match CursorTutor | Select-Object -First 3 -ExpandProperty Message"], capture_output=True, text=True, errors="replace").stdout
check("Windows 沒有記到當掉", events.strip() == "", events[:1500])

# 移除
subprocess.run([str(APP.parent / "unins000.exe"), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"], timeout=120)
time.sleep(6)
check("移除乾淨", not APP.exists() and not SETTINGS.exists() and startup_value() is None and processes() == [], f"{APP.exists()} {SETTINGS.exists()} {startup_value()} {processes()}")
print("\n".join(asked()[:6]))
print(f"失敗 {failures} 項")
sys.exit(1 if failures else 0)
