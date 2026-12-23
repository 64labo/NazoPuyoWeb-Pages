// Preserve ordinary keyboard navigation; suppress browser defaults only for
// actual unmodified play commands handled by the Blazor board.
document.addEventListener("keydown", e => {
    if (!e.ctrlKey && !e.altKey && !e.metaKey && !e.shiftKey &&
        e.target instanceof Element && e.target.closest(".board.playing") &&
        ["ArrowLeft","ArrowRight","ArrowDown","z","Z","x","X"," "].includes(e.key))
        e.preventDefault();
});
let enginePromise;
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
    async share(fragment) {
        const url = new URL(document.baseURI);
        url.hash = fragment;
        history.replaceState(null,"",url.href);
        try { await navigator.clipboard.writeText(url.href); } catch { /* URL remains visible in UI */ }
        return url.href;
    }
};
