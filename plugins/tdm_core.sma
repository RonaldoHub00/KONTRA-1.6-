// ============================================================================
//  FPS ASSASSINO - TDM Core  (v1.2)
//  Modo: Team Deathmatch 5v5, 4:00 por mapa, respawn 2s, protecao 2s.
//
//  Pontuacao: 1 ponto por kill. Sequencia de 4 kills ativa o 2X:
//  do 5o kill em diante cada kill vale 2 pontos. Morrer zera a sequencia.
//
//  Empate no fim dos 4:00 -> PRORROGACAO (overtime) de 30 segundos:
//   - quem estiver na frente quando os 0:30 acabarem vence;
//   - se continuar empatado, roda mais uma prorrogacao de 0:30 (repetidamente).
//
//  Sem C4, sem refem, sem VIP, sem zona de compra, sem compra, sem dinheiro.
//
//  v1.1/v1.2:
//   - HUD mostra o NOME DOS TIMES (lidos de tdm/match_config.ini) no lugar
//     de "Terroristas/CT", e o icone (logo) de cada time via StatusIcon.
//   - Estando morto, pressionar E (+use) assume um bot do seu time que voce
//     esta assistindo (ou o mais proximo): voce renasce no corpo dele.
//   - Jogador humano entra automaticamente no time T (lado esquerdo do HUD).
// ============================================================================

#include <amxmodx>
#include <fakemeta>
#include <hamsandwich>
#include <cstrike>
#include <engine>
#include <fun>

#define PLUGIN  "FPS Assassino - TDM Core"
#define VERSION "1.2.0"
#define AUTHOR  "FPS Assassino"

#define MATCH_TIME_DEFAULT   240.0   // 4:00 (config: time_limit)
#define OVERTIME_TIME_DEFAULT 30.0   // 0:30 (config: overtime_time)
#define RESPAWN_DELAY        2.0     // respawn em 2s
#define ACT_KILL             4       // a 4a kill consecutiva ativa o 2X
#define HUD_CHANNEL          4
#define CFG_FILE             "tdm/match_config.ini"

new g_score[2];                    // [0] = Time do lado T, [1] = Time do lado CT
new g_streak[33];                  // kills consecutivas por jogador
new bool:g_mult[33];               // multiplicador 2X ativo?
new g_kills[33];
new g_deaths[33];
new bool:g_ignoreDeath[33];        // morte tecnica (bot substituido no takeover)

new g_msgStatusIcon;
new bool:g_started;
new g_otPeriod;                    // 0 = tempo normal; 1,2,3... = prorrogacao atual
new bool:g_over;
new Float:g_endTime;
new Float:g_matchTime = MATCH_TIME_DEFAULT;
new Float:g_overtimeTime = OVERTIME_TIME_DEFAULT;

// Times exibidos no HUD (lidos do match_config.ini; escritos pelo launcher)
new g_teamName[2][32];             // [0] = T (esquerda), [1] = CT (direita)
new g_teamLogo[2][32];             // id do logo (ex.: "furia")
new g_logoIcon[2][48];             // nome do icone no hud.txt (ex.: "tdm_logo_furia")
new g_msgVguiMenu;
new g_resultMsg[160];
new g_botLevel = -1;               // yb_difficulty 0..4; -1 = deixa o yapb.cfg decidir

// Elencos (roster_t/roster_ct do match_config.ini): nomes dos bots de cada lado
#define ROSTER_MAX 5
new g_roster[2][ROSTER_MAX][32];
new g_rosterCount[2];
new g_awp[220];                    // ",ZywOo,m0NESY," : bots com esses nicks nascem de AWP
new g_nick[33][32];                // nome do elenco dado ao bot ("" = nome do YaPB)
new g_nickSide[33];                // lado (0 T, 1 CT) do nome em g_nick
new g_origName[33][32];            // nome original do YaPB (volta se faltar nome no elenco)

// Armas disponiveis (indice -> classname, id CSW, municao reserva maxima)
new const PRIM_NAME[][] = { "weapon_ak47", "weapon_m4a1", "weapon_awp", "weapon_famas", "weapon_galil",
    "weapon_aug", "weapon_sg552", "weapon_m3", "weapon_xm1014", "weapon_mp5navy", "weapon_p90",
    "weapon_ump45", "weapon_mac10", "weapon_tmp", "weapon_scout" };
new const PRIM_CSW[]  = { CSW_AK47, CSW_M4A1, CSW_AWP, CSW_FAMAS, CSW_GALIL, CSW_AUG, CSW_SG552, CSW_M3,
    CSW_XM1014, CSW_MP5NAVY, CSW_P90, CSW_UMP45, CSW_MAC10, CSW_TMP, CSW_SCOUT };
new const PRIM_BP[]   = { 90, 90, 30, 90, 90, 90, 90, 32, 32, 120, 100, 100, 100, 120, 90 };

new const SEC_NAME[][] = { "weapon_usp", "weapon_glock18", "weapon_p228", "weapon_deagle", "weapon_elite", "weapon_fiveseven" };
new const SEC_CSW[]  = { CSW_USP, CSW_GLOCK18, CSW_P228, CSW_DEAGLE, CSW_ELITE, CSW_FIVESEVEN };
new const SEC_BP[]   = { 100, 120, 52, 35, 120, 100 };

