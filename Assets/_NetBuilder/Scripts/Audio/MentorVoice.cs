using System.Text.RegularExpressions;
using UnityEngine;

namespace NetBuilder.Audio
{
    /// <summary>
    /// Suara Pak Arif: satu file audio per kalimat di Resources/Suara Pak Arif, bernama sidik jari (hash) teks kalimatnya.
    /// Kalimat yang berubah otomatis tidak bersuara sampai filenya dibuat ulang (menu NetBuilder > Tulis Daftar Ucapan Pak Arif,
    /// lalu Tools/buat_suara_pak_arif.py).
    /// </summary>
    public static class MentorVoice
    {
        public const string Folder = "Suara Pak Arif";

        /// <summary>FNV-1a 32-bit: stabil di semua platform (string.GetHashCode tidak).</summary>
        public static string Key(string text)
        {
            uint h = 2166136261;
            foreach (char c in text)
            {
                h ^= c;
                h *= 16777619;
            }
            return h.ToString("x8");
        }

        /// <summary>Teks tanpa tag rich text (&lt;b&gt;, &lt;color&gt;) untuk dibacakan.</summary>
        public static string Plain(string text) => Regex.Replace(text, "<.*?>", "");

        public static AudioClip Load(string text) => Resources.Load<AudioClip>($"{Folder}/{Key(text)}");
    }
}
