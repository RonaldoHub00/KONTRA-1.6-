// ============================================================================
//  KONTRA - TDM para CS:GO (SourceMod 1.11)
//  Mesmo contrato do plugin do 1.6 (plugins/tdm_core.sma), lido em csgo/kontra/:
//    match_config.ini : team_t, team_ct, logo_t, logo_ct, time_limit, overtime_time,
//                       map, bot_difficulty (0..4), roster_t, roster_ct, awp (nicks que nascem de AWP)
//    loadout.ini      : primary=, secondary= (ids do launcher, nomes do 1.6)
//    match_result.ini : winner, score_t, score_ct, overtime, overtime_periods,
//                       mvp_name, mvp_kills, player=<nick>;<T|CT>;<kills>;<deaths>
//  Modo: casual com respawn (vira mata-mata por times), 4:00, empate -> prorrogacoes
//  de 30 s, 1 ponto por kill e 2X a partir da 5a kill seguida. Humanos sempre no T
//  (multiplayer: ate 5 humanos; o T fica com 5 - humanos bots).
//  Assumir bot com E e nativo do CS:GO.
// ============================================================================
#include <sourcemod>
#include <sdktools>
#include <cstrike>

#pragma semicolon 1
#pragma newdecls required

public Plugin myinfo = { name = "KONTRA TDM", author = "KONTRA", description = "TDM 5v5 do KONTRA", version = "1.0.0", url = "" };

#define ACT_KILL 4

char g_teamName[2][64];          // [0] = T, [1] = CT
char g_logo[2][32];
char g_roster[2][256];
char g_awp[300];                 // ",ZywOo,m0NESY," : bots com esses nicks nascem de AWP
float g_matchTime = 240.0, g_otTime = 30.0, g_endTime;
int g_botLevel = -1;
int g_score[2], g_otPeriod;
bool g_started, g_over;
int g_streak[MAXPLAYERS + 1], g_kills[MAXPLAYERS + 1], g_deaths[MAXPLAYERS + 1];
bool g_mult[MAXPLAYERS + 1];
char g_resultMsg[160];
bool g_named[MAXPLAYERS + 1];    // bot ja recebeu o nick do elenco
bool g_botsAdded;                // TimerAddBots ja rodou: dai em diante o T e ajustado aos humanos
Handle g_hud;

// ids do launcher (nomes do 1.6) -> armas do CS:GO
char g_prim[][][] = {
    {"ak47", "weapon_ak47"}, {"m4a1", "weapon_m4a1_silencer"}, {"awp", "weapon_awp"}, {"famas", "weapon_famas"},
    {"galil", "weapon_galilar"}, {"aug", "weapon_aug"}, {"sg552", "weapon_sg556"}, {"m3", "weapon_nova"},
    {"xm1014", "weapon_xm1014"}, {"mp5navy", "weapon_mp5sd"}, {"p90", "weapon_p90"}, {"ump45", "weapon_ump45"},
    {"mac10", "weapon_mac10"}, {"tmp", "weapon_mp9"}, {"scout", "weapon_ssg08"}
};
char g_sec[][][] = {
    {"usp", "weapon_usp_silencer"}, {"glock18", "weapon_glock"}, {"p228", "weapon_p250"},
    {"deagle", "weapon_deagle"}, {"elite", "weapon_elite"}, {"fiveseven", "weapon_fiveseven"}
};

public void OnPluginStart()
{
    HookEvent("player_death", EvDeath);
    HookEvent("player_spawn", EvSpawn);
    AddCommandListener(CmdBlocked, "buymenu");
    AddCommandListener(CmdJoinTeam, "jointeam");
    g_hud = CreateHudSynchronizer();
    HookUserMessage(GetUserMessageId("SayText2"), MsgSayText2, true);
    CreateTimer(1.0, TimerTick, _, TIMER_REPEAT);
}

public void OnMapStart()
{
    g_started = false; g_over = false; g_otPeriod = 0; g_botsAdded = false;
    g_score[0] = g_score[1] = 0;
    g_resultMsg[0] = '\0';
    for (int i = 1; i <= MaxClients; i++) ResetStats(i);
    LoadConfig();
}

