"""Selection can traverse illegal placements without changing the board."""
import base64, functools, http.server, json, os, pathlib, sys, threading
from playwright.sync_api import sync_playwright, expect

root=pathlib.Path(sys.argv[1]).resolve()
class Handler(http.server.SimpleHTTPRequestHandler):
    def log_message(self,*args): pass
server=http.server.ThreadingHTTPServer(("127.0.0.1",0),functools.partial(Handler,directory=root))
threading.Thread(target=server.serve_forever,daemon=True).start()
def url(board,ops="rg rg",route=4,water=False):
    spec=dict(Route=route,Board=board,Operations=ops,Code=2 if route in (2,6) else 30,Selector=0,Target=0 if route in (2,6) else 6,GroupSize=4,PonRule=3 if water else 0,AtLeast=False)
    blob=base64.urlsafe_b64encode(json.dumps(spec,separators=(",",":")).encode()).decode().rstrip("=")
    return f"http://127.0.0.1:{server.server_port}/#p=v1.{blob}"

def load(page,board,ops="rg rg",route=4,water=False):
    page.goto(url(board,ops,route,water))
    page.locator(".board.playing").wait_for(timeout=30000)
    page.locator("#animation-speed").select_option("0")
    page.locator(".board.playing").focus()
    expect(page.locator(".spawn-space")).to_have_attribute("data-placement-legal","true")
def valid(page,ok):
    expect(page.locator(".spawn-space")).to_have_attribute("data-placement-legal",str(ok).lower())
    drop=page.locator("button[data-play-drop]")
    expect(drop).to_be_enabled() if ok else expect(drop).to_be_disabled()
    if not ok:
        expect(page.locator(".placement-feedback")).to_have_text("この位置・向きには設置できません")
        expect(page.locator(".board .ghost-invalid").first).to_be_visible()
        assert page.locator(".board .ghost-invalid").count()==page.locator(".board .ghost").count()
        expect(page.locator(".board .cell:has(.ghost-invalid)").first).to_be_enabled()
        expect(page.locator(".spawn-cell:enabled")).to_have_count(18)
        expect(page.locator(".spawn-space.invalid-placement")).to_have_count(1)
    else:
        expect(page.locator(".board .ghost-invalid")).to_have_count(0)
def pieces(page):
    return page.locator(".spawn-cell:not([data-spawn-color='0'])").evaluate_all("(cells)=>cells.map(x=>[Number(x.dataset.spawnPos),Number(x.dataset.spawnColor)]).sort((a,b)=>a[0]-b[0])")
def unchanged(page):
    expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","0")
    expect(page.locator(".play-queue-item[data-step='1']")).to_have_attribute("data-placed","false")

