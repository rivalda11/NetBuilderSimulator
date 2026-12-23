using System;
using System.Collections.Generic;
using System.Linq;
using NetBuilder.Audio;
using NetBuilder.Game;
using NetBuilder.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NetBuilder.UI
{
    /// <summary>
    /// Pemutar cerita: cutscene prolog/epilog (kamera berpindah ke sudut-sudut gedung, bingkai hitam ala film)
    /// dan kotak dialog Pak Arif. Teks muncul huruf per huruf; klik / Spasi / E lanjut, Esc atau tombol LEWATI melompati.
    /// </summary>
    public class StoryPlayer : MonoBehaviour
    {
        const float LettersPerSecond = 45f, BarHeight = 90f;

        [SerializeField] GameObject root;
        [SerializeField] RectTransform topBar;
        [SerializeField] RectTransform bottomBar;
        [SerializeField] TMP_Text speakerText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] TMP_Text hintText;
        [SerializeField] Button skipButton;
        [SerializeField] GameObject certificate;
        [SerializeField] Canvas hudCanvas;

        static StoryPlayer instance;
        public static bool IsPlaying { get; private set; }

        List<StoryLine> lines;
        int index;
        float lineStart, typeStart, bars; // typeStart terpisah: melompati ketikan tidak boleh ikut menggeser kamera
        bool cinematic;
        Action onDone;
        Transform cam;
        Vector3 camPosition, shotPosition, shotLook;
        Quaternion camRotation;
        bool hasShot;
        AudioSource voice;

        void Awake()
        {
            instance = this;
            skipButton.onClick.AddListener(Finish);
            root.SetActive(false);
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
        }

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            IsPlaying = false;
        }

        public static void PlayPrologue() =>
            instance?.Play(StoryText.Prologue(), true, () => GameProgress.PrologueSeen = true);

        /// <summary>Dialog tanpa memindah kamera (misalnya bicara dengan Pak Arif).</summary>
        public static void Talk(List<StoryLine> dialog) => instance?.Play(dialog, false, null);

        void Play(List<StoryLine> story, bool moveCamera, Action done)
        {
            if (IsPlaying || story.Count == 0) return;
            IsPlaying = true;
            lines = story;
            cinematic = moveCamera;
            onDone = done;
            cam = Camera.main != null ? Camera.main.transform : null;
            if (cam != null) cam.GetLocalPositionAndRotation(out camPosition, out camRotation);
            bars = 0f;
            root.SetActive(true);
            if (hudCanvas != null) hudCanvas.enabled = false;
            FirstPersonController.SetCursorLocked(false);
            Show(0);
        }

        void Show(int i)
        {
            index = i;
            var line = lines[i];
            lineStart = typeStart = Time.unscaledTime;
            speakerText.text = line.Speaker;
            speakerText.gameObject.SetActive(!string.IsNullOrEmpty(line.Speaker));
            bodyText.text = line.Text;
            bodyText.maxVisibleCharacters = 0;
            bodyText.ForceMeshUpdate(); // textInfo.characterCount harus sudah milik baris baru
            bodyText.fontStyle = string.IsNullOrEmpty(line.Speaker) ? FontStyles.Italic : FontStyles.Normal; // narator miring
            certificate.SetActive(line.Shot == Shot.Certificate);
            hintText.text = i == lines.Count - 1 ? "Klik / Spasi untuk menutup" : "Klik / Spasi untuk lanjut";
            if (cinematic && line.Shot != Shot.Keep && line.Shot != Shot.Certificate)
            {
                hasShot = ShotPose(line.Shot, out shotPosition, out shotLook);
                if (hasShot && cam != null) cam.SetPositionAndRotation(shotPosition, Quaternion.LookRotation(shotLook - shotPosition));
            }
            AudioManager.Play(SoundId.UiClick, 0.5f);

            // Pak Arif membacakan kalimatnya; baris berikutnya memotong suara sebelumnya.
            voice.Stop();
            voice.clip = line.Speaker == StoryText.Mentor ? MentorVoice.Load(line.Text) : null;
            if (voice.clip != null) voice.Play();
        }

        void Update()
        {
            if (!IsPlaying)
            {
                // Epilog: sekali, setelah ruangan terakhir selesai dan pemain keluar dari pintunya ke lorong.
                if (GameProgress.AllCompleted && !GameProgress.EpilogueSeen && !MissionPanels.IsOpen && FirstPersonController.CursorLocked
                    && !Building.PlayerInLab)
                    Play(StoryText.Epilogue(), true, () => GameProgress.EpilogueSeen = true);
                return;
            }

            AudioManager.Duck(voice.isPlaying);
            bars = Mathf.MoveTowards(bars, cinematic ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            topBar.sizeDelta = new Vector2(0f, BarHeight * bars);
            bottomBar.sizeDelta = new Vector2(0f, BarHeight * bars);

            int visible = Mathf.FloorToInt((Time.unscaledTime - typeStart) * LettersPerSecond);
            bodyText.maxVisibleCharacters = visible;
            bool typed = visible >= bodyText.textInfo.characterCount;

            // Kamera bergeser pelan selama satu baris agar adegan tidak terasa diam.
            if (cinematic && hasShot && cam != null)
            {
                var drift = shotPosition + (shotLook - shotPosition).normalized * (Time.unscaledTime - lineStart) * 0.12f;
                cam.SetPositionAndRotation(drift, Quaternion.LookRotation(shotLook - drift));
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Finish();
                return;
            }
            bool next = (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                        || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            if (!next || Time.unscaledTime - lineStart < 0.2f) return; // tombol E yang membuka dialog tidak langsung melompati baris pertama
            if (!typed) typeStart = Time.unscaledTime - 1000f; // tampilkan seluruh baris dulu
            else if (index + 1 < lines.Count) Show(index + 1);
            else Finish();
        }

        void Finish()
        {
            if (!IsPlaying) return;
            voice.Stop();
            AudioManager.Duck(false);
            root.SetActive(false);
            if (hudCanvas != null) hudCanvas.enabled = true;
            if (cinematic && cam != null) cam.SetLocalPositionAndRotation(camPosition, camRotation);
            FirstPersonController.SetCursorLocked(true);
            IsPlaying = false;
            onDone?.Invoke();
            PlayerPrefs.Save();
        }

        /// <summary>Posisi kamera untuk satu adegan, dihitung dari objek di gedung (lobi, Pak Arif, meja lab).</summary>
        static bool ShotPose(Shot shot, out Vector3 position, out Vector3 look)
        {
            position = look = Vector3.zero;
            var lobbyFloor = GameObject.Find("Lantai Lobi")?.GetComponent<Renderer>();
            var mentor = FindAnyObjectByType<PakArif>();
            LevelSession Lab(int n) => FindObjectsByType<LevelSession>().FirstOrDefault(s => s.Level != null && s.Level.number == n);
            switch (shot)
            {
                case Shot.Outside when lobbyFloor != null: // dari halaman, menembus pintu kaca ke dalam lobi
                    var b = lobbyFloor.bounds;
                    position = new Vector3(b.center.x + 2f, 1.7f, b.max.z + 4f);
                    look = new Vector3(b.center.x, 1.4f, b.min.z);
                    return true;
                case Shot.Corridor when lobbyFloor != null: // dari mulut lorong ke ujung lorong
                    var c = lobbyFloor.bounds;
                    position = new Vector3(0f, 1.65f, c.min.z + 1f);
                    look = new Vector3(0f, 1.3f, c.min.z - 30f);
                    return true;
                case Shot.Lobby when mentor != null:
                    var t = mentor.transform;
                    position = t.position + t.forward * 2.1f + t.right * 0.5f + Vector3.up * 1.75f;
                    look = t.position + Vector3.up * 1.65f;
                    return true;
                case Shot.Server:
                case Shot.Lab:
                    var lab = Lab(shot == Shot.Server ? 4 : 7);
                    if (lab == null) return false;
                    var bench = lab.Bench;
                    if (shot == Shot.Server)
                    {
                        // Dari depan kelas memandang deretan rak server di dinding belakang.
                        position = bench.position - bench.forward * 2.2f + bench.right * 1.5f + Vector3.up * 0.9f;
                        look = bench.position + bench.forward * 4f + bench.right * 1.5f + Vector3.up * 0.4f;
                    }
                    else
                    {
                        position = bench.position + bench.forward * 2.4f + Vector3.up;
                        look = bench.position + Vector3.up * 0.15f;
                        lab.PlayShowcase(solved: true);
                    }
                    return true;
                case Shot.Exam: // Lab ANBK A: dari depan kelas menyusuri baris siswa yang sedang ujian di dinding timur
                    var exam = Lab(6);
                    if (exam == null) return false;
                    position = exam.transform.TransformPoint(new Vector3(3.0f, 1.65f, -4.1f));
                    look = exam.transform.TransformPoint(new Vector3(5.0f, 0.85f, 1.0f));
                    return true;
                case Shot.Walk when lobbyFloor != null && mentor != null: // Pak Arif berjalan di lobi menghampiri kamera
                    var lobby = lobbyFloor.bounds;
                    mentor.WalkNext(lobby);
                    position = new Vector3(1.4f, 1.65f, lobby.min.z + 6f);
                    look = new Vector3(-1.3f, 1.2f, lobby.min.z + 2.4f);
                    return true;
                default:
                    return false;
            }
        }
    }
}
