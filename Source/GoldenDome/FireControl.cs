using System;
using System.Collections.Generic;

namespace GoldenDome;

internal enum FireMode { Standby, Spread, Salvo }
internal enum DomeWeapon { Laser, Kinetic }
internal enum GroundWeapon { Kinetic, OrbitalLaser }
internal enum DefenseScope { Sites, Hostile, All }

// One snapshot shared by all groups in the same scan. ID is the saved WorldObject.ID.
internal sealed class Track(int id, int layer, bool hostile, bool incoming, bool own, float progress)
{
    internal readonly int Id = id, Layer = layer;
    internal readonly bool Hostile = hostile, Incoming = incoming, Own = own;
    internal readonly float Progress = progress;
    internal bool ThreatensAircraft, Nuclear, Aircraft, SensorHidden;
    internal FireControl Defends;
    internal int Committed, Attempts, Lasers;

    internal static int Priority(Track a, Track b)
    {
        int order = b.Nuclear.CompareTo(a.Nuclear);
        if (order == 0) order = a.Aircraft.CompareTo(b.Aircraft);
        if (order == 0) order = b.Incoming.CompareTo(a.Incoming);
        if (order == 0) order = b.Progress.CompareTo(a.Progress);
        return order != 0 ? order : a.Id.CompareTo(b.Id);
    }
}

internal sealed class FireControl
{
    internal const int Interval = 10, AimTicks = 30, Period = 60, ManualPeriod = 30, PackSize = 6, Reload = 30000;
    internal const float HitChance = 0.85f;
    internal static bool Hit(float roll) => roll < HitChance;
    internal FireMode Mode;
    internal DefenseScope Scope;
    internal DomeWeapon Weapon;
    internal bool Balanced, Escort, EngageAircraft;
    internal int ManualAt;

    // A separate, per-group clock shared by both ground weapons.
    internal const int StrikeCooldown = 60000, KineticRadius = 32;
    internal GroundWeapon StrikeMode;
    internal int StrikeReadyAt;

    internal int StrikeDelay(int now) => Math.Max(0, StrikeReadyAt - now);

    internal bool TryStrike(GroundWeapon selected, int count, int now)
    {
        if (StrikeMode != selected || StrikeDelay(now) > 0) return false;
        // Only the ammunition is shared. Ground fire has its own command clock.
        if (Balanced)
        {
            var pack = StrikePack(count);
            if (pack == null) return false;
            pack.TakeRound(now);
            if (pack.Rounds == 0) pack.Release();
        }
        else
        {
            var slot = ReadyChannel(count, now);
            if (slot == null) return false;
            slot.Until = now + ManualPeriod;
            if (slot.Target >= 0) slot.FireAt = Math.Max(slot.FireAt, slot.Until);
        }
        StrikeReadyAt = now + StrikeCooldown;
        return true;
    }

    internal sealed class Channel
    {
        internal int Target = -1;
        internal int FireAt, Until;
        internal int Rounds = PackSize, ReloadAt;

        internal void TakeRound(int now)
        {
            if (Rounds == PackSize) ReloadAt = now + Reload;
            Rounds--;
        }

        internal void Release()
        {
            Target = -1;
            FireAt = 0;
        }
    }

    // V0.0.20 saves only had deadlines for empty magazines. Start partial ones on load.
    internal static int RestorePack(int rounds, ref int deadline, int now)
    {
        rounds = Math.Clamp(rounds, 0, PackSize);
        if (rounds == PackSize || (deadline > 0 && now >= deadline))
        {
            deadline = 0;
            return PackSize;
        }
        if (deadline <= 0) deadline = now + Reload;
        return rounds;
    }

    internal void Restore(int version, int count, int now)
    {
        if (!Enum.IsDefined(StrikeMode)) StrikeMode = GroundWeapon.Kinetic;
        if (!Enum.IsDefined(Weapon)) Weapon = DomeWeapon.Laser;
        if (!Enum.IsDefined(Mode)) Mode = FireMode.Standby;
        if (!Enum.IsDefined(Scope)) Scope = DefenseScope.Sites;
        foreach (var slot in Slots)
        {
            // In 0.0.6 "until" meant either lock completion or the former 1-hour cooldown.
            if (version == 0)
            {
                slot.Release();
                slot.Until = 0;
                slot.Rounds = PackSize;
                slot.ReloadAt = 0;
            }
            if (slot.Target < 0 || slot.FireAt <= 0) slot.Release();
            slot.Rounds = RestorePack(slot.Rounds, ref slot.ReloadAt, now);
        }
        Trim(Math.Clamp(count, 1, Slots.Length));
    }

    internal void Sync(bool balanced, int now)
    {
        Balanced = balanced;
        foreach (var slot in Slots)
            if (slot.ReloadAt > 0 && now >= slot.ReloadAt)
            {
                slot.Rounds = PackSize;
                slot.ReloadAt = 0;
            }
    }

    internal int Stock(int count, int now)
    {
        int available = 0;
        for (int i = 0; i < count; i++)
            available += Balanced ? Slots[i].Rounds : (Slots[i].Until <= now ? 1 : 0);
        return available;
    }

    private Channel StrikePack(int count)
    {
        Channel pack = null;
        for (int i = 0; i < count; i++)
        {
            var option = Slots[i];
            if (option.Rounds > 0 && (pack == null || option.Rounds < pack.Rounds)) pack = option;
        }
        return pack;
    }

    internal bool HasRound(Channel slot) => !Balanced || slot.Rounds > 0;

    private bool Spend(Channel launcher, int now, int interval)
    {
        if (launcher.Until > now || !HasRound(launcher)) return false;
        if (Balanced) launcher.TakeRound(now);
        launcher.Release();
        launcher.Until = now + interval;
        return true;
    }