public void OnConfigsExecuted()
{
    // casual + respawn = mata-mata por times, sem compra, sem objetivo
    ServerCommand("mp_teammates_are_enemies 0; mp_respawn_on_death_t 1; mp_respawn_on_death_ct 1; mp_respawn_immunitytime 2");
    ServerCommand("mp_ignore_round_win_conditions 1; mp_roundtime 60; mp_roundtime_defuse 60; mp_roundtime_hostage 60; mp_freezetime 0; mp_warmuptime 0; mp_warmup_end");
    ServerCommand("mp_buytime 0; mp_buy_anywhere 0; mp_startmoney 0; mp_maxmoney 0; mp_free_armor 1; mp_give_player_c4 0; mp_friendlyfire 0; mp_autoteambalance 0; mp_limitteams 0");
    ServerCommand("sv_disable_show_team_select_menu 1; mp_force_pick_time 0; mp_death_drop_gun 0; mp_death_drop_grenade 0; mp_timelimit 0; mp_maxrounds 99; mp_match_can_clinch 0; mp_halftime 0; mp_match_end_changelevel 0; mp_humanteam t; mp_randomspawn 1; mp_autokick 0");
    ServerCommand("mp_teamname_2 \"%s\"; mp_teamname_1 \"%s\"", g_teamName[0], g_teamName[1]);
    if (g_logo[0][0]) ServerCommand("mp_teamlogo_2 %s", g_logo[0]);
    if (g_logo[1][0]) ServerCommand("mp_teamlogo_1 %s", g_logo[1]);
    // nivel dos bots: YaPB 0..4 -> CS:GO 0..3
    if (g_botLevel >= 0) ServerCommand("bot_difficulty %d", g_botLevel > 3 ? 3 : g_botLevel);
    ServerCommand("bot_quota_mode normal; bot_join_after_player 0; bot_chatter off; bot_kick");
    CreateTimer(1.0, TimerAddBots);
}

// 4 bots no T (o humano e o 5o) e 5 no CT; BalanceT ajusta o T se entrarem mais humanos. bot_add_t "nome" so aceita nomes do
// botprofile.db, entao os bots entram com nome padrao e o plugin troca pelo elenco.
public Action TimerAddBots(Handle t)
{
    for (int i = 0; i < 4; i++) ServerCommand("bot_add_t");
    for (int i = 0; i < 5; i++) ServerCommand("bot_add_ct");
    g_botsAdded = true;
    return Plugin_Stop;
}

// T = humanos + bots = 5: tira ou poe 1 bot por segundo (o host conta como humano mesmo carregando)
void BalanceT()
{
    if (!g_botsAdded || g_over) return;
    int humans = 0, bots = 0, last = 0;
    for (int c = 1; c <= MaxClients; c++) {
        if (!IsClientInGame(c) || IsClientSourceTV(c)) continue;
        if (!IsFakeClient(c)) humans++;
        else if (GetClientTeam(c) == CS_TEAM_T) { bots++; if (!last || !g_named[c]) last = c; }
    }
    if (humans < 1) humans = 1;
    int want = humans >= 5 ? 0 : 5 - humans;
    if (bots > want && last) {
        // baixa a cota antes de chutar, senao o CS:GO repoe o bot
        ConVar q = FindConVar("bot_quota");
        if (q != null && q.IntValue > 0) q.IntValue = q.IntValue - 1;
        KickClientEx(last);
    } else if (bots < want) ServerCommand("bot_add_t");
}

