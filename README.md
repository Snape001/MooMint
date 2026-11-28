# MooMint

右下角的实习薪资展示器。适用于带有 .NET Framework 4.8 或更高版本的 Windows 10、11。

![薪资面板：午休时今日薪资停在 75 元，本月累计 3,075 元](assets/dashboard-preview.png)

## 安装与分发

双击 [MooMint 1.3.0 安装包](https://github.com/Snape001/MooMint/raw/refs/heads/main/dist/MooMint-1.3.0-Setup.exe)，在首页输入安装路径或点击 **浏览** 选择文件夹，然后点击 **安装**。默认将应用安装到当前用户的 `%LOCALAPPDATA%\Programs\MooMint`。

![安装首页：可以输入安装位置，也可以点击「浏览」选择文件夹](assets/installer-preview.png)

安装完成后可从开始菜单打开 MooMint。再次安装会带入上次选择的目录。可在 Windows 的应用列表中卸载，个人计薪设置会保留。也可以直接运行项目根目录的 **MooMint.exe**。

## 面板与托盘

首次打开时，面板在鼠标所在屏幕的右下角展开。鼠标移开后会收成一枚小牛图标，将鼠标移到小牛上即可再次展开。右上角的斜箭头可立即收起。

右键点击系统托盘的小牛，选择 **展示面板** 查看薪资，选择 **设置** 调整规则，选择 **退出** 关闭应用。Windows 可能会把小牛放在任务栏的隐藏图标区。

![小牛托盘右键菜单，包含展示面板、设置和退出](assets/tray-preview.png)

## 计薪与启动设置

- 在设置里可以修改实习开始日期和日薪，点选每周的计薪日，或输入上下班时间。时间也可以从列表中选择。
- 午休默认关闭。打开 **午休不计薪** 后，可调整预填的 12:00–13:00。点击 **保存设置** 生效。
- **开机自启** 默认关闭。在设置中打开并保存后，下次登录当前 Windows 账号就会自动启动 MooMint。关闭并保存或卸载应用，会移除这份应用的启动项。

![计薪设置：按星期选择计薪日，调整午休时段，或打开开机自启](assets/settings-preview.png)

## 金额如何计算

首次运行以当天为实习开始日期，日薪为 200 元，工作时间为周一至周五 09:00–18:00。每周七天均可自由组合。例如，只选周二、周四、周六，即可按这三天排班。清空选择则全周休息。

一个完整班次计一个日薪。启用午休后，计薪按实际工作时长分摊。例如，日薪 200 元、09:00–18:00 上班、12:00–13:00 午休时，全天计薪 8 小时。午休期间今日薪资停在 75 元，13:00 后继续累计，18:00 达到 200 元。下班时刻可填 24:00。

本月总薪资等于本月内、实习开始以来所有已结束计薪日的日薪，加上今日已累计的金额。应用使用电脑的本地日期和时间，关闭和休眠期间的金额在打开时自动补算。修改规则后，本月会按新的规则重新估算。

计薪设置保存在当前用户的 `%LOCALAPPDATA%\MooMint\settings.xml`。开机自启通过当前用户的 Windows 启动项管理。

## 从源码构建

在项目目录用 Windows PowerShell 运行以下命令，可重新生成可执行文件并运行计薪和持久化测试。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

生成应用后，用 Inno Setup 6.7.4 打开 `installer\MooMint.iss` 并编译，即可在 `dist` 找到与应用版本对应的单文件安装包。也可在已配置编译器的终端执行 `ISCC.exe .\installer\MooMint.iss`。[Inno Setup 官方下载](https://jrsoftware.org/inno-setup/downloads)

桌面界面使用 WPF，托盘使用 Windows Forms NotifyIcon。[主卡片插画](assets/mint-calf.png) 由内置 ImageGen 根据「奶油色高地小牛趴在薄荷绿键帽上，佩戴工牌，哑光桌面手办，透明背景」生成。
