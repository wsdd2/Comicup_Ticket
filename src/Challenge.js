(() => {
  // Classify the site's instructions only. No screenshots, answers, form values or credentials.
  if (!document.body) return '';
  const visible = e => e.getClientRects().length && e.getBoundingClientRect().width > 3 &&
    e.getBoundingClientRect().height > 3 && getComputedStyle(e).visibility==='visible' &&
    getComputedStyle(e).display!=='none' && e.checkVisibility?.({checkOpacity:true,checkVisibilityCSS:true})!==false;
  const nodes = Array.from(document.querySelectorAll(
    'iframe,[role=dialog],input[placeholder],img[alt],canvas,[class*="captcha" i],[id*="captcha" i],[class*="geetest" i],[class*="verify" i],[class*="yidun" i],[class*="challenge" i]')).filter(visible);
  const cues = nodes.map(el=>[el.getAttribute('title'),el.getAttribute('aria-label'),el.getAttribute('placeholder'),el.getAttribute('alt'),
    typeof el.className==='string'?el.className:'',el.id,el.tagName==='IFRAME'?el.getAttribute('src')?.split('?')[0]:'',
    el.matches('[role=dialog]')?el.innerText?.slice(0,500):''].join(' ')).join('\n');
  const copy = (document.body.innerText||'').slice(0,16000);
  const s = copy+'\n'+cues;
  if(/滑动.{0,12}(验证|拼图|滑块|完成)|按住.{0,12}(滑块|拖动|右滑)|拖动.{0,12}(滑块|拼图|完成)|向右滑动|滑块验证|slide to verify|drag the slider|slider[-_ ]?captcha|geetest_slider/i.test(s))return 'slider';
  if(/红绿灯|交通信号灯|依次[点击选]{1,2}|选出.{0,12}(图|含有)|点击.{0,7}(图片中|图中|所有含|下图|正确的图|对应的字)|图标点选|点选验证|select all (?:images|squares)|traffic lights|click the images|geetest_item_img/i.test(s))return 'tiles';
  if(/图形验证码|图片验证码|图文验证码|看不清.{0,8}换一|输入.{0,10}(图中|图片中|图上|图形).{0,10}(字符|内容|数字|字母|验证)|字母.{0,5}数字.{0,4}验证|captcha[-_ ]?(?:img|image|code)|image[-_ ]?captcha|characters (?:shown|in the image)/i.test(s))return 'code';
  if((/短信验证码|手机验证码|请输入.{0,5}动态码|短信校验码/.test(s) ||
      (/获取验证码|发送验证码|短信登录/.test(copy)&&/手机|手机号/.test(s))) &&
      !/人机验证|滑块|图形验证|请完成验证|请先验证|安全验证|captcha|geetest|turnstile|yidun/i.test(s))return 'sms';
  if(/安全验证|请完成验证|请先验证|验证你是人类|验证您是人类|人机验证|请通过验证|请进行验证|点击进行验证|请输入验证码|验证失败|验证码错误|verify you are human|security verification|i.m not a robot|complete the security check/i.test(s) ||
    /captcha|geetest|turnstile|challenge-platform|verify[-_ ]?(dialog|panel|box)|yidun/i.test(cues)) return 'unknown';
  return '';
})()
