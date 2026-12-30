# 软件设计与 UML

月门版 · 依照 `RecoveredGarden/ExportedProject` 中实际类名、方法和事件整理。图中只展开一条游线涉及的依赖，所有图均附可编辑的 Mermaid 源文件。

## 两个场景的分工

`Assets/Scenes/level0.unity` 是构建列表首场景。相机、角色、关卡交互和存档在这里初始化。开始页由 `StartPanel.Init` 唤起 `GardenPortico.Show`，叠加加载 `GardenPortico.unity` 展示月门。进入园内后卸下门景，世界保持活动。直接打开门景只能看到它负责的那一层。

| 代码位置 | 职责 | 修改前要检查 |
| --- | --- | --- |
| `Assets/Scripts/Assembly-CSharp` | 人物、相机、取景、存档、背包、手卷、书斋 | 保留原文件和配套的 meta，避免 Unity 组件丢失脚本引用。 |
| `Assets/GardenTouch` | 移动端触摸、动作与区域标记 | 在弹层、船上、镜头过渡三种情况下试一次误触。 |
| `Assets/GardenRenewal` | 器物摆放、材质、时态调色、水光、入口 | 拾取源负责进度。更换网格后要测近远两套显隐。 |
| `Assets/GardenBotany` | 时态下的地表植被、草叶与栖地数据 | 同时考虑第一次切换和从兴盛存档直接进入。 |
| `Assets/Resources/GardenScroll` | 手卷页图、平台索引和目录跳转表 | 文件扩展名不参与 Resources 键。目录图 Index 与起页表 IndexStarts 必须分名。 |
| `Tools/MoonBuild` | 临时工程、减重配对、照壁回放、平台构建 | 仓库中保留源精度，临时副本才替换发布资源。 |

## 交互与类型关系

![核心类与依赖](diagrams/classes.svg)

[类图源文件](diagrams/classes.mmd) · [主流程源文件](diagrams/flow.mmd)

虚线空心三角指向接口，带文字的虚线表示依赖。照壁监听器依赖拍照事件，实线时间顺序见下一张图。

- `Move3D.UpdateFocus` 决定当前交互对象。`IInteractable.GetPrompt` 给出动作提示，`OnInteract` 在执行时仍检查条件。提示可见与操作成功需要分别验证。
- `InventoryManager` 区分持有物和已使用物。清障消耗规则依工具而异。扫帚和剪刀不能套用同一条删除逻辑。
- `GardenUiInput.Begin` 与 `End` 管理前台输入归属。关闭面板时同一帧仍屏蔽世界输入，避免手卷关闭键穿透到菜单或相机。
- `TimeManager.SwitchTimeRoutine` 负责淡入淡出和操作互斥。`ApplyState` 发出状态变化事件并同步物理变换。直接调用后者与完整的换时体验不能混为同一项性能数据。

## 快门如何触发照壁

![拍照、入册与照壁复原的时序](diagrams/photo.svg)

[时序图源文件](diagrams/photo.mmd) · [PhotoSystem.cs](../RecoveredGarden/ExportedProject/Assets/Scripts/Assembly-CSharp/PhotoSystem.cs)

1. 取景器打开后，检查目标距离、方向和遮挡。花窗中心可能正好是空洞，因此还有偏离中心的采样点。
2. 按快门时重新检查，用当时的画面、目标标识、标题和赏析生成一次待完成的拍摄。切换镜头不应串改已经拍下的内容。
3. 图像异步回读后再编码。设备不能异步读回或请求失败时保留同步路径。正在处理时阻止重复快门。
4. `AlbumManager.SavePhoto` 保存照片并更新去重后的六景集合。完成入册后，`OnPhotoTakenSuccess` 才通知相应监听器。
5. `AlembicPhotoEventListener` 只接受匹配的 `zhaobi_full`。Windows 使用 Alembic。移动构建把同一段墙体运动换成五块、200 帧、每秒 24 帧的缓存。

## 继续游玩与失败回退

![主档、备份及恢复过程](diagrams/resume.svg)

[状态图源文件](diagrams/resume.mmd) · [GardenJournal.cs](../RecoveredGarden/ExportedProject/Assets/Scripts/Assembly-CSharp/GardenJournal.cs)

正常游玩把主档写在 `Application.persistentDataPath/GardenVisit/visit-v1.garden`，备份追加 `.bak`。批处理预览改用隔离目录。存档包含时态、位置和朝向、镜头、持有与已用物、清障状态、门墙进度、转盘角度和照片等数据。物品标识与拍摄标识均需保持稳定。

`Snapshot` 在主线程采集。写入使用临时文件与替换，恢复过备份时尤其要保护那份仍可读的档。读档按主档、备份依次尝试，字节校验和内容校验都通过才进入恢复。两份都不可用时，继续按钮反馈失败，菜单仍能开始新游。

`RestoreWorld` 先处理拾取、机关、照片等世界数据。兴盛分支再调用 `PrepareBeforeApply` 分批准备植物。等待上限约 0.48 秒，余下工作由更新路径完成。最后 `EnterRestoredGarden` 应用时态，按地表安放玩家，恢复镜头并叫同伴归位。回调结束后重新允许正常游玩。

## 图形资源和界面生命周期

| 对象 | 进入 | 更新与退出 |
| --- | --- | --- |
| 月门 | 从 `MoonGate.bytes` 解码画面 | 跟随窗口比例，卸载场景时释放本次生成的纹理和画幅。 |
| 手卷 | 按平台索引读入 43 页。两套各 30 张专用图，共享 13 张，另有一张目录图。 | 复用本次打开的纹理，页图解码后释放 TextAsset。关闭后解绑，下一次重新创建。 |
| 回弹 | 标准按钮与触屏控件共用 `GardenJellyMotion` 的反馈 | 变形只作用于外观或独立图形，题字跟随系数为 0.65。命中区单测。 |
| 书斋 | 六幅跨页用五段动画，底图有 39 张独立 Sprite | 正向播放或倒放，收尾校正。文字跟随实际显示的 Sprite。重开时需核对首幅。 |
| 高台藤与器物 | 原交互节点保留碰撞与存档语义 | 读入顶点后重算网格和渲染器边界。拾取或清障后，近远两套模型都应消失。 |
