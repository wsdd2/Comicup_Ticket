(opt => {
  // Only return a small state code to the desktop. Never read values from input elements.
  const slim = value => (value || '').replace(/\s+/g, '').trim();
  const text = e => slim(e.innerText);
  const raw = document.body?.innerText || '';
  const has = expr => expr.test(raw);
  const qs = selector => Array.from(document.querySelectorAll(selector));
  const visible = el => {
    if (!el || !el.getClientRects().length || el.closest('[hidden],[inert],[aria-hidden="true"]')) return false;
    const r = el.getBoundingClientRect(), css = getComputedStyle(el);
    return r.width > 1 && r.height > 1 && css.display !== 'none' && css.visibility === 'visible' &&
      css.opacity !== '0' && el.checkVisibility?.({checkOpacity:true,checkVisibilityCSS:true}) !== false;
  };
  const available = e => visible(e) && !e.closest('form,header,footer,nav,[disabled],[aria-disabled="true"],[class*="disabled" i],[class*="sold-out" i],[class*="soldout" i],[class*="unavailable" i]') &&
      !e.matches('button[type="submit"],[form],input') && getComputedStyle(e).pointerEvents !== 'none' &&
      getComputedStyle(e).cursor !== 'not-allowed' && !/无票|售罄|已售|缺货|不可选|已抢光|已售空|未开售|即将开售/.test(text(e));
  const note = e => {
    e.style.setProperty('outline','3px solid #00ad8b','important');
    e.style.setProperty('outline-offset','4px','important');
    e.scrollIntoView({block:'center',inline:'nearest',behavior:'instant'});
  };
  const safe = e => {
    if (!available(e)) return false;
    const a = e.closest('a[href]');
    if (a && !['','#','javascript:void(0)','javascript:;'].includes(a.getAttribute('href'))) {
      try {
        const u = new URL(a.href);
        if (u.protocol !== 'https:' || u.hostname!==location.hostname ||
          /order|checkout|submit|confirm|payment|create|pay\.|cashier/i.test(u.href)) return false;
      } catch { return false; }
    }
    const r=e.getBoundingClientRect();
    const hit=document.elementFromPoint(r.left+r.width/2,r.top+r.height/2);
    return hit && (hit===e || e.contains(hit));
  };
  if (!document.body || document.readyState==='loading') return 'loading';
  if (has(/通道拥挤|请求过于频繁|操作太频繁|访问过于频繁|网络拥堵|访问受限|请求被拒绝|访问异常|安全检查|系统繁忙/)) return 'busy';
  if (has(/正在排队|排队中|前面还有.{0,9}人|等待验证|请完成验证|请先登录|请先登陆|请进行验证|请先答题|正在验证/) ||
      qs('input[type=password],iframe[src*="captcha"],[class*="geetest_panel"],[class*="captcha-dialog"]').some(visible)) return 'gate';
  if (has(/提交订单|确认订单|去支付|立即支付|订单确认|确认支付|选择购票人|实名信息确认|待付款|待支付|收银台|付款成功|支付成功/)) return 'manual';
  if (has(/仅(?:支持|限|可在).{0,14}(?:APP|客户端).{0,10}(?:预约|购买|购票)|请(?:使用|前往|在).{0,13}(?:APP|客户端).{0,8}(?:购票|购买)/i)) return 'app';
  if (opt.test ? location.href!=='about:blank' : location.href!==opt.href) return 'changed';
  const title = [document.title,...qs('h1,h2,.product-info-name,.product-name,.event-title,.event-name,.project-title,.detail-title').filter(visible).map(text)].join(' ');
  const confirmed=opt.cpp || /(?:COMICUP|CP)[·\s\-]*33(?!\d)|2026\s*上海动漫文化博览会/i.test(title);
  if(!confirmed) return 'unknown';
  if (qs('[role="dialog"],.modal,.popup,.dialog,.mask').some(visible)) return 'manual';
  const buttons=qs('button,a,[role="button"],.product-buy,.buy-btn,.buy-button,.ticket-btn,.btn-buy,.btn,div,span')
    .filter(e=>e.childElementCount<6 && (e.textContent||'').length<64 &&
     /^(立即购票|去购票|我要购票|选票|立即选票|在线购票|选座购票|购票|立即购买)$/.test(slim(e.textContent)) && visible(e))
    .map(e=>e.closest('button,a,[role="button"],.product-buy,.buy-btn,.buy-button,.ticket-btn,.btn-buy,.btn')||e);
  const entries = [...new Set(buttons)].filter(e=>/^(立即购票|去购票|我要购票|选票|立即选票|在线购票|选座购票|购票|立即购买)$/.test(text(e)) && available(e));
  if(!entries.length && has(/即将开售|开售倒计时|未开售|开售提醒|暂未开票|暂未开售|距开售/))return 'presale';
  if(!entries.length && has(/暂时售罄|已售罄|暂时无票|暂时缺票|暂时缺货|已抢光|已售完|缺票登记|售罄提醒|全部售罄|暂无余票|已售空/) &&
    !qs('.screen-item,.session-item,.date-item,.sku-item,.price-item,.ticket-item,.selectable-option').some(available))return 'sold';
  if(profile.login<0 || opt.people<1 || profile.people===0 || (profile.people>0&&profile.people!==opt.people) || opt.qty!==opt.people) {
    if(entries.length===1 && opt.act)note(entries[0]);
    return entries.length ? 'precheck' : 'watch';
  }
  if(entries.length>1)return 'ambiguous';
  const options = qs('.selectable-option,.sku-item,.ticket-item,.screen-item,.price-item,.session-item,[role="radio"],.ticket-option,.ticket-type-item,.date-item,.select-item,.price-option,.screen-option')
    .filter(e=>visible(e) && text(e).length<90 && !/购买|订单|提交|支付|预订|预约|购票/.test(text(e)) && !e.closest('a,form'));
  const isDate = e => /(?:^|\D|2026)12[.\/月\-](?:26|27)(?!\d)/.test(text(e));
  const selected=e=>e.matches('[aria-checked="true"],[aria-selected="true"],[aria-pressed="true"]') ||
    /(^|[\s_-])(selected|active|checked|chosen)($|\s)/i.test(e.className);
  const pick = (el, field) => {
    if (selected(el))return '';
    if (opt[field] || !opt.act)return 'review';
    note(el);
    if (!safe(el))return 'review';
    el.click();
    return field;
  };
  const unavailable = list => list.some(e=>/即将开售|未开售/.test(text(e)))?'presale':'sold';
  const dates=options.filter(isDate);
  if(opt.day) {
    // Explicit dates must match one visible session. Never fall back to a different day.
    const found=dates.filter(e=>new RegExp('12[./月-]'+opt.day+'(?!\\d)').test(text(e)));
    if(found.length!==1 || /12[./月-]26.*12[./月-]27|双日|通票/.test(text(found[0])))return 'review';
    if(!available(found[0])&&!selected(found[0]))return unavailable(found);
    if(!available(found[0]))return 'review';
    const result=pick(found[0],'pickedDay');if(result)return result;
  }
  const tiers=options.filter(e=>!isDate(e) &&
    (e.matches('.sku-item,.ticket-item,.price-item,.ticket-option,.ticket-type-item,.price-option') ||
      /(?:票|VIP|元|￥|¥)/i.test(text(e))) &&
    !/(?:付款|预付|实名|协议|保险|配送|取票|发票|收货|退票|运费|票夹)/.test(text(e)));
  const norm=s=>slim(s).normalize('NFKC').toLowerCase();
  const strip=s=>norm(s).replace(/售罄|未开售|已售完|暂时缺票|已抢光|即将开售|无票|已售空|缺货/g,'');
  const plain=s=>strip(s).replace(/(?:[¥￥]\d+(?:\.\d+)?元?|\d+(?:\.\d+)?元)/g,'').replace(/[()（）·\-—:：]+$/g,'').replace(/票$/,'');
  const allowed=opt.tiers||[];
  if(tiers.length){
    let candidate;
    const live=tiers.filter(available);
    if(allowed.length){
      const allMatches=[];
      for(const label of allowed){
        const key=norm(label);
        const named=tiers.filter(e=>strip(text(e))===key || (!/[¥￥元]/.test(key)&&plain(key)&&plain(text(e))===plain(key)));
        const matches=named.filter(available);
        if(matches.length>1)return 'review';
        if(matches.length===1){candidate=matches[0];break;}
        allMatches.push(...named);
      }
      if(!candidate)return allMatches.length?unavailable(allMatches):'review';
    } else {
      if(!live.length)return unavailable(tiers);
      candidate=live.find(selected)||live[0];
    }
    const result=pick(candidate,'pickedTier');if(result)return result;
    if(tiers.some(e=>e!==candidate&&selected(e)))return 'review';
  } else if(allowed.length)return 'review';
  if (!opt.cpp && entries.length===1) {
    // Adjust only the visible ticket stepper, never a form submission. Re-read after each change.
    const areas=qs('.ticket-count,.ticket-num,.quantity,.quantity-selector,.count-selector,.ticket-quantity,.sku-count,.number-selector,.product-count,.count-picker,.count-select,.num-picker,.van-stepper,.el-input-number,.ticket-number').filter(visible);
    const groups=areas.filter(g=>!areas.some(inner=>inner!==g && g.contains(inner)));
    if(groups.length!==1) return 'quantity';
    const group=groups[0];
    const values=Array.from(group.querySelectorAll('input[type=number],input[inputmode=numeric],.num,.count,.number,.value,.quantity-value,.van-stepper__input,.count-num,.input-number,[role=spinbutton]'))
      .filter(visible).map(e=>e.getAttribute('aria-valuenow') ?? (e.matches('input')?e.value:text(e))).filter(v=>/^\d{1,2}$/.test(v));
    if(values.length!==1)return 'quantity';
    const current=Number(values[0]);
    if(current!==opt.qty) {
      if(!opt.act)return 'quantity';
      const up=opt.qty>current;
      const adjust=Array.from(group.querySelectorAll('button,[role=button],.plus,.minus,.add,.reduce,.count-plus,.count-minus,.increase,.decrease,.van-stepper__plus,.van-stepper__minus'))
        .filter(e=>available(e) && !e.closest('form,a') && (up ?
          (/^(\+|＋|增加)$/.test(text(e)) || (!text(e)&&/plus|increase|add/.test(e.className))) :
          (/^(-|−|－|减少)$/.test(text(e)) || (!text(e)&&/minus|decrease|reduce/.test(e.className)))));
      if(adjust.length!==1)return 'quantity';
      const key=opt.qty+'-'+current;
      if(group.dataset.cp33Step===key)return 'quantity';
      note(adjust[0]);
      if(!safe(adjust[0]))return 'quantity';
      group.dataset.cp33Step=key;adjust[0].click();return 'adjusted';
    }

  }
  if(entries.length>1) return 'ambiguous';
  if(entries.length===1) {
    const el=entries[0];
    if(!opt.act) return 'waiting';
    note(el);
    if (!opt.auto || !safe(el) || text(el)==='立即购买' || el.closest('form,[role="form"]')) return 'ready';
    el.click();
    return 'entered';
  }
  if (has(/暂时售罄|已售罄|暂时无票|暂时缺票|暂时缺货|已抢光|已售完|缺票登记|售罄提醒|全部售罄|暂无余票|已售空/)) return 'sold';
  if (has(/即将开售|开售倒计时|未开售|开售提醒|暂未开票|暂未开售|距开售/)) return 'presale';
  return 'watch';
})(/*OPTIONS*/)
