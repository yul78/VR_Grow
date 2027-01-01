# MemoryLink · Windows PCVR 测试交接

2027-01-01 更新 · 源包 33fb359 · Quest 3 有线 Link

**胡同场景推荐使用独立网格地面版 Converted/MeshLab/Start-Mesh.cmd。佩戴者已确认本次整体体验正常。** 保留流畅版作为点云对照。三环和首版合照均有佩戴者实测，合照退出异常。本报告仅记录 MemoryLink，不涉及 Sprout 的 Android 构建。

## 新会话从这里接手

**第二张草地步道已完成独立构建和离线复测，下一步是 Quest 3 有线 Link 佩戴验收。** 先进入 Link，正视前方，双击桌面「走进记忆－草地步道」。使用 Converted/MeadowLab/Start-Meadow.cmd 和 Converted/Meadow-Path，默认裸手。F 切换参照十字，I 切换沉浸，非沉浸时空格重新定位。胡同入口保留，无须重测三环。第三张尚未制作。

工作仓库为 `E:\VR`，分支 `main`。本项目的交接文件是 `E:\VR\memory\HANDOFF.md`。不要修改旁边的 Sprout。下文没有另行说明时，运行文件的相对路径均从 `E:\VR\memory\MemoryLink-PCVR-33fb359` 计算。这个解压目录在根仓库显示为未跟踪，属于已有本机工作区，勿整体暂存、清理或重新解压覆盖。GitHub 上的代码和记录不包含本机素材及构建。

### 切换会话前核对过的本机状态

- 桌面快捷方式 **走进记忆－老家胡同** 已创建并核对，指向 `Converted\MeshLab\Start-Mesh.cmd`。先进入有线 Quest Link，再双击快捷方式。它会加载指定原图、`Converted\Alley-Walls\scene.spz` 和独立播放器 `Converted\MeshLab\Build\MemoryLink.exe`。保留 `..\MeshProbe\Start-Mesh.ps1` 和原来目录结构。聚焦播放器后按 F 切换青色十字，I 切换沉浸，非沉浸时按空格重新定位。旧的 `Build\MemoryLink.exe` 和 `BuildSmoke` 均不用于这个快捷方式。
- 交接时已通过 `Start-Mesh.ps1 -CheckOnly`，未重启播放器。上一次真机结果见下文「网格版后续有线 Link 实测」及本机 `Acceptance\Share-*.json` 中 `Review.Scene=MeshLab` 的报告。总体反馈为 `ReportedOK`，独立分项仍未逐一确认，保留 `NotCertified`。地面本身没有点云消散效果。
- 使用 Unity 6000.0.62f1、Windows x64、D3D12、Meta OpenXR、RTX 4060 Laptop 和 Quest 3 有线 Link。编辑器位于 `D:\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe`。显卡偏好按 EXE 路径保存，换路径后核实渲染器。草地版完成后 E 盘约余 1.5 GiB，复制工程或重建前先核对磁盘余量。

### 候选照片与起步命令

本机 `Converted\shortlist-vr.txt` 有三行，内容相对于 `Converted`。已核对三张原图存在。保持清单和原图不变，尤其不要覆盖第一行对应的原图。

| 行号 | 画面 | 进度 |
|---|---|---|
| 1 | 老家胡同，1280 × 1706 竖图 | 网格版已获得佩戴者整体确认 |
| 2 | 蓝天下的草地、步道、行人与远处浅色建筑，1706 × 1280 横图 | 独立网格版待真机确认 |
| 3 | 建筑台阶上的毕业合照，近处有植物和人物，1706 × 1280 横图 | 留作后续候选 |

以下 PowerShell 命令只读核对环境、定位第二张，并检查第一张的启动依赖。

```powershell
Set-Location -LiteralPath 'E:\VR\memory\MemoryLink-PCVR-33fb359'
git status -sb
$choices = Get-Content -LiteralPath 'Converted\shortlist-vr.txt'
$nextPhoto = (Resolve-Path -LiteralPath (Join-Path 'Converted' $choices[1])).Path
Get-Item -LiteralPath $nextPhoto, 'Converted\DepthTest\depth.onnx'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ..\MeshProbe\Start-Mesh.ps1 -Project . -Photo (Join-Path 'Converted' $choices[0]) -CheckOnly
```

