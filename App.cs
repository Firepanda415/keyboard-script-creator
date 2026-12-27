using System;
using System.Reflection;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly:AssemblyTitle("KeyTempo")]
[assembly:AssemblyProduct("KeyTempo")]
[assembly:AssemblyCopyright("Copyright (c) 2026 Muqing Zheng")]
[assembly:AssemblyMetadata("License","LicenseRef-MITNC-1.0")]
[assembly:AssemblyDescription("KeyTempo | Keyboard and mouse recorder | 键鼠录制与定时回放")]
[assembly:AssemblyVersion("1.2.0.0")]
[assembly:AssemblyFileVersion("1.2.0.0")]

namespace KeyTempo
{
    public static class Entry
    {
        internal static void PrepareFolder(string folder)
        {
            if(Directory.Exists(folder))return;
            Directory.CreateDirectory(folder);
            using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Demo.json"))
            using(var output=new FileStream(Path.Combine(folder,"Demo.json"),FileMode.CreateNew,FileAccess.Write))
                input.CopyTo(output);
        }
        [STAThread]
        public static int Main(string[] args)
        {
            Ui.Load();
            bool first;
            using(var mutex=new Mutex(true,@"Local\KeyTempo.Timer.4d592b0c",out first)){
                if(!first){MessageBox.Show(Ui.T("KeyTempo 已打开，请使用任务栏上的窗口。","KeyTempo is already open. Select it on the taskbar."),"KeyTempo");return 1;}
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    var view=KeyTempo.Main.View("Main.xaml");
                    app.MainWindow=view;
                    string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Scripts");
                    PrepareFolder(folder);
                    string index=Path.Combine(Path.GetDirectoryName(Ui.PreferencePath),"library-v1.dat");
                    new KeyTempo.Main(view,folder,args.Length>0?args[0]:null,index);
                    return app.Run(view);
                }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"KeyTempo",MessageBoxButton.OK,MessageBoxImage.Error);return 1;}
            }
        }
    }
}
