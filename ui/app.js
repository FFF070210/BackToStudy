'use strict';
const $=s=>document.querySelector(s),$$=s=>Array.from(document.querySelectorAll(s)),root=$('#root'),modal=$('#modal');
let S,D,chats={Rows:[],Error:''},subjects=[],screens=[],folder='',page='today',day='',topic='',subject='',duration=60,mode='时间',filter='',review=[],reviewAt=0,cardId='',selectedSession='',turn=0,settingsTab='连接与记忆',stage='',currentForm='',toastTimer,capKey='',pageFlag='',picked='',summary='',lastScreen='',anchorID='',previewSubject='',practiceDone=false;
const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const clip=(s,n=30)=>esc(String(s||'').length>n?String(s).slice(0,n)+'…':s);
const I=(id,sz='')=>id?`<svg aria-hidden="true" class="i ${sz}"><use href="#i-${id}"/></svg>`:'';
const btn=(text,action,cls='',ico='',id='',disabled=false)=>`<button type="button" class="btn ${cls}" data-act="${action}" data-id="${esc(id)}" ${disabled?'disabled':''}>${I(ico)}${esc(text)}</button>`;
const primary=(t,a,i='',id='',off=false)=>btn(t,a,'btn-primary lg',i,id,off);
const link=(t,a,id='')=>btn(t,a,'btn-text','',id);
const icon=(t,a,ic,id='')=>`<button type="button" class="btn-icon" title="${esc(t)}" aria-label="${esc(t)}" data-act="${a}" data-id="${esc(id)}">${I(ic)}</button>`;
const tag=(t,s='answer',ic='')=>`<span class="chip st" data-s="${s}">${I(ic,'sm')}${esc(t)}</span>`;
const row=(...v)=>'<div class="row">'+v.join('')+'</div>',sub=t=>'<div class="muted">'+t+'</div>',stack=(...v)=>'<div class="stack">'+v.join('')+'</div>',split=(x,y,extra='')=>`<div class="split ${extra}">${x}${y}</div>`;
const panel=(t,html,right='')=>`<section class="panel">${t?`<div class="panel-hd"><h3>${t}</h3><div class="act">${right}</div></div>`:''}${html}</section>`;
const line=(t,desc='',right='',left='')=>`<div class="lineitem">${left}<div class="fill"><b>${t}</b>${desc?sub(desc):''}</div>${right}</div>`;
const banner=(t,k='tip',ic='info')=>`<div class="softbox row ${k}">${I(ic)}<div class="fill">${t}</div></div>`;
const table=(head,rows)=>`<div class="tablebox"><table class="tbl"><thead><tr>${head.split('|').map(x=>'<th>'+x+'</th>').join('')}</tr></thead><tbody>${rows.map(r=>'<tr>'+r.map(x=>'<td>'+x+'</td>').join('')+'</tr>').join('')}</tbody></table></div>`;
const inp=(name,v='',ph='',max=150)=>`<input class="input" id="${name}" maxlength="${max}" value="${esc(v)}" placeholder="${esc(ph)}" autocomplete="off">`;
const area=(name,v,ph='',max=800)=>`<textarea class="input" maxlength="${max}" id="${name}" rows="3" placeholder="${esc(ph)}">${esc(v)}</textarea>`;
const select=(id,list,val)=>`<select aria-label="${esc(id)}" class="input" id="${id}">${list.map(z=>`<option ${val==z?'selected':''} value="${esc(z)}">${esc(z)}</option>`).join('')}</select>`;
const field=(t,v)=>`<label class="field"><span class="fieldtitle">${t}</span>${v}</label>`;
const check=(id,t,on=false)=>`<label class="check"><input type="checkbox" id="${id}" ${on?'checked':''}>${esc(t)}</label>`;
const seg=(arr,val,action)=>`<div class="seg">${arr.map(z=>`<button class="${z==val?'on':''}" data-act="${action}" data-id="${esc(z)}">${esc(z)}</button>`).join('')}</div>`;
const to=(k)=>String(k).padStart(2,'0'),fmt=v=>to(Math.floor(Math.max(v,0)/60))+':'+to(Math.max(v,0)%60);
const num=s=>'<span class="num">'+esc(s)+'</span>', stamp=s=>{let j=subjects.indexOf(s);return j<0?'':`<span class="subj ${['ds','phy','math','mech','ee','his'][j]}">${'构物数力电史'[j]}</span>`};
const today=()=>S.now.at.slice(0,10),findCard=id=>D.Cards.find(c=>c.Id===id),due=c=>!c.Disabled&&!c.Pending&&c.Due&&c.Due<=S.now.at;
const total=(x,k)=>x.reduce((a,b)=>a+(b[k]||0),0),used=r=>total(r.Turns,'Think')+total(r.Turns,'Wait'),records=d=>D.Sessions.filter(r=>r.Start.slice(0,10)===d),sent=r=>r.Turns.filter(t=>t.Submitted),affected=r=>sent(r).filter(t=>t.WaitingBlocks>0).length;
const val=k=>$('#'+k)?.value?.trim()||'',checked=k=>!!$('#'+k)?.checked;
const send=(action,p={})=>chrome.webview.postMessage({action,...p});
function toast(t){let el=$('#toast');el.textContent=t;el.classList.add('visible');clearTimeout(toastTimer);toastTimer=setTimeout(()=>el.classList.remove('visible'),4800)}
function dialog(t,body,buttons='',form=''){currentForm=form;modal.innerHTML=`<div class="shade"><section class="dialog" role="dialog" aria-modal="true"><div class="between"><h2>${esc(t)}</h2>${icon('关闭','close','x')}</div>${body}<div class="actionbar">${buttons||btn('知道了','close')}</div></section></div>`;root.inert=true;modal.querySelector('input:not([type=checkbox]),textarea,.btn-primary,.btn')?.focus()}
function closeDialog(){currentForm='';modal.innerHTML='';root.inert=false}
function confirmAction(t,desc,a,id='',ok='确认'){dialog(t,'<p class="secondary">'+esc(desc)+'</p>',btn('取消','close')+primary(ok,a,'',id),'confirm')}
function move(dest,id=''){closeDialog();if(dest==='start')prepare(id);if(dest==='records'&&!day)day=today();if(dest==='course')subject=id||S.prefs.Subject;if(dest==='card')cardId=id;if(dest==='detail')selectedSession=id;if(dest==='turn')turn=Number(id);page=dest;draw(true)}
function statusText(){return S.live?S.paused?'已暂停':S.arrived?'回答已到':S.hubHint?'请回看':S.exam?'闭卷验收':S.waiting?'等待回复':'作答中':S.now.rest?'自由休息':S.result?'已通关':S.armed?'守护待命':'准备复习'}
function clockLabel(){return S.now.rest?'休息剩余':S.waiting?(S.now.wait>=60||S.arrived?'已等待':'等待剩余'):'本轮用时'}
function clockValue(){let n=S.now;return fmt(n.rest|| (S.waiting?(n.wait>=60||S.arrived?n.wait:60-n.wait):n.think))}
function update(){
 let n=S.now;const map={minutes:Math.floor(n.sec/60),counter:clockValue(),counterLabel:clockLabel(),think:fmt(n.think),wait:fmt(n.wait),spent:fmt(n.sec),remain:fmt(Math.max(0,(S.active?.Target||0)-n.sec)),flip:Math.max(0,45-n.wait)+' 秒后翻面',cool:n.cooling>0?n.cooling+' 秒后可放弃':'可放弃',next:Math.max(0,S.nudge-n.wait)+' 秒后提醒',rest:fmt(n.rest)};
 $$('[data-clock]').forEach(e=>{if(map[e.dataset.clock]!==undefined)e.textContent=map[e.dataset.clock]});
 $$('[data-progress]').forEach(e=>e.style.width=Math.max(0,Math.min(100,e.dataset.progress==='wait'?n.wait/60*100:n.sec/(S.active?.Target||1)*100))+'%');
}
const watch=k=>`<span class="num" data-clock="${k}"></span>`;
const progress=(k='sec')=>`<div class="bar" data-s="${k==='sec'?'brand':'wait'}"><i data-progress="${k}"></i></div>`;
function draw(reset=false){
 if(!S)return;
 if(pill){drawPill();return}
 let top=$('.page')?.scrollTop||0;
 let nav=['today','courses','cards','records','settings'],on=({course:'courses',card:'cards',practice:'cards',detail:'records',turn:'records',report:'records',start:'today',result:'today'})[page]||page;
 let oldPage=page,view=views[page]||views.today;
 let [title,desc,html,actions='']=view();
 let bar=S.live?`<button data-act="today" class="live" data-s="${S.paused?'pause':S.waiting?'wait':'answer'}">${I('shieldok','sm')}<b>${statusText()}</b>${esc(S.active.Subject)} · 第 ${S.round} 回合　${watch('counter')} ${watch('counterLabel')}</button>`:tag(statusText(),S.now.rest?'rest':S.armed?'answer':'pause',S.armed?'shieldok':'clock');
 root.innerHTML=`<main class="win"><header class="win-tb"><div class="app"><span class="logo">${I('reply')}</span>回到这题</div>${bar}<div class="fill"></div>${S.armed?link('紧急退出','emergency'):''}${S.live||S.now.rest||S.armed?btn('收起到胶囊','hide','sm','collapse'):''}${icon('守护与偏好','settings','gear')}</header><div class="win-body"><nav class="nav">${nav.map((z,i)=>(i===4?'<span class="sp"></span>':'')+`<a href="#" data-act="${z}" class="${on===z?'on':''}">${I(['today','book','cards','chart','gear'][i])}${['今天','课程','易错卡','记录','设置'][i]}</a>`).join('')}</nav><div class="page"><div class="page-hd"><div class="fill"><h1>${title}</h1><div class="sub">${desc}</div></div><div class="act">${actions}</div></div>${html}</div></div></main>`;
 $('.page').scrollTop=reset?0:top;update()
}
function start(){
 window.addEventListener('error',e=>send('clientError',{text:String(e.message)+' @'+e.lineno}));
 chrome.webview.addEventListener('message',e=>{
    const m=e.data;
    if(m.type==='toast'){toast(m.text);return}
    if(m.type==='state'){
      let prev=S;S=m.s;
      document.body.dataset.theme=S.dark?'dark':'light';document.body.classList.toggle('reduce',S.reduced);
      if(!pill){
        D=m.db;chats=m.chats||{Rows:[],Error:''};subjects=m.subjects;screens=m.screens;folder=m.dir;
        if(!subject)subject=S.prefs.Subject;
        if(!prev)page=S.result?'result':'today';
        if(S.exam&&['cards','card','practice'].includes(page)){closeDialog();page='today'}
        if(prev&&!S.live&&!S.result&&page==='start'&&$('#phone')){update();return}
        if(prev&&S.live===prev.live&&!S.result&&['settings'].includes(page)&&!S.bindCandidate&&!prev.bindCandidate&&S.listening===prev.listening&&document.activeElement?.matches('input,textarea,select')&&!S.paused){update();return}
      }
      draw();return
    }
    if(m.type==='tick'&&S){let was=S.now.wait;S.now=m.now;if(pill&&was<90&&m.now.wait>=90)draw();else update();return}
    if(m.type==='route'){move(m.route);return}
    if(m.type==='importError'){dialog('没有导入任何卡片',banner(esc(m.error),'warn','alert')+sub('原题库已保留。修改文件后可重试。'),btn('取消','close')+primary('重新选择','importFile','file',m.subject));return}
    if(m.type==='preview')previewCards(m);
 });
 document.addEventListener('click',e=>{let el=e.target.closest('[data-act]');if(!el||el.disabled)return;e.preventDefault();let a=el.dataset.act,id=el.dataset.id||'';
 if(a==='close'){closeDialog();return}
 if(pill){pillAction(a,id);return}
 if(a==='hide'||a==='exit'){send(a);return}
 if(a==='settings')settingsTab='连接与记忆';
 if(a in views){move(a,id);return}
 mainAction(a,id,el)
 });
 document.addEventListener('keydown',e=>{if(e.key==='Escape'){if(modal.innerHTML)closeDialog();else if(pill)send('fold');else if(page!=='today')move('today')}});
 document.addEventListener('change',e=>{if(!pill)changeMain(e.target)});
 if(pill)document.addEventListener('pointerdown',e=>{if(e.button===0&&e.target.closest('.drag'))send('drag')});
 send('ready');
}

