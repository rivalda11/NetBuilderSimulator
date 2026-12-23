using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NetBuilder.Audio;
using NetBuilder.Gameplay;
using NetBuilder.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NetBuilder.EditorTools
{
    /// <summary>
    /// Membangun scene Gedung greybox: lorong dengan 5 ruang lab berurutan (bentuk sederhana, ukuran dan tata letak final).
    /// Dijalankan sekali; setelah itu Gedung.unity diedit manual dan model Blender/CC0 menggantikan kotak-kotaknya.
    /// </summary>
    public static class LabGreyboxBuilder
    {
        internal const string Root = "Assets/_NetBuilder";
        internal const string ScenePath = Root + "/Scenes/Gedung.unity";
        internal const float BenchHeight = 0.8f; // tinggi meja instalasi
        const string MatDir = Root + "/Materials/Greybox";
        const string ProfilePath = Root + "/Settings/LabVolumeProfile.asset";

        // Satu ruang lab (meter): lebar X 12, panjang Z 9, tinggi 3,2. Origin = tengah lantai lab.
        // Depan (Z−) = papan tulis, belakang (Z+) = gudang, timur (X+) = jendela, barat (X−) = pintu ke lorong.
        const float W = 12f, L = 9f, H = 3.2f, Wall = 0.2f;
        const float HalfW = W / 2f, HalfL = L / 2f;
        // Lab berpasangan di kiri-kanan lorong (berjajar ke arah −Z); dinding depan baris n menempel ke dinding belakang baris n+1.
        const float LabPitch = L + 2f * Wall;
        const float CorridorWidth = 3.2f;
        const float LabOffsetX = CorridorWidth / 2f + Wall + HalfW; // tengah lab dari sumbu lorong (x = 0)
        const float LobbyDepth = 8f, LobbyHalfW = 7.6f;

        // Cerita "Darurat ANBK": tiap lab adalah ruangan sekolah yang jaringannya harus dipulihkan sebelum ANBK.
        internal static readonly string[] RoomNames =
            { "LAB KOMPUTER LAMA", "RUANG GURU", "PERPUSTAKAAN", "RUANG SERVER", "RUANG TATA USAHA", "LAB ANBK A", "LAB ANBK B", "LAB GEDUNG BARU" };
        static readonly Color[] RoomWallTints =
        {
            new Color(1f, 0.95f, 0.86f), new Color(0.88f, 0.97f, 0.89f), new Color(1f, 0.92f, 0.8f), new Color(0.84f, 0.9f, 0.98f),
            new Color(1f, 0.97f, 0.8f), Color.white, new Color(0.93f, 0.97f, 1f), new Color(0.94f, 0.9f, 1f),
        };
        const float DoorZ0 = 2.5f, DoorZ1 = 3.5f, DoorHeight = 2.1f;

        static Transform root;
        static Texture2D ceilingTex;
        static Material floorM, wallM, skirtM, ceilingM, woodM, doorM, metalDarkM, metalLightM, plasticM,
            fabricM, whiteboardM, glassM, grassM, lampOnM, lampOffM, ledM, lockedM, unlockedM,
            plainWallM, terrazzoM, paperM, plantM, potM, corkM, acM;
        static Material[] bookMs, posterMs;

        [MenuItem("NetBuilder/Bangun Gedung (Lorong + Semua Lab)")]
        public static void Build()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") == null)
            {
                EditorUtility.DisplayDialog("TextMeshPro belum siap",
                    "Impor dulu: Window > TextMeshPro > Import TMP Essential Resources, lalu jalankan menu ini lagi.", "OK");
                return;
            }
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Scene Gedung sudah ada",
                    "Membangun ulang akan menimpa Gedung.unity beserta semua perubahan manual di dalamnya. Lanjutkan?", "Timpa", "Batal"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(MatDir);
            metricCubes.Clear();
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Root + "/Settings");
            CreateMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var building = new GameObject("Gedung").transform;

            var labs = new Transform[Game.GameProgress.LabCount];
            for (int i = 0; i < labs.Length; i++)
            {
                // Ruang 1, 3, 5, 7 di timur lorong; 2, 4, 6, 8 di barat, diputar 180° agar pintunya tetap menghadap lorong.
                bool east = i % 2 == 0;
                labs[i] = root = Group($"Lab {i + 1}", new Vector3(east ? LabOffsetX : -LabOffsetX, 0f, -(i / 2) * LabPitch), building, east ? 0f : 180f);
                wallM = Textured($"Dinding Ruang {i + 1}", "painted_plaster_wall", 2f, 0.1f, RoomWallTints[i % RoomWallTints.Length]);
                BuildRoom();
                BuildFurniture(i);
                BuildLighting();
            }
            root = building;
            wallM = plainWallM;
            BuildSite((labs.Length + 1) / 2);
            BuildPlayer();
            BuildAudio();
            BuildVolume();
            LevelSystemInstaller.Install(labs);

            SetupQualityLevels();
            SetupBakedLighting();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            BakeAndSave();
        }

        internal static void BakeAndSave()
        {
            Debug.Log("[NetBuilder] Bake pencahayaan berjalan (progress bar kanan bawah). Jangan tekan Play sampai selesai.");
            Lightmapping.bakeCompleted += SaveAfterBake;
            Lightmapping.BakeAsync();
        }

        static void SaveAfterBake()
        {
            Lightmapping.bakeCompleted -= SaveAfterBake;
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[NetBuilder] Bake pencahayaan selesai dan scene disimpan.");
        }

        /// <summary>Anti-aliasing MSAA 4× (tepi tidak bergerigi) dan jarak bayangan lebih pendek agar bayangan dalam ruangan tajam.</summary>
        /// <summary>
        /// Tiga level kualitas yang benar-benar berbeda: Rendah, Sedang, Tinggi (HD). Level bawaan template "Mobile" dikecualikan
        /// untuk Windows, sehingga di PC hanya tersisa satu level dan tombol Kualitas Grafis tidak berefek apa pun.
        /// </summary>
        static void SetupQualityLevels()
        {
            const string highPath = Root + "/Settings/HD_RPAsset.asset";
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(highPath) == null)
                AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", highPath);
            var low = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            var mid = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(highPath);
            if (low == null || mid == null || high == null)
            {
                Debug.LogWarning("[NetBuilder] Aset URP bawaan template (Mobile_RPAsset / PC_RPAsset) tidak ditemukan; level kualitas tidak diubah.");
                return;
            }
            // Rendah: resolusi 80 %, tanpa MSAA & AO (Mobile_Renderer), bayangan kasar. Sedang: MSAA 2×, AO. Tinggi: MSAA 4×, bayangan 4096 halus.
            Tune(low, 0.8f, 1, 1024, false, 1, 20f);
            Tune(mid, 1f, 2, 2048, true, 2, 25f);
            Tune(high, 1f, 4, 4096, true, 3, 30f);

            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = qs.FindProperty("m_QualitySettings");
            levels.arraySize = 3;
            string[] names = { "Rendah", "Sedang", "Tinggi (HD)" };
            Object[] assets = { low, mid, high };
            for (int i = 0; i < 3; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = names[i];
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                level.FindPropertyRelative("excludedTargetPlatforms").arraySize = 0;
                level.FindPropertyRelative("globalTextureMipmapLimit").intValue = i == 0 ? 1 : 0; // Rendah: tekstur setengah resolusi
                level.FindPropertyRelative("anisotropicTextures").intValue = i == 0 ? 0 : i == 1 ? 1 : 2;
                level.FindPropertyRelative("realtimeReflectionProbes").boolValue = false;
            }
            qs.FindProperty("m_CurrentQuality").intValue = 2;
            var defaults = qs.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i++)
            {
                var entry = defaults.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("first")?.stringValue == "Standalone") entry.FindPropertyRelative("second").intValue = 2;
            }
            qs.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static void Tune(UniversalRenderPipelineAsset asset, float renderScale, int msaa, int shadowRes, bool softShadows, int softQuality, float shadowDistance)
        {
            var so = new SerializedObject(asset);
            so.FindProperty("m_RenderScale").floatValue = renderScale;
            so.FindProperty("m_MSAA").intValue = msaa;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = shadowRes;
            so.FindProperty("m_SoftShadowsSupported").boolValue = softShadows;
            so.FindProperty("m_SoftShadowQuality").intValue = softQuality;
            so.FindProperty("m_ShadowDistance").floatValue = shadowDistance;
            so.FindProperty("m_SupportsHDR").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        /// <summary>Baked GI: cahaya matahari memantul dari lantai/dinding, sumber utama kesan realistis ruangan.</summary>
        static void SetupBakedLighting()
        {
            const string path = Root + "/Settings/LabLighting.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            // CPU: bake GPU macet di Intel Iris Xe (OpenCL). Ruangan kecil, jadi CPU tetap cepat.
#pragma warning disable CS0618 // ProgressiveCPU ditandai usang di Unity 6.6, tapi satu-satunya yang berhasil di laptop ini
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
#pragma warning restore CS0618
            settings.lightmapResolution = 12f; // 5 lab + lorong: resolusi sedikit diturunkan agar bake CPU tetap belasan menit
            settings.lightmapMaxSize = 2048;
            EditorUtility.SetDirty(settings);
            Lightmapping.lightingSettings = settings;
        }

        // ---------------------------------------------------------------- material

        static void CreateMaterials()
        {
            // Keramik 60×60 cm dan plafon panel 60×60 cm: pola ubin adalah petunjuk skala paling kuat bagi mata.
            // Tekstur CC0 Poly Haven (Textures/SUMBER.txt). Angka = ukuran asli satu tekstur di dunia nyata (meter).
            ceilingTex = TileTexture("Panel Plafon", new Color(0.95f, 0.95f, 0.94f), new Color(0.72f, 0.73f, 0.75f), 0.02f);
            floorM = Textured("Lantai Keramik", "floor_tiles_06", 3f, 0.45f, Color.white);
            plainWallM = wallM = Textured("Dinding", "painted_plaster_wall", 2f, 0.1f, new Color(1f, 0.99f, 0.96f));
            terrazzoM = Textured("Lantai Lorong", "terrazzo_tiles", 2f, 0.55f, Color.white);
            paperM = Mat("Kertas", new Color(0.95f, 0.95f, 0.92f), 0.1f);
            plantM = Mat("Daun", new Color(0.18f, 0.45f, 0.2f), 0.3f);
            potM = Mat("Pot Tanah Liat", new Color(0.65f, 0.33f, 0.2f), 0.2f);
            corkM = Mat("Papan Gabus", new Color(0.66f, 0.5f, 0.32f), 0.1f);
            acM = Mat("Badan AC", new Color(0.93f, 0.94f, 0.95f), 0.5f);
            bookMs = new[]
            {
                Mat("Sampul Merah", new Color(0.65f, 0.15f, 0.15f), 0.3f), Mat("Sampul Biru", new Color(0.15f, 0.3f, 0.6f), 0.3f),
                Mat("Sampul Hijau", new Color(0.15f, 0.45f, 0.25f), 0.3f), Mat("Sampul Kuning", new Color(0.85f, 0.65f, 0.15f), 0.3f),
                Mat("Sampul Krem", new Color(0.85f, 0.8f, 0.65f), 0.3f),
            };
            posterMs = new[]
            {
                Mat("Poster Biru", new Color(0.12f, 0.32f, 0.65f), 0.2f), Mat("Poster Hijau", new Color(0.1f, 0.45f, 0.3f), 0.2f),
                Mat("Poster Merah", new Color(0.7f, 0.18f, 0.15f), 0.2f), Mat("Poster Ungu", new Color(0.4f, 0.22f, 0.6f), 0.2f),
            };
            skirtM = Mat("Plint", new Color(0.35f, 0.38f, 0.42f), 0.3f);
            ceilingM = Tiled("Plafon", ceilingTex, 0.05f, 1.2f);
            lockedM = Emissive("Lampu Terkunci", new Color(1f, 0.2f, 0.15f), 3f);
            unlockedM = Emissive("Lampu Terbuka", new Color(0.2f, 1f, 0.35f), 3f);
            woodM = Textured("Kayu Meja", "oak_veneer_01", 1.83f, 0.4f, Color.white);
            doorM = Textured("Kayu Pintu", "american_walnut_veneer", 1f, 0.35f, Color.white);
            metalDarkM = Mat("Logam Gelap", new Color(0.18f, 0.19f, 0.22f), 0.5f, 0.6f);
            metalLightM = Mat("Logam Terang", new Color(0.72f, 0.74f, 0.77f), 0.6f, 0.8f);
            plasticM = Mat("Plastik Hitam", new Color(0.07f, 0.07f, 0.08f), 0.6f);
            fabricM = Textured("Kain Kursi", "denim_fabric", 0.3f, 0.1f, new Color(0.75f, 0.85f, 1f));
            whiteboardM = Mat("Papan Tulis", Color.white, 0.85f);
            grassM = Textured("Rumput", "grass_ground", 2.5f, 0.05f, Color.white);
            lampOffM = Mat("Lampu Mati", new Color(0.85f, 0.85f, 0.85f), 0.3f);
            lampOnM = Emissive("Lampu Nyala", new Color(1f, 0.97f, 0.92f), 2.5f);
            ledM = Emissive("LED Hijau", new Color(0.2f, 1f, 0.35f), 3f);

            glassM = MakeTransparent(Mat("Kaca", new Color(0.80f, 0.90f, 1f, 0.15f), 0.95f));
        }

        internal static Material MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            return m;
        }

        internal static Material Mat(string name, Color color, float smoothness, float metallic = 0f, string dir = MatDir)
        {
            EnsureFolder(dir);
            var path = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Material Emissive(string name, Color color, float intensity, string dir = MatDir)
        {
            var m = Mat(name, color, 0.5f, 0f, dir);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            // Tidak ikut bake: lampu bisa dimatikan saat bermain, cahaya baked-nya akan tertinggal.
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            return m;
        }

        /// <summary>Tekstur 2×2 ubin 60 cm (1 tekstur = 1,2 m) dengan nat dan variasi warna halus per ubin.</summary>
        static Texture2D TileTexture(string name, Color tile, Color grout, float variation)
        {
            const int size = 1024, cell = size / 2, groutPx = 5;
            var path = $"{MatDir}/{name}.png";
            var rng = new System.Random(7);
            var px = new Color32[size * size];
            for (int ty = 0; ty < 2; ty++)
            for (int tx = 0; tx < 2; tx++)
            {
                var tint = tile * (1f + ((float)rng.NextDouble() - 0.5f) * variation);
                for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    var c = x < groutPx || y < groutPx ? grout : tint * (1f + ((float)rng.NextDouble() - 0.5f) * 0.03f);
                    c.a = 1f;
                    px[(ty * cell + y) * size + tx * cell + x] = c;
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.anisoLevel = 8; // tetap tajam saat lantai dilihat dari sudut rendah
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Material bertekstur. Box() memberi UV dalam meter, jadi tiling = 1 / ukuran tekstur di dunia nyata.</summary>
        static Material Tiled(string name, Texture2D tex, float smoothness, float repeatMeters)
        {
            var m = Mat(name, Color.white, smoothness);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one / repeatMeters);
            return m;
        }

        /// <summary>Material dari tekstur foto (warna + normal map) di Textures/{texture}.</summary>
        static Material Textured(string name, string texture, float repeatMeters, float smoothness, Color tint)
        {
            var dir = $"{Root}/Textures/{texture}";
            var m = Tiled(name, ImportTexture($"{dir}/{texture}_diff_1k.jpg", false), smoothness, repeatMeters);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", ImportTexture($"{dir}/{texture}_nor_gl_1k.jpg", true));
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        static Texture2D ImportTexture(string path, bool normalMap)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                           ?? throw new ArgumentException($"Tekstur {path} tidak ada. Folder Assets/_NetBuilder/Textures harus ikut tersalin.");
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.anisoLevel = 8; // tetap tajam saat lantai dilihat dari sudut rendah
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static readonly Dictionary<Vector3Int, Mesh> metricCubes = new Dictionary<Vector3Int, Mesh>();

        /// <summary>
        /// Kubus dengan UV dalam meter sesuai ukuran kotaknya, agar tekstur tidak melar di dinding panjang atau menyusut di kaki kursi.
        /// UV2 (lightmap) bawaan kubus tetap dipakai karena bentuknya sama.
        /// </summary>
        static Mesh MetricCube(Vector3 size)
        {
            var key = Vector3Int.RoundToInt(size * 1000f);
            if (metricCubes.TryGetValue(key, out var cached) && cached != null) return cached;
            var mesh = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            mesh.name = $"Kubus {size.x:0.###} x {size.y:0.###} x {size.z:0.###}";
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = Vector3.Scale(vertices[i], size);
                var n = normals[i];
                uv[i] = Mathf.Abs(n.x) > 0.5f ? new Vector2(p.z, p.y) : Mathf.Abs(n.y) > 0.5f ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv;
            if (mesh.uv2 == null || mesh.uv2.Length == 0) Unwrapping.GenerateSecondaryUVSet(mesh);
            metricCubes[key] = mesh;
            return mesh;
        }

        // ---------------------------------------------------------------- ruangan

        static void BuildRoom()
        {
            var room = Group("Ruangan", Vector3.zero);
            Box("Lantai", new Vector3(0f, -0.05f, 0f), new Vector3(W, 0.1f, L), floorM, room);
            Box("Plafon", new Vector3(0f, H + 0.05f, 0f), new Vector3(W, 0.1f, L), ceilingM, room);
            Box("Dinding Depan", new Vector3(0f, H / 2, -HalfL - Wall / 2), new Vector3(W + 2 * Wall, H, Wall), wallM, room);
            Box("Dinding Belakang", new Vector3(0f, H / 2, HalfL + Wall / 2), new Vector3(W + 2 * Wall, H, Wall), wallM, room);
            BuildDoorWall(room);

            // Dinding timur dengan tiga jendela (ambang 0,9 m, atas 2,4 m, lebar 1,8 m).
            const float sill = 0.9f, top = 2.4f;
            float x = HalfW + Wall / 2;
            Box("Dinding Timur Bawah", new Vector3(x, sill / 2, 0f), new Vector3(Wall, sill, L), wallM, room);
            Box("Dinding Timur Atas", new Vector3(x, (top + H) / 2, 0f), new Vector3(Wall, H - top, L), wallM, room);
            float[] piers = { -4.5f, -3.5f, -1.7f, -0.9f, 0.9f, 1.7f, 3.5f, 4.5f }; // pasangan [awal, akhir] pilar di sumbu Z
            for (int i = 0; i < piers.Length; i += 2)
                Box("Pilar Jendela", new Vector3(x, (sill + top) / 2, (piers[i] + piers[i + 1]) / 2),
                    new Vector3(Wall, top - sill, piers[i + 1] - piers[i]), wallM, room);
            foreach (float z in new[] { -2.6f, 0f, 2.6f })
            {
                var glass = Box("Kaca Jendela", new Vector3(x, (sill + top) / 2, z), new Vector3(0.02f, top - sill, 1.8f), glassM, room);
                glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Box("Ambang Jendela", new Vector3(HalfW - 0.06f, sill + 0.02f, z), new Vector3(0.14f, 0.04f, 1.9f), skirtM, room);
            }

            // Plint di kaki dinding.
            Box("Plint Depan", new Vector3(0f, 0.05f, -HalfL + 0.01f), new Vector3(W, 0.1f, 0.02f), skirtM, room, collider: false);
            Box("Plint Belakang", new Vector3(0f, 0.05f, HalfL - 0.01f), new Vector3(W, 0.1f, 0.02f), skirtM, room, collider: false);
        }

        /// <summary>Dinding barat (sisi lorong) dengan bukaan pintu, daun pintu berengsel, dan papan nama + lampu kunci di sisi lorong.</summary>
        static void BuildDoorWall(Transform room)
        {
            // Dinding sisi lorong memakai cat lorong (putih) agar lorong seragam; tiga dinding lain berwarna khas ruangan.
            float x = -HalfW - Wall / 2;
            Box("Dinding Barat", new Vector3(x, H / 2, (DoorZ0 - HalfL) / 2), new Vector3(Wall, H, DoorZ0 + HalfL), plainWallM, room);
            Box("Dinding Barat", new Vector3(x, H / 2, (DoorZ1 + HalfL) / 2), new Vector3(Wall, H, HalfL - DoorZ1), plainWallM, room);
            Box("Dinding Atas Pintu", new Vector3(x, (DoorHeight + H) / 2, (DoorZ0 + DoorZ1) / 2),
                new Vector3(Wall, H - DoorHeight, DoorZ1 - DoorZ0), plainWallM, room);
            Box("Ambang Pintu", new Vector3(x, -0.05f, (DoorZ0 + DoorZ1) / 2), new Vector3(Wall, 0.1f, DoorZ1 - DoorZ0), skirtM, room);

            // Engsel di tepi z = DoorZ0; daun pintu berputar ke dalam lab (+X) saat dibuka.
            var door = Group("Pintu Lab", new Vector3(x, 0f, DoorZ0), room);
            var hinge = Group("Engsel", Vector3.zero, door);
            float width = DoorZ1 - DoorZ0;
            Box("Daun Pintu", new Vector3(0f, DoorHeight / 2, width / 2), new Vector3(0.045f, DoorHeight - 0.02f, width - 0.02f), doorM, hinge, isStatic: false);
            foreach (float side in new[] { -1f, 1f })
                Box("Gagang", new Vector3(side * 0.045f, 1f, width - 0.12f), new Vector3(0.04f, 0.035f, 0.13f), metalLightM, hinge, false, false);

            // Papan nama di sisi lorong. Yaw 90: +Z lokal teks = +X dunia, jadi terbaca oleh pemain di lorong yang memandang ke timur.
            var sign = Group("Papan Nama", new Vector3(-Wall / 2 - 0.012f, 2.55f, width / 2), door, 90f);
            Box("Papan", Vector3.zero, new Vector3(1.1f, 0.42f, 0.02f), plasticM, sign, false, false);
            var lamp = Box("Lampu Kunci", new Vector3(0.68f, 0f, 0f), new Vector3(0.1f, 0.1f, 0.03f), lockedM, sign, false, false);
            var text = new GameObject("Teks", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            text.transform.SetParent(sign, false);
            text.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, -0.012f), Quaternion.identity);
            text.rectTransform.sizeDelta = new Vector2(1.02f, 0.38f);
            text.fontSize = 1.6f;
            text.enableAutoSizing = true; // nama ruangan panjang ("RUANG TATA USAHA") tetap muat
            text.fontSizeMax = 1.6f;
            text.fontSizeMin = 0.5f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;

            var labDoor = door.gameObject.AddComponent<LabDoor>();
            Assign(labDoor, "hinge", hinge);
            Assign(labDoor, "lamp", lamp.GetComponent<Renderer>());
            Assign(labDoor, "lockedLamp", lockedM);
            Assign(labDoor, "unlockedLamp", unlockedM);
            Assign(labDoor, "sign", text);
        }

        /// <summary>Lorong di tengah (ruangan di kiri-kanan), lobi sekolah di ujung utara, halaman rumput, dan matahari.</summary>
        static void BuildSite(int rows)
        {
            var site = Group("Lorong", Vector3.zero);
            const float cx = 0f;
            float zN = HalfL + Wall, zS = -(rows - 1) * LabPitch - HalfL - Wall, cz = (zN + zS) / 2, length = zN - zS;

            Box("Lantai Lorong", new Vector3(cx, -0.05f, cz), new Vector3(CorridorWidth, 0.1f, length), terrazzoM, site);
            Box("Plafon Lorong", new Vector3(cx, H + 0.05f, cz), new Vector3(CorridorWidth, 0.1f, length),
                Tiled("Plafon Lorong", ceilingTex, 0.05f, 1.2f), site);
            Box("Ujung Selatan", new Vector3(cx, H / 2, zS - Wall / 2), new Vector3(CorridorWidth + 2 * Wall, H, Wall), plainWallM, site);
            Poster(site, new Vector3(cx, 1.7f, zS + 0.01f), Vector3.forward, new Vector2(2f, 1f), posterMs[0],
                "<b>ANBK SEBENTAR LAGI!</b>\n<size=60%>Pastikan semua lab ONLINE</size>");

            // Poster di antara pintu, berselang-seling kiri-kanan.
            string[] notes =
            {
                "<b>JAGA KEBERSIHAN</b>\n<size=60%>Dilarang makan & minum di lab</size>", "<b>K3 LAB</b>\n<size=60%>Matikan listrik sebelum membongkar PC</size>",
                "<b>KABEL RAPI</b>\n<size=60%>= jaringan andal</size>", "<b>T568B</b>\n<size=60%>putih-oranye · oranye · putih-hijau · biru\nputih-biru · hijau · putih-cokelat · cokelat</size>",
            };
            for (int r = 0; r < rows; r++)
            {
                float z = -r * LabPitch;
                Poster(site, new Vector3(CorridorWidth / 2 - 0.01f, 1.6f, z - 1f), Vector3.left, new Vector2(1f, 0.7f), posterMs[r % posterMs.Length], notes[r % notes.Length]);
                Poster(site, new Vector3(-CorridorWidth / 2 + 0.01f, 1.6f, z + 1f), Vector3.right, new Vector2(1f, 0.7f), posterMs[(r + 2) % posterMs.Length], notes[(r + 2) % notes.Length]);
            }
            Plant(site, new Vector3(cx + 1.2f, 0f, zS + 0.5f));
            Plant(site, new Vector3(cx - 1.2f, 0f, zS + 0.5f));
            BuildLobby(site, zN);

            // Lampu lorong tidak pernah dimatikan, jadi cukup di-bake (tanpa biaya realtime).
            for (float z = zN - 2f; z > zS; z -= 4f)
            {
                Box("Panel Lampu Lorong", new Vector3(cx, H - 0.02f, z), new Vector3(0.3f, 0.03f, 1.2f), lampOnM, site, collider: false);
                var l = NewLight(site, "Lampu Lorong", LightType.Point, new Color(1f, 0.97f, 0.92f), 1.1f);
                l.transform.position = new Vector3(cx, H - 0.25f, z);
                l.range = 5f;
                l.lightmapBakeType = LightmapBakeType.Baked;
            }

            // Matahari pagi masuk lewat jendela timur tiap lab, mengarah ke barat (−X) dan ke bawah.
            var sun = NewLight(site, "Matahari", LightType.Directional, new Color(1f, 0.95f, 0.86f), 1.6f);
            sun.transform.rotation = Quaternion.Euler(35f, -90f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Mixed; // pantulan cahaya di-bake, bayangan langsung tetap realtime
            RenderSettings.sun = sun;

            Box("Halaman", new Vector3(0f, -0.12f, cz), new Vector3(160f, 0.1f, 160f), grassM, site, isStatic: false); // terlalu luas untuk lightmap
        }

        /// <summary>Lobi sekolah di ujung utara lorong: titik mulai pemain, meja piket, papan pengumuman, nama sekolah.</summary>
        static void BuildLobby(Transform site, float z0)
        {
            var lobby = Group("Lobi", Vector3.zero, site);
            float z1 = z0 + LobbyDepth, cz = (z0 + z1) / 2;
            Box("Lantai Lobi", new Vector3(0f, -0.05f, cz), new Vector3(2 * LobbyHalfW, 0.1f, LobbyDepth), terrazzoM, lobby);
            Box("Plafon Lobi", new Vector3(0f, H + 0.05f, cz), new Vector3(2 * LobbyHalfW, 0.1f, LobbyDepth), ceilingM, lobby);
            foreach (int s in new[] { -1, 1 })
                Box("Dinding Samping Lobi", new Vector3(s * (LobbyHalfW + Wall / 2), H / 2, cz), new Vector3(Wall, H, LobbyDepth), plainWallM, lobby);
            // Dinding depan dengan pintu masuk kaca (tertutup; halaman luar tidak untuk dijelajahi).
            const float gate = 1.6f;
            foreach (int s in new[] { -1, 1 })
                Box("Dinding Depan Lobi", new Vector3(s * (gate + LobbyHalfW) / 2, H / 2, z1 + Wall / 2), new Vector3(LobbyHalfW - gate + Wall, H, Wall), plainWallM, lobby);
            Box("Atas Pintu Masuk", new Vector3(0f, (2.4f + H) / 2, z1 + Wall / 2), new Vector3(2 * gate, H - 2.4f, Wall), plainWallM, lobby);
            var glass = Box("Pintu Kaca", new Vector3(0f, 1.2f, z1 + Wall / 2), new Vector3(2 * gate, 2.4f, 0.03f), glassM, lobby);
            glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box("Kusen Tengah", new Vector3(0f, 1.2f, z1 + Wall / 2), new Vector3(0.06f, 2.4f, 0.06f), metalDarkM, lobby);

            // Nama sekolah (fiktif) di atas pintu masuk, menghadap ke dalam lobi.
            Poster(lobby, new Vector3(0f, 2.75f, z1 - 0.01f), Vector3.back, new Vector2(5f, 0.7f), posterMs[0],
                "<b>SMK NUSANTARA</b>  <size=55%>Kompetensi Keahlian Teknik Komputer & Jaringan</size>");
            // Papan penunjuk menggantung di mulut lorong, terbaca dari lobi.
            Poster(lobby, new Vector3(0f, 2.75f, z0 + 0.05f), Vector3.forward, new Vector2(CorridorWidth - 0.2f, 0.45f), posterMs[1],
                "<b>LORONG RUANGAN 1 – 8</b>");

            // Papan pengumuman di dinding barat.
            Poster(lobby, new Vector3(-LobbyHalfW + 0.01f, 1.6f, cz), Vector3.right, new Vector2(2.6f, 1.3f), corkM,
                "<b>PENGUMUMAN</b>\n<size=65%>ANBK dimulai hari SENIN.\nSemua ruangan harus terhubung ke jaringan.\n— Kepala Sekolah</size>");
            Bench(lobby, new Vector3(-LobbyHalfW + 0.35f, 0f, cz), 90f);

            // Meja piket di sisi timur.
            // Petugas duduk di antara meja dan dinding timur, menghadap lobi (-X); tamu menulis dari sisi barat.
            var desk = Desk("Meja Piket", new Vector3(LobbyHalfW - 1.4f, 0f, cz + 0.5f), new Vector3(0.7f, 0.8f, 2f), lobby);
            Monitor(desk, new Vector3(-0.1f, 0.8f, 0.45f), 90f);
            Box("Buku Tamu", new Vector3(-0.15f, 0.81f, -0.45f), new Vector3(0.22f, 0.02f, 0.3f), bookMs[1], desk, false);
            Chair(lobby, new Vector3(LobbyHalfW - 0.6f, 0f, cz + 0.5f), 90f);

            foreach (var p in new[] { new Vector3(-LobbyHalfW + 0.5f, 0f, z1 - 0.5f), new Vector3(LobbyHalfW - 0.5f, 0f, z1 - 0.5f),
                         new Vector3(-LobbyHalfW + 0.5f, 0f, z0 + 0.5f), new Vector3(LobbyHalfW - 0.5f, 0f, z0 + 0.5f) })
                Plant(lobby, p);

            foreach (float x in new[] { -4f, 0f, 4f })
            foreach (float z in new[] { cz - 2f, cz + 2f })
            {
                Box("Panel Lampu Lobi", new Vector3(x, H - 0.02f, z), new Vector3(1.2f, 0.03f, 0.3f), lampOnM, lobby, collider: false);
                var l = NewLight(lobby, "Lampu Lobi", LightType.Point, new Color(1f, 0.97f, 0.92f), 1.2f);
                l.transform.position = new Vector3(x, H - 0.25f, z);
                l.range = 6f;
                l.lightmapBakeType = LightmapBakeType.Baked;
            }
        }

        // ---------------------------------------------------------------- dekorasi kecil

        /// <summary>Poster/papan dengan tulisan. facing = arah hadap tulisan (keluar dari dinding), dalam ruang lokal parent.</summary>
        static void Poster(Transform parent, Vector3 localPos, Vector3 facing, Vector2 size, Material background, string text)
        {
            var g = new GameObject("Poster").transform;
            g.SetParent(parent, false);
            g.SetLocalPositionAndRotation(localPos, Quaternion.LookRotation(-facing)); // +Z lokal masuk ke dinding
            Box("Latar", Vector3.zero, new Vector3(size.x, size.y, 0.01f), background, g, false);
            var t = new GameObject("Tulisan", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            t.transform.SetParent(g, false);
            t.transform.localPosition = new Vector3(0f, 0f, -0.007f);
            t.rectTransform.sizeDelta = size * 0.9f;
            t.text = text;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMax = size.y * 4f;
            t.fontSizeMin = 0.2f;
            t.color = Color.white;
        }

        static void Plant(Transform parent, Vector3 localPos)
        {
            var g = Group("Tanaman", localPos, parent);
            Prim(PrimitiveType.Cylinder, "Pot", new Vector3(0f, 0.2f, 0f), new Vector3(0.35f, 0.2f, 0.35f), potM, g, true);
            Prim(PrimitiveType.Sphere, "Daun", new Vector3(0f, 0.65f, 0f), new Vector3(0.6f, 0.7f, 0.6f), plantM, g, false);
            Prim(PrimitiveType.Sphere, "Daun", new Vector3(0.12f, 0.95f, 0.05f), new Vector3(0.4f, 0.45f, 0.4f), plantM, g, false);
        }

        static void Bench(Transform parent, Vector3 localPos, float yaw)
        {
            var g = Group("Bangku", localPos, parent, yaw);
            Box("Dudukan Bangku", new Vector3(0f, 0.44f, 0f), new Vector3(1.6f, 0.05f, 0.4f), woodM, g);
            foreach (int s in new[] { -1, 1 })
                Box("Kaki Bangku", new Vector3(s * 0.7f, 0.21f, 0f), new Vector3(0.05f, 0.42f, 0.35f), metalDarkM, g, collider: false);
        }

        internal static GameObject Prim(PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material m, Transform parent, bool collider,
            bool isStatic = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        /// <summary>Rak buku penuh buku berwarna acak (tinggi dan tebal bervariasi).</summary>
        static void Bookcase(Transform parent, Vector3 localPos, float yaw, float height, int seed)
        {
            var g = Group("Rak Buku", localPos, parent, yaw);
            const float w = 1.2f, d = 0.32f;
            Box("Panel Belakang", new Vector3(0f, height / 2, d / 2 - 0.01f), new Vector3(w, height, 0.02f), woodM, g);
            foreach (int s in new[] { -1, 1 })
                Box("Sisi", new Vector3(s * (w / 2 - 0.015f), height / 2, 0f), new Vector3(0.03f, height, d), woodM, g);
            var rng = new System.Random(seed);
            for (float y = 0.05f; y < height - 0.3f; y += 0.36f)
            {
                Box("Papan Rak", new Vector3(0f, y, 0f), new Vector3(w - 0.03f, 0.025f, d), woodM, g);
                for (float x = -w / 2 + 0.05f; x < w / 2 - 0.08f;)
                {
                    float thick = 0.025f + (float)rng.NextDouble() * 0.03f, tall = 0.2f + (float)rng.NextDouble() * 0.09f;
                    Box("Buku", new Vector3(x + thick / 2, y + 0.0125f + tall / 2, 0.02f), new Vector3(thick, tall, 0.2f),
                        bookMs[rng.Next(bookMs.Length)], g, false);
                    x += thick + 0.003f;
                }
            }
        }

        static void FilingCabinet(Transform parent, Vector3 localPos, float yaw)
        {
            var g = Group("Lemari Arsip", localPos, parent, yaw);
            Box("Badan Lemari", new Vector3(0f, 0.65f, 0f), new Vector3(0.5f, 1.3f, 0.6f), metalLightM, g);
            for (int i = 0; i < 4; i++)
            {
                Box("Laci", new Vector3(0f, 0.18f + i * 0.31f, -0.301f), new Vector3(0.44f, 0.27f, 0.01f), acM, g, false);
                Box("Pegangan", new Vector3(0f, 0.26f + i * 0.31f, -0.31f), new Vector3(0.12f, 0.02f, 0.02f), metalDarkM, g, false);
            }
        }

        static void PaperStack(Transform parent, Vector3 localPos, int sheets)
        {
            for (int i = 0; i < sheets; i++)
                Box("Map", localPos + new Vector3(i % 2 * 0.01f, 0.012f + i * 0.022f, 0f), new Vector3(0.24f, 0.02f, 0.32f),
                    i % 3 == 0 ? bookMs[i % bookMs.Length] : paperM, parent, false);
        }

        static void AirConditioner(Transform parent, Vector3 localPos, float yaw)
        {
            var g = Group("AC", localPos, parent, yaw);
            Box("Badan AC", Vector3.zero, new Vector3(0.9f, 0.3f, 0.22f), acM, g, false);
            Box("Kisi AC", new Vector3(0f, -0.1f, -0.111f), new Vector3(0.8f, 0.05f, 0.01f), metalDarkM, g, false);
        }

        static void WallClock(Transform parent, Vector3 localPos, float yaw)
        {
            var g = Group("Jam Dinding", localPos, parent, yaw);
            var face = Prim(PrimitiveType.Cylinder, "Muka Jam", Vector3.zero, new Vector3(0.32f, 0.015f, 0.32f), paperM, g, false);
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Box("Jarum Jam", new Vector3(0f, 0.04f, -0.02f), new Vector3(0.015f, 0.09f, 0.005f), plasticM, g, false);
            Box("Jarum Menit", new Vector3(0.05f, 0f, -0.022f), new Vector3(0.11f, 0.012f, 0.005f), plasticM, g, false);
        }

        // ---------------------------------------------------------------- perabot

        static void BuildFurniture(int theme)
        {
            var f = Group("Perabot", Vector3.zero);

            // Papan tulis (nanti untuk brief misi).
            Box("Bingkai Papan Tulis", new Vector3(0f, 1.55f, -HalfL + 0.015f), new Vector3(3.7f, 1.3f, 0.02f), metalLightM, f);
            Box("Papan Tulis", new Vector3(0f, 1.55f, -HalfL + 0.03f), new Vector3(3.6f, 1.2f, 0.02f), whiteboardM, f);
            Box("Tatakan Spidol", new Vector3(0f, 0.92f, -HalfL + 0.07f), new Vector3(3f, 0.03f, 0.08f), metalLightM, f);

            // Meja guru = konsol Ping Test.
            var teacher = Desk("Meja Guru (Konsol)", new Vector3(-3.2f, 0f, -3.2f), new Vector3(1.6f, 0.75f, 0.8f), f);
            // Guru duduk di sisi papan tulis, menghadap kelas (+Z).
            Monitor(teacher, new Vector3(0f, 0.75f, 0.15f), 180f);
            Chair(f, new Vector3(-3.2f, 0f, -3.9f), 180f);

            // Meja instalasi di tengah: tempat perangkat dipasang dan disambung.
            Desk("Meja Instalasi", new Vector3(0f, 0f, 0.3f), new Vector3(4.2f, BenchHeight, 1.4f), f);

            // Gudang perangkat di dinding belakang.
            Shelf(f, "Rak Gudang 1", new Vector3(-4.6f, 0f, HalfL - 0.3f));
            Shelf(f, "Rak Gudang 2", new Vector3(-3.2f, 0f, HalfL - 0.3f));
            ServerRack(f, new Vector3(4.9f, 0f, HalfL - 0.5f));

            // Meja komputer siswa di sisi barat (menghadap dinding).
            foreach (float z in new[] { -2.6f, -1.2f, 0.2f })
            {
                var d = Desk("Meja Siswa", new Vector3(-HalfW + 0.4f, 0f, z), new Vector3(0.6f, 0.75f, 1.2f), f);
                Monitor(d, new Vector3(-0.1f, 0.75f, 0f), 90f);
                Chair(f, new Vector3(-HalfW + 1.05f, 0f, z), 90f);
            }

            // Semua ruangan: AC di atas papan tulis, jam dinding di samping papan.
            AirConditioner(f, new Vector3(3.2f, 2.75f, -HalfL + 0.12f), 180f);
            WallClock(f, new Vector3(-2.6f, 2.2f, -HalfL + 0.02f), 180f);
            BuildTheme(theme, f);
        }

        /// <summary>Sisi jendela (timur) dan dinding belakang diisi sesuai fungsi ruangan, agar tiap ruangan terasa berbeda.</summary>
        static void BuildTheme(int theme, Transform f)
        {
            string room = RoomNames[theme % RoomNames.Length];
            switch (theme)
            {
                case 1: // Ruang Guru: meja guru berkelompok dengan tumpukan map.
                    foreach (float z in new[] { -2.4f, 1.2f })
                    {
                        var d = Desk("Meja Guru", new Vector3(HalfW - 1.3f, 0f, z), new Vector3(1.4f, 0.75f, 1.6f), f);
                        PaperStack(d, new Vector3(-0.35f, 0.75f, -0.4f), 5);
                        PaperStack(d, new Vector3(0.35f, 0.75f, 0.45f), 3);
                        Monitor(d, new Vector3(0.3f, 0.75f, -0.35f), -90f);
                        Chair(f, new Vector3(HalfW - 2.3f, 0f, z - 0.4f), 90f);
                        Chair(f, new Vector3(HalfW - 0.4f, 0f, z + 0.4f), -90f);
                    }
                    FilingCabinet(f, new Vector3(1.0f, 0f, HalfL - 0.35f), 0f);
                    FilingCabinet(f, new Vector3(1.6f, 0f, HalfL - 0.35f), 0f);
                    Poster(f, new Vector3(HalfW - 0.01f, 2.75f, 0f), Vector3.left, new Vector2(1.6f, 0.35f), posterMs[1], "<b>JADWAL PIKET GURU</b>");
                    break;
                case 2: // Perpustakaan: rak buku rendah di bawah jendela, rak tinggi di dinding belakang, meja baca.
                    foreach (float z in new[] { -3.3f, -2.0f, -0.65f, 0.65f, 2.0f, 3.3f })
                        Bookcase(f, new Vector3(HalfW - 0.2f, 0f, z), 90f, 0.85f, theme * 31 + (int)(z * 10));
                    foreach (float x in new[] { 0.2f, 1.45f, 2.7f })
                        Bookcase(f, new Vector3(x, 0f, HalfL - 0.2f), 0f, 2.1f, (int)(x * 100));
                    var table = Desk("Meja Baca", new Vector3(3.6f, 0f, -1.2f), new Vector3(1.0f, 0.75f, 2.2f), f);
                    PaperStack(table, new Vector3(0f, 0.75f, 0.4f), 3);
                    foreach (float z in new[] { -1.8f, -0.6f })
                    {
                        Chair(f, new Vector3(3.0f, 0f, z), 90f);
                        Chair(f, new Vector3(4.2f, 0f, z), -90f);
                    }
                    Poster(f, new Vector3(0f, 2.65f, HalfL - 0.01f), Vector3.back, new Vector2(2.4f, 0.4f), posterMs[1], "<b>BACA BUKU, BUKA DUNIA</b>");
                    break;
                case 3: // Ruang Server: deretan rak server dengan LED berkedip.
                    foreach (float x in new[] { 1.2f, 2.0f, 2.8f, 3.6f })
                        ServerRack(f, new Vector3(x, 0f, HalfL - 0.5f));
                    StudentDesksEast(f, new[] { -2.6f, 0f });
                    Poster(f, new Vector3(HalfW - 0.01f, 2.75f, 2.6f), Vector3.left, new Vector2(1.6f, 0.45f), posterMs[2],
                        "<b>AREA TERBATAS</b>\n<size=60%>Hanya teknisi berwenang</size>");
                    break;
                case 4: // Ruang Tata Usaha: lemari arsip berjajar dan meja layanan dengan printer.
                    foreach (float x in new[] { 0.4f, 1.0f, 1.6f, 2.2f, 2.8f })
                        FilingCabinet(f, new Vector3(x, 0f, HalfL - 0.35f), 0f);
                    StudentDesksEast(f, new[] { -2.6f, 0f, 2.6f });
                    var counter = Desk("Meja Layanan", new Vector3(3.6f, 0f, -2.2f), new Vector3(1.6f, 0.95f, 0.6f), f);
                    Box("Printer", new Vector3(0.45f, 0.95f + 0.12f, 0f), new Vector3(0.42f, 0.24f, 0.36f), acM, counter, false);
                    PaperStack(counter, new Vector3(-0.4f, 0.95f, 0f), 4);
                    Poster(f, new Vector3(HalfW - 0.01f, 2.75f, -1.3f), Vector3.left, new Vector2(1.6f, 0.35f), posterMs[3], "<b>LAYANAN TATA USAHA</b>");
                    break;
                default: // Lab komputer (lama, ANBK, gedung baru): baris PC siswa di bawah jendela.
                    StudentDesksEast(f, new[] { -2.6f, 0f, 2.6f });
                    if (theme == 5 || theme == 6)
                        Poster(f, new Vector3(0f, 2.65f, HalfL - 0.01f), Vector3.back, new Vector2(3f, 0.5f), posterMs[0],
                            $"<b>{room}</b>  <size=60%>Asesmen Nasional Berbasis Komputer</size>");
                    if (theme == 7)
                        foreach (var p in new[] { new Vector3(1.0f, 0.2f, 0f), new Vector3(1.5f, 0.2f, 0f), new Vector3(1.25f, 0.6f, 0f) })
                            Box("Kardus Baru", p + new Vector3(0f, 0f, HalfL - 0.4f), new Vector3(0.45f, 0.4f, 0.4f), corkM, f); // perangkat baru belum dibongkar
                    break;
            }
        }

        static void StudentDesksEast(Transform f, float[] zs)
        {
            foreach (float z in zs)
            {
                var d = Desk("Meja Siswa", new Vector3(HalfW - 0.4f, 0f, z), new Vector3(0.6f, 0.75f, 1.2f), f);
                Monitor(d, new Vector3(0.1f, 0.75f, 0f), -90f);
                Chair(f, new Vector3(HalfW - 1.05f, 0f, z), -90f);
            }
        }

        static Transform Desk(string name, Vector3 pos, Vector3 size, Transform parent)
        {
            var g = Group(name, pos, parent);
            Box("Daun Meja", new Vector3(0f, size.y - 0.02f, 0f), new Vector3(size.x, 0.04f, size.z), woodM, g);
            float legH = size.y - 0.04f, lx = size.x / 2 - 0.05f, lz = size.z / 2 - 0.05f;
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
                Box("Kaki", new Vector3(sx * lx, legH / 2, sz * lz), new Vector3(0.05f, legH, 0.05f), metalDarkM, g);
            return g;
        }

        /// <summary>Monitor dekorasi; layar menghadap +Z lokal, yaw memutar arah hadapnya.</summary>
        static void Monitor(Transform desk, Vector3 localPos, float yaw)
        {
            var g = Group("Monitor", localPos, desk, yaw);
            Box("Kaki Monitor", new Vector3(0f, 0.01f, 0f), new Vector3(0.2f, 0.02f, 0.15f), plasticM, g, collider: false);
            Box("Leher Monitor", new Vector3(0f, 0.12f, -0.03f), new Vector3(0.04f, 0.22f, 0.03f), plasticM, g, collider: false);
            Box("Layar", new Vector3(0f, 0.32f, 0f), new Vector3(0.55f, 0.33f, 0.03f), plasticM, g);
        }

        static void Chair(Transform parent, Vector3 pos, float yaw)
        {
            // Sandaran di sisi +Z lokal; yaw diarahkan agar siswa menghadap meja.
            var g = Group("Kursi", pos, parent, yaw);
            Box("Dudukan", new Vector3(0f, 0.46f, 0f), new Vector3(0.45f, 0.06f, 0.45f), fabricM, g);
            Box("Sandaran", new Vector3(0f, 0.75f, 0.21f), new Vector3(0.45f, 0.45f, 0.04f), fabricM, g);
            Box("Tiang", new Vector3(0f, 0.22f, 0f), new Vector3(0.05f, 0.4f, 0.05f), metalDarkM, g, collider: false);
            Box("Kaki Kursi", new Vector3(0f, 0.02f, 0f), new Vector3(0.55f, 0.04f, 0.55f), metalDarkM, g, collider: false);
        }

        static void Shelf(Transform parent, string name, Vector3 pos)
        {
            var g = Group(name, pos, parent);
            const float w = 1.2f, h = 1.9f, d = 0.45f;
            Box("Panel Belakang", new Vector3(0f, h / 2, d / 2 - 0.01f), new Vector3(w, h, 0.02f), metalLightM, g);
            foreach (int s in new[] { -1, 1 })
                Box("Sisi", new Vector3(s * (w / 2 - 0.015f), h / 2, 0f), new Vector3(0.03f, h, d), metalLightM, g);
            foreach (float y in new[] { 0.1f, 0.55f, 1.0f, 1.45f, 1.88f })
                Box("Papan Rak", new Vector3(0f, y, 0f), new Vector3(w - 0.03f, 0.025f, d), metalLightM, g);
        }

        static void ServerRack(Transform parent, Vector3 pos)
        {
            var g = Group("Rak Server 19 inci", pos, parent);
            Box("Badan Rak", new Vector3(0f, 1f, 0f), new Vector3(0.6f, 2f, 0.8f), metalDarkM, g);
            var leds = Group("LED", Vector3.zero, g);
            leds.gameObject.AddComponent<LedBlink>();
            for (int i = 0; i < 6; i++)
            {
                float y = 0.5f + i * 0.22f;
                Box("Unit", new Vector3(0f, y, -0.401f), new Vector3(0.48f, 0.08f, 0.01f), plasticM, g, collider: false);
                foreach (float x in new[] { 0.12f, 0.18f })
                    Box("LED", new Vector3(x, y, -0.407f), new Vector3(0.02f, 0.015f, 0.005f), ledM, leds, collider: false, isStatic: false);
            }
        }

        // ---------------------------------------------------------------- cahaya

        static void BuildLighting()
        {
            var g = Group("Pencahayaan", Vector3.zero); // matahari dibuat sekali untuk seluruh gedung di BuildSite

            var lights = new List<Light>();
            var panels = new List<Renderer>();
            foreach (float x in new[] { -3.5f, 0f, 3.5f })
            foreach (float z in new[] { -2.2f, 2.2f })
            {
                panels.Add(Box("Panel Lampu", new Vector3(x, H - 0.02f, z), new Vector3(1.2f, 0.03f, 0.3f), lampOnM, g, collider: false)
                    .GetComponent<Renderer>());
                var l = NewLight(g, "Lampu", LightType.Point, new Color(1f, 0.97f, 0.92f), 1.2f);
                l.transform.localPosition = new Vector3(x, H - 0.25f, z);
                l.range = 6f;
                lights.Add(l);
            }

            var probe = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(g, false);
            probe.transform.localPosition = new Vector3(0f, H / 2, 0f);
            probe.size = new Vector3(W, H, L);
            probe.boxProjection = true; // pantulan di lantai/meja mengikuti bentuk ruangan
            probe.resolution = 256;

            // Saklar di samping pintu.
            var plate = Box("Saklar Lampu", new Vector3(-HalfW + 0.015f, 1.3f, 2.2f), new Vector3(0.03f, 0.12f, 0.08f), whiteboardM, root, isStatic: false);
            var sw = plate.AddComponent<LightSwitch>();
            Assign(sw, "lights", lights.ToArray());
            Assign(sw, "lampPanels", panels.ToArray());
            Assign(sw, "onMaterial", lampOnM);
            Assign(sw, "offMaterial", lampOffM);
        }

        static Light NewLight(Transform parent, string name, LightType type, Color color, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            return l;
        }

        // ---------------------------------------------------------------- HUD, pemain, audio, post-processing

        internal static HUD BuildHud()
        {
            // GraphicRaycaster: tombol di panel materi/konsol/hasil (anak HUD) harus bisa diklik.
            var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(HUD));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // Referensi 1280×720: di layar 1080p semua UI tampil 1,5× lebih besar, agar terbaca siswa tanpa mendekat ke layar.
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            var cross = UiChild<Image>(root, "Crosshair");
            cross.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            cross.color = new Color(1f, 1f, 1f, 0.85f);
            cross.rectTransform.sizeDelta = new Vector2(6f, 6f);

            var prompt = Panel(root, "Prompt", new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(460f, 44f), 0.7f);
            var promptText = Text(prompt.transform, "Teks", 22f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);

            var mission = Panel(root, "Misi", new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(640f, 120f), 0.8f);
            var missionLabel = Text(mission.transform, "Label", 14f, new Color(0.49f, 0.83f, 0.99f), TextAlignmentOptions.Top,
                new Vector2(16f, 90f), new Vector2(-16f, -8f));
            var missionText = Text(mission.transform, "Teks", 18f, Color.white, TextAlignmentOptions.Center,
                new Vector2(18f, 28f), new Vector2(-18f, -30f));
            var missionProgress = Text(mission.transform, "Progres", 13f, new Color(0.78f, 0.84f, 0.91f), TextAlignmentOptions.Bottom,
                new Vector2(16f, 8f), new Vector2(-16f, -92f));

            var inventory = Panel(root, "Tas Perangkat", new Vector2(0f, 1f), new Vector2(10f, -10f), new Vector2(210f, 140f), 0.7f);
            var inventoryText = Text(inventory.transform, "Teks", 16f, Color.white, TextAlignmentOptions.TopLeft,
                new Vector2(12f, 8f), new Vector2(-12f, -8f));

            var checklist = Panel(root, "Daftar Langkah", new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(290f, 205f), 0.75f);
            var checklistText = Text(checklist.transform, "Teks", 15f, Color.white, TextAlignmentOptions.TopLeft,
                new Vector2(12f, 8f), new Vector2(-12f, -10f));

            var toast = Panel(root, "Toast", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(820f, 62f), 0.85f);
            var toastText = Text(toast.transform, "Teks", 17f, Color.white, TextAlignmentOptions.Center, new Vector2(16f, 6f), new Vector2(-16f, -6f));

            // Kartu kasus ruangan: kiri tengah, di bawah tas perangkat.
            var casePanel = Panel(root, "Kartu Kasus", new Vector2(0f, 0.5f), new Vector2(10f, 20f), new Vector2(340f, 200f), 0.88f);
            var caseText = Text(casePanel.transform, "Teks", 16f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(14f, 10f), new Vector2(-14f, -12f));

            var hint = Panel(root, "Petunjuk", new Vector2(1f, 1f), new Vector2(-10f, -222f), new Vector2(290f, 250f), 0.85f);
            var hintText = Text(hint.transform, "Teks", 15f, Color.white, TextAlignmentOptions.TopLeft, new Vector2(12f, 8f), new Vector2(-12f, -10f));

            // Brief level bisa panjang: kecilkan otomatis secukupnya daripada terpotong.
            foreach (var t in new[] { missionText, toastText, hintText, caseText })
            {
                t.enableAutoSizing = true;
                t.fontSizeMax = t.fontSize;
                t.fontSizeMin = 12f;
            }

            var hud = canvasGo.GetComponent<HUD>();
            Assign(hud, "promptPanel", prompt.gameObject);
            Assign(hud, "promptText", promptText);
            Assign(hud, "missionLabel", missionLabel);
            Assign(hud, "missionText", missionText);
            Assign(hud, "missionProgress", missionProgress);
            Assign(hud, "inventoryText", inventoryText);
            Assign(hud, "checklistText", checklistText);
            Assign(hud, "toastPanel", toast.gameObject);
            Assign(hud, "toastText", toastText);
            Assign(hud, "hintPanel", hint.gameObject);
            Assign(hud, "hintText", hintText);
            Assign(hud, "casePanel", casePanel.gameObject);
            Assign(hud, "caseText", caseText);
            casePanel.gameObject.SetActive(false);
            prompt.gameObject.SetActive(false);
            toast.gameObject.SetActive(false);
            hint.gameObject.SetActive(false);
            return hud;
        }

        /// <summary>Panel gelap membulat; anchor sekaligus pivot (misalnya (0.5, 1) = tengah atas).</summary>
        static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float alpha)
        {
            var panel = UiChild<Image>(parent, name);
            panel.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            panel.type = Image.Type.Sliced;
            panel.color = new Color(0.03f, 0.06f, 0.12f, alpha);
            var rt = panel.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return panel;
        }

        /// <summary>Teks yang merentang di dalam parent dengan jarak tepi offsetMin/offsetMax.</summary>
        static TextMeshProUGUI Text(Transform parent, string name, float size, Color color, TextAlignmentOptions align,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var text = UiChild<TextMeshProUGUI>(parent, name);
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            return text;
        }

        static T UiChild<T>(Transform parent, string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(parent, false);
            return go.GetComponent<T>();
        }

        static void BuildPlayer()
        {
            var player = new GameObject("Player") { tag = "Player" };
            // Mulai di lobi sekolah, menghadap mulut lorong (selatan).
            player.transform.SetPositionAndRotation(new Vector3(0f, 0f, HalfL + Wall + LobbyDepth * 0.6f), Quaternion.Euler(0f, 180f, 0f));
            var body = player.AddComponent<CharacterController>();
            // Tinggi siswa SMK ±1,6 m, mata ±1,5 m. FOV vertikal 60° agar perspektif tidak melebar dan terasa "raksasa".
            body.height = 1.6f;
            body.radius = 0.25f;
            body.center = new Vector3(0f, 0.8f, 0f);
            body.stepOffset = 0.3f;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            Assign(player.AddComponent<FirstPersonController>(), "cameraPivot", camGo.transform);
            Assign(player.AddComponent<Interactor>(), "view", cam); // HUD dipasang oleh LevelSystemInstaller
        }

        static void BuildAudio()
        {
            var manager = new GameObject("AudioManager").AddComponent<AudioManager>();
            var so = new SerializedObject(manager);
            var sounds = so.FindProperty("sounds");
            var ids = (SoundId[])Enum.GetValues(typeof(SoundId));
            sounds.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                var e = sounds.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").intValue = (int)ids[i];
                e.FindPropertyRelative("volume").floatValue = 1f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null && AssetDatabase.CopyAsset("Assets/Settings/SampleSceneProfile.asset", ProfilePath))
                profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                Debug.LogWarning("[NetBuilder] SampleSceneProfile tidak ditemukan; scene dibuat tanpa post-processing.");
                return;
            }
            // Neutral, bukan ACES: ACES menggelapkan dan menghangatkan warna, dinding putih jadi kecokelatan.
            if (profile.TryGet(out Tonemapping tonemap)) tonemap.mode.Override(TonemappingMode.Neutral);
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.threshold.Override(1.1f);
                bloom.intensity.Override(0.4f);
            }
            if (profile.TryGet(out MotionBlur blur)) blur.active = false; // motion blur di FPS mudah bikin pusing
            var vignette = Effect<Vignette>(profile);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.45f);
            var color = Effect<ColorAdjustments>(profile);
            color.contrast.Override(8f);
            color.saturation.Override(10f);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T effect)) return effect;
            effect = profile.Add<T>(true);
            effect.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
        }

        static void AddToBuildSettings()
        {
            // Lab.unity (versi satu ruang sebelum Fase 3a) tidak dipakai lagi.
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != Root + "/Scenes/Lab.unity").ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---------------------------------------------------------------- helper

        static Transform Group(string name, Vector3 localPos, Transform parent = null, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent ? parent : root, false);
            t.localPosition = localPos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        internal static GameObject Box(string name, Vector3 localPos, Vector3 size, Material m, Transform parent,
            bool collider = true, bool isStatic = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
                go.GetComponent<MeshFilter>().sharedMesh = MetricCube(size);
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic
                                                                     | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                                                                     | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        internal static void Assign(Object target, string field, params Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field) ?? throw new ArgumentException($"Field '{field}' tidak ada di {target.GetType().Name}");
            if (p.isArray)
            {
                p.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            else p.objectReferenceValue = values[0];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
