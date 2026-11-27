<#
.SYNOPSIS
  生成自签名代码签名证书并给 exe 签名 —— 只用于本地测试。

.DESCRIPTION
  自签名能让「数字签名」页里出现你的名字，但因为 Windows 不信任这个根，
  SmartScreen / 杀软依然会提示未知发布者。它只能证明文件没被改动，
  证明不了是谁发的。对外发布请换真实证书（或 SignPath 给 OSS 的免费签名）。

.EXAMPLE
  .\tools\selfsigned-test.ps1
  .\tools\selfsigned-test.ps1 -RemoveAfter
#>
param(
    [string]$File = '',
    [switch]$RemoveAfter
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($File)) {
    $File = Join-Path $root 'src\CUInstaller\bin\Release\CUInstaller.exe'
}
if (-not (Test-Path $File)) { throw "找不到 $File，先构建 Release" }

$subject = 'CN=CU Installer (self-signed test only), O=若白令狐'
Write-Host "生成自签名证书：$subject"

$certParams = @{
    Type               = 'CodeSigningCert'
    Subject            = $subject
    KeyUsage           = 'DigitalSignature'
    FriendlyName       = 'CU Installer test signing'
    CertStoreLocation  = 'Cert:\CurrentUser\My'
    NotAfter           = (Get-Date).AddYears(1)
}
$cert = New-SelfSignedCertificate @certParams
Write-Host "证书指纹：$($cert.Thumbprint)"

Write-Host ''
Write-Host '给 exe 签名……'
$signtool = (Get-Command signtool.exe -ErrorAction SilentlyContinue).Source
if (-not $signtool) {
    $kits = 'C:\Program Files (x86)\Windows Kits\10\bin'
    if (Test-Path $kits) {
        $signtool = (Get-ChildItem (Join-Path $kits '*\x64\signtool.exe') -ErrorAction SilentlyContinue |
                     Sort-Object FullName -Descending | Select-Object -First 1).FullName
    }
}
if ($signtool) {
    & $signtool sign /fd SHA256 /a /n 'CU Installer (self-signed test only)' /tr 'http://timestamp.digicert.com' /td SHA256 $File
} else {
    Write-Warning '没找到 signtool.exe（需要 Windows SDK 的 Signing Tools），改用 Set-AuthenticodeSignature'
    Set-AuthenticodeSignature -FilePath $File -Certificate $cert -TimestampServer 'http://timestamp.digicert.com' |
        Format-List Status, StatusMessage
}

$check = Get-AuthenticodeSignature $File
Write-Host ''
Write-Host '---- 结果 ----'
$check | Format-List Status, StatusMessage, SignerCertificate

if ($check.Status -eq 'NotSigned') { throw '签名没有生效' }

Write-Host ''
Write-Host '提醒：自签名证书在别的电脑上属于「不受信任的证书」，SmartScreen 仍会拦。'
Write-Host '      只有真实证书（或 SignPath 免费 OSS 签名）才能让发布者被信任。'

if ($RemoveAfter) {
    Remove-Item (Join-Path 'Cert:\CurrentUser\My' $cert.Thumbprint) -Force
    Write-Host "已删除测试证书 $($cert.Thumbprint)"
}
