using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NetBuilder.Audio;
using NetBuilder.Core;
using NetBuilder.Data;
using NetBuilder.Game;
using NetBuilder.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace NetBuilder.Gameplay
{
    /// <summary>
    /// Misi satu ruang lab: materi, gudang, pemasangan, kabel, Ping Test, uji ketahanan, dan skor.
    /// Logika jaringan ada di NetworkGraph / TopologyValidator / ScoreCalculator (NetBuilder.Core).
    /// </summary>
    public class LevelSession : MonoBehaviour
    {
        [SerializeField] LevelDefinition level;
        [SerializeField] HUD hud;
        [SerializeField] MissionPanels panels;
        [Tooltip("Ukuran ruang lab (meter), berpusat di objek ini dari lantai ke atas.")]
        [SerializeField] Vector3 roomSize = new Vector3(12f, 3.2f, 9f);

        [Header("Titik di scene")]
        [Tooltip("Tengah permukaan meja instalasi.")]
        [SerializeField] Transform bench;
        [SerializeField] Transform whiteboard;
        [SerializeField] Transform console;
        [SerializeField] Transform[] deviceSpots;
        [SerializeField] Transform[] supplySpots;

        [Header("Prefab & material")]
        [SerializeField] Pickup boxPrefab;
        [SerializeField] Pickup coilPrefab;
        [SerializeField] Pickup terminatorPickupPrefab;
        [SerializeField] InstallSlot slotPrefab;
        [SerializeField] NetworkDevice pcPrefab;
        [SerializeField] NetworkDevice switchPrefab;
        [SerializeField] NetworkDevice busPrefab;
        [SerializeField] NetworkDevice routerPrefab;
        [SerializeField] GameObject terminatorPrefab;
        [SerializeField] ObjectiveMarker markerPrefab;
        [SerializeField] Material cableMaterial;
        [SerializeField] Material faultMaterial;
        [SerializeField] Material packetMaterial;
        [SerializeField] Material confettiMaterial;

        const string Green = "#86EFAC", Red = "#FCA5A5", Yellow = "#FDE68A", Blue = "#93C5FD";

        enum Step { Material, Collect, Place, Terminate, Cable, Router, Configure, Ping, Fault, Score, Done }

        public NetworkGraph Graph { get; private set; }
        public LevelDefinition Level => level;
        public bool HasFault => faultedLink != null;
        /// <summary>Lab siap-pakai (misalnya lab IP): kabel tidak boleh dicabut/dipasang ulang.</summary>
        public bool CablesLocked => level.prebuilt;
        /// <summary>Lab router: PC wajib punya default gateway.</summary>
        public bool UsesGateway => level.slots.Any(s => s.type == NodeType.Router);

        readonly Dictionary<ItemType, int> inventory = new Dictionary<ItemType, int>();
        readonly Dictionary<string, NetworkDevice> devices = new Dictionary<string, NetworkDevice>();
        readonly List<CableView> cables = new List<CableView>();
        readonly List<Pickup> pickups = new List<Pickup>();
        readonly List<InstallSlot> slots = new List<InstallSlot>();
        readonly List<string> log = new List<string>();
        Transform runtimeRoot;
        ObjectiveMarker marker;
        NetworkDevice selected;
        string faultedLink;
        bool active, materialRead, firstPingOk, faultDone, passed;
        bool hintVisible, nudged, hintUsed;
        float timeLeft;
        bool timeUp;
        int shownSecond = -1;

        /// <summary>Batas waktu lab (detik): lab perakitan 6 menit, lab IP/router/subnet 8 menit.</summary>
        float TimeLimit => level.number <= 5 ? 360f : 480f;
        Step shownStep = Step.Done;
        float stepSince;
        Material[] zoneMaterials;
        readonly List<Material> zoneMats = new List<Material>();

        // Warna per jaringan (lab router): kabel, alas meja, dan sebutan di teks petunjuk.
        static readonly Color[] ZoneColors = { new Color(0.15f, 0.45f, 0.9f), new Color(0.95f, 0.5f, 0.1f), new Color(0.6f, 0.3f, 0.85f) };
        static readonly string[] ZoneColorNames = { "biru", "oranye", "ungu" };

        void Start()
        {
            // Scene dibuat oleh versi script lama: field baru masih kosong.
            if (markerPrefab == null || panels == null)
            {
                Debug.LogError("[NetBuilder] Scene belum diperbarui. Hentikan Play lalu jalankan menu NetBuilder > Perbarui Sistem Misi (tanpa bake).");
                enabled = false;
                return;
            }
            Load();
        }

        public bool Contains(Vector3 point) =>
            new Bounds(transform.position + Vector3.up * roomSize.y / 2f, roomSize).Contains(point);

        /// <summary>Dipanggil Building saat pemain masuk/keluar ruang ini. Hanya lab aktif yang mengisi HUD.</summary>
        public void SetActive(bool on)
        {
            if (on == active) return;
            active = on;
            if (!on)
            {
                AudioManager.SetHurry(false);
                marker.Point(null);
                hintVisible = false;
                hud.SetHint(null);
                return;
            }
            hud.Toast($"LAB {level.number} · {level.heading} — ikuti daftar langkah di kanan atas.", 4f);
            Refresh(false);
        }

        public void Load()
        {
            if (runtimeRoot != null) Destroy(runtimeRoot.gameObject);
            runtimeRoot = new GameObject("Level Runtime").transform;
            runtimeRoot.SetParent(transform, true); // tetap di titik nol dunia: mesh kabel memakai koordinat dunia
            inventory.Clear();
            devices.Clear();
            cables.Clear();
            pickups.Clear();
            slots.Clear();
            log.Clear();
            selected = null;
            faultedLink = null;
            materialRead = firstPingOk = faultDone = passed = false;
            hintVisible = hintUsed = false;
            timeLeft = TimeLimit;
            timeUp = false;
            shownSecond = -1;
            shownStep = Step.Done;
            foreach (var m in zoneMats) Destroy(m);
            zoneMats.Clear();
            Graph = new NetworkGraph(level.budget, level.cableQuota);
            marker = Instantiate(markerPrefab, runtimeRoot);
            marker.Point(null);

            if (level.prebuilt)
            {
                LoadPrebuilt();
                Refresh(false);
                return;
            }

            int spot = 0;
            foreach (var slot in level.slots)
            {
                pickups.Add(Spawn(boxPrefab, deviceSpots[spot++]));
                pickups[pickups.Count - 1].Init(this, Items.From(slot.type));
                slots.Add(SpawnOnBench(slotPrefab, slot.position));
                slots[slots.Count - 1].Init(this, slot);
            }
            spot = 0;
            for (int i = 0; i < level.cables; i++)
            {
                pickups.Add(Spawn(coilPrefab, supplySpots[spot++]));
                pickups[pickups.Count - 1].Init(this, ItemType.Cable);
            }
            foreach (var pos in level.terminatorSlots)
            {
                pickups.Add(Spawn(terminatorPickupPrefab, supplySpots[spot++]));
                pickups[pickups.Count - 1].Init(this, ItemType.Terminator);
                slots.Add(SpawnOnBench(slotPrefab, pos));
                slots[slots.Count - 1].InitTerminator(this);
            }
            Refresh(false);
        }

        /// <summary>Semua perangkat terpasang dan tersambung sesuai diagram; konfigurasi IP awal dari data level.</summary>
        void LoadPrebuilt()
        {
            foreach (var slot in level.slots)
                PlaceDevice(slot, BenchPoint(slot.position), bench.rotation);
            foreach (var pair in level.diagram)
            {
                var ids = pair.Split('-');
                NetworkDevice a = devices[ids[0]], b = devices[ids[1]];
                var result = Graph.TryConnect(a.NodeId, b.NodeId, NetworkGraph.CableMeters(Vector3.Distance(a.transform.position, b.transform.position)));
                if (result.Ok) CreateCable(a, b, result.Link);
                else Debug.LogError($"[NetBuilder] Diagram lab {level.number} tidak valid ({pair}): {result.Message}");
            }
            if (UsesGateway) BuildZones();
        }

        NetworkDevice PlaceDevice(LevelDefinition.Slot def, Vector3 position, Quaternion rotation)
        {
            var prefab = def.type == NodeType.PC ? pcPrefab : def.type == NodeType.Switch ? switchPrefab
                : def.type == NodeType.Router ? routerPrefab : busPrefab;
            var device = Instantiate(prefab, position, rotation, runtimeRoot);
            device.Init(this, def);
            var node = Graph.AddNode(def.id, def.type, def.label, def.ports);
            if (def.type == NodeType.PC)
            {
                node.Config = ParseConfig(def.ip, def.mask);
                if (IPv4.TryParse(def.gateway, out var gateway)) node.Gateway = gateway;
            }
            foreach (var port in def.interfaces)
                node.Interfaces.Add(new RouterInterface(port.name, port.neighbor) { Config = ParseConfig(port.ip, port.mask) });
            if (level.editableIp && (def.type == NodeType.PC || def.type == NodeType.Router)) device.ShowAddress(node, UsesGateway);
            devices[def.id] = device;
            return device;
        }

        static IPv4Config ParseConfig(string ip, string mask) =>
            IPv4.TryParse(ip, out var i) && IPv4.TryParseMask(mask, out var m, out _) ? new IPv4Config(i, m) : default;

        T Spawn<T>(T prefab, Transform spot) where T : Object =>
            Instantiate(prefab, spot.position, spot.rotation, runtimeRoot);

        T SpawnOnBench<T>(T prefab, Vector2 local) where T : Object =>
            Instantiate(prefab, BenchPoint(local), bench.rotation, runtimeRoot);

        // Diagram papan tulis digambar seperti dilihat siswa dari sisi keyboard (menghadap papan), dan dari sana +X meja ada di kiri.
        // Karena itu x dicerminkan: kiri di diagram = kiri di meja.
        Vector3 BenchPoint(Vector2 p) => bench.TransformPoint(new Vector3(-p.x, 0f, p.y));

        // ---------------------------------------------------------------- materi

        public bool MaterialRead => materialRead;
        public Transform Bench => bench;

        /// <summary>Paket data berjalan di semua kabel (latar menu utama).</summary>
        /// <param name="solved">Hanya epilog: isi konfigurasi yang benar. Menu utama memakai Lab 7 sebagai latar, jadi jangan diselesaikan di sana.</param>
        public void PlayShowcase(bool solved = false)
        {
            if (solved) ShowSolved();
            foreach (var cable in cables) cable.PlayPacket(packetMaterial);
        }

        /// <summary>
        /// Untuk adegan epilog: setiap lab dimuat ulang ke keadaan rusak saat game mulai, padahal narasi berkata
        /// semua sudah terhubung. Lab router diisi konfigurasi yang benar agar label tidak "belum diatur".
        /// </summary>
        void ShowSolved()
        {
            var router = Router;
            if (router == null) return;
            for (int i = 0; i < router.Interfaces.Count; i++)
            {
                var net = SegmentNetwork(i);
                if (net.IsSet) router.Interfaces[i].Config = new IPv4Config(net.Network + 1, net.Mask);
            }
            foreach (var pc in Graph.NodesOfType(NodeType.PC))
            {
                int zone = SegmentOf(pc.Id);
                if (zone < 0) continue;
                var net = SegmentNetwork(zone);
                if (!net.IsSet) continue;
                uint ip = pc.Config.IsSet && net.SameNetwork(pc.Config.Ip) ? pc.Config.Ip : FreeHost(net);
                pc.Config = new IPv4Config(ip, net.Mask);
                pc.Gateway = router.Interfaces[zone].Config.Ip;
            }
            foreach (var device in devices.Values)
                if (device.Type == NodeType.PC || device.Type == NodeType.Router) device.ShowAddress(Graph.GetNode(device.NodeId), UsesGateway); // switch tidak punya IP
        }
        public bool IsActive => active;

        public void OpenMaterial()
        {
            materialRead = true;
            panels.ShowMaterial(level);
            Refresh();
        }

        public void MarkMaterialRead()
        {
            if (materialRead) return;
            materialRead = true;
            AudioManager.Play(SoundId.UiClick);
            hud.Toast("Materi papan tulis sudah dibaca. Lanjut: ambil perangkat di rak gudang (belakang kelas).", 3.5f);
            Refresh();
        }

        // ---------------------------------------------------------------- inventaris & pemasangan

        int Count(ItemType item) => inventory.TryGetValue(item, out var n) ? n : 0;
        public bool Has(ItemType item) => Count(item) > 0;
        void Add(ItemType item, int delta) => inventory[item] = Count(item) + delta;

        public void Collect(Pickup pickup)
        {
            Add(pickup.Item, 1);
            pickups.Remove(pickup);
            Destroy(pickup.gameObject);
            AudioManager.Play(SoundId.Pickup);
            hud.Toast(Items.Name(pickup.Item) + " diambil.", 1.6f);
            Refresh();
        }

        public void Install(InstallSlot slot)
        {
            if (slot.IsTerminator)
            {
                Add(ItemType.Terminator, -1);
                Instantiate(terminatorPrefab, slot.transform.position, slot.transform.rotation, runtimeRoot);
                hud.Toast("Terminator terpasang pada ujung backbone.", 2f);
            }
            else
            {
                var def = slot.Def;
                Add(Items.From(def.type), -1);
                PlaceDevice(def, slot.transform.position, slot.transform.rotation);
                hud.Toast(def.label + " terpasang.", 1.8f);
            }
            slots.Remove(slot);
            Destroy(slot.gameObject);
            AudioManager.Play(SoundId.Place);
            Refresh();
        }

        // ---------------------------------------------------------------- kabel

        public string DevicePrompt(NetworkDevice device)
        {
            if (level.editableIp)
                return device.Type == NodeType.PC ? "Atur IP address " + device.Label
                    : device.Type == NodeType.Router ? "Atur interface " + device.Label : null;
            if (selected == device) return null; // tidak bisa dibidik: E di dekatnya harus mengenai perangkat tujuan (batal pakai Q)
            if (selected != null) return "Sambungkan ke " + device.Label;
            return Has(ItemType.Cable) ? "Colok kabel dari " + device.Label : null;
        }

        public void DeviceClicked(NetworkDevice device)
        {
            if (level.editableIp)
            {
                var node = Graph.GetNode(device.NodeId);
                if (node.Type == NodeType.Router) panels.ShowRouterConfig(this, device, node.Interfaces);
                else panels.ShowIpConfig(this, device, node.Config, node.Gateway, UsesGateway);
                return;
            }
            if (selected == null)
            {
                Select(device);
                AudioManager.Play(SoundId.CablePlug);
                hud.Toast($"Ujung pertama: {device.Label}. Bidik perangkat tujuan lalu tekan E.  (Q / klik kanan = batal)", 3.5f);
                return;
            }
            var first = selected;
            Select(null);
            if (first == device) hud.Toast("Pilihan dibatalkan.", 1.5f);
            else Connect(first, device);
        }

        void Select(NetworkDevice device)
        {
            if (selected != null) selected.SetSelected(false);
            selected = device;
            if (device != null) device.SetSelected(true);
        }

        void Connect(NetworkDevice a, NetworkDevice b)
        {
            if (!Has(ItemType.Cable))
            {
                Reject("Kabel habis. Ambil kabel UTP dari gudang.");
                return;
            }
            int meters = NetworkGraph.CableMeters(Vector3.Distance(a.transform.position, b.transform.position));
            var result = Graph.TryConnect(a.NodeId, b.NodeId, meters);
            if (!result.Ok)
            {
                Reject(result.Message);
                return;
            }

            Add(ItemType.Cable, -1);
            CreateCable(a, b, result.Link);
            NetworkChanged();
            AudioManager.Play(SoundId.CablePlug);
            hud.Toast($"Kabel terpasang: {a.Label} ↔ {b.Label} · {meters} m.", 2.2f);
            Refresh();
        }

        void CreateCable(NetworkDevice a, NetworkDevice b, Link link)
        {
            var cable = new GameObject($"Kabel {a.Label} - {b.Label}").AddComponent<CableView>();
            cable.transform.SetParent(runtimeRoot, false);
            // Tinggi dan jalur tiap kabel sedikit digeser agar kabel yang sejajar/bersilangan tidak saling menembus.
            int n = cables.Count;
            cable.Init(this, link, a, b, bench.position.y + 0.006f + (n % 3) * 0.004f, (n % 4) * 0.02f - 0.03f, CableMaterialFor(link));
            cables.Add(cable);
        }

        // ---------------------------------------------------------------- jaringan per interface router (lab router)

        NetworkNode Router => Graph.NodesOfType(NodeType.Router).FirstOrDefault();

        /// <summary>Indeks interface router yang segmennya memuat node ini; −1 bila bukan lab router.</summary>
        int SegmentOf(string nodeId)
        {
            var router = Router;
            if (router == null) return -1;
            for (int i = 0; i < router.Interfaces.Count; i++)
                if (Graph.Reachable(router.Interfaces[i].NeighborId).Contains(nodeId)) return i;
            return -1;
        }

        string SegmentName(int i) => $"Jaringan {(char)('A' + i)} ({ZoneColorNames[i % ZoneColorNames.Length]})";

        /// <summary>Nama jaringan perangkat ini untuk judul panel, atau null di lab tanpa router.</summary>
        public string SegmentLabel(string nodeId)
        {
            int i = SegmentOf(nodeId);
            return i < 0 || nodeId == Router.Id ? null : SegmentName(i);
        }

        public string SegmentLabel(int interfaceIndex) => SegmentName(interfaceIndex);

        List<NetworkNode> SegmentPcs(int i) => Graph.NodesOfType(NodeType.PC).Where(p => SegmentOf(p.Id) == i).ToList();

        /// <summary>Subnet yang benar untuk sisi interface ini: dari data level, atau dari IP PC pertama bila data tidak mengisinya.</summary>
        IPv4Config SegmentNetwork(int i)
        {
            var ports = level.slots.FirstOrDefault(s => s.type == NodeType.Router)?.interfaces;
            if (ports != null && i < ports.Length && IPv4.TryParseCidr(ports[i].network, out var net)) return net;
            return SegmentPcs(i).Select(p => p.Config).FirstOrDefault(c => c.IsSet);
        }

        static string NetText(IPv4Config c) => $"{IPv4.Format(c.Network)}/{IPv4.Prefix(c.Mask)}";

        Material CableMaterialFor(Link link)
        {
            if (Router == null) return cableMaterial;
            int zone = SegmentOf(Graph.GetNode(link.A).Type == NodeType.Router ? link.B : link.A);
            if (zone < 0) return cableMaterial;
            zoneMaterials ??= new Material[ZoneColors.Length];
            zone %= ZoneColors.Length;
            if (zoneMaterials[zone] == null) zoneMaterials[zone] = new Material(cableMaterial) { color = ZoneColors[zone] };
            return zoneMaterials[zone];
        }

        void OnDestroy()
        {
            foreach (var m in zoneMats) Destroy(m);
            if (zoneMaterials != null) foreach (var m in zoneMaterials) if (m != null) Destroy(m);
        }

        /// <summary>Alas berwarna + tulisan di meja untuk setiap jaringan, agar jelas perangkat mana masuk jaringan mana.</summary>
        void BuildZones()
        {
            var router = Router;
            for (int i = 0; i < router.Interfaces.Count; i++)
            {
                var members = devices.Values.Where(d => d.Type != NodeType.Router && SegmentOf(d.NodeId) == i).ToList();
                if (members.Count == 0) continue;
                var area = members[0].GetComponent<Collider>().bounds;
                foreach (var d in members) area.Encapsulate(d.GetComponent<Collider>().bounds);
                float x = bench.InverseTransformPoint(area.center).x;
                var label = bench.TransformPoint(new Vector3(x, 0.004f, 0.6f)); // tepi meja sisi keyboard
                area.Encapsulate(label + bench.forward * 0.04f);
                area.Expand(new Vector3(0.08f, 0f, 0.08f)); // tetap di dalam meja (±2,1 × ±0,7 m)

                var color = ZoneColors[i % ZoneColors.Length];
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Alas " + SegmentName(i);
                Destroy(floor.GetComponent<Collider>());
                floor.transform.SetParent(runtimeRoot, true);
                floor.transform.SetPositionAndRotation(new Vector3(area.center.x, bench.position.y + 0.001f, area.center.z), Quaternion.identity);
                floor.transform.localScale = new Vector3(area.size.x, 0.002f, area.size.z);
                var mat = new Material(cableMaterial) { color = Color.Lerp(color, Color.white, 0.25f) * 0.55f };
                zoneMats.Add(mat);
                floor.GetComponent<Renderer>().sharedMaterial = mat;

                var net = SegmentNetwork(i);
                var text = new GameObject("Tulisan " + SegmentName(i)).AddComponent<TextMeshPro>();
                text.transform.SetParent(runtimeRoot, true);
                // Rebah di meja, terbaca dari sisi keyboard.
                text.transform.SetPositionAndRotation(label, bench.rotation * Quaternion.Euler(90f, 180f, 0f));
                text.rectTransform.sizeDelta = new Vector2(Mathf.Max(area.size.x - 0.1f, 0.8f), 0.14f);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.alignment = TextAlignmentOptions.Center;
                text.enableAutoSizing = true;
                text.fontSizeMax = 0.8f;
                text.fontSizeMin = 0.3f;
                text.color = Color.Lerp(color, Color.white, 0.55f);
                text.text = $"<b>{SegmentName(i).ToUpper()}</b>   {(net.IsSet ? NetText(net) : "")}   gateway = {router.Interfaces[i].Name}";
            }
        }

        // ---------------------------------------------------------------- konfigurasi IP (lab IP)

        /// <returns>Null jika tersimpan; selain itu pesan kesalahan untuk ditampilkan di panel.</returns>
        public string SaveIp(NetworkDevice device, string ipText, string maskText, string gatewayText)
        {
            var error = ParseHost(ipText, maskText, out var config);
            if (error != null) return error;
            uint gateway = 0;
            if (!string.IsNullOrWhiteSpace(gatewayText))
            {
                if (!IPv4.TryParse(gatewayText.Trim(), out gateway))
                    return "Default gateway tidak valid. Tulis IP router, contoh 192.168.10.1.";
                if (gateway == config.Ip) return "Default gateway tidak boleh sama dengan IP PC itu sendiri. Isi dengan IP interface router.";
                if (!config.SameNetwork(gateway))
                    return $"Default gateway {IPv4.Format(gateway)} di luar jaringan PC ({IPv4.Format(config.Network)}/{IPv4.Prefix(config.Mask)}). Gateway harus IP router di jaringan yang sama dengan PC.";
            }

            var node = Graph.GetNode(device.NodeId);
            node.Config = config;
            node.Gateway = gateway;
            ConfigChanged(device, node);
            return null;
        }

        /// <summary>Simpan IP setiap interface router. Isian IP kosong = interface belum diatur.</summary>
        public string SaveRouter(NetworkDevice device, string[] ipTexts, string[] maskTexts)
        {
            var node = Graph.GetNode(device.NodeId);
            var configs = new IPv4Config[node.Interfaces.Count];
            for (int i = 0; i < configs.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(ipTexts[i])) continue;
                var error = ParseHost(ipTexts[i], maskTexts[i], out configs[i]);
                if (error != null) return $"{node.Interfaces[i].Name}: {error}";
                for (int j = 0; j < i; j++)
                    if (configs[j].IsSet && (configs[j].SameNetwork(configs[i].Ip) || configs[i].SameNetwork(configs[j].Ip)))
                        return $"{node.Interfaces[i].Name} dan {node.Interfaces[j].Name} berada di jaringan yang sama. Setiap interface router harus di jaringan berbeda, karena router menghubungkan jaringan yang berbeda.";
            }
            for (int i = 0; i < configs.Length; i++) node.Interfaces[i].Config = configs[i];
            ConfigChanged(device, node);
            return null;
        }

        static string ParseHost(string ipText, string maskText, out IPv4Config config)
        {
            config = default;
            if (!IPv4.TryParse(ipText.Trim(), out var ip))
                return "IP address tidak valid. Tulis empat angka 0–255 dipisah titik, contoh 192.168.10.5.";
            if (!IPv4.TryParseMask(maskText, out var mask, out var maskError)) return maskError;
            var hostError = IPv4.ValidateHost(ip, mask);
            if (hostError != null) return hostError;
            config = new IPv4Config(ip, mask);
            return null;
        }

        void ConfigChanged(NetworkDevice device, NetworkNode node)
        {
            device.ShowAddress(node, UsesGateway);
            NetworkChanged();
            AudioManager.Play(SoundId.Place);
            Refresh();
        }

        /// <summary>"Command prompt" mini di panel IP: ping dari PC ini ke IP yang diketik.</summary>
        public string PingFrom(NetworkDevice device, string destinationText)
        {
            if (!IPv4.TryParse(destinationText.Trim(), out var destination))
                return $"<color={Yellow}>Tulis IP tujuan yang valid, contoh 192.168.10.3.</color>";
            var result = PingSimulator.Ping(Graph, device.NodeId, destination, faultedLink);
            AudioManager.Play(result.Success ? SoundId.PingOk : SoundId.PingFail);
            return $"<color={(result.Success ? Green : Red)}>{result.Message}</color>";
        }

        // Lab router: PC baru dianggap beres bila IP, mask, dan gateway-nya benar, agar berlian kuning menunjuk PC yang masih salah.
        bool PcConfigured(NetworkNode n) => UsesGateway ? PcProblem(n) == null : n.Config.IsSet;
        bool AllPcsConfigured => Graph.NodesOfType(NodeType.PC).All(PcConfigured);
        bool RouterConfigured => Graph.NodesOfType(NodeType.Router).All(r => r.Interfaces.All(p => p.Config.IsSet));

        public void RemoveCable(CableView cable)
        {
            if (cable.Link.Id == faultedLink) faultedLink = null;
            Graph.RemoveLink(cable.Link.Id);
            cables.Remove(cable);
            cable.ReleasePorts();
            Destroy(cable.gameObject);
            Add(ItemType.Cable, 1);
            NetworkChanged();
            AudioManager.Play(SoundId.CablePlug);
            hud.Toast("Kabel dicabut dan kembali ke tas.", 1.8f);
            Refresh();
        }

        /// <summary>Rangkaian berubah: hasil pengujian sebelumnya tidak berlaku lagi.</summary>
        void NetworkChanged() => firstPingOk = faultDone = passed = false;

        void Reject(string message)
        {
            AudioManager.Play(SoundId.Reject);
            hud.Toast(message, 3f);
        }

        // ---------------------------------------------------------------- konsol: Ping Test & uji ketahanan

        public void OpenConsole()
        {
            if (log.Count == 0) Log("Konsol siap. Klik PING TEST untuk menguji jaringan.", Blue);
            panels.ShowConsole(this);
        }

        public string ConsoleText() => string.Join("\n", log);
        public bool UsesFaultTest => level.faultRequired;

        void Log(string line, string color) => log.Add($"<color={color}>{line}</color>");

        IEnumerable<LevelDefinition.Slot> Pcs => level.slots.Where(s => s.type == NodeType.PC);

        // Lab router: skor dihitung dari router, karena BFS tidak menembus router dari sisi lain.
        string RootId => (Graph.NodesOfType(NodeType.Router).FirstOrDefault() ?? TopologyValidator.FindRoot(Graph, level.topology))?.Id;

        string PingBlocker()
        {
            if (slots.Count > 0) return "Ping belum bisa: pasang semua perangkat" + (level.terminatorSlots.Length > 0 ? " dan terminator" : "") + " dulu.";
            if (Graph.Links.Count < level.cables) return $"Ping belum bisa: sambungkan semua kabel dulu ({Graph.Links.Count}/{level.cables}).";
            if (HasFault) return "Ada kabel yang sedang diputus (merah). Klik PULIHKAN KABEL dulu.";
            if (level.prebuilt) return null; // rangkaian dirakit dari data level, tidak perlu divalidasi
            var check = TopologyValidator.Validate(Graph, level.topology, true);
            return check.Valid ? null : "VALIDASI TOPOLOGI GAGAL — " + check.Message;
        }

        public void RunPing()
        {
            log.Clear();
            Log("C:\\> ping ke semua PC", Blue);
            var blocker = PingBlocker();
            if (blocker != null)
            {
                Log(blocker, Yellow);
                AudioManager.Play(SoundId.PingFail);
                ConsoleChanged();
                return;
            }
            if (level.editableIp)
            {
                RunPairPing();
                return;
            }

            var reach = Graph.Reachable(RootId);
            int ok = 0, total = 0;
            foreach (var pc in Pcs)
            {
                total++;
                if (reach.Contains(pc.id))
                {
                    ok++;
                    Log($"Reply dari {pc.ip} ({pc.label}): waktu<1ms TTL=128", Green);
                }
                else Log($"{pc.ip} ({pc.label}): Request timed out.", Red);
            }
            if (ok < total)
            {
                Log($"Hasil: hanya {ok}/{total} PC yang membalas.", Yellow);
                AudioManager.Play(SoundId.PingFail);
                ConsoleChanged();
                return;
            }

            foreach (var cable in cables) cable.PlayPacket(packetMaterial);
            AudioManager.Play(SoundId.PingOk);
            firstPingOk = true;
            if (level.faultRequired && !faultDone)
            {
                Log($"Semua {total} PC membalas. Langkah berikut: klik UJI KETAHANAN.", Yellow);
                ConsoleChanged();
                return;
            }

            var score = ScoreCalculator.Calculate(Graph, RootId);
            Log($"Topologi {level.title} VALID · skor {score.Total}/100", Green);
            if (score.Passed)
            {
                passed = true;
                GameProgress.Complete(level.number);
                Celebrate();
                AudioManager.Play(SoundId.LevelComplete);
                StartCoroutine(ShowResultSoon(score));
            }
            else Log($"Skor belum mencapai {ScoreCalculator.PassThreshold}. Kurangi panjang kabel atau tambah jalur cadangan.", Yellow);
            ConsoleChanged();
        }

        PingResult PingPc(NetworkNode a, NetworkNode b) => b.Config.IsSet
            ? PingSimulator.Ping(Graph, a.Id, b.Config.Ip, faultedLink)
            : PingResult.Fail($"{b.Label} belum punya IP address.");

        /// <summary>
        /// Lab IP: setiap PC mem-ping setiap PC lain memakai PingSimulator. Hasilnya tabel singkat (baris = pengirim, kolom = tujuan)
        /// plus satu alasan gagal per PC, agar konsol tetap terbaca walau banyak pasangan.
        /// </summary>
        void RunPairPing()
        {
            log.Clear();
            var pcs = Graph.NodesOfType(NodeType.PC).ToList();
            Log($"C:\\> ping antar-PC ({pcs.Count * (pcs.Count - 1)} pasangan)", Blue);
            const int FirstColumn = 120, Column = 100;
            var header = new StringBuilder("<color=#94A3B8>DARI \\ KE");
            for (int j = 0; j < pcs.Count; j++) header.Append($"<pos={FirstColumn + j * Column}>{pcs[j].Label}");
            log.Add(header.Append("</color>").ToString());

            var problems = new List<string>();
            int ok = 0, total = 0;
            foreach (var a in pcs)
            {
                var row = new StringBuilder($"<b>{a.Label}</b>");
                string problem = null;
                int failed = 0;
                for (int j = 0; j < pcs.Count; j++)
                {
                    row.Append($"<pos={FirstColumn + j * Column}>");
                    if (pcs[j] == a)
                    {
                        row.Append("<color=#64748B>—</color>");
                        continue;
                    }
                    total++;
                    var r = PingPc(a, pcs[j]);
                    if (r.Success)
                    {
                        ok++;
                        row.Append($"<color={Green}>OK</color>");
                        continue;
                    }
                    failed++;
                    row.Append($"<color={Red}>GAGAL</color>");
                    problem ??= $"<b>{a.Label} → {pcs[j].Label}</b>: {r.Message}";
                }
                log.Add(row.ToString());
                if (problem != null) problems.Add(failed > 1 ? $"{problem} <color=#94A3B8>(+{failed - 1} gagal lain dari {a.Label})</color>" : problem);
            }
            if (ok < total)
            {
                log.Add("");
                Log("<b>PENYEBAB GAGAL</b> (satu contoh per PC pengirim):", Yellow);
                foreach (var line in problems) Log("• " + line, Red);
                Log($"<b>Hasil: {ok}/{total} ping berhasil.</b> Perbaiki lalu klik PING TEST lagi. Bingung? Tutup konsol, tekan <b>H</b> untuk petunjuk.", Yellow);
                AudioManager.Play(SoundId.PingFail);
                ConsoleChanged();
                return;
            }
            var design = IpProblem(); // semua ping berhasil, tetapi IP/subnet belum sesuai rancangan lab
            if (design != null)
            {
                Log("Semua PC saling terhubung, tetapi belum sesuai rancangan lab: " + design, Yellow);
                AudioManager.Play(SoundId.PingFail);
                ConsoleChanged();
                return;
            }

            foreach (var cable in cables) cable.PlayPacket(packetMaterial);
            AudioManager.Play(SoundId.PingOk);
            firstPingOk = true;
            var score = ScoreCalculator.Calculate(Graph, RootId);
            Log($"Semua {total} ping berhasil · skor {score.Total}/100", Green);
            passed = true;
            GameProgress.Complete(level.number);
            Celebrate();
            AudioManager.Play(SoundId.LevelComplete);
            StartCoroutine(ShowResultSoon(score));
            ConsoleChanged();
        }

        /// <summary>Konfeti warna-warni menyembur di depan pemain dan tulisan besar "LAB SELESAI!".</summary>
        void Celebrate()
        {
            hud.Toast($"<size=150%><b>LAB {level.number} SELESAI!</b></size>", 3f);
            var cam = Camera.main;
            if (cam == null || confettiMaterial == null) return; // scene lama tanpa material konfeti

            var go = new GameObject("Konfeti");
            go.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 1.6f - Vector3.up * 0.4f, Quaternion.LookRotation(Vector3.up));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.5f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var colors = new Gradient();
            colors.SetKeys(new[]
            {
                new GradientColorKey(new Color(0.95f, 0.25f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.8f, 0.15f), 0.25f),
                new GradientColorKey(new Color(0.3f, 0.85f, 0.4f), 0.5f), new GradientColorKey(new Color(0.25f, 0.55f, 1f), 0.75f),
                new GradientColorKey(new Color(0.85f, 0.4f, 0.95f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 220), new ParticleSystem.Burst(0.25f, 120) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.25f;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.5f; // melayang turun pelan seperti kertas

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = confettiMaterial;
            ps.Play();
        }

        IEnumerator ShowResultSoon(Score score)
        {
            yield return new WaitForSecondsRealtime(1.5f); // beri waktu membaca balasan ping
            string next = level.number < GameProgress.LabCount
                ? $"Pintu <b>Lab {level.number + 1}</b> di lorong kini terbuka."
                : "Semua lab sudah kamu selesaikan!";
            bool noHint = !hintUsed, onTime = !timeUp;
            panels.ShowQuiz(level, right =>
            {
                // Bintang: 1 lab selesai, +1 tanpa membuka petunjuk H, +1 kuis benar semua, +1 selesai sebelum bel.
                int stars = 1 + (noHint ? 1 : 0) + (right == QuizBank.PerLab ? 1 : 0) + (onTime ? 1 : 0);
                bool record = stars > GameProgress.Stars(level.number);
                GameProgress.SaveStars(level.number, stars);
                if (record && stars == GameProgress.MaxStars) hud.Toast("<b>SEMPURNA!</b> Empat bintang untuk lab ini.", 3f);
                panels.ShowResult(level, score, $"{level.summary}\n\n{next}", stars, noHint, right, onTime);
            });
        }

        public void RunFault()
        {
            log.Clear();
            Log("C:\\> uji ketahanan (putus 1 kabel acak)", Blue);
            if (!firstPingOk)
                Log("Jalankan PING TEST sampai semua PC membalas dulu.", Yellow);
            else if (HasFault)
                Log("Masih ada kabel yang diputus. Klik PULIHKAN KABEL dulu.", Yellow);
            else
            {
                var cable = cables[Random.Range(0, cables.Count)];
                faultedLink = cable.Link.Id;
                cable.SetFaulted(true, faultMaterial);
                faultDone = true;
                var reach = Graph.Reachable(RootId, faultedLink);
                var lost = Pcs.Where(p => !reach.Contains(p.id)).Select(p => p.label).ToList();
                Log($"Kabel {cable.Description} diputus (tampil merah).", Red);
                Log(lost.Count == 0
                    ? $"PC terdampak: tidak ada. Semua PC tetap terhubung lewat jalur lain, inilah keunggulan topologi {level.title}."
                    : "PC terdampak: " + string.Join(", ", lost) + ".", Yellow);
                Log("Klik PULIHKAN KABEL, lalu PING TEST sekali lagi.", Blue);
                AudioManager.Play(SoundId.Fault);
            }
            ConsoleChanged();
        }

        public void RestoreFault()
        {
            log.Clear();
            if (!HasFault) Log("Tidak ada kabel yang sedang diputus.", Yellow);
            else
            {
                faultedLink = null;
                foreach (var cable in cables) cable.SetFaulted(false, faultMaterial);
                Log("Kabel dipulihkan. Klik PING TEST sekali lagi untuk memastikan jaringan normal.", Green);
                AudioManager.Play(SoundId.Place);
            }
            ConsoleChanged();
        }

        void ConsoleChanged()
        {
            panels.RefreshConsole(this);
            Refresh();
        }

        // ---------------------------------------------------------------- langkah misi & HUD

        bool TopologyReady => slots.Count == 0 && Graph.Links.Count >= level.cables
                              && TopologyValidator.Validate(Graph, level.topology, true).Valid;

        IEnumerable<(Step step, string label, bool done)> Checklist()
        {
            yield return (Step.Material, "Baca materi di papan tulis", materialRead);
            if (!level.prebuilt)
            {
                yield return (Step.Collect, "Ambil perangkat & kabel di gudang", pickups.Count == 0);
                yield return (Step.Place, "Pasang perangkat di meja instalasi", slots.All(s => s.IsTerminator));
                if (level.terminatorSlots.Length > 0)
                    yield return (Step.Terminate, "Pasang terminator di ujung backbone", slots.Count == 0);
                yield return (Step.Cable, $"Sambungkan kabel: topologi {level.title}", TopologyReady);
            }
            if (level.editableIp)
            {
                if (UsesGateway)
                {
                    yield return (Step.Router, "Atur IP setiap interface router", RouterConfigured);
                    yield return (Step.Configure, "Periksa IP, mask & gateway setiap PC", AllPcsConfigured);
                }
                else yield return (Step.Configure, "Atur IP & subnet mask setiap PC", AllPcsConfigured);
                yield return (Step.Score, "Ping antar-PC di konsol: semua Reply", passed);
                yield break;
            }
            yield return (Step.Ping, "Ping Test di komputer guru", firstPingOk || passed);
            if (level.faultRequired)
                yield return (Step.Fault, "Uji ketahanan lalu pulihkan kabel", faultDone && !HasFault);
            yield return (Step.Score, level.faultRequired ? "Ping ulang & raih skor min. 70" : "Raih skor minimal 70", passed);
        }

        Step Current() => Checklist().Where(c => !c.done).Select(c => (Step?)c.step).FirstOrDefault() ?? Step.Done;

        /// <param name="acted">false hanya saat lab dimuat/dimasuki; aksi pemain lainnya (ambil, pasang, kabel, konfigurasi, ping) true.</param>
        void Refresh(bool acted = true)
        {
            if (!level.editableIp) // layar PC lab perakitan menampilkan status kabel
                foreach (var d in this.devices.Values) d.SetLinked(Graph.Links.Any(l => l.A == d.NodeId || l.B == d.NodeId));
            if (!active) return;
            if (acted) materialRead = true; // siswa yang langsung bekerja tidak boleh tertahan di langkah "baca papan tulis"
            var step = Current();

            if (step != shownStep)
            {
                shownStep = step;
                stepSince = Time.unscaledTime;
                nudged = false;
            }
            if (hintVisible) hud.SetHint(Hint());

            var list = new StringBuilder("<b>DAFTAR LANGKAH</b>   <size=80%><color=#FACC15>[H] petunjuk</color></size>");
            foreach (var (s, label, done) in Checklist())
                list.Append(done ? $"\n<color={Green}>• {label}</color>"
                    : s == step ? $"\n<color=#FACC15><b>» {label}</b></color>"
                    : $"\n<color=#94A3B8>• {label}</color>");
            hud.SetChecklist(list.ToString());

            int devices = level.slots.Length, terminators = level.terminatorSlots.Length;
            int devicesLeft = slots.Count(s => !s.IsTerminator), terminatorsLeft = slots.Count - devicesLeft;
            var progress = $"Perangkat {devices - devicesLeft}/{devices} · Koneksi {Graph.Links.Count}/{level.cables}"
                           + (terminators > 0 ? $" · Terminator {terminators - terminatorsLeft}/{terminators}" : "")
                           + $" · Kabel di tas {Count(ItemType.Cable)}";
            var pcs = Graph.NodesOfType(NodeType.PC).ToList();
            if (level.editableIp && UsesGateway)
            {
                var ports = Graph.NodesOfType(NodeType.Router).SelectMany(r => r.Interfaces).ToList();
                progress = $"Interface router {ports.Count(p => p.Config.IsSet)}/{ports.Count} · PC benar {pcs.Count(PcConfigured)}/{pcs.Count}";
            }
            else if (level.editableIp)
                progress = $"PC ber-IP {pcs.Count(n => n.Config.IsSet)}/{pcs.Count} · Jaringan wajib {level.network}";
            hud.SetMission(Label(), Instruction(step), progress);
            hud.SetInventory(InventoryText());
            marker.Point(Target(step));
        }

        string Instruction(Step step)
        {
            switch (step)
            {
                case Step.Material:
                    return $"Mulai dari PAPAN TULIS di depan kelas: dekati dan baca materi {level.heading}. Tekan E di papan untuk penjelasan lengkap.";
                case Step.Router:
                    return "Bidik ROUTER (kotak hijau tosca di tengah meja) lalu tekan E. Tiap interface diberi IP dari jaringan yang tersambung dengannya: lihat alas berwarna JARINGAN A dan JARINGAN B di meja.";
                case Step.Configure:
                    if (!UsesGateway) return "Bidik setiap PC lalu tekan E untuk mengatur IP address dan subnet mask. " + level.brief;
                    var pc = Graph.NodesOfType(NodeType.PC).First(n => !PcConfigured(n));
                    return $"Bidik {pc.Label} (berlian kuning) lalu tekan E. IP, subnet mask, dan DEFAULT GATEWAY-nya harus sesuai {SegmentLabel(pc.Id)} (lihat tulisan di meja). Tekan H untuk petunjuk.";
                case Step.Collect:
                    return $"Ambil {level.slots.Length} perangkat dan {level.cables} kabel UTP"
                           + (level.terminatorSlots.Length > 0 ? $" serta {level.terminatorSlots.Length} terminator" : "")
                           + " di RAK GUDANG (belakang kelas). Bidik lalu tekan E.";
                case Step.Place:
                    return "Bawa perangkat ke MEJA INSTALASI di tengah kelas. Bidik slot biru yang menyala lalu tekan E.";
                case Step.Terminate:
                    return "Pasang terminator di kedua ujung backbone agar sinyal tidak memantul.";
                case Step.Cable:
                    if (Graph.Links.Count < level.cables)
                        return level.brief + " Bidik perangkat pertama (E), lalu perangkat tujuan (E).";
                    return TopologyValidator.Validate(Graph, level.topology, true).Message
                           + " Bidik kabel yang salah lalu tekan E untuk mencabutnya.";
                case Step.Ping:
                    return "Rangkaian sudah benar. Pergi ke KOMPUTER GURU (meja depan), bidik monitornya, tekan E, lalu klik PING TEST.";
                case Step.Fault:
                    return HasFault
                        ? "Lihat kabel merah dan PC yang terdampak di konsol, lalu klik PULIHKAN KABEL."
                        : "Di konsol, klik UJI KETAHANAN: satu kabel diputus acak. Apakah jaringan tetap hidup?";
                case Step.Score:
                    return level.editableIp
                        ? "Buka KONSOL di komputer guru (meja depan) dan klik PING TEST. Kalau ada GAGAL, baca penyebabnya lalu perbaiki perangkat itu. Tekan H kalau butuh petunjuk."
                        : "Klik PING TEST sekali lagi di konsol untuk memastikan jaringan normal dan melihat skor.";
                default:
                    return level.number < GameProgress.LabCount
                        ? $"LAB {level.number} SELESAI! Keluar ke lorong dan masuk ke Lab {level.number + 1} (pintu lampu hijau)."
                        : "SELAMAT! Semua lab sudah selesai.";
            }
        }

        Vector3? Target(Step step)
        {
            switch (step)
            {
                case Step.Material: return whiteboard.position + Vector3.up * 0.85f + whiteboard.forward * 0.3f; // papan di dinding depan, +Z = ke arah kelas
                case Step.Collect: return pickups[0].transform.position + Vector3.up * 0.5f;
                case Step.Place:
                case Step.Terminate: return slots[0].transform.position + Vector3.up * 0.45f;
                case Step.Cable: return bench.position + Vector3.up * 0.75f;
                case Step.Router:
                    return devices[Graph.NodesOfType(NodeType.Router).First().Id].transform.position + Vector3.up * 0.75f;
                case Step.Configure:
                    var pending = Graph.NodesOfType(NodeType.PC).First(n => !PcConfigured(n));
                    return devices[pending.Id].transform.position + Vector3.up * 0.95f;
                case Step.Ping:
                case Step.Fault:
                case Step.Score: return console.position + Vector3.up * 0.7f;
                default: return null;
            }
        }

        // ---------------------------------------------------------------- petunjuk (tombol H)

        /// <summary>Judul panel misi + sisa waktu (kuning, merah di menit terakhir).</summary>
        string Label()
        {
            var title = $"LAB {level.number} · {level.heading}";
            if (passed) return title;
            if (timeUp) return title + "   <color=#F87171><b>WAKTU HABIS</b></color>";
            int s = Mathf.Max(0, Mathf.CeilToInt(timeLeft));
            return title + $"   <color={(s <= 60 ? "#F87171" : "#FACC15")}><b>Sisa waktu {s / 60}:{s % 60:00}</b></color>";
        }

        /// <summary>Hitung mundur selama pemain di dalam lab (berhenti saat jeda karena timeScale 0).</summary>
        void UpdateTimer()
        {
            if (!passed && !timeUp && MenuController.InGame)
            {
                timeLeft -= Time.deltaTime;
                int s = Mathf.CeilToInt(timeLeft);
                if (s != shownSecond)
                {
                    shownSecond = s;
                    if (s <= 0)
                    {
                        timeUp = true;
                        AudioManager.Play(SoundId.TimeUp);
                        hud.Toast("<b>Bel berbunyi, waktu habis!</b>\nLab tetap bisa diselesaikan, tapi bintang \"Tepat waktu\" hilang.", 5f);
                    }
                    else if (s == 60)
                    {
                        AudioManager.Play(SoundId.TimeWarning);
                        hud.Toast("Waktu tinggal <b>1 menit</b>! Ayo cepat.", 3f);
                    }
                    else if (s <= 30) AudioManager.Play(SoundId.ClockTick, s <= 10 ? 1f : 0.6f);
                    hud.SetMissionLabel(Label());
                }
            }
            AudioManager.SetHurry(!passed && !timeUp && timeLeft <= 60f);
        }

        void Update()
        {
            if (!active) return;
            var keyboard = Keyboard.current;
            UpdateTimer();
            bool cancel = (keyboard != null && keyboard.qKey.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);
            if (selected != null && cancel && FirstPersonController.CursorLocked)
            {
                Select(null);
                AudioManager.Play(SoundId.UiClick);
                hud.Toast("Pilihan dibatalkan.", 1.5f);
            }
            if (keyboard != null && keyboard.hKey.wasPressedThisFrame && !MissionPanels.IsOpen && FirstPersonController.CursorLocked)
            {
                hintVisible = !hintVisible;
                if (hintVisible && !passed) hintUsed = true; // membuka petunjuk menghapus bintang "tanpa petunjuk"
                AudioManager.Play(SoundId.UiClick);
                hud.SetHint(hintVisible ? Hint() : null);
            }
            // Terlalu lama di satu langkah: tawarkan petunjuk sekali.
            if (!nudged && !hintVisible && shownStep != Step.Done && Time.unscaledTime - stepSince > 60f)
            {
                nudged = true;
                hud.Toast("Kesulitan? Tekan H untuk melihat petunjuk.", 4f);
            }
        }

        /// <summary>Petunjuk untuk langkah sekarang, dibaca dari kondisi jaringan (perangkat mana yang salah dan nilai yang benar).</summary>
        string Hint()
        {
            var step = Current();
            switch (step)
            {
                case Step.Collect:
                    return "Barang berikutnya ditandai berlian kuning di RAK GUDANG (dinding belakang). Bidik lalu tekan E, ulangi sampai rak kosong.";
                case Step.Place:
                    return "Lihat slot biru menyala di MEJA INSTALASI; nama perangkatnya tertulis di atas slot. Bidik slot itu lalu tekan E.";
                case Step.Cable:
                    if (level.diagram.Length == 0) return Instruction(step);
                    var names = level.slots.ToDictionary(s => s.id, s => s.label);
                    var wanted = string.Join(", ", level.diagram.Select(p => p.Split('-')).Select(p => $"{names[p[0]]}–{names[p[1]]}"));
                    return $"Ikuti diagram di papan tulis. Sambungan yang dibutuhkan: <b>{wanted}</b>."
                           + (Graph.Links.Count >= level.cables ? " Sekarang: " + TopologyValidator.Validate(Graph, level.topology, true).Message : "");
                case Step.Router:
                    return RouterProblem() ?? Instruction(step);
                case Step.Configure:
                    return PcProblem(Graph.NodesOfType(NodeType.PC).First(n => !PcConfigured(n))) ?? Instruction(step);
                case Step.Score when level.editableIp:
                    return IpProblem() ?? "Konfigurasi sudah terlihat benar. Buka KONSOL di komputer guru dan klik PING TEST.";
                default:
                    return Instruction(step);
            }
        }

        /// <summary>Interface router pertama yang kosong atau tidak cocok dengan jaringan PC di sisinya.</summary>
        string RouterProblem()
        {
            var router = Router;
            if (router == null) return null;
            for (int i = 0; i < router.Interfaces.Count; i++)
            {
                var port = router.Interfaces[i];
                var net = SegmentNetwork(i);
                if (!net.IsSet || (port.Config.IsSet && port.Config.Mask == net.Mask && port.Config.SameNetwork(net.Ip))) continue;
                var pcs = string.Join(" & ", SegmentPcs(i).Select(p => p.Label));
                var now = !port.Config.IsSet ? ""
                    : port.Config.Mask != net.Mask ? $" Sekarang mask {port.Name} /{IPv4.Prefix(port.Config.Mask)}, seharusnya /{IPv4.Prefix(net.Mask)}."
                    : $" Sekarang {port.Name} = {IPv4.Format(port.Config.Ip)}, bukan jaringan itu.";
                return $"<b>{port.Name}</b> tersambung ke {Graph.GetNode(port.NeighborId).Label} = <b>{SegmentName(i)}</b>, tempat {pcs} ({NetText(net)}).{now} " +
                       $"Bidik ROUTER, tekan E, isi {port.Name} dengan host pertama jaringan itu: <b>{IPv4.Format(net.Network + 1)}</b>, mask {IPv4.Format(net.Mask)}.";
            }
            return null;
        }

        /// <summary>Masalah konfigurasi satu PC beserta nilai yang benar; null bila PC itu sudah benar.</summary>
        string PcProblem(NetworkNode pc)
        {
            var cfg = pc.Config;
            if (IPv4.TryParseCidr(level.network, out var required) && (!cfg.IsSet || cfg.Network != required.Network || cfg.Mask != required.Mask))
                return (cfg.IsSet ? $"<b>{pc.Label}</b> memakai {cfg}, di luar jaringan lab {level.network}." : $"<b>{pc.Label}</b> belum punya IP.")
                       + $" Bidik {pc.Label}, tekan E, pakai IP yang masih kosong, misalnya <b>{IPv4.Format(FreeHost(required))}</b>, mask {IPv4.Format(required.Mask)}.";
            if (!cfg.IsSet) return $"<b>{pc.Label}</b> belum punya IP address. Bidik PC itu, tekan E, lalu isi IP dan subnet mask.";
            int zone = SegmentOf(pc.Id);
            if (!UsesGateway || zone < 0) return null;

            var net = SegmentNetwork(zone);
            var interfaces = Router.Interfaces;
            if (net.IsSet && (cfg.Mask != net.Mask || !net.SameNetwork(cfg.Ip)))
            {
                // Semua nilai sekaligus: panel IP menolak gateway di luar jaringan PC, jadi membetulkan mask saja
                // (sementara IP masih di subnet lain) tidak bisa disimpan.
                var wrong = new List<string>();
                if (cfg.Mask != net.Mask) wrong.Add($"mask-nya {IPv4.Format(cfg.Mask)} (/{IPv4.Prefix(cfg.Mask)})");
                if (!net.SameNetwork(cfg.Ip)) wrong.Add($"IP {IPv4.Format(cfg.Ip)} milik subnet lain");
                var zonePort = interfaces[zone];
                uint gateway = zonePort.Config.IsSet && net.SameNetwork(zonePort.Config.Ip) ? zonePort.Config.Ip : net.Network + 1;
                uint ip = net.SameNetwork(cfg.Ip) ? cfg.Ip : FreeHost(net);
                return $"<b>{pc.Label}</b> ada di {SegmentName(zone)} = {NetText(net)} (host {IPv4.Format(net.Network + 1)} – {IPv4.Format((net.Network | ~net.Mask) - 1)}), " +
                       $"tapi {string.Join(" dan ", wrong)}. Bidik {pc.Label}, tekan E, lalu isi <b>ketiganya sekaligus</b>: " +
                       $"IP <b>{IPv4.Format(ip)}</b>, mask <b>{IPv4.Format(net.Mask)}</b>, gateway <b>{IPv4.Format(gateway)}</b> (IP {zonePort.Name}).";
            }
            var port = interfaces[zone];
            bool portReady = port.Config.IsSet && cfg.SameNetwork(port.Config.Ip);
            uint expected = portReady ? port.Config.Ip : cfg.Network + 1;
            if (pc.Gateway == expected) return null;
            int other = interfaces.FindIndex(p => p.Config.IsSet && p.Config.Ip == pc.Gateway);
            var now = pc.Gateway == 0 ? "belum punya default gateway"
                : other >= 0 ? $"memakai gateway {IPv4.Format(pc.Gateway)}, padahal itu IP {interfaces[other].Name} milik {SegmentName(other)}"
                : $"memakai gateway {IPv4.Format(pc.Gateway)}, padahal itu bukan IP router";
            return $"<b>{pc.Label}</b> ({IPv4.Format(cfg.Ip)}) {now}. {pc.Label} ada di <b>{SegmentName(zone)}</b> yang masuk ke router lewat {port.Name}, " +
                   $"jadi gateway-nya = IP {port.Name}: <b>{IPv4.Format(expected)}</b>."
                   + (portReady ? $" Bidik {pc.Label}, tekan E, lalu ganti Default Gateway." : $" Atur dulu {port.Name} di router menjadi {IPv4.Format(expected)}.");
        }

        /// <summary>Masalah pertama yang membuat Ping Test gagal (lab IP), atau null bila semua ping berhasil.</summary>
        string IpProblem()
        {
            var problem = RouterProblem();
            if (problem != null) return problem;
            var pcs = Graph.NodesOfType(NodeType.PC).ToList();
            foreach (var pc in pcs)
                if ((problem = PcProblem(pc)) != null) return problem;
            var duplicate = pcs.Where(p => p.Config.IsSet).GroupBy(p => p.Config.Ip).FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
                return $"Konflik IP: {string.Join(" dan ", duplicate.Select(p => p.Label))} sama-sama memakai {IPv4.Format(duplicate.Key)}. " +
                       $"Ganti salah satunya, misalnya ke <b>{IPv4.Format(FreeHost(duplicate.First().Config))}</b>.";
            foreach (var a in pcs)
            foreach (var b in pcs)
            {
                if (a == b) continue;
                var r = PingPc(a, b);
                if (!r.Success) return $"{a.Label} → {b.Label}: {r.Message}";
            }
            return null;
        }

        /// <summary>Host pertama (mulai .2; .1 biasanya untuk router) yang belum dipakai perangkat mana pun.</summary>
        uint FreeHost(IPv4Config net)
        {
            var used = new HashSet<uint>(Graph.NodesOfType(NodeType.PC).Where(p => p.Config.IsSet).Select(p => p.Config.Ip));
            foreach (var router in Graph.NodesOfType(NodeType.Router))
                used.UnionWith(router.Interfaces.Where(p => p.Config.IsSet).Select(p => p.Config.Ip));
            uint host = net.Network + 2;
            while (used.Contains(host)) host++;
            return host;
        }

        string InventoryText()
        {
            var sb = new StringBuilder("TAS PERANGKAT");
            bool empty = true;
            foreach (ItemType item in Enum.GetValues(typeof(ItemType)))
            {
                if (!Has(item)) continue;
                sb.Append($"\n{Items.Name(item)}  ×{Count(item)}");
                empty = false;
            }
            if (empty) sb.Append("\n<color=#9AA7B8>(kosong)</color>");
            return sb.ToString();
        }
    }
}
