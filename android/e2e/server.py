"""假的模型伺服器：回答固定的話，並把手機傳來的截圖存下來檢查。"""
import base64
import http.server
import json
import os
import sys
import time

OUT = sys.argv[1]
count = 0


def answer(question, width, height):
    if "慢慢" in question:
        return "我想一下。這題比較長。要分成好幾步。先看第一步。再看第二步。最後看第三步。"
    x, y, w, h = json.load(open(os.path.join(OUT, "target.json")))  # 手機上的實際位置，換算成圖上的位置
    left, top, wide, high = x * width, y * height, w * width, h * height
    return (
        f"點這一排，裡面就能看電池。[CIRCLE:{left:.0f},{top:.0f},{wide:.0f},{high:.0f}:點這裡]"
        f"[ARROW:{width * .5:.0f},{height * .85:.0f},{width * .5:.0f},{top + high + 20:.0f}:往上看][NEXT:怎麼省電|看用了多少]"
    )


class Handler(http.server.BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        body = b'{"data":[{"id":"test-model"},{"id":"test-model-2"}]}'
        self.send_response(200)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_POST(self):
        global count
        count += 1
        data = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        content = data["messages"][-1]["content"]
        question = next(part["text"] for part in content if part["type"] == "text")
        images = [part["image_url"]["url"].split(",")[1] for part in content if part["type"] == "image_url"]
        system = data["messages"][0]["content"]
        size = system.split("圖的大小是 ")[1].split("，")[0].split(" x ")
        width, height = int(size[0]), int(size[1])
        if images:
            open(os.path.join(OUT, f"sent{count}.jpg"), "wb").write(base64.b64decode(images[0]))
        with open(os.path.join(OUT, "server.txt"), "a") as log:
            log.write(f"{question} | 圖 {len(images)} 張 {width}x{height} | 前面 {len(data['messages']) - 2} 句 | {self.headers.get('Authorization')}\n")
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream")
        self.end_headers()
        text = answer(question, width, height)
        for start in range(0, len(text), 5):
            chunk = {"choices": [{"delta": {"content": text[start:start + 5]}}]}
            self.wfile.write(f"data: {json.dumps(chunk, ensure_ascii=False)}\n\n".encode())
            self.wfile.flush()
            time.sleep(0.05)
        self.wfile.write(b"data: [DONE]\n\n")


http.server.ThreadingHTTPServer(("0.0.0.0", 8000), Handler).serve_forever()
