using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Фабрика для создания простых спрайтов во время выполнения.
/// </summary>
public static class SpriteFactory
{
    private static readonly Dictionary<string, Sprite> _cache = new();

    public static Sprite CreateRect(float width, float height, Color color)
    {
        string key = $"{width:F2}x{height:F2}";
        
        if (_cache.TryGetValue(key, out var cached))
            return cached;

        int texWidth = 8;
        int texHeight = 8;
        var tex = new Texture2D(texWidth, texHeight);
        var pixels = new Color[texWidth * texHeight];
        
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;
            
        tex.SetPixels(pixels);
        tex.Apply();
        tex.filterMode = FilterMode.Point;

        float ppu = texHeight / height;
        var sprite = Sprite.Create(tex, new Rect(0, 0, texWidth, texHeight), new Vector2(0.5f, 0.5f), ppu);
        
        _cache[key] = sprite;
        return sprite;
    }

    public static void ClearCache()
    {
        _cache.Clear();
    }
}
