using NetBuilder.UI;
using TMPro;
using UnityEngine;
using static NetBuilder.EditorTools.MenuBuilder;

namespace NetBuilder.EditorTools
{
    /// <summary>Membuat panel materi, konsol jaringan, dan hasil lab di dalam canvas HUD.</summary>
    static class MissionUiBuilder
    {
        static readonly Color Good = new Color(0.53f, 0.94f, 0.67f);

        internal static MissionPanels Build(HUD hud)
        {
            var root = (RectTransform)hud.transform;
            var panels = hud.gameObject.AddComponent<MissionPanels>();
            Set(panels, "roundedSprite", Sprite("UI/Skin/UISprite.psd"));

            // ---- Materi papan tulis: diagram di kiri, penjelasan di kanan.
            var material = Dim(root, "Panel Materi");
            var m = Box(material, "Kotak", new Vector2(920f, 580f));
            Set(panels, "materialTitle", Txt(m, "Judul", "", 26f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -22f), new Vector2(880f, 40f), FontStyles.Bold, centered: true));
            var diagram = Img(m, "Diagram", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -80f), new Vector2(420f, 250f), new Color(0.05f, 0.1f, 0.18f));
            Set(panels, "diagramArea", diagram.rectTransform);
            var concept = Txt(m, "Konsep", "", 15f, Accent, TextAlignmentOptions.TopLeft, new Vector2(30f, -345f), new Vector2(420f, 120f));
            Set(panels, "materialConcept", concept);
            var body = Txt(m, "Isi", "", 15f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(475f, -80f), new Vector2(415f, 410f));
            AutoSize(body, 11f);
            Set(panels, "materialBody", body);
            Set(panels, "materialClose", Btn(m, "Tutup", "MENGERTI, LANJUTKAN MISI", new Vector2(310f, -510f), new Vector2(300f, 50f), Primary, out _));
            Set(panels, "materialPanel", material.gameObject);

