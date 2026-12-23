using NetBuilder.UI;
using TMPro;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>
    /// Papan tulis lab: ringkasan materi dan diagram langsung tertulis di papan (world canvas).
    /// Memandang papan dari dekat sebentar = materi dibaca; E membuka penjelasan lengkap.
    /// </summary>
    public class Whiteboard : MonoBehaviour, IInteractable
    {
        const float ReadDistance = 5f;
        const float ReadSeconds = 1.5f;

        [SerializeField] LevelSession session;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text body;
        [SerializeField] RectTransform diagram;
        [SerializeField] Sprite rounded;

        Transform eye;
        float lookTime;

        void Start()
        {
            var level = session.Level;
            title.text = $"LAB {level.number} · {level.heading}";
            body.text = level.board;
            TopologyDiagram.Build(diagram, level, rounded, 1.9f, new Color(0.1f, 0.55f, 0.25f));
            eye = Camera.main != null ? Camera.main.transform : null;
        }

        void Update()
        {
            // IsActive: papan lab tetangga bisa sangat dekat di balik dinding, jadi hanya lab yang sedang dimasuki yang dihitung.
            if (!session.IsActive || session.MaterialRead || eye == null || !FirstPersonController.CursorLocked) return;
            var toBoard = transform.position - eye.position;
            bool reading = toBoard.magnitude < ReadDistance && Vector3.Dot(eye.forward, toBoard.normalized) > 0.8f;
            lookTime = reading ? lookTime + Time.deltaTime : 0f;
            if (lookTime > ReadSeconds) session.MarkMaterialRead();
        }

        public string Prompt => "Baca penjelasan lengkap";

        public void Interact() => session.OpenMaterial();
    }
}
