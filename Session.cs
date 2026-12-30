using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;

namespace KeyTempo
{
    public partial class Main
    {
        bool busy,recording,initializing;
        volatile int roundNo,stepNo;
        readonly List<int> registered=new List<int>();
        IntPtr windowId,expected;
        DispatcherTimer timer;
        ManualResetEvent cancel;
        Stopwatch clock;
        Thread worker;
        Macro[] tasks;
        volatile int taskNo;
        long taskStart;
        Window hud,practice;
        TextBlock overlay;
        string app;
        int countdown;

        string[] unavailable=new string[0];
        TextBlock practiceHelp,practiceKeys;
        void LocalizeSession()
        {
            if(unavailable.Length>0){
                Label("Foot").Text=String.Join(", ",unavailable)+Ui.T(" 热键已被占用，可用界面按钮。运行期间按住 F10 也能急停。"," unavailable. Use the buttons or hold F10 to stop.");
                Label("Foot").Foreground=Brushes.Firebrick;
                Label("QueueFoot").Text=Label("Foot").Text;
                Label("QueueFoot").Foreground=Brushes.Firebrick;
            }
            if(practice==null)return;
            practice.Title=Ui.T("KeyTempo  ·  练习窗口","KeyTempo  ·  Practice");
            practiceHelp.Text=Ui.T("按 F8 开始录制，试试按键和鼠标左右键，再按 F8 结束。\n指针放在深色区域，按 F9 回放，按 F10 停止。",
                "Press F8 to record keys and clicks. Press F8 again to finish.\nKeep the pointer in the dark area. F9 plays and F10 stops.");
            practiceKeys.Text=Ui.T("等待按键…","Waiting for input…");
        }
        void InitSessions()
        {
            timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
            timer.Tick+=(s,e)=>{
                if(!busy)return;
                if(initializing && clock.ElapsedMilliseconds>=countdown)Run();
                if(busy)Pulse();
            };
            win.SourceInitialized+=(s,e)=>{
                windowId=new WindowInteropHelper(win).Handle;
                HwndSource.FromHwnd(windowId).AddHook(Message);
                var errors=new List<string>();
                for(int code=119;code<=121;code++){
                    if(Native.RegisterHotKey(windowId,code,0x4000,(uint)code))registered.Add(code);
                    else errors.Add("F"+(code-111));
                }
                unavailable=errors.ToArray();LocalizeSession();
            };
            Click("Record",()=>Begin(true,false,false));Click("Play",()=>Begin(false,false,false));Click("Trial",()=>Begin(false,true,false));
            B("Stop").Click+=(s,e)=>Stop();
        }
        void FinishApp()
        {
            CancelDrag();timer.Stop();
            foreach(int code in registered)Native.UnregisterHotKey(windowId,code);
            if(practice!=null)practice.Close();
            if(hud!=null)hud.Close();
        }
        IntPtr Message(IntPtr h,int m,IntPtr word,IntPtr l,ref bool handled)
        {
            if(m==0x0312&&!modal){
                handled=true;int key=word.ToInt32();
                if(busy){
                    if(key==121 || (recording && key==119) || (!recording && key==120))Stop();
                }else if(key!=121){
                    Safe(()=>Begin(key==119,false,true));
                }
            }
            return IntPtr.Zero;
        }
        void Status(string state,string message)
        {
            Label("State").Text=state;Label("Status").Text=message;Label("Status").ToolTip=message;
        }
        void EnableUI(bool enabled)
        {
            foreach(var id in new[]{"SwitchLanguage","Save","SaveAs","New","Open","Record","Play","Add","LeftClick","RightClick","AddWait","Practice"})B(id).IsEnabled=enabled;
            grid.IsEnabled=library.IsEnabled=Get<Grid>("Config").IsEnabled=TBox("ScriptName").IsEnabled=enabled;
            B("Stop").IsEnabled=!enabled;
            B("LibraryTab").IsEnabled=B("QueueTab").IsEnabled=Get<Border>("QueueView").IsEnabled=enabled;
            Get<StackPanel>("QueueFiles").IsEnabled=enabled;
            B("Play").IsEnabled=enabled && (!queueMode || scripts.Queue.Count>0);
            RowState();
            Get<ProgressBar>("Progress").Visibility=!enabled?Visibility.Visible:Visibility.Collapsed;
        }

