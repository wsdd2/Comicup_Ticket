using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;

namespace Cp33 {
    internal sealed partial class Desk {
        private void Link(Site s){
            if(s==Site.Cpp) {
                var info=new Dialog(Main,"ALLCPP  ·  CP33 活动主页");
                info.Say("已绑定主办方公布的第 33 届活动，编号 7454。若网页提示仅限 App，请用手机打开 CPP 查看。");
                info.Add(new TextBox{Text=Routes.Cpp,IsReadOnly=true,TextWrapping=TextWrapping.Wrap});
                info.Show(extra:Ui.Button("复制链接",()=>Ui.Copy(Routes.Cpp)));return;
            }
            var d=new Dialog(Main,"设置会员购活动",540);
            d.Say("粘贴 show.bilibili.com 的活动详情链接或纯数字项目 ID。可在会员购搜索 CP33，进入正确活动后点窗口顶部的「设为目标」。");
            d.Field("会员购详情链接或项目 ID");
            var input=d.Add(new TextBox{Text=Config.Bili,TextWrapping=TextWrapping.Wrap,MaxLength=2048,MaxHeight=110,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            d.Say("只保存公开项目编号。留空会恢复搜索入口。请核对展会名称和日期。");
            d.View.ContentRendered+=(sender,e)=>{input.Focus();input.SelectAll();};
            d.Show(()=>{
                var url=Routes.ReadBili(input.Text);
                if(url==null){d.Error.Text="链接格式不正确。请使用会员购官网详情页或输入数字 ID。";return false;}
                ChangeTarget(url);return true;
            });
        }
        private void ChangeTarget(string url){
            if(Config.Bili!=url)ResetCheck(Site.Bili);
            Config.Bili=url;Save();Refresh();DefaultState(Site.Bili);Log(url==""?"会员购已恢复搜索入口。":"已保存会员购项目，请确认标题为 CP33。");
            var p=Find(Site.Bili,false);
            if(p!=null&&!p.Hold&&!p.Touched&&p.Ready&&Site.Bili.Detail(p.Source)!=url)p.Navigate(Config.Address(Site.Bili));
        }
        internal void UseCurrent(Pane p) {
            var url=Site.Bili.Detail(p.Source);
            if(url==null){p.Note("请先进入会员购的活动详情页，首页及搜索页无法绑定。");return;}
            if(Running){p.Note("任务运行中，请先在主窗口停止本轮任务再修改目标。");return;}
            if(MessageBox.Show(p.Window,"确认当前活动是 CP33，并设为会员购目标？\n"+url,"设置目标",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                ChangeTarget(url);p.Note("已设为本次目标。可回主窗口启动任务。");p.Touched=false;
            }
        }
        internal void Qr(Site s,Window owner) {
            string url=Config.Address(s);
            if(s==Site.Bili && url!=Routes.Mall)url=url.Replace("/platform/detail.html","/h5/detail.html");
            var d=new Dialog(owner,s.Label()+"  ·  手机扫码",430);
            d.Say(url==Routes.Mall?"此码打开会员购首页，需自行搜索 CP33。可先设置活动链接，再生成详情页二维码。":
              "用手机扫码打开活动链接。如平台仅限 App 购票，请打开官方 App 搜索 CP33。");
            d.Add(Ui.Qr(url));d.Add(new TextBox{Text=url,IsReadOnly=true,TextWrapping=TextWrapping.Wrap});
            d.Say("二维码由本机生成，只包含公开网址。手机端需单独登录。");
            d.Show(extra:Ui.Button("复制链接",()=>Ui.Copy(url)));
        }
        private async void Preferences(){
            var p=Find(Site.Bili,false);
            if(p!=null && p.Loaded && Site.Bili.Detail(p.Source)==Config.Bili)await RefreshAccount(p);
            if(quitting || Running)return;
            var d=new Dialog(Main,"选票偏好",525);
            d.Say("可在开票前保存偏好。登录并核对购票人后，仅在页面存在唯一可用选项时尝试预选。");
            d.Field("场次");
            var row=d.Add(new StackPanel{Orientation=Orientation.Horizontal});
            var any=new RadioButton{Content="不限场次",IsChecked=Config.Day=="",Margin=new Thickness(0,6,14,6)};
            var d1=new RadioButton{Content="12 月 26 日",IsChecked=Config.Day=="26",Margin=new Thickness(0,6,14,6)};
            var d2=new RadioButton{Content="12 月 27 日",IsChecked=Config.Day=="27",Margin=new Thickness(0,6,0,6)};
            row.Children.Add(any);row.Children.Add(d1);row.Children.Add(d2);
            d.Field("ALLCPP 票档关键词（可选）");
            var text=d.Add(new TextBox{Text=Config.Tier,MaxLength=24});
            d.Field("B 站会员购  ·  预选票种");
            var ticket=d.Add(new TextBox{Text=Config.BiliTier,MaxLength=24});
            var labels=checks[Site.Bili].Tiers;
            var list=d.Add(new WrapPanel{Margin=new Thickness(0,6,0,0)});
            foreach(var label in (labels.Length>0?labels:new[]{"普通票","VIP"})) {
                var b=Ui.Button(label,()=>ticket.Text=label,"Link");b.MaxWidth=205;list.Children.Add(b);
            }
            d.Say(labels.Length>0?"已从活动页提取候选票种，包含未开售的票档。请核对票价和日期。":"上方为示例关键词，不代表本届实际票种。可输入官方票档原文，留空不预选。");
            d.Field("B 站会员购  ·  购票张数");
            var qty=d.Add(new TextBox{MaxLength=2,Text=Config.BiliQuantity==0?"":Config.BiliQuantity.ToString()});
            var status=d.Add(Ui.Label(""));
            Action update=()=>{
                var n=CountFor(Site.Bili);
                var auto=qty.Text.Trim()=="";
                var valid=int.TryParse(qty.Text.Trim(),out var v)&&v>0;
                status.Text=!auto&&!valid?"请填正整数，留空则按人数自动同步。":n<1?"购票人数待核对。留空自动同步，至少需要 1 位购票人。":
                    !auto&&n!=v?"核对人数为 "+n+" 人，张数不匹配。更改人数或清空张数以自动同步。":
                    "已核对 "+n+" 人，将选择 "+n+" 张。若平台限购，请在官网调整名单。";
                status.Foreground=Ui.Color(n>0&&(auto||valid&&n==v)?"#007B68":"#A05018");
            };
            qty.TextChanged+=(s,e)=>update();update();
            d.Show(()=>{
                int target=0;
                if(qty.Text.Trim()!="" && (!int.TryParse(qty.Text.Trim(),out target)||target<=0||target>99)){
                    d.Error.Text="请填写有效张数，或留空按人数同步。";return false;
                }
                if(target>0&&CountFor(Site.Bili)>0&&CountFor(Site.Bili)!=target){
                    d.Error.Text="指定张数须与已核对的购票人数相等。";return false;
                }
                Config.Day=d1.IsChecked==true?"26":d2.IsChecked==true?"27":"";
                Config.Tier=text.Text.Trim();Config.BiliTier=ticket.Text.Trim();Config.BiliQuantity=target;
                Save();Refresh();SyncLabel(Site.Bili);Log("已保存两个平台的场次及票种偏好。");return true;
            });
        }
        private void SetTime(){SetTimeDialog();}
        private bool SetTimeDialog() {
            var saved=false;
            var d=new Dialog(Main,"设置开票时间",462);
            d.Say("请按主办方公布的售票时间填写。使用本机时钟换算为北京时间（UTC+8），展会日期与开票时间不同。");
            d.Field("开票日期");
            var date=d.Add(new DatePicker {SelectedDate=(Sale??Clock.Now).Date,FontSize=16,Height=34,FirstDayOfWeek=DayOfWeek.Monday,Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN")});
            d.Field("北京时间  ·  时、分、秒");
            var row=d.Add(new StackPanel{Orientation=Orientation.Horizontal});
            TextBox Part(string value,string unit) {
                var f=new TextBox{Text=value,MaxLength=2,Width=61,TextAlignment=TextAlignment.Center,FontSize=17};
                row.Children.Add(f);row.Children.Add(new TextBlock{Text=unit,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,22,0)});
                f.GotKeyboardFocus+=(s,e)=>f.SelectAll();
                return f;
            }
            var hour=Part(Sale?.ToString("HH")??"","时");
            var minute=Part(Sale?.ToString("mm")??"00","分");
            var second=Part(Sale?.ToString("ss")??"00","秒");
            d.Say("启动定时任务后，将在开票前 60 秒打开活动页。若到点仍明确显示未开售，程序会刷新一次。");
            d.View.ContentRendered+=(s,e)=>hour.Focus();
            d.Show(()=>{
                if(!date.SelectedDate.HasValue||!int.TryParse(hour.Text,out int h)||!int.TryParse(minute.Text,out int m)||
                    !int.TryParse(second.Text,out int t)||h<0||h>=24||m<0||m>=60||t<0||t>=60) {
                    d.Error.Text="请填写有效日期和 24 小时制的时间。";return false;
                }
                var next=new DateTimeOffset(date.SelectedDate.Value.Date.AddHours(h).AddMinutes(m).AddSeconds(t),Clock.Offset);
                if(next<=Clock.Now){d.Error.Text="时间已经过去。请选未来的时刻，或使用「立即监测」。";return false;}
                Config.Sale=next.ToString(Clock.Pattern,CultureInfo.InvariantCulture);Save();Refresh();Tick();saved=true;Log("开票时间已保存。");return true;
            },"保存时间",Ui.Button("清空",()=>{Config.Sale="";Save();Refresh();Tick();d.View.Close();},"Link"));
            return saved;
        }
        private void History(){
            var d=new Dialog(Main,"本次运行记录",640);
            d.Say("最新记录在前。只在当前进程保留最近 250 条状态，不包含账号、验证码或页面内容。");
            var box=d.Add(new TextBox{IsReadOnly=true,Height=330,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalContentAlignment=VerticalAlignment.Top,TextWrapping=TextWrapping.Wrap,Text=string.Join("\r\n",logs)});
            d.Show(extra:Ui.Button("复制记录",()=>Ui.Copy(box.Text)));
        }
        private void Guide() {
            var d=new Dialog(Main,"使用说明",570);
            d.Field("1   分别登录");
            d.Say("点「同时预登录」，在两个独立官网窗口选择扫码或短信登录，以官网实际提供的选项为准。手机号和验证码只填在官网。登录状态分开保存在本机，平台过期后需重新登录，登录窗口可清除本机状态。");
            d.Field("检查购票人");
            d.Say("打开本次预填页或官方购票人列表，点「检查购票人」。优先统计本次已选人数。若网页不显示，可在同一账号的官方 App 核对后手动确认。重新启动、切换账号或更改名单后请再次核对。");
            d.Field("2   确认目标");
            d.Say("ALLCPP 已绑定活动 7454。会员购请点「查找 CP33」，在会员购搜索并打开本届详情页，然后点「设为目标」。也可填写官方详情链接。「手机打开」二维码只传公开网址，不能用来登录。");
            d.Field("3   定时或立即监测");
            d.Say("在「选票偏好」中提前填写场次和两边的票种。B 站票数留空时跟随已核对人数。人数为零、未核验或张数不符时不会自动选票。仅在网页可识别且可选时尝试预选，无法核对张数请手动操作。");
            d.Say("按官方开票时间设置并启动。勾选自动进入时，每个渠道最多点击一次明确的购票入口。系统不会代为提交订单或支付。");
            d.Say("默认监听网页自行更新的内容。缺票刷新仅适用于确认活动且明确缺票的页面，间隔至少 60 秒。每轮最多监测 30 分钟。排队、登录、手动操作或访问异常会暂停或停止对应渠道。");
            d.Field("4   验证与人工处理");
            d.Say("字符、滑块、点选等验证需本人完成。出现提醒后在原网页处理，再点「已处理，重新检查」。未能识别时点击「申请人工介入」。提醒只在本机显示，不会将验证码发给其他人。");
            d.Say("如遇仅限 App 购票，请提前在手机端登录并完成购买。桌面浏览器和手机不会共享这里的登录状态。");
            d.Show();
        }
    }
}
