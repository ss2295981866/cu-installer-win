param(
    [Parameter(Mandatory=$true)][string]$Old,
    [Parameter(Mandatory=$true)][string]$New
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression

function Read-Sv([string]$path) {
    $fs = [IO.File]::OpenRead($path)
    try {
        $gz = New-Object IO.Compression.GZipStream($fs, [IO.Compression.CompressionMode]::Decompress)
        $sr = New-Object IO.StreamReader($gz, [Text.Encoding]::UTF8)
        $json = $sr.ReadToEnd()
        $sr.Dispose(); $gz.Dispose()
    } finally { $fs.Dispose() }
    return $json | ConvertFrom-Json
}

function Flat($obj, [string]$prefix) {
    $out = @{}
    if ($null -eq $obj) { $out[$prefix] = 'null'; return $out }
    if ($obj -is [System.Management.Automation.PSCustomObject]) {
        foreach ($p in $obj.PSObject.Properties) {
            $sub = Flat $p.Value ($prefix + '.' + $p.Name)
            foreach ($k in $sub.Keys) { $out[$k] = $sub[$k] }
        }
        return $out
    }
    if ($obj -is [System.Array]) {
        for ($i = 0; $i -lt $obj.Count; $i++) {
            $sub = Flat $obj[$i] ($prefix + '[' + $i + ']')
            foreach ($k in $sub.Keys) { $out[$k] = $sub[$k] }
        }
        return $out
    }
    $out[$prefix] = [string]$obj
    return $out
}

$a = Read-Sv $Old
$b = Read-Sv $New
$fa = Flat $a 'root'
$fb = Flat $b 'root'
$keys = @($fa.Keys) + @($fb.Keys) | Sort-Object -Unique
$changed = 0
foreach ($k in $keys) {
    $va = if ($fa.ContainsKey($k)) { $fa[$k] } else { '(不存在)' }
    $vb = if ($fb.ContainsKey($k)) { $fb[$k] } else { '(不存在)' }
    if ($va -ne $vb) {
        $changed++
        if ($changed -le 60) { '  ' + $k + ' : ' + $va + '  ->  ' + $vb }
    }
}
''
'共 ' + $changed + ' 处差异'
