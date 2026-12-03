const { chromium } = require('playwright');
(async()=>{const b=await chromium.launch();const p=await b.newPage({viewport:{width:820,height:820}});
p.on('pageerror',e=>console.log('ERR',e.message));
await p.goto('file://'+__dirname+'/'+process.argv[2]+'.html');await p.waitForTimeout(300);
await (await p.$('#c')).screenshot({path:__dirname+'/'+process.argv[2]+'.png'});await b.close();})();
