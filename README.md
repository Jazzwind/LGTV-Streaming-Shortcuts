# LGTV Streaming Shortcuts

[English](README.en.md) · 简体中文

用 Moonlight 串流 Windows 桌面时，可以只看平板，也可以把平板当触控板，让电视一起显示。两个快捷命令通过 [LG TV Companion](https://github.com/JPersson77/LGTVCompanion) 控制 LG webOS 电视，无需退出串流。

## 快速使用

1. 在 Windows 上安装 LG TV Companion，完成电视配对并确认它能控制电视。先确认要操作的是程序设备列表里的第一台电视（`Device1`）。
2. [下载 ZIP](https://github.com/Jazzwind/LGTV-Streaming-Shortcuts/archive/refs/heads/main.zip)，完整解压到 Windows 电脑。
3. 连接 Moonlight 的桌面串流。确认平板画面稳定、电视正在显示这台电脑，再从串流桌面双击需要的文件。

| 你想做什么 | 双击文件 | 效果 |
| --- | --- | --- |
| 看电视画面，用平板操作鼠标 | **1-TV-Show.cmd** | 恢复电视画面，也可能唤醒待机电视 |
| 只看平板，让房间里的电视变黑 | **2-TV-Blank.cmd** | 熄灭电视面板，保留电视运行，可能同时静音 |

**手动熄屏会跳过自动模式下的 HDMI 输入检查。** 确认没人正在用电视看其他内容。电视熄屏后，Windows 不会因此主动切到另一台显示器。若平板还没画面，先别熄屏。

两条命令使用默认安装目录中的 `LGTV Companion.exe`，参数分别为 `-screenon Device1` 和 `-screenoff Device1`。命令发出后不等待电视确认。`Device1` 是 LG TV Companion 的设备序号，与 Windows 的显示器编号无关。多台电视或非默认安装路径请用下方生成器。

## 生成本地 Windows 快捷方式（可选）

在解压目录打开 PowerShell，执行下面的命令。生成器仅在 `Shortcuts` 子目录创建两个快捷方式，不会控制电视或覆盖已有同名文件。

```powershell
.\Create-Shortcuts.ps1 -Language zh
```

若需第二台配对的电视、自定义安装路径或输出目录，可按需修改下面的示例。

```powershell
.\Create-Shortcuts.ps1 -DeviceNumber 2 -Language zh -AppPath 'D:\Apps\LGTV Companion\LGTV Companion.exe' -OutputDirectory '.\TV2'
```

支持 Windows PowerShell 5.1 和 PowerShell 7。直接使用两个 `.cmd` 文件无需运行生成器。若下载的脚本被 Windows 拦截，请先核对来源与内容，并遵循本机执行策略。

Windows 快捷方式可能带有生成它的电脑名称、卷标识等信息。分享本项目时请分享源文件，让使用者在自己的电脑上生成 `.lnk`。请勿上传电视配对配置或运行日志。

## 串流和日常切屏

- **自动熄屏**　LG TV Companion 的 Settings 中开启 Support remote streaming，选择 Display blanked。识别连接需要时间。若希望电视也显示，等自动熄屏后再运行 `1-TV-Show.cmd`。画面可能在串流断开时自动恢复。
- **触控板**　iPad 版 Moonlight 可选 Touch Mode → Touchpad，让手指移动控制电脑光标。如需电脑端播放声音，检查 Play Audio on PC 和 Windows 音频输出设备。
- **切换显示器**　用 Win + P 更改 Windows 输出。若需要电视随输出自动开关，先确认电视支持并开启“随时准备”（Always Ready），在 LG TV Companion 里启用 Support windows multi-monitor topology 并完成 Configuration guide。建议首次匹配时让电视处于活动状态。串流期间拓扑联动可能被暂时跳过。
- **恢复画面**　若电视已亮但无桌面，检查 HDMI 输入和 Windows 的投影模式。若电视断电后无法唤醒，先用遥控器开机并让它重新联网。

## 可选的多账号自动恢复

如果切换 Windows 用户后，电视停在“无信号”画面，可使用[多账号自动恢复工具](session-recovery/README.md)。它会检查当前桌面是否缺少 LG TV Companion 的监听进程，必要时请求重新启动监听，并根据当前屏幕与串流状态控制电视。

基础快捷方式不安装后台程序，删除解压目录和自行创建的快捷方式即可移除。自动恢复需要单独安装，会为当前账号创建计划任务和后台进程。卸载方法见[工具说明](session-recovery/README.md)。

[官方命令说明](https://github.com/JPersson77/LGTVCompanion/blob/v5.7.0/Docs/Commandline.md#power-commands-lgtv-companion-and-lgtvcli) · [LG TV Companion 自动与手动控制逻辑](https://github.com/JPersson77/LGTVCompanion/blob/v5.7.0/LGTV%20Companion%20Service/companion.cpp#L477-L612) · [Moonlight 触控手势](https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide#touchscreen-controls)
