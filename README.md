# 游园：修缮志 · 苏州园林

在园林中游览、拍摄和修缮，透过窗洞取景，完成牌匾、石景和书斋等互动。

[下载与试玩](https://github.com/HECAI200510/Suzhou-Garden/releases/tag/snapshot-2026-12-25) · [换机与维护](PORTABILITY.md) · [全部项目](https://github.com/HECAI200510/Game-Projects)

**Unity 2022.3.62f3**　`RecoveredGarden/ExportedProject`　`Assets/Scenes/level0.unity`

从已有 Windows 游戏包恢复的工程已修复台阶、坡面、树冠和墙体碰撞，补齐了亭前石阶、伙伴让路、修缮、影册、翻页和手动存档。按 T 切换时空，R 取景，Tab 看影册，站稳后按 F5 保存。

## 快速开始

只看演示时解压 Garden-Showcase.zip，双击 Garden/Garden-Showcase.html，左右键翻看 30 张实机截图。试玩要先取得源码，双击「打开游园工程.cmd」或在 Unity 中打开 level0.unity 进入播放模式。

用 Unity Hub 添加 RecoveredGarden/ExportedProject，打开 Assets/Scenes/level0.unity。首次导入网格和贴图耗时较长。

工程由现有版本恢复。Review2026 中的脚本记录恢复与维护过程，日常打开工程无需重跑恢复脚本。旧工程目录和本机玩家存档不随仓库迁移。


## 游园修缮志 · 构建和存档自检 · 0.1.1

增加独立 Windows 构建、修缮动画打包校验、伙伴导航延迟初始化与隔离存档自测，降低高刷新率下接地判定误差。

补丁应用到恢复工程的干净副本。Unity 2022.3.62f3 打开 RecoveredGarden/ExportedProject，选 Garden 菜单中的 Build Windows player。完整复制输出目录，双击 Garden.exe，站稳后用 F5 存档。保留原存档格式，现有玩家请备份 GardenVisit。仅在显式使用 -garden-check 参数时，播放器使用临时测试档并自动退出。
