# 工程打开与构建

适用版本为月门版 1.1.1，Unity 2022.3.62f3，URP 14.0.12。保留 `Packages/manifest.json` 和 `packages-lock.json`。下面的命令在仓库根执行，以 Windows PowerShell 为例。需要有这个私有仓库的读取权限。

## 取得正确分支

```powershell
git clone --branch codex/chapter-zero-moon-gate --single-branch https://github.com/HECAI200510/Suzhou-Garden.git
Set-Location -LiteralPath .\Suzhou-Garden
```

在 Unity Hub 中添加 `RecoveredGarden/ExportedProject`。第一次打开要解析包、导入材质和网格、编译脚本，等底部进度完成。双击 `Assets/Scenes/level0.unity`，点击播放。主菜单会自行叠加月门场景。若只打开 `GardenPortico.unity`，园内服务不会初始化。

- 实际游戏根包含 Assets、Packages、ProjectSettings 和相应的 meta 文件。Library、Temp、Logs、用户设置和 IDE 项目由本地重建。
- `RecoveredGarden/AuxiliaryFiles` 及旧展示站保留历史资料。现版从上述 Unity 目录进入。旧文档中引用的 Atelier 构建菜单属于早先分支。
- 无需配置聊天密钥即可检查基本游线。可选服务的地址和密钥在本地设置，勿提交聊天配置、签名密钥或个人存档。
- 本仓库用于私有协作。字体、模型、音频、插件和导出素材保持原有授权边界，公开分发前应另行核对。

## 减重资源与隔离副本

仓库里的工程保留原精度，减重文件位于 `Tools/MoonBuild/Overlay`。`overlay.json` 列出 769 个路径的源文件散列、减重文件散列和字节数，包括 501 个 asset、263 个 meta、4 个字体和 1 条翻页视频。源同名文件发生变化时，准备脚本会在复制前停下，防止把美术改动悄悄覆盖。

准备工具仅使用 Python 标准库。选择仓库外一个尚未创建的目录。已有目录会被拒绝，避免覆盖旧工作。

```powershell
python .\Tools\MoonBuild\prepare.py --check
$work = Join-Path $env:TEMP ("YouYuan-" + [guid]::NewGuid().ToString("N"))
python .\Tools\MoonBuild\prepare.py $work
```

需要无减重副本时，在最后一行追加 `--editable`。日常编辑可直接打开仓库工程。制作发行包时使用默认的减重副本。首次构建建议先在 Hub 打开一次副本并关闭，确认包解析和脚本编译无误。

## 两端预检

Win64 使用 Mono。Android 选 ARM64、IL2CPP、最低 API 24、目标 API 35，关闭独立 OBB。安装 Unity 的 Android 模块、JDK、SDK、NDK；当前预检会寻找 SDK 35、Build Tools 34.0.0 和该编辑器的 Gradle 7.5.1。

```powershell
$runner = '.\Tools\MoonBuild\Invoke-GardenBuild.ps1'
& $runner -Project $work -Target Windows -CheckOnly
& $runner -Project $work -Target Android -CheckOnly
```

默认编辑器位于 `C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe`。可传 `-Editor` 更换。安卓可传 `-JdkPath`、`-SdkPath`、`-NdkPath`。如未显式指定，脚本依次检查环境变量和编辑器安装目录。Unity 的 External Tools 也应指向同一套工具。首次准备 Gradle 依赖可能需要联网。

## 出包与验收

先关闭副本中的编辑器。每次使用新的空输出目录。只在需要产物时加 `-Build`。Android 构建使用本机可用的签名设置，仓库不携带私钥。

```powershell
$dest = Join-Path $env:TEMP ("YouYuan-Release-" + [guid]::NewGuid().ToString("N"))
& $runner -Project $work -Target Windows -Build -Output (Join-Path $dest 'Windows\SuzhouGarden.exe')
& $runner -Project $work -Target Android -Build -VersionCode 7 -Output (Join-Path $dest 'Android\SuzhouGarden.apk')
```

构建会临时放入编辑器入口。Android 还会用已核对源指纹的五块照壁缓存替代运行时 Alembic 路径。完成后查看 `Tools/MoonBuild/Runs` 对应任务中的日志和恢复记录。若异常中断，保留这一轮副本和记录，先查恢复结果。可以重新从干净源码生成另一份工作副本。

Windows 交付整个运行目录，包含同级 DLL、数据和运行时文件。压成 ZIP 后在新的空目录解压启动。只发送 EXE 无法独立运行。两端均按最终交付文件字节数判定，目标为每个文件小于 100,000,000 B。Windows 目录解压后和 Unity 源码可以超过此值。编译器、纹理导入缓存和签名不同都可能影响末端字节数。

本次移植检查覆盖资源、干净导入、脚本编译及两端构建预检。手头已有的月门包用于记录发行基线。带注释的源码没有再次出包。