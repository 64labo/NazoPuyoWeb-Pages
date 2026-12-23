"""Import an X card locally in the normal editor, including the local Solver overlay."""
import functools
import http.server
import os
from pathlib import Path
import sys
import threading
from playwright.sync_api import sync_playwright

root=Path(sys.argv[1]).resolve()
local=len(sys.argv)>2
if local:
    from puyo.local_labo import LocalLaboServer
    checkpoints=Path(sys.argv[2]).resolve()
    checkpoints.mkdir(exist_ok=False)
    server=LocalLaboServer(root,checkpoints)
else:
    server=http.server.ThreadingHTTPServer(("127.0.0.1",0),functools.partial(http.server.SimpleHTTPRequestHandler,directory=root))
origin=f"http://127.0.0.1:{server.server_port}/"
threading.Thread(target=server.serve_forever,daemon=True).start()
token="v2.AAUEAwGhIQQgEgQgBAJABEABQAEAAaP1"
card="https://nazopuyo-card-64labo.azurewebsites.net/p/"+token
try:
    with sync_playwright() as p:
        browser=p.chromium.launch(executable_path=os.environ["NAZO_CHROME"],headless=True)
        page=browser.new_page()
        external=[]
        errors=[]
        page.on("pageerror",lambda err:errors.append(str(err)))
        def route(r):
            if r.request.url.startswith(origin):r.continue_()
            else:external.append(r.request.url);r.abort()
        page.route("**/*",route)
        page.goto(origin)
        page.locator("#import").wait_for(timeout=30000)
        for url in [card,card+"?utm_source=x","#p="+token]:
            page.locator("#import").fill(url)
            page.get_by_role("button",name="読み込む",exact=True).click()
            page.get_by_text("問題を読み込みました。",exact=True).wait_for()
            page.get_by_role("button",name="共有URL作成",exact=True).click()
            page.wait_for_function("(token)=>Array.from(document.querySelectorAll('input[readonly]')).some(e=>e.value.endsWith('#p='+token))",arg=token)
            if local:assert page.locator("#local-solve").is_visible()
        for bad in [card+"A",card.replace("/p/","/i/")+".png",card.replace("azurewebsites.net","azurewebsites.net.example.com")]:
            page.locator("#import").fill(bad)
            page.get_by_role("button",name="読み込む",exact=True).click()
            page.get_by_text("読込エラー：",exact=False).wait_for()
        assert not errors,errors
        assert not external,external
        browser.close()
    print("card import browser OK", "local Solver" if local else "public")
finally:
    server.shutdown()
    server.server_close()
