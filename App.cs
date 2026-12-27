using System;
using System.Reflection;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly:AssemblyTitle("KeyTempo")]
[assembly:AssemblyProduct("KeyTempo")]
[assembly:AssemblyDescription("定时按键录制与回放")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyFileVersion("1.0.0.0")]

namespace KeyTempo
{
    public static class Entry
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool first;
            using(var mutex=new Mutex(true,@"Local\KeyTempo.Timer.4d592b0c",out first)){
                if(!first){MessageBox.Show("KeyTempo 已打开，请使用任务栏上的窗口。","KeyTempo");return 1;}
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    var view=KeyTempo.Main.View("Main.xaml");
                    app.MainWindow=view;
                    string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Scripts");
                    new KeyTempo.Main(view,folder,args.Length>0?args[0]:null);
                    return app.Run(view);
                }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"KeyTempo",MessageBoxButton.OK,MessageBoxImage.Error);return 1;}
            }
        }
    }
}
