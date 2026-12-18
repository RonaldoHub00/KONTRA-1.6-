<#
  Importa skins de armas (v_<arma>.mdl, muitas com luvas) de arquivos baixados (.zip/.rar/.7z)
  para a pasta do MOD. Facas ficam com o import-knives.ps1.
  Uso: .\tools\import-skins.ps1 [-Source <pasta>] [-ModDir <pasta do MOD>]

  Precisa do 7-Zip (C:\Program Files\7-Zip\7z.exe) para ler .rar/.7z.
  Seguranca: nada dos arquivos e executado. Cada um e extraido numa pasta temporaria nova,
  so .mdl/.png/.jpg/.wav, sem caminhos absolutos ou "..". Todo .mdl precisa comecar com "IDST".
  Gera: cstrike\models\kontra\skins\s_<hash>.mdl, kontra\skins\<id>.png,
        kontra\skins.json (launcher) e cstrike\tdm\skins.ini (plugin kontra_skins: id=arma,modelo).
#>
param(
    [string]$Source = "$env:USERPROFILE\Downloads",
    [string]$ModDir = "E:\Games\Counter-Strike 1.6 - MOD"
)
$ErrorActionPreference = "Stop"
$7z = "$env:ProgramFiles\7-Zip\7z.exe"
if (-not (Test-Path $7z)) { throw "7-Zip nao encontrado em $7z" }

$cstrike = Join-Path $ModDir "cstrike"
if (-not (Test-Path $cstrike)) { throw "Pasta cstrike nao encontrada em $ModDir" }
$modelDir = Join-Path $cstrike "models\kontra\skins"
$prevDir = Join-Path $ModDir "kontra\skins"
New-Item -ItemType Directory -Force $modelDir, $prevDir, (Join-Path $cstrike "tdm") | Out-Null
Get-ChildItem -LiteralPath $modelDir -Filter *.mdl | Remove-Item  # pasta so nossa
Get-ChildItem -LiteralPath $prevDir -File | Remove-Item

# nome do arquivo v_<x>.mdl -> id da arma no loadout (igual ao tdm_core) e nome mostrado
$weapons = [ordered]@{
    ak47 = 'AK-47'; m4a1 = 'M4A1'; awp = 'AWP'; famas = 'FAMAS'; galil = 'Galil'; aug = 'AUG'; sg552 = 'SG 552'
    m3 = 'M3'; xm1014 = 'XM1014'; mp5 = 'MP5'; p90 = 'P90'; ump45 = 'UMP-45'; mac10 = 'MAC-10'; tmp = 'TMP'; scout = 'Scout'
    usp = 'USP'; glock18 = 'Glock-18'; p228 = 'P228'; deagle = 'Desert Eagle'; elite = 'Dual Elites'; fiveseven = 'Five-SeveN'
}
function WeaponId([string]$w) { if ($w -eq 'mp5') { return 'mp5navy' } return $w }

# pastas que nao dizem nada sobre a skin: o nome vem da pasta de cima
$generic = '^(models|cstrike|cstrike_addon|czero_hd|choose v models|choose skins|csgo animations|imbrokeru animations|.*\b(arms|hands)|\+\+sticker|w,p|p & w models|___ak___)$'
# palavras de arma/site que saem do nome da skin
$noise = '\b(cs2|csgo|cs 1\.6|ak ?47|ak|m4a1|m4|awp|usp|glock ?18|glock|deagle|dk|desert eagle|v|by .*|new)\b'

$installed = New-Object System.Collections.ArrayList
$skipped = New-Object System.Collections.ArrayList
$failed = New-Object System.Collections.ArrayList
$seen = @{}
$custom = 0

function TitleWords([string]$s) { return [regex]::Replace($s, "(?<![\w'])[a-z]", { param($m) $m.Value.ToUpper() }) }
function SameFile($a, $b) { return (Get-FileHash $a).Hash -eq (Get-FileHash $b).Hash }

