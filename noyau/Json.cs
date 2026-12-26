using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Annoter;

/// Écrit le JSON comme la 1.5 (encoding/json de Go) : les notes déjà prises et les nouvelles ont exactement la même forme.
sealed class Json(bool aere = false)
{
    readonly StringBuilder s = new();
    int niveau;
    bool vide = true, apresCle;

    void Avant()
    {
        if (apresCle) { apresCle = false; return; }
        if (niveau == 0) return;
        if (!vide) s.Append(',');
        vide = false;
        Ligne();
    }

    void Ligne() { if (aere) s.Append('\n').Append(' ', niveau); }
    void Ouvrir(char c) { s.Append(c); niveau++; vide = true; }
    void Fermer(char c) { niveau--; if (!vide) Ligne(); s.Append(c); vide = false; }

    public Json Cle(string k) { Avant(); Chaine(k); s.Append(aere ? ": " : ":"); apresCle = true; return this; }
    public Json Nul() { Avant(); s.Append("null"); return this; }
    public Json Oui(bool b) { Avant(); s.Append(b ? "true" : "false"); return this; }
    public Json Entier(long n) { Avant(); s.Append(n.ToString(CultureInfo.InvariantCulture)); return this; }
    public Json Reel(double x) { Avant(); s.Append(Nombre(x)); return this; }
    public Json Texte(string t) { Avant(); Chaine(t); return this; }
    public Json Brut(byte[] json) { Avant(); s.Append(Encoding.UTF8.GetString(json)); return this; }
    public Json Objet(Action f) { Avant(); Ouvrir('{'); f(); Fermer('}'); return this; }

    public Json Liste<T>(IEnumerable<T>? l, Action<T> f)
    {
        if (l == null) return Nul();
        Avant(); Ouvrir('[');
        foreach (var x in l) f(x);
        Fermer(']');
        return this;
    }

    public byte[] Octets() => Encoding.UTF8.GetBytes(s.ToString());

    /// La forme la plus courte qui redonne le même nombre ; un exposant seulement sous 1e-6 ou à partir de 1e21.
    public static string Nombre(double x)
    {
        var t = x.ToString("R", CultureInfo.InvariantCulture);
        int i = t.IndexOf('E');
        if (i < 0) return t;
        int e = int.Parse(t.AsSpan(i + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        if (Math.Abs(x) is < 1e-6 or >= 1e21) return t[..i] + (e < 0 ? "e-" : "e+") + Math.Abs(e);
        var signe = x < 0 ? "-" : "";
        var c = t[signe.Length..i].Replace(".", "");
        return signe + (e < 0 ? "0." + new string('0', -e - 1) + c : c.Length > e + 1 ? c[..(e + 1)] + "." + c[(e + 1)..] : c.PadRight(e + 1, '0'));
    }

    void Chaine(string t)
    {
        s.Append('"');
        for (int i = 0; i < t.Length; i++)
        {
            var c = t[i];
            if (char.IsSurrogate(c))
            {
                if (char.IsHighSurrogate(c) && i + 1 < t.Length && char.IsLowSurrogate(t[i + 1])) s.Append(c).Append(t[++i]);
                else s.Append("\\ufffd"); // moitié d'émoji
            }
            else switch (c)
            {
                case '"' or '\\': s.Append('\\').Append(c); break;
                case '\n': s.Append("\\n"); break;
                case '\r': s.Append("\\r"); break;
                case '\t': s.Append("\\t"); break;
                case '\b': s.Append("\\b"); break;
                case '\f': s.Append("\\f"); break;
                case < ' ' or '<' or '>' or '&' or '\u2028' or '\u2029': s.Append("\\u").Append(((int)c).ToString("x4")); break;
                default: s.Append(c); break;
            }
        }
        s.Append('"');
    }
}

/// Lit le JSON : une clé absente ou nulle vaut zéro, comme dans la 1.5.
static class Lu
{
    public static T Lire<T>(byte[] json, Func<JsonElement, T> f)
    {
        try { using var d = JsonDocument.Parse(json); return f(d.RootElement); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { throw new InvalidDataException(e.Message); }
    }

    public static bool A(this JsonElement o, string k, out JsonElement v) => o.TryGetProperty(k, out v) && v.ValueKind != JsonValueKind.Null;
    public static T? Si<T>(this JsonElement o, string k, Func<JsonElement, T> f) => o.A(k, out var v) ? f(v) : default;
    public static int Entier(this JsonElement o, string k) => o.Si(k, v => v.GetInt32());
    public static double Reel(this JsonElement o, string k) => o.Si(k, v => v.GetDouble());
    public static string Texte(this JsonElement o, string k) => o.Si(k, v => v.GetString()) ?? "";
    public static List<T>? Liste<T>(this JsonElement o, string k, Func<JsonElement, T> f) => o.Si(k, v => v.EnumerateArray().Select(f).ToList());
}
