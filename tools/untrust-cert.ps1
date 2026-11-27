# 撤销 CU Installer 自签名证书的信任
param([string]$Cer = "$PSScriptRoot\CUInstaller-selfsigned.cer")
$ErrorActionPreference = 'Continue'
if (-not (Test-Path $Cer)) { throw "找不到证书文件：$Cer" }
$x = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2 $Cer
$path = 'Cert:\CurrentUser\Root\' + $x.Thumbprint
if (Test-Path $path) { Remove-Item $path -Force; Write-Host ("已撤销信任：" + $x.Thumbprint) } else { Write-Host '当前用户根存储里没有这个证书' }
