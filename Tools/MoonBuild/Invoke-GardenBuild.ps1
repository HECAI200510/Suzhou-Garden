[CmdletBinding()]
param(
 [ValidateSet("Windows","Android")][string]$Target="Windows",
 [Parameter(Mandatory=$true)][string]$Project,
 [string]$Editor="C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe",
 [string]$Output,
 [switch]$CheckOnly,
 [switch]$Build,
 [switch]$X64Emulator,
 [ValidateRange(1,2100000000)][int]$VersionCode=7,
 [string]$JdkPath=$env:JAVA_HOME,
 [string]$SdkPath=$env:ANDROID_SDK_ROOT,
 [string]$NdkPath=$env:ANDROID_NDK_ROOT,
 [switch]$NoGraphics,
 [switch]$Recover,
 [string]$RecoveryFolder
)
$ErrorActionPreference='Stop'
if($X64Emulator){throw 'ARM64 single-ABI build only'}
Set-StrictMode -Version 2
$Project=(Resolve-Path -LiteralPath $Project).ProviderPath.TrimEnd('\')
$work=(Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
# 发布处理会临时改动平台设置。只能在仓库外的工程副本执行构建。
$checkout=(Resolve-Path -LiteralPath (Join-Path $work '..\..')).ProviderPath.TrimEnd('\')
if ($Project -eq $checkout -or $Project.StartsWith($checkout+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Run prepare.py into a separate directory first.' }
$root=Split-Path -Parent $Editor
$android=($Target -eq 'Android')
$listener='Assets\Scripts\Assembly-CSharp\AlembicPhotoEventListener.cs'
$driver='Assets\Editor\RenewalBatchBuild.cs'
$cache='Assets\Resources\GardenWallFrames.bytes'
$unusedPlugin='Assets\Plugins\FbxBuildTestAssets.dll.meta'
$tracked=@($unusedPlugin,'ProjectSettings\ProjectSettings.asset','ProjectSettings\GraphicsSettings.asset','ProjectSettings\QualitySettings.asset','ProjectSettings\EditorBuildSettings.asset','Library\EditorUserBuildSettings.asset','Library\BuildPlayer.prefs','Library\BuildSettings.asset',$driver,"$driver.meta")
if($android){$tracked+=@($listener,$cache,"$cache.meta")}
function Read-FileDigest([string]$Path){
 if(!(Test-Path -LiteralPath $Path -PathType Leaf)){return 'absent'}
 return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}
function Get-PatchedListener {
 $source=[IO.File]::ReadAllText((Join-Path $Project $listener))
 if($source.Contains('~')){throw 'Listener source contains a reserved delimiter.'}
 $inc=[IO.File]::ReadAllText((Join-Path $work 'MobileWall.cs.inc'))
 $using="using UnityEngine.Formats.Alembic.Importer;"
 $field="public AlembicStreamPlayer abcPlayer;"
 $line="while (abcPlayer && elapsed < duration)"
 $anim="abcPlayer.CurrentTime = elapsed;"
 foreach($part in @($using,$field,$line,$anim)){
  if(([regex]::Matches($source,[Regex]::Escape($part))).Count -ne 1){throw 'Alembic listener changed; update mobile integration before building.'}
 }
 $desktop='#if UNITY_EDITOR || !UNITY_ANDROID'
 $source=$source.Replace($using, "$desktop~$using~#endif")
 $source=$source.Replace($field,"[UnityEngine.Serialization.FormerlySerializedAs(`"abcPlayer`")]~    public UnityEngine.Component wallSource;~$desktop~    public AlembicStreamPlayer abcPlayer => wallSource as AlembicStreamPlayer;~#else~$inc~#endif")
 $source=$source.Replace($line,"$desktop~        $line~#else~        while (elapsed < duration)~#endif")
 $source=$source.Replace($anim,"$desktop~            $anim~#else~            if(wall!=null)foreach(var part in wall)part.UpdateFrame(elapsed*sampleRate);~#endif")
 return $source.Replace('~',[string][char]10)
}
function Test-ProjectLock {
 if(Test-Path -LiteralPath (Join-Path $Project 'Temp\UnityLockfile')){return $true}
 $instances=@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue | Where-Object {
  $_.CommandLine -and $_.CommandLine.Replace('/','\').IndexOf($Project,[StringComparison]::OrdinalIgnoreCase) -ge 0
 })
 return ($instances.Count -ne 0)
}
function Restore-BuildState([string]$Folder){
 $state=Get-Content -Raw -Encoding UTF8 -LiteralPath "$Folder\Snapshot.json" | ConvertFrom-Json
 if($state.Project -ne $Project -or $state.Target -ne $Target){throw 'Restore project or platform does not match.'}
 $summary=@()
 foreach($item in $state.Files){
  if($tracked -cnotcontains $item.Rel){throw 'Unrecognized backup target'}
  $path=Join-Path $Project $item.Rel
  $before=$item.Hash
  $mid=Read-FileDigest $path
  $action='unchanged'
  if($before -ne $mid){
   if($before -eq 'absent'){
    if($item.Rel -in @($driver,"$driver.meta",$cache,"$cache.meta")){
     if((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Refusing a link'}
     if($item.Rel -eq $driver -and $mid -ne (Read-FileDigest "$work\RenewalBatchBuild.cs")){throw 'Staged editor script changed unexpectedly'}
     if($item.Rel -eq $cache -and $mid -ne (Read-FileDigest "$work\GardenWallFrames.bytes")){throw 'Staged cache changed unexpectedly'}
     Remove-Item -LiteralPath $path -Force
     $action='removed temporary'
    } else { $action='new Unity cache' }
   } else {
    $original=Join-Path $Folder ('original\'+$item.Rel)
    if((Read-FileDigest $original) -ne $before){throw "Backup validation failed $($item.Rel)"}
    if($item.Rel -eq $listener -and $mid -ne $state.ListenerHash){throw 'Unexpected concurrent changes to wall listener. Original preserved in run folder.'}
    [IO.File]::Copy($original,$path,$true)
    $action='restored'
   }
  }
  $after=Read-FileDigest $path
  $summary+=[PSCustomObject]@{file=$item.Rel;action=$action;equal=($before -eq $after);before=$before;after=$after}
 }
 $summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$Folder\Restore.json" -Encoding UTF8
 $bad=@($summary|Where-Object { !$_.equal -and $_.action -ne 'new Unity cache' })
 Write-Output "RESTORE checked $($summary.Count) / unresolved $($bad.Count)"
 if($bad.Count){throw "Restore mismatch; inspect $Folder\Restore.json"}
}
if($Recover){
 if($Build -or $CheckOnly){throw 'Select one mode.'}
 if(Test-ProjectLock){throw 'Wait until Unity releases this project.'}
 $resolved=(Resolve-Path -LiteralPath $RecoveryFolder).ProviderPath
 if((Split-Path -Parent $resolved) -ne "$work\Runs" -or (Test-Path -LiteralPath "$resolved\Restore.json")){throw 'Expect a pending run under BuildTools\Runs.'}
 Restore-BuildState $resolved
 return
}
if($Build -and $CheckOnly){throw 'Select one mode.'}
if((Get-Content "$Project\ProjectSettings\ProjectVersion.txt" -First 1) -notmatch '2022\.3\.62f3$'){throw 'Unexpected Unity version.'}
$active=Test-ProjectLock
Write-Output "Project lock $active / target $Target"
$required=@($Editor,"$Project\Assets\Scenes\level0.unity","$work\RenewalBatchBuild.cs")
if($android){
 $a="$root\Data\PlaybackEngines\AndroidPlayer"
 $jdk=if ($JdkPath) { $JdkPath } else { "$a\OpenJDK" }
 $sdk=if ($SdkPath) { $SdkPath } elseif ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { "$a\SDK" }
 $ndk=if ($NdkPath) { $NdkPath } else { "$a\NDK" }
 $required+=@("$jdk\bin\java.exe","$jdk\bin\javac.exe","$sdk\platforms\android-35\android.jar","$sdk\build-tools\34.0.0\aapt.exe","$sdk\build-tools\34.0.0\apksigner.bat","$sdk\build-tools\34.0.0\zipalign.exe","$ndk\toolchains\llvm\prebuilt\windows-x86_64\bin\clang++.exe","$a\Variations\il2cpp\Release\Libs\arm64-v8a\libunity.so","$a\Tools\gradle\lib\gradle-launcher-7.5.1.jar","$work\MobileWall.cs.inc","$work\GardenWallFrames.bytes","$work\GardenWallFrames.json","$Project\$listener")
 if($X64Emulator){$required+="$a\Variations\il2cpp\Release\Libs\x86_64\libunity.so"}
} else {$required+="$root\Data\PlaybackEngines\windowsstandalonesupport\Variations\win64_player_nondevelopment_mono\UnityPlayer.dll"}
foreach($file in $required){if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing dependency $file"}}
foreach($rel in @($driver,"$driver.meta",$cache,"$cache.meta")){
 if(Test-Path -LiteralPath (Join-Path $Project $rel)){throw "Reserved staging path already exists $rel"}
}
if($android){
 $bake=Get-Content -LiteralPath "$work\GardenWallFrames.json" -Raw | ConvertFrom-Json
 $src=@(Get-ChildItem -LiteralPath "$Project\Assets\StreamingAssets" -Filter '*.abc' -File)
 if($src.Count -ne 1 -or (Read-FileDigest $src[0].FullName) -ne $bake.source_sha256 -or (Read-FileDigest "$work\GardenWallFrames.bytes") -ne $bake.cache_sha256){throw 'Wall cache differs from source or recorded bake.'}
 $patched=Get-PatchedListener
 Write-Output "Android ARM64 / x86_64 additional $($X64Emulator.IsPresent) / API 24-35 / IL2CPP / wall $($bake.frames) frames"
 Write-Output "AGP cache $(Test-Path "$HOME\.gradle\caches\modules-2\files-2.1\com.android.tools.build\gradle\7.4.2") / local preview signing available $(Test-Path "$HOME\.android\debug.keystore")"
}
$stamp=(Get-Date).ToString('yyyyMMdd-HHmmss-fff')+"-$Target"
$leaf=if($android){'SuzhouGarden.apk'}else{'SuzhouGarden.exe'}
if(!$Output){$Output="$work\Packages\$stamp\$leaf"}
if(![IO.Path]::IsPathRooted($Output)){throw 'Output must be an absolute path.'}
if(![IO.Path]::GetExtension($Output)){$Output=Join-Path $Output $leaf}
$Output=[IO.Path]::GetFullPath($Output)
if([IO.Path]::GetExtension($leaf) -ne [IO.Path]::GetExtension($Output)){throw "Wrong output extension $Output"}
$dir=Split-Path -Parent $Output
if($dir.StartsWith("$Project\",[StringComparison]::OrdinalIgnoreCase) -or $dir -eq $Project){throw 'Build outside the project.'}
if((Test-Path -LiteralPath $dir) -and @(Get-ChildItem -LiteralPath $dir -Force).Count){throw "Use a new, empty output directory $dir"}
Get-PSDrive -PSProvider FileSystem | Where-Object { $null -ne $_.Free } | ForEach-Object {Write-Output "$($_.Name) available $([Math]::Round($_.Free / 1GB,2)) GiB"}
Write-Output "Preflight passed. Destination $Output"
if(!$Build){return}
if($active){throw 'Project is open. Close it normally before building.'}
$job="$work\Runs\$stamp"
[void][IO.Directory]::CreateDirectory($job)
[void][IO.Directory]::CreateDirectory($dir)
Write-Output "Run folder $job"
$record=@()
foreach($rel in $tracked){
 $path=Join-Path $Project $rel
 $hash=Read-FileDigest $path
 $record+=[PSCustomObject]@{Rel=$rel;Hash=$hash}
 if($hash -ne 'absent'){
  $saved=Join-Path "$job\original" $rel
  [void][IO.Directory]::CreateDirectory((Split-Path -Parent $saved))
  [IO.File]::Copy($path,$saved,$false)
  if((Read-FileDigest $saved) -ne $hash){throw 'Snapshot failed'}
 }
}
$enc=[Text.UTF8Encoding]::new($false)
$patchHash=''
if($android){
 [IO.File]::WriteAllText("$job\wall.staged",$patched,$enc)
 $patchHash=Read-FileDigest "$job\wall.staged"
}
[PSCustomObject]@{Project=$Project;Target=$Target;Files=$record;ListenerHash=$patchHash} | ConvertTo-Json -Depth 5 | Set-Content "$job\Snapshot.json" -Encoding UTF8
$exitCode=-1
$prev=@{}
$envMap=@{GARDEN_BIN=$Output;GARDEN_EMULATOR="$(if($X64Emulator){1}else{0})";GARDEN_CODE="$VersionCode"}
if($android){$envMap.JAVA_HOME=$jdk;$envMap.ANDROID_HOME=$sdk;$envMap.ANDROID_SDK_ROOT=$sdk;$envMap.ANDROID_NDK_ROOT=$ndk}
try {
 if(Test-ProjectLock){throw 'Unity took the project lock.'}
 if($android){
  [IO.File]::Copy("$job\wall.staged","$Project\$listener",$true)
  [IO.File]::Copy("$work\GardenWallFrames.bytes","$Project\$cache",$false)
 }
 $graphicsPath=Join-Path $Project 'ProjectSettings\GraphicsSettings.asset'
 $graphics=[IO.File]::ReadAllText($graphicsPath)
 foreach ($flag in 'm_FogStripping: 0','m_FogKeepLinear: 1','m_FogKeepExp: 1','m_FogKeepExp2: 1'){
   if(!$graphics.Contains($flag)){throw 'Fog settings changed, review'}
 }
 $graphics=$graphics.Replace('m_FogStripping: 0','m_FogStripping: 1').Replace('m_FogKeepLinear: 1','m_FogKeepLinear: 0').Replace('m_FogKeepExp: 1','m_FogKeepExp: 0')
 [IO.File]::WriteAllText($graphicsPath,$graphics,$enc)
 Write-Output 'Fog modes Custom / Exp2'
 $pluginPath=Join-Path $Project $unusedPlugin
 if((Read-FileDigest $pluginPath) -ne 'F87A088822A9096CD24541A6BC8AB27046718B9516A6AE805005D8C0493DAA74'){throw 'Fbx meta changed'}
 $pluginDisabled=[IO.File]::ReadAllText($pluginPath).Replace('enabled: 1','enabled: 0')
 [IO.File]::WriteAllText($pluginPath,$pluginDisabled,$enc)
 [IO.File]::Copy("$work\RenewalBatchBuild.cs","$Project\$driver",$false)
 foreach($item in $envMap.GetEnumerator()){
  $prev[$item.Key]=[Environment]::GetEnvironmentVariable($item.Key,'Process')
  [Environment]::SetEnvironmentVariable($item.Key,$item.Value,'Process')
 }
 $platform=if($android){'Android'}else{'Win64'}
 $arguments=@('-batchmode','-job-worker-count','6','-force-d3d11','-quit','-projectPath',('"'+$Project+'"'),'-buildTarget',$platform,'-executeMethod','RenewalBatchBuild.Run','-logFile',('"'+$job+'\Unity.log"'))
 if($NoGraphics){$arguments+='-nographics'}
 $proc=Start-Process -FilePath $Editor -WindowStyle Hidden -ArgumentList $arguments -WorkingDirectory $Project -PassThru
 $proc.WaitForExit()
 $exitCode=$proc.ExitCode
 Write-Output "Unity exit $exitCode"
} finally {
 foreach($name in $prev.Keys){[Environment]::SetEnvironmentVariable($name,$prev[$name],'Process')}
 Restore-BuildState $job
}
if($exitCode -ne 0 -or !(Test-Path -LiteralPath $Output) -or !(Select-String -LiteralPath "$job\Unity.log" -SimpleMatch 'RENEWAL END Succeeded' -Quiet)){throw "Build failed; review $job\Unity.log"}
Write-Output "Built $Output / SHA256 $(Read-FileDigest $Output)"