namespace GoldenDome.CompatibilityProbe;

internal enum HitResult { AlreadyRemoved, Damaged, Depleted }

internal static class GroupIntegrity
{
    internal const int Capacity = 6; // Proposed balance value.

    internal static HitResult ApplyHit(ref int remaining)
    {
        if (remaining <= 0) return HitResult.AlreadyRemoved;
        remaining--;
        return remaining == 0 ? HitResult.Depleted : HitResult.Damaged;
    }
}
