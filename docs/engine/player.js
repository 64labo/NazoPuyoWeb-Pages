// Preserve ordinary keyboard navigation; suppress browser defaults only for
// actual unmodified play commands handled by the Blazor board.
document.addEventListener("keydown", e => {
    if (!e.ctrlKey && !e.altKey && !e.metaKey && !e.shiftKey &&
        e.target instanceof Element && e.target.closest(".board.playing") &&
        ["ArrowLeft","ArrowRight","ArrowUp","ArrowDown","z","Z","x","X"," "].includes(e.key))
        e.preventDefault();
});
// A short tap remains a normal Blazor click. A stationary touch held
// for 300 ms and then released on a piece or ghost drops exactly once.
// A moving touch is left to the browser for scrolling; mouse down-drag
// remains available. Cancelled gestures must never place or rotate.
let spawnGesture=null, suppressSpawnClick=false;
const gestureSelector=".spawn-cell:not(:disabled),.board.playing .cell:not(:disabled):has(.ghost)";
const isPiece=cell=>cell.matches(".cell:has(.ghost)")||cell.dataset.spawnColor!=="0";
document.addEventListener("pointerdown", e => {
    suppressSpawnClick=false;
    spawnGesture=null;
    if(!e.isPrimary||e.button!==0||!(e.target instanceof Element))return;
    const cell=e.target.closest(gestureSelector);
    const space=cell?.closest(".board-stage")?.querySelector(".spawn-space");
    if(!space)return;
    spawnGesture={id:e.pointerId,x:e.clientX,y:e.clientY,space,cell,
        started:performance.now(),touch:e.pointerType!=="mouse",moved:false,
        step:space.dataset.spawnStep,piece:isPiece(cell)};
},true);
document.addEventListener("pointermove", e => {
    const g=spawnGesture;
    if(g?.id===e.pointerId&&Math.hypot(e.clientX-g.x,e.clientY-g.y)>=10)g.moved=true;
},true);
document.addEventListener("pointercancel", e => {
    if(spawnGesture?.id===e.pointerId){
        spawnGesture=null;
        suppressSpawnClick=true;
    }
},true);
document.addEventListener("pointerup", e => {
    if(!spawnGesture||spawnGesture.id!==e.pointerId)return;
    const g=spawnGesture;spawnGesture=null;
    const dx=e.clientX-g.x,dy=e.clientY-g.y;
    const moved=g.moved||Math.hypot(dx,dy)>=10;
    // No touch drag can drop, even if it ends back at its start point.
    const hold=g.touch&&!moved&&g.piece&&performance.now()-g.started>=300;
    const mouseSwipe=!g.touch&&g.piece&&dy>=36&&Math.abs(dx)<=dy*.6;
    if(!moved&&!hold)return;
    suppressSpawnClick=true;
    if((!hold&&!mouseSwipe)||!g.space.isConnected||g.space.dataset.spawnStep!==g.step||
        !g.cell.isConnected||!g.cell.matches(gestureSelector)||!isPiece(g.cell))return;
    const drop=g.space.closest(".board-stage")?.querySelector("button[data-play-drop]");
    if(drop&&!drop.disabled){
        e.preventDefault();
        drop.click();
    }
},true);
// Do not open the browser's long-press context menu on an operating piece.
// No editor, menu, text or other page interaction is affected.
document.addEventListener("contextmenu",e=>{
    const cell=e.target instanceof Element?e.target.closest(gestureSelector):null;
    if(cell&&isPiece(cell))e.preventDefault();
},true);
document.addEventListener("click",e=>{
    if(suppressSpawnClick&&e.isTrusted&&e.detail>0){
        suppressSpawnClick=false;
        e.preventDefault();e.stopImmediatePropagation();
    }
},true);
let enginePromise;
let rotationAnimations = [];
async function engine() {
    if (!enginePromise) enginePromise = (async () => {
        const response = await fetch(new URL("engine/puyo-player.wasm", document.baseURI));
        if (!response.ok) throw new Error("Rust player engine could not load");
        const {instance} = await WebAssembly.instantiate(await response.arrayBuffer());
        return instance.exports;
    })().catch(error => { enginePromise = undefined; throw error; });
    return enginePromise;
}
window.nazoPlayer = {
    async run(command, route, rule, group, code, selector, target, atLeast, mask, count, board, op, move) {
        const byte = n => Number.isInteger(n) && n >= 0 && n <= 255;
        if (!Array.isArray(board) || board.length !== 78 || !board.every(byte) ||
            !Array.isArray(op) || op.length > 7 || !op.every(byte) ||
            ![command,route,rule,group,code,selector,target,mask].every(byte) ||
            !Number.isInteger(count) || count < 0 || count > 0xffffffff ||
            (move != null && (!Array.isArray(move) || move.length !== 2 || !move.every(byte))))
            throw new Error("Invalid engine input");
        // Pon! enumerates identical-color pairs once per physical placement.
        // The player must still accept the visible axis in either direction.
        // Keep this alias expansion in the UI bridge, not the solver kernel.
        const symmetricPonPair = route === 3 && op.length === 3 &&
            op[0] === 0 && op[1] >= 1 && op[1] <= 5 && op[1] === op[2];
        let engineMove = move;
        if (command === 1 && symmetricPonPair && move != null) {
            if (move[1] === 2) engineMove = [move[0], 0];
            else if (move[1] === 3 && move[0] >= 1 && move[0] <= 5)
                engineMove = [move[0] - 1, 1];
        }
        const e = await engine();
        const data = new Uint8Array(94 + op.length);
        data.set([command,route,rule,group,code,selector,target,atLeast ? 1 : 0,mask],0);
        new DataView(data.buffer).setUint32(9,count,true);
        data.set(board,13);
        data[91] = op.length;
        data.set(op,92);
        data.set(engineMove ?? [255,0],92+op.length);
        new Uint8Array(e.memory.buffer,e.input_ptr(),data.length).set(data);
        const n = e.execute(data.length);
        const len = n >= 0 ? n : -n-1;
        const text = new TextDecoder().decode(new Uint8Array(e.memory.buffer,e.output_ptr(),len));
        if (n < 0) throw new Error(text || "Rust engine failure");
        const result = JSON.parse(text);
        if (command === 0 && symmetricPonPair && Array.isArray(result.moves)) {
            const aliases = [];
            for (const m of result.moves) {
                if (m == null) continue;
                if (m[1] === 0) aliases.push([m[0], 2]);
                else if (m[1] === 1 && m[0] < 5) aliases.push([m[0] + 1, 3]);
            }
            const keys = new Set(result.moves.filter(m => m != null).map(m => m.join(',')));
            for (const alias of aliases) {
                if (!keys.has(alias.join(','))) {
                    result.moves.push(alias);
                    keys.add(alias.join(','));
                }
            }
        }
        return result;
    },
    focusPlay() { document.getElementById("play-panel")?.scrollIntoView({block:"start"}); document.querySelector("#play-panel .board")?.focus({preventScroll:true}); },
    openHelp(dialog, playing) {
        if (!dialog || dialog.open) return;
        const opener = document.activeElement;
        // Native modal makes the rest of the page inert, including touch and
        // keyboard input. Clear any pending gesture before entering it.
        spawnGesture = null;
        suppressSpawnClick = false;
        dialog.addEventListener("close", () => {
            const target = playing ? document.querySelector("#play-panel .board") : opener;
            target?.focus({preventScroll:true});
        }, {once:true});
        dialog.showModal();
    },
    closeHelp(dialog) { if (dialog?.open) dialog.close(); },
    async animatePuyos(motion, duration, fromSpawn=false, waterEntry=false, stageShift=0) {
        const board = document.querySelector(".board.playing");
        if (!board || !duration || typeof Element.prototype.animate !== "function") return;
        const items=[];
        // Use actual pixel distances, including the narrow board border.
        // This keeps both pieces aligned until the shorter trajectory ends.
        for (const [pos, fromRow] of motion) {
            const cell = board.querySelector(`[data-cell-pos="${pos}"]`);
            const piece = cell?.querySelector(".puyo");
            if (!piece) continue;
            const target=cell.getBoundingClientRect();
            const spawn=fromSpawn&&fromRow>=13&&fromRow<=14
              ?document.querySelector(`[data-spawn-pos="${(fromRow-13+stageShift)*6+pos%6}"]`):null;
            const dy=spawn?spawn.getBoundingClientRect().top-target.top
                :(Math.floor(pos/6)-fromRow)*target.height;
            if(dy)items.push({piece,dy,pos,fromRow,height:target.height,delayDistance:0});
        }
        // New water pieces first reach the floating stack, then push that
        // stack downward. Keep the old pieces at their starting positions
        // until contact; thereafter everyone moves at the same speed.
        if(waterEntry) {
            for(let col=0;col<6;col++) {
                const incoming=items.filter(x=>x.pos%6===col&&x.fromRow>=13).sort((a,b)=>a.pos-b.pos);
                if(!incoming.length)continue;
                const bottom=incoming[0], row=Math.floor(bottom.pos/6);
                const below=items.find(x=>x.pos===bottom.pos-6&&x.fromRow<13&&x.dy<0);
                if(!below)continue;
                const shift=below.fromRow-(row-1);
                const delay=Math.max(0,Math.abs(bottom.dy)-shift*bottom.height);
                for(let pos=bottom.pos-6;pos>=0;pos-=6) {
                    const old=items.find(x=>x.pos===pos&&x.fromRow<13&&x.dy<0);
                    if(!old||old.fromRow-Math.floor(pos/6)!==shift)break;
                    old.delayDistance=delay;
                }
            }
        }
        const maxDistance=Math.max(1,...items.map(x=>Math.abs(x.dy)+x.delayDistance));
        if(fromSpawn)board.classList.add("motion-entry");
        try {
            const animations=items.map(({piece,dy,delayDistance})=>piece.animate([{transform:`translateY(${dy}px)`},{transform:"translateY(0)"}],
                {duration:duration*Math.abs(dy)/maxDistance,delay:duration*delayDistance/maxDistance,easing:"linear",fill:delayDistance?"backwards":"none"}));
            await Promise.all(animations.map(a=>a.finished.catch(()=>{})));
        } finally { board.classList.remove("motion-entry"); }
    },
    async animateRotation(cross, duration) {
        const board = document.querySelector(".board.playing");
        if (!board || !duration || typeof Element.prototype.animate !== "function") return;
        window.nazoPlayer.finishRotation();
        const cellAt = (x,y) => board.querySelector(`[data-cell-pos="${y*6+x}"]`);
        const top = cellAt(0,11).getBoundingClientRect().top, bottom = cellAt(0,0).getBoundingClientRect().bottom;
        const height = bottom-top, cy = (top+bottom)/2;
        // Rotate the entire visible area, or each three-column half, about
        // its own midpoint. Uniform scale at intermediate angles keeps the
        // rotating rectangle inside its pane; both endpoints are full size.
        for (const cell of board.querySelectorAll("[data-cell-pos]")) {
            const pos=Number(cell.dataset.cellPos), x=pos%6, y=Math.floor(pos/6);
            const piece=cell.querySelector(".puyo");
            if (!piece) continue;
            if (y===12) {
                rotationAnimations.push(piece.animate([{opacity:1},{opacity:0,offset:.25},{opacity:0}],{duration,fill:"forwards"}));
                continue;
            }
            const lo=cross?(x<3?0:3):0, hi=cross?lo+2:5;
            const left=cellAt(lo,0).getBoundingClientRect().left,right=cellAt(hi,0).getBoundingClientRect().right;
            const width=right-left, cx=(left+right)/2, r=piece.getBoundingClientRect();
            const origin=`${cx-r.left}px ${cy-r.top}px`;
            const keyframes=[];
            for(let i=0;i<=12;i++) {
                const angle=i*Math.PI/12, c=Math.abs(Math.cos(angle)),sn=Math.abs(Math.sin(angle));
                const scale=i===0||i===12?1:Math.min(1,width/(width*c+height*sn),height/(width*sn+height*c));
                keyframes.push({offset:i/12,transformOrigin:origin,transform:`rotate(${i*15}deg) scale(${scale})`});
            }
            rotationAnimations.push(piece.animate(keyframes,{duration,easing:"linear",fill:"forwards"}));
        }
        await Promise.all(rotationAnimations.map(a=>a.finished.catch(()=>{})));
    },
    finishRotation() {
        for(const animation of rotationAnimations) animation.cancel();
        rotationAnimations=[];
    },
    revealQueueStep() {
        const list = document.querySelector(".play-queue-list");
        const row = list?.querySelector('[aria-current="step"]') ?? Array.from(list?.querySelectorAll('[data-placed="true"]') ?? []).at(-1);
        if (!list || !row) return;
        const a = list.getBoundingClientRect(), b = row.getBoundingClientRect();
        if (b.top < a.top) list.scrollTop -= a.top - b.top;
        else if (b.bottom > a.bottom) list.scrollTop += b.bottom - a.bottom;
    },
    async cardShareUrl(fragment) {
        // The public base is set by the site's deployment config, never by
        // an imported puzzle or a query parameter.
        try {
            if (!/^#p=v2\.[A-Za-z0-9_-]+$/.test(fragment)) return null;
            const response = await fetch(new URL("card-config.json", document.baseURI), {
                cache: "no-store", credentials: "same-origin", redirect: "error", signal: AbortSignal.timeout(2000)
            });
            if (!response.ok) return null;
            const raw = await response.text();
            if (raw.length > 2048) return null;
            const config = JSON.parse(raw);
            if (typeof config.publicBaseUrl !== "string" || !config.publicBaseUrl) return null;
            const base = new URL(config.publicBaseUrl);
            const local = ["localhost", "127.0.0.1", "[::1]"];
            if (base.protocol !== "https:" && !(base.protocol === "http:" && local.includes(base.hostname) && local.includes(location.hostname))) return null;
            if (base.username || base.password || base.search || base.hash || !base.pathname.endsWith("/")) return null;
            return new URL("p/" + fragment.slice(3), base).href;
        } catch { return null; }
    },
    async copyText(text) {
        try { await navigator.clipboard.writeText(text); return true; } catch { return false; }
    },
    async share(fragment) {
        const url = new URL(document.baseURI);
        url.hash = fragment;
        history.replaceState(null,"",url.href);
        try { await navigator.clipboard.writeText(url.href); } catch { /* URL remains visible in UI */ }
        return url.href;
    }
};
