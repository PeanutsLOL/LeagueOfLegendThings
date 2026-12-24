"""对像素贴图工坊做无头验证: 1) 抽 <script> 做 node --check 语法检查  2) Chrome 无头截图"""
import os, re, subprocess, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
HTML = os.path.join(HERE, "pixel-editor.html")
SHOTS = os.path.join(HERE, "_shots")
TMP = os.path.join(HERE, "_check.js")
CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
os.makedirs(SHOTS, exist_ok=True)

src = open(HTML, encoding="utf-8").read()
m = re.search(r"<script>(.*)</script>", src, re.S)
if not m:
    print("FAIL: 找不到 <script> 块"); sys.exit(1)
open(TMP, "w", encoding="utf-8").write(m.group(1))
r = subprocess.run(["node", "--check", TMP], capture_output=True, text=True)
print("node --check:", "OK" if r.returncode == 0 else "FAIL")
if r.returncode != 0:
    print(r.stderr[:2000]); sys.exit(1)
os.remove(TMP)

url_base = "file:///" + HTML.replace("\\", "/")
shots = [("ui.png", ""), ("selftest.png", "?selftest=1"), ("demo.png", "?demo=1")]
for name, q in shots:
    out = os.path.join(SHOTS, name)
    if os.path.exists(out):
        os.remove(out)
    cmd = [CHROME, "--headless=new", "--disable-gpu", "--no-sandbox", "--hide-scrollbars",
           "--window-size=1680,1000", "--virtual-time-budget=4000",
           "--screenshot=" + out, url_base + q]
    p = subprocess.run(cmd, capture_output=True, text=True, timeout=120)
    ok = os.path.exists(out)
    print(f"screenshot {name}: {'OK' if ok else 'FAIL'}  ({os.path.getsize(out) if ok else 0} bytes)")
    err = [l for l in (p.stderr or "").splitlines() if "Uncaught" in l or "ERROR" in l]
    for l in err[:8]:
        print("   chrome:", l[:200])
print("done")
