# EVE-O Preview · 荣耀海军定制版

<p align="center">
  <img src="src/Eve-O-Preview/glory-navy-icon.png" width="160" alt="荣耀海军徽记">
</p>

面向荣耀海军成员定制的 EVE-O Preview Windows 多开窗口预览与快捷切换工具。

**[下载 8.2.0.0 预发布版（Windows x64）](https://github.com/dearosmanthus/eve-glory-navy-preview/releases/tag/v8.2.0.0-glory-navy-preview)** · Mac 风格设置界面、后台鼠标兼容模式、按键诊断和切屏修正。请阅读[升级与回退说明](PREVIEW-8.2.0.0-zh-CN.md)。仍需在不同鼠标和游戏环境下验证切屏。

正式版：[8.1.1.0（鼠标快捷键增强版）](https://github.com/dearosmanthus/eve-glory-navy-preview/releases/tag/v8.1.1.0-glory-navy-mouse)。上一个预发布版的说明见 [8.1.2.0 前台切屏修复](FOCUS-8.1.2.0-zh-CN.md)。

历史版本说明：[鼠标按键](MOUSE-8.1.1.0-zh-CN.md)、[动态分组与角色配置复制](FEATURES-8.1.0.0-zh-CN.md)、[设置弹窗修复](BUGFIX-8.0.2.30-zh-CN.md)。

## 下载与使用

请从仓库右侧的 **Releases** 下载最新版 Windows 压缩包，完整解压后运行：

`EVE-O-Preview-Glory-Navy.exe`

不要直接在压缩包内运行，也不建议解压到 `Program Files`。首次启动若遇到 Windows SmartScreen，请先核对发布页提供的 SHA256 校验值。

## 定制功能

- 原生支持侧键 1/2、滚轮按下及 Ctrl/Alt/Shift 组合，录制后显式确认。其他按键如果输出键盘键，可直接录入；F13/F14 只是可选映射示例。
- 鼠标可用于全局切屏、组切屏、角色直切和快捷隐藏；默认仍使用原键盘快捷键，不主动占用鼠标按键。
- 自由新建、改名、删除切屏组，不再限制五组；每组可录制多组前进／后退按键。
- 组内拖拽调序、跨组拖拽移动；显示在线／离线／预览隐藏状态，离线角色保留。
- 可选自动收纳未分组在线角色，默认关闭，手动移出的角色不会立即加回。
- 角色游戏配置复制：明确选择并确认后，先备份目标再替换；支持离线本地 ID 和主动联网识别角色名。
- 缩略图最低可调至 `64 × 36`，宽高支持 1 像素步进和尺寸预设。
- 在“快捷功能”页直接录制上一个／下一个窗口、隐藏／显示预览的按键，点击“应用快捷键”立即生效。
- 在“客户端”页为选中的角色设置独立直切按键，支持清除。
- 默认仍使用 `Ctrl + Alt + ←/→` 切屏、`Ctrl + Alt + H` 隐藏／显示预览；每项可恢复默认。
- 本软件内按键重复、键盘被其他软件占用或监听启用失败时显示具体原因，失败恢复原快捷键；长按不会连续乱切。鼠标监听不能检测所有其他软件的同键冲突。
- 支持为单个客户端设置独立缩略图尺寸。
- 支持命名保存、加载和覆盖多套布局。
- 窗口吸附与更灵活的预览位置调整。
- 实验性后台恢复机制：尽量维持已最小化客户端的 DWM 预览刷新，但效果仍取决于 Windows、显卡驱动和游戏渲染状态。
- 重新分类的中文设置界面与荣耀海军品牌图标。

完整的中文使用说明见 [README-cn.md](README-cn.md)，新版操作步骤见 [快捷键增强版说明](HOTKEYS-8.0.2.29-zh-CN.md)。

升级时先退出旧版，完整解压到新文件夹，首次启动前复制原 `EVE-O-Preview.json` 及需要的命名布局 JSON。旧五组会自动迁移；旧版只能识别前五组，回退时请使用升级前备份。压缩包不包含个人配置。

## 安全与合规说明

本程序显示 EVE 客户端缩略图并切换前台窗口，不广播键鼠输入、不注入游戏。新增的配置复制会在用户选择源／目标并确认后写入 `core_char_<ID>.dat`，不处理账号或登录文件；每个目标先备份再原子替换。游戏退出时可能回写旧设置，操作前应自行关闭相关游戏客户端。

鼠标快捷键默认使用 Windows 低级鼠标监听，仅解码中键和两个标准侧键，不记录轨迹。默认模式会拦截已绑定组合的点击。8.2.0.0 新增的后台兼容模式改用 Windows Raw Input 接收按键，不拦截原始点击。按键诊断仅在手动开启后短时显示输入和切屏状态，不自动上传。

角色名识别仅在用户主动点击并确认后，向所选国服／国际服 ESI 发送角色名称或 ID；不自动跨服查询。不联网也可以按本地 ID 复制。参考二改包仅用于静态功能对照，其代码、DLL 和资源未纳入发布。

使用者仍需自行遵守 EVE Online 当前的 EULA、服务条款和当地法律。本项目与 CCP Games 无隶属或官方认可关系；EVE Online 及相关标识归其权利人所有。

## 从源码构建

要求 Windows 和 .NET 8 SDK：

```powershell
dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true
```

## 上游与许可证

本定制版基于 EVE-O Preview，上游基线提交：

`487b4b2c49afb021f40647eb551a3d039d21451f`

原项目资料和论坛链接保留在中文使用说明中。源码遵循仓库内的 [MIT License](LICENSE)，原作者版权声明完整保留。

## 校验文件

正式发布包会同时提供 `.sha256.txt` 文件。可在 PowerShell 中校验：

```powershell
Get-FileHash .\EVE-O-Preview-Glory-Navy-8.1.1.0-win-x64.zip -Algorithm SHA256
```
