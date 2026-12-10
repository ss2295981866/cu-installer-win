<#
  Dump-Cecil.ps1 - Mono.Cecil based IL dumper for Casualties: Unknown (read-only static analysis).
  Modes:
    types    : list types (regex -Pattern on FullName)
    type     : dump one type (fields + constants + methods + properties)
    il       : dump IL of methods whose declaring type matches -TypePattern and name matches -MethodPattern
    search   : regex search over every instruction in the assembly
    strings  : list ldstr operands matching -Pattern
  Examples:
    .\Dump-Cecil.ps1 -Mode types
    .\Dump-Cecil.ps1 -Mode type -TypeName WorldGeneration -OutFile out.txt
    .\Dump-Cecil.ps1 -Mode il -TypePattern 'WorldGenerateTerrain' -MethodPattern 'MoveNext'
    .\Dump-Cecil.ps1 -Mode search -Pattern 'SetSeed' -OutFile seed.txt
#>
param(
  [string]$AssemblyPath = 'E:\steam\steamapps\common\Casualties Unknown\CasualtiesUnknown_Data\Managed\Assembly-CSharp.dll',
  [string]$CecilPath   = 'E:\steam\steamapps\common\Casualties Unknown\BepInEx\core\Mono.Cecil.dll',
  [ValidateSet('types','type','il','search','strings')]
  [string]$Mode = 'types',
  [string]$Pattern = '.*',
  [string]$TypeName = '',
  [string]$TypePattern = '',
  [string]$MethodPattern = '.*',
  [string]$OutFile = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -Path $CecilPath
$script:asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($AssemblyPath)
$script:out = New-Object System.Collections.Generic.List[string]

function Out-Line([string]$s) { $script:out.Add($s) }

function Fmt-Operand($ins) {
  $o = $ins.Operand
  if ($null -eq $o) { return '' }
  if ($o -is [Mono.Cecil.Cil.Instruction]) { return ('IL_' + $o.Offset.ToString('X4')) }
  if ($o -is [System.Array]) {
    $targets = @()
    foreach ($x in $o) { $targets += ('IL_' + $x.Offset.ToString('X4')) }
    return '[' + ($targets -join ',') + ']'
  }
  if ($o -is [string]) { return ('"' + $o + '"') }
  if ($o -is [single]) { return 'float(' + $o.ToString('R', [System.Globalization.CultureInfo]::InvariantCulture) + ')' }
  if ($o -is [double]) { return 'double(' + $o.ToString('R', [System.Globalization.CultureInfo]::InvariantCulture) + ')' }
  if ($o -is [Mono.Cecil.MethodReference]) {
    $ps = @()
    foreach ($p in $o.Parameters) { $ps += $p.ParameterType.Name }
    return $o.DeclaringType.FullName + '::' + $o.Name + '(' + ($ps -join ',') + ')'
  }
  if ($o -is [Mono.Cecil.FieldReference]) { return $o.DeclaringType.FullName + '::' + $o.Name }
  if ($o -is [Mono.Cecil.TypeReference]) { return $o.FullName }
  if ($o -is [Mono.Cecil.Cil.VariableDefinition]) { return 'V_' + $o.Index + ':' + $o.VariableType.Name }
  if ($o -is [Mono.Cecil.ParameterDefinition]) { return 'arg_' + $o.Index + ':' + $o.ParameterType.Name }
  if ($o -is [Mono.Cecil.CallSite]) { return 'callsite' }
  return [string]$o
}

function Fmt-Sig($m) {
  $ps = @()
  foreach ($p in $m.Parameters) { $ps += ($p.ParameterType.Name + ' ' + $p.Name) }
  return $m.ReturnType.Name + ' ' + $m.Name + '(' + ($ps -join ', ') + ')'
}

function Visit-Type($t, [scriptblock]$action) {
  $action.Invoke($t)
  foreach ($n in $t.NestedTypes) { Visit-Type $n $action }
}

function Dump-TypeInfo($t) {
  Out-Line ('=== TYPE ' + $t.FullName + ' ===')
  Out-Line ('Attributes: ' + $t.Attributes)
  if ($null -ne $t.BaseType) { Out-Line ('BaseType: ' + $t.BaseType.FullName) }
  foreach ($i in $t.Interfaces) { Out-Line ('Interface: ' + $i.InterfaceType.FullName) }
  foreach ($c in $t.CustomAttributes) { Out-Line ('CustomAttr: ' + $c.AttributeType.FullName + '  ' + $c.Constructor) }
  Out-Line ('--- Fields (' + $t.Fields.Count + ') ---')
  foreach ($f in $t.Fields) {
    $vis = 'other'
    if ($f.IsPublic) { $vis = 'public' } elseif ($f.IsPrivate) { $vis = 'private' } elseif ($f.IsFamily) { $vis = 'protected' } elseif ($f.IsAssembly) { $vis = 'internal' }
    if ($f.IsStatic) { $vis = 'static ' + $vis }
    $extra = ''
    if ($f.HasConstant) { $extra = '  const=' + [string]$f.Constant + ' (' + $f.Constant.GetType().Name + ')' }
    if ($f.HasCustomAttributes) {
      foreach ($c in $f.CustomAttributes) { $extra += '  [' + $c.AttributeType.Name + ']' }
    }
    Out-Line ('  ' + $f.FieldType.FullName + ' ' + $f.Name + '  <' + $vis + '>' + $extra)
  }
  Out-Line ('--- Properties (' + $t.Properties.Count + ') ---')
  foreach ($p in $t.Properties) { Out-Line ('  ' + $p.PropertyType.FullName + ' ' + $p.Name) }
  Out-Line ('--- Methods (' + $t.Methods.Count + ') ---')
  foreach ($m in $t.Methods) {
    $il = '-'
    if ($m.HasBody) { $il = [string]$m.Body.Instructions.Count }
    Out-Line ('  ' + (Fmt-Sig $m) + '  IL=' + $il + '  attrs=' + $m.Attributes)
  }
  Out-Line ''
}

function Dump-MethodIL($m) {
  Out-Line ('===== METHOD ' + $m.DeclaringType.FullName + '::' + (Fmt-Sig $m) + ' =====')
  Out-Line ('Attributes: ' + $m.Attributes)
  if (-not $m.HasBody) { Out-Line '<no body>'; Out-Line ''; return }
  Out-Line ('MaxStack: ' + $m.Body.MaxStackSize + '  CodeSize: ' + $m.Body.CodeSize + '  InitLocals: ' + $m.Body.InitLocals)
  if ($m.Body.Variables.Count -gt 0) {
    Out-Line '--- Locals ---'
    foreach ($v in $m.Body.Variables) { Out-Line ('  V_' + $v.Index + ' : ' + $v.VariableType.FullName) }
  }
  Out-Line '--- Instructions ---'
  foreach ($i in $m.Body.Instructions) {
    $line = '  IL_' + $i.Offset.ToString('X4') + ': ' + $i.OpCode.Name.PadRight(12) + ' ' + (Fmt-Operand $i)
    Out-Line $line
  }
  if ($m.Body.HasExceptionHandlers) {
    Out-Line '--- ExceptionHandlers ---'
    foreach ($h in $m.Body.ExceptionHandlers) {
      $catch = '-'
      if ($null -ne $h.CatchType) { $catch = $h.CatchType.FullName }
      Out-Line ('  ' + $h.HandlerType + ' try IL_' + $h.TryStart.Offset.ToString('X4') + '-IL_' + $h.TryEnd.Offset.ToString('X4') + ' handler IL_' + $h.HandlerStart.Offset.ToString('X4') + '-IL_' + $h.HandlerEnd.Offset.ToString('X4') + ' catch=' + $catch)
    }
  }
  Out-Line ''
}

$all = @()
Visit-Type $script:asm.MainModule.Types { param($t) $script:all += $t }

switch ($Mode) {
  'types' {
    Out-Line ('Assembly: ' + $script:asm.Name.FullName + '  types(total incl nested)=' + $script:all.Count)
    foreach ($t in $script:all) {
      if ($t.FullName -match $Pattern) {
        $base = '-'
        if ($null -ne $t.BaseType) { $base = $t.BaseType.Name }
        Out-Line ($t.FullName + '  <' + $t.Attributes + '>  base=' + $base + '  fields=' + $t.Fields.Count + ' methods=' + $t.Methods.Count)
      }
    }
  }
  'type' {
    foreach ($t in $script:all) { if ($t.FullName -eq $TypeName -or $t.Name -eq $TypeName) { Dump-TypeInfo $t } }
  }
  'il' {
    foreach ($t in $script:all) {
      if ($t.FullName -notmatch $TypePattern) { continue }
      foreach ($m in $t.Methods) {
        if ($m.Name -notmatch $MethodPattern) { continue }
        Dump-MethodIL $m
      }
    }
  }
  'search' {
    foreach ($t in $script:all) {
      foreach ($m in $t.Methods) {
        if (-not $m.HasBody) { continue }
        foreach ($i in $m.Body.Instructions) {
          $txt = $i.OpCode.Name + ' ' + (Fmt-Operand $i)
          if ($txt -match $Pattern) {
            Out-Line ($t.FullName + '::' + $m.Name + '  IL_' + $i.Offset.ToString('X4') + ': ' + $txt)
          }
        }
      }
    }
  }
  'strings' {
    foreach ($t in $script:all) {
      foreach ($m in $t.Methods) {
        if (-not $m.HasBody) { continue }
        foreach ($i in $m.Body.Instructions) {
          if ($i.OpCode.Code -eq [Mono.Cecil.Cil.Code]::Ldstr -and ([string]$i.Operand) -match $Pattern) {
            Out-Line ($t.FullName + '::' + $m.Name + '  IL_' + $i.Offset.ToString('X4') + ': "' + $i.Operand + '"')
          }
        }
      }
    }
  }
}

if ($OutFile -ne '') {
  $dir = Split-Path -Parent $OutFile
  if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
  Set-Content -Path $OutFile -Value $script:out -Encoding UTF8
  'Wrote ' + $script:out.Count + ' lines to ' + $OutFile
} else {
  [string]::Join([Environment]::NewLine, $script:out)
}
