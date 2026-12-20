// KONTRA 1.6 - contratos compartilhados do launcher.
// Este arquivo define os dados e as assinaturas que os outros arquivos usam.
// Regras: C# 5 (csc do .NET Framework 4: sem $"", sem ?., sem =>-membros),
// JSON via System.Web.Script.Serialization.JavaScriptSerializer (campos publicos).
using System;
using System.Collections.Generic;
using System.Windows;

// ---- Dados do jogo (Data.cs implementa o carregamento) ---------------------
public class Team
{
    public string Id;        // "furia", "eternal_fire" (= sufixo do sprite tdm_logo_<id>)
    public string Name;      // nome mostrado ("FURIA")
    public string LogoPath;  // caminho do PNG colorido
    public int Rating;       // 1..100, editavel em teams.json
    public string Country;   // pais do time, ISO 3166 alfa-2 ("BR"); "EU"/"WORLD" para times mistos
    public List<Player> Players = new List<Player>(); // elenco (5), editavel em teams.json
}

public class Player
{
    public string Nick;      // "KSCERATO" (vira o nome do bot no jogo)
    public string Name;      // "Kaike Cerato"
    public string Country;   // ISO 3166 alfa-2 ("BR")
    public double Skill;     // 0.80..1.40: base do rating nas partidas simuladas
    public string Role;      // "AWP" para o AWPer do time (no jogo esse bot nasce de AWP); "" nos outros
}

// Estatistica de UM jogador em UM mapa (ou somada, nos perfis)
public class PlayerStat
{
    public string Nick;
    public string Team;      // Id do time
    public int Kills, Deaths;
    public int Maps;         // 1 num mapa; soma nos totais
    public double Rating;    // estilo HLTV (formula em Career.cs); media nos totais
}

public class MapInfo
{
    public string File;      // "de_dust2" (nome do .bsp)
    public string Name;      // nome curto ("Dust2"), de mapnames.json
}

// Resultado de UM mapa jogado ou simulado
public class MatchResult
{
    public string Winner;    // "T" ou "CT" (o humano e sempre o lado T)
    public int ScoreT, ScoreCT;
    public bool Overtime;
    public string MvpName;
    public int MvpKills;
    public bool Aborted;     // jogo fechado sem match_result.ini novo
    public List<PlayerStat> Players = new List<PlayerStat>(); // do jogo real (MatchRunner ja poe o Id do time em Team)
}

// ---- Carreira (Career.cs implementa a logica; CareerUi.cs desenha) ----------
public class MapGame
{
    public string Map;       // arquivo do mapa
    public string PickedBy;  // Id do time que escolheu, ou "decider"
    public int ScoreA, ScoreB;
    public string Winner;    // Id do time vencedor, null se nao jogado
    public List<PlayerStat> Stats = new List<PlayerStat>(); // dos 10 jogadores (simulado ou real)
}

public class SeriesState
{
    public string A, B;      // Ids dos times (A = meu time quando eu jogo)
    public int Bo;           // 1 ou 3
    public string Stage;     // "swiss-1".."swiss-5", "r16", "qf", "sf", "third" (3o lugar), "final"
    public List<MapGame> Maps = new List<MapGame>();
    public string Winner;    // Id, null enquanto nao terminou
    // Nivel dos bots sorteado para a serie = nivel do YaPB + 1:
    // 0 = ainda nao sorteado, 1 muito facil, 2 facil, 3 medio, 4 dificil, 5 muito dificil (YaPB 0..4)
    public int BotLevel;
}

public class EventState
{
    public string Name;      // "IEM Katowice", "PGL Major Copenhagen"
    public string Brand;     // "PGL", "IEM", "BLAST", "EWC", "THUNDERPICK", "RIVALS", "MAJOR", "FACEIT" ou "GAMERSCLUB"
    public int Tier;         // 0 = FACEIT/Gamers Club (so times fracos), 1 = fraco .. 3 = elite; Majors = 3
    public bool IsMajor;     // Major = 32 times, playoffs a partir das oitavas
    public List<string> Teams = new List<string>();
    public List<SeriesState> Swiss = new List<SeriesState>();      // todas as partidas do suico, na ordem das rodadas
    public Dictionary<string, int[]> Record = new Dictionary<string, int[]>(); // Id -> {vitorias, derrotas}
    public List<SeriesState> Playoffs = new List<SeriesState>();   // ordem: r16 (so major), qf, sf, third, final
    public string Champion;
    public bool MyEliminated;
    public Dictionary<string, int> Placement = new Dictionary<string, int>(); // Id -> colocacao final (1 = campeao)
    public string Mvp;                              // nick do MVP do evento
    public List<string> Evps = new List<string>();  // nicks dos EVPs
}

public class CareerState
{
    public string MyTeam;
    public int Season = 1;
    public int EventIndex;   // 0..13 na temporada (12 regulares + 2 majors)
    public List<EventState> Events = new List<EventState>();       // eventos da temporada atual
    public List<string> History = new List<string>();              // linhas de resumo
    public string Slot;      // nome do save: kontra\saves\<Slot>.json (cada carreira tem o seu)
    public Dictionary<string, double> RankPoints = new Dictionary<string, double>(); // ranking estilo HLTV da temporada, comeca zerado
    public long Money;       // dinheiro do meu time (premios dos campeonatos, gasto em contratacoes)
    public List<string> Ledger = new List<string>(); // extrato: "+$50.000 · 2o lugar IEM Katowice", "-$120.000 · contratou ZywOo"
    public Dictionary<string, List<string>> Rosters = new Dictionary<string, List<string>>(); // elencos alterados por transferencias: Id do time -> nicks
    public List<SeriesState> Friendlies = new List<SeriesState>(); // amistosos (Stage "friendly", nao valem pontos)
}
