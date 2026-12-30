using System;
using System.IO;
using System.Globalization;
using System.Windows;

namespace KeyTempo
{
    internal static class Ui
    {
        internal static bool English;
        internal static string PreferencePath=Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeyTempo","language.txt");

        internal static void Load()
        {
            English=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
            try{
                if(!File.Exists(PreferencePath))return;
                string code=File.ReadAllText(PreferencePath).Trim();
                if(code=="en"||code=="zh")English=code=="en";
            }catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
        internal static void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferencePath));
            File.WriteAllText(PreferencePath,English?"en":"zh");
        }
        internal static string T(string zh,string en){return English?en:zh;}
        internal static string F(string zh,string en,params object[] args){return String.Format(T(zh,en),args);}
        internal static string Steps(int n){return F("{0} 步",n==1?"{0} step":"{0} steps",n);}
        internal static string Rounds(int n){return F("{0} 次",n==1?"{0} round":"{0} rounds",n);}
        internal static string DefaultName {get{return T("新脚本","New script");}}
        internal static string KeyName(string id)
        {
            // Version 1 scripts use the original key names as identifiers in both languages.
            if(!English)return id;
            switch(id){
                case "左 Ctrl":return "Left Ctrl";
                case "右 Ctrl":return "Right Ctrl";
                case "左 Alt":return "Left Alt";
                case "右 Alt":return "Right Alt";
                case "左 Shift":return "Left Shift";
                case "右 Shift":return "Right Shift";
                case "鼠标左键":return "Left mouse";
                case "鼠标右键":return "Right mouse";
                case "鼠标中键":return "Middle mouse";
                case "鼠标侧键 1":return "Mouse X1";
                case "鼠标侧键 2":return "Mouse X2";
                default:return id;
            }
        }
        internal static void Apply(Window window)
        {
            var r=window.Resources;
            r["TextNew"]=T("＋  新建脚本","+  New script");
            r["TextLibrary"]=T("常用脚本","Scripts");
            r["TextQueue"]=T("任务队列","Queue");
            r["TextQueuePlay"]=T("▶  运行队列  F9","▶  Run queue  F9");
            r["TextPin"]=T("置顶","Pin to top");
            r["TextUnpinScript"]=T("取消置顶","Unpin script");
            r["TextDrag"]=T("上下拖动排序，也可拖到任务队列","Drag to reorder or drop on Queue");
            r["TextDrop"]=T("把左边的脚本拖到这里","Drag a script here from the left");
            r["TextQueueTip"]=T("拖入或点击常用脚本添加任务。上下拖动调整顺序，同一脚本可添加多次。","Drag or click scripts on the left to add tasks. Drag to reorder. You can repeat a script.");
            r["TextQueueHint"]=T("每项使用文件中已保存的时长或次数，完成后自动运行下一项。","Each task uses its saved duration or count, then the next task starts automatically.");
            r["TextQueueClear"]=T("清空队列","Clear queue");
            r["TextQueueOpen"]=T("打开队列…","Open queue…");
            r["TextQueueSave"]=T("保存队列…","Save queue…");
            r["TextQueuePacked"]=T("打包完整脚本","Pack scripts");
            r["TextQueueLinked"]=T("仅保存路径","Save paths only");
            r["TextQueueFormat"]=T("打包完整脚本可单文件迁移。仅保存路径会在回放时读取原脚本。","Pack scripts for a portable file. Save paths only to read the original scripts at playback.");
            r["TextQueueRemove"]=T("移出队列","Remove task");
            r["TextQueueAdd"]=T("加入任务队列","Add to queue");
            r["TextQueueEnter"]=T("Enter   添加选中的脚本","Enter   Add selected script");
            r["TextQueueFoot"]=T("本机自动记住队列。Ctrl+S 另存队列文件，Ctrl+O 打开。F10 停止整个队列。","The current queue is remembered locally. Ctrl+S saves a copy. Ctrl+O opens a queue. F10 stops it.");
            r["TextEmptyLibrary"]=T("打开或保存的脚本会列在这里","Open or save a script to add it here.");
            r["TextRemoveLibrary"]=T("从脚本库移除，保留原文件","Remove from library and keep the file");
            r["TextOpen"]=T("打开脚本…","Open script…");
            r["TextFolder"]=T("打开脚本目录","Open scripts folder");
            r["TextF8"]=T("F8   录制 / 结束录制","F8   Start / stop recording");
            r["TextF9"]=T("F9   开始回放","F9   Start / stop playback");
            r["TextF10"]=T("F10  紧急停止","F10  Emergency stop");
            r["TextSaveAs"]=T("另存为…","Save as…");
            r["TextSave"]=T("保存","Save");
            r["TextDirty"]=T("未保存","Unsaved changes");
            r["TextName"]=T("点击修改脚本名称","Click to rename this script");
            r["TextRec"]=T("●  录制  F8","●  Record  F8");
            r["TextPlay"]=T("▶  运行  F9","▶  Play  F9");
            r["TextStop"]=T("■  停止  F10","■  Stop  F10");
            r["TextPreset"]=T("每分钟一次 · 4 小时","Every minute for 4 hours");
            r["TextTrial"]=T("单次试跑","Test once");
            r["TextTrialTip"]=T("临时只回放一次，不修改循环设置","Run one round without changing the playback settings.");
            r["TextOptions"]=T("运行设置","Playback settings");
            r["TextMode"]=T("回放模式","Mode");
            r["TextDuration"]=T("按时长","Timed");
            r["TextCount"]=T("按次数","Repeat");
            r["TextOnce"]=T("仅一次","Once");
            r["TextTimeTip"]=T("例如 01:30:00 代表 1 小时 30 分钟","Enter 01:30:00 for 1 hour and 30 minutes.");
            r["TextPeriod"]=T("每轮起点间隔（秒）","Start interval (s)");
            r["TextPeriodTip"]=T("相邻两轮的开始时间间隔。0 表示连续运行，支持小数。","Time between the starts of two rounds. Enter 0 for continuous playback. Decimals are allowed.");
            r["TextJitter"]=T("随机偏移（毫秒）","Random offset (ms)");
            r["TextJitterTip"]=T("独立调整步骤延迟和循环起点。不会变更脚本原值。","Vary the step delays and round starts during playback. Saved times stay unchanged.");
            r["TextVary"]=T("启用  ±","Vary by ±");
            r["TextVaryTip"]=T("例如 20 表示在原等待时间附近浮动，最少保留 1 毫秒","20 varies a delay by up to 20 ms. Positive delays stay at least 1 ms.");
            r["TextMouse"]=T("录制鼠标按键","Record mouse buttons");
            r["TextMouseTip"]=T("支持左、右、中、两个侧键。点击发生在回放时的指针位置。","Record the left, right, middle and two side buttons. Clicks use the current pointer position.");
            r["TextTarget"]=T("目标程序","Target");
            r["TextUnpin"]=T("解除绑定","Unbind");
            r["TextFocus"]=T("切换窗口即停止","Stops on window change");
            r["TextAdd"]=T("＋ 添加按键","+ Key");
            r["TextLeft"]=T("＋ 左键","+ Left click");
            r["TextRight"]=T("＋ 右键","+ Right click");
            r["TextLeftTip"]=T("添加一次鼠标左键点击，回放时点击当前指针位置","Left-click at the current pointer position during playback.");
            r["TextRightTip"]=T("添加一次鼠标右键点击，回放时点击当前指针位置","Right-click at the current pointer position during playback.");
            r["TextWait"]=T("插入等待","Add wait");
            r["TextSteps"]=T("动作序列","Sequence");
            r["TextEmpty"]=T("还没有动作","No steps yet");
            r["TextStart"]=T("在目标窗口按 F8 开始，再按 F8 结束。也可以手动添加按键和鼠标点击。","Press F8 in the target window to start and stop recording, or add steps here.");
            r["TextUndo"]=T("撤销","Undo");
            r["TextUndoTip"]=T("撤销上次编辑或重录","Undo the last edit or recording");
            r["TextClear"]=T("清空","Clear");
            r["TextEdit"]=T("编辑","Edit");
            r["TextCopy"]=T("复制","Duplicate");
            r["TextUp"]=T("上移","Move up");
            r["TextDown"]=T("下移","Move down");
            r["TextDelete"]=T("删除","Delete");
            r["TextPractice"]=T("练习窗口","Practice");
            r["TextFoot"]=T("双击动作可编辑。录制只在手动开始后生效，请避开密码和聊天输入框。","Double-click a step to edit it. Avoid passwords and private messages while recording.");
            r["TextBefore"]=T("执行前等待","Delay before step");
            r["TextUnits"]=T("毫秒","ms");
            r["TextPick"]=T("按键识别","Detect key");
            r["TextCancel"]=T("取消","Cancel");
            r["TextOK"]=T("确定","OK");
            r["TextSwitch"]=T("English","简体中文");
            r["TextSwitchTip"]=T("切换语言并记住选择","Switch language and remember this choice");
        }
    }
}
