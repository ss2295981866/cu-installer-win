<#
  Extract-NoiseParams.ps1 - read terrain.il.txt and print the per-layer FastNoiseLite configuration table.
  Every FastNoiseLite is constructed with new FastNoiseLite(Random.Range(0, int.MaxValue)) and configured by Set* calls.
#>
param(
  [string]$TerrainIl = (Join-Path $env:TEMP 'cu-mapgen\terrain.il.txt')
)
$ErrorActionPreference = 'Stop'
$l = Get-Content $TerrainIl

# branch boundaries come from the  ldfld WorldGeneration::biomeDepth  + ldc.i4 constant  pattern
# A layer branch starts at a biomeDepth comparison that is followed (within a few lines) by a
# new FastNoiseLite(...) construction.  Inner comparisons inside a layer have no such constructor.
$branches = @()
$lastLine = -1000
for ($i = 0; $i -lt $l.Count - 12; $i++) {
  if ($l[$i] -notmatch 'ldfld\s+WorldGeneration::biomeDepth') { continue }
  if ($l[$i+1] -notmatch 'ldc\.i4') { continue }
  $isStart = $false
  for ($k = $i+1; $k -le $i+12; $k++) { if ($l[$k] -match 'newobj\s+FastNoiseLite::\.ctor') { $isStart = $true; break } }
  if (-not $isStart) { continue }
  if (($i - $lastLine) -lt 50) { continue }
  $lastLine = $i
  $n = '?'
  if     ($l[$i+1] -match 'ldc\.i4\.(\d+)\s*$')       { $n = $matches[1] }
  elseif ($l[$i+1] -match 'ldc\.i4(?:\.s)?\s+(-?\d+)') { $n = $matches[1] }
  $branches += @{ line = $i; name = ('biomeDepth = ' + $n) }
}
$branches += @{ line = $l.Count; name = 'END' }

for ($b = 0; $b -lt $branches.Count - 1; $b++) {
  $s = $branches[$b].line
  $e = $branches[$b+1].line
  '===== ' + $branches[$b].name + ' ====='
  for ($i = $s; $i -lt $e; $i++) {
    $t = $l[$i]
    if ($t -match 'newobj\s+FastNoiseLite::\.ctor') {
      $seed = $l[$i-1].Trim() -replace '^IL_[0-9A-F]+:\s*',''
      '  [new noise] seed <- ' + $seed
    }
    elseif ($t -match 'callvirt\s+FastNoiseLite::(Set\w+)') {
      $setter = $matches[1]
      $val = ($l[$i-1].Trim() -replace '^IL_[0-9A-F]+:\s*','') -replace '\s+',' '
      $fld = ''
      for ($k = $i-1; $k -ge [Math]::Max($i-10,0); $k--) {
        if ($l[$k] -match '<([A-Za-z0-9_]+)>5__\d+') { $fld = $matches[1]; break }
      }
      '  {0,-16} {1,-26} = {2}' -f $fld, $setter, $val
    }
    elseif ($t -match 'System\.UInt16\[0\.\.\.,0\.\.\.\]::Set') {
      # block write: value is 2 instructions above, coordinates may differ
      $v = ($l[$i-2].Trim() -replace '^IL_[0-9A-F]+:\s*','')
      '  [block] ' + $v
    }
    elseif ($t -match 'call\s+WorldGeneration::PlaceLiquids') {
      '  [liquid] ' + (($l[($i-3)..($i-1)] | ForEach-Object { ($_.Trim() -replace '^IL_[0-9A-F]+:\s*','') -replace '\s+',' ' }) -join ' | ')
    }
  }
}
