namespace BossMod.Endwalker.Ultimate.TOP;

sealed partial class P3OversampledWaveCannon
{
    private List<(WPos pos, bool assigned)> KoreanSafeSpots(int slot)
    {
        if (_numPlayerAngles < 3 || _bossAngle == default)
            return [];

        WPos adjust(float x, float z) => Arena.Center + new WDir(BossCleaveEast ? -x : x, z);
        var safespots = new List<(WPos, bool)>(5);
        if (IsMonitor(slot))
        {
            safespots.Add((adjust(7f, -12f), _playerOrder[slot] == 1));
            safespots.Add((adjust(12f, -4.5f), _playerOrder[slot] == 2));
            safespots.Add((adjust(12f, 4.5f), _playerOrder[slot] == 3));
        }
        else
        {
            safespots.Add((adjust(1f, -18f), _playerOrder[slot] == 1));
            safespots.Add((adjust(-1f, 0f), _playerOrder[slot] == 2));
            safespots.Add((adjust(-13f, 0f), _playerOrder[slot] == 3));
            safespots.Add((adjust(1f, 8.5f), _playerOrder[slot] == 4));
            safespots.Add((adjust(1f, 18f), _playerOrder[slot] == 5));
        }
        return safespots;
    }

    private bool BossCleaveEast => _boss != null && (_boss.Rotation + _bossAngle).ToDirection().X > 0f;

    private Angle? AssignedMonitorDirection(int slot)
    {
        if (_numPlayerAngles < 3 || _boss == null || _bossAngle == default || !IsMonitor(slot))
            return null;

        return _playerOrder[slot] switch
        {
            1 => (BossCleaveEast ? -90f : 90f).Degrees(), // away from the boss cleave, toward monitors 2/3
            2 => 180f.Degrees(), // north, toward monitor 1 and non-monitor 1
            3 => 0f.Degrees(), // south, toward non-monitors 4/5
            _ => null
        };
    }

    private static string DirectionName(Angle angle)
    {
        var dir = angle.ToDirection();
        return MathF.Abs(dir.X) > MathF.Abs(dir.Z) ? dir.X > 0f ? "E" : "W" : dir.Z < 0f ? "N" : "S";
    }

    private void AddKoreanFacing(int slot, AIHints hints)
    {
        if (AssignedMonitorDirection(slot) is not Angle direction)
            return;

        // The debuff fires to the player's left/right, so convert the requested emission direction to facing.
        // Leave a three-degree tolerance around that facing for Smart Character Orientation.
        var facing = direction - _playerAngles[slot];
        hints.ForbiddenDirections.Add(((facing + 180f.Degrees()).Normalized(), 177f.Degrees(), _resolve));
    }

    private static int KoreanSource(bool isMonitor, int order) => (isMonitor, order) switch
    {
        (_, 1) => 2, // M1 and N1 are hit by M2
        (true, 2 or 3) => 1, // M2/M3 are hit by M1
        (false, 2 or 3) => 0, // N2/N3 are hit by the boss
        _ => 3 // N4/N5 are hit by M3
    };
}
