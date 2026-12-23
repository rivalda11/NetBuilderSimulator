using UnityEngine;

namespace NetBuilder.Game
{
    /// <summary>Lab yang sudah selesai, disimpan di PlayerPrefs sebagai bitmask (bit 0 = Lab 1).</summary>
    public static class GameProgress
    {
        const string Key = "netbuilder_progress_v1"; // sama dengan kunci localStorage di prototype HTML

        public const int LabCount = 8; // Lab 1–5 topologi, Lab 6 IP address & subnet mask, Lab 7 router & gateway, Lab 8 subnetting

        static int Mask => PlayerPrefs.GetInt(Key, 0);

        public static bool AnyCompleted => Mask != 0;
        public static bool IsCompleted(int lab) => (Mask & (1 << (lab - 1))) != 0;
        public static bool IsUnlocked(int lab) => lab == 1 || IsCompleted(lab - 1);

        public static int CompletedCount
        {
            get
            {
                int n = 0;
                for (int lab = 1; lab <= LabCount; lab++) if (IsCompleted(lab)) n++;
                return n;
            }
        }

        public static void Complete(int lab)
        {
            PlayerPrefs.SetInt(Key, Mask | (1 << (lab - 1)));
            PlayerPrefs.Save();
        }

        public static bool AllCompleted => CompletedCount == LabCount;

        /// <summary>Prolog/epilog cukup tampil sekali; ikut terhapus saat progres diatur ulang.</summary>
        public static bool PrologueSeen
        {
            get => PlayerPrefs.GetInt("nb_prologue_seen", 0) == 1;
            set => PlayerPrefs.SetInt("nb_prologue_seen", value ? 1 : 0);
        }

        public static bool EpilogueSeen
        {
            get => PlayerPrefs.GetInt("nb_epilogue_seen", 0) == 1;
            set => PlayerPrefs.SetInt("nb_epilogue_seen", value ? 1 : 0);
        }

        // Selesai, tanpa petunjuk (H), kuis 3/3, tepat waktu.
        public const int MaxStars = 4;

        /// <summary>
        /// Hari menuju ANBK: prolog Senin, ANBK Senin berikutnya (H-7). Satu ruangan selesai = satu hari;
        /// ruangan ke-8 dikerjakan pada hari H.
        /// </summary>
        public static int DaysToAnbk => DaysToAnbkAt(CompletedCount);

        public static int DaysToAnbkAt(int completed) => Mathf.Max(0, LabCount - 1 - completed);

        public static string AnbkDay => AllCompleted ? "ANBK SIAP" : DaysToAnbk > 0 ? $"ANBK H-{DaysToAnbk}" : "HARI H ANBK!";

        /// <summary>Bintang terbaik sebuah lab; lab yang selesai sebelum ada sistem bintang dihitung 1.</summary>
        public static int Stars(int lab) => Mathf.Max(PlayerPrefs.GetInt($"nb_stars_{lab}", 0), IsCompleted(lab) ? 1 : 0);

        public static int TotalStars
        {
            get
            {
                int n = 0;
                for (int lab = 1; lab <= LabCount; lab++) n += Stars(lab);
                return n;
            }
        }

        /// <summary>Menyimpan bintang hanya jika lebih banyak dari rekor sebelumnya.</summary>
        public static void SaveStars(int lab, int stars)
        {
            if (stars <= Stars(lab)) return;
            PlayerPrefs.SetInt($"nb_stars_{lab}", Mathf.Clamp(stars, 0, MaxStars));
            PlayerPrefs.Save();
        }

        public static void Reset()
        {
            for (int lab = 1; lab <= LabCount; lab++) PlayerPrefs.DeleteKey($"nb_stars_{lab}");
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey("nb_prologue_seen");
            PlayerPrefs.DeleteKey("nb_epilogue_seen");
            PlayerPrefs.Save();
        }
    }
}