// ---------------------------------------------------------------------------
public plugin_init()
{
    register_plugin(PLUGIN, VERSION, AUTHOR);

    register_event("DeathMsg", "evDeath", "a");
    register_logevent("evRoundStart", 2, "1=Round_Start");
    RegisterHam(Ham_Spawn, "player", "hamSpawnPost", 1);

    // tecla E (+use): morto -> assume um bot do time
    register_clcmd("+use", "cmdUse");

    // sem menu de compra
    register_clcmd("buy", "cmdBlocked");
    register_clcmd("autobuy", "cmdBlocked");
    register_clcmd("rebuy", "cmdBlocked");
    register_clcmd("say /buy", "cmdBlocked");

    g_msgStatusIcon = get_user_msgid("StatusIcon");
    if (g_msgStatusIcon)
        register_message(g_msgStatusIcon, "msgStatusIcon");

    // bloqueia o menu VGUI de selecao de equipe (o jogador ja entra no time T)
    g_msgVguiMenu = get_user_msgid("VGUIMenu");
    if (g_msgVguiMenu)
        register_message(g_msgVguiMenu, "msgVguiMenu");

    loadConfig();

    // Entrada automatica no time (ReGameDLL): o humano cai direto no time T
    // sem menu de equipe e sem comando no console. Vale desde o inicio do mapa,
    // antes do jogador conectar.
    set_cvar_num("mp_auto_join_team", 1);
    set_cvar_string("humans_join_team", "T");

    set_task(1.0, "taskSetup", 0, "", 0, "b", 1);
    set_task(1.0, "taskTick", 0, "", 0, "b");
    set_task(1.0, "taskBalance", 0, "", 0, "b");
    set_task(9.0, "taskStatus", 0);
}

// ---------------------------------------------------------------------------
//  Le match_config.ini (escrito pelo launcher antes de abrir o jogo)
//  Formato: chave=valor   (uma por linha)
//    team_t=Nome do time do lado Terrorista (esquerda)
//    team_ct=Nome do time do lado Contraterrorista (direita)
//    logo_t=id do logo do time T (opcional; ex.: furia)
//    logo_ct=id do logo do time CT (opcional; ex.: astralis)
//    time_limit=segundos (opcional; padrao 240)
//    overtime_time=segundos (opcional; padrao 30)
//    bot_difficulty=0..4 (opcional; yb_difficulty; ausente = yapb.cfg)
//    roster_t / roster_ct=nicks separados por virgula (opcional; nomes dos bots)
//    awp=nicks separados por virgula (opcional; esses bots nascem de AWP)
// ---------------------------------------------------------------------------
loadConfig()
{
    // padroes caso o arquivo nao exista (rodando o jogo direto, sem launcher)
    copy(g_teamName[0], charsmax(g_teamName[]), "Time Vermelho");
    copy(g_teamName[1], charsmax(g_teamName[]), "Time Azul");
    g_teamLogo[0][0] = EOS;
    g_teamLogo[1][0] = EOS;
    g_matchTime = MATCH_TIME_DEFAULT;
    g_overtimeTime = OVERTIME_TIME_DEFAULT;
    g_botLevel = -1;
    g_rosterCount[0] = 0;
    g_rosterCount[1] = 0;
    g_awp[0] = EOS;

    new f = fopen(CFG_FILE, "rt");
    if (!f) {
        log_amx("match_config.ini nao encontrado; usando nomes padrao");
    } else {
        new line[256], key[32], val[200], pos;
        while (!feof(f)) {
            fgets(f, line, charsmax(line));
            trim(line);
            if (line[0] == 0 || line[0] == ';' || line[0] == '#')
                continue;

            pos = strfind(line, "=");
            if (pos < 1)
                continue;

            // chave = tudo antes do '=' (copia a linha inteira e corta no '=')
            copy(key, charsmax(key), line);
            key[pos] = EOS;
            trim(key);
            copy(val, charsmax(val), line[pos + 1]);
            trim(val);

            if (equali(key, "team_t"))
                copy(g_teamName[0], charsmax(g_teamName[]), val);
            else if (equali(key, "team_ct"))
                copy(g_teamName[1], charsmax(g_teamName[]), val);
            else if (equali(key, "logo_t"))
                copy(g_teamLogo[0], charsmax(g_teamLogo[]), val);
            else if (equali(key, "logo_ct"))
                copy(g_teamLogo[1], charsmax(g_teamLogo[]), val);
            else if (equali(key, "time_limit")) {
                new Float:t = str_to_float(val);
                if (t >= 5.0)
                    g_matchTime = t;
            } else if (equali(key, "overtime_time")) {
                new Float:t = str_to_float(val);
                if (t >= 5.0)
                    g_overtimeTime = t;
            } else if (equali(key, "bot_difficulty")) {
                g_botLevel = str_to_num(val);   // 0 muito facil .. 4 muito dificil (niveis do YaPB)
            } else if (equali(key, "roster_t"))
                parseRoster(0, val);
            else if (equali(key, "roster_ct"))
                parseRoster(1, val);
            else if (equali(key, "awp"))
                formatex(g_awp, charsmax(g_awp), ",%s,", val);
        }
        fclose(f);
    }

    // nome do icone no hud.txt: "tdm_logo_<id>"
    for (new side = 0; side < 2; side++) {
        g_logoIcon[side][0] = EOS;
        if (g_teamLogo[side][0] != EOS)
            formatex(g_logoIcon[side], charsmax(g_logoIcon[]), "tdm_logo_%s", g_teamLogo[side]);
    }

    log_amx("config: T=%s (logo %s) x CT=%s (logo %s) tempo=%.0fs overtime=%.0fs elencos=%d/%d",
        g_teamName[0], g_teamLogo[0], g_teamName[1], g_teamLogo[1], g_matchTime, g_overtimeTime,
        g_rosterCount[0], g_rosterCount[1]);
}

