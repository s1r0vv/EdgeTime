using System;
using System.Windows;
using System.Windows.Media;
using System.Globalization;
using System.Collections.Generic;
namespace EdgeTime {
// Draw a small circular button without a system theme border or focus rectangle.
sealed class FoldButton:System.Windows.Controls.Button {
    internal const int Size=30, Inset=24;
    internal bool Compact;
    static readonly Geometry up=Geometry.Parse("M9.5 17.5 L15 12 L20.5 17.5");
    static readonly Geometry down=Geometry.Parse("M9.5 12.5 L15 18 L20.5 12.5");
    internal FoldButton(){
        Width=Height=Size;
        Focusable=false;
        OverridesDefaultStyle=true;
        Cursor=System.Windows.Input.Cursors.Hand;
        MouseEnter+=delegate{InvalidateVisual();};
        MouseLeave+=delegate{InvalidateVisual();};
    }
    internal void Update(bool compact){
        Compact=compact;
        System.Windows.Automation.AutomationProperties.SetName(this,compact?
            Ui.Text("Развернуть виджет","Expand widget"):Ui.Text("Оставить только время","Show clock only"));
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc){
        var fill=IsMouseOver?Brushes.DimGray:new SolidColorBrush(Color.FromRgb(42,42,42));
        dc.DrawEllipse(fill,null,new Point(15,15),15,15);
        var pen=new Pen(IsMouseOver?Brushes.White:Brushes.Gainsboro,1.8){
            StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        dc.DrawGeometry(null,pen,Compact?down:up);
    }
}
sealed class Face:FrameworkElement {
    public const int W=330;
    public bool Compact;
    public int PanelWidth {get{return Compact?144:W;}}
    public DateTime Now=DateTime.Now;
    public List<Contact> People=new List<Contact>();
    public Song Song;
    public VoiceCall Call;
    public TimeSpan VoiceTime;
    internal bool AdvanceVoiceClock(TimeSpan now){
        if(Call==null || now<=VoiceTime)return false;
        long displayed=(VoiceTime-Call.Start).Ticks/TimeSpan.TicksPerSecond;
        long elapsed=(now-Call.Start).Ticks/TimeSpan.TicksPerSecond;
        if(elapsed<=displayed)return false;
        VoiceTime=now;
        return true;
    }
    public int H { get{return Compact?48:136+(Song==null?0:86)+(Call==null?0:52+Call.Rows*26)+(People.Count==0?0:27+People.Count*26);} }
    static readonly Typeface main=new Typeface("Bahnschrift, Segoe UI");
    static readonly Typeface clock=new Typeface("Century Gothic, Segoe UI Light");
    static readonly Geometry plane=Geometry.Parse("M2 10.1 21 2.8c1.4-.5 2 .3 1.7 1.7l-3.1 16.1c-.2 1.3-1.1 1.5-2.1.8l-7-5.3c-.9-.7-.5-1.3.2-2L18 7.3c.4-.5 0-.8-.5-.5L7.4 13.2c-.8.5-1.4.6-2.5.2L2 12.5c-1.8-.6-1.8-1.7 0-2.4Z");
    static Brush Shade(byte level,byte alpha=255) {
        var b=new SolidColorBrush(Color.FromArgb(alpha,level,level,level)); b.Freeze(); return b;
    }
    static readonly Brush bg=Shade(13,245),white=Shade(245),gray=Shade(190),sub=Shade(173),dark=Shade(72),divider=Shade(255,36);
    static readonly Brush personal=new SolidColorBrush(Color.FromRgb(255,98,98));
    public static string Days(int n) {
        return Ui.Days(n);
    }
    public static int Remaining(DateTime d){return (new DateTime(d.Year,12,31)-d.Date).Days;}
    public static double Fraction(DateTime d){return d.DayOfYear/(DateTime.IsLeapYear(d.Year)?366.0:365.0);}
    static string Clean(string s){return (s??"").Replace('\r',' ').Replace('\n',' ').Trim();}
    void Label(DrawingContext dc,string text,double x,double y,double size,Brush ink,double width,
        TextAlignment alignment=TextAlignment.Left,bool digit=false, bool fit=false) {
        var type=digit?clock:main;
        var f=new FormattedText(Clean(text),Ui.Culture,FlowDirection.LeftToRight,type,size,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(fit && f.Width>width) f.SetFontSize(size*width/f.Width*.995);
        if(!digit) {
            f.MaxTextWidth=width; f.MaxLineCount=1; f.Trimming=TextTrimming.CharacterEllipsis;
            f.TextAlignment=alignment;
        }
        dc.DrawText(f,new Point(x,y-f.Height/2));
    }
    void Header(DrawingContext dc) {
        string time=Now.ToString("HHmm",CultureInfo.InvariantCulture);
        for(int i=0;i<4;i++)Label(dc,time[i].ToString(),16+32*i+(i>=2?17:0),49,62,white,40,TextAlignment.Left,true);
        dc.DrawEllipse(white,null,new Point(89,47),3,3);
        dc.DrawEllipse(white,null,new Point(89,68),3,3);
        Label(dc,Ui.Date(Now),20,100,14,gray,182,TextAlignment.Left,false,true);
        dc.PushTransform(new TranslateTransform(-13,0));
        int active=(int)Math.Round(Fraction(Now)*60);
        for(int i=0;i<60;i++) {
            double angle=Math.PI*i/30,dx=Math.Sin(angle),dy=-Math.Cos(angle);
            bool hour=i%5==0;
            double a=hour?41.3:44.4,b=hour?50.5:49.7;
            dc.DrawLine(new Pen(i<active?white:dark,hour?2:1.68),new Point(258+dx*a,68+dy*a),new Point(258+dx*b,68+dy*b));
        }
        string days=Days(Remaining(Now));
        Label(dc,days,219,62,days.Length>=8?16:17,white,78,TextAlignment.Center,false,true);
        Label(dc,Ui.Text("до конца года","left this year"),219,80,10.8,gray,78,TextAlignment.Center,false,true);
        dc.Pop();
    }
    void Player(DrawingContext dc,int y) {
        var s=Song;
        dc.DrawRectangle(divider,null,new Rect(20,y,290,1));
        var art=new Rect(20,y+17,52,52);
        if(s.Art!=null) {
            dc.PushClip(new RectangleGeometry(art,7,7));
            dc.DrawImage(s.Art,art);
            dc.Pop();
        } else {
            dc.DrawRoundedRectangle(Shade(36),null,art,7,7);
            dc.DrawEllipse(null,new Pen(Shade(110),1),new Point(46,y+43),17,17);
            dc.DrawEllipse(gray,null,new Point(46,y+43),4,4);
        }
        bool timeline=s.Duration>0;
        int offset=timeline?0:5;
        Label(dc,s.Title,88,y+28+offset,16,white,timeline?164:222);
        Label(dc,s.Artist,88,y+47+offset,14,sub,222);
        if(timeline){
            int sec=(int)s.Elapsed;
            Label(dc,(sec/60)+":"+(sec%60).ToString("00"),255,y+28,13,gray,55,TextAlignment.Right);
            dc.DrawRectangle(dark,null,new Rect(88,y+64,222,2));
            dc.DrawRectangle(white,null,new Rect(88,y+64,222*Math.Min(1,s.Elapsed/s.Duration),2));
        }
    }
    static readonly Geometry phone=Geometry.Parse("M3 3 Q4 2 6 2 L9 8 L6.5 10.5 Q9 15 13.5 17.5 L16 15 L22 18 Q22 22 18 22 C10 22 2 14 2 6 Q2 4 3 3 Z");
    void VoicePanel(DrawingContext dc,int y) {
        dc.DrawRectangle(divider,null,new Rect(20,y,290,1));
        dc.PushTransform(new TranslateTransform(35,y+14));
        dc.PushTransform(new ScaleTransform(.77,.77));
        dc.DrawGeometry(null,new Pen(gray,1.8){LineJoin=PenLineJoin.Round},phone);
        dc.Pop();dc.Pop();
        int extra=Call.Others.Count-5;
        Label(dc,"Discord"+(extra>0?"  +"+extra:""),88,y+24,15,white,120);
        Label(dc,Call.Elapsed(VoiceTime),208,y+24,15,white,102,TextAlignment.Right);
        for(int i=0;i<Call.Rows;i++)
            Label(dc,Call.Others[i],88,y+52+26*i,14,gray,222);
    }
    protected override void OnRender(DrawingContext dc) {
        if(Compact){
            dc.DrawRoundedRectangle(bg,null,new Rect(0,0,PanelWidth,H),24,24);
            Label(dc,Now.ToString("HH:mm",CultureInfo.InvariantCulture),16,23,32,white,84,TextAlignment.Left,true,true);
            return;
        }
        dc.DrawRoundedRectangle(bg,null,new Rect(0,0,W,H),26,26);
        Header(dc);
        int y=136;
        if(Song!=null){Player(dc,y);y+=86;}
        if(Call!=null){VoicePanel(dc,y);y+=52+Call.Rows*26;}
        if(People.Count==0)return;
        dc.DrawRectangle(divider,null,new Rect(20,y,290,1));
        dc.PushTransform(new TranslateTransform(36,y+3+13*(People[0].IsTotal?1:People.Count)));
        dc.PushTransform(new ScaleTransform(.8,.8));
        dc.DrawGeometry(gray,null,plane);
        dc.Pop();dc.Pop();
        foreach(var c in People) {
            Label(dc,c.Name,88,y+26,15,c.IsTotal||!People[0].IsTotal?white:gray,171);
            Label(dc,c.Count.ToString(Ui.Culture),261,y+26,c.IsTotal?17:15,c.Highlight?personal:white,49,TextAlignment.Right,false,true);
            y+=26;
        }
    }
}
}

