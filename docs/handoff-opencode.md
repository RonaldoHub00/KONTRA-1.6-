# Prompt para continuar o KONTRA em outro agente (OpenCode)

Cole o bloco abaixo no OpenCode, aberto na pasta `E:\Games\KONTRA-1.6`.

```text
Você vai continuar o projeto KONTRA 1.6: um mod de Counter-Strike com launcher próprio.
Leia primeiro: README.md, docs/estagio1.md, docs/facas.md, launcher/Contracts.cs e deploy.ps1.

PASTAS
- Repositório (fonte da verdade, PÚBLICO no GitHub): E:\Games\KONTRA-1.6
- Jogo CS 1.6 + launcher instalado: E:\Games\Counter-Strike 1.6 - MOD (KONTRA.exe na raiz; dados do launcher em kontra\: teams.json, settings.json, saves\)
- CS:GO legacy (app 4465480 da Steam), modo atual: E:\DEV GAMES\MY GAMES DEV\common\csgo legacy (plugin em csgo\addons\sourcemod\plugins\kontra_tdm.smx; arquivos de partida em csgo\kontra\)
- Backup e instalação original do 1.6: NUNCA mexer.

COMO FUNCIONA
- launcher/*.cs: app WPF em C# 5 (csc do .NET Framework 4, sem $"", sem ?.), compilado por tools/build-launcher.ps1.
- O launcher grava match_config.ini e loadout.ini, abre o jogo (CS:GO se settings.json tem csgo_dir; ou CS 1.6), espera fechar e lê match_result.ini.
- CS:GO: csgo/kontra_tdm.sp (SourceMod 1.11) faz o TDM 4:00, 2X, prorrogação, bots com nome do elenco, AWPer de AWP, skins via plugins kgns/weapons e kgns/gloves (o deploy recompila esses dois aceitando SteamID sem validação, por causa do -insecure).
- CS 1.6: plugins/tdm_core.sma (AMX Mod X) + plugins/kontra_skins.sma.
- deploy.ps1 compila tudo e copia para o jogo. Se o KONTRA.exe estiver aberto, ele só avisa.

REGRAS
- Todo texto para o jogador em português do Brasil.
- Um commit por mudança, mensagem em português ("fix: ...", "feat: ..."), push depois de cada commit.
- Nunca commitar: binários, mapas, modelos, sons, logos reais, sprites gerados, zips baixados, logs, saves, tokens.
- Não usar emulador de Steam, crack, nem alterar binários da Valve.
- Perguntar ao usuário antes de baixar ou instalar qualquer coisa.
- Nunca fechar o KONTRA.exe sem pedir (o usuário deixa aberto).
- Testar no jogo e ler os logs (csgo\addons\sourcemod\logs, cstrike\addons\amxmodx\logs) antes de dizer que funciona.

ONDE PAREI (atualize esta lista)
- Pronto e commitado: dinheiro/prêmios, mercado, amistosos, FACEIT/Gamers Club (18 eventos por temporada),
  perfis e ranking de jogadores, fotos, página do campeonato, AWPers reais de AWP. Ainda NÃO testado com o
  launcher novo aberto pelo usuário nem dentro do jogo.
- Limite conhecido: só a temporada atual fica salva (sem histórico de temporadas passadas).
- Pendente de teste no jogo: skins do CS:GO após a correção do SteamID; braços da arma primária; FPS
  (logos SVG mais leves e -high/mat_queue_mode 2 já aplicados).
- Estágio 4 do pedido original: README completo em português e checklist de testes em docs/.

Comece rodando `git status`, `git log --oneline -15` e
`powershell -File tools/build-launcher.ps1 -Out <pasta temporária>\k.exe` para ver se compila, e me diga o estado antes de mudar algo.
```