// "A,B,C" -> g_roster[side]
parseRoster(side, const val[])
{
    new rest[200], tmp[200], nick[32];
    copy(rest, charsmax(rest), val);
    g_rosterCount[side] = 0;
    while (rest[0] != EOS && g_rosterCount[side] < ROSTER_MAX) {
        strtok(rest, nick, charsmax(nick), tmp, charsmax(tmp), ',', 1);
        copy(rest, charsmax(rest), tmp);
        if (nick[0] != EOS)
            copy(g_roster[side][g_rosterCount[side]++], charsmax(g_roster[][]), nick);
    }
}

// ---------------------------------------------------------------------------
//  Nomes dos bots = nicks do elenco do lado deles (chamado a cada 1s pelo
//  taskBalance, entao cobre spawn, troca de time e bots movidos).
// ---------------------------------------------------------------------------
assignBotNames()
{
    for (new id = 1; id <= get_maxplayers(); id++) {
        if (!is_user_connected(id) || !is_user_bot(id)) continue;
        new CsTeams:t = cs_get_user_team(id);
        if (t != CS_TEAM_T && t != CS_TEAM_CT) continue;
        new side = (t == CS_TEAM_T) ? 0 : 1;
        if (g_nick[id][0] != EOS && g_nickSide[id] == side) continue;

        if (g_origName[id][0] == EOS)
            get_user_name(id, g_origName[id], charsmax(g_origName[]));
        g_nick[id][0] = EOS;   // libera o nome antigo antes de procurar

        for (new i = 0; i < g_rosterCount[side]; i++) {
            if (nickInUse(side, g_roster[side][i])) continue;
            copy(g_nick[id], charsmax(g_nick[]), g_roster[side][i]);
            g_nickSide[id] = side;
            break;
        }
        if (g_nick[id][0] != EOS) {
            setBotName(id, g_nick[id]);
            log_amx("BOT %s -> %s (%s)", g_origName[id], g_nick[id], side == 0 ? "T" : "CT");
            // nasceu antes de ganhar o nick: AWPer troca para a AWP ja
            if (isAwper(id) && is_user_alive(id)) {
                giveWeapons(id, 2, random(sizeof SEC_NAME));
                log_amx("AWP -> %s", g_nick[id]);
            }
        } else if (g_rosterCount[side] > 0) {
            setBotName(id, g_origName[id]);   // elenco cheio: volta ao nome do YaPB
        }
    }
}

// bot com nick do elenco listado em awp=
bool:isAwper(id)
{
    if (g_awp[0] == EOS || g_nick[id][0] == EOS) return false;
    new key[40];
    formatex(key, charsmax(key), ",%s,", g_nick[id]);
    return containi(g_awp, key) != -1;
}

// userinfo = placar/killfeed; netname = radio e logs do jogo (sem ClientUserInfoChanged, sem aviso no chat)
setBotName(id, const name[])
{
    set_user_info(id, "name", name);
    set_pev(id, pev_netname, name);
}

bool:nickInUse(side, const nick[])
{
    for (new id = 1; id <= get_maxplayers(); id++)
        if (g_nick[id][0] != EOS && g_nickSide[id] == side && equal(g_nick[id], nick))
            return true;
    return false;
}

// nome mostrado do jogador (o do elenco, se o bot recebeu um)
getNick(id, out[], len)
{
    if (g_nick[id][0] != EOS)
        copy(out, len, g_nick[id]);
    else
        get_user_name(id, out, len);
}

