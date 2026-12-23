using UnityEngine;

namespace NetBuilder.Game
{
    /// <summary>Pengaturan pemain (volume, sensitivitas, kualitas grafis), disimpan di PlayerPrefs.</summary>
    public static class GameSettings
    {
        public static float Volume
        {
            get => PlayerPrefs.GetFloat("nb_volume", 0.8f);
            set
            {
                PlayerPrefs.SetFloat("nb_volume", value);
                AudioListener.volume = value;
            }
        }

        /// <summary>Pengali sensitivitas mouse, 0,25–2.</summary>
        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat("nb_sensitivity", 1f);
            set => PlayerPrefs.SetFloat("nb_sensitivity", value);
        }

        /// <summary>Indeks level di Project Settings > Quality: 0 Rendah, 1 Sedang, 2 Tinggi (HD) — dibuat oleh menu Bangun Gedung.</summary>
        public static int GraphicsLevel
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("nb_graphics", 2), 0, QualitySettings.names.Length - 1);
            set
            {
                PlayerPrefs.SetInt("nb_graphics", value);
                QualitySettings.SetQualityLevel(GraphicsLevel, true);
            }
        }

        public static string GraphicsName => QualitySettings.names[GraphicsLevel];

        // Unity sendiri mengingat status layar penuh antar sesi.
        public static bool Fullscreen
        {
            get => Screen.fullScreen;
            set => Screen.fullScreen = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplySaved()
        {
            AudioListener.volume = Volume;
            QualitySettings.SetQualityLevel(GraphicsLevel, true);
        }
    }
}
