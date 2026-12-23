using System.Collections.Generic;
using System.Linq;
using NetBuilder.Core;
using NetBuilder.Data;
using NetBuilder.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NetBuilder.UI
{
    /// <summary>Panel di tengah layar saat bermain: materi papan tulis, konsol jaringan, dan hasil lab.</summary>
    public class MissionPanels : MonoBehaviour
    {
        [Header("Materi")]
        [SerializeField] GameObject materialPanel;
        [SerializeField] TMP_Text materialTitle;
        [SerializeField] TMP_Text materialBody;
        [SerializeField] TMP_Text materialConcept;
        [SerializeField] RectTransform diagramArea;
        [SerializeField] Button materialClose;

        [Header("Konsol")]
        [SerializeField] GameObject consolePanel;
        [SerializeField] TMP_Text consoleTitle;
        [SerializeField] TMP_Text consoleLog;
        [SerializeField] Button pingButton;
        [SerializeField] Button faultButton;
        [SerializeField] Button restoreButton;
        [SerializeField] Button consoleClose;

        [Header("Hasil")]
        [SerializeField] GameObject resultPanel;
        [SerializeField] TMP_Text resultTitle;
        [SerializeField] TMP_Text resultBody;
        [SerializeField] TMP_Text efficiencyText;
        [SerializeField] TMP_Text connectivityText;
        [SerializeField] TMP_Text reliabilityText;
        [SerializeField] TMP_Text totalText;
        [SerializeField] TMP_Text starsText;
        [SerializeField] TMP_Text criteriaText;
        [SerializeField] Button resultClose;

        [Header("Kuis")]
        [SerializeField] GameObject quizPanel;
        [SerializeField] TMP_Text quizTitle;
        [SerializeField] TMP_Text quizQuestion;
        [SerializeField] Button[] quizOptions;
        [SerializeField] TMP_Text quizFeedback;
        [SerializeField] Button quizNext;

        [Header("Konfigurasi IP")]
        [SerializeField] GameObject ipPanel;
        [SerializeField] TMP_Text ipTitle;
        [SerializeField] TMP_InputField ipField;
        [SerializeField] TMP_InputField maskField;
        [SerializeField] TMP_InputField gatewayField;
        [Tooltip("Tulisan pengganti kolom gateway di lab tanpa router.")]
        [SerializeField] GameObject gatewayNote;
        [SerializeField] TMP_Text ipMessage;
        [SerializeField] Button ipSave;
        [SerializeField] Button ipClose;
        [SerializeField] TMP_InputField pingField;
        [SerializeField] Button pingFromPcButton;
        [SerializeField] TMP_Text pingResult;

        [Header("Konfigurasi router")]
        [SerializeField] GameObject routerPanel;
        [SerializeField] TMP_Text routerTitle;
        [SerializeField] TMP_Text[] portLabels;
        [SerializeField] TMP_InputField[] portIpFields;
        [SerializeField] TMP_InputField[] portMaskFields;
        [SerializeField] TMP_Text routerMessage;
        [SerializeField] Button routerSave;
        [SerializeField] Button routerClose;

        [SerializeField] Sprite roundedSprite;

        static MissionPanels instance;
        static readonly System.Random rng = new System.Random();
        LevelSession session;
        NetworkDevice ipDevice;

        List<NetBuilder.Game.QuizQuestion> quiz;
        int quizIndex, quizCorrect, quizAnswer;
        string[] quizShown;
        System.Action<int> quizDone;
        ColorBlock optionColors;

        public static bool IsOpen { get; private set; }

        public static void CloseAny()
        {
            if (instance != null) instance.Close();
        }

        void Awake()
        {
            instance = this;
            materialClose.onClick.AddListener(Close);
            consoleClose.onClick.AddListener(Close);
            resultClose.onClick.AddListener(Close);
            pingButton.onClick.AddListener(() => session.RunPing());
            faultButton.onClick.AddListener(() => session.RunFault());
            restoreButton.onClick.AddListener(() => session.RestoreFault());
            ipClose.onClick.AddListener(Close);
            ipSave.onClick.AddListener(SaveIp);
            pingFromPcButton.onClick.AddListener(PingFromPc);
            pingField.onSubmit.AddListener(_ => PingFromPc());
            routerClose.onClick.AddListener(Close);
            routerSave.onClick.AddListener(SaveRouter);
            if (quizPanel != null) // scene dibangun sebelum ada kuis
            {
                optionColors = quizOptions[0].colors;
                for (int i = 0; i < quizOptions.Length; i++)
                {
                    int pick = i;
                    quizOptions[i].onClick.AddListener(() => Answer(pick));
                }
                quizNext.onClick.AddListener(NextQuestion);
            }
            foreach (var b in GetComponentsInChildren<Button>(true))
            {
                b.onClick.AddListener(() => NetBuilder.Audio.AudioManager.Play(NetBuilder.Audio.SoundId.UiClick));
                b.gameObject.AddComponent<ButtonHover>();
            }
            Close();
        }

        static string Text(uint ip) => ip == 0 ? "" : IPv4.Format(ip);

        public void ShowIpConfig(LevelSession owner, NetworkDevice device, IPv4Config config, uint gateway, bool showGateway)
        {
            session = owner;
            ipDevice = device;
            var zone = owner.SegmentLabel(device.NodeId);
            ipTitle.text = $"KONFIGURASI IP · {device.Label}" + (zone != null ? $" <size=75%>· {zone}</size>" : "");
            ipField.text = Text(config.Ip);
            maskField.text = config.IsSet ? IPv4.Format(config.Mask) : "";
            gatewayField.text = Text(gateway);
            gatewayField.gameObject.SetActive(showGateway);
            gatewayNote.SetActive(!showGateway);
            ipMessage.text = "";
            pingResult.text = "";
            Open(ipPanel);
            ipField.Select(); // pilih dulu: tanpa ini ketikan masuk ke isian ping yang terakhir dipakai
            ipField.ActivateInputField();
        }

        void SaveIp()
        {
            var error = session.SaveIp(ipDevice, ipField.text, maskField.text, gatewayField.gameObject.activeSelf ? gatewayField.text : "");
            ipMessage.text = error == null
                ? $"<color=#86EFAC>Tersimpan: {ipDevice.Label} sekarang {ipField.text.Trim()}. Uji dengan ping di bawah.</color>"
                : $"<color=#FCA5A5>{error}</color>";
        }

        // shortcut: panel menampilkan dua interface (router Lab 7); tambah baris di MissionUiBuilder bila router punya lebih banyak.
        public void ShowRouterConfig(LevelSession owner, NetworkDevice device, IReadOnlyList<RouterInterface> ports)
        {
            session = owner;
            ipDevice = device;
            routerTitle.text = $"KONFIGURASI {device.Label}";
            for (int i = 0; i < portLabels.Length; i++)
            {
                var c = ports[i].Config;
                portLabels[i].text = $"<b>{ports[i].Name}</b>  <color=#94A3B8>kabel ke {owner.Graph.GetNode(ports[i].NeighborId)?.Label} · {owner.SegmentLabel(i)}</color>";
                portIpFields[i].text = Text(c.Ip);
                // Contoh bawaan (192.168.10.1 / 255.255.255.0) menyesatkan di lab subnetting /25.
                ((TMP_Text)portIpFields[i].placeholder).text = "IP gateway jaringan ini";
                ((TMP_Text)portMaskFields[i].placeholder).text = "subnet mask";
                // Isian awal mask dari data level (Lab 8 sengaja kosong: menentukan mask adalah tugasnya).
                portMaskFields[i].text = c.IsSet ? IPv4.Format(c.Mask)
                    : owner.Level.slots.First(s => s.id == device.NodeId).interfaces[i].mask ?? "";
            }
            routerMessage.text = "";
            Open(routerPanel);
            portIpFields[0].Select();
            portIpFields[0].ActivateInputField();
        }

        void SaveRouter()
        {
            var error = session.SaveRouter(ipDevice, portIpFields.Select(f => f.text).ToArray(), portMaskFields.Select(f => f.text).ToArray());
            routerMessage.text = error == null
                ? "<color=#86EFAC>Tersimpan. Sekarang isi default gateway setiap PC dengan IP interface di jaringannya.</color>"
                : $"<color=#FCA5A5>{error}</color>";
        }

        void PingFromPc() => pingResult.text = session.PingFrom(ipDevice, pingField.text);

        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                IsOpen = false;
            }
        }

        public void ShowMaterial(LevelDefinition level)
        {
            materialTitle.text = $"LAB {level.number} · {level.heading}";
            materialBody.text = level.material;
            materialConcept.text = "Konsep kunci: " + level.concept;
            Open(materialPanel);
            TopologyDiagram.Build(diagramArea, level, roundedSprite, 1f, new Color(0.35f, 0.85f, 0.45f));
        }

        public void ShowConsole(LevelSession owner)
        {
            session = owner;
            consoleTitle.text = $"KONSOL JARINGAN · LAB {owner.Level.number} ({owner.Level.title})";
            RefreshConsole(owner);
            Open(consolePanel);
        }

        public void RefreshConsole(LevelSession owner)
        {
            consoleLog.text = owner.ConsoleText();
            faultButton.gameObject.SetActive(owner.UsesFaultTest);
            restoreButton.gameObject.SetActive(owner.UsesFaultTest);
            faultButton.interactable = !owner.HasFault;
            restoreButton.interactable = owner.HasFault;
        }

        // ---------------------------------------------------------------- kuis

        /// <summary>Kuis 3 soal sesudah lab lulus; done menerima jumlah jawaban benar (Esc = lewati, sisa soal dihitung salah).</summary>
        public void ShowQuiz(LevelDefinition level, System.Action<int> done)
        {
            if (quizPanel == null) // scene lama tanpa panel kuis
            {
                done(0);
                return;
            }
            quiz = NetBuilder.Game.QuizBank.For(level.number, rng);
            quizIndex = quizCorrect = 0;
            quizDone = done;
            quizTitle.text = $"KUIS SINGKAT · LAB {level.number} {level.title.ToUpper()}";
            Open(quizPanel);
            ShowQuestion();
        }

        void ShowQuestion()
        {
            var q = quiz[quizIndex];
            quizShown = q.Options.OrderBy(_ => rng.Next()).ToArray();
            quizAnswer = System.Array.IndexOf(quizShown, q.Options[0]);
            quizQuestion.text = $"<size=70%><color=#94A3B8>Soal {quizIndex + 1} dari {quiz.Count}</color></size>\n{q.Text}";
            for (int i = 0; i < quizOptions.Length; i++)
            {
                quizOptions[i].colors = optionColors;
                quizOptions[i].interactable = true;
                quizOptions[i].GetComponentInChildren<TMP_Text>().text = $"{(char)('A' + i)}.  {quizShown[i]}";
            }
            quizFeedback.text = "";
            quizNext.gameObject.SetActive(false);
        }

        void Answer(int pick)
        {
            bool right = pick == quizAnswer;
            if (right) quizCorrect++;
            for (int i = 0; i < quizOptions.Length; i++)
            {
                var c = optionColors;
                c.disabledColor = i == quizAnswer ? new Color(0.13f, 0.55f, 0.3f)
                    : i == pick ? new Color(0.62f, 0.18f, 0.18f)
                    : new Color(0.12f, 0.16f, 0.24f);
                quizOptions[i].colors = c;
                quizOptions[i].interactable = false;
            }
            NetBuilder.Audio.AudioManager.Play(right ? NetBuilder.Audio.SoundId.PingOk : NetBuilder.Audio.SoundId.Reject);
            var why = quiz[quizIndex].Why;
            quizFeedback.text = right
                ? $"<color=#86EFAC><b>Benar!</b></color> {why}"
                : $"<color=#FCA5A5><b>Kurang tepat.</b></color> Jawabannya <b>{quizShown[quizAnswer]}</b>. {why}";
            quizNext.GetComponentInChildren<TMP_Text>().text = quizIndex + 1 < quiz.Count ? "SOAL BERIKUTNYA" : "LIHAT HASIL";
            quizNext.gameObject.SetActive(true);
        }

        void NextQuestion()
        {
            if (++quizIndex < quiz.Count) ShowQuestion();
            else FinishQuiz();
        }

        void FinishQuiz()
        {
            var done = quizDone;
            quizDone = null;
            done?.Invoke(quizCorrect);
        }

        // ---------------------------------------------------------------- hasil

        public void ShowResult(LevelDefinition level, Score score, string body, int stars, bool noHint, int quizRight, bool onTime)
        {
            if (starsText != null)
            {
                starsText.text = StarText.Row(stars);
                criteriaText.text = $"{StarText.Icon(true)} Selesai    {StarText.Icon(noHint)} Tanpa petunjuk (H)    "
                                    + $"{StarText.Icon(quizRight == NetBuilder.Game.QuizBank.PerLab)} Kuis {quizRight}/{NetBuilder.Game.QuizBank.PerLab}    "
                                    + $"{StarText.Icon(onTime)} Tepat waktu";
            }
            resultTitle.text = $"LAB {level.number} · {level.title.ToUpper()} SELESAI!";
            efficiencyText.text = score.Efficiency.ToString();
            connectivityText.text = score.Connectivity.ToString();
            reliabilityText.text = score.Reliability.ToString();
            totalText.text = score.Total.ToString();
            resultBody.text = body;
            Open(resultPanel);
            StopAllCoroutines();
            StartCoroutine(RevealScore(score));
        }

        /// <summary>Judul "meletup", lalu tiap nilai menghitung naik dari 0 satu per satu dengan bunyi tik.</summary>
        System.Collections.IEnumerator RevealScore(Score score)
        {
            TMP_Text[] texts = { efficiencyText, connectivityText, reliabilityText, totalText };
            int[] values = { score.Efficiency, score.Connectivity, score.Reliability, score.Total };
            foreach (var t in texts) t.text = "0";
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                resultTitle.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, 1f - Mathf.Pow(1f - t / 0.35f, 3f));
                yield return null;
            }
            resultTitle.transform.localScale = Vector3.one;
            for (int i = 0; i < texts.Length; i++)
            {
                for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
                {
                    texts[i].text = Mathf.RoundToInt(values[i] * t / 0.45f).ToString();
                    yield return null;
                }
                texts[i].text = values[i].ToString();
                NetBuilder.Audio.AudioManager.Play(i == texts.Length - 1 ? NetBuilder.Audio.SoundId.PingOk : NetBuilder.Audio.SoundId.UiClick);
                for (float t = 0f; t < 0.15f; t += Time.unscaledDeltaTime)
                {
                    texts[i].transform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t / 0.15f);
                    yield return null;
                }
                texts[i].transform.localScale = Vector3.one;
            }
        }

        public void Close()
        {
            bool wasOpen = IsOpen;
            materialPanel.SetActive(false);
            consolePanel.SetActive(false);
            resultPanel.SetActive(false);
            ipPanel.SetActive(false);
            routerPanel.SetActive(false);
            if (quizPanel != null) quizPanel.SetActive(false);
            IsOpen = false;
            // Lepas fokus isian (mis. ping) agar tidak terbawa saat panel dibuka lagi.
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            if (wasOpen) FirstPersonController.SetCursorLocked(true);
            if (quizDone != null) FinishQuiz(); // kuis ditutup (Esc): langsung ke hasil, sisa soal dihitung salah
        }

        void Open(GameObject panel)
        {
            materialPanel.SetActive(panel == materialPanel);
            consolePanel.SetActive(panel == consolePanel);
            resultPanel.SetActive(panel == resultPanel);
            ipPanel.SetActive(panel == ipPanel);
            routerPanel.SetActive(panel == routerPanel);
            if (quizPanel != null) quizPanel.SetActive(panel == quizPanel);
            IsOpen = true;
            FirstPersonController.SetCursorLocked(false);
        }
    }
}