// ---------------------------------------------------------------------------
//  Configuracao do modo (cvars do ReGameDLL / engine)
// ---------------------------------------------------------------------------
public taskSetup()
{
    // objetivo nenhum: sem C4, sem tempo de rodada, sem freeze
    set_cvar_num("mp_round_infinite", 1);
    set_cvar_num("mp_give_player_c4", 0);
    set_cvar_num("mp_freezetime", 0);
    set_cvar_num("mp_roundtime", 4);
    set_cvar_num("mp_round_restart_delay", 0);
    set_cvar_num("mp_chattime", 0);

    // 5v5 sem balanceamento automatico do jogo (os bots se organizam no YaPB)
    set_cvar_num("mp_autoteambalance", 0);
    set_cvar_num("mp_limitteams", 0);
    set_cvar_num("mp_autokick", 0);

    // sem economia
    set_cvar_num("mp_startmoney", 0);
    set_cvar_num("mp_maxmoney", 0);     // kill nao paga: dinheiro fica sempre em 0
    set_cvar_num("mp_buytime", 0);
    set_cvar_num("mp_buy_anywhere", 0);

    // entrada automatica no time: o jogador cai direto na partida, sem menu
    // de equipe e sem comando no console (ReGameDLL: humanos entram no time T)
    set_cvar_num("mp_auto_join_team", 1);
    set_cvar_string("humans_join_team", "T");

    // sem fogo amigo
    set_cvar_num("mp_friendlyfire", 0);

    // respawn + protecao de 2s (com efeito visual)
    set_cvar_num("mp_respawn_immunitytime", 2);
    set_cvar_num("mp_respawn_immunity_effects", 1);

    // camera livre / sem fade
    set_cvar_num("mp_forcecamera", 0);
    set_cvar_num("mp_forcechasecam", 0);
    set_cvar_num("mp_fadetoblack", 0);

    // mapa nao reinicia sozinho
    set_cvar_num("mp_timelimit", 0);
    set_cvar_num("mp_maxrounds", 0);
    set_cvar_num("mp_winlimit", 0);
    set_cvar_num("mp_hostagepenalty", 0);
    set_cvar_num("mp_hostage_hurtable", 0);

    applyBotLevel();
    removeObjectives();
}

// nivel dos bots sorteado pelo launcher (carreira); yb_difficulty vale tambem para bots ja criados
applyBotLevel()
{
    if (g_botLevel < 0 || g_botLevel > 4 || get_cvar_num("yb_difficulty") == g_botLevel) return;
    set_cvar_num("yb_difficulty", g_botLevel);
    log_amx("BOTS: nivel %d", g_botLevel);
}

// Tudo que lembra objetivo: C4, refens, VIP, zonas de compra/resgate
new const OBJECTIVES[][] = {
    "hostage_entity", "monster_scientist", "info_vip_start", "weapon_c4",
    "func_buyzone", "func_bomb_target", "func_hostage_rescue", "func_vip_safetyzone",
    "info_bomb_target", "info_hostage_rescue"
};

// Os objetivos do mapa nem chegam a nascer. Remover refens depois que o mapa
// carregou derrubava o jogo em mapas de refem (ex.: cs_747): o YaPB e o ReGameDLL
// ja guardavam ponteiros para eles.
public plugin_precache()
{
    register_forward(FM_Spawn, "fwSpawn");
}

public fwSpawn(ent)
{
    if (!pev_valid(ent)) return FMRES_IGNORED;
    new cls[32];
    pev(ent, pev_classname, cls, charsmax(cls));
    if (equal(cls, "weapon_c4")) return FMRES_IGNORED;   // C4 do jogador: removida depois
    for (new i = 0; i < sizeof OBJECTIVES; i++) {
        if (equal(cls, OBJECTIVES[i])) {
            engfunc(EngFunc_RemoveEntity, ent);
            return FMRES_SUPERCEDE;
        }
    }
    return FMRES_IGNORED;
}

removeObjectives()
{
    new ent;
    for (new i = 0; i < sizeof OBJECTIVES; i++) {
        ent = -1;
        while ((ent = engfunc(EngFunc_FindEntityByString, ent, "classname", OBJECTIVES[i])) > 0)
            engfunc(EngFunc_RemoveEntity, ent);
    }
}

// ---------------------------------------------------------------------------
//  Entrada automatica do jogador humano no time T (lado esquerdo do HUD)
// ---------------------------------------------------------------------------
public client_putinserver(id)
{
    if (is_user_bot(id))
        return;

    // Garante os cvars de entrada automatica (o ReGameDLL coloca o humano no
    // time T, pula o menu de equipe e ja nasce no mapa).
    set_cvar_num("mp_auto_join_team", 1);
    set_cvar_string("humans_join_team", "T");

    new name[32];
    get_user_name(id, name, charsmax(name));
    log_amx("JOIN: %s conectou - auto-join T pelo ReGameDLL", name);
}

// ---------------------------------------------------------------------------
//  Bloqueia o menu VGUI "Selecionar equipe" (so deve aparecer se o auto-join
//  do ReGameDLL falhar; nesse caso o menu fica travado e o log registra).
// ---------------------------------------------------------------------------
public msgVguiMenu(msgid, dest, id)
{
    new arg1 = get_msg_arg_int(1);
    log_amx("AVISO: VGUI menu de equipe enviado ao cliente (arg1=%d id=%d) - auto-join nao pulou o menu", arg1, id);
    return PLUGIN_HANDLED;
}

// Slot liberado (bot kickado / jogador saiu): quem entrar nele nao herda a sequencia
public client_disconnected(id)
{
    g_streak[id] = 0;
    g_mult[id] = false;
    g_kills[id] = 0;
    g_deaths[id] = 0;
    g_ignoreDeath[id] = false;
    g_nick[id][0] = EOS;
    g_origName[id][0] = EOS;
    remove_task(id);
}

// ---------------------------------------------------------------------------
public cmdBlocked(id)
{
    return PLUGIN_HANDLED;
}

