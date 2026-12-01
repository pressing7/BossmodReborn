namespace BossMod.Endwalker.Ultimate.TOP;

static class P1Korean
{
    // CommonAssignments gives G1 to the higher priority value.
    // Indexed by MT, OT, H1, H2, M1, M2, R1, R2: H1 > MT > OT > M1 > M2 > R1 > R2 > H2.
    public static readonly GroupAssignmentUnique Priority = new() { Assignments = [6, 5, 7, 0, 4, 3, 2, 1] };

    public static WPos PantokratorStart(WPos center, Angle flameRotation, int group)
    {
        // Convert the world-space cast direction to a clockwise-from-N axis, modulo 180 degrees.
        // Snap to one of the six axes so small errors at N/S do not reverse the groups.
        var axis = ((int)MathF.Round((180f - flameRotation.Deg) / 30f) % 6 + 6) % 6;
        var offset = 12f * (270f - axis * 30f).Degrees().ToDirection();
        return group == 1 ? center + offset : center - offset;
    }

    public static WPos? WaveCannonPosition(WPos bossCenter, PartyRolesConfig.Assignment role)
    {
        // Fixed north, independent of the boss's facing. Angles below are clockwise from north.
        var degrees = role switch
        {
            PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT => 0f,
            PartyRolesConfig.Assignment.R2 => 80f,
            PartyRolesConfig.Assignment.M2 => 120f,
            PartyRolesConfig.Assignment.H2 => 160f,
            PartyRolesConfig.Assignment.H1 => 200f,
            PartyRolesConfig.Assignment.M1 => 240f,
            PartyRolesConfig.Assignment.R1 => 280f,
            _ => -1f
        };
        if (degrees < 0f)
            return null;

        var distance = role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT ? 15f : 11f;
        return bossCenter + distance * (180f - degrees).Degrees().ToDirection();
    }
}
