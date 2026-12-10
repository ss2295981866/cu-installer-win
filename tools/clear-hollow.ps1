param([Parameter(Mandatory=$true)][string]$Path, [switch]$NoBackup)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
if (-not (Test-Path $Path)) { throw '找不到文件: ' + $Path }
if (-not $NoBackup) {
    $bak = $Path + '.before-clear'
    Copy-Item $Path $bak -Force
    '已备份: ' + $bak
}
$fs = [IO.File]::OpenRead($Path)
try {
    $gz = New-Object IO.Compression.GZipStream($fs, [IO.Compression.CompressionMode]::Decompress)
    $sr = New-Object IO.StreamReader($gz, [Text.Encoding]::UTF8)
    $json = $sr.ReadToEnd()
    $sr.Dispose(); $gz.Dispose()
} finally { $fs.Dispose() }
$obj = $json | ConvertFrom-Json
$removed = 0
$props = @($obj.bodyComponents.PSObject.Properties)
foreach ($p in $props) {
    if ($p.Name -like 'MindwipeScript*') {
        $obj.bodyComponents.PSObject.Properties.Remove($p.Name)
        $removed++
    }
}
foreach ($r in $obj.runSettings) { if ($r.Item1 -eq 'mindwiped') { $r.Item2 = $false } }
$outJson = $obj | ConvertTo-Json -Depth 40 -Compress
$bytes = [Text.Encoding]::UTF8.GetBytes($outJson)
$fo = [IO.File]::Create($Path)
$gzo = New-Object IO.Compression.GZipStream($fo, [IO.Compression.CompressionMode]::Compress)
$gzo.Write($bytes, 0, $bytes.Length); $gzo.Dispose(); $fo.Dispose()
'已删除 MindwipeScript 组件 ' + $removed + ' 个，并关闭 mindwiped'
'文件大小: ' + (Get-Item $Path).Length + ' B'
