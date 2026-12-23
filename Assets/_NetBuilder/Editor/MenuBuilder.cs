using NetBuilder.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static NetBuilder.EditorTools.LabGreyboxBuilder;

namespace NetBuilder.EditorTools
{
    /// <summary>Membuat UI menu utama, jeda, dan pengaturan (uGUI + TextMeshPro) beserta MenuController-nya.</summary>
    static class MenuBuilder
    {
        internal static readonly Color Ink = new Color(0.02f, 0.05f, 0.10f);
        internal static readonly Color Primary = new Color(0.15f, 0.47f, 0.93f);
        internal static readonly Color Secondary = new Color(0.16f, 0.22f, 0.32f);
        internal static readonly Color Danger = new Color(0.62f, 0.18f, 0.18f);
        internal static readonly Color Accent = new Color(0.49f, 0.83f, 0.99f);
        internal static readonly Color Muted = new Color(0.70f, 0.77f, 0.86f);

        internal static void Build(HUD hud, Object[] levels)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var canvasGo = new GameObject("Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;
            var menu = canvasGo.AddComponent<MenuController>();
            Assign(menu, "hudRoot", hud.gameObject);
            Assign(menu, "levels", levels);

            // ---- Menu utama: panel kiri di atas pemandangan lorong 3D.
            var main = Stretch(root, "Menu Utama");
            var side = Img(main, "Panel Kiri", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(470f, 0f),
                new Color(Ink.r, Ink.g, Ink.b, 0.9f));
            var title = Txt(side.transform, "Judul", "NETBUILDER", 58f, Color.white, TextAlignmentOptions.Left, new Vector2(48f, -140f), new Vector2(390f, 70f), FontStyles.Bold);
            title.textWrappingMode = TextWrappingModes.NoWrap; // dulu terpotong jadi "NETBUILDE / R"
            title.enableAutoSizing = true;
            title.fontSizeMax = 58f;
            title.fontSizeMin = 30f;
            var subtitle = Txt(side.transform, "Subjudul", "SIMULATOR", 26f, Accent, TextAlignmentOptions.Left, new Vector2(52f, -205f), new Vector2(400f, 34f), FontStyles.Bold);
            subtitle.characterSpacing = 18f;
            Assign(menu, "mainSide", side.rectTransform);
            Assign(menu, "subtitle", subtitle);
            Txt(side.transform, "Tagline", "Rancang, hubungkan, dan uji jaringan komputer\ndi laboratorium TKJ virtual.", 16f, Muted,
                TextAlignmentOptions.Left, new Vector2(52f, -255f), new Vector2(380f, 50f));
            var start = Btn(side.transform, "Mulai", "MULAI", new Vector2(52f, -340f), new Vector2(300f, 54f), Primary, out var startLabel);
            var settings = Btn(side.transform, "Pengaturan", "PENGATURAN", new Vector2(52f, -406f), new Vector2(300f, 50f), Secondary, out _);
            var credits = Btn(side.transform, "Kredit", "KREDIT", new Vector2(52f, -468f), new Vector2(300f, 50f), Secondary, out _);
            var quit = Btn(side.transform, "Keluar", "KELUAR", new Vector2(52f, -530f), new Vector2(300f, 50f), Secondary, out _);
            Txt(side.transform, "Kontrol", "WASD bergerak · Shift lari · Mouse melihat · E interaksi · Esc jeda", 13f, Muted,
                TextAlignmentOptions.Left, new Vector2(52f, -660f), new Vector2(520f, 24f));

            var listPanel = Img(main, "Progres Lab", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-32f, 32f),
                new Vector2(330f, 30f + 26f * levels.Length), new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            var labList = Txt(listPanel.transform, "Daftar", "", 17f, Color.white, TextAlignmentOptions.TopLeft, Vector2.zero, Vector2.zero);
            Fill(labList.rectTransform, 20f, 16f);

            Assign(menu, "mainPanel", main.gameObject);
            Assign(menu, "startButton", start);
            Assign(menu, "startLabel", startLabel);
            Assign(menu, "settingsButton", settings);
            Assign(menu, "quitButton", quit);
            Assign(menu, "labList", labList);

            // ---- Menu jeda.
            var pause = Dim(root, "Menu Jeda");
            var pauseBox = Box(pause, "Kotak", new Vector2(420f, 330f));
            Txt(pauseBox, "Judul", "JEDA", 34f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -40f), new Vector2(380f, 44f), FontStyles.Bold, centered: true);
            Assign(menu, "resumeButton", Btn(pauseBox, "Lanjutkan", "LANJUTKAN", new Vector2(60f, -110f), new Vector2(300f, 52f), Primary, out _));
            Assign(menu, "pauseSettingsButton", Btn(pauseBox, "Pengaturan", "PENGATURAN", new Vector2(60f, -174f), new Vector2(300f, 48f), Secondary, out _));
            Assign(menu, "mainMenuButton", Btn(pauseBox, "Menu Utama", "KEMBALI KE MENU UTAMA", new Vector2(60f, -234f), new Vector2(300f, 48f), Secondary, out _));
            Assign(menu, "pausePanel", pause.gameObject);

