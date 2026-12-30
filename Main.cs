using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Forms = System.Windows.Forms;
using Screen = System.Windows.Forms.Screen;
[assembly:System.Reflection.AssemblyTitle("EdgeTime")]
[assembly:System.Reflection.AssemblyDescription("EdgeTime desktop widget")]
[assembly:System.Reflection.AssemblyVersion("1.5.0.0")]
namespace EdgeTime {
static class Program {
    [STAThread] static int Main(string[] args) {
        try {
            var settings=new Settings();
            Ui.Select(settings.English);
            using(var mutex=new Mutex(false,@"Local\EdgeTime.Mono.4613f801")) {
                bool acquired;
                try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
                if(!acquired){MessageBox.Show(Ui.Text("EdgeTime уже работает. Настройки доступны через значок в трее.","EdgeTime is already running. Right-click its tray icon for settings."),"EdgeTime");return 0;}
                try {return new Application().Run(new Panel(settings));}
                finally {mutex.ReleaseMutex();}
            }
        }catch(Exception e){MessageBox.Show(e.Message,"EdgeTime");return 1;}
    }
}
sealed class Panel:Window {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box r);
    [StructLayout(LayoutKind.Sequential)] internal struct Box {public int Left,Top,Right,Bottom;}
    internal IntPtr handle;
    internal readonly Face face=new Face();
    readonly FoldButton fold=new FoldButton();
    Window arrow;
    IntPtr arrowHandle;
    internal readonly Settings config;
    readonly Music music=new Music();
    readonly Chats chats=new Chats();
    readonly VoiceSession voice=new VoiceSession();
    readonly System.Diagnostics.Stopwatch uptime=System.Diagnostics.Stopwatch.StartNew();
    bool readingVoice;
    int voiceGeneration, musicGeneration, chatGeneration;
    readonly DispatcherTimer cursor=new DispatcherTimer(DispatcherPriority.Background);
    readonly DispatcherTimer second=new DispatcherTimer(DispatcherPriority.Background);
    Forms.NotifyIcon icon;
    Forms.ContextMenuStrip menu;
    System.Drawing.Icon graphic;
    bool away,closing,readingMusic,readingChats;
    DateTime? leftAt;
    int tick;
    internal Panel(Settings settings) {
        config=settings;
        Ui.Select(config.English);
        Title="EdgeTime";
        face.Compact=config.ClockOnly;
        Width=face.PanelWidth; Height=face.H;
        WindowStyle=WindowStyle.None;
        AllowsTransparency=true; Topmost=true; ShowActivated=false;
        ShowInTaskbar=false; ResizeMode=ResizeMode.NoResize; Focusable=false;
        Background=Brushes.Transparent; Content=face;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Left=-32000;Top=-32000;
        SourceInitialized+=delegate{
            handle=new WindowInteropHelper(this).Handle;
            int bits=GetWindowLong(handle,-20);
            // WS_EX_TRANSPARENT, WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW
            SetWindowLong(handle,-20,(bits|0x080000a0)&~0x40000);
            Position();
        };
        Loaded+=delegate{
            CreateArrow();
            Position();
            SetupTray();
            cursor.Interval=TimeSpan.FromMilliseconds(33);
            cursor.Tick+=delegate{
                Hover();
                // Sample the stopwatch on the existing UI pulse, independently
                // of the two-second Discord scan and its variable latency.
                if(!face.Compact && face.Call!=null && face.AdvanceVoiceClock(uptime.Elapsed))face.InvalidateVisual();
            }; cursor.Start();
            second.Interval=TimeSpan.FromSeconds(1);
            second.Tick+=delegate{Refresh();}; second.Start(); Refresh();
        };
        Closed+=delegate{
            closing=true;cursor.Stop();second.Stop();
            if(icon!=null){icon.Visible=false;icon.Dispose();}
            if(menu!=null)menu.Dispose();
            if(graphic!=null)graphic.Dispose();
        };
    }
    // Keep the entire main surface click-through. Only the small owned window
    // receives mouse input. WM_MOUSEACTIVATE returns MA_NOACTIVATE.
    static IntPtr ArrowMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
        if(message==0x0021){handled=true;return new IntPtr(3);}
        return IntPtr.Zero;
    }
    void CreateArrow(){
        fold.Update(face.Compact);
        fold.Click+=delegate{ToggleCompact();};
        arrow=new Window{
            Title="EdgeTime",Owner=this,Width=FoldButton.Size,Height=FoldButton.Size,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            AllowsTransparency=true,Background=Brushes.Transparent,Content=fold,
            ShowInTaskbar=false,ShowActivated=false,Focusable=false,Topmost=true,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-32000,Top=-32000
        };
        arrow.SourceInitialized+=delegate{
            arrowHandle=new WindowInteropHelper(arrow).Handle;
            SetWindowLong(arrowHandle,-20,(GetWindowLong(arrowHandle,-20)|0x08000080)&~0x40020);
            HwndSource.FromHwnd(arrowHandle).AddHook(ArrowMessage);
        };
        arrow.Show();
    }
    internal void ToggleCompact(){
        config.ClockOnly=!config.ClockOnly;
        face.Compact=config.ClockOnly;
        face.Now=DateTime.Now;
        face.VoiceTime=uptime.Elapsed;
        fold.Update(face.Compact);
        Width=face.PanelWidth;
        Paint();
        Position();
        leftAt=null;
        Fade(false);
        config.Save();
    }
    internal Screen Selected {
        get {
            var screens=Screen.AllScreens;
            var custom=screens.FirstOrDefault(x=>x.DeviceName==config.Screen);
            return custom??screens.FirstOrDefault(x=>!x.Primary)??Screen.PrimaryScreen;
        }
    }
    internal void Position() {
        if(handle==IntPtr.Zero)return;
        var area=Selected.WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(this);
        int x=area.Right-(int)Math.Round((Width+18)*dpi.DpiScaleX);
        int y=area.Top+(int)Math.Round(18*dpi.DpiScaleY);
        MoveOverlay(handle,x,y);
        if(arrowHandle!=IntPtr.Zero){
            int margin=18+FoldButton.Inset-FoldButton.Size/2;
            MoveOverlay(arrowHandle,area.Right-(int)Math.Round((margin+FoldButton.Size)*dpi.DpiScaleX),
                area.Top+(int)Math.Round(margin*dpi.DpiScaleY));
        }
    }
    static void MoveOverlay(IntPtr hwnd,int x,int y){
        Box b;
        if(GetWindowRect(hwnd,out b) && b.Left==x && b.Top==y)return;
        SetWindowPos(hwnd,new IntPtr(-1),x,y,0,0,0x0011);
    }
    internal void Fade(bool hide) {
        if(away==hide)return;
        away=hide;
        var motion=new DoubleAnimation(face.Opacity,hide?0:1,TimeSpan.FromMilliseconds(hide?320:220));
        motion.EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut};
        face.BeginAnimation(UIElement.OpacityProperty,motion,HandoffBehavior.SnapshotAndReplace);
        if(arrow==null)return;
        // Give the pointer time to reach the arrow across the fading panel.
        // Once hidden, remove its hit target as well.
        var fade=new DoubleAnimation(fold.Opacity,hide?0:1,TimeSpan.FromMilliseconds(160));
        if(hide){
            fade.BeginTime=TimeSpan.FromMilliseconds(500);
            fade.Completed+=delegate{if(away && !closing)arrow.Hide();};
        }else if(!arrow.IsVisible){
            arrow.Show();
            Position();
        }
        fold.BeginAnimation(UIElement.OpacityProperty,fade,HandoffBehavior.SnapshotAndReplace);
    }
    internal static bool NearArrow(double fromRight,double fromTop){
        double x=fromRight-FoldButton.Inset,y=fromTop-FoldButton.Inset;
        return x*x+y*y<=22*22;
    }
    void Hover() {
        System.Drawing.Point p; Box b;
        if(!GetCursorPos(out p)||!GetWindowRect(handle,out b))return;
        var dpi=VisualTreeHelper.GetDpi(this);
        UpdateHover((b.Right-p.X)/dpi.DpiScaleX,(p.Y-b.Top)/dpi.DpiScaleY);
    }
    internal void UpdateHover(double fromRight,double fromTop){
        // Keep a route to the button along the outer edges of the screen.
        bool outside=fromRight<=-4 || fromTop<=-4;
        if(arrow.IsVisible && (fold.IsMouseOver || fold.IsMouseCaptured || NearArrow(fromRight,fromTop))){
            leftAt=null;Fade(false);return;
        }
        int pad=away?26:10;
        bool near=!outside && fromRight<=face.PanelWidth+pad && fromTop<face.H+pad;
        if(near){leftAt=null;Fade(true);}
        else if(away) {
            if(!leftAt.HasValue)leftAt=DateTime.UtcNow;
            if((DateTime.UtcNow-leftAt.Value).TotalMilliseconds>=320)Fade(false);
        }
    }
    void Paint() {
        if(closing)return;
        if(Height!=face.H)Height=face.H;
        face.InvalidateVisual();
    }
    async void ReadSong() {
        if(readingMusic)return; readingMusic=true;
        int generation=musicGeneration;
        try {
            var song=await Task.Run(()=>music.Read());
            if(!closing && config.UseMusic && generation==musicGeneration && (song!=null || face.Song!=null)){face.Song=song;Paint();}
        } finally {readingMusic=false;}
    }
    async void ReadContacts() {
        if(readingChats)return;readingChats=true;
        int generation=chatGeneration;
        try {
            bool mode=config.TotalOnly, compact=config.HideNames;
            chats.TotalOnly=mode;
            chats.HideNames=compact;
            var people=await Task.Run(()=>chats.Read());
            if(!closing && config.UseChats && generation==chatGeneration && config.TotalOnly==mode && config.HideNames==compact &&
               (people.Count>0||face.People.Count>0)) {face.People=people;Paint();}
        } finally {readingChats=false;}
    }
    async void ReadVoice(){
        if(readingVoice||!config.UseDiscord||closing)return;
        int generation=voiceGeneration;
        bool names=config.DiscordNames;
        readingVoice=true;
        try {
            VoiceSample sample;
            try {sample=await Task.Run(()=>DiscordReader.Read(names));}
            catch(Exception){sample=new VoiceSample(VoiceState.Unavailable);}
            if(closing || !config.UseDiscord || generation!=voiceGeneration)return;
            voice.Update(sample,uptime.Elapsed);
            ShowVoice();
        } finally {readingVoice=false;}
    }
    void ShowVoice(){
        if(face.Call==null && voice.Current==null)return;
        face.Call=voice.Current;
        face.VoiceTime=uptime.Elapsed;
        Paint();
    }
    void CheckVoice(){
        var sample=voice.Last;
        MessageBox.Show(sample.Report(uptime.Elapsed,config.DiscordNames)+"\n\n"+Ui.Text(
            "Время отсчитывается с момента обнаружения звонка. Если имён нет, откройте нужный канал или экран звонка и сверните Discord кнопкой «−».",
            "The timer starts when EdgeTime detects the call. For missing names, open the active channel or call view and minimize Discord with the minus button."),
            Ui.Text("EdgeTime · Проверка Discord","EdgeTime · Discord check"));
    }
    void Refresh() {
        var now=DateTime.Now;
        if(face.Now.Date!=now.Date || face.Now.Hour!=now.Hour || face.Now.Minute!=now.Minute) {face.Now=now;Paint();}
        if(tick%5==0)Position();
        if(config.UseMusic)ReadSong();
        if(config.UseChats && tick%3==0)ReadContacts();
        if(config.UseDiscord){
            voice.Expire(uptime.Elapsed);
            if(face.Call!=voice.Current)ShowVoice();
            if(tick%2==0)ReadVoice();
        }
        tick=(tick+1)%60;
    }
    Forms.ToolStripMenuItem Item(string title,Action click) {
        var item=new Forms.ToolStripMenuItem(title);
        item.Click+=delegate{click();};
        menu.Items.Add(item);
        return item;
    }
    void SetupTray() {
        menu=new Forms.ContextMenuStrip();
        var language=new Forms.ToolStripMenuItem("Язык / Language");
        Action<bool> changeLanguage=english=>{
            if(config.English==english)return;
            config.English=english;
            Ui.Select(english);
            fold.Update(face.Compact);
            face.Now=DateTime.Now;
            Paint();
            config.Save();
        };
        var russian=new Forms.ToolStripMenuItem("Русский",null,delegate{changeLanguage(false);});
        var englishItem=new Forms.ToolStripMenuItem("English",null,delegate{changeLanguage(true);});
        language.DropDownItems.AddRange(new Forms.ToolStripItem[]{russian,englishItem});
        menu.Items.Add(language);
        var clockOnly=Item("",ToggleCompact);
        var monitors=new Forms.ToolStripMenuItem();
        menu.Items.Add(monitors);
        var autostart=Item("",delegate{
            try{Settings.SetStartup(Settings.Shortcut,!File.Exists(Settings.Shortcut));}
            catch(Exception e){MessageBox.Show(e.Message,Ui.Text("EdgeTime · Автозапуск","EdgeTime · Startup"));}
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        var player=Item("Spotify",delegate{
            musicGeneration++;
            config.UseMusic=!config.UseMusic;
            if(config.UseMusic) ReadSong(); else {face.Song=null;Paint();}
            config.Save();
        });
        var telegram=Item("Telegram",delegate{
            chatGeneration++;
            config.UseChats=!config.UseChats;
            if(config.UseChats) ReadContacts(); else {face.People.Clear();Paint();}
            config.Save();
        });
        var view=new Forms.ToolStripMenuItem();
        menu.Items.Add(view);
        Action<bool,bool> viewMode=(only,compact)=>{
            chatGeneration++;
            config.TotalOnly=only;
            config.HideNames=compact;
            face.People.Clear();Paint();config.Save();
            if(config.UseChats)ReadContacts();
        };
        var names=new Forms.ToolStripMenuItem("",null,delegate{viewMode(false,false);});
        var compactItem=new Forms.ToolStripMenuItem("",null,delegate{viewMode(false,true);});
        var total=new Forms.ToolStripMenuItem("",null,delegate{viewMode(true,false);});
        view.DropDownItems.AddRange(new Forms.ToolStripItem[]{names,compactItem,total});
        var report=Item("",delegate{ChatProbe.Show(config.TotalOnly);});
        menu.Items.Add(new Forms.ToolStripSeparator());
        var discord=Item("Discord",delegate{
            voiceGeneration++;
            config.UseDiscord=!config.UseDiscord;
            voice.Clear();
            ShowVoice();
            if(config.UseDiscord)ReadVoice();
            config.Save();
        });
        var discordNames=Item("",delegate{
            voiceGeneration++;
            config.DiscordNames=!config.DiscordNames;
            if(voice.Current!=null)voice.Current.ClearNames();
            ShowVoice();
            ReadVoice();
            config.Save();
        });
        var discordReport=Item("",CheckVoice);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var exit=Item("",delegate{Dispatcher.BeginInvoke(new Action(()=>Application.Current.Shutdown()));});
        menu.Opening+=delegate {
            russian.Checked=!config.English;
            englishItem.Checked=config.English;
            clockOnly.Text=Ui.Text("Только время","Clock only");
            clockOnly.Checked=config.ClockOnly;
            monitors.Text=Ui.Text("Монитор","Monitor");
            autostart.Text=Ui.Text("Запускать при входе в Windows","Start at sign-in");
            view.Text=Ui.Text("Вид счётчика Telegram","Telegram counter");
            names.Text=Ui.Text("Счётчик и имена","Count and names");
            compactItem.Text=Ui.Text("Цветной счётчик без имён","Color count without names");
            total.Text=Ui.Text("Только заголовок, без чтения чатов","Window title only (skip chat list)");
            report.Text=Ui.Text("Проверить Telegram","Check Telegram");
            discord.Checked=config.UseDiscord;
            discord.Text="Discord   ·   "+(config.UseDiscord?voice.Last.Status().ToString():Ui.Text("Выключено","Off"));
            discordReport.Text=Ui.Text("Проверить Discord","Check Discord");
            discordReport.Enabled=config.UseDiscord;
            discordNames.Text=Ui.Text("Показывать собеседников","Show participants");
            discordNames.Enabled=config.UseDiscord;
            discordNames.Checked=config.DiscordNames;
            exit.Text=Ui.Text("Выход","Exit");
            autostart.Checked=File.Exists(Settings.Shortcut);
            player.Checked=config.UseMusic;
            telegram.Checked=config.UseChats;
            total.Checked=config.TotalOnly;
            names.Checked=!config.TotalOnly && !config.HideNames;
            compactItem.Checked=!config.TotalOnly && config.HideNames;
            report.Enabled=config.UseChats && !config.TotalOnly;
            player.Text="Spotify   ·   "+(config.UseMusic?music.Status.ToString():Ui.Text("Выключено","Off"));
            telegram.Text="Telegram   ·   "+(config.UseChats?chats.Status.ToString():Ui.Text("Выключено","Off"));
            while(monitors.DropDownItems.Count>0){
                var previous=monitors.DropDownItems[0];
                monitors.DropDownItems.RemoveAt(0);
                previous.Dispose();
            }
            int i=0;
            foreach(var screen in Screen.AllScreens) {
                var target=screen;
                var entry=new Forms.ToolStripMenuItem(Ui.Text("Экран ","Display ")+(++i)+(screen.Primary?Ui.Text(" (основной)"," (primary)"):""));
                entry.Checked=screen.DeviceName==Selected.DeviceName;
                entry.Click+=delegate{config.Screen=target.DeviceName;Position();config.Save();};
                monitors.DropDownItems.Add(entry);
            }
        };
        graphic=System.Drawing.Icon.ExtractAssociatedIcon(Settings.Exe)??System.Drawing.SystemIcons.Application;
        icon=new Forms.NotifyIcon {Icon=graphic,Text="EdgeTime 1.5",ContextMenuStrip=menu,Visible=true};
    }
}
}

