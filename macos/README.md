# MooMint macOS

SwiftUI + AppKit，支持 macOS 14+ 的 Apple Silicon Mac。

```sh
./macos/build.sh
```

需要 Xcode Command Line Tools。脚本运行计薪测试，生成 `build/macos/MooMint.app` 和 `dist/MooMint-1.3.5-macOS-arm64.zip`，当前使用本机签名。

- 340 × 210 点透明桌面卡片，拖动标题、薪资或小牛移动，自动记住位置。
- 通过右上角按钮或菜单栏叶子图标设置、隐藏和退出。
- 支持日薪、入职日期、计薪日、午休扣薪和登录启动。
- 设置位于 `~/Library/Application Support/MooMint/settings.json`。

窗口与拖动检查：

```sh
build/macos/MooMint.app/Contents/MacOS/MooMint --smoke-test
```
