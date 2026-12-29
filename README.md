# 坤坤鼠标 · KunKunCursor

在 Windows 桌面上养一只会拍球的小鸡。鼠标向左，它就往左跑。按下左键，篮球正好落在指针尖上。

**[下载 Windows 版（约 2 MB）](https://github.com/mahaowdhh-crypto/KunKunCursor/releases/latest/download/KunKunCursor.exe)**　·　[查看所有版本](https://github.com/mahaowdhh-crypto/KunKunCursor/releases)

适用于 Windows 10 / 11，需 .NET Framework 4.8。单文件运行，无需安装。此仓库提供程序下载和使用说明。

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

- 下载 [Releases](https://github.com/mahaowdhh-crypto/KunKunCursor/releases/latest) 中的 **KunKunCursor.exe**。GitHub 自动生成的 Source code 压缩包不包含可执行程序。
- 当前版本未做 Windows 代码签名。下载后可在文件所在目录打开 PowerShell，运行 `Get-FileHash .\KunKunCursor.exe -Algorithm SHA256`，与对应版本的 `SHA256SUMS.txt` 核对。
- 程序默认不启用，不设置开机启动，不保存点击记录。启用时会多出一个同名进程，用于在主程序退出后恢复指针。
- 若两个进程都被强制结束，导致指针未恢复，可按 `Win + R`，输入 `main.cpl`，在“指针”选项卡重新应用原方案。
