using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Cp33 {
    internal enum Site { Cpp, Bili }

    internal static class Routes {
        internal const string Cpp = "https://www.allcpp.cn/allcpp/event/event.do?event=7454";
        internal const string Mall = "https://show.bilibili.com/platform/home.html";
        internal const string News = "https://weibo.com/comicup";
        internal const string Developer = "https://github.com/wsdd2";
        internal static string Label(this Site s) => s == Site.Cpp ? "ALLCPP" : "B 站会员购";
        internal static string Login(this Site s) => s == Site.Cpp ? "https://www.allcpp.cn/" :
            "https://passport.bilibili.com/login?gourl=" + Uri.EscapeDataString(Mall);
        internal static bool Official(this Site s, string value) {
            Uri u;
            if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 ||
                !Uri.TryCreate(value,UriKind.Absolute,out u) || !u.IsDefaultPort ||
                u.Scheme!="https" || u.UserInfo!="" || value.Contains("\\") ||
                Regex.IsMatch(value,@"[\x00-\x20]")) return false;
            var domain=s==Site.Cpp ? "allcpp.cn" : "bilibili.com";
            return u.IdnHost==domain || u.IdnHost.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase);
        }
        // Rebuild share links from the public event id. Never copy login or tracking parameters.
        internal static string Detail(this Site site, string value) {
            if(!site.Official(value)) return null;
            var u=new Uri(value);
            var query=HttpUtility.ParseQueryString(u.Query);
            if (site==Site.Cpp) {
                if ((u.IdnHost=="www.allcpp.cn" || u.IdnHost=="allcpp.cn") && u.AbsolutePath=="/allcpp/event/event.do" &&
                    query["event"]=="7454") return Cpp;
                return null;
            }
            if (u.IdnHost!="show.bilibili.com") return null;
            var id=query["id"];
            if (u.AbsolutePath=="/platform/detail.html" || u.AbsolutePath=="/platform/detail" ||
                u.AbsolutePath=="/platform/detail.html/") {
                if(id==null) id=query["project_id"];
            } else if(u.AbsolutePath=="/m/platform/detail.html" || u.AbsolutePath=="/h5/detail.html") {
                if (id==null) id=query["project_id"];
            } else if (u.AbsolutePath.TrimEnd('/')=="/platform" && u.Fragment.StartsWith("#/detail?")) {
                id=HttpUtility.ParseQueryString(u.Fragment.Substring(9))["id"];
            } else {
                var m=Regex.Match(u.AbsolutePath,@"^/(?:m/)?platform/detail/([1-9][0-9]{0,11})/?$");
                id=m.Success?m.Groups[1].Value:null;
            }
            return ForId(id);
        }
        internal static string ForId(string id) => Regex.IsMatch(id??"", @"\A[1-9][0-9]{0,11}\z")
            ? "https://show.bilibili.com/platform/detail.html?id="+id : null;
        internal static string ReadBili(string text) {
            var input=(text??"").Trim();
            return input.Length==0 ? "" : ForId(input) ?? Site.Bili.Detail(input);
        }
    }

    internal sealed class SessionPlan {
        public string Day="", Cpp="", Bili="";
        public string Label() => Day==""?"跟随页面":"12 月 "+Day+" 日";
        public string Name(Site site) => site.Label()+" · "+Label();
        public string[] Options(Site site) => Split(site==Site.Cpp?Cpp:Bili);
        public static string[] Split(string input) => Regex.Split(input??"", @"[,，、;；\r\n]+")
            .Select(v=>v.Trim()).Where(v=>v.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        public static bool Valid(SessionPlan[] sessions){
            return sessions!=null && sessions.Length>=1 && sessions.Length<=2 &&
                sessions.All(p=>p!=null && (p.Day=="26"||p.Day=="27"||(p.Day==""&&sessions.Length==1)) &&
                    new[]{p.Cpp,p.Bili}.All(v=>v!=null && v.Length<=160 && (v==""||Split(v).Length>0))) &&
                sessions.Select(p=>p.Day).Distinct().Count()==sessions.Length;
        }
    }

    internal static class RetryInterval {
        internal const int DefaultMs=1000, MinimumMs=100, MaximumMs=60000;
        internal static bool Valid(int ms) => ms>=MinimumMs && ms<=MaximumMs;
        internal static string Seconds(int ms) => (ms/1000m).ToString("0.###",CultureInfo.InvariantCulture);
        internal static bool TryParse(string input,out int ms) {
            ms=0;
            var text=(input??"").Trim().Replace('。','.').Replace('．','.');
            if(!Regex.IsMatch(text,@"\A(?:[0-9]+(?:\.[0-9]{1,3})?|\.[0-9]{1,3})\z") ||
                !decimal.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var seconds) ||
                seconds<MinimumMs/1000m || seconds>MaximumMs/1000m)return false;
            ms=(int)(seconds*1000m);
            return true;
        }
    }

    internal class Settings {
        public bool CppOn=true, BiliOn=true, Sound=true;
        public bool Enter=false, Refresh=false;
        public int RetryIntervalMs=RetryInterval.DefaultMs;
        public string Sale="", Bili="", Day="", Tier="", BiliTier="";
        public int BiliQuantity=0;
        public SessionPlan[] Sessions;
        public bool ShowPayment=true;
        // Old plans used a single date and one filter per channel.
        public SessionPlan[] Plans() => Sessions??new[]{new SessionPlan{Day=Day,Cpp=Tier,Bili=BiliTier}};
        public void SetPlans(SessionPlan[] choices) {
            if(!SessionPlan.Valid(choices))throw new InvalidDataException("场次或票种设置无效。");
            Sessions=choices;
            Day=choices[0].Day;Tier=choices[0].Cpp;BiliTier=choices[0].Bili;
        }
        public string Address(Site s) => s==Site.Cpp ? Routes.Cpp : string.IsNullOrEmpty(Bili) ? Routes.Mall : Bili;
        public bool Enabled(Site s) => s==Site.Cpp ? CppOn : BiliOn;
        internal void Validate() {
            if(!RetryInterval.Valid(RetryIntervalMs))RetryIntervalMs=RetryInterval.DefaultMs;
            if(Sessions!=null && !SessionPlan.Valid(Sessions))throw new InvalidDataException("场次设置无效。");
            Bili=Routes.ReadBili(Bili)??"";
            if(!Clock.Parse(Sale).HasValue) Sale="";
            if(Day!="26" && Day!="27") Day="";
            Tier=(Tier??"").Trim();
            BiliTier=(BiliTier??"").Trim();
            if(BiliTier.Length>24 || Regex.IsMatch(BiliTier,@"[\r\n]"))BiliTier="";
            if(BiliQuantity<0||BiliQuantity>99)BiliQuantity=0;
            if(Tier.Length>32 || Regex.IsMatch(Tier,@"[\r\n]")) Tier="";
        }
        public static Settings Load(string file) {
            if (!File.Exists(file)) return new Settings();
            var s = Pack.Json.Deserialize<Settings>(File.ReadAllText(file))??new Settings();
            s.Validate();
            return s;
        }
        public void Save(string path) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path+".tmp",Pack.Json.Serialize(this),new UTF8Encoding(false));
            if(File.Exists(path)) File.Replace(path+".tmp",path,null);
            else File.Move(path+".tmp",path);
        }
    }

    internal static class Pack {
        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        public static string Read(string file) {
            using(var src = Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
            using(var reader = new StreamReader(src, Encoding.UTF8)) return reader.ReadToEnd();
        }
    }
    internal static class Clock {
        internal const string Pattern="yyyy-MM-dd HH:mm:ss";
        internal static readonly TimeSpan Offset=TimeSpan.FromHours(8);
        public static DateTimeOffset Now => DateTimeOffset.UtcNow.ToOffset(Offset);
        public static DateTimeOffset? Parse(string input) {
            DateTime date;
            if(DateTime.TryParseExact((input??"").Trim(),Pattern,CultureInfo.InvariantCulture,DateTimeStyles.None,out date))
                return new DateTimeOffset(date,Offset);
            return null;
        }
        public static string Display(TimeSpan span) {
            int sec=(int)Math.Min(int.MaxValue,Math.Max(0,Math.Ceiling(span.TotalSeconds)));
            return string.Format("{0:00}:{1:00}:{2:00}",(sec/3600)%24,(sec/60)%60,sec%60);
        }
    }
    internal enum Moment { Idle, Prepare, Fire, Missed }
    internal class Schedule {
        public DateTimeOffset Target;
        public bool Warm, Fired, Canceled;
        public Moment Check(DateTimeOffset now) {
            if(Canceled||Fired) return Moment.Idle;
            var remaining=(Target-now).TotalSeconds;
            if(remaining < -120) { Canceled=true;return Moment.Missed; }
            if(remaining<=0) { Fired=true;return Moment.Fire; }
            if(!Warm && remaining<=60) { Warm=true;return Moment.Prepare; }
            return Moment.Idle;
        }
    }
}
