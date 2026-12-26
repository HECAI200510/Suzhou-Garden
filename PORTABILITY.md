# 游园：修缮志 · 苏州园林 · 换机与维护

[查看发布文件](https://github.com/HECAI200510/Suzhou-Garden/releases/tag/snapshot-2026-12-25) · [下载这次源码](https://github.com/HECAI200510/Suzhou-Garden/archive/refs/tags/snapshot-2026-12-25.zip) · [项目总览](https://github.com/HECAI200510/Game-Projects)

## 直接演示

只看演示时解压 Garden-Showcase.zip，双击 Garden/Garden-Showcase.html，左右键翻看 30 张实机截图。试玩要先取得源码，双击「打开游园工程.cmd」或在 Unity 中打开 level0.unity 进入播放模式。

从主场景进入庭院，选择一处框景拍照，查看相册，再演示修缮和存档恢复。

## 继续开发

在装有 Git 的电脑上登录能访问此私库的账号。将仓库克隆到一个空目录，后续修改可以直接提交到自己的分支。

~~~powershell
git clone https://github.com/HECAI200510/Suzhou-Garden.git
cd Suzhou-Garden
~~~

- 工具版本为 `Unity 2022.3.62f3`。
- 工程目录为 `RecoveredGarden/ExportedProject`。
- 入口文件为 `Assets/Scenes/level0.unity`。

用 Unity Hub 添加 RecoveredGarden/ExportedProject，打开 Assets/Scenes/level0.unity。首次导入网格和贴图耗时较长。

工程由现有版本恢复。Review2026 中的脚本记录恢复与维护过程，日常打开工程无需重跑恢复脚本。旧工程目录和本机玩家存档不随仓库迁移。

## 本地更新 2026.12.27.1

本地源码已修复保存时坏主档覆盖已有备份的问题。旧版 v1 无需转换。请保持 `GardenJournal.cs` 与 `PhotoData.cs` 同版，保留原有的 `.meta` 文件。独立自检只使用合成进度，不会迁移玩家存档。[存档修复说明与复测步骤](Review2026/JournalChecks/README.md)

下方发布附件与校验码仍对应 2026-12-25 归档，未包含这次本地补丁。

## 归档进度

从已有 Windows 游戏包恢复的工程已修复台阶、坡面、树冠和墙体碰撞，补齐了亭前石阶、伙伴让路、修缮、影册、翻页和手动存档。按 T 切换时空，R 取景，Tab 看影册，站稳后按 F5 保存。

项目记录显示 38 个步行目标、42 次互动、14 段导航、六景拍摄和 41 个界面样本通过检查。14,265 个场景对象未查出缺失的脚本或网格。VS 编译零错误，仍有 4 个 Spine 警告。

没有本轮独立 EXE。原始目录、注释、导入设置和历史版本只能部分恢复。实际帧率、联网问答和真人全程通关待测。原机缺少 Android OpenJDK 组件。

## 继续工作时先看

从照壁走到书斋，用键鼠完整跑一次流程，检查两种时空和存档恢复。需要独立演示版本时再构建 Windows 包并测试帧率。保留对象名称和奖励 ID，修改前验证旧存档兼容性。

- [工程现状与完整操作路线](README_%E5%B7%A5%E7%A8%8B%E7%8A%B6%E6%80%81.md)
- [Windows 工程启动脚本](%E6%89%93%E5%BC%80%E6%B8%B8%E5%9B%AD%E5%B7%A5%E7%A8%8B.cmd)
- [首场景](RecoveredGarden/ExportedProject/Assets/Scenes/level0.unity)
- [脚本](RecoveredGarden/ExportedProject/Assets/Scripts)
- [墙体生成及 Blender 源文件](Review2026/WallPCG)

## 文件与校验

| 文件 | 用途 | 大小 |
| --- | --- | ---: |
| [Garden-Showcase.zip](https://github.com/HECAI200510/Suzhou-Garden/releases/download/snapshot-2026-12-25/Garden-Showcase.zip) | 六景离线影册 · 30 张实机截图与操作路线 | 64.6 MB |
| [Garden-Terrain-Surveys.zip](https://github.com/HECAI200510/Suzhou-Garden/releases/download/snapshot-2026-12-25/Garden-Terrain-Surveys.zip) | 地形和墙体测量数据 · 解压到仓库根目录 | 66.4 MB |
| [Garden-Wall-PCG.zip](https://github.com/HECAI200510/Suzhou-Garden/releases/download/snapshot-2026-12-25/Garden-Wall-PCG.zip) | 三面园墙 Blender 工程、生成脚本和数据 | 16.2 MB |
| [SHA256SUMS.txt](https://github.com/HECAI200510/Suzhou-Garden/releases/download/snapshot-2026-12-25/SHA256SUMS.txt) | 下载文件校验码 | 265 B |

SHA256SUMS.txt 对应同版本的发布附件。可以用 PowerShell 的 `Get-FileHash -Algorithm SHA256 -LiteralPath 文件名` 核对下载结果。完整清单也保存在 [releases.json](Portability/releases.json)。

仓库只对已授权的账号可见。它记录的是 `snapshot-2026-12-25` 这一版。依赖缓存、个人密钥、签名私钥、游戏存档和临时测试现场保留在本机。历史文档中的旧盘符按新电脑位置调整。对外分发含第三方元素的文件前，请核对各自的授权范围。

## Windows x64 复现

用 Unity 2022.3.62f3 打开 RecoveredGarden/ExportedProject，等待导入完成。交互构建请从 Garden 菜单选空目录。命令行请在空的输出目录中指定 GARDEN_PROJECT_BUILD 环境变量为完整的 .exe 路径，然后使用 -batchmode -quit -buildTarget Win64 -executeMethod AtelierGardenPlayer.Build。未指定时写入工程上级的 Player/GardenWalk.exe。目录非空时会拒绝写入。构建使用 Assets/Scenes/level0.unity 作为入口，发布时保留同目录依赖。
