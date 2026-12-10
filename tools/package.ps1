param([string]$Configuration = 'Release', [string]$Version = '1.5')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $root "src\CUInstaller\bin\$Configuration"
$stage = Join-Path $root 'dist\.stage'
$unpacked = Join-Path $root ("dist\CUInstaller-" + $Version)
$zip = Join-Path $root ("dist\CUInstaller-" + $Version + "-win64.zip")

if (-not (Test-Path (Join-Path $bin 'CUInstaller.exe'))) {
    throw "没找到编译产物，先构建：msbuild src\CUInstaller\CUInstaller.vbproj /t:Rebuild /p:Configuration=$Configuration"
}
if (Get-Process -Name CUInstaller -ErrorAction SilentlyContinue) {
    Write-Warning '检测到 CUInstaller 正在运行：解压副本可能刷新不了（不影响 zip）'
}

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'Resources') | Out-Null

Copy-Item (Join-Path $bin 'CUInstaller.exe') $stage
# 绑定重定向（SharpCompress 依赖 System.Memory 等，必须随包）
if (Test-Path (Join-Path $bin 'CUInstaller.exe.config')) { Copy-Item (Join-Path $bin 'CUInstaller.exe.config') $stage }
# WebView2 依赖（内嵌浏览器）
foreach ($d in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.Wpf.dll', 'WebView2Loader.dll', 'SharpCompress.dll', 'System.Memory.dll', 'System.Buffers.dll', 'System.Numerics.Vectors.dll', 'System.Runtime.CompilerServices.Unsafe.dll', 'System.Text.Encoding.CodePages.dll')) {
    $srcDll = Join-Path $bin $d
    if (Test-Path $srcDll) { Copy-Item $srcDll $stage } else { Write-Warning ('缺 ' + $d) }
}
foreach ($f in @('bepinex.zip', 'NOTICE.txt', 'LICENCE-BepInEx.txt', 'LICENCE-PCL.txt', 'CUInjectReporter.dll')) {
    Copy-Item (Join-Path $bin ('Resources\' + $f)) (Join-Path $stage 'Resources')
}
# 玩家可见的说明与许可（之前重写脚本时漏了，这里补回）
foreach ($f in @(@{ src = 'LICENSE'; dst = 'LICENSE' }, @{ src = 'NOTICE.md'; dst = 'NOTICE.md' }, @{ src = 'docs\使用说明.txt'; dst = 'README.txt' })) {
    $p = Join-Path $root $f.src
    if (Test-Path $p) { Copy-Item $p (Join-Path $stage $f.dst) } else { Write-Warning ('缺 ' + $f.src) }
}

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

$synced = $true
$keepDirs = @('webview2', 'CUInstallerData')
$keepTemp = Join-Path $root ('dist\.keep-' + $Version)
try {
    # 上次中断可能留下 .keep：先把它放回去，再继续，绝不直接删
    if (Test-Path $keepTemp) {
        foreach ($k in $keepDirs) {
            $old = Join-Path $keepTemp $k
            if (Test-Path $old) {
                New-Item -ItemType Directory -Force -Path $unpacked | Out-Null
                Copy-Item $old (Join-Path $unpacked $k) -Recurse -Force
                Write-Warning ('恢复上次残留的 ' + $k)
            }
        }
        Remove-Item $keepTemp -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path $unpacked) {
        foreach ($k in $keepDirs) {
            $p = Join-Path $unpacked $k
            if (Test-Path $p) {
                New-Item -ItemType Directory -Force -Path $keepTemp | Out-Null
                Move-Item $p (Join-Path $keepTemp $k) -Force
            }
        }
        Remove-Item $unpacked -Recurse -Force -ErrorAction Stop
    }
    Copy-Item $stage $unpacked -Recurse -Force
    foreach ($k in $keepDirs) {
        $p = Join-Path $keepTemp $k
        if (Test-Path $p) { Copy-Item $p (Join-Path $unpacked $k) -Recurse -Force }
    }
    if (Test-Path $keepTemp) { Remove-Item $keepTemp -Recurse -Force -ErrorAction SilentlyContinue }
} catch {
    $synced = $false
    Write-Warning ('解压副本没刷新：' + $_.Exception.Message)
    # 不管失败在哪一步，都把暂存的用户数据放回去，避免登录态/设置丢在 .keep 目录里
    if (Test-Path $keepTemp) {
        foreach ($k in $keepDirs) {
            $p = Join-Path $keepTemp $k
            if (Test-Path $p) {
                try {
                    New-Item -ItemType Directory -Force -Path $unpacked | Out-Null
                    Copy-Item $p (Join-Path $unpacked $k) -Recurse -Force
                    Write-Warning ('已把 ' + $k + ' 放回解压副本')
                } catch {
                    Write-Warning ('放回 ' + $k + ' 失败，数据还在：' + $keepTemp + '\' + $k)
                }
            }
        }
    }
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