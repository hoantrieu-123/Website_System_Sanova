"""Render the isolated demo in headless Edge; check interactions and image loading."""
import html
import json
import re
import subprocess
from pathlib import Path

HERE = Path(__file__).resolve().parent
EDGE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")
fragment = (HERE / "sanova-icon-demo.html").read_text(encoding="utf-8")
base_css = """
* {box-sizing:border-box} body {margin:0;padding:16px;font:14px/1.45 'Segoe UI',Arial,sans-serif;background:#fff;color:#17313d}
.viz-controls {display:flex;align-items:end;flex-wrap:wrap;gap:16px;padding-right:40px}
.form-label {display:grid;gap:6px;font-weight:500;font-size:12px}
.form-select {border:1px solid #dce5e8;border-radius:8px;padding:9px 12px;font:14px 'Segoe UI',Arial,sans-serif;background:#fff;color:#17313d}
.text-small {font-size:12px}.text-muted {color:#5d707a}.cursor-interaction {cursor:pointer}
.viz-dotted-background {background-image:radial-gradient(#cbd5d9 1px,transparent 1px);background-size:16px 16px}
@media(max-width:480px){body{padding:8px}.viz-controls{padding-right:0;gap:12px}.form-label{min-width:0;flex:1}.form-select{width:100%;min-width:0}.viz-controls>span{flex-basis:100%}}
"""
checks_js = """
setTimeout(() => {
  const root=document.getElementById('sanova-icon-demo');
  const platform=root.querySelector('#sanova-platform');
  const mode=root.querySelector('#sanova-icon-set');
  const data=JSON.parse(document.getElementById('sn-icon-data').textContent);
  const checks={};
  checks.eightWebRows=root.querySelectorAll('#sn-web-rows tr').length===8;
  checks.eightAndroidTiles=root.querySelectorAll('#sn-mobile-tiles button').length===8;
  const originalPlatform=platform.value;
  const originalMode=mode.value;
  platform.value='web';platform.dispatchEvent(new Event('change'));
  mode.value='old';mode.dispatchEvent(new Event('change'));
  checks.oldWeb=Array.from(root.querySelectorAll('#sn-web img[data-code]')).every((el,i)=>el.src===data[i].oldWeb);
  platform.value='android';platform.dispatchEvent(new Event('change'));
  checks.platformToggle=root.querySelector('#sn-web').hidden&&!root.querySelector('#sn-android').hidden;
  checks.oldAndroid=Array.from(root.querySelectorAll('#sn-android img[data-code]')).every((el,i)=>el.src===data[i].oldAndroid);
  mode.value='new';mode.dispatchEvent(new Event('change'));
  checks.newImages=Array.from(root.querySelectorAll('img[data-code]')).every(el=>el.src===data.find(p=>p.code===el.dataset.code).newImage);
  root.querySelector('#sn-mobile-tiles button[data-product="7"]').click();
  checks.vaniZoom=!root.querySelector('.sn-detail').hidden&&root.querySelector('#sn-detail-name').textContent==='VANI'&&root.querySelector('#sn-detail-new').src===data[7].newImage;
  root.querySelector('.sn-close').click();
  checks.closeZoom=root.querySelector('.sn-detail').hidden;
  platform.value=originalPlatform;platform.dispatchEvent(new Event('change'));
  mode.value=originalMode;mode.dispatchEvent(new Event('change'));
  setTimeout(()=>{
    checks.imagesLoaded=Array.from(root.querySelectorAll('img[data-code]')).every(el=>el.complete&&el.naturalWidth>0);
    checks.noHorizontalOverflow=document.documentElement.scrollWidth<=window.innerWidth;
    checks.noJsErrors=window.qaErrors.length===0;
    const result=document.createElement('pre');result.id='qa-results';result.hidden=true;result.textContent=JSON.stringify({checks,errors:window.qaErrors,width:window.innerWidth,height:document.body.scrollHeight});document.body.appendChild(result);
  },400);
},250);
"""

results = []
for label, platform, width, height in [
    ("web", "web", 1060, 1240),
    ("android", "android", 640, 820),
    ("web-mobile", "web", 344, 1400),
    ("android-small", "android", 344, 920),
]:
    initial = json.dumps({"platform": platform, "iconSet": "new"})
    setup = "window.qaErrors=[];window.addEventListener('error',e=>window.qaErrors.push(e.message));window.openai={widgetState:{modelContent:" + initial + "},setWidgetState:()=>Promise.resolve()};"
    wrapper = '<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Sanova icon demo QA</title><style>' + base_css + '</style><script>' + setup + '</script></head><body>' + fragment + '<script>' + checks_js + '</script></body></html>'
    source = HERE / f"qa-{label}.html"
    source.write_text(wrapper, encoding="utf-8")
    screenshot = HERE / f"demo-{label}.png"
    command = [str(EDGE), "--headless=new", "--disable-gpu", "--disable-software-rasterizer", "--in-process-gpu", "--no-sandbox", "--no-first-run", "--no-default-browser-check", "--disable-extensions", "--disable-background-networking", "--disable-component-update", "--disable-sync", "--hide-scrollbars", "--allow-file-access-from-files", f"--user-data-dir={HERE / ('edge-render-' + label)}", f"--window-size={width},{height}", "--force-device-scale-factor=1", "--virtual-time-budget=2500", f"--screenshot={screenshot}", "--dump-dom", source.as_uri()]
    dom_command = [item for item in command if not item.startswith("--screenshot=")]
    process = subprocess.run(dom_command, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=45, creationflags=subprocess.CREATE_NO_WINDOW)
    match = re.search(r'<pre id="qa-results"[^>]*>(.*?)</pre>', process.stdout, re.S)
    if not match:
        (HERE / f"qa-{label}-dom.txt").write_text(process.stdout, encoding="utf-8")
        raise RuntimeError(f"No QA result for {label}; stdout {len(process.stdout)} bytes: {process.stderr[-1200:]}")
    result = json.loads(html.unescape(match.group(1)))
    result["view"] = label
    results.append(result)
    print(json.dumps(result, ensure_ascii=False))
    if not all(result["checks"].values()):
        raise RuntimeError(f"Preview QA failed for {label}")
    capture_command = [item for item in command if item != "--dump-dom"]
    subprocess.run(capture_command, capture_output=True, timeout=45, creationflags=subprocess.CREATE_NO_WINDOW)
(HERE / "verification.json").write_text(json.dumps(results, ensure_ascii=False, indent=2), encoding="utf-8")
