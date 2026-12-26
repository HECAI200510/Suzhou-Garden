# 《游园：修缮志》工程与试玩说明

## 打开工程

双击本目录的 [打开游园工程.cmd](打开游园工程.cmd)，或在 Unity Hub 的项目列表选择 **ExportedProject**。工程目录是 [RecoveredGarden/ExportedProject](RecoveredGarden/ExportedProject)，使用 Unity **2022.3.62f3 LTS**。如果编辑器打开的是空场景，在 Project 窗口双击 [Assets/Scenes/level0.unity](RecoveredGarden/ExportedProject/Assets/Scenes/level0.unity)，点击上方的播放键。

在新电脑上先用 Unity 打开工程并生成项目文件。生成的 ExportedProject.sln 供 Visual Studio 2022 打开和调试脚本。游戏从 Unity 编辑器进入。Unity Hub 之前在安装 VS 时出现失败记录。本机已有 Community 2022 和 Unity 游戏开发组件，这个工程已添加 Visual Studio Editor 2.0.22。此 Windows 账户下原本空着的 Unity 外部脚本编辑器已设为 VS 2022，重开后核对过。[Hub 的模块清单和 VS 安装检查](Review2026/evidence/visual-studio-2022.json) 均已确认安装完成。Hub 旧安装任务的失败记录可能仍会保留，无需重复安装 VS。

从现有 Windows 游戏包和历史修改记录恢复了场景、资源及脚本，再继续做了下列修复。原游戏包和此前备份都保留。打包时丢失的原工程目录组织、注释、导入参数和版本历史无法完整还原。本次交付可编辑工程，未另打包 EXE。

## 这次改动

- 园中补齐了坡面、门洞和原本缺少碰撞的台阶。缩小树冠的阻挡范围，保留树干。镜头接近墙体时会向角色收近。
- 月到风来亭外增加了临水石阶。两种时空均可沿阶上岸。伙伴使用寻路系统跟随。玩家迎面走来且侧面有落脚点时，伙伴会往旁边让开，靠近仍可交谈。下船、登山和传送至书斋后，伙伴会重新找一处靠近玩家的落脚点。
- 修复了照壁拍照触发、长文滚动、书页翻动和界面操作冲突。沿用原有文字和插图。指南能收起，设置界面保留白色琥珀字和黑色描边。
- 加入手动存档、读档和暂停菜单。可在还没擦完牌匾时退出擦拭，站稳后保存。

## 游玩

| 操作 | 按键 |
| --- | --- |
| 走动、快跑、蹲行和跳跃 | WASD、Shift、Z、空格 |
| 视角 | 鼠标旋转，滚轮调距离 |
| 互动 | 靠近出现提示后按 E |
| 切换兴盛和衰败 | T |
| 取景 | R 进出，WASD 移动，Q 降 E 升，对准后左键拍摄 |
| 影册 | Tab 打开，左右翻页，选图看说明，滚轮读长文 |
| 行囊 | I 打开，远离伙伴时也可按 B |
| 园林问答 | 靠近伙伴按 B，Esc 退出 |
| 指南 | F 或 F1 收起和展开，左右键翻页，按住 Alt 点击 |
| 旋转机关 | A 和 D 旋转，非顺序机关可用 W 和 S 选部件，指针对准上方刻度 |
| 擦匾 | 按住鼠标左键擦除污渍，Esc 暂停当前尝试 |
| 书斋阅读 | 空格翻开，左右键或按钮翻页，末页按空格回首页 |
| 关闭当前界面 | Esc，乘船时可提前靠岸，行走时打开暂停菜单 |
| 保存进度 | 站稳后按 F5 或在暂停菜单选择保存 |
| 可选的联网问答设置 | F8 |

**进度需要手动保存。** 从主菜单点“继续游园”恢复，点“开始”进入新的一局。新局第一次主动保存会替换当前进度。选择“返回主菜单”可先保存或明确放弃未保存部分。退出 Unity 播放前请先保存。空中、乘船、取景、切换时空和修缮动画尚未结束时请先回到可行走状态。

