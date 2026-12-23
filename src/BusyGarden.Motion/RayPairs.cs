namespace BusyGarden.Motion;

/// <summary>Which ray becomes which. The hero always stays the hero, the others go the shortest way together.</summary>
public static class RayPairs
{
    /// <summary>The rays of a shape in the order of the rays of the home they come from.</summary>
    public static RayStroke[] Order(IReadOnlyList<RayStroke> home, IReadOnlyList<RayStroke> shape)
    {
        if (home.Count != shape.Count) throw new ArgumentException("Ray counts must match.", nameof(shape));
        var (first, second) = (Hero(home), Hero(shape));
        var rows = Enumerable.Range(0, home.Count).Where(i => i != first).ToArray();
        var columns = Enumerable.Range(0, shape.Count).Where(i => i != second).ToArray();
        var pairs = Nearest(rows.Length, (i, k) =>
        {
            var (a, b) = (home[rows[i]], shape[columns[k]]);
            return (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
        });
        var ordered = new RayStroke[home.Count];
        if (first >= 0) ordered[first] = shape[second];
        for (var i = 0; i < rows.Length; i++) ordered[rows[i]] = shape[columns[pairs[i]]];
        return ordered;

        int Hero(IReadOnlyList<RayStroke> rays)
        {
            var heroes = Enumerable.Range(0, rays.Count).Where(i => rays[i].Hero).ToArray();
            return heroes.Length == 1 ? heroes[0] : throw new ArgumentException("A shape needs exactly one hero ray.");
        }
    }

    // The Hungarian method: the smallest sum of costs, 48 rays take well under a millisecond.
    private static int[] Nearest(int n, Func<int, int, double> cost)
    {
        var (u, v) = (new double[n + 1], new double[n + 1]);
        var (owner, way) = (new int[n + 1], new int[n + 1]);
        for (var i = 1; i <= n; i++)
        {
            owner[0] = i;
            var column = 0;
            var least = Enumerable.Repeat(double.PositiveInfinity, n + 1).ToArray();
            var used = new bool[n + 1];
            do
            {
                used[column] = true;
                var (row, next, delta) = (owner[column], 0, double.PositiveInfinity);
                for (var j = 1; j <= n; j++)
                {
                    if (used[j]) continue;
                    var value = cost(row - 1, j - 1) - u[row] - v[j];
                    if (value < least[j]) (least[j], way[j]) = (value, column);
                    if (least[j] < delta) (delta, next) = (least[j], j);
                }
                for (var j = 0; j <= n; j++)
                    if (used[j]) { u[owner[j]] += delta; v[j] -= delta; }
                    else least[j] -= delta;
                column = next;
            }
            while (owner[column] != 0);
            for (; column != 0; column = way[column]) owner[column] = owner[way[column]];
        }
        var pairs = new int[n];
        for (var j = 1; j <= n; j++) pairs[owner[j] - 1] = j - 1;
        return pairs;
    }
}
