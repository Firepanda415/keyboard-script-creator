using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace KeyTempo
{
    public static class Native
    {
        [StructLayout(LayoutKind.Sequential)] struct Point{public int x,y;}
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point pt);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
        public static bool OverTarget(IntPtr target)
        {
            Point p;
            return GetCursorPos(out p) && GetAncestor(WindowFromPoint(p),2)==target;
        }
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hwnd,int index,int val);
        [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint tid);
        [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint vk,uint type,IntPtr layout);
        [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,INPUT[] inputs,int size);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint threadId,ref GuiInfo gui);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int max);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint period);
        [StructLayout(LayoutKind.Sequential)]struct GuiInfo{
            public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public int a,b,c,d;
        }
        [StructLayout(LayoutKind.Sequential)]struct INPUT{public uint type;public Packet data;}
        [StructLayout(LayoutKind.Explicit)]struct Packet{
            [FieldOffset(0)]public KInput keyboard;
            [FieldOffset(0)]public MInput mouse;
        }
        [StructLayout(LayoutKind.Sequential)]struct KInput{
            public ushort key,scan;public uint flags,time;public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)]struct MInput{
            public int dx,dy;public uint data,flags,time;public UIntPtr extra;
        }
        public static bool PasswordField(uint tid){
            GuiInfo g=new GuiInfo();g.size=Marshal.SizeOf(typeof(GuiInfo));
            if(!GetGUIThreadInfo(tid,ref g)||g.focus==IntPtr.Zero || (GetWindowLong(g.focus,-16)&0x20)==0)return false;
            var n=new System.Text.StringBuilder(100);
            GetClassName(g.focus,n,100);
            return n.ToString().IndexOf("Edit",StringComparison.OrdinalIgnoreCase)>=0;
        }
        public static bool Down(int vk){return (GetAsyncKeyState(vk)&0x8000)!=0;}
        public static bool IsHeldModifier(){
            return Down(16)||Down(17)||Down(18)||Down(91)||Down(92);
        }
        public static string ProcessOf(IntPtr h)
        {
            int id;GetWindowThreadProcessId(h,out id);
            if(id==0)return "";
            using(var p=Process.GetProcessById(id))return p.ProcessName;
        }
        public static void Inject(int vk,bool down,IntPtr layout)
        {
            INPUT x=new INPUT();
            if(Keys.Mouse(vk)){
                uint flag=vk==1?2u:vk==2?8u:vk==4?32u:128u;
                x.data.mouse.flags=down?flag:flag*2;
                if(vk==5||vk==6)x.data.mouse.data=(uint)(vk-4);
            }else{
                x.type=1;
                uint code=MapVirtualKeyEx((uint)vk,4,layout);
                uint flags=down?0u:2u;
                if(code==0||vk==19||vk>135&&vk<144)x.data.keyboard.key=(ushort)vk;
                else{
                    x.data.keyboard.scan=(ushort)(code&255u);
                    flags|=8;
                    if((code&0xFF00)==0xE000 || vk==144)flags|=1;
                }
                x.data.keyboard.flags=flags;
            }
            if(SendInput(1,new[]{x},Marshal.SizeOf(typeof(INPUT)))!=1)
                throw new InvalidOperationException(Ui.T("系统拒绝发送按键。请检查目标程序是否允许模拟输入，以及两个程序权限是否相同。","Windows blocked input. Check whether the app accepts simulated input and both programs have the same permissions."));
        }
    }

    sealed class WindowRuntime:IRuntime
    {
        readonly IntPtr target,layout;
        readonly uint threadID;
        readonly int pid;
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly ManualResetEvent stop;
        public WindowRuntime(IntPtr window,ManualResetEvent cancel)
        {
            target=window;stop=cancel;
            threadID=Native.GetWindowThreadProcessId(target,out pid);
            layout=Native.GetKeyboardLayout(threadID);
        }
        public long Now {get{return watch.ElapsedMilliseconds;}}
        public void CheckTarget()
        {
            if(stop.WaitOne(0)||Native.Down(121))throw new OperationCanceledException();
            int current;
            if(Native.GetForegroundWindow()!=target||Native.GetWindowThreadProcessId(target,out current)!=threadID||current!=pid)
                throw new InvalidOperationException(Ui.T("目标窗口已切换，已停止。","Stopped because the active window changed."));
            if(Native.Down(91)||Native.Down(92)||Native.PasswordField(threadID))throw new InvalidOperationException(Ui.T("检测到系统键或密码框，已停止。","Stopped on a Windows key or password field."));
        }
        public void WaitUntil(long due)
        {
            while(true){
                CheckTarget();
                long wait=due-Now;
                if(wait<=0)return;
                if(stop.WaitOne((int)Math.Min(12L,wait)))throw new OperationCanceledException();
            }
        }
        public void Send(int vk,bool down){
            if(down){
                CheckTarget();
                if(Keys.Mouse(vk)&&!Native.OverTarget(target))throw new InvalidOperationException(Ui.T("鼠标指针在目标窗口外，已停止点击。","Stopped before clicking outside the target window."));
            }
            Native.Inject(vk,down,layout);
        }
        public bool[] InitialKeys(bool mouse)
        {
            // Snapshot before the worker starts so a new press during startup counts.
            bool[] held=new bool[256];
            foreach(int k in Keys.Map.Values)if(mouse||!Keys.Mouse(k))held[k]=Native.Down(k);
            return held;
        }
        public void Record(Recorder capture,bool mouse,bool[] old,Action<int> report)
        {
            int[] codes=new int[Keys.Map.Count];
            Keys.Map.Values.CopyTo(codes,0);
            try{
                while(true){
                    CheckTarget();
                    long at=Now;
                    int count=capture.Steps.Count;
                    foreach(int key in codes){
                        if(!mouse && Keys.Mouse(key))continue;
                        bool next=Native.Down(key);
                        if(next==old[key])continue;
                        old[key]=next;
                        CheckTarget();
                        if(next && Keys.Mouse(key) && !Native.OverTarget(target))
                            throw new InvalidOperationException(Ui.T("鼠标指针在目标窗口外，已停止录制。","Stopped recording a click outside the target window."));
                        capture.Input(at,key,next);
                    }
                    if(count!=capture.Steps.Count)report(capture.Steps.Count);
                    if(stop.WaitOne(3))break;
                }
            }finally{capture.Finish(Now);}
        }
    }
}
