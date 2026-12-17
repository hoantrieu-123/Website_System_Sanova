"""Verify the demo at an exact 320px viewport using headless browser rendering."""
import asyncio
import base64
import json
import socket
import subprocess
import time
import urllib.request
from pathlib import Path

import websockets

HERE = Path(__file__).resolve().parent
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"


async def run():
    with socket.socket() as port_socket:
        port_socket.bind(("127.0.0.1", 0))
        port = port_socket.getsockname()[1]
    process = subprocess.Popen([
        EDGE, "--headless=new", "--disable-gpu", "--disable-software-rasterizer",
        "--in-process-gpu", "--no-sandbox", "--no-first-run", "--no-default-browser-check",
        "--disable-extensions", "--disable-background-networking", "--disable-sync",
        f"--user-data-dir={HERE / 'edge-narrow-review'}", f"--remote-debugging-port={port}",
        "about:blank",
    ], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        endpoint = f"http://127.0.0.1:{port}/json/list"
        for _ in range(100):
            try:
                with urllib.request.urlopen(endpoint, timeout=1) as response:
                    targets = json.load(response)
                target = next(t for t in targets if t["type"] == "page")
                break
            except Exception:
                await asyncio.sleep(0.1)
        else:
            raise RuntimeError("Headless renderer did not start")
        async with websockets.connect(target["webSocketDebuggerUrl"], max_size=10_000_000) as connection:
            counter = 0

            async def call(method, params=None):
                nonlocal counter
                counter += 1
                current_id = counter
                await connection.send(json.dumps({"id": current_id, "method": method, "params": params or {}}))
                while True:
                    message = json.loads(await connection.recv())
                    if message.get("id") == current_id:
                        if "error" in message:
                            raise RuntimeError(message["error"])
                        return message.get("result", {})

            await call("Page.enable")
            await call("Emulation.setDeviceMetricsOverride", {"width": 320, "height": 1000, "deviceScaleFactor": 1, "mobile": False})
            results = []
            for label in ("web-mobile", "android-small"):
                await call("Page.navigate", {"url": (HERE / f"qa-{label}.html").as_uri()})
                expression = "new Promise((resolve,reject)=>{const end=Date.now()+10000;const timer=setInterval(()=>{const node=document.getElementById('qa-results');if(node){clearInterval(timer);resolve(node.textContent)}else if(Date.now()>end){clearInterval(timer);reject(new Error('QA timed out'))}},100)})"
                result = await call("Runtime.evaluate", {"expression": expression, "awaitPromise": True, "returnByValue": True})
                payload = json.loads(result["result"]["value"])
                payload["view"] = label
                print(json.dumps(payload), flush=True)
                if not all(payload["checks"].values()):
                    raise RuntimeError(f"320px QA failed: {label}")
                # Clear the keyboard focus left by the zoom interaction before capture.
                await call("Runtime.evaluate", {"expression": "document.activeElement.blur()"})
                screenshot = await call("Page.captureScreenshot", {"format": "png", "captureBeyondViewport": True, "clip": {"x": 0, "y": 0, "width": 320, "height": payload["height"] + 16, "scale": 1}})
                (HERE / f"demo-{label}.png").write_bytes(base64.b64decode(screenshot["data"]))
                results.append(payload)
            (HERE / "verification-320px.json").write_text(json.dumps(results, indent=2), encoding="utf-8")
            await call("Browser.close")
    finally:
        try:
            process.wait(timeout=10)
        except subprocess.TimeoutExpired:
            process.terminate()


asyncio.run(run())
