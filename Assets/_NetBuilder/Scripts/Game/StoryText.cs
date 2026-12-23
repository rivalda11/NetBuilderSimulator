using System.Collections.Generic;

namespace NetBuilder.Game
{
    /// <summary>Sudut kamera tiap baris cerita; posisinya dihitung dari gedung saat game berjalan.</summary>
    public enum Shot { Keep, Outside, Corridor, Server, Lobby, Lab, Certificate, Exam, Walk }

    public readonly struct StoryLine
    {
        public readonly Shot Shot;
        public readonly string Speaker; // kosong = narator
        public readonly string Text;

        public StoryLine(Shot shot, string speaker, string text)
        {
            Shot = shot;
            Speaker = speaker;
            Text = text;
        }
    }

    /// <summary>Naskah cerita "Darurat ANBK": prolog, epilog, dan kasus tiap ruangan.</summary>
    public static class StoryText
    {
        public const string Mentor = "Pak Arif";

        public static List<StoryLine> Prologue() => new List<StoryLine>
        {
            new StoryLine(Shot.Outside, "", "Senin pagi di SMK Nusantara. Tinggal satu minggu lagi menuju ANBK, Asesmen Nasional Berbasis Komputer."),
            new StoryLine(Shot.Server, "", "Tapi pagi ini ada kabar buruk: jaringan sekolah lumpuh total. Kabel dicabut saat renovasi, IP berantakan, dan router belum diatur."),
            new StoryLine(Shot.Lobby, Mentor, "Ah, akhirnya kamu datang! Saya Pak Arif, Kepala Lab TKJ. Kamu siswa TKJ, kan? Bapak butuh bantuanmu."),
            new StoryLine(Shot.Lobby, Mentor, "Ada delapan ruangan yang jaringannya harus dipulihkan, satu ruangan per hari. Setiap ruangan yang beres akan membuka ruangan berikutnya."),
            new StoryLine(Shot.Corridor, Mentor, "Mulai dari Lab Komputer Lama, pintu pertama di lorong. Baca papan tulis di tiap ruangan, dan tekan H kalau kamu bingung. Ingat, tiap ruangan punya batas waktu: selesaikan sebelum bel berbunyi!"),
            new StoryLine(Shot.Corridor, "", "Misi dimulai! Pulihkan kedelapan ruangan sebelum ANBK hari Senin. Kalau lupa tugasnya, temui Pak Arif di lobi."),
        };

        /// <summary>
        /// Diputar saat pemain keluar dari ruangan terakhir: hari ANBK, siswa ujian di semua lab, Pak Arif berjalan
        /// menghampiri, sertifikat, lalu bocoran misi berikutnya (Wi-Fi sekolah).
        /// </summary>
        public static List<StoryLine> Epilogue() => new List<StoryLine>
        {
            new StoryLine(Shot.Outside, "", "Senin pagi. Hari ANBK akhirnya tiba di SMK Nusantara."),
            new StoryLine(Shot.Exam, "", "Di setiap ruangan, siswa kelas XII mengerjakan ANBK dengan tenang. Tidak ada satu pun komputer yang terputus."),
            new StoryLine(Shot.Lab, "", "Ping berhasil di setiap ruangan. ANBK berjalan lancar tanpa satu pun gangguan jaringan."),
            new StoryLine(Shot.Walk, Mentor, "Luar biasa! Kamu memulihkan delapan ruangan: bus, ring, star, mesh, hybrid, IP address, router, sampai subnetting."),
            new StoryLine(Shot.Keep, Mentor, "Sekolah bangga punya teknisi muda sepertimu. Ini untukmu."),
            new StoryLine(Shot.Certificate, "", "Pak Arif menyerahkan Sertifikat Teknisi Jaringan SMK Nusantara."),
            new StoryLine(Shot.Walk, Mentor, "Oh iya, satu lagi! Kepala sekolah baru saja memberi kabar: seluruh sekolah akan dipasangi Wi-Fi."),
            new StoryLine(Shot.Keep, Mentor, "Kita perlu memasang access point, mengatur SSID, dan mengamankan jaringan nirkabelnya. Bapak harap kamu siap membantu lagi!"),
            new StoryLine(Shot.Outside, "", "Misi berikutnya: Wi-Fi SMK Nusantara. Bersambung di NetBuilder Simulator berikutnya!"),
            new StoryLine(Shot.Keep, "", "Terima kasih sudah bermain NetBuilder Simulator! Semua ruangan tetap terbuka untuk berlatih."),
        };

        /// <summary>Kasus tiap ruangan (kartu kasus di pintu dan dialog Pak Arif), urut Lab 1–8.</summary>
        public static readonly string[] Cases =
        {
            "Lab lama ini dulu memakai satu kabel backbone, tapi semua kabelnya dicabut saat renovasi. Pasang lagi topologi Bus lengkap dengan terminator agar 4 PC bisa dipakai latihan ANBK.",
            "Guru-guru tidak bisa mengunggah soal ujian. Sambungkan 4 PC Ruang Guru menjadi lingkaran (Ring) sehingga setiap PC punya dua tetangga.",
            "Tiga PC katalog perpustakaan terputus. Hubungkan semuanya ke satu switch (Star) supaya mudah dirawat dan satu kabel putus tidak mengganggu PC lain.",
            "Server ujian tidak boleh mati! Hubungkan 4 PC server saling-silang (Mesh) supaya jaringan tetap hidup walau satu kabel putus.",
            "Tata Usaha punya PC lama yang tersusun ring dan PC baru di switch. Gabungkan keduanya menjadi topologi Hybrid.",
            "Kabel Lab ANBK A sudah tersambung, tapi PC belum bisa saling ping: ada IP yang kosong dan ada yang salah jaringan.",
            "Lab ANBK B terbagi dua jaringan yang dihubungkan router. Router belum dikonfigurasi dan ada default gateway yang salah.",
            "Gedung baru hanya mendapat satu blok 192.168.30.0/24, padahal ada dua kelompok PC. Bagi menjadi dua subnet /25 lalu perbaiki konfigurasinya.",
        };
    }
}
