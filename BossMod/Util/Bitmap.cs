namespace BossMod;

// utility for working with 2d 1bpp bitmaps
// TODO: it should be OK to remove this once i verify that the FATE LoS stuff is no longer needed
public sealed class Bitmap(int width, int height, float pixelSize)
{
    public record struct Rect(int Left, int Top, int Right, int Bottom) // bottom/right exclusive
    {
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    public record struct Region(Bitmap Bitmap, Rect Rect);

    public readonly int Width = width;
    public readonly int Height = height;
    public readonly float PixelSize = pixelSize; // in world units
    private readonly BitArray _pixels = new(width * height);

    public bool this[int x, int y]
    {
        get => _pixels[y * Width + x];
        set => _pixels[y * Width + x] = value;
    }
}