            // ---- Pengaturan.
            var settingsPanel = Dim(root, "Pengaturan");
            var box = Box(settingsPanel, "Kotak", new Vector2(600f, 480f));
            Txt(box, "Judul", "PENGATURAN", 30f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -36f), new Vector2(560f, 40f), FontStyles.Bold, centered: true);
            Txt(box, "Label Volume", "Volume Suara", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(60f, -100f), new Vector2(200f, 30f));
            Assign(menu, "volumeSlider", Sld(box, "Volume", new Vector2(280f, -107f), 0f, 1f));
            Txt(box, "Label Sensitivitas", "Sensitivitas Mouse", 18f, Color.white, TextAlignmentOptions.Left, new Vector2(60f, -150f), new Vector2(210f, 30f));
            Assign(menu, "sensitivitySlider", Sld(box, "Sensitivitas", new Vector2(280f, -157f), 0.25f, 2f));
            Assign(menu, "qualityButton", Btn(box, "Kualitas", "", new Vector2(60f, -210f), new Vector2(480f, 46f), Secondary, out var qualityLabel));
            Assign(menu, "qualityLabel", qualityLabel);
            Assign(menu, "fullscreenButton", Btn(box, "Layar Penuh", "", new Vector2(60f, -266f), new Vector2(480f, 46f), Secondary, out var fullscreenLabel));
            Assign(menu, "fullscreenLabel", fullscreenLabel);
            Assign(menu, "resetButton", Btn(box, "Reset", "", new Vector2(60f, -322f), new Vector2(480f, 46f), Danger, out var resetLabel));
            Assign(menu, "resetLabel", resetLabel);
            Assign(menu, "backButton", Btn(box, "Kembali", "KEMBALI", new Vector2(150f, -400f), new Vector2(300f, 50f), Primary, out _));
            Assign(menu, "settingsPanel", settingsPanel.gameObject);

            // ---- Kredit: pembuat dan sumber aset (semua CC0, dicatat juga di file SUMBER.txt).
            var creditsPanel = Dim(root, "Kredit");
            var cbox = Box(creditsPanel, "Kotak", new Vector2(720f, 580f));
            Txt(cbox, "Judul", "KREDIT", 30f, Color.white, TextAlignmentOptions.Center, new Vector2(0f, -32f), new Vector2(680f, 40f), FontStyles.Bold, centered: true);
            var creditsText = Txt(cbox, "Isi",
                "<size=120%><b>NetBuilder Simulator</b></size>\n" +
                "<color=#94A3B8>Game edukasi jaringan komputer untuk siswa SMK TKJ</color>\n\n" +
                "<color=#7DD3FC><b>Dibuat oleh</b></color>\n" +
                "Muhammad Rivalda Syahril\n" +
                "Mata Kuliah Game Edukasi · Universitas Negeri Padang\n\n" +
                "<color=#7DD3FC><b>Aset (lisensi CC0 / domain publik)</b></color>\n" +
                "Model karakter & efek suara: Kenney (kenney.nl)\n" +
                "Tekstur: Poly Haven (polyhaven.com)\n" +
                "Musik dari OpenGameArt.org: \"Upbeat Title Theme Loop\", \"Shine Blitz\" (Chris Murphy), \"Empacotatron\"\n" +
                "Suara Pak Arif: Microsoft Edge Text-to-Speech\n\n" +
                "<color=#94A3B8>Dibuat dengan Unity 6 · Semua tokoh dan sekolah dalam game ini fiktif.</color>",
                17f, Color.white, TextAlignmentOptions.Top, new Vector2(40f, -84f), new Vector2(640f, 400f));
            creditsText.enableAutoSizing = true;
            creditsText.fontSizeMax = 17f;
            creditsText.fontSizeMin = 12f;
            Assign(menu, "creditsButton", credits);
            Assign(menu, "creditsBackButton", Btn(cbox, "Kembali", "KEMBALI", new Vector2(210f, -506f), new Vector2(300f, 50f), Primary, out _));
            Assign(menu, "creditsPanel", creditsPanel.gameObject);

