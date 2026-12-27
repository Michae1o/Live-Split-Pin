using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

internal sealed class TimerChoice
{
    public string FilePath {get;set;}
    public string Splits = "", Layout = "";
    public int Pid;
    public bool IsLiveSplit
    {
        get { return string.Equals(Path.GetFileName(FilePath),"LiveSplit.exe",StringComparison.OrdinalIgnoreCase); }
    }
    public string Label
    {
        get {
            if (!IsLiveSplit) return Path.GetFileNameWithoutExtension(FilePath);
            string folder = Path.GetFileName(Path.GetDirectoryName(FilePath));
            if (folder.Contains("汉化") || folder.Contains("中文")) return UiText.Get("Localized");
            return folder.StartsWith("LiveSplit_",StringComparison.OrdinalIgnoreCase) ||
                folder.StartsWith("LiveSplit ",StringComparison.OrdinalIgnoreCase) ?
                folder.Replace('_',' ') : "LiveSplit";
        }
    }
    public bool Active { get {return Pid>0;} }
    public string Location { get {
        string dir = Path.GetDirectoryName(FilePath);
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(home.Length>0 && dir.StartsWith(home+"\\",StringComparison.OrdinalIgnoreCase))
            dir="~"+dir.Substring(home.Length);
        if(dir.Length>33) dir=dir.Substring(0,9)+"…"+dir.Substring(dir.Length-21);
        return dir;
    }}
    public string FullLabel {get {return Label+(Multiple?"  ·  "+Pid:"");}}
    public bool Multiple;
    public string Running {get {return Active?UiText.Get("Running"):UiText.Get("Idle");}}
    public string Details {get {return FilePath+(Pid>0?"\n"+UiText.Get("Pid")+Pid:"");}}
    BitmapSource image;
    public BitmapSource AppIcon {
        get {
            if(image==null) {
                try {
                    using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(FilePath)){
                        image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                        image.Freeze();
                    }
                }catch(Exception){}
            }
            return image;
        }
    }
    public static bool Same(string x,string y) { return string.Equals(x,y,StringComparison.OrdinalIgnoreCase); }
    public TimerChoice Copy() { return (TimerChoice)MemberwiseClone(); }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    internal static string Executable(Process p)
    {
        // 进程刚启动时主模块可能还没加载，直接查询系统记录的可执行文件路径。
        IntPtr h=OpenProcess(0x1000,false,p.Id);
        if(h==IntPtr.Zero) return null;
        try {
            int size=32768;
            var path=new StringBuilder(size);
            return QueryFullProcessImageName(h,0,path,ref size)?path.ToString():null;
        } finally { CloseHandle(h); }
    }
    public static void ValidateApp(string path)
    {
        if (string.IsNullOrEmpty(path) || !Same(Path.GetExtension(path),".exe") ||
            !Path.IsPathRooted(path) || !File.Exists(path))
            throw new ArgumentException(UiText.Get("AppMissing"));
        if (Same(Path.GetFullPath(path),Assembly.GetExecutingAssembly().Location) ||
            Same(Path.GetFileName(path),"hollow_knight.exe") || Same(Path.GetFileName(path),"PinSplit.exe") ||
            Same(Path.GetFileName(path),"空洞骑士计时器置顶.exe"))
            throw new ArgumentException(UiText.Get("InvalidTimer"));
        if (path.StartsWith(@"\\",StringComparison.Ordinal) || path.IndexOf('"')>=0)
            throw new ArgumentException(UiText.Get("LocalProgram"));
        var version=FileVersionInfo.GetVersionInfo(path);
        if (Same(version.ProductName,"PinSplit")) throw new ArgumentException(UiText.Get("NotSelf"));
    }
    public void Validate()
    {
        ValidateApp(FilePath);
        if (!IsLiveSplit) return;
        if (Splits.Length!=0 && (!File.Exists(Splits) || !Same(Path.GetExtension(Splits),".lss")))
            throw new ArgumentException(UiText.Get("LssMissing"));
        if (Layout.Length!=0 && (!File.Exists(Layout) || !Same(Path.GetExtension(Layout),".lsl")))
            throw new ArgumentException(UiText.Get("LslMissing"));
    }
    public ProcessStartInfo StartInfo()
    {
        Validate();
        var info = new ProcessStartInfo(FilePath) { WorkingDirectory = Path.GetDirectoryName(FilePath), UseShellExecute = false };
        var a = new List<string>();
        string useLayout=Layout;
        if (IsLiveSplit && Splits.Length!=0) {
            var sheet=SheetInfo.Read(Splits);
            if(sheet.Error.Length>0)throw new ArgumentException(sheet.Error);
            a.Add("-s \""+Splits+"\"");
            // LiveSplit 仅收到 -s 时可能沿用上次布局。明确传递表中可用的关联布局。
            if(useLayout.Length==0)useLayout=sheet.Linked;
        }
        if (IsLiveSplit && useLayout.Length!=0) a.Add("-l \""+useLayout+"\"");
        info.Arguments = string.Join(" ",a);
        return info;
    }
}

