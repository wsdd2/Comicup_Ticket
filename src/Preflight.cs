using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Cp33 {
    internal class Snapshot {
        public int login {get;set;}
        public int people {get;set;}=-1;
        public int total {get;set;}=-1;
        public int selected {get;set;}=-1;
        public string[] tiers {get;set;}=new string[0];
    }
    internal sealed partial class Pane {
        private static readonly string account=Pack.Read("Account.js"),loginUi=Pack.Read("Login.js");
        public async Task<Snapshot> Probe(){
            if(!Loaded||Closed||!Ready||(!Demo && !Site.Official(Source)))return null;
            int revision=Revision;
            try {
                var value=await Browser.ExecuteScriptAsync(account);
                if(Closed||revision!=Revision)return null;
                return Pack.Json.Deserialize<Snapshot>(value);
            }catch{return null;}
        }
        internal Task<string> Modes()=>Browser.ExecuteScriptAsync(loginUi.Replace("/*MODE*/","'info'"));
        private async void SwitchLogin(string mode){
            string label=mode=="qr"?"扫码登录":"短信登录";
            if(!Ready||!Loaded){Note("请等待登录页加载完成。");return;}
            if(!Login||Demo||!Site.Official(Source))return;
            if(Hold && Kind!="sms" && Kind!="unknown"){Note("请先在官网处理当前验证。");return;}
            try {
                var response=await Browser.ExecuteScriptAsync(loginUi.Replace("/*MODE*/",Pack.Json.Serialize(mode)));
                switch(Pack.Json.Deserialize<string>(response)){
                    case "signed":Note("页面显示已登录，可检查购票人。");break;
                    case "ready":case "switched":Note(mode=="qr"?"请使用官方 App 扫描网页登录二维码。":"请在官网页面输入手机号、获取并填写验证码。");break;
                    case "opened":Note("已尝试打开登录框，请在官网选择"+label+"，或再点一次顶部按钮。");break;
                    default:Note("当前页面未识别到"+label+"。请查看官网登录框，或改用官网支持的方式。");break;
                }
            }catch{Note("页面正在变化，请在官网登录框内选择登录方式。");}
        }
    }
    internal sealed partial class Desk {
        private class Record {
            public int People=-1;
            public int Login;
            public bool Manual;
            public string[] Tiers=new string[0];
        }
        private readonly Dictionary<Site,Record> checks=new Dictionary<Site,Record>{{Site.Cpp,new Record()},{Site.Bili,new Record()}};
        internal int CountFor(Site s){
            var check=checks[s];
            return check.Login>0 && check.People>0 ? check.People:0;
        }
        private bool Matches(Site site,int count) => count>0&&(site==Site.Cpp || Config.BiliQuantity==0 || Config.BiliQuantity==count);
        private void SyncLabel(Site s) {
            var rec=checks[s];
            var line=cards[s].T("People");
            string label=rec.Login<0?"请先登录":rec.Manual?"本人核对":rec.Login>0?"网页已登录":"登录待核验";
            string amount=rec.People<0?"人数待查":rec.People==0?"未预填购票人":rec.People+" 人";
            if(s==Site.Bili && rec.People>0)amount+=" / "+(Config.BiliQuantity==0?rec.People:Config.BiliQuantity)+" 张";
            if(s==Site.Bili && rec.People>0 && !Matches(s,rec.People))amount+=" · 不匹配";
            line.Text=label+"  ·  "+amount;
            line.Foreground=Ui.Color(Matches(s,rec.People) && rec.Login>0?"#00796A":rec.Login<0||rec.People>=0?"#AF5714":"#617185");
            line.ToolTip=line.Text;
            Main.B("Choice").Content=PlanSummary();
        }
        private string PlanSummary(){
            var plans=Config.Plans();
            string date=plans.Length>1?"12.26 + 12.27 · 双日并行":plans[0].Label();
            bool any=plans.All(v=>v.Cpp=="" && v.Bili=="");
            string quantity=Config.BiliQuantity>0?Config.BiliQuantity+" 张/场":CountFor(Site.Bili)>0?CountFor(Site.Bili)+" 张/场":"按人数";
            return date+"   /   "+(any?"不限票种":"已指定票种")+"   /   B 站 "+quantity+"    编辑";
        }
        internal void ApplySnapshot(Site id,Snapshot data) {
            var rec=checks[id];
            if(data.login<0){rec.People=-1;rec.Manual=false;rec.Login=-1;}
            else {
                if(data.login>0)rec.Login=1;
                if(data.people>=0){rec.People=data.people;rec.Manual=false;}
                if(data.tiers!=null&&data.tiers.Length>0 && id==Site.Bili)rec.Tiers=data.tiers;
            }
            SyncLabel(id);
        }
        internal void ResetCheck(Site site) {
            checks[site]=new Record();SyncLabel(site);
        }
        internal void ResetProfile(Site site){
            foreach(var p in panes.Where(q=>q.Site==site&&!q.Login&&!q.Demo).ToArray())p.Window.Close();
            ResetCheck(site);
        }
        internal async Task RefreshAccount(Pane p) {
            if(p.Demo || p.Closed || !p.Loaded || p.Hold)return;
            var snap=await p.Probe();
            if(snap==null||quitting||p.Closed)return;
            if(!p.Login && p.Site.Detail(p.Source)!=Config.Address(p.Site))snap.tiers=new string[0];
            if(p.Login&&snap.login<0&&checks[p.Site].Login>0 && !p.Window.IsActive)return;
            // A different date may show a different attendee list. Do not silently replace the checked base count.
            if(!p.Login && p.Plan!=null && Config.Plans().Length>1 && snap.login>=0) {
                if(snap.tiers?.Length>0)checks[p.Site].Tiers=snap.tiers;
                return;
            }
            ApplySnapshot(p.Site,snap);
        }
        internal async void Preflight(Site s,Window owner,Pane preferred=null){
            var candidates=panes.Where(p=>!p.Demo && p.Site==s && !p.Closed && p.Loaded && (preferred==null || preferred.Login || p==preferred || p.Login))
              .OrderByDescending(p=>p==preferred).ThenByDescending(p=>!p.Login).ToArray();
            Snapshot observed=null;
            foreach(var item in candidates){
                var snap=await item.Probe();
                if(snap==null)continue;
                if(snap.tiers!=null && snap.tiers.Length>0 && item.Site.Detail(item.Source)==Config.Address(s))checks[s].Tiers=snap.tiers;
                if(observed==null || (observed.people<0 && snap.people>=0) ||
                    (observed.people<0 && observed.login==0 && snap.login!=0))observed=snap;
                if(snap.people>=0)break;
            }
            if(quitting||!owner.IsVisible)return;
            if(observed!=null){
                observed.tiers=new string[0];
                ApplySnapshot(s,observed);
            }
            var record=checks[s];
            var d=new Dialog(owner,s.Label()+"  ·  登录与购票人检查",530);
            d.Say("登录状态由此渠道的独立浏览器资料保留。会话仍有效时，下次可直接使用。不会另外保存账号密码、验证码、姓名或证件号。");
            d.Field("本次核验");
            var info=observed==null?"尚未打开可检查的官网页面。":observed.login<0?"页面提示尚未登录，请先在官方窗口登录。":
                observed.people==0?"当前页面显示没有可用或已选的购票人，需至少 1 人。":
                observed.people>0?(observed.selected>=0?"本次已选 ":"网页显示已预填 ")+observed.people+" 人。"+(observed.total>=0?" 列表共 "+observed.total+" 人。":""):
                "当前网页没有可确认的购票人数。请在官网打开购票人列表或活动预填页后再检查。";
            var valid=observed!=null&&observed.people>0 && observed.login>0;
            d.Add(Ui.Label(info,14,valid?"#007967":"#A05419"));
            if(s==Site.Bili) {
                int n=record.People;
                d.Say("B 站计划票数为"+(Config.BiliQuantity==0?"自动跟随本次可信人数":Config.BiliQuantity+" 张")+"。"+
                   (n>0&&!Matches(s,n)?"当前张数与人数不一致，自动操作已禁用，请到场次与票种调整。":"人数和票数须一致。"));
            }
            var buttons=d.Add(new WrapPanel{Margin=new Thickness(0,8,0,6)});
            buttons.Children.Add(Ui.Button("预登录",()=>{d.View.Close();OpenLogin(s);}));
            buttons.Children.Add(Ui.Button("打开活动页",()=>{d.View.Close();OpenEvent(s,true);}));
            if(record.People!=-1||record.Login!=0)buttons.Children.Add(Ui.Button("重置检查",()=>{d.View.Close();ResetCheck(s);},"Link"));
            if(observed!=null && (observed.people>=0||observed.login<0)){
                d.Say("请先在平台补充、修改或勾选购票人，再重新检查。仅在本次运行中保留人数。");
                d.Show();return;
            }
            d.Field("官网不显示人数时，可由本人核对");
            d.Say("仅当你已在同一平台、同一账号的官方 App 或网页确认登录和本次预填名单时使用。此结果会标记为“本人核对”。");
            var row=d.Add(new WrapPanel{Margin=new Thickness(0,8,0,10)});
            var amount=new TextBox{Text=record.People>0?record.People.ToString():"",MaxLength=2,Width=70};
            row.Children.Add(amount);row.Children.Add(Ui.Label("  位本次购票人"));
            var confirm=d.Add(new CheckBox{Content="已在官方渠道登录，并确认本次预填人数和名单"});
            d.Show(()=>{
                if(!int.TryParse(amount.Text,out int n)||n<1||n>99||confirm.IsChecked!=true){
                    d.Error.Text="请核对至少 1 位购票人并勾选确认。";return false;
                }
                record.People=n;record.Login=1;record.Manual=true;SyncLabel(s);
                Log(s.Label()+" · 已由本人核对人数。"+(Matches(s,n)?"":" 票数不一致，不能自动选票。"));return true;
            },"本人已核对");
        }
        private void UpdateRequests(){
            int count=panes.Count(p=>p.Pending);
            int n=panes.Count(p=>p.Hold);
            if(count>0){
                Main.B("Plan").Content="待付款 "+count+"  ·  验证 "+n+"  ›";
                Main.B("Plan").Foreground=Ui.Color("#A4470D");
                return;
            }
            Main.B("Plan").Content=n>0?"人工介入  ·  "+n+" 个待处理":"验证与人工介入";
            Main.B("Plan").Foreground=Ui.Color(n>0?"#B14D17":"#007568");
        }
        private void Intervention(){
            var d=new Dialog(Main,"待付款与人工介入",570);
            d.Say("字符、滑块、点选或其他验证请在原窗口完成。提醒仅在本机显示。点「申请介入」将暂停该窗口，其他渠道继续运行。");
            if(panes.Count==0)d.Say("还没有打开的页面。可先预登录，或使用离线演练测试提醒。");
            foreach(var p in panes.OrderByDescending(v=>v.Pending).ThenByDescending(v=>v.Hold).ToArray()){
                var row=d.Add(new DockPanel{Margin=new Thickness(0,8,0,0)});
                var btn=Ui.Button(p.Pending?"查看订单":p.Hold?"立即处理":"申请介入",()=>{
                    d.View.Close();if(!p.Closed){if(!p.Hold&&!p.Pending)p.Request("manual");p.Window.Front();}
                });
                DockPanel.SetDock(btn,Dock.Right);row.Children.Add(btn);
                row.Children.Add(Ui.Label(p.Display+(p.Login?" 登录":p.Demo?" 演练":" 活动")+"  ·  "+(p.Pending?"待付款":p.Hold?Pane.Describe(p.Kind):"未暂停")));
            }
            d.Show();
        }
    }
}