### 草地步道 · 第二张离线结果

- 本机单独做横图两种尺寸与水平翻转共四次推理。按建筑长边和行人眼高估计地平线 y ≈ 568 + 0.024(x − 853)，假设焦距 1310 像素、眼高 1.55 米。草地、步道用同一固定平面，保留纹理与多级过滤。高草起伏未重建。主要行人、车辆和部分树木按落地点分层，从地面纹理移除后沿行填补遮挡。远景用模型相对深度估计。人物侧面、树间空隙和远处小物体仍可能出现拉伸或接缝。侧面和脚下用原图延伸，有纹理重复，背后和头顶覆盖有限。
- 412,371 点、71,439 个保护标记。原包 259 项预检、场景配对、工程解码、地面纹理哈希和启动检查通过。独立重跑推理后场景、标记、元数据和地面 PNG 一致。共享编码器改动后，用原深度缓存重算胡同墙面，三份场景数据一致。旧入口 CheckOnly 仍通过，旧快捷方式哈希未变。两张图的素材、缓存和构建均只保存在本机。
- 单独初始化 MeadowLab。无图形模式验证 Prepare 失败，换 D3D12 后通过。最终 Unity Setup、Validate、Build 均有 MEMORY_OK。仅为新 EXE 添加高性能 GPU 偏好。未启动新播放器，显卡、双眼、地面对齐、帧耗时、手势与佩戴者感受待测，保留 NotCertified。
- CorridorProof --meadow 按实际着色器在计算椭圆前剔除中心超出 1.6 倍裁剪范围的点，并近似合成固定地面。初版未模拟该剔除时转头会出现超大点。统一剔除后，侧向延伸改进前后右转 45° 的中央低覆盖像素从 109,364/460,800 降至 0。最终 11 个视角均无包围框超过画面 10% 的点，前移 1.95 米并左移 0.28 米时中央低覆盖为 5/460,800，其他均为 0。仅为 CPU 静态检查，地面用最近邻采样，未模拟双眼、实际过滤或运动稳定性。本机 preview.png 和 views.jpg 在 Meadow-Path 内。
- 复现时按下文胡同副本步骤新建 Converted/MeadowLab，Setup 后运行 ..\MeshProbe\Install.ps1 -Project . -Meadow，再用 -force-d3d12 执行 Validate 和 Build。使用上文工作目录，设置 PYTHONPATH 为 Converted/DepthTest/deps，运行 py -3.13 -B ..\meadow.py Converted/Meadow-Path（要求新目录）。用 Tools/preflight.py --scene Converted/Meadow-Path/scene.spz 和 Converted\MeadowLab\Start-Meadow.cmd check 预检。按下文编译 CorridorProof，传入 scene.spz 所在路径、包含 ground.rgb 的同一目录和 --meadow。重试使用其他空目录，不覆盖已交付版本。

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

## 胡同场景 · 原版离线检查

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

佩戴者随后反馈走近时卡顿、重影或花屏。自适应质量先后降到 1、2、3 级，切换时 GPU 分别耗时 16.27、26.96、21.15 毫秒。多个 10 秒窗口中应用更新率约 36 Hz。经许可正常请求关闭，进程已退出，未强制结束，未取得退出码。

## 胡同场景 · 流畅版修复和有线 Link 复测

原离线工具跳过了中心远在屏幕外的点，旧预览无法反映镜头靠近时的灰雾。修正后的 CorridorProof.cs 按播放器的 0.025 米近裁面检查屏幕外点，加上 --near 可渲染九个视角。在前进一米的同一视角下，投影椭圆的屏内包围框超过画面 10% 的点从 904 个减至 0。流畅版九个视角均为 0。包围框仅用于识别异常投影，不能据此推算 GPU 耗时或排除 Link 传输因素。

