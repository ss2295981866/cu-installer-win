# 把 CU Installer 的自签名证书装进「当前用户 → 受信任的根证书颁发机构」
# 仅对当前用户生效，可随时用 untrust-cert.ps1 撤销
param([string]$Cer = "$PSScriptRoot\CUInstaller-selfsigned.cer")
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $Cer)) { throw "找不到证书文件：$Cer" }
$c = Import-Certificate -FilePath $Cer -CertStoreLocation 'Cert:\CurrentUser\Root'
Write-Host ("已信任：" + $c.Subject + "（指纹 " + $c.Thumbprint + "）")
Write-Host '撤销：.\untrust-cert.ps1'
