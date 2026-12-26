using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace EdgeTime {
internal sealed class ChatRows {
    static readonly Regex ignored=new Regex(@"^(?:группа|групповой чат|канал|бот|папка|архив|избранное|удал[её]нный аккаунт|сервисные уведомления|служебные уведомления|тема|group|channel|bot|folder|topic|archive|archived chats|saved messages|service notifications|deleted account|telegram)$",RegexOptions.IgnoreCase);
    static readonly Regex state=new Regex(@"^(?:verified|online|muted|pinned|draft|проверен[ао]?|подтвержд[её]н[ао]?|верифицирован[ао]?|в сети|онлайн|без звука|уведомления отключены|закрепл[её]н[ао]?|черновик|premium|telegram premium|премиум|скам|мошенник|фейк|fake|scam|spam|спам)$",RegexOptions.IgnoreCase);
    static readonly Regex counter=new Regex(@"^(?:(?<n>\d[\d .,\u00A0\u202F]*)\s+(?:(?:new|unread)\s+messages?|(?:нов(?:ое|ых|ые)|непрочитанн(?:ое|ых|ые))\s+сообщени(?:е|я|й))|(?:unread|new messages|непрочитанн(?:ые|ых)(?: сообщений)?|новых сообщений|не прочитано|непрочитано)\s*:\s*(?<n>\d+))$",RegexOptions.IgnoreCase);
    static readonly Regex direction=new Regex(@"[\u200B-\u200F\u202A-\u202E\u2066-\u2069\uFEFF]");
    internal static string Clean(string s){return direction.Replace(s??"","").Trim();}
    internal static int Count(string part){
        var m=counter.Match(Clean(part));int n;
        return m.Success && int.TryParse(Regex.Replace(m.Groups["n"].Value,@"\D",""),out n)?n:0;
    }
    internal static bool Exclude(string s){return ignored.IsMatch(Clean(s));}
    internal static Contact Parse(string title,string row) {
        title=Clean(title);row=Clean(row);
        if(string.IsNullOrEmpty(title)||Exclude(title)||!row.StartsWith(title+", ",StringComparison.Ordinal))return null;
        int offset=title.Length+2;
        for(int i=0;i<10 && offset<row.Length;i++){
            int next=row.IndexOf(", ",offset,StringComparison.Ordinal);
            var part=row.Substring(offset,(next<0?row.Length:next)-offset).Trim();
            int number=Count(part);
            if(number>0)return new Contact(title,number);
            if(next<0||!state.IsMatch(part))break;
            offset=next+2;
        }
        return null;
    }
    internal int lists,rows,typed,dialogs,matching,counters,parsed;
    internal static bool IsUnreadLabel(string s) {
        return Regex.IsMatch(Clean(s),@"^(?:unread\b|непрочитан|не прочитан|новые сообщ)",RegexOptions.IgnoreCase);
    }
    internal static Contact Personal(string raw){
        string text=Clean(raw);
        int start=text.IndexOf(", ",StringComparison.Ordinal);
        return start<=0?null:Parse(text.Substring(0,start),text);
    }
    internal Contact Read(AutomationElement row,AutomationElementCollection cells,bool diagnostic){
        string id=row.Cached.AutomationId??"";
        if(id.IndexOf("Dialogs",StringComparison.OrdinalIgnoreCase)<0 || cells.Count==0)return null;
        dialogs++;
        string first=Clean(cells[0].Current.Name);
        if(Regex.IsMatch(first,@"^(Тип|Type)\b",RegexOptions.IgnoreCase)){
            typed++;matching++;return null;
        }
        if(!Regex.IsMatch(first,@"^(Имя|Name)\b",RegexOptions.IgnoreCase))return null;
        matching++;
        for(int i=1;i<Math.Min(12,cells.Count);i++) {
            if(!IsUnreadLabel(cells[i].Current.Name))continue;
            counters++;
            // Read only a personal dialog with an actual unread marker. Nothing from
            // the row is logged, and no part of the preview enters the result.
            var result=Personal(row.Current.Name);
            if(result!=null)parsed++;
            return result;
        }
        return null;
    }
}
}
