# KeyTempo

[下载 / Download KeyTempo.exe](https://github.com/Firepanda415/keyboard-script-creator/releases/latest/download/KeyTempo.exe) · [简体中文](#简体中文) · [English](#english) · [Releases](https://github.com/Firepanda415/keyboard-script-creator/releases) · [MITNC-1.0](LICENSE)

## 简体中文

KeyTempo 是 Windows 键鼠录制工具。你可以编辑每次按键、点击和等待时间，把常用脚本置顶，或将多个脚本排成队列，按顺序自动回放。

### 下载与试用

1. 在装有 .NET Framework 4.8 或更高版本的 Windows x64 电脑上，[下载 KeyTempo.exe](https://github.com/Firepanda415/keyboard-script-creator/releases/latest/download/KeyTempo.exe)，放进一个有写入权限的文件夹，双击运行。
2. 首次启动时，中文 Windows 默认显示简体中文，其他语言默认显示英文。点击右上角的 **简体中文** 或 **English** 即可切换。软件会记住选择。
3. 在 **常用脚本** 中选择 **Demo**，打开右下角的 **练习窗口**。把鼠标指针放在深色区域，按 `F9`。你会看到 `E`、左键、右键依次出现，共三轮。按 `F10` 可以随时停止。

KeyTempo 首次创建程序旁的 `Scripts` 文件夹时会放入示例。若已有这个文件夹，找不到 Demo 时可下载 [Demo.json](examples/Demo.json)，再按 `Ctrl+O` 打开。

![常用脚本中的 Demo，右侧显示 E、鼠标左键和右键三个动作](docs/Demo-zh.png)

### 常用脚本

- **添加**　打开、拖入或保存 JSON 文件后，脚本会出现在左栏。如果脚本保存在其他文件夹，KeyTempo 会直接使用原文件。鼠标悬停在脚本名上可以查看文件路径。
- **置顶与排序**　点 `☆` 置顶，点 `★` 取消置顶。上下拖动可以手动排序，拖进或拖出置顶区也会改变星标。手动排好后，重新打开脚本会保持顺序。
- **移除**　左栏的 `×` 只移除常用脚本记录。原文件、正在编辑的内容和已加入队列的任务都会保留。重新打开文件即可加回。

### 任务队列

1. 在 **常用脚本** 中按 `Ctrl+S` 保存修改。把脚本拖到 **任务队列** 标签上。进入队列后，点击左侧脚本即可追加任务，也可以把脚本拖到右侧的指定位置。
2. 同一脚本可以添加多次。拖动任务或用 `↑`、`↓` 调整顺序。右侧的 `×` 只移除这一项。
3. 保持 **任务队列** 标签选中，切到目标窗口按 `F9`。每个任务按自己保存的时长或次数运行，完成后自动接续下一项。按 `F10` 或切换窗口会停止整个队列。

按 `F9` 后，KeyTempo 会从磁盘读取每个脚本，并检查所有任务的目标程序。整条队列在**同一个目标窗口**中执行。如果文件缺失、脚本无效或绑定的程序与当前窗口不符，队列不会启动。切回 **常用脚本** 后，`F9` 只回放当前脚本。

![三个任务依次按住 E 一秒、右击两次、按一次空格。左栏的金色星标表示置顶](docs/Queue-zh.png)

### 录制与回放

| 操作 | 方法 |
| --- | --- |
| 录制 | 点击 **新建脚本**，切到目标窗口，按 `F8` 开始，再按 `F8` 结束。录制时请避开密码和私人消息。 |
| 编辑 | 双击动作修改执行前的等待时间。用 **按下** 和 **松开** 组合出长按或组合键。也可以直接添加左键、右键和等待。 |
| 保存 | 在主窗口按 `Ctrl+S` 保存独立的 JSON 文件。按 `Ctrl+O` 打开脚本，或把文件拖进主窗口。 |
| 试跑 | 点击 **单次试跑**，在 3 秒内切到目标窗口。只运行一轮，保留原有循环设置。 |
| 回放与停止 | 在目标窗口按 `F9` 开始回放，再按一次停止。按 `F10` 也能停止录制、回放或倒计时。 |

录制会绑定目标程序。切换窗口会停止录制或回放。KeyTempo 默认录制鼠标左键、右键、中键和两个侧键。回放时点击的是**指针当前位置**，不会重现移动轨迹。如果下一次点击将落在目标窗口外，回放会停止。

**新脚本默认运行 4 小时**，每轮预定的开始时间相隔 60 秒，最多 240 轮。点击 **每分钟一次 · 4 小时** 只会恢复这两个设置和按时长模式。在目标窗口按 `F9`，或点击 **运行** 并在 3 秒内切换窗口，才能开始回放。如果一轮超过 60 秒，下一轮会等这轮结束后再开始。到时会停止并松开按键和鼠标按钮。将 **每轮起点间隔** 设为 `0` 可连续运行。

**随机偏移** 默认开启，幅度为 ±20 毫秒。它影响动作间隔、轻按时长和相邻两轮的开始间隔。零等待保持为零，较短的等待会缩小偏移范围。文件中的原始时间保持不变。

### 升级与换电脑

升级时先保存并关闭 KeyTempo，保留脚本文件，替换 `KeyTempo.exe`。1.0 和 1.1 版 JSON 脚本可直接打开。

常用脚本路径、星标、排序和队列自动保存在当前 Windows 账户的 `%LOCALAPPDATA%\KeyTempo\library-v1.dat`。脚本的具体动作仍保存在各自的 JSON 文件里。换电脑时请复制原始 JSON 文件，包括保存在 `Scripts` 以外的文件。如果路径变了，请重新打开脚本，并在队列中替换旧路径对应的任务。

### 从源码编译

在 Windows x64 上使用 PowerShell 和 .NET Framework 4.8 或更高版本。安装 Git 后运行以下命令。若已下载并解压源码，直接在项目根目录执行最后一行。

```powershell
git clone https://github.com/Firepanda415/keyboard-script-creator.git
Set-Location -LiteralPath .\keyboard-script-creator
powershell.exe -NoProfile -File .\build.ps1 -Test
```

`build.ps1` 使用 Windows 自带的 C# 编译器和 WPF。测试通过后，项目根目录会生成 `KeyTempo.exe`。只编译时去掉 `-Test`。重新编译前请关闭该目录下正在运行的 KeyTempo。

### 许可证

KeyTempo 使用 [MIT + NO CLAUDE License（MITNC-1.0）](LICENSE)。`KeyTempo.exe` 内含许可证全文。

## English

KeyTempo records keystrokes and mouse clicks on Windows. Edit each step and delay, pin the scripts you use most, or queue several scripts to play in order.

### Download and try the demo

1. On Windows x64 with .NET Framework 4.8 or later, [download KeyTempo.exe](https://github.com/Firepanda415/keyboard-script-creator/releases/latest/download/KeyTempo.exe). Save it in a folder you can write to and double-click it.
2. KeyTempo starts in Simplified Chinese if your Windows display language is Chinese. Otherwise it starts in English. Use **English** or **简体中文** at the top right to switch. KeyTempo remembers your choice.
3. Under **Scripts**, select **Demo** and open **Practice** at the bottom right. Keep the pointer over the dark area and press `F9`. You should see `E`, a left click and a right click in that order, repeated three times. Press `F10` to stop at any time.

KeyTempo adds the demo when it creates the `Scripts` folder next to the executable. If that folder already exists and the demo is missing, download [Demo.json](examples/Demo.json) and open it with `Ctrl+O`.

![The Scripts tab with Demo selected and three steps for E, a left click and a right click](docs/Demo-en.png)

### Manage scripts

- **Add a script.** Open a JSON file, drag it into KeyTempo or save a new script. The sidebar links to the original file in its current folder. Hover over its name to see the path.
- **Pin and reorder.** Select `☆` to pin a script or `★` to unpin it. Drag to reorder scripts. Moving a script into or out of the pinned group changes its star. Once you arrange scripts manually, reopening one keeps it in place.
- **Remove a shortcut.** The `×` in the sidebar removes the entry. Your file, unsaved edits and queued tasks stay intact. Reopen the file to add it back.

### Run a queue

1. Press `Ctrl+S` in **Scripts** to save your edits. Drag a script onto the **Queue** tab. Once there, click a script on the left to append it or drag it to a specific position on the right.
2. You can add the same script more than once. Drag tasks or use `↑` and `↓` to reorder them. The `×` on the right removes just that task.
3. Leave **Queue** selected, switch to the target window and press `F9`. Each task runs for its saved duration or repeat count, then the next starts automatically. Pressing `F10` or switching windows stops the entire queue.

Before playback starts, KeyTempo reads the saved files and checks the target apps. The whole queue runs in the **same target window**. A missing file, an invalid script or a binding to a different app prevents the queue from starting. Switch back to **Scripts** to play just the current script with `F9`.

![A queue that holds E for one second, right-clicks twice and taps Space. A gold star marks a pinned script](docs/Queue-en.png)

### Record and play

| Task | How to do it |
| --- | --- |
| Record | Select **New script**, switch to the target window and press `F8`. Press `F8` again to finish. Avoid typing passwords or private messages while recording. |
| Edit | Double-click a step to change its delay. Pair **Press** and **Release** for holds or key combinations. You can also add left clicks, right clicks and waits directly. |
| Save | Press `Ctrl+S` in the main window to save a separate JSON file. Open a script with `Ctrl+O` or drag the file into the window. |
| Test | Select **Test once** and switch to the target window within 3 seconds. The sequence runs once without changing your repeat settings. |
| Play and stop | Press `F9` in the target window to start playback. Press it again to stop. `F10` stops recording, playback or the countdown. |

Recording binds the script to the target app. Switching windows stops recording or playback. By default, KeyTempo records the left, right, middle and two side buttons. Clicks use the **current pointer position** during playback. KeyTempo does not replay pointer movement. Playback stops before a click outside the target window.

**New scripts default to 4 hours of playback**, with round starts scheduled 60 seconds apart for up to 240 rounds. **Every minute for 4 hours** restores these settings and Timed mode. Press `F9` in the target window to start, or click **Play** and switch windows within 3 seconds. If a round takes longer than 60 seconds, the next one waits for it to finish. When time runs out, KeyTempo stops and releases held keys and buttons. Set **Start interval** to `0` for continuous playback.

**Random offset** defaults to ±20 ms. It varies step delays, tap lengths and the time between round starts. Zero delays stay at zero. Short delays use a smaller range. The original times in the file stay unchanged.

### Update or move to another PC

Save your work, close KeyTempo and replace `KeyTempo.exe`. Keep your scripts in place. KeyTempo can open JSON scripts from versions 1.0 and 1.1.

KeyTempo saves script paths, pins, ordering and the queue in `%LOCALAPPDATA%\KeyTempo\library-v1.dat` for your Windows account. The steps for each script stay in its JSON file. When moving to another PC, copy the original JSON files, including any outside `Scripts`. If paths change, reopen the scripts and replace the affected queue entries.

### Build from source

Use PowerShell on Windows x64 with .NET Framework 4.8 or later. With Git installed, run the commands below. If you already extracted the source archive, run just the last command from the project root.

```powershell
git clone https://github.com/Firepanda415/keyboard-script-creator.git
Set-Location -LiteralPath .\keyboard-script-creator
powershell.exe -NoProfile -File .\build.ps1 -Test
```

The build script uses the Windows C# compiler and WPF. After the tests pass, the executable is available as `KeyTempo.exe` in the project root. Omit `-Test` to build without tests. Close the copy running from that folder before rebuilding.

### License

KeyTempo uses the [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE). The full license is embedded in `KeyTempo.exe`.
