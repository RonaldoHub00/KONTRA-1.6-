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
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
& "$fw\csc.exe" /nologo /target:winexe /optimize "/out:$(Join-Path $ModDir 'KONTRA.exe')" `
    "/r:$wpf\PresentationFramework.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" "/r:$fw\System.Xaml.dll" `
    (Join-Path $repo "launcher\Kontra.cs") | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar o launcher" }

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

Write-Host "Deploy concluído em $ModDir"
