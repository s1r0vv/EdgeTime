using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace EdgeTime {
internal enum VoiceState { Missing, Unavailable, Idle, Connected }

internal static class VoicePeer {
    public static string Clean(string value) {
        return Regex.Replace(value??"", @"[\p{Cc}\u202a-\u202e\u2066-\u2069]", "").Trim();
    }
    static string Comparable(string name){
        return Regex.Replace(Clean(name),@"[\u200b\u200e\u200f\ufeff]","").Trim();
    }
    public static bool SameName(string a,string b){
        return !string.IsNullOrEmpty(b) && string.Equals(Comparable(a),Comparable(b),StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class VoiceCall {
    public string Key="", LocalAlias="";
    public readonly List<string> Others=new List<string>();
    public TimeSpan Start;
    public int Rows {get{return Math.Min(Others.Count,5);}}
    public void ClearNames(){
        LocalAlias="";
        Others.Clear();
        if(Key.StartsWith("dm:label:",StringComparison.Ordinal) ||
           Key.StartsWith("room:label:",StringComparison.Ordinal))Key="";
    }
    public string Elapsed(TimeSpan now) {
        var time=now>Start?now-Start:TimeSpan.Zero;
        return (time.TotalHours>=1?((int)time.TotalHours).ToString("00")+":":"")+
            time.Minutes.ToString("00")+":"+time.Seconds.ToString("00");
    }
}
internal sealed class VoiceSample {
    public VoiceState State;
    public bool Minimized;
    public IntPtr Window;
    public VoiceCall Call;
    public VoiceSample(VoiceState state){State=state;}
    public Phrase Status(){
        if(State==VoiceState.Missing)return new Phrase("Не запущен","Not running");
        if(State==VoiceState.Idle)return new Phrase("Нет звонка","No call");
        if(State!=VoiceState.Connected)return new Phrase("Поля недоступны","Controls unavailable");
        return new Phrase("На связи","Connected");
    }
    public string Report(TimeSpan now,bool names){
        string text=Status().ToString();
        if(State!=VoiceState.Missing)text+=Minimized?Ui.Text(" · свёрнуто"," · minimized"):Ui.Text(" · окно открыто"," · open");
        if(Call==null)return text;
        text+="\n"+Ui.Text("Время звонка  ","Call duration  ")+Call.Elapsed(now);
        if(names)text+="\n"+Ui.Text("Собеседников видно: ","Other participants visible: ")+Call.Others.Count;
        return text;
    }
}

internal sealed class VoiceSession {
    public VoiceCall Current;
    public VoiceSample Last=new VoiceSample(VoiceState.Missing);
    TimeSpan lastSeen;
    IntPtr window;
    static readonly TimeSpan grace=TimeSpan.FromSeconds(8);
    public void Clear(){Current=null; Last=new VoiceSample(VoiceState.Missing);}
    public void Update(VoiceSample sample,TimeSpan now){
        Last=sample;
        if(sample.State!=VoiceState.Connected || sample.Call==null){
            if(sample.State!=VoiceState.Unavailable || now-lastSeen>=grace)Current=null;
            return;
        }
        var next=sample.Call;
        bool same=Current!=null && window==sample.Window && now-lastSeen<grace &&
            (Current.Key==next.Key || next.Key.Length==0 || Current.Key.Length==0);
        // Participant lists and labels may disappear while the window is minimized.
        // Keep the original stopwatch anchor as long as the connection is the same.
        next.Start=same?Current.Start:now;
        if(same){
            if(next.Key.Length==0)next.Key=Current.Key;
            if(next.LocalAlias.Length==0 && Current.LocalAlias.Length>0 && next.Key.StartsWith("room:")){
                next.LocalAlias=Current.LocalAlias;
                next.Others.RemoveAll(p=>VoicePeer.SameName(p,next.LocalAlias));
            }
        }
        Current=next; lastSeen=now; window=sample.Window;
    }
    public void Expire(TimeSpan now){
        if(Current!=null && now-lastSeen>=grace){
            Current=null;
            Last=new VoiceSample(VoiceState.Unavailable);
        }
    }
}
}
