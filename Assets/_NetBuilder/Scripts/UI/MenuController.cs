using System.Linq;
using System.Text;
using NetBuilder.Audio;
using NetBuilder.Data;
using NetBuilder.Game;
using NetBuilder.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NetBuilder.UI
{
    /// <summary>Menu utama, menu jeda (Esc), dan pengaturan. Memegang kendali kursor dan status bermain.</summary>
    public class MenuController : MonoBehaviour
    {
        [SerializeField] GameObject hudRoot;
        [SerializeField] LevelDefinition[] levels;

        [Header("Panel")]
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject pausePanel;
        [SerializeField] GameObject settingsPanel;
        [SerializeField] GameObject creditsPanel;

        [Header("Menu utama")]
        [SerializeField] Button startButton;
        [SerializeField] TMP_Text startLabel;
        [SerializeField] Button settingsButton;
        [SerializeField] Button quitButton;
        [SerializeField] Button creditsButton;
        [SerializeField] Button creditsBackButton;
        [SerializeField] TMP_Text labList;

        [Header("Jeda")]
        [SerializeField] Button resumeButton;
        [SerializeField] Button pauseSettingsButton;
        [SerializeField] Button mainMenuButton;

        [Header("Pengaturan")]
        [SerializeField] Slider volumeSlider;
        [SerializeField] Slider sensitivitySlider;
        [SerializeField] Button qualityButton;
        [SerializeField] TMP_Text qualityLabel;
        [SerializeField] Button fullscreenButton;
        [SerializeField] TMP_Text fullscreenLabel;
        [SerializeField] Button resetButton;
        [SerializeField] TMP_Text resetLabel;
        [SerializeField] Button backButton;

        [Header("Animasi menu")]
        [SerializeField] RectTransform mainSide;
        [SerializeField] TMP_Text subtitle;

        GameObject returnPanel;
        bool playing, resetArmed;

        /// <summary>False selama menu utama tampil (timeScale tetap 1 di sana, jadi hitung mundur lab harus berhenti sendiri).</summary>
        public static bool InGame { get; private set; }
        Transform cam;
        Vector3 camPosition;
        Quaternion camRotation;
        LevelSession showcase;
        CanvasGroup sideFade;
        float introStart, nextPacket;

        void Awake()
        {
            startButton.onClick.AddListener(StartGame);
            settingsButton.onClick.AddListener(OpenSettings);
            quitButton.onClick.AddListener(Quit);
            resumeButton.onClick.AddListener(StartGame);
            pauseSettingsButton.onClick.AddListener(OpenSettings);
            mainMenuButton.onClick.AddListener(BackToMainMenu);
            backButton.onClick.AddListener(CloseSettings);
            if (creditsButton != null) creditsButton.onClick.AddListener(() => Show(creditsPanel));
            if (creditsBackButton != null) creditsBackButton.onClick.AddListener(() => Show(mainPanel));
            qualityButton.onClick.AddListener(() =>
            {
                GameSettings.GraphicsLevel = (GameSettings.GraphicsLevel + 1) % QualitySettings.names.Length;
                SyncSettings();
            });
            fullscreenButton.onClick.AddListener(() => { GameSettings.Fullscreen = !GameSettings.Fullscreen; SyncSettings(); });
            resetButton.onClick.AddListener(ResetProgress);
            volumeSlider.onValueChanged.AddListener(v => GameSettings.Volume = v);
            sensitivitySlider.onValueChanged.AddListener(v => GameSettings.Sensitivity = v);
            foreach (var b in GetComponentsInChildren<Button>(true))
            {
                b.onClick.AddListener(() => AudioManager.Play(SoundId.UiClick));
                b.gameObject.AddComponent<ButtonHover>();
            }
        }

        void Start()
        {
            cam = Camera.main != null ? Camera.main.transform : null;
            if (cam != null) cam.GetLocalPositionAndRotation(out camPosition, out camRotation);
            // Latar menu: kamera mengitari meja lab router yang sudah terangkai (kabel berwarna + paket data berjalan).
            showcase = FindObjectsByType<LevelSession>()
                .Where(s => s.Level != null && s.Level.prebuilt)
                .OrderByDescending(s => s.Level.number == 7)
                .FirstOrDefault();
            if (mainSide != null)
                sideFade = mainSide.TryGetComponent(out CanvasGroup group) ? group : mainSide.gameObject.AddComponent<CanvasGroup>();
            ShowMainMenu();
        }

        void LateUpdate()
        {
            if (!mainPanel.activeSelf) return;
            float now = Time.unscaledTime;
            if (mainSide != null)
            {
                // Panel kiri meluncur masuk dan muncul perlahan; subjudul berdenyut pelan.
                float k = Mathf.Clamp01((now - introStart) / 0.7f), ease = 1f - Mathf.Pow(1f - k, 3f);
                mainSide.anchoredPosition = new Vector2(Mathf.Lerp(-90f, 0f, ease), 0f);
                sideFade.alpha = ease;
                if (subtitle != null)
                    subtitle.color = Color.Lerp(new Color(0.49f, 0.83f, 0.99f), Color.white, 0.5f + 0.5f * Mathf.Sin(now * 2f));
            }
            if (cam == null || showcase == null) return;
            var bench = showcase.Bench;
            var center = bench.position + Vector3.up * 0.15f;
            var eye = center + Quaternion.AngleAxis(Mathf.Sin(now * 0.1f) * 55f, Vector3.up) * (bench.forward * 2.6f) + Vector3.up;
            cam.SetPositionAndRotation(eye, Quaternion.LookRotation(center - eye));
            if (now < nextPacket) return;
            showcase.PlayShowcase();
            nextPacket = now + 3f;
        }

        void Update()
        {
            if (Keyboard.current == null || StoryPlayer.IsPlaying) return; // cerita memegang Esc dan klik sendiri
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (playing && MissionPanels.IsOpen) MissionPanels.CloseAny();
                else if (settingsPanel.activeSelf) CloseSettings();
                else if (creditsPanel != null && creditsPanel.activeSelf) Show(mainPanel);
                else if (pausePanel.activeSelf) StartGame();
                else if (playing) Pause();
            }
            // Setelah Alt+Tab kursor lepas; klik di layar mengunci lagi.
            if (playing && !MissionPanels.IsOpen && !FirstPersonController.CursorLocked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                FirstPersonController.SetCursorLocked(true);
        }

        void ShowMainMenu()
        {
            SetPlaying(false);
            Time.timeScale = 1f; // menu utama tetap hidup (kamera, paket data); pemain tidak bergerak karena kursor tidak terkunci
            AudioManager.SetMenuMusic(true);
            introStart = Time.unscaledTime;
            Show(mainPanel);
            startLabel.text = GameProgress.AnyCompleted ? "LANJUTKAN" : "MULAI";
            labList.text = LabListText();
        }

        void StartGame()
        {
            if (cam != null) cam.SetLocalPositionAndRotation(camPosition, camRotation); // kembali ke mata pemain
            AudioManager.SetMenuMusic(false);
            Show(null);
            SetPlaying(true);
            if (!GameProgress.PrologueSeen) StoryPlayer.PlayPrologue();
        }

        void Pause()
        {
            SetPlaying(false);
            Show(pausePanel);
        }

        void SetPlaying(bool value)
        {
            playing = InGame = value;
            Time.timeScale = value ? 1f : 0f;
            hudRoot.SetActive(value);
            FirstPersonController.SetCursorLocked(value);
        }

        void BackToMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); // muat ulang: semua lab kembali ke awal
        }

        void OpenSettings()
        {
            returnPanel = mainPanel.activeSelf ? mainPanel : pausePanel;
            resetArmed = false;
            SyncSettings();
            Show(settingsPanel);
        }

        void CloseSettings()
        {
            PlayerPrefs.Save();
            Show(returnPanel);
            if (returnPanel == mainPanel) labList.text = LabListText();
        }

        void SyncSettings()
        {
            volumeSlider.SetValueWithoutNotify(GameSettings.Volume);
            sensitivitySlider.SetValueWithoutNotify(GameSettings.Sensitivity);
            qualityLabel.text = "Kualitas Grafis: " + GameSettings.GraphicsName + "  (klik untuk ganti)";
            fullscreenLabel.text = "Layar Penuh: " + (GameSettings.Fullscreen ? "Ya" : "Tidak");
            resetLabel.text = resetArmed ? "Yakin? Klik sekali lagi" : "Atur Ulang Progres";
        }

        void ResetProgress()
        {
            // Dua klik agar progres siswa tidak terhapus karena salah tekan.
            if (resetArmed) GameProgress.Reset();
            resetArmed = !resetArmed;
            SyncSettings();
            if (!resetArmed) resetLabel.text = "Progres dihapus";
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Show(GameObject panel)
        {
            mainPanel.SetActive(panel == mainPanel);
            pausePanel.SetActive(panel == pausePanel);
            settingsPanel.SetActive(panel == settingsPanel);
            if (creditsPanel != null) creditsPanel.SetActive(panel == creditsPanel);
        }

        string LabListText()
        {
            var sb = new StringBuilder($"<b>PROGRES LAB</b>   {StarText.Icon(true)} {GameProgress.TotalStars}/{GameProgress.LabCount * GameProgress.MaxStars}");
            foreach (var level in levels)
            {
                int n = level.number;
                string status = GameProgress.IsCompleted(n) ? StarText.Row(GameProgress.Stars(n))
                    : GameProgress.IsUnlocked(n) ? "<color=#7DD3FC>TERBUKA</color>"
                    : "<color=#94A3B8>TERKUNCI</color>";
                sb.Append($"\nLab {n} · {level.title}   {status}");
            }
            return sb.ToString();
        }
    }
}
