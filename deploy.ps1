<#
  KONTRA 1.6 - deploy.ps1
  Compila os plugins (.sma -> .amxx) com o amxxpc.exe da pasta do MOD e copia
  tudo que é nosso para dentro do MOD. A fonte da verdade é este repositório:
  nunca edite a pasta do MOD à mão.

  Uso:   .\deploy.ps1                       (usa o caminho padrão do MOD)
         .\deploy.ps1 -ModDir "D:\CS\MOD"   (outro caminho)
#>
param(
    [string]$ModDir = "E:\Games\Counter-Strike 1.6 - MOD"
)

$ErrorActionPreference = "Stop"
$repo   = $PSScriptRoot
$cstrike = Join-Path $ModDir "cstrike"
$script = Join-Path $cstrike "addons\amxmodx\scripting"
$amxxpc = Join-Path $script "amxxpc.exe"

if (-not (Test-Path $amxxpc)) { throw "amxxpc.exe não encontrado em $script (o AMXX está instalado no MOD?)" }

# --- 1) Plugins: compila direto no destino e guarda o .sma junto ------------
$plugDir = Join-Path $cstrike "addons\amxmodx\plugins"
foreach ($sma in Get-ChildItem (Join-Path $repo "plugins") -Filter *.sma) {
    Copy-Item $sma.FullName $script -Force
    $out = Join-Path $plugDir ($sma.BaseName + ".amxx")
    Write-Host "Compilando $($sma.Name)..."
    # amxxpc precisa rodar na pasta scripting para achar o include\
    Push-Location $script
    try { & $amxxpc $sma.Name "-o$out" | Out-Host } finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar $($sma.Name)" }
}

# --- 1b) Launcher: compila launcher\Kontra.cs -> KONTRA.exe na raiz do MOD ---
# Usa o csc.exe do .NET Framework 4 que ja vem no Windows (nada para instalar).
# Se o KONTRA.exe estiver aberto o arquivo fica travado: avisa e segue com o resto do deploy.
try { & (Join-Path $repo "tools\build-launcher.ps1") -Out (Join-Path $ModDir "KONTRA.exe") }
catch { Write-Warning "Launcher não atualizado (feche o KONTRA.exe e rode de novo): $_" }