    internal int ManualDelay(int count, int now)
    {
        int next = int.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            int ready = HasRound(slot) ? slot.Until : Math.Max(slot.Until, slot.ReloadAt);
            next = Math.Min(next, ready);
        }
        return Math.Max(0, Math.Max(ManualAt, next) - now);
    }

    private Channel ReadyChannel(int count, int now)
    {
        Channel chosen = null;
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            if (slot.Until > now || !HasRound(slot)) continue;
            chosen = slot;
            if (slot.Target < 0) break;
        }
        return chosen;
    }

    internal bool Manual(bool satellite, int count, int now)
    {
        if ((!satellite && Mode != FireMode.Standby) || ManualDelay(count, now) > 0) return false;
        var chosen = ReadyChannel(count, now);
        if (chosen == null || !Spend(chosen, now, ManualPeriod)) return false;
        ManualAt = now + ManualPeriod;
        return true;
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
        for (int i = 0; i < count; i++)
            if (Slots[i].Target >= 0 || (Slots[i].Until <= now + AimTicks && HasRound(Slots[i]))) return true;
        return false;
    }

    private bool Accept(Track t, int layer)
    {
        if (t.Own || t.Layer != layer) return false;
        if (t.Defends == this) return true;
        if (Mode == FireMode.Standby || t.SensorHidden) return false;
        return t.Aircraft ? EngageAircraft && t.Hostile :
            Scope == DefenseScope.All || Scope == DefenseScope.Hostile && t.Hostile ||
            Scope == DefenseScope.Sites && t.Incoming || Escort && t.ThreatensAircraft;
    }

    private int TargetLimit => Mode == FireMode.Salvo ? 2 : 1;

    // Validate existing locks first. All groups finish this phase before any new assignment.
    internal void Refresh(Dictionary<int, Track> detected, int layer, int count, int now,
        Func<Track, bool> covered = null, Action<Track> fire = null, bool deferFire = false)
    {
        Trim(count);
        // Keep the earliest locks when another launcher fills part of the salvo.
        // Stable insertion order breaks ties by channel number without moving the channels.
        Span<int> order = stackalloc int[GroupIntegrity.Capacity];
        int locked = 0;
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            if (slot.Target < 0) continue;
            int j = locked++;
            while (j > 0 && Slots[order[j - 1]].FireAt > slot.FireAt)
            {
                order[j] = order[j - 1];
                j--;
            }
            order[j] = i;
        }
        for (int i = 0; i < locked; i++)
        {
            var slot = Slots[order[i]];
            // The new scan already includes shots launched elsewhere during our aim.
            if (!detected.TryGetValue(slot.Target, out var t) || t.Committed >= TargetLimit || !Accept(t, layer) ||
                (covered != null && !covered(t)) || !HasRound(slot))
            {
                slot.Release();
                continue;
            }
            t.Committed++;
        }
        if (!deferFire) FireLocked(detected, count, now, fire);
    }

    // All groups have reserved their existing locks and in-flight shots.
    // Replace only unlaunched lower-priority orders, never refund a shot.
    internal void Prioritize(IReadOnlyList<Track> sorted, Dictionary<int, Track> detected,
        int layer, int count, int now, Func<Track, bool> covered = null)
    {
        if (sorted.Count == 0) return;
        int limit = TargetLimit;
        // Only the group under attack may bypass scope, standby and detection.
        for (int pass = 0; pass < 2; pass++)
        foreach (var t in sorted)
        {
            bool direct = t.Defends == this;
            if (pass == 0 && !direct) continue;
            if (pass == 1 && !t.Nuclear) break;
            if (pass == 1 && direct) continue;
            if (t.Committed >= limit || !Accept(t, layer) || (covered != null && !covered(t))) continue;
            while (t.Committed < limit)
            {
                Channel chosen = null;
                for (int i = 0; i < count; i++)
                {
                    var slot = Slots[i];
                    if (slot.Until > now + AimTicks || !HasRound(slot)) continue;
                    if (slot.Target < 0) { chosen = slot; break; }
                    var old = detected[slot.Target];
                    if (old.Defends != this && (direct || !old.Nuclear) && (chosen == null || Track.Priority(old, detected[chosen.Target]) > 0))
                        chosen = slot;
                }
                if (chosen == null) return;
                if (chosen.Target >= 0) detected[chosen.Target].Committed--;
                chosen.Target = t.Id;
                chosen.FireAt = now + AimTicks;
                t.Committed++;
            }
        }
    }

    internal void FireLocked(Dictionary<int, Track> detected, int count, int now, Action<Track> fire)
    {
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            if (slot.Target < 0 || slot.FireAt > now) continue;
            var t = detected[slot.Target];
            if (!Spend(slot, now, Period)) continue;
            t.Attempts++;
            fire?.Invoke(t);
        }
    }

    internal void Assign(IReadOnlyList<Track> sorted, int layer, int count, int now,
        Func<Track, bool> covered = null)
    {
        int limit = TargetLimit;
        int index = 0;
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            if (slot.Target >= 0 || slot.Until > now + AimTicks || !HasRound(slot)) continue;
            while (index < sorted.Count)
            {
                var t = sorted[index];
                if (t.Attempts > 0 || t.Committed >= limit || !Accept(t, layer) ||
                    (covered != null && !covered(t)))
                {
                    index++;
                    continue;
                }
                slot.Target = t.Id;
                slot.FireAt = now + AimTicks;
                t.Committed++;
                break;
            }
            if (index == sorted.Count) break;
        }
    }
}
