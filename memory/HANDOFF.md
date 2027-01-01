# MemoryLink · Windows PCVR 测试交接

2027-01-01 更新 · 源包 33fb359 · Quest 3 有线 Link

**三环和首版合照均有佩戴者实测。合照退出异常。新胡同场景已取得头显双视图运行日志，待佩戴者确认。** 本报告仅记录 MemoryLink，不涉及 Sprout 的 Android 构建。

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

## 真实照片 · 首版合照的两次测试

- 个人试玩未使用 ML Sharp。首版按构图手工估算深度和保护区，输出 299,832 个点，含 109,716 个保护标记。SPZ、JSON 配对和保护文件通过 preflight，Play.ps1 参数检查通过。深度模型下载未完成，未进行模型推理。
- 正式播放器以裸手模式加载 299,832 点，日志显示 preview=False。该字段表示配套元数据已被接受，不能证明头显显示成功。
- 首次渲染器为 AMD Radeon 610M，xrCreateSession 返回 XR_ERROR_GRAPHICS_DEVICE_INVALID，display=False、stereo=False。
- 后续为正式 EXE 保留独显偏好。本机 Acceptance/Share-*.json 的复核记录显示 RTX 4060 Laptop、D3D12、Meta OpenXR、有线 Link、每眼 2064 × 2272。佩戴者确认双眼可见、侧移视差正常、裸手跟随及触碰收手正常。照片可见，未运行合成对照。
- 自动摘要未识别 GPU 和有效双手。人工复核记录了加载后 224 次双手完整采样，末段双指尖有效采样为 0。关窗后清理卡住，强制结束，退出码 -1。保留 PlayerError 和 NotCertified，未测 FPS。

## 胡同场景 · 仅离线验证

沿用 Build/MemoryLink.exe，无 Unity 重建。第一张候选照单独生成至 Converted/Alley-VR。进入有线 Link 后正视前方，运行该目录下的 Start-Alley.cmd，默认裸手。保持左手松开，右手拇指与食指在 450 毫秒内捏合两次切换沉浸。旧合照与原图保留。

- 本地 Depth Anything V2 Small ONNX 用两种分辨率和镜像共四次推理。假设视点高 1.55 米，根据路面与墙角拟合相对逆深度，补偿正式播放器默认 0.42 倍缩放。中央路面高度差的第 5、50、95 百分位为 1.547、1.549、1.557 米，仅反映几何约束。天空、侧边与脚下部分来自估算和材质延伸。未拍到的遮挡面、背后和转角均不可靠。
- 场景共 744,513 点，345,229 个保护标记。preflight 检查通过 259 个文件、SPZ 配对与保护标记。Windows.ps1 -VerifyPlayer 和 Start-Alley.cmd check 均通过。使用工程 MemoryData.cs 解码，确认接受配套数据。独立重生成后 SPZ、JSON 和保护文件逐项哈希一致。
- CorridorProof.cs 在 CPU 上从三维点重新投影。正面、左右各 0.30 米并前移 0.15 米、正前方 1 米四张图的中央区域各有 470,610 个像素，剩余透射率大于 0.5 的像素均为 0。该指标只检查明显空洞。周边仍有接缝与纹理重复。Alley-Walk.mp4 为 960 × 720、24 fps、6 秒的离线移动预览，已解码检查 144 帧。没有模拟双眼、手势、运行时降采样或测量实际帧率。

### 本机复现

在解压的 MemoryLink 工程目录运行。需要 Python 3.13、NumPy、OpenCV 和 ONNX Runtime。使用 [ONNX 模型](https://huggingface.co/onnx-community/depth-anything-v2-small/tree/main/onnx) 中的 model.onnx，脚本校验 SHA-256。传入原始 1280 × 1706 竖版胡同照，输出目录必须尚未创建。墙面、门洞和地平线参数仅适用于本构图。

```powershell
$env:PYTHONPATH=(Resolve-Path Converted\DepthTest\deps).Path
$photo=Join-Path Converted (Get-Content Converted\shortlist-vr.txt -TotalCount 1)
py -3.13 -B ..\corridor.py $photo Converted\DepthTest\depth.onnx Converted\Alley-Check --step 2.35
py -3.13 -B Tools\preflight.py --scene Converted\Alley-Check\scene.spz
.\Converted\Alley-Check\Start-Alley.cmd check
```

使用 Unity 随附的 Mono 编译器，将 ../CorridorProof.cs 与 Assets/Core/MemoryData.cs 一起编译并引用 netstandard.dll 和播放器 Managed 目录内的 Newtonsoft.Json.dll。运行时将 MONO_PATH 指向该 Managed 目录，传入 scene.spz 和独立输出目录，可加 --move 生成 144 张 PPM 帧。

## 胡同场景 · 首次头显会话

使用正式 EXE 裸手模式和 Meta OpenXR，独立日志及 Share 快照留在本机 Acceptance。RTX 4060 Laptop、D3D12、744,513 点、preview=False。会话从 IDLE 进入 FOCUSED，单通道双视图，每眼 2064 × 2272，头部跟踪有效。启动初期 display=False 随后变为 True。

截至启动后约 84 秒，XR Hands 已运行，左、右手分别有 103、9 次完整关节及指尖有效采样，双手同时有效为 0 次。日志有场景隐藏和恢复，尚无进入沉浸记录。以上仅为运行中快照，未确认佩戴者实际观感、触碰、帧率或退出结果。沿用本地 Share 记录的 NotCertified 状态。

## 下一步

继续本次胡同场景测试，确认两眼门框和墙面是否对齐、轻微侧移时近门与巷尾的相对位移、地面高度和裸手沉浸切换。另查持续帧率和退出是否正常。原图、场景数据、预览、模型、构建产物与原始日志仅保留在本机。
