"""試聴ページを、音を中に入れた1ファイルにする。Safari はファイルとして開いたページから別フォルダの音を読めないため。
publish.py が作る Preview/audio/index.html を元に、Preview/audio/listen12.html を書く。"""
import base64, concurrent.futures as cf, json, pathlib, re, subprocess
D = pathlib.Path(__file__).resolve().parents[2] / 'Preview/audio'
T = pathlib.Path(__file__).resolve().parent / 'page_source.html'
if 'data-src=' in (D / 'index.html').read_text():      # publish.py が作り直した時だけ取り込む
    T.write_text((D / 'index.html').read_text())
page = T.read_text()
NAME = 'listen12.html'
srcs = sorted(set(re.findall(r'data-src="([^"]+)"', page)))

def encode(src):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-i', str((D / src).resolve()), '-c:a', 'libmp3lame', '-b:a', '112k', '-f', 'mp3', '-'], capture_output=True, check=True)
    return src, base64.b64encode(r.stdout).decode()

with cf.ThreadPoolExecutor(4) as ex:
    data = dict(ex.map(encode, srcs))
script = '''<script>
const DATA=__DATA__;
const $=s=>document.querySelector(s),msg=$("#msg");let ac,gain,meter,cur=null,node=null,el=null;const cache={};
const bytes=s=>Uint8Array.from(atob(DATA[s]),c=>c.charCodeAt(0)).buffer;
const level=()=>$("#vol").value*($("#game").checked&&cur?+cur.dataset.vol:1);
function plain(b){ /* 予備：出力が始まらない時は、普通の音声プレーヤーで鳴らす */
 el=new Audio(URL.createObjectURL(new Blob([bytes(b.dataset.src)],{type:"audio/mpeg"})));el.loop=b.dataset.loop==="1";el.volume=level();el.muted=!!window.SILENT_TEST;el.onended=stop;return el.play()}
function stop(){if(el){el.onended=null;el.pause();URL.revokeObjectURL(el.src);el=null}if(node){node.onended=null;try{node.stop()}catch{}node=null}if(cur)cur.classList.remove("on");cur=null}
async function play(b){const same=cur===b;stop();if(same)return;cur=b;b.classList.add("on");
 try{if(!ac){ac=new (window.AudioContext||window.webkitAudioContext)();gain=ac.createGain();meter=ac.createAnalyser();const out=ac.createGain();out.gain.value=window.SILENT_TEST?0:1;gain.connect(meter);meter.connect(out);out.connect(ac.destination)}
 if(ac.state!=="running")await Promise.race([ac.resume(),new Promise(r=>setTimeout(r,700))]);if(cur!==b)return;if(ac.state!=="running"||window.FORCE_PLAIN){await plain(b);msg.textContent="再生中："+b.getAttribute("aria-label");return}const s=b.dataset.src;const buf=cache[s]||(cache[s]=await ac.decodeAudioData(bytes(s)));if(cur!==b)return;
 node=ac.createBufferSource();node.buffer=buf;node.loop=b.dataset.loop==="1";gain.gain.value=level();node.connect(gain);node.onended=stop;const t0=ac.currentTime;node.start();msg.textContent="再生中："+b.getAttribute("aria-label");
 setTimeout(()=>{if(cur===b&&!el&&(ac.state!=="running"||ac.currentTime===t0)){try{node.onended=null;node.stop()}catch{}node=null;plain(b)}},350)}
 catch(e){b.classList.add("err");msg.textContent="再生できませんでした："+e.message;stop()}}
document.querySelectorAll("[data-src]").forEach(b=>b.onclick=()=>play(b));
const bar=$("#bar"),wave=new Float32Array(1024);(function draw(){let p=0;if(meter&&node){meter.getFloatTimeDomainData(wave);for(const v of wave)p=Math.max(p,Math.abs(v))}else if(el&&!el.paused&&el.currentTime>0)p=.5;bar.style.width=Math.min(100,p*130)+"%";requestAnimationFrame(draw)})();
$("#vol").oninput=$("#game").onchange=()=>{if(gain)gain.gain.value=level();if(el)el.volume=level()};$("#stop").onclick=()=>{stop();msg.textContent="止めました"};
$("#copy").onclick=async e=>{const v=s=>[...document.querySelectorAll(s)].map(x=>x.value).join("\\n"),p=v(".pick input:checked"),n=v(".ng input:checked"),t=[p&&"選んだ版:\\n"+p,n&&"直したい音:\\n"+n].filter(Boolean).join("\\n\\n"),b=e.currentTarget;try{await navigator.clipboard.writeText(t);b.textContent=t?"コピーしました":"選ばれていません"}catch{b.textContent="コピーできません"}setTimeout(()=>b.textContent="選んだ内容をコピー",1800)};
</script></html>'''.replace('__DATA__', json.dumps(data))
head = page[:page.rindex('<script>')]
for a, b in (('value=".6"', 'value=".9"'), ('<input id="game" type="checkbox" checked>', '<input id="game" type="checkbox">'), ('<footer>', '<footer><b>第12版</b><span style="display:block;width:120px;height:8px;background:#2b3032;border-radius:4px"><span id="bar" style="display:block;height:8px;width:0;background:#c9d6cf;border-radius:4px"></span></span><span id="msg" role="status">番号を押すと鳴ります。棒が動けば音が出ています</span>')):
    assert head.count(a) == 1, a
    head = head.replace(a, b)
(D / NAME).write_text(head + script)
# 音を読めない古いページと前の版は、開いても新しい版へ移るだけにする
for old in ('index.html', 'listen.html', 'listen3.html', 'listen4.html', 'listen5.html', 'listen6.html', 'listen7.html', 'listen8.html', 'listen9.html', 'listen10.html', 'listen11.html'):
    (D / old).write_text(f'<!doctype html><meta charset="utf-8"><meta http-equiv="refresh" content="0;url={NAME}"><a href="{NAME}">新しい試聴ページを開く</a>')
print(len(data), '個', round((D / NAME).stat().st_size / 1e6, 1), 'MB')
