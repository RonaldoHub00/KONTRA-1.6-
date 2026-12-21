<#
  KONTRA - instalador para os amigos (roda de dentro do KONTRA-Setup.exe, feito pelo IExpress).
  Os arquivos do pacote ficam na mesma pasta deste script.

  Uso normal: o setup chama  powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1
  Teste:      install.ps1 -InstallDir C:\tmp\k -CsgoDir C:\tmp\fakecsgo -Quiet
              (-Quiet = sem perguntas e sem atalhos)
  Seguro para rodar de novo: atualiza o launcher, plugins e logos; nunca apaga nada e
  não sobrescreve dados do launcher (teams.json, mapnames.json, saves) nem configs já instaladas.
#>
param([string]$InstallDir, [string]$CsgoDir, [switch]$Quiet)

$ErrorActionPreference = "Stop"
# a janela do setup fecha sozinha ao terminar: mostra o erro e espera o Enter
trap { Write-Host "`nERRO: $_" -ForegroundColor Red; if (-not $Quiet) { Read-Host "Pressione Enter para fechar" | Out-Null }; exit 1 }
$src = $PSScriptRoot
Add-Type -AssemblyName System.Windows.Forms

function Ask([string]$text, [string]$default) {
    if ($Quiet) { return $default }
    $r = Read-Host "$text [$default]"
    if ($r) { $r.Trim('"', ' ') } else { $default }
}
function IsCsgo([string]$d) { $d -and (Test-Path (Join-Path $d "csgo.exe")) -and (Test-Path (Join-Path $d "csgo")) }

