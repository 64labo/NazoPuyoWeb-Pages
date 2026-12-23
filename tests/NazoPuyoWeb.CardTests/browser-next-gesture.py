"""Browser regression for the upper operating grid; no X or Azure calls."""
import functools,http.server,pathlib,os,sys,threading
from playwright.sync_api import sync_playwright
root=pathlib.Path(sys.argv[1]).resolve()
class Handler(http.server.SimpleHTTPRequestHandler):
    def log_message(self,*args):pass
server=http.server.ThreadingHTTPServer(("127.0.0.1",0),functools.partial(Handler,directory=root))
threading.Thread(target=server.serve_forever,daemon=True).start()
play=f"http://127.0.0.1:{server.server_port}/#p=v2.AAUEAwGhIQQgEgQgBAJABEABQAEAAaP1"
def positions(page):
    return page.locator(".spawn-cell:not([data-spawn-color='0'])").evaluate_all("(cells)=>cells.map(c=>Number(c.dataset.spawnPos)).sort((a,b)=>a-b)")
def setup(context):
    page=context.new_page();errors=[];page.on("pageerror",lambda e:errors.append(str(e)))
    page.goto(play);page.locator(".board.playing").wait_for(timeout=30000)
    page.locator("#animation-speed").select_option("0")
    assert page.locator(".spawn-cell").count()==18
    assert page.locator(".spawn-cell").first.evaluate("(e)=>getComputedStyle(e).borderTopWidth")=="1px"
    assert page.locator(".spawn-cell").first.evaluate("(e)=>getComputedStyle(e).touchAction")=="none"
    assert len(positions(page))==2
    return page,errors
def active_piece(page):
    return page.locator(".spawn-cell:not([data-spawn-color='0'])").first
def center(locator):
    locator.scroll_into_view_if_needed();b=locator.bounding_box()
    return (b["x"]+b["width"]/2,b["y"]+b["height"]/2)
def assert_no_place(page):
    assert page.locator(".spawn-space").get_attribute("data-spawn-step")=="0"
def check_taps(page,touch=False):
    before=positions(page)
    if touch:active_piece(page).tap()
    else:active_piece(page).click()
    page.wait_for_function("(p)=>Array.from(document.querySelectorAll('.spawn-cell')).filter(c=>c.dataset.spawnColor!=='0').map(c=>Number(c.dataset.spawnPos)).sort((a,b)=>a-b).join()!=p.join()",arg=before)
    assert_no_place(page)
    empty=page.locator(".spawn-cell[data-spawn-pos='16'][data-spawn-color='0']")
    if touch:empty.tap()
    else:empty.click()
    page.get_by_text("5列 右",exact=True).wait_for(timeout=5000)
    assert 10 in positions(page) and 11 in positions(page)
    assert_no_place(page)
def swipe(page,touch=False,dx=0,dy=80):
    x,y=center(active_piece(page))
    if touch:
        cdp=page.context.new_cdp_session(page)
        cdp.send("Input.dispatchTouchEvent",{"type":"touchStart","touchPoints":[{"x":x,"y":y}]})
        cdp.send("Input.dispatchTouchEvent",{"type":"touchMove","touchPoints":[{"x":x+dx/2,"y":y+dy/2}]})
        cdp.send("Input.dispatchTouchEvent",{"type":"touchMove","touchPoints":[{"x":x+dx,"y":y+dy}]})
        cdp.send("Input.dispatchTouchEvent",{"type":"touchEnd","touchPoints":[]})
        cdp.detach()
    else:
        page.mouse.move(x,y);page.mouse.down();page.mouse.move(x+dx,y+dy,steps=5);page.mouse.up()
def check_drop(page,touch=False):
    before=positions(page)
    swipe(page,touch,dx=-60,dy=0) # horizontal drag does not rotate or drop
    assert_no_place(page);assert positions(page)==before
    swipe(page,touch,dy=85)
    page.locator(".play-queue-item[data-step='1'][data-placed='true']").wait_for(timeout=10000)
    assert page.locator(".spawn-space").get_attribute("data-spawn-step")=="1"
    assert page.locator(".play-queue-item[data-step='1'] .recorded-action").inner_text()=="5 →"
    assert page.locator(".play-queue-item[data-step='2']").get_attribute("data-placed")=="false"
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ["NAZO_CHROME"],headless=True)
    try:
        for touch in (False,True):
            context=browser.new_context(has_touch=touch,is_mobile=touch,viewport={"width":420 if touch else 1100,"height":850})
            try:
                page,errors=setup(context)
                check_taps(page,touch);check_drop(page,touch)
                assert not errors,errors
            finally:context.close()
    finally:browser.close();server.shutdown()
print("Next grid, occupied tap rotate, empty tap move, horizontal drag no drop, downward mouse/touch swipe single drop passed.")