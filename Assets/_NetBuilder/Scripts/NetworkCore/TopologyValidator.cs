using System.Linq;

namespace NetBuilder.Core
{
    public enum TopologyType { Bus, Ring, Star, Mesh, Hybrid }

    public readonly struct ValidationResult
    {
        public readonly bool Valid;
        public readonly string Message;

        ValidationResult(bool valid, string message)
        {
            Valid = valid;
            Message = message;
        }

        public static ValidationResult Ok(string message) => new ValidationResult(true, message);
        public static ValidationResult Fail(string message) => new ValidationResult(false, message);
    }

    /// <summary>Aturan pola lima topologi. Porting 1:1 dari validateTopology di prototype HTML.</summary>
    public static class TopologyValidator
    {
        public static ValidationResult Validate(NetworkGraph g, TopologyType topology, bool terminatorsInstalled = false)
        {
            var pcs = g.NodesOfType(NodeType.PC).ToList();
            var sw = g.NodesOfType(NodeType.Switch).FirstOrDefault();
            var bus = g.NodesOfType(NodeType.Bus).FirstOrDefault();
            int linkCount = g.Links.Count;

            switch (topology)
            {
                case TopologyType.Bus:
                    if (pcs.Count != 4 || bus == null || linkCount != 4)
                        return ValidationResult.Fail("Bus membutuhkan 4 PC, 1 backbone, dan 4 kabel.");
                    if (!pcs.All(p => g.Degree(p.Id) == 1 && g.HasLink(p.Id, bus.Id)) || g.Degree(bus.Id) != 4)
                        return ValidationResult.Fail("Hubungkan setiap PC langsung ke backbone Bus.");
                    if (!terminatorsInstalled)
                        return ValidationResult.Fail("Pasang terminator pada kedua ujung backbone.");
                    break;

                case TopologyType.Ring:
                    if (pcs.Count != 4 || linkCount != 4)
                        return ValidationResult.Fail("Ring membutuhkan 4 PC dan 4 kabel.");
                    if (!pcs.All(p => g.Degree(p.Id) == 2))
                        return ValidationResult.Fail("Setiap PC pada Ring harus memiliki tepat dua tetangga.");
                    if (g.Reachable(pcs[0].Id).Count != 4)
                        return ValidationResult.Fail("Sambungan belum membentuk satu lingkaran tertutup.");
                    break;

                case TopologyType.Star:
                    if (pcs.Count != 3 || sw == null || linkCount != 3)
                        return ValidationResult.Fail("Star membutuhkan 3 PC, 1 Switch, dan 3 kabel.");
                    if (!pcs.All(p => g.Degree(p.Id) == 1 && g.HasLink(p.Id, sw.Id)) || g.Degree(sw.Id) != 3)
                        return ValidationResult.Fail("Topologi Star harus menghubungkan setiap PC langsung ke Switch pusat.");
                    break;

                case TopologyType.Mesh:
                    if (pcs.Count != 4 || linkCount != 6)
                        return ValidationResult.Fail("Full Mesh membutuhkan 4 PC dan 6 koneksi.");
                    if (!pcs.All(p => g.Degree(p.Id) == 3))
                        return ValidationResult.Fail("Setiap PC Mesh harus terhubung langsung ke tiga PC lainnya.");
                    for (int i = 0; i < pcs.Count; i++)
                        for (int j = i + 1; j < pcs.Count; j++)
                            if (!g.HasLink(pcs[i].Id, pcs[j].Id))
                                return ValidationResult.Fail("Masih ada pasangan PC yang belum terhubung langsung.");
                    break;

                case TopologyType.Hybrid:
                    if (pcs.Count != 5 || sw == null || linkCount != 6)
                        return ValidationResult.Fail("Hybrid membutuhkan 5 PC, 1 Switch, dan 6 koneksi.");
                    // Id slot tetap seperti di HTML: Ring = pc1-pc3, Star = Switch ke pc1, pc4, pc5.
                    bool ringOk = g.HasLink("pc1", "pc2") && g.HasLink("pc2", "pc3") && g.HasLink("pc3", "pc1")
                                  && g.Degree("pc1") == 3 && g.Degree("pc2") == 2 && g.Degree("pc3") == 2;
                    bool starOk = g.HasLink(sw.Id, "pc1") && g.HasLink(sw.Id, "pc4") && g.HasLink(sw.Id, "pc5")
                                  && g.Degree(sw.Id) == 3 && g.Degree("pc4") == 1 && g.Degree("pc5") == 1;
                    if (!ringOk || !starOk)
                        return ValidationResult.Fail("Hybrid harus menggabungkan Ring PC 1–3 dan Star dari Switch ke PC 1, 4, dan 5.");
                    break;
            }
            return ValidationResult.Ok("Struktur topologi sesuai dengan misi.");
        }

        /// <summary>Node awal untuk BFS/ping: Bus → backbone, Star/Hybrid → Switch, Ring/Mesh → PC pertama.</summary>
        public static NetworkNode FindRoot(NetworkGraph g, TopologyType topology)
        {
            var preferred = topology == TopologyType.Bus ? NodeType.Bus
                : topology == TopologyType.Star || topology == TopologyType.Hybrid ? NodeType.Switch
                : NodeType.PC;
            return g.NodesOfType(preferred).FirstOrDefault()
                   ?? g.NodesOfType(NodeType.PC).FirstOrDefault()
                   ?? g.Nodes.FirstOrDefault();
        }
    }
}