本地存档目录为 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\SuZhouYuanlin.v3\GardenVisit`。主文件为 `visit-v1.garden`，上一份为 `visit-v1.garden.bak`。存档包含位置、镜头、时空、物品、修缮状态、擦拭进度、机关角度、照片与缩略图。读档前先做完整性检查，主文件不可用时尝试备份。对话历史和接口密钥不进入游园存档。游戏内输入联网问题并发送时才会调用配置的服务。请在 F8 中先核对服务地址，密钥由玩家自备。

## 游园路线（含解谜提示）

1. **障景**　入园后按 R 对准倒塌的照壁，出现拍摄提示时拍照，退出取景等待修复。切换到兴盛时寻找扫帚，回到衰败时清理入口。
2. **隔景**　在东廊附近拾取七块透窗碎片，靠近缺口拼合。避开树干，从稍偏侧的位置拍透窗。
3. **对景**　水榭附近有两块水榭碎片、两处石墩和一条凳子腿。从浅滩沿亭前的七级灰石台阶上岸。兴盛时寻找带芽枝条，切回衰败时修缮并擦净牌匾。沿岸拍下月到风来亭，再靠近木舟按 E 乘船。
4. **框景**　到岸后寻找兰花、凤尾竹、黑松与竹子，分别放回原处。站在圆洞窗外对准窗内植物取景。
5. **漏景**　先检查门前旋盘，再到日晷拍照和解谜。日晷按次序操作，一个部件归位后松开方向键，再转下一个。解开后再按 E 登山亭。
6. **借景**　在山亭切换到兴盛时找剪刀，回衰败时依次剪开两处藤蔓。站在亭前向园外取景。前往书斋，启动门边机关后靠近书卷阅读。

影册按六种造景手法统计，同一景可留存多张照片。途中不需要联网问答。游戏保留原有的阅读收尾，六景收齐可在影册看到 6/6。


## 验证记录与保留事项

- [场景检查](Review2026/evidence/recovered-unity-audit.json) 核对 14,265 个场景对象，未检测到缺失脚本和网格。原游戏中的材质、照明和脚本经过重建，不能据此判定它们和未打包原件逐项一致。
- [分段互动记录](Review2026/evidence/tour/route.txt) 在 Unity 播放模式完成 42 次近距离互动，包括 19 次拾取、9 处拼合或修缮、擦匾、乘船、机关、清障、进书斋和阅读。每个景点先选可站立位置，再调用玩家实际使用的交互判断。另测六景拍摄、盛衰切换、伙伴交谈、六页书画面与双向翻页。
- 先完成其他修缮让湖水升满，沿[亭前石阶](Review2026/evidence/tour/25-full-lake-approach.png)上岸，再返回浅滩并拾取两块石墩。阶前与第一块石墩旁的水深约 0.45 米。浅水可慢行，水深超过 0.61 米时触发回岸保护。
- 在衰败时擦了一部分牌匾，切到兴盛时保存，另在衰败时的书斋保存。两份进度均做了场景重载测试。测试单独使用临时目录，在该目录模拟主存档损坏并成功恢复上次备份，验证六张照片、缩略图、物品、机关、藤蔓、水位和书斋门。没有读写玩家的游园存档。
- [地形与寻路](Review2026/evidence/terrain-nav/verification.json) 检查两套时空导航数据、地面碰撞和镜头防穿透。两种时空共 14 段导航路径，另有 220 次坡地移动检查。
- [步行记录](Review2026/evidence/terrain-nav/walking.txt) 使用游戏角色实际的碰撞和互动判定。38 个目标均能在不跳跃的情况下到达。乘船、登高、进书斋这三次场景内转移使用分段起点。另在两种时空分别测试石阶往返。
- [界面报告](Review2026/evidence/art-pass-preview/preview-report.json) 与 [文字计数](Review2026/evidence/art-pass-preview/controls.txt) 记录 41 个样本，涵盖 19 页操作指南和不同比例窗口下的菜单、对话、图文等。同屏功能文字最高为 20 个非空白字符。个人输入、场景题字、原有正文、作品标题与剧情对白独立核对。照壁原文显示 296/296 个字符，含换行，滚动到底可见末字。未逐帧检查过渡画面，个别失败提示未截图。
- [性能相关记录](Review2026/evidence/prop-detail-applied.json) 对 14 个高面数物件设置了远近模型。按摆放实例计算，原始约 1,997 万个三角面，近景约 157 万，远景约 29 万。数字只涵盖这些物件，实际帧率和整场景性能尚未实机测量。
- [VS 编译记录](Review2026/Maintenance/vs-final.txt) 编译通过，0 个错误。4 个警告来自恢复的 Spine 运行库重载和示例变量。Unity 中还可能显示旧版示例脚本未使用字段等提示。部分启动日志中有 Unity 探测 Android 设备时尝试停止已退出进程的异常，发生在游戏运行前，Windows 编辑器仍能进入游戏。Hub 显示这一版编辑器的 Android OpenJDK 模块尚未安装。本轮未验证 Android 真机、在线模型响应和独立发布版，也未进行全程真人键鼠通关。

## 试玩截图

[主菜单](Review2026/evidence/art-pass-preview/01-menu.png) · [操作指南](Review2026/evidence/art-pass-preview/02-gameplay.png) · [设置](Review2026/evidence/art-pass-preview/01-settings.png) · [拍照说明](Review2026/evidence/art-pass-preview/11-reading-end.png) · [临水石阶](Review2026/evidence/terrain-nav/04-quay.png) · [山亭借景](Review2026/evidence/tour/14-garden.png) · [书斋](Review2026/evidence/tour/17-reading.png) · [继续游园](Review2026/evidence/tour/21-resume.png) · [六景影册](Review2026/evidence/tour/24-album-continued.png)

## 后续编辑

- 运行脚本在 [Assets/Scripts/Assembly-CSharp](RecoveredGarden/ExportedProject/Assets/Scripts/Assembly-CSharp)。`Move3D` 和 `UniversalCamera` 管理移动与镜头，`GardenUiInput` 管理交互占用，`GardenJournal` 负责存档，`GardenPause` 负责暂停，`PhotoSystem` 与 `AlbumManager` 负责拍摄与影册。
- 进度读取会按物品 ID、两处藤蔓和入口障碍的对象名称、机关奖励 ID 匹配当前场景。编辑这些标识、书页动画状态名或脏污贴图尺寸时，请先保留测试存档，按需升级存档格式。
- `Assets/Editor` 下的恢复、地形和验证工具仅供编辑器维护使用。不要为了正常试玩再次执行场景重建命令。[Review2026](Review2026) 保存本次验证图片和记录。旧工程备份留在原机，地形与墙体测量数据另见发布附件。复制工程时请保留 `Assets` 及其所有 `.meta` 文件、`Packages` 和 `ProjectSettings`。保留本项目旁的 Review2026 可方便追踪恢复过程。
- 恢复工具为 [AssetRipper 2.0.0](https://github.com/AssetRipper/AssetRipper/releases/tag/2.0.0)。草地采用 [ambientCG Grass 004](https://ambientcg.com/view?id=Grass004) 的 [CC0 素材](https://docs.ambientcg.com/license/)。中文宋体由 Noto Serif SC 实例化，附有 [字体说明](RecoveredGarden/ExportedProject/Assets/Resources/GardenFonts/NOTICE.txt) 和 [OFL 许可](RecoveredGarden/ExportedProject/Assets/Resources/GardenFonts/OFL.txt)。几何简化使用 meshoptimizer 0.24.0 及本地处理工具。

