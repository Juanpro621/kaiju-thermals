using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace KaijuMonitor.Kaiju;

/// <summary>Composes one animation frame (ticked at 8 fps) for the current mood.</summary>
public sealed class KaijuAnimator
{
    public const int FramesPerSecond = 8;

    // Where the 28x24 kaiju sits on the 42x32 canvas; room is left above for Zzz/smoke and to the right for breath.
    private const int KaijuX = 2;
    private const int KaijuY = 7;

    private const uint SpineNormal = 0xFFE8F5E9;
    private const uint SpineSleepy = 0xFFC8E6C9;
    private const uint SpineWarmA = 0xFFFFB74D;
    private const uint SpineWarmB = 0xFFFF8A65;
    private const uint SpineHotA = 0xFF4FC3F7;
    private const uint SpineHotB = 0xFFE1F5FE;

    private readonly SpriteSheet _sheet;
    private readonly PixelCanvas _canvas = new();
    private readonly List<string> _overlays = new(4);
    private readonly List<(string Sprite, int X, int Y)> _effects = new(4);

    public KaijuAnimator(SpriteSheet sheet) => _sheet = sheet;

    public BitmapSource Frame(Mood mood, bool stuffed, long t)
    {
        _overlays.Clear();
        _effects.Clear();
        int kx = KaijuX, ky = KaijuY;
        uint spine = SpineNormal;

        switch (mood)
        {
            case Mood.Sleepy:
                spine = SpineSleepy;
                _overlays.Add("blink");
                ky += (t / 8) % 2 == 0 ? 0 : 1;              // slow breathing
                long zPhase = (t / 6) % 4;
                if (zPhase >= 1) _effects.Add(("zSmall", 22, 4));
                if (zPhase >= 2) _effects.Add(("zBig", 26, 0));
                break;

            case Mood.Chill:
                if (t % 40 < 2) _overlays.Add("blink");
                ky += (t / 6) % 2 == 0 ? 0 : 1;
                break;

            case Mood.Busy:
                _overlays.Add("lookup");
                AddStep(t / 2);                                // 4 steps a second
                ky += (t / 2) % 2 == 0 ? 0 : 1;
                break;

            case Mood.Warm:
                spine = (t / 4) % 2 == 0 ? SpineWarmA : SpineWarmB;
                AddStep(t / 3);
                _effects.Add(("sweat", 14, 9 + (int)(t % 6) / 2));
                _effects.Add(("sweat", 31, 10 + (int)((t + 3) % 6) / 2));
                break;

            case Mood.Hot:
                spine = (t / 2) % 2 == 0 ? SpineHotA : SpineHotB;
                bool roaring = t % 24 < 12;
                if (roaring)
                {
                    kx += t % 2 == 0 ? 1 : -1;                 // shake while breathing fire
                    _overlays.Add("roar");
                    _effects.Add(("breath", kx + 28, ky + 7));
                }
                _effects.Add(("smoke", 17, 3 - (int)(t % 12) / 4));
                _effects.Add(("sweat", 14, 9 + (int)(t % 6) / 2));
                break;
        }

        if (stuffed && !_overlays.Contains("roar")) _overlays.Add("cheeks");

        _canvas.Clear();
        _canvas.DrawSprite(_sheet.Sprites["kaiju"], kx, ky);
        foreach (string o in _overlays) _canvas.DrawOverlay(_sheet.Overlays[o], kx, ky);
        foreach ((string sprite, int x, int y) in _effects) _canvas.DrawSprite(_sheet.Sprites[sprite], x, y);
        return _canvas.ToBitmap(_sheet.Palette, spine);
    }

    /// <summary>The kaiju's head as ARGB pixels (16x16), used for the tray icon.</summary>
    public uint[] HeadPixels(out int size)
    {
        size = 16;
        _canvas.Clear();
        _canvas.DrawSprite(_sheet.Sprites["kaiju"], 0, 0);
        var px = new uint[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                char c = _canvas[x + 12, y + 1];
                if (c == '\0') continue;
                px[y * size + x] = c == 'S' ? SpineNormal : _sheet.Palette.GetValueOrDefault(c, 0u);
            }
        }
        return px;
    }

    private void AddStep(long step)
    {
        switch (step % 4)
        {
            case 0: _overlays.Add("stepBack"); break;
            case 2: _overlays.Add("stepFront"); break;
        }
    }
}
