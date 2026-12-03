using Content.Shared._NF.River.Components;
using Content.Shared.Entry;
using Robust.Shared.Physics;
using Robust.Shared.Random;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace Content.Shared._NF.River;

public abstract partial class SharedRiverNodeSystem : EntitySystem
{
    public static Vector2 CalculateBezierTangent(Vector2 entryPoint, Vector2 controlPoint1, Vector2 controlPoint2, Vector2 endPoint, float t)
    {
        var s = 1 - t;
        return MathF.Pow(s, 2) * 3 * (controlPoint1 - entryPoint) + 2 * s * t * 3 * (controlPoint2 - controlPoint1) + MathF.Pow(t, 2) * 3 * (endPoint - controlPoint2);
    }

    public static Vector2 CalculatePointOnBezier(Vector2 entryPoint, Vector2 controlPoint1, Vector2 controlPoint2, Vector2 endPoint, float t)
    {
        var s = 1 - t;
        return entryPoint * MathF.Pow(s, 3) + controlPoint1 * 3.0f * MathF.Pow(s, 2) * t + controlPoint2 * 3.0f * s * MathF.Pow(t, 2) + endPoint * MathF.Pow(t, 3);
    }

    /// <summary>
    /// Checks if two Line Segments intersect anywhere other than at their vertex points.
    /// </summary>
    /// <param name="line1Start">One vertex of line 1</param>
    /// <param name="line1End">One vertex of line 1</param>
    /// <param name="line2Start">One vertex of line 2</param>
    /// <param name="line2End">One vertex of line 2</param>
    /// <returns>True if the lines intersect anywhere other than their vertex points, else returns false.</returns>
    public static bool CheckLineSegmentIntersect(Vector2 line1Start, Vector2 line1End, Vector2 line2Start, Vector2 line2End)
    {
        var dX1 = line1End.X - line1Start.X;
        var dX2 = line2End.X - line2Start.X;
        var dY1 = line1End.Y - line1Start.Y;
        var dY2 = line2End.Y - line2Start.Y;

        var p0 = dY2 * (line2End.X - line1Start.X) - dX2 * (line2End.Y - line1Start.Y);
        var p1 = dY2 * (line2End.X - line1End.X) - dX2 * (line2End.Y - line1End.Y);
        var p2 = dY1 * (line1End.X - line2Start.X) - dX1 * (line1End.Y - line2Start.Y);
        var p3 = dY1 * (line1End.X - line2End.X) - dX1 * (line1End.Y - line2End.Y);

        return (p0 * p1 < 0 && p2 * p3 < 0);
    }
}
