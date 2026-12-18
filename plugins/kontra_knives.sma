// ============================================================================
//  KONTRA 1.6 - Facas (faca + luvas no modelo de primeira pessoa)
//  tdm/knives.ini  : id=models/kontra/knives/<id>.mdl (gerado por tools\import-knives.ps1)
//  tdm/loadout.ini : knife=<id> (escrito pelo launcher). Ausente/desconhecida/default
//                    = faca original. Relido a cada spawn.
//  Bots ganham uma faca sorteada (so aparece para quem assiste em primeira pessoa).
// ============================================================================

#include <amxmodx>
#include <fakemeta>
#include <hamsandwich>

#define PLUGIN  "KONTRA - Facas"
#define VERSION "1.0.0"
#define AUTHOR  "KONTRA"

#define MAX_KNIVES 100   // bem abaixo do limite de 512 modelos do engine

new g_id[MAX_KNIVES + 1][48];
new g_mdl[MAX_KNIVES + 1][96];
new g_count;
new g_choice[33];   // indice da faca de cada jogador; -1 = original

public plugin_precache()
{
    new want[48];
    readChoice(want, charsmax(want));

    new f = fopen("tdm/knives.ini", "rt");
    if (!f) return;

    new line[160], key[48], val[96], total;
    while (!feof(f)) {
        fgets(f, line, charsmax(line));
        trim(line);
        if (!line[0] || line[0] == ';') continue;
        strtok(line, key, charsmax(key), val, charsmax(val), '=');
        trim(key); trim(val);
        // modelo ausente no precache derruba o servidor
        if (!key[0] || !file_exists(val)) continue;

        total++;
        // passou do limite: so entra a faca escolhida (vaga extra)
        if (g_count >= MAX_KNIVES && (g_count > MAX_KNIVES || !equali(key, want))) continue;

        copy(g_id[g_count], charsmax(g_id[]), key);
        copy(g_mdl[g_count], charsmax(g_mdl[]), val);
        precache_model(val);
        g_count++;
    }
    fclose(f);

    if (total > g_count)
        log_amx("%d facas no catalogo, so %d carregadas (limite %d)", total, g_count, MAX_KNIVES);
}

public plugin_init()
{
    register_plugin(PLUGIN, VERSION, AUTHOR);
    arrayset(g_choice, -1, sizeof g_choice);
    RegisterHam(Ham_Spawn, "player", "hamSpawnPost", 1);
    RegisterHam(Ham_Item_Deploy, "weapon_knife", "hamKnifeDeployPost", 1);
}

public hamSpawnPost(id)
{
    if (!is_user_alive(id)) return HAM_IGNORED;

    if (is_user_bot(id))
        g_choice[id] = g_count ? random(g_count) : -1;
    else {
        new want[48];
        readChoice(want, charsmax(want));
        g_choice[id] = -1;
        for (new i = 0; i < g_count; i++)
            if (equali(want, g_id[i])) g_choice[id] = i;
    }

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
    if (g_choice[id] >= 0)
        set_pev(id, pev_viewmodel2, g_mdl[g_choice[id]]);
}

// knife=<id> de tdm/loadout.ini ("" se nao tiver)
readChoice(out[], len)
{
    out[0] = EOS;
    new f = fopen("tdm/loadout.ini", "rt");
    if (!f) return;

    new line[96], key[16], val[48];
    while (!feof(f)) {
        fgets(f, line, charsmax(line));
        trim(line);
        strtok(line, key, charsmax(key), val, charsmax(val), '=');
        trim(key); trim(val);
        if (equali(key, "knife")) copy(out, len, val);
    }
    fclose(f);
}
