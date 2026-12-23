using NetBuilder.Core;
using NetBuilder.Data;
using TMPro;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Penanda menyala di meja instalasi tempat perangkat atau terminator dipasang.</summary>
    public class InstallSlot : MonoBehaviour, IInteractable
    {
        [SerializeField] Transform marker;
        [SerializeField] TMP_Text label;
        [SerializeField] BoxCollider area;

        LevelSession session;
        public LevelDefinition.Slot Def { get; private set; }
        public bool IsTerminator { get; private set; }

        ItemType Needs => IsTerminator ? ItemType.Terminator : Items.From(Def.type);

        public void Init(LevelSession owner, LevelDefinition.Slot def)
        {
            session = owner;
            Def = def;
            Setup("Slot " + def.label, Footprint(def.type));
        }

        public void InitTerminator(LevelSession owner)
        {
            session = owner;
            IsTerminator = true;
            Setup("Terminator", new Vector2(0.12f, 0.12f));
        }

        void Setup(string text, Vector2 size)
        {
            label.text = text;
            marker.localScale = new Vector3(size.x, marker.localScale.y, size.y);
            area.size = new Vector3(size.x, 0.3f, size.y);
            area.center = new Vector3(0f, 0.15f, 0f);
        }

        // Ukuran tapak model perangkat di LevelSystemInstaller.
        static Vector2 Footprint(NodeType type) =>
            type == NodeType.PC ? new Vector2(0.75f, 0.5f)
            : type == NodeType.Switch ? new Vector2(0.36f, 0.24f)
            : new Vector2(3.7f, 0.12f);

        public string Prompt => session.Has(Needs) ? (IsTerminator ? "Pasang Terminator" : "Pasang " + Def.label) : null;

        public void Interact() => session.Install(this);
    }
}
