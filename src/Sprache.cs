using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

static class Sprache
{
    public static readonly string[][] Alle =
    {
        new[] { "auto", "Automatisch" }, new[] { "de", "Deutsch" }, new[] { "en", "English" }, new[] { "fr", "Français" },
        new[] { "es", "Español" }, new[] { "pl", "Polski" }, new[] { "tr", "Türkçe" }
    };

    static readonly Dictionary<string, string[]> table = Read();
    static int current;

    public static string Wahl { get; private set; }
    public static string Code { get { return Alle[current + 1][0]; } }

    static Dictionary<string, string[]> Read()
    {
        var all = new Dictionary<string, string[]>();
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("sprachen.txt"))
        {
            if (stream == null) return all;
            using (var reader = new StreamReader(stream))
                for (string line; (line = reader.ReadLine()) != null;)
                    if (line != "") { var row = line.Replace("\\n", "\n").Split('|'); all[row[0]] = row; }
        }
        return all;
    }

    public static void Set(string choice)
    {
        int at = Array.FindIndex(Alle, l => l[0] == choice);
        Wahl = at > 0 ? choice : "auto";
        if (at < 1) at = Array.FindIndex(Alle, l => l[0] == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        current = at < 1 ? 1 : at - 1;
    }

    public static string T(string text)
    {
        string[] row;
        return current > 0 && table.TryGetValue(text, out row) && current < row.Length ? row[current] : text;
    }

    public static string Upper(string text) { return (Code == "tr" ? text.Replace('i', 'İ') : text).Replace('ı', 'I').Replace("ß", "ss").ToUpperInvariant(); }

    public static string F(string text, params object[] values) { return string.Format(T(text), values); }
}
