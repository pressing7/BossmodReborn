namespace BossMod.Dawntrail.Criterion.C01AMT.C013PariOfPlenty;

sealed class ImpassionedSparks(BossModule module) : Components.SimpleAOEs(module, (uint)AID.ImpassionedSparksPuddle, 8f);
sealed class ChainsOfPassion(BossModule module) : Components.Chains(module, (uint)TetherID.Chain, (uint)AID.HotFoot, 35f);
sealed class HotFoot(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Spread10, (uint)AID.HotFoot, 10f, 5.2d)
{
    private readonly Role[] _roles = PariGuide.Roles(module.Raid);

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (NumFinishedSpreads != 0)
            return;

        // Regroup after the fourth drop. Break even adjacent tethers at the outer corners.
        var chains = Module.FindComponent<ChainsOfPassion>();
        var pos = Arena.Center;
        if (chains?.TethersAssigned == true || Spreads.Count > 0)
        {
            var corner = PariGuide.Corner(PariGuide.At(_roles, pcSlot));
            if (corner == default)
                return;
            pos += corner * 18.5f;
        }
        Arena.ZoneCircleOutline(pos, 0.7f, Colors.Safe, 2f);
    }
}

sealed class BurningPillar(BossModule module) : Components.VoidzoneAtCastTarget(module, 10f, (uint)AID.BurningPillar, GetPuddles, 0.8d)
{
    public int Groups;
    private DateTime _prevCast;
    private readonly WDir[] _walls = new WDir[4];
    private readonly WDir[] _sparks = new WDir[4];
    private int _numSparks;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Groups < 4 && _walls[Groups] != default)
            Arena.ZoneCircleOutline(Arena.Center + _walls[Groups] * 19f, 0.7f, Colors.Safe, 2f);
    }

    private void RecordWall(int wave)
    {
        // The four sparks occupy three walls. The missing wall is the next drop.
        ReadOnlySpan<WDir> walls = [new(0f, -1f), new(1f, 0f), new(0f, 1f), new(-1f, 0f)];
        WDir missing = default;
        foreach (var wall in walls)
        {
            var occupied = false;
            foreach (var spark in _sparks)
                occupied |= spark.Dot(wall) > 10f;
            if (occupied)
                continue;
            if (missing != default)
                return;
            missing = wall;
        }
        if (missing == default)
            return;
        _walls[wave] = missing;

        // Start toward the nearer of the two single sparks. Subsequent sets confirm the route.
        if (wave == 0)
        {
            foreach (var spark in _sparks)
            {
                if (spark.Dot(missing) > 0f)
                {
                    var right = missing.OrthoR();
                    _walls[1] = spark.Dot(right) > 0f ? right : -right;
                    break;
                }
            }
        }
        if (wave <= 1)
        {
            _walls[2] = -_walls[0];
            _walls[3] = -_walls[1];
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        base.OnCastStarted(caster, spell);
        if (spell.Action.ID == (uint)AID.ImpassionedSparksPuddle && _numSparks < 16)
        {
            _sparks[_numSparks++ % 4] = caster.Position - Arena.Center;
            if (_numSparks % 4 == 0)
                RecordWall(_numSparks / 4 - 1);
        }
        else if (spell.Action.ID == WatchedAction)
        {
            var now = WorldState.CurrentTime;
            if (now > _prevCast.AddSeconds(1d))
            {
                ++Groups;
            }
            _prevCast = now;
        }
    }

    private static Actor[] GetPuddles(BossModule module)
    {
        var enemies = module.Enemies((uint)OID.BurnPuddle);
        var count = enemies.Count;
        if (count == 0)
        {
            return [];
        }
        var result = new Actor[count];
        var index = 0;
        for (var i = 0; i < count; ++i)
        {
            var z = enemies[i];
            if (z.EventState != 7)
            {
                result[index++] = z;
            }
        }
        return index == count ? result : result[..index];
    }
}
