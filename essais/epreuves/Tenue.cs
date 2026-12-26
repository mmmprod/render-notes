namespace Annoter.Essais;

/// Un relevé : mémoire privée en Mo, poignées et nombre de programmes, de l'app et de son écran web.
readonly record struct Releve(double Minutes, double App, double Web, int Poignees, int Programmes)
{
    public double Total => App + Web;
}

/// Les seuils de la tenue dans la durée, écrits avant la mesure.
static class Tenue
{
    const double HausseMo = 50, HaussePart = .15, PoigneesPart = .10;

    /// Limite : la mémoire permise à la fin, en Mo.
    public sealed record Verdict(bool Tenue, double Chauffe, double Limite, List<string> Faits);

    /// La chauffe, le premier tiers et dix minutes au plus, ne compte pas. Ensuite on compare, par leur médiane, les premiers et les derniers relevés.
    public static Verdict Juger(List<Releve> l)
    {
        double chauffe = l.Count == 0 ? 0 : Math.Min(10, l[^1].Minutes / 3);
        List<Releve> avant = [.. l.Where(r => r.Minutes <= chauffe)], apres = [.. l.Where(r => r.Minutes > chauffe)];
        if (avant.Count < 2 || apres.Count < 6) return new(false, chauffe, 0, ["trop peu de relevés pour juger : " + avant.Count + " pendant la chauffe, " + apres.Count + " après"]);
        int n = Math.Min(5, apres.Count / 3);
        double Debut(Func<Releve, double> f) => Mediane(apres.Take(n).Select(f));
        double Fin(Func<Releve, double> f) => Mediane(apres.TakeLast(n).Select(f));
        double memoire = Fin(r => r.Total) - Debut(r => r.Total), permise = Math.Max(HausseMo, HaussePart * Debut(r => r.Total));
        double poignees = Fin(r => r.Poignees) / Debut(r => r.Poignees) - 1;
        int permis = avant.Max(r => r.Programmes), programmes = apres.Max(r => r.Programmes);
        double t = apres.Average(r => r.Minutes), m = apres.Average(r => r.Total);
        double pente = apres.Sum(r => (r.Minutes - t) * (r.Total - m)) / apres.Sum(r => (r.Minutes - t) * (r.Minutes - t)) * 60;
        return new(memoire <= permise && poignees <= PoigneesPart && programmes <= permis, chauffe, Debut(r => r.Total) + permise,
        [
            $"chauffe de {chauffe:0.0} min, puis {apres.Count} relevés sur {apres[^1].Minutes - apres[0].Minutes:0.0} min",
            $"mémoire : {Debut(r => r.Total):0} Mo après la chauffe, {Fin(r => r.Total):0} Mo à la fin, hausse {memoire:0} Mo pour {permise:0} permis (app {Fin(r => r.App) - Debut(r => r.App):+0;-0;0}, écran web {Fin(r => r.Web) - Debut(r => r.Web):+0;-0;0}), pente {pente:+0;-0;0} Mo par heure",
            $"poignées : {Debut(r => r.Poignees):0} après la chauffe, {Fin(r => r.Poignees):0} à la fin, {poignees:+0.0%;-0.0%;0.0%} pour {PoigneesPart:0%} permis",
            $"programmes : {programmes} au plus après la chauffe, {permis} au plus pendant"
        ]);
    }

    static double Mediane(IEnumerable<double> v)
    {
        var l = v.Order().ToArray();
        return (l[(l.Length - 1) / 2] + l[l.Length / 2]) / 2;
    }
}
