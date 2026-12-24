# HeadPilot 2.1 · 眼动与头控

HeadPilot 是 Windows x64 上的免手鼠标工具。可以用摄像头估计屏幕注视点，也可以用兼容 AirPods 的头部姿态移动光标；两种信号可以协同工作。

[定位优化测试版下载（Releases）](https://github.com/sfevfs/HeadPilot/releases) · [定位测试说明](docs/gazelab-2.1.1.md) · [原 2.1 稳定版下载](https://github.com/sfevfs/HeadPilot/releases/tag/v2.1.0) · [原版使用说明](docs/guide-2.1.md) · [验证记录](docs/validation-2.1.md)

![HeadPilot 2.1 控制台：耳机头控、独立眼控和眼耳协同](docs/headpilot-2.1.png)

## 2.1.1 GazeLab 定位优化（测试版）

- 校准含真实屏幕中心，外围及四角采样更靠近边界；三轮训练增加可选眼动与头姿交互项和区域加权。
- 分区留出验证与防退化选模；测试结果单独报告中央、边缘、四角误差。
- 使用独立本机个人数据目录，只读兼容原版模型，不改写原版配置；相机和真实鼠标默认关闭。
- 110 项离线自检及 6 页界面、3 种模式测试通过；合成数据改善不代表真实摄像头精度。建议先做三轮校准和 12 点测试。

## 上手

1. 解压运行包并打开 **HeadPilot21.exe**；保留同目录的 DLL 和 `vision/` 文件夹。
2. **只用摄像头**：选「独立眼控」，点击「打开并校准」，跟随 16 个目标。再次使用时可尝试「个人模型 · 3 点纠偏」；用「精度测试」检查自己的效果。
3. **使用兼容 AirPods**：选「耳机头控」或「眼耳协同」。这两种模式需要已正常运行的 [PodMotion](https://github.com/BourbonJin/PodMotion) 后台和兼容蓝牙适配器；本包不会安装或修改蓝牙驱动。
4. 用 **F8** 开始或暂停鼠标控制。独立眼控默认只移动，点击方式需要手动选择。

相机和鼠标控制启动时默认关闭。相机画面在本地处理，不保存相机画面；可选个人校准数据保存在本机，不包含在下载包中。

## 从源码构建

需要 Windows x64、.NET Framework 4.8 和支持 C++20 的 LLVM-MinGW x64 UCRT。运行包包含眼控所需的运行库和模型；使用源码构建时，从对应运行包保留 `vision/` 的依赖，并保留许可证和声明。

```powershell
.\src\build.ps1 -Compiler 'C:\path\to\llvm-mingw\bin\clang++.exe'
.\src\check.ps1 -Compiler 'C:\path\to\llvm-mingw\bin\clang++.exe'
```

只改 C# 可用 `-ManagedOnly`。离线自检不代表真实摄像头精度或耳机兼容性，实际效果以用户校准和 12 点精度测试为准。

## 旧版和第三方声明

- [1.2.1 RadarFX Plus](https://github.com/sfevfs/HeadPilot/releases/tag/v1.2.1-radarfx-plus)：旧运行包、源码快照和展示仍可访问。
- `src/podmotion/` 包含 PodMotion 代码，保留原作者 [MIT 许可](LICENSE-PodMotion.txt)。眼控组件采用 [MediaPipe](https://github.com/google-ai-edge/mediapipe)，保留其 [LICENSE](LICENSE-MediaPipe.txt) 和 [NOTICE](NOTICE-MediaPipe.txt)。这些许可不自动覆盖 HeadPilot 其余代码。
- HeadPilot 不是 Apple、PodMotion 或 Google 的官方产品。
