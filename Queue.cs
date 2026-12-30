using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeyTempo
{
    internal static class TaskSequence
    {
        internal static Macro[] Load(IList<LibraryRow> rows)
        {
            if(rows.Count==0)throw new InvalidDataException(Ui.T("请先把脚本拖到任务队列。","Add a script to the queue first."));
            var loaded=new Dictionary<string,Macro>(StringComparer.OrdinalIgnoreCase);
            var checkedCopies=new HashSet<Macro>();
            var tasks=new Macro[rows.Count];
            for(int i=0;i<rows.Count;i++){
                var row=rows[i];
                try{
                    Macro doc=row.Embedded;
                    if(doc!=null){if(checkedCopies.Add(doc))doc.Check(true);}
                    else if(!loaded.TryGetValue(row.File,out doc)){
                        if(!String.Equals(Path.GetExtension(row.File),".json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(Ui.T("请使用 JSON 脚本。","Expected a JSON script."));
                        doc=Scripts.Load(row.File);doc.Check(true);loaded.Add(row.File,doc);
                    }
                    tasks[i]=doc;
                }catch(Exception ex){
                    throw new InvalidDataException(Ui.F("第 {0} 项「{1}」无法运行。{2}","Task {0} ({1}) cannot run. {2}",i+1,row.Name,ex.Message),ex);
                }
            }
            return tasks;
        }

        internal static void CheckTargets(IList<Macro> tasks,string app)
        {
            for(int i=0;i<tasks.Count;i++){
                var doc=tasks[i];
                if(doc.Target.Length>0 && !String.Equals(doc.Target,app,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Ui.F("第 {0} 项「{1}」绑定 {2}，当前窗口是 {3}。请检查目标程序。",
                        "Task {0} ({1}) requires {2}. The current app is {3}.",i+1,doc.Name,doc.Target,app));
            }
        }
        internal static void Run(IRuntime runtime,IList<Macro> tasks,Action<int> start,Action<int,int> progress,int seed)
        {
            var player=new Player(runtime,progress,seed);
            for(int i=0;i<tasks.Count;i++){
                runtime.CheckTarget();
                start(i);
                player.Play(tasks[i]);
            }
        }
    }

    public partial class Main
    {
        bool queueMode;
        ListBox taskList;
        static SolidColorBrush Tint(byte r,byte g,byte b){return new SolidColorBrush(Color.FromRgb(r,g,b));}
        readonly Brush teal=Tint(96,221,201),navy=Tint(33,61,84),gold=Tint(255,206,110);
        void InitQueue()
        {
            taskList=Get<ListBox>("TaskList");
            Click("LibraryTab",()=>SetQueue(false));
            Click("QueueTab",()=>SetQueue(true));
            Click("QueueOpen",BrowseQueue);
            Click("QueueSave",SaveQueue);
            Click("QueueClear",()=>{scripts.Queue.Clear();TasksChanged(-1);});
            taskList.AddHandler(Button.ClickEvent,new RoutedEventHandler(TaskButton));
            taskList.PreviewKeyDown+=(s,e)=>{
                if(!busy && taskList.SelectedIndex>=0 && e.Key==Key.Delete){
                    e.Handled=true;
                    Safe(()=>RemoveTask(taskList.SelectedIndex));
                }
            };
            library.PreviewKeyDown+=(s,e)=>{
                if(queueMode && !busy && library.SelectedIndex>=0 && e.Key==Key.Enter){
                    e.Handled=true;
                    Safe(()=>Enqueue((LibraryRow)library.SelectedItem,scripts.Queue.Count));
                }
            };
            autoScroll.Tick+=OnAutoScroll;
            WireDrag(library);WireDrag(taskList);
            win.Deactivated+=(s,e)=>CancelDrag();
            UpdateQueueView();
        }
        void SetQueue(bool on)
        {
            if(busy)return;
            CancelDrag();
            queueMode=on;
            UpdateQueueView();
            SelectCurrent();
            Ready();
        }
        void StyleTab(Button button,bool active)
        {
            button.Background=active?teal:navy;
            button.Foreground=active?navy:Brushes.White;
            button.BorderBrush=active?teal:Tint(56,81,103);
            button.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
        }
        void UpdateQueueView()
        {
            var editor=queueMode?Visibility.Collapsed:Visibility.Visible;
            var queue=queueMode?Visibility.Visible:Visibility.Collapsed;
            foreach(string id in new[]{"ScriptSettings","ScriptSteps","ScriptName","SaveAs","Save","Record","Foot"})
                Get<FrameworkElement>(id).Visibility=editor;
            foreach(string id in new[]{"QueueTitle","QueueView","QueueFoot","QueueFiles"})Get<FrameworkElement>(id).Visibility=queue;
            Label("RecordHint").SetResourceReference(TextBlock.TextProperty,queueMode?"TextQueueEnter":"TextF8");
            B("Play").SetResourceReference(ContentControl.ContentProperty,queueMode?"TextQueuePlay":"TextPlay");
            StyleTab(B("LibraryTab"),!queueMode);StyleTab(B("QueueTab"),queueMode);
            Label("LibraryHeader").Text=queueMode?Ui.T("拖入或点击添加","Drag or click to add"):Ui.T("拖动排序 · 星标置顶","Drag to sort · ☆ to pin");
            RefreshQueue(-1);
            Dirty();
        }
        void RefreshQueue(int selection)
        {
            var rows=scripts.Queue;
            for(int i=0;i<rows.Count;i++)rows[i].Number=i+1;
            taskList.ItemsSource=rows.ToList();
            taskList.SelectedIndex=Math.Min(selection,rows.Count-1);
            if(taskList.SelectedItem!=null)taskList.ScrollIntoView(taskList.SelectedItem);
            B("QueueSave").IsEnabled=B("QueueClear").IsEnabled=rows.Count>0;
            Get<StackPanel>("EmptyQueue").Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
            Label("QueueTitle").Text=Ui.F("任务队列  ·  {0} 项",rows.Count==1?"Queue  ·  {0} task":"Queue  ·  {0} tasks",rows.Count);
            B("QueueTab").Content=Ui.T("任务队列","Queue")+(rows.Count==0?"":" "+rows.Count);
            B("Play").IsEnabled=!busy && (!queueMode || rows.Count>0);
        }
        void TasksChanged(int selection)
        {
            RefreshQueue(selection);
            Ready();SaveLibrary();
        }
        void TaskButton(object sender,RoutedEventArgs e)
        {
            var button=e.OriginalSource as Button;
            var row=button==null?null:button.DataContext as LibraryRow;
            if(row==null || busy || modal)return;
            int i=scripts.Queue.IndexOf(row);
            if(i<0)return;
            e.Handled=true;
            Safe(()=>{
                if(button.Name=="TaskRemove")RemoveTask(i);
                else if(button.Name=="TaskUp" && i>0)MoveTask(i,i-1);
                else if(button.Name=="TaskDown" && i+1<scripts.Queue.Count)MoveTask(i,i+2);
            });
        }
        void RemoveTask(int index)
        {
            scripts.Queue.RemoveAt(index);TasksChanged(index);
        }
        void Enqueue(LibraryRow row,int at)
        {
            if(!queueMode)SetQueue(true);
            scripts.Queue.Insert(at,row.Copy());
            TasksChanged(at);
        }
        void MoveTask(int from,int at)
        {
            if(from<at)at--;
            if(from==at)return;
            var row=scripts.Queue[from];
            scripts.Queue.RemoveAt(from);scripts.Queue.Insert(at,row);
            TasksChanged(at);
        }

        private sealed class DragState
        {
            internal ListBox Source;
            internal LibraryRow Row;
            internal int Index;
            internal Point Start;
            internal bool Active;
        }
        private sealed class DropSpot
        {
            internal ListBox List;
            internal int At;
            internal bool Pinned,After;
            internal ListBoxItem Line;
        }
        DragState drag;
        ListBoxItem indicator;
        readonly DispatcherTimer autoScroll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(125)};
        DropSpot spot;
        FrameworkElement Surface {get{return (FrameworkElement)win.Content;}}
        static T Ancestor<T>(DependencyObject element) where T:DependencyObject
        {
            for(var p=element;p!=null;p=p is Visual?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p))
                if(p is T)return (T)p;
            return null;
        }
        void WireDrag(ListBox source)
        {
            source.PreviewMouseLeftButtonDown+=(s,e)=>{
                var hit=e.OriginalSource as DependencyObject;
                if(busy || modal || Ancestor<ButtonBase>(hit)!=null)return;
                var tile=Ancestor<ListBoxItem>(hit);
                if(tile==null)return;
                int i=source.ItemContainerGenerator.IndexFromContainer(tile);
                if(i<0 || !source.CaptureMouse())return;
                e.Handled=true;
                BeginDrag(source,i,e.GetPosition(Surface));
            };
            source.PreviewMouseMove+=(s,e)=>{
                if(drag==null || drag.Source!=source)return;
                if(e.LeftButton!=MouseButtonState.Pressed || busy){CancelDrag();return;}
                e.Handled=true;
                TrackDrag(e.GetPosition(Surface));
            };
            source.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(drag==null || drag.Source!=source)return;
                e.Handled=true;
                Point p=e.GetPosition(Surface);
                FinishDrag(p);
            };
            source.LostMouseCapture+=(s,e)=>{if(drag!=null && drag.Source==source)CancelDrag();};
        }
        internal void BeginDrag(ListBox list,int i,Point p)
        {
            drag=new DragState{Source=list,Row=(LibraryRow)list.Items[i],Index=i,Start=p};
        }
        bool Inside(FrameworkElement area,Point point)
        {
            if(area.Visibility!=Visibility.Visible || area.ActualHeight==0)return false;
            var local=Surface.TranslatePoint(point,area);
            return local.X>=0 && local.X<area.ActualWidth && local.Y>=0 && local.Y<area.ActualHeight;
        }
        DropSpot LocateDrop(Point p)
        {
            bool fromLibrary=drag.Source==library;
            if(fromLibrary && Inside(B("QueueTab"),p))return new DropSpot{List=taskList,At=scripts.Queue.Count};
            ListBox dest=queueMode && Inside(Get<Border>("DropArea"),p)?taskList:fromLibrary && Inside(library,p)?library:null;
            if(dest==null)return null;
            if(dest.Items.Count==0)return new DropSpot{List=dest,At=0};
            var pt=Surface.TranslatePoint(p,dest);
            var hit=VisualTreeHelper.HitTest(dest,new Point(Math.Min(12,dest.ActualWidth/2),Math.Max(0,Math.Min(dest.ActualHeight-1,pt.Y))));
            var tile=hit==null?null:Ancestor<ListBoxItem>(hit.VisualHit);
            if(tile==null)tile=dest.ItemContainerGenerator.ContainerFromIndex(pt.Y<5?0:dest.Items.Count-1) as ListBoxItem;
            if(tile==null)return null;
            int index=dest.ItemContainerGenerator.IndexFromContainer(tile);
            if(index<0)return null;
            bool below=Surface.TranslatePoint(p,tile).Y>tile.ActualHeight/2;
            return new DropSpot{List=dest,At=index+(below?1:0),Line=tile,After=below,Pinned=dest==library && ((LibraryRow)dest.Items[index]).Pinned};
        }
        void OnAutoScroll(object sender,EventArgs e)
        {
            if(drag==null || busy || Mouse.LeftButton!=MouseButtonState.Pressed){CancelDrag();return;}
            if(spot==null || spot.Line==null)return;
            var viewer=Ancestor<ScrollViewer>(spot.Line);
            if(viewer==null)return;
            var p=Mouse.GetPosition(spot.List);
            if(p.Y<18)viewer.LineUp();
            else if(p.Y>spot.List.ActualHeight-18)viewer.LineDown();
            else return;
            spot.List.UpdateLayout();
            TrackDrag(Mouse.GetPosition(Surface));
        }
        void ClearIndicator()
        {
            if(indicator!=null){
                indicator.ClearValue(Control.BorderThicknessProperty);
                indicator.ClearValue(Control.BorderBrushProperty);
                indicator=null;
            }
            Get<Border>("DropArea").BorderBrush=Tint(215,228,233);
            StyleTab(B("QueueTab"),queueMode);
        }
        internal void TrackDrag(Point p)
        {
            if(drag==null)return;
            if(!drag.Active){
                if(Math.Abs(p.Y-drag.Start.Y)<SystemParameters.MinimumVerticalDragDistance &&
                    Math.Abs(p.X-drag.Start.X)<SystemParameters.MinimumHorizontalDragDistance)return;
                drag.Active=true;
                drag.Source.Cursor=Cursors.SizeNS;
                autoScroll.Start();
            }
            ClearIndicator();spot=LocateDrop(p);
            if(spot==null)return;
            if(spot.List==taskList){
                if(!queueMode){B("QueueTab").Background=gold;B("QueueTab").Foreground=navy;}
                else Get<Border>("DropArea").BorderBrush=teal;
            }
            indicator=spot.Line;
            if(indicator==null)return;
            indicator.BorderBrush=spot.Pinned?gold:teal;
            indicator.BorderThickness=spot.After?new Thickness(0,0,0,3):new Thickness(0,3,0,0);
        }
        void CancelDrag()
        {
            if(drag==null)return;
            var list=drag.Source;drag=null;spot=null;
            autoScroll.Stop();ClearIndicator();
            list.ClearValue(FrameworkElement.CursorProperty);
            if(list.IsMouseCaptured)list.ReleaseMouseCapture();
        }
        internal void FinishDrag(Point p)
        {
            if(drag==null)return;
            TrackDrag(p);
            var d=drag;var dest=spot;CancelDrag();
            if(busy || modal || d.Index>=d.Source.Items.Count || d.Source.Items[d.Index]!=d.Row)return;
            Safe(()=>{
                if(!d.Active){
                    if(d.Source==library && queueMode)Enqueue(d.Row,scripts.Queue.Count);
                    else d.Source.SelectedItem=d.Row;
                    return;
                }
                if(dest==null)return;
                if(dest.List==taskList){
                    if(d.Source==library)Enqueue(d.Row,dest.At);
                    else MoveTask(d.Index,dest.At);
                }else if(scripts.Reorder(library.Items.Cast<LibraryRow>().ToList(),d.Index,dest.At,dest.Pinned)){
                    ReloadLibrary(d.Row.File);
                    Status(Ui.T("已排序","Sorted"),Ui.T("已记住脚本顺序。再次打开脚本会保留排序。","Manual order will be kept when you reopen scripts."));
                    SaveLibrary();
                }
            });
        }
    }
}
