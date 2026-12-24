# Sprout · 触生

Quest 3 混合现实原型。先让头显识别已扫描的房间，张开手掌再只留食指伸出。靠近桌面时，嫩枝从指尖对应的表面长出，沿真实网格延伸。每次手势只种一株。

## 0.2 版的枝叶

[近景](Build/Leaf-detail.png) · [桌边全景](Build/Desktop.png) · [生长动画](Build/Sprout-preview.mp4) · [上一版](Build/v0.1/Desktop.png)

叶片的颜色、轮廓和细微凹凸来自 ambientCG 的 [Leaf Set 004](https://ambientcg.com/view?id=LeafSet004)，采用 CC0 素材。六种叶形共用一组贴图。叶柄、枝节、叶面卷曲和新叶舒展由 Unity 程序生成。每株植物在长出枝叶前先估算相邻叶片占用的空间，减少相互穿插。枝条从木质的棕色过渡到梢端的黄绿色。

桌面演示采用 Poly Haven 的 [Oak Veneer 03](https://polyhaven.com/a/oak_veneer_03) 木纹。Quest 里仍然使用透视看到的真实桌面。光照采用固定方向的柔和日光，能在扫描表面投下阴影，暂时不会随真实窗户或室内灯光自动调整。真机需检查双眼透视、阴影位置及多株同时生长时的帧率。

## 在 Unity 中试看

1. 用 Unity Hub 添加本目录，选择 Unity 6000.3.29f1。打开 `Assets/Sprout.unity`，按 Play。
2. 在 Game 窗口左键点桌面。建议点靠前的桌边往里约 10 厘米处，观察枝条生长、分叉、发叶与转弯。也能点击左侧柜子和后方墙面。按 C 清空。
3. 选中场景中的 Sprout 对象可调 Reach（有效距离，默认 0.05 米）、Speed（速度）、Length（主枝长度）和 Capacity（同时保留的植株数）。电脑鼠标直接选落点，跳过手势和距离判断。
4. 运行菜单 Sprout → Run smoke tests 可重复验证手势和贴面算法。桌面测试不需要连接头显。

## 在 Quest 3 上体验

1. 开启手部追踪，通过头显的空间设置扫描房间。有条件时从斜侧面补扫桌沿、桌板侧面和下沿。保持家具位置不变。
2. 在已开启开发者模式、通过 USB 调试授权的 Quest 3 上安装 `Build/Sprout.apk`。可用 Meta Quest Developer Hub 安装，或在项目目录的 PowerShell 中运行下方命令。它只适用于本机的 Unity 安装路径。
3. 从头显应用库的未知来源打开 Sprout，允许访问空间数据。未发现房间时应用会尝试请求系统扫描。若返回后仍没有表面，完成空间设置后重开应用。
4. 摊开一只手约 0.1 秒，再收拢中指、无名指和小指，拇指自然内收，只伸直食指并保持约 0.1 秒。沿食指指向接近桌面 5 厘米以内。无需按压。左右手分别计数，保持指向不会连续播种，再次张开手掌即可准备下一次。
5. 首次成功播种后引导文字消失。最多保留 12 株，下一株会替换最早的一株。退出应用后重置。

```powershell
$adb = 'D:\Unity\Hub\Editor\6000.3.29f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
& $adb devices
& $adb install -r .\Build\Sprout.apk
```

## 开发与验证

- Android 应用 ID 为 `com.sproutlab.sprout`。使用 OpenXR Meta、XR Hands、AR Foundation、Vulkan 和 ARM64。切换到 Android 后，菜单 Sprout → Build Quest APK 会应用原型的 XR 构建配置、运行检查并打包。
- `PlantGesture.cs` 负责各手指关节和手势复位。`SurfacePath.cs` 负责落点、步进与转角。`SproutApp.cs` 负责权限、房间和植株管理。`Shoot.cs` 和 `Vine.shader` 负责枝叶网格、材质和动画。`Botanical.shader` 处理桌面材质及透视中的静态遮挡和阴影。第 8 层 SproutSurface 专用于可生长表面。
- 使用 Quest 保存的静态网格。若只有平面，引导显示 Planes only，枝条在平面边缘停下。扫描缺口、圆化的棱角和桌板过薄都可能影响贴合。动态手部遮挡、家具移动追踪、跨次保存和精确桌沿校准尚未实现。
- 真机重点测试左右手、手势切换和悬停误触。建议先在离桌沿 10 厘米处播种，侧看是否穿模，再沿桌走动观察根部漂移。建议记录 20 次单发的成功次数和 10 株共存时的帧率。
