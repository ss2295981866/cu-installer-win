param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Casualties Unknown',
    [string]$Configuration = 'Release'
)
# 编译「注入记录」插件（CUInjectReporter.dll，C#）。
# 需要指向已装好 BepInEx 的游戏目录，用来引用 BepInEx.dll / UnityEngine.dll（不随包分发）。
# 注意：必须用 C# —— VB 编译出的程序集依赖 Microsoft.VisualBasic.dll，而游戏里没有这个库，
#       会导致 BepInEx 打完 "Loading [...]" 后实例化静默失败。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root 'src\CUInjectReporter\CUInjectReporter.csproj'
$msbuild = 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe'
if (-not (Test-Path $msbuild)) { throw '找不到 MSBuild' }
if (-not (Test-Path (Join-Path $GameDir 'BepInEx\core\BepInEx.dll'))) { throw ('游戏目录里没有 BepInEx：' + $GameDir) }

& $msbuild $proj /v:q /nologo ("/p:GameDir=" + $GameDir) ("/p:Configuration=" + $Configuration)
if ($LASTEXITCODE -ne 0) { throw '插件编译失败' }

$src = Join-Path $root ('src\CUInjectReporter\bin\' + $Configuration + '\CUInjectReporter.dll')
$dst = Join-Path $root 'src\CUInstaller\Resources'
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item $src $dst -Force
Write-Host ('插件已生成：' + $dst + '\CUInjectReporter.dll')
