using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KeyTempo
{
    public sealed class Row
    {
        public int No {get;set;}
        public int Delay {get;set;}
        public string Button {get;set;}
        public string Act {get;set;}
        public string At {get;set;}
    }
    public partial class Main
    {
        readonly Window win;
        readonly DataGrid grid;
        readonly ListBox library;
        readonly ScriptLibrary scripts;
        readonly string home;
        string file,target="",saved;
        bool loading,modal;
        List<Step> steps=new List<Step>();
        List<Step> prev;
        string prevTarget;
        static readonly string[] actions={"Tap","Down","Up","Wait"};
        static readonly string[] zhActions={"轻按","按下","松开","等待"};
        static readonly string[] enActions={"Tap","Press","Release","Wait"};
        static string[] actionNames { get{return Ui.English?enActions:zhActions;} }
        public static Window View(string name)
        {
            using(var x=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
                var w=(Window)XamlReader.Load(x);
                Ui.Apply(w);
                return w;
            }
        }
        T Get<T>(string id) where T:FrameworkElement {return (T)win.FindName(id);}
        Button B(string id){return Get<Button>(id);}
        TextBox TBox(string id){return Get<TextBox>(id);}
        TextBlock Label(string id){return Get<TextBlock>(id);}
        CheckBox Box(string id){return Get<CheckBox>(id);}
        ComboBox Mode {get{return Get<ComboBox>("Mode");}}
        void Click(string name,Action a){B(name).Click+=(s,e)=>Safe(a);}
        void Safe(Action a)
        {
            if(busy && a!=Stop)return;
            try{a();}catch(Exception ex){Info(ex.Message);}
        }
        void Info(string text)
        {
            modal=true;
            try{MessageBox.Show(win,text,"KeyTempo",MessageBoxButton.OK,MessageBoxImage.Information);}
            finally{modal=false;}
        }
        public Main(Window w,string folder,string arg,string indexFile=null)
        {
            win=w;home=folder;grid=Get<DataGrid>("Steps");library=Get<ListBox>("Library");
            Directory.CreateDirectory(home);
            scripts=new ScriptLibrary(home,indexFile);
            InitSessions();
            SetHeaders();
            InitQueue();
            Click("SwitchLanguage",SwitchLanguage);
            Click("New",()=>{if(Confirm())SetDoc(new Macro(),null);});
            Click("Open",Browse);
            Click("Save",()=>Save(false));Click("SaveAs",()=>Save(true));
            Click("Folder",()=>Process.Start(new ProcessStartInfo(home){UseShellExecute=true}));
            Click("Practice",Practice);
            Click("Minute",()=>{Mode.SelectedIndex=0;TBox("Duration").Text="04:00:00";TBox("Period").Text="60";Status(Ui.T("每分钟一次","Every minute"),Ui.T("从第一轮开始计时，4 小时最多 240 轮。随机偏移和按键保持原设置。","Up to 240 rounds in 4 hours. Your steps and random offset stay the same."));});
            Click("Unpin",()=>{BindTarget("");Dirty();});
            Click("LeftClick",()=>InsertClick(1));Click("RightClick",()=>InsertClick(2));
            Click("Add",()=>Editor(-1,false));Click("AddWait",()=>Editor(-1,true));
            Click("Edit",()=>Editor(grid.SelectedIndex,false));
            Click("Duplicate",()=>Modify("duplicate"));Click("Delete",()=>Modify("delete"));
            Click("Up",()=>Modify("up"));Click("Down",()=>Modify("down"));
            Click("Clear",()=>{Remember();steps.Clear();Draw(-1);});
            Click("Undo",()=>{if(prev!=null){steps=prev;prev=null;BindTarget(prevTarget);Draw(0);Status(Ui.T("已撤销","Undone"),Ui.T("已恢复上一步编辑前的动作和目标程序。","Restored the previous steps and target."));}});
            grid.SelectionChanged+=(s,e)=>RowState();
            grid.MouseDoubleClick+=(s,e)=>{if(grid.SelectedIndex>=0 && ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is DataGridRow)Safe(()=>Editor(grid.SelectedIndex,false));};
            library.AddHandler(Button.ClickEvent,new RoutedEventHandler(LibraryAction));
            library.SelectionChanged+=(s,e)=>{
                if(loading||busy||queueMode)return;
                var row=library.SelectedItem as LibraryRow;
                if(row!=null && !String.Equals(row.File,file,StringComparison.OrdinalIgnoreCase))Safe(()=>{try{LoadFile(row.File);}finally{SelectCurrent();}});
            };
            foreach(string k in new[]{"ScriptName","Rounds","Duration","Period","Jitter"})TBox(k).TextChanged+=(s,e)=>Dirty();
            Mode.SelectionChanged+=(s,e)=>{ModeUI();Dirty();};
            foreach(string k in new[]{"Vary","Mouse"})Box(k).Click+=(s,e)=>{ModeUI();Dirty();};
            win.AllowDrop=true;
            win.DragOver+=(s,e)=>{e.Effects=!busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            win.Drop+=(s,e)=>{
                string[] list=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(!busy&&list!=null&&list.Length==1)Safe(()=>LoadFile(list[0]));
            };
            win.PreviewKeyDown+=(s,e)=>{
                if(busy)return;
                if(drag!=null){if(e.Key==Key.Escape)CancelDrag();e.Handled=true;return;}
                if(Keyboard.Modifiers==ModifierKeys.Control){
                    if(e.Key==Key.S){e.Handled=true;if(queueMode){if(scripts.Queue.Count>0)Safe(SaveQueue);}else Safe(()=>Save(false));}
                    if(e.Key==Key.O){e.Handled=true;if(queueMode)Safe(BrowseQueue);else Safe(Browse);}
                    if(e.Key==Key.N){e.Handled=true;Safe(()=>{if(Confirm())SetDoc(new Macro(),null);});}
                }else if(grid.IsKeyboardFocusWithin && grid.SelectedIndex>=0){
                    if(e.Key==Key.Delete){e.Handled=true;Safe(()=>Modify("delete"));}
                    if(e.Key==Key.Enter){e.Handled=true;Safe(()=>Editor(grid.SelectedIndex,false));}
                }
            };
            win.Closing+=(s,e)=>{
                if(busy){Stop();e.Cancel=true;return;}
                try{if(!Confirm()){e.Cancel=true;return;}}catch(Exception ex){e.Cancel=true;Info(ex.Message);return;}
                FinishApp();
            };
            SetDoc(new Macro(),null);
            if(!String.IsNullOrEmpty(arg))Safe(()=>LoadFile(arg));
        }
        void SetHeaders()
        {
            string[] names=Ui.English?new[]{"No.","Delay before (ms)","Key / button","Action","Elapsed"}:
                new[]{"序号","执行前等待（毫秒）","按键","动作","累计时间"};
            for(int i=0;i<names.Length;i++)grid.Columns[i].Header=names[i];
        }
        void Ready()
        {
            if(queueMode){
                Status(Ui.T("队列就绪","Queue ready"),Ui.T("F9 依次运行已保存的脚本。所有任务都在同一个目标窗口中执行。","F9 runs the saved scripts in order in the same target window."));
                return;
            }
            Status(Ui.T("就绪","Ready"),Ui.T("在目标窗口按 F8 录制，按 F9 回放。点击上方按钮后有 3 秒切换窗口。","In the target window, press F8 to record or F9 to play. The buttons give you 3 seconds to switch windows."));
        }
        void SwitchLanguage()
        {
            bool rename=file==null && TBox("ScriptName").Text==Ui.DefaultName;
            int index=grid.SelectedIndex;
            Ui.English=!Ui.English;
            if(rename){
                var original=new Macro();
                saved=Scripts.Encode(original);
                TBox("ScriptName").Text=Ui.DefaultName;
            }
            Ui.Apply(win);SetHeaders();ModeUI();BindTarget(target);
            Draw(index);ReloadLibrary();UpdateQueueView();Ready();LocalizeSession();
            try{Ui.Save();}
            catch(IOException){PreferenceWarning();}
            catch(UnauthorizedAccessException){PreferenceWarning();}
        }
        void PreferenceWarning()
        {
            Status(Ui.T("已切换语言","Language changed"),Ui.T("无法保存语言设置，下次启动时将重新读取。","Could not save your language preference for the next launch."));
        }
        void BindTarget(string process)
        {
            target=process;Label("Target").Text=String.IsNullOrEmpty(target)?Ui.T("开始时的前台窗口","Active window at start"):target;
            Label("Target").ToolTip=Label("Target").Text;
            B("Unpin").Visibility=target.Length==0?Visibility.Collapsed:Visibility.Visible;
        }
        public static string Time(long seconds)
        {
            return String.Format("{0:00}:{1:00}:{2:00}",seconds/3600,seconds/60%60,seconds%60);
        }
        int Number(string id,int min,int max,string name)
        {
            int n;if(!Int32.TryParse(TBox(id).Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out n)||n<min||n>max)throw new InvalidDataException(Ui.F("{0}请填写 {1} 到 {2} 的整数。","Enter a whole number from {1} to {2} for {0}.",name,min,max));
            return n;
        }
        public static int ParseDuration(string value)
        {
            string[] parts=value.Trim().Replace('：',':').Split(':');
            int h,m,s;
            if(parts.Length!=3||!int.TryParse(parts[0],out h)||!int.TryParse(parts[1],out m)||!int.TryParse(parts[2],out s)
                ||h<0||h>999||m<0||m>59||s<0||s>59||h+m+s==0)throw new InvalidDataException(Ui.T("总时长请用 时:分:秒 格式，例如 00:05:00。","Enter a duration in hh:mm:ss, such as 00:05:00."));
            return h*3600+m*60+s;
        }
        public static int ParsePeriod(string text)
        {
            decimal x;
            if(!Decimal.TryParse(text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out x)||x<0||x>86400||x*1000!=Decimal.Truncate(x*1000))
                throw new InvalidDataException(Ui.T("每轮起点间隔可填 0 至 86400 秒，最多三位小数。填 0 表示连续执行。","Enter 0 to 86400 seconds with up to three decimal places. Use 0 for continuous playback."));
            return (int)(x*1000);
        }
        Macro Build()
        {
            Macro d=new Macro();d.Name=TBox("ScriptName").Text.Trim();d.Target=target;
            d.Mode=Mode.SelectedIndex==1?"Count":Mode.SelectedIndex==2?"Once":"Timed";
            try{d.DurationSec=ParseDuration(TBox("Duration").Text);}catch(InvalidDataException){if(d.Mode=="Timed")throw;}
            try{d.Rounds=Number("Rounds",1,1000000,Ui.T("次数","rounds"));}catch(InvalidDataException){if(d.Mode=="Count")throw;}
            try{d.PeriodMs=ParsePeriod(TBox("Period").Text);}catch(InvalidDataException){if(d.Mode!="Once")throw;}
            d.JitterMs=Box("Vary").IsChecked==true?Number("Jitter",1,60000,Ui.T("随机偏移","random offset")):0;
            d.Mouse=Box("Mouse").IsChecked==true;
            d.Steps=steps;
            d.Check(false);
            return d;
        }
        void ModeUI()
        {
            int j=Mode.SelectedIndex;
            Label("LengthLabel").Text=j==1?Ui.T("循环次数","Rounds"):Ui.T("总时长（时:分:秒）","Duration (hh:mm:ss)");
            TBox("Duration").Visibility=j==1?Visibility.Collapsed:Visibility.Visible;
            TBox("Rounds").Visibility=j==1?Visibility.Visible:Visibility.Collapsed;
            TBox("Period").IsEnabled=TBox("Duration").IsEnabled=j!=2;
            TBox("Jitter").IsEnabled=Box("Vary").IsChecked==true;
        }
        void SetDoc(Macro doc,string path)
        {
            if(queueMode)SetQueue(false);
            loading=true;
            try{
                file=path;steps=doc.Steps;prev=null;
                TBox("ScriptName").Text=doc.Name;BindTarget(doc.Target);
                Mode.SelectedIndex=doc.Mode=="Count"?1:doc.Mode=="Once"?2:0;
                TBox("Duration").Text=Time(doc.DurationSec);
                TBox("Rounds").Text=doc.Rounds.ToString();
                TBox("Period").Text=(doc.PeriodMs/1000m).ToString("0.###",CultureInfo.InvariantCulture);
                TBox("Jitter").Text=(doc.JitterMs>0?doc.JitterMs:20).ToString();
                Box("Mouse").IsChecked=doc.Mouse;Box("Vary").IsChecked=doc.JitterMs>0;
                ModeUI();Draw(steps.Count>0?0:-1);saved=Scripts.Encode(Build());
                if(path!=null)scripts.Remember(path,doc,true);
                ReloadLibrary();
                Ready();
                if(path!=null)SaveLibrary();
            }finally{loading=false;Dirty();}
        }
        bool Changed()
        {
            try{return saved!=Scripts.Encode(Build());}catch{return true;}
        }
        void Dirty()
        {
            if(loading)return;
            bool dirty=Changed();
            Get<TextBlock>("Dirty").Visibility=dirty&&!queueMode?Visibility.Visible:Visibility.Collapsed;
            win.Title=(dirty?"*  ":"")+(queueMode?Ui.T("任务队列","Queue"):TBox("ScriptName").Text.Trim())+"   ·   KeyTempo";
        }
        bool Confirm()
        {
            if(!Changed())return true;
            MessageBoxResult r;
            modal=true;
            try{r=MessageBox.Show(win,Ui.T("当前脚本有未保存的改动。要先保存吗？","Save changes to the current script?"),"KeyTempo",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);}
            finally{modal=false;}
            return r==MessageBoxResult.No || r==MessageBoxResult.Yes && Save(false);
        }
        void SaveLibrary()
        {
            try{scripts.Save();}
            catch(Exception ex){Status(Ui.T("本次有效","Session only"),Ui.T("无法保存脚本库。","Could not save the library. ")+ex.Message);}
        }
        void LibraryAction(object sender,RoutedEventArgs e)
        {
            var button=e.OriginalSource as Button;
            if(button==null || (button.Name!="RemoveFromLibrary" && button.Name!="PinScript"))return;
            e.Handled=true;
            var row=button.DataContext as LibraryRow;
            if(row==null || busy || modal)return;
            Safe(()=>{
                if(button.Name=="PinScript"){
                    scripts.TogglePin(row);
                    ReloadLibrary(row.File);
                    Status(row.Pinned?Ui.T("已置顶","Pinned"):Ui.T("取消置顶","Unpinned"),row.Name);
                }else{
                    scripts.Remove(row);
                    ReloadLibrary();
                    Status(Ui.T("已移除","Removed"),Ui.F("已从脚本库移除「{0}」，原文件保留。","Removed {0} from the library. The original file is unchanged.",row.Name));
                }
                SaveLibrary();
            });
        }
        void SelectCurrent()
        {
            bool old=loading;loading=true;
            try{library.SelectedItem=library.Items.Cast<LibraryRow>().FirstOrDefault(l=>String.Equals(file,l.File,StringComparison.OrdinalIgnoreCase));}
            finally{loading=old;}
        }
        void ReloadLibrary(string reveal=null)
        {
            bool old=loading;loading=true;
            try{
                Directory.CreateDirectory(home);
                var rows=scripts.Rows();
                library.ItemsSource=rows;Label("LibraryCount").Text=rows.Count.ToString();
                Label("EmptyLibrary").Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
                SelectCurrent();
                var show=rows.FirstOrDefault(r=>String.Equals(reveal??file,r.File,StringComparison.OrdinalIgnoreCase));
                if(show!=null)library.ScrollIntoView(show);
                RefreshQueue(taskList.SelectedIndex);
            }finally{loading=old;}
        }
        void Browse()
        {
            var d=new OpenFileDialog{Title=Ui.T("打开 KeyTempo 脚本","Open a KeyTempo script"),InitialDirectory=home,Filter=Ui.T("脚本和队列 (*.json, *.ktqueue)|*.json;*.ktqueue","Scripts and queues (*.json, *.ktqueue)|*.json;*.ktqueue")};
            bool ok;modal=true;
            try{ok=d.ShowDialog(win)==true;}finally{modal=false;}
            if(ok)LoadFile(d.FileName);
        }
        void LoadFile(string path)
        {
            if(QueueFile.IsQueue(path)){OpenQueue(path);return;}
            if(!String.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(Ui.T("请选择 KeyTempo 的 JSON 脚本。","Select a KeyTempo JSON script."));
            var doc=Scripts.Load(path);
            if(queueMode){
                path=Path.GetFullPath(path);
                scripts.Remember(path,doc,true);
                ReloadLibrary(path);
                Enqueue(new LibraryRow(path,doc),scripts.Queue.Count);
            }else if(Confirm())SetDoc(doc,Path.GetFullPath(path));
        }
        bool Save(bool copy)
        {
            Macro doc=Build();
            string path=file;
            bool add=copy||file==null;
            if(add){
                string proposal=String.Concat(doc.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim('.');
                if(copy)proposal+=Ui.T(" - 副本"," - Copy");
                var d=new SaveFileDialog{FileName=proposal+".json",Title=Ui.T("保存独立脚本","Save script"),Filter=Ui.T("KeyTempo 脚本 (*.json)|*.json","KeyTempo scripts (*.json)|*.json"),InitialDirectory=home,AddExtension=true,DefaultExt=".json",OverwritePrompt=true};
                modal=true;
                try{if(d.ShowDialog(win)!=true)return false;}finally{modal=false;}
                path=d.FileName;
                if(!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(Ui.T("脚本请用 .json 扩展名。","Use the .json extension for scripts."));
                doc.Name=Path.GetFileNameWithoutExtension(path);if(doc.Name.Length>80)doc.Name=doc.Name.Substring(0,80);
            }
            Scripts.Write(path,doc);file=path;saved=Scripts.Encode(doc);TBox("ScriptName").Text=doc.Name;
            scripts.Remember(path,doc,add);
            ReloadLibrary();Dirty();Status(Ui.T("已保存","Saved"),path);SaveLibrary();return true;
        }
        void Remember()
        {
            prev=steps.Select(t=>t.Copy()).ToList();prevTarget=target;
        }
        void Draw(int index)
        {
            var rows=new List<Row>();long time=0;
            foreach(var s in steps){
                time+=s.DelayMs;
                rows.Add(new Row{No=rows.Count+1,Delay=s.DelayMs,Button=s.Action=="Wait"?"—":Ui.KeyName(s.Key),Act=s.Action=="Tap"&&Keys.Mouse(Keys.Map[s.Key])?Ui.T("单击","Click"):actionNames[Array.IndexOf(actions,s.Action)],At=(time/1000.0).ToString("0.000")+" s"});
                if(s.Action=="Tap")time+=55;
            }
            grid.ItemsSource=rows;
            grid.SelectedIndex=Math.Min(index,steps.Count-1);
            if(grid.SelectedIndex>=0)grid.ScrollIntoView(grid.SelectedItem);
            Get<StackPanel>("EmptySteps").Visibility=steps.Count>0?Visibility.Collapsed:Visibility.Visible;
            Label("Summary").Text=Ui.Steps(steps.Count)+"    ·    "+(time/1000.0).ToString("0.###")+Ui.T(" 秒 / 轮"," s / round");
            RowState();Dirty();
        }
        void RowState()
        {
            int i=grid.SelectedIndex;
            Get<StackPanel>("RowButtons").IsEnabled=!busy && i>=0;
            B("Up").IsEnabled=i>0; B("Down").IsEnabled=i>=0&&i<steps.Count-1;
            B("Undo").IsEnabled=!busy && prev!=null;
            B("Clear").IsEnabled=!busy && steps.Count!=0;
        }
        void Modify(string op)
        {
            int i=grid.SelectedIndex;if(i<0)return;
            if(op=="duplicate"&&steps.Count>=Macro.Limit)throw new InvalidOperationException(Ui.T("已达到脚本步数上限。","This script has reached the step limit."));
            Remember();
            if(op=="delete")steps.RemoveAt(i);
            else if(op=="duplicate"){steps.Insert(i+1,steps[i].Copy());i++;}
            else{Step v=steps[i];steps.RemoveAt(i);i+=op=="up"?-1:1;steps.Insert(i,v);}
            Draw(i);
        }
        static Key RealKey(KeyEventArgs e)
        {
            return e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key;
        }
        void InsertClick(int vk)
        {
            if(steps.Count>=Macro.Limit)throw new InvalidOperationException(Ui.T("已达到脚本步数上限。","This script has reached the step limit."));
            Remember();
            int i=grid.SelectedIndex<0?steps.Count:grid.SelectedIndex+1;
            steps.Insert(i,new Step(i==0?0:150,"Tap",Keys.Names[vk]));
            Draw(i);
            Status(Ui.T("已添加"+Keys.Names[vk],vk==1?"Left click added":"Right click added"),Ui.T("回放时点击指针所在位置，移出目标窗口会停止点击。双击该行可修改等待时间。","Clicks use the current pointer position. A click outside the target stops playback. Double-click a row to edit its delay."));
        }
        void Editor(int index,bool wait)
        {
            if(index<0&&steps.Count>=Macro.Limit)throw new InvalidOperationException(Ui.T("已达到脚本步数上限。","This script has reached the step limit."));
            Step input=index<0?new Step(wait?1000:steps.Count>0?150:0,wait?"Wait":"Tap","E"):steps[index];
            var w=View("Edit.xaml");w.Owner=win;w.Title=index<0?Ui.T("添加动作","Add step"):Ui.F("编辑第 {0} 步","Edit step {0}",index+1);
            var delay=(TextBox)w.FindName("Delay");
            var key=(ComboBox)w.FindName("KeyName");
            var act=(ComboBox)w.FindName("ActionName");
            var pick=(Button)w.FindName("Pick");
            var sub=(TextBlock)w.FindName("Hint");
            var ok=(Button)w.FindName("OK");
            key.DisplayMemberPath="Label";key.SelectedValuePath="Id";
            key.ItemsSource=Keys.Map.Keys.OrderByDescending(k=>Keys.Mouse(Keys.Map[k])).Select(k=>new {Id=k,Label=Ui.KeyName(k)}).ToArray();
            key.SelectedValue=input.Key;
            delay.Text=input.DelayMs.ToString(CultureInfo.InvariantCulture);
            act.ItemsSource=actionNames;
            Action hint=()=>{
                pick.IsEnabled=key.IsEnabled=act.SelectedIndex!=3;
                bool mouse=key.SelectedValue!=null && Keys.Mouse(Keys.Map[(string)key.SelectedValue]);
                sub.Text=act.SelectedIndex==3?Ui.T("只等待，不发送按键。","Wait without sending input."):act.SelectedIndex!=0?Ui.T("按下与松开配合使用，可以实现长按和组合键。","Use Press and Release for held keys and key combinations."):mouse?Ui.T("轻按鼠标键会单击一次，位置取决于回放时的指针。","Tap clicks once at the current pointer position."):Ui.T("轻按会自动按下并在约 55 毫秒后松开。","Tap releases the key after about 55 ms.");
            };
            act.SelectionChanged+=(s,e)=>hint();
            key.SelectionChanged+=(s,e)=>hint();
            act.SelectedIndex=Array.IndexOf(actions,input.Action);
            bool listen=false;
            InputMethod.SetIsInputMethodEnabled(pick,false);
            pick.Click+=(s,e)=>{listen=true;pick.Content=Ui.T("请按键…","Press a key…");pick.Focus();};
            w.PreviewMouseDown+=(s,e)=>{
                if(!listen)return;
                int vk=e.ChangedButton==MouseButton.Left?1:e.ChangedButton==MouseButton.Right?2:e.ChangedButton==MouseButton.Middle?4:e.ChangedButton==MouseButton.XButton1?5:6;
                e.Handled=true;listen=false;key.SelectedValue=Keys.Names[vk];pick.Content=Ui.T("按键识别","Detect key");delay.Focus();delay.SelectAll();
            };
            w.PreviewKeyDown+=(s,e)=>{
                if(!listen)return;
                e.Handled=true;
                int vk=KeyInterop.VirtualKeyFromKey(RealKey(e));
                if(Keys.Names.ContainsKey(vk)){key.SelectedValue=Keys.Names[vk];listen=false;pick.Content=Ui.T("按键识别","Detect key");delay.Focus();delay.SelectAll();}
                else sub.Text=Ui.T("该键为保留键或不可用。","This key is reserved or unavailable.");
            };
            Step output=null;
            ok.Click+=(s,e)=>{
                int ms;
                if(!Int32.TryParse(delay.Text.Trim(),out ms)||ms<0||ms>86400000){sub.Text=Ui.T("等待时间须为 0 至 86400000 毫秒的整数。","Enter a whole number from 0 to 86400000 ms.");return;}
                output=new Step(ms,actions[act.SelectedIndex],(string)key.SelectedValue);w.DialogResult=true;
            };
            modal=true;
            try{if(w.ShowDialog()!=true)return;}finally{modal=false;}
            Remember();
            if(index<0){index=grid.SelectedIndex>=0?grid.SelectedIndex+1:steps.Count;steps.Insert(index,output);}
            else steps[index]=output;
            Draw(index);
        }
    }
}
