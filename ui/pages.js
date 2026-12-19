let plans=[],fields={},activeCourse='',searchText='',filterDue='',filterSource='',filterKind='',filterChapter='',lastPlan=null,planKey='',cardPage=0,practiced=[],practiceFlip=false,practiceRated=false,shortMode='',practiceChoice=-1;
function courseChats(z){return chats.Rows.filter(c=>c.Subject===z)}
function following(z){return D.Follow?.includes(z)}
function followText(z){
 if(D.Binds[z])return '插件已绑定 · '+D.Binds[z].slice(0,8);
 if(!following(z))return '手动标记等待';
 if(chats.Error)return '索引不可用 · 手动标记等待';
 let recent=courseChats(z),p=D.Pins[z],match=recent.find(x=>x.Id===p);
 if(p)return match?'仅跟随 · '+match.Title:'固定会话未找到，请重新选择';
 return recent.length?'按项目跟随 · 最近「'+recent[0].Title+'」':'自动跟随 · 等待本项目首次发送'
}
function opener(z){return D.Files[z]?.Opening&&!D.Files[z].Error&&!S.exam?btn('复制开场白','opening','','',z):''}
function hubPanel(){
 const valid=Object.values(D.Files).filter(m=>!m.Error).length,auto=D.Follow.length;
 const count=subjects.filter(z=>courseChats(z).length).length,control=courseChats('总控')[0];
 let about=auto?(chats.Error||('已找到 '+count+' 门课的对话'+(control?'和「'+esc(control.Title)+'」':'')+'。开始模块后，只跟随本课程项目里的新发送。')):'自动查找 study hub 中的总计划和分科记忆，按课程匹配已有对话。';
 return panel('反重力学习内容',stack(line(valid?'已读取 '+valid+' / 7 份记忆':'连接你的复习目录',about,row(link('选择目录','browseHub'),btn(auto?'重新同步':'一键连接',auto?'refresh':'connectHub','btn-primary',auto?'refresh':'link'))),
 sub('只读本地 Markdown、会话标题和状态。不会代你发送消息或读取聊天正文。')),auto?tag(auto+' 科已开启跟随','answer','link'):'')
}
function leadAction(z,short=false){
 const available=(D.Files[z]?.Leads||[]),count=available.filter(f=>!D.Cards.some(c=>c.Subject===z&&c.Q===f.Q&&!c.Id.startsWith('base-'))).length;
 if(!available.length||S.exam)return '';
 if(!count)return link('查看已导入卡片','subjectCards',z);
 return short?link('预览 '+count+' 张','leads',z):btn('预览 '+count+' 张易错卡','leads','','cards',z)
}
function memoryRows(){
 return ['总控',...subjects].map(z=>{
 let f=D.Files[z],p=f?.Plans.at(-1),all=z==='总控',titles=courseChats(z),count=f?.Leads?.length;
 let status=all?(titles.length?'已识别「'+titles[0].Title+'」':'只读阶段安排'):followText(z);
 let tools=row(leadAction(z,true),all?'':link('会话设置','selectChat',z),link(f?'重选文件':'选择文件','memory',z),f?link('移除','forget',z):'');
 let label=f?(f.Error?'同步失败':all?'阶段安排与考试顺序':p?.Topic||'尚未识别模块'):'尚未连接记忆';
 return '<div class="mem-row">'+(all?bigIcon('book'):stamp(z))+'<div class="fill"><b>'+z+'　'+clip(label,32)+'</b>'+sub(clip(status,60))+(f?sub('<span title="'+esc(f.File)+'">'+esc(f.Error||f.File.split('\\').at(-1)+' · '+f.Sync)+'</span>'):'')+'</div>'+tools+'</div>'
 }).join('')
}
function selectChat(z){
 const recent=courseChats(z),p=D.Pins[z];
 let options=recent.map(c=>line(esc(c.Title||'未命名会话'),esc(c.Id.slice(0,8)),p===c.Id?tag('已选定'):link('只跟随它','follow',z+'|'+c.Id))).join('');
 dialog(z+' · 教学会话',stack(sub(esc(followText(z))),sub('自动跟随同一项目里新发的消息。只学一段对话时，也可以按标题固定。'),row(btn('按项目自动跟随','follow','btn-primary','link',z+'|auto',!D.Files[z]),btn('手动标记','follow','','',z+'|off')),options?'<div class="preview">'+options+'</div>':sub(esc(chats.Error||'暂无历史对话。开启跟随后，在该科目项目里照常发送即可。'))),link('使用插件绑定','bind',z)+btn('关闭','close'))
}
function planList(){
 let dayKey=today(),top=D.Files['总控'],out=[];
 let base=(top?.Plans||[]).filter(x=>(!x.Day||x.Day===dayKey)&&x.Topic);
 for(let x of base){
    const own=D.Custom[x.Subject],extra=D.Files[x.Subject]?.Plans?.at(-1);
    let p={...x,Progress:x.Progress||extra?.Progress||'',Exam:x.Exam||extra?.Exam||'',Step:x.Step||extra?.Step||'',Weak:x.Weak||extra?.Weak||'',src:'总控记忆',sync:top.Sync,bad:!!top.Error};
    if(own?.Day===dayKey){if(out.some(z=>z.Subject===x.Subject))continue;p={...own,src:'今日手动安排'}}
    else p.conflict=extra?.Topic&&extra.Topic!==x.Topic?extra:null;
    out.push(p)
 }
 for(let z of subjects){
    let own=D.Custom[z];if(own?.Day===dayKey&&!out.some(x=>x.Subject===z))out.push({...own,src:'今日手动安排'})
 }
 let completed=records(dayKey).filter(r=>r.Passed&&!r.Short);
 return out.map(p=>({...p,done:completed.some(r=>r.Subject===p.Subject&&r.Topic===p.Topic)}))
}
function planFor(z){let a=planList(),extra=D.Files[z]?.Plans?.at(-1);return a.find(t=>!t.done&&t.Subject===z)||a.find(t=>t.Subject===z)||(extra?{...extra,src:'分科记忆',Minutes:S.prefs.Minutes,bad:!!D.Files[z].Error}:{Subject:z,Topic:'',Minutes:S.prefs.Minutes})}
function prepare(z){let p=planList().find(t=>!t.done&&(!z||z===t.Subject));subject=z||p?.Subject||S.prefs.Subject;lastPlan=p||planFor(subject);duration=lastPlan.Minutes||60;mode='时间';topic=lastPlan.Topic||'';if(![50,60,75,90].includes(duration))duration=60}
const activeDone=()=>records(today()).filter(r=>r.Passed&&!r.Short);
function waitStats(recs){
 let n=total(recs.map(r=>({n:sent(r).length})),'n'),hits=recs.reduce((a,r)=>a+affected(r),0);
 let old=recs.filter(r=>r.Topic==='2.0 历史记录').reduce((v,r)=>v+sent(r).length,0);
 if(old)return n+' 次等待，其中 '+old+' 次旧记录无等待拦截明细'+(n>old?'，其余 '+hits+' 次触发守护':'');
 return n?n+' 次等待，'+hits+' 次触发守护':'还没有等待记录'
}
function readySection(){
 let n=activeDone(),stats=records(today()),items=planList(),cards=D.Cards.filter(due),r=items.find(z=>!z.done),p=r||planFor(S.prefs.Subject),s=r?.Subject||S.prefs.Subject;
 let notes=subjects.filter(z=>D.Files[z]?.Plans.at(-1)?.Topic),fromNotes=!items.length&&p.Topic;
 let tip=fromNotes?clip(p.Step||p.Progress||'接着上次的进度复习。',84):r?.Weak?('上次卡点　'+clip(r.Weak,84)):r?.Step?('接下来　'+clip(r.Step,84)):'先把手机放远。发出第一条消息后，用等待时间复习一道旧题。';
 const sync=D.Files['总控'];
 let hero=`<div class="hero"><div><div class="row">${stamp(s)}<span class="subject">${s}</span>${tag((r?.Minutes||S.prefs.Minutes)+' 分钟','brand','clock')}</div><h2>${r?clip(r.Topic,44):items.length?'今天的计划已完成':fromNotes?clip(p.Topic,46):'从一门课开始'}</h2><div class="secondary">${tip}</div><div class="actionbar">${primary('开始复习','start','play',s)}${fromNotes?opener(s):''}${link('先做一点','warm')}</div></div>${illustration(s)}</div>`;
 let plan=panel('今日计划',items.length?items.map((x,j)=>line(clip(x.Topic,34),x.Subject+'　·　'+x.Minutes+' 分钟　·　'+esc(x.src),x.done?tag('已完成','answer','check'):link(x.conflict?'核对进度':'开始','startPlan',String(j)),stamp(x.Subject))).join(''):stack(sub(sync?'暂未识别到今天的模块。可手动安排或检查 Markdown 格式。':'手动安排今天的科目，或从已有学习记忆中读取计划。'),row(btn('添加任务','plan','','plus',s),link('连接学习记忆','settings'))),items.length?link('添加或调整','plan',s):'');
 if(!items.length&&notes.length){
    plan=panel('各科下次从这里开始',notes.map(z=>line(z,clip(planFor(z).Topic,40),link('开始','start',z),stamp(z))).join(''),link('安排今天','plan',s))
 }
 let overview=panel('今日回顾',stack(row('<b class="large num">'+Math.floor(n.reduce((t,r)=>t+used(r),0)/60)+'</b>','分钟已通关'),sub(n.length+' 个完整模块　·　'+waitStats(stats)),line('到期卡片　'+cards.length+' 张','',link(cards.length?'去复习':'查看题库',cards.length?'dueCards':'resetCards'))),link('记录','records'));
 return (S.armed?banner('桌面守护已恢复。下一模块请重新确认手机隔离。　'+link('结束今日守护','endGuard'),'tip','shieldok'):'')+(r?.conflict?banner('两份记录的模块不同。　'+link('确认以哪份为准','plan',s),'warn','alert'):'')+(sync?.Error?banner('总控同步失败，当前显示上次读取的内容。　'+link('检查来源','settings'),'warn','alert'):'')+hero+split(plan,stack((fromNotes?panel('反重力 · '+s,stack(sub(esc(followText(s))),D.Files[s].Error?banner(esc(D.Files[s].Error),'warn'):sub('记忆更新于 '+esc(D.Files[s].Sync)),leadAction(s)),link('管理','settings')):''),overview,sync?.Summary?panel('总控安排',sub(esc(sync.Summary))):''))
}
const views={
 today(){
    if(S.live){
      let r=S.active;
      let content=`<div class="hero"><div class="stack">${row(stamp(r.Subject),tag(statusText(),S.paused?'pause':S.waiting?'wait':'answer'),'第 '+S.round+' 回合')}<div class="row"><b class="large">${watch('counter')}</b>${watch('counterLabel')}</div>${progress()}${sub('模块已用 '+watch('spent')+'　/　'+r.Target/60+' 分钟') }<div class="row">${S.paused?primary('继续复习','resume','play'):primary(S.waiting?'已收到回复':'已发送，等回复','toggle',S.waiting?'check':'send')}${S.paused?'':btn('暂停计时','pause','','pause')}</div></div>${illustration(r.Subject,S.exam)}</div>`;
      return [esc(r.Subject)+'　·　'+clip(r.Topic,26),esc(r.Start)+' 开始　·　'+r.Mode+'模式'+(r.Short?'　·　热身不计通关':''),content+
       split(panel('接下来',stack(S.exam?banner('闭卷中，相关提示和答案已隐藏。','','lockdoc'):`<div class="secondary">${esc(r.Step||'回到最后一道题，写下你还不确定的一步。')}</div>`,row(link('修改下一步','setStep'),!S.exam&&!S.waiting&&S.round===1&&r.Topic===D.Files[r.Subject]?.Plans?.at(-1)?.Topic?opener(r.Subject):'',btn('回到 Antigravity','back','sm','reply')))),panel('模块守护',line('反重力会话',esc(followText(r.Subject)),link('管理','settings'))+line('桌面守护',S.prefs.Strength+'模式',tag(S.armed?'运行中':'未启动'))+line('浏览器增强','',sub(esc(S.web)))+sub(esc(S.shortcut||'快捷键未启用'))))+
       `<div class="sticky-bottom">${btn('放弃模块…','abort','btn-danger-text')}${!S.paused&&!S.waiting?btn(S.exam?'退出闭卷':'进入闭卷','exam','','lockdoc'):''}${!S.paused&&!S.waiting?link('验收与归档','evidence'):''}<div class="fill"></div>${S.pass?primary(r.Short?'结束热身':'本模块通关','pass','checkc'):sub(r.Mode==='成果'?'验收通过并完成归档，或计满计划时间后通关。':'剩余 '+watch('remain'))}</div>`,S.paused?tag(S.pauseReason||'暂停中','pause'):link('查看回合','detail',r.Id)]
    }
    if(S.result)return views.result();
    if(S.now.rest)return ['自由休息','休息到期后自动恢复守护',`<div class="centerpiece">${bigIcon('cup')}<h2>休息剩余　${watch('rest')}</h2><p>已临时放行娱乐窗口，${S.restEnd.slice(11,16)} 恢复守护。</p><div class="actionbar">${btn('提前结束休息','early')+primary('收起到胶囊','hide','collapse')}</div></div>`];
    let sync=D.Files['总控'];
    return ['今天',today()+'　'+new Date(today()+'T00:00').toLocaleDateString('zh-CN',{weekday:'long'})+(sync?'　·　总控记忆上次同步 '+esc(sync.Sync):Object.keys(D.Files).length?'　·　分科记忆':'　·　手动安排'),readySection(),row(link('连接与记忆','settings'),btn('安排任务','plan','','plus',S.prefs.Subject))]
 },
 start(){
    if(S.live||S.result||S.now.rest)return views.today();
    let last=lastPlan||{},bind=D.Binds[subject];
    let choose=`<div class="choicegrid">${subjects.map(z=>`<button class="option ${z===subject?'on':''}" data-act="choose" data-id="${z}">${stamp(z)}${z}${z===subject?I('check'):''}</button>`).join('')}</div>`;
    let body=panel('',stack(field('课程',choose),field('学习模块',inp('topic',topic,'可留空，默认自主复习')),duration===5?tag('5 分钟热身，不计通关','wait'):row(seg([50,60,75,90].map(t=>t+' 分钟'),duration+' 分钟','duration'),seg(['时间','成果'],mode,'mode')),field('下一步',inp('nextStep',last.Step,'例如，先过 A、B 两点作垂线',320)),last.src==='分科记忆'?row(opener(subject),sub('开始后，在该科项目粘贴并发送。')):'',check('phone','我已把手机放到必须起身才能拿到的地方')));
    let guard=panel('本次守护',line('桌面拦截','开始时启用',tag(S.prefs.Strength+'模式'),I('shieldok'))+line('浏览器增强',esc(S.web),'',I('globe'))+line('教学会话',esc(followText(subject)),link('管理','settings'),I('link'))+line('通关后休息','手动通关后解锁',S.prefs.Break+' 分钟',I('cup'))+sub('长时间没有操作只会轻声询问。'+(mode==='成果'?'验收通过并归档后可提前通关。':'计满时长后可手动通关。')));
    return ['开始模块',esc(last.src||'本次手动安排')+'　·　可修改课程和时长',(last.conflict?banner('课程记忆显示「'+clip(last.conflict.Topic)+'」。'+link('使用分科记录','useOwn'),'warn','alert'):'')+split(body,guard)+`<div class="sticky-bottom">${link('暂时不想学？','warm')}<span id="phoneWhy" class="muted">放远手机并勾选后才能开始。</span><div class="fill"></div>${btn('返回','today')+primary('开始复习','begin','play','',true)}</div>`]
 },
 result(){
    let r=D.Sessions.find(x=>x.Id===S.result);if(!r)return ['今天',today(),readySection()];
    return ['本模块已通关',esc(r.Subject)+'　/　'+esc(r.Topic),`<div class="hero"><div class="stack">${row(bigIcon('checkc'),'<h2>完成了 '+Math.floor(used(r)/60)+' 分钟复习</h2>')}${sub(waitStats([r])+'。收尾单独计算。')+sub('等待中完成 '+r.Events.filter(e=>e.Text.startsWith('等待卡自评')).length+' 次自评，撤销 '+r.Events.filter(e=>e.Text==='撤销等待卡自评').length+' 次')}${row(tag('闭卷 · '+(r.Exam||'未验收'),r.Exam==='通过'?'answer':'pause'),tag(r.Archived?'已确认归档':'未确认归档',r.Archived?'answer':'pause'))}</div>${illustration(r.Subject)}</div>`+split(panel('自由休息',stack(seg(['10 分钟','12 分钟','15 分钟'],S.prefs.Break+' 分钟','restDuration'),primary('开始休息','rest','cup'),sub('开始休息后临时放行娱乐，到期自动恢复。'))),panel('下一步',stack(esc(planList().find(x=>!x.done)?.Topic||'自行安排下一个模块。'),link('查看回合明细','detail',r.Id),link('结束今日守护','endGuard'))))]
 },
 courses(){
    let cards=subjects.map(z=>{let a=planFor(z),hist=D.Sessions.filter(r=>r.Subject===z),e=hist.filter(r=>['通过','未通过'].includes(r.Exam)),p=D.Cards.filter(c=>c.Subject===z);
    return panel('',stack(row(stamp(z),'<h3>'+z+'</h3>'),sub('计划　'+clip(a.Progress||'暂无章节进度',18)),`<b>${clip(a.Topic||'尚未安排',20)}</b>`,sub(e.length?'闭卷通过 '+e.filter(r=>r.Exam==='通过').length+' / '+e.length+' 次':'闭卷掌握情况待评估'),row(tag('到期 '+p.filter(due).length+' 张','wait'),link('课程详情','course',z))))}).join('');
    return ['课程','章节进度、闭卷结果与易错卡分别统计。',`<div class="six">${cards}</div>`,btn('学习记忆','settings','','link')]
 },
 course(){
    let z=subject,a=planFor(z),rows=D.Sessions.filter(r=>r.Subject===z).reverse(),mm=D.Files[z],weak=D.Cards.filter(c=>c.Subject===z&&c.Errors).sort((a,b)=>b.Errors-a.Errors);
    let exam=a.Exam||mm?.Plans?.at(-1)?.Exam||'',n=/^\d{4}-\d\d-\d\d$/.test(exam)?Math.round((Date.parse(exam)-Date.parse(today()))/86400000):NaN;
    return [z,esc(mm?.Sync?'分科记忆同步于 '+mm.Sync:'暂无分科记忆'),split(panel('章节与计划',stack(line(clip(a.Topic||'暂无计划',40),clip(a.Step||'尚无下一步',80),link('调整','plan',z)),line('进度',esc(a.Progress||'待核对')),line('考试日期',esc(exam||'未提供'),isFinite(n)?tag(n>=0?'还有 '+n+' 天':'已结束','wait'):''),...((mm?.Plans||[]).slice(-5).map(t=>line(clip(t.Topic||z),clip(t.Step||t.Weak||'未标注')))))),panel('薄弱点',sub(esc(a.Weak||'没有已确认的薄弱点'))+weak.slice(0,4).map(c=>line(clip(c.Q,18),'忘了 '+c.Errors+' 次',link('查看','card',c.Id))).join('')+btn('查看本科卡片','subjectCards','sm','cards',z)))+panel('模块记录',rows.slice(0,10).map(r=>line(clip(r.Topic),r.Start+'　·　闭卷 '+esc(r.Exam||'未记录'),link('明细','detail',r.Id))).join('')||sub('暂无记录')),row(link('返回六科','courses'),primary('开始复习','start','play',z,!!(S.live||S.result||S.now.rest)))]
 },
 cards:cardLibrary,card:cardDetail,practice:practicePage,records:recordPage,detail:detailPage,turn:turnPage,report:reportPage,settings:settingsPage
};
function bigIcon(ic){return `<div class="bigicon">${I(ic,'lg')}</div>`}
function illustration(s,hidden=false){
 if(s==='理论力学'&&!hidden)return diagram;
 let j=subjects.indexOf(s);
 let steps=['看题','纸上推导','发出答案','等回复'];
 return `<div class="studyart" data-course="${j}"><div class="arthead">${I(['code','atom','sigma','gearbox','bolt','scroll'][j]||'pen','xl')}<b>${esc(s)}</b></div><div class="steps">${steps.map((x,n)=>`<span class="${(S.waiting?3:0)===n?'focus':''}"><small>0${n+1}</small>${x}</span>`).join('')}</div><strong>${hidden?'闭卷验收中，提示已隐藏':S.live?'每次只做眼前这一步':'等回复时，先做一道旧题。'}</strong></div>`
}

