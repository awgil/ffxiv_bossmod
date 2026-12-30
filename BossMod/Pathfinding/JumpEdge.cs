namespace BossMod.Pathfinding;

// line that player has to jump over to get from one side to the other (eg an edge of a raised platform or a low wall)
// if Up is set, jump is only needed when moving in that direction, eg it's possible to simply walk off a raised platform
public readonly record struct JumpEdge(WPos A, WPos B, WDir Up = default)
{
    public const float Margin = 1; // floor data is unreliable this close to the edge, eg there are gaps next to vertical walls
    public const float JumpDistance = 2.5f; // how far from the edge we should jump

    // all sides of a raised platform; corners can be in either order
    public static IEnumerable<JumpEdge> Platform(IReadOnlyList<WPos> corners)
    {
        var center = corners.Aggregate(default(WDir), (sum, c) => sum + c.ToWDir()) / corners.Count;
        for (var i = 0; i < corners.Count; ++i)
        {
            var (a, b) = (corners[i], corners[(i + 1) % corners.Count]);
            var normal = (b - a).OrthoL();
            yield return new(a, b, normal.Dot(center - a.ToWDir()) > 0 ? normal : -normal);
        }
    }

    // check whether we should jump right now if we're about to move by specified offset
    public static bool NeedJump(IReadOnlyList<JumpEdge> edges, WPos from, WDir move)
    {
        var distance = move.Length();
        if (edges.Count == 0 || distance <= 0)
            return false;
        var to = from + move * (Math.Min(distance, JumpDistance) / distance);
        return edges.Any(e => e.Crosses(from, to));
    }

    public bool IsNear(WPos p)
    {
        var dir = B - A;
        var len = dir.Length();
        return p.InRect(A, dir / len, len, 0, Margin);
    }

    // check whether moving in a straight line requires jumping over the edge
    public bool Crosses(WPos from, WPos to)
    {
        var move = to - from;
        if (Up != default && move.Dot(Up) <= 0)
            return false;
        var dir = B - A;
        return dir.Cross(from - A) * dir.Cross(to - A) < 0 && move.Cross(A - from) * move.Cross(B - from) <= 0;
    }
}
