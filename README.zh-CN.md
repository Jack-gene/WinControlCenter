# Win 控制中心 · WinControlCenter

[English](README.md) | 简体中文

Windows 11 上的 macOS 风格控制中心：毛玻璃面板，从托盘弹出。只有一个很小的 exe，不用装任何依赖。

<img src="docs/panel-zh.png" width="300" alt="控制中心面板">

## 功能

- Wi-Fi、蓝牙开关，显示已连接的网络或设备
- 夜览（夜间模式）、深色模式、勿扰、位置服务
- 屏幕亮度、音量、静音、切换播放设备
- 正在播放：封面、歌名、暂停与切歌（没有播放内容时不显示）
- 保持唤醒：不睡眠、不关屏，直到关闭开关或退出程序
- 截图、锁屏、关显示器
- 按 `Ctrl+Alt+C`（可修改）或点托盘图标打开，按 Esc 或点别处收起

中文系统显示中文界面，其他系统显示英文。

## 安装

需要 Windows 11（x64），系统已自带 .NET Framework 4.8。

- **安装版** `WinControlCenter-Setup.exe`：装到当前用户，不需要管理员权限，带开始菜单入口、开机启动选项和卸载。
- **免安装版** `WinControlCenter-portable.zip`：解压到固定的文件夹再运行。开机启动在面板的齿轮里；挪动文件夹后，手动运行一次即可修复。删除前先关掉开机启动并退出。

**SmartScreen 提示**：程序没有代码签名，首次运行时 Windows 可能提示“Windows 已保护你的电脑”。要继续运行，点“更多信息”>“仍要运行”。不放心下载的文件，可以按下文自己编译。

## 已测试的环境

| | |
|---|---|
| Windows | 11，内部版本 26300，x64，管理员账户且 UAC 关闭 |
| 显示器 | DELL U2720Q（通过 DDC/CI 调亮度） |

目前只有这一台台式机。**尚未测试**：笔记本（内置屏亮度已实现，但从未在真机上运行过）、开着 UAC 的普通账户、多显示器、ARM 设备。欢迎反馈，请附上 Windows 版本和显示器或笔记本型号。

## 已知限制

- 外接显示器需要支持 DDC/CI，有些要先在显示器菜单里打开。扩展坞、KVM、DisplayLink、电视和 HDR 模式常常不支持。没有屏幕响应时不显示亮度滑条。
- 多个屏幕共用一条滑条，拖动时会一起调整。
- 切换位置服务时会弹出 UAC，以管理员身份运行时除外。
- 毛玻璃需要开启“设置 > 个性化 > 颜色 > 透明效果”。

## 未公开的 Windows 接口

以下开关没有公开 API，Windows 更新后可能失效：

| 功能 | 实现方式 | 代码 |
|---|---|---|
| 夜览 | 改写注册表中的状态数据。格式无法识别时开关变灰，不写入任何内容 | `src/Display.cs` |
| 勿扰 | 系统外壳内部的 `IQuietHoursSettings`，接口不存在时开关变灰 | `src/Shell.cs` |
| 切换播放设备 | `IPolicyConfig` | `src/Audio.cs` |
| 位置服务 | 系统自带的 `SystemSettingsAdminFlows.exe` | `src/PowerAndLocation.cs` |
| 毛玻璃 | `SetWindowCompositionAttribute` | `src/Panel.cs` |

## 构建

需要 [.NET SDK](https://dotnet.microsoft.com/download) 8 或更高版本。

- `build.cmd` 生成 `bin\WinControlCenter.exe`。
- `release.cmd` 在 `dist` 里生成安装包和免安装 zip，还需要 Inno Setup 6：`winget install JRSoftware.InnoSetup`。

版本号在 `WinControlCenter.csproj`。`WinControlCenter.exe --lang en` 或 `--lang zh` 可以强制指定语言。

## 许可证

[MIT](LICENSE)
