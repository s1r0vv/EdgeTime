using System;
using System.Collections.Generic;
using EdgeTime;

// Synthetic inputs only. No desktop clients or account data are required.
internal static class EdgeTimeTests {
    static int checks;
    static void Check(bool result, string description) {
        if(!result)throw new InvalidOperationException(description);
        checks++;
    }

    static void Telegram() {
        Ui.Select(true);
        Check(ChatProbe.Report(true).ToString().Contains("disabled"),"Title-only diagnostics");
        Check(TelegramWindow.Counter("Telegram (12)")==12,"Title count");
        Check(TelegramWindow.Counter("Telegram")==0,"No count");
        Check(ChatRows.Personal("Demo, 2 новых сообщения, preview").Name=="Demo","No preview");
        Check(ChatRows.Personal("Demo, Pinned, 15 new messages, preview").Count==15,"Pinned chat");
        Check(ChatRows.Personal("Channel, 2 new messages")==null,"Channel");
        Check(ChatRows.Personal("Demo, preview, 2 new messages")==null,"No counter in preview");
        Check(Chats.Parse("Bot","Demo","3 unread messages")==null,"Bot");
        Check(Chats.Parse("","Demo","1,240 unread messages").Count==1240,"Thousands");
        var unread=new List<Contact>{new Contact("Demo",3)};
        var compact=Chats.Display(10,unread,true);
        Check(compact.Count==1 && compact[0].Highlight && !compact[0].Name.Contains("Demo"),"Hidden names");
        Check(!Chats.Summary(5)[0].Highlight,"Unconfirmed count");
        Check(Chats.Display(0,unread,true)[0].Name=="Private chats","Missing title");
    }

    static void MusicAndDate() {
        Check(Music.IsSpotify("Spotify.exe") && !Music.IsSpotify("browser.exe"),"Source filter");
        Check(Music.ParseCaption("Artist - Track").Title=="Track","Window fallback");
        Check(Music.ParseCaption("Spotify Premium")==null,"No track");
        Check(Music.Position(100,50,5,1)==55,"Position");
        Check(Music.Position(100,98,5,1)==100,"End of track");
        Check(Music.Position(100,50,5,double.NaN)==55,"Invalid playback rate");
        Check(Face.Remaining(new DateTime(2028,1,1))==365,"Leap year");
        Check(Face.Remaining(new DateTime(2028,12,31))==0,"Last day");
        Ui.Select(false);
        Check(Ui.Days(21)=="21 день" && Ui.Days(112)=="112 дней","Russian days");
        Ui.Select(true);
        Check(Ui.Days(1)=="1 day" && Ui.Days(21)=="21 days","English days");
    }

    static VoiceSample Room(string key, params string[] peers) {
        var call=new VoiceCall{Key=key};
        DiscordReader.Participants(call,new List<string>(peers),"Local",true);
        return new VoiceSample(VoiceState.Connected){Call=call,Minimized=true};
    }
    static void Discord() {
        var session=new VoiceSession();
        var start=TimeSpan.FromMilliseconds(372);
        session.Update(Room("room:1","Alias","Alias"),start);
        Check(session.Current.Rows==0,"Solo channel");
        var face=new Face{VoiceTime=start,Call=session.Current};
        int changes=0;
        for(int i=1;i<=200;i++){
            var now=start+TimeSpan.FromMilliseconds(33*i);
            if(i%61==0){
                session.Update(Room("room:1","Alias","Guest","Guest"),now);
                face.Call=session.Current;
                face.VoiceTime=now;
            }
            face.AdvanceVoiceClock(now);
            // Both a poll and a clock tick can repaint the current second.
            if(face.Call.Elapsed(face.VoiceTime)!="00:0"+changes){
                changes++;
                Check(face.Call.Elapsed(face.VoiceTime)=="00:0"+changes,"Sequential seconds");
            }
        }
        Check(changes==6,"Independent clock");
        Check(session.Current.Rows==1 && session.Current.Others[0]=="Guest","Alias and duplicates");
        Check(session.Current.Elapsed(start+TimeSpan.FromHours(1))=="01:00:00","Hour rollover");
        Check(!session.Last.Report(start,true).Contains("Guest"),"Anonymous status");
        session.Update(new VoiceSample(VoiceState.Unavailable),start+TimeSpan.FromSeconds(7));
        session.Update(Room("room:1"),start+TimeSpan.FromSeconds(9));
        Check(session.Current.Start==start,"Briefly unavailable");
        session.Update(Room("room:2"),start+TimeSpan.FromSeconds(11));
        Check(session.Current.Start!=start,"Channel change");
        session.Update(new VoiceSample(VoiceState.Idle),start+TimeSpan.FromSeconds(12));
        Check(session.Current==null,"Hang up");
        var dm=new VoiceCall{Key="dm:label:Guest"};
        DiscordReader.CallTiles(dm,new List<string>(),"Guest","Local");
        Check(dm.Rows==1,"DM fallback");
        dm.ClearNames();
        Check(dm.Rows==0 && dm.Key=="" && dm.LocalAlias=="","Timer-only data minimization");
    }

    static void CompactMode(){
        var face=new Face{Now=new DateTime(2026,1,1,12,34,0),Song=new Song(),Call=new VoiceCall()};
        face.People.Add(new Contact("Demo",1));
        int original=face.H;
        face.Compact=true;
        Check(face.PanelWidth==144 && face.H==48,"Clock-only bounds");
        face.Call.Others.Add("Guest");
        Check(face.H==48,"Background update must not expand the clock");
        Check(Panel.NearArrow(24,24) && Panel.NearArrow(34,34),"Arrow approach");
        Check(!Panel.NearArrow(70,24),"Time area fades normally");
        face.Compact=false;
        Check(face.PanelWidth==330 && face.H==original+26,"Restore current data");
    }

    [STAThread] static int Main() {
        try {
            Telegram();
            MusicAndDate();
            Discord();
            CompactMode();
            Console.WriteLine("Passed {0} checks.",checks);
            return 0;
        }catch(Exception e){
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
