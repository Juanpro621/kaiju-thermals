using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KaijuMonitor.Kaiju;

/// <summary>A tiny grid of palette characters that sprites are stamped onto, then turned into a bitmap.</summary>
public sealed class PixelCanvas
{
    public const int Width = 42;
    public const int Height = 32;

    private readonly char[] _pixels = new char[Width * Height];

    public void Clear() => Array.Clear(_pixels);

    public char this[int x, int y] => _pixels[y * Width + x];

    public void DrawSprite(string[] rows, int ox, int oy)
    {
        for (int y = 0; y < rows.Length; y++)
        {
            string row = rows[y];
            for (int x = 0; x < row.Length; x++)
            {
                if (row[x] != '.') Set(ox + x, oy + y, row[x]);
            }
        }
    }

    public void DrawOverlay((int Row, string Content)[] lines, int ox, int oy)
    {
        foreach ((int row, string content) in lines)
        {
            for (int x = 0; x < content.Length; x++)
            {
                char c = content[x];
                if (c == '_') Set(ox + x, oy + row, '\0');
                else if (c != '.') Set(ox + x, oy + row, c);
            }
        }
    }

    public BitmapSource ToBitmap(IReadOnlyDictionary<char, uint> palette, uint spineColor)
    {
        var argb = new int[Width * Height];
        for (int i = 0; i < argb.Length; i++)
        {
            char c = _pixels[i];
            if (c == '\0') continue;
            uint color = c == 'S' ? spineColor : palette.TryGetValue(c, out uint v) ? v : 0xFFFF00FFu;
            argb[i] = unchecked((int)color);
        }
        BitmapSource bmp = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgra32, null, argb, Width * 4);
        bmp.Freeze();
        return bmp;
    }

    private void Set(int x, int y, char c)
    {
        if ((uint)x < Width && (uint)y < Height) _pixels[y * Width + x] = c;
    }
}