# CS:GO legacy nas bibliotecas da Steam: appmanifest_4465480 primeiro, senão qualquer common\* com csgo.exe na raiz (o CS2 não tem)
function FindCsgo {
    $steam = @()
    foreach ($k in "HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam", "HKLM:\SOFTWARE\Valve\Steam") {
        $p = Get-ItemProperty $k -ErrorAction SilentlyContinue
        if ($p.SteamPath) { $steam += $p.SteamPath }
        if ($p.InstallPath) { $steam += $p.InstallPath }
    }
    $libs = @()
    foreach ($s in $steam | Select-Object -Unique) {
        $libs += $s
        $vdf = Join-Path $s "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) {
            $libs += [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' }
        }
    }
    $libs = $libs | ForEach-Object { $_ -replace '/', '\' } | Select-Object -Unique
    foreach ($l in $libs) {
        $acf = Join-Path $l "steamapps\appmanifest_4465480.acf"
        if ((Test-Path $acf) -and ((Get-Content $acf -Raw) -match '"installdir"\s+"([^"]+)"')) {
            $d = Join-Path $l "steamapps\common\$($Matches[1])"
            if (IsCsgo $d) { return $d }
        }
    }
    foreach ($l in $libs) {
        $common = Join-Path $l "steamapps\common"
        if (Test-Path $common) {
            $d = Get-ChildItem $common -Directory | Where-Object { IsCsgo $_.FullName } |
                Sort-Object { $_.Name -notmatch 'legacy' } | Select-Object -First 1
            if ($d) { return $d.FullName }
        }
    }
    return $null
}

Write-Host "=== Instalador do KONTRA ===" -ForegroundColor Cyan
Write-Host "Precisa da Steam com o CS:GO legacy instalado.`n"

# --- 1) pasta do launcher ----------------------------------------------------
if (-not $InstallDir) { $InstallDir = Ask "Pasta de instalação (Enter = padrão)" (Join-Path $env:LOCALAPPDATA "KONTRA") }
$kontra = Join-Path $InstallDir "kontra"
New-Item -ItemType Directory -Force $kontra | Out-Null
try { Copy-Item (Join-Path $src "KONTRA.exe") $InstallDir -Force }
catch { throw "Não consegui atualizar o KONTRA.exe (feche o launcher e rode o instalador de novo): $_" }
# dados que o próprio launcher edita: só copia se ainda não existem
foreach ($f in "teams.json", "mapnames.json") {
    if (-not (Test-Path (Join-Path $kontra $f))) { Copy-Item (Join-Path $src $f) $kontra }
}
foreach ($z in "logos", "players") {
    Expand-Archive (Join-Path $src "$z.zip") -DestinationPath (Join-Path $kontra $z) -Force
}
Write-Host "Launcher instalado em $InstallDir"

# --- 2) CS:GO legacy ---------------------------------------------------------
if (-not (IsCsgo $CsgoDir)) {
    $CsgoDir = FindCsgo
    if ($CsgoDir) { Write-Host "CS:GO legacy encontrado: $CsgoDir" }
}
while (-not (IsCsgo $CsgoDir)) {
    if ($Quiet) { throw "CS:GO legacy não encontrado (passe -CsgoDir)" }
    Write-Host "Não achei o CS:GO legacy. Escolha a pasta onde fica o csgo.exe." -ForegroundColor Yellow
    $dlg = New-Object System.Windows.Forms.FolderBrowserDialog
    $dlg.Description = "Escolha a pasta do CS:GO legacy (a que tem o csgo.exe)"
    if ($dlg.ShowDialog() -ne "OK") { throw "Instalação cancelada: sem a pasta do CS:GO legacy." }
    $CsgoDir = $dlg.SelectedPath
    if (-not (IsCsgo $CsgoDir)) { Write-Host "Essa pasta não tem csgo.exe e csgo\." -ForegroundColor Red }
}

# --- 3) settings.json (mantém outras chaves que já existam) ------------------
$settingsPath = Join-Path $kontra "settings.json"
$s = [ordered]@{}
if (Test-Path $settingsPath) {
    (Get-Content $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $s[$_.Name] = $_.Value }
}
$s["logos_path"] = Join-Path $kontra "logos"
$s["players_path"] = Join-Path $kontra "players"
$s["csgo_dir"] = $CsgoDir
# UTF-8 sem BOM (o launcher lê com File.ReadAllText)
[IO.File]::WriteAllText($settingsPath, ($s | ConvertTo-Json), (New-Object Text.UTF8Encoding $false))

# --- 4) Metamod + SourceMod + skins no CS:GO (mesma lógica do deploy.ps1) ----
$game = Join-Path $CsgoDir "csgo"
foreach ($pkg in @(@("mmsource-*.zip", "addons\metamod.vdf"), @("sourcemod-*.zip", "addons\sourcemod\bin"),
                   @("weapons-*.zip", "addons\sourcemod\plugins\weapons.smx"), @("gloves-*.zip", "addons\sourcemod\plugins\gloves.smx"),
                   @("ptah-*.zip", "addons\sourcemod\extensions\PTaH.ext.2.csgo.dll"))) {
    $zip = Get-ChildItem $src -Filter $pkg[0] | Select-Object -First 1
    # já instalado = não reextrai (preserva configs que o amigo tenha mudado)
    if (-not (Test-Path (Join-Path $game $pkg[1]))) {
        Write-Host "Instalando $($zip.Name)..."
        Expand-Archive $zip.FullName -DestinationPath $game -Force
    }
}
# plugins do KONTRA (kontra_tdm + weapons/gloves recompilados), logos SVG e kontra\logos.ini
Expand-Archive (Join-Path $src "csgo_overlay.zip") -DestinationPath $game -Force
$core = Join-Path $game "addons\sourcemod\configs\core.cfg"
if (Test-Path $core) { (Get-Content $core -Raw) -replace '"FollowCSGOServerGuidelines"\s+"yes"', '"FollowCSGOServerGuidelines"	"no"' | Set-Content $core -NoNewline }
New-Item -ItemType Directory -Force (Join-Path $game "kontra") | Out-Null
Write-Host "CS:GO preparado: $CsgoDir"

# --- 5) atalhos ----------------------------------------------------------------
if (-not $Quiet) {
    $sh = New-Object -ComObject WScript.Shell
    foreach ($dir in [Environment]::GetFolderPath("Desktop"), [Environment]::GetFolderPath("Programs")) {
        $lnk = $sh.CreateShortcut((Join-Path $dir "KONTRA.lnk"))
        $lnk.TargetPath = Join-Path $InstallDir "KONTRA.exe"
        $lnk.WorkingDirectory = $InstallDir
        $lnk.Save()
    }
    Write-Host "Atalhos KONTRA criados na Área de Trabalho e no menu Iniciar."
}

Write-Host "`nPronto! Abra o KONTRA pelo atalho." -ForegroundColor Green
Write-Host "Para jogar o multiplayer com os amigos, todos precisam do Radmin VPN (grátis): https://www.radmin-vpn.com/"
if (-not $Quiet) { Read-Host "`nPressione Enter para fechar" | Out-Null }
