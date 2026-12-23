using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Komputer guru: membuka konsol jaringan untuk Ping Test dan uji ketahanan.</summary>
    public class ConsoleTerminal : MonoBehaviour, IInteractable
    {
        [SerializeField] LevelSession session;

        public string Prompt => "Buka konsol jaringan (Ping Test)";

        public void Interact() => session.OpenConsole();
    }
}
