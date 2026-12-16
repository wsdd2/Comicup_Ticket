using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Shell;

namespace Cp33 {
    internal sealed partial class Pane {
        private static readonly string paymentScript=Pack.Read("Payment.js");
        internal SessionPlan Plan {get;private set;}
        internal string Display=>Plan==null?Site.Label():Plan.Name(Site);
        internal bool Pending {get;private set;}
        internal bool CompletedPayment {get;private set;}
        internal string OrderDay {get;private set;}="";
        internal int Alerts {get;private set;}
        private bool visitedTarget;
        private string TitleBase=>Display+(Demo?"  ·  离线演练":Login?"  ·  独立登录窗口":"  ·  购票窗口");
        internal void SetPlan(SessionPlan plan) {
            Plan=plan;
            if(!Hold && !Pending)Window.Title=TitleBase;
        }
        internal void MarkTarget(){
            if(!Login && (Demo || Site.Detail(Source)==desk.Config.Address(Site)))visitedTarget=true;
        }
        internal async Task<string> PaymentSignal(bool open=false){
            if(Login||Closed||!Ready||!Loaded||(!Demo&&!Site.Official(Source)))return "";
            var opt=new {seen=visitedTarget,open=open&&!Demo};
            var value=await Browser.ExecuteScriptAsync(paymentScript.Replace("/*PAY*/",Pack.Json.Serialize(opt)));
            return Pack.Json.Deserialize<string>(value)??"";
        }
        internal async Task CheckPayment(){
            if(Login||Closed||!Loaded||Hold||CompletedPayment || Plan==null)return;
            int version=Revision;
            var signal=await PaymentSignal();
            if(Closed||Hold||!Loaded||version!=Revision)return;
            if(Pending) {
                if(signal=="paid"||signal=="expired"){
                    Pending=false;CompletedPayment=true;
                    Window.Title=TitleBase;
                    Window.TaskbarItemInfo.ProgressState=TaskbarItemProgressState.None;
                    desk.PaymentEnded(this,signal=="paid");
                }
                return;
            }
            if(!signal.StartsWith("pending:"))return;
            OrderDay=signal.Substring(8);
            if(OrderDay=="")OrderDay=Plan.Day;
            Pending=true;Alerts++;
            Window.Title="【待付款】"+TitleBase;
            Window.TaskbarItemInfo.ProgressValue=1;
            Window.TaskbarItemInfo.ProgressState=TaskbarItemProgressState.Paused;
            desk.PaymentFound(this);
            if(!desk.Config.ShowPayment)return;
            Window.Front();
#if !TESTS
            // A short foreground request; never keep a cashier permanently on top.
            Window.Topmost=true;Window.Topmost=false;
#endif
            if(!Demo && version==Revision && !Closed && (Plan.Day==""||OrderDay==Plan.Day))
                await PaymentSignal(true);
        }
    }
    internal sealed partial class Desk {
        internal void PaymentFound(Pane p){
            if(quitting)return;
            bool mismatch=p.OrderDay=="unknown" || p.Plan.Day!=""&&p.OrderDay!=p.Plan.Day;
            string status=mismatch?"待付款 · 请核对实际日期":"待付款 · 请核对金额及订单";
            var r=RunFor(p);
            if(r!=null){
                if(Active(r))Finish(r,status);
                Report(r,status,"#A05212");
            }
            if(Running && p.Demo==demo){
                foreach(var other in runs.Where(x=>!x.Done && x.Page!=p &&
                    (x.Plan.Day==p.OrderDay || p.OrderDay=="" || x.Plan.Day=="")).ToArray())
                    Finish(other,"同场已有待付款订单，已停止");
            }
            p.Note(status+"，请在当前官网页面手动完成付款。");
            State(p.Site,status,"#C86516");
            UpdateRequests();Log((p.Demo?"演练 · ":"")+p.Display+" · "+status);
            Ring();
        }
        internal void PaymentEnded(Pane p,bool paid){
            var r=RunFor(p);
            string status=paid?"页面显示已支付":"订单已关闭或过期";
            var color=paid?"#00796B":"#9B5412";
            if(r!=null)Report(r,status,color);
            p.Note(status+"，请以官方订单记录为准。");
            State(p.Site,status,color);
            Log((p.Demo?"演练 · ":"")+p.Display+" · "+status);
            UpdateRequests();
        }
    }
}
