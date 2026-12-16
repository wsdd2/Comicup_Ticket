using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Cp33 {
    internal static class Tests {
        static int count;
        static void MakeIcon(FrameworkElement mark,string dir) {
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())dc.DrawRectangle(new VisualBrush(mark),null,new Rect(0,0,256,256));
            var bitmap=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var buffer=new MemoryStream())using(var file=new BinaryWriter(File.Create(Path.Combine(dir,"CP33.ico")))){
                png.Save(buffer);file.Write(new byte[]{0,0,1,0,1,0,0,0,0,0,1,0,32,0});
                file.Write((int)buffer.Length);file.Write(22);file.Write(buffer.ToArray());
            }
        }
        static void Assert(bool ok,string message) {
            if(!ok)throw new Exception("FAILED: "+message);
            Console.WriteLine("OK "+ ++count+" "+message);
        }
        static void Render(FrameworkElement element,string path) {
            element.UpdateLayout();
            var scale=1.5;
            var r=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth*scale),(int)Math.Ceiling(element.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            r.Render(element);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(r));
            using(var file=File.Create(path))png.Save(file);
        }
        static async Task Until(Func<bool> condition,int ms=10000) {
            var until=DateTime.UtcNow.AddMilliseconds(ms);
            while(!condition()&&DateTime.UtcNow<until)await Task.Delay(90);
            if(!condition()) throw new Exception("Timeout after "+ms+" ms");
        }
        static void RunUnit(string dir) {
            Assert(Site.Cpp.Detail(Routes.Cpp)==Routes.Cpp,"CP33 official event 7454");
            Assert(Site.Cpp.Detail(Routes.Cpp+"0")==null,"other CPP event denied");
            var good=Routes.ForId("123456");
            Assert(Routes.ReadBili(good+"&from=abc#campaign")==good,"canonical Bili link");
            Assert(Routes.ReadBili("123456")==good,"project id");
            Assert(Routes.ReadBili("https://show.bilibili.com/m/platform/detail.html?id=123456")==good,"mobile URL");
            Assert(Routes.ReadBili("https://show.bilibili.com/h5/detail.html?id=123456&from=share")==good,"H5 share URL");
            foreach(var bad in new[]{"https://show.bilibili.com.example.com/platform/detail.html?id=4","https://show.bilibili.com@evil.test/platform/detail.html?id=7","javascript:alert(1)","http://show.bilibili.com/platform/detail.html?id=886","https://show.bilibili.com/platform/detail.html?id=1&id=2","https://show.bilibili.com:444/platform/detail.html?id=2","https://passport.bilibili.com/login?token=123","-34","../a","https://show.bilibili.com/platform/detail.html?id=00001"})
                Assert(Routes.ReadBili(bad)==null,"reject invalid target");
            var d=Clock.Parse("2026-12-17 19:00:00").Value;
            Assert(d.UtcDateTime.Hour==11 && Clock.Display(TimeSpan.FromMilliseconds(10))=="00:00:01","UTC+8 and rounding");
            Assert(!Clock.Parse("2026-13-41 29:00:00").HasValue,"bad time rejected");
            var task=new Schedule{Target=d};
            Assert(task.Check(d.AddSeconds(-61))==Moment.Idle&&task.Check(d.AddSeconds(-60))==Moment.Prepare&&
                   task.Check(d.AddSeconds(-1))==Moment.Idle&&task.Check(d)==Moment.Fire&&task.Check(d)==Moment.Idle,"one warmup / one trigger");
            Assert(new Schedule{Target=d}.Check(d.AddMinutes(4))==Moment.Missed,"wake late");
            Assert(new Schedule{Target=d,Canceled=true}.Check(d)==Moment.Idle,"canceled");
            Assert(!Desk.ReloadAllowed(false,false,true,false,true,true,true) &&
                !Desk.ReloadAllowed(false,false,true,false,true,false,false) &&
                 Desk.ReloadAllowed(false,false,true,false,true,true,false),"manual takeover + reload throttle");
            var path=Path.Combine(dir,"unit-config.json");
            Assert(new Settings().RetryIntervalMs==1000,"new plans default to 1 second");
            File.WriteAllText(path,"{\"Day\":\"26\",\"Refresh\":true}");
            var oldPlan=Settings.Load(path);
            Assert(oldPlan.Day=="26"&&oldPlan.Refresh&&oldPlan.RetryIntervalMs==1000,"legacy plan retains choices with 1 second interval");
            foreach(var value in new[]{"0.1","0.5","1","1.25","59.999","60"}) {
                Assert(RetryInterval.TryParse(value,out var ms)&&RetryInterval.Seconds(ms)==value,"accept seconds "+value);
                oldPlan.RetryIntervalMs=ms;oldPlan.Save(path);
                Assert(Settings.Load(path).RetryIntervalMs==ms,"persist interval "+value);
            }
            foreach(var value in new[]{"0","0.099","60.001","-1","","NaN","Infinity","1e1","abc","1.0001"})
                Assert(!RetryInterval.TryParse(value,out _),"invalid seconds rejected "+value);
            foreach(var invalid in new[]{0,99,60001}) {
                oldPlan.RetryIntervalMs=invalid;oldPlan.Save(path);
                var safe=Settings.Load(path);
                Assert(safe.RetryIntervalMs==1000 && safe.Day=="26","out-of-range stored value safely restored "+invalid);
            }
            var state=new Settings{Bili=good,Day="26",Tier="普通票",BiliTier="VIP",BiliQuantity=2,Enter=true};
            state.Save(path);state.Save(path);
            var back=Settings.Load(path);
            Assert(back.Day=="26" && back.Tier=="普通票" && back.Bili==good && back.Enter,"config round trip");
            Assert(back.BiliTier=="VIP" && back.BiliQuantity==2,"pre-sale Bili type and quantity persistence");
            File.WriteAllBytes(Path.Combine(dir,"qr.png"),Ui.QrBytes(Routes.Cpp));
        }
        static async Task Simulate(Desk desk,string dir) {
            desk.Config.Enter=true;desk.Config.Day="27";desk.Config.Tier="VIP";desk.Config.BiliTier="VIP";
            desk.Begin(true,true);
            Assert(desk.Windows.Length==2,"parallel demo started");
            var a=desk.Windows.Single(p=>p.Site==Site.Cpp);
            var b=desk.Windows.Single(p=>p.Site==Site.Bili);
            try{await Until(()=>desk.Windows.All(p=>p.Loaded||p.Failed),10500);}
            catch{foreach(var p in desk.Windows)Console.WriteLine("Page "+p.Site+" ready="+p.Ready+" loaded="+p.Loaded+" failed="+p.Failed+" state="+p.TestStatus);throw;}
            foreach(var p in desk.Windows)Console.WriteLine("Page "+p.Site+" ready="+p.Ready+" loaded="+p.Loaded+" failed="+p.Failed);
            Assert(a.Loaded&&b.Loaded,"WebView2 both pages ready");
            Assert(a.Browser.CoreWebView2.Environment.UserDataFolder!=b.Browser.CoreWebView2.Environment.UserDataFolder,"isolated profiles");
            Assert((await a.Browser.ExecuteScriptAsync("typeof test"))=="\"function\"","offline script valid");
            await a.Browser.ExecuteScriptAsync("test(0)");
            await Until(()=>a.Hold,2200);
            Assert(a.Kind=="code" && !b.Hold,"distorted code detection and independent hold");
            a.Recheck();await Task.Delay(270); Assert(a.Hold,"unresolved code cannot resume");
            await Until(()=>!desk.Main.T("Phase").Text.Contains("8 秒"),12000);
            await Task.Delay(2800);
            string result=await b.Browser.ExecuteScriptAsync("document.getElementById('buy').innerText+'|'+Array.from(document.querySelectorAll('.selected')).map(e=>e.innerText).join('|')");
            Console.WriteLine(result+" "+desk.Main.T("Last").Text);
            Assert(result.Contains("演练完成")&&result.Contains("27")&&result.Contains("VIP"),"other channel advanced and selected preferences");
            Assert(await b.Browser.ExecuteScriptAsync("Number(document.querySelector('.num').innerText)")=="2","Bili quantity synced from one to two");
            Assert(a.Hold && desk.Running,"hold preserved across target");
            await a.Browser.ExecuteScriptAsync("endTest()");a.Recheck();
            await Until(()=>!desk.Running,4000);
            Assert((await a.Browser.ExecuteScriptAsync("document.getElementById('buy').innerText")).Contains("演练完成"),"completed challenge then explicit resume");
            var types=new[]{"code","slider","tiles","unknown"};
            for(int i=1;i<=3;i++) {
                await b.Browser.ExecuteScriptAsync("test("+i+")");await Until(()=>b.Hold,2300);
                Assert(b.Kind==types[i],"challenge "+types[i]);
                await b.Browser.ExecuteScriptAsync("endTest()");b.Recheck();await Until(()=>!b.Hold,1600);
            }
            b.Request("manual");Assert(b.Hold && b.Kind=="manual","fallback manual request");
            b.Recheck();await Until(()=>!b.Hold);
            var cfg=new Settings{Enter=true};
            async Task<string> Check(string html) {
                await a.Browser.ExecuteScriptAsync("document.body.innerHTML="+Pack.Json.Serialize(html));
                return await a.Inspect(cfg,false,false);
            }
            Assert((await Check("<p>正在排队</p><button>立即购票</button>"))=="gate","queue guard");
            Assert((await Check("<p>提交订单</p><button>立即购票</button>"))=="manual","checkout guard");
            Assert((await Check("<button>立即购买</button>"))=="ready","ambiguous purchase button not clicked");
            Assert((await Check("<button disabled>立即购票</button>暂时售罄"))=="sold","disabled guard");
            Assert((await Check("<button>立即购票</button><button>选票</button>"))=="ambiguous","multiple buttons guard");
            Assert((await Check("<button>立即购票</button><p>仅限官方APP购票</p>"))=="app","app-only guard");
            Assert((await Check("<p>通道拥挤</p>"))=="busy","busy guard");
            Assert((await Check("<form><button>立即购票</button></form>"))=="watch","no form submit");
            await b.Browser.ExecuteScriptAsync("document.title='CP32';document.body.innerHTML='<button>立即购票</button>'");
            Assert((await b.Inspect(cfg,false,false))=="unknown","wrong event guard");
            async Task<Snapshot> Sample(string html) {
                await b.Browser.ExecuteScriptAsync("document.title='CP33';document.body.innerHTML="+Pack.Json.Serialize(html));
                return await b.Probe();
            }
            var sample=await Sample("<section>请先登录</section><div class='buyer-item'>资料</div>");
            Assert(sample.login==-1 && sample.people<0,"logged out blocks buyer inference");
            sample=await Sample("<header>退出登录</header><p>暂无购票人</p><button>立即购票</button>");
            Assert(sample.login==1 && sample.people==0,"zero buyers");
            Assert((await b.Inspect(cfg,false,false))=="precheck","no buyer stops click");
            sample=await Sample("<section>购票人列表</section><div class='buyer-item'>访客</div><div class='buyer-item'>访客</div>");
            Assert(sample.people==2 && sample.total==2,"buyer rows counted");
            sample=await Sample("<section>购票人列表</section><div class='buyer-item selected'>访客</div><div class='buyer-item'>访客</div><button>立即购票</button>");
            Assert(sample.people==1&&sample.total==2&&sample.selected==1,"selected count wins");
            Assert((await b.Inspect(cfg,false,false))=="precheck","changed selection blocks entry");
            sample=await Sample("<p>已预填 2 位购票人</p><button disabled class='sku-item'>普通票 未开售</button><button disabled class='sku-item'>VIP票</button>");
            Assert(sample.people==2 && sample.tiers.Contains("普通票")&&sample.tiers.Length==2,"read pre-sale disabled options");
            sample=await Sample("<p>已预填 2 位购票人</p><button>立即购票</button>");
            cfg.BiliQuantity=1;
            Assert((await b.Inspect(cfg,false,false))=="precheck","explicit mismatch stops");
            cfg.BiliQuantity=2;
            Assert((await b.Inspect(cfg,false,false))=="quantity","missing quantity control stops");
            sample=await Sample("<p>已预填 2 位购票人</p><button>立即购票</button><section class='quantity'><button class='plus' disabled>+</button><span class='num'>1</span></section>");
            Assert((await b.Inspect(cfg,false,false))=="quantity","respect quantity control limit");
            sample=await Sample("<p>已预填 2 位购票人</p><button>立即购票</button><section class='quantity'><span class='num'>2</span></section>");
            cfg.Enter=false;
            Assert((await b.Inspect(cfg,false,false))=="ready","notification-only mode does not click");
            cfg.Enter=true;
            sample=await Sample("<div aria-checked='false' class='buyer-item'>访客</div><div aria-checked='false' class='buyer-item'>访客</div>");
            Assert(sample.total==2 && sample.people==0,"no checked attendees means zero selected");
            sample=await Sample("<p>已选 2 位观演人</p><input type='password'>");
            Assert(sample.login<0 && sample.people<0,"sign-in prompt overrides old buyer count");
            sample=await Sample("<header>扫码登录</header><button role='tab'>短信登录</button>");
            var modes=await b.Modes();
            Assert(modes.Contains("\"qr\":true") && modes.Contains("\"smsTab\":true"),"login capability recognition");
            sample=await Sample("<input type=tel placeholder=请输入手机号><button>获取验证码</button>");
            Assert((await b.Modes()).Contains("\"phone\":true"),"SMS form recognition");
            sample=await Sample("<button>登录</button>");
            Assert(sample.login==-1,"visible signed-out action");
            sample=await Sample("<section>展会介绍</section>");
            Assert(sample.people<0 && sample.login==0 && !(await b.Modes()).Contains("\"phone\":true"),"unknown login is not trusted");
            desk.ApplySnapshot(Site.Bili,new Snapshot{login=1,people=2});Assert(desk.CountFor(Site.Bili)==2,"preflight recorded");
            desk.ApplySnapshot(Site.Bili,new Snapshot{login=-1});Assert(desk.CountFor(Site.Bili)==0,"signout invalidates buyer count");
            desk.Begin(true,true);desk.Cancel();
            Assert(!desk.Running,"cancel unarms");
            await Until(()=>desk.Windows.All(w=>w.Loaded||w.Failed),10000);
            Assert(desk.Windows.All(w=>w.Loaded), "demo can reopen both profiles");
            foreach(var w in desk.Windows)Assert(await w.Browser.ExecuteScriptAsync("document.getElementById('buy').disabled")=="true","canceled demo did not fire");
        }
        static void EditRate(Desk desk,string input,string picture=null){
            var previous=desk.Config.RetryIntervalMs;
            bool valid=RetryInterval.TryParse(input,out var expected);
            var button=desk.Main.B("RetryRate");
            Assert(button.IsEnabled,"retry setting available during active session");
            Dialog.TestDialog=popup=>{
                var view=(System.Windows.Controls.ScrollViewer)popup.View.Content;
                var row=popup.Body.Children.OfType<System.Windows.Controls.StackPanel>().First();
                var box=row.Children.OfType<System.Windows.Controls.TextBox>().Single();
                if(picture!=null){
                    view.Background=Brushes.White;
                    view.Measure(new Size(472,double.PositiveInfinity));
                    view.Arrange(new Rect(0,0,472,view.DesiredSize.Height));
                    Render(view,picture);
                }
                if(input=="0.1"){
                    var options=popup.Body.Children.OfType<System.Windows.Controls.WrapPanel>().Single();
                    var first=options.Children.OfType<System.Windows.Controls.Button>().First();
                    first.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                } else box.Text=input;
                var save=popup.Body.Children.OfType<System.Windows.Controls.StackPanel>().Last().Children.OfType<System.Windows.Controls.Button>().Last();
                save.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if(!valid){
                    Assert(popup.Error.Visibility==Visibility.Visible,"invalid input is explained in the editor");
                    popup.View.Close();
                }
            };
            try{button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));}
            finally{Dialog.TestDialog=null;}
            var target=valid?expected:previous;
            Assert(desk.Config.RetryIntervalMs==target && button.Content.ToString().Contains(RetryInterval.Seconds(target)+" 秒"),"retry interval reflected on main page "+input);
        }
        static async Task Multiple(Desk desk,string dir) {
            var cfg=desk.Config;
            Assert(cfg.Plans().Length==1 && cfg.Plans()[0].Day=="27" && cfg.Plans()[0].Bili=="VIP","legacy plan retained");
            Assert(!SessionPlan.Valid(new SessionPlan[0]) &&
                !SessionPlan.Valid(new[]{new SessionPlan{Day="26"},new SessionPlan{Day="26"}}) &&
                !SessionPlan.Valid(new[]{new SessionPlan{Day=""},new SessionPlan{Day="27"}}),"reject duplicate or mixed days");
            var settings=new[]{new SessionPlan{Day="26",Cpp="普通票，VIP票"},new SessionPlan{Day="27",Bili="VIP",Cpp="VIP票"}};
            cfg.SetPlans(settings);
            var path=Path.Combine(dir,"dual-plan.json");cfg.Save(path);
            var back=Settings.Load(path);
            Assert(back.Plans().Length==2 && back.Plans()[0].Options(Site.Cpp).Length==2 &&
                back.Plans()[0].Bili=="" && back.Plans()[1].Bili=="VIP" && back.ShowPayment,"multi-day preferences survive restart");
            var dialog=new Dialog(desk.Main,"场次与票种",628);
            var editor=new SessionEditor(dialog,back.Plans(),new[]{"普通票","VIP票"});
            Assert(editor.Read(out var parsed,out var error) && parsed[0].Cpp=="普通票，VIP票" && parsed[1].Day=="27","settings editor retains day-specific choices");
            dialog.View.Close();
            Dialog.TestDialog=popup=>{
                var view=(System.Windows.Controls.ScrollViewer)popup.View.Content;
                view.Background=Brushes.White;
                view.Measure(new Size(610,double.PositiveInfinity));
                view.Arrange(new Rect(0,0,610,view.DesiredSize.Height));
                Render(view,Path.Combine(dir,"editor.png"));popup.View.Close();
            };
            desk.Preferences();Dialog.TestDialog=null;
            Assert(File.Exists(Path.Combine(dir,"editor.png")),"render configured dual session dialog");
            desk.ResetCheck(Site.Bili);
            cfg.Enter=true;cfg.ShowPayment=true;
            desk.Main.C("Auto").IsChecked=true;
            desk.Begin(true,true);
            Assert(desk.Windows.Length==4,"two platforms by two dates");
            var windows=desk.Windows;
            Pane Lookup(Site site,string day)=>windows.Single(w=>w.Site==site && w.Plan.Day==day);
            var a=Lookup(Site.Cpp,"26");var b=Lookup(Site.Bili,"26");var c=Lookup(Site.Cpp,"27");var d=Lookup(Site.Bili,"27");
            await Until(()=>windows.All(w=>w.Loaded||w.Failed),16000);
            Assert(windows.All(w=>w.Loaded)&&windows.Select(w=>w.Display).Distinct().Count()==4,"four separate ready windows");
            Assert(windows.Select(w=>w.Browser.CoreWebView2.Environment.UserDataFolder).Distinct().Count()==2 &&
                a.Browser.CoreWebView2.Environment.UserDataFolder==c.Browser.CoreWebView2.Environment.UserDataFolder,"same platform shares its profile");
            // One date on one platform is sold out. The other has a disabled first choice.
            await a.Browser.ExecuteScriptAsync("document.querySelector('.sku-item').disabled=true");
            await b.Browser.ExecuteScriptAsync("document.querySelectorAll('.sku-item').forEach(x=>x.disabled=true)");
            c.Request("manual");
            await Until(()=>!desk.Main.T("Phase").Text.Contains("8 秒"),13000);
            await Task.Delay(2950);
            var summary="Array.from(document.querySelectorAll('.selected')).map(e=>e.innerText).join('|')";
            string r1=await a.Browser.ExecuteScriptAsync(summary);
            string r2=await d.Browser.ExecuteScriptAsync(summary);
            Console.WriteLine("session A: "+r1+"; session D: "+r2);
            Assert(r1.Contains("26")&&r1.Contains("VIP"),"fallback to second allowed live type");
            Assert(r2.Contains("27")&&r2.Contains("VIP"),"second date selected independently");
            Assert(c.Hold && desk.Running && b.TestStatus.Contains("缺票"),"hold one, keep unavailable date under watch");
            int rev=b.Revision,held=c.TestInspections;
            EditRate(desk,"0.099",Path.Combine(dir,"retry.png"));
            EditRate(desk,"60");
            Assert(b.TestStatus.Contains("60 秒"),"running window shows the saved interval immediately");
            int attempts=b.TestInspections;
            await Task.Delay(650);
            Assert(b.TestInspections==attempts,"longer interval immediately postpones retries");
            EditRate(desk,"0.1");
            await Until(()=>b.TestInspections>=attempts+4,1600);
            Assert(b.TestStatus.Contains("0.1 秒") && b.Revision==rev && c.TestInspections==held,"live 100ms local retries do not reload or resume another held window");
            EditRate(desk,"1");
            attempts=b.TestInspections;
            await Task.Delay(500);
            Assert(b.TestInspections==attempts,"one second setting prevents early retry");
            await Until(()=>b.TestInspections>attempts,1800);
            Assert(b.TestInspections==attempts+1,"one second retry resumes at next deadline");
            Assert(!a.Pending && !d.Pending,"order confirmation is not pending payment");
            a.Window.WindowState=WindowState.Minimized;
            await a.Browser.ExecuteScriptAsync("showPending()");
            await Until(()=>a.Pending,4000);
            Assert(a.Window.WindowState!=WindowState.Minimized && a.Window.Title.Contains("待付款") && a.Alerts==1,"payment restores original minimized pane");
            Assert(b.TestStatus.Contains("同场")&&c.Hold&&desk.Running,"payment stops only matching date across sites");
            attempts=b.TestInspections;
            await Task.Delay(1200);
            Assert(attempts==b.TestInspections,"matching pending payment halts future retries");
            Assert(a.Alerts==1,"no repeat foreground on same order");
            Render((FrameworkElement)desk.Main.Content,Path.Combine(dir,"sessions.png"));
            c.Recheck();
            await Until(()=>!desk.Running,5000);
            Assert((await c.Browser.ExecuteScriptAsync(summary)).Contains("27"),"other date completes after resume");
            await d.Browser.ExecuteScriptAsync("showPending()");
            await Until(()=>d.Pending,3000);
            Assert(a.Pending && d.Pending && d.OrderDay=="27","late pending order after run and multiple outstanding dates");
            await a.Browser.ExecuteScriptAsync("finishDemo()");
            await Until(()=>!a.Pending,3200);
            Assert(a.CompletedPayment && !a.Pending && d.Pending,"only paid window is cleared");
            await d.Browser.ExecuteScriptAsync("document.querySelector('main').innerHTML='<h1>订单已取消</h1>'");
            await Until(()=>!d.Pending,3200);
            Assert(d.CompletedPayment,"expired order removed");
            async Task<string> Mock(string html) {
                await c.Browser.ExecuteScriptAsync("document.body.innerHTML="+Pack.Json.Serialize(html));
                return await c.PaymentSignal();
            }
            Assert(await Mock("<h1>确认订单</h1><p>应付金额￥20</p><button>提交订单</button>")=="","no payment for checkout");
            Assert(await Mock("<h1>我的订单</h1>待付款<button>去支付</button>")=="","no payment on list page");
            Assert(await Mock("<h1>购票须知</h1>待支付 应付金额 10")=="","no education text false positive");
            Assert(await Mock("<h1>已支付</h1><p>订单号 33334444</p>")=="paid","completed order recognized");
            Assert(await Mock("<h1>订单已超时</h1>待支付 应付金额 10")=="expired","expired order wins");
            Assert(await Mock("<h1>确认订单</h1><button>立即支付</button>")=="","bare pay button not enough");
            async Task<string> TierCheck(string html,string allowed,string day="") {
                await c.Browser.ExecuteScriptAsync("document.body.innerHTML="+Pack.Json.Serialize(html+"<button>立即购票</button>"));
                return await c.Inspect(cfg,false,false,true,new SessionPlan{Day=day,Cpp=allowed});
            }
            string one="<button class='sku-item'>普通票</button>";
            string two="<button disabled class='sku-item'>VIP票</button>";
            Assert(await TierCheck(one+two,"VIP")=="sold","restricted ticket never falls through to unrelated type");
            Assert(await TierCheck(one,"VIP")=="review","unknown named type requires review");
            Assert(await TierCheck("<button class='sku-item'>SVIP票</button>","VIP")=="review","VIP never matches SVIP");
            Assert(await TierCheck(two+one,"")=="pickedTier","any type skips disabled types");
            Assert(await TierCheck(one+one,"普通票")=="review","multiple ambiguous matches require manual confirmation");
            Assert(await TierCheck(one,"普通票","26")=="review","missing date never silently uses default");
            Assert(await TierCheck("<button class='screen-item'>12月27日</button>"+one,"","26")=="review","day mismatch blocks action");
        }
        static async Task Public(Desk desk) {
            foreach(var s in new[]{Site.Cpp,Site.Bili})desk.TestLogin(s);
            var mall=desk.OpenEvent(Site.Bili,false);
            var cpp=desk.OpenEvent(Site.Cpp,false);
            await Until(()=>desk.Windows.All(p=>p.Loaded||p.Failed),40000);
            await Task.Delay(3500);
            foreach(var p in desk.Windows.Where(w=>w.Loaded)){
                var user=await p.Probe();
                Console.WriteLine(p.Site+" view login="+p.Login+", mode signals: "+(await p.Modes())+", login cue="+user?.login+
                   ", cp33Event="+(p.Site.Detail(p.Source)==Routes.Cpp)+", notice="+p.Kind+", path="+new Uri(p.Source).AbsolutePath);
            }
            foreach(var p in desk.Windows)Console.WriteLine(p.Site+" "+(p.Login?"login":"event")+" loaded="+p.Loaded+" host="+(Uri.TryCreate(p.Source,UriKind.Absolute,out var u)?u.Host:"-")+" notice="+p.Kind);
            Assert(desk.Windows.Length==4,"four independent views");
            foreach(var id in new[]{Site.Cpp,Site.Bili})Assert(desk.Windows.Where(p=>p.Site==id).Select(p=>p.Browser.CoreWebView2.Environment.UserDataFolder).Distinct().Count()==1,"shared profile within "+id);
        }
        static void CreditChecks(Desk desk) {
            var label=desk.Main.T("DeveloperCredit");
            var profile=desk.Main.B("Developer");
            var clock=desk.Main.T("Clock");
            Assert(label.IsVisible && label.Text=="Developed by 蛋蛋喵/wsdd2","developer byline is visible");
            Assert(profile.IsVisible && profile.Content.ToString().StartsWith("github.com/wsdd2") &&
                   profile.TranslatePoint(new Point(profile.ActualWidth,0),desk.Main).X <
                   clock.TranslatePoint(new Point(0,0),desk.Main).X-85,"visible GitHub link leaves room for the clock");
            string launched=null;
            Ui.TestBrowse=path=>launched=path;
            try {profile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));}
            finally {Ui.TestBrowse=null;}
            Assert(launched=="https://github.com/wsdd2","click opens the exact GitHub profile in the external browser");
        }
        static async Task GuideChecks(Desk desk,string dir) {
            var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"CP33-使用手册.html");
            Assert(File.Exists(file),"manual packaged with application");
            string launched=null;
            Ui.TestBrowse = path=>launched=path;
            Dialog.TestDialog=dialog=>{
                var button=dialog.Body.Children.OfType<System.Windows.Controls.Button>().Single(b=>b.Content.ToString()=="打开图文使用手册");
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            };
            desk.Main.B("Guide").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Dialog.TestDialog=null;
            Ui.TestBrowse=null;
            Assert(file==launched,"in-app help button hands the installed local guide to default browser");
            var view = new Microsoft.Web.WebView2.Wpf.WebView2();
            var win = new Window { Content=view, ShowActivated=false, ShowInTaskbar=false, WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize, Left=-12000,Top=-12000,Width=1200,Height=900 };
            win.Show();
            try{
                var env=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,Path.Combine(dir,"Reader"));
                await view.EnsureCoreWebView2Async(env);
                var core=view.CoreWebView2;
                bool ready=false;
                core.NavigationStarting+=(o,evt)=>{if(!new Uri(evt.Uri).IsFile)evt.Cancel=true;};
                core.NavigationCompleted+=(o,evt)=>{ready=evt.IsSuccess;};
                core.Navigate(new Uri(launched).AbsoluteUri);
                await Until(()=>ready,12000);
                var ok=await core.ExecuteScriptAsync(@"document.images.length===4 && [...document.images].every(i=>i.complete && i.naturalWidth===+i.getAttribute('width') && i.naturalHeight===+i.getAttribute('height') && i.src.startsWith('data:image/png;base64,'))");
                Assert(ok=="true","four inline screenshots decoded at native sizes");
                var links=await core.ExecuteScriptAsync(@"document.links.length===12 && [...document.links].every(a=>a.hash && document.getElementById(a.hash.substring(1)))");
                Assert(links=="true","all chapter and return links work in the local file");
                foreach(var w in new[]{1200,768,375}){
                    win.Width=w;
                    await Task.Delay(430);
                    var n=await core.ExecuteScriptAsync("window.innerWidth");
                    var result=await core.ExecuteScriptAsync("document.documentElement.scrollWidth<=window.innerWidth && document.querySelectorAll('main section').length===6");
                    Assert(result=="true"&&Math.Abs(int.Parse(n)-w)<30,"six sections and no horizontal overflow at "+n+"px");
                    using(var stream=File.Create(Path.Combine(dir,"guide-"+w+".png"))) {
                        await core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,stream);
                    }
                }
            }finally{view.Dispose();win.Close();}
        }
        [STAThread]
        static int Main(string[] args) {
            var dir=Path.GetFullPath(args[0]);
            Directory.CreateDirectory(dir);
            int code=0;Desk desk=null;
            try {
                RunUnit(dir);
                var app=Ui.Init();
                app.DispatcherUnhandledException+=(s,e)=>{Console.WriteLine(e.Exception);Environment.Exit(3);};
                desk=new Desk(dir);desk.Config.Sound=false;app.MainWindow=desk.Main;
                desk.Main.ShowActivated=false;desk.Main.ShowInTaskbar=false;
                desk.Main.WindowStartupLocation=WindowStartupLocation.Manual;desk.Main.Left=-10000;desk.Main.Top=-10000;
                desk.Main.ContentRendered+=async (s,e)=>{
                    try {
                        Render((FrameworkElement)desk.Main.Content,Path.Combine(dir,"preview.png"));
                        CreditChecks(desk);
                        MakeIcon(desk.Main.N<FrameworkElement>("Mark"),dir);
                        Console.WriteLine("rendered "+desk.Main.ActualWidth+"x"+desk.Main.ActualHeight);
                        if(args.Contains("guide"))await GuideChecks(desk,dir);
                        if(args.Contains("simulate")){await Simulate(desk,dir);await Multiple(desk,dir);}
                        if(args.Contains("public"))await Public(desk);
                        Console.WriteLine("PASS "+count);
                    }catch(Exception err){Console.WriteLine(err);Console.WriteLine("Last: "+desk.Main.T("Last").Text);code=1;}
                    finally{if(desk.Running)desk.Cancel();desk.Main.Close();}
                };
                app.Run(desk.Main);
            }catch(Exception ex){Console.WriteLine(ex);return 2;}
            return code;
        }
    }
}