const diagram="<div class=\"plot\"><span class=\"caption\">图 06　/　速度瞬心</span><svg viewBox=\"0 0 400 225\" role=\"img\" aria-label=\"A 向左运动，B 向下运动。过两点分别作速度垂线，交于瞬心 P。\">\n<g fill=\"none\" stroke=\"var(--ink-3)\" stroke-width=\"1.5\" stroke-dasharray=\"5,5\"><path d=\"M106 203V41M72 63H334\"/></g>\n<path d=\"M106 153L263 63\" stroke=\"var(--brand)\" stroke-width=\"12\" stroke-linecap=\"round\"/><path d=\"M106 153L263 63\" stroke=\"var(--surface)\" stroke-width=\"5\" stroke-linecap=\"round\"/>\n<g stroke=\"var(--brand)\" fill=\"var(--surface)\" stroke-width=\"3\"><circle cx=\"106\" cy=\"153\" r=\"7\"/><circle cx=\"263\" cy=\"63\" r=\"7\"/></g>\n<g stroke=\"var(--s-wait)\" stroke-width=\"3\" fill=\"var(--s-wait)\"><path d=\"M97 153H33M263 72v124\"/><path d=\"M39 149l-9 4 9 4zM259 189l4 9 4-9z\"/></g>\n<g font-family=\"var(--font-num)\" font-size=\"17\" font-weight=\"650\" fill=\"var(--ink)\"><text x=\"117\" y=\"173\">A</text><text x=\"271\" y=\"51\">B</text><text x=\"30\" y=\"177\" fill=\"var(--s-wait)\">v<tspan dy=\"4\" font-size=\"12\">A</tspan></text><text x=\"275\" y=\"188\" fill=\"var(--s-wait)\">v<tspan dy=\"4\" font-size=\"12\">B</tspan></text>\n<circle cx=\"106\" cy=\"63\" r=\"5\" fill=\"var(--s-recall)\"/><circle cx=\"106\" cy=\"63\" r=\"12\" fill=\"none\" stroke=\"var(--s-recall)\" opacity=\".55\"/><text x=\"83\" y=\"57\" fill=\"var(--s-recall)\">P</text></g>\n<g fill=\"none\" stroke=\"var(--ink-3)\" stroke-width=\"1.4\"><path d=\"M106 141h-12v12M251 63v12h12\"/></g></svg></div>",forceDiagram="<div class=\"fig\">\n        <svg viewBox=\"0 0 388 92\" width=\"100%\" height=\"88\" style=\"display:block\">\n          <g style=\"stroke:var(--ink-2);fill:none;stroke-width:1.6\">\n            <path d=\"M40 52 L28 72 L52 72 Z\" style=\"fill:var(--surface-3)\"/>\n            <path d=\"M22 72 H58\"/>\n            <path d=\"M26 72 l-6 7 M34 72 l-6 7 M42 72 l-6 7 M50 72 l-6 7 M58 72 l-6 7\" style=\"stroke-width:1.2\"/>\n          </g>\n          <rect x=\"40\" y=\"43\" width=\"300\" height=\"11\" rx=\"3\" style=\"fill:#C8B48F;stroke:#6B5A40;stroke-width:1.4\"/>\n          <circle cx=\"40\" cy=\"48.5\" r=\"4.5\" style=\"fill:var(--surface);stroke:var(--ink);stroke-width:1.8\"/>\n          <text x=\"24\" y=\"38\" style=\"font:700 15px var(--font-num);fill:var(--ink)\">O</text>\n          <g style=\"stroke:var(--s-block);stroke-width:3;fill:var(--s-block)\">\n            <path d=\"M240 6 V36\" />\n            <path d=\"M232 30 L240 42 L248 30 Z\" style=\"stroke-width:1\"/>\n          </g>\n          <text x=\"252\" y=\"24\" style=\"font:700 15px var(--font-num);fill:var(--s-block)\">3 N</text>\n          <g style=\"stroke:var(--ink-3);stroke-width:1.3\">\n            <path d=\"M40 66 V86 M240 58 V86 M44 80 H236\"/>\n            <path d=\"M44 80 l7 -4 M44 80 l7 4 M236 80 l-7 -4 M236 80 l-7 4\"/>\n          </g>\n          <text x=\"128\" y=\"76\" style=\"font:600 13px var(--font-num);fill:var(--ink-2)\">2 m</text>\n          <g style=\"stroke:var(--s-wait);stroke-width:1.8;fill:none\">\n            <path d=\"M352 32 A16 16 0 1 0 364 26\"/>\n            <path d=\"M364 26 l7 -4 M364 26 l7 5\"/>\n          </g>\n          <text x=\"330\" y=\"84\" style=\"font:600 12.5px var(--font-ui);fill:var(--s-wait)\">逆时针 +</text>\n        </svg>\n      </div>";