// ---------------------------------------------------------------------------
public evRoundStart()
{
    removeObjectives();

    if (!g_started) {
        g_started = true;
        g_endTime = get_gametime() + g_matchTime;
        applyBotLevel();   // de novo: o yapb.cfg pode ter rodado depois do taskSetup

        // humanos que por algum motivo ainda nao nasceram: coloca no mapa
        for (new id = 1; id <= get_maxplayers(); id++) {
            if (!is_user_connected(id) || is_user_bot(id) || is_user_alive(id))
                continue;
            new CsTeams:t = cs_get_user_team(id);
            if (t == CS_TEAM_T || t == CS_TEAM_CT)
                cs_user_spawn(id);
        }

        new mins = floatround(g_matchTime) / 60;
        new secs = floatround(g_matchTime) % 60;
        if (secs == 0)
            client_print(0, print_center, "VALENDO! %d:00 no relogio. Mata mais que o outro time!", mins);
        else
            client_print(0, print_center, "VALENDO! %d:%02d no relogio. Mata mais que o outro time!", mins, secs);
        log_amx("MATCH_START time=%.0f", g_matchTime);
    }
}

// ---------------------------------------------------------------------------
public evDeath()
{
    new victim = read_data(2);
    if (victim < 1 || victim > 32) return;

    new killer = read_data(1);

    // morte tecnica causada pelo takeover (bot deu lugar ao jogador):
    // nao conta ponto, nao mexe em placar/streak/prorrogacao, so agenda o respawn
    if (g_ignoreDeath[victim]) {
        g_ignoreDeath[victim] = false;
        if (!g_over)
            set_task(RESPAWN_DELAY, "taskRespawn", victim);
        return;
    }

    // morrer zera a sequencia e o 2X
    g_streak[victim] = 0;
    g_mult[victim] = false;
    g_deaths[victim]++;

    // avisa o jogador humano que pode assumir um bot
    if (!is_user_bot(victim) && !g_over)
        client_print(victim, print_center, "Voce morreu. Pressione E para assumir um bot do seu time.");

    new bool:validKill = (killer >= 1 && killer <= 32 && killer != victim);
    if (validKill && cs_get_user_team(killer) == cs_get_user_team(victim))
        validKill = false; // kill do proprio time nao pontua

    if (validKill) {
        g_kills[killer]++;

        // o 2X so passa a valer DEPOIS da 4a kill consecutiva (5a em diante)
        new bool:wasActive = g_mult[killer];
        new pts = wasActive ? 2 : 1;

        g_streak[killer]++;
        if (g_streak[killer] >= ACT_KILL)
            g_mult[killer] = true;

        new idx = (cs_get_user_team(killer) == CS_TEAM_T) ? 0 : 1;
        g_score[idx] += pts;

        new kname[32], vname[32];
        getNick(killer, kname, charsmax(kname));
        getNick(victim, vname, charsmax(vname));
        log_amx("KILL killer=%s victim=%s streak=%d pts=%d mult=%d scoreT=%d scoreCT=%d",
            kname, vname, g_streak[killer], pts, g_mult[killer], g_score[0], g_score[1]);
    }

    if (!g_over)
        set_task(RESPAWN_DELAY, "taskRespawn", victim);
}

// ---------------------------------------------------------------------------
public taskRespawn(id)
{
    if (g_over) return;
    if (!is_user_connected(id) || is_user_alive(id)) return;
    cs_user_spawn(id);
}

public hamSpawnPost(id)
{
    if (is_user_alive(id)) {
        // garantia: nunca fica com C4, e sem dinheiro
        cs_set_user_money(id, 0, 0);

        new ent = -1;
        while ((ent = engfunc(EngFunc_FindEntityByString, ent, "classname", "weapon_c4")) > 0) {
            if (pev(ent, pev_owner) == id)
                engfunc(EngFunc_RemoveEntity, ent);
        }

        // bots: armas sorteadas; humano: o loadout escolhido no launcher
        if (is_user_bot(id))
            giveWeapons(id, isAwper(id) ? 2 : random(sizeof PRIM_NAME), random(sizeof SEC_NAME));   // 2 = weapon_awp
        else {
            new prim, sec;
            readLoadout(prim, sec);
            giveWeapons(id, prim, sec);
        }

        // icones dos times no HUD (logo de cada equipe)
        if (!is_user_bot(id))
            showTeamIcons(id);
    }
    return HAM_IGNORED;
}

// ---------------------------------------------------------------------------
//  Tira tudo e entrega faca + secundaria + primaria com municao reserva cheia.
//  prim/sec = indices nas tabelas acima (-1 = nao dar aquela arma).
// ---------------------------------------------------------------------------
giveWeapons(id, prim, sec)
{
    strip_user_weapons(id);
    give_item(id, "weapon_knife");

    if (sec >= 0) {
        give_item(id, SEC_NAME[sec]);
        cs_set_user_bpammo(id, SEC_CSW[sec], SEC_BP[sec]);
    }
    if (prim >= 0) {
        give_item(id, PRIM_NAME[prim]);
        cs_set_user_bpammo(id, PRIM_CSW[prim], PRIM_BP[prim]);
        engclient_cmd(id, PRIM_NAME[prim]); // empunha a primaria
    }
}