// da a cada bot sem nick o primeiro nick livre do elenco do time dele
void NameBots()
{
    char names[5][32], cur[32];
    for (int side = 0; side < 2; side++) {
        int team = side == 0 ? CS_TEAM_T : CS_TEAM_CT;
        int n = g_roster[side][0] ? ExplodeString(g_roster[side], ",", names, sizeof(names), sizeof(names[])) : 0;
        for (int c = 1; c <= MaxClients; c++) {
            if (!IsClientInGame(c) || !IsFakeClient(c) || g_named[c] || GetClientTeam(c) != team) continue;
            for (int k = 0; k < n; k++) {
                bool used = false;
                for (int o = 1; o <= MaxClients && !used; o++) {
                    if (o == c || !IsClientInGame(o)) continue;
                    GetClientName(o, cur, sizeof(cur));
                    used = StrEqual(cur, names[k]);
                }
                if (!used) {
                    SetClientName(c, names[k]); g_named[c] = true;
                    // nasceu antes de ganhar o nick: refaz o loadout para o AWPer pegar a AWP
                    if (IsAwper(c) && IsPlayerAlive(c)) CreateTimer(0.1, TimerLoadout, GetClientUserId(c));
                    break;
                }
            }
        }
    }
}

void LoadConfig()
{
    strcopy(g_teamName[0], sizeof(g_teamName[]), "Time Vermelho");
    strcopy(g_teamName[1], sizeof(g_teamName[]), "Time Azul");
    g_logo[0][0] = g_logo[1][0] = '\0';
    g_roster[0][0] = g_roster[1][0] = '\0';
    g_awp[0] = '\0';
    g_matchTime = 240.0; g_otTime = 30.0; g_botLevel = -1;

    File f = OpenFile("kontra/match_config.ini", "rt");
    if (f == null) { LogMessage("match_config.ini nao encontrado; usando padroes"); return; }
    char line[512], kv[2][256];
    while (f.ReadLine(line, sizeof(line))) {
        TrimString(line);
        if (ExplodeString(line, "=", kv, 2, sizeof(kv[]), true) < 2) continue;
        TrimString(kv[0]); TrimString(kv[1]);
        if (StrEqual(kv[0], "team_t")) strcopy(g_teamName[0], sizeof(g_teamName[]), kv[1]);
        else if (StrEqual(kv[0], "team_ct")) strcopy(g_teamName[1], sizeof(g_teamName[]), kv[1]);
        else if (StrEqual(kv[0], "logo_t")) strcopy(g_logo[0], sizeof(g_logo[]), kv[1]);
        else if (StrEqual(kv[0], "logo_ct")) strcopy(g_logo[1], sizeof(g_logo[]), kv[1]);
        else if (StrEqual(kv[0], "roster_t")) strcopy(g_roster[0], sizeof(g_roster[]), kv[1]);
        else if (StrEqual(kv[0], "roster_ct")) strcopy(g_roster[1], sizeof(g_roster[]), kv[1]);
        else if (StrEqual(kv[0], "awp")) Format(g_awp, sizeof(g_awp), ",%s,", kv[1]);
        else if (StrEqual(kv[0], "time_limit") && StringToFloat(kv[1]) >= 5.0) g_matchTime = StringToFloat(kv[1]);
        else if (StrEqual(kv[0], "overtime_time") && StringToFloat(kv[1]) >= 5.0) g_otTime = StringToFloat(kv[1]);
        else if (StrEqual(kv[0], "bot_difficulty")) g_botLevel = StringToInt(kv[1]);
    }
    delete f;
    // id do time -> codigo do logo SVG (tools/logo2svg.py grava kontra/logos.ini)
    for (int side = 0; side < 2; side++) LookupLogo(g_logo[side], sizeof(g_logo[]));
    LogMessage("config: T=%s (%s) x CT=%s (%s) tempo=%.0f bots=%d", g_teamName[0], g_logo[0], g_teamName[1], g_logo[1], g_matchTime, g_botLevel);
}

void LookupLogo(char[] logo, int len)
{
    char id[32];
    strcopy(id, sizeof(id), logo);
    logo[0] = '\0';                     // sem SVG desse time: placar sem logo
    if (!id[0]) return;
    File f = OpenFile("kontra/logos.ini", "rt");
    if (f == null) return;
    char line[96], kv[2][48];
    while (f.ReadLine(line, sizeof(line))) {
        TrimString(line);
        if (ExplodeString(line, "=", kv, 2, sizeof(kv[])) == 2 && StrEqual(kv[0], id)) { strcopy(logo, len, kv[1]); break; }
    }
    delete f;
}

