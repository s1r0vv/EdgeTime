using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Runtime.InteropServices;

namespace EdgeTime {
sealed class Contact {
    readonly string name;
    readonly Phrase caption;
    internal string Name { get {return caption==null?name:caption.ToString();} }
    internal int Count;
    internal bool IsTotal, Highlight;
    internal Contact(string n,int count){name=n; Count=count;}
    internal Contact(Phrase label,int count){caption=label; Count=count;IsTotal=true;}
}
sealed class Chats {
    public Phrase Status=new Phrase("Ожидание","Waiting");
    internal bool TotalOnly, HideNames;

    static readonly TreeWalker walker=TreeWalker.RawViewWalker;
    static readonly Regex number=new Regex(@"[0-9]+(?:[ ,.\u00a0\u202f][0-9]{3})*");
    public static Contact Parse(string type,string name,string unread) {
        if(!string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(unread))return null;
        int n;
        if(!int.TryParse(Regex.Replace(number.Match(unread).Value,"[^0-9]",""),out n) || n<=0)return null;
        return new Contact(name.Replace("\r"," ").Replace("\n"," ").Trim(),n);
    }
    // Prefer separately named cells on builds which expose them.
    static string Key(AutomationElement cell) {
        string id=cell.Cached.AutomationId??"";
        var parts=id.ToLowerInvariant().Split('.','/',':','_');
        string field=parts[parts.Length-1];
        if(field=="name"||field=="type"||field=="unread")return field;
        string label=(cell.Cached.HelpText??"").Trim().TrimEnd(':').ToLowerInvariant();
        switch(label) {
            case "name": case "имя": case "название":return "name";
            case "type": case "тип":return "type";
            case "unread": case "непрочитанные": case "не прочитано": case "непрочитано":return "unread";
        }
        return "";
    }
    static CacheRequest Children() {
        var request=new CacheRequest();
        request.TreeScope=TreeScope.Element|TreeScope.Children;
        request.TreeFilter=Automation.RawViewCondition;
        request.Add(AutomationElement.AutomationIdProperty);
        request.Add(AutomationElement.HelpTextProperty);
        return request;
    }
    internal static List<Contact> Extract(AutomationElement root,out int recognized) {
        return Scan(root,out recognized,new ChatRows(),false);
    }
    internal static List<Contact> Scan(AutomationElement root,out int recognized,ChatRows parser,bool diagnostic) {
        recognized=0;
        var found=new List<Contact>();
        var timer=Stopwatch.StartNew();
        var queue=new Queue<AutomationElement>();
        queue.Enqueue(root);
        int nodes=0;
        while(queue.Count>0 && ++nodes<170 && timer.ElapsedMilliseconds<2100) {
            var parent=queue.Dequeue();
            var t=parent.Current.ControlType;
            if(t==ControlType.List || t==ControlType.DataGrid || t==ControlType.Table || t==ControlType.Tree) {
                parser.lists++;
                var request=Children();
                int seen=0;
                for(var row=walker.GetFirstChild(parent,request);row!=null && ++seen<=100 && timer.ElapsedMilliseconds<2100;row=walker.GetNextSibling(row,request)) {
                    parser.rows++;
                    var cells=row.CachedChildren;
                    if(cells==null) continue;
                    AutomationElement name=null,unread=null,type=null;
                    foreach(AutomationElement cell in cells) {
                        switch(Key(cell)) {
                            case "type":type=cell;break;
                            case "name":name=cell;break;
                            case "unread":unread=cell;break;
                        }
                    }
                    if(name==null && cells.Count>0) {
                        var parsed=parser.Read(row,cells,diagnostic);
                        if(parsed!=null)found.Add(parsed);
                        if(parser.matching>0)recognized=parser.matching;
                        if(found.Count==5 && !diagnostic)return found;
                    }
                    if(name!=null && unread!=null)recognized++;
                    if(name!=null && unread!=null) {
                        var entry=Parse(type==null?"":type.Current.Name,name.Current.Name,unread.Current.Name);
                        if(entry!=null)found.Add(entry);
                        if(found.Count==5)return found;
                    }
                    if(!diagnostic && seen>=12 && recognized==0)break;
                }
                if(recognized>0)return found;
                continue;
            }
            if(t==ControlType.Edit || t==ControlType.Document || t==ControlType.Button || t==ControlType.ListItem)continue;
            for(var c=walker.GetFirstChild(parent);c!=null && queue.Count<165 && timer.ElapsedMilliseconds<2100;c=walker.GetNextSibling(c))
                queue.Enqueue(c);
        }
        return found;
    }
    internal static List<Contact> Summary(int n, bool personal=false) {
        var shown=new List<Contact>();
        if(n>0)shown.Add(new Contact(new Phrase("Telegram · всего","Telegram · total"),n){Highlight=personal});
        return shown;
    }
    // The title number can include channels, bots and groups. Never infer a
    // personal message from an increase or carry state across two scans.
    internal static List<Contact> Display(int total,List<Contact> personal,bool hideNames) {
        var shown=Summary(total,personal.Count>0);
        if(hideNames) {
            if(total==0 && personal.Count>0)
                shown.Add(new Contact(new Phrase("Личные чаты","Private chats"),personal.Count){Highlight=true});
        } else {
            foreach(var entry in personal)
                shown.Add(new Contact(entry.Name,entry.Count){Highlight=total==0});
        }
        return shown;
    }
    List<Contact> Fallback(TelegramWindow tg,Phrase why) {
        Status=tg.Total>0?why.WithSuffix(" · общий счётчик"," · total only"):why.WithSuffix(" · нет счётчика"," · no count");
        return Summary(tg.Total);
    }
    internal List<Contact> Read() {
        var empty=new List<Contact>();
        Status=new Phrase("Окно не найдено","Window not found");
        TelegramWindow tg=null;
        try {
            tg=TelegramWindow.Find();
            if(tg.Window==IntPtr.Zero)return empty;
            if(tg.Foreground){Status=new Phrase("Telegram на переднем плане","Telegram in foreground");return empty;}
            if(TotalOnly)return Fallback(tg,new Phrase("Заголовок","Window title"));
            for(int attempt=0;attempt<2;attempt++){
                try {
                    var root=AutomationElement.FromHandle(tg.Window);
                    if(root.Current.ProcessId!=tg.Pid) return empty;
                    int count;
                    var parser=new ChatRows();
                    var result=Scan(root,out count,parser,false);
                    if(count==0) return Fallback(tg,tg.Hidden?new Phrase("В трее","In system tray"):new Phrase("Нет полей","Fields unavailable"));
                    if(result.Count==0 && parser.counters>0)return Fallback(tg,new Phrase("Формат неизвестен","Unknown format"));
                    Status=result.Count==0?new Phrase("Нет непрочитанных личных","No unread private chats"):new Phrase("Личные чаты: "+result.Count,"Private chats: "+result.Count);
                    return Display(tg.Total,result,HideNames);
                }catch(COMException){if(attempt==0)System.Threading.Thread.Sleep(120);}
                 catch(ElementNotAvailableException){if(attempt==0)System.Threading.Thread.Sleep(120);}
            }
        } catch {}
        Status=new Phrase("Список недоступен","Chat list unavailable");
        return tg==null?empty:Fallback(tg,Status);
    }
}
}
