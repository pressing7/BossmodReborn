namespace BossMod.Dawntrail.Ultimate.DMU;

sealed partial class Crystals
{
    private readonly PartyRolesConfig koreanRoles = Service.Config.Get<PartyRolesConfig>();

    public void DrawKoreanCrystalSpot(int slot)
    {
        if (slot < 0 || slot >= PartyState.MaxPartySize || crystalsStored.Count != 3 || koreanRoles.SlotsPerAssignment(Raid).Length == 0)
            return;
        var wind = StoredCrystal((uint)OID.WindP3).actor;
        var water = StoredCrystal((uint)OID.WaterP3).actor;
        if (wind == null || water == null)
            return;
        var role = koreanRoles[Raid.Members[slot].ContentId];
        Arena.ZoneCircleOutline(KoreanP3Positions.Crystal(Arena.Center, wind.Position - Arena.Center, water.Position - Arena.Center, role), 1f, Colors.Safe, 2f);
    }
}

static class KoreanP3Positions
{
    public static WPos Crystal(WPos center, WDir wind, WDir water, PartyRolesConfig.Assignment role)
    {
        wind = wind.Normalized();
        if (role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT or PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2)
            return center + wind * 4f;
        if (role is PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2)
            return center + wind.Rotate(20f.Degrees()) * 20f;
        var towardsWater = wind.OrthoL().Dot(water) > 0 ? 1f : -1f;
        return center + wind.Rotate((towardsWater * (role == PartyRolesConfig.Assignment.R1 ? 110f : 70f)).Degrees()) * 20f;
    }

    public static WPos Slap(WPos center, WDir facing, bool leftHand, Role role)
    {
        var north = -facing;
        var degrees = leftHand ? role switch { Role.Tank => 45f, Role.Healer => 90f, _ => 135f } : 90f;
        return center + north.Rotate((leftHand ? degrees : -degrees).Degrees()) * 8f;
    }

    public static WPos Blizzard(WPos center, WDir facing, PartyRolesConfig.Assignment role)
    {
        var support = role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT or PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2;
        var left = role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.R1;
        // Facing Kefka: supports behind him, DPS in front; screen-left is his right.
        return center + ((support ? -facing : facing) + (left ? facing.OrthoR() : facing.OrthoL())).Normalized() * 12f;
    }
}

sealed partial class BlackHole
{
    private readonly KoreanP3BlackHoleAssignments assignments = new();
    private readonly Dictionary<ulong, int> candidatesBySource = [];
    private readonly HashSet<ulong> firedSources = [];
    private int preparedAt = -1;

    private void RecordKoreanStatus(Actor actor, ref ActorStatus status)
    {
        var slot = Raid.FindSlot(actor.InstanceID);
        if (slot < 0 || slot >= 8)
            return;
        switch (status.ID)
        {
            case (uint)SID.FirstInLine: assignments.Order[slot] = 1; break;
            case (uint)SID.SecondInLine: assignments.Order[slot] = 2; break;
            case (uint)SID.ThirdInLine: assignments.Order[slot] = 3; break;
            case (uint)SID.PrimordialCrust: assignments.HadCrust[slot] = true; break;
            case (uint)SID._Gen_Unbecoming:
                assignments.Hits[slot] = Math.Max(assignments.Hits[slot], 1);
                break;
            case (uint)SID._Gen_MeanestExistence:
                assignments.Hits[slot] = Math.Max(assignments.Hits[slot], 2);
                break;
        }
    }

    public override void OnStatusLose(Actor actor, ref ActorStatus status)
    {
        var slot = Raid.FindSlot(actor.InstanceID);
        if (dmuConfig.UseKorean && slot >= 0 && slot < 8 && status.ID == (uint)SID.PrimordialCrust && assignments.HadCrust[slot])
            assignments.Hits[slot] = 3;
    }

    private void PrepareAssignments()
    {
        if (preparedAt == NumCasts || kefkaMax?.boss == null)
            return;
        var candidates = assignments.Candidates(NumCasts);
        var pending = Tethers.FindAll(t => !firedSources.Contains(t.blackHole.InstanceID));
        if (candidates.Length == 0 || pending.Count != candidates.Length)
            return;
        var boss = kefkaMax.boss;
        var north = boss.Position - boss.Rotation.ToDirection() * 20f - Arena.Center;
        if (north.LengthSq() < 0.01f)
            return;
        var start = MathF.Atan2(north.X, -north.Z) - 5f * MathF.PI / 180f;
        float ClockwiseAngle(Actor hole)
        {
            var delta = hole.Position - Arena.Center;
            var angle = MathF.Atan2(delta.X, -delta.Z) - start;
            return (angle % (2f * MathF.PI) + 2f * MathF.PI) % (2f * MathF.PI);
        }
        pending.Sort((a, b) => ClockwiseAngle(a.blackHole).CompareTo(ClockwiseAngle(b.blackHole)));
        candidatesBySource.Clear();
        for (var i = 0; i < pending.Count; ++i)
            candidatesBySource[pending[i].blackHole.InstanceID] = candidates[i];
        preparedAt = NumCasts; // Keep source identity stable through tether transfers.
    }

