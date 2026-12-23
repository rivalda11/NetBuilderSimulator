using System.Collections.Generic;
using System.Linq;
using NetBuilder.Audio;
using NetBuilder.Core;
using NetBuilder.Data;
using NetBuilder.Gameplay;
using NetBuilder.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using static NetBuilder.EditorTools.LabGreyboxBuilder;

namespace NetBuilder.EditorTools
{
    /// <summary>
    /// Membuat prefab perangkat (placeholder), 5 aset LevelDefinition (data prototype HTML + materi),
    /// lalu memasang HUD + panel misi, satu LevelSession per lab, Building, dan menu ke scene Gedung.
    /// Dipanggil oleh LabGreyboxBuilder.Build, atau lewat menu Perbarui Sistem Misi tanpa menyentuh ruangan/bake.
    /// </summary>
    public static class LevelSystemInstaller
    {
        const string PrefabDir = Root + "/Prefabs";
        const string LevelDir = Root + "/Data/Levels";
        const string MatDir = Root + "/Materials/Perangkat";

        [MenuItem("NetBuilder/Perbarui Sistem Misi (tanpa bake)")]
        static void Refresh()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!System.IO.File.Exists(ScenePath))
                {
                    EditorUtility.DisplayDialog("Gedung belum ada", "Jalankan dulu NetBuilder > Bangun Gedung (Lorong + Semua Lab).", "OK");
                    return;
                }
                if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath);
            }

            var gedung = GameObject.Find("Gedung");
            if (gedung == null || gedung.transform.Find($"Lab {Game.GameProgress.LabCount}") == null)
            {
                EditorUtility.DisplayDialog("Jumlah lab berubah",
                    $"Game sekarang punya {Game.GameProgress.LabCount} lab, tetapi scene Gedung belum. Jalankan NetBuilder > Bangun Gedung (Lorong + Semua Lab) sekali (perlu bake ulang).", "OK");
                return;
            }

            // Hapus sistem misi lama; ruangan, pintu, light probe, dan hasil bake tidak disentuh.
            foreach (var type in new[] { typeof(HUD), typeof(MenuController), typeof(Building), typeof(LevelSession), typeof(UnityEngine.EventSystems.EventSystem),
                         typeof(StoryPlayer), typeof(PakArif), typeof(ExamStudents) })
            foreach (var old in Object.FindObjectsByType(type, FindObjectsInactive.Include))
                if (old != null) Object.DestroyImmediate(((Component)old).gameObject);

            var building = GameObject.Find("Gedung").transform;
            var labs = new Transform[Game.GameProgress.LabCount];
            for (int i = 0; i < labs.Length; i++) labs[i] = building.Find($"Lab {i + 1}");
            Install(labs, addLightProbes: false);

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[NetBuilder] Sistem misi diperbarui. Ruangan dan pencahayaan tidak berubah, jadi tidak perlu bake ulang.");
        }

        internal static void Install(Transform[] labs, bool addLightProbes = true)
        {
            EnsureFolder(PrefabDir);
            EnsureFolder(LevelDir);

            var hud = BuildHud();
            var panels = MissionUiBuilder.Build(hud);
            Assign(Object.FindAnyObjectByType<Interactor>(), "hud", hud);
            Assign(Object.FindAnyObjectByType<Interactor>(), "outline", OutlineMaterial());
            var levels = BuildLevels();
            var prefabs = BuildPrefabs();

            var sessions = new Object[labs.Length];
            for (int i = 0; i < labs.Length; i++)
            {
                var session = new GameObject("Sesi Misi").AddComponent<LevelSession>();
                session.transform.SetParent(labs[i], false);
                Assign(session, "level", levels[i]);
                Assign(session, "hud", hud);
                Assign(session, "panels", panels);
                foreach (var kv in prefabs) Assign(session, kv.Key, kv.Value);
                PlaceSpots(session, labs[i]);
                if (addLightProbes) AddLightProbes(labs[i]);

                var board = FindDeep(labs[i], "Papan Tulis");
                var whiteboard = GetOrAdd<Whiteboard>(board);
                Assign(whiteboard, "session", session);
                BuildBoardCanvas(board, whiteboard);
                Assign(session, "whiteboard", board);
                var monitor = FindDeep(FindDeep(labs[i], "Meja Guru (Konsol)"), "Monitor");
                Assign(GetOrAdd<ConsoleTerminal>(monitor), "session", session);
                Assign(session, "console", monitor);

                var door = labs[i].GetComponentInChildren<LabDoor>();
                Assign(door, "level", levels[i]);
                Assign(door, "hud", hud);
                sessions[i] = session;
            }

            var director = new GameObject("Building").AddComponent<Building>();
            Assign(director, "hud", hud);
            Assign(director, "labs", sessions);

            MenuBuilder.Build(hud, levels);
            MenuBuilder.BuildStory(hud);
            BuildMentor(levels);
            BuildExamStudents(labs);
            AssignSounds();
            EnsureStarSprite();
            var quizError = NetBuilder.Game.QuizBank.Validate();
            if (quizError != null) Debug.LogError("[NetBuilder] Bank kuis: " + quizError);
        }

        const string StarDir = "Assets/_NetBuilder/Resources/Sprite Assets";

        /// <summary>
        /// Gambar bintang putih (PNG) + TMP sprite asset "Bintang" agar teks bisa menampilkan bintang lewat &lt;sprite&gt;;
        /// font bawaan TMP tidak punya glyph ★. Dibuat sekali saja.
        /// </summary>
        static void EnsureStarSprite()
        {
            string png = StarDir + "/Bintang.png";
            if (AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(StarDir + "/Bintang.asset") != null) return;
            EnsureFolder("Assets/_NetBuilder/Resources");
            EnsureFolder(StarDir);

            if (!System.IO.File.Exists(png))
            {
                const int size = 128, samples = 4;
                var points = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI / 2f + i * Mathf.PI / 5f, r = i % 2 == 0 ? 0.48f : 0.2f;
                    points[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.53f + Mathf.Sin(a) * r);
                }
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0; // supersampling 4×4 untuk tepi halus
                    for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                        if (Inside(points, new Vector2((x + (sx + 0.5f) / samples) / size, (y + (sy + 0.5f) / samples) / size))) hit++;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, hit / (float)(samples * samples)));
                }
                System.IO.File.WriteAllBytes(png, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(png);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(png);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(0.5f, 0.12f); // duduk di garis dasar teks, tidak turun ke bawah
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            // Menu bawaan TMP membuat sprite asset (tabel glyph + material) dari tekstur yang dipilih.
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            if (!EditorApplication.ExecuteMenuItem("Assets/Create/TextMeshPro/Sprite Asset")
                || AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(StarDir + "/Bintang.asset") == null)
                Debug.LogWarning("[NetBuilder] Sprite asset bintang gagal dibuat; bintang tampil sebagai ● ○.");
            Selection.activeObject = null;
        }

        /// <summary>Titik di dalam poligon (aturan even-odd).</summary>
        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y)
                    && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        /// <summary>Pak Arif (Kepala Lab TKJ) dari bentuk dasar, berdiri di lobi menghadap titik mulai pemain.</summary>
        static void BuildMentor(Object[] levels)
        {
            var floor = GameObject.Find("Lantai Lobi");
            if (floor == null)
            {
                Debug.LogWarning("[NetBuilder] Lobi belum ada, jadi Pak Arif tidak dibuat. Jalankan NetBuilder > Bangun Gedung (Lorong + Semua Lab).");
                return;
            }
            var lobby = floor.GetComponent<Renderer>().bounds;
            while (GameObject.Find("Pak Arif") is { } leftover) Object.DestroyImmediate(leftover); // sisa pemasangan yang gagal
            var npc = new GameObject("Pak Arif");
            npc.transform.position = new Vector3(-2.2f, 0f, lobby.min.z + 2.2f); // menghadap +Z, ke arah pemain yang mulai di lobi
            var body = new GameObject("Badan").transform;
            body.SetParent(npc.transform, false);
            if (MentorModel(body) == null) MentorPrimitives(body);

            var capsule = npc.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.975f, 0f);
            capsule.height = 1.95f;
            capsule.radius = 0.3f;

            var label = WorldLabel(npc, 2.2f, 0.9f);
            label.text = "Pak Arif\n<size=60%>Kepala Lab TKJ</size>";
            var news = WorldLabel(npc, 2.55f, 3f);
            news.text = "<b>!</b>";
            news.color = new Color(1f, 0.85f, 0.15f);

            var mentor = npc.AddComponent<PakArif>();
            Assign(mentor, "levels", levels);
            Assign(mentor, "body", body);
            Assign(mentor, "news", news);
        }

        /// <summary>
        /// Model Kenney (CC0) di Characters/ dengan skin Pak Arif (batik, kacamata) dan animasi idle berulang.
        /// Null bila filenya tidak ada; Pak Arif lalu dibuat dari bentuk dasar.
        /// </summary>
        static GameObject MentorModel(Transform body)
        {
            const string modelPath = CharDir + "/character-medium.fbx";
            if (!LegacyImport(modelPath, false)) return null;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            model.name = "Model Pak Arif";
            model.transform.SetParent(body, false);
            var mat = Mat("Pak Arif", Color.white, 0.2f, 0f, MatDir);
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CharDir + "/pak-arif.png");
            var renderers = model.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers) r.sharedMaterial = mat;

            // Satuan FBX tidak pasti dan bounds skinned mesh di editor terlalu besar, jadi ukur dari tulang:
            // kaki sampai ujung kepala ≈ 1,85 m (orang dewasa; mata di atas mata pemain 1,5 m) (rambut menambah sedikit), telapak kaki di lantai.
            float Min() => model.GetComponentsInChildren<Transform>().Min(t => t.position.y);
            float span = model.GetComponentsInChildren<Transform>().Max(t => t.position.y) - Min();
            if (span > 0.01f) model.transform.localScale *= 1.85f / span;
            model.transform.position += Vector3.up * (body.position.y - Min());

            // Impor Legacy memasang Animation di akar model; klip itu akan menimpa skala di atas, jadi dibuang.
            var rootAnim = model.GetComponent<Animation>();
            if (rootAnim != null) Object.DestroyImmediate(rootAnim);

            // Akar idle.fbx adalah tulang "Root" (di model ia satu tingkat di bawah), jadi animasi dipasang di sana.
            var rig = model.transform.Find("Root");
            var idle = Clip("idle.fbx");
            if (idle != null && rig != null)
            {
                var anim = rig.gameObject.AddComponent<Animation>();
                anim.AddClip(idle, "idle");
                var walk = Clip("walk.fbx"); // epilog: Pak Arif berjalan di lobi (PakArif.WalkNext)
                if (walk != null) anim.AddClip(walk, "walk");
                anim.clip = idle;
                anim.wrapMode = WrapMode.Loop;
                anim.playAutomatically = true;
            }
            else Debug.LogWarning("[NetBuilder] Klip idle Pak Arif tidak ditemukan; ia berdiri diam.");
            return model;
        }

        const string CharDir = Root + "/Characters";

        /// <summary>Impor FBX Kenney sebagai Legacy (klip langsung diputar komponen Animation) tanpa material bawaan.</summary>
        static bool LegacyImport(string path, bool loop)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter imp) return false;
            if (imp.animationType == ModelImporterAnimationType.Legacy && imp.materialImportMode == ModelImporterMaterialImportMode.None) return true;
            imp.animationType = ModelImporterAnimationType.Legacy;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            if (loop)
            {
                var takes = imp.defaultClipAnimations;
                foreach (var c in takes) { c.loopTime = true; c.wrapMode = WrapMode.Loop; }
                imp.clipAnimations = takes;
            }
            imp.SaveAndReimport();
            return true;
        }

        /// <summary>Klip animasi utama sebuah FBX di Characters/ (yang terpanjang: bukan pose 0 detik "Targeting Pose").</summary>
        static AnimationClip Clip(string file)
        {
            var path = $"{CharDir}/{file}";
            if (!LegacyImport(path, true)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview")).OrderByDescending(c => c.length).FirstOrDefault();
        }

        /// <summary>
        /// Siswa duduk mengerjakan ANBK di setiap kursi lab (kecuali kursi guru di konsol). Disembunyikan sampai semua ruangan pulih
        /// (ExamStudents). Pose duduk dibakar ke prefab: pose idle, paha diputar ke depan, lutut ditekuk, tangan ke keyboard.
        /// </summary>
        static void BuildExamStudents(Transform[] labs)
        {
            var idle = Clip("idle.fbx");
            var prefabs = new[]
            {
                StudentPrefab("Siswa Putra", "character-medium.fbx", "seragam-putra.png", idle),
                StudentPrefab("Siswa Putri", "character-feminine.fbx", "seragam-putri.png", idle),
            }.Where(p => p != null).ToArray();
            if (prefabs.Length == 0)
            {
                Debug.LogWarning("[NetBuilder] Model siswa tidak ada di Characters/, jadi epilog tanpa siswa ujian.");
                return;
            }

            var root = new GameObject("Siswa ANBK");
            var content = new GameObject("Isi");
            content.transform.SetParent(root.transform, false);
            int count = 0;
            foreach (var lab in labs)
            {
                var consoles = lab.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Meja Guru (Konsol)").ToArray();
                foreach (var chair in lab.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Kursi"))
                {
                    if (consoles.Any(c => Vector3.Distance(c.position, chair.position) < 1.2f)) continue;
                    var student = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[count++ % prefabs.Length], content.transform);
                    // Sandaran kursi di +Z lokalnya, jadi siswa menghadap -Z kursi (ke meja).
                    student.transform.SetPositionAndRotation(chair.position, chair.rotation * Quaternion.Euler(0f, 180f, 0f));
                }
            }
            Assign(root.AddComponent<ExamStudents>(), "content", content);
            content.SetActive(false);
            Debug.Log($"[NetBuilder] {count} siswa ANBK ditempatkan di kursi lab.");
        }

        static GameObject StudentPrefab(string name, string fbx, string skin, AnimationClip idle)
        {
            var path = $"{CharDir}/{fbx}";
            if (!LegacyImport(path, false)) return null;
            var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.name = "Model";
            foreach (var a in model.GetComponentsInChildren<Animation>()) Object.DestroyImmediate(a);
            var mat = Mat(name, Color.white, 0.2f, 0f, MatDir);
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharDir}/{skin}");
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;

            var rig = model.transform.Find("Root");
            if (rig != null && idle != null) idle.SampleAnimation(rig.gameObject, 0f); // tangan turun, bukan pose T

            var bones = model.GetComponentsInChildren<Transform>();
            float span = bones.Max(t => t.position.y) - bones.Min(t => t.position.y);
            if (span > 0.01f) model.transform.localScale *= 1.6f / span; // siswa ±1,6 m

            // Putar di sumbu kanan dunia (+X; model menghadap +Z), jadi tidak bergantung arah sumbu lokal tulang.
            void Turn(string bone, float degrees)
            {
                var t = bones.FirstOrDefault(b => b.name == bone);
                if (t != null) t.rotation = Quaternion.AngleAxis(degrees, Vector3.right) * t.rotation;
            }
            Turn("LeftUpLeg", -90f);
            Turn("RightUpLeg", -90f);
            Turn("LeftLeg", 90f);
            Turn("RightLeg", 90f);
            Turn("LeftArm", -50f);
            Turn("RightArm", -50f);
            Turn("LeftForeArm", -35f);
            Turn("RightForeArm", -35f);

            // Pinggul di atas dudukan kursi (tinggi 0,49 m), sedikit ke arah sandaran.
            var hips = bones.FirstOrDefault(b => b.name == "Hips");
            if (hips != null) model.transform.position += new Vector3(0f, 0.56f, -0.06f) - hips.position;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true; // bounds pose T tidak cocok dengan pose duduk

            var root = new GameObject(name);
            model.transform.SetParent(root.transform, true);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Cadangan bila model Kenney tidak ada.</summary>
        static void MentorPrimitives(Transform body)
        {
            var skin = Mat("Kulit", new Color(0.76f, 0.56f, 0.4f), 0.35f, 0f, MatDir);
            var shirt = Mat("Kemeja Batik", new Color(0.55f, 0.32f, 0.14f), 0.3f, 0f, MatDir);
            var pants = Mat("Celana", new Color(0.12f, 0.13f, 0.16f), 0.3f, 0f, MatDir);
            var dark = Mat("Rambut & Sepatu", new Color(0.05f, 0.045f, 0.045f), 0.5f, 0f, MatDir);
            foreach (int s in new[] { -1, 1 })
            {
                Box("Sepatu", new Vector3(s * 0.1f, 0.04f, 0.03f), new Vector3(0.12f, 0.08f, 0.26f), dark, body, false, false);
                Box("Kaki", new Vector3(s * 0.1f, 0.46f, 0f), new Vector3(0.15f, 0.8f, 0.17f), pants, body, false, false);
                Box("Lengan", new Vector3(s * 0.28f, 1.12f, 0f), new Vector3(0.11f, 0.56f, 0.13f), shirt, body, false, false);
                Box("Tangan", new Vector3(s * 0.28f, 0.79f, 0f), new Vector3(0.09f, 0.1f, 0.1f), skin, body, false, false);
            }
            Box("Badan", new Vector3(0f, 1.15f, 0f), new Vector3(0.45f, 0.62f, 0.25f), shirt, body, false, false);
            Box("Ikat Pinggang", new Vector3(0f, 0.86f, 0f), new Vector3(0.46f, 0.05f, 0.26f), dark, body, false, false);
            Box("Leher", new Vector3(0f, 1.5f, 0f), new Vector3(0.1f, 0.08f, 0.1f), skin, body, false, false);
            Prim(PrimitiveType.Sphere, "Kepala", new Vector3(0f, 1.65f, 0f), new Vector3(0.22f, 0.26f, 0.23f), skin, body, false, false);
            Prim(PrimitiveType.Sphere, "Rambut", new Vector3(0f, 1.73f, -0.01f), new Vector3(0.235f, 0.16f, 0.24f), dark, body, false, false);
            Box("Kacamata", new Vector3(0f, 1.67f, 0.113f), new Vector3(0.17f, 0.035f, 0.01f), dark, body, false, false);
        }

        /// <summary>
        /// Efek suara Kenney (CC0) di Audio/ dipasang ke AudioManager. Suara yang filenya tidak ada
        /// otomatis memakai versi sintesis (SoundSynth), jadi game tetap bersuara.
        /// </summary>
        static void AssignSounds()
        {
            var manager = Object.FindAnyObjectByType<AudioManager>();
            if (manager == null) return;
            var table = new (SoundId id, float volume, string[] files)[]
            {
                (SoundId.Footstep, 0.4f, Enumerable.Range(0, 10).Select(i => $"footstep0{i}.ogg").ToArray()),
                (SoundId.UiClick, 0.6f, new[] { "click_001.ogg" }),
                (SoundId.Hover, 0.3f, new[] { "rollover2.wav" }),
                (SoundId.Switch, 0.8f, new[] { "switch2.wav" }),
                (SoundId.Pickup, 0.8f, new[] { "handleSmallLeather.ogg", "handleSmallLeather2.ogg" }),
                (SoundId.Place, 0.9f, new[] { "bookPlace1.ogg", "bookPlace2.ogg", "bookPlace3.ogg" }),
                (SoundId.CablePlug, 0.9f, new[] { "metalClick.ogg", "metalLatch.ogg" }),
                (SoundId.Reject, 0.6f, new[] { "error_006.ogg" }),
                (SoundId.PingOk, 0.7f, new[] { "confirmation_002.ogg" }),
                (SoundId.PingFail, 0.6f, new[] { "error_002.ogg" }),
                (SoundId.Fault, 0.7f, new[] { "glitch_004.ogg" }),
                (SoundId.LevelComplete, 0.85f, new[] { "jingles_PIZZA00.ogg" }),
                (SoundId.Door, 0.8f, new[] { "doorOpen_1.ogg", "doorOpen_2.ogg" }),
            };
            var so = new SerializedObject(manager);
            var sounds = so.FindProperty("sounds");
            sounds.arraySize = table.Length;
            for (int i = 0; i < table.Length; i++)
            {
                var clips = table[i].files.Select(f => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{f}")).Where(c => c != null).ToArray();
                var entry = sounds.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("id").intValue = (int)table[i].id;
                entry.FindPropertyRelative("volume").floatValue = table[i].volume;
                var list = entry.FindPropertyRelative("clips");
                list.arraySize = clips.Length;
                for (int c = 0; c < clips.Length; c++) list.GetArrayElementAtIndex(c).objectReferenceValue = clips[c];
            }

            // Musik CC0: menu, saat bermain, dan menit terakhir. Di-stream agar tidak memakan RAM ±30 MB per lagu.
            foreach (var (field, file) in new[] { ("music", "musik_menu_title_in_game.ogg"), ("labMusic", "musik_lab_shine_blitz.ogg"),
                         ("hurryMusic", "musik_tegang_empacotatron.ogg") })
            {
                var path = $"{Root}/Audio/{file}";
                if (AssetImporter.GetAtPath(path) is AudioImporter importer && importer.defaultSampleSettings.loadType != AudioClipLoadType.Streaming)
                {
                    var settings = importer.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.Streaming;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
                so.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            so.FindProperty("menuMusicVolume").floatValue = 0.5f;
            so.FindProperty("gameMusicVolume").floatValue = 0.22f; // musik rekaman lebih padat dari sintesis: tetap pelan agar fokus
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Tulisan materi di permukaan papan tulis (3,6 × 1,2 m): canvas world space 1800 × 600 px, 1 px = 2 mm.
        /// Teks isi 34 px ≈ 7 cm, terbaca dari tengah kelas.
        /// </summary>
        static void BuildBoardCanvas(Transform board, Whiteboard whiteboard)
        {
            const string name = "Tulisan Papan Tulis";
            var old = board.parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvas.transform;
            rt.SetParent(board.parent, false);
            // Papan menghadap +Z (ke kelas); canvas UI terbaca dari arah −forward-nya, jadi diputar 180°.
            rt.SetPositionAndRotation(board.position + board.forward * (board.lossyScale.z / 2f + 0.003f), Quaternion.LookRotation(-board.forward));
            rt.sizeDelta = new Vector2(1800f, 600f);
            rt.localScale = Vector3.one * 0.002f;

            var ink = new Color(0.08f, 0.13f, 0.25f);
            var title = MenuBuilder.Txt(rt, "Judul", "", 54f, ink, TextAlignmentOptions.Left, new Vector2(40f, -26f), new Vector2(760f, 70f), FontStyles.Bold);
            var diagram = new GameObject("Diagram", typeof(RectTransform)).GetComponent<RectTransform>();
            diagram.SetParent(rt, false);
            diagram.anchorMin = diagram.anchorMax = diagram.pivot = new Vector2(0f, 1f);
            diagram.anchoredPosition = new Vector2(30f, -110f);
            diagram.sizeDelta = new Vector2(760f, 460f);
            var body = MenuBuilder.Txt(rt, "Isi", "", 34f, ink, TextAlignmentOptions.TopLeft, new Vector2(840f, -40f), new Vector2(920f, 470f));
            body.enableAutoSizing = true;
            body.fontSizeMax = 34f;
            body.fontSizeMin = 24f;
            MenuBuilder.Txt(rt, "Petunjuk", "Tekan E di papan untuk penjelasan lengkap", 22f, new Color(0.4f, 0.45f, 0.55f),
                TextAlignmentOptions.Right, new Vector2(840f, -540f), new Vector2(920f, 40f), FontStyles.Italic);

            Assign(whiteboard, "title", title);
            Assign(whiteboard, "body", body);
            Assign(whiteboard, "diagram", diagram);
            Assign(whiteboard, "rounded", MenuBuilder.Sprite("UI/Skin/UISprite.psd"));
        }

        static T GetOrAdd<T>(Transform t) where T : Component =>
            t.GetComponent<T>() != null ? t.GetComponent<T>() : t.gameObject.AddComponent<T>();

        static Transform FindDeep(Transform parent, string name)
        {
            foreach (var t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            throw new System.ArgumentException($"'{name}' tidak ditemukan di {parent.name}");
        }

        // ---------------------------------------------------------------- titik di scene

        static void PlaceSpots(LevelSession session, Transform lab)
        {
            var bench = FindDeep(lab, "Meja Instalasi");
            var benchTop = new GameObject("Titik Meja Instalasi").transform;
            benchTop.SetParent(session.transform, false);
            benchTop.SetPositionAndRotation(bench.position + Vector3.up * BenchHeight, bench.rotation);
            Assign(session, "bench", benchTop);

            // Rak terbuka ke arah −Z (tengah kelas); papan rak di y 0,55 / 1,0 / 1,45 m (tebal 2,5 cm).
            float[] boards = { 0.55f, 1.0f, 1.45f };
            Assign(session, "deviceSpots", Spots(session, FindDeep(lab, "Rak Gudang 1"), boards, new[] { -0.28f, 0.28f }));
            Assign(session, "supplySpots", Spots(session, FindDeep(lab, "Rak Gudang 2"), boards, new[] { -0.42f, -0.14f, 0.14f, 0.42f }));
        }

        static Object[] Spots(LevelSession session, Transform shelf, float[] boards, float[] xs)
        {
            var shelfName = shelf.name;
            var spots = new Object[boards.Length * xs.Length];
            int i = 0;
            foreach (float y in boards)
            foreach (float x in xs)
            {
                var t = new GameObject($"Titik {shelfName} {i + 1}").transform;
                t.SetParent(session.transform, false);
                t.SetPositionAndRotation(shelf.TransformPoint(new Vector3(x, y + 0.013f, -0.02f)), shelf.rotation * Quaternion.Euler(0f, 180f, 0f));
                spots[i++] = t;
            }
            return spots;
        }

        static void AddLightProbes(Transform lab)
        {
            var group = new GameObject("Light Probes").AddComponent<LightProbeGroup>();
            group.transform.SetParent(lab, false);
            var positions = new System.Collections.Generic.List<Vector3>();
            for (float x = -5.5f; x <= 5.51f; x += 1.1f)
            for (float z = -4f; z <= 4.01f; z += 1f)
            foreach (float y in new[] { 0.3f, 1.1f, 2.2f })
                positions.Add(new Vector3(x, y, z));
            group.probePositions = positions.ToArray(); // posisi lokal terhadap lab
        }

        // ---------------------------------------------------------------- data level (dari LEVELS di HTML)

        static Object[] BuildLevels()
        {
            var levels = new Object[Game.GameProgress.LabCount];
            levels[0] = Level(1, "Bus", TopologyType.Bus, 4, false,
                "Hubungkan empat PC ke satu backbone bersama. Pasang terminator pada kedua ujung backbone dan pastikan semua perangkat terhubung.",
                "Backbone, terminator, media bersama",
                new[]
                {
                    Slot("pc1", NodeType.PC, "PC 1", 1, "192.168.1.2", -1.5f, -0.3f),
                    Slot("pc2", NodeType.PC, "PC 2", 1, "192.168.1.3", -0.5f, -0.3f),
                    Slot("pc3", NodeType.PC, "PC 3", 1, "192.168.1.4", 0.5f, -0.3f),
                    Slot("pc4", NodeType.PC, "PC 4", 1, "192.168.1.5", 1.5f, -0.3f),
                    Slot("bus1", NodeType.Bus, "BACKBONE", 8, "192.168.1.254", 0f, 0.35f),
                },
                new[] { new Vector2(-1.87f, 0.35f), new Vector2(1.87f, 0.35f) });
            levels[1] = Level(2, "Ring", TopologyType.Ring, 4, false,
                "Susun empat PC menjadi satu lingkaran tertutup. Setiap PC harus memiliki dua tetangga dan tidak boleh ada kabel ganda.",
                "Siklus, dua tetangga, redundansi jalur",
                FourPcs(2));
            levels[2] = Level(3, "Star", TopologyType.Star, 3, false,
                "Hubungkan setiap PC langsung ke satu Switch pusat.",
                "Switch pusat, manajemen, single point of failure",
                new[]
                {
                    Slot("pc1", NodeType.PC, "PC 1", 1, "192.168.1.2", -1.4f, -0.3f),
                    Slot("pc2", NodeType.PC, "PC 2", 1, "192.168.1.3", 0f, -0.3f),
                    Slot("pc3", NodeType.PC, "PC 3", 1, "192.168.1.4", 1.4f, -0.3f),
                    Slot("sw1", NodeType.Switch, "SWITCH", 8, "192.168.1.1", 0f, 0.35f),
                });
            levels[3] = Level(4, "Mesh", TopologyType.Mesh, 6, true,
                "Hubungkan empat PC secara full mesh: setiap PC punya jalur langsung ke tiga PC lainnya, sehingga jaringan tetap tersambung saat satu kabel putus.",
                "Redundansi, jalur alternatif, reliabilitas",
                FourPcs(3));
            levels[4] = Level(5, "Hybrid", TopologyType.Hybrid, 6, true,
                "Gabungkan segmen Ring (PC 1–3) dengan segmen Star (Switch ke PC 1, PC 4, dan PC 5).",
                "Segmentasi, integrasi topologi, skalabilitas",
                new[]
                {
                    Slot("pc1", NodeType.PC, "PC 1", 3, "192.168.1.2", -1.2f, -0.3f),
                    Slot("pc2", NodeType.PC, "PC 2", 2, "192.168.1.3", -1.75f, 0.35f),
                    Slot("pc3", NodeType.PC, "PC 3", 2, "192.168.1.4", -0.45f, 0.35f),
                    Slot("pc4", NodeType.PC, "PC 4", 1, "192.168.1.5", 0.35f, -0.3f),
                    Slot("pc5", NodeType.PC, "PC 5", 1, "192.168.1.6", 1.5f, -0.3f),
                    Slot("sw1", NodeType.Switch, "SWITCH", 8, "192.168.1.1", 0.95f, 0.35f),
                });
            Lesson(levels[0],
                "<b>Apa itu?</b>\nSemua komputer berbagi <b>satu kabel utama</b> yang disebut <i>backbone</i>. Setiap PC disambungkan ke backbone lewat konektor (tap).\n\n" +
                "<b>Cara kerja</b>\nData yang dikirim satu PC merambat ke seluruh backbone. Setiap PC memeriksa alamat tujuan; hanya PC yang dituju yang menerima. " +
                "<b>Terminator</b> di kedua ujung menyerap sinyal agar tidak memantul kembali dan merusak data.\n\n" +
                "<b>Kelebihan</b>\n• Kabel paling sedikit dan murah\n• Mudah dipasang untuk jaringan kecil\n\n" +
                "<b>Kekurangan</b>\n• Backbone putus = seluruh jaringan mati\n• Sering terjadi tabrakan data (collision) saat ramai\n• Kerusakan sulit dilacak",
                "Bus hemat kabel, tetapi seluruh jaringan bergantung pada satu backbone dan kedua terminatornya.",
                "pc1-bus1", "pc2-bus1", "pc3-bus1", "pc4-bus1");
            Lesson(levels[1],
                "<b>Apa itu?</b>\nSetiap komputer tersambung ke <b>dua tetangga</b> sehingga semua perangkat membentuk <b>lingkaran tertutup</b>.\n\n" +
                "<b>Cara kerja</b>\nData berpindah dari satu PC ke PC berikutnya mengikuti lingkaran sampai tiba di tujuan. Pada <i>ring</i> dua arah, " +
                "data bisa memutar ke arah sebaliknya bila satu kabel putus.\n\n" +
                "<b>Kelebihan</b>\n• Tidak ada tabrakan data karena PC mendapat giliran\n• Kinerja stabil walau lalu lintas tinggi\n\n" +
                "<b>Kekurangan</b>\n• Menambah PC berarti memutus lingkaran sementara\n• Pada ring satu arah, satu titik putus menghentikan jaringan\n• Pelacakan kerusakan cukup rumit",
                "Ring menghubungkan setiap PC ke dua tetangga; lingkaran tertutup memberi jalur kedua saat satu kabel putus.",
                "pc1-pc2", "pc2-pc3", "pc3-pc4", "pc4-pc1");
            Lesson(levels[2],
                "<b>Apa itu?</b>\nSemua komputer tersambung langsung ke <b>satu perangkat pusat</b>, yaitu <b>switch</b>.\n\n" +
                "<b>Cara kerja</b>\nSwitch menerima data dari satu port lalu meneruskannya <b>hanya ke port PC tujuan</b>, sehingga jaringan tetap lancar. " +
                "Ini topologi yang paling banyak dipakai di lab sekolah dan kantor.\n\n" +
                "<b>Kelebihan</b>\n• Satu kabel putus hanya memutus satu PC\n• Mudah menambah atau melepas PC\n• Kerusakan mudah dilacak\n\n" +
                "<b>Kekurangan</b>\n• Switch rusak = semua PC terputus (<i>single point of failure</i>)\n• Butuh kabel lebih banyak daripada Bus",
                "Star memusatkan semua PC ke switch: mudah dikelola, tetapi switch menjadi satu titik kegagalan.",
                "pc1-sw1", "pc2-sw1", "pc3-sw1");
            Lesson(levels[3],
                "<b>Apa itu?</b>\nSetiap komputer tersambung <b>langsung ke semua komputer lain</b> (full mesh).\n\n" +
                "<b>Cara kerja</b>\nKarena ada banyak jalur, data selalu bisa memilih jalur lain bila satu kabel putus. Jumlah kabel = n × (n − 1) ÷ 2, " +
                "jadi 4 PC butuh 6 kabel dan setiap PC butuh 3 port.\n\n" +
                "<b>Kelebihan</b>\n• Paling andal: banyak jalur cadangan\n• Lalu lintas antar-PC tidak saling mengganggu\n\n" +
                "<b>Kekurangan</b>\n• Kabel dan port sangat banyak, sehingga mahal\n• Rumit dipasang dan dirawat\n• Biasanya dipakai di jaringan inti (backbone ISP/router)",
                "Mesh paling andal karena setiap PC punya jalur langsung ke semua PC lain, dengan biaya kabel dan port terbesar.",
                "pc1-pc2", "pc1-pc3", "pc1-pc4", "pc2-pc3", "pc2-pc4", "pc3-pc4");
            Lesson(levels[4],
                "<b>Apa itu?</b>\nGabungan <b>dua topologi atau lebih</b> dalam satu jaringan. Di lab ini: segmen <b>Ring</b> (PC 1–3) digabung dengan segmen <b>Star</b> (switch ke PC 1, 4, 5).\n\n" +
                "<b>Cara kerja</b>\nPC 1 menjadi penghubung kedua segmen. Data dari segmen Star melewati switch lalu PC 1 untuk masuk ke segmen Ring.\n\n" +
                "<b>Kelebihan</b>\n• Fleksibel: tiap bagian memakai topologi yang paling cocok\n• Mudah dikembangkan untuk gedung besar\n\n" +
                "<b>Kekurangan</b>\n• Desain dan pengelolaan lebih rumit\n• Titik penghubung antarsegmen (PC 1) menjadi bagian penting",
                "Hybrid menggabungkan keunggulan beberapa topologi; titik penghubung antarsegmen perlu dijaga.",
                "pc1-pc2", "pc2-pc3", "pc3-pc1", "sw1-pc1", "sw1-pc4", "sw1-pc5");

            // Ringkasan yang tertulis langsung di papan tulis: singkat agar terbaca dari tengah kelas.
            BoardText(levels[0],
                "<b>Cara kerja:</b> semua PC berbagi satu kabel utama (<b>backbone</b>). <b>Terminator</b> di kedua ujung mencegah sinyal memantul.",
                "Kabel paling sedikit, murah, mudah dipasang",
                "Backbone putus = semua PC terputus; rawan tabrakan data",
                "4 PC ke backbone + 2 terminator");
            BoardText(levels[1],
                "<b>Cara kerja:</b> setiap PC tersambung ke <b>dua tetangga</b> membentuk lingkaran; data berpindah dari PC ke PC.",
                "Tidak ada tabrakan data, kinerja stabil",
                "Menambah PC memutus lingkaran; ring satu arah mati bila satu titik putus",
                "4 PC, 4 kabel, tiap PC 2 tetangga");
            BoardText(levels[2],
                "<b>Cara kerja:</b> semua PC ke <b>switch pusat</b>; switch meneruskan data hanya ke PC tujuan.",
                "Satu kabel putus hanya memutus satu PC; mudah dikelola",
                "Switch rusak = semua PC terputus (single point of failure)",
                "3 PC langsung ke 1 switch");
            BoardText(levels[3],
                "<b>Cara kerja:</b> setiap PC tersambung <b>langsung ke semua PC lain</b>. Kabel = n × (n − 1) ÷ 2.",
                "Paling andal: banyak jalur cadangan",
                "Kabel dan port sangat banyak, mahal, rumit",
                "4 PC, 6 kabel, lalu uji ketahanan");
            BoardText(levels[4],
                "<b>Cara kerja:</b> gabungan topologi. <b>Ring</b> PC 1–3 + <b>Star</b> switch ke PC 1, 4, 5; PC 1 penghubungnya.",
                "Fleksibel, mudah dikembangkan",
                "Lebih rumit dirancang dan dikelola",
                "Ring + Star, 6 kabel, lalu uji ketahanan");

            // Lab 6: jaringan Star sudah terpasang; fokus ke IP address & subnet mask (PC 1 contoh benar, PC 2 kosong, PC 3 salah jaringan).
            var lab6 = Level(6, "IP Address", TopologyType.Star, 3, false,
                "Jaringan lab ini 192.168.10.0/24. Atur IP PC 2, temukan dan perbaiki kesalahan PC 3, lalu pastikan semua PC bisa saling ping.",
                "IP address unik, subnet mask, alamat jaringan & broadcast, satu jaringan",
                new[]
                {
                    IpSlot("pc1", "PC 1", "192.168.10.2", -1.4f),
                    IpSlot("pc2", "PC 2", "", 0f),
                    IpSlot("pc3", "PC 3", "192.168.20.4", 1.4f),
                    Slot("sw1", NodeType.Switch, "SWITCH", 8, "", 0f, 0.35f),
                });
            lab6.heading = "IP ADDRESS & SUBNET MASK";
            lab6.prebuilt = true;
            lab6.editableIp = true;
            lab6.network = "192.168.10.0/24";
            levels[5] = lab6;
            Lesson(lab6,
                "<b>IP address</b>\nAlamat unik setiap perangkat di jaringan: 32 bit yang ditulis sebagai <b>4 angka 0–255</b> dipisah titik, contoh <b>192.168.10.5</b>. " +
                "Dua perangkat tidak boleh memakai IP yang sama (<i>konflik IP</i>).\n\n" +
                "<b>Subnet mask</b>\nMenandai bagian <b>jaringan</b> dan bagian <b>host</b>. 255.255.255.0 (ditulis juga <b>/24</b>) berarti 3 angka pertama = jaringan, angka terakhir = host. " +
                "Jaringan 192.168.10.0/24 punya host .1 sampai .254.\n\n" +
                "<b>Alamat terlarang untuk komputer</b>\n• <b>.0</b> = alamat jaringan (host semua 0)\n• <b>.255</b> = alamat broadcast (host semua 1)\n\n" +
                "<b>Kapan dua PC bisa saling ping?</b>\n• Kabel/switch tersambung\n• IP unik\n• <b>Jaringan sama</b> dan subnet mask sama. PC di jaringan lain butuh <i>default gateway</i> (router), dipelajari di Lab 7.",
                "Komputer bisa berkomunikasi langsung jika IP-nya unik dan berada di jaringan yang sama dengan subnet mask yang sama.",
                "pc1-sw1", "pc2-sw1", "pc3-sw1");
            lab6.board =
                "<b>IP address:</b> alamat unik tiap PC, 4 angka 0–255 (contoh 192.168.10.5).\n" +
                "<b>Subnet mask</b> 255.255.255.0 (/24): 3 angka pertama = <b>jaringan</b>, angka terakhir = <b>host</b>.\n\n" +
                "<color=#15803D><b>Boleh:</b></color> host .1 – .254, setiap PC berbeda\n" +
                "<color=#B91C1C><b>Dilarang:</b></color> .0 (alamat jaringan), .255 (broadcast), IP ganda\n\n" +
                "<color=#1D4ED8><b>Misi:</b></color> semua PC di 192.168.10.0/24 dan saling ping";

            // Lab 7: dua jaringan dihubungkan router (siap pakai). Interface router kosong, PC 1 tanpa gateway, PC 4 gateway salah jaringan.
            var lab7 = Level(7, "Router", TopologyType.Star, 6, false,
                "Atur IP kedua interface router, isi default gateway PC 1, dan perbaiki gateway PC 4 yang salah, sampai semua PC di kedua jaringan saling ping.",
                "Router, interface, default gateway, komunikasi antar-jaringan",
                new[]
                {
                    IpSlot("pc1", "PC 1", "192.168.10.2", -1.7f, ""),
                    IpSlot("pc2", "PC 2", "192.168.10.3", -0.8f, "192.168.10.1"),
                    IpSlot("pc3", "PC 3", "192.168.20.2", 0.8f, "192.168.20.1"),
                    IpSlot("pc4", "PC 4", "192.168.20.3", 1.7f, "192.168.10.1"),
                    Slot("swA", NodeType.Switch, "SWITCH A", 8, "", -1.25f, 0.35f),
                    Slot("swB", NodeType.Switch, "SWITCH B", 8, "", 1.25f, 0.35f),
                    new LevelDefinition.Slot
                    {
                        id = "r1", type = NodeType.Router, label = "ROUTER", ports = 2, ip = "", position = new Vector2(0f, 0.35f),
                        interfaces = new[]
                        {
                            new LevelDefinition.RouterPort { name = "Gi0/0", neighbor = "swA", ip = "", network = "192.168.10.0/24" },
                            new LevelDefinition.RouterPort { name = "Gi0/1", neighbor = "swB", ip = "", network = "192.168.20.0/24" },
                        },
                    },
                });
            lab7.heading = "DEFAULT GATEWAY & ROUTER";
            lab7.prebuilt = true;
            lab7.editableIp = true;
            levels[6] = lab7;
            // Urutan diagram menentukan port fisik router: swA-r1 lebih dulu, jadi port kiri = Gi0/0.
            Lesson(lab7,
                "<b>Kenapa butuh router?</b>\nPC hanya bisa mengirim langsung ke PC di <b>jaringan yang sama</b>. Untuk menjangkau jaringan lain, paket diserahkan ke <b>router</b>, perangkat yang menghubungkan dua jaringan atau lebih.\n\n" +
                "<b>Interface router</b>\nSetiap port router (misalnya <b>Gi0/0</b> dan <b>Gi0/1</b>) punya IP sendiri, dan setiap interface berada di <b>jaringan yang berbeda</b>. " +
                "Di lab ini Gi0/0 tersambung ke Switch A = <b>Jaringan A</b> (biru, 192.168.10.0/24) dan Gi0/1 ke Switch B = <b>Jaringan B</b> (oranye, 192.168.20.0/24). " +
                "Warna kabel dan alas di meja menunjukkan jaringannya.\n\n" +
                "<b>Default gateway</b>\nAlamat yang dituju PC bila tujuan berada di luar jaringannya. Gateway harus <b>IP interface router di jaringan PC itu sendiri</b>: " +
                "PC di 192.168.10.x memakai 192.168.10.1, PC di 192.168.20.x memakai 192.168.20.1.\n\n" +
                "<b>Perjalanan ping PC 1 → PC 3</b>\n1. PC 1 melihat 192.168.20.2 di luar jaringannya, lalu mengirim ke gateway\n2. Router meneruskan paket lewat Gi0/1\n" +
                "3. PC 3 membalas lewat gateway-nya sendiri\nSatu gateway salah saja sudah membuat ping gagal.",
                "Router menghubungkan jaringan yang berbeda; setiap PC butuh default gateway berupa IP interface router di jaringannya sendiri.",
                "pc1-swA", "pc2-swA", "swA-r1", "r1-swB", "swB-pc3", "swB-pc4");
            lab7.board =
                "<b>Router</b> menghubungkan jaringan berbeda; tiap <b>interface</b> punya IP di jaringannya.\n" +
                "<b>Default gateway</b> = IP interface router di jaringan PC itu sendiri.\n\n" +
                "<color=#2563EB><b>Jaringan A (biru)</b></color> PC 1, PC 2 · 192.168.10.0/24 → Gi0/0\n" +
                "<color=#EA580C><b>Jaringan B (oranye)</b></color> PC 3, PC 4 · 192.168.20.0/24 → Gi0/1\n" +
                "Gateway = host pertama jaringan itu (.1)\n\n" +
                "<color=#1D4ED8><b>Misi:</b></color> atur router & gateway, semua PC saling ping";

            // Lab 8: blok 192.168.30.0/24 dibagi dua subnet /25. PC 1 & PC 3 contoh benar, PC 2 mask masih /24, PC 4 IP-nya milik subnet A padahal di sisi B.
            const string Half = "255.255.255.128";
            var lab8 = Level(8, "Subnetting", TopologyType.Star, 6, false,
                "Blok 192.168.30.0/24 dibagi dua subnet /25. Atur interface router, lalu perbaiki PC yang mask atau IP-nya tidak sesuai subnet, sampai semua PC saling ping.",
                "Subnet mask /25, alamat jaringan & broadcast, rentang host, membagi satu blok menjadi beberapa subnet",
                new[]
                {
                    IpSlot("pc1", "PC 1", "192.168.30.10", -1.7f, "192.168.30.1", Half),
                    IpSlot("pc2", "PC 2", "192.168.30.20", -0.8f, "192.168.30.1"),
                    IpSlot("pc3", "PC 3", "192.168.30.140", 0.8f, "192.168.30.129", Half),
                    IpSlot("pc4", "PC 4", "192.168.30.100", 1.7f, "192.168.30.129", Half),
                    Slot("swA", NodeType.Switch, "SWITCH A", 8, "", -1.25f, 0.35f),
                    Slot("swB", NodeType.Switch, "SWITCH B", 8, "", 1.25f, 0.35f),
                    new LevelDefinition.Slot
                    {
                        id = "r1", type = NodeType.Router, label = "ROUTER", ports = 2, ip = "", position = new Vector2(0f, 0.35f),
                        interfaces = new[]
                        {
                            new LevelDefinition.RouterPort { name = "Gi0/0", neighbor = "swA", ip = "", mask = "", network = "192.168.30.0/25" },
                            new LevelDefinition.RouterPort { name = "Gi0/1", neighbor = "swB", ip = "", mask = "", network = "192.168.30.128/25" },
                        },
                    },
                });
            lab8.heading = "SUBNETTING";
            lab8.prebuilt = true;
            lab8.editableIp = true;
            levels[7] = lab8;
            Lesson(lab8,
                "<b>Kenapa subnetting?</b>\nSatu blok alamat dibagi menjadi beberapa jaringan kecil (<b>subnet</b>), misalnya satu per ruangan. Tiap subnet terpisah dan dihubungkan router.\n\n" +
                "<b>Membagi /24 menjadi dua /25</b>\nMask <b>255.255.255.128</b> (/25) meminjam 1 bit host, sehingga angka terakhir dibagi per <b>128</b> alamat:\n" +
                "• Subnet A: 192.168.30.<b>0</b> – .127 → host <b>.1 – .126</b>\n• Subnet B: 192.168.30.<b>128</b> – .255 → host <b>.129 – .254</b>\n\n" +
                "<b>Alamat terlarang untuk PC</b>\nAlamat pertama tiap subnet = alamat jaringan (.0 dan .128), alamat terakhir = broadcast (.127 dan .255). Gateway biasanya host pertama: <b>.1</b> dan <b>.129</b>.\n\n" +
                "<b>Syarat ping lancar</b>\nSemua perangkat dalam satu subnet memakai <b>mask yang sama</b> (/25) dan IP di <b>rentang subnetnya sendiri</b>. PC dengan mask /24 mengira seluruh .0–.255 satu jaringan, jadi tidak memakai gateway.",
                "Subnetting membagi satu blok IP menjadi beberapa jaringan; setiap perangkat harus memakai mask yang sama dan IP di rentang subnet tempat kabelnya tersambung.",
                "pc1-swA", "pc2-swA", "swA-r1", "r1-swB", "swB-pc3", "swB-pc4");
            lab8.board =
                "Blok <b>192.168.30.0/24</b> dibagi 2 dengan mask <b>255.255.255.128 (/25)</b>.\n\n" +
                "<color=#2563EB><b>Jaringan A (biru)</b></color> .0/25 · host .1–.126 · gateway .1\n" +
                "<color=#EA580C><b>Jaringan B (oranye)</b></color> .128/25 · host .129–.254 · gateway .129\n" +
                "<color=#B91C1C><b>Dilarang untuk PC:</b></color> .0, .127, .128, .255\n\n" +
                "<color=#1D4ED8><b>Misi:</b></color> router & semua PC sesuai subnet, saling ping";

            for (int i = 0; i < levels.Length; i++)
                ((LevelDefinition)levels[i]).room = RoomNames[i % RoomNames.Length];
            return levels;
        }

        static void BoardText(Object asset, string how, string pro, string con, string mission)
        {
            var level = (LevelDefinition)asset;
            level.board = $"{how}\n\n<color=#15803D><b>+ Kelebihan:</b></color> {pro}\n<color=#B91C1C><b>− Kekurangan:</b></color> {con}\n\n<color=#1D4ED8><b>Misi:</b></color> {mission}";
            EditorUtility.SetDirty(level);
        }

        static void Lesson(Object asset, string material, string summary, params string[] diagram)
        {
            var level = (LevelDefinition)asset;
            level.material = material;
            level.summary = summary;
            level.diagram = diagram;
            EditorUtility.SetDirty(level);
        }

        static LevelDefinition.Slot IpSlot(string id, string label, string ip, float x, string gateway = "", string mask = "255.255.255.0") =>
            new LevelDefinition.Slot { id = id, type = NodeType.PC, label = label, ports = 1, ip = ip, mask = mask, gateway = gateway, position = new Vector2(x, -0.3f) };

        static LevelDefinition.Slot[] FourPcs(int ports) => new[]
        {
            Slot("pc1", NodeType.PC, "PC 1", ports, "192.168.1.2", -1.2f, -0.3f),
            Slot("pc2", NodeType.PC, "PC 2", ports, "192.168.1.3", 1.2f, -0.3f),
            Slot("pc3", NodeType.PC, "PC 3", ports, "192.168.1.4", 1.2f, 0.35f),
            Slot("pc4", NodeType.PC, "PC 4", ports, "192.168.1.5", -1.2f, 0.35f),
        };

        static LevelDefinition.Slot Slot(string id, NodeType type, string label, int ports, string ip, float x, float z) =>
            new LevelDefinition.Slot { id = id, type = type, label = label, ports = ports, ip = ip, position = new Vector2(x, z) };

        static LevelDefinition Level(int number, string title, TopologyType topology, int cables, bool fault, string brief,
            string concept, LevelDefinition.Slot[] slots, Vector2[] terminators = null)
        {
            var path = $"{LevelDir}/Level {number:00} {title}.asset";
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            if (level == null)
            {
                level = ScriptableObject.CreateInstance<LevelDefinition>();
                AssetDatabase.CreateAsset(level, path);
            }
            level.number = number;
            level.title = title;
            level.heading = "TOPOLOGI " + title.ToUpper();
            level.prebuilt = false;
            level.editableIp = false;
            level.network = "";
            level.topology = topology;
            level.cables = cables;
            level.faultRequired = fault;
            level.brief = brief;
            level.concept = concept;
            level.budget = 1500000;
            level.cableQuota = 120;
            level.slots = slots;
            level.terminatorSlots = terminators ?? new Vector2[0];
            EditorUtility.SetDirty(level);
            return level;
        }

        // ---------------------------------------------------------------- prefab placeholder (diganti model Blender nanti)

        /// <returns>Nama field LevelSession → prefab/material yang dipasang ke tiap sesi.</returns>
        static Dictionary<string, Object> BuildPrefabs()
        {
            var refs = new Dictionary<string, Object>();
            var casing = Mat("Casing PC", new Color(0.82f, 0.83f, 0.84f), 0.45f, 0f, MatDir);
            var dark = Mat("Plastik Gelap", new Color(0.08f, 0.08f, 0.09f), 0.55f, 0f, MatDir);
            var port = Mat("Port RJ45", new Color(0.02f, 0.02f, 0.02f), 0.3f, 0f, MatDir);
            var screen = Emissive("Layar PC", new Color(0.03f, 0.07f, 0.14f), 1f, MatDir); // latar gelap ala command prompt
            var led = Emissive("LED Perangkat", new Color(0.25f, 1f, 0.4f), 2.5f, MatDir);
            var switchBody = Mat("Badan Switch", new Color(0.20f, 0.28f, 0.38f), 0.5f, 0.5f, MatDir);
            var coax = Mat("Kabel Koaksial", new Color(0.12f, 0.12f, 0.13f), 0.4f, 0f, MatDir);
            var clamp = Mat("Logam Klem", new Color(0.72f, 0.74f, 0.77f), 0.6f, 0.8f, MatDir);
            var yellow = Mat("Terminator", new Color(0.95f, 0.75f, 0.15f), 0.5f, 0.6f, MatDir);
            var cardboard = Mat("Kardus", new Color(0.72f, 0.55f, 0.36f), 0.15f, 0f, MatDir);
            var cable = Mat("Kabel UTP", new Color(0.15f, 0.45f, 0.85f), 0.35f, 0f, MatDir);
            var slotMat = MakeTransparent(Emissive("Penanda Slot", new Color(0.2f, 0.85f, 1f, 0.35f), 0.8f, MatDir));
            refs["cableMaterial"] = cable;
            refs["faultMaterial"] = Emissive("Kabel Putus", new Color(1f, 0.15f, 0.12f), 1.5f, MatDir);
            var glow = Emissive("Cahaya Kuning", new Color(1f, 0.85f, 0.2f), 4f, MatDir);
            refs["packetMaterial"] = glow;
            refs["confettiMaterial"] = ConfettiMaterial();

            // Penanda tujuan: berlian kuning menyala yang melayang di atas langkah berikutnya.
            var goal = new GameObject("Penanda Tujuan");
            var diamond = Box("Berlian", Vector3.zero, Vector3.one * 0.13f, glow, goal.transform, false, false);
            diamond.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            diamond.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            goal.AddComponent<ObjectiveMarker>();
            refs["markerPrefab"] = Save<ObjectiveMarker>(goal, "Penanda Tujuan");

            // PC: monitor + tower + keyboard, tapak ±0,7 × 0,5 m, menghadap +Z, pivot di dasar.
            var pc = new GameObject("PC");
            var v = Visual(pc);
            Box("Kaki Monitor", new Vector3(-0.1f, 0.01f, -0.08f), new Vector3(0.2f, 0.02f, 0.15f), dark, v, false, false);
            Box("Leher Monitor", new Vector3(-0.1f, 0.13f, -0.11f), new Vector3(0.04f, 0.22f, 0.03f), dark, v, false, false);
            Box("Bingkai Monitor", new Vector3(-0.1f, 0.32f, -0.09f), new Vector3(0.5f, 0.3f, 0.03f), dark, v, false, false);
            Box("Layar", new Vector3(-0.1f, 0.32f, -0.074f), new Vector3(0.47f, 0.27f, 0.002f), screen, v, false, false);
            Box("Keyboard", new Vector3(-0.12f, 0.012f, 0.13f), new Vector3(0.42f, 0.024f, 0.14f), dark, v, false, false);
            Box("Mouse", new Vector3(0.18f, 0.015f, 0.13f), new Vector3(0.05f, 0.03f, 0.09f), dark, v, false, false);
            Box("Tower", new Vector3(0.26f, 0.19f, -0.06f), new Vector3(0.17f, 0.38f, 0.36f), casing, v, false, false);
            Box("Lampu Power", new Vector3(0.26f, 0.33f, 0.121f), new Vector3(0.012f, 0.012f, 0.004f), led, v, false, false);
            var pcPorts = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var p = Anchor(pc, $"Port {i + 1}", new Vector3(0.26f, 0.08f + i * 0.045f, -0.241f), Quaternion.Euler(0f, 180f, 0f));
                Box("Lubang RJ45", new Vector3(0f, 0f, -0.002f), new Vector3(0.03f, 0.02f, 0.006f), port, p, false, false);
                pcPorts[i] = p;
            }
            // Teks layar menghadap +Z (ke arah pengguna PC); TextMeshPro terbaca dari −Z lokalnya, jadi diputar 180°.
            var screenText = new GameObject("Teks Layar", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            screenText.transform.SetParent(pc.transform, false);
            screenText.transform.SetLocalPositionAndRotation(new Vector3(-0.1f, 0.32f, -0.071f), Quaternion.Euler(0f, 180f, 0f));
            screenText.rectTransform.sizeDelta = new Vector2(0.43f, 0.24f);
            screenText.alignment = TextAlignmentOptions.TopLeft;
            screenText.textWrappingMode = TextWrappingModes.NoWrap;
            screenText.enableAutoSizing = true;
            screenText.fontSizeMax = 0.22f;
            screenText.fontSizeMin = 0.08f;
            screenText.color = new Color(0.85f, 0.95f, 0.9f);
            SaveDevice(pc, "PC", pcPorts, WorldLabel(pc, 0.68f, 0.9f), new Vector3(0f, 0.24f, 0f), new Vector3(0.72f, 0.48f, 0.5f), refs, "pcPrefab", screenText);

            // Switch 8 port desktop. Port menghadap −Z (ke arah baris PC) agar kabel pendek dan tidak memutar;
            // port 1 di +X = kiri bila dilihat dari sisi keyboard.
            var sw = new GameObject("Switch");
            v = Visual(sw);
            Box("Badan", new Vector3(0f, 0.02f, 0f), new Vector3(0.30f, 0.04f, 0.18f), switchBody, v, false, false);
            var swPorts = new Object[8];
            for (int i = 0; i < 8; i++)
            {
                float x = 0.105f - i * 0.03f;
                Box("Lubang RJ45", new Vector3(x, 0.017f, -0.0905f), new Vector3(0.022f, 0.016f, 0.004f), port, v, false, false);
                Box("LED", new Vector3(x, 0.033f, -0.0905f), new Vector3(0.006f, 0.004f, 0.003f), led, v, false, false);
                swPorts[i] = Anchor(sw, $"Port {i + 1}", new Vector3(x, 0.017f, -0.092f), Quaternion.Euler(0f, 180f, 0f));
            }
            SaveDevice(sw, "Switch", swPorts, WorldLabel(sw, 0.25f, 0.9f), new Vector3(0f, 0.07f, 0f), new Vector3(0.36f, 0.15f, 0.24f), refs, "switchPrefab");

            // Router: badan pipih + dua antena; port menghadap −Z (ke baris PC), port 1 = Gi0/0 di +X (kiri dari sisi keyboard).
            var routerBody = Mat("Badan Router", new Color(0.10f, 0.34f, 0.30f), 0.5f, 0.4f, MatDir);
            var router = new GameObject("Router");
            v = Visual(router);
            Box("Badan", new Vector3(0f, 0.025f, 0f), new Vector3(0.34f, 0.05f, 0.22f), routerBody, v, false, false);
            foreach (float x in new[] { -0.13f, 0.13f })
                Box("Antena", new Vector3(x, 0.13f, 0.1f), new Vector3(0.015f, 0.17f, 0.015f), dark, v, false, false);
            var routerPorts = new Object[2];
            for (int i = 0; i < 2; i++)
            {
                float x = 0.06f - i * 0.12f;
                Box("Lubang RJ45", new Vector3(x, 0.022f, -0.1105f), new Vector3(0.022f, 0.016f, 0.004f), port, v, false, false);
                Box("LED", new Vector3(x, 0.04f, -0.1105f), new Vector3(0.006f, 0.004f, 0.003f), led, v, false, false);
                routerPorts[i] = Anchor(router, $"Port {i + 1}", new Vector3(x, 0.022f, -0.112f), Quaternion.Euler(0f, 180f, 0f));
            }
            SaveDevice(router, "Router", routerPorts, WorldLabel(router, 0.42f, 0.9f), new Vector3(0f, 0.07f, 0f), new Vector3(0.38f, 0.15f, 0.26f), refs, "routerPrefab");

            // Backbone Bus: kabel koaksial 3,6 m dengan 8 klem tap (port menghadap atas).
            var bus = new GameObject("Bus Backbone");
            v = Visual(bus);
            Box("Kabel Koaksial", new Vector3(0f, 0.025f, 0f), new Vector3(3.6f, 0.025f, 0.025f), coax, v, false, false);
            foreach (float x in new[] { -1.8f, 1.8f })
                Box("Konektor Ujung", new Vector3(x, 0.025f, 0f), new Vector3(0.05f, 0.035f, 0.035f), clamp, v, false, false);
            var busPorts = new Object[8];
            for (int i = 0; i < 8; i++)
            {
                float x = -1.5f + i * 3f / 7f;
                Box("Klem Tap", new Vector3(x, 0.03f, 0f), new Vector3(0.04f, 0.05f, 0.045f), clamp, v, false, false);
                busPorts[i] = Anchor(bus, $"Tap {i + 1}", new Vector3(x, 0.056f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            }
            SaveDevice(bus, "Bus Backbone", busPorts, WorldLabel(bus, 0.25f, 0.9f), new Vector3(0f, 0.05f, 0f), new Vector3(3.7f, 0.12f, 0.12f), refs, "busPrefab");

            // Terminator terpasang (bukan node jaringan, hanya penutup ujung backbone).
            var term = new GameObject("Terminator");
            v = Visual(term);
            Cylinder("Badan", new Vector3(0f, 0.025f, 0f), new Vector3(0.035f, 0.03f, 0.035f), Quaternion.Euler(0f, 0f, 90f), yellow, v);
            refs["terminatorPrefab"] = Save<Transform>(term, "Terminator").gameObject;

            // Benda di gudang.
            var box = new GameObject("Kardus Perangkat");
            Box("Kardus", new Vector3(0f, 0.15f, 0f), new Vector3(0.40f, 0.30f, 0.34f), cardboard, Visual(box), false, false);
            var boxLabel = WorldLabel(box, 0.16f, 1.1f, billboard: false);
            boxLabel.transform.localPosition = new Vector3(0f, 0.16f, 0.172f);
            boxLabel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            boxLabel.color = new Color(0.15f, 0.1f, 0.05f);
            SavePickup(box, "Kardus Perangkat", boxLabel, new Vector3(0f, 0.15f, 0f), new Vector3(0.40f, 0.30f, 0.34f), refs, "boxPrefab");

            var coil = new GameObject("Gulungan Kabel UTP");
            v = Visual(coil);
            Cylinder("Gulungan", new Vector3(0f, 0.03f, 0f), new Vector3(0.24f, 0.03f, 0.24f), Quaternion.identity, cable, v);
            Cylinder("Lubang", new Vector3(0f, 0.031f, 0f), new Vector3(0.1f, 0.031f, 0.1f), Quaternion.identity, coax, v);
            SavePickup(coil, "Gulungan Kabel UTP", WorldLabel(coil, 0.16f, 0.6f), new Vector3(0f, 0.04f, 0f), new Vector3(0.25f, 0.08f, 0.25f), refs, "coilPrefab");

            var termPickup = new GameObject("Terminator (Gudang)");
            Cylinder("Badan", new Vector3(0f, 0.04f, 0f), new Vector3(0.05f, 0.04f, 0.05f), Quaternion.identity, yellow, Visual(termPickup));
            SavePickup(termPickup, "Terminator (Gudang)", WorldLabel(termPickup, 0.18f, 0.6f), new Vector3(0f, 0.06f, 0f), new Vector3(0.12f, 0.12f, 0.12f), refs, "terminatorPickupPrefab");

            // Slot instalasi: penanda tipis menyala + area bidik (trigger).
            var slot = new GameObject("Slot Instalasi");
            var marker = Box("Penanda", new Vector3(0f, 0.003f, 0f), new Vector3(1f, 0.004f, 1f), slotMat, slot.transform, false, false);
            var slotLabel = WorldLabel(slot, 0.3f, 0.7f);
            slotLabel.color = new Color(0.55f, 0.9f, 1f);
            var area = slot.AddComponent<BoxCollider>();
            area.isTrigger = true;
            var slotComp = slot.AddComponent<InstallSlot>();
            Assign(slotComp, "marker", marker.transform);
            Assign(slotComp, "label", slotLabel);
            Assign(slotComp, "area", area);
            refs["slotPrefab"] = Save<InstallSlot>(slot, "Slot Instalasi");
            return refs;
        }

        static Transform Visual(GameObject root)
        {
            var v = new GameObject("Visual").transform; // ganti isi child ini dengan model Blender
            v.SetParent(root.transform, false);
            return v;
        }

        static Transform Anchor(GameObject root, string name, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root.transform, false);
            t.SetLocalPositionAndRotation(pos, rot);
            return t;
        }

        static void Cylinder(string name, Vector3 pos, Vector3 scale, Quaternion rot, Material m, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        static TextMeshPro WorldLabel(GameObject root, float height, float size, bool billboard = true)
        {
            var go = new GameObject("Label", typeof(TextMeshPro));
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            var text = go.GetComponent<TextMeshPro>();
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(1.5f, 0.4f);
            text.color = Color.white;
            if (billboard) go.AddComponent<Billboard>();
            return text;
        }

        /// <summary>Garis tepi kuning benda yang dibidik: Unlit, hanya sisi belakang yang digambar (Render Face = Back).</summary>
        static Material OutlineMaterial()
        {
            var path = $"{MatDir}/Garis Bidik.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(1f, 0.82f, 0.15f));
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Material partikel konfeti: warna diambil dari partikel (vertex color), tanpa cahaya.</summary>
        static Material ConfettiMaterial()
        {
            var path = $"{MatDir}/Konfeti.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void SaveDevice(GameObject root, string name, Object[] ports, TextMeshPro label, Vector3 center, Vector3 size,
            Dictionary<string, Object> refs, string field, TextMeshPro screen = null)
        {
            AddCollider(root, center, size);
            var device = root.AddComponent<NetworkDevice>();
            Assign(device, "ports", ports);
            Assign(device, "label", label);
            if (screen != null) Assign(device, "screen", screen);
            refs[field] = Save<NetworkDevice>(root, name);
        }

        static void SavePickup(GameObject root, string name, TextMeshPro label, Vector3 center, Vector3 size, Dictionary<string, Object> refs, string field)
        {
            AddCollider(root, center, size);
            Assign(root.AddComponent<Pickup>(), "label", label);
            refs[field] = Save<Pickup>(root, name);
        }

        static void AddCollider(GameObject root, Vector3 center, Vector3 size)
        {
            var c = root.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
        }

        static T Save<T>(GameObject temp, string name) where T : Component
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(temp, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(temp);
            return prefab.GetComponent<T>();
        }
    }
}
