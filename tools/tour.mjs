import { chromium } from '@playwright/test';
const b = await chromium.launch({ executablePath:'/opt/pw-browsers/chromium-1194/chrome-linux/chrome',
  args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
const p = await b.newPage({ viewport:{width:1280,height:720} });
const errs=[]; p.on('console',m=>{if(m.type()==='error')errs.push(m.text())});
p.on('pageerror',e=>errs.push('pageerror: '+e.message));
await p.goto('http://127.0.0.1:3100/');
await p.waitForSelector('canvas'); await p.waitForTimeout(2500);
const relock = async () => { if (!(await p.evaluate(()=>document.pointerLockElement!==null)))
  { await p.locator('canvas').click({position:{x:640,y:360}}); await p.waitForTimeout(350);} };
await relock();

const st = () => p.evaluate(()=>globalThis.__museum());
const hold = async (k,ms)=>{ await p.keyboard.down(k); await p.waitForTimeout(ms); await p.keyboard.up(k); };
const turn = async (dx)=>{ await p.evaluate(d=>{ const n=Math.ceil(Math.abs(d)/20), per=d/n;
  for(let i=0;i<n;i++) document.dispatchEvent(new MouseEvent('mousemove',{movementX:per,movementY:0,bubbles:true}));},dx);
  await p.waitForTimeout(60); };
const ok=(c,l)=>{ console.log(`${c?'PASS':'FAIL'}  ${l}`); if(!c) global.__fail=true; };

// Odak useFrame içinde güncelleniyor; SwiftShader'da kare süresi uzun olabildiği
// için tek okuma yerine kısa bir kare beklemesi yapıyoruz.
const waitActive = async(id, ms=4000)=>{ const t0=Date.now();
  while(Date.now()-t0<ms){ const c=await st(); if(c.activeId===id) return c; await p.waitForTimeout(120); }
  return st(); };
const faceNegZ = async()=>{ for(let i=0;i<60;i++){ const c=await st(); if(c.dirZ<-0.99) return c;
  await turn(c.dirX>0?-100:100);} return st(); };
const faceX = async(sign)=>{ for(let i=0;i<60;i++){ const c=await st(); if(sign<0? c.dirX<-0.99 : c.dirX>0.99) return c;
  await turn(sign<0?-100:100);} return st(); };
const goZ = async(t)=>{ await faceNegZ(); for(let i=0;i<40;i++){ const c=await st();
  if(Math.abs(c.z-t)<0.3) return c; await hold(c.z>t?'KeyW':'KeyS', Math.abs(c.z-t)>2?450:170);} return st(); };
const goX = async(t)=>{ await faceNegZ(); for(let i=0;i<40;i++){ const c=await st();
  if(Math.abs(c.x-t)<0.3) return c; await hold(c.x>t?'KeyA':'KeyD', Math.abs(c.x-t)>2?450:170);} return st(); };

const ART=[['aviation',-1,4],['ai-workspace',-1,0],['fashion',-1,-4],
           ['architecture',1,4],['analytics',1,0],['creative-lab',1,-4]];

console.log('--- Altı projeyi gez ---');
for (let i=0;i<ART.length;i++){
  const [id,side,z]=ART[i];
  await relock();
  await goZ(z); await goX(side*2.3); await goZ(z);
  await faceX(side);
  let c=await waitActive(id);
  const artX = side*3.95, dist = Math.hypot(c.x-artX, c.z-z);
  console.log(`   [${id}] konum=(${c.x.toFixed(2)}, ${c.z.toFixed(2)}) dir=(${c.dirX.toFixed(2)}, ${c.dirZ.toFixed(2)}) mesafe=${dist.toFixed(2)} lock=${c.locked}`);
  ok(c.activeId===id, `${i+1}. eser odakta: ${c.activeId} (beklenen ${id})`);
  // ilk üçünde E, sonraki üçünde tıklama ile incele
  if (i<3) await p.keyboard.press('KeyE');
  else await p.locator('canvas').click({position:{x:640,y:360}});
  await p.waitForTimeout(700);
  c=await st();
  ok(c.openPanel===id, `panel açıldı (${i<3?'E':'tıklama'}): ${c.openPanel}`);
  ok(c.visited===i+1, `ilerleme ${i+1}/6 (${c.visited})`);
  if (i===4){ await p.screenshot({path:'shots/05-tiklama-panel.png'}); }
  await p.keyboard.press('Escape'); await p.waitForTimeout(900);
}

console.log('--- Finale kapısı ---');
await relock(); await goZ(-10.6); await goX(0); await faceNegZ();
let c=await st();
console.log('  konum:', c.x.toFixed(2), c.z.toFixed(2), 'visited:', c.visited);
ok(c.visited===6, '6/6 tamamlandı');
{ const d=Math.abs(c.z+14.5);
  // Eşik 3.0m: kapı mesafeyle tutarlı olmalı (konuma göre değil).
  ok(d>3 ? c.activeId===null : c.activeId==='contact',
     `finale kapısı mesafeyle tutarlı (mesafe=${d.toFixed(2)}m, activeId=${c.activeId})`); }
await goZ(-12.2); await faceNegZ();
c = await waitActive('contact');
ok(c.activeId==='contact', `yaklaşınca finale odaklanabilir: ${c.activeId} (mesafe=${Math.abs(c.z+14.5).toFixed(2)}m)`);
await p.screenshot({path:'shots/06-finale.png'});
await p.keyboard.press('KeyE'); await p.waitForTimeout(800);
c=await st();
ok(c.openPanel==='contact', `iletişim paneli açıldı: ${c.openPanel}`);
ok(await p.locator('[data-testid="project-panel"]').isVisible(), 'iletişim paneli görünür');
const txt=await p.locator('[role="dialog"]').textContent();
ok(txt.includes('Yıldız Dikme') && txt.includes('YouTube'), 'iletişim içeriği doğru');
await p.screenshot({path:'shots/07-iletisim.png'});
console.log('CONSOLE ERRORS:', errs.length?errs:'yok');
console.log(global.__fail ? 'SONUC: FAIL VAR' : 'SONUC: TUM ADIMLAR PASS');
await b.close();