void ResetStats(int i) { g_streak[i] = 0; g_kills[i] = 0; g_deaths[i] = 0; g_mult[i] = false; g_named[i] = false; }

public void OnClientDisconnect(int client) { ResetStats(client); }

// humano sempre no T; sem menu de time
public void OnClientPutInServer(int client)
{
    if (!IsFakeClient(client)) CreateTimer(0.5, TimerJoinT, GetClientUserId(client));
}

public Action TimerJoinT(Handle t, int userid)
{
    int c = GetClientOfUserId(userid);
    if (c && IsClientInGame(c) && GetClientTeam(c) != CS_TEAM_T) {
        ChangeClientTeam(c, CS_TEAM_T);
        CS_RespawnPlayer(c);
    }
    return Plugin_Stop;
}

public Action CmdJoinTeam(int client, const char[] cmd, int argc)
{
    return (client && !IsFakeClient(client)) ? Plugin_Handled : Plugin_Continue;
}

public Action CmdBlocked(int client, const char[] cmd, int argc) { return Plugin_Handled; }

// esconde "X mudou o nome para Y" quando o plugin da o nick do elenco aos bots
public Action MsgSayText2(UserMsg id, Protobuf msg, const int[] players, int count, bool reliable, bool init)
{
    char name[64];
    msg.ReadString("msg_name", name, sizeof(name));
    return StrEqual(name, "#Cstrike_Name_Change") ? Plugin_Handled : Plugin_Continue;
}

// ---------------------------------------------------------------- loadout
public void EvSpawn(Event e, const char[] name, bool dontBroadcast)
{
    int c = GetClientOfUserId(e.GetInt("userid"));
    if (c) CreateTimer(0.1, TimerLoadout, GetClientUserId(c));
}

// o relogio comeca quando o humano nasce no T
void StartMatch()
{
    g_started = true;
    g_endTime = GetGameTime() + g_matchTime;
    PrintCenterTextAll("VALENDO! %d:%02d no relógio. Mata mais que o outro time!", RoundToFloor(g_matchTime) / 60, RoundToFloor(g_matchTime) % 60);
    LogMessage("MATCH_START tempo=%.0f", g_matchTime);
}

public Action TimerLoadout(Handle t, int userid)
{
    int c = GetClientOfUserId(userid);
    if (!c || !IsClientInGame(c) || !IsPlayerAlive(c)) return Plugin_Stop;
    int p = GetRandomInt(0, sizeof(g_prim) - 1), s = GetRandomInt(0, sizeof(g_sec) - 1);
    if (!IsFakeClient(c)) ReadLoadout(p, s);
    else if (IsAwper(c)) {
        p = 2;   // weapon_awp em g_prim
        char nick[32];
        GetClientName(c, nick, sizeof(nick));
        LogMessage("AWP -> %s", nick);
    }
    StripWeapons(c);
    GivePlayerItem(c, "weapon_knife");
    GivePlayerItem(c, g_sec[s][1]);
    // GivePlayerItem ja equipa; EquipPlayerWeapon em cima da arma que o plugin de skins
    // recria deixava a arma na tela sem bracos e sem atirar
    GivePlayerItem(c, g_prim[p][1]);
    if (!IsFakeClient(c)) ClientCommand(c, "slot1");
    return Plugin_Stop;
}

bool IsAwper(int c)
{
    if (!g_awp[0] || !IsFakeClient(c)) return false;
    char key[40];
    GetClientName(c, key, sizeof(key));
    Format(key, sizeof(key), ",%s,", key);
    return StrContains(g_awp, key, false) != -1;
}

void StripWeapons(int c)
{
    for (int slot = 0; slot < 5; slot++) {
        int w;
        while ((w = GetPlayerWeaponSlot(c, slot)) != -1) {
            RemovePlayerItem(c, w);
            AcceptEntityInput(w, "Kill");
        }
    }
}