            pause.gameObject.SetActive(false);
            settingsPanel.gameObject.SetActive(false);
            creditsPanel.gameObject.SetActive(false);
        }

        /// <summary>Kanvas cerita (di atas HUD dan menu): bingkai film, kotak dialog, tombol lewati, sertifikat akhir.</summary>
        internal static void BuildStory(HUD hud)
        {
            var canvasGo = new GameObject("Cerita", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var story = canvasGo.AddComponent<StoryPlayer>();

            var screen = Stretch(canvasGo.transform, "Layar Cerita");
            var top = Img(screen, "Bingkai Atas", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero, Color.black);
            var bottom = Img(screen, "Bingkai Bawah", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero, Color.black);
            top.sprite = bottom.sprite = null;

            var certificate = Img(screen, "Sertifikat", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f),
                new Vector2(720f, 360f), new Color(0.98f, 0.95f, 0.86f));
            var gold = new Color(0.62f, 0.45f, 0.1f);
            Txt(certificate.transform, "Judul", "SERTIFIKAT", 46f, gold, TextAlignmentOptions.Center, new Vector2(0f, -30f), new Vector2(680f, 60f), FontStyles.Bold, centered: true)
                .characterSpacing = 12f;
            Txt(certificate.transform, "Gelar", "TEKNISI MUDA JARINGAN", 24f, Ink, TextAlignmentOptions.Center, new Vector2(0f, -100f), new Vector2(680f, 34f), FontStyles.Bold, centered: true);
            Txt(certificate.transform, "Isi", "Diberikan kepada siswa TKJ SMK Nusantara atas keberhasilan memulihkan\njaringan delapan ruangan sebelum ANBK: Bus, Ring, Star, Mesh, Hybrid,\nIP Address, Router, dan Subnetting.",
                17f, new Color(0.2f, 0.2f, 0.25f), TextAlignmentOptions.Center, new Vector2(0f, -150f), new Vector2(660f, 90f), centered: true);
            Txt(certificate.transform, "Tanda Tangan", "Pak Arif\n<size=70%>Kepala Lab TKJ</size>", 18f, Ink, TextAlignmentOptions.Center, new Vector2(0f, -270f), new Vector2(300f, 60f), FontStyles.Italic, centered: true);

            var box = Img(screen, "Kotak Dialog", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(980f, 170f),
                new Color(Ink.r, Ink.g, Ink.b, 0.93f));
            var speaker = Txt(box.transform, "Nama", "", 22f, Accent, TextAlignmentOptions.Left, new Vector2(28f, -14f), new Vector2(600f, 30f), FontStyles.Bold);
            var body = Txt(box.transform, "Teks", "", 21f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(28f, -48f), new Vector2(924f, 92f));
            body.enableAutoSizing = true;
            body.fontSizeMax = 21f;
            body.fontSizeMin = 14f;
            var hint = Txt(box.transform, "Petunjuk", "", 13f, Muted, TextAlignmentOptions.Right, new Vector2(600f, -142f), new Vector2(352f, 22f));

            var skip = Btn(screen, "Lewati", "LEWATI (Esc)", Vector2.zero, new Vector2(160f, 42f), Secondary, out _);
            var skipRect = (RectTransform)skip.transform;
            skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = Vector2.one;
            skipRect.anchoredPosition = new Vector2(-20f, -20f);

            Assign(story, "root", screen.gameObject);
            Assign(story, "topBar", top.rectTransform);
            Assign(story, "bottomBar", bottom.rectTransform);
            Assign(story, "speakerText", speaker);
            Assign(story, "bodyText", body);
            Assign(story, "hintText", hint);
            Assign(story, "skipButton", skip);
            Assign(story, "certificate", certificate.gameObject);
            Assign(story, "hudCanvas", hud.GetComponent<Canvas>());
            certificate.gameObject.SetActive(false);
            screen.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- helper

        internal static Sprite Sprite(string path) => AssetDatabase.GetBuiltinExtraResource<Sprite>(path);

        internal static RectTransform Stretch(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        internal static void Fill(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        internal static Image Img(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = Sprite("UI/Skin/UISprite.psd");
            img.type = Image.Type.Sliced;
            img.color = color;
            var rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return img;
        }

        /// <summary>Latar gelap penuh layar untuk panel di tengah.</summary>
        internal static RectTransform Dim(Transform parent, string name)
        {
            var dim = Img(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            dim.sprite = null;
            return dim.rectTransform;
        }

        /// <summary>Kotak di tengah layar; anak-anaknya diposisikan dari pojok kiri atas kotak.</summary>
        internal static Transform Box(RectTransform parent, string name, Vector2 size) =>
            Img(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size,
                new Color(Ink.r, Ink.g, Ink.b, 0.95f)).transform;

        /// <summary>Teks berposisi dari pojok kiri atas parent (atau tengah atas jika centered).</summary>
        internal static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align,
            Vector2 pos, Vector2 box, FontStyles style = FontStyles.Normal, bool centered = false)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = centered ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            return t;
        }

        internal static Button Btn(Transform parent, string name, string text, Vector2 pos, Vector2 size, Color color, out TMP_Text label)
        {
            var img = Img(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, Color.white);
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = color;
            colors.selectedColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.25f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.25f);
            button.colors = colors;
            var t = Txt(img.transform, "Teks", text, 19f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero, FontStyles.Bold);
            Fill(t.rectTransform, 8f, 4f);
            label = t;
            return button;
        }

        internal static Slider Sld(Transform parent, string name, Vector2 pos, float min, float max)
        {
            var go = DefaultControls.CreateSlider(new DefaultControls.Resources
            {
                standard = Sprite("UI/Skin/UISprite.psd"),
                background = Sprite("UI/Skin/Background.psd"),
                knob = Sprite("UI/Skin/Knob.psd"),
            });
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(260f, 20f);
            var slider = go.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect.GetComponent<Image>().color = Accent;
            return slider;
        }
    }
}
