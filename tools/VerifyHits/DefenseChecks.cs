using System;
using System.Collections.Generic;
using System.Linq;
using GoldenDome;

internal static class DefenseChecks
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Dome: " + name);
    }

    internal static void Run()
    {
        CheckLateInterceptors();
        CheckSelfDefense();
        CheckPriorities();
        CheckEscort();
        var traces = new List<Track>();
        for (int i = 0; i < 8; i++)
            traces.Add(new Track(i, 1, true, true, false, 0f));
        var byId = traces.ToDictionary(t => t.Id);
        var first = new FireControl();
        var other = new FireControl();
        first.Assign(traces, 1, 6, 0);
        Check(first.Locks(0) == 0, "default standby");
        first.Mode = other.Mode = FireMode.Spread;
        traces[0].Committed = 1;
        first.Assign(traces, 1, 6, 10);
        other.Assign(traces, 1, 6, 10);
        Check(first.Locks(0) == 0 && first.Locks(1) == 1 && first.Locks(6) == 1 &&
              other.Locks(7) == 1 && traces.All(t => t.Committed == 1), "six channels, ground and second group");
        first.Trim(3);
        Check(first.Locks(4) == 0, "damage cancels lost channels");
        foreach (var t in traces) t.Committed = 0;
        first.Refresh(byId, 1, 3, 30);
        Check(traces[1].Attempts == 0, "lock delay");
        foreach (var t in traces) t.Committed = 0;
        first.Refresh(byId, 1, 3, 40);
        first.Refresh(byId, 1, 3, 40);
        Check(traces[1].Attempts == 1 && first.Slots[0].Until == 100, "single settlement");
        first.Cancel();
        Check(!first.NeedsScan(3, 69) && first.NeedsScan(3, 70), "cooldown persists");

        var target = new Track(100, 1, false, false, false, 0f);
        var friend = new Track(101, 1, false, false, false, 0f);
        var foe = new Track(102, 1, true, false, false, 0f);
        var incoming = new Track(103, 1, false, true, false, 0f);
        var player = new Track(104, 1, false, true, true, 0f);
        var choices = new[] { target, friend, foe, incoming, player };
        foreach (var scope in Enum.GetValues<DefenseScope>())
        {
            var system = new FireControl { Mode = FireMode.Spread, Scope = scope };
            foreach (var item in choices) item.Committed = 0;
            system.Assign(choices, 1, 6, 100);
            Check(system.Locks(player.Id) == 0 && system.Locks(friend.Id) == (scope == DefenseScope.All ? 1 : 0)
                && system.Locks(foe.Id) == (scope == DefenseScope.Sites ? 0 : 1)
                && system.Locks(incoming.Id) == (scope == DefenseScope.Hostile ? 0 : 1), scope.ToString());
        }
        var salvo = new FireControl { Mode = FireMode.Salvo, Scope = DefenseScope.Hostile };
        foe.Committed = 0;
        salvo.Assign(choices, 2, 6, 120);
        Check(salvo.Locks(foe.Id) == 0, "layer");
        salvo.Assign(choices, 1, 6, 120);
        Check(salvo.Locks(foe.Id) == 2, "paired salvo");
        salvo.Refresh(byId, 1, 6, 150);
        Check(salvo.Locks(foe.Id) == 0 && salvo.Slots[0].Until == 0, "lost contact releases");
        foe.Committed = 0;
        salvo.Assign(choices, 1, 6, 160);
        foreach (var t in choices) t.Committed = 0;
        salvo.Refresh(choices.ToDictionary(t => t.Id), 1, 6, 190);
        Check(foe.Attempts == 2 && salvo.Slots[1].Until == 250, "two charges");
        var priority = new List<Track> { new(55, 1, true, false, false, .99f),
            new(56, 1, true, true, false, .4f), new(57, 1, true, true, false, .7f) };
        priority.Sort(Track.Priority);
        Check(priority.Select(t => t.Id).SequenceEqual(new[] { 57, 56, 55 }), "prioritize player, then progress");
        var reloaded = new FireControl { Mode = FireMode.Spread, Scope = DefenseScope.Hostile };
        reloaded.Slots[0].Target = 57;
        reloaded.Slots[0].FireAt = 530;
        reloaded.Slots[1].Until = 990;
        reloaded.Refresh(priority.ToDictionary(t => t.Id), 1, 2, 520);
        Check(reloaded.Locks(57) == 1 && reloaded.Slots[1].Until == 990, "restored deadlines");
        reloaded.Cancel();
        Check(reloaded.Locks(57) == 0 && reloaded.Slots[1].Until == 990, "settings change preserves cooldown");
        Check(FireControl.Hit(.8499f) && !FireControl.Hit(.85f), "85% boundary");
        CheckMagazines();
        Console.WriteLine("PASS dome scopes, six channels, damage, deconfliction, delay, cooldown, loss and salvo");
    }
    private static void CheckPriorities()
    {
        var plane = new Track(801, 1, true, false, false, 0) { Aircraft = true };
        var neutral = new Track(802, 1, false, false, false, 0) { Aircraft = true };
        var regular = new Track(803, 1, true, true, false, .99f);
        var nuclear = new Track(804, 1, true, false, false, .01f) { Nuclear = true };
        var all = new List<Track> { plane, regular, nuclear, neutral };
        all.Sort(Track.Priority);
        Check(all[0] == nuclear && all[1] == regular, "nuclear, missile, aircraft");
        var targets = all.ToDictionary(t => t.Id);
        var c = new FireControl { Mode = FireMode.Spread, Scope = DefenseScope.Sites, Balanced = true };
        c.Assign(all, 1, 1, 0);
        Check(c.Locks(803) == 1, "nuclear cannot widen policy");
        regular.Committed = 0;
        c.Refresh(targets, 1, 1, 30, deferFire: true);
        c.Scope = DefenseScope.Hostile;
        c.Prioritize(all, targets, 1, 1, 30, t => false);
        Check(c.Locks(803) == 1, "range gate");
        nuclear.Committed = 1;
        c.Prioritize(all, targets, 1, 1, 30);
        Check(c.Locks(803) == 1, "reserve existing shots");
        nuclear.Committed = 0;
        c.Prioritize(all, targets, 1, 1, 30);
        c.FireLocked(targets, 1, 30, null);
        Check(c.Locks(804) == 1 && regular.Committed == 0 && regular.Attempts == 0 && c.Stock(1, 30) == 6,
            "preempt before firing without debit");
        c.FireLocked(targets, 1, 60, null);
        Check(nuclear.Attempts == 1 && c.Stock(1, 60) == 5, "new aim time and one debit");
        var defense = new FireControl { Mode = FireMode.Salvo, Scope = DefenseScope.All };
        var aircraft = new[] { neutral, plane };
        defense.Assign(aircraft, 1, 6, 0);
        Check(plane.Committed == 0 && neutral.Committed == 0, "air defense opt-in");
        defense.EngageAircraft = true;
        defense.Assign(aircraft, 1, 6, 0);
        Check(plane.Committed == 2 && neutral.Committed == 0, "hostile aircraft only");
        defense.EngageAircraft = false;
        defense.Refresh(targets, 1, 6, 30);
        Check(plane.Attempts == 0 && defense.Locks(801) == 0, "switch off during aim");
        Console.WriteLine("PASS priority, preemption, timing, coverage, air policy, salvo and cancellation");
    }

    private static void CheckMagazines()
    {
        var old = new FireControl { Mode = FireMode.Salvo, Scope = DefenseScope.All };
        old.Slots[0].Target = 12;
        old.Slots[0].Until = 4420;
        old.Slots[1].Until = 7000;
        old.Restore(0, 6, 0);
        Check(old.Locks(12) == 0 && old.Stock(6, 0) == 6 && old.Mode == FireMode.Salvo &&
            old.Scope == DefenseScope.All, "0.0.6 migration");
        var manual = new FireControl();
        Check(manual.Stock(6, 0) == 6 && manual.Manual(false, 6, 0), "justice start");
        manual.Weapon = DomeWeapon.Kinetic;
        Check(manual.Stock(6, 29) == 5 && !manual.Manual(true, 6, 29), "manual shared lockout");
        Check(manual.Stock(6, 30) == 6 && manual.Manual(true, 6, 30), "manual replenishment");
        foreach (var mode in new[] { FireMode.Spread, FireMode.Salvo })
        {
            var c = new FireControl { Mode = mode };
            Check(!c.Manual(false, 6, 0) && c.Manual(true, 6, 0), "satellite order while automatic");
        }
        foreach (bool limited in new[] { true, false })
        {
            var solo = new FireControl();
            solo.Sync(limited, 0);
            Check(solo.Manual(true, 1, 0) && !solo.Manual(false, 1, 29) && solo.Manual(false, 1, 30),
                "last surviving satellite still accepts orders at tick 30");
        }
        CheckGroundAmmo();
        CheckBackgroundReload();
        var balanced = new FireControl();
        balanced.Sync(true, 0);
        for (int i = 0; i < 36; i++)
        {
            balanced.Weapon = i % 2 == 0 ? DomeWeapon.Laser : DomeWeapon.Kinetic;
            Check(balanced.Manual(i % 3 == 0, 6, i * 60), "36 shared shots");
            Check(balanced.Stock(6, i * 60) == 35 - i, "one debit per shot");
        }
        balanced.Restore(1, 6, 2160);
        Check(!balanced.Manual(true, 6, 2160) && balanced.ManualDelay(6, 2160) == 30000 - 2160, "empty");
        balanced.Sync(false, 2160);
        balanced.Sync(true, 29999);
        Check(balanced.Stock(6, 29999) == 0, "no refill on settings switch");
        balanced.Sync(true, 30000);
        Check(balanced.Stock(6, 30000) == 6 && balanced.Manual(false, 6, 30000), "12-hour boundary");
        balanced.Sync(true, 30360);
        Check(balanced.Stock(6, 30360) == 11, "independent reloads");

        foreach (bool limited in new[] { true, false })
        {
            var c = new FireControl { Mode = FireMode.Spread };
            var shots = new List<int>();
            for (int tick = 0; tick <= 390; tick += 10)
            {
                c.Sync(limited, tick);
                var targets = Enumerable.Range(1, 6).Select(id => new Track(id, 1, true, true, false, 0)).ToList();
                c.Refresh(targets.ToDictionary(t => t.Id), 1, 6, tick, t => true,
                    t => { t.Lasers++; shots.Add(tick); });
                c.Assign(targets, 1, 6, tick, t => true);
            }
            Check(shots.Count == (limited ? 36 : 42) &&
                shots.Select((when, i) => when == 30 + 60 * (i / 6)).All(ok => ok), "60-tick auto cadence");
        }
        var mixed = new FireControl { Mode = FireMode.Salvo };
        mixed.Sync(true, 0);
        var track = new Track(10, 1, true, true, false, 0);
        var input = new[] { track };
        mixed.Assign(input, 1, 6, 0, _ => false);
        Check(mixed.Locks(10) == 0, "reject outside coverage");
        mixed.Assign(input, 1, 6, 0);
        mixed.Refresh(input.ToDictionary(t => t.Id), 1, 6, 30, _ => false);
        Check(mixed.Stock(6, 30) == 36 && mixed.Locks(10) == 0, "range lost before fire");
        track.Committed = 0;
        mixed.Assign(input, 1, 6, 40);
        track.Committed = 0;
        mixed.Refresh(input.ToDictionary(t => t.Id), 1, 6, 70);
        Check(mixed.Manual(true, 6, 70) && mixed.Stock(6, 70) == 33, "paired auto plus manual");
        mixed.Mode = FireMode.Standby;
        mixed.Cancel();
        Check(mixed.Stock(4, 71) == 21, "damage removes capacity");
        Console.WriteLine("PASS six ready, 60-tick auto, 30-tick manual, 36 shared, pack reloads, 95% recheck, mixed fire");
    }

    private static void CheckEscort()
    {
        var c = new FireControl { Mode = FireMode.Spread, Balanced = true };
        var threat = new Track(901, 1, true, false, false, 0) { ThreatensAircraft = true };
        var tracks = new[] { threat };
        var lookup = tracks.ToDictionary(t => t.Id);
        c.Assign(tracks, 1, 1, 0);
        Check(c.Locks(901) == 0, "escort defaults off");
        c.Escort = true;
        c.Mode = FireMode.Standby;
        c.Assign(tracks, 1, 1, 0);
        Check(c.Locks(901) == 0, "standby suspends escort");
        c.Mode = FireMode.Spread;
        c.Assign(tracks, 1, 1, 0);
        Check(c.Locks(901) == 1, "air escort lock");
        threat.ThreatensAircraft = false;
        c.Refresh(lookup, 1, 1, 30);
        Check(c.Locks(901) == 0 && c.Stock(1, 30) == 6, "air target lost or decoy");
        threat.ThreatensAircraft = true;
        threat.Committed = 0;
        c.Assign(tracks, 1, 1, 40);
        threat.Committed = 0;
        c.Refresh(lookup, 1, 1, 70);
        Check(threat.Attempts == 1 && c.Stock(1, 70) == 5, "escort shares ammunition");
        var own = new Track(902, 1, true, false, true, 0) { ThreatensAircraft = true };
        var otherLayer = new Track(903, 2, true, false, false, 0) { ThreatensAircraft = true };
        c.Assign(new[] { own, otherLayer }, 1, 1, 160);
        Check(c.Locks(902) + c.Locks(903) == 0, "escort isolation");
        Console.WriteLine("PASS escort default, standby, acquire, loss, shared ammo, layer, faction");
    }

    private static void CheckLateInterceptors()
    {
        foreach (var mode in new[] { FireMode.Spread, FireMode.Salvo })
        foreach (var inFlight in new[] { 0, 1, 2 })
        {
            var c = new FireControl { Mode = mode, Scope = DefenseScope.All, Balanced = true };
            var t = new Track(900, 1, true, true, false, 0);
            c.Assign(new[] { t }, 1, 2, 0);
            // Next scan: a manual or ground launch happened during the 30-tick aim.
            t.Committed = inFlight;
            c.Refresh(new Dictionary<int, Track> { [t.Id] = t }, 1, 2, 30);
            int needed = Math.Max(0, (mode == FireMode.Salvo ? 2 : 1) - inFlight);
            Check(t.Attempts == needed && c.Stock(2, 30) == 12 - needed && c.Locks(t.Id) == 0,
                $"late assignment during {mode} aim with {inFlight} in flight");
        }
        var salvo = new FireControl { Mode = FireMode.Salvo, Scope = DefenseScope.All, Balanced = true };
        var late = new Track(901, 1, true, true, false, 0);
        salvo.Assign(new[] { late }, 1, 2, 0);
        salvo.Slots[0].FireAt = 40;
        salvo.Slots[1].FireAt = 30;
        late.Committed = 1;
        salvo.Refresh(new Dictionary<int, Track> { [late.Id] = late }, 1, 2, 30);
        Check(late.Attempts == 1 && salvo.Locks(late.Id) == 0 && salvo.Slots[0].Rounds == 6 &&
            salvo.Slots[1].Rounds == 5, "late shot keeps the earliest lock, regardless of slot");
        Console.WriteLine("PASS late manual and ground interceptors reduce pending automatic shots");
    }

    private static void CheckSelfDefense()
    {
        foreach (var mode in Enum.GetValues<FireMode>())
        foreach (var scope in Enum.GetValues<DefenseScope>())
        {
            var c = new FireControl { Mode = mode, Scope = scope };
            c.Sync(true, 10);
            var direct = new Track(920, 1, false, false, false, 0) { Defends = c, SensorHidden = true };
            var other = new Track(921, 1, true, true, false, 0) { Defends = new FireControl(), SensorHidden = true };
            var own = new Track(922, 1, true, true, true, 0) { Defends = c };
            var foreign = new Track(923, 2, true, true, false, 0) { Defends = c };
            var list = new[] { other, own, foreign, direct };
            var targets = list.ToDictionary(t => t.Id);
            int shots = mode == FireMode.Salvo ? 2 : 1;
            Check(c.NeedsScan(2, 10), "self scan");
            c.Assign(list, 1, 2, 10);
            Check(c.Locks(920) == shots && list.Take(3).All(t => t.Committed == 0), "direct only");
            direct.Committed = 0;
            c.Refresh(targets, 1, 2, 40);
            Check(direct.Attempts == shots && c.Stock(2, 40) == 12 - shots, "normal self-defense debit");
        }
        var system = new FireControl { Mode = FireMode.Spread, Scope = DefenseScope.Hostile };
        system.Sync(true, 0);
        var nuke = new Track(930, 1, true, true, false, 0) { Nuclear = true };
        var threat = new Track(931, 1, false, false, false, 0) { Defends = system, SensorHidden = true };
        var ordered = new[] { nuke, threat };
        var byId = ordered.ToDictionary(t => t.Id);
        system.Assign(ordered, 1, 1, 0);
        nuke.Committed = 0;
        system.Refresh(byId, 1, 1, 30, deferFire: true);
        system.Prioritize(ordered, byId, 1, 1, 30);
        Check(system.Locks(931) == 1 && nuke.Committed == 0, "self before nuclear");
        threat.Defends = null;
        system.Refresh(byId, 1, 1, 60);
        Check(system.Locks(931) == 0 && system.Stock(1, 60) == 6, "retarget releases lock without debit");
        Console.WriteLine("PASS direct self-defense in all modes and scopes, priority, retarget and shared ammo");
    }

    private static void CheckBackgroundReload()
    {
        var c = new FireControl { Balanced = true, Mode = FireMode.Spread };
        var a = new Track(601, 1, true, true, false, 0);
        var b = new Track(602, 1, true, true, false, 0);
        var targets = new[] { a, b };
        c.Assign(targets, 1, 2, 0);
        a.Committed = b.Committed = 0;
        c.Refresh(targets.ToDictionary(t => t.Id), 1, 2, 30);
        Check(c.Slots.Take(2).All(s => s.Rounds == 5 && s.ReloadAt == 30030),
            "simultaneous launchers each start a clock");
        c.Restore(1, 2, 4000);
        Check(c.Manual(true, 2, 4000) && c.Stock(2, 4000) == 9, "active timers leave rounds usable");
        c.Sync(true, 30029);
        Check(c.Stock(2, 30029) == 9, "no early refill");
        c.Sync(true, 30030);
        Check(c.Stock(2, 30030) == 12 && c.Slots[0].ReloadAt == 0, "partial packs refill on first-shot deadline");
        Check(c.TryStrike(GroundWeapon.Kinetic, 2, 31000) && c.Slots[0].ReloadAt == 61000, "new ground cycle");
        c.Slots[0].Rounds = 0;
        c.Slots[1].Rounds = 2;
        c.Restore(1, 2, 32000);
        Check(c.Slots[0].ReloadAt == 61000 && c.Slots[1].ReloadAt == 62000 && c.Stock(2, 32000) == 2,
            "legacy partial starts now and empty keeps deadline");
        a.Committed = a.Attempts = 0;
        c.Assign(new[] { a }, 1, 2, 32000);
        Check(c.Slots[0].Target < 0 && c.Slots[1].Target == a.Id, "empty launcher cannot reserve");
        c.Sync(true, 61000);
        Check(c.Stock(2, 61000) == 8, "staggered timer retained");
        Console.WriteLine("PASS Dome partial and empty first-shot refill, independent launchers and saved deadlines");
    }

    private static void CheckGroundAmmo()
    {
        Check(FireControl.KineticRadius == 32, "kinetic radius");
        foreach (bool limited in new[] { true, false })
        foreach (var mode in Enum.GetValues<FireMode>())
        foreach (var weapon in Enum.GetValues<GroundWeapon>())
        {
            var other = weapon == GroundWeapon.Kinetic ? GroundWeapon.OrbitalLaser : GroundWeapon.Kinetic;
            var c = new FireControl { Mode = mode, StrikeMode = weapon };
            c.Sync(limited, 10);
            int full = limited ? 36 : 6;
            Check(!c.TryStrike(other, 6, 10) && c.Stock(6, 10) == full && c.StrikeReadyAt == 0, "stale aim");
            Check(c.TryStrike(weapon, 6, 10) && c.Stock(6, 10) == full - 1 && c.ManualAt == 0, "one shared round");
            c.StrikeMode = other;
            c.Restore(1, 6, 10);
            Check(!c.TryStrike(other, 6, 10) && c.Stock(6, 10) == full - 1 &&
                c.Manual(true, 6, 10) && c.Stock(6, 10) == full - 2, "independent ground clock");
            Check(!c.TryStrike(other, 6, 60009) && c.TryStrike(other, 6, 60010) &&
                c.StrikeDelay(60010) == 60000, "one day shared across weapons");
            c.StrikeMode = (GroundWeapon)99;
            c.Restore(1, 6, 60010);
            Check(c.StrikeMode == GroundWeapon.Kinetic && !c.TryStrike(GroundWeapon.Kinetic, 6, 60011),
                "invalid mode preserves deadline");
        }
        var last = new FireControl { Mode = FireMode.Spread };
        last.Slots[0].Target = 101;
        last.Slots[0].FireAt = 20;
        Check(last.TryStrike(GroundWeapon.Kinetic, 1, 10) && last.Stock(1, 39) == 0 && last.Stock(1, 40) == 1 &&
            last.Locks(101) == 1 && last.Slots[0].FireAt == 40, "justice preserves lock, delays launch");
        var busy = new FireControl();
        Check(busy.Manual(false, 1, 10) && !busy.TryStrike(GroundWeapon.Kinetic, 1, 39) &&
            busy.StrikeReadyAt == 0 && busy.TryStrike(GroundWeapon.Kinetic, 1, 40), "empty justice, no cooldown");
        var pack = new FireControl { Balanced = true };
        for (int i = 0; i < 5; i++) Check(pack.Manual(false, 1, 30 * i), "use five rounds");
        Check(pack.TryStrike(GroundWeapon.Kinetic, 1, 150) && pack.Stock(1, 150) == 0 &&
            pack.Slots[0].ReloadAt == 30000, "ground strike empties pack");
        pack.Sync(true, 30000);
        Check(pack.Manual(false, 1, 30000) && pack.StrikeDelay(30000) == 30150, "reload during ground cooldown");
        var empty = new FireControl { Balanced = true };
        for (int i = 0; i < 6; i++) Check(empty.Manual(false, 1, 30 * i), "use all rounds");
        Check(!empty.TryStrike(GroundWeapon.Kinetic, 1, 180) && empty.StrikeReadyAt == 0,
            "empty pack cannot borrow from lost satellites");
        Console.WriteLine("PASS both ground weapons, all modes, shared debit, lock, empty stock, reload, one-day cooldown");
    }
}
