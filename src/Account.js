(() => {
  // Return anonymous status/counts only. No cookie, storage, account, identity or contact data.
  const out={login:0,people:-1,total:-1,selected:-1,tiers:[]};
  if(!document.body)return out;
  const vis=e=>e.getClientRects().length && e.getBoundingClientRect().height>0 &&
    !e.closest('[hidden],[inert],[aria-hidden=true]') && getComputedStyle(e).visibility==='visible' &&
    e.checkVisibility?.({checkOpacity:true,checkVisibilityCSS:true})!==false;
  const all=q=>Array.from(document.querySelectorAll(q)).filter(vis);
  const text=e=>(e.innerText||'').replace(/\s+/g,'');
  const copy=(document.body.innerText||'').slice(0,30000);
  const loginPrompt=/请先登[录陆]|扫码登录|登录后查看|请登录后|账号密码登录|登录后使用|登录已过期|登录失效/.test(copy)
    || all('input[type=password]').length>0 ||
    (all('input[type=tel],input[placeholder*=手机]').length>0 && /获取验证码|发送验证码|短信登录/.test(copy)) ||
    all('a,button,span,li,[role=button],.nav-login,.login-btn,.btn-login,[class*="login-entry"]').some(e=>e.childElementCount<3&&/^(立即|请)?登[录陆](\/注册)?$/.test(text(e)));
  const hasProfile=/退出登[录陆]|注销登录|切换账号|已登录账号|账号安全设置/.test(copy) ||
    all('header a[href*="space.bilibili.com/"],.nav-header a[href*="space.bilibili.com/"],[class*="user-avatar"] a[href*="/user/"],.user-info a[href*="/profile/"]').length>0;
  out.login=loginPrompt?-1:hasProfile?1:0;
  if(!loginPrompt) {
    const match=pattern=>{const m=copy.match(pattern);return m ? Number(m[1]):-1;};
    out.selected=match(/(?:购票人|观演人|参观人|观众|购票者|购买人|实名人员|入场人)[：:\s（(]*(?:本次)?已(?:选择|选中|选|绑定|预填|添加)\s*(\d{1,2})\s*(?:人|位|\/|名)/);
    if(out.selected<0)out.selected=match(/已(?:选择|选中|选|绑定|预填)\s*(\d{1,2})\s*(?:人|位|名)?\s*(?:购票人|观演人|参观人|观众|购买人|入场人)/);
    out.total=match(/(?:常用)?(?:购票人|观演人|参观人|购买人|入场人)(?:信息|列表|管理)?[\s:：（(]*(?:共|已有|已添加)?\s*(\d{1,2})\s*(?:人|位|名|[）)])/);
    if(/(?:暂无|尚无|还没有|尚未添加|未添加|没有可用的|未设置)(?:常用)?(?:购票人|参观人|观演人|购买人|入场人)/.test(copy))out.total=0;
    const rows=all('.buyer-item,.buyer-list-item,.buyer-info-item,.buyer-list > li,.buyer-list .list-item,.purchaser-item,.attendee-item,.audience-item,.viewer-item,.visitor-item,.realname-item,.person-list > .person-item,[data-buyer-id],[data-attendee-id],[class*="buyerItem"],[class*="attendeeItem"]')
      .filter(e=>!e.matches('[class*="add-" i],[aria-disabled=true],.disabled') && !/^(添加|新增|管理|新建|请选择)|信息不完整|未实名|已失效|不可选/.test(text(e)));
    const unique=rows.filter(e=>!rows.some(f=>f!==e&&f.contains(e)));
    if(unique.length && unique.length<=99) {
      if(out.total<0)out.total=unique.length;
      const checked=unique.filter(e=>e.matches('.selected,.active,.checked,[aria-checked=true],[aria-selected=true]') ||
        e.querySelector('input:checked,[aria-checked=true],[aria-selected=true],.checked,.is-checked,.is-selected'));
      if(checked.length||unique.some(e=>e.matches('[aria-checked],[aria-selected]')||
        e.querySelector('input[type=checkbox],input[type=radio],[aria-checked]')))out.selected=checked.length;
    }
    if(out.total===0 || out.selected>out.total&&out.total>=0)out.people=0;
    else out.people=out.selected>=0?out.selected:out.total;
    if(out.people>0 && (unique.length>0||out.selected>=0))out.login=1;
    if(out.login!==1&&out.people>0)out.people=-1;
  }
  const title=[document.title,...all('h1,h2,.product-info-name,.product-name,.event-title,.project-title,.detail-title').map(text)].join(' ');
  if(/(?:COMICUP|CP)[·\s\-]*33(?!\d)|2026\s*上海动漫文化博览会/i.test(title)) {
    const items=all('.sku-item,.price-item,.ticket-type-item,.price-option,.ticket-option,.product-price .selectable-option,.ticket-item,.selectable-option');
    out.tiers=[...new Set(items.map(e=>text(e).replace(/(已售罄|售罄|暂未开售|未开售|即将开售|缺货|无票|售完)/g,''))
      .filter(v=>v.length>0 && v.length<=24 && !/(?:电话|证件|订单|购票人|\d{7,}|12[.\/月\-](?:26|27))/.test(v)&&/(票|VIP|元|￥|¥)/i.test(v)))].slice(0,16);
  }
  return out;
})()
