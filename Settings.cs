using System;
using System.IO;
using System.Windows;
using System.Reflection;
namespace EdgeTime {
sealed class Settings {
    public string Screen="";
    public bool UseMusic=true, UseChats=true, UseDiscord=true, TotalOnly, HideNames;
    public bool DiscordNames=true;
    public bool ClockOnly;
    public bool English=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="ru";
    readonly string dir, path;
    public static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    public static readonly string Shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"EdgeTime.lnk");
    public Settings():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"EdgeTime")){}
    internal Settings(string folder){
        dir=folder;
        path=Path.Combine(dir,"preferences.txt");
        try{
            if(!File.Exists(path))return;
            // Version 1.2 had a Russian UI and no language key.
            English=false;
            foreach(string l in File.ReadAllLines(path)) {
                if(l=="language=en") English=true;
                if(l=="language=ru") English=false;
                if(l.StartsWith("screen=")) Screen=l.Substring(7);
                if(l=="music=off") UseMusic=false;
                if(l=="chats=off") UseChats=false;
                if(l=="discord=off") UseDiscord=false;
                if(l=="discordNames=off") DiscordNames=false;
                if(l=="clockOnly=on") ClockOnly=true;
                if(l=="telegram=total") TotalOnly=true;
                if(l=="telegram=compact") HideNames=true;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Save(){
        try{
            Directory.CreateDirectory(dir);
            File.WriteAllLines(path,new[]{English?"language=en":"language=ru","screen="+Screen,UseMusic?"music=on":"music=off",
                UseChats?"chats=on":"chats=off",UseDiscord?"discord=on":"discord=off",
                DiscordNames?"discordNames=on":"discordNames=off",
                ClockOnly?"clockOnly=on":"clockOnly=off",
                TotalOnly?"telegram=total":HideNames?"telegram=compact":"telegram=personal"});
        }catch(Exception e){MessageBox.Show(Ui.Text("Не удалось сохранить настройки.","Could not save settings.")+"\n"+e.Message,"EdgeTime");}
    }
    public static void SetStartup(string link,bool enabled) {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut=shell.CreateShortcut(link);
        if(File.Exists(link) && !string.Equals(shortcut.TargetPath,Exe,StringComparison.OrdinalIgnoreCase))
            throw new IOException(Ui.Text("Ярлык с таким именем уже указывает на другую программу.","A shortcut with this name already points to another program."));
        if(enabled) {
            shortcut.TargetPath=Exe;
            shortcut.WorkingDirectory=Path.GetDirectoryName(Exe);
            shortcut.Description="EdgeTime";
            shortcut.Save();
            if(!File.Exists(link))throw new IOException(Ui.Text("Ярлык не создан.","Could not create the shortcut."));
        } else if(File.Exists(link)) File.Delete(link);
    }
}
}

