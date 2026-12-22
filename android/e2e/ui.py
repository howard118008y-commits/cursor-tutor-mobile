"""從畫面結構找出某個文字在哪裡。用法：ui.py tap 文字｜ui.py area 文字 輸出檔"""
import json
import re
import subprocess
import sys


def dump():
    subprocess.run(["adb", "shell", "uiautomator", "dump", "/sdcard/ui.xml"], capture_output=True, timeout=60)
    return subprocess.run(["adb", "shell", "cat", "/sdcard/ui.xml"], capture_output=True, text=True, timeout=30).stdout


def find(text, xml):
    for node in re.findall(r"<node [^>]*>", xml):
        values = re.findall(r'(?:text|content-desc)="([^"]*)"', node)
        if text in values:
            return list(map(int, re.search(r'bounds="\[(-?\d+),(-?\d+)]\[(-?\d+),(-?\d+)]"', node).groups()))
    return None




def overlay(kind):
    """浮動視窗不會出現在畫面結構裡，要從系統的視窗清單找。回傳左上角和大小。"""
    dumped = subprocess.run(["adb", "shell", "dumpsys", "window", "windows"], capture_output=True, text=True, timeout=30).stdout
    density = int(re.findall(r"\d+", subprocess.run(["adb", "shell", "wm", "density"], capture_output=True, text=True).stdout)[-1]) / 160
    for block in dumped.split("Window #")[1:]:
        if not re.search(r"Window\{\S+ \S+ tw\.heycheng\.cursortutor\}", block.split("\n")[0]):
            continue
        frame = re.search(r"\b(?:mFrame|frame)=\[(-?\d+),(-?\d+)]\[(-?\d+),(-?\d+)]", block)
        if not frame:
            continue
        left, top, right, bottom = map(int, frame.groups())
        is_bubble = abs((right - left) / density - 60) < 3 and abs((bottom - top) / density - 60) < 3
        if kind == "bubble" and is_bubble or kind == "popup" and not is_bubble and (bottom - top) / density < 400 and right > left:
            return left, top, right, bottom, density
    return None


action, text = sys.argv[1], sys.argv[2]
if action in ("bubble", "hold", "popup"):
    found = overlay("popup" if action == "popup" else "bubble")
    if not found:
        print("找不到浮動視窗", action)
        sys.exit(1)
    left, top, right, bottom, density = found
    x, y = (left + right) // 2, (top + bottom) // 2
    if action == "popup":  # 第幾個選項，從 1 開始
        y = int(top + (6 + 48 * (int(text) - 0.5)) * density)
    finger = ["swipe", str(x), str(y), str(x), str(y), "900"] if action == "hold" else ["tap", str(x), str(y)]
    subprocess.run(["adb", "shell", "input", *finger])
    print(action, text, x, y)
    sys.exit()
xml = dump()
if action == "selected":
    nodes = [node for node in re.findall(r"<node [^>]*>", xml) if 'selected="true"' in node]
    print("yes" if any(option in node for option in text.split("|") for node in nodes) else "no")
    sys.exit()
box = next((found for found in (find(option, xml) for option in text.split("|")) if found), None)
if not box:
    print("找不到", text, re.findall(r'text="([^"]+)"', xml)[:30])
    sys.exit(1)
if action == "tap":
    subprocess.run(["adb", "shell", "input", "tap", str((box[0] + box[2]) // 2), str((box[1] + box[3]) // 2)])
else:
    width, height = map(int, re.search(r"(\d+)x(\d+)", subprocess.run(["adb", "shell", "wm", "size"], capture_output=True, text=True).stdout).groups())
    json.dump([box[0] / width, box[1] / height, (box[2] - box[0]) / width, (box[3] - box[1]) / height], open(sys.argv[3], "w"))
print(action, text, box)
