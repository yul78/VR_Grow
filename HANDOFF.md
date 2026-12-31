# Sprout · 触生开发交接

独立项目 MemoryLink 的 Windows PCVR 结果见 [2026-12-30 测试交接](memory/HANDOFF.md)。该记录不改变 Sprout 的 Quest 真机验收状态。

**下一步是 Quest 3 真机验证。** 0.2.0 已在 Unity 模拟桌面上跑通，Android 安装包已构建并通过签名验证。上次 ADB 没有检测到头显，尚无真机测试结果。对应的功能提交为 `5284d6c`，接手时用 `git status -sb` 和 `git log -1 --oneline` 确认当前状态。

## 产品目标与已定交互

透视真实房间，手指靠近家具时，细枝从表面长出，贴着桌面分叉，绕到桌边并舒展嫩叶。用户偏好写实枝叶，保留叶脉、叶柄、卷曲、色差和柔和投影。

- 左右手分别识别。张掌约 0.1 秒，再单独伸直食指约 0.1 秒。指尖靠近有效表面时播种，默认沿指向探测 5 厘米，近距离优先取指尖附近的表面。无需按压。
- 每次手势只播种一次。抬手后枝条继续生长，重新张掌才能再次触发。丢失追踪后也要重新张掌。默认最多保留 12 株，退出应用后重置。

## 接手入口

仓库根目录下的 [Sprout](Sprout/) 才是 Unity 工程。使用 Unity `6000.3.29f1`，打开 [Sprout.unity](Sprout/Assets/Sprout.unity)。安装、运行和操作步骤见 [使用说明](Sprout/README.md)。[设计方案](Quest3-触碰生长方案.md) 包含后续设想，当前实现范围见下表。

| 位置 | 当前实现和排查重点 |
| --- | --- |
| [SproutApp.cs](Sprout/Assets/Code/SproutApp.cs) | Unity OpenXR Meta、AR Foundation、XR Hands 和 URP。Meta Core 与 MRUK 在原开发环境中未能注册，当前工程不依赖它们。检查空间数据权限、`LoadSpace` 和房间网格是否可用。 |
| [PlantGesture.cs](Sprout/Assets/Code/PlantGesture.cs) | 手指关节、张掌准备和单次触发。桌面鼠标会绕过手势和距离判断。 |
| [SurfacePath.cs](Sprout/Assets/Code/SurfacePath.cs) | 在第 8 层 `SproutSurface` 上取落点，沿表面迈小步，越过凸边时向回探测同一碰撞体。没有连续侧面时停下，避免跨空生长。 |
| [Shoot.cs](Sprout/Assets/Code/Shoot.cs) 和 [Vine.shader](Sprout/Assets/Code/Vine.shader) | 动态枝叶网格、六种叶片贴图、展开动画和投影。[Botanical.shader](Sprout/Assets/Code/Botanical.shader) 处理模拟桌面、静态遮挡和透视中的阴影。光源方向固定。 |

## 首轮真机测试

1. 确认头显开启手部追踪，已完成空间设置并扫描桌沿。运行 `adb devices`，确认目标设备状态为 `device`。若为 `unauthorized`，需佩戴者在头显内允许 USB 调试。按使用说明安装 `com.sproutlab.sprout` 并允许空间数据访问。
2. 检查双眼透视、手部识别和首次引导。若显示 `Planes only`，当前只有平面，无法验证绕边。先检查扫描覆盖和日志中的 `Sprout: room mesh count`，再排查路径算法。
3. 在距桌沿约 10 厘米处播种，从侧面观察薄桌板，检查有无穿模、悬空、根部漂移和阴影错位。再测柜体和墙面。记录扫描缺口或跨碰撞体时的表现。
4. 按左右手分别记录成功率和误触。建议目标为 20 次有效手势至少 18 次正确单发，20 次非目标手势最多 1 次误触。保持指向不重复播种。记录 10 株共存时的帧率和 CPU、GPU 帧时间，以 72 Hz 为初始目标。这些指标均待实测。

目前使用静态房间数据。动态手部遮挡、移动家具追踪、精确桌沿校准和跨次保存尚未实现。

## 验证与交付

- 0.2.0 的 Unity 自动检查通过 22 项。桌面示例验证了 4 根枝条、7,488 个三角面和桌边转弯，导出了 156 帧预览。该数据只对应这株模拟植物。
- Unity 菜单 `Sprout → Run smoke tests` 可复测手势逻辑和模拟表面。切换到 Android 后，`Sprout → Build Quest APK` 会运行检查并构建 ARM64、Vulkan 版本。
- 需要重现桌面预览时，在支持图形的 Unity 批处理会话中执行 `Sprout.Editor.RenderProof.Run`。同时打包使用 `Sprout.Editor.RenderProof.RenderAndBuild`，两者都需要图形设备，勿加 `-nographics`。
- `Sprout/Build/` 下的 `Sprout.apk`、`Desktop.png`、`Leaf-detail.png` 和 `Sprout-preview.mp4` 是本地生成文件，克隆仓库后需重新生成。
- 每次重要功能、技术决策或验证结论变化后，更新本文的当前状态、已知限制和下一步。将交接文档和对应改动一起提交，保留用户无关改动。公开仓库中不要记录设备序列号、私人房间数据或凭据。
