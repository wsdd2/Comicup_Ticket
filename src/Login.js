(mode => {
  // Never follow untrusted links, fill a field, request an SMS, consent or submit.
  const visible=e=>e.getClientRects().length && e.getBoundingClientRect().width>3 && e.getBoundingClientRect().height>3 &&
    getComputedStyle(e).visibility==='visible' && e.checkVisibility?.({checkOpacity:true,checkVisibilityCSS:true})!==false;
  const list=selector=>Array.from(document.querySelectorAll(selector)).filter(visible);
  const content=e=>(e.innerText||'').replace(/\s+/g,'');
  const text=document.body?.innerText||'';
  const qr=/扫码登[录陆]|扫描二维码登录|扫码即可登[录陆]|打开.{0,14}扫(一扫|码)|请使用.{0,16}扫码/.test(text) ||
     list('[class*="qr" i] canvas,[class*="qrcode" i] img,img[alt*=扫码登录],[id*="qrcode" i] canvas').length>0;
  const phone=list('input[type=tel],input[placeholder*=手机],input[placeholder*=电话]').length>0 &&
      (/获取验证码|发送验证码|短信验证|短信登录/.test(text) || list('input[placeholder*=验证码]').length>0);
  const actions=list('button,a,span,div,li,[role=tab],[role=button]').filter(e=>e.childElementCount<3 &&
    !e.closest('form button:not([type=button]),[disabled],[aria-disabled=true],a[href^="http:"]') && !/获取|发送|同意|授权|注册并|提交/.test(e.innerText||''));
  const consent=/退出登录|退出登陆|切换账号/.test(text);
  const qrTabs=actions.filter(e=>/^(?:二维码登录|扫码登录|扫码登陆|切换到扫码登录|APP扫码登录)$/.test(content(e)));
  const smsTabs=actions.filter(e=>/^(?:短信登录|短信登陆|手机号登录|手机登录|验证码登录|手机验证码登录|短信验证码登录|切换到短信登录)$/.test(content(e)));
  const getLogin=actions.filter(e=>/^(?:登录|登陆|立即登录|请登录|登录\/注册|注册\/登录)$/.test(content(e)) &&
    !e.closest('form,[role=dialog],.login-form,.login-box,.login-panel,.modal,.popup') && !e.matches('[type=submit],input'));
  if(mode==='info') return {qr,phone,qrTab:!!qrTabs.length,smsTab:!!smsTabs.length,loginLink:!!getLogin.length};
  if(consent)return 'signed';
  if((mode==='qr'&&qr)||(mode==='sms'&&phone)){
    const dest=mode==='sms'?list('input[type=tel],input[placeholder*=手机],input[placeholder*=电话]')[0]:
      list('[class*="qrcode" i] img,[class*="qr" i] canvas,[class*="qrcode" i],img[alt*=扫码登录]')[0];
    dest?.scrollIntoView({block:'center'});return 'ready';
  }
  const explicit=mode==='qr'?qrTabs:smsTabs;
  const safe=explicit.filter(e=>e.matches('[role=tab],li,button[type=button],a:not([href]),a[href="#"]')||
      getComputedStyle(e).cursor==='pointer');
  const pick=safe.find(e=>!e.closest('a[href]:not([href="#"])'));
  if(pick){pick.click();return 'switched';}
  if(!qr&&!phone&&!list('input[type=password],input[placeholder*=密码],input[placeholder*=验证码]').length){
    const item=getLogin.find(e=>(!!e.closest('header,nav,[class*=header i],[class*=nav i]')||e.matches('a,span,li,[role=button]')) &&
      !e.closest('[class*="submit" i],.btn-confirm'));
    if(item){item.click();return 'opened';}
  }
  return 'unsupported';
})(/*MODE*/)
