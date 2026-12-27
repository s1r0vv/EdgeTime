using System;
using System.Windows.Automation;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace EdgeTime {
internal static class ChatProbe {
    internal static Phrase Report(bool titleOnly){
        if(titleOnly)return new Phrase(
            "В режиме «Только заголовок» проверка списка чатов отключена.",
            "The chat list check is disabled in window title only mode.");
        var timer=Stopwatch.StartNew();
        try {
            var tg=TelegramWindow.Find();
            if(tg.Window==IntPtr.Zero) {
                return tg.Pid==0
                    ? new Phrase("Процесс Telegram не найден","Telegram is not running.")
                    : new Phrase("Окно Telegram не найдено","Telegram window not found.");
            }
            if(tg.Hidden) {
                return new Phrase(
                    "Telegram в трее. Для имён сверните открытое окно кнопкой «−».",
                    "Telegram is in the system tray. To see names, open Telegram and minimize it with the minus button.");
            }
            if(tg.Foreground)return new Phrase("Сверните Telegram для проверки.","Minimize Telegram to run the check.");
            var root=AutomationElement.FromHandle(tg.Window);
            if(root.Current.ProcessId!=tg.Pid)return new Phrase("Окно изменилось.","Window changed.");
            var q=new ChatRows();
            int recognized;
            var data=Chats.Scan(root,out recognized,q,true);
            long ms=timer.ElapsedMilliseconds;
            return new Phrase(
                (tg.Minimized?"Свёрнуто":"Открыто")+(tg.Total>0?" · Общий счётчик есть":" · Общий счётчик пуст")+" · Проверка за "+ms+" мс\n"+
                "Списки "+q.lists+"   Строки "+q.rows+"   Диалоги "+q.dialogs+"\n"+
                "Распознано "+q.matching+"   Отфильтровано "+q.typed+"   Счётчики "+q.counters+"\n"+
                "Личные чаты с непрочитанными: "+data.Count,
                (tg.Minimized?"Minimized":"Open")+(tg.Total>0?" · Total available":" · No total shown")+" · Checked in "+ms+" ms\n"+
                "Lists "+q.lists+"   Rows "+q.rows+"   Chats "+q.dialogs+"\n"+
                "Recognized "+q.matching+"   Filtered "+q.typed+"   Counters "+q.counters+"\n"+
                "Unread private chats: "+data.Count);
        } catch(Exception e) {
            var code=e.GetType().Name+"   "+e.HResult.ToString("X");
            return new Phrase("Ошибка проверки: "+code,"Check failed: "+code);
        }
    }
    internal static void Show(bool titleOnly){
        var output=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(18),FontSize=14};
        var win=new Window{ShowActivated=false,Content=output,Width=570,Height=290,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize};
        var result=new Phrase("Проверяю доступность полей Telegram…","Checking Telegram fields…");
        Action refresh=delegate{
            win.Title=Ui.Text("EdgeTime · Проверка Telegram","EdgeTime · Telegram check");
            output.Text=result.ToString();
        };
        refresh();
        Ui.Changed+=refresh;
        win.Closed+=delegate{Ui.Changed-=refresh;};
        win.Loaded+=async delegate{
            result=await Task.Run(()=>Report(titleOnly));
            if(win.IsVisible)refresh();
        };
        win.Show();
    }
}
}
