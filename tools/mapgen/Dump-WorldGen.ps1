<#
  Dump-WorldGen.ps1 - one-shot: regenerate every IL dump needed for map generation stage 0.
  Usage:
    .\Dump-WorldGen.ps1                # writes to $env:TEMP\cu-mapgen
    .\Dump-WorldGen.ps1 -OutDir .\out  # writes next to the script
#>
param(
  [string]$OutDir = (Join-Path $env:TEMP 'cu-mapgen')
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dump = Join-Path $here 'Dump-Cecil.ps1'
if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }

$jobs = @(
  @{ name = 'terrain.il.txt';     args = @('-Mode','il','-TypePattern','WorldGeneration/<WorldGenerateTerrain>','-MethodPattern','.*') },
  @{ name = 'structures.il.txt';  args = @('-Mode','il','-TypePattern','WorldGeneration/<WorldGenerateStructures>','-MethodPattern','.*') },
  @{ name = 'instantiate.il.txt'; args = @('-Mode','il','-TypePattern','WorldGeneration/<InstantiateWorld>','-MethodPattern','.*') },
  @{ name = 'genworld.il.txt';    args = @('-Mode','il','-TypePattern','WorldGeneration/<GenerateWorld>','-MethodPattern','.*') },
  @{ name = 'preprocess.il.txt';  args = @('-Mode','il','-TypePattern','WorldGeneration/<WorldPreprocess>','-MethodPattern','.*') },
  @{ name = 'borders.il.txt';     args = @('-Mode','il','-TypePattern','<WorldGenerateWorldBorders>','-MethodPattern','MoveNext') },
  @{ name = 'player.il.txt';      args = @('-Mode','il','-TypePattern','<WorldPlacePlayer>|<WorldPlaceChip>','-MethodPattern','MoveNext') },
  @{ name = 'entities.il.txt';    args = @('-Mode','il','-TypePattern','<WorldPlaceEntities>','-MethodPattern','MoveNext') },
  @{ name = 'finish.il.txt';      args = @('-Mode','il','-TypePattern','<FinishWorldGeneration>','-MethodPattern','MoveNext') },
  @{ name = 'wg.basics.il.txt';   args = @('-Mode','il','-TypePattern','^WorldGeneration$','-MethodPattern','Awake|Start|ContinueRun|RegenerateWorld|SaveAndExit|IncreaseDepthByLayer|GetBlockInfo|GenerateOres|PlaceLiquids|GenerateBlockCircle|UpdateBiomePostProcess|\.cctor|\.ctor') },
  @{ name = 'save.il.txt';        args = @('-Mode','il','-TypePattern','^SaveSystem$','-MethodPattern','SaveGame|TryLoadGame') },
  @{ name = 'fastnoise.type.txt'; args = @('-Mode','type','-TypeName','FastNoiseLite') },
  @{ name = 'saveinfo.type.txt';  args = @('-Mode','type','-TypeName','SaveInfo') }
)

foreach ($j in $jobs) {
  $out = Join-Path $OutDir $j.name
  $p = Start-Process -FilePath 'pwsh' -ArgumentList (@('-NoProfile','-File', $dump) + $j.args + @('-OutFile', $out)) -NoNewWindow -Wait -PassThru
  if ($p.ExitCode -ne 0) { Write-Error ('failed: ' + $j.name) }
  $lines = (Get-Content $out | Measure-Object).Count
  '{0,-22} {1,8} lines' -f $j.name, $lines
}
'Output: ' + (Resolve-Path $OutDir)