internal sealed partial class Choices
{
    internal readonly List<TimerChoice> Items = new List<TimerChoice>();
    internal bool Quick;
    internal string Warning="";
    internal TimerChoice First {get {return Items.FirstOrDefault();}}
    internal TimerChoice Preferred(int pid) {
        return (pid>0?Items.FirstOrDefault(i=>i.Pid==pid):null)??Items.FirstOrDefault(i=>i.Active)??First;
    }
    internal bool HasRunning {get{return Items.Any(i=>i.Active);}}
    internal readonly string Config;
    internal readonly List<string> RecentSplits=new List<string>(),RecentLayouts=new List<string>();
    internal readonly HashSet<string> Hidden=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal bool Imported;
    internal static string UserFile() {
        string root=Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if(string.IsNullOrWhiteSpace(root)||!Path.IsPathRooted(root)) root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root,"PinSplit","settings.xml");
    }
    static bool Local(string path) {
        return !string.IsNullOrEmpty(path) && path.Length>3 && path[1]==':' &&
               (path[2]=='\\'||path[2]=='/') && path.IndexOfAny(Path.GetInvalidPathChars())<0;
    }
    static XElement Read(string name) {
        var options=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=524288};
        using(var r=XmlReader.Create(name,options))return XElement.Load(r);
    }
    internal Choices():this(UserFile(),true) {}
    internal Choices(string config,bool discover) {
        Config=config;
        string source=config;
        if(!File.Exists(source) && discover){
            // V2 同目录升级只展示原先的 LiveSplit 选择，必须由用户再次确认。
            string old=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"空洞骑士计时器置顶.settings.xml");
            if(File.Exists(old)){ source=old; Imported=true; }
        }
        if(File.Exists(source)) {
            try {
                XElement root=Read(source);
                if(root.Name!="Timers") throw new FormatException();
                Quick=!Imported && (string)root.Attribute("format")=="4" && ((bool?)root.Attribute("quick")??false);
                LoadSheets(root);
                foreach(var elem in root.Elements("Hidden").Take(50)){
                    string value=(string)elem.Attribute("path");
                    if(!Imported && Local(value))Hidden.Add(value);
                }
                foreach(var item in root.Elements("Timer").Take(12)){
                    string path=(string)item.Attribute("path");
                    if(Imported && !TimerChoice.Same(Path.GetFileName(path),"LiveSplit.exe"))continue;
                    var entry=Add(path,"","");
                    if(entry==null && Items.Count==0){
                        Warning=UiText.Get("TimerMoved"); Quick=false;
                    }
                }
                if(Items.Count==0)Quick=false;
                foreach(var node in root.Elements("Recent").Take(24).Reverse()) AddRecent((string)node.Attribute("path"));
            }catch(Exception){Quick=false;Items.Clear();Sheet="";CustomLayout="";Warning=UiText.Get("BadSettings");}
        }
        if (discover) Discover();
        if (!HasSheetSetting && First!=null && First.IsLiveSplit)
            Sheet=Recents(First,".lss").FirstOrDefault()??"";
        if(!string.IsNullOrEmpty(Sheet) && !File.Exists(Sheet)) Quick=false;
    }
    internal TimerChoice Add(string path,string splits,string layout) {
        if(!Local(path) || !TimerChoice.Same(Path.GetExtension(path),".exe") || !File.Exists(path)) return null;
        path=Path.GetFullPath(path);
        var old=Items.FirstOrDefault(i=>TimerChoice.Same(i.FilePath,path));
        if(old!=null)return old;
        var item=new TimerChoice{FilePath=path,Splits=splits??"",Layout=layout??""};
        Items.Add(item);
        return item;
    }
    void Candidate(string file) {
        if(Local(file) && TimerChoice.Same(Path.GetFileName(file),"LiveSplit.exe") && !Hidden.Contains(file)) Add(file,"","");
    }
    static string RegisteredPath(){
        try{
            using(var sub=Registry.ClassesRoot.OpenSubKey(@".lss")) {
                string prog=sub==null?"LiveSplit.SplitsFile":sub.GetValue("") as string;
                if(string.IsNullOrWhiteSpace(prog)||prog.Contains(@"\"))return null;
                using(var key=Registry.ClassesRoot.OpenSubKey(prog+@"\shell\open\command")){
                    string cmd=key==null?null:key.GetValue("") as string;
                    if(string.IsNullOrWhiteSpace(cmd))return null;
                    int end=cmd.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
                    return end<0?null:cmd.Substring(0,end+4).Trim().Trim('"');
                }
            }
        }catch(Exception){return null;}
    }
    internal void Running() {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Items.RemoveAll(i=>!seen.Add(i.FilePath));
        foreach(var i in Items){i.Pid=0;i.Multiple=false;}
        int session;
        using(var self=Process.GetCurrentProcess())session=self.SessionId;
        var names=Items.Select(i=>Path.GetFileNameWithoutExtension(i.FilePath)).Concat(new[]{"LiveSplit"}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach(string name in names) {
            foreach(var p in Process.GetProcessesByName(name))using(p){
                try{
                    if(p.SessionId!=session||p.HasExited)continue;
                    string path=TimerChoice.Executable(p);
                    if(!Local(path))continue;
                    var item=Add(path,"","");
                    if(item==null)continue;
                    if(item.Pid!=0) { item.Multiple=true; item=item.Copy(); Items.Add(item); }
                    item.Pid=p.Id;
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
    }
    internal void Discover(){
        Running();
        Candidate(RegisteredPath());
        string here=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        // 只检查常用目录本身以及名称与 LiveSplit 相关的第一层子目录。
        var roots=new[]{here,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(profile,"Downloads"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")};
        foreach(string root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            if(!Local(root) || !Directory.Exists(root))continue;
            try{
                Candidate(Path.Combine(root,"LiveSplit.exe"));
                foreach(string dir in Directory.EnumerateDirectories(root,"*LiveSplit*",SearchOption.TopDirectoryOnly).Take(10))
                    Candidate(Path.Combine(dir,"LiveSplit.exe"));
            }catch(UnauthorizedAccessException){}catch(IOException){}catch(System.Security.SecurityException){}
        }
    }
    internal void AddRecent(string path) {
        if(!Local(path))return;
        var list=TimerChoice.Same(Path.GetExtension(path),".lss")?RecentSplits:
                 TimerChoice.Same(Path.GetExtension(path),".lsl")?RecentLayouts:null;
        if(list!=null) {
            list.RemoveAll(s=>TimerChoice.Same(s,path));list.Insert(0,path);
            if(list.Count>12)list.RemoveAt(list.Count-1);
        }
    }
    internal List<string> Recents(TimerChoice pick,string ext){
        var files=new List<string>();
        string current=ext==".lss"?Sheet:CustomLayout;
        if(!string.IsNullOrEmpty(current))files.Add(current);
        files.AddRange(ext==".lss"?RecentSplits:RecentLayouts);
        try{
            string cfg=pick==null||!pick.IsLiveSplit?null:Path.Combine(Path.GetDirectoryName(pick.FilePath),"settings.cfg");
            if(File.Exists(cfg)){
                var root=Read(cfg).Element(ext==".lss"?"RecentSplits":"RecentLayouts");
                if(root!=null)files.AddRange(root.Elements(ext==".lss"?"SplitsFile":"LayoutPath").Reverse().Take(16).Select(n=>n.Value));
            }
        }catch(Exception){}
        return files.Where(s=>Local(s)&&TimerChoice.Same(Path.GetExtension(s),ext)&&File.Exists(s))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
    }
    internal void Save(TimerChoice selected,bool quick) {
        var root=new XElement("Timers",new XAttribute("quick",quick),new XAttribute("format","4"),new XAttribute("sheet",Sheet),new XAttribute("layout",CustomLayout));
        foreach(var i in new[]{selected}.Concat(Items).GroupBy(i=>i.FilePath,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(12))
            root.Add(new XElement("Timer",new XAttribute("path",i.FilePath)));
        foreach(var path in new[]{Sheet,CustomLayout}.Concat(RecentSplits).Concat(RecentLayouts).Where(Local).Distinct(StringComparer.OrdinalIgnoreCase).Take(24))
            root.Add(new XElement("Recent",new XAttribute("path",path)));
        foreach(var path in Hidden.Where(s=>!TimerChoice.Same(s,selected.FilePath)).Take(50))
            root.Add(new XElement("Hidden",new XAttribute("path",path)));
        Directory.CreateDirectory(Path.GetDirectoryName(Config));
        using(var buffer=new MemoryStream()){
            root.Save(buffer);
            File.WriteAllBytes(Config,buffer.ToArray());
        }
    }
}