// kontra/loadout.ini: primary=ak47, secondary=usp (desconhecido -> AK + USP)
void ReadLoadout(int &p, int &s)
{
    p = 0; s = 0;
    File f = OpenFile("kontra/loadout.ini", "rt");
    if (f == null) return;
    char line[128], kv[2][64];
    while (f.ReadLine(line, sizeof(line))) {
        TrimString(line);
        if (ExplodeString(line, "=", kv, 2, sizeof(kv[])) < 2) continue;
        TrimString(kv[0]); TrimString(kv[1]);
        if (StrEqual(kv[0], "primary")) { for (int i = 0; i < sizeof(g_prim); i++) if (StrEqual(kv[1], g_prim[i][0], false)) p = i; }
        else if (StrEqual(kv[0], "secondary")) { for (int i = 0; i < sizeof(g_sec); i++) if (StrEqual(kv[1], g_sec[i][0], false)) s = i; }
    }
    delete f;
}

// ---------------------------------------------------------------- skins
// O launcher grava no loadout.ini: csskin_<arma>=<pintura>, csknife=<faca>, csgloves=<grupo>:<pintura>.
// Aqui isso vai para o banco dos plugins kgns/weapons e kgns/gloves ("storage-local"),
// e eles sao recarregados para ler a escolha. Assim voce ja nasce com as skins.
char g_knifeCls[][][] = {
    {"33", "knife_karambit"}, {"34", "knife_m9_bayonet"}, {"35", "bayonet"}, {"36", "knife_survival_bowie"},
    {"37", "knife_butterfly"}, {"38", "knife_flip"}, {"39", "knife_push"}, {"40", "knife_tactical"},
    {"41", "knife_falchion"}, {"42", "knife_gut"}, {"43", "knife_ursus"}, {"44", "knife_gypsy_jackknife"},
    {"45", "knife_stiletto"}, {"46", "knife_widowmaker"}, {"48", "knife_css"}, {"49", "knife_cord"},
    {"50", "knife_canis"}, {"51", "knife_outdoor"}, {"52", "knife_skeleton"}
};

public void OnClientPostAdminCheck(int client)
{
    if (IsFakeClient(client)) return;
    char sid[32];
    if (!GetClientAuthId(client, AuthId_Steam2, sid, sizeof(sid), false)) return;   // -insecure: a Steam nao valida o ID

    char wset[2048], gset[256], line[128], kv[2][64], col[48];
    wset[0] = gset[0] = '\0';
    File f = OpenFile("kontra/loadout.ini", "rt");
    if (f == null) return;
    while (f.ReadLine(line, sizeof(line))) {
        TrimString(line);
        if (ExplodeString(line, "=", kv, 2, sizeof(kv[])) < 2) continue;
        TrimString(kv[0]); TrimString(kv[1]);
        if (StrEqual(kv[0], "csknife") && StringToInt(kv[1]) >= 0) {
            Format(wset, sizeof(wset), "%s%sknife=%d", wset, wset[0] ? "," : "", StringToInt(kv[1]));
        } else if (StrContains(kv[0], "csskin_") == 0 && StringToInt(kv[1]) > 0 && SkinColumn(kv[0][7], col, sizeof(col))) {
            Format(wset, sizeof(wset), "%s%s%s=%d,%s_float=0.01", wset, wset[0] ? "," : "", col, StringToInt(kv[1]), col);
        } else if (StrEqual(kv[0], "csgloves")) {
            char gp[2][16];
            if (ExplodeString(kv[1], ":", gp, 2, sizeof(gp[])) == 2) {
                int g = StringToInt(gp[0]), pk = StringToInt(gp[1]);
                FormatEx(gset, sizeof(gset), "t_group=%d,t_glove=%d,t_float=0.01,ct_group=%d,ct_glove=%d,ct_float=0.01", g, pk, g, pk);
            }
        }
    }
    delete f;
    if (!wset[0] && !gset[0]) return;

    DataPack pack = new DataPack();
    pack.WriteString(sid); pack.WriteString(wset); pack.WriteString(gset);
    Database.Connect(OnSkinsDb, "storage-local", pack);
}