// tdm/loadout.ini (escrito pelo launcher): primary=ak47 / secondary=usp.
// Lido a cada spawn; arma desconhecida ou arquivo ausente -> AK-47 + USP.
readLoadout(&prim, &sec)
{
    prim = 0; sec = 0;
    new f = fopen("tdm/loadout.ini", "rt");
    if (!f) return;

    new line[64], key[16], val[32], cls[40];
    while (!feof(f)) {
        fgets(f, line, charsmax(line));
        trim(line);
        strtok(line, key, charsmax(key), val, charsmax(val), '=');
        trim(key); trim(val);
        formatex(cls, charsmax(cls), "weapon_%s", val);
        if (equali(key, "primary")) {
            for (new i = 0; i < sizeof PRIM_NAME; i++)
                if (equali(cls, PRIM_NAME[i])) prim = i;
        } else if (equali(key, "secondary")) {
            for (new i = 0; i < sizeof SEC_NAME; i++)
                if (equali(cls, SEC_NAME[i])) sec = i;
        }
    }
    fclose(f);
}

// ---------------------------------------------------------------------------
//  Icones dos times no HUD (StatusIcon -> sprites tdm_logo_<id> do hud.txt)
// ---------------------------------------------------------------------------
showTeamIcons(id)
{
    // icones dos times (tdm_logo_<id> em sprites/hud.txt): aparecem no HUD
    // no lado esquerdo; T em vermelho, CT em azul (tinta do StatusIcon)
    for (new side = 0; side < 2; side++) {
        if (g_logoIcon[side][0] == EOS)
            continue;
        sendIcon(id, g_logoIcon[side], side);
    }
}

sendIcon(id, const icon[], side)
{
    // cor da tinta: T = vermelho, CT = azul (bem acesas para leitura maxima)
    new r = (side == 0) ? 255 : 90;
    new g = (side == 0) ? 70 : 150;
    new b = (side == 0) ? 70 : 255;

    message_begin(MSG_ONE, g_msgStatusIcon, _, id);
    write_byte(1);                    // 1 = mostrar
    write_string(icon);
    write_byte(r);
    write_byte(g);
    write_byte(b);
    message_end();
}

// ---------------------------------------------------------------------------
//  Esconde os icones de status do proprio CS (ex.: "buyzone" verde no meio da
//  tela). No TDM nao existe zona de compra. Icones dos times passam.
// ---------------------------------------------------------------------------
public msgStatusIcon(msgid, dest, id)
{
    new arg1 = get_msg_arg_int(1);
    if (arg1 == 1) {
        new icon[48];
        get_msg_arg_string(2, icon, charsmax(icon));
        if (!equal(icon, "tdm_logo_", 9)) { // compara so o prefixo
            return PLUGIN_HANDLED;
        }
    }
    return PLUGIN_CONTINUE;
}

// ---------------------------------------------------------------------------
//  ASSUMIR BOT (tecla E / +use)
//  Estando morto: assume o bot do seu time que voce esta assistindo; se nao
//  houver um valido, pega o bot do seu time mais proximo de onde voce morreu.
//  O bot da lugar a voce (morte tecnica, sem ponto) e renasce em 2s.
// ---------------------------------------------------------------------------
public cmdUse(id)
{
    if (!is_user_connected(id) || is_user_alive(id) || g_over)
        return PLUGIN_CONTINUE;

    doTakeover(id);
    return PLUGIN_HANDLED;
}

doTakeover(id)
{
    new CsTeams:team = cs_get_user_team(id);
    if (team != CS_TEAM_T && team != CS_TEAM_CT)
        return;

    // 1) bot que o jogador esta assistindo (pev_iuser2 = alvo do observador)
    new target = pev(id, pev_iuser2);
    if (!validBotTarget(target, id, team))
        target = findNearestTeammateBot(id, team);

    if (!target) {
        client_print(id, print_center, "Nenhum bot vivo do seu time para assumir.");
        return;
    }

    new Float:origin[3], Float:angles[3], Float:health, Float:zero[3];
    pev(target, pev_origin, origin);
    pev(target, pev_angles, angles);
    pev(target, pev_health, health);
    if (health < 1.0) health = 100.0;

    // mata o bot sem dar ponto a ninguem (ele renasce em 2s pelo taskRespawn)
    g_ignoreDeath[target] = true;
    user_kill(target, 1);

    // renasce o jogador no lugar do bot
    cs_user_spawn(id);
    set_pev(id, pev_origin, origin);
    set_pev(id, pev_angles, angles);
    set_pev(id, pev_velocity, zero);
    set_pev(id, pev_health, health);

    new bname[32], pname[32];
    getNick(target, bname, charsmax(bname));
    get_user_name(id, pname, charsmax(pname));
    client_print(id, print_center, "Voce assumiu o bot %s!", bname);
    log_amx("TAKEOVER player=%s team=%d bot=%s bot_health=%.0f", pname, _:team, bname, health);
}

// o bot alvo e valido?
bool:validBotTarget(target, id, CsTeams:team)
{
    if (target < 1 || target > 32 || target == id)
        return false;
    if (!is_user_connected(target) || !is_user_alive(target))
        return false;
    if (!is_user_bot(target))
        return false;
    if (cs_get_user_team(target) != team)
        return false;
    return true;
}

