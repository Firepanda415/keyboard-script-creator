using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace KeyTempo
{
    [DataContract]
    public sealed class Step
    {
        [DataMember(Order=0)] public int DelayMs { get; set; }
        [DataMember(Order=1)] public string Action { get; set; }
        [DataMember(Order=2)] public string Key { get; set; }
        public Step() : this(0,"Tap","E") {}
        public Step(int gap, string action, string key) { DelayMs=gap; Action=action; Key=key; }
        public Step Copy() { return new Step(DelayMs,Action,Key); }
    }

    [DataContract]
    public sealed class Macro
    {
        [DataMember(Order=0,IsRequired=true)] public int Version=1;
        [DataMember(Order=1)] public string Name=Ui.DefaultName;
        [DataMember(Order=2)] public string Target="";
        [DataMember(Order=3)] public string Mode="Timed";
        [DataMember(Order=4)] public int DurationSec=14400;
        [DataMember(Order=5)] public int Rounds=1;
        [DataMember(Order=6)] public int PeriodMs=60000;
        [DataMember(Order=7)] public int JitterMs=20;
        [DataMember(Order=8)] public bool Mouse=true;
        [DataMember(Order=9,IsRequired=true)] public List<Step> Steps=new List<Step>();
        public static readonly string[] Modes={"Once","Timed","Count"};
        public const int Limit=10000;

        public void Check(bool playable)
        {
            if(Version!=1 || String.IsNullOrWhiteSpace(Name) || Name.Length>80 || Target==null || Target.Length>255 || Array.IndexOf(Modes,Mode)<0)
                throw new InvalidDataException(Ui.T("脚本格式或名称不正确。","Invalid script format or name."));
            if(DurationSec<1 || DurationSec>3599999 || Rounds<1 || Rounds>1000000 || PeriodMs<0 || PeriodMs>86400000 || JitterMs<0 || JitterMs>60000)
                throw new InvalidDataException(Ui.T("请检查时长、次数、循环间隔和随机偏移。","Check the duration, round count, interval and random offset."));
            if(Steps==null || Steps.Count>Limit) throw new InvalidDataException(Ui.T("每个脚本最多可保存 10000 步。","A script can contain up to 10,000 steps."));
            if(playable && Steps.Count==0) throw new InvalidDataException(Ui.T("请先录制，或点击「添加按键」。","Record or add a step before playing."));
            var pressed=new HashSet<string>();
            int i=0;
            foreach(Step s in Steps)
            {
                string pre=Ui.F("第 {0} 步","Step {0}",++i);
                if(s==null || s.DelayMs<0 || s.DelayMs>86400000 || s.Key==null || !Keys.Map.ContainsKey(s.Key) ||
                   (s.Action!="Down" && s.Action!="Up" && s.Action!="Tap" && s.Action!="Wait"))
                    throw new InvalidDataException(pre+Ui.T("的间隔或按键动作无效。"," has an invalid delay, key or action."));
                if(!playable || s.Action=="Wait")continue;
                if(s.Action=="Up") {
                    if(!pressed.Remove(s.Key))throw new InvalidDataException(Ui.F("{0} 的 {1} 没有对应的按下。","{0} releases {1} before it is pressed.",pre,Ui.KeyName(s.Key)));
                } else {
                    if(pressed.Contains(s.Key))throw new InvalidDataException(Ui.F("{0} 重复按下了 {1}。","{0} presses {1} twice.",pre,Ui.KeyName(s.Key)));
                    if(s.Action=="Down")pressed.Add(s.Key);
                }
            }
            if(playable && pressed.Count>0)throw new InvalidDataException(Ui.F("请给 {0} 补上「松开」动作。","Add a Release step for {0}.",String.Join(Ui.T("、",", "),System.Linq.Enumerable.Select(pressed,Ui.KeyName))));
        }
    }

    public static class Scripts
    {
        public static string Encode(Macro s)
        {
            s.Check(false);
            using(var buf=new MemoryStream()){
                using(var w=JsonReaderWriterFactory.CreateJsonWriter(buf,new UTF8Encoding(false),false,true,"  ")){
                    new DataContractJsonSerializer(typeof(Macro)).WriteObject(w,s); w.Flush();
                }
                return Encoding.UTF8.GetString(buf.ToArray());
            }
        }
        public static Macro Load(string file)
        {
            if(new FileInfo(file).Length>4*1024*1024)throw new InvalidDataException(Ui.T("脚本文件超过 4 MB。","The script is larger than 4 MB."));
            var data=Encoding.UTF8.GetBytes(File.ReadAllText(file,Encoding.UTF8));
            using(var buf=new MemoryStream(data)){
                var m=(Macro)new DataContractJsonSerializer(typeof(Macro)).ReadObject(buf);
                if(m==null)throw new InvalidDataException(Ui.T("没有读取到脚本。","The file contains no script."));
                m.Check(false); return m;
            }
        }
        public static void Write(string file,Macro s)
        {
            string json=Encode(s);
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(tmp,json,new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(tmp,file,null); else File.Move(tmp,file);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
    public static class Keys
    {
        public static readonly Dictionary<string,int> Map=new Dictionary<string,int>();
        public static readonly Dictionary<int,string> Names=new Dictionary<int,string>();
        static void Add(int vk,string key){Map.Add(key,vk);Names.Add(vk,key);}
        static Keys()
        {
            Add(162,"左 Ctrl");Add(163,"右 Ctrl");Add(160,"左 Shift");Add(161,"右 Shift");Add(164,"左 Alt");Add(165,"右 Alt");
            for(int c=65;c<=90;c++)Add(c,((char)c).ToString());
            for(int c=48;c<=57;c++)Add(c,((char)c).ToString());
            Add(32,"Space");Add(13,"Enter");Add(27,"Esc");Add(9,"Tab");Add(8,"Backspace");
            Add(37,"←");Add(38,"↑");Add(39,"→");Add(40,"↓");
            Add(33,"Page Up");Add(34,"Page Down");Add(35,"End");Add(36,"Home");Add(45,"Insert");Add(46,"Delete");
            Add(20,"Caps Lock");Add(144,"Num Lock");Add(145,"Scroll Lock");Add(19,"Pause");
            for(int n=1;n<=24;n++)if(n<8 || n>10)Add(111+n,"F"+n);
            for(int n=0;n<=9;n++)Add(96+n,"Num "+n);
            Add(106,"Num *");Add(107,"Num +");Add(109,"Num -");Add(110,"Num .");Add(111,"Num /");
            Add(186,";");Add(187,"=");Add(188,",");Add(189,"-");Add(190,".");Add(191,"/");Add(192,"~");
            Add(219,"[");Add(220,"\\");Add(221,"]");Add(222,"'");
            Add(1,"鼠标左键");Add(2,"鼠标右键");Add(4,"鼠标中键");Add(5,"鼠标侧键 1");Add(6,"鼠标侧键 2");
        }
        public static bool Mouse(int vk){return vk>0 && vk<7;}
        public static bool Reserved(int vk){return vk>=119 && vk<=121;}
    }

    public interface IRuntime
    {
        long Now {get;}
        void WaitUntil(long at);
        void CheckTarget();
        void Send(int vk,bool down);
    }

    public sealed class Recorder
    {
        public readonly List<Step> Steps=new List<Step>();
        readonly List<int> held=new List<int>();
        long previous=-1;
        public void Input(long at,int key,bool down)
        {
            if(!Keys.Names.ContainsKey(key) || down==held.Contains(key))return;
            if(down && Steps.Count+held.Count+2>Macro.Limit)throw new InvalidOperationException(Ui.T("已达到 10000 步，录制结束。","Recording stopped at the 10,000-step limit."));
            if(down)held.Add(key);else held.Remove(key);
            Steps.Add(new Step(previous<0?0:(int)Math.Min(86400000L,Math.Max(0,at-previous)),down?"Down":"Up",Keys.Names[key]));
            previous=at;
        }
        public void Finish(long at){while(held.Count!=0)Input(at,held[held.Count-1],false);}
    }

    public sealed class Player
    {
        readonly IRuntime runtime;
        readonly Random random;
        readonly List<int> held=new List<int>();
        readonly Action<int,int> progress;
        long end;
        public Player(IRuntime r,Action<int,int> report,int seed){runtime=r;random=new Random(seed);progress=report;}
        public int Offset(int gap,int radius)
        {
            if(radius==0 || gap==0)return gap;
            int d=Math.Min(gap-1,radius);
            return gap+random.Next(-d,d+1);
        }
        bool Wait(long at)
        {
            runtime.WaitUntil(Math.Min(at,end));
            runtime.CheckTarget();
            return runtime.Now<end;
        }
        void Change(int k,bool down)
        {
            if(down)held.Add(k);
            runtime.Send(k,down);
            if(!down)held.Remove(k);
        }
        public void Play(Macro m)
        {
            m.Check(true);
            int count=m.Mode=="Timed"?Int32.MaxValue:m.Mode=="Once"?1:m.Rounds;
            long zero=runtime.Now;
            end=m.Mode=="Timed"?zero+(long)m.DurationSec*1000:Int64.MaxValue;
            long due=zero;
            try{
                for(int round=1;round<=count;round++){
                    if(!Wait(due))return;
                    progress(round,0);
                    long start=runtime.Now;
                    int no=0;
                    foreach(var s in m.Steps){
                        long time=runtime.Now+Offset(s.DelayMs,m.JitterMs);
                        if(!Wait(time))return;
                        progress(round,++no);
                        if(s.Action=="Wait")continue;
                        int k=Keys.Map[s.Key];
                        Change(k,s.Action!="Up");
                        if(s.Action=="Tap"){
                            if(!Wait(runtime.Now+Offset(55,m.JitterMs)))return;
                            Change(k,false);
                        }
                    }
                    if(round==count)break;
                    // Keep starts anchored to the clock. A late round must never cause a catch-up burst.
                    if(m.PeriodMs>0){
                        int radius=Math.Min(m.JitterMs/2,m.PeriodMs/4);
                        long nominal=zero+(long)round*m.PeriodMs;
                        if(nominal>=end){Wait(end);return;}
                        due=nominal+random.Next(-radius,radius+1);
                        if(due<runtime.Now)due=runtime.Now+1;
                        if(start>nominal)zero=start-(long)(round-1)*m.PeriodMs;
                    }else due=Math.Max(runtime.Now,start+20);
                    if(due<=start)due=start+1;
                    progress(round,-1);
                }
            }finally{
                for(int i=held.Count-1;i>=0;i--){
                    try{runtime.Send(held[i],false);}catch{ }
                }
                held.Clear();
            }
        }
    }
}
