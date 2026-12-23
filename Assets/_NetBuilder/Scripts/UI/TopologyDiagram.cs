using System.Collections.Generic;
using NetBuilder.Core;
using NetBuilder.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NetBuilder.UI
{
    /// <summary>Menggambar diagram topologi (node + garis) dari posisi slot dan daftar sambungan contoh LevelDefinition.</summary>
    public static class TopologyDiagram
    {
        /// <param name="scale">Pengali ukuran node dan teks (1 = panel layar, lebih besar untuk papan tulis).</param>
        public static void Build(RectTransform area, LevelDefinition level, Sprite rounded, float scale, Color lineColor)
        {
            for (int i = area.childCount - 1; i >= 0; i--) Object.Destroy(area.GetChild(i).gameObject);
            var half = area.rect.size / 2f - new Vector2(50f, 30f) * scale;
            // Meja: x −2,1..2,1 m, depan(+)/belakang(−) −0,7..0,7 m. Baris belakang digambar di atas.
            Vector2 ToUi(Vector2 p) => new Vector2(p.x / 2.1f * half.x, -p.y / 0.7f * half.y);

            var nodes = new Dictionary<string, (Vector2 pos, NodeType type)>();
            foreach (var slot in level.slots) nodes[slot.id] = (ToUi(slot.position), slot.type);

            foreach (var pair in level.diagram)
            {
                var ids = pair.Split('-');
                var (a, typeA) = nodes[ids[0]];
                var (b, typeB) = nodes[ids[1]];
                if (typeA == NodeType.Bus) a.x = b.x; // kabel tap turun tegak lurus ke backbone
                if (typeB == NodeType.Bus) b.x = a.x;
                Line(area, a, b, 4f * scale, lineColor);
            }
            foreach (var t in level.terminatorSlots)
                Node(area, rounded, ToUi(t), new Vector2(12f, 22f) * scale, new Color(0.98f, 0.8f, 0.08f), null, 0f);
            foreach (var slot in level.slots)
            {
                var pos = nodes[slot.id].pos;
                if (slot.type == NodeType.Bus)
                    Node(area, rounded, pos, new Vector2(2f * half.x + 20f * scale, 12f * scale), new Color(0.13f, 0.75f, 0.88f), null, 0f);
                else if (slot.type == NodeType.Switch)
                    Node(area, rounded, pos, new Vector2(110f, 34f) * scale, new Color(0.92f, 0.45f, 0.1f), slot.label, 15f * scale);
                else if (slot.type == NodeType.Router)
                    Node(area, rounded, pos, new Vector2(110f, 34f) * scale, new Color(0.08f, 0.6f, 0.5f), slot.label, 15f * scale);
                else
                    Node(area, rounded, pos, new Vector2(72f, 34f) * scale, new Color(0.2f, 0.45f, 0.95f), slot.label, 15f * scale);
            }
        }

        static void Line(RectTransform area, Vector2 a, Vector2 b, float width, Color color)
        {
            var img = Child(area, "Garis");
            img.color = color;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = a;
            var d = b - a;
            rt.sizeDelta = new Vector2(d.magnitude, width);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        static void Node(RectTransform area, Sprite rounded, Vector2 pos, Vector2 size, Color color, string label, float fontSize)
        {
            var img = Child(area, "Node");
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = size;
            if (label == null) return;
            var text = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(img.transform, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.text = label;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
        }

        static Image Child(RectTransform area, string name)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(area, false);
            img.raycastTarget = false;
            return img;
        }
    }
}
