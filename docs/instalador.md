# Instalador do KONTRA (para os amigos)

Feito com o **IExpress**, que já vem no Windows: nada para baixar nem pagar.
O setup é só para compartilhar com amigos: **não vai para o GitHub** (tem SourceMod/Metamod,
logos e fotos). Ele é gerado fora do repositório, em `E:\Games\KONTRA-Setup\`.

## Gerar o setup (no seu PC)

```powershell
cd E:\Games\KONTRA-1.6
.\tools\build-installer.ps1
```

Leva uns 4 minutos e gera `E:\Games\KONTRA-Setup\KONTRA-Setup.exe` (~60 MB). O script:

- compila o launcher novo (`tools\build-launcher.ps1`); se não compilar, usa o `KONTRA.exe` do MOD e avisa;
- compila o `csgo\kontra_tdm.sp` com o spcomp do seu CS:GO (se falhar, usa o `.smx` instalado e avisa);
- pega do seu CS:GO o `weapons.smx`/`gloves.smx` já corrigidos, os logos SVG e `csgo\kontra\logos.ini`;
- pega os pacotes de `E:\Games\_cs_stack_downloads` (Metamod, SourceMod, weapons, gloves, PTaH);
- zipa os logos (`logos_path`) e as fotos dos jogadores (`players_path`, reduzidas para 320 px);
- copia `teams.json` e `mapnames.json` do seu `kontra\`.

O script de instalação fica em `tools\installer\install.ps1`.

## O que o amigo faz

1. Ter a **Steam** com o **CS:GO legacy** instalado.
2. Rodar o `KONTRA-Setup.exe` (o Windows pode avisar "editor desconhecido": Mais informações > Executar assim mesmo).
3. Na janela: Enter para instalar na pasta padrão (`%LOCALAPPDATA%\KONTRA`, não precisa de admin).
   O CS:GO legacy é procurado nas bibliotecas da Steam; se não achar, ele escolhe a pasta do `csgo.exe`.
4. Abrir pelo atalho **KONTRA** (Área de Trabalho ou menu Iniciar).

Para o multiplayer todos precisam do **Radmin VPN** (grátis): https://www.radmin-vpn.com/

Rodar o setup de novo atualiza launcher, plugins e logos. Não apaga nada, não mexe nos saves,
no `teams.json`/`mapnames.json` do amigo nem nas configs do SourceMod já instaladas.

## Testar sem mexer em nada real

```powershell
powershell -ExecutionPolicy Bypass -File E:\Games\KONTRA-Setup\payload\install.ps1 -InstallDir C:\tmp\k -CsgoDir C:\tmp\fakecsgo -Quiet
```

`-Quiet` = sem perguntas e sem atalhos. A pasta falsa do CS:GO precisa de um `csgo.exe` (pode ser vazio) e de `csgo\`.
