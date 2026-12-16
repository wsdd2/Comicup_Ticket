using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using System.Media;

namespace Cp33 {
    internal sealed partial class Desk {
        internal readonly Window Main;
        internal Settings Config;
        private readonly string folder,configFile;
        private readonly Dictionary<Site,Border> cards=new Dictionary<Site,Border>();
        private readonly List<Pane> panes=new List<Pane>();
#if TESTS
        internal Pane[] Windows => panes.ToArray();
        internal void TestLogin(Site id)=>OpenLogin(id);
#endif
        private readonly List<string> logs=new List<string>();
        private readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Normal);
        private static readonly Site[] sites={Site.Cpp,Site.Bili};
        private bool quitting;
        private DateTimeOffset lastSound;
        private DateTimeOffset? Sale => Clock.Parse(Config.Sale);
        private IEnumerable<Site> Enabled => sites.Where(s=>Config.Enabled(s));
        internal Desk(string root) {
            folder=root;configFile=System.IO.Path.Combine(root,"plan.json");
            Main=Ui.Xaml<Window>("Main");Ui.Fit(Main);
            bool bad=false;
            try{Config=Settings.Load(configFile);}catch{Config=new Settings();bad=true;}
            foreach(var id in sites) {
                var s=id;
                var c=cards[s]=Ui.Xaml<Border>("Card");
                Main.N<ContentControl>(s+"Card").Content=c;
                c.T("Title").Text=s==Site.Cpp?"ALLCPP 无差别同人站":"哔哩哔哩会员购";
                c.T("Host").Text=s==Site.Cpp?"www.allcpp.cn":"show.bilibili.com";
                c.C("Use").IsChecked=Config.Enabled(s);c.C("Use").ToolTip="启用或停用"+s.Label();
                c.C("Use").Click+=(sender,e)=>{if(s==Site.Cpp)Config.CppOn=c.C("Use").IsChecked==true;else Config.BiliOn=c.C("Use").IsChecked==true;Save();Refresh();};
                c.B("Login").Content=s==Site.Cpp?"预登录 CPP":"预登录 B 站";
                c.Click("Check",()=>Preflight(s,Main));
                if(s==Site.Bili) {
                    c.T("Cpp").Visibility=Visibility.Collapsed;c.N<FrameworkElement>("Bili").Visibility=Visibility.Visible;
                    c.N<Border>("Logo").Background=Ui.Color("#FFEBF3");
                }
                c.Click("Login",()=>OpenLogin(s));
                c.Click("QR",()=>Qr(s,Main));
                c.Click("Edit",()=>Link(s));
                c.Click("Open",()=>{
                    var p=OpenEvent(s,true);
                    if(s==Site.Bili && Config.Bili==""&&!p.Hold&&!Running)p.Search();
                });
                c.T("Status").Cursor=System.Windows.Input.Cursors.Hand;
                c.T("Status").MouseLeftButtonUp+=(o,e)=>FocusSite(s);
                DefaultState(s);
            }
            Main.C("Auto").IsChecked=Config.Enter;
            Main.C("Retry").IsChecked=Config.Refresh;
            Main.C("Pay").IsChecked=Config.ShowPayment;
            Main.C("Pay").Click+=(o,e)=>{Config.ShowPayment=Main.C("Pay").IsChecked==true;Save();};
            Main.C("Sound").IsChecked=Config.Sound;
            foreach(var box in new[]{"Auto","Retry","Sound"}) Main.C(box).Click+=(o,e)=>{
                Config.Enter=Main.C("Auto").IsChecked==true;Config.Refresh=Main.C("Retry").IsChecked==true;Config.Sound=Main.C("Sound").IsChecked==true;Save();};
            Main.Click("BothLogin",()=>{foreach(var s in Enabled)OpenLogin(s); Arrange(true);});
            Main.Click("Arrange",()=>Arrange(false,demo && panes.Any(p=>p.Demo)));
            Main.Click("SetTime",SetTime);Main.Click("Plan",Intervention);
            Main.Click("Choice",Preferences);
            Main.Click("RetryRate",EditRetryInterval);
            Main.Click("News",()=>Ui.Browse(Routes.News));
            Main.Click("Developer",()=>Ui.Browse(Routes.Developer));
            Main.Click("Guide",Guide);
            Main.Click("History",History);
            Main.Click("Demo",()=>Begin(true,true));
            Main.Click("Immediate",()=>Begin(false,true));
            Main.Click("Start",()=>{ if(Running)Cancel();else Begin(false,false); });
            Main.Closing+=(o,e)=>{
                if(Running && MessageBox.Show(Main,"退出会停止监测并关闭所有渠道窗口。确认退出？","任务运行中",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){e.Cancel=true;return;}
                quitting=true;timer.Stop();if(schedule!=null)schedule.Canceled=true;
                foreach(var p in panes.ToArray())p.Window.Close();
            };
            Refresh();
            Log(bad?"上次配置读取失败，已采用初始设置。":"请在各自的官方窗口登录。遇到验证时可申请人工介入。");
            timer.Interval=TimeSpan.FromMilliseconds(120);timer.Tick+=(s,e)=>Tick();timer.Start();Tick();
        }
        internal void Log(string msg) {
            string time=Clock.Now.ToString("HH:mm:ss");
            logs.Insert(0,time+"  "+msg);if(logs.Count>250)logs.RemoveAt(logs.Count-1);
            Main.T("LogTime").Text=time;Main.T("Last").Text=msg;Main.T("Last").ToolTip=msg;
        }
        private void Save() {
            try {Config.Save(configFile);}catch {Log("设置仅在本次运行中生效，无法写入本机配置。");}
        }
        private void Ring() {
            if(Config.Sound && (Clock.Now-lastSound).TotalSeconds>1) {lastSound=Clock.Now;SystemSounds.Exclamation.Play();}
        }
        private void State(Site s,string text,string color="#72849A") {
            var card=cards[s];
            var alert=panes.FirstOrDefault(x=>x.Site==s && x.Hold);
            var payment=panes.FirstOrDefault(p=>p.Site==s && p.Pending);
            if(payment!=null){text=(payment.Demo?"演练 · ":"")+(payment.Plan?.Label()??"本场")+"待付款 · 点击查看";color="#DC660B";}
            else if(alert!=null){text=Pane.Describe(alert.Kind)+" · 点击处理";color="#BF6811";}
            card.T("Status").Text=text;card.T("Status").ToolTip=text+"（点击查看窗口）";
            card.N<Ellipse>("Signal").Fill=Ui.Color(color);
        }
        private void DefaultState(Site s) {
            if(s==Site.Cpp)State(s,"CP33 活动页已配置","#079981");
            else if(Config.Bili=="")State(s,"待设置 CP33 详情链接","#DD9422");
            else State(s,"已配置项目 "+new Uri(Config.Bili).Query.Substring(4),"#079981");
        }
        private void Refresh() {
            int n=Enabled.Count();
            Main.T("Count").Text=n+" / 2 已启用";
            foreach(var s in sites){
                var card=cards[s];card.C("Use").IsEnabled=!Running;
                card.B("Edit").IsEnabled=!Running;
                card.B("Edit").Content=s==Site.Cpp?"查看链接":Config.Bili.Length==0?"设置链接":"修改链接";
                card.B("Open").Content=s==Site.Bili && Config.Bili==""?"查找 CP33":"打开活动";
                card.Opacity=Config.Enabled(s)?1:.72;
            }
            Main.B("Choice").Content=PlanSummary();
            ShowRetryInterval();
            Main.B("SetTime").Content=Sale.HasValue?Config.Sale+"   修改":"设置开票时间";
            UpdateRequests();
            foreach(string k in new[]{"Auto","Retry","SetTime","Choice"})Main.N<Control>(k).IsEnabled=!Running;
            Main.B("Start").Content=Running?"停止任务":"启动定时任务";
            Main.B("Start").Background=Ui.Color(Running?"#B14841":"#007B6B");
            Main.B("BothLogin").IsEnabled=n>0;
            Main.B("Demo").IsEnabled=Main.B("Immediate").IsEnabled=!Running&&n>0;
            Main.B("Start").IsEnabled=Running || n>0;
            if(!Running) {
                Main.T("Phase").Text=n==0?"请选择购票渠道":Sale.HasValue?"尚未启动定时任务":"准备购票";
                Main.T("Hint").Text=n==0?"打开任一渠道右上角的开关。":
                 (Config.BiliOn && Config.Bili=="")?"会员购尚未绑定活动。可先查找 CP33，再将详情页设为目标。":
                  "请提前登录并核对实名信息，保持本机运行。";
            }
        }
        private void FocusSite(Site s){
            var p=panes.FirstOrDefault(x=>x.Site==s&&x.Pending)??panes.FirstOrDefault(x=>x.Site==s&&x.Hold)??panes.LastOrDefault(x=>x.Site==s);
            if(p!=null)p.Window.Front();else OpenEvent(s,true);
        }
        private Pane Find(Site s,bool login,bool demo=false) => panes.FirstOrDefault(p=>p.Site==s && p.Demo==demo && p.Login==login && !p.Closed);
        private Pane FindSession(Site s,bool practice,string day) {
            var options=panes.Where(p=>p.Site==s && !p.Login && !p.Closed && p.Demo==practice && !p.Pending && !p.CompletedPayment);
            return options.FirstOrDefault(p=>p.Plan?.Day==day)??options.FirstOrDefault(p=>p.Plan==null);
        }
        private Pane NewPane(Site s,bool login,bool demo,string dest,SessionPlan plan=null){
            var p=new Pane(this,s,login,demo,dest,System.IO.Path.Combine(folder,demo?"Practice":"Profiles",s.ToString()));
            p.SetPlan(plan);
            panes.Add(p);p.Window.Show();
            Log(p.Display+(demo?" 已打开离线演练。":login?" 已打开独立登录窗口。":" 已打开官方页面。"));
            return p;
        }
        private void OpenLogin(Site s){
            var p=Find(s,true)??NewPane(s,true,false,s.Login());
            p.Window.Front();
        }
        internal Pane OpenEvent(Site s,bool front,bool demo=false,SessionPlan plan=null) {
            var p=plan==null?Find(s,false,demo):FindSession(s,demo,plan.Day);
            string url=Config.Address(s);
            if(p==null)p=NewPane(s,false,demo,url,plan);
            else if(plan!=null) p.SetPlan(plan);
            else if(p.Pending){p.Window.Front();return p;}
            else if(!demo && !Running && front && !p.Hold && p.Ready && p.Loaded && s.Detail(p.Source)!=url && url!=Routes.Mall) {
                if(MessageBox.Show(p.Window,"当前窗口已离开目标活动。回到活动页可能会中断当前流程，是否返回？","打开活动",MessageBoxButton.YesNo)==MessageBoxResult.Yes)p.Navigate(url);
            }
            if(front)p.Window.Front();return p;
        }
        internal void Closed(Pane p){
            panes.Remove(p);
            if(quitting)return;
            UpdateRequests();
            if(RunFor(p)!=null)PaintRun(RunFor(p));
            if(!p.Login && Matching(p))StopWindow(p,"窗口已关闭");
            else if(!Running)DefaultState(p.Site);
        }
        internal void ReportFailure(Pane p,string msg){
            if(Matching(p))StopWindow(p,msg);
            else {State(p.Site,msg,"#BC5337");Log(p.Site.Label()+" · "+msg);}
        }
        internal void Interact(Pane p) {
            if(Matching(p))StopWindow(p,"已转为手动操作");
        }
        internal void Notify(Pane p,string kind,bool initial) {
            if(quitting)return;
            State(p.Site,kind,"#D78A23");
            UpdateRequests();
            if(RunFor(p)!=null)PaintRun(RunFor(p));
            Log(p.Display+" · "+kind+"，请到原窗口处理。");Ring();
            if(initial)p.Window.Front();
        }
        internal void Resolved(Pane p,bool resume) {
            UpdateRequests();
            var run=RunFor(p);
            if(run!=null)PaintRun(run);
            if(Active(run)) {
                if(resume){Report(run,"正在重新检查");run.Last="";run.RetryClock.Reset();run.CheckAfter=Clock.Now;}
                else Finish(run,"已转为手动操作");
            }else if(!Running)DefaultState(p.Site);
            else if(p.Login)State(p.Site,"登录窗口已处理");
            Log(p.Display+(resume?" · 已重新检查，请以平台结果为准。":" · 接下来请手动操作。"));
        }
        private void Arrange(bool logins,bool demoOnly=false) {
#if TESTS
            if (demoOnly) return;
#endif
            var windows=panes.Where(p=>!p.Closed && p.Login==logins && (demoOnly?p.Demo:!p.Demo)).ToList();
            if(!logins && runs.Any(r=>r.Page!=null && !r.Page.Closed && r.Page.Demo==demoOnly))
                windows=runs.Select(r=>r.Page).Where(p=>p!=null&&!p.Closed && p.Demo==demoOnly).Distinct().ToList();
            if(!windows.Any()&&!logins&&!demoOnly)windows=panes.Where(x=>!x.Closed).ToList();
            if(windows.Count==0){ Log("请先打开登录窗口或活动页。");return; }
            var r=SystemParameters.WorkArea;
            int count=windows.Count,columns=Math.Min(2,count), rows=(count+columns-1)/columns;
            double dx=Math.Max(0,(r.Width-Math.Max(425,r.Width/columns))/Math.Max(1,columns-1));
            double dy=Math.Max(0,(r.Height-Math.Max(390,r.Height/rows))/Math.Max(1,rows-1));
            for(int i=0;i<count;i++) {
                var w=windows[i].Window;
                w.WindowState=WindowState.Normal;w.Width=r.Width/columns;w.Height=r.Height/rows;
                w.Left=r.Left+(i%columns)*dx;w.Top=r.Top+(i/columns)*dy;w.Front();
            }
        }
    }
}
