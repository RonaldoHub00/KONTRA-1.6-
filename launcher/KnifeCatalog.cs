// KONTRA 1.6 - catalogo de facas (kontra\knives.json, gerado por tools\import-knives.ps1).
// A escolha vai para cstrike\tdm\loadout.ini como knife=<Id> (ou knife=default = faca original).
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

public class Knife
{
    public string Id;       // "m9_bayonet_fade_sport_hedge_maze"
    public string Name;     // "M9 Bayonet | Fade"
    public string Gloves;   // "Luvas Sport Hedge Maze" (pode ser "")
    public string Model;    // "models/kontra/knives/<id>.mdl" (relativo a cstrike)
    public string Preview;  // caminho absoluto do PNG ("" se nao tiver)
}

public static class KnifeCatalog
{
    public static List<Knife> Load(string modDir)
    {
        string path = Path.Combine(modDir, "kontra\\knives.json");
        if (!File.Exists(path)) return new List<Knife>();
        List<Knife> list = new JavaScriptSerializer().Deserialize<List<Knife>>(File.ReadAllText(path));
        if (list == null) return new List<Knife>();
        foreach (Knife k in list)
            if (!string.IsNullOrEmpty(k.Preview)) k.Preview = Path.Combine(modDir, k.Preview);
        return list;
    }
}
