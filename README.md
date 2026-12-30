# 游园：修缮志 · 第零章

![月门版开始页](Docs/images/portal.jpg)

一堵塌墙，能让人一眼望穿后院。把它修好，反倒要绕个弯。到山亭再试试减法，剪去挡眼的两枝藤，园外的塔就进来了。

这是苏州园林探索解谜游戏《游园》的月门版工程。玩家在兴盛与衰败之间行走，借工具、补花窗、修断桥，用相机记录六种造景。整座园子是《修缮志》的第零章。

## 先打开这里

1. 选择分支 `codex/chapter-zero-moon-gate`，使用 Unity 2022.3.62f3。
2. 在 Unity Hub 添加 [RecoveredGarden/ExportedProject](RecoveredGarden/ExportedProject)。
3. 打开 [level0.unity](RecoveredGarden/ExportedProject/Assets/Scenes/level0.unity)，点击播放。开始页会自动叠加独立的月门场景。
4. 进入教学，或直接开始。用 WASD 行走，E 互动，T 换时，R 开关相机，左键拍照，Tab 看影册，F5 保存。

## 文档与图纸

[阅读 20 页《游戏设计与工程手册》](Docs/Handbook.pdf) · 含可点击目录、游园实景和四张技术图。

| 想了解什么 | 去哪里看 |
| --- | --- |
| 目标、规则、八处游线和六景 | [游戏设计书 GDD](Docs/GDD.md) · [游玩流程图](Docs/diagrams/flow.svg) |
| 美术、镜头、交互和声音 | [场景与体验设计](Docs/Design.md) |
| 类之间的依赖及关键调用顺序 | [软件设计与 UML](Docs/Architecture.md) · [类图](Docs/diagrams/classes.svg) · [快门时序图](Docs/diagrams/photo.svg) · [续游状态图](Docs/diagrams/resume.svg) |
| 编辑图纸 | [Mermaid 源文件与 SVG](Docs/diagrams) |
| 从源码准备两端构建 | [打开与构建](Docs/Build.md) · [减重与构建工具](Tools/MoonBuild) |
| 验收边界、包体及测试方法 | [测试与复测](Docs/QA.md) · [八轮菜单数据](Docs/data/menu.csv) |

## 交接边界

工程保留可编辑资源。769 项发行替代资源单独存放，构建工具只对仓库外的工作副本操作。首次导入会重新生成 Unity 缓存。当前仓库内容不包含签名私钥、聊天配置、玩家进度或新生成的发行包。

[上一维护版本](https://github.com/HECAI200510/Suzhou-Garden/tree/dac0994) 的资料仍可查阅。仓库里更早的演示、启动器和换机说明按原历史保留，月门版请使用上面的入口。