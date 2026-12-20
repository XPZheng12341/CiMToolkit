# TaiChi＋正念冥想 VR 资源包使用说明

## 内容概览

本资源包从 `Assets/Scenes/bezier/step1 1.unity` 提取 TaiChi 运动与正念冥想所需的核心内容。核心入口为：

`Assets/TaiChiMeditationToolkit_Export_Rebuilt/Prefabs/TaiChiMeditationSystem.prefab`

预制体保留以下关键对象及其内部引用：

- `Directional Light (1)`：绑定 `DayToDuskTransition`，用于光照与昼夜过渡。
- `xianglu`：香炉、燃香粒子和相关控制组件。
- `character` 与 `Ch41_nonPBR`：虚拟导师模型、Animator 与 TaiChi 动作引用。
- `Particle System (1)`：呼吸球，绑定 `BubblePulse` 周期缩放效果。
- `ModeSwitcher`：TaiChi 练习切换至冥想阶段的控制器；通过 Inspector 中的持续时间相关参数调整 TaiChi 阶段时长。
- `character controller`：绑定 `VRCharacterAnimation`，用于启动导师动作。
- `DynamicCurve_left`、`DynamicCurve_right`、`LeftHandGuidance`、`RightHandGuidance`：双手动作引导线、Bezier 轨迹及美化粒子效果。
- `XR Origin (XR Rig)`、`XR Interaction Manager`：XR 交互基础设施；左右控制器下的 `ControllerDrawLine` 与 `ControllerDrawLine2` 负责扣动扳机时的画线逻辑。
- `bgmcontroller` 与 `Canvas-cheers`：音频与提示流程的辅助对象。

同时包含 `Assets/Scenes/bezier` 中的全部脚本，以及 `TaiChiHandTrajectoryExtractor.cs` 和 `TaiChiTrajectoryGuideScorer.cs` 两个扩展脚本。

## 导入方式

### 推荐：导入 UnityPackage

1. 使用 Unity 2022.3.62f1 或兼容版本打开目标项目。
2. 先按 `依赖包清单.md` 安装所需 UPM 包。
3. 双击 `TaiChiMeditationToolkit.unitypackage`，或在 Unity 中选择 `Assets > Import Package > Custom Package...` 导入。
4. 在 Project 面板中找到 `Assets/TaiChiMeditationToolkit_Export_Rebuilt/Prefabs/TaiChiMeditationSystem.prefab`，拖入目标场景。
5. 为导入场景补充地面、环境和你自己的 UI；避免同时保留两个 XR Origin 或 XR Interaction Manager。

### 直接使用整理后的 Assets 文件夹

将本目录中的 `Assets` 文件夹内容合并到目标 Unity 项目的 `Assets` 文件夹。必须同时复制 `.meta` 文件，以保持资源 GUID 和预制体引用一致。完成后在 Unity 中执行 `Assets > Refresh`。

## 使用与配置

- 在 `ModeSwitcher` 中调整 TaiChi 阶段的时间参数，以控制从动作练习转入正念冥想的时机。
- `xianglu` 的两根香用于呈现时间流逝；请保留其子对象、粒子系统和材质。
- 确认 XR Origin 下的左右控制器分别保留 `ControllerDrawLine` 与 `ControllerDrawLine2`，并绑定正确的 Input Action。
- 使用手部轨迹引导时，保留 `DynamicCurve_left`、`DynamicCurve_right`、`LeftHandGuidance`、`RightHandGuidance` 及其子对象。项目也支持关闭引导线的练习方式。
- TaiChi 动作资源位于 `Assets/Animo/AA_taichi/Animations`。需要为新角色生成手部轨迹时，添加 `TaiChiHandTrajectoryExtractor`，指定 Humanoid Animator 后，从组件菜单执行轨迹提取。
- 如需对用户画线与引导线进行评分，可添加 `TaiChiTrajectoryGuideScorer`，分别配置左右手控制器、输入动作、引导 LineRenderer 和独立的记录 LineRenderer；结束时调用 `FinishSessionAndScore()`。

## 说明

本包刻意不包含原始大场景中的环境、镜像相机、Cinemachine 轨道和 Kinect 等非核心内容。导入后可根据新场景的布局重新定位 `TaiChiMeditationSystem` 的子对象。
