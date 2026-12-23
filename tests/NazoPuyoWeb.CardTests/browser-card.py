"""Published Blazor + actual Azure Functions Core Tools browser smoke.
Arguments: published wwwroot, func executable, built Functions script root.
No Azure connection, no public requests, no changes to published files.
"""
import functools,http.server,json,os,pathlib,signal,subprocess,sys,threading,time,urllib.request
from playwright.sync_api import sync_playwright

root,func,script_root=map(lambda x:pathlib.Path(x).resolve(),sys.argv[1:4])
token="v2.AAUEAwGhIQQgEgQgBAJABEABQAEAAaP1"
class Handler(http.server.SimpleHTTPRequestHandler):
    def log_message(self,*args):pass
    def do_GET(self):
        if self.path=="/card-config.json":
            data=json.dumps({"publicBaseUrl":self.server.card_url}).encode()
            self.send_response(200);self.send_header("Content-Type","application/json")
            self.send_header("Cache-Control","no-store");self.end_headers();self.wfile.write(data)
            return
        return super().do_GET()
server=http.server.ThreadingHTTPServer(("127.0.0.1",0),functools.partial(Handler,directory=root))
server.card_url=""
threading.Thread(target=server.serve_forever,daemon=True).start()
play=f"http://127.0.0.1:{server.server_port}/"
# Reserve a short-lived local port solely for the local Functions process.
import socket
with socket.socket() as sock:
    sock.bind(("127.0.0.1",0));port=sock.getsockname()[1]
card=f"http://127.0.0.1:{port}/"
env=os.environ|dict(FUNCTIONS_WORKER_RUNTIME="dotnet-isolated",AZURE_FUNCTIONS_ENVIRONMENT="Development",
    AzureWebJobsSecretStorageType="files",CARD_PUBLIC_BASE_URL=card,CARD_PLAY_BASE_URL=play,
    FUNC_CLI_TELEMETRY_OPTOUT="1")
