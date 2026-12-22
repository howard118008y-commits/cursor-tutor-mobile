"""被教的對象：一個有按鈕和輸入框的普通視窗。按鈕被按到就留下紀錄。"""
import ctypes
import json
import os
import sys
import tkinter

ctypes.windll.shcore.SetProcessDpiAwareness(2)
out, place = sys.argv[1], sys.argv[2]
window = tkinter.Tk()
window.title("Target")
window.geometry("900x560+60+60")
window.configure(bg="white")
entry = tkinter.Entry(window, font=("Segoe UI", 16))
entry.place(x=40, y=40, width=400, height=40)
button = tkinter.Button(window, text="Timer", font=("Segoe UI", 16), command=lambda: open(os.path.join(out, "pressed.txt"), "a").write("x"))
button.place(x=600, y=30 if place == "top" else 360, width=170, height=60)
window.update()
wide, high = window.winfo_screenwidth(), window.winfo_screenheight()
box = [button.winfo_rootx() / wide, button.winfo_rooty() / high, button.winfo_width() / wide, button.winfo_height() / high]
json.dump(box, open(os.path.join(out, "target.json"), "w"))
entry.focus_force()
entry.bind("<KeyRelease>", lambda _: open(os.path.join(out, "typed.txt"), "w", encoding="utf-8").write(entry.get()))
window.mainloop()
