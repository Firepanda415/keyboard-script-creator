using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeyTempo
{
    sealed class Fake:IRuntime
    {
        public long Now{get;set;}
        public long StopAt=Int64.MaxValue;
        public List<string> events=new List<string>();
        public List<long> downs=new List<long>();
        public void CheckTarget(){if(Now>=StopAt)throw new OperationCanceledException();}
        public void WaitUntil(long at){Now=Math.Max(Now,Math.Min(StopAt,at));CheckTarget();}
        public void Send(int vk,bool down){events.Add(Now+(down?"+":"-")+vk);if(down)downs.Add(Now);}
    }
    static class Tests
    {
        static int passed=0;
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
        static void Fail(Action f,string name){try{f();}catch(InvalidDataException){Check(true,name);return;}throw new Exception("Expected refusal "+name);}
        static void Expect(Macro m, string name){Fail(()=>m.Check(true),name);}
        static Player Engine(Fake f){return new Player(f,(a,b)=>{},458);}
        static void Snapshot(Window w,string filename)
        {
            FrameworkElement root=(FrameworkElement)w.Content;
            w.Content=null;
            var wrap=new Border{Background=w.Background,Child=root,Width=w.Width,Height=w.Height};
            TextBlock.SetFontFamily(wrap,w.FontFamily);TextBlock.SetFontSize(wrap,w.FontSize);TextBlock.SetForeground(wrap,w.Foreground);
            wrap.Resources=w.Resources;
            wrap.Measure(new Size(w.Width,w.Height));
            wrap.Arrange(new Rect(0,0,w.Width,w.Height));wrap.UpdateLayout();
            wrap.Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            wrap.UpdateLayout();
            var rt=new RenderTargetBitmap((int)w.Width,(int)w.Height,96,96,PixelFormats.Pbgra32);
            rt.Render(wrap);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(rt));
            using(var st=File.Create(Path.Combine("out",filename)))png.Save(st);
        }
        [STAThread]
        public static int Main()
        {
            try{
                Check(KeyTempo.Main.ParseDuration("04:00:00")==14400 && KeyTempo.Main.ParseDuration("0：05：00")==300,"duration parser");
                Check(KeyTempo.Main.ParsePeriod("0.025")==25,"subsecond period");
                Fail(()=>KeyTempo.Main.ParseDuration("00:60:00"),"reject invalid minutes");
                Fail(()=>KeyTempo.Main.ParsePeriod("0.0005"),"reject unsupported precision");
                Macro m=new Macro();Expect(m,"empty script");
                Check(m.Mouse,"record mouse by default");
                var clicks=new Macro{Mode="Once",JitterMs=0,Steps=new List<Step>{new Step(0,"Tap","鼠标左键"),new Step(45,"Tap","鼠标右键")}};
                var clickClock=new Fake();Engine(clickClock).Play(clicks);
                Check(String.Join(" ",clickClock.events)=="0+1 55-1 100+2 155-2","click both mouse buttons then release");
                clickClock=new Fake{StopAt=134};try{Engine(clickClock).Play(clicks);}catch(OperationCanceledException){}
                Check(clickClock.events.Last()=="134-2","release mouse on stop");
                var f=new Fake();var engine=Engine(f);
                m.Steps.Add(new Step(0,"Tap","E"));
                engine.Play(m);
                Check(f.Now==14400000 && f.downs.Count==240,"4 hours -> 240 starts and a hard deadline");
                Check(f.downs.Select((x,i)=>Math.Abs(x-i*60000L)).Max()<=10&&f.downs.Distinct().Count()==240,"anchored start times");
                Check(f.downs.Zip(f.downs.Skip(1),(before,after)=>Math.Abs(after-before-60000)).Max()<=20,"jitter bounds between rounds");
                var random=Enumerable.Range(0,3000).Select(n=>engine.Offset(130,20)).ToList();
                Console.WriteLine("Range {0}-{1}, {2} values",random.Min(),random.Max(),random.Distinct().Count());
                Check(random.Min()==110&&random.Max()==150&&random.Distinct().Count()>25,"independent randomized waits");
                Check(engine.Offset(0,20)==0&&engine.Offset(1,20)==1&&engine.Offset(42,0)==42,"zero and short waits");
                m.DurationSec=1;m.JitterMs=0;
                m.Steps=new List<Step>{new Step(0,"Down","左 Ctrl"),new Step(50,"Down","E"),new Step(2000,"Up","E"),new Step(20,"Up","左 Ctrl")};
                f=new Fake();Engine(f).Play(m);
                Check(String.Join(" ",f.events)=="0+162 50+69 1000-69 1000-162","stop at deadline midway through chord");
                f=new Fake{StopAt=88};try{Engine(f).Play(m);}catch(OperationCanceledException){}
                Check(String.Join(" ",f.events)=="0+162 50+69 88-69 88-162","release all on abort");
                var rec=new Recorder();rec.Input(400,119,true);rec.Input(510,69,true);rec.Input(550,69,true);rec.Input(610,69,false);rec.Input(790,1,true);rec.Finish(890);
                Check(rec.Steps.Count==4&&String.Join(",",rec.Steps.Select(k=>k.DelayMs))=="0,100,180,100"&&rec.Steps.Last().Action=="Up","record, trim, ignore auto-repeat, ignore F8 and close held mouse");
                m.Steps=rec.Steps;m.Mode="Count";m.Rounds=4;m.PeriodMs=500;
                f=new Fake();Engine(f).Play(m);Check(f.events.Count==16 && f.Now==1880,"counted loops including mouse");
                m.Mode="Once";f=new Fake();Engine(f).Play(m);Check(f.events.Count==4&&f.Now==380,"one-shot");
                m.Mode="Timed";m.PeriodMs=0;m.DurationSec=1;m.Steps=new List<Step>{new Step(0,"Tap","E")};
                f=new Fake();Engine(f).Play(m);Check(f.Now==1000&&f.events.Last()=="1000-69" && f.events.Count==38,"continuous tap interrupted cleanly");
                m.Steps=new List<Step>{new Step(1000,"Tap","E")};
                f=new Fake();Engine(f).Play(m);Check(f.events.Count==0,"no key sent at exact cutoff");
                m.Steps=new List<Step>{new Step(12,"Down","E")};Expect(m,"unbalanced hold");
                m.Steps=new List<Step>{new Step(0,"Up","E")};Expect(m,"orphan release");
                m.Steps=new List<Step>{new Step(0,"Tap","F10")};Expect(m,"stop key reserved");
                m.Steps=new List<Step>{new Step(0,"Command","E")};Expect(m,"unknown action");
                m.Steps=new List<Step>{new Step(0,"Tap","E"),new Step(150,"Tap","Enter"),new Step(300,"Wait","E")};
                m.Mode="Timed";m.DurationSec=14400;m.PeriodMs=60000;m.JitterMs=20;m.Name="练习 · 每分钟一次";m.Target="KeyTempo";
                string home=Path.Combine("out","test-data");Directory.CreateDirectory(home);
                string path=Path.Combine(home,"sample.json");Scripts.Write(path,m);Scripts.Write(path,m);
                var m2=Scripts.Load(path);
                Check(Scripts.Encode(m)==Scripts.Encode(m2),"UTF-8 save, replace and round trip");
                m2.Steps.Clear();Check(Scripts.Load(path).Steps.Count==3,"independent saved snapshot");
                string blank=Path.GetFullPath(Path.Combine("out","fresh-"+Guid.NewGuid().ToString("N")));
                string sample=Path.Combine(blank,"Demo.json");
                Entry.PrepareFolder(blank);
                var demo=Scripts.Load(sample);
                Check(KeyTempo.Main.TargetName("KeyTempo (1)",true)==demo.Target && KeyTempo.Main.TargetName("KeyTempo (1)",false)=="KeyTempo (1)","demo in renamed executable uses the practice window identity");
                Check(demo.Mode=="Count" && demo.Rounds==3 && demo.Target=="KeyTempo" && demo.Steps.Count==3,"standalone exe supplies three-round demo");
                demo.Name="Edited demo";Scripts.Write(sample,demo);Entry.PrepareFolder(blank);
                Check(Scripts.Load(sample).Name=="Edited demo","startup respects existing scripts");
                File.Delete(sample);Directory.Delete(blank);
                Ui.PreferencePath=Path.GetFullPath(Path.Combine("out","test-language.txt"));
                Ui.English=false;
                var app=new Application();
                var w=KeyTempo.Main.View("Main.xaml");
                var main=new KeyTempo.Main(w,Path.GetFullPath(home),Path.GetFullPath(path));
                var toggle=(Button)w.FindName("SwitchLanguage");
                var grid=(DataGrid)w.FindName("Steps");
                Check(grid.Items.Count==3&&((TextBox)w.FindName("Duration")).Text=="04:00:00","load JSON in actual UI");
                foreach(string id in new[]{"LeftClick","RightClick"})((Button)w.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(grid.Items.Count==5&&((Row)grid.Items[1]).Button=="鼠标左键"&&((Row)grid.Items[2]).Button=="鼠标右键"&&((Row)grid.Items[2]).Act=="单击","both mouse shortcuts in the editor");
                var edit=KeyTempo.Main.View("Edit.xaml");Snapshot(edit,"Editor.png");
                Check(edit.FindName("Delay")!=null,"step editor loads");
                Action language=()=>toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                language();
                Check(Ui.English&&((Row)grid.Items[2]).Button=="Right mouse"&&((Row)grid.Items[2]).Act=="Click"&&grid.Columns[1].Header.ToString()=="Delay before (ms)","switch in place with edits");
                Check(((TextBox)w.FindName("ScriptName")).Text==m.Name && w.Title.StartsWith("*"),"user titles and unsaved changes survive language switch");
                Check(Ui.KeyName("左 Shift")=="Left Shift"&&Ui.KeyName("鼠标侧键 2")=="Mouse X2","modifier and mouse localization");
                Ui.English=false;Ui.Load();Check(Ui.English,"language persists across loads");
                Check(Scripts.Encode(Scripts.Load(path))==Scripts.Encode(m),"English UI reads existing scripts unchanged");
                try{new Macro().Check(true);throw new Exception("Empty accepted");}catch(InvalidDataException err){Check(err.Message.StartsWith("Record"),"English validation");}
                var engEditor=KeyTempo.Main.View("Edit.xaml");Snapshot(engEditor,"Editor-en.png");
                Check(((Button)engEditor.FindName("OK")).Content.ToString()=="OK","English editor resources");
                language();
                Check(!Ui.English&&((Row)grid.Items[1]).Button=="鼠标左键"&&grid.Columns[1].Header.ToString()=="执行前等待（毫秒）","switch back to Chinese");
                Snapshot(w,"Preview.png");
                var preview=KeyTempo.Main.View("Main.xaml");
                var ui=new KeyTempo.Main(preview,Path.GetFullPath(home),null);
                ((Button)preview.FindName("SwitchLanguage")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(preview.Title.StartsWith("New script") && !preview.Title.Contains("*"),"default title switches with no dirty flag");
                foreach(string id in new[]{"LeftClick","RightClick"})((Button)preview.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Snapshot(preview,"Preview-en.png");
                Check(((Button)preview.FindName("Save")).Content.ToString()=="Save" && ((TextBlock)preview.FindName("State")).Text=="Right click added","English controls and status");
                GC.KeepAlive(ui);
                string demoDir=Path.GetFullPath(Path.Combine("out","README-demo-"+Guid.NewGuid().ToString("N")));
                Entry.PrepareFolder(demoDir);
                string demoPath=Path.Combine(demoDir,"Demo.json");
                foreach(bool english in new[]{true,false}){
                    Ui.English=english;
                    var demoWindow=KeyTempo.Main.View("Main.xaml");
                    var demoScreen=new KeyTempo.Main(demoWindow,demoDir,demoPath);
                    var dg=(DataGrid)demoWindow.FindName("Steps");
                    Check(((Row)dg.Items[1]).Button==(english?"Left mouse":"鼠标左键")&&((TextBox)demoWindow.FindName("Rounds")).Text=="3","demo view "+(english?"en":"zh"));
                    Snapshot(demoWindow,english?"Demo-en.png":"Demo-zh.png");
                    GC.KeepAlive(demoScreen);
                }
                File.Delete(demoPath);Directory.Delete(demoDir);
                Console.WriteLine("{0} tests passed.",passed);
                GC.KeepAlive(main);GC.KeepAlive(app);
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e.ToString());return 1;}
        }
    }
}
