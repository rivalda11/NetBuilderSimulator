using System.Collections.Generic;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>Geometri kabel UTP: rute di atas meja dan mesh tabung di sepanjang rute itu.</summary>
    public static class CablePath
    {
        /// <summary>
        /// Rute rapi di permukaan meja: keluar dari port, memutari badan perangkat bila port menghadap menjauh (port belakang PC),
        /// lalu berbelok siku lewat jalur di antara kedua perangkat. <paramref name="lane"/> menggeser jalur agar kabel sejajar tidak menumpuk.
        /// </summary>
        public static List<Vector3> Build(Transform from, Bounds fromBody, Transform to, Bounds toBody, float restHeight, float lane)
        {
            var start = new List<Vector3> { from.position };
            var end = new List<Vector3> { to.position };
            var dirA = Exit(from, fromBody, to.position, restHeight, start);
            var dirB = Exit(to, toBody, from.position, restHeight, end);
            if (dirA == Vector3.zero) dirA = dirB == Vector3.zero ? MajorAxis(to.position - from.position) : -dirB; // tap backbone menghadap atas
            if (dirB == Vector3.zero) dirB = -dirA;

            Vector3 ea = start[start.Count - 1], eb = end[end.Count - 1];
            float a = Vector3.Dot(ea, dirA), b = Vector3.Dot(eb, dirA);
            // Searah (mis. dua PC sebaris): sedikit di luar keduanya, jangan sampai lewat tepi meja.
            float mid = Vector3.Dot(dirA, dirB) > 0.5f ? Mathf.Max(a, b) + 0.02f + lane * 0.5f : (a + b) / 2f + lane;
            start.Add(ea + dirA * (mid - a));
            start.Add(eb + dirA * (mid - b));
            end.Reverse();
            start.AddRange(end);

            var keys = new List<Vector3>();
            foreach (var p in start)
                if (keys.Count == 0 || (p - keys[keys.Count - 1]).sqrMagnitude > 1e-6f) keys.Add(p);
            return Smooth(keys, 8);
        }

        /// <summary>Titik keluar port sampai menempel di meja. Mengembalikan arah jalur berikutnya (nol bila port menghadap atas).</summary>
        static Vector3 Exit(Transform port, Bounds body, Vector3 target, float y, List<Vector3> keys)
        {
            var outPoint = port.position + port.forward * 0.06f;
            keys.Add(outPoint);
            var f = Vector3.ProjectOnPlane(port.forward, Vector3.up);
            if (f.sqrMagnitude < 0.25f)
            {
                keys.Add(Rest(outPoint, y));
                return Vector3.zero;
            }
            f.Normalize();
            var rest = Rest(outPoint + f * 0.05f, y);
            keys.Add(rest);
            // Perangkat sebaris (selisih beberapa cm) tidak perlu memutar.
            if (Vector3.Dot(f, target - port.position) > -0.1f) return f;

            // Port menghadap menjauhi tujuan: lewat samping badan perangkat (sisi yang dekat tujuan) sampai ke depannya.
            var side = Vector3.Cross(Vector3.up, f);
            if (Vector3.Dot(side, target - port.position) < 0f) side = -side;
            float Extent(Vector3 axis) => Mathf.Abs(axis.x) * body.extents.x + Mathf.Abs(axis.z) * body.extents.z;
            var center = Rest(body.center, y);
            var beside = rest + side * (Vector3.Dot(center - rest, side) + Extent(side) + 0.05f);
            keys.Add(beside);
            keys.Add(beside - f * (Vector3.Dot(rest - center, f) + Extent(f) + 0.05f));
            return -f;
        }

        static Vector3 MajorAxis(Vector3 d) =>
            Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));

        static Vector3 Rest(Vector3 p, float y) => new Vector3(p.x, y, p.z);

        static List<Vector3> Smooth(List<Vector3> k, int steps)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < k.Count - 1; i++)
            {
                Vector3 p0 = k[Mathf.Max(i - 1, 0)], p1 = k[i], p2 = k[i + 1], p3 = k[Mathf.Min(i + 2, k.Count - 1)];
                for (int s = 0; s < steps; s++) points.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
            }
            points.Add(k[k.Count - 1]);
            return points;
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        /// <summary>Tabung bulat di sepanjang path (koordinat dunia). Frame dibawa dari titik ke titik agar tidak terpelintir.</summary>
        public static Mesh Tube(List<Vector3> path, float radius, int sides)
        {
            var vertices = new List<Vector3>(path.Count * sides);
            var normals = new List<Vector3>(path.Count * sides);
            var triangles = new List<int>((path.Count - 1) * sides * 6);
            Vector3 tangent = Vector3.forward, normal = Vector3.up;

            for (int i = 0; i < path.Count; i++)
            {
                var t = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
                if (t.sqrMagnitude > 1e-8f) tangent = t.normalized;
                normal = Vector3.ProjectOnPlane(normal, tangent);
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.ProjectOnPlane(Vector3.right, tangent);
                normal.Normalize();
                var binormal = Vector3.Cross(tangent, normal);
                for (int s = 0; s < sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    var n = normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle);
                    vertices.Add(path[i] + n * radius);
                    normals.Add(n);
                }
            }

            for (int i = 0; i < path.Count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * sides + s, b = i * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }

            var mesh = new Mesh { name = "Kabel UTP" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