// bot vivo do mesmo time mais proximo da posicao (corpo) do jogador
findNearestTeammateBot(id, CsTeams:team)
{
    new Float:me[3], Float:bot[3];
    pev(id, pev_origin, me);

    new best = 0;
    new Float:bestDist = 0.0;

    for (new i = 1; i <= get_maxplayers(); i++) {
        if (!validBotTarget(i, id, team))
            continue;

        pev(i, pev_origin, bot);
        new Float:dx = bot[0] - me[0];
        new Float:dy = bot[1] - me[1];
        new Float:dz = bot[2] - me[2];
        new Float:dist = dx * dx + dy * dy + dz * dz;

        if (!best || dist < bestDist) {
            best = i;
            bestDist = dist;
        }
    }
    return best;
}

// ---------------------------------------------------------------------------
public taskTick()
{
    if (!g_started) return;

    static Float:left;
    left = g_endTime - get_gametime();
    if (left < 0.0) left = 0.0;

    new total = floatround(left, floatround_ceil);
    if (total < 0) total = 0;
    new mins = total / 60;
    new secs = total % 60;

    // linha 1 (3 canais, uma cor por parte):
    //   [nome do time T em vermelho]  [placar amarelo]  [nome do time CT em azul]
    // linha 2 (canal 4): tempo / prorrogacao / fim (+ [ 2X ATIVO ] quando ativo)
    static Float:tNameX;
    tNameX = 0.462 - strlen(g_teamName[0]) * 0.00996;
    if (tNameX < 0.01) tNameX = 0.01;

    for (new id = 1; id <= get_maxplayers(); id++) {
        if (!is_user_connected(id)) continue;

        set_hudmessage(255, 0, 0, tNameX, 0.03, 0, 0.0, 2.0, 0.0, 0.0, 1);
        show_hudmessage(id, "%s", g_teamName[0]);

        set_hudmessage(255, 230, 0, -1.0, 0.03, 0, 0.0, 2.0, 0.0, 0.0, 2);
        show_hudmessage(id, "%d  x  %d", g_score[0], g_score[1]);

        set_hudmessage(0, 100, 255, 0.540, 0.03, 0, 0.0, 2.0, 0.0, 0.0, 3);
        show_hudmessage(id, "%s", g_teamName[1]);

        new lineTime[96];
        if (g_over)
            formatex(lineTime, charsmax(lineTime), "FIM DE PARTIDA  -  %s", g_resultMsg);
        else if (g_otPeriod > 0) {
            if (g_otPeriod == 1)
                formatex(lineTime, charsmax(lineTime), "PRORROGACAO  %02d:%02d", mins, secs);
            else
                formatex(lineTime, charsmax(lineTime), "PRORROGACAO %d  %02d:%02d", g_otPeriod, mins, secs);
        } else {
            formatex(lineTime, charsmax(lineTime), "TEMPO  %02d:%02d", mins, secs);
        }

        if (g_mult[id])
            formatex(lineTime, charsmax(lineTime), "%s   [ 2X ATIVO ]", lineTime);

        set_hudmessage(255, 230, 0, -1.0, 0.075, 0, 0.0, 2.0, 0.0, 0.0, 4);
        show_hudmessage(id, lineTime);
    }

    if (g_over) return;

    if (left <= 0.0) {
        if (g_score[0] == g_score[1]) {
            // empate: comeca (ou repete) a prorrogacao de 30 segundos
            g_otPeriod++;
            g_endTime = get_gametime() + g_overtimeTime;

            if (g_otPeriod == 1)
                client_print(0, print_center, "EMPATE! PRORROGACAO DE %d SEGUNDOS!", floatround(g_overtimeTime));
            else
                client_print(0, print_center, "AINDA EMPATADO! PRORROGACAO %d (%d SEGUNDOS)!", g_otPeriod, floatround(g_overtimeTime));

            log_amx("OVERTIME_START period=%d scoreT=%d scoreCT=%d time=%.0f",
                g_otPeriod, g_score[0], g_score[1], g_overtimeTime);
        } else {
            endMatch((g_score[0] > g_score[1]) ? 0 : 1);
        }
    }
}

// ---------------------------------------------------------------------------
public endMatch(winner)
{
    if (g_over) return;
    g_over = true;

    new msg[160];
    if (winner == 0)
        formatex(msg, charsmax(msg), "VITORIA DO %s!  %d x %d", g_teamName[0], g_score[0], g_score[1]);
    else
        formatex(msg, charsmax(msg), "VITORIA DO %s!  %d x %d", g_teamName[1], g_score[1], g_score[0]);

    client_print(0, print_center, msg);
    copy(g_resultMsg, charsmax(g_resultMsg), msg);  // o taskTick mostra no HUD ate o jogo fechar
    log_amx("FIM DE PARTIDA winner=%s team=%s scoreT=%d scoreCT=%d overtime_periods=%d",
        winner == 0 ? "T" : "CT", g_teamName[winner], g_score[0], g_score[1], g_otPeriod);

    writeResult(winner);

    // mostra o resultado por ~8s e fecha o jogo para o launcher retomar
    set_task(8.0, "taskQuit");
}

public taskQuit()
{
    server_cmd("quit");
}