- 使用原命令并换新输出目录、参数改为 `--step 4 --light`。减小近处表面起伏，限制高斯点尺寸，沿表面细分稀疏区域以减轻网格。490,982 点、186,287 个保护标记，原场景保留。源文件预检 259 项、场景解码、启动参数和两版重新生成配对一致性均通过。原正式 EXE 未修改。
- 使用 -renderStats 启动，RTX 4060 Laptop、D3D12、双视图、每眼 2064 × 2272，保护数据已接受。前三个完整 RENDER 窗口共 30.037 秒、2,163 应用帧，约 72 帧/秒。GPU 均值分别 2.797、3.354、3.417 毫秒，最高 4.151 毫秒。2,161 次有效 GPU 采样均未超过 13.89 毫秒，缺失 2 次，未触发降画质。应用帧数无法证明头显逐帧送达。两次走动路径未严格匹配。
- 佩戴者明确确认复测顺畅，花屏和重影消失。当前仅通过此次运动观感复测。两次本地 Share 报告分别记录问题和复测，保留 NotCertified。双手有同时有效样本，尚未单独验收分眼、触碰、沉浸切换或流畅版退出。

## 胡同场景 · 路面稳定性复测

流畅版消除大面积花屏后，佩戴者仍观察到路面边缘像素抖动、整块路面看似平移。后续有一个 10 秒窗口出现 70 个 GPU 超预算样本，峰值 96.545 毫秒，无法据此归因。流畅版已按许可正常请求关闭，进程退出，未强制结束。

- 独立生成 Converted/Alley-Floor，使用 `--stable-floor`，包含流畅版近景限制。近处路面采用 7 毫米交错采样、固定高度、薄高斯点及颜色预滤波，标记为受保护区域。620,524 点，364,065 个保护标记。标定高度仍假定为 1.55 米，未根据实际物理地面做配准。
- 两个版本各用 CorridorProof 的 `--floor` 输出一对视图，再运行 `py -3.13 -B ..\floor_check.py <流畅版检查目录> <固定路面版检查目录>`。将相同地面位置的像素亮度对齐比较，差值超过 8/255 的比例，中央由 1.574% 降至 0.410%，右侧由 6.274% 降至 1.462%，左侧由 2.296% 降至 0.004%。仅反映这两个合成视角，不测量头显中的整体位移。九视角未出现超过画面十分之一的投影包围框，宽视角顶部仍有空白。
- 固定路面版已通过 preflight、数据配对、工程解码与启动参数检查。使用原 EXE 和 -renderStats 进入有线 Link，单通道双视图，每眼 2064 × 2272。前三个完整窗口共 30.022 秒、2,157 应用帧，2,153 个有效 GPU 采样，4 个缺失，峰值 6.460 毫秒，没有触发自动降画质。

- 佩戴者确认近处略有改善，远处问题仍在。本版只覆盖到 4.65 米。按许可正常关闭播放器后，切至独立巷尾版。

## 胡同场景 · 巷尾版

使用 `--full-lane`，保留近景处理，把平面延伸至估算的 31.5 米，按距离调整纵横采样并让墙脚贴合路面。为减轻高反差边缘闪动，远处地面纹理做了适度平滑。672,375 点，424,350 个保护标记，独立文件夹 Converted/Alley-Lane。近处版与巷尾版均可从缓存深度复现同样的场景、标记和配套数据。

同一组 `--floor` 和 floor_check.py 额外检查 4.7 至 25 米的两张合成视图。近处版到巷尾版，亮度差超过 8/255 的比例在远处中央从 9.634% 降至 0.529%，远处右侧从 5.905% 降至 4.482%，远处左侧从 11.040% 降至 8.411%。近处中央从 0.410% 降至 0.383%。九个离线视角未发现占画面十分之一以上的投影包围框。这些结果会受纹理平滑影响，不能作为整体无滑移的证据。

正式 EXE 保持不变。巷尾版通过预检、解码及参数检查，在 RTX 4060 Laptop 上进入双视图，每眼 2064 × 2272。前两个完整计时窗口合计 20.009 秒、1,436 应用帧，1,434 个有效 GPU 样本，2 个缺失，峰值 5.381 毫秒，无自动降画质。之后窗口失焦，未纳入连续性能统计。

