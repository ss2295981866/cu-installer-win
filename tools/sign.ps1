# CU Installer 签名脚本（自签名 / 正式证书都支持）
# 用法：
#   .\sign.ps1 -Exe .\CUInstaller.exe                      # 已装好的证书（按指纹）
#   .\sign.ps1 -Exe .\CUInstaller.exe -Pfx my.pfx -PfxPassword ***   # 用 pfx 签
#   .\sign.ps1 -Exe .\CUInstaller.exe -CreateSelfSigned    # 没有证书时现做一个自签名
# 依赖 signtool.exe：Windows SDK 自带；没有就从 NuGet 下 SDK BuildTools（脚本会提示）
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Pfx = '',
    [string]$PfxPassword = '',
    [switch]$CreateSelfSigned,
    [string]$Subject = 'CN=若白令狐, O=若白令狐, C=CN',
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'

function Find-SignTool {
    $candidates = @(
        "$env:ProgramFiles (x86)\Windows Kits\10\bin\*\x64\signtool.exe",
        "$env:ProgramFiles\Windows Kits\10\bin\*\x64\signtool.exe",
        "$PSScriptRoot\signtool.exe"
    )
    foreach ($c in $candidates) {
        $hit = Get-ChildItem $c -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
        if ($hit) { return $hit.FullName }
    }
    throw '找不到 signtool.exe。装 Windows SDK，或从 NuGet 下载 Microsoft.Windows.SDK.BuildTools 解压后把 signtool.exe 放到本脚本同目录。'
}

$signtool = Find-SignTool
Write-Host "signtool: $signtool"

if (-not (Test-Path $Exe)) { throw "找不到要签的文件：$Exe" }

if ($CreateSelfSigned) {
    $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -like '*若白令狐*' } | Select-Object -First 1
    if (-not $cert) {
        $p = @{
            Type = 'CodeSigningCert'; Subject = $Subject; KeyUsage = 'DigitalSignature'
            KeyExportPolicy = 'Exportable'; KeyLength = 2048; HashAlgorithm = 'SHA256'
            CertStoreLocation = 'Cert:\CurrentUser\My'; NotAfter = (Get-Date).AddYears(5)
            TextExtension = @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
        }
        $cert = New-SelfSignedCertificate @p
    }
    $cerPath = Join-Path $PSScriptRoot 'CUInstaller-selfsigned.cer'
    Export-Certificate -Cert $cert -FilePath $cerPath | Out-Null
    Write-Host "已准备自签名证书，公钥导出到：$cerPath"
    Write-Host '想让别人机器上显示发行商，需要对方双击这个 .cer 装进「受信任的根证书颁发机构」（见 tools\trust-cert.ps1）。'
    & $signtool sign /sha1 $cert.Thumbprint /fd sha256 /d "CU Installer" /du "https://rblh.cn/cu/" /tr $TimestampUrl /td sha256 $Exe
}
elseif ($Pfx -ne '') {
    & $signtool sign /f $Pfx /p $PfxPassword /fd sha256 /d "CU Installer" /du "https://rblh.cn/cu/" /tr $TimestampUrl /td sha256 $Exe
}
else {
    $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.HasPrivateKey } | Select-Object -First 1
    if (-not $cert) { throw '证书库里没有带私钥的代码签名证书，用 -CreateSelfSigned 或 -Pfx。' }
    & $signtool sign /sha1 $cert.Thumbprint /fd sha256 /d "CU Installer" /du "https://rblh.cn/cu/" /tr $TimestampUrl /td sha256 $Exe
}

if ($LASTEXITCODE -ne 0) { throw "签名失败（signtool 退出码 $LASTEXITCODE）" }

Write-Host ''
# 校验只作为参考输出，失败不当作致命错误（自签名证书本来就不会通过链校验）
try { & $signtool verify /pa /v $Exe 2>&1 | ForEach-Object { Write-Host $_ } } catch { Write-Host ("verify 输出：" + $_.Exception.Message) }
$sig = Get-AuthenticodeSignature $Exe
Write-Host ("状态：" + $sig.Status)
if ($sig.SignerCertificate) { Write-Host ("签名者：" + $sig.SignerCertificate.Subject) }
if ($sig.Status -ne 'Valid') {
    Write-Host '状态不是 Valid：多半是自签名证书没被信任（或用了弱算法/已过期）。'
    Write-Host '自签名证书只在「装了该证书」的机器上算可信，公网分发仍会显示未知发布者。'
}