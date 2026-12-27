using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using Windows.Media.Control;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace EdgeTime {
sealed class Song {
    public string Title, Artist;
    public double Elapsed, Duration;
    public ImageSource Art;
}
sealed class Music {
    static async Task<T> WaitFor<T>(Windows.Foundation.IAsyncOperation<T> operation) {
        for(int i=0;operation.Status==Windows.Foundation.AsyncStatus.Started;i++) {
            if(i>=100) {operation.Cancel();throw new TimeoutException();}
            await Task.Delay(25);
        }
        return operation.GetResults();
    }
    Manager manager;
    ImageSource cover;
    string key;
    DateTime lastPlay=DateTime.MinValue;
    public Phrase Status=new Phrase("Ожидание","Waiting");
    public static bool IsSpotify(string id) {
        return !string.IsNullOrEmpty(id) && (id.Equals("Spotify",StringComparison.OrdinalIgnoreCase)
            || id.Equals("Spotify.exe",StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("SpotifyAB.SpotifyMusic_",StringComparison.OrdinalIgnoreCase)
            || id.EndsWith(@"\Spotify.exe",StringComparison.OrdinalIgnoreCase));
    }
    static async Task<ImageSource> Cover(GlobalSystemMediaTransportControlsSessionMediaProperties meta) {
        if (meta.Thumbnail==null) return null;
        using (var stream=await WaitFor(meta.Thumbnail.OpenReadAsync())) {
            if(stream.Size==0 || stream.Size>12000000) return null;
            using(var reader=new Windows.Storage.Streams.DataReader(stream)) {
                var bytes=new byte[await WaitFor(reader.LoadAsync((uint)stream.Size))];
                reader.ReadBytes(bytes);
                using(var src=new MemoryStream(bytes)){
                var image=new BitmapImage();
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.DecodePixelWidth=160;
                image.StreamSource=src;
                image.EndInit();
                var mono=new FormatConvertedBitmap(image,PixelFormats.Gray8,null,0);
                mono.Freeze();
                return mono;}
            }
        }
    }
    DateTime retry;
    internal static double Position(double duration,double position,double extra,double rate) {
        if(double.IsNaN(rate) || double.IsInfinity(rate))rate=1;
        if(extra<0 || extra>duration)extra=0;
        return Math.Min(duration,Math.Max(0,position+extra*rate));
    }
    internal static Song ParseCaption(string caption) {
        if (string.IsNullOrWhiteSpace(caption)) return null;
        var fields=caption.Split(new[]{" - "," – "," — "},2,StringSplitOptions.None);
        if(fields.Length!=2 || string.IsNullOrWhiteSpace(fields[0]) || string.IsNullOrWhiteSpace(fields[1]))return null;
        if(fields[0].StartsWith("Spotify",StringComparison.OrdinalIgnoreCase))return null;
        return new Song{Artist=fields[0].Trim(),Title=fields[1].Trim()};
    }
    Song FromWindow(Phrase reason){
        Status=reason;
        try {
            foreach(var p in System.Diagnostics.Process.GetProcessesByName("Spotify")) using(p) {
                var song=ParseCaption(p.MainWindowTitle);
                if(song!=null){Status=new Phrase("Только заголовок окна","Window title only");return song;}
            }
        }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        return null;
    }
    public async Task<Song> Read() {
        if(DateTime.UtcNow<retry)return FromWindow(new Phrase("Системные медиаданные недоступны","Media information unavailable"));
        try {
            if(manager==null) manager=await WaitFor(Manager.RequestAsync());
            Session found=null;
            foreach(var s in manager.GetSessions()) {
                if(!IsSpotify(s.SourceAppUserModelId)) continue;
                found=s;
                if(s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) break;
            }
            if(found==null) {key=null; cover=null; lastPlay=DateTime.MinValue; return FromWindow(new Phrase("Нет сеанса Spotify","No Spotify session"));}
            var state=found.GetPlaybackInfo();
            bool playing=state.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if(playing) lastPlay=DateTime.UtcNow;
            else if(state.PlaybackStatus!=GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused ||
                    (DateTime.UtcNow-lastPlay).TotalSeconds>10) {Status=new Phrase("Воспроизведение остановлено","Playback stopped");return null;}
            var meta=await WaitFor(found.TryGetMediaPropertiesAsync());
            if(meta==null || string.IsNullOrWhiteSpace(meta.Title)) return FromWindow(new Phrase("Нет названия трека","Track title unavailable"));
            string identity=meta.Title+"\n"+meta.Artist+"\n"+meta.AlbumTitle;
            if(key!=identity) {
                key=identity;
                try {cover=await Cover(meta);} catch {cover=null;}
            }
            var song=new Song {Title=meta.Title,Artist=meta.Artist,Art=cover};
            var p=found.GetTimelineProperties();
            if(p!=null && p.EndTime>p.StartTime) {
                song.Duration=(p.EndTime-p.StartTime).TotalSeconds;
                double extra=(DateTimeOffset.UtcNow-p.LastUpdatedTime).TotalSeconds;
                song.Elapsed=Position(song.Duration,(p.Position-p.StartTime).TotalSeconds,playing?extra:0,state.PlaybackRate??1);
            }
            Status=playing?new Phrase("Играет","Playing"):new Phrase("Пауза","Paused");
            return song;
        } catch(Exception e) {
            manager=null;
            retry=DateTime.UtcNow.AddSeconds(e is UnauthorizedAccessException?60:8);
            return FromWindow(new Phrase("Системные медиаданные недоступны","Media information unavailable"));
        }
    }
}
}
