const fs=require("fs"),path=require("path"),cp=require("child_process");
const {chromium}=require("playwright-core"),{once}=require("events");
const sleep=ms=>new Promise(ok=>setTimeout(ok,ms));
const ext=path.resolve("WebGuard");
const profile = fs.mkdtempSync(path.resolve("preview/edge-"));
let ctx,gate;
(async()=>{
 gate=cp.spawn(path.resolve("GateProbe.exe"),[],{windowsHide:true});
 let output=(await once(gate.stdout,'data'))[0].toString().trim(); console.log(output);if(output!=="READY")throw Error(output);
 gate.stdout.on('data',b=>console.log("gate",b.toString().trim()));
 gate.stdin.write("on\n");
 ctx=await chromium.launchPersistentContext(profile,{executablePath:process.env.BROWSER_EXE||"C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",headless:true,ignoreDefaultArgs:['--disable-extensions'],args:[
 '--no-first-run','--disable-background-networking','--disable-sync','--disable-component-update',
 '--disable-extensions-except='+ext,'--load-extension='+ext,'--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1','--no-proxy-server']});
 const sw=ctx.serviceWorkers()[0]||await ctx.waitForEvent("serviceworker",{timeout:7000});
 console.log(sw.url());
 sw.on('console',x=>console.log(x.text()));
 async function masks(n){
   let rules;
   for(let i=0;i<24;i++){
    rules=await sw.evaluate(()=>chrome.declarativeNetRequest.getSessionRules());
    if(rules.length===n)break; await sleep(200);
   }
   console.log(n,JSON.stringify(rules));
   if(rules.length!==n)throw Error('sync failed');
 }
 await masks(2);gate.stdin.write('check\n');
 const page=ctx.pages()[0]||await ctx.newPage();
 async function check(host,b){
   let message='';
   try{await page.goto('https://'+host+'/offline-test',{timeout:3500})}catch(err){message=err.message.split('\n')[0];}
   console.log(host,message);
   if(b!==/ERR_BLOCKED_BY_CLIENT|ERR_BLOCKED_BY_ADMINISTRATOR/.test(message))throw Error('unexpected navigation');
 }
 await check('www.douyin.com',true);await check('video.bilibili.com',true);await check('douyin.com.example.invalid',false);
 gate.stdin.write('off\n');await masks(0);await check('www.douyin.com',false);
 gate.stdin.write('one\n');await masks(1);await check('www.bilibili.com',false);await check('douyin.com',true);
 gate.stdin.write('on\n');await masks(2);
 gate.stdin.end('exit\n');await masks(0);console.log('Release and reconnection rules PASSED');
})().catch(e=>{console.error(String(e));process.exitCode=1}).finally(async()=>{if(gate&&!gate.stdin.destroyed)gate.stdin.end('exit\n');if(ctx)await ctx.close();});
