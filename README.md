# HeadPilot 头控鼠标

HeadPilot 是 Windows x64 上的 AirPods 头部姿态鼠标。它用左右转头、抬头低头和侧倾来移动光标或触发手势。此版本增强了控制台的雷达动效：双向光弧、扫光和拖尾、信号回波与锁定准星。

![HeadPilot：转头即是鼠标](docs/hero.webp)

[下载 Windows x64 运行包](https://github.com/sfevfs/HeadPilot/releases/latest) · [中文使用说明](docs/使用说明.md)

## 界面展示

![实时姿态、手势映射、校准与练习](docs/feature-tour.webp)

截图来自 HeadPilot 程序的离线渲染，耳机状态和数值是模拟数据。

| 实时姿态 | 手势映射 | 校准与练习 |
| --- | --- | --- |
| [查看原图](docs/radar-demo.png) | [查看原图](docs/gesture-mapping.png) | [查看原图](docs/practice-demo.png) |

## 下载和运行

1. 解压 Windows x64 运行包，保留 **HeadPilot.exe** 和 **HeadPilot.Sensor.dll** 在同一目录。
2. 只想看动画，双击 **Preview-Radar.cmd**。它使用模拟信号，不连接耳机，不控制桌面。
3. 想用耳机头控，需要 Windows x64、兼容的 AirPods、受支持的蓝牙适配器，以及已兼容配置并正常运行的 [PodMotion](https://github.com/BourbonJin/PodMotion) 后台。**本包不安装蓝牙驱动，也不保证各适配器均可用。**
4. 打开 **HeadPilot.exe**。程序启动后仅采样；建议先在练习页体验，再用 **F8** 开启或暂停真实鼠标控制。

更多设置和校准步骤见 [中文使用说明](docs/使用说明.md)。截图是模拟数据，不是耳机兼容性测试。

## 从源码构建

在 Windows x64 上准备 .NET Framework 4.8 和 x64 UCRT 版 LLVM-MinGW（支持 C++20）。把示例命令里的编译器路径换成你的实际路径：

    .\src\build.ps1 -Compiler 'C:\path\to\llvm-mingw\bin\clang++.exe'
    .\src\check.ps1 -Compiler 'C:\path\to\llvm-mingw\bin\clang++.exe'

仅构建桌面界面可用 **.\src\build.ps1 -ManagedOnly**；真实头控仍需本机采样 DLL 和兼容的后台。动效版通过本机离线 UI、渲染和 56 项控制自检，尚未在此次发布中复测真实耳机。

## 第三方声明

HeadPilot 不是 Apple 或 PodMotion 的官方产品。 **src/podmotion/** 含来自 PodMotion 的代码，适用原作者的 MIT 许可，详见 [LICENSE-PodMotion.txt](LICENSE-PodMotion.txt)。该声明不自动将 HeadPilot 其他代码置于 MIT 许可下。