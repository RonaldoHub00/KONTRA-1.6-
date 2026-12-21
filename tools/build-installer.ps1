<#
  KONTRA - gera o KONTRA-Setup.exe (instalador para os amigos) com o IExpress do Windows.
  Nada para baixar: usa csc (launcher), spcomp do seu CS:GO e iexpress.exe.
  O setup sai FORA do repositório (tem pacotes de terceiros, logos e fotos: não vai para o GitHub).

  Uso: .\tools\build-installer.ps1 [-ModDir "E:\Games\Counter-Strike 1.6 - MOD"] [-Out "E:\Games\KONTRA-Setup"]
#>
param(
    [string]$ModDir = "E:\Games\Counter-Strike 1.6 - MOD",
    [string]$Out = "E:\Games\KONTRA-Setup",
    [string]$Stack = "E:\Games\_cs_stack_downloads"
)
$ErrorActionPreference = "Stop"
$repo = Split-Path $PSScriptRoot
$pay = Join-Path $Out "payload"
if (Test-Path $pay) { Remove-Item $pay -Recurse -Force }  # pasta de trabalho nossa, recriada a cada build
New-Item -ItemType Directory -Force $pay | Out-Null

$settings = Get-Content (Join-Path $ModDir "kontra\settings.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$csgo = $settings.csgo_dir
$game = Join-Path $csgo "csgo"
$logos = $settings.logos_path
# mesmo padrão do launcher (Data.cs DefaultPlayers) quando não está no settings.json
$players = if ($settings.players_path) { $settings.players_path } else { "E:\PACK DE EDIÇÃO CS\Players" }

# 1) launcher novo + script de instalação (UTF-8 com BOM: o PowerShell 5.1 lê os acentos certo)
try { & (Join-Path $PSScriptRoot "build-launcher.ps1") -Out (Join-Path $pay "KONTRA.exe") }
catch {
    Write-Warning "Launcher não compilou: usando o KONTRA.exe que já está em $ModDir ($_)"
    Copy-Item (Join-Path $ModDir "KONTRA.exe") $pay
}
$ps = Get-Content (Join-Path $PSScriptRoot "installer\install.ps1") -Raw -Encoding UTF8
[IO.File]::WriteAllText((Join-Path $pay "install.ps1"), $ps, (New-Object Text.UTF8Encoding $true))

# 2) dados do launcher
foreach ($f in "teams.json", "mapnames.json") { Copy-Item (Join-Path $ModDir "kontra\$f") $pay }

# 3) pacotes de terceiros (os mesmos que o deploy.ps1 instala)
foreach ($pkg in "mmsource-1.11*-windows.zip", "sourcemod-1.11*-windows.zip", "weapons-v*.zip", "gloves-v*.zip", "ptah-v*-windows.zip") {
    $zip = Get-ChildItem $Stack -Filter $pkg | Sort-Object Name | Select-Object -Last 1
    if (-not $zip) { throw "Falta $pkg em $Stack" }
    Copy-Item $zip.FullName $pay
}

# 4) overlay do CS:GO: plugins (kontra_tdm compilado agora + weapons/gloves já corrigidos), SVGs e logos.ini
$ov = Join-Path $Out "overlay"
if (Test-Path $ov) { Remove-Item $ov -Recurse -Force }
$plug = New-Item -ItemType Directory -Force (Join-Path $ov "addons\sourcemod\plugins")
$sp = Join-Path $game "addons\sourcemod\scripting"
& (Join-Path $sp "spcomp.exe") (Join-Path $repo "csgo\kontra_tdm.sp") "-o$(Join-Path $plug 'kontra_tdm.smx')" | Out-Host
if ($LASTEXITCODE -ne 0) {
    Write-Warning "kontra_tdm.sp não compilou: usando o kontra_tdm.smx instalado no seu CS:GO"
    Copy-Item (Join-Path $game "addons\sourcemod\plugins\kontra_tdm.smx") $plug
}
foreach ($p in "weapons", "gloves") { Copy-Item (Join-Path $game "addons\sourcemod\plugins\$p.smx") $plug }
$svgRel = "materials\panorama\images\tournaments\teams"
$svgDir = New-Item -ItemType Directory -Force (Join-Path $ov $svgRel)
Copy-Item (Join-Path $game "$svgRel\k*.svg") $svgDir
New-Item -ItemType Directory -Force (Join-Path $ov "kontra") | Out-Null
Copy-Item (Join-Path $game "kontra\logos.ini") (Join-Path $ov "kontra")
Compress-Archive (Join-Path $ov "*") (Join-Path $pay "csgo_overlay.zip")

# 5) logos dos times (PNG, como estão) e fotos dos jogadores reduzidas
#    (o launcher mostra as fotos com 160 px: as originais somam ~500 MB, 320 px basta)
Compress-Archive (Join-Path $logos "*") (Join-Path $pay "logos.zip")
Add-Type -AssemblyName System.Drawing
$small = Join-Path $Out "players"
if (Test-Path $small) { Remove-Item $small -Recurse -Force }
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq "image/jpeg" }
$q = New-Object Drawing.Imaging.EncoderParameters 1
$q.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality, [long]85)
foreach ($f in Get-ChildItem $players -Recurse -File -Include *.jpg, *.jpeg, *.png) {
    $dst = Join-Path $small $f.FullName.Substring($players.Length).TrimStart('\')
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    $img = [Drawing.Image]::FromFile($f.FullName)
    try {
        $w = [Math]::Min(320, $img.Width); $h = [int]($img.Height * $w / $img.Width)
        $bmp = New-Object Drawing.Bitmap $img, $w, $h
        # PNG continua PNG (pode ter transparência); JPG regrava com qualidade 85
        if ($f.Extension -eq ".png") { $bmp.Save($dst, [Drawing.Imaging.ImageFormat]::Png) } else { $bmp.Save($dst, $jpeg, $q) }
        $bmp.Dispose()
    } finally { $img.Dispose() }
}
Compress-Archive (Join-Path $small "*") (Join-Path $pay "players.zip")

# 6) IExpress: arquivos soltos (sem pastas) + .SED gerado
$files = Get-ChildItem $pay -File
$sed = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=0
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=%InstallPrompt%
DisplayLicense=%DisplayLicense%
FinishMessage=%FinishMessage%
TargetName=%TargetName%
FriendlyName=%FriendlyName%
AppLaunched=%AppLaunched%
PostInstallCmd=%PostInstallCmd%
AdminQuietInstCmd=%AdminQuietInstCmd%
UserQuietInstCmd=%UserQuietInstCmd%
SourceFiles=SourceFiles
[Strings]
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName=$(Join-Path $Out "KONTRA-Setup.exe")
FriendlyName=KONTRA - Instalador
AppLaunched=powershell.exe -NoProfile -ExecutionPolicy Bypass -File install.ps1
PostInstallCmd=<None>
AdminQuietInstCmd=
UserQuietInstCmd=
$(($files | ForEach-Object -Begin { $i = 0 } -Process { "FILE$i=`"$($_.Name)`""; $i++ }) -join "`r`n")
[SourceFiles]
SourceFiles0=$pay\
[SourceFiles0]
$(($files | ForEach-Object -Begin { $i = 0 } -Process { "%FILE$i%="; $i++ }) -join "`r`n")
"@
$sedPath = Join-Path $Out "kontra.sed"
Set-Content $sedPath $sed -Encoding Default
$exe = Join-Path $Out "KONTRA-Setup.exe"
if (Test-Path $exe) { Remove-Item $exe -Force }
& "$env:WINDIR\System32\iexpress.exe" /N /Q $sedPath | Out-Null  # Out-Null faz esperar o app (GUI) terminar
if (-not (Test-Path $exe)) { throw "IExpress não gerou o $exe" }
Write-Host ("KONTRA-Setup.exe: {0:N1} MB em {1}" -f ((Get-Item $exe).Length / 1MB), $Out)
