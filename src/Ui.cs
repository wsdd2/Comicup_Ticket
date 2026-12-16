using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Shapes;
using QRCoder;

namespace Cp33 {
    internal static class App {
        [STAThread]
        public static void Main() {
            try {
                using (var mutex = new System.Threading.Mutex(true,"Local\\CP33_Desk_B148EC6B1",out var owner)) {
                    if (!owner) { MessageBox.Show("CP33 购票助手已在运行，请查看任务栏。"); return; }
                    var app = Ui.Init();
                    app.DispatcherUnhandledException+=(s,e)=>{
                        e.Handled=true;
                        MessageBox.Show("本次操作失败。请检查对应窗口。\n"+e.Exception.Message,"CP33 购票助手");
                    };
                    var home = new Desk(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CP33Desk"));
                    app.MainWindow=home.Main;
                    app.Run(home.Main);
                }
            } catch (Exception e) { MessageBox.Show(e.GetBaseException().Message,"无法启动 CP33 购票助手"); }
        }
    }
    internal static class Ui {
        public static Application Init() {
            var app = new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
            app.Resources=(ResourceDictionary)XamlReader.Parse(Pack.Read("Theme.xaml"));
            return app;
        }
        public static T Xaml<T>(string name) => (T)XamlReader.Parse(Pack.Read(name+".xaml"));
        public static Brush Color(string value) => (Brush)new BrushConverter().ConvertFromString(value);
        public static T N<T>(this FrameworkElement e,string name) where T:class => (T)e.FindName(name);
        public static Button B(this FrameworkElement e,string name) => e.N<Button>(name);
        public static TextBlock T(this FrameworkElement e,string name) => e.N<TextBlock>(name);
        public static CheckBox C(this FrameworkElement e,string name) => e.N<CheckBox>(name);
        public static void Click(this FrameworkElement e,string name,Action run) { e.B(name).Click+=(s,a)=>run(); }
        public static void Front(this Window w) {
            if(w.WindowState==WindowState.Minimized) w.WindowState=WindowState.Normal;
            if(!w.IsVisible) w.Show();
            w.Activate();
        }
        public static Style Style(string key) => (Style)Application.Current.FindResource(key);
#if TESTS
        internal static Action<string> TestBrowse;
#endif
        public static void Browse(string url) {
#if TESTS
            if(TestBrowse!=null){TestBrowse(url);return;}
#endif
            try { Process.Start(new ProcessStartInfo(url){UseShellExecute=true}); }
            catch { MessageBox.Show("未能调用系统浏览器，请手动打开\n"+url); }
        }
        public static TextBlock Label(string text,double size=13,string color="#53677D") {
            return new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=Color(color),
              VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,0,5),LineHeight=size*1.55 };
        }
        public static Button Button(string text,Action run,string style=null) {
            var b=new Button{Content=text, Margin=new Thickness(4,0,0,0)};
            if(style!=null)b.Style=Style(style);
            b.Click+=(s,e)=>run();
            return b;
        }
        public static void Copy(string text) {
            try { Clipboard.SetText(text); } catch { MessageBox.Show("剪贴板当前不可用，请稍后重试。"); }
        }
        public static byte[] QrBytes(string url) {
            using (var gen=new QRCodeGenerator())
            using (var data=gen.CreateQrCode(url,QRCodeGenerator.ECCLevel.M))
            using (var png=new PngByteQRCode(data)) return png.GetGraphic(8);
        }
        public static Image Qr(string url) {
            var bmp=new BitmapImage();
            using(var stream=new MemoryStream(QrBytes(url))) {
                bmp.BeginInit();bmp.StreamSource=stream;bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.EndInit();
            }
            var image = new Image{Source=bmp,Stretch=Stretch.Uniform,Width=bmp.PixelWidth/2,Height=bmp.PixelHeight/2,HorizontalAlignment=HorizontalAlignment.Center};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
            return image;
        }
        public static void Fit(Window w) {
            var bounds=SystemParameters.WorkArea;
            w.Width=Math.Min(w.Width,bounds.Width-10);
            w.Height=Math.Min(w.Height,bounds.Height-8);
        }
    }
    internal class Dialog {
        internal Window View;
        internal StackPanel Body =new StackPanel();
        internal TextBlock Error = Ui.Label("",13,"#AF3A37");
        public Dialog(Window owner,string title,double width=470) {
            View = new Window { Title=title+"  ·  CP33",Width=Math.Min(width,SystemParameters.WorkArea.Width-30),SizeToContent=SizeToContent.Height,
                MaxHeight=SystemParameters.WorkArea.Height-30, Owner=owner, WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize, ShowInTaskbar=false,Background=Brushes.White };
            Body.Margin=new Thickness(24,18,24,22);
            View.Content=new ScrollViewer{Content=Body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            var head=Ui.Label(title,19,"#142C41");head.FontWeight=FontWeights.Bold;Add(head);
            View.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)View.Close();};
        }
        public T Add<T>(T e) where T:UIElement { Body.Children.Add(e);return e; }
        public void Say(string s) {Add(Ui.Label(s));}
        public void Field(string name) { var t=Add(Ui.Label(name,14,"#132E45"));t.FontWeight=FontWeights.Bold;t.Margin=new Thickness(0,14,0,4); }
#if TESTS
        internal static Action<Dialog> TestDialog;
#endif
        public void Show(Func<bool> ok=null,string label="保存",Button extra=null) {
            Error.Visibility=Visibility.Collapsed;Add(Error);
            var buttons=Add(new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)});
            if(extra!=null) buttons.Children.Add(extra);
            if(ok!=null) buttons.Children.Add(Ui.Button("取消",()=>View.Close(),"Link"));
            var primary=Ui.Button(ok==null?"知道了":label,()=>{
                if(ok==null || ok())View.Close();else Error.Visibility=Visibility.Visible;
            },"Primary");
            primary.Height=36; primary.MinWidth=88;primary.IsDefault=true;buttons.Children.Add(primary);
#if TESTS
            if(TestDialog!=null){TestDialog(this);return;}
#endif
            View.ShowDialog();
        }
    }
}
