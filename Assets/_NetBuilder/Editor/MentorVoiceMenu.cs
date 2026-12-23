using System.IO;
using System.Linq;
using NetBuilder.Audio;
using NetBuilder.Data;
using NetBuilder.Game;
using NetBuilder.Gameplay;
using UnityEditor;
using UnityEngine;

namespace NetBuilder.EditorTools
{
    /// <summary>
    /// Menulis semua kalimat Pak Arif (prolog, epilog, dan dialog di tiap tahap progres) ke daftar
    /// "kunci&lt;TAB&gt;teks" yang dibaca Tools/buat_suara_pak_arif.py untuk membuat file suaranya.
    /// </summary>
    static class MentorVoiceMenu
    {
        internal const string ListPath = LabGreyboxBuilder.Root + "/Audio/daftar_ucapan_pak_arif.txt";

        /// <summary>Untuk menguji adegan penutup: epilog diputar lagi begitu semua ruangan selesai dan pemain di luar lab.</summary>
        [MenuItem("NetBuilder/Putar Ulang Epilog (uji)")]
        static void ReplayEpilogue()
        {
            GameProgress.EpilogueSeen = false;
            PlayerPrefs.Save();
            Debug.Log(GameProgress.AllCompleted
                ? "[NetBuilder] Epilog akan diputar lagi saat Play (pemain mulai di lobi)."
                : "[NetBuilder] Epilog ditandai belum dilihat; ia baru diputar setelah kedelapan ruangan selesai.");
        }

        /// <summary>Untuk menguji ruangan terakhir dan adegan penutup tanpa mengulang Lab 1–7.</summary>
        [MenuItem("NetBuilder/Uji: Selesaikan Lab 1-7")]
        static void CompleteAllButLast()
        {
            for (int lab = 1; lab < GameProgress.LabCount; lab++) GameProgress.Complete(lab);
            GameProgress.PrologueSeen = true;
            GameProgress.EpilogueSeen = false;
            PlayerPrefs.Save();
            Debug.Log($"[NetBuilder] Lab 1–{GameProgress.LabCount - 1} ditandai selesai. Tekan Play, kerjakan Lab {GameProgress.LabCount}, lalu keluar dari pintunya.");
        }

        [MenuItem("NetBuilder/Tulis Daftar Ucapan Pak Arif")]
        static void Write()
        {
            var levels = AssetDatabase.FindAssets("t:LevelDefinition")
                .Select(g => AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(l => l != null).OrderBy(l => l.number).ToArray();
            // Ruangan dibuka berurutan, jadi setelah "done" ruangan selesai, ruangan berikutnya selalu nomor done + 1.
            var dialogs = Enumerable.Range(0, levels.Length + 1)
                .SelectMany(done => PakArif.Dialog(done < levels.Length ? levels[done] : null, done));
            var lines = StoryText.Prologue().Concat(StoryText.Epilogue()).Concat(dialogs)
                .Where(l => l.Speaker == StoryText.Mentor)
                .Select(l => l.Text).Distinct()
                .Select(t => $"{MentorVoice.Key(t)}\t{MentorVoice.Plain(t)}").ToArray();
            File.WriteAllLines(ListPath, lines);
            AssetDatabase.ImportAsset(ListPath);
            Debug.Log($"[NetBuilder] {lines.Length} kalimat Pak Arif ditulis ke {ListPath}. Jalankan Tools/buat_suara_pak_arif.py untuk membuat suaranya.");
        }
    }
}
