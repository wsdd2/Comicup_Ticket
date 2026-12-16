using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Cp33 {
    internal sealed class SessionEditor {
        private sealed class Filter {
            internal readonly CheckBox Any;
            internal readonly TextBox Names;
            internal Filter(StackPanel host,Site site,string value) {
                var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
                host.Children.Add(row);
                var label=Ui.Label(site.Label(),13,"#1B4151");label.Width=95;row.Children.Add(label);
                Any=new CheckBox{Content="不限票种",Width=104,IsChecked=value==""};
                row.Children.Add(Any);
                Names=new TextBox{Text=value,MaxLength=160,ToolTip="填写票种，按优先顺序用逗号分隔"};
                row.Children.Add(Names);
                Action paint=()=>{Names.IsEnabled=Any.IsChecked!=true;Names.Opacity=Names.IsEnabled?1:.48;};
                Any.Checked+=(s,e)=>paint();Any.Unchecked+=(s,e)=>{paint();Names.Focus();};paint();
            }
            public string Value()=>Any.IsChecked==true?"":string.Join("，",SessionPlan.Split(Names.Text));
        }
        private sealed class DayOption {
            internal string Day;
            internal CheckBox Pick;
            internal Border Box;
            internal Filter Cpp,Bili;
        }
        private readonly List<DayOption> days=new List<DayOption>();
        private readonly TextBlock summary;
        private bool updating;
        internal SessionEditor(Dialog dialog,SessionPlan[] plans,string[] labels) {
            dialog.Say("可同时选两天，每天按启用的渠道分别打开窗口。跟随页面只打开一个场次。");
            var bar=dialog.Add(new WrapPanel{Margin=new Thickness(0,8,0,4)});
            summary=dialog.Add(Ui.Label("",13,"#007768"));
            foreach(var day in new[]{"26","27",""}) {
                var p=plans.FirstOrDefault(v=>v.Day==day);
                var origin=p??(plans.Length==1&&plans[0].Day==""?plans[0]:new SessionPlan());
                var pick=new CheckBox{Content=new SessionPlan{Day=day}.Label(),IsChecked=p!=null,Margin=new Thickness(0,0,22,0),FontSize=14};
                bar.Children.Add(pick);
                var box=dialog.Add(new Border{Background=Ui.Color("#F2F7F8"),CornerRadius=new CornerRadius(10),
                    Padding=new Thickness(15,8,15,10),Margin=new Thickness(0,5,0,5)});
                var parent=new StackPanel();box.Child=parent;
                var title=Ui.Label((string)pick.Content,14,"#105A54");title.FontWeight=FontWeights.Bold;
                parent.Children.Add(title);
                var item=new DayOption{Day=day,Pick=pick,Box=box,Cpp=new Filter(parent,Site.Cpp,origin.Cpp),Bili=new Filter(parent,Site.Bili,origin.Bili)};
                days.Add(item);
                if(labels.Length>0) {
                    var choices=new WrapPanel();parent.Children.Add(choices);
                    choices.Children.Add(Ui.Label("会员购候选  "));
                    foreach(var value in labels){
                        var b=Ui.Button(value,()=>{
                            item.Bili.Any.IsChecked=false;
                            var input=item.Bili.Names;
                            var names=SessionPlan.Split(input.Text+"，"+value);
                            string next=string.Join("，",names);
                            if(next.Length<=160)input.Text=next;
                        },"Link");
                        b.MaxWidth=185;choices.Children.Add(b);
                    }
                }
                pick.Checked+=(s,e)=>Reflow(item);
                pick.Unchecked+=(s,e)=>Reflow(null);
            }
            Reflow(null);
            dialog.Say("取消「不限票种」后按优先顺序输入名称，如“普通票，VIP票”。不限时保留已有选择，否则取页面首个可用票种，可能包含高价票。付款前请核对总价。");
        }
        private void Reflow(DayOption current) {
            if(updating)return;
            updating=true;
            if(current!=null)foreach(var item in days)
                if((item.Day=="")!=(current.Day==""))item.Pick.IsChecked=false;
            foreach(var item in days)item.Box.Visibility=item.Pick.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
            var count=days.Count(item=>item.Pick.IsChecked==true);
            summary.Text=count==0?"请至少选择一个场次。":count==2?"双日并行  ·  每个已配置渠道各开两个活动窗口":"单场监测  ·  每个已配置渠道各开一个活动窗口";
            updating=false;
        }
        internal bool Read(out SessionPlan[] result,out string error) {
            var list=new List<SessionPlan>();result=null;error="";
            foreach(var item in days.Where(day=>day.Pick.IsChecked==true)) {
                var plan=new SessionPlan{Day=item.Day,Cpp=item.Cpp.Value(),Bili=item.Bili.Value()};
                if((item.Cpp.Any.IsChecked!=true && plan.Cpp=="") || (item.Bili.Any.IsChecked!=true && plan.Bili=="")){
                    error=plan.Label()+" 请填写指定票种，或勾选「不限票种」。";return false;
                }
                list.Add(plan);
            }
            result=list.ToArray();
            if(!SessionPlan.Valid(result)){error="请至少选择一个场次，并检查票种名称长度。";return false;}
            return true;
        }
    }
}