// arma do launcher (ou indice da faca) -> coluna do banco do kgns/weapons
bool SkinColumn(const char[] id, char[] col, int len)
{
    for (int i = 0; i < sizeof(g_prim); i++) if (StrEqual(id, g_prim[i][0])) { strcopy(col, len, g_prim[i][1][7]); return true; }
    for (int i = 0; i < sizeof(g_sec); i++) if (StrEqual(id, g_sec[i][0])) { strcopy(col, len, g_sec[i][1][7]); return true; }
    for (int i = 0; i < sizeof(g_knifeCls); i++) if (StrEqual(id, g_knifeCls[i][0])) { strcopy(col, len, g_knifeCls[i][1]); return true; }
    return false;
}

public void OnSkinsDb(Database db, const char[] error, DataPack pack)
{
    char sid[32], wset[2048], gset[256], q[2300];
    pack.Reset(); pack.ReadString(sid, sizeof(sid)); pack.ReadString(wset, sizeof(wset)); pack.ReadString(gset, sizeof(gset));
    delete pack;
    if (db == null) { LogError("skins: banco storage-local indisponivel: %s", error); return; }
    Transaction t = new Transaction();
    if (wset[0]) {
        FormatEx(q, sizeof(q), "INSERT OR IGNORE INTO weapons (steamid) VALUES ('%s')", sid); t.AddQuery(q);
        FormatEx(q, sizeof(q), "UPDATE weapons SET %s WHERE steamid = '%s'", wset, sid); t.AddQuery(q);
    }
    if (gset[0]) {
        FormatEx(q, sizeof(q), "INSERT OR IGNORE INTO gloves (steamid) VALUES ('%s')", sid); t.AddQuery(q);
        FormatEx(q, sizeof(q), "UPDATE gloves SET %s WHERE steamid = '%s'", gset, sid); t.AddQuery(q);
    }
    db.Execute(t, OnSkinsSaved, OnSkinsFailed, db);
}

public void OnSkinsSaved(Database db, any data, int num, DBResultSet[] results, any[] queryData)
{
    delete db;
    LogMessage("skins do loadout aplicadas");
    ServerCommand("sm plugins reload weapons; sm plugins reload gloves");   // relê a escolha
}

public void OnSkinsFailed(Database db, any data, int num, const char[] error, int failIndex, any[] queryData)
{
    delete db;
    LogError("skins: falha ao gravar (%d): %s", failIndex, error);
}

// ---------------------------------------------------------------- pontuacao
public void EvDeath(Event e, const char[] name, bool dontBroadcast)
{
    if (g_over) return;
    int victim = GetClientOfUserId(e.GetInt("userid"));
    int killer = GetClientOfUserId(e.GetInt("attacker"));
    if (!victim) return;

    g_streak[victim] = 0; g_mult[victim] = false; g_deaths[victim]++;
    if (!killer || killer == victim || GetClientTeam(killer) == GetClientTeam(victim)) return;

    g_kills[killer]++;
    int pts = g_mult[killer] ? 2 : 1;   // 2X so da 5a kill seguida em diante
    if (++g_streak[killer] >= ACT_KILL) g_mult[killer] = true;
    int idx = GetClientTeam(killer) == CS_TEAM_T ? 0 : 1;
    g_score[idx] += pts;
    CS_SetTeamScore(CS_TEAM_T, g_score[0]); SetTeamScore(CS_TEAM_T, g_score[0]);
    CS_SetTeamScore(CS_TEAM_CT, g_score[1]); SetTeamScore(CS_TEAM_CT, g_score[1]);
}

