using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Diagnostics;
namespace EdgeTime {
internal sealed class TelegramWindow {
    delegate bool Callback(IntPtr h,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int length);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    internal IntPtr Window;
    internal int Pid,Total;
    internal bool Foreground,Hidden,Minimized;
    internal static int Counter(string title){
        var m=Regex.Match(title??"",@"(?:^Telegram\s*|\s)\(\s*(\d+)\s*\)\s*$",RegexOptions.IgnoreCase);
        int n;
        return m.Success && int.TryParse(m.Groups[1].Value,out n)?n:0;
    }
    internal static TelegramWindow Find(){
        int fg;
        GetWindowThreadProcessId(GetForegroundWindow(),out fg);
        var best=new TelegramWindow();
        var processes=Process.GetProcessesByName("Telegram");
        try {
            foreach(var process in processes) {
                var pid=process.Id;
                if(best.Pid==0)best.Pid=pid;
                if(pid==fg)best.Foreground=true;
                var main=process.MainWindowHandle;
                int score=0;
                EnumWindows(delegate(IntPtr h,IntPtr data) {
                    int owner; GetWindowThreadProcessId(h,out owner);
                    if(owner!=pid)return true;
                    var text=new StringBuilder(512);
                    GetWindowText(h,text,text.Capacity);
                    string title=text.ToString();
                    bool known=Regex.IsMatch(title,@"^Telegram(?: Desktop)?(?:\s*\(\d+\))?$",RegexOptions.IgnoreCase);
                    if(h!=main && !known)return true;
                    int value=(h==main?2:0)+(known?4:0)+(IsWindowVisible(h)?1:0);
                    if(value<=score)return true;
                    score=value;
                    best.Window=h;best.Pid=pid;best.Total=Counter(title);
                    best.Hidden=!IsWindowVisible(h);best.Minimized=IsIconic(h);
                    return true;
                },IntPtr.Zero);
                if(best.Window!=IntPtr.Zero)break;
            }
        } finally {foreach(var process in processes)process.Dispose();}
        return best;
    }
}
}
