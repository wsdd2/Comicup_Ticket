using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Cp33 {
    internal sealed partial class Desk {
        private sealed class Run {
            public Pane Page;
            public bool Done,Busy,Day,Tier,Fired,Reloaded;
            public DateTimeOffset Opened,CheckAfter,RefreshAt;
            public string Last="";
            public int Adjustments;
        }
        private readonly Dictionary<Site,Run> runs=new Dictionary<Site,Run>();
        private Schedule schedule;
        private bool demo,scheduled;
        internal bool Running=>schedule!=null && !schedule.Canceled;
        private bool Matching(Pane page) => Running && runs.TryGetValue(page.Site,out var r) && !r.Done && r.Page==page;
        internal void Begin(bool practice,bool now) {
            if(Running||!Enabled.Any())return;
            if(!now && (!Sale.HasValue||Sale.Value<=Clock.Now)) {
                if(!SetTimeDialog()||!Sale.HasValue||Sale.Value<=Clock.Now)return;
            }
            if(!practice && Config.BiliOn && Config.Bili=="") {
                if(MessageBox.Show(Main,"会员购还没有 CP33 详情链接，只会打开搜索入口，不会在首页自动选票。\n\n继续启动已配置的渠道？","会员购待配置",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
            }
            if(practice) foreach(var p in panes.Where(p=>p.Demo).ToArray())p.Window.Close();
            runs.Clear();demo=practice;scheduled=!now;
            schedule=new Schedule {Target=practice?Clock.Now.AddSeconds(8):now?Clock.Now:Sale.Value};
            foreach(var s in Enabled) {
                runs[s]=new Run();
                var open=Find(s,false);
                if(!practice && open!=null && open.Loaded && !open.Hold && s.Detail(open.Source)==Config.Address(s))open.Touched=false;
                State(s,practice?"离线演练准备中":"等待启动","#05796E");
            }
            Refresh();
            Main.T("Phase").Text=practice?"8 秒离线演练":now?"正在打开活动页":"定时任务已启动";
            Main.T("Hint").Text=practice?"只使用本地模拟页面。可测试验证提醒和人工介入。":"开票前 60 秒打开页面。请保持电脑唤醒，勿关闭程序。";
            if(!practice && Enabled.Any(s=>!Matches(s,CountFor(s))))Main.T("Hint").Text="部分渠道尚未核对登录或人数，仅提示入口。可随时点「检查购票人」。";
            Log(practice?"开始离线演练，请关注两个模拟窗口。":now?"立即监测已启动。":"开票时间已设为 "+Config.Sale+"（北京时间）。");
            Tick();
        }
        internal void Cancel(){
            if(!Running)return;
            schedule.Canceled=true;
            foreach(var item in runs) {
                var r=item.Value;
                if(!r.Done){r.Done=true;State(item.Key,"已停止");if(r.Page!=null&&!r.Page.Hold)r.Page.Note("已停止监测，后续由你手动操作。");}
            }
            Refresh();Log("任务已停止，已打开的网页不会被刷新或关闭。");
        }
        internal void EndSite(Site s,string msg){
            if(!Running||!runs.TryGetValue(s,out var run)||run.Done)return;
            run.Done=true;
            State(s,msg,"#BC741E");
            if(run.Page!=null&&!run.Page.Hold)run.Page.Note(msg);
            Log(s.Label()+" · "+msg);
            if(runs.Values.All(r=>r.Done)){
                schedule.Canceled=true;Refresh();
                Main.T("Phase").Text=demo?"离线演练结束":"本轮监测已结束";
                Main.T("Hint").Text=demo?"可在演练窗口继续测试各类验证，关闭后即可开始正式任务。":"查看渠道状态。后续选票、确认和支付请在平台内完成。";
            }
        }
        private void OpenAll() {
            var current=schedule;
            foreach(var pair in runs.ToArray()) {
                var s=pair.Key;var r=pair.Value;
                if(!Running||schedule!=current||r.Done||r.Page!=null)continue;
                try {
                    r.Opened=Clock.Now;r.RefreshAt=r.Opened.AddSeconds(60);
                    r.Page=OpenEvent(s,false,demo);
                    if(!demo && s==Site.Bili && Config.Bili==""){
                        if(!r.Page.Touched&&!r.Page.Hold)r.Page.Search();
                        EndSite(s,"仅搜索，请设置详情链接");continue;
                    }
                    if(scheduled && r.Page.Touched) {EndSite(s,"保留当前操作，请手动继续");continue;}
                    if(r.Page.Failed){EndSite(s,"页面未加载，请手动检查");continue;}
                    r.Page.Touched=false;State(s,"正在加载活动页","#048B78");
                } catch {EndSite(s,"无法打开窗口，请检查 WebView2");}
            }
            if((demo||panes.All(x=>!x.Hold))&&runs.Values.Count(r=>r.Page!=null && !r.Page.Touched)>=2)Arrange(false,demo);
        }
        private void Tick(){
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
                foreach(var s in Enabled)State(s,"已错过定时任务");
                Refresh();Log("电脑恢复时已超过开票时间 2 分钟，未触发自动操作。请按「立即监测」。");return;
            }
            if(moment==Moment.Prepare||moment==Moment.Fire){
                OpenAll();if(!Running)return;
                if(moment==Moment.Fire) {
                    Main.T("Phase").Text=demo?"演练触发":"正在监测购票入口";
                    Main.T("Hint").Text="如有验证，请到提示窗口处理。手动操作网页时，该渠道自动停止。";
                    Log(demo?"演练倒计时结束。":"已到启动时间，正在各渠道并行检查。");Ring();
                }
            }
            if(!schedule.Fired)return;
            if((now-schedule.Target).TotalMinutes>=30) {
                foreach(var s in runs.Keys.ToArray())EndSite(s,"本轮 30 分钟监测已结束");return;
            }
            foreach(var run in runs.Values.ToArray()) {
                var p=run.Page;
                if(run.Done||run.Busy||p==null||p.Closed||p.Hold||now<run.CheckAfter)continue;
                if(!demo && Find(p.Site,true)?.Hold==true)continue;
                if(p.Touched){EndSite(p.Site,"已转为手动操作");continue;}
                if(!p.Loaded){
                    var from=p.Navigated>run.Opened?p.Navigated:run.Opened;
                    if((now-from).TotalSeconds>35)EndSite(p.Site,"网页加载超时，请手动检查");continue;
                }
                Check(run);
            }
        }
        internal static bool ReloadAllowed(bool demo,bool first,bool sold,bool waiting,bool retry,bool interval,bool touched) =>
            !demo&&!touched && ((first && waiting) || (sold && retry && interval));
        private async void Check(Run run) {
            var page=run.Page;var s=page.Site;int rev=page.Revision;run.Busy=true;
            try {
                if(!demo && s.Detail(page.Source)!=Config.Address(s)) {
                    EndSite(s,"当前非目标详情页，请手动核对");return;
                }
                if(!run.Fired) {
                    run.Fired=true;
                    if(demo)await page.Browser.ExecuteScriptAsync("window.openDemo()");
                    if(!Matching(page)||page.Hold||page.Touched)return;
                    State(s,"正在识别购票入口","#087F71");
                }
                var code=await page.Inspect(Config,run.Day,run.Tier);
                if(!Matching(page)||runs[s]!=run||page.Hold||page.Touched||rev!=page.Revision)return;
                var now=Clock.Now;
                run.CheckAfter=now.AddMilliseconds((now-schedule.Target).TotalSeconds<20?370:1200);
                if(code.StartsWith("verify-")){page.Request(code.Substring(7));return;}
                if(code=="adjusted"){
                    if(++run.Adjustments>99){EndSite(s,"无法确认张数，请手动检查");return;}
                    run.CheckAfter=now.AddMilliseconds(500);State(s,"正在同步票数与人数");return;
                }
                if(code=="precheck"||code=="quantity"){
                    EndSite(s,code=="precheck"?"请先登录并核对购票人数与张数":"请在平台核对票数，已停止自动操作");
                    Ring();page.Window.Front();return;
                }
                if(code=="pickedDay"||code=="pickedTier"){
                    if(code=="pickedDay")run.Day=true;else run.Tier=true;
                    Log(s.Label()+(code=="pickedDay"?" · 已尝试选择场次。":" · 已尝试选择票档。"));
                    run.CheckAfter=now.AddMilliseconds(450);return;
                }
                if(code=="gate"){page.Request("unknown");return;}
                if(code=="busy" || code=="manual" || code=="changed" || code=="app" ||
                   code=="ready" || code=="entered" || code=="review" || code=="ambiguous") {
                    string message=code=="busy"?"平台繁忙，已停止刷新":code=="manual"?"请在原窗口手动继续":
                        code=="changed"?"页面已跳转，请手动核对":code=="app"?"请使用官方 App 购票":
                        code=="ready"?"已标出购票入口，请手动点击":code=="entered"?"已点击购票入口，请核对后继续":
                        code=="review"?"请手动核对场次和票档":"检测到多个入口，请手动选择";
                    EndSite(s,message);
                    if(code=="ready"||code=="entered")State(s,message,"#009B76");
                    if(!panes.Any(p=>p.Hold))page.Window.Front();
                    Ring();return;
                }
                bool first=scheduled && !run.Reloaded && page.Navigated<schedule.Target && (now-schedule.Target).TotalSeconds<4;
                if(ReloadAllowed(demo,first,code=="sold",code=="presale",Config.Refresh,now>=run.RefreshAt,page.Touched)){
                    run.Reloaded=true;run.RefreshAt=now.AddSeconds(60);page.Reload();Log(s.Label()+" · 已刷新活动页。");return;
                }
                if(code=="unknown" && (now-page.Navigated).TotalSeconds>12) {
                    EndSite(s,"无法确认 CP33 标题，请手动核对");return;
                }
                string msg=code=="unknown"?"正在核对活动名称":code=="sold"?(Config.Refresh?"暂时缺票 · 每 60 秒检查":"暂时缺票 · 监听页面变化"):
                    code=="presale"?"等待开售 · 监听页面变化":"监测中 · 等待可用购票入口";
                if(run.Last!=msg){run.Last=msg;State(s,msg,"#008D79");page.Note(msg);Log(s.Label()+" · "+msg);}
            }catch(Exception) {
                if(Matching(page)&&runs[s]==run&&rev==page.Revision)EndSite(s,"页面识别失败，请手动操作");
            }finally{run.Busy=false;}
        }
    }
}
