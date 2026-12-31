# MemoryLink · Windows PCVR 测试交接

2026-12-30 · 源包 33fb359 · Quest 3 有线 Link

**三环示例已在头显验证双眼、手柄和裸手交互。真实照片点云已加载，但 OpenXR 会话创建失败，尚未在头显看到该场景。** 本报告仅记录 MemoryLink，不涉及 Sprout 的 Android 构建。

## 正式构建

Unity 6000.0.62f1、Windows Build Support 和 Meta OpenXR 运行时检查通过。源包 259 项校验通过。Windows.ps1 的 Setup、Validate、Build 均有 MEMORY_OK，退出码 0。使用 Build/MemoryLink.exe（Windows x64、Development、OpenXR 自动初始化），未用 BuildSmoke 或备用诊断版验收。

## 360 点三环示例 · 有线 Link 实测

两次独立进程使用 RTX 4060 Laptop GPU 和 D3D12。下表区分播放器日志和佩戴者观察。

| 项目 | 日志证据 | 现场确认 |
|---|---|---|
| 双眼和头动 | SPI 1 通道、2 视图，每眼 2064 × 2272，头部追踪有效，eyeTint 可切换 | 左眼青、右眼橙，侧移时近处方块比远处移动更多 |
| Touch | PAD_PAIR ready=True，编辑、锁定和变换状态变化，退出码 0 | A 切换编辑和锁定，双扳机可移动、缩放、旋转 |
| 裸手 | 独立 HANDS MODE，hand_ext=True，XR Hands running=True，左右手同时各 26 个关节且指尖有效的采样有 286 条 | 手指随动、左手捏合显隐、张掌触碰消散、握拳起风 |
| 沉浸 | 两轮 immersion=True 再回到 False，均从隐藏进入并恢复隐藏 | 右手连续双捏可进入、退出沉浸 |

分眼检查时先点击电脑镜像窗口，再按实体键盘 E。编辑状态下三个参照方块均为绿色，锁定后恢复白、品红、黄。曾出现失焦、手部采样暂停及恢复。关节采样计数不代表持续追踪率。尚未完整验证丢手恢复无误触、重聚时长、USB 重连、三次冷启动和持续 72 Hz 性能。

## 真实照片 · 本地预览与阻塞项

- 个人试玩未使用 ML Sharp。首版按构图手工估算深度和保护区，输出 299,832 个点，含 109,716 个保护标记。SPZ、JSON 配对和保护文件通过 preflight，Play.ps1 参数检查通过。深度模型下载未完成，未进行模型推理。
- 正式播放器以裸手模式加载 299,832 点，日志显示 preview=False。该字段表示配套元数据已被接受，不能证明头显显示成功。
- 本次渲染器为 AMD Radeon 610M，xrCreateSession 返回 XR_ERROR_GRAPHICS_DEVICE_INVALID，display=False、stereo=False。与成功会话的显卡不同，尚未完成独显复测。照片的立体效果、保护范围、手势和性能均待验证。

## 下一步

保持有线 Link，优先让正式播放器在 RTX 4060 上重试，核对渲染器、XR_LAYOUT、头部追踪、场景点数及左右关节，再目视检查照片的遮挡、近远视差和手势响应。原图、场景数据、模型、构建产物与原始日志仅保留在本机。
