// Windows 桌面版 .NET Framework 4.8。只在《空洞骑士》位于前台时恢复计时器层级。
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;

[assembly: AssemblyTitle("PinSplit")]
[assembly: AssemblyProduct("PinSplit")]
[assembly: AssemblyDescription("Hollow Knight timer window manager")]
[assembly: AssemblyVersion("4.2.0.0")]
[assembly: AssemblyFileVersion("4.2.0.0")]

internal static class Launcher
{
    const string Title = "PinSplit";
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
    [STAThread]
    static void Main(string[] args)
    {
        bool first;
        using (var gate = new Mutex(true, @"Local\PinSplit.Community.HK", out first))
        {
            if (!first)
            {
                try { using (var other=EventWaitHandle.OpenExisting(ShowPickerEvent)) other.Set(); }
                catch (WaitHandleCannotBeOpenedException) { }
                return;
            }
            try
            {
                SetCurrentProcessExplicitAppUserModelID("PinSplit.Community.HK");
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var target=Pick(args,null);
                if (target==null) return;
                using (var app = new Watcher(target)) Application.Run(app);
            }
            catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Information); }
            finally { gate.ReleaseMutex(); }
        }
    }
    internal const string ShowPickerEvent=@"Local\PinSplit.Community.HK.Choose";
    internal static Process Pick(string[] args, Process current)
    {
        var list=new Choices();
        var initial=list.Preferred(current==null?0:current.Id);
        string note=list.Warning;
        bool force=current!=null || (Control.ModifierKeys & Keys.Shift)!=0 || list.Items.Count(i=>i.Active)>1;
        if (!force && note=="" && initial!=null) {
            try {
                if (args.Length==0 && list.Quick) return Connect(list.Target(initial),!list.HasRunning);
                if (args.Length==1 && !list.HasRunning && list.Quick && TimerChoice.Same(Path.GetExtension(args[0]),".lss")) {
                    var ls=list.Items.FirstOrDefault(i=>i.IsLiveSplit);
                    if (ls!=null && ls.Pid==0) {
                        var oneRun=ls.Copy();
                        oneRun.Splits=Path.GetFullPath(args[0]);
                        oneRun.Layout="";
                        return Connect(oneRun,true);
                    }
                    if (ls!=null) initial=ls;
                }
            } catch (Exception e) { note=e.Message; }
        }
        var picker=new TimerPicker(list,initial,note);
        if (args.Length!=0) picker.AcceptFiles(args);
        return picker.Window.ShowDialog()==true ? picker.Result : null;
    }

    internal static Process FindTimer(string path, int preferredId)
    {
        int session;
        using (var self=Process.GetCurrentProcess()) session=self.SessionId;
        Process selected=null;
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path))) {
            try {
                if (p.SessionId==session && !p.HasExited && TimerChoice.Same(TimerChoice.Executable(p),path)
                    && (selected==null || p.Id==preferredId)) {
                    if (selected!=null) selected.Dispose();
                    selected=p;
                }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            finally { if (p!=selected) p.Dispose(); }
        }
        return selected;
    }

    internal static Process Connect(TimerChoice choice,bool launchIfMissing,bool differentVersionConfirmed=false)
    {
        TimerChoice.ValidateApp(choice.FilePath);
        Process found=FindTimer(choice.FilePath,choice.Pid);
        if(found!=null) {
            if(choice.Pid!=0 && found.Id!=choice.Pid) {found.Dispose(); throw new InvalidOperationException(UiText.Get("Closed"));}
            return found;
        }
        if(choice.Pid!=0||!launchIfMissing)throw new InvalidOperationException(UiText.Get("OpenFirst"));
        var start=choice.StartInfo();
        // 解析计时表和启动之间再次核实，防止同时手动打开产生第二个窗口。
        found=FindTimer(choice.FilePath,0);
        if(found!=null)return found;
        if(choice.IsLiveSplit){
            int session;
            using(var self=Process.GetCurrentProcess())session=self.SessionId;
            foreach(var p in Process.GetProcessesByName("LiveSplit"))using(p){
                if(p.SessionId!=session||p.HasExited)continue;
                string path=TimerChoice.Executable(p);
                if(!differentVersionConfirmed || path==null || TimerChoice.Same(path,choice.FilePath))
                    throw new InvalidOperationException(UiText.Get("JustStarted"));
            }
        }
        Process app=Process.Start(start);
        if (app==null) throw new InvalidOperationException(UiText.Get("OpenFailed"));
        return app;
    }
}

