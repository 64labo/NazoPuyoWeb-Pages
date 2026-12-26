"""Browser regression: redo replays the recorded turn, including all display stages."""
import base64
import functools
import http.server
import json
import os
import pathlib
import sys
import threading
from playwright.sync_api import sync_playwright, expect

root = pathlib.Path(sys.argv[1]).resolve()
class Handler(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *args): pass

server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Handler, directory=root))
threading.Thread(target=server.serve_forever, daemon=True).start()

def load(page, board, ops):
    spec = dict(Route=4, Board=board, Operations=ops, Code=30, Selector=0, Target=6,
                GroupSize=4, PonRule=0, AtLeast=False)
    blob = base64.urlsafe_b64encode(json.dumps(spec, separators=(",", ":")).encode()).decode().rstrip("=")
    page.goto(f"http://127.0.0.1:{server.server_port}/#p=v1.{blob}")
    page.locator(".board.playing").wait_for(timeout=30000)
    expect(page.locator("button[data-play-drop]")).to_be_enabled()
    page.locator("#animation-speed").select_option("1")
    page.evaluate("""() => {
      const state=()=>Array.from(document.querySelectorAll('.board.playing [data-cell-pos]'))
        .sort((a,b)=>+a.dataset.cellPos-+b.dataset.cellPos)
        .map(c=>Number(c.querySelector('.puyo:not(.ghost)')?.classList.value.match(/\\bc(\\d+)\\b/)?.[1]||0));
      window.redoTest={state,frames:[state()],motion:[],rotation:[]};
      const record=()=>{const s=state(),f=window.redoTest.frames;if(s.join()!=f.at(-1).join())f.push(s)};
      new MutationObserver(record).observe(document.querySelector('.board.playing'),
        {subtree:true,childList:true,attributes:true,attributeFilter:['class']});
      for(const [name,key] of [['animatePuyos','motion'],['animateRotation','rotation']]){
        const original=window.nazoPlayer[name];
        window.nazoPlayer[name]=async function(...args){window.redoTest[key].push(args);return await original.apply(this,args)};
      }
    }""")

def restart(page): page.get_by_role("button", name="最初から", exact=True).click()
def undo(page): page.get_by_role("button", name="1手戻る", exact=True).click()
def redo(page): page.get_by_role("button", name="1手進む", exact=True).click()
def drop(page): page.locator("button[data-play-drop]").click()
def at(page, step):
    expect(page.locator(".progress")).to_contain_text(f"操作 {step}/")
    expect(page.locator("#animation-speed")).to_be_enabled()
def reset_trace(page):
    page.evaluate("()=>{const t=window.redoTest;t.frames=[t.state()];t.motion=[];t.rotation=[]}")
def trace(page): return page.evaluate("()=>{const {frames,motion,rotation}=window.redoTest;return {frames,motion,rotation}}")
def state(page): return page.evaluate("()=>window.redoTest.state()")
def finish_steps(page):
    next_button = page.get_by_role("button", name="次の動作", exact=True)
    for _ in range(40):
        page.wait_for_function("""() => {
            const b = [...document.querySelectorAll('button')].find(e => e.textContent.trim() === '次の動作');
            return !b || !b.disabled;
        }""")
        if not next_button.is_visible():return
        next_button.click()
    raise AssertionError("manual playback did not finish")

with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.environ["NAZO_CHROME"],headless=True)
    try:
        page=browser.new_page(); errors=[];page.on("pageerror",lambda e:errors.append(str(e)))
        board=[0]*78; board[:3]=[1,1,1]
        load(page,board,"rg rg")
        page.locator(".spawn-cell[data-spawn-pos='9']").click() # col4; red axis on bottom
        expect(page.locator("button[data-play-drop]")).to_be_enabled()
        reset_trace(page);drop(page);at(page,1)
        original=trace(page);first=state(page)
        assert sum(first)==2 and first[3]==2,first
        assert len(original["motion"])>=2,original
        assert any(m[2] for m in original["motion"]) and any(not m[2] for m in original["motion"])
        assert len(original["frames"])>=4,original["frames"]
        drop(page);at(page,2);final=state(page)

        # Restart, alter selection, then redo must animate the actual recorded
        # move, preserve the future turn, and reconstruct exactly the same board.
        restart(page);at(page,0)
        page.locator(".spawn-cell[data-spawn-pos='10']").click()
        reset_trace(page);redo(page);at(page,1)
        replay=trace(page)
        assert replay["motion"]==original["motion"],(replay,original)
        assert replay["frames"]==original["frames"],(replay,original)
        assert state(page)==first
        redo(page);at(page,2);assert state(page)==final

        # Undo and redo reuse the same operation; speed none intentionally
        # skips motion, while enabled stepped (no smooth) shows clear stages.
        undo(page);at(page,1)
        page.locator("#animation-speed").select_option("0")
        reset_trace(page);redo(page);at(page,2)
        assert not trace(page)["motion"] and state(page)==final
        restart(page);at(page,0)
        page.locator("#animation-speed").select_option("1")
        page.locator("#smooth-fall").uncheck()
        reset_trace(page);redo(page);at(page,1)
        assert not trace(page)["motion"]
        assert trace(page)["frames"]==original["frames"]

        # Manual mode replays the same stages (with smooth fall); cancelling
        # preserves the old snapshot and both future turns.
        restart(page);at(page,0)
        page.locator("#animation-speed").select_option("4")
        page.locator("#smooth-fall").check()
        reset_trace(page);redo(page)
        next_button=page.get_by_role("button",name="次の動作",exact=True)
        expect(next_button).to_be_enabled()
        page.get_by_role("button",name="この手を取り消す",exact=True).click()
        at(page,0);assert state(page)==board
        redo(page);expect(next_button).to_be_enabled();finish_steps(page);at(page,1)
        assert state(page)==first
        assert len(trace(page)["motion"])>=2
        redo(page);finish_steps(page);at(page,2);assert state(page)==final
        assert not errors,errors
        page.close()

        # Fixed board rotation has a null recorded move; redo still animates.
        for op,cross in (("R",False),("C",True)):
            page=browser.new_page(); errors=[];page.on("pageerror",lambda e:errors.append(str(e)))
            board=[0]*78;board[0]=1;board[7]=2
            load(page,board,op+" rg")
            reset_trace(page);drop(page);at(page,1)
            before=state(page);rot=trace(page)["rotation"]
            assert rot and rot[0][0]==cross,rot
            restart(page);at(page,0);reset_trace(page);redo(page);at(page,1)
            assert trace(page)["rotation"]==rot and state(page)==before
            assert not errors,errors
            page.close()
        print("PASS: redo smooth/step/none/manual/cancel/recorded selection/rotation")
    finally: browser.close();server.shutdown()
