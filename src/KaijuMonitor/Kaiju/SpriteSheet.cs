using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace KaijuMonitor.Kaiju;

/// <summary>Parses kaiju.sprites (see the comment at the top of that file for the format).</summary>
public sealed class SpriteSheet
{
    public Dictionary<char, uint> Palette { get; } = new();
    public Dictionary<string, string[]> Sprites { get; } = new();
    public Dictionary<string, (int Row, string Content)[]> Overlays { get; } = new();

    public static SpriteSheet LoadEmbedded()
    {
        using Stream stream = typeof(SpriteSheet).Assembly.GetManifestResourceStream("KaijuMonitor.kaiju.sprites")
            ?? throw new InvalidOperationException("Embedded sprite sheet is missing.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static SpriteSheet Parse(string text)
    {
        var sheet = new SpriteSheet();
        string mode = "";
        string name = "";
        var rows = new List<string>();
        var overlay = new List<(int, string)>();

        void Flush()
        {
            if (mode == "sprite") sheet.Sprites[name] = rows.ToArray();
            if (mode == "overlay") sheet.Overlays[name] = overlay.ToArray();
            rows.Clear();
            overlay.Clear();
        }

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r', ' ', '\t');
            if (line.Length == 0 || line.StartsWith('#')) continue;

            if (line.StartsWith('!'))
            {
                Flush();
                string[] parts = line[1..].Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                mode = parts[0];
                name = parts.Length > 1 ? parts[1] : "";
                continue;
            }

            switch (mode)
            {
                case "palette":
                    string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    sheet.Palette[p[0][0]] = 0xFF000000u | uint.Parse(p[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    break;
                case "sprite":
                    rows.Add(line);
                    break;
                case "overlay":
                    int bar = line.IndexOf('|');
                    overlay.Add((int.Parse(line[..bar], CultureInfo.InvariantCulture), line[(bar + 1)..]));
                    break;
            }
        }
        Flush();
        return sheet;
    }
}