writeResult(winner)
{
    new path[64];
    copy(path, charsmax(path), "tdm/match_result.ini");

    new f = fopen(path, "wt");
    if (!f) {
        log_amx("ERRO: nao consegui abrir %s para escrita", path);
        return;
    }

    // MVP: quem fez mais kills
    new mvp = 0;
    for (new id = 1; id <= get_maxplayers(); id++) {
        if (!is_user_connected(id)) continue;
        if (mvp == 0 || g_kills[id] > g_kills[mvp]) mvp = id;
    }

    fprintf(f, "winner=%s^n", winner == 0 ? "T" : "CT");
    fprintf(f, "score_t=%d^n", g_score[0]);
    fprintf(f, "score_ct=%d^n", g_score[1]);
    fprintf(f, "overtime=%d^n", g_otPeriod > 0 ? 1 : 0);
    fprintf(f, "overtime_periods=%d^n", g_otPeriod);
    if (mvp > 0) {
        new name[32];
        getNick(mvp, name, charsmax(name));
        fprintf(f, "mvp_name=%s^n", name);
        fprintf(f, "mvp_kills=%d^n", g_kills[mvp]);
    }

    // um jogador por linha: player=<nick>;<T|CT>;<kills>;<deaths>
    for (new id = 1; id <= get_maxplayers(); id++) {
        if (!is_user_connected(id)) continue;
        new CsTeams:t = cs_get_user_team(id);
        if (t != CS_TEAM_T && t != CS_TEAM_CT) continue;
        new name[32];
        getNick(id, name, charsmax(name));
        replace_all(name, charsmax(name), ";", "");
        fprintf(f, "player=%s;%s;%d;%d^n", name, t == CS_TEAM_T ? "T" : "CT", g_kills[id], g_deaths[id]);
    }
    fclose(f);
}

// ---------------------------------------------------------------------------
//  Forca 5v5: o YaPB (yb_quota_mode fill, yb_quota 10) completa os 10 jogadores;
//  aqui movemos bots do time maior para o menor ate a diferenca ser < 2.
//  Humanos nunca sao movidos (o humano sempre fica no T).
// ---------------------------------------------------------------------------
public taskBalance()
{
    if (g_over) return;

    new tT, tCT;
    for (new id = 1; id <= get_maxplayers(); id++) {
        if (!is_user_connected(id)) continue;
        new CsTeams:t = cs_get_user_team(id);
        if (t == CS_TEAM_T) tT++;
        else if (t == CS_TEAM_CT) tCT++;
    }
    static lastTotal;
    if (tT + tCT != lastTotal) {
        lastTotal = tT + tCT;
        log_amx("BALANCE: total=%d (T=%d CT=%d)", lastTotal, tT, tCT);
    }
    assignBotNames();
    if (tT - tCT < 2 && tCT - tT < 2) return;

    new CsTeams:from = (tT > tCT) ? CS_TEAM_T : CS_TEAM_CT;
    new CsTeams:to   = (tT > tCT) ? CS_TEAM_CT : CS_TEAM_T;

    // prefere um bot morto (nao interfere na partida); senao mata um vivo sem pontuar
    new pick = 0;
    for (new id = 1; id <= get_maxplayers(); id++) {
        if (!is_user_connected(id) || !is_user_bot(id) || cs_get_user_team(id) != from)
            continue;
        if (!pick || !is_user_alive(id)) pick = id;
        if (!is_user_alive(id)) break;
    }
    if (!pick) return;

    if (is_user_alive(pick)) {
        g_ignoreDeath[pick] = true;   // morte tecnica: sem ponto, respawn em 2s
        user_kill(pick, 1);
    }
    cs_set_user_team(pick, to);
    assignBotNames();   // nome do elenco do novo lado
    log_amx("BALANCE: bot %d movido para %s (T=%d CT=%d antes)", pick, to == CS_TEAM_T ? "T" : "CT", tT, tCT);
}

// ---------------------------------------------------------------------------
//  Diagnostico: uma linha no log com a composicao dos times (para testes)
// ---------------------------------------------------------------------------
public taskStatus()
{
    new tT, tCT, bT, bCT;
    for (new id = 1; id <= get_maxplayers(); id++) {
        if (!is_user_connected(id)) continue;
        new CsTeams:t = cs_get_user_team(id);
        if (t == CS_TEAM_T) { tT++; if (is_user_bot(id)) bT++; }
        else if (t == CS_TEAM_CT) { tCT++; if (is_user_bot(id)) bCT++; }
    }
    log_amx("STATUS jogadores: T=%d (bots=%d)  CT=%d (bots=%d)", tT, bT, tCT, bCT);
    new qm[16]; get_cvar_string("yb_quota_mode", qm, charsmax(qm));
    // o YaPB sempre reserva 1 vaga livre: com +maxplayers 10 so entram 8 bots (9 jogadores)
    if (get_maxplayers() < 11)
        log_amx("AVISO: use +maxplayers 11 para fechar 5v5 (YaPB reserva 1 vaga)");
    log_amx("STATUS yapb: quota=%d mode=%s autovacate=%d maxplayers=%d", get_cvar_num("yb_quota"), qm, get_cvar_num("yb_autovacate"), get_maxplayers());
}
