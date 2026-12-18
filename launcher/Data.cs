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
    public static bool LogosFound;      // false = pasta nao existe

    public static string SavePath { get { return Path.Combine(KontraDir, "save.json"); } }

    const string DefaultLogos = "E:\\PACK DE EDIÇÃO CS\\TEAM LOGOS\\csgo_curated";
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

    public static void Load()
    {
        ModDir = AppDomain.CurrentDomain.BaseDirectory;
        Cstrike = Path.Combine(ModDir, "cstrike");
        KontraDir = Path.Combine(ModDir, "kontra");
        Directory.CreateDirectory(KontraDir);
        LoadSettings();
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
        if (!File.Exists(path)) {
            File.WriteAllText(path, "{\r\n  \"logos_path\": " + Json.Serialize(DefaultLogos) + "\r\n}\r\n");
        } else {
            var s = ReadJson<Dictionary<string, object>>(path);
            if (s != null && s.ContainsKey("logos_path") && s["logos_path"] != null) LogosPath = s["logos_path"].ToString();
        }
        LogosFound = Directory.Exists(LogosPath);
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
        if (changed) {
            var sb = new StringBuilder("[\r\n");
            for (int i = 0; i < list.Count; i++) {
                var t = list[i];
                sb.Append("  ").Append(Json.Serialize(new Dictionary<string, object> { { "Id", t.Id }, { "Name", t.Name }, { "Rating", t.Rating } }));
                sb.Append(i < list.Count - 1 ? ",\r\n" : "\r\n");
            }
            File.WriteAllText(path, sb.Append("]\r\n").ToString());
        }
        foreach (var t in list) {
            string logo;
            t.LogoPath = logos.TryGetValue(t.Id, out logo) ? logo : null;
            if (string.IsNullOrWhiteSpace(t.Name)) t.Name = Words(t.Id);
            if (t.Rating <= 0) t.Rating = 70;
            if (t.Rating > 100) t.Rating = 100;
        }
        Teams = list;
    }

    // ---- mapas --------------------------------------------------------------
    static void LoadMaps()
    {
        string path = Path.Combine(KontraDir, "mapnames.json");
        bool exists = File.Exists(path);
        var names = exists ? ReadJson<Dictionary<string, string>>(path) : new Dictionary<string, string>();
        string mapsDir = Path.Combine(Cstrike, "maps");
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

        string graphs = Path.Combine(Cstrike, "addons\\yapb\\data\\graph");
        Maps = files.Where(f => File.Exists(Path.Combine(graphs, f + ".graph")))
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

