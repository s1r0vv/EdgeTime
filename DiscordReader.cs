using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using A=System.Windows.Automation.AutomationElement;

namespace EdgeTime {
// Read the voice connection and optional participant names via Windows accessibility.
internal sealed class DiscordReader {
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    static readonly TreeWalker walker=TreeWalker.RawViewWalker;
    static readonly Regex channelUrl=new Regex(@"/channels/(?:@me|\d+)/(\d+)(?:[/?#]|$)");
    static readonly string[] tileClass={"tile","userTile","videoTile","callTile"};
    static readonly Regex tileHost=new Regex(@"(?:^|\s)(?:videoGrid|callContainer|callParticipants|participants|participantsWrapper|voiceCall|videoParticipants|gridContainer|callContent|callWrapper|call)(?:_|\s|$)");
    internal static bool Has(string raw,params string[] names){
        if(string.IsNullOrEmpty(raw))return false;
        foreach(var part in raw.Split(' '))foreach(var name in names)
            if(part==name || part.StartsWith(name+"_",StringComparison.Ordinal))return true;
        return false;
    }
    static string Name(A node){return node==null?"":VoicePeer.Clean(node.Current.Name);}
    static string Class(A node){return node==null?"":node.Current.ClassName??"";}
    static A Parent(A node){return node==null?null:walker.GetParent(node);}
    static A ParentClass(A node,params string[] keys){
        for(int i=0;i<9 && node!=null;i++,node=Parent(node))
            if(Has(Class(node),keys))return node;
        return null;
    }
    static IEnumerable<A> Children(A node){
        if(node==null)yield break;
        int n=0;
        for(var c=walker.GetFirstChild(node);c!=null&&n++<64;c=walker.GetNextSibling(c))yield return c;
    }
    static string ChannelId(A link){
        var url=link.GetCurrentPropertyValue(ValuePattern.ValueProperty,true) as string;
        return channelUrl.Match(url??"").Groups[1].Value;
    }
    internal static bool SameChannel(string id,string label,string otherId,string description) {
        if(id.Length>0 && otherId.Length>0)return id==otherId;
        if(label.Length==0 || description.Length==0)return false;
        return Regex.IsMatch(description,@"(?:^|[\s,:·#])"+Regex.Escape(label)+@"(?=$|[\s,·:])",RegexOptions.IgnoreCase);
    }
    static string Self(A panel){
        string name="";
        if(panel!=null){
            var account=panel.FindAll(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Group))
                .Cast<A>().FirstOrDefault(n=>Has(Class(n),"accountPopoutButtonWrapper","nameTag","accountProfile"));
            if(account!=null){
                var title=Children(account).FirstOrDefault(n=>Has(Class(n),"title","username","nameTag"));
                if(title!=null)name=Name(title.FindFirst(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Text)));
            }
        }
        return name;
    }
    static string Participant(A row,bool tile){
        var req=new CacheRequest{TreeFilter=Automation.RawViewCondition};
        req.Add(A.ClassNameProperty);req.Add(A.ControlTypeProperty);
        AutomationElementCollection nodes;
        using(req.Activate())nodes=row.FindAll(TreeScope.Descendants,Condition.TrueCondition);
        string focus="";
        foreach(A c in nodes){
            var cls=c.Cached.ClassName;
            if(Has(cls,"username","usernameFont","participantName","displayName","userName","overlayTitle","nameTag","tileName")) {
                var text=c.Cached.ControlType==ControlType.Text?c:c.FindFirst(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Text));
                var name=Name(text);
                if(name.Length>0)return name;
            }
            if(!tile && Has(cls,"focusTarget"))focus=Name(c);
        }
        return focus.Split(new[]{", "},StringSplitOptions.None)[0];
    }
    internal static void Participants(VoiceCall call,List<string> people,string me,bool server){
        bool solo=server && people.Count>0 && people.TrueForAll(p=>VoicePeer.SameName(p,people[0]));
        foreach(var p in people){
            if(solo || VoicePeer.SameName(p,me))call.LocalAlias=p;
            else if(!call.Others.Exists(n=>VoicePeer.SameName(n,p)))call.Others.Add(p);
        }
    }
    static void GetPeople(List<A> rows,List<A> tiles,VoiceCall call,string id,string channel,string me) {
        bool direct=call.Key.StartsWith("dm:",StringComparison.Ordinal);
        var channels=new Dictionary<string,A>();
        var members=new Dictionary<string,List<A>>();
        foreach(var row in rows){
            if(direct)break;
            var list=ParentClass(row,"listDefault","list");
            var channelItem=Parent(list);
            if(channelItem==null)continue;
            string key=string.Join(".",channelItem.GetRuntimeId());
            if(!members.ContainsKey(key)){
                var link=channelItem.FindFirst(TreeScope.Descendants,new PropertyCondition(A.ControlTypeProperty,ControlType.Hyperlink));
                if(link==null)continue;
                if(SameChannel(id,channel,ChannelId(link),Name(link)))channels[key]=link;
                members[key]=new List<A>();
            }
            members[key].Add(row);
        }
        if(channels.Count==1){
            var active=members[channels.Keys.First()];
            var peers=active.Select(n=>Participant(n,false)).Where(p=>p.Length>0).ToList();
            Participants(call,peers,me,true);
            return;
        }
        var grid=new List<string>();
        foreach(var tile in tiles){
            var n=Parent(tile); int depth=0;
            while(n!=null && !tileHost.IsMatch(Class(n)) && depth++<9)n=Parent(n);
            if(n==null || !tileHost.IsMatch(Class(n)))continue;
            var peer=Participant(tile,true);
            if(peer.Length>0)grid.Add(peer);
        }
        CallTiles(call,grid,channel,me);
    }
    internal static void CallTiles(VoiceCall call,List<string> grid,string channel,string me){
        Participants(call,grid,me,call.Key.StartsWith("room:",StringComparison.Ordinal));
        // A one-to-one call can expose just the link to the current DM.
        if(call.Others.Count==0 && channel.Length>0 && !VoicePeer.SameName(channel,me)
            && call.Key.StartsWith("dm:",StringComparison.Ordinal))
            call.Others.Add(channel);
    }
    internal static VoiceSample Inspect(A root,bool names) {
        var req=new CacheRequest{TreeFilter=Automation.RawViewCondition};
        req.Add(A.ClassNameProperty);
        AutomationElementCollection nodes;
        using(req.Activate())nodes=root.FindAll(TreeScope.Descendants,new OrCondition(
            new PropertyCondition(A.ControlTypeProperty,ControlType.Group),
            new PropertyCondition(A.ControlTypeProperty,ControlType.Button),
            new PropertyCondition(A.ControlTypeProperty,ControlType.CheckBox),
            new PropertyCondition(A.ControlTypeProperty,ControlType.ListItem),
            new PropertyCondition(A.ControlTypeProperty,ControlType.Pane)));
        var rows=new List<A>();var tiles=new List<A>();
        A rtc=null,panel=null,opened=null;
        foreach(A n in nodes) {
            var cls=n.Cached.ClassName;
            if(string.IsNullOrEmpty(cls))continue;
            if(Has(cls,"rtcConnectionStatusConnected","rtcConnectionStatusLabel"))rtc=n;
            if(Has(cls,"containerRtcOpened"))opened=n;
            if(Has(cls,"panels"))panel=n;
            if(names && Has(cls,"voiceUser"))rows.Add(n);
            if(names && Has(cls,tileClass))tiles.Add(n);
        }
        if(rtc==null && opened==null)return new VoiceSample(panel==null?VoiceState.Unavailable:VoiceState.Idle);
        if(Has(Class(rtc),"rtcConnectionStatusConnecting","rtcConnectionStatusDisconnected","rtcConnectionStatusError"))
            return new VoiceSample(VoiceState.Unavailable);
        var wrapper=rtc==null?null:ParentClass(rtc,"wrapper","connection");
        if(wrapper==null && opened!=null)wrapper=walker.GetPreviousSibling(opened);
        if(wrapper==null)return new VoiceSample(VoiceState.Unavailable);
        var link=Children(wrapper).FirstOrDefault(n=>n.Current.ControlType==ControlType.Hyperlink);
        var href=link==null?"":link.GetCurrentPropertyValue(ValuePattern.ValueProperty,true) as string??"";
        var id=channelUrl.Match(href).Groups[1].Value;
        // A DM link label can be a person's name. Do not fetch it in timer-only mode.
        var label=names?Name(link):"";
        bool direct=href.Contains("/channels/@me/") || (id.Length==0 && !label.Contains("/") && label.Length>0);
        string key=id.Length>0?id:label;
        var call=new VoiceCall{Key=key.Length==0?"":(direct?"dm:":"room:")+(id.Length==0?"label:":"")+key};
        if(names && key.Length>0){
            try{
                GetPeople(rows,tiles,call,id,direct?label:label.Split('/')[0].Trim(),Self(panel));
            }catch(ElementNotAvailableException){call.ClearNames();}
             catch(InvalidOperationException){call.ClearNames();}
             catch(COMException){call.ClearNames();}
        }
        return new VoiceSample(VoiceState.Connected){Call=call};
    }
    internal static VoiceSample Read(bool names){
        bool running=false;
        foreach(var app in new[]{"Discord","DiscordPTB","DiscordCanary"}){
            var processes=Process.GetProcessesByName(app);
            try {
                foreach(var proc in processes){
                    running=true;
                    try{
                        var h=proc.MainWindowHandle;
                        if(h==IntPtr.Zero)continue;
                        var root=A.FromHandle(h);
                        if(root.Current.ProcessId!=proc.Id)continue;
                        var result=Inspect(root,names);
                        result.Window=h;
                        result.Minimized=IsIconic(h);
                        return result;
                    } catch(Exception){/* The client can be restarting. */}
                }
            } finally {foreach(var p in processes)p.Dispose();}
        }
        return new VoiceSample(running?VoiceState.Unavailable:VoiceState.Missing);
    }
}
}

