using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Shell;
using Microsoft.Win32;

internal sealed class RecentFile {
    public string FilePath{get;set;}
    public string Title{get{return Path.GetFileName(FilePath);}}
    public string Folder{get{return Path.GetDirectoryName(FilePath);}}
}
internal sealed class SegmentEntry {
    public string Name {get;set;}
    public string Number {get;set;}
}
internal sealed class TimerPicker {
    readonly Choices choices;
    internal readonly Window Window;
    readonly ListBox apps,files;
    readonly DispatcherTimer detector=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
    internal TimerChoice Selection {get{return apps.SelectedItem as TimerChoice;}}
    internal Process Result;
    string mark,historyExt;
    SheetInfo sheet;
    bool browsing,expanded,initialized,launchTouched;
    string lastChoice;
    bool fitHeight=true, previouslyRunning;
    T Get<T>(string name) where T:class {return (T)Window.FindName(name);}
    Button Btn(string name){return Get<Button>(name);}
    TextBlock Text(string name){return Get<TextBlock>(name);}
    Popup Pop(string name){return Get<Popup>(name);}
    void Visible(string name,bool show){Get<FrameworkElement>(name).Visibility=show?Visibility.Visible:Visibility.Collapsed;}
    bool HelpOpen {get{return Get<Border>("Guide").Visibility==Visibility.Visible;}}
    bool MenuOpen {get{return Pop("VersionMenu").IsOpen||Pop("History").IsOpen||Pop("Segments").IsOpen;}}
    bool LaunchRequested {get{return Get<CheckBox>("LaunchIfMissing").IsChecked==true;}}
    internal TimerPicker(Choices state,TimerChoice initial,string warning){
        choices=state;
        var binary=Assembly.GetExecutingAssembly();
        using(var s=binary.GetManifestResourceStream("TimerPicker.xaml"))Window=(Window)XamlReader.Load(s);
        using(var s=binary.GetManifestResourceStream("Pin.ico")){
            var frames=BitmapDecoder.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
            Get<Image>("Logo").Source=frames.OrderByDescending(f=>f.PixelWidth).First();
            Window.Icon=frames.First(f=>f.PixelWidth==32);
        }
        UiText.Apply(Window);
        ConfigureWindow();
        Btn("LanguageButton").Click+=delegate {UiText.Toggle();};
        Get<Grid>("WindowBar").SizeChanged+=delegate {FitLanguage();};
        apps=Get<ListBox>("Apps"); files=Get<ListBox>("RecentFiles");
        apps.ItemsSource=choices.Items;
        apps.SelectedItem=(initial!=null&&initial.Active)?initial:choices.Preferred(0);
        Pop("VersionMenu").PlacementTarget=Btn("Version");
        apps.SelectionChanged+=delegate {if(initialized)Refresh();};
        apps.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
            var click=ItemsControl.ContainerFromElement(apps,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(click!=null){apps.SelectedItem=click.Content;CloseMenus();}
        };
        files.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
            var click=ItemsControl.ContainerFromElement(files,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(click!=null){files.SelectedItem=click.Content;AcceptRecent();}
        };
        apps.PreviewKeyDown+=MenuKeys;files.PreviewKeyDown+=MenuKeys;
        Btn("Version").Click+=delegate {ShowVersions();};
        Btn("Browse").Click+=delegate {Browse(".exe");};
        Btn("Reload").Click+=delegate {Reload();ShowVersions();};
        Btn("PickSplits").Click+=delegate(object sender,RoutedEventArgs e){if(e.OriginalSource==sender)Browse(".lss");};
        Btn("CountButton").Click+=delegate(object sender,RoutedEventArgs e){e.Handled=true;ShowSegments();};
        Get<ListBox>("SegmentList").PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.F2){e.Handled=true;if(!e.IsRepeat)UiText.Toggle();return;}
            if(e.Key==Key.Escape||e.Key==Key.Enter){e.Handled=true;CloseMenus();Btn("CountButton").Focus();}
        };
        if(!SystemParameters.ClientAreaAnimation){
            foreach(var name in new[]{"VersionMenu","History","Segments"})Pop(name).PopupAnimation=PopupAnimation.None;
        }
        Btn("RecentSplits").Click+=delegate {History(".lss");};
        Btn("RecentLayout").Click+=delegate {History(".lsl");};
        Btn("HistoryBrowse").Click+=delegate {Browse(historyExt);};
        Btn("HistoryReset").Click+=delegate {CloseMenus();SetFile(historyExt,"");};
        Btn("PickLayout").Click+=delegate {Browse(".lsl");};
        Btn("ResetLayout").Click+=delegate {SetFile(".lsl","");};
        Btn("Options").Click+=delegate {Expand(!expanded);};
        Btn("Help").Click+=delegate {Guide(true);};
        Btn("Dismiss").Click+=delegate {Guide(false);};
        Btn("Close").Click+=delegate {Window.Close();};
        Btn("Minimize").Click+=delegate {CloseMenus();SystemCommands.MinimizeWindow(Window);};
        Btn("Maximize").Click+=delegate {ToggleMaximize();};
        Btn("Launch").Click+=delegate {Start();};
        Get<CheckBox>("LaunchIfMissing").Click+=delegate {launchTouched=true;Refresh();};
        Get<CheckBox>("Quick").IsChecked=choices.Quick;
        AnimateToggle(Get<CheckBox>("Quick"),true);
        AnimateToggle(Get<CheckBox>("LaunchIfMissing"),false);
        Get<CheckBox>("Quick").Click+=delegate {Refresh();};
        Window.PreviewKeyDown+=Keys;
        Window.PreviewDragOver+=delegate(object sender,DragEventArgs e){
            bool ok=!HelpOpen&&e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;Visible("DropZone",ok);e.Handled=true;
        };
        Window.PreviewDragLeave+=delegate {Visible("DropZone",false);};
        Window.PreviewDrop+=delegate(object sender,DragEventArgs e) {
            Visible("DropZone",false);e.Handled=true;
            if(!HelpOpen&&e.Data.GetDataPresent(DataFormats.FileDrop))AcceptFiles((string[])e.Data.GetData(DataFormats.FileDrop));
        };
        Window.ContentRendered+=delegate {if(!detector.IsEnabled)detector.Start();};
        Window.Closed+=delegate {UiText.Changed-=LanguageChanged;detector.Stop();if(motion!=null)motion.Stop();CloseMenus();};
        detector.Tick+=delegate {
            if(browsing||MenuOpen||HelpOpen)return;
            try{
                var old=Selection;int id=old==null?0:old.Pid;
                choices.Running();if(mark!=Signature())Bind(old,id);
            }catch(Exception){}
        };
        mark=Signature();
        initialized=true;
        UpdateInfo();Refresh();Expand(false);FitLanguage();
        UiText.Changed+=LanguageChanged;
        if(!string.IsNullOrEmpty(warning))Error(warning);
    }
    void FitLanguage(){
        double width=Get<Grid>("WindowBar").ActualWidth;
        double available=width>0?width:Window.Width;
        bool fit=available>567;
        Visible("Tagline",fit);
        Visible("TitleDivider",fit);
        Text("SheetInfo").MaxWidth=Math.Max(122,Math.Min(345,available-357));
        Text("AppName").MaxWidth=Math.Max(140,Math.Min(320,available-313));
    }
    void LanguageChanged(){
        string previous=Text("Error").Text;
        CloseMenus();
        UiText.Apply(Window);
        if(sheet!=null)sheet.Error=UiText.Relabel(sheet.Error);
        var selected=Selection;
        initialized=false;
        apps.Items.Refresh();
        if(selected!=null)apps.SelectedItem=selected;
        initialized=true;
        Refresh();
        if(!string.IsNullOrEmpty(previous) && Text("Error").Text=="")Error(UiText.Relabel(previous));
        string label=UiText.Get(Window.WindowState==WindowState.Maximized?"Restore":"Maximize");
        Btn("Maximize").ToolTip=label;
        System.Windows.Automation.AutomationProperties.SetName(Btn("Maximize"),label);
        System.Windows.Automation.AutomationProperties.SetName(Btn("Options"),UiText.Get(expanded?"Collapse":"Expand"));
        FitLanguage();
    }
    static void AnimateToggle(CheckBox control,bool slider){
        // 模板始终绑定实际状态。动画仅在可见控件交互时播放，不决定最终状态。
        RoutedEventHandler animate=delegate {
            if(!control.IsVisible || !SystemParameters.ClientAreaAnimation)return;
            bool on=control.IsChecked==true;
            var surface=(Border)control.Template.FindName(slider?"On":"Fill",control);
            if(surface==null)return;
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            var duration=new Duration(TimeSpan.FromMilliseconds(slider?160:135));
            surface.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(on?0:1,on?1:0,duration){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
            if(slider){
                var thumb=(FrameworkElement)control.Template.FindName("SwitchThumb",control);
                var offset=new TranslateTransform();
                thumb.RenderTransform=offset;
                offset.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(on?-18:18,0,duration){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
            }else{
                var tick=(FrameworkElement)control.Template.FindName("Tick",control);
                var scale=new ScaleTransform();
                tick.RenderTransform=scale;
                var transition=new DoubleAnimation(on?.4:1,on?1:.4,duration){EasingFunction=ease,FillBehavior=FillBehavior.Stop};
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,transition);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,transition);
            }
        };
        control.Checked+=animate;control.Unchecked+=animate;
    }
    void CloseMenus(){Pop("Segments").IsOpen=false;Pop("VersionMenu").IsOpen=false;Pop("History").IsOpen=false;}
    void ConfigureWindow(){
        // Windows 负责标题栏的拖动、双击和窗口边缘缩放。控件只负责各自的命令。
        var chrome=new WindowChrome {
            CaptionHeight=40, ResizeBorderThickness=new Thickness(5),
            CornerRadius=new CornerRadius(0), GlassFrameThickness=new Thickness(0), UseAeroCaptionButtons=false
        };
        WindowChrome.SetWindowChrome(Window,chrome);
        WindowChrome.SetIsHitTestVisibleInChrome(Get<StackPanel>("SysButtons"),true);
        Window.SourceInitialized+=delegate {
            var hwnd=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(Window).Handle);
            if(hwnd!=null)hwnd.AddHook(ResizeMessage);
        };
        Window.Width=Math.Max(Window.MinWidth,Math.Min(654,SystemParameters.WorkArea.Width-18));
        Get<ScrollViewer>("Body").MaxHeight=Math.Max(215,SystemParameters.WorkArea.Height-76);
        Window.StateChanged+=delegate {CloseMenus();WindowMode();};
        Window.SizeChanged+=delegate {
            if(!Window.IsVisible||Window.WindowState==WindowState.Minimized||double.IsNaN(Window.Top))return;
            var source=PresentationSource.FromVisual(Window);
            if(source==null||source.CompositionTarget==null)return;
            var area=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(Window).Handle).WorkingArea;
            var m=source.CompositionTarget.TransformFromDevice;
            var bottom=m.Transform(new Point(area.Right,area.Bottom));
            var top=m.Transform(new Point(area.Left,area.Top));
            if(Window.WindowState==WindowState.Normal && Window.SizeToContent==SizeToContent.Height){
                Get<ScrollViewer>("Body").MaxHeight=Math.Max(215,bottom.Y-top.Y-76);
                if(Window.Top+Window.ActualHeight>bottom.Y-8)Window.Top=Math.Max(top.Y+5,bottom.Y-Window.ActualHeight-8);
            }
        };
        Window.LocationChanged+=delegate{if(MenuOpen) CloseMenus();};
    }
    IntPtr ResizeMessage(IntPtr handle,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x0214)fitHeight=false; // WM_SIZING，保留手动设置的窗口高度。
        return IntPtr.Zero;
    }
    void ToggleMaximize(){
        CloseMenus();
        if(Window.WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(Window);
        else SystemCommands.MaximizeWindow(Window);
    }
    void WindowMode(){
        bool max=Window.WindowState==WindowState.Maximized;
        Visible("MaxSymbol",!max);Visible("RestoreSymbol",max);
        Btn("Maximize").ToolTip=max?UiText.Get("Restore"):UiText.Get("Maximize");
        System.Windows.Automation.AutomationProperties.SetName(Btn("Maximize"),max?UiText.Get("Restore"):UiText.Get("Maximize"));
        if(Window.WindowState==WindowState.Minimized)return;
        Get<Border>("Frame").BorderThickness=max?new Thickness(0):new Thickness(1);
        var frame=Get<Border>("Frame");
        frame.Margin=new Thickness(0);
        Get<ScrollViewer>("Body").MaxHeight=double.PositiveInfinity;
        Window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate {
            if(!Window.IsVisible||Window.WindowState==WindowState.Minimized)return;
            var visual=PresentationSource.FromVisual(Window);
            if(visual==null||visual.CompositionTarget==null)return;
            var screen=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(Window).Handle).WorkingArea;
            var transform=visual.CompositionTarget.TransformFromDevice;
            if(Window.WindowState==WindowState.Maximized){
                var a=Window.PointToScreen(new Point(0,0));
                var b=Window.PointToScreen(new Point(Window.ActualWidth,Window.ActualHeight));
                frame.Margin=new Thickness(Math.Max(0,(screen.Left-a.X)*transform.M11),Math.Max(0,(screen.Top-a.Y)*transform.M22),
                    Math.Max(0,(b.X-screen.Right)*transform.M11),Math.Max(0,(b.Y-screen.Bottom)*transform.M22));
            }else if(fitHeight){
                Get<ScrollViewer>("Body").MaxHeight=Math.Max(215,screen.Height*transform.M22-76);
                Window.SizeToContent=SizeToContent.Height;
            }
        }));
    }
    void Guide(bool open){
        CloseMenus();Visible("Guide",open);Get<StackPanel>("Panel").IsEnabled=!open;
        if(open)Btn("Dismiss").Focus();else Btn("Help").Focus();
    }
    DispatcherTimer motion;
    void Expand(bool show){
        CloseMenus();
        if(motion!=null){motion.Stop();motion=null;}
        expanded=show;
        var box=Get<StackPanel>("Details");
        var arrow=Get<System.Windows.Shapes.Path>("Chevron");
        var rotate=arrow.RenderTransform as RotateTransform;
        if(rotate==null){rotate=new RotateTransform();arrow.RenderTransform=rotate;}
        System.Windows.Automation.AutomationProperties.SetName(Btn("Options"),show?UiText.Get("Collapse"):UiText.Get("Expand"));
        double from=box.Visibility==Visibility.Visible?box.ActualHeight:0;
        double alpha=box.Visibility==Visibility.Visible?box.Opacity:0;
        double oldAngle=rotate.Angle;
        double endAngle=show?180:0;
        bool animate=Window.IsVisible && SystemParameters.ClientAreaAnimation;
        box.Height=double.NaN;Visible("Details",show||animate);
        if(!animate){box.Opacity=1;rotate.Angle=endAngle;return;}
        box.Measure(new Size(Math.Max(330,box.ActualWidth),double.PositiveInfinity));
        double to=show?Math.Max(66,box.DesiredSize.Height-box.Margin.Top-box.Margin.Bottom):0;
        box.Height=from;box.Opacity=alpha;
        var time=Stopwatch.StartNew();
        var clock=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(15)};
        motion=clock;
        clock.Tick+=delegate {
            if(clock!=motion){clock.Stop();return;}
            double t=Math.Min(1.0,time.Elapsed.TotalMilliseconds/(show?176:144));
            double eased=1-Math.Pow(1-t,3);
            box.Height=Math.Max(0,from+(to-from)*eased);
            box.Opacity=alpha+((show?1:0)-alpha)*eased;
            rotate.Angle=oldAngle+(endAngle-oldAngle)*eased;
            if(t>=1){
                clock.Stop();motion=null;
                Visible("Details",show);box.Height=double.NaN;box.Opacity=1;rotate.Angle=endAngle;
            }
        };
        clock.Start();
    }
    void Keys(object sender,KeyEventArgs e){
        if(e.Key==Key.Escape){e.Handled=true;if(MenuOpen)CloseMenus();else if(HelpOpen)Guide(false);else Window.Close();return;}
        if(e.Key==Key.F2){e.Handled=true;if(!e.IsRepeat)UiText.Toggle();return;}
        if(e.Key==Key.F1){e.Handled=true;Guide(!HelpOpen);return;}
        if(HelpOpen||MenuOpen)return;
        if(e.Key==Key.F5){e.Handled=true;Reload();return;}
        if(Keyboard.Modifiers!=ModifierKeys.Control)return;
        if(e.Key==Key.O||e.Key==Key.S){e.Handled=true;Browse(".lss");}
        if(e.Key==Key.P){e.Handled=true;Browse(".exe");}
        if(e.Key==Key.L){e.Handled=true;Expand(true);Browse(".lsl");}
    }
    void MenuKeys(object sender,KeyEventArgs e){
        if(e.Key==Key.F2){e.Handled=true;if(!e.IsRepeat)UiText.Toggle();return;}
        if(e.Key==Key.Escape){e.Handled=true;CloseMenus();}
        if(e.Key==Key.Enter){e.Handled=true;if(sender==files)AcceptRecent();else CloseMenus();}
    }
    void Error(string message){Text("Error").Text=message??"";Visible("Error",!string.IsNullOrEmpty(message));}
    string Signature(){return string.Join(";",choices.Items.Select(t=>t.FilePath+"|"+t.Pid));}
    void Bind(TimerChoice old,int id){
        var t=id==0?null:choices.Items.FirstOrDefault(i=>i.Pid==id);
        if(t==null&&old!=null)t=choices.Items.FirstOrDefault(i=>TimerChoice.Same(i.FilePath,old.FilePath));
        if(t==null||(!t.Active && choices.HasRunning))t=choices.Preferred(id);
        initialized=false;apps.Items.Refresh();apps.SelectedItem=t??choices.First;initialized=true;
        mark=Signature();Refresh();
    }
    void Reload(){
        var old=Selection; int id=old==null?0:old.Pid;
        choices.Discover();UpdateInfo();Bind(old,id);
    }
    void ShowVersions(){
        Pop("History").IsOpen=false;Visible("NoApps",choices.Items.Count==0);
        var versionMenu=Pop("VersionMenu");
        ((FrameworkElement)versionMenu.Child).Width=Math.Max(320,Math.Min(772,Btn("Version").ActualWidth+18));
        versionMenu.IsOpen=true;
        if(Selection!=null){apps.ScrollIntoView(Selection);apps.Focus();}else Btn("Browse").Focus();
    }
    void History(string ext){
        historyExt=ext;Pop("VersionMenu").IsOpen=false;
        var paths=choices.Recents(Selection,ext);
        files.ItemsSource=paths.Select(p=>new RecentFile{FilePath=p}).ToArray();
        files.SelectedIndex=paths.FindIndex(p=>TimerChoice.Same(p,ext==".lss"?choices.Sheet:choices.CustomLayout));
        if(files.SelectedIndex>=0)files.ScrollIntoView(files.SelectedItem);
        Visible("NoHistory",paths.Count==0);
        Btn("HistoryReset").Content=ext==".lss"?UiText.Get("UseLast"):UiText.Get("UseLinked");
        var popup=Pop("History");
        popup.PlacementTarget=Btn(ext==".lss"?"RecentSplits":"RecentLayout");
        double size=Math.Min(494,Math.Max(290,Get<StackPanel>("Panel").ActualWidth-12));
        ((FrameworkElement)popup.Child).Width=size;
        popup.HorizontalOffset=ext==".lss"?-size+82:-size+42;
        popup.IsOpen=true;files.Focus();
    }
    void AcceptRecent(){
        var file=files.SelectedItem as RecentFile;
        if(file!=null){CloseMenus();AcceptFiles(new[]{file.FilePath});}
    }
    void ShowSegments(){
        if(sheet==null || sheet.Names.Count==0 || sheet.Error!="")return;
        CloseMenus();
        var list=Get<ListBox>("SegmentList");
        var entries=sheet.Names.Select((name,i)=>new SegmentEntry{Number=(i+1).ToString("D2"),Name=string.IsNullOrWhiteSpace(name)?UiText.Get("Unnamed"):name}).ToList();
        list.ItemsSource=entries;
        Text("SegmentTitle").Text=sheet.Count==entries.Count?UiText.Format("AllSegments",entries.Count):UiText.Format("FirstSegments",entries.Count);
        var pop=Pop("Segments");
        pop.PlacementTarget=Btn("CountButton");
        pop.IsOpen=true;
        list.ScrollIntoView(entries[0]);list.Focus();
    }
    void UpdateInfo(){
        sheet=string.IsNullOrEmpty(choices.Sheet)?null:SheetInfo.Read(choices.Sheet);
        Visible("CountButton",sheet!=null && sheet.Count>0 && sheet.Error=="");
    }
    void Refresh(){
        Error("");
        var pick=Selection;
        bool running=pick!=null&&pick.Active;
        bool version=pick!=null&&pick.IsLiveSplit;
        bool live=pick==null||version;
        bool quick=Get<CheckBox>("Quick").IsChecked==true;
        bool bad=sheet!=null && sheet.Error!="";
        bool chosen=sheet!=null&&!bad;
        bool layout=choices.CustomLayout!="";
        string label=version||pick==null?UiText.Get("Version"):UiText.Get("AppLabel");
        Text("VersionLabel").Text=label;
        Get<Image>("AppIcon").Source=pick==null?null:pick.AppIcon;
        Visible("VersionPlaceholder",pick==null||pick.AppIcon==null);
        Text("AppName").Text=pick==null?UiText.Get("AddExe"):pick.FullLabel;
        Btn("Version").ToolTip=pick==null?UiText.Get("AddTip"):pick.Details;
        Visible("Online",running);Visible("NoApps",choices.Items.Count==0);
        Text("SheetHeading").Text=live?UiText.Get("HelpPick"):UiText.Get("Personal");
        Text("Splits").Text=sheet==null?UiText.Get("ChooseFile"):sheet.Title;
        Text("SheetInfo").Text=sheet==null?UiText.Get("SheetBrowseTip"):bad?sheet.Error:
            string.Join("   ·   ",new[]{sheet.Game,sheet.Category}.Where(t=>!string.IsNullOrWhiteSpace(t)));
        if(string.IsNullOrWhiteSpace(Text("SheetInfo").Text))Text("SheetInfo").Text=UiText.Get("SheetDefault");
        Text("SegmentCount").Text=chosen?UiText.Segments(sheet.Count):"";
        System.Windows.Automation.AutomationProperties.SetName(Btn("CountButton"),UiText.Format("ShowCount",Text("SegmentCount").Text));
        Text("SheetInfo").Foreground=new SolidColorBrush(bad?Color.FromRgb(190,64,40):Color.FromRgb(99,103,116));
        Btn("PickSplits").ToolTip=sheet==null?UiText.Get("ChooseSplitsTip"):choices.Sheet;
        Visible("LayoutRow",live);Visible("LayoutLine",live);
        string linked=sheet==null?"":sheet.Linked;
        Text("Layout").Text=layout?Path.GetFileName(choices.CustomLayout):linked!=""?UiText.Get("LinkedFile")+Path.GetFileName(linked):UiText.Get("UseDefault");
        Text("Layout").ToolTip=layout?choices.CustomLayout:linked!=""?linked:UiText.Get("AutoLayout");
        Visible("ResetLayout",layout);
        Text("Summary").Text=live?(layout?UiText.Get("Custom"):linked!=""?UiText.Get("Linked"):UiText.Get("DefaultLayout"))+(quick?UiText.Get("QuickSuffix"):""):(quick?UiText.Get("Quick"):UiText.Get("Manual"));
        var launch=Get<CheckBox>("LaunchIfMissing");
        if(!TimerChoice.Same(lastChoice,pick==null?null:pick.FilePath)){
            lastChoice=pick==null?null:pick.FilePath;launchTouched=false;
        }
        if(!previouslyRunning&&running)launchTouched=false;
        previouslyRunning=running;
        if(!launchTouched)launch.IsChecked=!choices.HasRunning;
        launch.IsEnabled=pick!=null;
        launch.ToolTip=UiText.Get("LaunchTip");
        Btn("Launch").IsEnabled=pick==null || running || LaunchRequested;
        Btn("Launch").ToolTip=running?UiText.Get("PinExistingTip"):UiText.Get("PinNewTip");
        Text("GoText").Text=pick==null?UiText.Get("AddLS"):UiText.Get("Pin");
        System.Windows.Automation.AutomationProperties.SetName(Btn("Launch"),Text("GoText").Text);
        Text("Hint").Text=pick==null?UiText.Get("HintNoApp"):
            running?UiText.Get("HintActive"):
            choices.HasRunning?UiText.Get("HintOther"):
            !LaunchRequested?UiText.Get("HintManual"):
            !version?UiText.Get("HintOtherApp"):
            quick?UiText.Get("HintQuick"):
            chosen?UiText.Get("HintCount"):UiText.Get("HintDrop");
        if(running && chosen) { Text("Hint").ToolTip=UiText.Get("KeepRunning"); }
        else Text("Hint").ToolTip=null;
        if(!running && live && layout && !File.Exists(choices.CustomLayout)) Error(UiText.Get("LayoutMoved"));
        else if(!running && live && !layout && sheet!=null && sheet.LinkMissing) Error(UiText.Get("LinkMissing"));
    }
    void SetFile(string ext,string path){
        if(ext==".lss"){
            choices.ChooseSheet(path);
            UpdateInfo();
        }else{
            choices.CustomLayout=path;
            choices.AddRecent(path);
            if(path!=""){Expand(true);}
        }
        Refresh();
    }
    void Browse(string ext){
        if(browsing)return;
        CloseMenus();
        try{
            browsing=true;
            var dlg=new OpenFileDialog{CheckFileExists=true,DefaultExt=ext,Multiselect=false,RestoreDirectory=true};
            dlg.Title=ext==".lss"?UiText.Get("SelectSplits"):ext==".exe"?UiText.Get("SelectTimer"):UiText.Get("SelectLayout");
            dlg.Filter=ext==".lss"?UiText.Get("FilterLss"):ext==".exe"?UiText.Get("FilterExe"):UiText.Get("FilterLsl");
            string near=ext==".exe"?(Selection==null?null:Selection.FilePath):choices.Recents(Selection,ext).FirstOrDefault();
            if(string.IsNullOrEmpty(near)&&sheet!=null)near=choices.Sheet;
            if(!string.IsNullOrEmpty(near)&&Directory.Exists(Path.GetDirectoryName(near)))dlg.InitialDirectory=Path.GetDirectoryName(near);
            if(dlg.ShowDialog(Window)==true)AcceptFiles(new[]{dlg.FileName});
        }catch(Exception ex){Error(ex.Message);}
        finally{browsing=false;}
    }
    internal void AcceptFiles(string[] paths){
        try {
            if(paths==null||paths.Length==0)return;
            string exe=null,table=null,layout=null;
            foreach(string file in paths){
                string p=Path.GetFullPath(file);
                if(p.StartsWith(@"\\"))throw new ArgumentException(UiText.Get("BadLocalPath"));
                if(Directory.Exists(p)){
                    p=Path.Combine(p,"LiveSplit.exe");
                    if(!File.Exists(p))throw new ArgumentException(UiText.Get("BadFolder"));
                }
                if(!File.Exists(p))throw new ArgumentException(UiText.Get("FileMoved"));
                string ext=Path.GetExtension(p).ToLowerInvariant();
                if(ext==".exe"&&exe==null){TimerChoice.ValidateApp(p);exe=p;}
                else if(ext==".lss"&&table==null)table=p;
                else if(ext==".lsl"&&layout==null)layout=p;
                else throw new ArgumentException(UiText.Get("BadSelection"));
            }
            if(exe!=null&&(table!=null||layout!=null)&&!TimerChoice.Same(Path.GetFileName(exe),"LiveSplit.exe"))
                throw new ArgumentException(UiText.Get("SplitsNeedLiveSplit"));
            if(table!=null){
                var info=SheetInfo.Read(table);
                if(info.Error!="")throw new ArgumentException(info.Error);
            }
            if(exe!=null){
                choices.Hidden.Remove(exe);
                var selected=choices.Add(exe,"","");
                if(selected==null)throw new ArgumentException(UiText.Get("InvalidProgram"));
                choices.Running();Bind(selected,selected.Pid);apps.SelectedItem=selected;
            }
            if((table!=null||layout!=null)&&Selection!=null&&!Selection.IsLiveSplit){
                var ls=choices.Items.FirstOrDefault(t=>t.IsLiveSplit);
                if(ls==null)apps.SelectedIndex=-1;else apps.SelectedItem=ls;
            }
            if(table!=null)SetFile(".lss",table);
            if(layout!=null)SetFile(".lsl",layout);
            Refresh();
        }catch(Exception ex){Error(ex.Message);}
    }
    void Start(){
        if(Result!=null||HelpOpen||MenuOpen)return;
        if(Selection==null){Browse(".exe");return;}
        var old=Selection;int before=old.Pid;
        bool requested=LaunchRequested;
        bool other=choices.HasRunning && !old.Active;
        choices.Running();
        if(mark!=Signature()){
            Bind(old,before);
            if(Selection==null||!TimerChoice.Same(Selection.FilePath,old.FilePath)||(!Selection.Active && (!requested||before!=0))){
                Error(UiText.Get("Changed"));return;
            }
            if(!Selection.Active&&choices.HasRunning&&!other){Error(UiText.Get("FoundRunning"));return;}
        }
        if(Selection.IsLiveSplit && sheet!=null && sheet.Error!="" && !Selection.Active){
            Error(sheet.Error);return;
        }
        try {
            var target=choices.Target(Selection);
            Result=Launcher.Connect(target,requested,other);
        }
        catch(Exception ex){ Error(ex.Message);return; }
        try{choices.Save(Selection,Get<CheckBox>("Quick").IsChecked==true);}
        catch(Exception){ MessageBox.Show(Window,UiText.Get("SaveFailed"),"PinSplit"); }
        Window.DialogResult=true;
    }
}