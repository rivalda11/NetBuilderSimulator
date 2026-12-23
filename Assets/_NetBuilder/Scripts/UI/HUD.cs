using TMPro;
using UnityEngine;

namespace NetBuilder.UI
{
    /// <summary>HUD first-person: crosshair, prompt interaksi, panel misi, tas perangkat, dan toast.</summary>
    public class HUD : MonoBehaviour
    {
        [SerializeField] GameObject promptPanel;
        [SerializeField] TMP_Text promptText;
        [SerializeField] TMP_Text missionLabel;
        [SerializeField] TMP_Text missionText;
        [SerializeField] TMP_Text missionProgress;
        [SerializeField] TMP_Text inventoryText;
        [SerializeField] TMP_Text checklistText;
        [SerializeField] GameObject toastPanel;
        [SerializeField] TMP_Text toastText;
        [SerializeField] GameObject hintPanel;
        [SerializeField] TMP_Text hintText;
        [SerializeField] GameObject casePanel;
        [SerializeField] TMP_Text caseText;

        string shownPrompt;
        float toastUntil, caseUntil;

        void Update()
        {
            if (toastPanel.activeSelf && Time.unscaledTime > toastUntil) toastPanel.SetActive(false);
            if (casePanel != null && casePanel.activeSelf && Time.unscaledTime > caseUntil) casePanel.SetActive(false);
        }

        /// <summary>Kartu kasus ruangan (muncul saat pemain mendekati pintu ruangan yang belum selesai).</summary>
        public void ShowCase(string room, string story)
        {
            if (casePanel == null) return; // scene dibangun sebelum ada kartu kasus
            caseText.text = $"<color=#FACC15><b>KASUS · {room}</b></color>\n<size=85%>{story}</size>";
            casePanel.SetActive(true);
            caseUntil = Time.unscaledTime + 9f;
        }

        public void SetPrompt(string text)
        {
            if (text == shownPrompt) return;
            shownPrompt = text;
            promptPanel.SetActive(text != null);
            if (text != null) promptText.text = text;
        }

        public void SetMission(string label, string text, string progress)
        {
            missionLabel.text = label;
            missionText.text = text;
            missionProgress.text = progress;
        }

        /// <summary>Judul panel misi saja (sisa waktu lab diperbarui tiap detik).</summary>
        public void SetMissionLabel(string label) => missionLabel.text = label;

        public void SetInventory(string text) => inventoryText.text = text;

        /// <summary>Daftar langkah lab; null menyembunyikan panelnya (misalnya di lorong).</summary>
        public void SetChecklist(string text)
        {
            checklistText.transform.parent.gameObject.SetActive(text != null);
            if (text != null) checklistText.text = text;
        }

        /// <summary>Kotak petunjuk (tombol H) di bawah daftar langkah; null menyembunyikannya.</summary>
        public void SetHint(string text)
        {
            if (hintPanel == null) // scene dibangun sebelum ada kotak petunjuk
            {
                if (text != null) Toast(text, 10f);
                return;
            }
            hintPanel.SetActive(text != null);
            if (text != null) hintText.text = "<b><color=#FACC15>PETUNJUK</color></b>  <size=80%><color=#94A3B8>(H untuk menutup)</color></size>\n" + text;
        }

        public void Toast(string text, float seconds = 3f)
        {
            toastText.text = text;
            toastPanel.SetActive(true);
            toastUntil = Time.unscaledTime + seconds;
        }
    }
}
