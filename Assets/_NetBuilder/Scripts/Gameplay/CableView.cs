using System.Collections;
using System.Collections.Generic;
using NetBuilder.Core;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Kabel UTP terpasang. Bidik kabel lalu tekan E untuk mencabutnya.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class CableView : MonoBehaviour, IInteractable
    {
        const float Radius = 0.008f;
        const float AimRadius = 0.035f; // area bidik jauh lebih tebal dari kabelnya agar mudah dibidik

        LevelSession session;
        NetworkDevice a, b;
        int portA, portB;
        List<Vector3> path;
        Material normal;
        MeshRenderer meshRenderer;

        public Link Link { get; private set; }
        public string Description => $"{a.Label} ↔ {b.Label}";

        public void Init(LevelSession owner, Link link, NetworkDevice from, NetworkDevice to, float restHeight, float lane, Material material)
        {
            session = owner;
            Link = link;
            a = from;
            b = to;
            normal = material;
            portA = a.TakePort();
            portB = b.TakePort();

            path = CablePath.Build(a.Port(portA), a.GetComponent<Collider>().bounds, b.Port(portB), b.GetComponent<Collider>().bounds, restHeight, lane);
            GetComponent<MeshFilter>().sharedMesh = CablePath.Tube(path, Radius, 8);
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;

            for (int i = 0; i + 4 < path.Count; i += 4)
            {
                Vector3 p0 = path[i], p1 = path[i + 4], dir = p1 - p0;
                if (dir.sqrMagnitude < 1e-6f) continue;
                var area = new GameObject("Area Bidik").AddComponent<CapsuleCollider>();
                area.transform.SetParent(transform, false);
                area.transform.SetPositionAndRotation((p0 + p1) / 2f, Quaternion.LookRotation(dir));
                area.isTrigger = true;
                area.direction = 2;
                area.radius = AimRadius;
                area.height = dir.magnitude + AimRadius * 2f;
            }
        }

        /// <summary>Kabel diputus (Fault Test) tampil merah.</summary>
        public void SetFaulted(bool faulted, Material faultMaterial) => meshRenderer.sharedMaterial = faulted ? faultMaterial : normal;

        /// <summary>Bola cahaya "paket data" bolak-balik di sepanjang kabel setelah Ping berhasil.</summary>
        public void PlayPacket(Material material) => StartCoroutine(Packet(material));

        IEnumerator Packet(Material material)
        {
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(transform, false);
            dot.transform.localScale = Vector3.one * 0.035f;
            dot.GetComponent<Renderer>().sharedMaterial = material;

            const float leg = 1.1f, total = leg * 4f; // dua kali bolak-balik agar sempat terlihat setelah konsol ditutup
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float u = Mathf.PingPong(t / leg, 1f) * (path.Count - 1);
                int i = Mathf.Min((int)u, path.Count - 2);
                dot.transform.position = Vector3.Lerp(path[i], path[i + 1], u - i);
                yield return null;
            }
            Destroy(dot);
        }

        public void ReleasePorts()
        {
            a.ReleasePort(portA);
            b.ReleasePort(portB);
        }

        public string Prompt => session.CablesLocked ? null : "Cabut kabel " + Description;

        public void Interact() => session.RemoveCable(this);

        void OnDestroy()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
        }
    }
}