# "M4A1 Syrex with Specialist Gloves Crimson Kimono by alton1k" -> skin "Syrex", luvas "Luvas Specialist Crimson Kimono"
function ParseLabel([string]$label) {
    $s = $label -replace '_[0-9a-f]{5}$', '' -replace '[_!\[\]]', ' ' -replace '\(.*?\)', ' '
    $gloves = ''
    if ($s -match '^(.*?)\s+with\s+(.*?)(\s+by\s.*)?$') { $s = $matches[1]; $gloves = $matches[2] }
    $skin = (($s -replace '\s+by\s.*$', '') -replace $noise, ' ' -replace '[-\s]+', ' ').Trim()
    if ($gloves) { $gloves = 'Luvas ' + (TitleWords (($gloves -replace '\s*\bgloves?\b\s*', ' ').Trim() -replace '\s+', ' ')) }
    return @{ Skin = (TitleWords $skin); Gloves = $gloves }
}

$archives = Get-ChildItem -LiteralPath $Source -File | Where-Object { $_.Extension -in '.zip', '.rar', '.7z' } | Sort-Object Name
foreach ($arc in $archives) {
    $tmp = $null
    try {
        # lista antes de extrair: so segue se tiver modelo de arma (nao faca) e nenhum caminho perigoso
        $paths = @(& $7z l -slt -ba $arc.FullName 2>$null | Where-Object { $_ -like 'Path = *' } | ForEach-Object { $_.Substring(7) })
        # so pacotes de arma: v_<arma>.mdl, ou um .mdl solto num pacote com nome de arma (ex.: m4a1_neon.zip)
        $armaNoNome = @($weapons.Keys | Where-Object { $arc.BaseName -match $_ }).Count -gt 0
        $mdls = @($paths | Where-Object {
            $n = [IO.Path]::GetFileNameWithoutExtension($_).ToLower()
            $_ -match '\.mdl$' -and (($n -match '^v_(.+)$' -and $weapons.Contains($matches[1])) -or ($armaNoNome -and $n -notmatch '^[pwv]_'))
        })
        if (-not $mdls) { continue }
        $bad = @($paths | Where-Object { $_ -match '^\\|:|(^|\\)\.\.(\\|$)' })
        if ($bad) { [void]$failed.Add("$($arc.Name): caminho perigoso, arquivo ignorado: $($bad[0])"); continue }

        $tmp = Join-Path ([IO.Path]::GetTempPath()) ("kontra_skin_" + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory $tmp | Out-Null
        & $7z x $arc.FullName "-o$tmp" -y -r '*.mdl' '*.png' '*.jpg' '*.wav' | Out-Null
        if ($LASTEXITCODE -gt 1) { throw "7-Zip falhou (codigo $LASTEXITCODE)" }

        # arma pelo nome do arquivo; "neon.mdl" sem v_ -> arma pelo nome do pacote
        $groups = @{}
        foreach ($m in (Get-ChildItem -LiteralPath $tmp -Recurse -Filter *.mdl -File | Sort-Object FullName)) {
            if ($m.Name -match '^[pw]_' -or $m.Name -eq 'v_knife.mdl') { continue }
            $w = if ($m.BaseName -match '^v_(.+)$') { $matches[1].ToLower() } else { ($weapons.Keys | Where-Object { $arc.BaseName -match $_ } | Select-Object -First 1) }
            if (-not $w -or -not $weapons.Contains($w)) { [void]$skipped.Add("$($arc.Name): arma desconhecida: $($m.Name)"); continue }

            # sobe ate a pasta com nome util (para packs com varias opcoes de braco, fica uma por skin)
            $label = $arc.BaseName; $d = $m.Directory; $png = $null
            while ($d.FullName.Length -gt $tmp.Length) {
                if (-not $png) { $png = Get-ChildItem -LiteralPath $d.FullName -File | Where-Object { $_.Extension -in '.png', '.jpg' } | Sort-Object Name | Select-Object -First 1 }
                # nome com caracteres estranhos (codificacao do zip) nao serve de nome
                if ($d.Name -notmatch $generic -and $d.Name -match '^[A-Za-z0-9\s''&().,+_-]+$') { $label = $d.Name; break }
                $d = $d.Parent
            }
            if (-not $png) { $png = Get-ChildItem -LiteralPath $tmp -Recurse -File | Where-Object { $_.Extension -in '.png', '.jpg' } | Sort-Object FullName | Select-Object -First 1 }
            $key = "$w|$label"
            # varias versoes de braco: prefere "CSGO Animations\CT Arms"
            if ($groups.ContainsKey($key) -and $m.FullName -notmatch 'CSGO Animations\\CT Arms') { continue }
            $groups[$key] = @{ Mdl = $m; Weapon = $w; Label = $label; Png = $png }
        }

        $added = 0
        foreach ($g in ($groups.Values | Sort-Object { $_.Mdl.FullName })) {
            $fs = [IO.File]::OpenRead($g.Mdl.FullName)
            $buf = New-Object byte[] 4; $n = $fs.Read($buf, 0, 4); $fs.Dispose()
            if ([Text.Encoding]::ASCII.GetString($buf, 0, $n) -ne 'IDST') { [void]$failed.Add("$($arc.Name): nao e um modelo valido: $($g.Mdl.Name)"); continue }

            $p = ParseLabel $g.Label
            if (-not $p.Skin) { $p.Skin = TitleWords (($arc.BaseName -replace '_[0-9a-f]{5}$', '' -replace '[_\-]+', ' ' -replace $noise, ' ' -replace '\s+', ' ').Trim()) }
            if (-not $p.Skin) { $custom++; $p.Skin = "Custom $custom" }
            $wid = WeaponId $g.Weapon
            $name = "$($weapons[$g.Weapon]) | $($p.Skin)"
            $id = ($wid + '_' + ($p.Skin + ' ' + ($p.Gloves -replace '^Luvas ', '')).ToLower() -replace '[^a-z0-9]+', '_').Trim('_')
            if ($seen.ContainsKey($id)) { [void]$skipped.Add("$($arc.Name): repetida ($id ja veio de $($seen[$id]))"); continue }
            $seen[$id] = $arc.Name

            # caminho de modelo < 64 caracteres (limite do engine): nome curto e estavel
            $md5 = [Security.Cryptography.MD5]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($id))
            $file = 's_' + ([BitConverter]::ToString($md5) -replace '-', '').Substring(0, 8).ToLower()
            Copy-Item -LiteralPath $g.Mdl.FullName (Join-Path $modelDir "$file.mdl") -Force
            $preview = ''
            if ($g.Png) { $ext = $g.Png.Extension.ToLower(); Copy-Item -LiteralPath $g.Png.FullName (Join-Path $prevDir "$id$ext") -Force; $preview = "kontra\skins\$id$ext" }
            [void]$installed.Add([pscustomobject]@{ Id = $id; Weapon = $wid; Name = $name; Gloves = $p.Gloves; Model = "models/kontra/skins/$file.mdl"; Preview = $preview })
            $added++
        }

        # sons do pack em sound\... (as animacoes tocam esses arquivos); nunca troca um som que ja existe
        if ($added -gt 0) {
            foreach ($w in (Get-ChildItem -LiteralPath $tmp -Recurse -Filter *.wav -File | Sort-Object FullName)) {
                $r = $w.FullName.Substring($tmp.Length + 1)
                if ($r -notmatch '(^|\\)sound\\(.+)$') { continue }
                $dst = Join-Path $cstrike "sound\$($matches[2])"
                if (Test-Path -LiteralPath $dst) {
                    if (-not (SameFile $w.FullName $dst)) { [void]$skipped.Add("$($arc.Name): som mantido (ja existe diferente): sound\$($matches[2])") }
                    continue
                }
                New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
                Copy-Item -LiteralPath $w.FullName $dst
            }
        }
    } catch {
        [void]$failed.Add("$($arc.Name): $($_.Exception.Message)")
    } finally {
        if ($tmp -and (Test-Path -LiteralPath $tmp)) { Remove-Item -LiteralPath $tmp -Recurse -Force }
    }
}

$sorted = @($installed | Sort-Object Name, Gloves)
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $ModDir "kontra\skins.json"), (ConvertTo-Json -InputObject $sorted), $utf8)
[IO.File]::WriteAllLines((Join-Path $cstrike "tdm\skins.ini"), [string[]]@($sorted | ForEach-Object { "$($_.Id)=$($_.Weapon),$($_.Model)" }), $utf8)

Write-Host ""
Write-Host "Skins instaladas: $($sorted.Count)"
foreach ($k in $sorted) { Write-Host ("  {0,-40} {1}" -f $k.Name, $k.Gloves) }
if ($skipped.Count) { Write-Host "Pulados/avisos: $($skipped.Count)"; $skipped | ForEach-Object { Write-Host "  $_" } }
if ($failed.Count) { Write-Host "Falhas: $($failed.Count)" -ForegroundColor Red; $failed | ForEach-Object { Write-Host "  $_" -ForegroundColor Red } }
