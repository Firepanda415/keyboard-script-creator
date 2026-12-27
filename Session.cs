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
        Macro playback;
        Window hud,practice;
        TextBlock overlay;
        string app;
        int countdown;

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
                if(errors.Count>0){Label("Foot").Text=String.Join("、",errors)+" 热键已被占用，可用界面按钮。运行期间按住 F10 也能急停。";Label("Foot").Foreground=Brushes.Firebrick;}
            };
            Click("Record",()=>Begin(true,false,false));Click("Play",()=>Begin(false,false,false));Click("Trial",()=>Begin(false,true,false));
            B("Stop").Click+=(s,e)=>Stop();
        }
        void FinishApp()
        {
            timer.Stop();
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
            foreach(var id in new[]{"Save","SaveAs","New","Open","Record","Play","Add","LeftClick","RightClick","AddWait","Practice"})B(id).IsEnabled=enabled;
            grid.IsEnabled=library.IsEnabled=Get<Grid>("Config").IsEnabled=TBox("ScriptName").IsEnabled=enabled;
            B("Stop").IsEnabled=!enabled;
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
                ShowActivated=false,ShowInTaskbar=false,Focusable=false,Topmost=true,IsHitTestVisible=false,Width=360,Height=44,
                Left=Math.Max(box.Left,box.Right-376),Top=box.Top+18,Content=card};
            hud.SourceInitialized+=(s,e)=>{
                var hwnd=new WindowInteropHelper(hud).Handle;
                Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x08000000|0x20|0x80);
            };
        }
        void Begin(bool rec,bool once,bool fromHotkey)
        {
            if(busy||modal||!win.IsVisible)return;
            if(!rec){
                playback=Build();if(once)playback.Mode="Once";playback.Check(true);
            }else playback=null;
            IntPtr fg=Native.GetForegroundWindow();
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
            cancel.Set();if(initializing)Finish("已取消",null);
        }
        void Run()
        {
            try{
                IntPtr fg=Native.GetForegroundWindow();
                if(fg==IntPtr.Zero || fg==windowId || (expected!=IntPtr.Zero&&expected!=fg))
                    throw new InvalidOperationException("请切换到目标窗口后直接按 F8 或 F9。也可使用右下角的练习窗口。");
                app=Native.ProcessOf(fg);
                if(String.IsNullOrEmpty(app) || Native.IsHeldModifier())throw new InvalidOperationException("请松开 Ctrl、Shift、Alt 和系统键，再开始。");
                if(!recording && target.Length>0 && !String.Equals(app,target,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("当前是 "+app+"，脚本绑定的是 "+target+"。请切换窗口，或先解除绑定。");
                if(!recording && playback.Steps.Where(s=>s.Action!="Wait").Select(s=>Keys.Map[s.Key]).Distinct().Any(Native.Down))
                    throw new InvalidOperationException("请先松开脚本用到的按键，再开始运行。");
                bool mouse=Box("Mouse").IsChecked==true;
                var runtime=new WindowRuntime(fg,cancel);runtime.CheckTarget();
                bool[] initial=recording?runtime.InitialKeys(mouse):null;
                initializing=false;clock.Restart();Pulse();
                worker=new Thread(new ThreadStart(delegate{
                    string msg="已完成";
                    Recorder capture=recording?new Recorder():null;
                    bool clockEnabled=Native.timeBeginPeriod(1)==0;
                    try{
                        if(recording){
                            runtime.Record(capture,mouse,initial,c=>stepNo=c);
                            msg="录制结束";
                        }else{
                            int seed=Guid.NewGuid().GetHashCode();
                            new Player(runtime,(r,s)=>{roundNo=r;stepNo=s;},seed).Play(playback);
                        }
                    }catch(OperationCanceledException){msg=recording?"录制结束":"已停止";}
                    catch(Exception ex){msg=ex.Message;}
                    finally{
                        if(clockEnabled)Native.timeEndPeriod(1);
                        Dispatcher d=win.Dispatcher;
                        d.BeginInvoke(new Action(()=>Finish(msg,capture)));
                    }
                }));
                worker.IsBackground=true;worker.Name="KeyTempo";worker.Start();
            }catch(Exception ex){Finish(ex.Message,null);}
        }
        void Pulse()
        {
            double seconds=clock.Elapsed.TotalSeconds;
            string heading,desc,shortStatus;
            double pct=0;
            if(initializing){
                int rem=(int)Math.Ceiling(Math.Max(0,countdown/1000.0-seconds));
                heading=recording?"准备录制":"准备回放";shortStatus=heading+"   "+rem+" 秒   ·   请切换窗口";
                desc="请切换到目标窗口。按 F10 可取消。";
                pct=countdown==0?0:clock.ElapsedMilliseconds/(double)countdown;
            }else if(recording){
                heading="●  正在录制";shortStatus="●  录制中   "+Time((long)seconds)+"   ·   "+stepNo+" 步";
                desc=app+"    ·    "+stepNo+" 步    ·    "+Time((long)seconds)+"    ·    F8 结束并查看";
                pct=stepNo/(double)Macro.Limit;
            }else{
                bool timed=playback.Mode=="Timed";
                long clockValue=timed?(long)Math.Ceiling(Math.Max(0,playback.DurationSec-seconds)):(long)seconds;
                string display=(timed?"剩余 ":"已用 ")+Time(clockValue);
                string round="第 "+Math.Max(1,roundNo)+(playback.Mode=="Count"?" / "+playback.Rounds:"")+" 轮";
                heading=stepNo==-1?"等待下一轮":"▶  正在回放";
                shortStatus=round+"    ·    "+display;
                desc=app+"    ·    "+shortStatus+(stepNo==-1?"    ·    等待中":"    ·    第 "+Math.Max(1,stepNo)+" 步");
                if(timed)pct=seconds/playback.DurationSec;
                else pct=(Math.Max(1,roundNo)-1+(stepNo<0?1.0:stepNo/(double)playback.Steps.Count))/(playback.Mode=="Once"?1:playback.Rounds);
            }
            overlay.Text=shortStatus+"    ·    "+(recording&&!initializing?"F8 结束":"F10 停止");
            overlay.Foreground=recording?Brushes.LightSalmon:Brushes.Aquamarine;
            Get<ProgressBar>("Progress").Value=Math.Max(0,Math.Min(1,pct));Status(heading,desc);
        }
        void Finish(string reason,Recorder capture)
        {
            timer.Stop();clock.Stop();hud.Hide();bool before=initializing;
            busy=false;initializing=false;
            cancel.Dispose();cancel=null;worker=null;EnableUI(true);
            string shown,detail;
            if(capture!=null && capture.Steps.Count>0){
                Remember();steps=capture.Steps;BindTarget(app);Draw(0);
                shown="已录制 "+steps.Count+" 步";
                detail=(reason=="录制结束"?"":reason+" ")+app+"   ·   当前录制尚未保存，Ctrl+S 保存，撤销可恢复上一次序列。";
            }else if(recording && capture!=null){
                shown="未录到按键";detail=reason+" 原序列保留。";
            }else if(reason=="已完成"||reason=="已停止"){
                shown=reason;detail=app+"    ·    已开始 "+roundNo+" 轮    ·    用时 "+Time((long)Math.Round(clock.Elapsed.TotalSeconds))+"    ·    已释放按键";
            }else{
                shown=before?"已取消":"已停止";detail=reason;
            }
            Status(shown,detail);
            if(reason!="已完成" && reason!="已停止" && reason!="录制结束" && reason!="已取消"){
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
            var desc=new TextBlock{Text="按 F8 开始录制，试试按键和鼠标左右键，再按 F8 结束。\n指针放在深色区域，按 F9 回放，按 F10 停止。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,14),FontSize=14,LineHeight=22};
            var output=new TextBlock{Text="等待按键…",Foreground=Brushes.Aquamarine,TextWrapping=TextWrapping.Wrap,FontSize=17};
            var area=new Border{Background=new SolidColorBrush(Color.FromRgb(18,42,64)),Padding=new Thickness(16),CornerRadius=new CornerRadius(9),Child=output};
            var wrap=new DockPanel{Margin=new Thickness(22)};DockPanel.SetDock(desc,Dock.Top);
            wrap.Children.Add(desc);wrap.Children.Add(area);
            practice=new Window{Title="KeyTempo  ·  练习窗口",Width=495,Height=325,MinWidth=400,MinHeight=240,WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=wrap,Background=Brushes.White,FontFamily=win.FontFamily};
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
            area.MouseDown+=(s,e)=>show(e.ChangedButton==MouseButton.Left?"左键":e.ChangedButton==MouseButton.Right?"右键":e.ChangedButton.ToString());
            practice.Closed+=(s,e)=>practice=null;
            practice.Deactivated+=(s,e)=>{events=0;output.Text="";};practice.Show();practice.Focus();
        }
    }
}
