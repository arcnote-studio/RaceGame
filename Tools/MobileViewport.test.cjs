// node Tools/MobileViewport.test.cjs   (Node.js, パッケージ不要)
const assert = require("node:assert/strict");
const vm = require("node:vm");
const fs = require("node:fs");
const path = require("node:path");
const code = name => fs.readFileSync(path.join(__dirname, name), "utf8");
const events = () => new EventTarget();
const window = Object.assign(events(), {devicePixelRatio:3, innerWidth:844, innerHeight:390});
const vv = window.visualViewport = events();
const canvas = Object.assign(events(), {parentElement:{style:{}}});
const document = Object.assign(events(), {querySelector:()=>canvas});
const screen = {orientation: events()};
const api = {}, memory = new Float32Array(62), config = {};
let tick, edges = {};
const scope = vm.createContext({
    window, document, screen, canvas, config, HEAPF32:memory,
    performance: { now:()=>1000, timeOrigin:1700000000000 },
    requestAnimationFrame: fn => { tick=fn; return 1; },
    setTimeout: ()=>1, clearTimeout: ()=>{},
    getComputedStyle: ()=>({getPropertyValue: name => edges[name]}),
    LibraryManager:{library:api}, mergeInto:Object.assign
});
function resize(width,height,pageLeft=0,pageTop=0) {
    Object.assign(vv,{width,height,pageLeft,pageTop});
    vv.dispatchEvent(new Event("resize"));
    if (tick) tick();
}
function finger(type,x,y,id=1,time) {
    const e = new Event(type);
    if(time!==undefined) Object.defineProperty(e,"timeStamp",{value:time});
    e.changedTouches=[{identifier:id, pageX:x, pageY:y}];
    (type==="touchstart"?canvas:window).dispatchEvent(e);
}
function read(w=canvas.width,h=canvas.height) {
    return api.RG_GetTouches(0,10,w,h);
}
function position(x,y) {
    assert.ok(Math.abs(memory[1]-x)<1e-5 && Math.abs(memory[2]-y)<1e-5);
}

resize(844,315,0,41);
vm.runInContext(code("MobileViewport.js")+"\nsetupMobileViewport(canvas, config);",scope);
vm.runInContext(code("../Assets/Plugins/WebGL/TouchInput.jslib"),scope);
api.RG_InitTouch();
assert.equal(config.matchWebGLToCanvasSize,false);
assert.deepEqual([canvas.width,canvas.height],[1688,630]);
assert.equal(canvas.parentElement.style.top,"41px");
finger("touchstart",633,41+315*.8);
assert.equal(read(),1);
position(.75,.2);

// 横長のままバーが消えた時、古い指は取り消し、新しいタップは描画が追い付くまで残す。
resize(844,390);
finger("touchend",633,293);
finger("touchstart",422,195,2);
finger("touchend",422,195,2);
assert.equal(read(1688,630),-1);
assert.equal(read(1688,630),0);
assert.equal(read(),1);
position(.5,.5);
assert.equal(memory[5],3);
assert.equal(read(),0);

// 同じ描画サイズでも、向きや原点が変わった時に押下と解放を組み合わせない。
finger("touchstart",400,55);
assert.equal(read(),1);
edges={"--safe-top":"47px","--safe-bottom":"34px"};
resize(390,844,4,18);
assert.match(canvas.parentElement.style.transform,/rotate\(90deg\)/);
finger("touchend",400,55);
assert.equal(read(),-1);
assert.equal(memory[60],94);
finger("touchstart",4+390*.22,18+844*.91);
finger("touchend",4+390*.22,18+844*.91);
assert.equal(read(),1);
position(.91,.22);
resize(390,844,4,0);
assert.equal(read(),-1);
resize(844,390);
assert.equal(read(),-1);
assert.equal(canvas.parentElement.style.transform,"none");
assert.equal(read(),0);

// 通知より先にバーの高さと原点が変わった場合、次の押下で測り直す。
Object.assign(vv, {width:831,height:271,pageLeft:6,pageTop:35});
finger("touchstart",6+831*.3,35+271*.4);
assert.deepEqual([canvas.width,canvas.height],[1662,542]);
assert.equal(read(),~1);
position(.3,.6);

// 横向きの左右が反転しても、同じサイズの画面に古い指を残さない。
screen.orientation.angle=180;
resize(831,271,6,35);
finger("touchend",300,130);
assert.equal(read(),-1);
assert.equal(read(),0);
// 先に押していた指は、受付開始後に動かしたり離したりしてもスキップに変わらない。
api.RG_GridTapGuard(100);
finger("touchstart",320,120,1,1099);
assert.equal(read(),0);
finger("touchmove",400,130,1,1260);
finger("touchend",400,130,1,1270);
assert.equal(read(),0);
// 同フレームで押して離した場合も、100msちょうどなら1回だけ渡す。
finger("touchstart",320,120,2,1100);
finger("touchend",320,120,2,1101);
assert.equal(read(),1);
assert.equal(memory[5],3);
assert.equal(read(),0);
api.RG_GridTapGuard(100);
finger("touchstart",320,120,3,1700000001099);
finger("touchstart",450,125,4,1700000001130);
assert.equal(read(),1);
assert.equal(memory[5],1);
console.log("PASS mobile viewport, offset, resize, touch cancellation, rotated taps, insets, grid tap guard");
