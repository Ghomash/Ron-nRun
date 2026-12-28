using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime sprite access for Ron'nRun UI atlases.
/// Atlas textures must be located in Assets/Resources/UiArt and imported
/// as readable textures. Coordinates are measured from the top-left corner.
/// </summary>
public static class RacingArt
{
    private struct Region
    {
        public string Atlas;
        public int X;
        public int Y;
        public int Width;
        public int Height;

        public Region(string atlas, int x, int y, int width, int height)
        {
            Atlas = atlas;
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }

    private static readonly Dictionary<string, Sprite> SpriteCache =
        new Dictionary<string, Sprite>();

    private static readonly Dictionary<string, Texture2D> TextureCache =
        new Dictionary<string, Texture2D>();

    private static readonly Dictionary<string, Region> Regions =
        new Dictionary<string, Region>
    {
        { "hud_medal", new Region("RacingHud", 348, 898, 255, 303) },
        { "hud_checkpoint", new Region("RacingHud", 628, 897, 291, 303) },
        { "hud_finish", new Region("RacingHud", 952, 901, 301, 284) },

        { "popup_drift", new Region("PopupRewards", 77, 12, 764, 220) },
        { "popup_chain", new Region("PopupRewards", 947, 40, 808, 183) },
        { "popup_near_miss", new Region("PopupRewards", 19, 260, 826, 181) },
        { "popup_edge_drift", new Region("PopupRewards", 900, 242, 860, 196) },
        { "popup_refuel", new Region("PopupRewards", 55, 466, 790, 200) },
        { "popup_nitro", new Region("PopupRewards", 914, 468, 840, 196) },
        { "popup_mission_ready", new Region("PopupRewards", 16, 717, 843, 155) },
        { "popup_new_record", new Region("PopupRewards", 894, 703, 870, 162) },

        { "popup_drift_lost", new Region("PopupWarnings", 22, 28, 854, 183) },
        { "popup_chain_broken", new Region("PopupWarnings", 887, 26, 876, 186) },
        { "popup_police_alert", new Region("PopupWarnings", 1, 251, 886, 179) },
        { "popup_low_fuel", new Region("PopupWarnings", 914, 247, 811, 185) },
        { "popup_crash", new Region("PopupWarnings", 51, 458, 767, 196) },
        { "popup_wrecked", new Region("PopupWarnings", 909, 456, 840, 199) },
        { "popup_caught", new Region("PopupWarnings", 25, 692, 827, 183) },
        { "popup_out_of_fuel", new Region("PopupWarnings", 907, 690, 851, 185) },

        { "popup_go", new Region("PopupEvents", 0, 100, 510, 226) },
        { "popup_level_up", new Region("PopupEvents", 510, 22, 496, 293) },
        { "popup_safe_exit", new Region("PopupEvents", 1007, 46, 527, 266) },
        { "popup_car_unlocked", new Region("PopupEvents", 2, 372, 506, 269) },
        { "popup_run_over", new Region("PopupEvents", 508, 370, 497, 266) },
        { "popup_continue", new Region("PopupEvents", 1005, 357, 531, 280) },
        { "popup_reward_ready", new Region("PopupEvents", 5, 697, 500, 273) },
        { "popup_best_score", new Region("PopupEvents", 505, 689, 495, 282) },
        { "popup_paused", new Region("PopupEvents", 1000, 709, 535, 231) },

        { "popup_taxi_hit", new Region("PopupTrafficRewards", 32, 46, 736, 291) },
        { "popup_rpm_loss", new Region("PopupTrafficRewards", 768, 14, 755, 323) },
        { "popup_pothole", new Region("PopupTrafficRewards", 11, 375, 754, 286) },
        { "popup_intercept", new Region("PopupTrafficRewards", 765, 374, 761, 272) },
        { "popup_reward_claimed", new Region("PopupTrafficRewards", 16, 693, 734, 310) },
        { "popup_ad_reward", new Region("PopupTrafficRewards", 750, 701, 775, 271) }
    };

    /// <summary>Returns a cached sprite by key, or null if the key/atlas is unavailable.</summary>
    public static Sprite Get(string key)
    {
        if (string.IsNullOrEmpty(key))
            return null;

        Sprite cached;
        if (SpriteCache.TryGetValue(key, out cached))
            return cached;

        Region region;
        if (!Regions.TryGetValue(key, out region))
            return null;

        Texture2D texture = LoadAtlas(region.Atlas);
        if (texture == null)
            return null;

        int x = Mathf.Clamp(region.X, 0, texture.width - 1);
        int width = Mathf.Clamp(region.Width, 1, texture.width - x);
        int topY = Mathf.Clamp(region.Y, 0, texture.height - 1);
        int height = Mathf.Clamp(region.Height, 1, texture.height - topY);

        // Unity Sprite rect origin is bottom-left; atlas coordinates are top-left.
        int y = texture.height - topY - height;
        Rect rect = new Rect(x, y, width, height);

        Sprite sprite = Sprite.Create(
            texture,
            rect,
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.Tight);

        sprite.name = key;
        SpriteCache[key] = sprite;
        return sprite;
    }

    /// <summary>Alias for UI code that prefers an explicit method name.</summary>
    public static Sprite GetSprite(string key)
    {
        return Get(key);
    }

    public static bool TryGet(string key, out Sprite sprite)
    {
        sprite = Get(key);
        return sprite != null;
    }

    private static Texture2D LoadAtlas(string atlasName)
    {
        Texture2D texture;
        if (TextureCache.TryGetValue(atlasName, out texture))
            return texture;

        texture = Resources.Load<Texture2D>("UiArt/" + atlasName);
        if (texture == null)
        {
            Debug.LogWarning(
                "[RacingArt] Atlas not found. Expected Assets/Resources/UiArt/" +
                atlasName + ".png");
            return null;
        }

        TextureCache[atlasName] = texture;
        return texture;
    }

    public static void ClearSpriteCache()
    {
        foreach (KeyValuePair<string, Sprite> pair in SpriteCache)
        {
            if (pair.Value != null)
                Object.Destroy(pair.Value);
        }
        SpriteCache.Clear();
    }
}
