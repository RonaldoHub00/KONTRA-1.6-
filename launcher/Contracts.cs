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
}

// ---- Carreira (Career.cs implementa a logica; CareerUi.cs desenha) ----------
public class MapGame
{
    public string Map;       // arquivo do mapa
    public string PickedBy;  // Id do time que escolheu, ou "decider"
    public int ScoreA, ScoreB;
    public string Winner;    // Id do time vencedor, null se nao jogado
}

public class SeriesState
{
    public string A, B;      // Ids dos times (A = meu time quando eu jogo)
    public int Bo;           // 1 ou 3
    public string Stage;     // "swiss-1".."swiss-5", "r16", "qf", "sf", "final"
    public List<MapGame> Maps = new List<MapGame>();
    public string Winner;    // Id, null enquanto nao terminou
    public int BotLevel;     // nivel dos bots sorteado para a serie: 0 = ainda nao, 1 facil, 2 medio, 3 dificil
}

public class EventState
{
    public string Name;      // "Campeonato 3" / "Otan Major 1"
    public bool IsMajor;     // Otan = 32 times, playoffs a partir das oitavas
    public List<string> Teams = new List<string>();
    public List<SeriesState> Swiss = new List<SeriesState>();      // todas as partidas do suico, na ordem das rodadas
    public Dictionary<string, int[]> Record = new Dictionary<string, int[]>(); // Id -> {vitorias, derrotas}
    public List<SeriesState> Playoffs = new List<SeriesState>();   // ordem: r16 (so major), qf, sf, final
    public string Champion;
    public bool MyEliminated;
}

public class CareerState
{
    public string MyTeam;
    public int Season = 1;
    public int EventIndex;   // 0..13 na temporada (12 regulares + 2 majors)
    public List<EventState> Events = new List<EventState>();       // eventos da temporada atual
    public List<string> History = new List<string>();              // linhas de resumo
}
