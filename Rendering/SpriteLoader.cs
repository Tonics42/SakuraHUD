using System.IO;
using SkiaSharp;

namespace SakuraHUD.Rendering;

public static class SpriteLoader
{
    private static SKBitmap? _cached;
    private static bool      _attempted;

    private static readonly string[] _searchPaths =
    [
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "mugam.png"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                     "SakuraHUD", "sprite.png")
    ];

    // Returns null if the sprite file isn't found or fails to load.
    public static SKBitmap? GetSprite()
    {
        if (_attempted) return _cached;
        _attempted = true;

        foreach (var path in _searchPaths)
        {
            if (!File.Exists(path)) continue;
            try
            {
                var raw = SKBitmap.Decode(path);
                if (raw == null) continue;
                _cached = RemoveBackground(raw);
                raw.Dispose();
                return _cached;
            }
            catch { }
        }
        return null;
    }

    // BFS flood-fill from the four image corners to remove the white background.
    private static SKBitmap RemoveBackground(SKBitmap src, byte threshold = 238)
    {
        int w = src.Width, h = src.Height;

        // Ensure we work in RGBA format
        var result = src.ColorType == SKColorType.Rgba8888
            ? src.Copy()
            : src.Copy(SKColorType.Rgba8888);

        var visited = new bool[w * h];
        var queue   = new Queue<int>(w * h / 4);

        void Seed(int x, int y)
        {
            int idx = y * w + x;
            if (visited[idx]) return;
            visited[idx] = true;
            queue.Enqueue(idx);
        }

        // Seed all four edges to catch any large white margins
        for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
        for (int y = 1; y < h - 1; y++) { Seed(0, y); Seed(w - 1, y); }

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };

        while (queue.Count > 0)
        {
            int idx = queue.Dequeue();
            int px  = idx % w, py = idx / w;

            var c = result.GetPixel(px, py);

            // Keep only near-white pixels reachable from the border
            if (c.Red <= threshold || c.Green <= threshold || c.Blue <= threshold) continue;

            result.SetPixel(px, py, SKColors.Transparent);

            for (int d = 0; d < 4; d++)
            {
                int nx = px + dx[d], ny = py + dy[d];
                if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                int nidx = ny * w + nx;
                if (!visited[nidx]) { visited[nidx] = true; queue.Enqueue(nidx); }
            }
        }

        return result;
    }
}
