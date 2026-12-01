namespace BossMod.Endwalker.Ultimate.TOP;

sealed class P3OversampledWaveCannon(BossModule module) : BossComponent(module)
{
    private Actor? _boss;
    private Angle _bossAngle;
    private readonly Angle[] _playerAngles = new Angle[PartyState.MaxPartySize];
    private readonly int[] _playerOrder = new int[PartyState.MaxPartySize];
    private int _numPlayerAngles;
    private readonly List<int> _monitorOrder = [];
    private readonly TOPConfig _config = Service.Config.Get<TOPConfig>();

    private DateTime _resolve;

    private static readonly AOEShapeCone _shape = new(40f, 90f.Degrees());

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_playerOrder[slot] != 0)
            hints.Add($"Order: {(IsMonitor(slot) != default ? "M" : "N")}{_playerOrder[slot]}", false);

        if (AssignedMonitorDirection(slot) is Angle direction)
            hints.Add($"Monitor: {DirectionName(direction)}; face {DirectionName(direction - _playerAngles[slot])}", false);

        var aoes = AOEs(slot);
        var numHitBy = 0;
        for (var i = 0; i < aoes.Length; ++i)
        {
            var a = aoes[i];
            if (!a.source && _shape.Check(actor.Position, a.origin, a.rot))
                ++numHitBy;
        }
        if (numHitBy != 1)
            hints.Add($"Hit by {numHitBy} monitors!");
    }

    public override void AddMovementHints(int slot, Actor actor, MovementHints movementHints)
    {
        foreach (var p in SafeSpots(slot))
            if (p.assigned)
                movementHints.Add(actor.Position, p.pos, Colors.Safe);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        hints.PredictedDamage.Add(new(Raid.WithSlot(false, true, true).Mask(), _resolve, AIHints.PredictedDamageType.Raidwide));

        if (!_config.P3MonitorForbiddenDirections || AssignedMonitorDirection(slot) is not Angle direction)
            return;

        // The debuff fires to the player's left/right, so convert the requested emission direction to facing.
        // Leave a three-degree tolerance around that facing for Smart Character Orientation.
        var facing = direction - _playerAngles[slot];
        hints.ForbiddenDirections.Add(((facing + 180f.Degrees()).Normalized(), 177f.Degrees(), _resolve));
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var a in AOEs(pcSlot))
        {
            if (a.source)
                _shape.Outline(Arena, a.origin, a.rot);
            else
                _shape.Draw(Arena, a.origin, a.rot, a.safe ? Colors.SafeFromAOE : default);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var p in SafeSpots(pcSlot))
            Arena.ZoneCircleOutline(p.pos, 1f, p.assigned ? Colors.Safe : default);
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        var angle = status.ID switch
        {
            (uint)SID.OversampledWaveCannonLoadingL => 90f.Degrees(),
            (uint)SID.OversampledWaveCannonLoadingR => -90f.Degrees(),
            _ => default
        };
        if (angle != default && Raid.FindSlot(actor.InstanceID) is var slot && slot >= 0)
        {
            _playerAngles[slot] = angle;
            if (++_numPlayerAngles == 3)
            {
                int n = 0, m = 0;
                foreach (var sg in Service.Config.Get<TOPConfig>().P3MonitorsAssignments.Resolve(Raid).OrderBy(sg => sg.group))
                {
                    _playerOrder[sg.slot] = IsMonitor(sg.slot) ? ++m : ++n;
                    if (IsMonitor(sg.slot))
                        _monitorOrder.Add(sg.slot);
                }
            }
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        var angle = spell.Action.ID switch
        {
            (uint)AID.OversampledWaveCannonL => 90f.Degrees(),
            (uint)AID.OversampledWaveCannonR => -90f.Degrees(),
            _ => default
        };
        if (angle != default)
        {
            _boss = caster;
            _bossAngle = angle;
            _resolve = Module.CastFinishAt(spell);
        }
    }

    private bool IsMonitor(int slot) => _playerAngles[slot] != default;

    private List<(WPos pos, bool assigned)> SafeSpots(int slot)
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

    private (WPos origin, Angle rot, bool safe, bool source)[] AOEs(int slot)
    {
        var isMonitor = IsMonitor(slot);
        var order = (isMonitor, _playerOrder[slot]) switch
        {
            (_, 1) => 2, // monitor 1 and non-monitor 1 are hit by monitor 2
            (true, 2 or 3) => 1, // monitors 2/3 are hit by monitor 1
            (false, 2 or 3) => 0, // non-monitors 2/3 are hit by the boss
            _ => 3 // non-monitors 4/5 are hit by monitor 3
        };
        var aoes = AOEs();
        var len = aoes.Length;
        var aoesNew = new (WPos, Angle, bool, bool)[len];
        var index = 0;
        for (var i = 0; i < len; ++i)
        {
            ref var aoe = ref aoes[i];
            if (aoe.origin != null)
            {
                aoesNew[index++] = (aoe.origin.Position, aoe.origin.Rotation + aoe.offset, aoe.order == order, isMonitor && aoe.order == _playerOrder[slot]);
            }
        }
        return aoesNew[..index];
    }

    private (Actor? origin, Angle offset, int order)[] AOEs()
    {
        var count = _monitorOrder.Count;
        var aoes = new (Actor?, Angle, int)[count + 1];
        aoes[0] = (_boss, _bossAngle, 0);
        for (var i = 0; i < _monitorOrder.Count; ++i)
        {
            var slot = _monitorOrder[i];
            aoes[i + 1] = (Raid[slot], _playerAngles[slot], i + 1);
        }
        return aoes;
    }
}

sealed class P3OversampledWaveCannonSpread(BossModule module) : Components.UniformStackSpread(module, default, 7f)
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.OversampledWaveCannonR or (uint)AID.OversampledWaveCannonL)
            AddSpreads(Raid.WithoutSlot(true, true, true), Module.CastFinishAt(spell));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.OversampledWaveCannonAOE)
            Spreads.Clear();
    }
}
