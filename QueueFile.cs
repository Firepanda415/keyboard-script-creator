using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace KeyTempo
{
    [DataContract]
    internal sealed class QueueFile
    {
        [DataMember(Order=0,IsRequired=true)] public string Format="KeyTempo.Queue";
        [DataMember(Order=1,IsRequired=true)] public int Version=1;
        [DataMember(Order=2,IsRequired=true)] public string Mode;
        [DataMember(Order=3,IsRequired=true)] public int[] Order;
        [DataMember(Order=4,EmitDefaultValue=false)] public List<Macro> Scripts;
        [DataMember(Order=5,EmitDefaultValue=false)] public List<string> Paths;

        internal static bool IsQueue(string path){return String.Equals(Path.GetExtension(path),".ktqueue",StringComparison.OrdinalIgnoreCase);}
        internal static void WriteAtomic(string path,Action<Stream> write)
        {
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))write(stream);
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        static InvalidDataException InvalidQueue()
        {
            return new InvalidDataException(Ui.T("请选择有效的 KeyTempo 队列文件（.ktqueue）。","Choose a valid KeyTempo queue file (.ktqueue)."));
        }
        static string Resolve(string parent,string link)
        {
            if(String.IsNullOrWhiteSpace(link) || link.StartsWith("\\") || link.StartsWith("/") ||
                (Path.IsPathRooted(link) && (link.Length<3 || (link[2]!='\\' && link[2]!='/'))))
                throw new InvalidDataException(Ui.T("路径队列只支持本地或映射盘上的 JSON 文件。","Linked queues need JSON files on a local or mapped drive."));
            var full=Path.GetFullPath(Path.Combine(parent,link));
            if(!String.Equals(Path.GetExtension(full),".json",StringComparison.OrdinalIgnoreCase) || full.IndexOf(':',2)>=0)throw InvalidQueue();
            return full;
        }
        internal static List<LibraryRow> Read(string filename)
        {
            if(!IsQueue(filename))throw InvalidQueue();
            var path=Path.GetFullPath(filename);
            QueueFile q;
            try{
                using(var file=File.OpenRead(path)){
                    q=(QueueFile)new DataContractJsonSerializer(typeof(QueueFile)).ReadObject(file);
                }
            }catch(SerializationException){throw InvalidQueue();}
            catch(System.Xml.XmlException){throw InvalidQueue();}
            if(q==null || q.Format!="KeyTempo.Queue" || q.Version!=1 || q.Order==null || q.Order.Length==0)throw InvalidQueue();
            bool packed=q.Mode=="Packed";
            if(packed?(q.Scripts==null || q.Paths!=null):(q.Mode!="Linked" || q.Paths==null || q.Scripts!=null))throw InvalidQueue();
            int count=packed?q.Scripts.Count:q.Paths.Count;
            if(q.Order.Any(i=>i<0 || i>=count) || q.Order.Distinct().Count()!=count)throw InvalidQueue();
            string folder=Path.GetDirectoryName(path);
            var result=new List<LibraryRow>();
            var unique=new LibraryRow[count];
            foreach(var i in q.Order){
                if(unique[i]==null){
                    try{
                        string file=packed?null:Resolve(folder,q.Paths[i]);
                        var doc=packed?q.Scripts[i]:KeyTempo.Scripts.Load(file);
                        if(doc==null)throw InvalidQueue();
                        doc.Check(true);
                        unique[i]=new LibraryRow(file,doc);
                    }catch(Exception ex){
                        throw new InvalidDataException(Ui.F("无法读取第 {0} 项。{1}","Cannot read task {0}. {1}",result.Count+1,ex.Message),ex);
                    }
                }
                result.Add(unique[i].Copy());
            }
            return result;
        }
        internal static string NewFolder(string filename)
        {
            string stem=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(filename)),Path.GetFileNameWithoutExtension(filename)+".scripts");
            string folder=stem;
            for(int n=2;Directory.Exists(folder)||File.Exists(folder);n++)folder=stem+"-"+n;
            return folder;
        }
        internal static void Write(string filename,IList<LibraryRow> rows,bool packed,string unpackTo=null)
        {
            if(!IsQueue(filename))throw InvalidQueue();
            var tasks=TaskSequence.Load(rows);
            var q=new QueueFile{Mode=packed?"Packed":"Linked",Order=new int[tasks.Length]};
            if(packed)q.Scripts=new List<Macro>();
            else q.Paths=new List<string>();
            var slots=new Dictionary<Macro,int>();
            string path=Path.GetFullPath(filename);
            string parent=Path.GetDirectoryName(path);
            string prefix=parent.TrimEnd('\\')+"\\";
            var copies=new Dictionary<string,Macro>();
            for(int i=0;i<tasks.Length;i++){
                var doc=tasks[i];
                int slot;
                if(!slots.TryGetValue(doc,out slot)){
                    slot=slots.Count;slots.Add(doc,slot);
                    if(packed)q.Scripts.Add(doc);
                    else{
                        string source=rows[i].File;
                        if(rows[i].Embedded!=null){
                            if(String.IsNullOrWhiteSpace(unpackTo))throw new InvalidDataException(Ui.T("请先为内嵌脚本选择保存位置。","Choose where to save the embedded scripts."));
                            source=Path.Combine(unpackTo,"Task-"+(i+1).ToString("D3")+".json");
                            copies.Add(source,doc);
                        }
                        var resolved=Resolve(parent,source);
                        q.Paths.Add(resolved.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)?resolved.Substring(prefix.Length):resolved);
                    }
                }
                q.Order[i]=slot;
            }
            if(copies.Count>0){
                if(Directory.Exists(unpackTo)||File.Exists(unpackTo))throw new IOException(Ui.T("导出目录已存在，请重试。","Export folder already exists. Try again."));
                Directory.CreateDirectory(unpackTo);
                foreach(var copy in copies){
                    var bytes=new UTF8Encoding(false).GetBytes(KeyTempo.Scripts.Encode(copy.Value));
                    using(var file=new FileStream(copy.Key,FileMode.CreateNew,FileAccess.Write))file.Write(bytes,0,bytes.Length);
                }
            }
            WriteAtomic(path,stream=>new DataContractJsonSerializer(typeof(QueueFile)).WriteObject(stream,q));
        }
    }

    public partial class Main
    {
        string lastQueue;
        string QueueFilter{get{return Ui.T("KeyTempo 队列 (*.ktqueue)|*.ktqueue","KeyTempo queues (*.ktqueue)|*.ktqueue");}}
        string QueueFolder{get{return lastQueue==null?home:Path.GetDirectoryName(lastQueue);}}
        void BrowseQueue()
        {
            var dialog=new OpenFileDialog{Title=Ui.T("打开任务队列","Open queue"),Filter=QueueFilter,InitialDirectory=QueueFolder};
            bool ok;modal=true;
            try{ok=dialog.ShowDialog(win)==true;}finally{modal=false;}
            if(ok)OpenQueue(dialog.FileName);
        }
        internal void OpenQueue(string path)
        {
            var incoming=QueueFile.Read(path);
            bool replace=true;
            if(scripts.Queue.Count>0){
                var question=Ui.F("文件中有 {0} 项，当前队列有 {1} 项。\n\n是：替换当前队列\n否：追加到末尾\n取消：保持原样",
                    "This file contains {0} tasks. The current queue has {1}.\n\nYes replaces the queue.\nNo appends the tasks.\nCancel keeps the queue unchanged.",incoming.Count,scripts.Queue.Count);
                MessageBoxResult choice;modal=true;
                try{choice=MessageBox.Show(win,question,Ui.T("打开队列","Open queue"),MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);}
                finally{modal=false;}
                if(choice==MessageBoxResult.Cancel)return;
                replace=choice==MessageBoxResult.Yes;
            }
            SetQueue(true);
            if(replace)scripts.Queue.Clear();
            int start=scripts.Queue.Count;
            scripts.Queue.AddRange(incoming);
            lastQueue=Path.GetFullPath(path);
            RefreshQueue(start);
            Status(replace?Ui.T("已打开队列","Queue opened"):Ui.T("已追加任务","Tasks appended"),lastQueue);
            SaveLibrary();
        }
        void SaveQueue()
        {
            if(scripts.Queue.Count==0)return;
            bool packed=Get<System.Windows.Controls.ComboBox>("QueueFormat").SelectedIndex!=1;
            var dialog=new SaveFileDialog{
                Title=packed?Ui.T("保存完整队列","Save packed queue"):Ui.T("保存路径队列","Save linked queue"),
                Filter=QueueFilter,InitialDirectory=QueueFolder,DefaultExt=".ktqueue",AddExtension=true,
                FileName=lastQueue==null?Ui.T("任务队列.ktqueue","Queue.ktqueue"):Path.GetFileName(lastQueue),OverwritePrompt=true
            };
            string folder=null;
            modal=true;
            try{
                if(dialog.ShowDialog(win)!=true)return;
                if(!packed && scripts.Queue.Any(r=>r.Embedded!=null)){
                    folder=QueueFile.NewFolder(dialog.FileName);
                    var question=Ui.F("队列中有内嵌脚本。保存路径队列时，是否将它们写成独立 JSON 文件放入以下新文件夹？\n\n{0}",
                        "This queue includes embedded scripts. Save them as separate JSON files in this new folder for the linked queue?\n\n{0}",folder);
                    if(MessageBox.Show(win,question,"KeyTempo",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                }
            }finally{modal=false;}
            QueueFile.Write(dialog.FileName,scripts.Queue,packed,folder);
            lastQueue=dialog.FileName;
            Status(packed?Ui.T("已保存完整队列","Packed queue saved"):Ui.T("已保存路径队列","Linked queue saved"),lastQueue);
        }
    }
}