env.pop("AzureWebJobsStorage",None)
with open("browser-card-functions.log","w") as log:
    proc=subprocess.Popen([str(func),"start","--script-root",str(script_root),"--no-build","--port",str(port)],
                          env=env,stdout=log,stderr=subprocess.STDOUT,**({"creationflags":subprocess.CREATE_NEW_PROCESS_GROUP} if os.name=="nt" else {"start_new_session":True}))
    try:
        for _ in range(40):
            try:
                with urllib.request.urlopen(card+"robots.txt",timeout=1) as response:
                    if response.status==200:break
            except OSError:time.sleep(.5)
            if proc.poll() is not None:raise RuntimeError("Functions stopped")
        else:raise RuntimeError("Functions not ready")
        with sync_playwright() as p:
            browser=p.chromium.launch(executable_path=os.environ["NAZO_CHROME"],headless=True)
            page=browser.new_page();errors=[];page.on("pageerror",lambda e:errors.append(str(e)))
            page.goto(play);page.locator("#import").wait_for(timeout=30000)
            assert page.title()=="なぞぷよらぼ" and page.get_by_role("heading",name="なぞぷよらぼ",exact=True).count()==1
            assert page.locator("#clear-color").count()==0
            page.locator("#goal-target").fill("14");page.locator("#goal-target").blur()
            page.get_by_text("ちょうど14連鎖する",exact=True).wait_for()
            page.locator("#clear-condition").select_option("52")
            page.locator("#goal-target").fill("5");page.locator("#goal-target").blur()
            page.locator("#clear-color").select_option("1")
            page.get_by_text("ちょうど5個つながった赤ぷよを消す",exact=True).wait_for()
            page.locator("#clear-condition").select_option("31")
            assert page.locator("#clear-color").count()==0
            page.get_by_text("5連鎖以上する",exact=True).wait_for()
            page.locator("#clear-condition").select_option("32")
            assert page.locator("#clear-color").input_value()=="0"
            page.get_by_text("ちょうど5連鎖して全消しする",exact=True).wait_for()
            page.locator("#clear-condition").select_option("10")
            assert page.locator("#clear-color").count()==0
            page.locator("#clear-condition").select_option("40")
            assert page.locator("#clear-color").count()==0
            page.locator("#import").fill("#p="+token);page.get_by_role("button",name="読み込む",exact=True).click()
            page.get_by_role("button",name="共有URL作成",exact=True).click()
            assert page.locator('input[readonly]').input_value()==play+"#p="+token
            assert page.locator("#card-share-url").count()==0
            assert page.get_by_text("消去連結数",exact=False).count()==0
            assert page.get_by_role("link",name="Xに投稿").count()==0
            server.card_url=card
            page.goto(play);page.reload();page.locator("#import").wait_for(timeout=30000)
            page.locator("#import").fill("#p="+token);page.get_by_role("button",name="読み込む",exact=True).click()
            page.get_by_role("button",name="共有URL作成",exact=True).click()
            page.locator("#card-share-url").wait_for(timeout=10000)
            assert page.locator("#card-share-url").input_value()==card+"p/"+token
            from urllib.parse import urlparse,parse_qs
            post=page.get_by_role("link",name="Xに投稿"); intent=urlparse(post.get_attribute("href"))
            assert intent.netloc=="twitter.com" and intent.path=="/intent/tweet" and parse_qs(intent.query)["url"]==[card+"p/"+token]
            assert post.get_attribute("target")=="_blank" and "noopener" in post.get_attribute("rel")
            page.context.route("https://twitter.com/intent/tweet?*",lambda route:route.fulfill(status=200,body="Simulated X composer; not posted"))
            with page.expect_popup() as popup:post.click()
            popup.value.wait_for_load_state(); assert "Simulated X composer" in popup.value.locator("body").inner_text(); popup.value.close()
            assert page.locator("input[readonly]").first.input_value()==play+"#p="+token
            page.get_by_role("button",name="画像付きURLをコピー",exact=True).click()
            page.get_by_text("画像付きURLをコピーしました。",exact=True).or_(page.get_by_text("画像付きURL欄からコピーしてください。",exact=True)).wait_for(timeout=10000)
            # Change an actual field; both previous links disappear.
            page.locator("#goal-target").fill("5");page.locator("#goal-target").blur()
            assert page.locator("#card-share-url").count()==0
            assert page.get_by_text("消去連結数",exact=False).count()==0
            assert page.get_by_role("link",name="Xに投稿").count()==0
            # Landing 200 is raw metadata. JavaScript-enabled visitor enters
            # original Blazor play route, with identical puzzle and 2 operations.
            with urllib.request.urlopen(card+"i/"+token+".png?v=3",timeout=10) as image:assert image.read(8)==b"\x89PNG\r\n\x1a\n"
            page.goto(card+"p/"+token);page.locator(".board.playing").wait_for(timeout=30000)
            assert page.url==play+"#p="+token
            assert page.locator(".play-queue-item").count()==2
            assert page.locator(".editor").count()==0
            assert page.title()=="なぞぷよらぼ" and page.get_by_role("heading",name="なぞぷよらぼ",exact=True).count()==1
            assert not errors,errors
            nojs=browser.new_context(java_script_enabled=False).new_page()
            nojs.goto(card+"p/"+token);assert nojs.locator("#play").get_attribute("href")==play+"#p="+token
            browser.close()
        print("Actual Core Tools + published Blazor: normal/default, card copy link, stale clearing, direct play and no-JS link passed.")
    finally:
        if proc.poll() is None:
            if os.name=="nt":
                subprocess.run(["taskkill","/PID",str(proc.pid),"/T","/F"],capture_output=True,check=True)
            else:os.killpg(proc.pid,signal.SIGTERM)
            try:proc.wait(timeout=8)
            except subprocess.TimeoutExpired:
                if os.name=="nt":raise RuntimeError("Functions did not stop")
                os.killpg(proc.pid,signal.SIGKILL);proc.wait()
        server.shutdown()
