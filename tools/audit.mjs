import { chromium } from '@playwright/test';
const b = await chromium.launch({ executablePath:'/opt/pw-browsers/chromium-1194/chrome-linux/chrome',
  args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
// masaustu: isik butcesi
const p = await b.newPage({ viewport:{width:1280,height:720} });
await p.goto('http://127.0.0.1:3100/'); await p.waitForSelector('canvas'); await p.waitForTimeout(3000);
const s = await p.evaluate(()=>globalThis.__museum());
console.log('sahnedeki isik sayisi:', s.lights, '(<=9 olmali)');
console.log('golge ureten isik  :', s.shadowLights, '(<=3 olmali)');
console.log(s.lights<=9 && s.shadowLights<=3 ? 'PASS isik butcesi' : 'FAIL isik butcesi');
await p.close();
// mobil goruntu
const m = await b.newPage({ viewport:{width:390,height:844}, hasTouch:true, isMobile:true, deviceScaleFactor:2 });
await m.goto('http://127.0.0.1:3100/'); await m.waitForSelector('[data-testid="mobile-gallery"]');
await m.waitForTimeout(1200);
await m.screenshot({ path:'shots/08-mobil.png' });
await m.getByTestId('mobile-card').nth(2).click(); await m.waitForTimeout(700);
await m.screenshot({ path:'shots/09-mobil-panel.png' });
console.log('mobil panel gorunur:', await m.getByTestId('project-panel').isVisible());
await b.close();
