'use strict';
// Only top-level navigations. The extension does not request tabs, history or page access.
const endpoint = 'http://127.0.0.1:37261/review-gate/v1';
const lists = [['douyin.com','iesdouyin.com'], ['bilibili.com','b23.tv']];
const ids = [501, 502];
let running = false, refresh = false, controller;
async function apply(mask, connected) {
  const old = await chrome.declarativeNetRequest.getSessionRules();
  const addRules = [];
  lists.forEach((domains,i) => {
    if (mask & (1<<i)) addRules.push({
      id: ids[i], priority: 1, action: {type: 'block'},
      condition: {requestDomains: domains, resourceTypes: ['main_frame']}
    });
  });
  if (old.map(x=>x.id).sort().join(',') !== addRules.map(x=>x.id).sort().join(',')) {
    await chrome.declarativeNetRequest.updateSessionRules({removeRuleIds: ids, addRules});
  }
  const title = !connected ? '小窗未连接，点此重连' : mask ? '正在拦截 ' + lists.filter((d,i)=>mask&(1<<i)).map(d=>d[0]).join(' / ') : '已连接，正在放行';
  await chrome.action.setBadgeBackgroundColor({color: mask ? '#106752' : '#596964'});
  await chrome.action.setBadgeText({text: mask ? 'ON' : connected ? '休' : ''});
  await chrome.action.setTitle({title});
}
async function sync() {
  if (running) return;
  running = true;
  let mask = -1;
  try {
    while (true) {
      controller = new AbortController();
      const abort = setTimeout(()=>controller.abort(), 13000);
      let text;
      try {
        const res = await fetch(endpoint, {method:'GET', cache:'no-store', redirect:'error',
          credentials:'omit', signal:controller.signal,
          headers:{'X-Review-Gate': chrome.runtime.id, 'X-Review-Mask':String(mask)}});
        if(!res.ok)throw Error('offline');
        text=await res.text();
      } finally { clearTimeout(abort); }
      if(!/^review-gate-v1:[0-3]$/.test(text))throw Error('invalid state');
      mask = Number(text.slice(-1));
      await apply(mask,true);
    }
  } catch (_) {
    try { await apply(0,false); } catch (_) {
      await chrome.declarativeNetRequest.updateSessionRules({removeRuleIds:ids}).catch(()=>{});
    }
  } finally {
    controller=null; running=false;
    if(refresh){refresh=false;void sync();}
  }
}
async function start() {
  if (!await chrome.alarms.get('review-resync')) await chrome.alarms.create('review-resync',{periodInMinutes:0.5});
  void sync();
}
chrome.runtime.onInstalled.addListener(start);
chrome.runtime.onStartup.addListener(start);
chrome.alarms.onAlarm.addListener(event=>{if(event.name==='review-resync') void sync();});
chrome.action.onClicked.addListener(()=>{if(running && controller){refresh=true;controller.abort();}else void sync();});
void start();
