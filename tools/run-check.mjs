import { chromium } from '@playwright/test';
const b = await chromium.launch({ executablePath:'/opt/pw-browsers/chromium-1194/chrome-linux/chrome',
  args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
const p = await b.newPage({ viewport:{width:1024,height:768} });
const errs=[]; p.on('console',m=>{if(m.type()==='error')errs.push(m.text())});
p.on('pageerror',e=>errs.push('pageerror: '+e.message));
const st=()=>p.evaluate(()=>globalThis.__museum());
const hold=async(k,ms)=>{await p.keyboard.down(k);await p.waitForTimeout(ms);await p.keyboard.up(k);};
const turn=async(dx)=>{await p.evaluate(d=>{const n=Math.ceil(Math.abs(d)/20),per=d/n;
  for(let i=0;i<n;i++)document.dispatchEvent(new MouseEvent('mousemove',{movementX:per,movementY:0,bubbles:true}));},dx);
  await p.waitForTimeout(80);};
const wait=async(id,ms=5000)=>{const t=Date.now();while(Date.now()-t<ms){const c=await st();if(c.activeId===id)return c;await p.waitForTimeout(120);}return st();};

await p.goto('http://127.0.0.1:3000/');
await p.waitForSelector('canvas',{timeout:60000}); await p.waitForTimeout(4000);
await p.locator('canvas').click({position:{x:512,y:384}}); await p.waitForTimeout(500);
console.log('pointer lock :', (await st()).locked);
await p.screenshot({path:'shots/11-calisiyor-giris.png'});

// Sabit süre yerine hedefe göre yürü: dev modda kare hızı değişken.
const goZ=async(t)=>{for(let i=0;i<60;i++){const c=await st();
  if(Math.abs(c.z-t)<0.3)return c; await hold(c.z>t?'KeyW':'KeyS', Math.abs(c.z-t)>2?450:170);}return st();};
const goX=async(t)=>{for(let i=0;i<60;i++){const c=await st();
  if(Math.abs(c.x-t)<0.3)return c; await hold(c.x>t?'KeyA':'KeyD', Math.abs(c.x-t)>2?450:170);}return st();};
await goZ(4); await goX(-2.3); await goZ(4);
for(let i=0;i<50;i++){const c=await st(); if(c.dirX<-0.99) break; await turn(-140);}
let c=await wait('aviation');
console.log('konum        :', c.x.toFixed(2), c.z.toFixed(2), '| odak:', c.activeId);
await p.screenshot({path:'shots/12-calisiyor-odak.png'});

await p.keyboard.press('KeyE'); await p.waitForTimeout(800);
c=await st();
console.log('panel        :', c.openPanel, '| lock:', c.locked, '| ilerleme:', c.visited+'/6');
await p.screenshot({path:'shots/13-calisiyor-panel.png'});
await p.keyboard.press('Escape');
// Çıkış animasyonu iki katmanlı; sabit bekleme yerine düğümün gitmesini bekle.
let closed=false; const t0=Date.now();
while(Date.now()-t0<5000){ if((await p.locator('[data-testid="project-panel"]').count())===0){closed=true;break;} await p.waitForTimeout(150); }
console.log('panel kapandi:', closed, `(${Date.now()-t0} ms)`);
console.log('devam ipucu  :', await p.locator('[data-testid="resume-hint"]').isVisible().catch(()=>false));
console.log('isik/golge   :', (await st()).lights + '/' + (await st()).shadowLights);
console.log('console      :', errs.length?errs:'hata yok');
await b.close();
