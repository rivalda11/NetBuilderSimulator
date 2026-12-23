using NetBuilder.Game;
using TMPro;
using UnityEngine;

namespace NetBuilder.UI
{
    /// <summary>
    /// Bintang sebagai rich text TMP. Font LiberationSans tidak punya glyph ★, jadi bintang digambar dari sprite asset
    /// "Bintang" (dibuat installer di Resources/Sprite Assets); tanpa asset itu dipakai ● dan ○.
    /// </summary>
    public static class StarText
    {
        const string On = "#FACC15", Off = "#475569";
        static int hasSprite = -1;

        static bool HasSprite
        {
            get
            {
                if (hasSprite < 0) hasSprite = Resources.Load<TMP_SpriteAsset>("Sprite Assets/Bintang") != null ? 1 : 0;
                return hasSprite == 1;
            }
        }

        public static string Icon(bool earned) => HasSprite
            ? $"<sprite=\"Bintang\" index=0 color={(earned ? On : Off)}>"
            : $"<color={(earned ? On : Off)}>{(earned ? "●" : "○")}</color>";

        /// <summary>Deretan bintang, misalnya 2 dari 3 = ★★☆.</summary>
        public static string Row(int earned, int max = GameProgress.MaxStars)
        {
            var s = "";
            for (int i = 0; i < max; i++) s += Icon(i < earned);
            return s;
        }
    }
}
