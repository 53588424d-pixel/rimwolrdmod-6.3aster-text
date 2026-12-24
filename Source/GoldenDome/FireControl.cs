using System.Collections.Generic;

namespace GoldenDome;

internal enum FireMode { Standby, Spread, Salvo }
internal enum DefenseScope { Sites, Hostile, All }

// One snapshot shared by all groups in the same scan. ID is the saved WorldObject.ID.
internal sealed class Track(int id, int layer, bool hostile, bool incoming, bool own, float progress)
{
    internal readonly int Id = id, Layer = layer;
    internal readonly bool Hostile = hostile, Incoming = incoming, Own = own;
    internal readonly float Progress = progress;
    internal int Committed, Attempts;

    internal static int Priority(Track a, Track b)
    {
        int order = b.Incoming.CompareTo(a.Incoming);
        if (order == 0) order = b.Progress.CompareTo(a.Progress);
        return order != 0 ? order : a.Id.CompareTo(b.Id);
    }
}

internal sealed class FireControl
{
    internal const int Interval = 10, AimTicks = 30, Cooldown = 2500;
    internal const float HitChance = 0.85f;
    internal static bool Hit(float roll) => roll < HitChance;
    internal FireMode Mode;
    internal DefenseScope Scope;
    internal sealed class Channel
    {
        internal int Target = -1;
        // When locked, Until means firing tick. When idle, it means next ready tick.
        internal int Until;
        internal void Release()
        {
            if (Target < 0) return;
            Target = -1;
            Until = 0;
        }
    }

    internal readonly Channel[] Slots = new Channel[GroupIntegrity.Capacity];
    internal FireControl()
    {
        for (int i = 0; i < Slots.Length; i++) Slots[i] = new Channel();
    }

    internal int Locks(int id)
    {
        int total = 0;
        foreach (var slot in Slots) if (slot.Target == id) total++;
        return total;
    }

    internal void Trim(int count)
    {
        for (int i = count; i < Slots.Length; i++) Slots[i].Release();
    }

    internal void Cancel() => Trim(0);

    internal bool NeedsScan(int count, int now)
    {
        if (Mode == FireMode.Standby) return false;
        for (int i = 0; i < count; i++)
            if (Slots[i].Target >= 0 || Slots[i].Until <= now) return true;
        return false;
    }

    private bool Accept(Track t, int layer) => !t.Own && t.Layer == layer &&
        (Scope == DefenseScope.All || Scope == DefenseScope.Hostile && t.Hostile ||
         Scope == DefenseScope.Sites && t.Incoming);

    // Validate existing locks first. All groups finish this phase before any new assignment.
    internal void Refresh(Dictionary<int, Track> detected, int layer, int count, int now)
    {
        Trim(count);
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            if (slot.Target < 0) continue;
            if (Mode == FireMode.Standby || !detected.TryGetValue(slot.Target, out var t) || !Accept(t, layer))
            {
                slot.Release();
                continue;
            }
            t.Committed++;
            if (slot.Until > now) continue;
            t.Attempts++;
            slot.Target = -1;
            slot.Until = now + Cooldown;
        }
    }

    internal void Assign(IReadOnlyList<Track> sorted, int layer, int count, int now)
    {
        if (Mode == FireMode.Standby) return;
        int limit = Mode == FireMode.Salvo ? 2 : 1;
        int index = 0;
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            if (slot.Target >= 0 || slot.Until > now) continue;
            while (index < sorted.Count)
            {
                var t = sorted[index];
                if (t.Attempts > 0 || t.Committed >= limit || !Accept(t, layer))
                {
                    index++;
                    continue;
                }
                slot.Target = t.Id;
                slot.Until = now + AimTicks;
                t.Committed++;
                break;
            }
            if (index == sorted.Count) break;
        }
    }
}
