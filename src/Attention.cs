using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Windows.Shell;
using System.Windows.Media;

namespace Cp33 {
    internal sealed partial class Pane {
        private static readonly string challenge=Pack.Read("Challenge.js");
        private readonly DispatcherTimer attention=new DispatcherTimer();
        private readonly Border banner=new Border();
        private readonly TextBlock prompt=Ui.Label("",13,"#754208");
        private string kind="", muted="";
        private DateTimeOffset nextNotice;
        private int notices;
        private bool probing;
        private DateTimeOffset nextProfile;
        private int profileRevision=-1;
        public bool Hold => kind!="";
        public string Kind=>kind;
        internal static string Describe(string id) {
            switch(id) {
                case "slider": return "滑块验证";
                case "tiles": return "图片点选验证";
                case "code": return "字符验证码";
                case "sms": return "短信验证";
                case "manual":return "申请人工介入";
                default:return "安全验证";
            }
        }
        internal static string Explain(string id) {
            switch(id) {
                case "slider":return "请在原页面手动拖动滑块，按平台提示完成拼图。";
                case "tiles":return "请根据原题点选图片或文字（例如红绿灯），再在网页内确认。";
                case "code":return "请在原页面输入图片中的字母和数字。变形字符难辨时，可使用平台的换图按钮。";
                case "sms":return "验证码只在平台原页面填写，请勿转发。";
                case "manual":return "此窗口已暂停。请在下方网页处理问题，准备好后再继续。";
                default:return "请在原网页完成验证。若无法识别或加载，请改用官方 App。";
            }
        }
        void SetupAttention(StackPanel top) {
            banner.Visibility=Visibility.Collapsed;banner.Background=Ui.Color("#FFF1D9");banner.Padding=new Thickness(13,7,13,9);
            var content=new StackPanel();banner.Child=content;
            prompt.FontWeight=FontWeights.SemiBold;content.Children.Add(prompt);
            var row=new WrapPanel();content.Children.Add(row);
            var ok=Ui.Button("已处理，重新检查",Recheck,"Primary");ok.Height=32;row.Children.Add(ok);
            row.Children.Add(Ui.Button("我来操作，停止自动处理",Manual,"Link"));
            top.Children.Add(banner);
            attention.Interval=TimeSpan.FromMilliseconds(850);attention.Tick+=Observe;attention.Start();
            Window.TaskbarItemInfo=new TaskbarItemInfo();
        }
        void StopAttention(){attention.Stop();attention.Tick-=Observe;}
        private async Task<string> Challenge() {
            if(Closed||!Ready||!Loaded)return "";
            var raw=await Browser.ExecuteScriptAsync(challenge);
            var result=Pack.Json.Deserialize<string>(raw)??"";
            // A normal SMS sign-in form is a manual login choice, not an interrupted ticket task.
            return Login && result=="sms" ? "" : result;
        }
        private async void Observe(object sender,EventArgs args) {
            if(Closed||probing||!Ready||!Loaded)return;
            if(Hold) {
                if(Clock.Now>=nextNotice && notices<2) {
                    notices++;nextNotice=Clock.Now.AddSeconds(25);
                    desk.Notify(this,Describe(kind),false);
                }
                return;
            }
            int rev=Revision;
            probing=true;
            try {
                var key=await Challenge();
                if(Closed||rev!=Revision||Hold)return;
                if(key=="")muted="";
                else if(key!=muted)Request(key);
                if(!Login && !Hold && !Closed && rev==Revision)await CheckPayment();
                if(Closed || rev!=Revision || Pending || CompletedPayment)return;
                if(!Demo && !Hold && (profileRevision!=Revision || Clock.Now>=nextProfile)) {
                    profileRevision=Revision;
                    nextProfile=Clock.Now.AddSeconds(Login?4:12);
                    await desk.RefreshAccount(this);
                }
            }catch(Exception){/* Navigation invalidates an in-flight result. */}
            finally {probing=false;}
        }
        public void Request(string id) {
            if(Hold||Closed)return;
            kind=id;muted="";notices=0;nextNotice=Clock.Now.AddSeconds(20);
            prompt.Text=Describe(kind)+"   ·   "+Explain(kind);
            banner.Visibility=Visibility.Visible;
            Window.TaskbarItemInfo.ProgressValue=1;Window.TaskbarItemInfo.ProgressState=TaskbarItemProgressState.Paused;
            Window.Title="【待处理】"+Window.Title;
            Note("人工处理中，当前窗口暂停自动操作。");
            desk.Notify(this,Describe(id),true);
        }
        public async void Recheck() {
            if(!Hold||Closed)return;
            if(!Loaded) {prompt.Text="页面尚未加载完成。可等待加载，或选择手动操作。";return;}
            int rev=Revision;
            try {
                var signal=await Challenge();
                if(Closed||!Hold||Revision!=rev)return;
                if(signal!=""){
                    kind=signal;prompt.Text="仍检测到"+Describe(kind)+"。"+Explain(kind)+" 若已完成，请切换为手动操作。";return;
                }
                Clear();Touched=false;
                Note("已重新检查页面，验证结果请以平台显示为准。");
                desk.Resolved(this,true);
            }catch { if(!Closed)prompt.Text="暂时无法重新检查，请手动操作或稍后再试。"; }
        }
        private void Clear() {
            kind="";banner.Visibility=Visibility.Collapsed;Window.Title=Window.Title.Replace("【待处理】","");
            Window.TaskbarItemInfo.ProgressState=TaskbarItemProgressState.None;
        }
        private void Manual() {
            muted=kind;Clear();Touched=true;
            Note("已切换为手动操作。");desk.Resolved(this,false);
        }
    }
}