    private void AddKoreanHints(int slot, TextHints hints)
    {
        if (slot < 0 || slot >= 8 || assignments.Hits[slot] == 3)
            return;
        PrepareAssignments();
        foreach (var mask in candidatesBySource.Values)
        {
            if ((mask & (1 << slot)) != 0 && BitOperations.PopCount((uint)mask) > 1)
            {
                hints.Add("줄 후보: 머리징 순서에 맞는 사람이 처리", false);
                return;
            }
        }
    }

    private void DrawKoreanTethers(int pcSlot, Actor pc)
    {
        DrawTethers = false;
        base.DrawArenaForeground(pcSlot, pc);
        if (pcSlot < 0 || pcSlot >= 8)
            return;
        PrepareAssignments();
        foreach (var (hole, targetID) in Tethers)
        {
            var target = WorldState.Actors.Find(targetID);
            if (target == null || firedSources.Contains(hole.InstanceID))
                continue;
            var color = Colors.Danger;
            if (assignments.Hits[pcSlot] != 3 && candidatesBySource.TryGetValue(hole.InstanceID, out var mask) && (mask & (1 << pcSlot)) != 0)
                color = System.Numerics.BitOperations.PopCount((uint)mask) == 1 ? Colors.Safe : Colors.Object;
            Arena.AddLine(hole.Position, target.Position, color, 3f);
        }
    }
}

sealed class KoreanP3BlackHoleAssignments
{
    public readonly int[] Order = new int[8];
    public readonly int[] Hits = new int[8]; // 0, 1, 2, or 3 (completed)
    public readonly bool[] HadCrust = new bool[8];
    public static int Round(int casts) => casts switch
    {
        0 => 0, 1 => 1, 3 => 2, 6 => 3, 9 => 4,
        12 => 5, 15 => 6, 18 => 7, 21 => 8, 23 => 9, _ => -1
    };

    // Sorted progress for First/Second/Third in Line before each set.
    // This also prevents assignments from using half-applied status updates.
    private static readonly int[][] Expected =
    [
        [0,0,0, 0,0,0, 0,0],
        [0,0,1, 0,0,0, 0,0],
        [0,1,2, 0,0,0, 0,0],
        [1,2,3, 0,0,0, 0,0],
        [2,3,3, 0,0,1, 0,0],
        [3,3,3, 0,1,2, 0,0],
        [3,3,3, 1,2,3, 0,0],
        [3,3,3, 2,3,3, 0,1],
        [3,3,3, 3,3,3, 1,2],
        [3,3,3, 3,3,3, 2,3]
    ];
    private static readonly (int Order, int Hits)[][] Plans =
    [
        [(1,0)],
        [(1,0),(1,0)], // The same attack-1 player takes BOTH lines.
        [(1,2),(1,1),(1,0)],
        [(2,0),(1,2),(1,1)],
        [(2,1),(2,0),(1,2)],
        [(2,2),(2,1),(2,0)],
        [(3,0),(2,2),(2,1)],
        [(3,1),(3,0),(2,2)],
        [(3,1),(3,2)], // Clockwise hole: stop-2; counterclockwise hole: stop-1.
        [(3,2)]
    ];

    public int[] Candidates(int casts)
    {
        var round = Round(casts);
        if (round < 0)
            return [];
        Span<int> progress = stackalloc int[8];
        var count = 0;
        for (var group = 1; group <= 3; ++group)
        {
            var start = count;
            for (var slot = 0; slot < Order.Length; ++slot)
                if (Order[slot] == group)
                    progress[count++] = Hits[slot];
            if (count - start != (group == 3 ? 2 : 3))
                return [];
            progress[start..count].Sort();
        }
        if (!progress.SequenceEqual(Expected[round]))
            return [];

        var plan = Plans[round];
        var candidates = new int[plan.Length];
        for (var line = 0; line < plan.Length; ++line)
            for (var slot = 0; slot < Order.Length; ++slot)
                if ((Order[slot], Hits[slot]) == plan[line])
                    candidates[line] |= 1 << slot;
        return candidates;
    }
}
