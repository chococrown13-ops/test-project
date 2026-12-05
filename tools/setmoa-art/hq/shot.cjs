// node shot.cjs <name> <outdir> [hash...] : renders <name>.html once per #hash (a variant), saving <name>-<hash>.png
const { chromium } = require('playwright');
(async()=>{const [name,out,...hs]=process.argv.slice(2);const b=await chromium.launch();
for(const h of (hs.length?hs:[''])){const p=await b.newPage({viewport:{width:820,height:820}});p.on('pageerror',e=>console.log('ERR',e.message));
await p.goto('file://'+__dirname+'/'+name+'.html'+(h?'#'+h:''));await p.waitForTimeout(300);
await (await p.$('#c')).screenshot({path:out+'/'+name+(h?'-'+h:'')+'.png'});await p.close();}await b.close();})();
