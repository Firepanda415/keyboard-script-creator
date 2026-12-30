using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace KeyTempo
{
    [DataContract]
    public sealed class LibraryRow
    {
        [DataMember] public string File { get; set; }
        [DataMember] public string Name { get; set; }
        [DataMember] public bool Hidden { get; set; }
        [DataMember] public bool Pinned { get; set; }
        [DataMember] public string Target { get; set; }
        [DataMember(EmitDefaultValue=false)] internal int PackedSlot;
        public int Number {get;set;}
        internal Macro Embedded {get;private set;}
        public string SourceLabel {get{return Embedded==null?Ui.T("引用文件","Linked file"):Ui.T("内嵌脚本","Embedded");}}
        public string SourceTip {get{return Embedded==null?File:Ui.T("使用队列中保存的完整脚本","Uses the copy packed into the queue");}}
        public string AppName {get{return String.IsNullOrEmpty(Target)?Ui.T("当前窗口","Active window"):Target;}}
        public LibraryRow Copy(){return (LibraryRow)MemberwiseClone();}
        [DataMember] int steps;
        [DataMember] string mode;
        [DataMember] int amount;

        public LibraryRow(string path, Macro doc)
        {
            if(path==null)Embedded=doc;
            File=path;Name=doc.Name;steps=doc.Steps.Count;mode=doc.Mode;Target=doc.Target;
            amount=mode=="Timed"?doc.DurationSec:doc.Rounds;
        }
        public string Note
        {
            get {
                string length=mode=="Timed"?Main.Time(amount):mode=="Count"?Ui.Rounds(amount):Ui.T("单次","Once");
                return Ui.Steps(steps)+"    ·    "+length;
            }
        }
    }

    [DataContract]
    internal sealed class LibraryData
    {
        [DataMember] internal List<LibraryRow> History=new List<LibraryRow>();
        [DataMember] internal List<LibraryRow> Queue=new List<LibraryRow>();
        [DataMember] internal bool ManualOrder;
        [DataMember(EmitDefaultValue=false)] internal List<Macro> Packed;
    }

    internal sealed class ScriptLibrary
    {
        readonly string home,index;
        readonly LibraryData data=new LibraryData();
        List<LibraryRow> history {get{return data.History;}}
        internal List<LibraryRow> Queue {get{return data.Queue;}}
        readonly DataContractJsonSerializer serializer=new DataContractJsonSerializer(typeof(LibraryData));
        static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;

        internal ScriptLibrary(string home,string index)
        {
            this.home=new DirectoryInfo(home).FullName.TrimEnd(Path.DirectorySeparatorChar);
            this.index=index;
            if(index==null || !File.Exists(index))return;
            try{
                using(var stream=File.OpenRead(index)){
                    bool legacy=stream.ReadByte()=='[';
                    stream.Position=0;
                    var saved=legacy?new LibraryData{History=(List<LibraryRow>)new DataContractJsonSerializer(typeof(List<LibraryRow>)).ReadObject(stream)}
                        :(LibraryData)serializer.ReadObject(stream);
                    if(saved==null)return;
                    data.ManualOrder=saved.ManualOrder;
                    if(saved.Queue!=null)foreach(var r in saved.Queue){
                        if(r==null)continue;
                        if(r.PackedSlot>0 && saved.Packed!=null && r.PackedSlot<=saved.Packed.Count){
                            Macro doc=saved.Packed[r.PackedSlot-1];
                            if(doc!=null && doc.Steps!=null)Queue.Add(new LibraryRow(null,doc));
                        }else if(!String.IsNullOrWhiteSpace(r.File))Queue.Add(r);
                    }
                    var rows=saved.History;
                    var seen=new HashSet<string>(Paths);
                    if(rows!=null)foreach(var r in rows)
                        if(r!=null && !String.IsNullOrWhiteSpace(r.File) && seen.Add(r.File))history.Add(r);
                }
            }catch(SerializationException){}
            catch(System.Xml.XmlException){}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
        internal void Remember(string path,Macro doc,bool add)
        {
            string full=Path.GetFullPath(path);
            var updated=new LibraryRow(full,doc);
            for(int i=0;i<Queue.Count;i++)if(Paths.Equals(Queue[i].File,full))Queue[i]=updated.Copy();
            int pos=history.FindIndex(r=>Paths.Equals(r.File,full));
            if(!add && (pos<0 || history[pos].Hidden))return;
            if(pos>=0){
                var previous=history[pos];
                updated.Pinned=previous.Pinned && !previous.Hidden;
                if(!previous.Hidden && (data.ManualOrder || updated.Pinned || !add)){history[pos]=updated;return;}
                history.RemoveAt(pos);
            }
            history.Insert(0,updated);
        }
        internal void TogglePin(LibraryRow row)
        {
            history.RemoveAll(r=>Paths.Equals(r.File,row.File));
            row.Pinned=!row.Pinned;
            history.Insert(0,row);
        }
        internal bool Reorder(List<LibraryRow> order,int from,int at,bool pinned)
        {
            var row=order[from];
            if(from<at)at--;
            if(from==at && row.Pinned==pinned)return false;
            order.RemoveAt(from);
            row.Pinned=pinned;
            order.Insert(at,row);
            history.RemoveAll(r=>!r.Hidden);
            history.InsertRange(0,order);
            data.ManualOrder=true;
            return true;
        }
        internal void Remove(LibraryRow row)
        {
            history.RemoveAll(r=>Paths.Equals(r.File,row.File));
            if(Paths.Equals(Path.GetDirectoryName(row.File),home)){
                row.Hidden=true;
                history.Add(row);
            }
        }
        internal void Save()
        {
            if(index==null)return;
            Directory.CreateDirectory(Path.GetDirectoryName(index));
            var packed=new List<Macro>();
            var slots=new Dictionary<Macro,int>();
            foreach(var row in Queue){
                if(row.Embedded==null){row.PackedSlot=0;continue;}
                int slot;
                if(!slots.TryGetValue(row.Embedded,out slot)){
                    packed.Add(row.Embedded);
                    slot=packed.Count;slots.Add(row.Embedded,slot);
                }
                row.PackedSlot=slot;
            }
            data.Packed=packed.Count==0?null:packed;
            try{QueueFile.WriteAtomic(index,stream=>serializer.WriteObject(stream,data));}
            finally{data.Packed=null;}
        }
        internal List<LibraryRow> Rows()
        {
            var rows=history.Where(r=>!r.Hidden).ToList();
            var positions=new Dictionary<string,int>(Paths);
            for(int i=0;i<rows.Count;i++)positions[rows[i].File]=i;
            var hidden=new HashSet<string>(history.Where(r=>r.Hidden).Select(r=>r.File),Paths);
            foreach(var f in new DirectoryInfo(home).GetFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc)){
                if(hidden.Contains(f.FullName))continue;
                try{
                    int pos;
                    var row=new LibraryRow(f.FullName,Scripts.Load(f.FullName));
                    if(positions.TryGetValue(f.FullName,out pos)){row.Pinned=rows[pos].Pinned;rows[pos]=row;}
                    else rows.Add(row);
                }catch(IOException){}
                catch(UnauthorizedAccessException){}
                catch(InvalidDataException){}
                catch(SerializationException){}
                catch(System.Xml.XmlException){}
            }
            return rows.OrderByDescending(r=>r.Pinned).ToList();
        }
    }
}