# --- 2) Configs (arquivos inteiros nossos) ----------------------------------
Copy-Item (Join-Path $repo "configs\amxmodx\plugins.ini") (Join-Path $cstrike "addons\amxmodx\configs\plugins.ini") -Force
Copy-Item (Join-Path $repo "configs\metamod\plugins.ini") (Join-Path $cstrike "addons\metamod\plugins.ini") -Force
# YaPB: só troca as linhas listadas em configs\yapb\overrides.cfg dentro do yapb.cfg
$yapbCfg = Join-Path $cstrike "addons\yapb\conf\yapb.cfg"
$text = Get-Content $yapbCfg -Raw
foreach ($l in Get-Content (Join-Path $repo "configs\yapb\overrides.cfg")) {
    if ($l -match '^(yb_\w+)\s+"(.*)"') {
        $text = [regex]::Replace($text, "(?m)^$($Matches[1])\s+`".*`"", $l)
    }
}
Set-Content $yapbCfg $text -NoNewline

# --- 3) tdm\*.ini: só cria exemplos se ainda não existirem ------------------
$tdm = Join-Path $cstrike "tdm"
New-Item -ItemType Directory -Force $tdm | Out-Null
foreach ($n in "match_config.ini") {
    $dst = Join-Path $tdm $n
    if (-not (Test-Path $dst)) { Copy-Item (Join-Path $repo "configs\tdm\$n.example") $dst }
}

# --- 4) hud.txt: reescreve só as linhas tdm_logo_* (arquivo da Valve) -------
# Só entram logos cujo sprite existe no MOD (gerados por tools\ a partir dos
# logos do próprio usuário).
$hud = Join-Path $cstrike "sprites\hud.txt"
$entries = Get-Content (Join-Path $repo "configs\hud_tdm_logo_entries.txt")
$lines = Get-Content $hud | Where-Object { $_ -notmatch '^tdm_logo_' }
$keep = $entries | Where-Object {
    $_ -match '^(tdm_logo_\S+)' -and (Test-Path (Join-Path $cstrike "sprites\$($Matches[1]).spr"))
}
# A 1a linha do hud.txt e o numero de sprites que o cliente le: se for menor que o
# total, as ultimas entradas (logos 640 e radar) sao ignoradas. Ajusta para o total real.
$body = @($lines | Select-Object -Skip 1) + @($keep)
$count = @($body | Where-Object { $_ -match '^\w+\s+\d+\s+\w+' }).Count
Set-Content $hud (@("$count") + $body)
Write-Host "hud.txt: $(@($keep).Count) entradas de logo."

# --- 5) CS:GO legacy (se instalado): Metamod + SourceMod + plugin kontra_tdm --
# pasta do CS:GO: "csgo_dir" do kontra\settings.json, senao as bibliotecas comuns da Steam
$settings = Join-Path $ModDir "kontra\settings.json"
$cfgDir = if (Test-Path $settings) { (Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json).csgo_dir } else { $null }
$csgo = @($cfgDir) + (@("E:\SteamLibrary", "C:\Program Files (x86)\Steam", "D:\SteamLibrary") |
    ForEach-Object { [IO.Path]::Combine($_, "steamapps\common\Counter-Strike Global Offensive") }) |
    Where-Object { $_ -and [IO.File]::Exists([IO.Path]::Combine($_, "csgo.exe")) } | Select-Object -First 1
if ($csgo) {
    $game = Join-Path $csgo "csgo"
    # pacotes oficiais da AlliedModders baixados em E:\Games\_cs_stack_downloads (nao vao para o repo)
    $stack = "E:\Games\_cs_stack_downloads"
    foreach ($pkg in "mmsource-1.11*-windows.zip", "sourcemod-1.11*-windows.zip") {
        $zip = Get-ChildItem $stack -Filter $pkg | Sort-Object Name | Select-Object -Last 1
        $marker = if ($pkg -like "mm*") { "addons\metamod.vdf" } else { "addons\sourcemod\bin" }
        if ($zip -and -not (Test-Path (Join-Path $game $marker))) {
            Write-Host "Instalando $($zip.Name) no CS:GO..."
            Expand-Archive $zip.FullName -DestinationPath $game -Force
        }
    }
    # skins de arma, faca e luvas (kgns/weapons, kgns/gloves, extensao PTaH), baixados do GitHub
    foreach ($pkg in @(@("weapons-v*.zip", "addons\sourcemod\plugins\weapons.smx"), @("gloves-v*.zip", "addons\sourcemod\plugins\gloves.smx"), @("ptah-v*-windows.zip", "addons\sourcemod\extensions\PTaH.ext.2.csgo.dll"))) {
        $zip = Get-ChildItem $stack -Filter $pkg[0] | Sort-Object Name | Select-Object -Last 1
        if ($zip -and -not (Test-Path (Join-Path $game $pkg[1]))) { Expand-Archive $zip.FullName -DestinationPath $game -Force }
    }
    # skins precisam disso desligado (so vale offline; o jogo abre com -insecure, sem VAC)
    $core = Join-Path $game "addons\sourcemod\configs\core.cfg"
    if (Test-Path $core) { (Get-Content $core -Raw) -replace '"FollowCSGOServerGuidelines"\s+"yes"', '"FollowCSGOServerGuidelines"	"no"' | Set-Content $core -NoNewline }
    $sp = Join-Path $game "addons\sourcemod\scripting"
    # com -insecure a Steam nao valida o SteamID: os plugins de skin (que pedem ID validado)
    # nunca achavam a escolha do jogador. Recompila weapons/gloves aceitando o ID sem validar.
    foreach ($plug in "weapons", "gloves") {
        # bug do gloves com o compilador 1.11: "ct" nao cabe em char[2]
        $menus = Join-Path $sp "gloves\menus.sp"
        if ($plug -eq "gloves" -and (Test-Path $menus)) { (Get-Content $menus -Raw) -replace 'char teamName\[2\];', 'char teamName[3];' | Set-Content $menus -NoNewline }
        $db = Join-Path $sp "$plug\database.sp"
        if (Test-Path $db) {
            $txt = Get-Content $db -Raw
            $new = $txt -replace 'steamid, sizeof\(steamid\), true\)', 'steamid, sizeof(steamid), false)'
            if ($new -ne $txt -or -not (Test-Path (Join-Path $game "addons\sourcemod\plugins\$plug.kontra"))) {
                Set-Content $db $new -NoNewline
                Push-Location $sp
                try { & .\spcomp.exe "$plug.sp" "-o..\plugins\$plug.smx" | Out-Host } finally { Pop-Location }
                if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar $plug.sp" }
                Set-Content (Join-Path $game "addons\sourcemod\plugins\$plug.kontra") "recompilado pelo deploy do KONTRA"
            }
        }
    }
    if (Test-Path (Join-Path $sp "spcomp.exe")) {
        Copy-Item (Join-Path $repo "csgo\kontra_tdm.sp") $sp -Force
        & (Join-Path $sp "spcomp.exe") (Join-Path $sp "kontra_tdm.sp") "-o$(Join-Path $game 'addons\sourcemod\plugins\kontra_tdm.smx')" | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar kontra_tdm.sp" }
    }
    New-Item -ItemType Directory -Force (Join-Path $game "kontra") | Out-Null
    # logos dos times em SVG para o placar (precisa do Python com Pillow)
    $logos = (Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json).logos_path
    if ($logos -and (Test-Path $logos) -and (Get-Command python -ErrorAction SilentlyContinue)) {
        & python (Join-Path $repo "tools\logo2svg.py") $logos $game | Out-Host
    }
    Write-Host "CS:GO: $csgo"
} else {
    Write-Host "CS:GO legacy nao encontrado (csgo.exe): so o CS 1.6 foi atualizado."
}

Write-Host "Deploy concluído em $ModDir"