            // ---- Konsol jaringan di komputer guru.
            var console = Dim(root, "Panel Konsol");
            // Lebar + tinggi cukup untuk tabel ping 4×4 dan daftar penyebab gagal tanpa huruf mengecil.
            var c = Box(console, "Kotak", new Vector2(900f, 600f));
            Set(panels, "consoleTitle", Txt(c, "Judul", "", 20f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(860f, 34f), FontStyles.Bold, centered: true));
            var screen = Img(c, "Layar", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -66f), new Vector2(860f, 440f), new Color(0.01f, 0.06f, 0.04f));
            var log = Txt(screen.transform, "Log", "", 17f, Good, TextAlignmentOptions.TopLeft, Vector2.zero, Vector2.zero);
            Fill(log.rectTransform, 16f, 14f);
            log.lineSpacing = 8f;
            AutoSize(log, 12f);
            Set(panels, "consoleLog", log);
            Set(panels, "pingButton", Btn(c, "Ping", "PING TEST", new Vector2(20f, -524f), new Vector2(180f, 54f), Primary, out _));
            Set(panels, "faultButton", Btn(c, "Uji Ketahanan", "UJI KETAHANAN", new Vector2(215f, -524f), new Vector2(190f, 54f), Danger, out _));
            Set(panels, "restoreButton", Btn(c, "Pulihkan", "PULIHKAN KABEL", new Vector2(420f, -524f), new Vector2(190f, 54f), Secondary, out _));
            Set(panels, "consoleClose", Btn(c, "Tutup", "TUTUP", new Vector2(760f, -524f), new Vector2(120f, 54f), Secondary, out _));
            Set(panels, "consolePanel", console.gameObject);

            // ---- Hasil lab.
            var result = Dim(root, "Panel Hasil");
            var r = Box(result, "Kotak", new Vector2(640f, 560f));
            Set(panels, "resultTitle", Txt(r, "Judul", "", 26f, Good, TextAlignmentOptions.Center, new Vector2(0f, -22f), new Vector2(600f, 40f), FontStyles.Bold, centered: true));
            Set(panels, "starsText", Txt(r, "Bintang", "", 50f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -66f), new Vector2(600f, 64f), centered: true));
            Set(panels, "criteriaText", Txt(r, "Syarat Bintang", "", 14f, Muted, TextAlignmentOptions.Center, new Vector2(0f, -132f), new Vector2(600f, 26f), centered: true));
            string[] fields = { "efficiencyText", "connectivityText", "reliabilityText", "totalText" };
            string[] labels = { "EFISIENSI (30%)", "KONEKTIVITAS (40%)", "RELIABILITAS (30%)", "SKOR AKHIR" };
            for (int i = 0; i < 4; i++)
            {
                var card = Img(r, labels[i], new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f + i * 152f, -172f),
                    new Vector2(140f, 92f), i == 3 ? Primary : Secondary);
                Set(panels, fields[i], Txt(card.transform, "Nilai", "", 36f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -8f), new Vector2(140f, 48f), FontStyles.Bold, centered: true));
                Txt(card.transform, "Label", labels[i], 12f, Muted, TextAlignmentOptions.Center, new Vector2(0f, -60f), new Vector2(140f, 24f), centered: true);
            }
            var resultBody = Txt(r, "Isi", "", 17f, Color.white, TextAlignmentOptions.Center, new Vector2(30f, -280f), new Vector2(580f, 190f));
            AutoSize(resultBody, 12f);
            Set(panels, "resultBody", resultBody);
            Set(panels, "resultClose", Btn(r, "Lanjutkan", "LANJUTKAN", new Vector2(170f, -490f), new Vector2(300f, 50f), Primary, out _));
            Set(panels, "resultPanel", result.gameObject);

            // ---- Kuis singkat sesudah lab: soal, 4 pilihan, penjelasan, tombol lanjut.
            var quiz = Dim(root, "Panel Kuis");
            var q = Box(quiz, "Kotak", new Vector2(760f, 560f));
            Set(panels, "quizTitle", Txt(q, "Judul", "", 22f, Accent, TextAlignmentOptions.Center, new Vector2(0f, -20f), new Vector2(720f, 34f), FontStyles.Bold, centered: true));
            var question = Txt(q, "Soal", "", 23f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(40f, -66f), new Vector2(680f, 90f), FontStyles.Bold);
            AutoSize(question, 16f);
            Set(panels, "quizQuestion", question);
            var options = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                var option = Btn(q, $"Pilihan {i + 1}", "", new Vector2(40f, -164f - i * 62f), new Vector2(680f, 52f), Secondary, out var label);
                label.alignment = TextAlignmentOptions.Left;
                label.fontStyle = FontStyles.Normal;
                Fill(label.rectTransform, 20f, 4f);
                AutoSize(label, 13f);
                options[i] = option;
            }
            LabGreyboxBuilder.Assign(panels, "quizOptions", options);
            var feedback = Txt(q, "Penjelasan", "", 16f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(40f, -418f), new Vector2(680f, 66f));
            AutoSize(feedback, 12f);
            Set(panels, "quizFeedback", feedback);
            Set(panels, "quizNext", Btn(q, "Lanjut", "SOAL BERIKUTNYA", new Vector2(230f, -494f), new Vector2(300f, 50f), Primary, out _));
            Set(panels, "quizPanel", quiz.gameObject);
            quiz.gameObject.SetActive(false);

            // ---- Konfigurasi IP satu PC + command prompt mini.
            var ipPanel = Dim(root, "Panel IP");
            var p = Box(ipPanel, "Kotak", new Vector2(600f, 520f));
            Set(panels, "ipTitle", Txt(p, "Judul", "", 24f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -22f), new Vector2(560f, 36f), FontStyles.Bold, centered: true));
            Txt(p, "Label IP", "IP Address", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(50f, -88f), new Vector2(180f, 30f));
            Set(panels, "ipField", Input(p, "IP", "contoh 192.168.10.5", new Vector2(230f, -82f), new Vector2(320f, 40f)));
            Txt(p, "Label Mask", "Subnet Mask", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(50f, -140f), new Vector2(180f, 30f));
            Set(panels, "maskField", Input(p, "Mask", "255.255.255.0 atau /24", new Vector2(230f, -134f), new Vector2(320f, 40f)));
            Txt(p, "Label Gateway", "Default Gateway", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(50f, -192f), new Vector2(180f, 30f));
            Set(panels, "gatewayField", Input(p, "Gateway", "IP router, contoh 192.168.10.1", new Vector2(230f, -186f), new Vector2(320f, 40f)));
            Set(panels, "gatewayNote", Txt(p, "Catatan Gateway", "(dipelajari di Lab 7)", 16f, Muted, TextAlignmentOptions.Left, new Vector2(232f, -192f), new Vector2(320f, 30f), FontStyles.Italic).gameObject);
            var message = Txt(p, "Pesan", "", 15f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(50f, -232f), new Vector2(500f, 52f));
            AutoSize(message, 11f);
            Set(panels, "ipMessage", message);
            Set(panels, "ipSave", Btn(p, "Simpan", "SIMPAN", new Vector2(50f, -292f), new Vector2(240f, 46f), Primary, out _));
            Set(panels, "ipClose", Btn(p, "Tutup", "TUTUP", new Vector2(310f, -292f), new Vector2(240f, 46f), Secondary, out _));

            var prompt = Img(p, "Command Prompt", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -360f), new Vector2(540f, 140f), new Color(0.01f, 0.06f, 0.04f));
            Txt(prompt.transform, "Judul", "COMMAND PROMPT  ·  C:\\> ping", 14f, Good, TextAlignmentOptions.Left, new Vector2(16f, -10f), new Vector2(500f, 22f), FontStyles.Bold);
            Set(panels, "pingField", Input(prompt.transform, "Tujuan", "IP tujuan, contoh 192.168.10.3", new Vector2(16f, -38f), new Vector2(370f, 38f)));
            Set(panels, "pingFromPcButton", Btn(prompt.transform, "Ping", "PING", new Vector2(396f, -38f), new Vector2(128f, 38f), Primary, out _));
            var pingResult = Txt(prompt.transform, "Hasil", "", 14f, Good, TextAlignmentOptions.TopLeft, new Vector2(16f, -84f), new Vector2(508f, 50f));
            AutoSize(pingResult, 10f);
            Set(panels, "pingResult", pingResult);
            Set(panels, "ipPanel", ipPanel.gameObject);

            // ---- Konfigurasi router: dua interface, masing-masing IP + subnet mask.
            var routerPanel = Dim(root, "Panel Router");
            var rb = Box(routerPanel, "Kotak", new Vector2(640f, 440f));
            Set(panels, "routerTitle", Txt(rb, "Judul", "", 24f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -22f), new Vector2(600f, 36f), FontStyles.Bold, centered: true));
            Txt(rb, "Petunjuk", "Setiap interface menjadi gerbang (gateway) jaringan di sisinya, biasanya memakai host pertama, contoh 192.168.10.1.",
                14f, Muted, TextAlignmentOptions.TopLeft, new Vector2(40f, -64f), new Vector2(560f, 40f));
            var portLabels = new Object[2];
            var portIps = new Object[2];
            var portMasks = new Object[2];
            for (int i = 0; i < 2; i++)
            {
                float y = -112f - i * 110f;
                portLabels[i] = Txt(rb, $"Interface {i}", "", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(40f, y), new Vector2(560f, 28f));
                Txt(rb, $"Label IP {i}", "IP", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(40f, y - 40f), new Vector2(50f, 30f));
                portIps[i] = Input(rb, $"IP {i}", "contoh 192.168.10.1", new Vector2(90f, y - 36f), new Vector2(230f, 40f));
                Txt(rb, $"Label Mask {i}", "Mask", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(335f, y - 40f), new Vector2(65f, 30f));
                portMasks[i] = Input(rb, $"Mask {i}", "255.255.255.0", new Vector2(400f, y - 36f), new Vector2(200f, 40f));
            }
            LabGreyboxBuilder.Assign(panels, "portLabels", portLabels);
            LabGreyboxBuilder.Assign(panels, "portIpFields", portIps);
            LabGreyboxBuilder.Assign(panels, "portMaskFields", portMasks);
            var routerMessage = Txt(rb, "Pesan", "", 15f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(40f, -310f), new Vector2(560f, 50f));
            AutoSize(routerMessage, 11f);
            Set(panels, "routerMessage", routerMessage);
            Set(panels, "routerSave", Btn(rb, "Simpan", "SIMPAN", new Vector2(40f, -372f), new Vector2(270f, 46f), Primary, out _));
            Set(panels, "routerClose", Btn(rb, "Tutup", "TUTUP", new Vector2(330f, -372f), new Vector2(270f, 46f), Secondary, out _));
            Set(panels, "routerPanel", routerPanel.gameObject);
            routerPanel.gameObject.SetActive(false);

            material.gameObject.SetActive(false);
            console.gameObject.SetActive(false);
            result.gameObject.SetActive(false);
            ipPanel.gameObject.SetActive(false);
            return panels;
        }

        static TMP_InputField Input(Transform parent, string name, string placeholder, Vector2 pos, Vector2 size)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources { inputField = Sprite("UI/Skin/InputFieldBackground.psd") });
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var field = go.GetComponent<TMP_InputField>();
            field.characterLimit = 18;
            field.textComponent.fontSize = 18f;
            field.textComponent.color = new Color(0.08f, 0.1f, 0.15f);
            var hint = (TMP_Text)field.placeholder;
            hint.text = placeholder;
            hint.fontSize = 16f;
            return field;
        }

        static void AutoSize(TMP_Text text, float min)
        {
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = min;
        }

        static void Set(Object target, string field, Object value) => LabGreyboxBuilder.Assign(target, field, value);
    }
}
