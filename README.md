# Windows 11 Gaming Optimizer

一个面向普通 Windows 用户的游戏优化工具原型。

目标是把常见的游戏性能优化操作做成一个简单、可审计、失败不中断的 WinForms 桌面程序。

> 这是一个学生项目。代码公开是为了学习、交流和接受改进建议，不提供商业授权。

## 下载 exe

普通用户不需要自己编译。

请在仓库右侧的 **Releases** 页面下载最新版本：

https://github.com/diannaoshashou/windows-11-gaming-optimizer/releases

## 主要功能

- 普通权限启动时先显示确认窗口。
- 用户同意后，通过正常 UAC 以管理员权限重新启动。
- 管理员模式下自动执行优化流程。
- 每个步骤都独立 try/catch，失败会写入日志，不中断后续步骤。
- 完成后显示成功项、失败项、日志路径和手动恢复建议。

目前包含的优化项：

- 开启 Windows 游戏模式。
- 启用 Ultimate Performance 电源计划，失败则启用 High Performance。
- 优化 Microsoft Edge 启动、后台运行和图形加速设置。
- 清理用户临时目录和 Windows 临时目录，执行前会二次确认。
- 尝试移除 Edge Game Assist，执行前会二次确认。
- 打开图形设置、启动应用设置、Windows 安全中心和 Windows Update。
- 下载并启动 Microsoft Sysinternals Autoruns。
- 使用 winget 可见安装 MSI Afterburner，失败时打开 MSI 官方页面。
- 尝试关闭 VBS / 内存完整性。
- 让用户自定义 Windows Update 暂停天数或截止日期。

## 风险提示

这个工具会修改系统设置。运行前建议创建系统还原点。

需要特别注意：

- 关闭 VBS / 内存完整性可能降低系统安全防护。
- 清理临时文件通常不可恢复。
- 暂停 Windows Update 会影响安全补丁接收。
- 部分设置需要重启后才会完全生效。
- 不同 Windows 版本可能对某些设置有不同限制，最终状态以系统设置页面显示为准。

## 构建

需要 Windows 10/11 和 .NET SDK 8。

在项目目录运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建后的单文件 exe 会生成到：

```text
bin\Release\net8.0-windows\win-x64\publish\Windows11GamingOptimizer.exe
```

## 代码结构

```text
Program.cs
Models/
Forms/
Services/
app.manifest
build.ps1
BUILD.txt
```

- `Program.cs`：程序入口和全局异常兜底。
- `Models/`：运行上下文和任务结果模型。
- `Forms/`：确认窗口、进度窗口、风险确认窗口和 Windows Update 暂停窗口。
- `Services/`：优化任务、注册表工具、进程工具、文件清理和下载目录检测。

## 参与改进

欢迎通过 Issue 和 Pull Request 提建议或修代码。

请不要直接请求仓库写权限。更推荐的方式是 fork 仓库，然后提交 Pull Request。

## 许可证

本项目使用 PolyForm Noncommercial License 1.0.0。

允许非商业学习、分享和修改；不允许商业用途。

严格来说，这不是 OSI 定义下的开源许可证，而是 source-available / noncommercial 许可证。
