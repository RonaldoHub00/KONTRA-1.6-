<#
  Importa facas CS:GO (v_knife.mdl com faca + luvas) de zips baixados para a pasta do MOD.
  Uso: .\tools\import-knives.ps1 [-Source <pasta com os zips>] [-ModDir <pasta do MOD>]

  Seguranca: nada dos zips e executado. Cada zip e extraido numa pasta temporaria nova,
  so arquivos .mdl/.png/.wav, sem caminhos absolutos ou "..". Todo .mdl precisa comecar com "IDST".
  Gera: cstrike\models\kontra\knives\<id>.mdl, kontra\knives\<id>.png,
        kontra\knives.json (launcher) e cstrike\tdm\knives.ini (plugin kontra_knives).
  Pode rodar de novo quantas vezes quiser: o resultado e o mesmo.
#>
param(
    [string]$Source = "$env:USERPROFILE\Downloads",
    [string]$ModDir = "E:\Games\Counter-Strike 1.6 - MOD"
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem

$cstrike = Join-Path $ModDir "cstrike"
if (-not (Test-Path $cstrike)) { throw "Pasta cstrike nao encontrada em $ModDir" }
$modelDir = Join-Path $cstrike "models\kontra\knives"
$prevDir = Join-Path $ModDir "kontra\knives"
New-Item -ItemType Directory -Force $modelDir, $prevDir, (Join-Path $cstrike "tdm") | Out-Null
Get-ChildItem -LiteralPath $modelDir -Filter *.mdl | Remove-Item  # pasta so nossa: limpa modelos de importacoes antigas

# pastas que nao dizem nada sobre a faca: o nome vem da pasta de cima
$generic = '^(models|knife|knifes|knives|cstrike|with autoinspect|without autoinspect)$'
# tipos de faca conhecidos (o resto do texto vira o nome da skin)
$types = 'M9 Bayonet', 'Bayonet', 'Karambit', 'Butterfly', 'Talon', 'Skeleton', 'Survival', 'Kukri', 'Flip', 'Gut',
         'Huntsman', 'Falchion', 'Bowie', 'Shadow Daggers', 'Navaja', 'Stiletto', 'Ursus', 'Classic', 'Paracord', 'Nomad'
$noKnifeWord = 'M9 Bayonet', 'Bayonet', 'Karambit', 'Shadow Daggers'

$installed = New-Object System.Collections.ArrayList
$skipped = New-Object System.Collections.ArrayList
$failed = New-Object System.Collections.ArrayList
$seen = @{}

function TitleWords([string]$s) {
    # so a primeira letra de cada palavra (nao mexe no resto: "Pandora's", "Phase4")
    return [regex]::Replace($s, "(?<![\w'])[a-z]", { param($m) $m.Value.ToUpper() })
}

function NaturalKey([string]$s) { return [regex]::Replace($s, '\d+', { param($m) $m.Value.PadLeft(8, '0') }) }

# "1.M9 Bayonet Knufe - Fade (Sport Gloves Hedge Maze)" -> Name "M9 Bayonet | Fade", Gloves "Luvas Sport Hedge Maze"
function ParseLabel([string]$label, [string]$pack) {
    $s = ($label -replace '^\d+\.\s*', '' -replace '\s+by\s.*$', '' -replace '_', ' ').Trim()
    $gloves = ''
    if ($s -match '^(.+?)\s*\((.+)\)$') { $s = $matches[1]; $gloves = $matches[2] }
    elseif ($s -match '^(.+?)\s+with\s+(.+)$') { $s = $matches[1]; $gloves = $matches[2] }
    elseif ($s -match 'glove') {
        # pasta com so o nome das luvas (ex.: Kukri mini-pack): a faca vem do nome do pack
        $gloves = $s
        $s = ($pack -replace '\s+by\s.*$', '' -replace '\s*(mini-pack|pack|part \d+).*$', '' -replace '_', ' ').Trim()
    }
    $s = $s -replace 'Knufe', 'Knife' -replace 'Sirvival', 'Survival'
    $name = $s
    foreach ($t in $types) {
        if ($s -match ('^' + $t + '(\s+kni(fe|fes|ves))?(\s|$)')) {
            $skin = $s.Substring($matches[0].Length).Trim(' ', '-')
            $type = if ($noKnifeWord -contains $t) { $t } else { "$t Knife" }
            $name = if ($skin) { "$type | $(TitleWords $skin)" } else { $type }
            break
        }
    }
    if ($gloves) { $gloves = 'Luvas ' + (TitleWords (($gloves -replace '\s*\bgloves?\b\s*', ' ').Trim() -replace '\s+', ' ')) }
    return @{ Name = (TitleWords $name); Gloves = $gloves }
}

function SameFile($a, $b) { return (Get-FileHash $a).Hash -eq (Get-FileHash $b).Hash }

$zips = Get-ChildItem -LiteralPath $Source -Filter *.zip -File | Sort-Object Name
foreach ($zip in $zips) {
    $tmp = $null
    try {
        $za = [IO.Compression.ZipFile]::OpenRead($zip.FullName)
        try {
            $entries = @($za.Entries | Where-Object { $_.Name })
            if (-not ($entries | Where-Object { $_.Name -eq 'v_knife.mdl' })) { continue } # nao e faca (ex.: mapa)
            $tmp = Join-Path ([IO.Path]::GetTempPath()) ("kontra_knife_" + [guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory $tmp | Out-Null
            foreach ($e in $entries) {
                $rel = $e.FullName -replace '/', '\'
                if ([IO.Path]::GetExtension($rel).ToLower() -notin '.mdl', '.png', '.wav') { continue }
                $dst = [IO.Path]::GetFullPath((Join-Path $tmp $rel))
                if ($rel -match '^\\|:|(^|\\)\.\.(\\|$)' -or -not $dst.StartsWith($tmp + '\')) {
                    [void]$skipped.Add("$($zip.Name): caminho perigoso recusado: $rel"); continue
                }
                if ($e.Length -gt 64MB) { [void]$skipped.Add("$($zip.Name): arquivo grande demais: $rel"); continue }
                New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
                [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $dst, $true)
            }
        } finally { $za.Dispose() }

        $added = 0
        foreach ($m in (Get-ChildItem -LiteralPath $tmp -Recurse -Filter v_knife.mdl -File | Sort-Object FullName)) {
            $dir = $m.Directory
            # prefere a versao sem auto-inspecionar
            if ($dir.Name -eq 'with autoinspect' -and (Test-Path -LiteralPath (Join-Path $dir.Parent.FullName 'without autoinspect\v_knife.mdl'))) { continue }

            $relPath = $m.FullName.Substring($tmp.Length + 1)
            $fs = [IO.File]::OpenRead($m.FullName)
            $buf = New-Object byte[] 4; $n = $fs.Read($buf, 0, 4); $fs.Dispose()
            if ([Text.Encoding]::ASCII.GetString($buf, 0, $n) -ne 'IDST') { [void]$failed.Add("$($zip.Name): nao e um modelo valido: $relPath"); continue }

            # sobe ate a primeira pasta com nome util; no caminho pega a 1a imagem de preview
            $label = $zip.BaseName; $png = $null; $d = $dir
            while ($d.FullName -ne $tmp) {
                if (-not $png) {
                    $png = Get-ChildItem -LiteralPath $d.FullName -Filter *.png -File | Sort-Object { NaturalKey $_.Name } | Select-Object -First 1
                    if (-not $png -and (Test-Path -LiteralPath "$($d.FullName).png")) { $png = Get-Item -LiteralPath "$($d.FullName).png" }
                }
                if ($d.Name -notmatch $generic) { $label = $d.Name; break }
                $d = $d.Parent
            }
            $pack = if ($relPath.Contains('\')) { $relPath.Split('\')[0] } else { $zip.BaseName }

            $p = ParseLabel $label $pack
            $id = (($p.Name + ' ' + ($p.Gloves -replace '^Luvas ', '')).ToLower() -replace '[^a-z0-9]+', '_').Trim('_')
            if ($seen.ContainsKey($id)) { [void]$skipped.Add("$($zip.Name): repetida ($id ja veio de $($seen[$id]))"); continue }
            $seen[$id] = $zip.Name

            # o engine so aceita caminhos de modelo com menos de 64 caracteres: arquivo curto e estavel (hash do id)
            $md5 = [Security.Cryptography.MD5]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($id))
            $file = 'k_' + ([BitConverter]::ToString($md5) -replace '-', '').Substring(0, 8).ToLower()
            Copy-Item -LiteralPath $m.FullName (Join-Path $modelDir "$file.mdl") -Force
            $preview = ''
            if ($png) { Copy-Item -LiteralPath $png.FullName (Join-Path $prevDir "$id.png") -Force; $preview = "kontra\knives\$id.png" }
            else { [void]$skipped.Add("$($zip.Name): $id sem imagem de preview (instalada mesmo assim)") }
            [void]$installed.Add([pscustomobject]@{ Id = $id; Name = $p.Name; Gloves = $p.Gloves; Model = "models/kontra/knives/$file.mdl"; Preview = $preview })
            $added++
        }

        # sons do pack (as animacoes dos modelos tocam esses arquivos)
        if ($added -gt 0) {
            foreach ($w in (Get-ChildItem -LiteralPath $tmp -Recurse -Filter *.wav -File | Sort-Object FullName)) {
                $r = $w.FullName.Substring($tmp.Length + 1)
                if ($r -notmatch '(^|\\)sound\\(.+)$') { continue }
                $soundRel = $matches[2]
                $dst = Join-Path $cstrike "sound\$soundRel"
                if (Test-Path -LiteralPath $dst) {
                    # nunca troca um som que ja existe (originais do jogo ou de outro pack)
                    if (-not (SameFile $w.FullName $dst)) { [void]$skipped.Add("$($zip.Name): som mantido (ja existe diferente): sound\$soundRel") }
                    continue
                }
                New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
                Copy-Item -LiteralPath $w.FullName $dst
            }
        }
    } catch {
        [void]$failed.Add("$($zip.Name): $($_.Exception.Message)")
    } finally {
        if ($tmp -and (Test-Path -LiteralPath $tmp)) { Remove-Item -LiteralPath $tmp -Recurse -Force }
    }
}

$sorted = @($installed | Sort-Object Name, Gloves)
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $ModDir "kontra\knives.json"), (ConvertTo-Json -InputObject $sorted), $utf8)
[IO.File]::WriteAllLines((Join-Path $cstrike "tdm\knives.ini"), [string[]]@($sorted | ForEach-Object { "$($_.Id)=$($_.Model)" }), $utf8)

Write-Host ""
Write-Host "Facas instaladas: $($sorted.Count)"
foreach ($k in $sorted) { Write-Host ("  {0,-45} {1}" -f $k.Name, $k.Gloves) }
if ($skipped.Count) { Write-Host "Pulados/avisos: $($skipped.Count)"; $skipped | ForEach-Object { Write-Host "  $_" } }
if ($failed.Count) { Write-Host "Falhas: $($failed.Count)" -ForegroundColor Red; $failed | ForEach-Object { Write-Host "  $_" -ForegroundColor Red } }
