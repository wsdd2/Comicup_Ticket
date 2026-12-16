(opt => {
  // Only return a state and an optional session day. Never transfer order numbers or payment URLs.
  if(!document.body||document.readyState==='loading')return '';
  const raw=(document.body.innerText||'').slice(0,16000);
  const visible=e=>e.getClientRects().length && !e.closest('[hidden],[aria-hidden=true],nav,footer') &&
    e.checkVisibility?.({checkOpacity:true,checkVisibilityCSS:true})!==false;
  const all=q=>Array.from(document.querySelectorAll(q)).filter(visible);
  const slim=e=>(e.innerText||'').replace(/\s+/g,'');
  const headings=all('h1,h2,h3,.order-status,.pay-status,.status-title,[role="heading"]').map(slim).join(' ');
  if(/(?:COMICUP|CP)\s*(?!33(?:\D|$))\d{2}\b/i.test(headings) ||
     /订单列表|全部订单|我的订单|常见问题|购票须知/.test(headings) ||
     all('.order-item,.order-card').length>1)return '';
  if(/订单已取消|订单已关闭|订单已失效|订单已超时|支付超时|支付已过期|已退款/.test(raw))return 'expired';
  if(/^(?:已支付|已付款|订单已支付|支付成功|付款成功|交易成功|订单已完成)$/m.test(raw.trim()) ||
     /(?:支付成功|已付款|付款成功|交易成功|已支付|订单已完成)/.test(headings))return 'paid';
  if(/确认提交|提交订单|确认下单|请勾选|选择购票人|排队中|订单创建中|支付失败|订单创建失败|预约成功/.test(raw))return '';
  const pending=/(?:订单状态[：:\s]*)?(?:待支付|待付款|等待付款|等待支付|订单已创建|下单成功|锁票成功|订单提交成功|请尽快支付|请尽快付款)/.test(raw);
  const deadline=/(?:支付|付款|订单)(?:剩余时间|倒计时|剩余|有效时间)|剩余(?:支付|付款)时间|请在.{1,30}内(?:完成)?(?:支付|付款)|\d{1,2}:\d{2}\s*(?:后自动取消|内完成支付)/.test(raw);
  const amount=/(?:应付金额|支付金额|订单金额|待支付金额|应付总额|需支付|实付金额|订单总额)[\s:：￥¥元]*\d/.test(raw);
  const ref=/(?:订单号|订单编号|商户订单号)[\s:：]*[a-zA-Z0-9-]{4,}/.test(raw);
  const actions=all('button,a,[role=button],.pay-btn,.pay-button,.btn-pay')
      .filter(e=>/^(?:去支付|立即支付|去付款|立即付款|继续支付|前往支付|打开收银台|前往收银台)(?:[￥¥]\d+(?:\.\d+)?)?$/.test(slim(e)));
  const cashier=/收银台|扫码付款|扫码支付|请使用.{0,12}扫码支付/.test(headings+' '+raw);
  const checkout=actions.length===1 || cashier;
  if(actions.length>1 || (!opt.seen && !/(?:COMICUP|CP)\s*33(?!\d)|2026上海动漫文化博览会/i.test(raw)))return '';
  if(!(pending && (deadline||amount||ref||checkout) || checkout && (deadline||amount&&ref) || cashier&&amount))return '';
  if(/确认订单|订单确认/.test(headings)&&!pending&&!deadline)return '';
  const days=[...new Set(Array.from(raw.matchAll(/12[月./-](26|27)(?!\d)/g),m=>m[1]))];
  const day=days.length===1?days[0]:days.length>1?'unknown':'';
  if(opt.open && actions.length===1 && actions[0].tagName==='A' && !actions[0].closest('form') && !actions[0].hasAttribute('download')){
    // Ordinary same-origin read-only cashier view only. No programmatic pay-button click.
    const url=new URL(actions[0].href,location.href);
    if(url.protocol==='https:'&&url.origin===location.origin&&!url.username&&!url.password&&
       /\/cashier(?:\.html)?\/?$/i.test(url.pathname)&&url.href!==location.href &&
       !/redirect|returnurl|callback|action=|submit|confirm/i.test(url.search)) {
      location.assign(url.href);
    }
  }
  return 'pending:'+day;
})(/*PAY*/)
