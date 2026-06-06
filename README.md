# Windows 11 Gaming Optimizer

Windows 11 Gaming Optimizer 是一个 WinForms 桌面工具，用来把常见的游戏相关 Windows 设置集中到一个可审计、可选择、可回滚的控制面板里。

这是学生项目，不是商业安全产品。程序可能需要管理员权限；运行前请先阅读提示，并建议手动创建 Windows 系统还原点。

## 它会做什么

- 显示运行前风险提示，不会直接进入优化流程。
- 用菜单/清单方式展示每个项目，用户自己勾选后执行。
- 默认只勾选保守项目：Windows 游戏模式、电源计划、图形设置指导、启动应用指导。
- 对高风险、破坏性、降低安全性的项目每次单独确认。
- 在支持的注册表更改前创建 `.reg` 导出和 JSON 状态备份。
- 支持恢复最近一次备份的注册表值。
- 将日志写入 `%LOCALAPPDATA%\Windows11GamingOptimizer\logs\`。

## 它不会做什么

- 不会自动连续执行所有优化。
- 不会静默关闭安全功能。
- 不会静默暂停 Windows Update。
- 不会静默安装第三方软件。
- 不会修改 Edge 登录状态、Cookies、Preferences 或 User Data。
- 不会用 Base64 混淆命令。
- 不会在签名验证失败时启动下载的 Autoruns。

## 风险表

| 项目 | 默认勾选 | 风险 | 回滚 |
| --- | --- | --- | --- |
| 启用 Windows 游戏模式 | 是 | Low | 可恢复注册表值 |
| 启用 High/Ultimate Performance 电源计划 | 是 | Low | 手动切回原电源计划 |
| 打开图形设置指导 | 是 | Manual | 不适用 |
| 打开启动应用指导 | 是 | Manual | 不适用 |
| 清理 Edge 管理策略提示 | 否 | Medium | 可恢复注册表值 |
| 清理临时文件 | 否 | High | 通常不可恢复 |
| 移除 Edge Game Assist | 否 | High | 需从官方入口重新安装 |
| 下载并启动 Autoruns | 否 | High | 删除工具目录 |
| 安装或打开 MSI Afterburner | 否 | High | 从 Windows 应用设置卸载 |
| 关闭 VBS / 内存完整性 | 否 | Security-reducing | 可恢复注册表值，也可手动重新开启 |
| 暂停 Windows Update | 否 | High | 可恢复/清理暂停值 |
| Windows Update Policy mode | 否 | High | 可清理策略值；可能显示 “Managed by your organization” |

## Edge 说明

旧版本可能写入了 `HKCU\Software\Policies\Microsoft\Edge` 下的性能策略值，导致 Edge 显示 “Managed by your organization”。当前版本提供“清理 Edge 管理策略提示”项目，只删除本工具旧版本写入的这些策略值，不会删除 Cookies、登录状态、Preferences 或 User Data。

## 备份和恢复

每次支持备份的注册表动作都会创建一个会话目录：

```text
%LOCALAPPDATA%\Windows11GamingOptimizer\backups\yyyyMMdd-HHmmss\
```

目录内包含：

- `.reg`：相关注册表键导出。
- `state.json`：每个注册表值的原始值、原始类型、新值、是否原本缺失、恢复状态和备注。

点击“恢复之前设置”会列出备份会话，并恢复最新会话。原值存在时按原类型写回；原值缺失时删除该值。

## Windows Update 暂停

默认模式只写入非 Policy 的 Windows Update 暂停状态值，尽量接近 Windows 设置里的手动暂停行为。

Advanced / Policy mode 会写入：

```text
HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate
```

这可能导致 Windows Update 显示 “Managed by your organization”。如果出现该提示，请使用“清除 Windows Update 暂停/策略设置”。

## VBS / 内存完整性警告

关闭 VBS / 内存完整性会降低系统安全防护。除非你明确理解风险，否则不要运行该项目。运行前程序会尝试创建 Windows 系统还原点，并创建注册表备份。

## Autoruns 和 MSI Afterburner

Autoruns 只从 Microsoft Sysinternals HTTPS 地址下载，保存到 ProgramData 下的受控目录，并在启动前验证 Authenticode 签名和 Microsoft/Sysinternals 发布者。

MSI Afterburner 优先使用可见、交互式 `winget` 安装；如果没有 winget，只打开 MSI 官方页面，不会自动运行下载的安装器。

## 截图

截图占位：

- 主控制面板
- 运行前提示
- 备份恢复按钮
- Windows Update 暂停模式

## 构建

需要 Windows 10/11 和 .NET SDK 8。

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建后的单文件 EXE：

```text
bin\Release\net8.0-windows\win-x64\publish\Windows11GamingOptimizer.exe
```

## 校验发布 SHA256

```powershell
Get-FileHash .\bin\Release\net8.0-windows\win-x64\publish\Windows11GamingOptimizer.exe -Algorithm SHA256
```

发布说明中应包含：

```text
This EXE was built from commit <commit hash>
```

当前 EXE 未实现代码签名，因此 Windows 可能显示未知发布者警告。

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

## 许可

本项目使用 PolyForm Noncommercial License 1.0.0。
