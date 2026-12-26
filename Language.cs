using System;
using System.Globalization;

namespace EdgeTime {
// Store both strings for status messages created on worker threads.
// Resolve the language only when painting or opening the tray menu.
internal sealed class Phrase {
    readonly string ru, en;
    public Phrase(string russian, string english) { ru=russian; en=english; }
    public override string ToString() { return Ui.Text(ru,en); }
    public Phrase WithSuffix(string russian, string english) {
        return new Phrase(ru+russian, en+english);
    }
}
internal static class Ui {
    static readonly CultureInfo russian=new CultureInfo("ru-RU",false);
    static readonly CultureInfo english=new CultureInfo("en-GB",false);
    internal static bool English {get; private set;}
    internal static CultureInfo Culture {get{return English?english:russian;}}
    internal static event Action Changed;
    internal static void Select(bool useEnglish) {
        if(English==useEnglish)return;
        English=useEnglish;
        var handler=Changed;
        if(handler!=null)handler();
    }
    internal static string Text(string ru,string en) {return English?en:ru;}
    internal static string Date(DateTime value) {
        string date=value.ToString("dddd, d MMMM",Culture);
        return char.ToUpper(date[0],Culture)+date.Substring(1);
    }
    internal static string Days(int count) {
        if(English)return count+(count==1?" day":" days");
        int last=count%10, lastTwo=count%100;
        string word=lastTwo>=11 && lastTwo<=14 ? "дней" :
            last==1 ? "день" : last>=2 && last<=4 ? "дня" : "дней";
        return count+" "+word;
    }
}
}
