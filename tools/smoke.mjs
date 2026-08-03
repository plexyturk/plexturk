import { chromium } from '@playwright/test';
const b = await chromium.launch({ executablePath:'/opt/pw-browsers/chromium-1194/chrome-linux/chrome',
  args:['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] });
const p = await b.newPage({ viewport:{width:1024,height:768} });
const errs=[]; p.on('console',m=>{if(m.type()==='error')errs.push(m.text())});
p.on('pageerror',e=>errs.push('pageerror: '+e.message));
await p.goto('http://127.0.0.1:3000/');
await p.waitForSelector('canvas',{timeout:60000});
await p.waitForTimeout(4000);
await p.locator('canvas').click({position:{x:512,y:384}});
await p.waitForTimeout(500);
console.log('dev sunucu pointer lock:', await p.evaluate(()=>document.pointerLockElement!==null));
console.log('sahne durumu:', JSON.stringify(await p.evaluate(()=>globalThis.__museum())));
await p.screenshot({path:'shots/10-dev-1024x768.png'});
console.log('console hatalari:', errs.length?errs:'yok');
await b.close();
