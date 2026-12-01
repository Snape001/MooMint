# MooMint

以小牛为伴的实时薪资桌面应用，支持今日收入、实习累计、自定义计薪日和午休扣薪。

## 下载

| 系统 | 版本 | 安装 |
| --- | --- | --- |
| Windows 10 / 11 | 1.3.0（按月累计） | [下载安装包](https://github.com/Snape001/MooMint/raw/refs/heads/main/dist/MooMint-1.3.0-Setup.exe) |
| macOS 14+ · Apple Silicon | 1.3.5 | [下载应用](https://github.com/Snape001/MooMint/raw/refs/heads/main/dist/MooMint-1.3.5-macOS-arm64.zip)，解压后移至「应用程序」 |

Windows 源码已采用入职累计规则，请从源码构建新版。macOS 版为可拖动的半透明桌面卡片，支持菜单栏控制。当前安装包使用本机签名，尚未公证。

## 使用

累计薪资从实习开始日期计算，按计薪日加上今日已赚金额。在设置中填写入职日期、日薪、计薪日与上下班时间。午休扣薪和登录启动可按需开启。

## 构建

- **Windows** · `.\build.ps1 -Test`，安装包使用 Inno Setup 编译 `installer/MooMint.iss`。
- **macOS** · 安装 Xcode Command Line Tools 后运行 `./macos/build.sh`，生成 `build/macos/MooMint.app` 及 `dist/` 中的 ZIP。
