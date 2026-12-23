using System;
using NetBuilder.Core;
using UnityEngine;

namespace NetBuilder.Data
{
    /// <summary>Data satu misi topologi. Isi awal diporting dari objek LEVELS di prototype HTML.</summary>
    [CreateAssetMenu(menuName = "NetBuilder/Level", fileName = "Level")]
    public class LevelDefinition : ScriptableObject
    {
        [Serializable]
        public class Slot
        {
            public string id;
            public NodeType type;
            public string label;
            public int ports = 1;
            public string ip;
            public string mask = "255.255.255.0";
            [Tooltip("Default gateway awal PC (lab router). Kosong = belum diatur.")]
            public string gateway;
            [Tooltip("Hanya untuk Router: interface dan perangkat yang dicolok ke masing-masing.")]
            public RouterPort[] interfaces = new RouterPort[0];
            [Tooltip("Posisi di permukaan meja instalasi (meter): x = kiri-kanan, y = belakang(−)/depan(+).")]
            public Vector2 position;
        }

        [Serializable]
        public class RouterPort
        {
            public string name;
            [Tooltip("Id slot perangkat yang tersambung kabel ke interface ini.")]
            public string neighbor;
            public string ip;
            public string mask = "255.255.255.0";
            [Tooltip("Subnet yang benar untuk sisi interface ini, misalnya 192.168.30.128/25 (dipakai petunjuk & penilaian).")]
            public string network;
        }

        public int number;
        public string title;
        [Tooltip("Judul besar di pintu, papan tulis, dan HUD, misalnya \"TOPOLOGI BUS\".")]
        public string heading;
        [Tooltip("Nama ruangan dalam cerita, misalnya \"PERPUSTAKAAN\" (papan nama pintu).")]
        public string room;
        public TopologyType topology;
        [Tooltip("Perangkat dan kabel sudah terpasang sejak awal (lab fokus ke konfigurasi, bukan perakitan).")]
        public bool prebuilt;
        [Tooltip("Pemain mengatur IP address & subnet mask setiap PC sendiri.")]
        public bool editableIp;
        [Tooltip("Jaringan yang wajib dipakai pada lab IP, misalnya 192.168.10.0/24.")]
        public string network;
        [TextArea(2, 4)] public string brief;
        public string concept;
        [Tooltip("Ringkasan singkat yang tertulis langsung di papan tulis lab (rich text).")]
        [TextArea(4, 10)] public string board;
        [Tooltip("Penjelasan lengkap saat papan tulis dibidik + E (rich text TextMeshPro).")]
        [TextArea(6, 20)] public string material;
        [Tooltip("Satu kalimat inti yang ditampilkan di layar hasil.")]
        [TextArea(1, 3)] public string summary;
        [Tooltip("Sambungan contoh untuk diagram materi, format \"idA-idB\".")]
        public string[] diagram = new string[0];
        public int budget = 1500000;
        public int cableQuota = 120;
        [Tooltip("Jumlah kabel UTP di gudang = jumlah koneksi yang harus dibuat.")]
        public int cables;
        public bool faultRequired;
        public Slot[] slots = new Slot[0];
        public Vector2[] terminatorSlots = new Vector2[0];
    }
}
