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


action, text = sys.argv[1], sys.argv[2]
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
