# Contributing

感谢你愿意改进这个项目。

## 推荐流程

1. Fork 本仓库。
2. 从 `main` 创建自己的功能分支。
3. 修改代码并确认能成功构建。
4. 提交 Pull Request，说明你改了什么、为什么改、如何测试。

## 本地构建

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SkipSdkInstall
```

## 代码要求

- 系统命令必须清晰、可审计。
- 不使用 Base64 隐藏 PowerShell 或 cmd。
- 不强删系统核心组件。
- 涉及删除、卸载、安全设置降低的操作，需要用户确认或明确提示。
- 任意单项失败不应中断整个优化流程。

## 权限建议

请不要要求仓库直接 push 权限。

更安全、也更适合公开协作的方式是 Pull Request。
