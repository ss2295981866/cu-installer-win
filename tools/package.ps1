# 打 Windows 发行包：只放程序本体与它运行需要的资源
# 用法： powershell -File tools\package.ps1
# 说明：先在 dist\.stage 组装再压 zip；dist\CUInstaller-1.0 只是解压副本，
#       被运行中的程序占用时会跳过刷新而不报错。
param([string]$Configuration = 'Release', [string]$Version = '1.1')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $root "src\CUInstaller\bin\$Configuration"
$stage = Join-Path $root 'dist\.stage'
$unpacked = Join-Path $root ('dist\CUInstaller-' + $Version)
$zip = Join-Path $root ('dist\CUInstaller-' + $Version + '-win64.zip')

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

# 用 ZipArchive 手工打包：条目一律用正斜杠、文件名按 UTF-8 标记，
# 避免 Compress-Archive 写出 Resources\xxx 这种非标准路径（Linux/部分解压器会解错）。
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if (Test-Path $zip) { Remove-Item $zip -Force }
$fs = [IO.File]::Open($zip, [IO.FileMode]::CreateNew)
try {
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    $za = New-Object IO.Compression.ZipArchive($fs, [IO.Compression.ZipArchiveMode]::Create, $false, $utf8)
    try {
        foreach ($file in (Get-ChildItem $stage -Recurse -File | Sort-Object FullName)) {
            $rel = $file.FullName.Substring($stage.Length + 1).Replace('\', '/')
            $entry = $za.CreateEntry($rel, [IO.Compression.CompressionLevel]::Optimal)
            $es = $entry.Open()
            try {
                $bytes = [IO.File]::ReadAllBytes($file.FullName)
                $es.Write($bytes, 0, $bytes.Length)
            } finally { $es.Dispose() }
        }
    } finally { $za.Dispose() }
} finally { $fs.Dispose() }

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