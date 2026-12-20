// KONTRA 1.6 - dados do launcher: times (logos + kontra\teams.json) e mapas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public static class Data
{
    public static string ModDir, Cstrike, KontraDir;
    public static List<Team> Teams = new List<Team>();
    public static List<MapInfo> Maps = new List<MapInfo>();
    public static string LogosPath;     // pasta dos PNGs (kontra\settings.json)
    // CS:GO (versao legacy): settings.json "csgo_dir"; vazio = procura nas bibliotecas da Steam.
    // "game": "cs16" forca o CS 1.6 mesmo com o CS:GO instalado.
    public static string CsgoDir = "";
    public static bool IsCsgo { get { return CsgoDir != "" && File.Exists(Path.Combine(CsgoDir, "csgo.exe")); } }
    // onde ficam match_config/loadout/match_result que o plugin do jogo le e escreve
    public static string MatchDir { get { return IsCsgo ? Path.Combine(CsgoDir, "csgo\\kontra") : Path.Combine(Cstrike, "tdm"); } }
    public static bool LogosFound;      // false = pasta nao existe
    public static string PlayersPath;   // fotos dos jogadores (settings.json "players_path"): subpastas por time + soltas na raiz
    public static string HumanNick = "Voc\u00ea"; // nome do jogador humano no jogo (config.cfg)

    public static string SavePath { get { return Path.Combine(KontraDir, "save.json"); } } // save antigo (so para migrar)
    public static string SavesDir;      // kontra\saves: um <slot>.json por carreira

    const string DefaultLogos = "E:\\PACK DE EDIÇÃO CS\\TEAM LOGOS\\csgo_curated";
    const string DefaultPlayers = "E:\\PACK DE EDIÇÃO CS\\Players";
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static Dictionary<string, string> mapNames = new Dictionary<string, string>();
    static readonly Dictionary<string, ImageSource> logoCache = new Dictionary<string, ImageSource>();

    // Nomes e ratings iniciais dos times conhecidos (so usados ao criar a entrada no teams.json)
    static readonly Dictionary<string, string> KnownNames = new Dictionary<string, string> {
        { "3dmax", "3DMAX" }, { "9z", "9z" }, { "big", "BIG" }, { "ence", "ENCE" }, { "furia", "FURIA" },
        { "faze_clan", "FaZe Clan" }, { "g2_esports", "G2 Esports" }, { "m80", "M80" }, { "mibr", "MIBR" },
        { "mouz", "MOUZ" }, { "og", "OG" }, { "pain", "paiN" }, { "saw", "SAW" }, { "tyloo", "TYLOO" },
        { "virtus_pro", "Virtus.pro" }, { "flyquest", "FlyQuest" }, { "gamerlegion", "GamerLegion" },
    };
    static readonly Dictionary<string, int> KnownRatings = new Dictionary<string, int> {
        { "team_vitality", 95 }, { "team_spirit", 92 }, { "mouz", 90 }, { "natus_vincere", 90 }, { "faze_clan", 88 },
        { "g2_esports", 87 }, { "falcons", 86 }, { "furia", 84 }, { "astralis", 82 }, { "team_liquid", 82 },
        { "heroic", 80 }, { "eternal_fire", 80 }, { "pain", 78 }, { "virtus_pro", 78 }, { "3dmax", 77 },
        { "gamerlegion", 77 }, { "cloud9", 76 }, { "outsiders", 76 }, { "mibr", 75 }, { "complexity", 74 },
        { "big", 74 }, { "ence", 73 }, { "saw", 72 }, { "tyloo", 72 }, { "ninjas_in_pyjamas", 72 },
        { "apeks", 70 }, { "m80", 70 }, { "flyquest", 70 }, { "gambit", 70 }, { "monte", 70 },
        { "9z", 68 }, { "fnatic", 68 }, { "og", 68 }, { "evil_geniuses", 66 }, { "movistar_riders", 66 },
        { "wildcard", 66 }, { "sprout", 64 },
    };
    // Pais e elenco iniciais (so preenchem times sem Country/Players no teams.json).
    // Formato: "PAIS;nick,nome,pais,skill;..." (nome vazio = desconhecido, vira o nick).
    static readonly Dictionary<string, string> KnownRosters = new Dictionary<string, string> {
        { "team_vitality", "EU;apEX,Dan Madesclaire,FR,1.00;ZywOo,Mathieu Herbaut,FR,1.35;flameZ,Shahar Shushan,IL,1.12;mezii,William Merriman,GB,1.06;ropz,Robin Kool,EE,1.20" },
        { "team_spirit", "RU;chopper,Leonid Vishnyakov,RU,0.98;donk,Danil Kryshkovets,RU,1.35;sh1ro,Dmitriy Sokolov,RU,1.22;zweih,Ivan Gogin,RU,1.08;magixx,Boris Vorobiev,RU,1.02" },
        { "mouz", "EU;Brollan,Ludvig Brolin,SE,1.10;torzsi,Adam Torzsas,HU,1.18;Jimpphat,Jimi Salo,FI,1.15;xertioN,Dorian Berman,IL,1.12;Spinx,Lotan Giladi,IL,1.08" },
        { "natus_vincere", "EU;Aleksib,Aleksi Virolainen,FI,0.95;iM,Mihai Ivan,RO,1.12;b1t,Valerii Vakhovskyi,UA,1.10;w0nderful,Ihor Zhdanov,UA,1.20;makazze,Drin Shaqiri,XK,1.10" },
        { "faze_clan", "EU;frozen,David Cernansky,SK,1.15;broky,Helvijs Saukants,LV,1.12;jcobbb,Jakub Pietruszewski,PL,1.08;EliGE,Jonathan Jablonowski,US,1.12;rain,Havard Nygaard,NO,1.00" },
        { "g2_esports", "EU;huNter-,Nemanja Kovac,BA,1.10;malbsMd,Mario Samayoa,GT,1.15;HeavyGod,Nikita Martynenko,IL,1.12;MATYS,Matus Simko,SK,1.10;SunPayus,Alvaro Garcia,ES,1.08" },
        { "falcons", "EU;NiKo,Nikola Kovac,BA,1.25;kyousuke,Maksim Lukin,RU,1.18;karrigan,Finn Andersen,DK,0.95;TeSeS,Rene Madsen,DK,1.05;m0NESY,Ilya Osipov,RU,1.32" },
        { "furia", "BR;KSCERATO,Kaike Cerato,BR,1.20;yuurih,Yuri Boian,BR,1.12;FalleN,Gabriel Toledo,BR,1.00;YEKINDAR,Mareks Galinskis,LV,1.10;molodoy,Danil Golubenko,KZ,1.15" },
        { "astralis", "DK;device,Nicolai Reedtz,DK,1.12;Staehr,Victor Staehr,DK,1.10;jabbi,Jakob Nygaard,DK,1.05;HooXi,Rasmus Nielsen,DK,0.92;phzy,Love Smidebrant,SE,1.05" },
        { "team_liquid", "WORLD;NAF,Keith Markovic,CA,1.08;Twistzz,Russel Van Dulken,CA,1.10;ultimate,Roland Tomkowiak,PL,1.10;siuhy,Kamil Szkaradek,PL,1.00;NertZ,Guy Iluz,IL,1.08" },
        { "heroic", "EU;LNZ,Linus Holtang,SE,1.00;tN1R,Andrey Tatarinovich,BY,1.10;xfl0ud,Yasin Koc,TR,1.10;yxngstxr,,DK,1.02;Chr1zN,Christoffer Storgaard,DK,1.00" },
        { "eternal_fire", "TR;XANTARES,Ismailcan Dortkardes,TR,1.18;woxic,Ozgur Eker,TR,1.12;Wicadia,Ali Haydar Yalcin,TR,1.10;jottAAA,Mehmet Ali Agirbas,TR,1.05;MAJ3R,Engin Kupeli,TR,0.92" },
        { "pain", "BR;biguzera,Rodrigo Bittencourt,BR,0.98;nqz,Lucas Soares,BR,1.12;snow,Joao Vinicius,BR,1.08;dav1deuS,David Tapia,CL,1.05;dgt,,BR,1.02" },
        { "virtus_pro", "RU;Jame,Dzhami Ali,RU,1.05;FL1T,Evgenii Lebedev,RU,1.08;fame,Petr Bolyshev,RU,1.10;electroNic,Denis Sharipov,RU,1.08;Perfecto,Ilya Zalutskiy,RU,0.98" },
        { "3dmax", "FR;Maka,Bryan Canda,FR,0.95;Lucky,Lucas Chastang,FR,1.08;Ex3rcice,,FR,1.05;Graviti,Filip Brankovic,FR,1.08;bodyy,Alexandre Forte,FR,1.05" },
        { "gamerlegion", "EU;REZ,Fredrik Sterner,SE,1.08;ztr,Erik Gustafsson,SE,1.05;Snax,Janusz Pogorzelski,PL,0.95;sl3nd,,HU,1.08;Tauson,,DK,1.05" },
        { "cloud9", "RU;Ax1Le,Sergey Rykhtorov,RU,1.12;HObbit,Abay Khassenov,KZ,1.05;interz,Timofey Yakushin,RU,0.98;Boombl4,Kirill Mikhailov,RU,0.95;nafany,Vladislav Gorshkov,RU,0.98" },
        { "outsiders", "RU;qikert,Alexey Golubev,KZ,1.05;n0rb3r7,David Danielyan,RU,1.00;mir,Nikolay Bityukov,RU,1.02;flamie,Egor Vasilev,RU,1.00;Edward,Ioann Sukhariev,UA,0.92" },
        { "mibr", "BR;exit,Raphael Lacerda,BR,0.98;brnz4n,,BR,1.05;insani,,BR,1.05;saffee,Rafael Costa,BR,1.12;drop,Andre Abreu,BR,1.00" },
        { "complexity", "US;JT,Johnny Theodosiou,ZA,0.95;hallzerk,Hakon Fjaerli,NO,1.10;Grim,Michael Wince,US,1.08;floppy,Ricky Kemery,US,1.05;oSee,Josh Ohm,US,1.08" },
        { "big", "DE;tabseN,Johannes Wodarz,DE,1.08;syrsoN,Florian Rische,DE,1.05;krimbo,Karim Moussa,DE,1.08;JDC,,DE,1.02;tiziaN,Tizian Feldbusch,DE,0.95" },
        { "ence", "FI;allu,Aleksi Jalli,FI,1.02;sergej,Jere Salo,FI,1.05;Aerial,Jani Jussila,FI,0.95;xseveN,Sami Laasanen,FI,0.98;suNny,Miikka Kemppi,FI,1.02" },
        { "saw", "PT;MUTiRiS,,PT,0.95;arrozdoce,Ricardo Oliveira,PT,1.02;ewjerkz,Pedro Lopes,PT,1.05;story,,PT,1.00;roman,,PT,1.00" },
        { "tyloo", "CN;Attacker,Sheng Yuanzhang,CN,1.02;JamYoung,,CN,1.08;Mercury,,CN,1.02;Moseyuh,,CN,1.05;Jee,,CN,1.00" },
        { "ninjas_in_pyjamas", "EU;sjuush,Rasmus Beck,DK,1.00;Snappi,Marco Pfeiffer,DK,0.92;r1nkle,,UA,1.08;Plopski,Nicolas Gonzalez Zamora,SE,1.02;hampus,Hampus Poser,SE,0.98" },
        { "apeks", "EU;jkaem,Joakim Myrbostad,NO,0.98;Nawwk,Tim Jonasson,SE,1.02;STYKO,Martin Styk,SK,0.95;jL,Justinas Lekavicius,LT,1.08;kyxsan,Damjan Stoilkovski,MK,1.00" },
        { "m80", "US;slaxz-,,DE,1.02;reck,,US,1.00;Swisher,,US,1.00;s1n,,US,1.02;Lake,,US,1.02" },
        { "flyquest", "AU;INS,Joshua Potter,AU,1.02;Vexite,Liam Patterson,AU,1.10;regali,Iulian Harjau,RO,1.00;Liazz,Jay Tregillgas,AU,1.00;nettik,,AU,1.02" },
        { "gambit", "EU;Zeus,Danylo Teslenko,UA,0.90;Dosia,Mikhail Stolyarov,RU,0.98;mou,Rustem Telepov,KZ,1.02;AdreN,Dauren Kystaubayev,KZ,0.98;seized,Denis Kostin,RU,0.95" },
        { "monte", "UA;Woro2k,Volodymyr Veletniuk,UA,1.08;sdy,Viktor Orudzhev,UA,1.00;DemQQ,,UA,1.00;kRaSnaL,,PL,1.02;Gizmy,,UA,0.98" },
        { "9z", "AR;max,,UY,1.05;meyern,,AR,1.02;HUASOPEEK,,CL,1.00;luchov,,AR,0.98;adamS,,AR,0.98" },
        { "fnatic", "EU;KRIMZ,Freddy Johansson,SE,1.00;blameF,Benjamin Bremer,DK,1.05;fear,,UA,1.02;CYPHER,,GB,0.98;jambo,,UA,1.00" },
        { "og", "EU;nicoodoz,Nico Tamjidi,DK,1.05;F1KU,,PL,1.02;spooke,,DK,0.98;Buzz,,DK,1.00;Nexius,,DK,0.95" },
        { "evil_geniuses", "US;autimatic,Timothy Ta,US,1.02;CeRq,Tsvetelin Dimitrov,BG,1.05;Brehze,Vincent Cayonte,US,1.02;Ethan,Ethan Arnold,US,1.00;stanislaw,Peter Jarguz,CA,0.90" },
        { "movistar_riders", "ES;mopoz,Alejandro Fernandez-Quejo,ES,0.98;DeathZz,Raul Jordan,ES,1.02;alex,Alejandro Masanet,ES,0.95;dav1g,David Granado,ES,1.00;Martinez,,ES,0.98" },
        { "sprout", "EU;Spiidi,Timo Richter,DE,1.00;lauNX,,FI,1.02;raalz,,DK,0.98;zyphon,,DK,1.00;refrezh,Ismail Ali,DK,0.95" },
        { "wildcard", "US;JBa,,US,1.00;susp,,US,1.02;Sonic,,ZA,1.00;Peeping,,US,0.98;ESD,,US,0.95" },
    };

    // AWPer principal de cada time (Role = "AWP" so em times sem nenhum Role no teams.json).
    // Nick fora do elenco atual: o jogador de maior Skill vira o AWPer.
    static readonly Dictionary<string, string> KnownAwpers = new Dictionary<string, string> {
        { "team_vitality", "ZywOo" }, { "furia", "molodoy" }, { "1win", "ArtFr0st" }, { "aurora", "woxic" }, { "falcons", "m0NESY" },
        { "team_spirit", "sh1ro" }, { "natus_vincere", "w0nderful" }, { "mouz", "torzsi" }, { "g2_esports", "r1nkle" },
        { "the_mongolz", "910" }, { "parivision", "Jame" }, { "pain", "saffee" }, { "mibr", "nqz" }, { "astralis", "phzy" },
        { "faze_clan", "Neityu" }, { "team_liquid", "NAF" }, { "flyquest", "aliStair" }, { "big", "JDC" }, { "monte", "mantuu" },
        { "complexity", "hallzerk" }, { "evil_geniuses", "CeRq" }, { "gambit", "mou" }, { "ence", "allu" }, { "apeks", "Nawwk" },
        { "9z", "max" }, { "3dmax", "Lucky" }, { "betboom", "d1Ledez" }, { "b8", "npl" }, { "eternal_fire", "MisteM" },
        { "fnatic", "jambo" }, { "gamerlegion", "FL4MUS" }, { "heroic", "susp" }, { "legacy", "try" }, { "m80", "s1n" },
        { "movistar_riders", "DeathZz" }, { "nemiga", "KaiR0N-" }, { "ninjas_in_pyjamas", "adamb" }, { "og", "Chucky" },
        { "outsiders", "flamie" }, { "saw", "story" }, { "sprout", "zyphon" }, { "tyloo", "Jee" }, { "cloud9", "nafany" },
        { "virtus_pro", "b1st" }, { "wildcard", "HexT" },
    };

    static List<Player> ParseRoster(string roster, out string country)
    {
        string[] parts = roster.Split(';');
        country = parts[0];
        var players = new List<Player>();
        for (int i = 1; i < parts.Length; i++) {
            string[] f = parts[i].Split(',');
            players.Add(new Player { Nick = f[0], Name = f[1], Country = f[2], Skill = double.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture) });
        }
        return players;
    }

    public static void Load()
    {
        ModDir = AppDomain.CurrentDomain.BaseDirectory;
        Cstrike = Path.Combine(ModDir, "cstrike");
        KontraDir = Path.Combine(ModDir, "kontra");
        Directory.CreateDirectory(KontraDir);
        SavesDir = Path.Combine(KontraDir, "saves");
        Directory.CreateDirectory(SavesDir);
        LoadSettings();
        HumanNick = ReadHumanNick();
        LoadTeams();
        LoadMaps();
    }

    public static Team Find(string id)
    {
        return Teams.FirstOrDefault(t => t.Id == id);
    }

    public static string MapName(string file)
    {
        string n;
        return mapNames.TryGetValue(file, out n) && !string.IsNullOrWhiteSpace(n) ? n : AutoMapName(file);
    }

    public static ImageSource Logo(Team t)
    {
        if (t == null || t.LogoPath == null || !File.Exists(t.LogoPath)) return null;
        ImageSource img;
        if (logoCache.TryGetValue(t.LogoPath, out img)) return img;
        try {
            var b = new BitmapImage();
            b.BeginInit();
            b.UriSource = new Uri(t.LogoPath);
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.DecodePixelWidth = 220; // os PNGs originais tem ~2000px
            b.EndInit();
            b.Freeze();
            img = b;
        } catch { img = null; }
        logoCache[t.LogoPath] = img;
        return img;
    }

    // ---- settings.json ------------------------------------------------------
    static void LoadSettings()
    {
        string path = Path.Combine(KontraDir, "settings.json");
        LogosPath = DefaultLogos;
        PlayersPath = DefaultPlayers;
        if (!File.Exists(path)) {
            File.WriteAllText(path, "{\r\n  \"logos_path\": " + Json.Serialize(DefaultLogos) + "\r\n}\r\n");
        } else {
            var s = ReadJson<Dictionary<string, object>>(path);
            if (s != null && s.ContainsKey("logos_path") && s["logos_path"] != null) LogosPath = s["logos_path"].ToString();
            if (s != null && s.ContainsKey("players_path") && s["players_path"] != null) PlayersPath = s["players_path"].ToString();
            if (s != null && s.ContainsKey("csgo_dir") && s["csgo_dir"] != null) CsgoDir = s["csgo_dir"].ToString();
            if (s != null && s.ContainsKey("game") && "cs16".Equals(s["game"])) { CsgoDir = ""; LogosFound = Directory.Exists(LogosPath); return; }
        }
        LogosFound = Directory.Exists(LogosPath);
        if (CsgoDir == "") {
            // CS:GO legacy tem csgo.exe na raiz (o CS2 nao tem), em qualquer biblioteca comum da Steam
            foreach (var lib in new[] { @"E:\SteamLibrary", @"C:\Program Files (x86)\Steam", @"D:\SteamLibrary" }) {
                string d = Path.Combine(lib, "steamapps\\common\\Counter-Strike Global Offensive");
                if (File.Exists(Path.Combine(d, "csgo.exe"))) { CsgoDir = d; break; }
            }
        }
    }

    // ---- teams.json ---------------------------------------------------------
    // "eternal-fire-logo.png" -> "eternal_fire"
    public static string TeamId(string pngFile)
    {
        string n = Path.GetFileNameWithoutExtension(pngFile).ToLowerInvariant();
        if (n.EndsWith("-logo")) n = n.Substring(0, n.Length - 5);
        return n.Replace('-', '_').Replace(' ', '_');
    }

    static void LoadTeams()
    {
        string path = Path.Combine(KontraDir, "teams.json");
        bool exists = File.Exists(path);
        var list = exists ? ReadJson<List<Team>>(path) : new List<Team>();
        if (list == null) { Teams = new List<Team>(); return; } // json invalido: nao reescreve o arquivo do usuario
        list.RemoveAll(t => t == null || string.IsNullOrEmpty(t.Id));

        var logos = new Dictionary<string, string>();
        if (LogosFound)
            foreach (var f in Directory.GetFiles(LogosPath, "*.png").OrderBy(f => f))
                logos[TeamId(f)] = f;

        bool changed = !exists;
        foreach (var kv in logos) {
            if (list.Any(t => t.Id == kv.Key)) continue;
            string name;
            if (!KnownNames.TryGetValue(kv.Key, out name)) name = Words(kv.Key);
            int r;
            if (!KnownRatings.TryGetValue(kv.Key, out r)) r = 70;
            list.Add(new Team { Id = kv.Key, Name = name, Rating = r });
            changed = true;
        }
        // Elenco/pais padrao so onde o usuario nao tem nada (nunca sobrescreve edicao).
        foreach (var t in list) {
            string roster, country;
            if (!KnownRosters.TryGetValue(t.Id, out roster)) continue;
            var players = ParseRoster(roster, out country);
            if (string.IsNullOrEmpty(t.Country)) { t.Country = country; changed = true; }
            if (t.Players == null || t.Players.Count == 0) { t.Players = players; changed = true; }
        }
        foreach (var t in list) {
            if (t.Players == null || t.Players.Count == 0 || t.Players.Any(p => p != null && p.Role != null)) continue;
            string awp;
            KnownAwpers.TryGetValue(t.Id, out awp);
            Player pick = t.Players.FirstOrDefault(p => p != null && string.Equals(p.Nick, awp, StringComparison.OrdinalIgnoreCase))
                ?? t.Players.Where(p => p != null).OrderByDescending(p => p.Skill).FirstOrDefault();
            foreach (var p in t.Players) if (p != null) p.Role = p == pick ? "AWP" : "";
            changed = true;
        }
        if (changed) {
            var sb = new StringBuilder("[\r\n");
            for (int i = 0; i < list.Count; i++) {
                var t = list[i];
                string head = Json.Serialize(new Dictionary<string, object> { { "Id", t.Id }, { "Name", t.Name }, { "Rating", t.Rating }, { "Country", t.Country } });
                sb.Append("  ").Append(head.Substring(0, head.Length - 1)).Append(",\"Players\":[");
                var ps = t.Players ?? new List<Player>();
                for (int k = 0; k < ps.Count; k++)
                    sb.Append("\r\n    ").Append(Json.Serialize(ps[k])).Append(k < ps.Count - 1 ? "," : "\r\n  ");
                sb.Append("]}").Append(i < list.Count - 1 ? ",\r\n" : "\r\n");
            }
            File.WriteAllText(path, sb.Append("]\r\n").ToString());
        }
        foreach (var t in list) {
            string logo;
            t.LogoPath = logos.TryGetValue(t.Id, out logo) ? logo : null;
            if (string.IsNullOrWhiteSpace(t.Name)) t.Name = Words(t.Id);
            if (t.Rating <= 0) t.Rating = 70;
            if (t.Rating > 100) t.Rating = 100;
            if (t.Players == null) t.Players = new List<Player>();
            t.Players.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Nick));
            foreach (var p in t.Players) {
                // nick vira nome de bot no jogo: sem aspas e no maximo 31 caracteres
                p.Nick = p.Nick.Replace("\"", "").Trim();
                if (p.Nick.Length > 31) p.Nick = p.Nick.Substring(0, 31);
                if (string.IsNullOrWhiteSpace(p.Name)) p.Name = p.Nick;
                if (p.Skill <= 0) p.Skill = 1.0;
            }
        }
        Teams = list;
    }

    // ---- jogador humano ------------------------------------------------------
    // CS:GO: csgo\cfg\config.cfg ou o config.cfg mais novo da Steam (userdata\*\730\local\cfg); 1.6: cstrike\config.cfg.
    static string ReadHumanNick()
    {
        var files = new List<string>();
        if (IsCsgo) {
            files.Add(Path.Combine(CsgoDir, "csgo\\cfg\\config.cfg"));
            string steam = null;
            try { steam = Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath", null) as string; } catch { }
            foreach (var root in new[] { steam, @"C:\Program Files (x86)\Steam" }) {
                string ud = root == null ? null : Path.Combine(root.Replace('/', '\\'), "userdata");
                if (ud == null || !Directory.Exists(ud)) continue;
                files.AddRange(Directory.GetDirectories(ud).Select(d => Path.Combine(d, "730\\local\\cfg\\config.cfg"))
                    .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc));
                break;
            }
        } else files.Add(Path.Combine(Cstrike, "config.cfg"));
        foreach (var f in files) {
            try {
                if (!File.Exists(f)) continue;
                var m = Regex.Match(File.ReadAllText(f), "^\\s*name\\s+\"([^\"]+)\"", RegexOptions.Multiline);
                if (m.Success && m.Groups[1].Value.Trim() != "") return m.Groups[1].Value.Trim();
            } catch { }
        }
        return "Voc\u00ea";
    }

    // ---- fotos dos jogadores -------------------------------------------------
    static readonly Dictionary<string, ImageSource> photoCache = new Dictionary<string, ImageSource>();
    static string photoIndexRoot;
    static Dictionary<string, string[]> photoFolders; // nome normalizado da pasta -> imagens
    static string[] photoRoot;                        // imagens soltas na raiz
    static readonly Dictionary<string, string> FolderAlias = new Dictionary<string, string> {
        { "natusvincere", "navi" }, { "teamvitality", "vitality" }, { "teamspirit", "spirit" }, { "teamliquid", "liquid" },
        { "fazeclan", "faze" }, { "g2esports", "g2" },
    };

    // "huNter-" -> "hunter", "THE MONGOLZ" -> "themongolz"
    static string Norm(string s)
    {
        return new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }

    static string[] Images(string dir)
    {
        return Directory.GetFiles(dir).Where(f => Regex.IsMatch(f, "\\.(jpe?g|png|bmp|webp)$", RegexOptions.IgnoreCase)).OrderBy(f => f).ToArray();
    }

    public static ImageSource PlayerPhoto(string teamId, string nick)
    {
        if (string.IsNullOrEmpty(nick) || string.IsNullOrEmpty(PlayersPath) || !Directory.Exists(PlayersPath)) return null;
        string key = teamId + "|" + nick;
        ImageSource img;
        if (photoCache.TryGetValue(key, out img)) return img;
        if (photoIndexRoot != PlayersPath) {
            photoFolders = new Dictionary<string, string[]>();
            foreach (var d in Directory.GetDirectories(PlayersPath)) photoFolders[Norm(Path.GetFileName(d))] = Images(d);
            photoRoot = Images(PlayersPath);
            photoIndexRoot = PlayersPath;
        }
        var t = Find(teamId);
        string folder = TeamFolder(teamId, t == null ? null : t.Name, photoFolders.Keys);
        string[] own = folder == null ? new string[0] : photoFolders[folder];
        var others = photoFolders.Where(kv => kv.Key != folder).SelectMany(kv => kv.Value);
        string file = BestPhoto(nick, own, photoRoot, others);
        img = null;
        if (file != null) {
            try {
                var b = new BitmapImage();
                b.BeginInit();
                b.UriSource = new Uri(file);
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.DecodePixelWidth = 160;
                b.EndInit();
                b.Freeze();
                img = b;
            } catch { img = null; }
        }
        photoCache[key] = img;
        return img;
    }

    // Pasta do time: Id ou Name normalizados (com apelidos: natus_vincere -> navi, ...)
    static string TeamFolder(string teamId, string teamName, IEnumerable<string> folders)
    {
        var set = new HashSet<string>(folders);
        foreach (var raw in new[] { teamId, teamName }) {
            string n = Norm(raw), a;
            if (n == "") continue;
            if (FolderAlias.TryGetValue(n, out a) && set.Contains(a)) return a;
            if (set.Contains(n)) return n;
        }
        return null;
    }

    // Melhor arquivo para o nick: exato > duplicata ("molodoy 2") > erro de digitacao (so na pasta do time e na raiz).
    static string BestPhoto(string nick, IEnumerable<string> own, IEnumerable<string> root, IEnumerable<string> others)
    {
        string n = Norm(nick);
        if (n == "") return null;
        int allowed = n.Length <= 4 ? 1 : 2;
        string best = null;
        int bestScore = int.MaxValue;
        var groups = new[] { own, root, others };
        for (int g = 0; g < groups.Length; g++) {
            foreach (var f in groups[g]) {
                string name = Path.GetFileNameWithoutExtension(f);
                int score;
                if (Norm(name) == n) score = 0;
                else if (Norm(Regex.Replace(name, "\\s+\\d+$", "")) == n) score = 1;
                else if (g < 2) {
                    string b = Norm(Regex.Replace(name, "\\s+\\d+$", ""));
                    int d = Distance(b, n);
                    if (d > allowed && !(n.Length >= 4 && new string(b.OrderBy(ch => ch).ToArray()) == new string(n.OrderBy(ch => ch).ToArray()))) continue;
                    d = Math.Min(d, allowed); // anagrama ("t1nR" para tN1R) conta como erro de digitacao
                    score = 1 + d;
                } else continue;
                score = score * 3 + g; // empate: pasta do time > raiz > outras pastas
                if (score < bestScore) { bestScore = score; best = f; }
            }
        }
        return best;
    }

    static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }

    // Falhas do casamento de fotos (lista vazia = ok); usa nomes de arquivo ficticios, sem disco.
    public static List<string> SelfTestPhotos()
    {
        var fails = new List<string>();
        var folders = new[] { "furia", "navi", "vitality", "spirit", "themongolz", "1win", "g2", "pain", "liquid", "faze", "mibr" };
        var teams = new[,] { { "furia", "FURIA", "furia" }, { "natus_vincere", "Natus Vincere", "navi" }, { "team_vitality", "Team Vitality", "vitality" },
            { "team_spirit", "Team Spirit", "spirit" }, { "the_mongolz", "The MongolZ", "themongolz" }, { "1win", "1win", "1win" },
            { "g2_esports", "G2 Esports", "g2" }, { "team_liquid", "Team Liquid", "liquid" }, { "faze_clan", "FaZe Clan", "faze" }, { "astralis", "Astralis", "" } };
        for (int i = 0; i < teams.GetLength(0); i++) {
            string got = TeamFolder(teams[i, 0], teams[i, 1], folders) ?? "";
            if (got != teams[i, 2]) fails.Add("pasta de " + teams[i, 0] + ": " + got);
        }
        var furia = new[] { @"P\FURIA\t1nR.jpg", @"P\FURIA\Fallen.jpg", @"P\FURIA\KSCERATO.jpg", @"P\FURIA\molodoy 2.jpg", @"P\FURIA\molodoy.jpg", @"P\FURIA\yuriih.jpg" };
        var root = new[] { @"P\Coldzera.jpg", @"P\Eletronic.jpg" };
        var other = new[] { @"P\G2\hUnTer.jpg", @"P\NAVI\ALEKSIB 2.jpg", @"P\SPIRIT\Donk.jpg" };
        var cases = new[,] { { "FalleN", @"P\FURIA\Fallen.jpg" }, { "yuurih", @"P\FURIA\yuriih.jpg" }, { "molodoy", @"P\FURIA\molodoy.jpg" },
            { "KSCERATO", @"P\FURIA\KSCERATO.jpg" }, { "coldzera", @"P\Coldzera.jpg" }, { "huNter-", @"P\G2\hUnTer.jpg" },
            { "Aleksib", @"P\NAVI\ALEKSIB 2.jpg" }, { "YEKINDAR", "" }, { "donkk", "" }, { "tN1R", @"P\FURIA\t1nR.jpg" } };
        for (int i = 0; i < cases.GetLength(0); i++) {
            string got = BestPhoto(cases[i, 0], furia, root, other) ?? "";
            if (got != cases[i, 1]) fails.Add("foto de " + cases[i, 0] + ": " + got);
        }
        return fails;
    }

    // ---- mapas --------------------------------------------------------------
    static void LoadMaps()
    {
        string path = Path.Combine(KontraDir, "mapnames.json");
        bool exists = File.Exists(path);
        var names = exists ? ReadJson<Dictionary<string, string>>(path) : new Dictionary<string, string>();
        string mapsDir = IsCsgo ? Path.Combine(CsgoDir, "csgo\\maps") : Path.Combine(Cstrike, "maps");
        var files = Directory.Exists(mapsDir)
            ? Directory.GetFiles(mapsDir, "*.bsp").Select(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant()).OrderBy(f => f).ToList()
            : new List<string>();

        if (names != null) {
            bool changed = !exists;
            foreach (var f in files)
                if (!names.ContainsKey(f)) { names[f] = AutoMapName(f); changed = true; }
            if (changed) {
                var sb = new StringBuilder("{\r\n");
                var keys = names.Keys.ToList();
                for (int i = 0; i < keys.Count; i++)
                    sb.Append("  ").Append(Json.Serialize(keys[i])).Append(": ").Append(Json.Serialize(names[keys[i]])).Append(i < keys.Count - 1 ? ",\r\n" : "\r\n");
                File.WriteAllText(path, sb.Append("}\r\n").ToString());
            }
            mapNames = names;
        }

        // os bots precisam de navegacao: grafo do YaPB no 1.6, arquivo .nav no CS:GO
        string graphs = Path.Combine(Cstrike, "addons\\yapb\\data\\graph");
        // CS:GO: so mapas de/cs oficiais (fora corrida armamentista, Danger Zone, treino e baixados do Workshop)
        Maps = files.Where(f => IsCsgo ? Regex.IsMatch(f, "^(de|cs)_") && File.Exists(Path.Combine(mapsDir, f + ".nav")) : File.Exists(Path.Combine(graphs, f + ".graph")))
            .Select(f => new MapInfo { File = f, Name = MapName(f) })
            .OrderBy(m => m.Name).ToList();
    }

    static readonly Regex MapPrefix = new Regex("^(de|cs|aim|awp|fy|gg|as)_");
    static readonly Regex VersionToken = new Regex("^(v?\\d+(\\.\\d+)*|[vb]\\d+[a-z]?|final|beta|alpha|rc\\d*)$");

    // "cs_1.6_inferno" -> "Inferno", "de_dust2_newyear" -> "Dust2 Newyear"
    public static string AutoMapName(string file)
    {
        string n = MapPrefix.Replace(file.ToLowerInvariant(), "");
        var words = n.Split('_').Where(w => w.Length > 0 && !VersionToken.IsMatch(w)).ToArray();
        return words.Length == 0 ? Words(n) : Words(string.Join("_", words)); // "cs_747" -> "747"
    }

    // "eternal_fire" -> "Eternal Fire"
    static string Words(string id)
    {
        return string.Join(" ", id.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));
    }

    public static int SelfTestMapNames()
    {
        var cases = new[,] {
            { "cs_1.6_inferno", "Inferno" }, { "de_dust2", "Dust2" }, { "de_dust2_newyear", "Dust2 Newyear" },
            { "cs_rio", "Rio" }, { "aim_eliteklan", "Eliteklan" }, { "de_nuke_v2", "Nuke" }, { "de_train_b3_final", "Train" },
        };
        int fails = 0;
        for (int i = 0; i < cases.GetLength(0); i++) {
            string got = AutoMapName(cases[i, 0]);
            if (got != cases[i, 1]) { Console.WriteLine("FALHOU " + cases[i, 0] + " -> " + got + " (esperado " + cases[i, 1] + ")"); fails++; }
        }
        if (TeamId("eternal-fire-logo.png") != "eternal_fire") { Console.WriteLine("FALHOU TeamId"); fails++; }
        Console.WriteLine(fails == 0 ? "ok" : fails + " falhas");
        return fails;
    }

    // JSON invalido: avisa e devolve null (quem chama nao reescreve o arquivo)
    static T ReadJson<T>(string path) where T : class
    {
        try { return Json.Deserialize<T>(File.ReadAllText(path)) ?? Activator.CreateInstance<T>(); }
        catch (Exception e) {
            MessageBox.Show("Não consegui ler " + path + ":\n" + e.Message + "\n\nCorrija o arquivo (ou apague-o para recriar).", "KONTRA 1.6");
            return null;
        }
    }
}

