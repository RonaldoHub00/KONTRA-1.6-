<#
  Compila launcher\*.cs em um .exe (WPF, C# 5, csc do .NET Framework 4 do Windows).
  Uso: .\tools\build-launcher.ps1 -Out C:\caminho\KONTRA.exe [-Extra stub1.cs,stub2.cs]
#>
param([Parameter(Mandatory = $true)][string]$Out, [string[]]$Extra = @())
$ErrorActionPreference = "Stop"
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
& "$fw\csc.exe" /nologo /target:winexe /optimize "/out:$Out" `
    "/r:$wpf\PresentationFramework.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" "/r:$fw\System.Xaml.dll" `
    "/r:$fw\System.Web.Extensions.dll" (Join-Path $PSScriptRoot "..\launcher\*.cs") @Extra | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar o launcher" }
