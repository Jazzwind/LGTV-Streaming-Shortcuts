# 切换 Windows 用户后恢复 LG TV Companion

[English](README.en.md) · [返回串流快捷方式](../README.md)

如果切换账号后，按 Win + P 选择另一块屏幕，电视却一直显示“无信号”，可以试用这个可选工具。它检查当前桌面是否有 `LGTVdaemon`。如果缺失，就请求 LG TV Companion 原有的计划任务在当前会话启动监听进程。默认由你在 Windows 中切换投影模式。

## 可选的 Error 50 补救（实验性）

仅当 **Win + P → 仅第二屏幕** 已确认对应 LG 电视，并且使用默认路径的 Sunshine 日志时才考虑启用。先按下文完成检查，安装时改用以下命令。已安装旧公开版的账号需先卸载再安装，卸载会清除本地绑定和状态日志。

```powershell
.\Setup.ps1 -Mode Install -RetryError50
```

当仅普通显示器稳定工作至少 6 秒后，Windows 查询活动显示路径连续返回错误 50，两个绑定目标仍可用，且 35 秒内退回普通显示器，工具会再等约 6 秒。它通过 LG TV Companion 请求唤醒电视，在约 30 秒内确认 webOS 报告 `Active`，并验证 Windows 第二屏配置后，只重试一次。冷却时间为 2 分钟。检测到串流、桌面失去活动状态、目标缺失或额外显示器时会中止。无需开启 Debug 日志。

错误码无法证明用户选择了哪种模式，可能误触发或漏判。离线测试只模拟决策，真实唤醒取决于电视和网络。可在下文所列安装目录的 `status.log` 查看 `Retry50` 和后续输出状态。删除同目录下的 `retry50.flag` 即可停用补救，保留多用户恢复。

## 预期行为

| Windows 当前输出 | 无串流 | 检测到 Sunshine 串流 |
| --- | --- | --- |
| 仅普通显示器 | 让电视待机 | 让电视待机 |
| 仅 LG 电视 | 尝试唤醒或恢复画面 | 让已亮的电视熄屏，保留串流。断开后若仍选中电视，恢复画面 |
| 复制、扩展或无法识别 | 跳过额外的电源命令 | 同左 |

发出待机或熄屏命令前，工具会确认电视正在使用电脑的 HDMI 输入。它会先等原程序处理，通常在变化后约 4–17 秒开始复查。如果想把手机或平板当触控板，等自动熄屏后运行根目录的 `1-TV-Show.cmd`。再次切换用户或屏幕时会重新判断。

## 首次设置

1. 适用于 Windows x64、一个普通显示器和一台 LG 电视。需要 64 位 PowerShell 5.1 或 7，以及 .NET Framework 4.x 的 `csc.exe`。采用 [LG TV Companion 5.7.0](https://github.com/JPersson77/LGTVCompanion/tree/v5.7.0) 的默认安装路径、配置格式和原有计划任务。
2. 只配对一台电视（`Device1`）。启用自动管理和关机前检查 HDMI 输入，指定电脑连接的端口。确认网络唤醒可用，机型支持时开启“随时准备”。
3. 让电视处于活动状态。在 LG TV Companion 启用 **Support windows multi-monitor topology**，完成 Configuration guide 并核对电视匹配。启用 **Support remote streaming**，选择 **Display blanked**，点击 Apply。
4. **现在用 Win + P 只启用普通显示器**，保持桌面解锁。安装程序将此时唯一活动的显示器记为普通显示器，电视标识取自上一步的配置。请按实际画面确认，屏幕编号因电脑而异。

在本目录打开普通权限的 PowerShell，先检查。`Check` 会临时编译、运行离线测试并检查本机配置和任务定义，不注册任务，也不控制电视。仅测试编译和判断逻辑可用 `-Mode Test`。

```powershell
.\Setup.ps1 -Mode Check
```

检查通过后，在**每个需要使用的 Windows 账号**下分别完成第 4 步、检查和安装。不要与其他版本的恢复程序同时运行。

```powershell
.\Setup.ps1 -Mode Install
```

安装会立即启动当前账号的后台程序。任务使用该账号的交互式令牌，不保存密码，在登录、连接本地或远程会话、解锁时触发。只有当前活动的本地控制台桌面参与恢复。若系统策略限制任务注册或原任务访问，检查和安装可能失败。

## 验证与限制

- 先在本机交替选择两块单屏输出，再切换 Windows 用户重复测试。最后仅选电视，用 Moonlight 连接、切换用户、断开，确认电视能熄屏并恢复。若断开时仅选普通显示器，电视应保持待机。
- 串流判断依赖默认位置的 `%ProgramFiles%\Sunshine\config\sunshine.log` 中最近的连接与断开记录。缺失、轮转、过期记录或多个客户端都可能造成误判，电视可能意外亮起。熄屏不保证隐私。未针对 RDP 或虚拟显示器设计。
- 更换接口或显示器后，若设备路径变化，请重新做拓扑匹配，再卸载并重新安装本工具。电视断电或离线时，软件无法保证唤醒。

## 本机数据与卸载

工具在本机读取 LG TV Companion 配置和日志、Sunshine 日志，并调用 LG TV Companion 控制电视。它不会上传这些数据。`%LOCALAPPDATA%\LGTV-Streaming-Shortcuts\SessionRecovery` 下的 `displays.txt` 含设备路径，`status.log` 含时间和状态。请勿分享这些文件、配对配置、原始日志或导出的计划任务。

在每个安装过的账号下执行以下命令，移除对应任务、程序、绑定和状态日志。LG TV Companion 及其配置会保留。

```powershell
.\Setup.ps1 -Mode Uninstall
```
