using System.Collections.Generic;
using UnityEngine;

/// <summary>Original racing art, kept as atlas textures. Regions use
/// top-left image coordinates and are converted to Unity's bottom-left
/// sprite coordinates. No additional image copies or runtime decoding.</summary>
public static class RacingArt
{
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

    public static Sprite Get(string name)
    {
        if (Cache.TryGetValue(name, out Sprite cached)) return cached;
        Sprite sprite;
        switch (name)
        {
            case "menu_button_blue": sprite = Slice("RacingMenu", 1254, 1254, 12, 100, 292, 123); break;
            case "menu_button_green": sprite = Slice("RacingMenu", 1254, 1254, 325, 100, 292, 123); break;
            case "menu_button_amber": sprite = Slice("RacingMenu", 1254, 1254, 638, 100, 292, 123); break;
            case "menu_button_dark": sprite = Slice("RacingMenu", 1254, 1254, 951, 100, 293, 123); break;
            case "menu_play": sprite = Slice("RacingMenu", 1254, 1254, 3, 328, 305, 283); break;
            case "menu_close": sprite = Slice("RacingMenu", 1254, 1254, 354, 351, 234, 232); break;
            case "menu_pause": sprite = Slice("RacingMenu", 1254, 1254, 666, 351, 236, 232); break;
            case "menu_settings": sprite = Slice("RacingMenu", 1254, 1254, 981, 351, 234, 232); break;
            case "menu_speed_header": sprite = Slice("RacingMenu", 1254, 1254, 0, 678, 313, 198); break;
            case "menu_checkered_banner": sprite = Slice("RacingMenu", 1254, 1254, 316, 708, 310, 166); break;
            case "menu_garage_panel": sprite = Slice("RacingMenu", 1254, 1254, 637, 663, 295, 232); break;
            case "menu_glass_panel": sprite = Slice("RacingMenu", 1254, 1254, 945, 679, 306, 202); break;
            case "menu_card_blue": sprite = Slice("RacingMenu", 1254, 1254, 24, 951, 266, 288); break;
            case "menu_card_green": sprite = Slice("RacingMenu", 1254, 1254, 339, 951, 264, 288); break;
            case "menu_card_locked": sprite = Slice("RacingMenu", 1254, 1254, 651, 951, 265, 288); break;
            case "menu_warning_panel": sprite = Slice("RacingMenu", 1254, 1254, 949, 974, 299, 239); break;
            case "icons_rpm": sprite = Slice("RacingIcons", 1261, 1247, 18, 27, 285, 289); break;
            case "icons_fuel": sprite = Slice("RacingIcons", 1261, 1247, 337, 27, 273, 289); break;
            case "icons_steering": sprite = Slice("RacingIcons", 1261, 1247, 634, 27, 299, 289); break;
            case "icons_speed": sprite = Slice("RacingIcons", 1261, 1247, 960, 27, 292, 289); break;
            case "icons_turbo": sprite = Slice("RacingIcons", 1261, 1247, 18, 333, 285, 291); break;
            case "icons_drift": sprite = Slice("RacingIcons", 1261, 1247, 310, 337, 302, 287); break;
            case "icons_nitro": sprite = Slice("RacingIcons", 1261, 1247, 646, 333, 271, 296); break;
            case "icons_siren": sprite = Slice("RacingIcons", 1261, 1247, 937, 331, 323, 279); break;
            case "icons_taxi": sprite = Slice("RacingIcons", 1261, 1247, 6, 689, 305, 186); break;
            case "icons_garage": sprite = Slice("RacingIcons", 1261, 1247, 318, 634, 309, 280); break;
            case "icons_coins": sprite = Slice("RacingIcons", 1261, 1247, 629, 620, 288, 296); break;
            case "icons_missions": sprite = Slice("RacingIcons", 1261, 1247, 957, 620, 268, 297); break;
            case "icons_trophy": sprite = Slice("RacingIcons", 1261, 1247, 3, 938, 310, 294); break;
            case "icons_gift": sprite = Slice("RacingIcons", 1261, 1247, 330, 936, 288, 294); break;
            case "icons_cone": sprite = Slice("RacingIcons", 1261, 1247, 646, 944, 298, 289); break;
            case "icons_pothole": sprite = Slice("RacingIcons", 1261, 1247, 946, 970, 315, 253); break;
            case "hud_bar_cyan": sprite = Slice("RacingHud", 1267, 1241, 31, 110, 396, 100); break;
            case "hud_bar_gold": sprite = Slice("RacingHud", 1267, 1241, 444, 110, 394, 100); break;
            case "hud_bar_rpm": sprite = Slice("RacingHud", 1267, 1241, 855, 110, 395, 100); break;
            case "hud_damage": sprite = Slice("RacingHud", 1267, 1241, 0, 318, 341, 280); break;
            case "hud_warning": sprite = Slice("RacingHud", 1267, 1241, 359, 338, 266, 248); break;
            case "hud_police": sprite = Slice("RacingHud", 1267, 1241, 650, 321, 280, 283); break;
            case "hud_safe": sprite = Slice("RacingHud", 1267, 1241, 978, 326, 260, 274); break;
            case "hud_smoke": sprite = Slice("RacingHud", 1267, 1241, 0, 627, 325, 256); break;
            case "hud_flame": sprite = Slice("RacingHud", 1267, 1241, 326, 633, 315, 251); break;
            case "hud_brake": sprite = Slice("RacingHud", 1267, 1241, 644, 645, 306, 242); break;
            case "hud_signal": sprite = Slice("RacingHud", 1267, 1241, 951, 645, 316, 242); break;
            case "hud_gear": sprite = Slice("RacingHud", 1267, 1241, 31, 901, 281, 283); break;
            case "hud_medal": sprite = Slice("RacingHud", 1267, 1241, 348, 898, 255, 303); break;
            case "hud_checkpoint": sprite = Slice("RacingHud", 1267, 1241, 628, 897, 291, 303); break;
            case "hud_finish": sprite = Slice("RacingHud", 1267, 1241, 952, 901, 301, 284); break;
            case "popup_drift": sprite = Slice("PopupRewards", 1774, 887, 77, 12, 764, 220); break;
            case "popup_chain": sprite = Slice("PopupRewards", 1774, 887, 947, 40, 808, 183); break;
            case "popup_near_miss": sprite = Slice("PopupRewards", 1774, 887, 19, 260, 826, 181); break;
            case "popup_edge_drift": sprite = Slice("PopupRewards", 1774, 887, 900, 242, 860, 196); break;
            case "popup_refuel": sprite = Slice("PopupRewards", 1774, 887, 55, 466, 790, 200); break;
            case "popup_nitro": sprite = Slice("PopupRewards", 1774, 887, 914, 468, 840, 196); break;
            case "popup_mission_ready": sprite = Slice("PopupRewards", 1774, 887, 16, 717, 843, 155); break;
            case "popup_new_record": sprite = Slice("PopupRewards", 1774, 887, 894, 703, 870, 162); break;
            case "popup_drift_lost": sprite = Slice("PopupWarnings", 1774, 887, 22, 28, 854, 183); break;
            case "popup_chain_broken": sprite = Slice("PopupWarnings", 1774, 887, 887, 26, 876, 186); break;
            case "popup_police_alert": sprite = Slice("PopupWarnings", 1774, 887, 1, 251, 886, 179); break;
            case "popup_low_fuel": sprite = Slice("PopupWarnings", 1774, 887, 914, 247, 811, 185); break;
            case "popup_crash": sprite = Slice("PopupWarnings", 1774, 887, 51, 458, 767, 196); break;
            case "popup_wrecked": sprite = Slice("PopupWarnings", 1774, 887, 909, 456, 840, 199); break;
            case "popup_caught": sprite = Slice("PopupWarnings", 1774, 887, 25, 692, 827, 183); break;
            case "popup_out_of_fuel": sprite = Slice("PopupWarnings", 1774, 887, 907, 690, 851, 185); break;
            case "popup_go": sprite = Slice("PopupEvents", 1536, 1024, 0, 100, 510, 226); break;
            case "popup_level_up": sprite = Slice("PopupEvents", 1536, 1024, 510, 22, 496, 293); break;
            case "popup_safe_exit": sprite = Slice("PopupEvents", 1536, 1024, 1007, 46, 527, 266); break;
            case "popup_car_unlocked": sprite = Slice("PopupEvents", 1536, 1024, 2, 372, 506, 269); break;
            case "popup_run_over": sprite = Slice("PopupEvents", 1536, 1024, 508, 370, 497, 266); break;
            case "popup_continue": sprite = Slice("PopupEvents", 1536, 1024, 1005, 357, 531, 280); break;
            case "popup_reward_ready": sprite = Slice("PopupEvents", 1536, 1024, 5, 697, 500, 273); break;
            case "popup_best_score": sprite = Slice("PopupEvents", 1536, 1024, 505, 689, 495, 282); break;
            case "popup_paused": sprite = Slice("PopupEvents", 1536, 1024, 1000, 709, 535, 231); break;
            case "popup_taxi_hit": sprite = Slice("PopupTrafficRewards", 1536, 1024, 32, 46, 736, 291); break;
            case "popup_rpm_loss": sprite = Slice("PopupTrafficRewards", 1536, 1024, 768, 14, 755, 323); break;
            case "popup_pothole": sprite = Slice("PopupTrafficRewards", 1536, 1024, 11, 375, 754, 286); break;
            case "popup_intercept": sprite = Slice("PopupTrafficRewards", 1536, 1024, 765, 374, 761, 272); break;
            case "popup_reward_claimed": sprite = Slice("PopupTrafficRewards", 1536, 1024, 16, 693, 734, 310); break;
            case "popup_ad_reward": sprite = Slice("PopupTrafficRewards", 1536, 1024, 750, 701, 775, 271); break;
            default: return null;
        }
        Cache[name] = sprite;
        return sprite;
    }

    // Nine-slice the original atlas panel rather than stretching metal corners.
    public static Sprite GetPanel(string name)
    {
        string key = name + "_panel";
        if (Cache.TryGetValue(key, out Sprite cached)) return cached;
        Sprite source = Get(name);
        if (source == null) return null;
        Rect rect = source.rect;
        float border = Mathf.Min(42f, Mathf.Min(rect.width, rect.height) * 0.3f);
        Sprite panel = Sprite.Create(source.texture, rect, new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        Cache[key] = panel;
        return panel;
    }

    private static Sprite Slice(string atlas, float sourceWidth, float sourceHeight,
        float x, float y, float width, float height)
    {
        if (!Textures.TryGetValue(atlas, out Texture2D texture))
        {
            texture = Resources.Load<Texture2D>("UiArt/" + atlas);
            Textures[atlas] = texture;
        }
        if (texture == null) return null;
        float sx = texture.width / sourceWidth, sy = texture.height / sourceHeight;
        return Sprite.Create(texture, new Rect(x * sx, (sourceHeight - y - height) * sy,
            width * sx, height * sy), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }
}
