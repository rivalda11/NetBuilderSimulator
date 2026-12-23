using NetBuilder.Game;
using NetBuilder.UI;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>
    /// Menentukan lab mana yang sedang dimasuki pemain. Lab itu yang mengisi HUD;
    /// di lorong, HUD menunjukkan lab berikutnya yang harus dikerjakan.
    /// </summary>
    public class Building : MonoBehaviour
    {
        [SerializeField] HUD hud;
        [SerializeField] LevelSession[] labs;

        Transform player;
        LevelSession current;
        bool started, newsShown;

        /// <summary>Pemain sedang di dalam salah satu ruangan lab (bukan lorong/lobi).</summary>
        public static bool PlayerInLab { get; private set; }

        void Start() => player = GameObject.FindWithTag("Player").transform;

        void OnDestroy() => PlayerInLab = false;

        void Update()
        {
            LevelSession inside = null;
            foreach (var lab in labs)
                if (lab.Contains(player.position)) inside = lab;
            PlayerInLab = inside != null;

            // Teks lorong diperbarui juga setelah bicara dengan Pak Arif (kabar baru sudah didengar).
            if (started && inside == current && (inside != null || newsShown == PakArif.HasNews)) return;
            started = true;
            current = inside;
            foreach (var lab in labs) lab.SetActive(lab == inside);
            if (inside == null) ShowCorridor();
        }

        void ShowCorridor()
        {
            LevelSession next = null;
            foreach (var lab in labs)
            {
                if (GameProgress.IsCompleted(lab.Level.number)) continue;
                next = lab;
                break;
            }
            newsShown = PakArif.HasNews;
            var text = next == null
                ? "Semua ruangan sudah ONLINE. Hebat! Kamu boleh mengulang ruangan mana pun untuk berlatih."
                : PakArif.HasNews
                    ? $"Temui PAK ARIF {(PakArif.InLobby ? "di lobi" : $"di depan pintu {next.Level.room}")} (tanda ! kuning) dan tekan E untuk mendengar kasus berikutnya."
                    : $"Masuk ke {next.Level.room} (Ruang {next.Level.number} · {next.Level.heading}). Cari pintu dengan lampu hijau di lorong.";
            hud.SetMission($"SMK NUSANTARA · DARURAT ANBK   <color=#FACC15><b>{GameProgress.AnbkDay}</b></color>", text, $"Ruangan pulih {GameProgress.CompletedCount}/{labs.Length} · {StarText.Icon(true)} {GameProgress.TotalStars}/{labs.Length * GameProgress.MaxStars}");
            hud.SetInventory("TAS PERANGKAT\n<color=#9AA7B8>(kosong)</color>");
            hud.SetChecklist(null);
        }
    }
}
