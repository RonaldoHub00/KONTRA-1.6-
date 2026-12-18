# Estágio 1 — auditoria e correções

| Item | Resultado |
|---|---|
| a) 5v5 | Corrigido. Com `+maxplayers 11` o log mostra `total=10 (T=5 CT=5)` (humano + 4 bots x 5 bots). O YaPB reserva 1 vaga livre, então o jogo precisa abrir com 11 slots. O código de balanceamento do `tdm_core` não foi exercitado (o YaPB já fechou 5v5 sozinho). |
| b) Logos | Corrigido e visto em jogo. Eram 2 bugs: `equal()` sem tamanho em `msgStatusIcon` e a 1ª linha do `hud.txt` (215) menor que o total de entradas, o que fazia o cliente ignorar os logos 640. O `deploy.ps1` agora corrige a contagem. |
| c) Armas | Corrigido. Bots recebem faca + secundária + primária sorteadas com munição cheia; o log da partida mostra mp5navy, m4a1, ump45, scout, galil. |
| d) Grafos YaPB | Gerados pelo analisador automático: aim_eliteklan, gg_onestrike, gg_os_sand. Não testado se os bots se movem bem nesses 3 mapas. `de_dust2_newyear.graph` tem só 8 KB (o de_dust2 tem 64 KB) e continua suspeito. |
| e) CRC do AMXX | Mensagens de CRC mismatch continuam, mas `Ham_Spawn`, `DeathMsg` e `fun`/`cstrike` funcionam. Nada a trocar. |
| f) Mapas | Os 5 mapas já estavam completos. As pastas citadas (`E:\CS MAPAS PARA COLOCAR`) não existem; os zips estavam em Downloads. |
| Extra | `client_disconnected` zera sequência/2X/kills do slot. |
| Pendente | Tecla E (`+use`) não foi testada. |
