using System.Collections.Generic;
using System.Linq;
using NetBuilder.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NetBuilder.Gameplay
{
    /// <summary>
    /// Semua interaksi mengikuti titik bidik di tengah layar: benda yang dibidik diberi garis tepi kuning,
    /// prompt [E] muncul, dan E menjalankannya.
    /// </summary>
    public class Interactor : MonoBehaviour
    {
        // Jangkauan tangan dari mata. 2,5 m terlalu pendek: dari tepi meja instalasi backbone sering sedikit di luar jangkauan.
        const float Reach = 3.5f;
        // Benda yang dibidik sedikit di luar jangkauan tetap dikenali agar siswa tahu harus mendekat.
        const float SeeFar = 6f;
        // Bantuan bidik: backbone (12 cm) dan terminator kecil sulit dibidik tepat.
        const float AimAssist = 0.25f;
        const float OutlineWidth = 0.012f;

        [SerializeField] Camera view;
        [SerializeField] HUD hud;
        [Tooltip("Material garis tepi (Unlit, Render Face = Back) — dipasang oleh LevelSystemInstaller.")]
        [SerializeField] Material outline;

        InputAction interact;
        IInteractable outlined;
        readonly List<GameObject> outlineParts = new List<GameObject>();

        void Awake() => interact = InputSystem.actions.FindAction("Player/Interact", true);

        void OnDisable() => SetOutline(null);

        void Update()
        {
            IInteractable target = null;
            float distance = 0f;
            if (FirstPersonController.CursorLocked) target = FindTarget(out distance);
            var prompt = target?.Prompt;
            if (prompt == null) target = null;
            SetOutline(target);
#if UNITY_EDITOR
            if (Keyboard.current != null && Keyboard.current.yKey.wasPressedThisFrame) LogAim();
#endif
            if (target != null && distance > Reach)
            {
                hud.SetPrompt("Terlalu jauh, mendekatlah untuk: " + prompt);
                return;
            }
            hud.SetPrompt(prompt == null ? null : "[E]  " + prompt);

            // WasPressedThisFrame mengabaikan interaksi "Hold" bawaan template, jadi E cukup ditekan sekali.
            if (prompt != null && interact.WasPressedThisFrame()) target.Interact();
        }

        Ray Aim() => view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        IInteractable FindTarget(out float distance)
        {
            distance = 0f;
            var hits = Physics.RaycastAll(Aim(), SeeFar, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            // Benda pertama di garis bidik yang bisa dipakai menang. Trigger tak bertuan dan perangkat yang
            // sedang dipilih (prompt kosong) dilewati; benda padat lain (meja, dinding) menghentikan bidikan.
            RaycastHit? stop = null;
            foreach (var h in hits)
            {
                var item = h.collider.GetComponentInParent<IInteractable>();
                if (item?.Prompt != null)
                {
                    distance = h.distance;
                    return item;
                }
                if (h.collider.isTrigger) continue;
                stop = h;
                break;
            }
            if (stop == null) return null;

            // Bantuan bidik: titik bidik jatuh di meja/rak tepat di sebelah benda → benda terdekat dipilih.
            var point = stop.Value.point;
            distance = stop.Value.distance;
            IInteractable best = null;
            float bestDistance = AimAssist;
            foreach (var c in Physics.OverlapSphere(point, AimAssist, ~0, QueryTriggerInteraction.Collide))
            {
                var candidate = c.GetComponentInParent<IInteractable>();
                if (candidate?.Prompt == null || candidate is CableView) continue; // mencabut kabel hanya bila dibidik langsung
                float d = Vector3.Distance(c.ClosestPoint(point), point);
                if (d < bestDistance) { bestDistance = d; best = candidate; }
            }
            return best;
        }

        /// <summary>
        /// Garis tepi: salinan mesh sedikit lebih besar dengan sisi depan dibuang, jadi hanya pinggirannya yang terlihat.
        /// shortcut: kabel, Pak Arif (skinned mesh), dan benda static-batched (papan tulis, konsol) tidak diberi garis; ganti ke Render Feature URP bila perlu.
        /// </summary>
        void SetOutline(IInteractable target)
        {
            if (ReferenceEquals(target, outlined)) return;
            foreach (var part in outlineParts) if (part != null) Destroy(part);
            outlineParts.Clear();
            outlined = target;
            if (outline == null || target is not Component owner || target is CableView) return;

            foreach (var filter in owner.GetComponentsInChildren<MeshFilter>())
            {
                var source = filter.GetComponent<MeshRenderer>();
                if (filter.sharedMesh == null || source == null || !source.enabled || source.isPartOfStaticBatch
                    || filter.GetComponent<TMP_Text>() != null) continue;
                var bounds = filter.sharedMesh.bounds;
                var size = Vector3.Scale(bounds.size, filter.transform.lossyScale);
                // Skala per sumbu agar tebal garis sama (OutlineWidth) di benda besar maupun kecil.
                var grow = new Vector3(Grow(size.x), Grow(size.y), Grow(size.z));
                var part = new GameObject("Garis Bidik", typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(filter.transform, false);
                part.transform.localScale = grow;
                part.transform.localPosition = bounds.center - Vector3.Scale(bounds.center, grow);
                part.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterial = outline;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                outlineParts.Add(part);
            }
        }

        static float Grow(float size) => 1f + 2f * OutlineWidth / Mathf.Max(Mathf.Abs(size), 0.01f);

#if UNITY_EDITOR
        /// <summary>Y (hanya editor): tulis ke Console semua yang dilewati garis bidik, untuk melacak bidikan yang terhalang.</summary>
        void LogAim()
        {
            var hits = Physics.RaycastAll(Aim(), SeeFar, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance);
            Debug.Log("[NetBuilder] Garis bidik: " + string.Join(" → ", hits.Select(h =>
                $"{h.collider.transform.parent?.name}/{h.collider.name}{(h.collider.isTrigger ? " (trigger)" : "")} {h.distance:0.00} m")));
        }
#endif
    }
}
