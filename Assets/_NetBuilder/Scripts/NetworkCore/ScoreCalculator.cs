using System;
using System.Linq;

namespace NetBuilder.Core
{
    public readonly struct Score
    {
        public readonly int Efficiency;
        public readonly int Connectivity;
        public readonly int Reliability;
        public readonly int Total;
        public bool Passed => Total >= ScoreCalculator.PassThreshold;

        public Score(int efficiency, int connectivity, int reliability, int total)
        {
            Efficiency = efficiency;
            Connectivity = connectivity;
            Reliability = reliability;
            Total = total;
        }
    }

    /// <summary>Skor 30:40:30 dengan ambang 70. Porting dari calculateScores di prototype HTML.</summary>
    public static class ScoreCalculator
    {
        public const int PassThreshold = 70;

        public static Score Calculate(NetworkGraph g, string rootId, string faultedLinkId = null)
        {
            var pcs = g.NodesOfType(NodeType.PC).ToList();

            int efficiency = g.TotalCost <= g.Budget && g.TotalMeters <= g.CableQuota
                ? Round(100 * (1 - (double)g.TotalCost / g.Budget))
                : 0;

            int connectivity = 0, reliability = 0;
            if (rootId != null && pcs.Count > 0)
            {
                var reach = g.Reachable(rootId, faultedLinkId);
                connectivity = Round((double)pcs.Count(p => reach.Contains(p.Id)) / pcs.Count * 100);
            }
            if (rootId != null && g.Links.Count > 0)
            {
                double total = 0;
                foreach (var link in g.Links)
                {
                    var reach = g.Reachable(rootId, link.Id);
                    total += (double)pcs.Count(p => reach.Contains(p.Id)) / Math.Max(1, pcs.Count);
                }
                reliability = Round(total / g.Links.Count * 100);
            }

            return new Score(efficiency, connectivity, reliability,
                Round(0.3 * efficiency + 0.4 * connectivity + 0.3 * reliability));
        }

        // JS Math.round membulatkan .5 ke atas; pembulatan banker's bawaan C# akan menggeser skor dari versi HTML.
        static int Round(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
    }
}
