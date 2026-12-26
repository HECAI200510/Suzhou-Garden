# Run from the source tree. No editor process or package restore is needed.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$EditorData,
    [Parameter(Mandatory=$true)][string]$Output,
    [switch]$WithMono
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$src = "$project/RecoveredGarden/ExportedProject/Assets/Scripts/Assembly-CSharp"
$unity = (Resolve-Path -LiteralPath $EditorData).Path
$dotnet = "$unity/NetCoreRuntime/dotnet.exe"
$csc = "$unity/DotNetSdkRoslyn/csc.dll"
$outDir = (New-Item -ItemType Directory -Path $Output -Force).FullName
$runtime = @("$src/GardenJournal.cs","$src/PhotoData.cs","$src/PhotoTarget.cs",
             "$src/InventoryManager.cs","$PSScriptRoot/SceneDoubles.cs")
$flags = @('/nologo','/noconfig','/nostdlib+','/parallel-','/langversion:9','/utf8output','/codepage:65001')
$mono = "$unity/MonoBleedingEdge/lib/mono/4.5"
$engine = "$unity/Managed/UnityEngine"
$refs = @("/r:$mono/mscorlib.dll","/r:$mono/System.dll","/r:$mono/System.Core.dll","/r:$mono/Facades/netstandard.dll")
foreach ($module in 'Core','InputLegacy','Physics','JSONSerialize','ImageConversion') {
    $refs += "/r:$engine/UnityEngine.$($module)Module.dll"
}
$framework = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319"
$clr = @("/r:$framework/mscorlib.dll","/r:$framework/System.dll","/r:$framework/System.Core.dll",
         "/r:$framework/System.Web.Extensions.dll")
$previous = $env:DOTNET_PROCESSOR_COUNT
$previousEncoding = $env:MONO_EXTERNAL_ENCODINGS
try {
    $env:DOTNET_PROCESSOR_COUNT = '2'
    & $dotnet $csc @flags @refs /t:library "/out:$outDir/JournalContract.dll" @runtime
    if ($LASTEXITCODE -ne 0) { throw "Unity API compile failed ($LASTEXITCODE)" }
    Write-Output 'PASS Unity API compile (scene peers simulated)'
    $exe = Join-Path $outDir 'GardenJournalChecks.exe'
    & $dotnet $csc @flags @clr /t:exe "/out:$exe" @runtime "$PSScriptRoot/UnityDoubles.cs" "$PSScriptRoot/Checks.cs"
    if ($LASTEXITCODE -ne 0) { throw "Regression compile failed ($LASTEXITCODE)" }
    Write-Output '.NET Framework'
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "Regression failed ($LASTEXITCODE)" }
    if ($WithMono) {
        Write-Output 'Unity Mono'
        $env:MONO_EXTERNAL_ENCODINGS = 'CP' + [Globalization.CultureInfo]::CurrentCulture.TextInfo.ANSICodePage
        & "$unity/MonoBleedingEdge/bin/mono.exe" $exe
        if ($LASTEXITCODE -ne 0) { throw "Mono regression failed ($LASTEXITCODE)" }
    }
} finally {
    $env:DOTNET_PROCESSOR_COUNT = $previous
    $env:MONO_EXTERNAL_ENCODINGS = $previousEncoding
}