with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ["NAZO_CHROME"],headless=True)
    try:
        for water in (False,True):
            for route in ((3,4) if water else (0,3,4)):
                page=browser.new_page(); errors=[];page.on("pageerror",lambda e:errors.append(str(e)))
                load(page,[0]*78,route=route,water=water)
                page.keyboard.press("ArrowUp") # right-facing: stop at column five
                for _ in range(4):page.keyboard.press("ArrowRight")
                valid(page,True);assert pieces(page)==[[10,1],[11,2]],pieces(page)
                page.locator(".spawn-cell[data-spawn-pos='17']").click()
                valid(page,True);assert pieces(page)==[[10,1],[11,2]],pieces(page)
                page.keyboard.press("ArrowUp") # down: sixth column available again
                page.keyboard.press("ArrowRight");valid(page,True)
                assert pieces(page)==[[5,2],[11,1]],pieces(page)
                page.keyboard.press("ArrowUp") # left-facing: stop at column two
                for _ in range(6):page.keyboard.press("ArrowLeft")
                valid(page,True);assert pieces(page)==[[6,2],[7,1]],pieces(page)
                page.locator(".spawn-cell[data-spawn-pos='12']").click()
                valid(page,True);assert pieces(page)==[[6,2],[7,1]],pieces(page)
                unchanged(page);page.keyboard.press("ArrowDown")
                expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","1")
                assert not errors,errors;page.close()
        # A full-height wall column does not cause selection to jump.
        board=[0]*78
        for y in range(13): board[y*6+3]=7
        page=browser.new_page();load(page,board)
        page.keyboard.press("ArrowRight");valid(page,False);unchanged(page)
        assert pieces(page)==[[9,1],[15,2]]
        # In-bounds blocked placements stay red and cannot drop by a swipe.
        for cell in (page.locator(".spawn-cell[data-spawn-pos='9']"),page.locator(".board .cell:has(.ghost-invalid.ghost-axis)")):
            cell.scroll_into_view_if_needed();b=cell.bounding_box();x=b["x"]+b["width"]/2;y=b["y"]+b["height"]/2
            page.mouse.move(x,y);page.mouse.down();page.mouse.move(x,y+85,steps=6);page.mouse.up()
            unchanged(page);valid(page,False)
        occupied=page.locator(".board .cell:has(.ghost-invalid.ghost-occupied)>.puyo:not(.ghost)")
        assert occupied.count()>0
        assert occupied.first.evaluate("(e)=>getComputedStyle(e).opacity")=="1"
        page.keyboard.press("ArrowRight");assert pieces(page)==[[10,1],[16,2]]
        page.keyboard.press("ArrowLeft");valid(page,False)
        page.keyboard.press("ArrowLeft");valid(page,True)
        page.close()
        # Four-direction Fever pair and five-color big piece.
        for ops in ("rg.. rg..","rrrr rg.."):
            page=browser.new_page();load(page,[0]*78,ops,route=5)
            for _ in range(3): page.keyboard.press("ArrowRight")
            valid(page,True)
            for _ in range(5 if ops.startswith("rrrr") else 4): page.keyboard.press("ArrowUp")
            assert pieces(page),ops
            unchanged(page);page.close()
        # Real touch obeys the same edge selection, and long hold cannot
        # place a piece on a physically blocked (in-bounds) column.
        page=browser.new_page(viewport={"width":390,"height":844},is_mobile=True,has_touch=True)
        load(page,[0]*78)
        page.locator(".spawn-cell[data-spawn-pos='14']").tap() # rotate right
        page.locator(".spawn-cell[data-spawn-pos='17']").tap() # far-right empty top cell
        valid(page,True);assert pieces(page)==[[10,1],[11,2]],pieces(page)
        page.locator(".board .cell[data-cell-pos='65']").tap() # rightmost field column
        valid(page,True);assert pieces(page)==[[10,1],[11,2]],pieces(page)
        unchanged(page);page.close()
        page=browser.new_page(viewport={"width":390,"height":844},is_mobile=True,has_touch=True)
        load(page,board)
        page.locator(".spawn-cell[data-spawn-pos='9']").tap() # blocked column four
        valid(page,False);assert len(pieces(page))==2
        invalid=page.locator(".board .cell:has(.ghost-invalid.ghost-axis)")
        invalid.scroll_into_view_if_needed();b=invalid.bounding_box()
        x=b["x"]+b["width"]/2;y=b["y"]+b["height"]/2
        cdp=page.context.new_cdp_session(page)
        try:
            cdp.send("Input.dispatchTouchEvent",{"type":"touchStart","touchPoints":[{"x":x,"y":y}]})
            page.wait_for_timeout(380)
            cdp.send("Input.dispatchTouchEvent",{"type":"touchEnd","touchPoints":[]})
        finally:cdp.detach()
        page.wait_for_timeout(100);valid(page,False);unchanged(page)
        invalid.tap();valid(page,False);assert len(pieces(page))==2
        page.locator(".spawn-cell[data-spawn-pos='12']").tap();valid(page,True);unchanged(page)
        page.close()
        # Symmetric piece orientations are still legal when in bounds.
        page=browser.new_page();load(page,[0]*78,"rr rr")
        for _ in range(4):
            page.keyboard.press("ArrowUp");valid(page,True)
        page.close()
        # Pon! uses canonical moves for equal-color pairs. The player must
        # accept both axis orientations including a downward green pair in
        # the empty fifth column, with the reported board after turn one.
        reported=[0]*78
        for col,values in ((1,[1,2,1,2,1,2,1,1]),(2,[2,1,2,1,6,1,2,1]),(3,[1,1,2,1,2,1])):
            for y,c in enumerate(values):reported[y*6+col]=c
        page=browser.new_page();load(page,reported,"gg gr",route=3)
        for _ in range(2):page.keyboard.press("ArrowRight")
        page.keyboard.press("ArrowUp");page.keyboard.press("ArrowUp")
        valid(page,True)
        expect(page.locator(".board .cell[data-cell-pos='10']:has(.ghost-axis)")).to_have_count(1)
        page.keyboard.press("ArrowDown")
        expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","1")
        expect(page.locator(".board .cell[data-cell-pos='4']>.puyo:not(.ghost)")).to_have_count(1)
        expect(page.locator(".board .cell[data-cell-pos='10']>.puyo:not(.ghost)")).to_have_count(1)
        page.get_by_role("button",name="1手戻る",exact=True).click()
        expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","0")
        valid(page,True)
        expect(page.locator(".board .cell[data-cell-pos='10']:has(.ghost-axis)")).to_have_count(1)
        page.get_by_role("button",name="1手進む",exact=True).click()
        expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","1")
        page.close()
        for water in (False,True):
            page=browser.new_page();load(page,[0]*78,"gg gr",route=3,water=water)
            for _ in range(4):page.keyboard.press("ArrowUp");valid(page,True)
            page.keyboard.press("z") # left-facing axis, canonical right from previous column
            valid(page,True)
            for _ in range(2):page.keyboard.press("ArrowLeft")
            valid(page,True);unchanged(page)
            assert len(pieces(page))==2
            page.keyboard.press("ArrowDown")
            expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","1")
            page.close()
        # PuyoPark's three-puyo group keeps its pivot visible at each edge.
        page=browser.new_page();load(page,[0]*78,"H:r.gg H:r.gg",route=6)
        for _ in range(3):page.keyboard.press("ArrowRight")
        valid(page,True);assert len(pieces(page))==3
        for _ in range(4):
            page.keyboard.press("ArrowUp");valid(page,True);assert len(pieces(page))==3
        unchanged(page);page.close()

        # Rotate at either outside wall: the axis moves by exactly one column.
        for water in (False,True):
            for ops,route in (("rg rg",4),("rg.. rg..",5)):
                page=browser.new_page();load(page,[0]*78,ops,route,water)
                for _ in range(3):page.keyboard.press("ArrowRight")
                assert pieces(page)==[[11,1],[17,2]]
                page.keyboard.press("ArrowUp");valid(page,True)
                assert pieces(page)==[[10,1],[11,2]],pieces(page)
                unchanged(page)
                # Move is clamped at the same valid right-facing position.
                page.keyboard.press("ArrowRight");valid(page,True)
                assert pieces(page)==[[10,1],[11,2]]
                page.keyboard.press("z");valid(page,True)
                page.keyboard.press("ArrowRight");valid(page,True)
                assert pieces(page)==[[11,1],[17,2]]
                for _ in range(5):page.keyboard.press("ArrowLeft")
                page.keyboard.press("z");valid(page,True)
                assert pieces(page)==[[6,2],[7,1]],pieces(page)
                unchanged(page);page.close()
        # Tap rotation on an on-screen ghost kicks just like keyboard rotation.
        page=browser.new_page(viewport={"width":390,"height":844},is_mobile=True,has_touch=True)
        load(page,[0]*78)
        page.locator(".spawn-cell[data-spawn-pos='11']").tap()
        valid(page,True)
        page.locator(".board .cell:has(.ghost-axis)").tap();valid(page,True)
        assert pieces(page)==[[10,1],[11,2]],pieces(page)
        unchanged(page);page.close()
        # A full-height wall in the kicked-to column does not cause an
        # additional auto-shift, and the attempted placement remains blocked.
        board=[0]*78
        for y in range(13):board[y*6+4]=7
        page=browser.new_page();load(page,board)
        for _ in range(3):page.keyboard.press("ArrowRight")
        page.keyboard.press("ArrowUp");valid(page,False)
        assert pieces(page)==[[10,1],[11,2]],pieces(page)
        unchanged(page);page.close()
        # Big Fever rotates colour only; no axis shift for that operation.
        page=browser.new_page();load(page,[0]*78,"rrrr rg..",5)
        for _ in range(3): page.keyboard.press("ArrowRight")
        valid(page,True);assert pieces(page)==[[10,1],[11,1],[16,1],[17,1]]
        page.keyboard.press("ArrowUp");valid(page,True)
        assert pieces(page)==[[10,2],[11,2],[16,2],[17,2]],pieces(page)
        unchanged(page);page.close()
        # A wider next piece must be clamped when the last vertical pair was
        # placed in the sixth column; undo restores the earlier legal layout.
        page=browser.new_page();load(page,[0]*78,"rg.. rrrr rg..",5)
        for _ in range(3):page.keyboard.press("ArrowRight")
        valid(page,True);assert pieces(page)==[[11,1],[17,2]]
        page.keyboard.press("ArrowDown")
        expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","1")
        valid(page,True);assert pieces(page)==[[10,1],[11,1],[16,1],[17,1]],pieces(page)
        page.locator(".row.actions button").first.click() # undo
        expect(page.locator(".spawn-space")).to_have_attribute("data-spawn-step","0")
        valid(page,True);assert pieces(page)==[[11,1],[17,2]]
        page.close()
        # Four-cell Fever and three-cell PuyoPark use the full shape bounds.
        for route,ops in ((5,"rggb rggb"),(6,"H:r.gg H:r.gg")):
            page=browser.new_page();load(page,[0]*78,ops,route)
            for _ in range(3):page.keyboard.press("ArrowRight")
            valid(page,True)
            page.keyboard.press("ArrowUp");valid(page,True)
            assert len(pieces(page))==(4 if route==5 else 3)
            assert {x%6 for x,c in pieces(page)}=={4,5},pieces(page)
            unchanged(page);page.close()

    finally: browser.close();server.shutdown()
print("Invalid-placement and wall-kick keyboard/touch, blocked-column, water, Fever and PuyoPark regression passed.")