public Action TimerTick(Handle t)
{
    BalanceT();
    NameBots();
    // humano sempre no T e vivo (o menu de time fica desligado)
    for (int i = 1; i <= MaxClients; i++) {
        if (!IsClientInGame(i) || IsFakeClient(i) || g_over) continue;
        if (GetClientTeam(i) != CS_TEAM_T) ChangeClientTeam(i, CS_TEAM_T);
        if (!IsPlayerAlive(i) && !g_started) CS_RespawnPlayer(i);
        if (!g_started && IsPlayerAlive(i)) StartMatch();
    }
    if (!g_started) return Plugin_Continue;
    float left = g_endTime - GetGameTime();
    if (left < 0.0) left = 0.0;
    int total = RoundToCeil(left);

    char line[192];
    if (g_over) FormatEx(line, sizeof(line), "FIM DE PARTIDA  -  %s", g_resultMsg);
    else if (g_otPeriod > 0) FormatEx(line, sizeof(line), "%s %d x %d %s\nPRORROGAÇÃO %d  %02d:%02d", g_teamName[0], g_score[0], g_score[1], g_teamName[1], g_otPeriod, total / 60, total % 60);
    else FormatEx(line, sizeof(line), "%s %d x %d %s\nTEMPO  %02d:%02d", g_teamName[0], g_score[0], g_score[1], g_teamName[1], total / 60, total % 60);

    for (int i = 1; i <= MaxClients; i++) {
        if (!IsClientInGame(i) || IsFakeClient(i)) continue;
        SetHudTextParams(-1.0, 0.04, 1.1, 255, 230, 0, 255, 0, 0.0, 0.0, 0.0);
        if (g_mult[i]) ShowSyncHudText(i, g_hud, "%s   [ 2X ATIVO ]", line);
        else ShowSyncHudText(i, g_hud, "%s", line);
    }

    if (!g_over && left <= 0.0) {
        if (g_score[0] == g_score[1]) {
            g_otPeriod++;
            g_endTime = GetGameTime() + g_otTime;
            PrintCenterTextAll("EMPATE! PRORROGAÇÃO DE %d SEGUNDOS!", RoundToFloor(g_otTime));
        } else EndMatch(g_score[0] > g_score[1] ? 0 : 1);
    }
    return Plugin_Continue;
}

void EndMatch(int winner)
{
    g_over = true;
    FormatEx(g_resultMsg, sizeof(g_resultMsg), "VITÓRIA DO %s!  %d x %d", g_teamName[winner], g_score[winner], g_score[1 - winner]);
    PrintCenterTextAll("%s", g_resultMsg);
    WriteResult(winner);
    CreateTimer(8.0, TimerQuit);   // mostra o resultado e fecha para o launcher retomar
}

public Action TimerQuit(Handle t) { ServerCommand("quit"); return Plugin_Stop; }

void WriteResult(int winner)
{
    File f = OpenFile("kontra/match_result.ini", "wt");
    if (f == null) { LogError("nao consegui gravar kontra/match_result.ini"); return; }
    int mvp = 0;
    for (int i = 1; i <= MaxClients; i++)
        if (IsClientInGame(i) && (mvp == 0 || g_kills[i] > g_kills[mvp])) mvp = i;
    f.WriteLine("winner=%s", winner == 0 ? "T" : "CT");
    f.WriteLine("score_t=%d", g_score[0]);
    f.WriteLine("score_ct=%d", g_score[1]);
    f.WriteLine("overtime=%d", g_otPeriod > 0 ? 1 : 0);
    f.WriteLine("overtime_periods=%d", g_otPeriod);
    char nick[64];
    if (mvp) { GetClientName(mvp, nick, sizeof(nick)); f.WriteLine("mvp_name=%s", nick); f.WriteLine("mvp_kills=%d", g_kills[mvp]); }
    for (int i = 1; i <= MaxClients; i++) {
        if (!IsClientInGame(i)) continue;
        int team = GetClientTeam(i);
        if (team != CS_TEAM_T && team != CS_TEAM_CT) continue;
        GetClientName(i, nick, sizeof(nick));
        ReplaceString(nick, sizeof(nick), ";", "");
        f.WriteLine("player=%s;%s;%d;%d", nick, team == CS_TEAM_T ? "T" : "CT", g_kills[i], g_deaths[i]);
    }
    delete f;
}
