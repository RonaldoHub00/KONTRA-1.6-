// ============================================================================
//  KONTRA 1.6 - Facas (faca + luvas no modelo de primeira pessoa)
//  tdm/knives.ini  : id=models/kontra/knives/<id>.mdl (gerado por tools\import-knives.ps1)
//  tdm/loadout.ini : knife=<id> (escrito pelo launcher). Ausente/desconhecida/default
//                    = faca original. Relido a cada spawn.
//  So a faca escolhida e carregada: carregar todas (34+) derrubava o cliente ao conectar.
// ============================================================================

#include <amxmodx>
#include <fakemeta>
#include <hamsandwich>

#define PLUGIN  "KONTRA - Facas"
#define VERSION "1.0.0"
#define AUTHOR  "KONTRA"

new g_id[96];       // faca escolhida no launcher ("" = original)
new g_mdl[96];      // modelo dela, ja carregado
new bool:g_use[33]; // jogador usa a faca escolhida?

public plugin_precache()
{
    new want[96];
    readChoice(want, charsmax(want));
    if (!want[0]) return;

    new f = fopen("tdm/knives.ini", "rt");
    if (!f) return;

    new line[200], key[96], val[96];
    while (!feof(f)) {
        fgets(f, line, charsmax(line));
        trim(line);
        strtok(line, key, charsmax(key), val, charsmax(val), '=');
        trim(key); trim(val);
        // modelo ausente no precache derruba o servidor
        if (equali(key, want) && file_exists(val)) {
            copy(g_id, charsmax(g_id), key);
            copy(g_mdl, charsmax(g_mdl), val);
            precache_model(g_mdl);
            break;
        }
    }
    fclose(f);
}

public plugin_init()
{
    register_plugin(PLUGIN, VERSION, AUTHOR);
    RegisterHam(Ham_Spawn, "player", "hamSpawnPost", 1);
    RegisterHam(Ham_Item_Deploy, "weapon_knife", "hamKnifeDeployPost", 1);
}

public hamSpawnPost(id)
{
    if (!is_user_alive(id)) return HAM_IGNORED;

    // so o humano; trocar a faca no launcher vale a partir da proxima partida (o modelo e carregado no inicio do mapa)
    g_use[id] = !is_user_bot(id) && g_mdl[0] != EOS;

    // a faca pode ja estar na mao (deploy antes deste hook)
    if (get_user_weapon(id) == CSW_KNIFE)
        applyKnife(id);
    return HAM_IGNORED;
}

public hamKnifeDeployPost(ent)
{
    new id = get_ent_data_entity(ent, "CBasePlayerItem", "m_pPlayer");
    if (1 <= id <= MaxClients)
        applyKnife(id);
    return HAM_IGNORED;
}

applyKnife(id)
{
    if (g_use[id])
        set_pev(id, pev_viewmodel2, g_mdl);
}

// knife=<id> de tdm/loadout.ini ("" se nao tiver)
readChoice(out[], len)
{
    out[0] = EOS;
    new f = fopen("tdm/loadout.ini", "rt");
    if (!f) return;

    new line[160], key[16], val[96];
    while (!feof(f)) {
        fgets(f, line, charsmax(line));
        trim(line);
        strtok(line, key, charsmax(key), val, charsmax(val), '=');
        trim(key); trim(val);
        if (equali(key, "knife")) copy(out, len, val);
    }
    fclose(f);
}
