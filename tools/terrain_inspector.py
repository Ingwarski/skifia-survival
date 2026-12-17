"""Create a bilingual, self-contained field map of the shared island samples."""
import base64
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SITES = ("spawn", "ridge", "harbour", "jetty", "home")


def write_inspector(folder, destination):
    """Embed the original samples once. No browser file permissions or server needed."""
    heights = (folder / "heights.r16").read_bytes()
    biomes = (folder / "biomes.r8").read_bytes()
    if len(heights) != 2 * 513**2 or len(biomes) != 513**2 or max(biomes) > 7:
        raise ValueError("Expected matching 513 × 513 R16 and R8 grids with classes 0–7")
    plan = json.loads((folder / "placements_and_paths.json").read_bytes())

    def position(row):
        xy = [row["east_m"], row["south_m"]]
        if not all(type(v) in (int, float) and 0 <= v <= 1500 for v in xy):
            raise ValueError("Point outside the 1500 m test grid")
        return xy

    sites = {p["id"]: position(p) for p in plan["sites"]}
    data = {"height": base64.b64encode(heights).decode("ascii"),
            "biome": base64.b64encode(biomes).decode("ascii"),
            "route": [position(p) for p in plan["route"]],
            "sites": [sites[key] for key in SITES]}
    if len(set(map(tuple, data["route"]))) < 2:
        raise ValueError("Route must include distinct positions")
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(PAGE.replace("__SAMPLES__", json.dumps(data)), encoding="utf-8")


