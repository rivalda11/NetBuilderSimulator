using TMPro;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Benda di rak gudang (kardus perangkat, gulungan kabel, terminator).</summary>
    public class Pickup : MonoBehaviour, IInteractable
    {
        [SerializeField] TMP_Text label;

        LevelSession session;
        public ItemType Item { get; private set; }

        public void Init(LevelSession owner, ItemType item)
        {
            session = owner;
            Item = item;
            if (label != null) label.text = Items.Tag(item);
        }

        public string Prompt => "Ambil " + Items.Name(Item);

        public void Interact() => session.Collect(this);
    }
}
