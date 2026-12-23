using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NetBuilder.EditorTools
{
    /// <summary>Membuat aplikasi Windows (.exe) yang bisa dibagikan ke siswa, di folder Build/ di samping folder Assets.</summary>
    static class BuildMenu
    {
        [MenuItem("NetBuilder/Build Aplikasi Windows (.exe)")]
        static void BuildWindows()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("NetBuilder", "Belum ada scene di Build Settings. Jalankan dulu NetBuilder > Bangun Gedung (Lorong + Semua Lab).", "OK");
                return;
            }
            // Nama produk sengaja tidak diubah: PlayerPrefs (progres lab) tersimpan per nama produk.
            var exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "NetBuilder Simulator.exe"));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result == BuildResult.Succeeded)
            {
                // .exe saja tidak bisa jalan; yang dikirim harus seluruh isi folder Build, jadi langsung dibungkus ZIP.
                var dir = Path.GetDirectoryName(exe);
                var zip = Path.Combine(dir, "..", "NetBuilder Simulator.zip");
                if (File.Exists(zip)) File.Delete(zip);
                using (var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
                    foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        var rel = file.Substring(dir.Length + 1); // GetRelativePath tidak ada di profil .NET Framework editor
                        if (rel.Contains("DontShipItWithYourGame")) continue; // simbol debug, bukan bagian game
                        System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(archive, file, Path.Combine("NetBuilder Simulator", rel).Replace('\\', '/'));
                    }
                EditorUtility.RevealInFinder(Path.GetFullPath(zip));
                EditorUtility.DisplayDialog("NetBuilder", "Build selesai. Kirim file \"NetBuilder Simulator.zip\" (bukan .exe saja).\n" +
                    "Penerima harus klik kanan > Extract All dulu, lalu jalankan NetBuilder Simulator.exe dari folder hasil ekstrak.", "OK");
            }
            else
                EditorUtility.DisplayDialog("NetBuilder", $"Build gagal ({report.summary.result}). Lihat Console untuk detailnya.", "OK");
        }
    }
}
