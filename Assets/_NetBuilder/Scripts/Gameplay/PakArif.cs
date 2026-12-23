using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NetBuilder.Data;
using NetBuilder.Game;
using NetBuilder.UI;
using TMPro;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>
    /// Pak Arif, Kepala Lab TKJ, di lobi. Diajak bicara (E) untuk mendengar kasus ruangan berikutnya;
    /// tanda "!" kuning melayang di atas kepalanya bila ada kabar baru sejak terakhir bicara.
    /// </summary>
    public class PakArif : MonoBehaviour, IInteractable
    {
        [SerializeField] LevelDefinition[] levels;
        [SerializeField] Transform body;
        [SerializeField] TMP_Text news;

        static int heardAt = -1; // jumlah ruangan selesai saat terakhir bicara
        Transform player;
        float baseY;
        Vector3 home;
        int placedFor = -1, walkStep;
        bool walking;
        Animation anim; // klip "idle" dan "walk" dipasang LevelSystemInstaller

        /// <summary>Ada kasus baru yang belum didengar pemain.</summary>
        public static bool HasNews => heardAt != GameProgress.CompletedCount;

        /// <summary>Pak Arif menunggu di lobi (awal dan akhir cerita) atau di samping pintu ruangan berikutnya.</summary>
        public static bool InLobby => GameProgress.CompletedCount == 0 || GameProgress.AllCompleted;

        public string Prompt => "Bicara dengan Pak Arif";

        void Start()
        {
            player = GameObject.FindWithTag("Player")?.transform;
            baseY = news.transform.localPosition.y;
            home = transform.position;
            anim = GetComponentInChildren<Animation>();
        }

        /// <summary>Supaya siswa tidak bolak-balik ke lobi, Pak Arif pindah ke lorong di depan pintu ruangan berikutnya.</summary>
        void Place()
        {
            placedFor = GameProgress.CompletedCount;
            transform.position = home;
            if (InLobby) return;
            var next = levels.FirstOrDefault(l => !GameProgress.IsCompleted(l.number));
            var door = next == null ? null : FindObjectsByType<LabDoor>().FirstOrDefault(d => d.Number == next.number);
            if (door == null) return;
            var p = door.SignPosition;
            // Rapat ke dinding lorong (lebar 3,2 m), sedikit ke arah lobi agar terlihat sebelum pintu dan tidak menghalangi.
            transform.position = new Vector3(Mathf.Sign(p.x) * 1.05f, home.y, p.z + 1.4f);
            body.rotation = Quaternion.LookRotation(Vector3.forward); // menghadap pemain yang datang dari lobi
        }

        /// <summary>
        /// Epilog: langkah pertama masuk dari mulut lorong ke tempatnya di lobi, langkah berikutnya mendekati kamera.
        /// </summary>
        public void WalkNext(Bounds lobby)
        {
            Vector3 to;
            if (walkStep++ == 0)
            {
                transform.position = new Vector3(0f, home.y, lobby.min.z + 0.3f);
                to = home;
            }
            else to = home + new Vector3(1.0f, 0f, 1.1f); // tidak terlalu dekat: badannya tetap terlihat di atas kotak dialog
            StopAllCoroutines();
            StartCoroutine(Walk(to));
        }

        IEnumerator Walk(Vector3 to)
        {
            walking = true;
            if (anim != null) anim.CrossFade("walk", 0.2f);
            while ((to - transform.position).sqrMagnitude > 0.0025f)
            {
                var dir = to - transform.position;
                dir.y = 0f;
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(dir), 360f * Time.deltaTime);
                transform.position = Vector3.MoveTowards(transform.position, to, 1.1f * Time.deltaTime);
                yield return null;
            }
            if (anim != null) anim.CrossFade("idle", 0.3f);
            walking = false;
        }

        void Update()
        {
            if (placedFor != GameProgress.CompletedCount) Place();
            // Menoleh pelan ke pemain yang mendekat (saat cutscene: ke kamera); tanda "!" naik-turun.
            var eye = StoryPlayer.IsPlaying && Camera.main != null ? Camera.main.transform : player;
            if (eye != null && !walking)
            {
                var to = eye.position - transform.position;
                to.y = 0f;
                if ((StoryPlayer.IsPlaying || to.sqrMagnitude < 25f) && to.sqrMagnitude > 0.01f)
                    body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(to), 120f * Time.deltaTime);
            }
            news.gameObject.SetActive(HasNews && !StoryPlayer.IsPlaying);
            var p = news.transform.localPosition;
            news.transform.localPosition = new Vector3(p.x, baseY + Mathf.Sin(Time.time * 3f) * 0.05f, p.z);
            body.localScale = new Vector3(1f, 1f + Mathf.Sin(Time.time * 1.6f) * 0.006f, 1f); // napas
        }

        public void Interact()
        {
            heardAt = GameProgress.CompletedCount;
            StoryPlayer.Talk(Dialog());
        }

        List<StoryLine> Dialog() =>
            Dialog(levels.FirstOrDefault(l => !GameProgress.IsCompleted(l.number)), GameProgress.CompletedCount);

        /// <summary>
        /// Dialog untuk satu keadaan progres. Statis agar menu editor bisa menulis semua variasinya
        /// (untuk dibuatkan file suara Pak Arif).
        /// </summary>
        public static List<StoryLine> Dialog(LevelDefinition next, int done)
        {
            const string me = StoryText.Mentor;
            int days = GameProgress.DaysToAnbkAt(done);
            if (next == null)
                return new List<StoryLine>
                {
                    new StoryLine(Shot.Keep, me, "Semua ruangan sudah ONLINE! Terima kasih, teknisi muda. ANBK pasti berjalan lancar."),
                    new StoryLine(Shot.Keep, me, "Kalau mau berlatih lagi, semua ruangan tetap terbuka. Coba kejar skor yang lebih tinggi!"),
                };
            return new List<StoryLine>
            {
                new StoryLine(Shot.Keep, me, (done == 0
                    ? "Ayo kita mulai! "
                    : $"Kerja bagus! {done} dari {GameProgress.LabCount} ruangan sudah pulih. ")
                    + (days > 0
                        ? $"ANBK tinggal <b>{days} hari</b> lagi."
                        : "<b>Hari ini ANBK dimulai!</b> Ini ruangan terakhir, cepat!")),
                new StoryLine(Shot.Keep, me, $"Berikutnya <b>{next.room}</b> (Ruang {next.number}). {StoryText.Cases[(next.number - 1) % StoryText.Cases.Length]}"),
                new StoryLine(Shot.Keep, me, "Di dalam ruangan, baca papan tulis dulu. Daftar langkah ada di kanan atas, dan tekan H kalau butuh petunjuk. " +
                                             "Selesaikan sebelum bel berbunyi supaya dapat bintang <b>Tepat waktu</b>."),
            };
        }
    }
}
