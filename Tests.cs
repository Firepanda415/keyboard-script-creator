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
        static Button LibraryButton(DependencyObject root,string name="RemoveFromLibrary")
        {
            var button=root as Button;
            if(button!=null && button.Name==name)return button;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var found=LibraryButton(VisualTreeHelper.GetChild(root,i),name);
                if(found!=null)return found;
            }
            return null;
        }
        static void RemoveRow(Window w,ListBox list,int i)
        {
            var content=(FrameworkElement)w.Content;
            content.Measure(new Size(w.Width,w.Height));
            content.Arrange(new Rect(0,0,w.Width,w.Height));
            content.UpdateLayout();
            var row=list.ItemContainerGenerator.ContainerFromIndex(i);
            var button=row==null?null:LibraryButton(row);
            Check(button!=null && button.DataContext==list.Items[i],"remove button targets its own row");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void TestLibrary()
        {
            string dir=Path.GetFullPath(Path.Combine("out","library-"+Guid.NewGuid().ToString("N")));
            string home=Path.Combine(dir,"Scripts"),index=Path.Combine(dir,"library.dat");
            string first=Path.Combine(dir,"测试.json"),second=Path.Combine(dir,"second.json");
            string local=Path.Combine(home,"script.json");
            Directory.CreateDirectory(home);
            var doc=new Macro{Name="同名脚本",Mode="Count",Rounds=7};
            doc.Steps.Add(new Step(0,"Tap","E"));
            Scripts.Write(local,doc);Scripts.Write(first,doc);Scripts.Write(second,doc);
            string initial=File.ReadAllText(first);
            Func<string,Window> open=path=>{
                var win=KeyTempo.Main.View("Main.xaml");
                new KeyTempo.Main(win,home,path,index);
                return win;
            };
            var w=open(first);
            var list=(ListBox)w.FindName("Library");
            Check(list.Items.Count==2 && list.SelectedIndex==0 && ((LibraryRow)list.Items[0]).File==first,"opened file outside Scripts appears above discovered files");
            Check(Directory.GetFiles(home).Length==1 && !File.ReadAllText(index).Contains("DelayMs"),"library stores references without copying steps");
            w=open(second);list=(ListBox)w.FindName("Library");
            Check(list.Items.Count==3 && ((LibraryRow)list.Items[1]).File==first,"same-named files survive restart by full path");
            list.SelectedIndex=1;
            Check(list.SelectedIndex==0 && ((LibraryRow)list.Items[0]).File==first && list.Items.Count==3,"reopening moves to top without duplication");
            var name=(TextBox)w.FindName("ScriptName");
            name.Text="编辑中";
            RemoveRow(w,list,1);
            Check(list.Items.Count==2 && name.Text=="编辑中" && w.Title.StartsWith("*") && list.SelectedIndex==0,"removing another row leaves the active edit alone");
            RemoveRow(w,list,0);
            Check(list.SelectedIndex==-1 && list.Items.Count==1 && name.Text=="编辑中" && File.ReadAllText(first)==initial && File.ReadAllText(second)==initial,"removing current row keeps the open document and original files");
            RemoveRow(w,list,0);
            w=open(null);list=(ListBox)w.FindName("Library");
            Check(list.Items.Count==0 && File.ReadAllText(local)==initial,"removed discovered scripts stay hidden across restart without deletion");
            w=open(local);list=(ListBox)w.FindName("Library");
            Check(list.Items.Count==1 && list.SelectedIndex==0,"explicitly reopening restores a removed file");
            w=open(first);list=(ListBox)w.FindName("Library");
            ((TextBox)w.FindName("ScriptName")).Text="已更新";
            ((Button)w.FindName("Save")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(((LibraryRow)list.Items[0]).Name=="已更新" && Scripts.Load(first).Name=="已更新","save updates both external file and its library row");
            var store=new ScriptLibrary(home,index);
            store.Remember(first.ToUpperInvariant(),doc,true);
            Check(store.Rows().Count==2,"case-insensitive path identity");
            Snapshot(w,"Library.png");
            foreach(string f in new[]{first,second,local,index})File.Delete(f);
            Directory.Delete(home);Directory.Delete(dir);
        }
        static void Layout(Window w)
        {
            var surface=(FrameworkElement)w.Content;
            surface.Measure(new Size(w.Width,w.Height));
            surface.Arrange(new Rect(0,0,w.Width,w.Height));surface.UpdateLayout();
            w.Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            surface.UpdateLayout();
        }
        static Point RowPoint(Window w,ListBox list,int index,double height)
        {
            Layout(w);
            var item=(ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(index);
            if(item==null)throw new Exception("Missing rendered row "+index);
            return item.TranslatePoint(new Point(22,item.ActualHeight*height),(UIElement)w.Content);
        }
        static void TestQueue()
        {
            var f=new Fake();
            var timed=new Macro{Name="Hold",Mode="Timed",DurationSec=1,JitterMs=0,Steps=new List<Step>{new Step(0,"Down","E"),new Step(2000,"Up","E")}};
            var repeated=new Macro{Name="Repeat",Mode="Count",Rounds=2,PeriodMs=200,JitterMs=0,Steps=new List<Step>{new Step(0,"Tap","鼠标右键")}};
            var once=new Macro{Name="Once",Mode="Once",JitterMs=0,Steps=new List<Step>{new Step(20,"Tap","Space")}};
            var sequence=new[]{timed,repeated,once,once};
            var started=new List<int>();
            TaskSequence.Run(f,sequence,started.Add,(r,s)=>{},50);
            Check(String.Join(" ",started)=="0 1 2 3" && String.Join(" ",f.events)=="0+69 1000-69 1000+2 1055-2 1200+2 1255-2 1275+32 1330-32 1350+32 1405-32","timed, counted and repeated tasks run sequentially and release each key");
            started.Clear();f=new Fake{StopAt=1030};
            try{TaskSequence.Run(f,sequence,started.Add,(r,s)=>{},80);}catch(OperationCanceledException){}
            Check(started.Count==2 && f.events.Last()=="1030-2","stop in second task releases mouse and prevents later tasks");
            started.Clear();f=new Fake();
            try{TaskSequence.Run(f,new[]{once,repeated},i=>{started.Add(i);if(i==0)f.StopAt=75;},(r,s)=>{},1);}catch(OperationCanceledException){}
            Check(started.SequenceEqual(new[]{0}) && f.events.Last()=="75-32","stop on transition never starts the next task");
            once.Target="OtherApp";
            bool mismatch=false;
            try{TaskSequence.CheckTargets(sequence,"Practice");}catch(InvalidOperationException){mismatch=true;}
            Check(mismatch,"a later target mismatch blocks the whole queue");
            once.Target="";TaskSequence.CheckTargets(sequence,"Practice");
            Fail(()=>TaskSequence.Load(new List<LibraryRow>()),"empty queue cannot play");

            string root=Path.GetFullPath(Path.Combine("out","queue-"+Guid.NewGuid().ToString("N")));
            string home=Path.Combine(root,"Scripts"),index=Path.Combine(root,"library.dat");
            Directory.CreateDirectory(home);
            string a=Path.Combine(home,"A.json"),b=Path.Combine(root,"B.json"),c=Path.Combine(home,"C.json"),d=Path.Combine(root,"D.json");
            timed.Name="按住 E 一秒";repeated.Name="右键两次";once.Name="按空格";
            Scripts.Write(a,timed);Scripts.Write(b,repeated);Scripts.Write(c,once);Scripts.Write(d,once);
            var w=KeyTempo.Main.View("Main.xaml");
            var ui=new KeyTempo.Main(w,home,b,index);
            var list=(ListBox)w.FindName("Library");var tasks=(ListBox)w.FindName("TaskList");
            Func<int,LibraryRow> row=i=>(LibraryRow)list.Items[i];
            Func<int,LibraryRow> task=i=>(LibraryRow)tasks.Items[i];
            Func<string,int> find=path=>list.Items.Cast<LibraryRow>().ToList().FindIndex(x=>x.File==path);
            Action<ListBox,int,string> press=(box,i,key)=>{
                Layout(w);
                var btn=LibraryButton(box.ItemContainerGenerator.ContainerFromIndex(i),key);
                if(btn==null)throw new Exception("Missing "+key);
                btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            Action<ListBox,int,Point> drag=(box,i,p)=>{
                ui.BeginDrag(box,i,RowPoint(w,box,i,.5));ui.TrackDrag(p);ui.FinishDrag(p);Layout(w);
            };
            press(list,find(a),"PinScript");
            Check(row(0).Pinned && row(0).File==a && ((LibraryRow)list.SelectedItem).File==b,"pin a discovered row without switching documents");
            press(list,0,"PinScript");Check(!row(0).Pinned,"click the star again to unpin");
            press(list,0,"PinScript");
            drag(list,2,RowPoint(w,list,1,.15));
            Check(row(0).File==a && row(1).File==c && row(2).File==b,"drag upward to reorder scripts");
            var store=new ScriptLibrary(home,index);store.Remember(b,repeated,true);
            var order=store.Rows();
            Check(order[0].Pinned && order[1].File==c && order[2].File==b,"pinning and manual order survive restart and reopen");
            store.Remember(d,once,true);Check(store.Rows()[1].File==d,"new script goes under pins");
            drag(list,2,RowPoint(w,list,0,.78));
            Check(row(1).File==b && row(1).Pinned,"dropping into pinned group pins the script");
            drag(list,1,RowPoint(w,list,2,.80));
            Check(!row(2).Pinned && row(2).File==b,"drag down across the pin boundary to unpin");
            var queueTab=(Button)w.FindName("QueueTab");
            drag(list,0,queueTab.TranslatePoint(new Point(20,14),(UIElement)w.Content));
            Check(tasks.Items.Count==1 && task(0).File==a && ((FrameworkElement)w.FindName("QueueView")).Visibility==Visibility.Visible,"drop directly on Queue tab");
            drag(list,find(b),RowPoint(w,tasks,0,.85));
            drag(list,find(c),RowPoint(w,tasks,1,.15));
            Check(tasks.Items.Count==3 && task(1).File==c && task(2).File==b,"insert script between existing tasks");
            drag(tasks,2,RowPoint(w,tasks,1,.15));
            Check(task(1).File==b && task(2).File==c,"drag to reorder queued scripts");
            drag(list,find(c),RowPoint(w,tasks,2,.85));
            Check(tasks.Items.Count==4 && task(3).File==c && task(2)!=task(3),"the same script can run twice");
            press(tasks,3,"TaskUp");press(tasks,2,"TaskRemove");press(tasks,0,"TaskDown");
            Check(task(0).File==b && task(1).File==a && task(2).File==c && tasks.Items.Count==3,"queue row controls edit the intended task");
            press(tasks,1,"TaskUp");
            var restarted=new ScriptLibrary(home,index);
            Check(restarted.Queue.Select(q=>q.File).SequenceEqual(new[]{a,b,c}),"queue order is persistent");
            var loaded=TaskSequence.Load(restarted.Queue);
            Check(loaded[0].DurationSec==1 && loaded[1].Rounds==2 && loaded[2].Mode=="Once","reload each task's saved settings");
            var editor=(TextBox)w.FindName("ScriptName");
            ((Button)w.FindName("LibraryTab")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.Text="未保存的修改";
            queueTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((Button)w.FindName("LibraryTab")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(editor.Text=="未保存的修改" && w.Title.StartsWith("*"),"switching tabs preserves unsaved editor changes");
            queueTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snapshot(w,"Queue-zh.png");
            timed.Name="Hold E for 1 s";repeated.Name="Right-click twice";once.Name="Tap Space";
            foreach(var entry in new[]{new {Path=a,Doc=timed},new {Path=b,Doc=repeated},new {Path=c,Doc=once}}){
                Scripts.Write(entry.Path,entry.Doc);
                restarted.Remember(entry.Path,entry.Doc,false);
            }
            restarted.Save();
            var fresh=KeyTempo.Main.View("Main.xaml");
            var another=new KeyTempo.Main(fresh,home,null,index);
            ((Button)fresh.FindName("SwitchLanguage")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((Button)fresh.FindName("QueueTab")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(((ListBox)fresh.FindName("TaskList")).Items.Count==3 && ((Button)fresh.FindName("Play")).Content.ToString().Contains("Run queue"),"English queue restores without auto-playing");
            Check(((LibraryRow)((ListBox)fresh.FindName("TaskList")).Items[0]).Name==timed.Name,"queue displays updated names from saved scripts");
            Snapshot(fresh,"Queue-en.png");Ui.English=false;
            var cleared=KeyTempo.Main.View("Main.xaml");
            var checkUi=new KeyTempo.Main(cleared,home,null,index);
            ((Button)cleared.FindName("QueueTab")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var checkList=(ListBox)cleared.FindName("Library");
            RemoveRow(cleared,checkList,0);
            Check(((ListBox)cleared.FindName("TaskList")).Items.Count==3 && Scripts.Load(a).Name==timed.Name,"library removal never removes queued tasks or files");
            ((Button)cleared.FindName("QueueClear")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(new ScriptLibrary(home,index).Queue.Count==0 && !((Button)cleared.FindName("Play")).IsEnabled && ((StackPanel)cleared.FindName("EmptyQueue")).Visibility==Visibility.Visible,"clearing persists and disables empty queue playback");
            ((Button)cleared.FindName("LibraryTab")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(((Button)cleared.FindName("Play")).IsEnabled && ((TextBlock)cleared.FindName("RecordHint")).Text.Contains("F8"),"script mode restores single-script controls");
            GC.KeepAlive(checkUi);
            File.Delete(c);Fail(()=>TaskSequence.Load(restarted.Queue),"missing task stops preflight");
            Scripts.Write(c,new Macro());Fail(()=>TaskSequence.Load(restarted.Queue),"invalid later script stops preflight");
            foreach(string path in new[]{a,b,c,d,index})File.Delete(path);
            Directory.Delete(home);Directory.Delete(root);
            GC.KeepAlive(another);
        }
        static void TestQueueFiles()
        {
            string root=Path.GetFullPath(Path.Combine("out","queue-files-"+Guid.NewGuid().ToString("N")));
            string source=Path.Combine(root,"源文件"),portable=Path.Combine(root,"portable"),home=Path.Combine(root,"Scripts");
            Directory.CreateDirectory(source);Directory.CreateDirectory(portable);
            string a=Path.Combine(source,"first.json"),b=Path.Combine(source,"second.json");
            var first=new Macro{Name="按住 E",Target="KeyTempo",Mode="Timed",DurationSec=1,JitterMs=0,
                Steps=new List<Step>{new Step(0,"Down","E"),new Step(1800,"Up","E")}};
            var second=new Macro{Name="轻按空格",Target="KeyTempo",Mode="Once",JitterMs=0,Steps=new List<Step>{new Step(10,"Tap","Space")}};
            Scripts.Write(a,first);Scripts.Write(b,second);
            var rows=new[]{new LibraryRow(a,first),new LibraryRow(b,second),new LibraryRow(a,first)};
            string packed=Path.Combine(source,"整套.ktqueue"),linked=Path.Combine(source,"链接.ktqueue"),index=Path.Combine(root,"data.dat");
            QueueFile.Write(packed,rows,true);QueueFile.Write(linked,rows,false);
            string body=File.ReadAllText(packed),paths=File.ReadAllText(linked);
            Check(!body.Contains("first.json") && !body.Contains("second.json") && !body.Contains("Paths") && body.Contains("DelayMs"),"packed document contains steps without original file paths");
            Check(paths.Contains("first.json") && !paths.Contains("DelayMs") && !paths.Contains("KeyTempo.exe") && !paths.Contains("queue-files-"),"linked document contains relative script paths only");
            var references=QueueFile.Read(linked);
            Check(references.Count==3 && references[0].File==a && references[2].Embedded==null,"linked references resolve relative to the queue");
            second.Steps[0].Key="A";Scripts.Write(b,second);
            Check(TaskSequence.Load(references)[1].Steps[0].Key=="A","linked playback picks up later file changes");
            string moved=Path.Combine(portable,"换电脑.ktqueue");
            File.Move(packed,moved);
            File.Delete(a);File.Delete(b);
            var imported=QueueFile.Read(moved);
            var jobs=TaskSequence.Load(imported);
            Check(imported.Count==3 && jobs[0]==jobs[2] && jobs[1].Steps[0].Key=="Space" && jobs[0].Target=="KeyTempo","portable queue keeps repeated task order and script snapshots after moving and deleting originals");
            var fake=new Fake();
            TaskSequence.CheckTargets(jobs,"KeyTempo");
            TaskSequence.Run(fake,jobs,i=>{},(r,s)=>{},9);
            Check(String.Join(" ",fake.events)=="0+69 1000-69 1010+32 1065-32 1065+69 2065-69","packed queue plays without access to original scripts");
            Fail(()=>QueueFile.Read(linked),"missing link fails before changing loaded tasks");
            Fail(()=>QueueFile.Write(moved,references,true),"failed export cannot overwrite a valid file");
            Check(File.ReadAllText(moved)==body,"valid queue unchanged on write failure");
            string corrupt=Path.Combine(root,"bad.ktqueue");
            File.WriteAllText(corrupt,body.Replace("\"Version\":1,\"Mode\"","\"Version\":9,\"Mode\""));
            Fail(()=>QueueFile.Read(corrupt),"unsupported version rejected");
            File.WriteAllText(corrupt,body.Replace("\"Order\":[0,1,0]","\"Order\":[0,5,0]"));
            Fail(()=>QueueFile.Read(corrupt),"invalid order rejected");
            File.WriteAllText(corrupt,paths.Replace("first.json","first.exe"));
            Fail(()=>QueueFile.Read(corrupt),"linked queues only load JSON scripts");
            var w=KeyTempo.Main.View("Main.xaml");
            var screen=new KeyTempo.Main(w,home,moved,index);
            var editing=KeyTempo.Main.View("Main.xaml");
            var editor=new KeyTempo.Main(editing,home,null);
            var title=(TextBox)editing.FindName("ScriptName");
            title.Text="未保存的修改";
            ((Button)editing.FindName("LeftClick")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.OpenQueue(moved);
            ((Button)editing.FindName("LibraryTab")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(title.Text=="未保存的修改" && editing.Title.StartsWith("*") && ((DataGrid)editing.FindName("Steps")).Items.Count==1,"opening a queue preserves unsaved editor steps and title");
            var list=(ListBox)w.FindName("TaskList");
            var format=(ComboBox)w.FindName("QueueFormat");
            Check(list.Items.Count==3 && ((Button)w.FindName("QueueSave")).IsEnabled && format.SelectedIndex==0,"opening a queue selects its tab and uses packed export by default");
            Check(Directory.GetFiles(home).Length==0 && ((ListBox)w.FindName("Library")).Items.Count==0,"loading a packed queue never extracts scripts automatically");
            Fail(()=>screen.OpenQueue(corrupt),"failed import is rejected");
            Check(list.Items.Count==3 && !((Button)w.FindName("Stop")).IsEnabled,"opening does not start playback, invalid files leave current queue intact");
            var restored=new ScriptLibrary(home,index);
            Check(restored.Queue.Count==3 && TaskSequence.Load(restored.Queue)[1].Steps[0].Key=="Space" && restored.Queue[0].Embedded==restored.Queue[2].Embedded,"embedded tasks survive automatic queue restore");
            format.SelectedIndex=1;
            ((Button)w.FindName("SwitchLanguage")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(format.SelectedIndex==1 && ((Button)w.FindName("QueueOpen")).Content.ToString()=="Open queue…" && ((ComboBoxItem)format.SelectedItem).Content.ToString()=="Save paths only","English queue file controls preserve export choice");
            Ui.English=false;
            string copy=Path.Combine(portable,"again.ktqueue"),exports=QueueFile.NewFolder(copy);
            Fail(()=>QueueFile.Write(copy,imported,false),"converting snapshots to paths requires explicit extraction");
            QueueFile.Write(copy,imported,false,exports);
            var extracted=QueueFile.Read(copy);
            Check(Directory.GetFiles(exports).Length==2 && extracted[0].File==extracted[2].File && extracted[0].Embedded==null,"export creates one linked script per embedded source");
            Check(QueueFile.NewFolder(copy)!=exports,"conversion never picks an existing scripts folder");
            var mixed=new[]{imported[0],extracted[1]};
            QueueFile.Write(copy,mixed,true);
            Check(QueueFile.Read(copy).All(x=>x.Embedded!=null),"mixed queue saves as a single portable file");
            foreach(var path in extracted.Select(x=>x.File).Distinct())File.Delete(path);
            foreach(var path in new[]{linked,moved,copy,corrupt,index})File.Delete(path);
            foreach(var dir in new[]{exports,source,portable,home,root})Directory.Delete(dir);
        }
        [STAThread]
        public static int Main()
        {
            try{
                using(var stream=typeof(Tests).Assembly.GetManifestResourceStream("LICENSE"))
                using(var reader=new StreamReader(stream,Encoding.UTF8))
                    Check(reader.ReadToEnd()==File.ReadAllText("LICENSE",Encoding.UTF8),"embedded license matches the source distribution");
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
                TestLibrary();TestQueue();TestQueueFiles();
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
