# MooMint

实习薪资展示器。适用于Windows 10、11。

![薪资面板：午休时今日薪资停在 75 元，本月累计 3,075 元](assets/dashboard-preview.png)

## 安装与分发

双击 [MooMint 1.3.0 安装包](https://github.com/Snape001/MooMint/raw/refs/heads/main/dist/MooMint-1.3.0-Setup.exe)

## 面板与托盘

首次打开时，面板在鼠标所在屏幕的右下角展开。鼠标移开后会收成一枚小牛图标，将鼠标移到小牛上即可再次展开。右上角的斜箭头可立即收起。

右键点击系统托盘的小牛，选择 **展示面板** 查看薪资，选择 **设置** 调整规则，选择 **退出** 关闭应用。Windows 可能会把小牛放在任务栏的隐藏图标区。

![小牛托盘右键菜单，包含展示面板、设置和退出](assets/tray-preview.png)

## 计薪与启动设置

- 在设置里可以修改实习开始日期和日薪，点选每周的计薪日，或输入上下班时间。时间也可以从列表中选择。
- 午休默认关闭。打开 **午休不计薪** 后，可调整预填的 12:00–13:00。点击 **保存设置** 生效。
- **开机自启** 默认关闭。在设置中打开并保存后，下次登录当前 Windows 账号就会自动启动 MooMint。关闭并保存或卸载应用，会移除这份应用的启动项。

![计薪设置：按星期选择计薪日，调整午休时段，或打开开机自启](assets/settings-preview.png)

## 从源码构建

在项目目录用 Windows PowerShell 运行以下命令，可重新生成可执行文件并运行计薪和持久化测试。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

生成应用后，用 Inno Setup 6.7.4 打开 `installer\MooMint.iss` 并编译，即可在 `dist` 找到与应用版本对应的单文件安装包。也可在已配置编译器的终端执行 `ISCC.exe .\installer\MooMint.iss`。[Inno Setup 官方下载](https://jrsoftware.org/inno-setup/downloads)

桌面界面使用 WPF，托盘使用 Windows Forms NotifyIcon。
