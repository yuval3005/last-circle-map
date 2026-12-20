internal static class PathClipper
{
    public static List<List<TownPoint>> OutsideCircle(IReadOnlyList<TownPoint> nodes, double radius)
    {
        var result = new List<List<TownPoint>>();
        List<TownPoint>? current = null;
        for (int index = 1; index < nodes.Count; index++)
        {
            var a = nodes[index - 1];
            var b = nodes[index];
            double dx = b.x - a.x, dz = b.z - a.z;
            double length = dx * dx + dz * dz;
            if (length == 0)
                continue;
            var cuts = new List<double> { 0, 1 };
            double projection = a.x * dx + a.z * dz;
            double discriminant = projection * projection - length * (a.x * a.x + a.z * a.z - radius * radius);
            if (discriminant > 0)
            {
                double root = Math.Sqrt(discriminant);
                foreach (double fraction in new[] { (-projection - root) / length, (-projection + root) / length })
                    if (fraction > 0 && fraction < 1)
                        cuts.Add(fraction);
            }
            cuts.Sort();
            for (int cut = 1; cut < cuts.Count; cut++)
            {
                double middle = (cuts[cut - 1] + cuts[cut]) / 2;
                double x = a.x + dx * middle, z = a.z + dz * middle;
                if (x * x + z * z < radius * radius)
                {
                    current = null;
                    continue;
                }
                var start = Interpolate(a, b, cuts[cut - 1]);
                var end = Interpolate(a, b, cuts[cut]);
                if (current == null)
                {
                    current = new List<TownPoint> { start };
                    result.Add(current);
                }
                if (current[^1] != end)
                    current.Add(end);
            }
        }
        return result.Where(chunk => chunk.Count >= 2).ToList();
    }

    private static TownPoint Interpolate(TownPoint a, TownPoint b, double fraction) => fraction == 0 ? a :
        fraction == 1 ? b : new TownPoint((float)(a.x + (b.x - a.x) * fraction),
            (float)(a.y + (b.y - a.y) * fraction), (float)(a.z + (b.z - a.z) * fraction));
}
