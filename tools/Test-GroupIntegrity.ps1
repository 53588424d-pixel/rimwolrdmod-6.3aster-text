# Run in a fresh PowerShell 7 process. No game assemblies are loaded.
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath "$PSScriptRoot/../Source/GoldenDome/GroupIntegrity.cs" -Raw
Add-Type -TypeDefinition ($source + @'

public static class GroupCheck
{
    public static void Run()
    {
        int hull = 3;
        if (GroupIntegrity.ApplyHit(ref hull) != HitResult.Damaged || hull != 2 ||
            GroupIntegrity.ApplyHit(ref hull) != HitResult.Damaged || hull != 1 ||
            GroupIntegrity.ApplyHit(ref hull) != HitResult.Depleted || hull != 0)
            throw new System.Exception("Station hull");
        System.Console.WriteLine("PASS station three-hit hull counter");
        int count = GroupIntegrity.Capacity;
        int secondGroup = GroupIntegrity.Capacity;
        for (int k = 1; k <= GroupIntegrity.Capacity; ++k)
        {
            var expected = k == GroupIntegrity.Capacity ? HitResult.Depleted : HitResult.Damaged;
            var result = GroupIntegrity.ApplyHit(ref count);
            if (result != expected || count != GroupIntegrity.Capacity - k)
                throw new System.Exception("Unexpected result at hit " + k);
            System.Console.WriteLine($"Hit {k}: {result}, remaining {count}");
        }
        if (GroupIntegrity.ApplyHit(ref count) != HitResult.AlreadyRemoved || count != 0)
            throw new System.Exception("Duplicate destruction");
        if (GroupIntegrity.ApplyHit(ref secondGroup) != HitResult.Damaged || secondGroup != GroupIntegrity.Capacity - 1)
            throw new System.Exception("Second group affected");
    }
}
'@)
[GoldenDome.GroupCheck]::Run()
Write-Output 'PASS: depletion, repeat after depletion and independent groups.'
