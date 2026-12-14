# HeadPilot 2.1 · 改动与离线验证

## 开源参考与适配

- [Gazetrack 的屏幕映射](https://github.com/wx-quevedo/gazetrack/blob/main/mapping/calibrator.py) 提供了多项式、正则化和分组验证思路。2.1 在原有线性回归之外评估带双眼位置二次项的候选，对较大的姿态特征作平滑限幅。多轮数据按整轮留出进行比较，16 点临时校准按注视点分组。
- [One Euro Filter](https://github.com/casiez/OneEuroFilter) 和 [Gazetrack 的平滑器](https://github.com/wx-quevedo/gazetrack/blob/main/mapping/smoother.py) 用运动速度调节滤波。2.1 在归一化屏幕坐标上先做三帧中值，再按每个轴的运动速度调整强度，跟踪中断后重置。
- [Pupil](https://github.com/itsmarsss/pupil) 的跨次检查和重新对中提供了参考。2.1 用三个对称分布的目标估计头部特征偏移，再按坐标轴取预测残差中位数。调整只在当前相机会话中有效。新校准还加入准备点及最多三个异常点复核。
- 上述方法均按本程序的数据结构用 C# 实现，未打包这些项目的代码、神经网络权重或网络服务。识别仍使用原有本机 MediaPipe 运行库，保留现有第三方声明。安装无需额外的 Python 环境。

## 验证范围

- 110 项逻辑自检，含纠偏、异常样本复核、瞬时跳点、扫视跟随、断流恢复和点击保护。
- 1,638 组合成头部姿态、768 组虚拟侧倾回放。自检中没有向真实桌面发送移动或点击。
- 6 个界面页面和 3 个输入模式的切换检查。空白帧返回无人脸，用同一张[公开肖像样图](https://storage.googleapis.com/mediapipe-assets/portrait.jpg)构造 12 帧，在两种行方向下测试原生识别和 C# 特征解析。
- 本包不包含个人训练文件、测试人像或摄像头录像。合成数据与旧记录回放只能反映软件行为。新坐姿、光照和真实摄像头下的效果需使用者本人通过 12 点测试核实。
- 本机运行库和二进制文件的 SHA-256 见 SHA256SUMS.txt。
