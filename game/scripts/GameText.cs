using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// The simulation, saves and dialogue cues all use the original strings. Localize
// at the display boundary, including old saves containing composed status lines.
internal static class GameText
{
    internal static bool English { get; set; }
    private static readonly Lazy<Catalog> EnglishText = new(() => new Catalog());
    internal static string Local(string source) =>
        English && HasChinese(source) ? EnglishText.Value.Translate(source) : source;

    internal static bool HasChinese(string value) =>
        !string.IsNullOrEmpty(value) && value.AsSpan().IndexOfAnyInRange('\u3400', '\u9fff') >= 0;

    private sealed class Catalog
    {
        private readonly Dictionary<string, string> exact = new(StringComparer.Ordinal);
        private readonly List<(Regex Pattern, string Format, int LiteralLength)> formats = new();
        private readonly Dictionary<char, string[]> fragments;
        private static readonly Regex Slot = new(@"\{[0-9]+\}");

        internal Catalog()
        {
            using var file = typeof(GameText).Assembly.GetManifestResourceStream("localization/en.tsv");
            using var reader = new StreamReader(file);
            while (reader.ReadLine() is { } row)
            {
                if (row.Length == 0 || row.StartsWith('#')) continue;
                var fields = row.Replace(@"\n", "\n").Replace(@"\s", " ").Split('\t');
                if (fields.Length != 2) throw new InvalidDataException("Malformed English translation: " + row);
                string key = fields[0], value = fields[1];
                AddEntry(key, value);
                if (!key.Contains('\n')) continue;
                // A conversation may also be shown as individual radio messages.
                AddEntry(key.Replace('\n', ' '), value.Replace('\n', ' '));
                var lines = key.Split('\n');
                var english = value.Split('\n');
                if (lines.Length == english.Length)
                    for (int i = 0; i < lines.Length; i++)
                        if (HasChinese(lines[i]) && (!Slot.IsMatch(lines[i]) || lines[i].Contains("{0}")))
                            AddEntry(lines[i], english[i]);
            }
            // "From {0} · Sent to {1}" must win over the shorter "From {0}".
            formats.Sort((a, b) => b.LiteralLength.CompareTo(a.LiteralLength));
            fragments = exact.Keys.GroupBy(s => s[0]).ToDictionary(g => g.Key,
                g => g.OrderByDescending(s => s.Length).ToArray());
        }

        private void AddEntry(string key, string value)
        {
            if (!Slot.IsMatch(key))
            {
                exact.TryAdd(key, value);
                return;
            }
            // Field order may differ in English. Keep captures within one line.
            var literals = Slot.Split(key);
            string pattern = string.Join(@"([^\n]+?)", literals.Select(Regex.Escape));
            formats.Add((new Regex(@"\A" + pattern + @"\z"), value, literals.Sum(s => s.Length)));
        }

        internal string Translate(string source)
        {
            if (exact.TryGetValue(source, out string translated)) return translated;
            foreach (var (pattern, format, _) in formats)
            {
                var match = pattern.Match(source);
                if (!match.Success) continue;
                var args = new object[match.Groups.Count - 1];
                for (int i = 0; i < args.Length; i++) args[i] = Local(match.Groups[i + 1].Value);
                return string.Format(format, args);
            }
            if (source.Contains('\n')) return string.Join('\n', source.Split('\n').Select(Local));

            // Composite tooltips, queue messages, BBCode headings and unit names.
            // Match longest first and never feed translated output back into the catalog.
            var result = new StringBuilder(source.Length);
            for (int i = 0; i < source.Length;)
            {
                string found = null;
                if (fragments.TryGetValue(source[i], out var options))
                    foreach (var key in options)
                        if (source.AsSpan(i).StartsWith(key, StringComparison.Ordinal)) { found = key; break; }
                if (found != null)
                {
                    result.Append(exact[found]);
                    i += found.Length;
                }
                else
                {
                    char c = source[i++];
                    switch (c)
                    {
                        case '。': result.Append('.'); break;
                        case '：': result.Append(": "); break;
                        case '，': case '、': result.Append(", "); break;
                        case '！': result.Append('!'); break;
                        case '（': result.Append(" ("); break;
                        case '）': result.Append(')'); break;
                        default: result.Append(c); break;
                    }
                }
            }
            return result.ToString();
        }
    }
}
