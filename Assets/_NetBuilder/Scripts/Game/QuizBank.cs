using System;
using System.Collections.Generic;
using System.Linq;

namespace NetBuilder.Game
{
    /// <summary>Satu soal pilihan ganda. Di data, jawaban benar selalu Options[0]; urutannya diacak saat ditampilkan.</summary>
    public sealed class QuizQuestion
    {
        public readonly string Text;
        public readonly string[] Options;
        public readonly string Why;

        public QuizQuestion(string text, string why, params string[] options)
        {
            Text = text;
            Why = why;
            Options = options;
        }
    }

    /// <summary>Kuis singkat setelah lab selesai: 3 soal acak dari 4 soal per lab.</summary>
    public static class QuizBank
    {
        public const int PerLab = 3;

        static QuizQuestion Q(string text, string why, params string[] options) => new QuizQuestion(text, why, options);

        static readonly QuizQuestion[][] Bank =
        {
            new[] // Lab 1 · Bus
            {
                Q("Pada topologi Bus, semua komputer terhubung ke…", "Bus memakai satu kabel utama (backbone) yang dipakai bersama.",
                    "Satu kabel utama (backbone)", "Sebuah switch pusat", "Setiap komputer lain secara langsung", "Dua komputer di sebelahnya"),
                Q("Apa fungsi terminator di ujung kabel backbone?", "Tanpa terminator, sinyal memantul balik dan mengacaukan data.",
                    "Menyerap sinyal agar tidak memantul balik", "Mempercepat koneksi internet", "Memberi alamat IP ke komputer", "Menghubungkan dua jaringan berbeda"),
                Q("Apa yang terjadi jika kabel backbone Bus putus?", "Backbone adalah satu-satunya jalur, jadi semua komputer ikut terganggu.",
                    "Seluruh jaringan terganggu", "Hanya satu PC yang terputus", "Data otomatis lewat jalur cadangan", "Tidak ada pengaruh"),
                Q("Kelebihan utama topologi Bus adalah…", "Bus hanya butuh satu kabel utama, jadi hemat dan murah.",
                    "Kabelnya sedikit dan murah", "Paling tahan gangguan", "Paling mudah mencari kerusakan", "Kecepatan tidak terpengaruh jumlah PC"),
            },
            new[] // Lab 2 · Ring
            {
                Q("Pada topologi Ring, setiap komputer terhubung ke…", "Setiap komputer tersambung ke kiri dan kanannya sehingga membentuk lingkaran.",
                    "Dua komputer di sebelahnya, membentuk lingkaran", "Satu switch pusat", "Semua komputer lain", "Satu kabel backbone"),
                Q("Bagaimana data mengalir pada topologi Ring?", "Data berpindah dari satu komputer ke komputer berikutnya sampai tiba di tujuan.",
                    "Berputar dari satu komputer ke komputer berikutnya", "Langsung ke semua komputer sekaligus", "Selalu lewat switch", "Secara acak"),
                Q("Kelemahan Ring satu arah adalah…", "Satu kabel putus memotong lingkaran sehingga data tidak bisa berputar.",
                    "Satu kabel putus bisa memutus seluruh lingkaran", "Butuh kabel paling banyak", "Wajib memakai router", "Tidak bisa lebih dari 3 PC"),
                Q("Berapa kabel yang dibutuhkan Ring dengan 5 komputer?", "Pada Ring, jumlah kabel sama dengan jumlah komputer.",
                    "5", "4", "6", "10"),
            },
            new[] // Lab 3 · Star
            {
                Q("Pada topologi Star, semua komputer terhubung ke…", "Star memakai satu perangkat pusat, biasanya switch.",
                    "Satu perangkat pusat (switch)", "Satu kabel backbone", "Dua komputer di sebelahnya", "Semua komputer lain"),
                Q("Jika satu kabel PC pada Star putus, maka…", "Setiap PC punya kabel sendiri ke switch, jadi PC lain tidak terpengaruh.",
                    "Hanya PC itu yang terputus", "Seluruh jaringan mati", "Switch langsung rusak", "Semua PC harus diatur ulang"),
                Q("Titik lemah utama topologi Star adalah…", "Semua lalu lintas lewat switch; kalau switch mati, semua PC terputus.",
                    "Switch pusat: jika mati, semua terputus", "Terminator di ujung kabel", "Kabel backbone", "Data harus berputar satu arah"),
                Q("Topologi yang paling banyak dipakai di lab komputer sekolah adalah…", "Star mudah dipasang, dirawat, dan dicari kerusakannya.",
                    "Star", "Bus", "Ring", "Full mesh"),
            },
            new[] // Lab 4 · Mesh
            {
                Q("Pada full mesh, setiap perangkat terhubung…", "Full mesh menyambungkan setiap perangkat langsung ke semua perangkat lain.",
                    "Langsung ke semua perangkat lain", "Hanya ke switch pusat", "Ke dua perangkat di sebelahnya", "Ke satu kabel utama"),
                Q("Berapa kabel untuk full mesh 4 perangkat?", "Rumusnya n × (n - 1) / 2 = 4 × 3 / 2 = 6 kabel.",
                    "6", "4", "8", "12"),
                Q("Kelebihan utama Mesh adalah…", "Banyak jalur cadangan: jika satu kabel putus, data lewat jalur lain.",
                    "Banyak jalur cadangan, sangat andal", "Paling murah", "Kabelnya paling sedikit", "Tidak perlu kartu jaringan"),
                Q("Kelemahan Mesh adalah…", "Setiap tambahan perangkat menambah banyak kabel dan port, jadi mahal.",
                    "Butuh banyak kabel dan port, jadi mahal", "Satu kabel putus mematikan semua", "Tidak bisa dipakai untuk server", "Data harus berputar satu arah"),
            },
            new[] // Lab 5 · Hybrid
            {
                Q("Topologi Hybrid adalah…", "Hybrid menggabungkan dua topologi atau lebih dalam satu jaringan.",
                    "Gabungan dua atau lebih topologi", "Topologi tanpa kabel", "Ring dua arah", "Star dengan satu PC"),
                Q("Beberapa Star yang switch-nya disambung satu kabel utama disebut gabungan…", "Kelompok Star disambung backbone: gabungan Star dan Bus (star-bus).",
                    "Star dan Bus", "Ring dan Mesh", "Mesh dan Star", "Bus dan Ring"),
                Q("Mengapa gedung besar sering memakai Hybrid?", "Tiap ruangan atau lantai bisa memakai topologi yang paling cocok.",
                    "Bisa disesuaikan dengan kebutuhan tiap ruangan", "Karena paling murah", "Karena tidak butuh switch", "Karena hanya bisa 2 PC"),
                Q("Jika kabel penghubung antar-switch pada Hybrid putus, maka…", "PC di switch yang sama tetap tersambung, tapi tidak bisa ke switch lain.",
                    "PC di switch berbeda tidak bisa saling terhubung", "Semua PC rusak", "Tidak ada pengaruh sama sekali", "IP berubah otomatis"),
            },
            new[] // Lab 6 · IP & subnet mask
            {
                Q("Agar dua PC bisa saling ping tanpa router, keduanya harus…", "Tanpa router, PC hanya bisa menjangkau PC dengan network ID yang sama.",
                    "Berada di network yang sama", "Memakai IP yang persis sama", "Memakai gateway berbeda", "Memakai subnet mask berbeda"),
                Q("Subnet mask 255.255.255.0 sama dengan prefix…", "255.255.255.0 berarti 24 bit pertama adalah bagian network: /24.",
                    "/24", "/16", "/8", "/32"),
                Q("Mengapa dua PC tidak boleh memakai IP yang sama?", "IP yang sama membuat konflik: jaringan bingung data harus dikirim ke PC mana.",
                    "Terjadi konflik IP, data salah alamat", "Membuat internet lebih cepat", "Boleh saja, tidak masalah", "Agar switch tahu mana server"),
                Q("Dengan mask /24, PC 192.168.10.5 satu network dengan…", "Pada /24, tiga oktet pertama (192.168.10) harus sama.",
                    "192.168.10.20", "192.168.11.5", "192.168.20.5", "10.168.10.5"),
            },
            new[] // Lab 7 · Router & gateway
            {
                Q("Default gateway pada PC diisi dengan…", "Gateway adalah IP interface router yang ada di jaringan PC itu.",
                    "IP interface router di jaringan PC itu", "IP PC lain", "Subnet mask", "IP switch"),
                Q("Perangkat yang menghubungkan dua network berbeda adalah…", "Switch hanya menyambung PC dalam satu network; router menyambung antar-network.",
                    "Router", "Switch", "Hub", "Kabel UTP"),
                Q("PC 192.168.10.2/24 ping ke 192.168.20.2/24. Paket dikirim ke…", "Tujuan beda network, jadi paket diserahkan ke default gateway (router).",
                    "Default gateway (router) dulu", "Langsung ke PC tujuan lewat switch", "Dibuang karena beda network", "Ke semua PC sekaligus"),
                Q("Interface router di Jaringan 192.168.10.0/24 biasanya memakai IP…", "Gateway biasanya host pertama (.1); .255 adalah alamat broadcast.",
                    "192.168.10.1", "192.168.20.1", "192.168.10.255", "255.255.255.0"),
            },
            new[] // Lab 8 · Subnetting
            {
                Q("192.168.30.0/24 dibagi dua subnet sama besar. Prefix barunya…", "Meminjam 1 bit host membagi jaringan jadi 2: /24 menjadi /25.",
                    "/25", "/23", "/26", "/24"),
                Q("Subnet mask untuk /25 adalah…", "25 bit network: oktet terakhir 10000000 = 128.",
                    "255.255.255.128", "255.255.255.0", "255.255.255.192", "255.255.0.0"),
                Q("Rentang host valid pada 192.168.30.0/25 adalah…", ".0 adalah alamat network dan .127 broadcast, jadi host .1 sampai .126.",
                    "192.168.30.1 – 192.168.30.126", "192.168.30.0 – 192.168.30.127", "192.168.30.128 – 192.168.30.254", "192.168.30.1 – 192.168.30.254"),
                Q("Berapa host yang bisa dipakai pada satu subnet /25?", "7 bit host: 2^7 - 2 = 126 (dikurangi alamat network dan broadcast).",
                    "126", "128", "254", "64"),
            },
        };

        /// <summary>Soal kuis untuk satu lab: PerLab soal acak dari bank lab itu.</summary>
        public static List<QuizQuestion> For(int lab, Random rng)
        {
            var pool = Bank[(lab - 1) % Bank.Length];
            return pool.OrderBy(_ => rng.Next()).Take(PerLab).ToList();
        }

        /// <summary>Self-check data (dipanggil installer editor): setiap lab punya cukup soal dan 4 pilihan berbeda.</summary>
        public static string Validate()
        {
            for (int i = 0; i < Bank.Length; i++)
                foreach (var q in Bank[i])
                    if (q.Options.Length != 4 || q.Options.Distinct().Count() != 4)
                        return $"Lab {i + 1}: soal \"{q.Text}\" harus punya 4 pilihan berbeda.";
            if (Bank.Length != GameProgress.LabCount) return $"Bank kuis punya {Bank.Length} lab, padahal LabCount = {GameProgress.LabCount}.";
            return Bank.Any(b => b.Length < PerLab) ? $"Setiap lab butuh minimal {PerLab} soal." : null;
        }
    }
}
