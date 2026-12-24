using System;
using UnityEngine;

namespace GoldenDome;

internal static class OrbitMath
{
    // Per game tick, in units of the current layer's radius.
    internal const float Speed = 0.012f;
    internal static bool SatelliteHit(float roll) => roll < 0.90f;

    // Area fraction of a spherical cap = (1 - cos(angle)) / 2.
    internal static float CapCos(bool satellite) => 1f - 2f * (satellite ? 0.60f : 0.35f);

    internal static bool Covers(Vector3 from, Vector3 to, bool satellite)
    {
        if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) return false;
        return Vector3.Dot(from.normalized, to.normalized) >= CapCos(satellite) - 1e-6f;
    }

    // Move along the globe instead of cutting a chord through the terrain.
    internal static Vector3 Advance(Vector3 from, Vector3 to, float radius)
    {
        float a = from.magnitude, b = to.magnitude;
        if (a < 1e-5f || b < 1e-5f) return from;
        Vector3 u = from / a, v = to / b;
        float dot = Math.Clamp(Vector3.Dot(u, v), -1f, 1f);
        Vector3 tangent = v - u * dot;
        float angle = MathF.Atan2(tangent.magnitude, dot);
        float arc = Math.Max(a, b) * angle;
        float total = MathF.Sqrt(arc * arc + (b - a) * (b - a));
        float step = Speed * radius;
        if (total <= step) return to;
        float t = step / total;
        if (tangent.sqrMagnitude < 1e-10f && dot < 0f)
            tangent = Vector3.Cross(u, MathF.Abs(u.y) < 0.9f ? Vector3.up : Vector3.right);
        float turn = angle * t;
        return (u * MathF.Cos(turn) + tangent.normalized * MathF.Sin(turn)) * (a + (b - a) * t);
    }

    // Closest approach during this tick in target-relative coordinates.
    internal static bool Contact(Vector3 before, Vector3 after, float hitRadius)
    {
        Vector3 delta = after - before;
        float t = delta.sqrMagnitude < 1e-12f ? 0f :
            Math.Clamp(-Vector3.Dot(before, delta) / delta.sqrMagnitude, 0f, 1f);
        return (before + delta * t).sqrMagnitude <= hitRadius * hitRadius;
    }
}
