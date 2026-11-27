# 打 Windows 发行包：只放程序本体与它运行需要的资源
# 用法： powershell -File tools\package.ps1
# 说明：先在 dist\.stage 组装再压 zip；dist\CUInstaller-1.0 只是解压副本，
#       被运行中的程序占用时会跳过刷新而不报错。
param([string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $root "src\CUInstaller\bin\$Configuration"
$stage = Join-Path $root 'dist\.stage'
$unpacked = Join-Path $root 'dist\CUInstaller-1.0'
$zip = Join-Path $root 'dist\CUInstaller-1.0-win64.zip'

if (-not (Test-Path (Join-Path $bin 'CUInstaller.exe'))) {
    throw "没找到编译产物，先构建：msbuild src\CUInstaller\CUInstaller.vbproj /t:Rebuild /p:Configuration=$Configuration"
}
if (Get-Process -Name CUInstaller -ErrorAction SilentlyContinue) {
    Write-Warning '检测到 CUInstaller 正在运行：解压副本可能刷新不了（不影响 zip）'
}

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'Resources') | Out-Null

# —— 发行包内容：程序 + Resources ——
# 不打包任何开发文档、README、使用说明、CHECKSUMS；哈希写在 Release 说明里。
# Resources 里的许可文本必须随包（LGPL-2.1 / MIT 的随二进制分发要求），别删。
Copy-Item (Join-Path $bin 'CUInstaller.exe') $stage
foreach ($f in @('bepinex.zip', 'NOTICE.txt', 'LICENCE-BepInEx.txt', 'LICENCE-PCL.txt')) {
    Copy-Item (Join-Path $bin ('Resources\' + $f)) (Join-Path $stage 'Resources')
}

if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal

# 解压副本（best effort）
$synced = $true
try {
    if (Test-Path $unpacked) { Remove-Item $unpacked -Recurse -Force -ErrorAction Stop }
    Copy-Item $stage $unpacked -Recurse -Force
} catch {
    $synced = $false
    Write-Warning ('解压副本没刷新（文件被占用）：' + $_.Exception.Message)
}

Write-Host ''
Write-Host '发行包内容：'
Get-ChildItem $stage -Recurse -File | ForEach-Object {
    Write-Host ('  ' + $_.FullName.Replace($stage + '\', '') + '  ' + $_.Length + ' B')
}
Write-Host ''
Write-Host ('zip:    ' + $zip)
Write-Host ('大小:   ' + [math]::Round((Get-Item $zip).Length / 1KB, 1) + ' KB')
Write-Host ('sha256: ' + (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower())
Write-Host ('exe sha256: ' + (Get-FileHash (Join-Path $stage 'CUInstaller.exe') -Algorithm SHA256).Hash.ToLower())
if (-not $synced) { Write-Host '（解压副本未刷新：关掉正在运行的 CUInstaller 后重跑一次）' }