function cardLibrary(){
 if(S.exam)return ['闭卷验收中','相关答案已隐藏',btn('回到作答','today')];
 let list=D.Cards.filter(c=>(!filter||c.Subject===filter)&&(!searchText||(c.Q+c.Topic).toLowerCase().includes(searchText.toLowerCase()))&&(!filterDue||(filterDue==='已到期'?due(c):filterDue==='收藏'?c.Star:filterDue==='待核对'?c.Pending:filterDue==='已停用'?c.Disabled:!c.Disabled&&!c.Pending))&&(!filterSource||c.Source===filterSource)&&(!filterKind||c.Kind===filterKind)&&(!filterChapter||c.Topic===filterChapter)).sort((a,b)=>(+!!b.Pending- +!!a.Pending)||(+!!due(b)- +!!due(a))||(b.Errors-a.Errors));
 cardPage=Math.min(cardPage,Math.max(0,Math.ceil(list.length/7)-1));review=list.filter(c=>!c.Pending&&!c.Disabled).map(c=>c.Id);
 let opts=(key,all)=>[all,...new Set(D.Cards.filter(c=>!filter||c.Subject===filter).map(c=>c[key]).filter(Boolean))];
 let tools=`<div class="filterbar">${select('filter',['全部科目',...subjects],filter)}${select('chapter',opts('Topic','全部章节'),filterChapter)}${select('source',opts('Source','全部来源'),filterSource)}${select('kind',opts('Kind','错误类型'),filterKind)}${select('due',['全部状态','可练习','已到期','待核对','收藏','已停用'],filterDue)}${link('重置','resetCards')}</div>`;
 let body=list.length?table('题目 / 章节|科目|来源|遗忘|复习时间|操作',list.slice(cardPage*7,cardPage*7+7).map(c=>[`<button class="plain" data-act="card" data-id="${c.Id}">${clip(c.Q,24)}</button>`+sub(clip(c.Topic||c.Kind,24)),c.Subject,esc(c.Source),c.Errors,c.Pending?tag('待核对','recall'):c.Disabled?tag('已停用','pause'):due(c)?tag('已到期','wait'):c.Due?c.Due.slice(5,16):'未练习',row(icon('收藏','star',c.Star?'checkc':'star',c.Id),link(c.Pending?'核对':'详情','card',c.Id))])):sub('当前条件下没有卡片。可以重置筛选或导入新题。');
 return ['易错卡',D.Cards.filter(due).length+' 张到期　·　'+D.Cards.filter(c=>c.Pending).length+' 张待核对　·　等待时优先同科错题',tools+panel('',body+`<div class="between">${sub('共 '+list.length+' 张　·　第 '+(cardPage+1)+' 页')}${row(btn('上一页','prev','sm','chevl','',!cardPage),btn('下一页','next','sm','chevr','',(cardPage+1)*7>=list.length))}</div>`)+row(inp('search',searchText,'按题目或章节搜索'),btn('查找','search','','search'),link('恢复内置题库…','restoreAsk')),row(link('新建闪卡','new'),btn('导入','importAsk','sm','upload'),primary('开始复习','practiceStart','play','',!review.length))]
}
function cardDetail(){
 let c=findCard(cardId);if(!c)return cardLibrary();
 return [esc(c.Topic||'闪卡详情'),esc(c.Subject+'　·　'+c.Kind+'　·　'+c.Source),split(panel('题目',stack(`<p class="question">${esc(c.Q)}</p>`,banner(`<div class="answer">${esc(c.A||'纸笔动作，无需评分')}</div>`,'','eye'),sub('来源　'+esc(c.From||c.Source)),c.Pending?banner('待核对的题目不会进入等待。请先确认答案。','warn','alert'):'')),panel('复习记录',line('遗忘次数','',c.Errors+' 次')+line('连续正确','',c.Streak+' 次')+line('下次复习',esc(c.Due||'未安排'))+c.History.slice(-6).reverse().map(h=>line(h.Label,h.At)).join('')+(c.History.length?link('撤销最近评分','undo',c.Id):'')))+row(btn(c.Star?'取消收藏':'收藏','star','','star',c.Id),btn(c.Disabled?'恢复练习':'停用','disable','','pause',c.Id),primary(c.Pending?'核对并启用':'编辑纠错','editCard','edit',c.Id)),link('返回卡库','cards')]
}
function practicePage(){
 let c=findCard(practiced[reviewAt]);if(!c)return ['本次复习结束','自评保存在卡片记录里，短任务不计通关。',panel('本次看过 '+reviewAt+' 张',row(btn('返回卡库','cards'),primary('接着开始正式模块','start','play',subject,!!(S.live||S.result||S.now.rest))))];
 return ['小复习',esc(c.Subject)+'　·　第 '+(reviewAt+1)+' / '+practiced.length+' 张',panel(esc(c.Topic||'先自己作答'),stack(!practiceFlip&&c.Subject==='近代史'&&c.A?renderQuestion(c):`<div class="question">${esc(c.Q)}</div>`,practiceFlip?banner(`<div class="answer">${responseLabel(c)}${esc(c.A)}</div>`):'',!c.A?sub('这是纸笔动作，做完即可继续。'):!practiceFlip?primary('看答案','practiceFlip','eye'):practiceRated?row(tag('评分已保存'),link('撤销','practiceUndo')):rateButtons('practiceRate'),row(btn('结束本次复习','cards'),primary(practiceRated||!c.A?'下一张':'跳过','practiceNext','arrowr'))))]
}
function editCard(c){
 dialog(c?'核对与纠错':'添加闪卡',field('课程',c?esc(c.Subject):select('which',subjects,filter||S.prefs.Subject))+row(field('章节',inp('chapterEdit',c?.Topic||'','知识点',80)),field('错误类型',inp('kindEdit',c?.Kind||'','概念、方向、顺序等',40)))+field('题面',area('qEdit',c?.Q||'','必填',500))+field('答案',area('aEdit',c?.A||'','不填则作为纸笔动作')),btn('取消','close')+primary('保存并核对','saveCard','check',c?.Id||''),'edit')
}
function previewCards(m){
 previewSubject=m.subject;
 let update=m.cards.filter(c=>findCard(c.Id)).length;
 dialog('导入预览 · '+m.subject,banner('新增 '+(m.cards.length-update)+' 张，更新 '+update+' 张，跳过 '+m.skipped+' 张。')+sub(m.src==='学习记忆'?'核对题面和答案后，可直接用于等待复习，也可以先放入待核对区。':'相同题面会更新已导入的答案，保留原评分记录。')+`<div class="preview">${m.cards.map(c=>line(esc(c.Q),esc(c.A||'无答案动作卡'))).join('')||'没有可新增的内容。'}</div>`,btn('取消','close')+(m.src==='学习记忆'?btn('先存为待核对','accept','','','',!m.cards.length)+primary('确认并用于等待','acceptReady','check','',!m.cards.length):primary('确认导入','accept','check','',!m.cards.length)),'import')
}
function recordPage(){
 let all=records(day||today()).reverse(),t=all.reduce((a,r)=>a+used(r),0);
 return ['学习记录','累计时间不含暂停与休息。等待中的闪卡不重复加时。',row(btn('前一天','prevDay','sm','chevl'),`<input class="input" id="date" type="date" value="${day||today()}">`,btn('后一天','nextDay','sm','chevr'),link('今天','todayDate'))+panel('当日概览',row(num(fmt(t))+' 有效用时',tag(waitStats(all),'wait')))+panel('逐模块',all.length?table('开始|科目与模块|作答|等待|受影响 / 等待|结果|明细',all.map(r=>[r.Start.slice(11,16),esc(r.Subject)+sub(clip(r.Topic,20)),num(fmt(total(r.Turns,'Think'))),num(fmt(total(r.Turns,'Wait'))),r.Topic==='2.0 历史记录'?'—':affected(r)+' / '+sent(r).length,r.Short?'热身':r.Passed?tag('通关'):r.Id===D.Running?'进行中':'未通关',link('查看','detail',r.Id)])):sub('这一天没有学习记录。')),primary('复盘报告','report','chart')]
}
function detailPage(){
 let r=D.Sessions.find(r=>r.Id===selectedSession);if(!r)return recordPage();
 let rows=r.Turns.map((t,j)=>[t.Submitted?'第 '+(j+1)+' 轮':r.Id===D.Running?'作答中':'收尾',num(fmt(t.Think)),t.Submitted?num(fmt(t.Wait)):'—',num(fmt(t.Think+t.Wait)),t.Auto&&t.ReplyAt!=null?fmt(t.ReplyAt):'无真实信号',t.Acknowledged&&t.ReplyAt!=null?fmt(t.Wait-t.ReplyAt):'—',t.Blocks+' 次',link('事件','turn',String(j))]);
 rows.push(['合计',fmt(total(r.Turns,'Think')),fmt(total(r.Turns,'Wait')),fmt(used(r)),'—','—',r.Blocks+' 次','']);
 return [clip(r.Topic||r.Subject),esc(r.Subject+'　·　'+r.Start+'　·　'+waitStats([r])),panel('回合明细',table('回合|作答|等至回看|合计|AI 响应|信号后回看|守护命中|查看',rows))+sub('只有自动发送和结束信号均可核对才计算 AI 响应。切回窗口不表示已经读完。'),link('返回记录','records')]
}
function turnPage(){
 let r=D.Sessions.find(r=>r.Id===selectedSession),t=r?.Turns?.[turn];if(!t)return detailPage();
 let events=(r.Events||[]).filter(e=>e.Turn===turn+1);
 return ['第 '+(turn+1)+' 轮',esc(r.Subject+'　·　'+r.Topic),split(panel('事件时间线',events.map(e=>line(esc(e.Text),e.At,e.Mistake?tag('误拦','pause'):'' )).join('')||sub('旧记录没有事件时间戳。')),panel('本轮用时',line('作答','',fmt(t.Think))+line('等待至回看','',fmt(t.Wait))+line('AI 响应用时','',t.Auto&&t.ReplyAt!=null?fmt(t.ReplyAt):'无真实信号')+line('回看延迟','',t.Acknowledged&&t.ReplyAt!=null?fmt(t.Wait-t.ReplyAt):'—')+sub('按有效秒数统计。暂停期间的实际时刻可在左侧核对。'))),link('返回模块','detail',r.Id)]
}
function reportPage(){
 let d=day||today(),list=records(d),complete=list.filter(r=>r.Passed&&!r.Short),rows=list.flatMap(r=>r.Turns.map((t,i)=>({r,t,i}))).filter(a=>a.t.WaitingBlocks>0),mist=D.Cards.map(c=>({c,n:c.History.filter(h=>h.At.startsWith(d)&&h.Label==='忘了').length})).filter(x=>x.n).sort((a,b)=>b.n-a.n),next=list.slice().reverse().find(r=>r.Step)?.Step||'从当天未完成的内容中选一道题，先在纸上写第一步。';
 summary='# '+d+' 学习复盘\n\n## 完成内容\n'+(complete.map(r=>'- '+r.Subject+' · '+r.Topic+'（'+fmt(used(r))+'）').join('\n')||'暂无通关模块')+'\n\n## 等待和回看\n'+waitStats(list)+'。'+'\n'+rows.map(a=>'- '+a.r.Subject+' '+a.r.Start+' 第 '+(a.i+1)+' 轮，等待 '+a.t.Wait+' 秒').join('\n')+'\n\n## 今日遗忘记录\n'+(mist.map(x=>'- '+x.c.Subject+' · '+x.c.Q+'（'+x.n+' 次）').join('\n')||'暂无自评遗忘记录')+'\n\n## 下次建议\n'+next+'\n';
 return ['复盘报告',d+'　·　独立 Markdown 日报',split(panel('内容预览','<div class="markdown">'+esc(summary)+'</div>'),stack(panel('追溯到回合',rows.map(x=>line(esc(x.r.Subject)+' · 第 '+(x.i+1)+' 轮',x.r.Start,link('事件','trace',x.r.Id+':'+x.i))).join('')||sub('没有可追溯的等待命中。')),banner('这份报告可以作为总控对话的只读参考。导出时请选择独立的新文件。'),sub('只统计已有记录。单次拦截不足以判断哪个时间段最容易走神。'))),row(link('返回记录','records'),primary('导出日报','exportReport','download'))]
}