**巷尾版佩戴者复测未通过。** 反馈整块地面左右平移，而且画面变模糊。离线亮度变化下降不能证明头动时场景稳定。保留流畅版作为清晰度对照，不用巷尾版替换它。三次不同版本的反馈及运行证据分别保存在本机 Acceptance 下的 Share 文件。

## 独立网格路面实验

在明确许可下单独初始化 Converted/MeshLab 并构建 Windows x64 OpenXR 测试播放器。没有替换原 Build、修改原 Unity 工程源码或改动 Sprout。仅为新 EXE 路径追加高性能 GPU 偏好。原巷尾播放器正常请求关闭后退出，未强制结束。

本机入口为 Converted/MeshLab/Start-Mesh.cmd。有线 Link 中正视前方，观察三处青色十字与纹理和墙脚的相对位置。聚焦电脑窗口后按 F 可切换十字。十字是单独的网格，与地面共享场景坐标，只验证相对漂移，不能独立验证现实世界配准。若一起移动，需进一步核对追踪原点与实际地面。单张照片的边缘延伸仍是估算。

- 从原图按固定相机内外参投影到写入深度的地面网格，纹理使用多级过滤，各向异性上限 8。超出画幅的近地面镜像延伸并淡出。仅将建筑等保留为点云，路面本身不再支持点云吹散或触碰消散。只在 XR 报告 Floor 原点且头高合理时对齐虚拟地面，否则仍用初始头部下方 1.55 米。未在头动时反复定位。
- 用 15,000 个离线坐标检查投影与逆投影往返。Unity 6000.0.62f1 的 Setup、Validate、Build 均返回 MEMORY_OK，独立播放器验证通过。343,308 点配套校验及原包 259 项检查通过，纹理运行时从本机读取，未打包进游戏。

### 复现测试副本

1. 在原工程下新建空的 Converted/MeshLab，复制 Assets、Packages、ProjectSettings、Windows.ps1 到副本。仅对副本用 Unity 6000.0.62f1 执行 MemoryBuild.Setup，目标 StandaloneWindows64。
2. 从原工程目录调用 `..\MeshProbe\Install.ps1 -Project .`。再对副本依次执行 MemoryBuild.Validate 与 MemoryBuild.Build。安装器不覆盖已有测试版 EXE。
3. 用上文的本地原图与模型参数生成到新的 Converted/Alley-Walls，使用 `--step 3.45 --walls`。此场景移除了地面点，必须配合网格版。调用 `..\MeshProbe\Start-Mesh.ps1 -Project . -Photo $photo -CheckOnly` 检查，去掉 -CheckOnly 启动。将运行记录和头显观察分开保存。

首次启动独立版已确认 RTX 4060 Laptop、D3D12、meshReady=True、mipmaps=11 和墙面点云载入。Windows 显示 USB 数据接口就绪，但启动约两分钟后 OpenXR 仍为 IDLE，display=False、tracked=False、stereo=False。此时不能确认双眼图像、实际地面对齐、帧耗时或稳定性。已记录独立 Share 快照。

### 网格版后续有线 Link 实测

同一次运行稍后从 IDLE 进入有效追踪。单通道双视图，每眼 2064 × 2272。日志确认 floorOrigin=True、floorAligned=True，使用了 OpenXR 地面原点。XR Hands 已运行，记录到一次场景隐藏与恢复。佩戴者反馈整体正常，已更新本地 Share 报告。未把总体反馈拆成逐眼、相对滑移和裸手触碰三项独立验收。

唯一完整的 RENDER 窗口长 10.011 秒，应用提交更新 721 帧，约 72 帧/秒。719 个有效 GPU 样本平均 1.939 毫秒，峰值 3.959 毫秒，缺失 2 个，没有自动降画质。仅为短时应用侧数据。之后 XR 会话回到 IDLE，未验证播放器退出或长时间稳定性。

## 下一步

进入草地步道后核对 Acceptance/MeadowMesh-*.log 中的渲染器、meshReady、floorAligned、双视图、追踪及连续 RENDER 窗口。请佩戴者确认左右转头时草地与青色十字是否一起滑动、侧移时近处行人与远楼的视差、步道清晰度和裸手交互。单独记录日志证据与现场反馈，保留胡同基线。
