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
        first.Refresh(byId, 1, 3, 30);
        Check(traces[1].Attempts == 0, "lock delay");
        first.Refresh(byId, 1, 3, 40);
        first.Refresh(byId, 1, 3, 40);
        Check(traces[1].Attempts == 1 && first.Slots[0].Until == 2540, "single settlement");
        first.Cancel();
        Check(!first.NeedsScan(3, 2539) && first.NeedsScan(3, 2540), "cooldown persists");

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
        salvo.Refresh(choices.ToDictionary(t => t.Id), 1, 6, 190);
        Check(foe.Attempts == 2 && salvo.Slots[1].Until == 2690, "two charges");
        var priority = new List<Track> { new(55, 1, true, false, false, .99f),
            new(56, 1, true, true, false, .4f), new(57, 1, true, true, false, .7f) };
        priority.Sort(Track.Priority);
        Check(priority.Select(t => t.Id).SequenceEqual(new[] { 57, 56, 55 }), "prioritize player, then progress");
        var reloaded = new FireControl { Mode = FireMode.Spread, Scope = DefenseScope.Hostile };
        reloaded.Slots[0].Target = 57;
        reloaded.Slots[0].Until = 530;
        reloaded.Slots[1].Until = 990;
        reloaded.Refresh(priority.ToDictionary(t => t.Id), 1, 2, 520);
        Check(reloaded.Locks(57) == 1 && reloaded.Slots[1].Until == 990, "restored deadlines");
        reloaded.Cancel();
        Check(reloaded.Locks(57) == 0 && reloaded.Slots[1].Until == 990, "settings change preserves cooldown");
        Check(FireControl.Hit(.8499f) && !FireControl.Hit(.85f), "85% boundary");
        Console.WriteLine("PASS dome scopes, six channels, damage, deconfliction, delay, cooldown, loss and salvo");
    }
}
