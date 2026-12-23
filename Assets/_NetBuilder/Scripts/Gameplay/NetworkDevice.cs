using System.Linq;
using NetBuilder.Core;
using NetBuilder.Data;
using TMPro;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Perangkat terpasang (PC, Switch, Backbone). Satu node di NetworkGraph.</summary>
    public class NetworkDevice : MonoBehaviour, IInteractable
    {
        [Tooltip("Titik colok kabel; arah forward = arah kabel keluar.")]
        [SerializeField] Transform[] ports;
        [SerializeField] TMP_Text label;
        [Tooltip("Teks di monitor (hanya PC): hasil ipconfig dan status kabel.")]
        [SerializeField] TMP_Text screen;

        static readonly Color SelectedColor = new Color(1f, 0.85f, 0.2f);

        LevelSession session;
        bool[] used;
        string screenBody;
        bool? linked;

        public string NodeId { get; private set; }
        public string Label { get; private set; }
        public NodeType Type { get; private set; }

        public void Init(LevelSession owner, LevelDefinition.Slot def)
        {
            session = owner;
            NodeId = def.id;
            Label = def.label;
            Type = def.type;
            used = new bool[ports.Length];
            label.text = def.type == NodeType.PC && !string.IsNullOrEmpty(def.ip)
                ? $"{def.label}\n<size=70%>{def.ip}</size>"
                : def.label;
            screenBody = string.IsNullOrEmpty(def.ip) ? "" : $"IPv4    {def.ip}\nMask    {def.mask}";
            RenderScreen();
        }

        /// <summary>Status kabel di layar PC (lab perakitan).</summary>
        public void SetLinked(bool on)
        {
            if (linked == on) return;
            linked = on;
            RenderScreen();
        }

        void RenderScreen()
        {
            if (screen == null) return;
            var cable = linked == null ? "" : linked.Value
                ? "\n<color=#86EFAC>Kabel LAN: terhubung</color>"
                : "\n<color=#FCA5A5>Kabel LAN: belum terhubung</color>";
            screen.text = $"<color=#7DD3FC><b>{Label}</b></color>\n<color=#94A3B8>C:\\> ipconfig</color>\n{screenBody}{cable}";
        }

        /// <summary>Label melayang menampilkan IP terkini (lab konfigurasi IP); router menampilkan tiap interface.</summary>
        public void ShowAddress(NetworkNode node, bool showGateway)
        {
            const string Missing = "<color=#FCA5A5>belum diatur</color>";
            string Text(IPv4Config c) => c.IsSet ? c.ToString() : Missing;
            var lines = node.Type == NodeType.Router
                ? string.Join("\n", node.Interfaces.Select(p => $"{p.Name} {Text(p.Config)}"))
                : (node.Config.IsSet ? node.Config.ToString() : "<color=#FCA5A5>IP belum diatur</color>")
                  + (showGateway ? "\nGW " + (node.Gateway != 0 ? IPv4.Format(node.Gateway) : Missing) : "");
            label.text = $"{Label}\n<size=70%>{lines}</size>";
            if (node.Type != NodeType.PC) return;
            string Value(uint v) => v != 0 ? IPv4.Format(v) : Missing;
            screenBody = $"IPv4    {(node.Config.IsSet ? IPv4.Format(node.Config.Ip) : Missing)}\nMask    {(node.Config.IsSet ? IPv4.Format(node.Config.Mask) : Missing)}"
                         + (showGateway ? $"\nGateway {Value(node.Gateway)}" : "");
            RenderScreen();
        }

        public string Prompt => session.DevicePrompt(this);

        public void Interact() => session.DeviceClicked(this);

        public void SetSelected(bool selected) => label.color = selected ? SelectedColor : Color.white;

        /// <summary>Port fisik bebas berikutnya. Jumlah port logis (NetworkGraph) tidak pernah melebihi jumlah anchor.</summary>
        public int TakePort()
        {
            for (int i = 0; i < used.Length; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                return i;
            }
            return used.Length - 1;
        }

        public void ReleasePort(int index) => used[index] = false;

        public Transform Port(int index) => ports[index];
    }
}
