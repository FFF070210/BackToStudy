function rateButtons(a){
 return '<div class="rate">'+['忘了','模糊','掌握','太简单'].map((t,j)=>`<button class="btn" data-act="${a}" data-id="${j}">${t}<small>${['10 分钟后','明天','3 天后','7 天后'][j]}</small></button>`).join('')+'</div>'
}
let pickedOn='';
function responseLabel(c){
 if(practiceChoice<0)return '';
 let actual=(c.A||'').match(/^\s*([A-D])(?:[\s。.、．，,]|$)/i)?.[1]?.toUpperCase(),you='ABCD'[practiceChoice];
 return (actual?(actual===you?'答对了':'再看一下')+'　':'')+'你选了 '+you+'　·　'
}
function renderQuestion(c){
 let text=c.Q;
 if(c.Subject==='近代史'&&/\bA[.．、]\s*/.test(text)){
 let pieces=text.split(/(?=\b[A-D][.．、]\s*)/g);
 if(pieces.length>=3)return `<div class="fc-q">${esc(pieces.shift())}</div><div class="answers">${pieces.map((p,j)=>btn(p,'choice',practiceChoice===j?'btn-primary':'','',String(j))).join('')}</div>`;
 }
 return `<div class="fc-q ${c.Subject==='数据结构'?'codeQuestion':''}">${esc(text).replace(/(\d) (N|m|A|V|Ω)(?=[\s，。、？！；：]|$)/g,'$1\u00a0$2')}</div>`+(c.Id==='base-3-0'&&c.Q.includes('3 N')?forceDiagram:'')
}
function capHeader(kind,ic,t,st,counter='counter',label='',fold=false){
 return `<div class="hd"><span class="sti drag" title="拖动胶囊">${I(ic,'lg')}</span><div class="ttl drag"><b>${t}</b><span>${st}</span></div>${counter?`<div class="tm"><div class="v">${watch(counter)}</div><div class="k">${label||watch('counterLabel')}</div></div>`:''}${fold?icon('收起','fold','chevu'):''}</div>`
}
function drawPill(){
 let r=S.active,n=S.now,c=S.card,p=S.prefs;
 let key=[r?.Id,S.round,c?.Id,S.waiting].join('-');
 if(key!==pickedOn){pickedOn=key;practiceChoice=-1}
 let name=r?.Subject||p.Subject,txt=esc(name)+' · 第 '+S.round+' 回合',step=S.exam?'闭卷进行中，不显示提示。':esc(r?.Step||'回看刚才的题目，接着做上一步。');
 let state= S.alarm?'block':S.paused?'pause':S.arrived||S.hubHint?'recall':S.exam?'exam':S.waiting?'wait':n.rest?'rest':'answer';
 let branch=[S.round,S.live,S.waiting,S.arrived,S.hubHint,S.paused,S.alarm,S.exam,S.pass,S.compact,S.idle,S.result,!!n.rest].join('|');
 if(branch!==capKey){stage='';capKey=branch}
 const focus=primary('已收到回复','toggle','check'),back=primary('回到这题','back','reply'),home=icon('打开主窗口','show','window');
 let head='',body='',foot='',meta='',extra='',bar='',fixed=false;
 const box=(title,st,ic,content,actions,clock='counter',meaning='',fold=false)=>{
    head=capHeader(state,ic,title,st,clock,meaning,fold);body=content;foot=actions;
 };
 let mini=S.compact&&((S.live&&!S.paused&&!S.arrived&&!S.alarm&&!S.idle&&!S.waiting)||n.rest);
 if(stage==='abort'||stage==='emergency'||stage==='early'||stage==='endGuard'||stage==='pass'){
    let [t,desc,ok]=({abort:['要放弃这次复习吗？','保留已学记录，不计通关，桌面守护仍开启。','放弃模块'],emergency:['立即解除全部守护？','停止计时和拦截，未完成的模块不计通关。','紧急退出'],early:['提前结束休息？','确认后立即恢复守护。','恢复守护'],endGuard:['结束今日守护？','停止桌面和网页拦截，保留学习记录。','确认结束'],pass:['确认通关？','当前等待也会结束，未评分卡片不计错。','确认通关']})[stage];
    box(t,'请确认操作','alert',esc(desc)+(stage==='abort'&&p.Strength==='冲刺'?sub('首次确认后有 20 秒冷静期。'+watch('cool')):''),btn('取消','cancelStage')+primary(ok,'confirmStage'),'');
    mini=false
 }else if(S.alarm){
    const t=S.alarm==='warn'?'检测到娱乐窗口':S.alarm==='failed'?'未能最小化窗口':'已触发拦截';
    box(S.arrived?'已拦截，回答也到了':t,clip(S.rule,25)+' · '+p.Strength+'模式','shieldx',banner(step,'','target')+sub('若是课件，可仅放行这个窗口的当前标题，最长 30 分钟。'),link('临时放行','allow')+btn('知道了','dismiss','sm')+back,S.live?'remain':'','模块剩余');
 }else if(S.paused){
    box('计时已暂停',esc(S.pauseReason),'pause',stack(banner(S.arrived?'暂停期间收到回复，继续后提示。':'守护仍在运行，暂停不消耗模块时间。','','shieldok'),sub(txt)),link('放弃模块…','abort')+primary('继续复习','resume','play'),'spent','已用时间');
 }else if(S.arrived){
    box('回答已到',txt,'reply',banner(step,'','target'),btn('已回看','toggle')+primary('切回 Antigravity','back','reply'),'wait','本次等待')
 }else if(S.waiting&&S.hubHint){
    box('会话已空闲，回看一下',txt,'reply',sub('请打开原对话核对回复。生成中断也可能显示空闲。'),btn('再等 30 秒','later')+btn('已回看','toggle')+back,'wait','已等待')
 }else if(S.waiting){
    const prompt=n.wait>=S.nudge;
    if(prompt){
        box('回看一下进度','尚未收到回答结束信号','clock',stack(sub('请看一眼原对话，确认是否还在生成。'),banner(step,'','target'),n.wait>=90&&!S.exam?row(btn('换一张卡','another','sm','cards'),btn('做纸笔动作','paper','sm','paper')):''),btn('再等 30 秒','later')+btn('回看进度','back')+focus,'wait','已等待')
    }else{
        head=capHeader(state,S.exam?'lockdoc':'hourglass',S.exam?'等待验收批改':'等待 AI 回复',txt);
        bar=progress('wait');
        let action=(!c||S.exam);
        fixed=!action;
        if(action){
            body=stack(tag('无需评分','pause','paper'),'<div class="fc-q">'+(S.exam?'整理草稿，留出一行写下批改结果。':n.sec>2700?'放下笔，看看窗外远处 20 秒。':'在纸上写下刚才最没把握的一步。收到回答后先核对它。')+'</div>');
        }else if(S.flipped||S.scored){
            body=stack(sub(responseLabel(c)+'参考答案　·　'+clip(c.Topic||c.Source,25)),`<div class="fc-a ${c.Subject==='数据结构'?'codeQuestion':''}">${esc(c.A)}</div>`,S.scored?banner('已记为「'+esc(S.lastGrade)+'」　'+link('撤销','undo')):rateButtons('rate'))
        }else{
            body=`<div class="fc-src">${c.Errors?tag('曾忘 '+c.Errors+' 次','block') :tag(c.Source,'wait')}<b>${clip(c.Subject!==name?c.Subject:c.Topic||name,13)}</b><span class="sp"></span>${c.A&&!S.hold&&n.wait<45?watch('flip')+( ' ' ):''}</div>`+renderQuestion(c)
        }
        foot=(!action&&c.A&&!S.scored?btn(S.flipped?'翻回题面':'看答案','flip','','eye'):'')+(!action&&!S.scored?link('跳过','paper'):'')+focus;
    }
    meta=(n.wait>=60&&!prompt?watch('next'):'模块已用 '+watch('spent'))+'<span class="sp"></span>'+link('撤销标记','cancel')+home;
 }else if(S.idle){
    box('继续刚才的题',txt+' · 长时间没有操作','pen',banner(step,'','target')+sub('刚才在纸上推导吗？没有选择就保留为未确认。'),btn('纸笔推导','paperMark')+btn('短暂离席','leave')+primary('继续','dismissIdle'),'spent','模块已用')
 }else if(S.live&&S.pass&&!S.compact){
    box(r.Short?'热身时间到了':'可以通关了',esc(name)+' · 守护仍在运行','trophy',stack('<b>'+clip(r.Topic,80)+'</b>',sub(r.Short?'热身不会解锁通关休息。':'通关后可选择 10、12 或 15 分钟自由休息。')),btn('继续学习','continue')+primary(r.Short?'结束热身':'本模块通关','pass','checkc'),'spent','已用时间');
 }else if(S.live&&!mini){
    box(S.exam?'闭卷验收中':'作答与推导',txt,S.exam?'lockdoc':'pen',stack(progress(),banner(step,'','target'),sub('模块已用 '+watch('spent')+' / '+r.Target/60+' 分钟　'+esc(S.shortcut))),btn('暂停','pause','','pause')+primary(S.exam?'已提交验收':'已发送，等回复','toggle','send'),'counter','本轮用时',true);
    meta=link(S.exam?'退出闭卷':'闭卷验收','exam')+link('短暂离席','leave')+'<span class="sp"></span>'+home;
 }else if(n.rest){
    box('自由休息','临时放行 · '+S.restEnd.slice(11,16)+' 恢复守护','cup',sub('休息结束后，下一模块需要重新确认手机隔离。'),btn('收起','fold')+primary('提前结束休息','early'),'rest','休息剩余')
 }else if(S.result){
    box('已通关','守护仍在运行','trophy',sub('选择休息时长，开始后临时放行娱乐窗口。'),[10,12,15].map(v=>btn(v+' 分钟','rest',v===p.Break?'btn-primary':'','cup',v)).join(''),'')
 }else if(!mini){
    box('守护已恢复','娱乐窗口将继续受到限制','shieldok',sub('开始下一门课前，请重新把手机放远。'),btn('结束今日守护','endGuard')+primary('安排下一模块','show','arrowr'),'')
 }
 if(mini){
    let tiny=p.Mini&&!n.rest;
    let info=n.rest?'休息至 '+S.restEnd.slice(11,16):(S.note?esc(S.note):'')||('第 '+S.round+' 回合'+(tiny?'':' · 模块 '+watch('minutes')+'/'+r.Target/60+' 分'));
    root.innerHTML=`<div class="cap ${tiny?'mini':''}" data-s="${state}"><span class="grip drag" title="按住拖动">${I('grip','sm')}</span><div class="main drag"><div class="l1"><span class="stw">${n.rest?'休息':S.exam?'验收':'作答'}</span> ${n.rest?'已放行':esc(name)}</div><div class="l2">${info}</div></div><div class="tm"><span class="v">${watch('counter')}</span><span class="k">${watch('counterLabel')}</span></div>${n.rest?btn('回到学习','early'):btn(tiny?'发送':'已发送','toggle','btn-primary',tiny?'':'send')}${icon('展开','fold','chevd')}</div>`
 }else{
    if(!meta)meta=(S.live?link('紧急退出','emergency'):'')+'<span class="sp"></span>'+home;
    root.innerHTML=`<div data-s="${state}" class="capx ${fixed?'fixed':''} ${S.arrived||S.hubHint||S.waiting&&n.wait>=S.nudge?'notify':''}">${head}${bar}<div class="bd">${body}</div><div class="ft">${foot}</div><div class="meta">${meta}</div></div>`;
 }
 update();let boxEl=root.firstElementChild;reportSize();
}
let sizeStamp='';
function reportSize(){
 let el=root.firstElementChild;if(!el)return;
 let n=el.offsetWidth,h=el.offsetHeight,scale=devicePixelRatio;
 sizeStamp=[n,h,scale].join('-');
 send('size',{n,h,scale});
}
if(pill)window.addEventListener('resize',()=>{let el=root.firstElementChild;if(el&&[el.offsetWidth,el.offsetHeight,devicePixelRatio].join('-')!==sizeStamp)reportSize()});
function pillAction(a,id){
 if(['abort','early','endGuard','emergency'].includes(a)||(a==='pass'&&S.waiting)){stage=a;drawPill();return}
 if(a==='cancelStage'){stage='';drawPill();return}
 if(a==='confirmStage'){let cmd=stage==='early'?'rearm':stage;stage='';send(cmd,{flag:true});return}
 if(a==='choice'){practiceChoice=+id;send('flip');return}
 if(a==='rate'||a==='undo'){send(a,{id:S.card?.Id,n:Number(id)});return}
 if(a==='paperMark'||a==='dismissIdle'){send('mark',{flag:a==='paperMark'});return}
 if(a==='leave'){send('pause',{flag:true});return}
 if(a==='continue'){send('continue');return}
 if(a==='rest'){send('rest',{n:+id});return}
 if(a==='pass'){send(a,{flag:true});return}
 send(a)
}
