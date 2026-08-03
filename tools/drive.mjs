import { chromium } from '@playwright/test';
const b = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium-1194/chrome-linux/chrome',
  args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
const p = await b.newPage({ viewport: { width: 1280, height: 720 } });
const errs=[]; p.on('console', m => { if (m.type()==='error') errs.push(m.text()); });
p.on('pageerror', e => errs.push('pageerror: '+e.message));
await p.goto('http://127.0.0.1:3100/');
await p.waitForSelector('canvas'); await p.waitForTimeout(2500);
await p.locator('canvas').click({ position:{x:640,y:360} });
await p.waitForTimeout(400);

const st = () => p.evaluate(() => globalThis.__museum());
const hold = async (k,ms)=>{ await p.keyboard.down(k); await p.waitForTimeout(ms); await p.keyboard.up(k); };
const turn = async (dx) => {
  // Pointer lock'ta tarayıcı imleci hareket ettirmiyor; uygulamanın dinlediği
  // movementX'i doğrudan üretiyoruz. Aynı kod yolu çalışıyor.
  await p.evaluate((d) => {
    const steps = Math.ceil(Math.abs(d) / 20);
    const per = d / steps;
    for (let i = 0; i < steps; i++) {
      document.dispatchEvent(new MouseEvent('mousemove', { movementX: per, movementY: 0, bubbles: true }));
    }
  }, dx);
  await p.waitForTimeout(60);
};
const ok=(c,l)=>console.log(`${c?'PASS':'FAIL'}  ${l}`);

console.log('--- KAPI 1: sinir testi ---');
// dort yone uzun sure yuru, disari cikamamali
for (const [key,ms] of [['KeyW',6000],['KeyD',5000],['KeyS',12000],['KeyA',9000]]) await hold(key,ms);
let s = await st();
console.log('  konum:', s);
ok(s.x>=-3.61 && s.x<=3.61 && s.z>=-14.51 && s.z<=14.51, `oyuncu salon icinde (x=${s.x}, z=${s.z})`);

console.log('--- KAPI 2: odak kapisi ---');
// sol duvardaki 1. eser: (-3.95, 4). Once z=4'e git.
const goTo = async (targetZ) => { for (let i=0;i<60;i++){ const c=await st();
  if (Math.abs(c.z-targetZ)<0.35) return c;
  await hold(c.z>targetZ?'KeyW':'KeyS', 420); } return st(); };
// once ileri bak
let c = await st();
// yonu -z yapmak icin dogrudan turn ile ayarla
for (let i=0;i<40;i++){ c=await st(); if (c.dirZ < -0.985) break; await turn(c.dirX>0? -120: 120); }
c = await st(); console.log('  bakis -z:', c.dirX, c.dirZ);
c = await goTo(4);
console.log('  z hizalandi:', c.z);
// sola yanas (x -> -2.6)
for (let i=0;i<50;i++){ c=await st(); if (c.x<=-2.5) break; await hold('KeyA',420); }
c=await st(); console.log('  konum:', c.x.toFixed(2), c.z.toFixed(2), 'activeId:', c.activeId);
ok(c.activeId===null, 'esere bakmadan (yan duruyor) odak YOK');

// sola don (-x'e bak)
for (let i=0;i<40;i++){ c=await st(); if (c.dirX < -0.985) break; await turn(-140); }
c=await st(); console.log('  bakis -x:', c.dirX.toFixed(3), 'activeId:', c.activeId);
ok(c.activeId==='aviation', `yakin + bakiyor -> odak aktif (${c.activeId})`);
await p.screenshot({ path:'shots/03-odak.png' });

// geri cekilip mesafe kapisini dogrula
for (let i=0;i<10;i++){ const cc=await st(); if (Math.hypot(cc.x-(-3.95), cc.z-4) > 3.4) break; await hold('KeyS', 500); }
await p.waitForTimeout(300);
c=await st(); console.log('  geri cekildi:', c.x.toFixed(2), c.z.toFixed(2), 'mesafe=', Math.hypot(c.x+3.95,c.z-4).toFixed(2), 'activeId:', c.activeId);
ok(c.activeId===null, '3m disinda odak kapaniyor');
for (let i=0;i<10;i++){ const cc=await st(); if (Math.hypot(cc.x-(-3.95), cc.z-4) < 2.6) break; await hold('KeyW', 500); }
await p.waitForTimeout(300);
c=await st(); ok(c.activeId==='aviation', 'tekrar yaklasinca odak aciliyor');

console.log('--- KAPI 2: E / panel / ilerleme ---');
await p.keyboard.press('KeyE'); await p.waitForTimeout(700);
c=await st();
ok(await p.locator('[data-testid="project-panel"]').isVisible(), 'E paneli acti');
ok(c.locked===false, 'panel acilinca pointer lock birakildi (kamera durdu)');
ok(c.visited===1, `ilerleme 1 oldu (${c.visited})`);
await p.screenshot({ path:'shots/04-panel.png' });

// panel acikken hareket girdisi yok sayilmali
const before = await st(); await hold('KeyW', 1200); const after = await st();
ok(Math.abs(before.x-after.x)<0.01 && Math.abs(before.z-after.z)<0.01, 'panel acikken WASD kamerayi oynatmiyor');

await p.keyboard.press('Escape');
for (const t of [200,400,800,1500]) { await p.waitForTimeout(t===200?200:t- (t===400?200:t===800?400:800));
  console.log('   +'+t+'ms panel dugum sayisi:', await p.locator('[data-testid="project-panel"]').count(),
              'openPanel:', (await st()).openPanel); }
ok((await p.locator('[data-testid="project-panel"]').count())===0, 'Escape paneli kapatti');
ok(await p.locator('[data-testid="resume-hint"]').isVisible(), '"devam etmek icin tiklayin" ipucu gorunuyor');

// tekrar incele -> sayac artmamali
await p.locator('canvas').click({ position:{x:640,y:360} }); await p.waitForTimeout(400);
await p.keyboard.press('KeyE'); await p.waitForTimeout(600);
c=await st(); ok(c.visited===1, `ayni proje ikinci kez sayilmiyor (${c.visited})`);
await p.keyboard.press('Escape'); await p.waitForTimeout(500);

console.log('CONSOLE ERRORS:', errs.length?errs:'yok');
await b.close();
