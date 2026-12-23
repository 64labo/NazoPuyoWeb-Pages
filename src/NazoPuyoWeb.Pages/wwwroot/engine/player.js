// Preserve ordinary keyboard navigation; suppress browser defaults only for
// actual unmodified play commands handled by the Blazor board.
document.addEventListener("keydown", e => {
    if (!e.ctrlKey && !e.altKey && !e.metaKey && !e.shiftKey &&
        e.target instanceof Element && e.target.closest(".board.playing") &&
        ["ArrowLeft","ArrowRight","ArrowDown","z","Z","x","X"," "].includes(e.key))
        e.preventDefault();
});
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
        const e = await engine();
        const data = new Uint8Array(94 + op.length);
        data.set([command,route,rule,group,code,selector,target,atLeast ? 1 : 0,mask],0);
        new DataView(data.buffer).setUint32(9,count,true);
        data.set(board,13);
        data[91] = op.length;
        data.set(op,92);
        data.set(move ?? [255,0],92+op.length);
        new Uint8Array(e.memory.buffer,e.input_ptr(),data.length).set(data);
        const n = e.execute(data.length);
        const len = n >= 0 ? n : -n-1;
        const text = new TextDecoder().decode(new Uint8Array(e.memory.buffer,e.output_ptr(),len));
        if (n < 0) throw new Error(text || "Rust engine failure");
        return JSON.parse(text);
    },
    focusPlay() { document.getElementById("play-panel")?.scrollIntoView({block:"start"}); document.querySelector("#play-panel .board")?.focus({preventScroll:true}); },
    async animatePuyos(motion, duration) {
        const board = document.querySelector(".board.playing");
        if (!board || !duration || typeof Element.prototype.animate !== "function") return;
        const animations = [];
        // One shared speed for all cells in this frame. A horizontal pair
        // starts at the same row, stays together, and only separates after
        // the shorter fall ends. Independent equal-duration easing would
        // tear the pair apart as soon as it entered the field.
        const maxRows = Math.max(1, ...motion.map(([pos,fromRow])=>Math.abs(Math.floor(pos/6)-fromRow)));
        for (const [pos, fromRow] of motion) {
            const cell = board.querySelector(`[data-cell-pos="${pos}"]`);
            const piece = cell?.querySelector(".puyo");
            if (!piece) continue;
            const dy = (Math.floor(pos / 6) - fromRow) * cell.getBoundingClientRect().height;
            if (!dy) continue;
            animations.push(piece.animate([{transform:`translateY(${dy}px)`},{transform:"translateY(0)"}],
                {duration:duration*Math.abs(Math.floor(pos/6)-fromRow)/maxRows,easing:"linear",fill:"none"}));
        }
        await Promise.all(animations.map(a=>a.finished.catch(()=>{})));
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
    async share(fragment) {
        const url = new URL(document.baseURI);
        url.hash = fragment;
        history.replaceState(null,"",url.href);
        try { await navigator.clipboard.writeText(url.href); } catch { /* URL remains visible in UI */ }
        return url.href;
    }
};
