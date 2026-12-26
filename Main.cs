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
[assembly:System.Reflection.AssemblyVersion("1.3.0.0")]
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
    internal readonly Settings config;
    readonly Music music=new Music();
    readonly Chats chats=new Chats();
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
        Width=Face.W; Height=face.H;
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
            Position();
            SetupTray();
            cursor.Interval=TimeSpan.FromMilliseconds(33);
            cursor.Tick+=delegate{Hover();}; cursor.Start();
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
        Box b;
        if(GetWindowRect(handle,out b) && b.Left==x && b.Top==y)return;
        SetWindowPos(handle,new IntPtr(-1),x,y,0,0,0x0011);
    }
    internal void Fade(bool hide) {
        if(away==hide)return;
        away=hide;
        var motion=new DoubleAnimation(face.Opacity,hide?0:1,TimeSpan.FromMilliseconds(hide?320:220));
        motion.EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut};
        face.BeginAnimation(UIElement.OpacityProperty,motion,HandoffBehavior.SnapshotAndReplace);
    }
    void Hover() {
        System.Drawing.Point p; Box b;
        if(!GetCursorPos(out p)||!GetWindowRect(handle,out b))return;
        int pad=(int)Math.Ceiling((away?26:10)*VisualTreeHelper.GetDpi(this).DpiScaleX);
        bool near=p.X>=b.Left-pad && p.X<b.Right+pad+20 && p.Y>=b.Top-pad-20 && p.Y<b.Bottom+pad;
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
        try {
            var song=await Task.Run(()=>music.Read());
            if(!closing && config.UseMusic && (song!=null || face.Song!=null)){face.Song=song;Paint();}
        } finally {readingMusic=false;}
    }
    async void ReadContacts() {
        if(readingChats)return;readingChats=true;
        try {
            bool mode=config.TotalOnly, compact=config.HideNames;
            chats.TotalOnly=mode;
            chats.HideNames=compact;
            var people=await Task.Run(()=>chats.Read());
            if(!closing && config.UseChats && config.TotalOnly==mode && config.HideNames==compact &&
               (people.Count>0||face.People.Count>0)) {face.People=people;Paint();}
        } finally {readingChats=false;}
    }
    void Refresh() {
        var now=DateTime.Now;
        if(face.Now.Date!=now.Date || face.Now.Hour!=now.Hour || face.Now.Minute!=now.Minute) {face.Now=now;Paint();}
        if(tick%5==0)Position();
        if(config.UseMusic)ReadSong();
        if(config.UseChats && tick%3==0)ReadContacts();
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
            face.Now=DateTime.Now;
            Paint();
            config.Save();
        };
        var russian=new Forms.ToolStripMenuItem("Русский",null,delegate{changeLanguage(false);});
        var englishItem=new Forms.ToolStripMenuItem("English",null,delegate{changeLanguage(true);});
        language.DropDownItems.AddRange(new Forms.ToolStripItem[]{russian,englishItem});
        menu.Items.Add(language);
        var monitors=new Forms.ToolStripMenuItem();
        menu.Items.Add(monitors);
        var autostart=Item("",delegate{
            try{Settings.SetStartup(Settings.Shortcut,!File.Exists(Settings.Shortcut));}
            catch(Exception e){MessageBox.Show(e.Message,Ui.Text("EdgeTime · Автозапуск","EdgeTime · Startup"));}
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        var player=Item("Spotify",delegate{
            config.UseMusic=!config.UseMusic;
            if(config.UseMusic) ReadSong(); else {face.Song=null;Paint();}
            config.Save();
        });
        var telegram=Item("Telegram",delegate{
            config.UseChats=!config.UseChats;
            if(config.UseChats) ReadContacts(); else {face.People.Clear();Paint();}
            config.Save();
        });
        var view=new Forms.ToolStripMenuItem();
        menu.Items.Add(view);
        Action<bool,bool> viewMode=(only,compact)=>{
            config.TotalOnly=only;
            config.HideNames=compact;
            face.People.Clear();Paint();config.Save();
            if(config.UseChats)ReadContacts();
        };
        var names=new Forms.ToolStripMenuItem("",null,delegate{viewMode(false,false);});
        var compactItem=new Forms.ToolStripMenuItem("",null,delegate{viewMode(false,true);});
        var total=new Forms.ToolStripMenuItem("",null,delegate{viewMode(true,false);});
        view.DropDownItems.AddRange(new Forms.ToolStripItem[]{names,compactItem,total});
        var report=Item("",ChatProbe.Show);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var exit=Item("",delegate{Dispatcher.BeginInvoke(new Action(()=>Application.Current.Shutdown()));});
        menu.Opening+=delegate {
            russian.Checked=!config.English;
            englishItem.Checked=config.English;
            monitors.Text=Ui.Text("Монитор","Monitor");
            autostart.Text=Ui.Text("Запускать при входе в Windows","Start at sign-in");
            view.Text=Ui.Text("Вид счётчика Telegram","Telegram counter");
            names.Text=Ui.Text("Счётчик и имена","Count and names");
            compactItem.Text=Ui.Text("Цветной счётчик без имён","Color count without names");
            total.Text=Ui.Text("Только заголовок, без чтения чатов","Window title only (skip chat list)");
            report.Text=Ui.Text("Проверить Telegram","Check Telegram");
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
            monitors.DropDownItems.Clear();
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
        icon=new Forms.NotifyIcon {Icon=graphic,Text="EdgeTime 1.3",ContextMenuStrip=menu,Visible=true};
    }
}
}