PAGE = r'''<!doctype html>
<html lang="en"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
<title>Скіфія · 1701</title>
<style>
*{box-sizing:border-box} :root{--ink:#193734;--rust:#ab4527;--line:#bdc8be;--paper:#f5f4ec}
body{background:var(--paper);color:var(--ink);margin:0;font:15px/1.3 "Avenir Next",system-ui,sans-serif}
main{width:min(96%,calc(clamp(560px,100svh - 164px,850px) + 366px));margin:18px auto}
header,nav,.row,footer,.choices{display:flex;align-items:center;justify-content:space-between;gap:10px}
header{border-top:4px solid;padding:12px 0;justify-content:flex-start}
h1{margin:0;font:700 42px/1 Georgia,serif;letter-spacing:-1.6px}
header div{padding-left:17px;border-left:1px solid var(--line);margin-left:8px}
small,h2,.mono,footer{font:12px/1.45 ui-monospace,Menlo,Consolas,monospace}
small,h2,footer{font-weight:600;text-transform:uppercase;letter-spacing:1px}
small{display:block;color:var(--rust)} h2{margin:0 0 9px}
button,label{color:inherit;font:inherit;cursor:pointer}
button{background:none;border:0;padding:7px 10px;border-radius:3px}
button:hover{background:#dee4d9} button[aria-pressed=true]{background:var(--ink);color:white}
:focus-visible{outline:3px solid #eb7c4e;outline-offset:3px}
nav{margin-left:auto;gap:2px;border:1px solid var(--line);padding:2px;border-radius:5px;font-size:13px}
article{display:grid;grid-template-columns:minmax(0,1fr) 332px;gap:32px}
#chart{position:relative;overflow:hidden;aspect-ratio:1;cursor:crosshair;background:#114455}
canvas,svg,#pins{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}
/* The first and last vertex centres belong on the frame, 512 intervals apart. */
canvas{width:100.1953125%;height:100.1953125%;inset:-.09765625%}
#chart::after{content:"";position:absolute;inset:0;box-shadow:inset 0 0 0 1px #1236;pointer-events:none}
#pins span,.mark,.north,.ruler,#probe{position:absolute;transform:translate(-50%,-50%);pointer-events:none}
#pins span,.dot{border-radius:50%;display:grid;place-items:center;width:23px;height:23px;
 font:bold 12px ui-monospace,monospace;color:white;background:var(--ink);border:2px solid var(--paper)}
#pins span{box-shadow:0 1px 3px #1239}
#probe.pinned{width:30px;height:30px;background:transparent;border-color:#ff8742}
#probe{width:13px;height:13px;border-radius:50%;border:2px solid white;box-shadow:0 0 0 1.5px #182b2c;background:#fc6933}
.mark,.north,.ruler{font:bold 12px ui-monospace,monospace;color:white;text-shadow:0 1px 3px #112e3a}
.north{left:7%;top:8%;text-align:center} .north:after{content:"";display:block;background:white;
 clip-path:polygon(50% 0,100% 100%,50% 73%,0 100%);width:18px;height:26px;margin:auto}
.ruler{left:4%;bottom:5%;width:16.6666667%;transform:none;text-align:center}
.ruler:after{content:"";display:block;background:linear-gradient(90deg,white 50%,#183635 50%);
 height:5px;border:1px solid white;margin-top:3px}
#read{padding:10px 12px;background:var(--ink);color:white;flex-wrap:wrap;gap:5px}
#read b{font-weight:600} #read .mono{font-size:13px}
section{border-top:1px solid var(--line);margin-top:15px;padding-top:13px}
.choices{border:1px solid var(--line);padding:3px;gap:2px;font-size:14px}
.choices button{flex:1;padding:8px 3px}
label{font-size:13px;display:flex;align-items:center;gap:4px}
input{accent-color:var(--rust);margin:0;width:15px;height:15px}
#ramp{height:18px;margin-bottom:6px;background:linear-gradient(90deg,#204962,#5e9b9d 30%,#467459 30%,#c99861 65%,#f2f2e7)}
#legend{display:grid;grid-template-columns:1fr 1fr;gap:10px 15px;font-size:13px}
#legend div{gap:6px} #legend b{height:13px;width:13px;flex-shrink:0;border:1px solid #163b3b20}
#legend .mono{margin-left:auto;font-size:11px}
#places button{width:100%;padding:5px 0;gap:8px;text-align:left}
#places .mono{margin-left:auto;margin-right:4px}
p{font-size:13px;color:#49605a;margin:9px 0 0}
#profile{position:relative;height:75px;background:#e3e8db;margin:8px 0 5px}
footer{font-size:11px;border-top:1px solid var(--line);padding:9px 0;margin-top:15px;color:#536860;flex-wrap:wrap}
@media(max-width:900px){
 main{width:min(94%,700px);margin:10px auto} article{display:block} aside{margin-top:15px}
 h1{font-size:31px} header div{font-size:12px;padding-left:8px;margin-left:0}small,footer{font-size:10px}
 nav button{padding:5px 6px} #pins span{width:16px;height:16px;font-size:10px;border-width:1px} #read .mono{font-size:11px}}
</style>
<main>
<header><h1>Скіфія</h1><div><small data-t="Field atlas|Атлас острова"></small>
<span data-t="Test island · Seed 1701|Тестовий острів · Ключ 1701"></span></div>
<nav><button lang="en" id="en">EN</button><button lang="uk" id="uk">УКР</button></nav></header>
<article><div>
<div id="chart" tabindex="0" aria-describedby="hint">
<canvas width="513" height="513"></canvas>
<svg viewBox="0 0 1500 1500" fill="none" stroke-linecap="round" stroke-linejoin="round">
<polyline id="path" stroke="#182d30" stroke-width="12"/>
<polyline id="trace" stroke="#ff8742" stroke-width="7"/>
</svg>
<div class="north" data-t="N|Пн"></div>
<span class="mark" style="left:4%;top:50%" data-t="W|Зх"></span>
<span class="mark" style="left:96%;top:50%" data-t="E|Сх"></span>
<span class="mark" style="left:50%;top:96%" data-t="S|Пд"></span>
<div class="ruler" data-t="250 m|250 м"></div>
<div id="pins"></div><div id="probe"></div></div>
<div id="read" class="row"><b id="surface"></b><span id="position" class="mono"></span></div>
<p id="hint" data-t="Point at the map or use arrow keys to inspect a sample. Heights are relative to sea level.|Наведіть вказівник на карту або скористайтеся стрілками. Висоти подано відносно рівня моря."></p>
</div>
<aside>
<div class="choices"><button data-t="Relief|Рельєф"></button><button data-t="Biomes|Біоми"></button>
<button data-t="Elevation|Висота"></button></div>
<div class="row" style="margin-top:12px">
<label><input type="checkbox" id="showRoute" checked><span data-t="Route &amp; sites|Шлях і точки"></span></label>
<label><input type="checkbox" id="contour" checked><span data-t="10 m contours|Горизонталі 10 м"></span></label></div>
<section id="elevation" hidden><h2 data-t="Height above sea level|Висота над рівнем моря"></h2>
<div id="ramp"></div><div id="range" class="row mono"></div></section>
<section id="cover"><h2 data-t="Surface · Share of samples|Поверхня · Частка точок"></h2><div id="legend"></div></section>
<section><h2 data-t="Locate on map|Знайти на карті"></h2><div id="places"></div></section>
<section><div class="row"><h2 data-t="Route · Ground profile|Шлях · Профіль рельєфу"></h2>
<span class="mono" id="relief"></span></div>
<div id="profile"><svg viewBox="0 0 320 72" preserveAspectRatio="none">
<path id="area" fill="#668473"/><path id="sea" stroke="#1d6179" stroke-dasharray="3 3"/>
</svg></div><div class="row mono"><span>0</span><span id="length"></span></div></section>
</aside></article>
<footer><span>513 × 513 · R16 + R8</span><span data-t="1,500 m × 1,500 m|1 500 м × 1 500 м"></span>
<span data-t="Prototype data · Offline|Дані прототипу · Без мережі"></span></footer>
</main>
<script>
"use strict";
const data = __SAMPLES__;
const $ = id => document.getElementById(id);
const bytes = s => Uint8Array.from(atob(s), c => c.charCodeAt(0));
const raw = new DataView(bytes(data.height).buffer), mask = bytes(data.biome);
const h = new Float32Array(mask.length), count = new Uint32Array(8), pitch = 1500 / 512;
let low = Infinity, high = -Infinity;
for(let i=0; i<h.length; i++){
  h[i] = raw.getUint16(2*i,true)/256 - 32;
  low = Math.min(low,h[i]); high = Math.max(high,h[i]); count[mask[i]]++;
}
const classes = ["Ocean|Океан","Beach|Пляж","Meadow|Луки","Pines|Сосновий ліс",
 "Rock|Скелі","Snow|Сніг","Dry scrub|Сухі чагарі","Shallows|Мілководдя"];
const sites = ["Landing|Висадка","Ridge|Хребет","Harbour|Порт","Jetty|Причал","Home|Дім"];
const rgb = ["204962","e3c995","b3bc7b","467459","908779","f2f2e7","c99861","5e9b9d"]
 .map(s=>s.match(/../g).map(v=>parseInt(v,16)));
let lang=0, mode=0, cursor=[750,750];
const text = s => s.split("|")[lang];
const metres = n => n.toLocaleString(lang?"uk-UA":"en",{maximumFractionDigits:1}) + text(" m| м");
const sample = (x,y) => Math.round(x/pitch)+513*Math.round(y/pitch);
const controls = document.querySelectorAll(".choices button");
function paint(){
  controls.forEach((b,i)=>b.setAttribute("aria-pressed", i===mode));
  $("elevation").hidden=mode!==2; $("cover").hidden=mode===2;
  const contours=$("contour").checked;
  const ctx=document.querySelector("canvas").getContext("2d"), out=ctx.createImageData(513,513);
  for(let i=0; i<h.length; i++){
    const x=i%513, y=(i-x)/513, z=h[i], west=h[x?i-1:i], north=h[y?i-513:i];
    const dx=(h[x<512?i+1:i]-west)/(2*pitch), dy=(h[y<512?i+513:i]-north)/(2*pitch);
    const shade=mode===1?1:Math.max(.47,Math.min(1.34,(1+(z<=0 ? .35 : .75)*(dx+dy))/Math.sqrt(1+dx*dx+dy*dy)));
    let a=rgb[mask[i]], b=a, blend=0;
    if(mode!==1 && z<=0){a=rgb[0]; b=rgb[7]; blend=1-z/Math.min(low,-1)}
    if(mode===2 && z>0){const u=z/Math.max(high,1);
      a=u<.5?rgb[3]:rgb[6]; b=u<.5?rgb[6]:rgb[5]; blend=u<.5?2*u:2*u-1}
    const line=contours && (Math.floor(z/10)!==Math.floor(west/10) ||
      Math.floor(z/10)!==Math.floor(north/10));
    for(let j=0;j<3;j++) out.data[4*i+j]=(a[j]+blend*(b[j]-a[j]))*shade*(line ? .72 : 1);
    out.data[4*i+3]=255;
  }
  ctx.putImageData(out,0,0);
}
const locate=(el,x,y)=>Object.assign(el.style,{left:x/15+"%",top:y/15+"%"});
function inspect(x,y){
  cursor=[x,y].map(n=>Math.max(0,Math.min(1500,Math.round(n/pitch)*pitch)));
  const i=sample(...cursor);
  $("probe").classList.toggle("pinned",$("showRoute").checked && data.sites.some(p=>sample(...p)===i));
  locate($("probe"),...cursor);
  $("surface").textContent=text(classes[mask[i]])+"  ·  "+metres(h[i]);
  $("position").textContent=text("East |Схід ")+metres(cursor[0])+text("  /  South |  /  Південь ")+metres(cursor[1]);
}
function pointer(e){
  const r=$("chart").getBoundingClientRect();
  inspect((e.clientX-r.left)*1500/r.width,(e.clientY-r.top)*1500/r.height);
}
$("chart").onpointermove=pointer;
$("chart").onpointerdown=pointer;
$("chart").onkeydown=e=>{
  const d={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowUp:[0,-1],ArrowDown:[0,1]}[e.key];
  if(d){e.preventDefault(); inspect(cursor[0]+d[0]*pitch,cursor[1]+d[1]*pitch)}
};
controls.forEach((b,i)=>b.onclick=()=>{mode=i;paint()});
$("contour").onchange=paint;
$("showRoute").onchange=()=>{
  $("pins").hidden=!$("showRoute").checked; inspect(...cursor);
  $("path").parentNode.style.display=$("showRoute").checked?"":"none";
};
for(const id of ["trace","path"]) $(id).setAttribute("points", data.route.map(p=>p.join(",")).join(" "));
const profile=[];
let distance=0;
for(let k=1;k<data.route.length;k++){
  const [x,y]=data.route[k-1], dx=data.route[k][0]-x, dy=data.route[k][1]-y;
  const step=Math.hypot(dx,dy), n=Math.max(1,Math.ceil(step/pitch));
  for(let j=0;j<=n;j++) profile.push([distance+step*j/n,h[sample(x+dx*j/n,y+dy*j/n)]]);
  distance+=step;
}
const zmin=Math.min(0,...profile.map(p=>p[1])), zmax=Math.max(1,...profile.map(p=>p[1]));
const vertical=z=>68-64*(z-zmin)/(zmax-zmin);
$("area").setAttribute("d","M0,72 "+profile.map(([d,z])=>"L"+320*d/distance+","+vertical(z)).join(" ")+" L320,72Z");
$("sea").setAttribute("d","M0,"+vertical(0)+"h320");
function localise(index){
  lang=index; document.documentElement.lang=lang?"uk":"en";
  document.querySelectorAll("[data-t]").forEach(el=>el.textContent=text(el.dataset.t));
  $("uk").setAttribute("aria-pressed",!!lang); $("en").setAttribute("aria-pressed",!lang);
  $("chart").setAttribute("aria-label",text("Island sample grid|Сітка висот острова"));
  $("legend").replaceChildren(); $("pins").replaceChildren(); $("places").replaceChildren();
  classes.forEach((name,i)=>{
    const row=document.createElement("div"); row.className="row";
    const percent=100*count[i]/mask.length;
    row.innerHTML='<b style="background:rgb('+rgb[i].join(",")+')"></b>'+text(name)+
      '<span class="mono">'+percent.toFixed(1).replace(".",lang?",":".")+'%</span>';
    $("legend").append(row);
  });
  data.sites.forEach(([x,y],i)=>{
    const pin=document.createElement("span"), btn=document.createElement("button");
    pin.textContent=i+1;locate(pin,x,y);$("pins").append(pin);
    btn.className="row";
    btn.innerHTML='<span class="dot">'+(i+1)+'</span>'+text(sites[i])+
      '<span class="mono">'+metres(h[sample(x,y)])+'</span>';
    btn.onclick=()=>inspect(x,y); $("places").append(btn);
  });
  $("range").replaceChildren(...[low,0,high/2,high].map(z=>{
    const node=document.createElement("span"); node.textContent=metres(z); return node;
  }));
  $("length").textContent=metres(distance); $("relief").textContent=metres(zmin)+" – "+metres(zmax);
  inspect(...cursor);
}
$("uk").onclick=()=>localise(1); $("en").onclick=()=>localise(0);
paint(); localise(0);
</script></html>'''


if __name__ == "__main__":
    output = ROOT / "output/island.html"
    write_inspector(ROOT / "tests/fixtures/engine-evaluation", output)
    print(output)
