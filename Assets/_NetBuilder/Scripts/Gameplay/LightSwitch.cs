using NetBuilder.Audio;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Saklar lampu ruangan. Interaksi pertama di lab, sekaligus contoh pola IInteractable.</summary>
    public class LightSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] Light[] lights;
        [SerializeField] Renderer[] lampPanels;
        [SerializeField] Material onMaterial;
        [SerializeField] Material offMaterial;

        bool on = true;

        public string Prompt => on ? "Matikan lampu" : "Nyalakan lampu";

        public void Interact()
        {
            on = !on;
            foreach (var l in lights) l.enabled = on;
            foreach (var r in lampPanels) r.sharedMaterial = on ? onMaterial : offMaterial;
            AudioManager.Play(SoundId.Switch);
        }
    }
}
