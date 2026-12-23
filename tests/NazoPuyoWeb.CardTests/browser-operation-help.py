"""Native help modal integration in desktop and touch Chromium."""
import functools
import http.server
import os
from pathlib import Path
import sys
import threading
from playwright.sync_api import sync_playwright

root=Path(sys.argv[1]).resolve()
class Handler(http.server.SimpleHTTPRequestHandler):
    def log_message(self,*args): pass
server=http.server.ThreadingHTTPServer(("127.0.0.1",0),functools.partial(Handler,directory=root))
threading.Thread(target=server.serve_forever,daemon=True).start()
base=f"http://127.0.0.1:{server.server_port}/"
play=base+"#p=v2.AAUEAwGhIQQgEgQgBAJABEABQAEAAaP1"

def click(locator,touch):
    if touch: locator.tap()
    else: locator.click()

def snapshot(page):
    return page.locator(".board").inner_html(), page.locator(".spawn-space").count() and page.locator(".spawn-space").inner_html()

def open_help(page,touch):
    click(page.locator("#operation-help-open"),touch)
    dialog=page.locator("dialog.operation-help")
    dialog.wait_for(state="visible")
    assert dialog.evaluate("(d)=>d.matches(':modal')")
    assert dialog.evaluate("(d)=>d.contains(document.activeElement)")
    assert dialog.evaluate("(d)=>d.getBoundingClientRect().width <= innerWidth")
    assert dialog.evaluate("(d)=>d.getBoundingClientRect().height <= innerHeight")
    return dialog

def check_edit(page,touch):
    page.goto(base)
    page.locator(".board").wait_for(timeout=30000)
    assert page.locator(".board.playing").count()==0
    dialog=open_help(page,touch)
    assert dialog.locator("h2").inner_text()=="編集画面の操作方法"
    assert dialog.get_by_text("操作列を作る",exact=True).count()==1
    assert dialog.get_by_text("読み込み・プレイ・共有",exact=True).count()==1
    before=snapshot(page)
    page.keyboard.press("ArrowDown")
    page.keyboard.press("ArrowRight")
    # Outside modal click produces no board changes.
    page.mouse.click(2,2)
    assert snapshot(page)==before
    click(dialog.get_by_role("button",name="閉じる",exact=True),touch)
    dialog.wait_for(state="hidden")
    assert page.locator("#operation-help-open").evaluate("(e)=>e===document.activeElement")
    cell=page.locator(".board [data-cell-pos='0']")
    click(cell,touch)
    assert snapshot(page)!=before
    if not touch:
        cell.click(button="right")
        assert cell.locator(".puyo").count()==0

def check_play(page,touch):
    page.goto(play)
    page.locator(".board.playing").wait_for(timeout=30000)
    page.locator("#animation-speed").select_option("0")
    dialog=open_help(page,touch)
    assert dialog.locator("h2").inner_text()=="プレイ画面の操作方法"
    assert dialog.get_by_text("パソコンのキー操作",exact=True).count()==1
    assert dialog.get_by_text("マウス・スマートフォン",exact=True).count()==1
    before=snapshot(page)
    for key in ("ArrowLeft","ArrowRight","ArrowUp","ArrowDown","z","x"):
        page.keyboard.press(key)
    page.mouse.click(2,2)
    assert snapshot(page)==before
    assert page.locator(".spawn-space").get_attribute("data-spawn-step")=="0"
    assert dialog.is_visible()
    # Keyboard Escape and explicit close both restore board focus.
    page.keyboard.press("Escape")
    dialog.wait_for(state="hidden")
    page.wait_for_function("document.activeElement?.matches('.board.playing')")
    page.keyboard.press("ArrowRight")
    page.wait_for_function("(s)=>document.querySelector('.spawn-space').innerHTML!==s",arg=before[1])
    before=snapshot(page)
    open_help(page,touch)
    click(dialog.get_by_role("button",name="閉じる",exact=True),touch)
    dialog.wait_for(state="hidden")
    page.wait_for_function("document.activeElement?.matches('.board.playing')")
    if touch:
        spawn=page.locator(".spawn-cell:not([data-spawn-color='0'])").first
        click(spawn,touch)
        page.wait_for_function("(s)=>document.querySelector('.spawn-space').innerHTML!==s",arg=before[1])
        click(page.locator("[data-play-drop]"),touch)
    else:
        page.keyboard.press("ArrowUp")
        page.wait_for_function("(s)=>document.querySelector('.spawn-space').innerHTML!==s",arg=before[1])
        page.keyboard.press("Space")
    page.locator(".play-queue-item[data-step='1'][data-placed='true']").wait_for(timeout=10000)
    # Mode switches without stale dialog content.
    click(page.get_by_role("button",name="編集へ",exact=True),touch)
    page.locator(".board:not(.playing)").wait_for()
    dialog=open_help(page,touch)
    assert dialog.locator("h2").inner_text()=="編集画面の操作方法"

with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ["NAZO_CHROME"],headless=True)
    try:
        for touch in (False,True):
            context=browser.new_context(has_touch=touch,is_mobile=touch,viewport={"width":390 if touch else 1100,"height":780})
            try:
                page=context.new_page()
                errors=[]
                page.on("pageerror",lambda e:errors.append(str(e)))
                check_edit(page,touch)
                page.close()
                page=context.new_page()
                page.on("pageerror",lambda e:errors.append(str(e)))
                check_play(page,touch)
                assert not errors, errors
                print("PASS", "touch 390px" if touch else "desktop 1100px")
            finally:
                context.close()
    finally:
        browser.close()
        server.shutdown()