function settingsPage(){
 const p=S.prefs,k=settingsTab;let body='',save=primary('保存偏好','savePrefs','check');
 if(k==='连接与记忆'){

 const linked=S.launchLink==='on',stopped=S.launchLink==='stopped',unavailable=S.launchLink==='unavailable';
 const linkInfo=unavailable?'无法读取 Windows 启动设置。':stopped?'联动助手未运行。可重新启动，并检查 Windows 的启动应用设置。':'打开 Antigravity 时一起启动。关闭最后一个窗口后，自动保存学习进度并退出。';
 const linkActions=row(stopped?btn('重新启动','launchOn','sm','refresh'):'',btn(linked||stopped?'关闭联动':'开启联动',linked||stopped?'launchOff':'launchOn',linked||stopped?'':'btn-primary','', '',unavailable));
 const linkPanel=`<section class="panel launch-link">${line('随 Antigravity 启动和退出',linkInfo,linkActions,tag(unavailable?'不可用':stopped?'未运行':linked?'已开启':'已关闭',linked?'answer':'pause',linked?'check':''))}</section>`;
 body=hubPanel()+(S.listening?banner('正在绑定 '+esc(S.listening)+'。'+(S.bindCandidate?'收到了会话 '+esc(S.bindCandidate.slice(0,8))+' 的发送信号。'+btn('确认是该课程','bindConfirm','sm','check',S.listening):'请在两分钟内到目标教学对话中正常发送一次消息。')+link('取消','bindCancel'),'tip','link'):'')+panel('项目记忆与教学会话',memoryRows(),link('格式示例','format'))+linkPanel+panel('可选 · 精确完成信号',stack(sub('日常跟随无需插件。需要精确的完成信号时，可在受信任的项目安装插件，再从「会话设置」选择「使用插件绑定」。'),row(btn('安装到项目…','install','','plug'),btn('移除插件…','remove'),sub(S.source?'最近信号 '+esc(S.source):'尚未收到插件信号'))));
 save=''
 }else if(k==='保护强度'){
 body=panel('保护强度',stack(...['温和','严格','冲刺'].map((z,j)=>`<label class="option"><input type="radio" name="guard" value="${z}" ${z===p.Strength?'checked':''}><div><b>${z}${j===1?'　·　期末推荐':''}</b>${sub(['仅提示，暂停仍提醒。网页规则保持放行。','命中时尝试最小化并切回教学窗口，暂停仍守护。','在严格模式基础上增加可选白名单，普通放弃需等 20 秒。'][j])}</div></label>`),field('冲刺白名单　·　留空时仅按黑名单处理',inp('allowed',p.Allowed,'进程名，例如 msedge, Code, SumatraPDF',1500)),banner('开启白名单会最小化名单外的普通应用。系统窗口、学习助手和 Antigravity 保留。紧急退出始终可用。','warn','alert')))
 }else if(k==='拦截规则'){
 body=split(panel('桌面窗口',stack(field('标题关键词，逗号分隔',area('keys',p.Keywords,'例如 抖音, Douyin',2000)),field('进程名，可省略 .exe',area('apps',p.Apps,'例如 douyin, cs2',3500)),sub('「视频」可能误伤教学课件。误拦后可临时放行当前窗口的当前标题。'))),stack(panel('浏览器增强',stack(check('web','启用本机扩展连接',p.Web),tag(S.web,S.web==='规则已生效'?'answer':'pause'),sub('在 Edge 或 Chrome 扩展管理中启用开发者模式，加载程序旁的 WebGuard 文件夹。按抖音和 Bilibili 关键词阻止对应站点的新页面。'))),panel('当前例外',S.exception?line(esc(S.exception),'至 '+S.expiry+' 或本模块结束',link('撤销','revoke')):sub('暂无临时放行。'))))
 }else if(k==='使用偏好'){
 body=split(panel('声音与提醒',stack(check('sound','播放提示音',p.Sound),btn('试听提示音','bell','','volume'),check('reduced','减少动态效果',p.Reduced),check('mixed','每三轮允许穿插其他科目的错题和到期卡',p.Mixed),field('标记状态　·　Ctrl + Alt +',select('hot',['空格','F8','F9','关闭'],p.Hot)),field('多少分钟无操作后询问，0 表示关闭',inp('idle',p.Idle,'14',3)),field('默认休息时长（分钟）',select('break',[10,12,15],p.Break)))),panel('显示与位置',stack(field('外观',select('theme',['系统','浅色','深色'],p.Theme)),check('mini','作答时使用极简胶囊',p.Mini),field('显示器',select('screen',['主屏',...screens],p.Screen||'主屏')),field('停靠位置',select('anchor',['右上','左上','右下','左下'],p.Anchor)),btn('重置拖动位置','resetPos','','refresh'),sub('拖动胶囊的左侧手柄移动。贴近底边时会向上展开。'))))
 }else{
 body=panel('数据仅保存在本机',stack(sub('存储位置　'+esc(folder)),banner('连接后只读所选记忆，并在本机匹配项目、会话标题、编号和状态。不会扫描聊天正文、上传笔记或读取手机内容。'),btn('导出全部本地记录与设置','exportData','','download'),sub('以下操作仅处理 3.0 数据。原始 Markdown、2.0 记录和已经导出的文件不受影响。'),...['记录','闪卡','连接'].map((z,i)=>line('清空'+z,['全部模块和回合明细','删除导入卡、自建卡及评分记录，恢复 60 张内置题','取消全部文件与会话绑定，清除已提取的计划缓存'][i],btn('清空…','clearAsk','btn-danger-text','trash',z,!!(S.armed||S.live||S.now.rest))))));save=''
 }
 return ['设置','偏好设置只影响本机。',`<div class="tabs">${['连接与记忆','保护强度','拦截规则','使用偏好','隐私与数据'].map(z=>`<button class="${z===k?'on':''}" data-act="tab" data-id="${z}">${z}</button>`).join('')}</div>`+body,save]
}
function changeMain(el){
 if(el.id==='phone'){let b=$('[data-act=begin]');if(b)b.disabled=!el.checked;$('#phoneWhy').textContent=el.checked?'本次确认只用于当前模块。':'放远手机并勾选后才能开始。'}
 if(el.id==='date'&&el.value){day=el.value;draw()}
 if(el.id==='planSubject')showPlan(el.value);
 let keys=['filter','chapter','kind','source','due'];if(keys.includes(el.id)){
 if(el.id==='filter'){filter=el.selectedIndex?el.value:'';filterChapter=filterSource=filterKind=''}else{let v=el.selectedIndex?el.value:'';if(el.id==='chapter')filterChapter=v;if(el.id==='kind')filterKind=v;if(el.id==='source')filterSource=v;if(el.id==='due')filterDue=v}
 cardPage=0;draw()}
}
function showPlan(z){
 let x=planFor(z);
 dialog('今日安排',row(field('课程',select('planSubject',subjects,z)),field('分钟',select('planLength',[50,60,75,90],x.Minutes||60))), '', 'plan');
 let box=modal.querySelector('.actionbar');
 box.insertAdjacentHTML('beforebegin',field('模块名称',inp('planTopic',x.Topic,'例如，模块 6 · 刚体平面运动'))+field('上次卡点',inp('weak',x.Weak,'选填',240))+field('下一步',inp('planStep',x.Step,'选填',320))+(x.conflict?banner('分科记忆　'+clip(x.conflict.Topic)+'　'+link('用这条','usePlan',z),'warn','alert'):'')+sub('手动安排仅限今天，同一科保留一条手动安排。不会改写学习记忆。'));
 box.innerHTML=(D.Custom[z]?link('取消手动安排','clearPlan',z):'')+btn('取消','close')+primary('保存','savePlan','check',z)
}
function mainAction(a,id,el){
 let c=findCard(id),z=id||subject;
 if(['pause','resume','toggle','exam','back','revoke','resetPos','bell','refresh','bindCancel'].includes(a)){send(a);return}
 if(['abort','endGuard','early','pass','emergency'].includes(a)){
 let info={abort:['放弃本次模块？','不计通关，不解锁休息。保留回合，继续守护。冲刺模式首次确认后需等待 20 秒。'],endGuard:['结束今日守护？','关闭桌面和浏览器拦截，未使用的休息机会随之结束。'],early:['提前恢复守护？','未用完的休息时间不会累计。'],pass:['确认本模块通关？','结束当前模块并解锁自由休息。尚未回看的提问也会随之结束。'],emergency:['立即退出守护？','本次模块将停止，保留记录，不计通关。立即解除全部拦截，不受冷静期限制。']}[a];
 if(a==='pass'&&S.active?.Short){send('pass',{flag:true});return}confirmAction(...info,'confirmed',a);return}
 if(a==='confirmed'){closeDialog();send(id==='early'?'rearm':id,{flag:true});return}
 if(a==='startPlan'){
    let p=planList()[+id];if(!p)return;
    prepare(p.Subject);lastPlan=p;topic=p.Topic;duration=p.Minutes;page='start';draw(true);return}
 if(a==='choose'){let tiny=duration===5;prepare(id);if(tiny)duration=5;draw();return}
 if(a==='duration'||a==='mode'){topic=val('topic');lastPlan={...lastPlan,Step:val('nextStep')};if(a==='mode')mode=id;else duration=parseInt(id);let phone=checked('phone');draw();if(phone){$('#phone').checked=true;changeMain($('#phone'))}return}
 if(a==='useOwn'){lastPlan=lastPlan.conflict;topic=lastPlan.Topic;draw();return}
 if(a==='begin'){if(!checked('phone'))return;el.disabled=true;send('start',{subject,n:duration,text:val('topic'),value:val('nextStep'),flag:true,id:mode});return}
 if(a==='restDuration'){el.parentNode.querySelectorAll('button').forEach(e=>e.classList.toggle('on',e===el));return}
 if(a==='rest'){send('rest',{n:parseInt($('.seg .on')?.textContent)||10});return}
 if(a==='setStep'){dialog('接下来做什么？',area('step',S.active.Step,'写一个可以直接动手的动作',320),primary('保存','saveStep'));return}
 if(a==='saveStep'){send('step',{text:val('step')});closeDialog();return}
 if(a==='evidence'){dialog('核对学习成果',field('闭卷结果',select('verdict',['未验收','通过','未通过'],S.active.Exam))+check('archived','我已确认本模块学习记录已归档',S.active.Archived)+sub('仅由你确认结果，不会替 Antigravity 修改学习文件。'),primary('确认记录','recordEvidence'));return}
 if(a==='recordEvidence'){send('evidence',{n:$('#verdict').selectedIndex,flag:checked('archived')});closeDialog();return}
 if(a==='plan'){showPlan(z);return}
 if(a==='usePlan'){let p=planFor(z).conflict;if(p){$('#planTopic').value=p.Topic;$('#planStep').value=p.Step||''}return}
 if(a==='savePlan'||a==='clearPlan'){if(a==='savePlan'&&!val('planTopic')){toast('请填写模块名称。');return}send('plan',{subject:z,plan:a==='clearPlan'?null:{Subject:z,Minutes:+val('planLength'),Topic:val('planTopic'),Step:val('planStep'),Weak:val('weak')}});closeDialog();return}
 if(a==='warm'){dialog('先做一点',stack(btn('只做一道近代史选择题','warmOne','','scroll'),btn('复习 3 张卡','warmThree','','cards'),btn('先学 5 分钟','warmFive','','clock','',!!(S.live||S.result||S.now.rest))),sub('短任务不计正式模块通关。'));return}
 if(a==='warmFive'){move('start');duration=5;draw();return}
 if(a==='warmOne'||a==='warmThree'||a==='practiceStart'){
    if(S.exam){toast('闭卷中，已隐藏练习卡。');return}
    practiced=a==='warmOne'?D.Cards.filter(c=>!c.Disabled&&!c.Pending&&c.Subject==='近代史'&&/A[.、．]/.test(c.Q)).sort(()=>Math.random()-.5).slice(0,1).map(c=>c.Id):a==='warmThree'?D.Cards.filter(c=>!c.Disabled&&!c.Pending).sort((a,b)=>b.Errors-a.Errors||(+!!due(b))-(+!!due(a))).slice(0,3).map(c=>c.Id):[...review];
    if(!practiced.length){toast('暂无可用题目。');return}reviewAt=0;practiceChoice=-1;practiceFlip=practiceRated=false;move('practice');return}
 if(a==='choice'||a==='practiceFlip'){if(a==='choice')practiceChoice=+id;practiceFlip=true;draw();return}
 if(a==='practiceRate'||a==='practiceUndo'){practiceRated=a==='practiceRate';send(practiceRated?'rate':'undo',{id:practiced[reviewAt],n:+id});return}
 if(a==='practiceNext'){reviewAt++;practiceChoice=-1;practiceFlip=practiceRated=false;draw();return}
 if(a==='next'||a==='prev'){cardPage+=a==='next'?1:-1;draw();return}
 if(a==='search'){searchText=val('search');cardPage=0;draw();return}
 if(['resetCards','subjectCards','dueCards'].includes(a)){filterChapter=filterSource=filterKind=filterDue=filter=searchText='';cardPage=0;if(a==='subjectCards')filter=z;if(a==='dueCards')filterDue='已到期';move('cards');return}
 if(a==='new'||a==='editCard'){editCard(c);return}
 if(a==='saveCard'){if(!val('qEdit')){toast('请输入题面。');return}send('edit',{id,subject:c?.Subject||val('which'),text:val('qEdit'),value:val('aEdit'),extra:val('chapterEdit'),plan:{Weak:val('kindEdit')||'待归类'}});closeDialog();return}
 if(['star','disable','undo'].includes(a)){send(a,{id});return}
 if(a==='importAsk'||a==='restoreAsk'){let im=a==='importAsk';dialog(im?'导入 JSON 或 Markdown':'恢复内置题库',field('选择课程',select('importSubject',subjects,filter||S.prefs.Subject))+sub(im?'下一步可预览新增、更新和跳过数量。':'恢复这门课 10 张内置题的原始内容并启用。保留评分和个人卡片。'),btn('取消','close')+primary(im?'选择文件':'确认恢复',im?'importFile':'restore'));return}
 if(a==='restore'){send('restore',{subject:val('importSubject')});closeDialog();return}
 if(a==='leads'||a==='importFile'){let course=id||val('importSubject');closeDialog();send('import',{subject:course,flag:a==='leads'});return}
 if(a==='accept'||a==='acceptReady'){filter=previewSubject;filterChapter=filterSource=filterKind=filterDue=searchText='';cardPage=0;closeDialog();send("accept",{flag:a==="acceptReady"});return}
 if(a==='prevDay'||a==='nextDay'||a==='todayDate'){let dt=new Date((day||today())+'T00:00Z');dt.setUTCDate(dt.getUTCDate()+(a==='prevDay'?-1:1));day=a==='todayDate'?today():dt.toISOString().slice(0,10);draw();return}
 if(a==='trace'){let [r,n]=id.split(':');selectedSession=r;move('turn',n);return}
 if(a==='exportReport'||a==='exportData'){send('export',{flag:a==='exportData',text:summary});return}
 if(a==='tab'){settingsTab=id;draw(true);return}
 if(a==='connectHub'||a==='browseHub'){send('connectHub',{flag:a==='browseHub'});return}
 if(a==='opening'){send('opening',{subject:z});return}
 if(a==='selectChat'){selectChat(z);return}
 if(a==='follow'){let [course,choice]=id.split('|');closeDialog();send('follow',{subject:course,id:choice});return}
 if(a==='memory'||a==='bind'||a==='bindConfirm'){if(a==='bind')closeDialog();send(a==='bind'?'bindListen':a,{subject:z});return}
 if(a==='launchOn'||a==='launchOff'){el.disabled=true;send('launchLink',{flag:a==='launchOn'});return}
 if(a==='install'||a==='remove'){send('plugin',{flag:a==='install'});return}
 if(a==='unbind'||a==='forget'){confirmAction(a==='forget'?'移除此文件来源？':'解除教学会话绑定？','停止同步，保留导入的卡片和学习记录，不改动原文件。','disconnect',a+'|'+z);return}
 if(a==='disconnect'){let [cmd,course]=id.split('|');send(cmd,{subject:course});closeDialog();return}
 if(a==='format'){dialog('可识别的 Markdown 示例',`<div class="markdown"># 今日计划\n- 理论力学 | 刚体平面运动 | 60 分钟\n- 数据结构 | 二叉树遍历 | 50 分钟\n\n# 分科记忆\n当前模块：刚体平面运动\n下一步：画出 A、B 两点的速度方向\n卡点：速度方向与垂线混淆\n进度：第 6 章\n考试日期：2026-12-25\n- 逆时针取正，顺时针力矩取什么符号？ :: 负号</div>`+sub('以上仅为格式示例。当前只提取明确标注的字段，未识别的内容可以手动安排。'));return}
 if(a==='savePrefs'){
 let p={...S.prefs};if($('#theme'))Object.assign(p,{Theme:val('theme'),Mixed:checked('mixed'),Reduced:checked('reduced'),Sound:checked('sound'),Mini:checked('mini'),Hot:val('hot'),Screen:val('screen')==='主屏'?'':val('screen'),Anchor:val('anchor'),Break:+val('break'),Idle:Math.min(120,Math.max(0,parseInt(val('idle'))||0))});
 if($('#apps'))Object.assign(p,{Web:checked('web'),Keywords:val('keys'),Apps:val('apps')});
 if($('#allowed'))Object.assign(p,{Allowed:val('allowed'),Strength:$('input[name=guard]:checked').value});
 send('settings',{prefs:p});return}
 if(a==='clearAsk'){confirmAction('确定清空'+id+'？','此操作无法撤销。只处理 3.0 本机所选数据，保留原文件及外部导出。','clear',id,'确认清空');return}
 if(a==='clear'){send('clear',{flag:true,text:id});closeDialog();return}
}

