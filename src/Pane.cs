using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Cp33 {
    // Login and event windows for the same service use its own browser data directory.
    internal sealed partial class Pane {
        public readonly Site Site;
        public readonly bool Login,Demo;
        public readonly Window Window;
        internal readonly WebView2 Browser;
        public bool Closed, Loaded, Ready, Touched, Failed;
        public int Revision;
        public DateTimeOffset Navigated;
        private readonly TextBlock status,domain;
        private readonly Desk desk;
        private readonly string profile;
        private string target;
        private static readonly string watch=Pack.Read("Watch.js");
        public string Source => Closed || !Ready ? "" : Browser.CoreWebView2.Source??"";
        internal Pane(Desk app,Site site,bool login,bool demo,string dest,string data) {
            Site=site;Login=login;Demo=demo;target=dest;desk=app;profile=data;
            Window=new Window {Title=site.Label()+(demo?"  ·  离线演练":login?"  ·  独立登录窗口":"  ·  购票窗口"),
              Width=login?880:1060,Height=780,MinWidth=425,MinHeight=390,Background=Brushes.White,
              WindowStartupLocation=WindowStartupLocation.CenterScreen};
            Ui.Fit(Window);
#if TESTS
            Window.ShowActivated=false;Window.ShowInTaskbar=false;
            Window.WindowStartupLocation=WindowStartupLocation.Manual;
            Window.Left=-10000;Window.Top=-10000;
#endif
            var root=new DockPanel();Window.Content=root;
            var top=new StackPanel {Background=Ui.Color("#F2F6FA")};
            DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
            var bar=new WrapPanel{Margin=new Thickness(10,7,10,0)};top.Children.Add(bar);
            var badge=Ui.Label((demo?"演练  /  ":"")+site.Label(),15,site==Site.Cpp?"#096AA0":"#AF3064");
            badge.FontWeight=FontWeights.Bold;badge.Margin=new Thickness(3,3,9,3);bar.Children.Add(badge);
            void Button(string text,Action a) {var b=Ui.Button(text,a,"Link");b.Height=30;bar.Children.Add(b);}
            Button("申请人工介入",()=>Request("manual"));
            if(!Demo) {
                if(login){
                    Button("扫码登录",()=>SwitchLogin("qr"));
                    Button("短信登录",()=>SwitchLogin("sms"));
                    Button("登录首页",()=>Navigate(site.Login()));
                    Button("清除登录",ClearLogin);
                }
                Button("检查购票人",()=>desk.Preflight(Site,Window,this));
                Button("后退",()=>{if(Ready && Browser.CanGoBack){UserAction();Browser.GoBack();}});
                Button("刷新",()=>{if(Ready){UserAction();Browser.Reload();}});
                if(!login) {
                    Button("活动页",()=>{UserAction();Navigate(desk.Config.Address(Site));});
                    if(site==Site.Bili) {
                        Button("搜索 CP33",()=>{UserAction();Search();});
                        Button("设为目标",()=>desk.UseCurrent(this));
                    }
                    Button("扫码",()=>desk.Qr(Site,Window));
                } else Button("打开活动页",()=>desk.OpenEvent(Site,true));
                Button("浏览器打开",()=>Ui.Browse(login?site.Login():desk.Config.Address(site)));
                if(!login)Button("停止监测",()=>desk.StopWindow(this,"已手动停止"));
            }
            var line=new DockPanel {Margin=new Thickness(13,3,13,8)};
            top.Children.Add(line);
            domain=Ui.Label(Demo?"本地模拟":"",12,"#0C7269");domain.Margin=new Thickness(0,0,12,0);
            line.Children.Add(domain);
            status=Ui.Label("正在启动浏览器…",12);status.Margin=new Thickness(0);line.Children.Add(status);
            SetupAttention(top);
            Browser=new WebView2(); root.Children.Add(Browser);
            Window.Closed+=(s,e)=>{Closed=true;StopAttention();Browser.Dispose();desk.Closed(this);};
            Window.ContentRendered+=(s,e)=>{if(!started)Init();};
        }
        private async void ClearLogin(){
            if(!Ready || !Login || Demo)return;
            if(desk.Running){Note("请先停止任务再清除登录。");return;}
            if(MessageBox.Show(Window,"将清除此助手内 "+Site.Label()+" 的本地登录状态与网站数据，同时关闭同渠道活动窗口。请确认没有进行中的订单。系统浏览器不受影响。", "清除本机登录",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            try{
                desk.ResetProfile(Site);
                await Browser.CoreWebView2.Profile.ClearBrowsingDataAsync();
                if(Closed)return;
                if(Hold)Clear();
                desk.ResetCheck(Site);
                Navigate(Site.Login());desk.Log(Site.Label()+" · 已清除此助手中的登录状态。");
            }catch{Note("未能清除，请在官网手动退出。");}
        }
        private bool started;
        private async void Init() {
            started=true;
            try {
                var env=await CoreWebView2Environment.CreateAsync(null,profile);
                if(Closed)return;
                await Browser.EnsureCoreWebView2Async(env);
                if(Closed)return;
                var core=Browser.CoreWebView2;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.IsWebMessageEnabled=!Login;
                core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(s,e)=>e.Cancel=true;
                core.NewWindowRequested+=(s,e)=>{
                    e.Handled=true;
                    if(!Demo && Site.Official(e.Uri)){UserAction();core.Navigate(e.Uri);}
                    else Note("外部跳转已暂停，需要时请使用“浏览器打开”。");
                };
                core.NavigationStarting+=(s,e)=>{
                    if(Demo?e.Uri!="about:blank" && !e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase):!Site.Official(e.Uri)) {
                        e.Cancel=true;Note("仅在当前平台的 HTTPS 页面内打开，请用官方 App 继续。");return;
                    }
                    Revision++;Loaded=false;Navigated=Clock.Now;
                    if(!Demo)domain.Text=new Uri(e.Uri).IdnHost;
                    Note("正在加载…");
                };
                core.NavigationCompleted+=(s,e)=>{
                    if(Closed||e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
                    if(!e.IsSuccess || e.HttpStatusCode>=400) {
                        Failed=true;Loaded=false;
                        string reason = e.HttpStatusCode==403 || e.HttpStatusCode==429 ? "平台限制访问，请稍后再试或使用官方 App" :
                            "页面加载失败（"+(e.HttpStatusCode>0?e.HttpStatusCode.ToString():e.WebErrorStatus.ToString())+"）";
                        Note(reason);
                        if(!Login)desk.ReportFailure(this,reason);
                        return;
                    }
                    Failed=false;Loaded=true;Navigated=Clock.Now;MarkTarget();
                    Note(Pending?"待付款 · 请核对日期和金额后手动付款。":Demo?"模拟活动页，不会访问购票网站":Login?
                        "请使用平台提供的登录方式。平台许可时，下次自动沿用登录状态。":
                        (Site==Site.Bili && Site.Detail(Source)==null?"搜索 CP33，打开详情后点「设为目标」。":"请核对活动名称、场次及票档。"));
                    if(searchWhenReady && !Login && !Demo && IsHome) {searchWhenReady=false;FillSearch();}
                };
                core.ProcessFailed+=(s,e)=>{
                    if(Closed || (e.ProcessFailedKind!=CoreWebView2ProcessFailedKind.BrowserProcessExited &&
                      e.ProcessFailedKind!=CoreWebView2ProcessFailedKind.RenderProcessExited))return;
                    Failed=true;Loaded=false;Note("浏览器进程中断，请关闭后重开。");
                    if(!Login)desk.ReportFailure(this,status.Text);
                };
                if(!Login) {
                    core.WebMessageReceived+=(s,e)=>{
                        if(!Closed && e.WebMessageAsJson=="\"manual\"" && (Demo||Site.Official(e.Source))) UserAction();
                    };
                    if(!Demo) await core.AddScriptToExecuteOnDocumentCreatedAsync(
                        "for(const k of ['pointerdown','keydown','touchstart'])addEventListener(k,e=>{if(e.isTrusted)window.chrome.webview.postMessage('manual')},{capture:true});");
                }
                if(Closed)return;
                Ready=true;
                if(Demo) Browser.NavigateToString(DemoPage(Site));
                else Navigate(target);
            } catch(Exception ex) {
                if(Closed)return;
                Failed=true;Note("窗口初始化失败，请检查 Edge WebView2 运行时。");
                desk.Log(Site.Label()+" 窗口初始化失败（"+ex.GetType().Name+"）");
                if(!Login)desk.ReportFailure(this,status.Text);
            }
        }
        public void Note(string message) {if(!Closed)status.Text=message;}
#if TESTS
        public string TestStatus=>status.Text;
        internal int TestInspections;
#endif
        public void Navigate(string url) {
            if(Demo||Closed||!Site.Official(url))return;
            target=url;Failed=false;Loaded=false;Navigated=Clock.Now;
            if(Ready)Browser.CoreWebView2.Navigate(url);
        }
        public void Reload() {
            if(Closed||Demo||!Ready||Touched||!Loaded)return;
            Loaded=false;Navigated=Clock.Now;Browser.Reload();
        }
        private void UserAction() {
            if(Hold)return;
            Touched=true;
            if(!Login)desk.Interact(this);
        }
        private bool searchWhenReady;
        private bool IsHome => Uri.TryCreate(Source, UriKind.Absolute,out var u) && u.Host=="show.bilibili.com" && u.AbsolutePath=="/platform/home.html";
        public void Search() {
            if(Site!=Site.Bili||Login||Demo)return;
            if(Loaded && IsHome)FillSearch();
            else { searchWhenReady=true;Navigate(Routes.Mall); }
        }
        private async void FillSearch() {
            int key=Revision;
            for(int i=0;i<12&&!Closed && key==Revision && IsHome;i++) {
                try {
                    var value=await Browser.ExecuteScriptAsync(@"(()=>{
                    const field=Array.from(document.querySelectorAll('input:not([type]),input[type=text],input[type=search]'))
                      .find(e=>e.offsetHeight && !e.disabled && /搜索|搜一搜|search/i.test(e.placeholder+' '+e.className+' '+e.parentElement.className));
                    if(!field || field.value.trim())return false;
                    field.focus();field.value='CP33';field.dispatchEvent(new Event('input',{bubbles:true}));
                    return true;})()");
                    if(value=="true"){Note("已填入 CP33，请按回车搜索。进入详情后点「设为目标」。");return;}
                    await Task.Delay(300);
                } catch {return;}
            }
            if(!Closed&&IsHome)Note("请在会员购搜索 CP33，进入详情后点「设为目标」。");
        }
        public async Task<string> Inspect(Settings config,bool pickDay,bool pickTier,bool act=true,SessionPlan session=null) {
#if TESTS
            TestInspections++;
#endif
            var current=session??config.Plans()[0];
            int count=Demo?2:desk.CountFor(Site);
            var opt=new {test=Demo, cpp=Site==Site.Cpp,href=Source,day=current.Day,tiers=current.Options(Site),act,
                auto=config.Enter,pickedDay=pickDay,pickedTier=pickTier, people=count,qty=Site==Site.Bili && config.BiliQuantity>0?config.BiliQuantity:count};
            var code="(()=>{const c="+challenge+";if(c)return 'verify-'+c;const profile="+account+";return "+watch.Replace("/*OPTIONS*/",Pack.Json.Serialize(opt))+";})()";
            var result=await Browser.ExecuteScriptAsync(code);
            return Pack.Json.Deserialize<string>(result)??"unknown";
        }
        public string DemoPage(Site site) {
            string label=Display;
            return @"<!doctype html><meta charset='utf-8'><title>CP33 离线演练</title>
<style>*{box-sizing:border-box}body{background:#f0f6f9;color:#152e42;margin:0;font:15px 'Microsoft YaHei UI'}
main{background:white;padding:30px;max-width:540px;margin:40px auto;border:1px solid #dce5ea;border-radius:20px}
b{color:#067466}h1{font:700 30px 'Segoe UI'}p{line-height:1.75;color:#456176}
button{font:inherit;border:1px solid #b9ced8;background:white;padding:10px 15px;border-radius:8px;margin-right:8px}
.selected{background:#e0f6ed;border-color:#067466}#buy{color:white;background:#007765;width:100%;margin:26px 0 10px}
#buy:disabled{background:#7a8997}small{color:#6c7e91}</style><main><b>离线演练 &nbsp; / &nbsp; "+label+@"</b>
<h1>COMICUP 33</h1><p>模拟页面，点下方按钮测试人工介入。可在演练结束后继续测试。</p>
<section id='modes'><button onclick='test(0)'>字符</button><button onclick='test(1)'>滑块</button><button onclick='test(2)'>点选</button><button onclick='test(3)'>其他</button></section>
<section id='challenge' hidden style='padding:12px;margin-top:12px;background:#fff5e2'><strong></strong><p></p><button onclick='endTest()'>模拟验证完成</button></section>
<p>场次</p><div><button class='screen-item'>12月26日</button><button class='screen-item'>12月27日</button></div>
<p>票档</p><div><button class='sku-item'>普通票</button><button class='sku-item'>VIP 票</button></div>
<p>已预填 2 位购票人</p><section class='quantity'>票数　<button class='minus' onclick='change(-1)'>−</button><span class='num'>1</span>　<button class='plus' onclick='change(1)'>+</button></section>
<button disabled id='buy'>即将开售</button><small>演练不登录、不联网购票，也不会产生任何订单。</small>
<section id='demoOrder' hidden><p>确认订单（演练）</p><button onclick='showPending()'>模拟提交订单</button></section></main>
<script>function change(v){const n=document.querySelector('.num');n.innerText=Math.max(1,Math.min(2,Number(n.innerText)+v))}
const box=document.getElementById('challenge');
function test(i){box.hidden=false;box.querySelector('strong').textContent=['请输入图形验证码','请拖动滑块完成拼图','请选出所有包含红绿灯的图片','请完成安全验证'][i];
box.querySelector('p').innerHTML=['<i style=\'display:inline-block;transform:skew(-20deg) rotate(-6deg);letter-spacing:6px;font-size:24px\'>F7wQ</i>','<input type=range aria-label=演示>','🚦　🚗　🌲　🚦','本例演示不明确的验证提示。'][i];}
function endTest(){box.hidden=true;box.querySelector('strong').textContent='';box.querySelector('p').innerHTML=''}
for(const b of document.querySelectorAll('div button'))b.onclick=()=>{for(const it of b.parentElement.children)it.classList.remove('selected');b.classList.add('selected')};
function showPending(){
 const picked=Array.from(document.querySelectorAll('.selected')).map(el=>el.innerText).join(' · ');
 document.querySelector('main').innerHTML='<b>本地演练 · 无真实交易</b><h1>CP33 演练收银台</h1><p>'+picked+'</p><h2>订单待付款</h2><p>应付金额 ¥0.00</p><p>已模拟生成待付款订单，请检查对应窗口是否弹出。</p><button onclick=finishDemo()>模拟支付完成</button>';
}
function finishDemo(){document.querySelector('main').innerHTML='<b>本地演练</b><h1>支付成功</h1><p>未产生真实订单或扣款。</p>'}
const b=document.getElementById('buy');b.onclick=()=>{b.disabled=true;b.textContent='演练完成 · 请手动核对订单';const order=document.getElementById('demoOrder');order.hidden=false;order.scrollIntoView({block:'nearest'})};
window.openDemo=()=>{b.disabled=false;b.textContent='立即购票'}</script>";
        }
    }
}
