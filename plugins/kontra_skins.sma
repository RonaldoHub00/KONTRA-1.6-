// ============================================================================
//  KONTRA 1.6 - Skins (faca + luvas e armas, modelo de primeira pessoa)
//  tdm/knives.ini  : id=models/kontra/knives/k_xxxx.mdl     (tools\import-knives.ps1)
//  tdm/skins.ini   : id=arma,models/kontra/skins/s_xxxx.mdl (tools\import-skins.ps1)
//  tdm/loadout.ini : knife=<id> e skin_<arma>=<id> (escritos pelo launcher).
//  So os modelos escolhidos sao carregados (carregar todos derrubava o cliente),
//  entao trocar no launcher vale a partir da proxima partida. So o humano usa.
// ============================================================================

#include <amxmodx>
#include <fakemeta>
#include <hamsandwich>

#define PLUGIN  "KONTRA - Skins"
#define VERSION "1.1.0"
#define AUTHOR  "KONTRA"

#define MAX_SLOTS 8     // faca + algumas armas do loadout

new g_cls[MAX_SLOTS][32];   // "weapon_ak47"
new g_mdl[MAX_SLOTS][96];   // modelo carregado
new g_count;
new bool:g_human[33];

public plugin_precache()
{
    new f = fopen("tdm/loadout.ini", "rt");
    if (!f) return;

    new line[160], key[32], val[96], mdl[96], wpn[24];
    while (!feof(f) && g_count < MAX_SLOTS) {
        fgets(f, line, charsmax(line));
        trim(line);
        strtok(line, key, charsmax(key), val, charsmax(val), '=');
        trim(key); trim(val);
        if (!val[0]) continue;

        if (equali(key, "knife")) {
            if (findModel("tdm/knives.ini", val, false, wpn, charsmax(wpn), mdl, charsmax(mdl)))
                addSlot("knife", mdl);
        } else if (equali(key, "skin_", 5)) {
            // a skin precisa ser da mesma arma da chave (skin_ak47 -> arma ak47)
            if (findModel("tdm/skins.ini", val, true, wpn, charsmax(wpn), mdl, charsmax(mdl)) && equali(wpn, key[5]))
                addSlot(wpn, mdl);
        }
    }
    fclose(f);
}

addSlot(const wpn[], const mdl[])
{
    // modelo ausente no precache derruba o servidor
    if (!file_exists(mdl)) return;
    formatex(g_cls[g_count], charsmax(g_cls[]), "weapon_%s", wpn);
    copy(g_mdl[g_count], charsmax(g_mdl[]), mdl);
    precache_model(g_mdl[g_count]);
    g_count++;
}

// procura id em knives.ini (id=modelo) ou skins.ini (id=arma,modelo)
bool:findModel(const file[], const id[], bool:hasWeapon, wpn[], wlen, mdl[], mlen)
{
    new f = fopen(file, "rt");
    if (!f) return false;

    new line[200], key[96], val[128], bool:found;
    while (!feof(f)) {
        fgets(f, line, charsmax(line));
        trim(line);
        strtok(line, key, charsmax(key), val, charsmax(val), '=');
        trim(key); trim(val);
        if (!equali(key, id)) continue;
        if (hasWeapon) strtok(val, wpn, wlen, mdl, mlen, ',');
        else { wpn[0] = EOS; copy(mdl, mlen, val); }
        trim(mdl);
        found = mdl[0] != EOS;
        break;
    }
    fclose(f);
    return found;
}

public plugin_init()
{
    register_plugin(PLUGIN, VERSION, AUTHOR);
    RegisterHam(Ham_Spawn, "player", "hamSpawnPost", 1);
    for (new i = 0; i < g_count; i++)
        RegisterHam(Ham_Item_Deploy, g_cls[i], "hamDeployPost", 1);
}

public hamSpawnPost(id)
{
    if (!is_user_alive(id)) return HAM_IGNORED;
    g_human[id] = !is_user_bot(id);

    // a arma pode ja estar na mao (deploy antes deste hook)
    new ent = get_ent_data_entity(id, "CBasePlayer", "m_pActiveItem");
    if (ent > 0) applySkin(id, ent);
    return HAM_IGNORED;
}

public hamDeployPost(ent)
{
    new id = get_ent_data_entity(ent, "CBasePlayerItem", "m_pPlayer");
    if (1 <= id <= MaxClients) applySkin(id, ent);
    return HAM_IGNORED;
}

applySkin(id, ent)
{
    if (!g_human[id]) return;
    new cls[32];
    pev(ent, pev_classname, cls, charsmax(cls));
    for (new i = 0; i < g_count; i++)
        if (equal(cls, g_cls[i])) { set_pev(id, pev_viewmodel2, g_mdl[i]); return; }
}
