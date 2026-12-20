// KONTRA - skins do CS:GO para a tela de Loadout.
// Le as listas que vem com os plugins kgns/weapons e kgns/gloves no CS:GO
// (addons\sourcemod\configs\weapons\weapons_english.cfg e gloves\gloves_english.cfg).
// A escolha vai para loadout.ini (csskin_<arma>, csknife, csgloves) e o plugin
// kontra_tdm grava no banco desses plugins quando voce entra no jogo.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

public static class CsgoSkins
{
    // id da arma no launcher (nomes do 1.6) -> arma no CS:GO (igual ao kontra_tdm.sp)
    public static readonly Dictionary<string, string> WeaponClass = new Dictionary<string, string> {
        { "ak47", "weapon_ak47" }, { "m4a1", "weapon_m4a1_silencer" }, { "awp", "weapon_awp" }, { "famas", "weapon_famas" },
        { "galil", "weapon_galilar" }, { "aug", "weapon_aug" }, { "sg552", "weapon_sg556" }, { "m3", "weapon_nova" },
        { "xm1014", "weapon_xm1014" }, { "mp5navy", "weapon_mp5sd" }, { "p90", "weapon_p90" }, { "ump45", "weapon_ump45" },
        { "mac10", "weapon_mac10" }, { "tmp", "weapon_mp9" }, { "scout", "weapon_ssg08" },
        { "usp", "weapon_usp_silencer" }, { "glock18", "weapon_glock" }, { "p228", "weapon_p250" },
        { "deagle", "weapon_deagle" }, { "elite", "weapon_elite" }, { "fiveseven", "weapon_fiveseven" }
    };

    // facas: indice na lista g_WeaponClasses do kgns/weapons (coluna "knife" do banco)
    public static readonly string[][] Knives = {
        new[] { "33", "Karambit", "weapon_knife_karambit" }, new[] { "34", "M9 Bayonet", "weapon_knife_m9_bayonet" },
        new[] { "35", "Baioneta", "weapon_bayonet" }, new[] { "37", "Butterfly", "weapon_knife_butterfly" },
        new[] { "46", "Talon", "weapon_knife_widowmaker" }, new[] { "52", "Skeleton", "weapon_knife_skeleton" },
        new[] { "38", "Flip", "weapon_knife_flip" }, new[] { "42", "Gut", "weapon_knife_gut" },
        new[] { "40", "Huntsman", "weapon_knife_tactical" }, new[] { "41", "Falchion", "weapon_knife_falchion" },
        new[] { "36", "Bowie", "weapon_knife_survival_bowie" }, new[] { "43", "Ursus", "weapon_knife_ursus" },
        new[] { "44", "Navaja", "weapon_knife_gypsy_jackknife" }, new[] { "45", "Stiletto", "weapon_knife_stiletto" },
        new[] { "39", "Shadow Daggers", "weapon_knife_push" }, new[] { "48", "Clássica", "weapon_knife_css" },
        new[] { "49", "Paracord", "weapon_knife_cord" }, new[] { "50", "Survival", "weapon_knife_canis" },
        new[] { "51", "Nomad", "weapon_knife_outdoor" }
    };

    public class Skin { public string Name, Index; }

    // arma do CS:GO -> skins dela, por nome
    public static Dictionary<string, List<Skin>> Weapons = new Dictionary<string, List<Skin>>();
    // luvas: "grupo:skin" -> nome ("Sport | Vice")
    public static List<KeyValuePair<string, string>> Gloves = new List<KeyValuePair<string, string>>();

    public static void Load(string csgoDir)
    {
        Weapons.Clear(); Gloves.Clear();
        string cfg = Path.Combine(csgoDir, "csgo\\addons\\sourcemod\\configs");
        var w = Parse(Path.Combine(cfg, "weapons\\weapons_english.cfg"));
        if (w != null && w.Children.Count > 0) {
            foreach (var skin in w.Children[0].Children) {
                string idx = skin.Value("index"), classes = skin.Value("classes");
                if (idx == null || classes == null) continue;
                foreach (var cls in classes.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries)) {
                    if (!Weapons.ContainsKey(cls)) Weapons[cls] = new List<Skin>();
                    Weapons[cls].Add(new Skin { Name = skin.Key, Index = idx });
                }
            }
            foreach (var l in Weapons.Values) l.Sort((a, b) => string.Compare(a.Name, b.Name));
        }
        var g = Parse(Path.Combine(cfg, "gloves\\gloves_english.cfg"));
        if (g != null && g.Children.Count > 0) {
            foreach (var group in g.Children[0].Children) {
                string gi = group.Value("index");
                foreach (var skin in group.Children.Where(c => c.Children.Count > 0 || c.Value("index") != null)) {
                    string si = skin.Value("index");
                    if (gi != null && si != null) Gloves.Add(new KeyValuePair<string, string>(gi + ":" + si, group.Key.Replace(" Gloves", "").Replace(" Wraps", "") + " | " + skin.Key));
                }
            }
        }
    }

    // ---- leitor minimo de KeyValues da Valve ("chave" "valor" / "chave" { ... }) ----
    public class Node
    {
        public string Key, Val;
        public List<Node> Children = new List<Node>();
        public string Value(string key) { var n = Children.FirstOrDefault(c => c.Key == key && c.Val != null); return n == null ? null : n.Val; }
    }

    static Node Parse(string path)
    {
        if (!File.Exists(path)) return null;
        var tokens = Tokens(File.ReadAllText(path, Encoding.UTF8));
        int i = 0;
        var root = new Node();
        Read(tokens, ref i, root);
        return root;
    }

    static void Read(List<string> t, ref int i, Node parent)
    {
        while (i < t.Count) {
            if (t[i] == "}") { i++; return; }
            var n = new Node { Key = t[i++] };
            if (i < t.Count && t[i] == "{") { i++; Read(t, ref i, n); }
            else if (i < t.Count) n.Val = t[i++];
            parent.Children.Add(n);
        }
    }

    static List<string> Tokens(string s)
    {
        var list = new List<string>();
        for (int i = 0; i < s.Length; i++) {
            char c = s[i];
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; }
            else if (c == '{' || c == '}') list.Add(c.ToString());
            else if (c == '"') { int j = s.IndexOf('"', i + 1); if (j < 0) break; list.Add(s.Substring(i + 1, j - i - 1)); i = j; }
        }
        return list;
    }
}
