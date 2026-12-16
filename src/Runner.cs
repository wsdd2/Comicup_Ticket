using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Cp33 {
    internal sealed partial class Desk {
        private sealed class Run {
            public Site Site;
            public SessionPlan Plan;
            public Pane Page;
            public Button Badge;
            public bool Done,Busy,Day,Tier,Fired,Reloaded;
            public DateTimeOffset Opened,CheckAfter,RefreshAt;
            public readonly System.Diagnostics.Stopwatch RetryClock=new System.Diagnostics.Stopwatch();
            public string Last="",Status="等待启动",Color="#087F71";
            public int Adjustments;
            public string Name=>Plan.Name(Site);
        }
        private readonly List<Run> runs=new List<Run>();
        private Schedule schedule;
        private bool demo,scheduled;
        internal bool Running=>schedule!=null && !schedule.Canceled;
        private Run RunFor(Pane p)=>p==null?null:runs.FirstOrDefault(r=>r.Page==p);
        private bool Active(Run r)=>Running && r!=null && !r.Done && runs.Contains(r);
        private bool Matching(Pane p)=>Active(RunFor(p));
        internal void StopWindow(Pane p,string msg)=>Finish(RunFor(p),msg);
        private bool HasPending(bool practice,string day=null)=>panes.Any(p=>p.Demo==practice && !p.Closed &&
            p.Pending && (day==null || p.Plan==null || p.OrderDay=="" || day=="" || p.OrderDay==day));
        private void PaintRun(Run run){
            var page=run.Page;
            bool closed=page!=null && page.Closed;
            bool pay=!closed && page?.Pending==true;
            bool pause=!closed && page?.Hold==true;
            string status=closed?"窗口已关闭":pay?"待付款 · 查看订单":pause?"等待人工处理":run.Status;
            var b=run.Badge;
            var name=(demo?"演练  ·  ":"")+run.Name;
            string compact=status=="已点击购票入口，请核对后继续"?"已进入选票流程":
                status=="同场已有待付款订单，已停止"?"同场待付，已停止":
                status=="已标出购票入口，请手动点击"?"点击查看购票入口":status;
            b.Content=new TextBlock{Text=name+"   /   "+compact,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=377};
            b.ToolTip=name+" · "+status;
            b.IsEnabled=page!=null&&!closed;
            b.Foreground=Ui.Color(pay?"#963F12":pause?"#A25912":run.Color);
            b.Background=Ui.Color(pay?"#FFE4B9":pause?"#FFF5DE":"#FFFFFF");
        }
        private void ShowTasks(){
            var bar=Main.N<UniformGrid>("Tasks");bar.Children.Clear();
            bar.Columns=Math.Min(2,Math.Max(1,runs.Count));
            bar.Visibility=runs.Count==0?Visibility.Collapsed:Visibility.Visible;
            if(runs.Count>0 && Main.WindowState==WindowState.Normal) {
                double target= Math.Min(runs.Count>2?884:842,SystemParameters.WorkArea.Height-8);
                if(Main.Height<target){
                    if(Main.Top>=SystemParameters.WorkArea.Top-5)
                        Main.Top=Math.Max(SystemParameters.WorkArea.Top,Math.Min(Main.Top,SystemParameters.WorkArea.Bottom-target));
                    Main.Height=target;
                }
            }
            foreach(var r in runs) {
                r.Badge=Ui.Button("",()=>{if(r.Page!=null&&!r.Page.Closed)r.Page.Window.Front();});
                r.Badge.Margin=new Thickness(4,3,4,3);r.Badge.Height=34;
                r.Badge.Padding=new Thickness(5,0,5,0);r.Badge.FontSize=13;
                bar.Children.Add(r.Badge);PaintRun(r);
            }
        }
        private void Report(Run r,string message,string color="#00796A"){
            r.Status=message;r.Color=color;PaintRun(r);
            var group=runs.Where(x=>x.Site==r.Site).ToList();
            int left=group.Count(x=>!x.Done);
            State(r.Site,group.Count==1?message:(left==0?"各场已结束，请查看窗口":left+" / "+group.Count+" 场监测中"),color);
        }
        internal void Begin(bool practice,bool now) {
            if(Running||!Enabled.Any())return;
            if(!now && (!Sale.HasValue||Sale.Value<=Clock.Now)) {
                if(!SetTimeDialog()||!Sale.HasValue||Sale.Value<=Clock.Now)return;
            }
            if(!practice && Config.BiliOn && Config.Bili=="") {
                if(MessageBox.Show(Main,"会员购还没有 CP33 详情链接，只会打开一个搜索窗口，不会在首页自动选票。\n\n继续启动已配置的渠道？","会员购待配置",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
            }
            if(practice) foreach(var p in panes.Where(p=>p.Demo).ToArray())p.Window.Close();
            var plans=Config.Plans();
            if(!SessionPlan.Valid(plans)){Log("请重新设置场次与票种。");return;}
            runs.Clear();demo=practice;scheduled=!now;
            foreach(var plan in plans)foreach(var site in Enabled) {
                bool search=!practice && site==Site.Bili && Config.Bili=="";
                if(search && runs.Any(r=>r.Site==site))continue;
                if(HasPending(practice,plan.Day)){Log(plan.Label()+" 已有待付款订单，跳过该场。");continue;}
                runs.Add(new Run{Site=site,Plan=plan});
            }
            ShowTasks();
            if(runs.Count==0){Log("请先处理待付款订单，避免同一场次重复购买。");return;}
            schedule=new Schedule {Target=practice?Clock.Now.AddSeconds(8):now?Clock.Now:Sale.Value};
            foreach(var r in runs) {
                var open=FindSession(r.Site,practice,r.Plan.Day);
                if(open!=null && open.Loaded && !open.Hold && !open.Pending && r.Site.Detail(open.Source)==Config.Address(r.Site))open.Touched=false;
                Report(r,practice?"离线演练准备中":"等待启动");
            }
            Refresh();
            Main.Dispatcher.BeginInvoke(new Action(()=>{if(Running)Main.B("Start").BringIntoView();}),System.Windows.Threading.DispatcherPriority.Loaded);
            Main.T("Phase").Text=practice?"8 秒离线演练":now?"正在打开活动页":"定时任务已启动";
            Main.T("Hint").Text=practice?"本地模拟页面可测试验证、选票和待付款弹窗。":"开票前 60 秒打开页面。请保持电脑唤醒，勿关闭程序。";
            if(!practice && Enabled.Any(s=>!Matches(s,CountFor(s))))Main.T("Hint").Text="部分渠道尚未核对登录或人数，仅提示入口。可点「检查购票人」。";
            Log(practice?"开始离线演练。":now?"立即监测已启动。":"开票时间已设为 "+Config.Sale+"（北京时间）。");
            Tick();
        }
        internal void Cancel(){
            if(!Running)return;
            schedule.Canceled=true;
            foreach(var r in runs.Where(x=>!x.Done)){
                r.Done=true;Report(r,"已停止","#657888");
                if(r.Page!=null&&!r.Page.Hold)r.Page.Note("已停止监测，后续由你手动操作。");
            }
            Refresh();Log("任务已停止。保留已打开窗口及待付款提醒。");
        }
        private void Finish(Run r,string msg,string color="#AA631C"){
            if(!Active(r))return;
            r.Done=true;Report(r,msg,color);
            if(r.Page!=null && !r.Page.Hold && !r.Page.Pending)r.Page.Note(msg);
            Log(r.Name+" · "+msg);
            if(runs.All(x=>x.Done)){
                schedule.Canceled=true;Refresh();
                Main.T("Phase").Text=demo?"离线演练结束":"本轮选票已结束";
                Main.T("Hint").Text=demo?"点击模拟页上的「模拟提交订单」可继续测试待付款弹窗。":"请在官网核对并提交订单。保留窗口可接收待付款提醒。";
            }
        }
        private void OpenAll() {
            var current=schedule;
            foreach(var r in runs.ToArray()) {
                var s=r.Site;
                if(!Active(r)||schedule!=current||r.Page!=null)continue;
                try {
                    if(HasPending(demo,r.Plan.Day)){Finish(r,"同场已有待付款订单");continue;}
                    r.Opened=Clock.Now;r.RefreshAt=r.Opened.AddSeconds(60);
                    r.Page=OpenEvent(s,false,demo,r.Plan);
                    if(!demo && s==Site.Bili && Config.Bili==""){
                        if(!r.Page.Touched&&!r.Page.Hold)r.Page.Search();
                        Finish(r,"仅搜索，请设置详情链接");continue;
                    }
                    if(scheduled && r.Page.Touched) {Finish(r,"保留当前操作，请手动继续");continue;}
                    if(r.Page.Failed){Finish(r,"页面未加载，请手动检查");continue;}
                    r.Page.Touched=false;Report(r,"正在加载活动页");
                } catch {Finish(r,"无法打开窗口，请检查 WebView2");}
            }
            if(!HasPending(demo)&&!panes.Any(x=>x.Hold)&&runs.Count(r=>r.Page!=null && !r.Page.Touched)>=2)Arrange(false,demo);
        }
        // Keep the countdown timer quiet between attempts, but wake it at the
        // next per-window deadline even when the setting is below 120 ms.
        private void ScheduleNextTick(){
            if(quitting)return;
            long delay=120;
            if(Running && schedule.Fired){
                foreach(var r in runs){
                    if(r.Done||r.Busy||!r.RetryClock.IsRunning||r.Page==null||r.Page.Hold||!r.Page.Loaded)continue;
                    long left=Config.RetryIntervalMs-r.RetryClock.ElapsedMilliseconds;
                    if(left>0)delay=Math.Min(delay,left);
                }
            }
            var interval=TimeSpan.FromMilliseconds(delay);
            if(timer.Interval!=interval)timer.Interval=interval;
        }
        private void Tick(){
            ProcessTick();
            ScheduleNextTick();
        }
        private void ProcessTick(){
            if(quitting)return;
            var now=Clock.Now;
            Main.T("Clock").Text=now.ToString("HH:mm:ss");
            var date=Running?(DateTimeOffset?)schedule.Target:Sale;
            var span=date.HasValue?date.Value-now:TimeSpan.Zero;
            Main.T("Countdown").Text=date.HasValue?Clock.Display(span):"--:--:--";
            Main.T("Days").Text=span.TotalSeconds>0 && Math.Ceiling(span.TotalSeconds)>=86400?
                "  ·  还剩 "+(int)(Math.Ceiling(span.TotalSeconds)/86400)+" 天":"";
            Main.T("CountdownLabel").Text=Running && demo?"离线演练":Running&&schedule.Fired?"监测进行中":
               date.HasValue&&span<=TimeSpan.Zero?"设置的时间已到":"开票倒计时";
            if(!Running)return;
            var moment=schedule.Check(now);
            if(moment==Moment.Missed) {
                foreach(var r in runs){r.Done=true;Report(r,"已错过定时任务","#AA631C");}
                Refresh();Log("电脑恢复时已超过开票时间 2 分钟，未触发自动操作。请按「立即监测」。");return;
            }
            if(moment==Moment.Prepare||moment==Moment.Fire){
                OpenAll();if(!Running)return;
                if(moment==Moment.Fire) {
                    Main.T("Phase").Text=demo?"演练触发":"正在监测购票入口";
                    Main.T("Hint").Text="如有验证，请到提示窗口处理。手动操作网页时，当前场次窗口停止自动操作。";
                    Log(demo?"演练倒计时结束。":"已到启动时间，正在各渠道并行检查。");Ring();
                }
            }
            if(!schedule.Fired)return;
            if((now-schedule.Target).TotalMinutes>=30) {
                foreach(var r in runs.ToArray())Finish(r,"本轮 30 分钟监测已结束");return;
            }
            foreach(var run in runs.ToArray()) {
                var p=run.Page;
                if(run.Done||run.Busy||p==null||p.Closed||p.Hold||now<run.CheckAfter)continue;
                if(!demo && Find(p.Site,true)?.Hold==true)continue;
                if(HasPending(demo,run.Plan.Day)){Finish(run,"同场已有待付款订单");continue;}
                if(p.Touched){Finish(run,"已转为手动操作");continue;}
                if(run.RetryClock.IsRunning && run.RetryClock.ElapsedMilliseconds<Config.RetryIntervalMs)continue;
                if(!p.Loaded){
                    var from=p.Navigated>run.Opened?p.Navigated:run.Opened;
                    if((now-from).TotalSeconds>35)Finish(run,"网页加载超时，请手动检查");continue;
                }
                Check(run);
            }
        }
        internal static bool ReloadAllowed(bool demo,bool first,bool sold,bool waiting,bool retry,bool interval,bool touched) =>
            !demo&&!touched && ((first && waiting) || (sold && retry && interval));
        private void ShowWaiting(Run run,string code,bool changed=false) {
            if(!changed && run.Last==code)return;
            run.Last=code;
            string period=RetryInterval.Seconds(Config.RetryIntervalMs)+" 秒重试";
            string msg=code=="unknown"?"正在核对活动名称":code=="sold"?"暂时缺票 · "+period:
                code=="presale"?"等待开售 · "+period:"监测中 · "+period;
            Report(run,msg,"#008D79");
            run.Page.Note(msg);
            if(!changed)Log(run.Name+" · "+msg);
        }
        private async void Check(Run run) {
            var page=run.Page;var s=page.Site;int rev=page.Revision;run.Busy=true;
            try {
                if(!demo && s.Detail(page.Source)!=Config.Address(s)) {
                    Finish(run,"当前非目标详情页，请手动核对");return;
                }
                if(!run.Fired) {
                    run.Fired=true;
                    if(demo)await page.Browser.ExecuteScriptAsync("window.openDemo()");
                    if(!Active(run)||page.Hold||page.Touched)return;
                    Report(run,"正在识别购票入口","#087F71");
                }
                // Start-to-start timing on the loaded document. Busy prevents overlapping work.
                run.RetryClock.Restart();
                var code=await page.Inspect(Config,run.Day,run.Tier,true,run.Plan);
                if(!Active(run)||page.Hold||page.Touched)return;
                if(rev!=page.Revision) {
                    // Never replay an entry click when the platform redirects before script completion.
                    if(code=="entered")Finish(run,"已进入选票流程，请手动继续","#007968");
                    return;
                }
                var now=Clock.Now;
                if(code.StartsWith("verify-")){page.Request(code.Substring(7));return;}
                if(code=="adjusted"){
                    if(++run.Adjustments>99){Finish(run,"无法确认张数，请手动检查");return;}
                    run.Last="";
                    run.RetryClock.Reset();
                    run.CheckAfter=now.AddMilliseconds(500);Report(run,"正在同步票数与人数");return;
                }
                if(code=="precheck"||code=="quantity"){
                    Finish(run,code=="precheck"?"请先登录并核对购票人数与张数":"请在平台核对票数，已停止自动操作");
                    Ring();if(!HasPending(demo))page.Window.Front();return;
                }
                if(code=="pickedDay"||code=="pickedTier"){
                    if(code=="pickedDay")run.Day=true;else run.Tier=true;
                    run.Last="";
                    Log(run.Name+(code=="pickedDay"?" · 已尝试选择场次。":" · 已尝试选择票档。"));
                    run.RetryClock.Reset();
                    run.CheckAfter=now.AddMilliseconds(450);return;
                }
                if(code=="gate"){page.Request("unknown");return;}
                if(code=="busy" || code=="manual" || code=="changed" || code=="app" ||
                   code=="ready" || code=="entered" || code=="review" || code=="ambiguous") {
                    string message=code=="busy"?"平台繁忙，已停止刷新":code=="manual"?"请在原窗口手动继续":
                        code=="changed"?"页面已跳转，请手动核对":code=="app"?"请使用官方 App 购票":
                        code=="ready"?"已标出购票入口，请手动点击":code=="entered"?"已点击购票入口，请核对后继续":
                        code=="review"?"请手动核对场次和票档":"检测到多个入口，请手动选择";
                    Finish(run,message);
                    if(code=="ready"||code=="entered")Report(run,message,"#009B76");
                    if(!panes.Any(p=>p.Hold||p.Pending))page.Window.Front();
                    Ring();return;
                }
                bool first=scheduled && !run.Reloaded && page.Navigated<schedule.Target && (now-schedule.Target).TotalSeconds<4;
                if(ReloadAllowed(demo,first,code=="sold",code=="presale",Config.Refresh,now>=run.RefreshAt,page.Touched)){
                    run.Last="";
                    run.RetryClock.Reset();
                    run.Reloaded=true;run.Day=run.Tier=false;run.RefreshAt=now.AddSeconds(60);page.Reload();Log(run.Name+" · 已刷新活动页。");return;
                }
                if(code=="unknown" && (now-page.Navigated).TotalSeconds>12) {
                    Finish(run,"无法确认 CP33 标题，请手动核对");return;
                }
                ShowWaiting(run,code);
            }catch(Exception) {
                if(Active(run)&&rev==page.Revision)Finish(run,"页面识别失败，请手动操作");
            }finally{run.Busy=false;ScheduleNextTick();}
        }
    }
}
