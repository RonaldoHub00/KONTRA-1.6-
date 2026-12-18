# Facas (faca + luvas)

O KONTRA troca o modelo da faca em primeira pessoa por facas estilo CS:GO, com as luvas já no modelo.

## Onde colocar as facas

Baixe os zips das facas (cada variante tem um `v_knife.mdl`) e deixe na pasta Downloads (ou em outra pasta qualquer). Zips sem `v_knife.mdl`, como mapas, são ignorados.

## Como instalar

```powershell
.\tools\import-knives.ps1                         # lê os zips de Downloads
.\tools\import-knives.ps1 -Source D:\facas -ModDir "E:\Games\Counter-Strike 1.6 - MOD"
```

O script não executa nada dos zips. Ele extrai só `.mdl`, `.png` e `.wav` numa pasta temporária e confere se cada modelo é válido. Depois instala:

- o modelo em `cstrike\models\kontra\knives\<id>.mdl`
- a imagem de preview em `kontra\knives\<id>.png` (para o launcher)
- os sons do pack em `cstrike\sound\...` (um som que já existe nunca é trocado, então os sons originais do jogo ficam)
- o catálogo `kontra\knives.json` (launcher) e `cstrike\tdm\knives.ini` (plugin)

Pode rodar de novo sempre que baixar facas novas. O resultado é o mesmo.

## Como a escolha é guardada

O launcher grava a faca em `cstrike\tdm\loadout.ini`:

```
knife=m9_bayonet_fade_sport_hedge_maze
```

`knife=default`, sem a linha ou com um id que não existe: fica a faca original do CS. O plugin `kontra_skins` carrega só a faca escolhida, no início do mapa: trocar a faca vale a partir da próxima partida.

## Repositório

Modelos, sons e imagens das facas são de terceiros e nunca entram no repositório (o `.gitignore` já ignora `*.mdl`, `*.wav` e `*.png`). Cada usuário instala as suas.

## Skins de armas

Coloque os pacotes de skins (.zip, .rar ou .7z) na pasta Downloads e rode `tools\import-skins.ps1` (precisa do 7-Zip). No Loadout, escolha a arma e depois a skin na linha **SKIN**; a escolha vai para `loadout.ini` como `skin_<arma>=<id>`. Os modelos ficam só na pasta do jogo, nunca no repositório.
