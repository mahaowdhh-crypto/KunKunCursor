# 坤坤鼠标 · KunKunCursor

在 Windows 桌面上养一只会拍球的小鸡。鼠标向左，它就往左跑。按下左键，篮球正好落在指针尖上。

**[下载 Windows 版（约 2 MB）](https://github.com/mahaowdhh-crypto/KunKunCursor/releases/latest/download/KunKunCursor.exe)**　·　[下载源码 ZIP](https://github.com/mahaowdhh-crypto/KunKunCursor/archive/refs/heads/main.zip)　·　[查看所有版本](https://github.com/mahaowdhh-crypto/KunKunCursor/releases)

适用于 Windows 10 / 11，需 .NET Framework 4.8。单文件运行，无需安装。可在 [src](src/) 查看 C# 源码和界面文件。

![坤坤鼠标左右跑动和拍球演示](preview.gif)

## 开始使用

1. 双击 `KunKunCursor.exe`，先在橙色球场里移动鼠标试跑。左键试拍，右键试听。
2. 选择光标大小，分别设置左右键音效。点击 **启用桌面光标** 后，角色会跟随指针。在链接和文本框上，系统仍显示手形和文字指针。
3. 点减号可把窗口收进系统托盘。点击托盘里的篮球图标可重新打开面板。
4. 点 **停用并恢复指针** 可暂停效果。关闭窗口会退出程序并恢复原指针。

## 自定义

- **换图** 支持 PNG、JPG 和 GIF。静态图片保持原样，动图在左键按下时播放一遍。选 **恢复内置** 可找回跑步和拍球动画。
- **点击音效** 可选鸡叫声、三段加速变声语音或静音。也可以选用本地 MP3、WAV、M4A、AAC 或 MP4 的声音。右键菜单照常使用。
- 更换或删除自选音频文件后，请重新选择。声音设置保存在 `%LOCALAPPDATA%\DunkCursor\sounds.txt`。

## 下载与运行说明

- 下载 [Releases](https://github.com/mahaowdhh-crypto/KunKunCursor/releases/latest) 中的 **KunKunCursor.exe**。直接运行只需下载这个文件。
- 当前版本未做 Windows 代码签名。下载后可在文件所在目录打开 PowerShell，运行 `Get-FileHash .\KunKunCursor.exe -Algorithm SHA256`，与对应版本的 `SHA256SUMS.txt` 核对。
- 程序默认不启用，不设置开机启动，不保存点击记录。启用时会多出一个同名进程，用于在主程序退出后恢复指针。
- 若两个进程都被强制结束，导致指针未恢复，可按 `Win + R`，输入 `main.cpl`，在“指针”选项卡重新应用原方案。

## 从源码构建

在 64 位 Windows 10 / 11 上安装 .NET Framework 4.8 后，解压上方的源码 ZIP，或用 Git 克隆仓库。在含有 `build.ps1` 的目录中打开 PowerShell，运行下面的命令。

```powershell
powershell.exe -NoProfile -File .\build.ps1
```

脚本调用系统的 C# 编译器，在当前目录生成 `坤坤鼠标.exe`。图片和声音会一并嵌入，无需下载 NuGet 包。想保留当前的 EXE，可以在命令末尾加 `-Stage`，将结果输出到 `build\`。

### 代码和资源

- [App.cs](src/App.cs) 和 [Main.xaml](src/Main.xaml) 负责设置面板、预览和托盘菜单。
- [Animation.cs](src/Animation.cs) 控制跑步方向和拍球时序。[Desktop.cs](src/Desktop.cs)、[Overlay.cs](src/Overlay.cs) 和 [Pointer.cs](src/Pointer.cs) 负责鼠标输入、透明图层和指针恢复。
- [Sounds.cs](src/Sounds.cs) 管理左右键声音，[CustomArt.cs](src/CustomArt.cs) 读取自选图片。
- [assets](assets/) 包含编译所需的图标、动画帧和四段音效。若要从透明头像重绘动作，使用 `-Render` 运行 [Render.cs](tools/Render.cs)。这会覆盖 `assets/chick.png` 和 `assets/run.png`，普通编译可直接使用现有文件。

### 测试

先停用正在运行的桌面光标，再在仓库根目录运行以下命令。第一条会编译程序并执行图片导入、图层、面板和模拟操作四组测试。第二条检查 EXE 中的四段音效。

```powershell
powershell.exe -NoProfile -File .\build.ps1 -Stage -Test
powershell.exe -NoProfile -File .\tests\CheckEmbedded.ps1 -Exe .\build\坤坤鼠标.exe
```

装有 Python 3 时，还可以运行 `python .\tests\check_assets.py` 检查动画帧、篮球落点和音频格式，无需第三方 Python 包。