internal sealed class Watcher : ApplicationContext
{
    const int GWL_EXSTYLE = -20, WS_EX_TOPMOST = 8;
    const uint GW_HWNDNEXT = 2, GW_OWNER = 4;
    const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 16,
               SWP_NOOWNERZORDER = 512, SWP_ASYNCWINDOWPOS = 16384;
    const uint MoveFlags = SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE |
                           SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS;
    static readonly IntPtr Topmost = new IntPtr(-1), NotTopmost = new IntPtr(-2);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder name, int max);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    delegate bool WindowVisitor(IntPtr h, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor, IntPtr arg);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after,
        int x, int y, int width, int height, uint flags);

    Process timer;
    string displayName;
    bool liveSplit, selecting, paused;
    readonly EventWaitHandle openPicker=new EventWaitHandle(false,EventResetMode.AutoReset,Launcher.ShowPickerEvent);
    readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly Icon icon;
    IntPtr timerWindow, temporary, lastForeground;
    uint lastPid;
    bool inGame, sent;
    int repairs;
    string status, statusKey;

    internal Watcher(Process process)
    {
        using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Pin.ico"))
            icon = new Icon(source, SystemInformation.SmallIconSize);
        tray.Icon = icon;
        float dpi;
        using(var g=menu.CreateGraphics())dpi=g.DpiX/96f;
        menu.Font=new Font("Microsoft YaHei UI",9.75f);
        menu.BackColor=Color.FromArgb(252,253,255);
        menu.ForeColor=Color.FromArgb(26,44,64);
        menu.ShowImageMargin=false;menu.ShowCheckMargin=false;menu.DropShadowEnabled=true;
        menu.Renderer=new TrayTheme(icon,dpi);
        menu.Items.Add(UiText.Get("TrayOpen"),null,delegate { Choose(); }).Tag="home";
        var toggle=new ToolStripMenuItem(UiText.Get("TrayPause")){Tag="pause"};
        toggle.Click+=delegate {
            paused=!paused;
            toggle.Text=paused?UiText.Get("TrayResume"):UiText.Get("TrayPause");
            toggle.Tag=paused?"resume":"pause";
            if(paused){ UndoTemporary(); Status("TrayPaused"); }
            else if(!timer.HasExited) Check(GetForegroundWindow());
        };
        menu.Items.Add(toggle);
        menu.Items.Add(UiText.Get("SwitchTray"),null,delegate{UiText.Toggle();}).Tag="language";
        menu.Items.Add(new ToolStripSeparator());
        var exit=menu.Items.Add(UiText.Get("TrayExit"),null,delegate {ExitThread();});
        exit.AccessibleName=UiText.Get("TrayExitAccessible");
        exit.Tag="exit";
        int edge=(int)Math.Round(dpi*6);
        int width=(int)Math.Round(dpi*248);
        menu.Padding=new Padding(edge);
        int total=2*edge;
        foreach(ToolStripItem item in menu.Items){
            bool sep=item is ToolStripSeparator;
            item.AutoSize=false;item.Margin=Padding.Empty;item.Padding=Padding.Empty;
            int height=(int)Math.Round(dpi*(sep?9:37));
            item.Size=new Size(width,height);total+=height;
        }
        menu.AutoSize=false;menu.Size=new Size(width+2*edge,total);
        menu.Padding=new Padding(edge);
        menu.Opening+=delegate {menu.Invalidate(true);};
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object sender,MouseEventArgs e) {if(e.Button==MouseButtons.Left)Choose();};
        SetTarget(process);
        UiText.Changed+=LanguageChanged;
        tray.Visible = true;
        pulse.Tick += delegate {
            try
            {
                if (!selecting&&openPicker.WaitOne(0)) { Choose();return; }
                if (timer.HasExited) { if(!selecting)ExitThread(); return; }
                if(!paused) Check(GetForegroundWindow());
            }
            catch (InvalidOperationException) { ExitThread(); }
            catch (System.ComponentModel.Win32Exception) { Status("TrayReadError"); }
        };
        pulse.Interval = 200;
        pulse.Start();
    }

    void LanguageChanged(){
        foreach(ToolStripItem entry in menu.Items){
            switch(entry.Tag as string){
                case "home":entry.Text=UiText.Get("TrayOpen");break;
                case "pause":case "resume":entry.Text=UiText.Get(paused?"TrayResume":"TrayPause");break;
                case "language":entry.Text=UiText.Get("SwitchTray");break;
                case "exit":
                    entry.Text=UiText.Get("TrayExit");
                    entry.AccessibleName=UiText.Get("TrayExitAccessible");break;
            }
        }
        menu.Invalidate(true);
        if(!string.IsNullOrEmpty(statusKey))Status(statusKey);
    }
    sealed class TrayTheme:ToolStripProfessionalRenderer {
        readonly Icon brand;
        readonly float dpi;
        internal TrayTheme(Icon image,float scale){brand=image;dpi=scale;RoundedEdges=false;}
        int Px(float n){return (int)Math.Round(n*dpi);}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
            e.Graphics.Clear(Color.FromArgb(252,253,255));
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            if(!e.Item.Selected)return;
            var g=e.Graphics;
            var save=g.Save();
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int d=Px(14),w=e.Item.Width,h=e.Item.Height;
            using(var path=new System.Drawing.Drawing2D.GraphicsPath())
            using(var brush=new SolidBrush(Color.FromArgb(229,241,254))) {
                path.AddArc(0,0,d,d,180,90);path.AddArc(w-d-1,0,d,d,270,90);
                path.AddArc(w-d-1,h-d-1,d,d,0,90);path.AddArc(0,h-d-1,d,d,90,90);
                path.CloseFigure();g.FillPath(brush,path);
            }
            g.Restore(save);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
            var g=e.Graphics; string mode=e.Item.Tag as string;
            int w=e.Item.Width,h=e.Item.Height;
            var pos=g.Save();
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(mode=="home"){
                int n=Px(18);g.DrawIcon(brand,new Rectangle(Px(10),(h-n)/2,n,n));
            } else {
            g.TranslateTransform(Px(10),h/2f-9*dpi);g.ScaleTransform(dpi,dpi);
                if(mode=="language"){
                    using(var pen=new Pen(Color.FromArgb(35,99,163),1.3f)){
                        g.DrawEllipse(pen,1.5f,1.5f,15f,15f);
                        g.DrawEllipse(pen,5.5f,1.5f,7f,15f);
                        g.DrawLine(pen,1.5f,9,16.5f,9);
                    }
                }else if(mode=="pause" || mode=="resume") {
                    using(var brush=new SolidBrush(mode=="pause"?Color.FromArgb(22,106,197):Color.FromArgb(3,138,115))) {
                        g.FillEllipse(brush,0.7f,0.7f,16.6f,16.6f);
                    }
                    if(mode=="pause"){
                        g.FillRectangle(Brushes.White,6,5.4f,2,7.2f);g.FillRectangle(Brushes.White,10,5.4f,2,7.2f);
                    }else g.FillPolygon(Brushes.White,new[]{new PointF(7,5),new PointF(13,9),new PointF(7,13)});
                }else{
                    using(var p=new Pen(Color.FromArgb(81,100,123),1.6f)){
                        p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                        g.DrawArc(p,2,2.3f,14,14,-53,286);g.DrawLine(p,9,1,9,8);
                    }
                }
            }
            g.Restore(pos);
            var flags=TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g,e.Item.Text,e.TextFont,new Rectangle(Px(38),0,w-Px(43),h),e.Item.Selected?Color.FromArgb(10,82,160):Color.FromArgb(29,47,66),flags);
            if(mode=="exit")using(var note=new Font(e.TextFont.FontFamily,8.6f))
                TextRenderer.DrawText(g,UiText.Get("TrayExitDetail"),note,new Rectangle(0,0,w-Px(11),h),Color.FromArgb(95,111,132),flags|TextFormatFlags.Right);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
            using(var p=new Pen(Color.FromArgb(219,228,237)))e.Graphics.DrawLine(p,Px(9),e.Item.Height/2,e.Item.Width-Px(9),e.Item.Height/2);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
            using(var p=new Pen(Color.FromArgb(193,209,224)))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
    }

    void SetTarget(Process next)
    {
        if (timer!=null) {
            UndoTemporary();
            timer.Dispose();
        }
        timer = next;
        displayName = Path.GetFileNameWithoutExtension(TimerChoice.Executable(next)??UiText.Get("TrayFallback"));
        liveSplit=displayName.Equals("LiveSplit",StringComparison.OrdinalIgnoreCase);
        if(displayName.Length>17)displayName=displayName.Substring(0,16)+"…";
        timerWindow=lastForeground=IntPtr.Zero;
        lastPid=0; inGame=sent=false; repairs=0;
        pulse.Interval=200;
        Status(paused?"TrayPaused":"TrayWaiting");
    }

    void Choose()
    {
        if (selecting) return;
        selecting=true;
        try {
            var next=Launcher.Pick(new string[0],timer);
            if (next!=null) SetTarget(next);
        }
        catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message,UiText.Get("TrayChange")); }
        finally { openPicker.Reset();selecting=false; }
    }

    void Status(string message)
    {
        statusKey=message;
        string next=displayName+" · "+UiText.Get(message)+" · "+UiText.Format("TrayStats",repairs);
        if(next.Length>63)next=next.Substring(0,63);
        if (status != next) { tray.Text = next; status = next; }
    }

    static uint Owner(IntPtr h)
    {
        uint id;
        return h != IntPtr.Zero && GetWindowThreadProcessId(h, out id) != 0 ? id : 0;
    }

    static bool IsKnight(uint pid)
    {
        if (pid == 0) return false;
        try
        {
            using (var p = Process.GetProcessById((int)pid))
                return p.ProcessName.Equals("hollow_knight", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    // 某些系统会把同一进程的输入法提示窗当作 MainWindowHandle。
    // LiveSplit 认 WinForms 主窗体。其他桌面程序按标题和窗口样式筛选。
    IntPtr FindTimerWindow()
    {
        IntPtr best = IntPtr.Zero;
        int bestScore = -1;
        var text = new StringBuilder(256);
        EnumWindows(delegate(IntPtr h, IntPtr unused) {
            if (Owner(h) != timer.Id || !IsWindowVisible(h) ||
                GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
            if (GetClassName(h, text, text.Capacity) == 0) return true;
            string cls=text.ToString();
            if (liveSplit && !cls.StartsWith("WindowsForms10.Window.",StringComparison.Ordinal)) return true;
            int flags=GetWindowLong(h,GWL_EXSTYLE);
            if (!liveSplit && ((flags&0x08000000)!=0 || cls.StartsWith("UAC",StringComparison.OrdinalIgnoreCase)
                || cls=="tooltips_class32" || cls=="#32768" || cls=="IME")) return true;
            int score=(flags&0x40000)!=0 ? 1:0;
            if(GetWindowText(h,text,text.Capacity)>0 && (!liveSplit ||
                text.ToString().IndexOf("LiveSplit",StringComparison.OrdinalIgnoreCase)>=0)) score+=2;
            if(!liveSplit && (flags&0x80)!=0 && score==0) return true;
            if (score > bestScore) { best = h; bestScore = score; }
            return score < 3;
        }, IntPtr.Zero);
        return best;
    }

    // 从最上方开始查找，只有游戏排在计时器之前才需要干预。
    static bool GameAbove(IntPtr game, IntPtr clock)
    {
        IntPtr h = GetTopWindow(IntPtr.Zero);
        for (int n = 0; n < 512 && h != IntPtr.Zero; n++, h = GetWindow(h, GW_HWNDNEXT))
        {
            if (h == clock) return false;
            if (h == game) return true;
        }
        return false;
    }

    void Check(IntPtr foreground)
    {
        uint pid = Owner(foreground);
        if (lastForeground != foreground || lastPid != pid)
        {
            sent = false;
            lastForeground = foreground;
            lastPid = pid;
            inGame = IsKnight(pid);
            pulse.Interval = inGame ? 100 : 200;
        }
        if (!inGame || !IsWindowVisible(foreground) || IsIconic(foreground))
        {
            UndoTemporary();
            Status("TrayWaiting");
            return;
        }
        if (Owner(timerWindow) != timer.Id || !IsWindowVisible(timerWindow))
        {
            timerWindow = FindTimerWindow();
            sent = false;
        }
        IntPtr h = timerWindow;
        if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h) || Owner(h) != timer.Id)
        {
            Status("TrayHidden");
            return;
        }
        if (GameAbove(foreground, h))
        {
            if (sent && pulse.Interval < 450) { pulse.Interval = 450; return; }
            bool pinned = (GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
            // 已置顶时在同类窗口中排到最前，其他情况只为本次游戏临时置顶。
            if (!SetWindowPos(h, pinned ? IntPtr.Zero : Topmost, 0, 0, 0, 0, MoveFlags))
            {
                Status("TrayPermission");
                return;
            }
            if (!pinned) temporary = h;
            sent = true;
            Status("TrayRestoring");
            return;
        }
        if (sent)
        {
            sent = false;
            pulse.Interval = 100;
            repairs++;
        }
        Status("TrayActive");
    }

    void UndoTemporary()
    {
        if (temporary == IntPtr.Zero) return;
        if (Owner(temporary) == timer.Id)
            SetWindowPos(temporary, NotTopmost, 0, 0, 0, 0, MoveFlags);
        temporary = IntPtr.Zero;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UiText.Changed-=LanguageChanged;
            pulse.Dispose();
            UndoTemporary();
            openPicker.Dispose();
            timer.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu.Font.Dispose();
            menu.Dispose();
            if (icon != null) icon.Dispose();
        }
        base.Dispose(disposing);
    }
}