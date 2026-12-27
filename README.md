# KeyTempo

[简体中文](#简体中文) · [English](#english) · [下载 / Download KeyTempo.exe](https://github.com/Firepanda415/keyboard-script-creator/releases/latest/download/KeyTempo.exe)

## 简体中文

KeyTempo 是一个 Windows 键鼠录制工具。录一次操作，就可以逐步修改按键、点击和等待时间，再按时长、按次数或只回放一次。

### 下载与试用

1. 在装有 .NET Framework 4.8 或更高版本的 Windows x64 电脑上，[下载 KeyTempo.exe](https://github.com/Firepanda415/keyboard-script-creator/releases/latest/download/KeyTempo.exe)，放进一个有写入权限的文件夹，双击运行。
2. 首次启动时，中文 Windows 默认显示简体中文，其他语言默认显示英文。点击右上角的 **简体中文** 或 **English** 即可切换。软件会记住选择。
3. 在左侧选中 **Demo**，打开右下角的 **练习窗口**。把鼠标指针放在深色区域，按 `F9`。你会看到 `E`、左键、右键依次出现，共三轮。按 `F10` 可以随时停止。

如果升级前已有 `Scripts` 文件夹，软件会保留原来的内容。找不到 Demo 时，可以下载 [Demo.json](examples/Demo.json)，再用 `Ctrl+O` 打开。

![中文版界面显示 Demo 的三个动作和三轮回放设置](docs/Demo-zh.png)

### 录制与回放

| 操作 | 方法 |
| --- | --- |
| 录制 | 点击 **新建脚本**，切到目标窗口，按 `F8` 开始，再按 `F8` 结束。录制时请避开密码和私人消息。 |
| 编辑 | 双击动作修改执行前的等待时间。用 **按下** 和 **松开** 组合出长按或组合键。也可以直接添加左键、右键和等待。 |
| 保存 | 在主窗口按 `Ctrl+S` 保存独立的 JSON 文件。按 `Ctrl+O` 打开脚本，或把文件拖进主窗口。 |
| 试跑 | 点击 **单次试跑**，在 3 秒内切到目标窗口。只运行一轮，保留原有循环设置。 |
| 运行 | 在目标窗口按 `F9` 开始回放，再按一次停止。按 `F10` 也能停止录制、回放或倒计时。 |

录制会绑定目标程序。切换窗口会停止录制或回放。KeyTempo 默认录制鼠标左键、右键、中键和两个侧键。回放时点击的是**指针当前位置**，不会重现移动轨迹。如果下一次点击将落在目标窗口外，回放会停止。

**新脚本默认运行 4 小时**，每轮预定的开始时间相隔 60 秒，最多 240 轮。点击 **每分钟一次 · 4 小时** 只会恢复这两个设置和按时长模式。切换到目标窗口按 `F9` 才开始第一轮。如果一轮超过 60 秒，下一轮会等这轮结束后再开始。到时会停止并松开按键和鼠标按钮。将 **每轮起点间隔** 设为 `0` 可连续运行。

**随机偏移** 默认开启，幅度为 ±20 毫秒。它影响动作间隔、轻按时长和相邻两轮的开始间隔。零等待保持为零，较短的等待会缩小偏移范围。文件中的原始时间保持不变。

### 换电脑或升级

KeyTempo 首次创建同目录的 `Scripts` 文件夹时会放入 `Demo.json`。换电脑时下载新版程序，再把自己的 JSON 文件复制到新电脑的 `Scripts` 文件夹。升级前先保存并关闭程序，替换 `KeyTempo.exe` 即可。

### 从源码编译

在 Windows x64 上使用 PowerShell 和 .NET Framework 4.8 或更高版本。安装 Git 后运行以下命令。若已下载并解压源码，直接在项目根目录执行最后一行。

```powershell
git clone https://github.com/Firepanda415/keyboard-script-creator.git
Set-Location -LiteralPath .\keyboard-script-creator
powershell.exe -NoProfile -File .\build.ps1 -Test
```

`build.ps1` 使用 Windows 自带的 C# 编译器和 WPF。测试通过后，项目根目录会生成 `KeyTempo.exe`。只编译时去掉 `-Test`。重新编译前请关闭该目录下正在运行的 KeyTempo。

## English

KeyTempo records keystrokes and mouse clicks on Windows. Edit individual steps and delays, then play the sequence once, repeat it a set number of times, or set a time limit.

### Download and try the demo

1. On Windows x64 with .NET Framework 4.8 or later, [download KeyTempo.exe](https://github.com/Firepanda415/keyboard-script-creator/releases/latest/download/KeyTempo.exe). Save it in a folder you can write to and double-click it.
2. KeyTempo starts in Simplified Chinese if your Windows display language is Chinese. Otherwise it starts in English. Use **English** or **简体中文** at the top right to switch. KeyTempo remembers your choice.
3. Select **Demo** in the library and open **Practice** at the bottom right. Keep the pointer over the dark area and press `F9`. You should see `E`, a left click and a right click in that order, repeated three times. Press `F10` to stop at any time.

If you already have a `Scripts` folder, KeyTempo leaves its contents alone. If Demo is missing, download [Demo.json](examples/Demo.json) and open it with `Ctrl+O`.

![English interface showing the three steps in Demo and a repeat count of three](docs/Demo-en.png)

### Record and play

| Task | How to do it |
| --- | --- |
| Record | Select **New script**, switch to the target window and press `F8`. Press `F8` again to finish. Avoid typing passwords or private messages while recording. |
| Edit | Double-click a step to change its delay. Pair **Press** and **Release** for holds or key combinations. You can also add left clicks, right clicks and waits directly. |
| Save | Press `Ctrl+S` in the main window to save a separate JSON file. Open a script with `Ctrl+O` or drag the file into the window. |
| Test | Select **Test once** and switch to the target window within 3 seconds. The sequence runs once without changing your repeat settings. |
| Play | Press `F9` in the target window to play with the current settings. Press it again to stop. `F10` stops recording, playback or the countdown. |

Recording binds the script to the target app. Switching windows stops recording or playback. By default, KeyTempo records the left, right, middle and two side buttons. Clicks use the **current pointer position** during playback. KeyTempo does not replay pointer movement. Playback stops before a click outside the target window.

**New scripts default to 4 hours of playback**, with round starts scheduled 60 seconds apart for up to 240 rounds. **Every minute for 4 hours** restores these settings and Timed mode. Press `F9` in the target window to start the first round. If a round takes longer than 60 seconds, the next one waits for it to finish. When time runs out, KeyTempo stops and releases held keys and buttons. Set **Start interval** to `0` for continuous playback.

**Random offset** defaults to ±20 ms. It varies step delays, tap lengths and the time between round starts. Zero delays stay at zero. Short delays use a smaller range. The original times in the file stay unchanged.

### Move or update

KeyTempo adds `Demo.json` when it creates the `Scripts` folder next to the executable. To move to another PC, download the app and copy your JSON files into the new `Scripts` folder. To update, save your work, close the app and replace `KeyTempo.exe`.

### Build from source

Use PowerShell on Windows x64 with .NET Framework 4.8 or later. With Git installed, run the commands below. If you already extracted the source archive, run just the last command from the project root.

```powershell
git clone https://github.com/Firepanda415/keyboard-script-creator.git
Set-Location -LiteralPath .\keyboard-script-creator
powershell.exe -NoProfile -File .\build.ps1 -Test
```

The build script uses the Windows C# compiler and WPF. After the tests pass, the executable is available as `KeyTempo.exe` in the project root. Omit `-Test` to build without tests. Close the copy running from that folder before rebuilding.
