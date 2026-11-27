# 打 Windows 发行包：只放玩家需要的东西（开发文档不进包）
# 用法： powershell -File tools\package.ps1
param([string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $root "src\CUInstaller\bin\$Configuration"
$stage = Join-Path $root 'dist\CUInstaller-1.0'
$zip = Join-Path $root 'dist\CUInstaller-1.0-win64.zip'

if (-not (Test-Path (Join-Path $bin 'CUInstaller.exe'))) {
    throw "没找到编译产物，先构建：msbuild src\CUInstaller\CUInstaller.vbproj /t:Rebuild /p:Configuration=$Configuration"
}

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'Resources') | Out-Null

# —— 发行包内容清单（改动请同步 docs\发布检查清单.md）——
Copy-Item (Join-Path $bin 'CUInstaller.exe') $stage
foreach ($f in @('bepinex.zip', 'NOTICE.txt', 'LICENCE-BepInEx.txt', 'LICENCE-PCL.txt')) {
    Copy-Item (Join-Path $bin ('Resources\' + $f)) (Join-Path $stage 'Resources')
}
Copy-Item (Join-Path $root 'LICENSE') $stage
Copy-Item (Join-Path $root 'NOTICE.md') $stage
Copy-Item (Join-Path $root 'docs\使用说明.txt') $stage

$enc = New-Object System.Text.UTF8Encoding($false)
$lines = @()
foreach ($f in @('CUInstaller.exe', 'Resources\bepinex.zip')) {
    $lines += ((Get-FileHash (Join-Path $stage $f) -Algorithm SHA256).Hash.ToLower() + '  ' + $f)
}
[IO.File]::WriteAllLines((Join-Path $stage 'SHA256SUMS.txt'), $lines, $enc)

if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal

Write-Host '发行包内容：'
Get-ChildItem $stage -Recurse -File | ForEach-Object {
    Write-Host ('  ' + $_.FullName.Replace($stage + '\', '') + '  ' + $_.Length + ' B')
}
Write-Host ('zip: ' + $zip + '  (' + [math]::Round((Get-Item $zip).Length / 1KB, 1) + ' KB)')
Write-Host ('sha256: ' + (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower())