        void MakeHud()
        {
            if(hud!=null)return;
            overlay=new TextBlock{FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),Foreground=Brushes.White,FontSize=14,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            var card=new Border{CornerRadius=new CornerRadius(9),Padding=new Thickness(14,6,14,6),Child=overlay,Background=new SolidColorBrush(Color.FromArgb(239,15,38,57))};
            var box=SystemParameters.WorkArea;
            hud=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,
                ShowActivated=false,ShowInTaskbar=false,Focusable=false,Topmost=true,IsHitTestVisible=false,Width=452,Height=44,
                Left=Math.Max(box.Left,box.Right-468),Top=box.Top+18,Content=card};
            hud.SourceInitialized+=(s,e)=>{
                var hwnd=new WindowInteropHelper(hud).Handle;
                Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x08000000|0x20|0x80);
            };
        }
        void Begin(bool rec,bool once,bool fromHotkey)
        {
            if(busy||modal||!win.IsVisible||drag!=null||(rec && queueMode))return;
            IntPtr fg=Native.GetForegroundWindow();
            if(rec)tasks=null;
            else if(queueMode){
                tasks=TaskSequence.Load(scripts.Queue);
                for(int i=0;i<tasks.Length;i++)scripts.Queue[i]=new LibraryRow(scripts.Queue[i].File,tasks[i]);
                RefreshQueue(0);
            }else{
                Macro doc=Build();if(once)doc.Mode="Once";doc.Check(true);
                tasks=new[]{doc};
            }
            taskNo=0;Interlocked.Exchange(ref taskStart,0);
            expected=fromHotkey&&fg!=windowId?fg:IntPtr.Zero;
            countdown=expected==IntPtr.Zero?3000:0;
            MakeHud();
            recording=rec;roundNo=0;stepNo=0;
            busy=initializing=true;
            EnableUI(false);clock=Stopwatch.StartNew();
            cancel=new ManualResetEvent(false);
            if(countdown==0)Run();
            if(busy){Pulse();hud.Show();timer.Start();}
        }
        void Stop()
        {
            if(!busy)return;
            cancel.Set();if(initializing)Finish(null,true);
        }
        internal static string TargetName(string processName,bool inPractice)
        {
            return inPractice?"KeyTempo":processName;
        }
        void Run()
        {
            try{
                IntPtr fg=Native.GetForegroundWindow();
                if(fg==IntPtr.Zero || fg==windowId || (expected!=IntPtr.Zero&&expected!=fg))
                    throw new InvalidOperationException(Ui.T("请切换到目标窗口后直接按 F8 或 F9。也可使用右下角的练习窗口。","Press F8 or F9 in the target window, or open Practice first."));
                app=TargetName(Native.ProcessOf(fg),practice!=null && new WindowInteropHelper(practice).Handle==fg);
                if(String.IsNullOrEmpty(app) || Native.IsHeldModifier())throw new InvalidOperationException(Ui.T("请松开 Ctrl、Shift、Alt 和系统键，再开始。","Release Ctrl, Shift, Alt and the Windows key before starting."));
                if(!recording)TaskSequence.CheckTargets(tasks,app);
                if(!recording && tasks.Distinct().SelectMany(m=>m.Steps).Where(s=>s.Action!="Wait").Select(s=>Keys.Map[s.Key]).Distinct().Any(Native.Down))
                    throw new InvalidOperationException(Ui.T("请先松开脚本用到的按键，再开始运行。","Release the keys and mouse buttons used by the script before starting."));
                bool mouse=Box("Mouse").IsChecked==true;
                var runtime=new WindowRuntime(fg,cancel);runtime.CheckTarget();
                bool[] initial=recording?runtime.InitialKeys(mouse):null;
                initializing=false;clock.Restart();Pulse();
                worker=new Thread(new ThreadStart(delegate{
                    string error=null;
                    bool stopped=false;
                    Recorder capture=recording?new Recorder():null;
                    bool clockEnabled=Native.timeBeginPeriod(1)==0;
                    try{
                        if(recording){
                            runtime.Record(capture,mouse,initial,c=>stepNo=c);
                        }else{
                            int seed=Guid.NewGuid().GetHashCode();
                            TaskSequence.Run(runtime,tasks,i=>{
                                if(i>0 && (Native.IsHeldModifier() || tasks[i].Steps.Where(s=>s.Action!="Wait").Select(s=>Keys.Map[s.Key]).Distinct().Any(Native.Down)))
                                    throw new InvalidOperationException(Ui.T("下一项使用的按键正被按住，队列已停止。","Queue stopped because a key for the next task is held."));
                                roundNo=0;stepNo=0;
                                Interlocked.Exchange(ref taskStart,clock.ElapsedMilliseconds);
                                taskNo=i;
                            },(r,s)=>{roundNo=r;stepNo=s;},seed);
                        }
                    }catch(OperationCanceledException){stopped=true;}
                    catch(Exception ex){error=ex.Message;}
                    finally{
                        if(clockEnabled)Native.timeEndPeriod(1);
                        Dispatcher d=win.Dispatcher;
                        d.BeginInvoke(new Action(()=>Finish(capture,stopped,error)));
                    }
                }));
                worker.IsBackground=true;worker.Name="KeyTempo";worker.Start();
            }catch(Exception ex){Finish(null,false,ex.Message);}
        }
        void Pulse()
        {
            double seconds=clock.Elapsed.TotalSeconds;
            string heading,desc,shortStatus;
            double pct=0;
            if(initializing){
                int rem=(int)Math.Ceiling(Math.Max(0,countdown/1000.0-seconds));
                heading=recording?Ui.T("准备录制","Record in"):Ui.T("准备回放","Play in");shortStatus=heading+"   "+rem+Ui.T(" 秒   ·   请切换窗口"," s   ·   Switch windows");
                desc=Ui.T("请切换到目标窗口。按 F10 可取消。","Switch to the target window. Press F10 to cancel.");
                pct=countdown==0?0:clock.ElapsedMilliseconds/(double)countdown;
            }else if(recording){
                heading=Ui.T("●  正在录制","●  Recording");shortStatus=Ui.T("●  录制中   ","●  Recording   ")+Time((long)seconds)+"   ·   "+Ui.Steps(stepNo);
                desc=app+"    ·    "+Ui.Steps(stepNo)+"    ·    "+Time((long)seconds)+Ui.T("    ·    F8 结束并查看","    ·    F8 to finish");
                pct=stepNo/(double)Macro.Limit;
            }else{
                int index=taskNo;
                var playback=tasks[index];
                seconds=Math.Max(0,seconds-Interlocked.Read(ref taskStart)/1000.0);
                bool timed=playback.Mode=="Timed";
                long clockValue=timed?(long)Math.Ceiling(Math.Max(0,playback.DurationSec-seconds)):(long)seconds;
                string display=(timed?Ui.T("剩余 ","Left "):Ui.T("已用 ","Elapsed "))+Time(clockValue);
                string round=Ui.F("第 {0} 轮","Round {0}",Math.Max(1,roundNo)+(playback.Mode=="Count"?" / "+playback.Rounds:""));
                heading=stepNo==-1?Ui.T("等待下一轮","Between rounds"):Ui.T("▶  正在回放","▶  Playing");
                shortStatus=round+"    ·    "+display;
                desc=app+"    ·    "+shortStatus+(stepNo==-1?Ui.T("    ·    等待中","    ·    Waiting"):Ui.F("    ·    第 {0} 步","    ·    Step {0}",Math.Max(1,stepNo)));
                if(timed)pct=seconds/playback.DurationSec;
                else pct=(Math.Max(1,roundNo)-1+(stepNo<0?1.0:stepNo/(double)playback.Steps.Count))/(playback.Mode=="Once"?1:playback.Rounds);
                if(queueMode){
                    if(taskList.SelectedIndex!=index){
                        taskList.SelectedIndex=index;
                        taskList.ScrollIntoView(taskList.Items[index]);
                    }
                    string task=(index+1)+" / "+tasks.Length;
                    desc=task+"    ·    "+playback.Name+"    ·    "+desc;
                    shortStatus=Ui.T("任务 ","Task ")+task+"    ·    "+display;
                    pct=(index+Math.Min(1,pct))/tasks.Length;
                }
            }
            overlay.Text=shortStatus+"    ·    "+(recording&&!initializing?Ui.T("F8 结束","F8 Finish"):Ui.T("F10 停止","F10 Stop"));
            overlay.Foreground=recording?Brushes.LightSalmon:Brushes.Aquamarine;
            Get<ProgressBar>("Progress").Value=Math.Max(0,Math.Min(1,pct));Status(heading,desc);
        }
        void Finish(Recorder capture,bool stopped,string error=null)
        {
            timer.Stop();clock.Stop();hud.Hide();bool before=initializing;
            busy=false;initializing=false;
            cancel.Dispose();cancel=null;worker=null;EnableUI(true);
            string shown,detail;
            if(capture!=null && capture.Steps.Count>0){
                Remember();steps=capture.Steps;BindTarget(app);Draw(0);
                shown=Ui.T("已录制 ","Recorded ")+Ui.Steps(steps.Count);
                detail=(error==null?"":error+" ")+app+Ui.T("   ·   当前录制尚未保存，Ctrl+S 保存，撤销可恢复上一次序列。","   ·   Ctrl+S saves the recording. Undo restores the previous sequence.");
            }else if(recording && capture!=null){
                shown=Ui.T("未录到按键","No input recorded");detail=(error??Ui.T("录制结束","Recording ended"))+Ui.T(" 原序列保留。"," The previous sequence is unchanged.");
            }else if(error==null && !before){
                shown=stopped?Ui.T("已停止","Stopped"):Ui.T("已完成","Completed");detail=app+Ui.F("    ·    已开始 {0} 轮    ·    用时 {1}    ·    已释放按键","    ·    Rounds started {0}    ·    Elapsed {1}    ·    Keys released",roundNo,Time((long)Math.Round(clock.Elapsed.TotalSeconds)));
            }else{
                shown=before?Ui.T("已取消","Cancelled"):Ui.T("已停止","Stopped");detail=error??shown;
            }
            if(queueMode && !before){
                string time=Time((long)Math.Round(clock.Elapsed.TotalSeconds));
                if(error==null)detail=Ui.F("任务 {0} / {1}    ·    {2}    ·    总用时 {3}    ·    已释放按键","Task {0} / {1}    ·    {2}    ·    Total time {3}    ·    Keys released",taskNo+1,tasks.Length,tasks[taskNo].Name,time);
                else detail=Ui.F("任务 {0} / {1}    ·    {2}","Task {0} / {1}    ·    {2}",taskNo+1,tasks.Length,error);
                taskList.SelectedIndex=taskNo;
                taskList.ScrollIntoView(taskList.Items[taskNo]);
            }
            tasks=null;
            Status(shown,detail);
            if(error!=null){
                if(!win.IsActive){
                    overlay.Text=detail;overlay.Foreground=Brushes.LightSalmon;hud.Show();
                    var flash=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
                    flash.Tick+=(s,e)=>{flash.Stop();if(!busy)hud.Hide();};flash.Start();
                }
            }
        }
        void Practice()
        {
            if(practice!=null){practice.Activate();return;}
            var desc=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,14),FontSize=14,LineHeight=22};
            var output=new TextBlock{Foreground=Brushes.Aquamarine,TextWrapping=TextWrapping.Wrap,FontSize=17};
            var area=new Border{Background=new SolidColorBrush(Color.FromRgb(18,42,64)),Padding=new Thickness(16),CornerRadius=new CornerRadius(9),Child=output};
            var wrap=new DockPanel{Margin=new Thickness(22)};DockPanel.SetDock(desc,Dock.Top);
            wrap.Children.Add(desc);wrap.Children.Add(area);
            practice=new Window{Width=505,Height=325,MinWidth=400,MinHeight=240,WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=wrap,Background=Brushes.White,FontFamily=win.FontFamily};
            practiceHelp=desc;practiceKeys=output;LocalizeSession();
            InputMethod.SetIsInputMethodEnabled(practice,false);
            int events=0;
            Action<string> show=key=>{
                if(events==0||output.Text.Length>118)output.Text="";
                output.Text+=(++events).ToString()+" "+key+"   ";
            };
            practice.PreviewKeyDown+=(s,e)=>{
                var k=RealKey(e);
                if(!e.IsRepeat&&!Keys.Reserved(KeyInterop.VirtualKeyFromKey(k)))show(k.ToString());
                if(k!=Key.F4)e.Handled=true;
            };
            area.MouseDown+=(s,e)=>show(e.ChangedButton==MouseButton.Left?Ui.T("左键","Left click"):e.ChangedButton==MouseButton.Right?Ui.T("右键","Right click"):e.ChangedButton.ToString());
            practice.Closed+=(s,e)=>{practice=null;practiceKeys=practiceHelp=null;};
            practice.Deactivated+=(s,e)=>{events=0;output.Text="";};practice.Show();practice.Focus();
        }
    }
}
