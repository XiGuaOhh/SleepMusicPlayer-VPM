# SleepMusic Player · 眠境音乐歌词播放器 (VPM)

**支持任意 VRChat 视频播放器（零第三方依赖）** 的开箱即用 GPU 音乐歌词舞台 VPM 扩展包——**无需使用底部控件栏**，可将纯歌词与封面舞台直接拖到任意播放器屏幕上自动适配大小与朝向！

## 二改分支说明与原作者致谢（`feat/apple-music-visual`）

### 致谢与开源协议
- 本分支基于上游仓库 [vrc-lpos/SleepMusicPlayer-VPM](https://github.com/vrc-lpos/SleepMusicPlayer-VPM)（基于正式版 `v1.1.16` / `e718c6e`，原作者：`vrc-lpos` / `xiaoxnmv`，**MIT License**）经原作者授权同意后进行 Apple Music 质感视觉与交互体验二次优化。
- 严格保留原仓库 [LICENSE](Packages/com.miaobai.sleep-music-player/LICENSE) 与 [package.json](Packages/com.miaobai.sleep-music-player/package.json) 中的原作者署名及 MIT 开源许可条款；内置歌词字体 `NotoSansSC-Medium.otf` 遵循 **SIL Open Font License 1.1** 开源协议。

### 本次二改核心改动清单
- **Apple Music 质感渲染与着色器管线**
  - 新增 `SleepBackdropPrefilter.shader`（24-tap `64×64` 一次性氛围预滤波）与双缓冲纹理 `RT_AmbientCurr_64` / `RT_AmbientPrev_64`，彻底消除带字封面的叠字重影，同时保证平面屏与曲面屏色彩 100% 一致。
  - 升级 `SleepAmbientBackdrop.shader`：4 层旋转流体光晕融合、前后首封面 Crossfade 融色、IGN 防色带微粒抖动。
  - 升级 `SleepAlbumCoverCard.shader`：新增 `_PrevMainTex`（配合 `RT_MusicCoverPrev_512`）实现封面本体与背光同步平滑 Crossfade、动态彩色漫反射外溢光晕、视角驱动 Fresnel 玻璃高光，以及无封面各向异性旋转黑胶（切入/切出黑胶均支持 smoothstep 平滑过渡）。
  - 新增 `SleepLiquidGlassUI.shader`：程序化 SDF 液体玻璃材质，支持任意宽高比锐利圆角、1px 顶部高光边框、折射色彩与 Crossfade / 无封面淡出联动。
  - 升级 `SleepDanmakuGPU.shader`：8 点柔和描边与左右 56px 边缘渐隐过渡。
- **TMP SDF 歌词引擎与丝滑雪坡动效**
  - 歌词舞台升级为 TextMeshPro Dynamic SDF 字体（`NotoSansSC_SleepSDF.asset`）搭配 `SleepTMPLyricSDF.shader`，支持非激活行真光学景深失焦模糊（`_BlurSoftness`）、上下舞台边缘渐隐与连续平滑包络逐字扫光（消除句尾回弹卡顿）。
  - 优化 `SleepMusicLyricsController.cs`：统一左对齐基准字号与缩放比例、Quintic 交错滚动动画与顶部离场平滑淡出；支持播放/暂停时封面在平面与曲面下原地柔缓缩放呼吸。
- **三/四套视觉主题、`PlayerData` 持久化与外围全局联动**
  - 新增 `SleepMusicThemeController.cs`，支持 **「眠境暗夜 / 鲜艳果味 / 封面自适应 / 极暗微光」** 四套主题平滑过渡；其中新增第 4 套 **「极暗微光」** 专为 VR 极暗睡眠场景提供低亮度月白视觉体验。
  - 新增 **VRChat `PlayerData` 本地持久化**：自动记忆本地玩家的主题选择与省电降载开关（仅在 `Utilities.IsValid(player) && player.isLocal` 且非离线模式生效）。
  - 「封面自适应」模式下，外围液体玻璃部件（底部控制条、设置行、主题按钮、右侧播放列表）及高亮歌词色同步跟随切歌 Crossfade 融色；切至无封面黑胶时同步平滑回落至中性暗玻璃与暖金色。
- **AudioLink 零依赖低音律动、长歌词防截断与 Quest/省电优化**
  - `SleepAmbientBackdrop.shader` 与 `SleepAlbumCoverCard.shader` 内置零依赖 `SampleAudioLinkBass()`，场景存在 VRChat AudioLink（`_AudioTexture` 宽度 `>= 16`）时自动驱动氛围光斑与背光随低音呼吸律动，无 AudioLink 时零开销静默回落。
  - `SleepMusicLyricsController.cs` 在 `SwitchLyricLine` 中加入按右侧栏宽自适应缩字（`0.62 ~ 1.0`），超长中英混合歌词不裁切不溢出且 GPU 逐字扫光 `_TextWidth` 全程精准对齐。
  - 全量运行时 Shader 属性写入（主题/歌词/弹幕控制器 `99+` 处调用）重构为 `VRCShader.PropertyToID` 缓存，消除每帧字符串哈希 lookup。
  - 新增 **Quest / 移动端性能降载模式**（`_PerformanceMode` 与 `SHADER_API_MOBILE` / `SHADER_API_GLES3` 自动分支）：背景流体缩减至 2 层并跳过 IGN 抖动、歌词跳过外围辉光、封面保留轻量 Fresnel 反光。
- **一体版控制栏与设置行优化**
  - 升级 `SleepMusicPlayer (All-in-One).prefab` 与 `SleepPlayerUIController.cs` 的液体玻璃材质与 `CanvasGroup` 缓动动画（进度条与音量抽屉展开/收起、设置行自动折叠、HUD 自动隐身）。
  - 在 `SettingsRow_Container` 内新增「主题切换」圆角液体玻璃按钮并重排 4 组控件对称居中布局，消除按钮越界与 9-slice 白线拉伸伪影。
- **曲面屏非均匀缩放与 VizVid 1.8.3 兼容性修复**
  - 全部 7 个曲面着色器新增基于 `unity_ObjectToWorld` 缩放比自动计算的 `zScaleFix`，修复 `All-in-One` 下非均匀 Z 轴缩放导致的曲面畸变，并按世界尺度折算 `CurvedCoverMesh` 前置偏移。
  - 在 `ReadPlayerVar()` 中增加 `GetProgramVariableType(varName) != null` 安全前置探测，彻底消除配合 VizVid 1.8.3 轮询状态时疯狂打印 `Could not find symbol` 的红字报错。
- **离线视觉预览与 ClientSim 测试工作流**
  - 新增 `Editor/SleepVisualPreviewWindow.cs` 与 `Runtime/SleepVisualPreviewDriver.cs`：支持菜单一键升级预制体、创建离线预览场景、创建含 `VRCWorld` 的 **ClientSim 联机测试场景**（`Tools -> 眠境音乐播放器 -> 4. 创建 ClientSim 联机测试场景`），以及调试窗内日文/韩文/生僻字 TMP **Fallback 字体一键绑定**。

---

### Apple Music 质感四主题 / 融色 / 长歌词 / 曲面实机预览
![Apple Music 视觉效果预览](docs/preview-apple-music.gif)

![纯歌词与封面舞台实机渲染预览](docs/preview-stage.gif)

### GPU 弹幕叠加层实机动态预览（真实 B 站视频 [`BV1iiWi6oE9b`](https://www.bilibili.com/video/BV1iiWi6oE9b) 弹幕）
![GPU 弹幕叠加层实机动态预览](docs/preview-danmaku.gif)

## 核心特性
- **纯歌词与封面舞台（无底部控件栏，适配任意播放器）**：内置独立 `SleepMusicStage (Lyrics & Cover Only).prefab`，仅负责 **GPU BC1 封面解码、流体光晕氛围背景与逐字暖金歌词展示**，不接管也不遮挡原播放器的控制栏。
- **拖拽自动绑定 + 屏幕自适应 + 反面防护与诊断**：直接拖到任意播放器（**VizVid / ProTV / YamaPlayer / IWsync / USharpVideo / 原生 `VRCVideoPlayer`**）下即可自动绑定底层播放器、自动对齐目标屏幕大小与正面法线（自动抵消父级负缩放防止镜像/反面），并提供 **「翻转 180°」** 与 **一键诊断检查**（排查未绑定、负缩放反面、音频静音、材质缺失等常见问题）。
- **2 行毛玻璃智能胶囊 UI**：音量点击展开抽屉、齿轮设置防抖自动收起、播放时自动隐藏输入框文字避免与时间戳重叠。
- **GPU 高性能视频弹幕引擎（`1.1.6-beta.2` 升级，最高 10,000 条不掉帧）**：兼容 `/v3/vrc-danmaku` 与 `/v4/vrc` 弹幕接口，支持最高 **10,000 条弹幕分帧无卡顿解析** + **80 槽位 GPU 顶点驱动滚动 + GPU 4 点片段描边 + GPU 硬件裁剪**（单 DrawCall 批处理、零 `Outline` 顶点膨胀、飞行期间零 Canvas 重建），12 轨道防重叠滚动 + 顶/底部固定弹幕、24 位 RGB 颜色还原、暂停定格与拖动二分定位。
- **GPU BC1 封面解码 & 无重影流体光晕背景**：单 Pass GPU 解码 `wimbc1png1` 数据图集，开启硬件自动 MipMap + 36 点黄金角圆盘流体模糊，彻底消除带文字封面的叠字重影，同时左侧封面卡片保持 Mip 0 100% 锐利。
- **GPU 逐字暖金扫光歌词**：兼容网易云 YRC / 酷狗 KRC / QQ 原生 QRC 逐字时间轴，无逐字时自动启用音节感知拟真唱速，支持双语翻译、5 行 Apple Music 风格平滑上滑与纯音乐居中黑胶模式，播放 B 站/YouTube 等视频时自动隐身绝不遮挡画面。
- **VRC 中文性能与错误码日志**：实时输出网络拉取耗时、GPU 封面解码耗时、切行渲染耗时、逐字上色耗时以及 `402 / 404 / 502` 等 HTTP 状态码中文说明。
- **一键替换域名与音乐池设置工具**：支持在 Inspector 或菜单 `Tools -> 眠境音乐播放器 -> 接口与音乐池一键配置` 一键更换域名、世界 ID、路径模板与池槽位数量（`1 ~ 500`）。

## 快速使用（VCC / ALCOM）
1. 在 VCC 或 ALCOM 中添加本仓库的 VPM Listing 地址：
   - 本仓库 VPM 地址：`https://vrc-lpos.github.io/SleepMusicPlayer-VPM/index.json`
   - 依赖：仅 `com.vrchat.worlds >= 3.7.0`（无需安装任何特定视频播放器！）
2. 在项目里安装 **SleepMusic Player (眠境音乐歌词播放器)**。
3. 在 Unity 场景中右键 **`GameObject -> 眠境音乐播放器 -> 创建开箱即用播放器`**（或直接拖入 `Packages/com.miaobai.sleep-music-player/Prefabs/SleepMusicPlayer (All-in-One).prefab`）。
4. 选中 `SleepMusicLyricsController`，点击 **「一键自动绑定场景内任意播放器」**（若使用自定义播放器，也可手动填入 `customUrlVarName` 或直接调用 `SetExternalUrl(VRCUrl)`）。
5. 打开菜单 **`Tools -> 眠境音乐播放器 -> 接口与音乐池一键配置`**，填入你的接口域名、世界 ID 与槽位数量，点击 **「一键替换并同步到场景」** 即可上传测试。

## 自动发版与 VPM 镜像同步（GitHub Actions）
- 修改 `Packages/com.miaobai.sleep-music-player/package.json` 中的 `version`（例如改为 `1.4.0`），提交后推送对应 Tag：
  ```bash
  git tag v1.4.0
  git push origin main --tags
  ```
- GitHub Actions（`.github/workflows/release-vpm.yml`）会自动：
  1. 打包带完整 `.meta` 文件的 `com.miaobai.sleep-music-player-<version>.zip`；
  2. 计算 `zipSHA256` 并发布 GitHub Release；
  3. 自动更新 `docs/index.json`（VPM Listing）与 `docs/index.html`（一键添加 VCC 页面）并同步到 GitHub Pages。
