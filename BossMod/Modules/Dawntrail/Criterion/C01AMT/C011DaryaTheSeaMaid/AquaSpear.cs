namespace BossMod.Dawntrail.Criterion.C01AMT.C011DaryaTheSeaMaid;

sealed class AquaSpearCast(BossModule module) : Components.SimpleAOEs(module, (uint)AID.WaterZone1, new AOEShapeRect(8f, 4f));

sealed class AquaSpearPlayer(BossModule module) : Components.GenericAOEs(module, (uint)AID.WaterZone3)
{
    private static readonly AOEShapeRect _tile = new(4f, 4f, 4f);
    private readonly Role[] _roles = Service.Config.Get<PartyRolesConfig>().EffectiveRolePerSlot(module.Raid);
    private readonly List<AOEInstance> _aoes = [];
    private DateTime _activation;

    private WPos? AssignedTile(int slot)
    {
        if ((uint)slot >= _roles.Length)
        {
            return null;
        }
        // One outer tile clockwise from N/W/E for T/H/D1. D2 goes counterclockwise from S.
        return C011DaryaTheSeaMaid.AssignedRole(Raid, _roles, slot) switch
        {
            Role.Tank => Arena.Center + new WDir(8f, -16f),
            Role.Healer => Arena.Center + new WDir(-16f, -8f),
            Role.Melee => Arena.Center + new WDir(16f, 8f),
            Role.Ranged => Arena.Center + new WDir(8f, 16f),
            _ => null
        };
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_activation == default)
        {
            return [];
        }
        _aoes.Clear();
        if (AssignedTile(slot) is WPos target)
        {
            _aoes.Add(new(_tile, target, default, _activation, Colors.SafeFromAOE, risky: false));
        }
        var party = Raid.WithoutSlot(false, true, true);
        var len = party.Length;
        for (var i = 0; i < len; ++i)
        {
            var p = party[i];
            if (p != actor)
            {
                _aoes.Add(new(_tile, C011DaryaTheSeaMaid.TileCenter(p.Position), default, _activation));
            }
        }
        return CollectionsMarshal.AsSpan(_aoes);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_activation == default)
        {
            return;
        }
        var current = C011DaryaTheSeaMaid.TileCenter(pc.Position);
        var assigned = AssignedTile(pcSlot);
        if (assigned is WPos target)
        {
            _tile.Outline(Arena, target, default, Colors.Safe, 2f);
        }
        if (current != assigned)
        {
            _tile.Outline(Arena, current, default, Colors.Danger);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            ++NumCasts;
            _activation = default;
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.YellowTile)
        {
            _activation = WorldState.FutureTime(6d);
        }
    }
}

sealed class AquaSpearTile(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeRect _tile = new(4f, 4f, 4f);
    private readonly List<(Actor Actor, DateTime Activation)> _tiles = [];
    private readonly List<AOEInstance> _aoes = [];

    public bool Active => _tiles.Count != 0;

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = _tiles.Count;
        if (count == 0)
        {
            return [];
        }
        _aoes.Clear();
        for (var i = 0; i < count; ++i)
        {
            var (tile, activation) = _tiles[i];
            if (tile.EventState != 7)
            {
                _aoes.Add(new(_tile, tile.Position, default, activation));
            }
        }
        return CollectionsMarshal.AsSpan(_aoes);
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.WaterTile)
        {
            _tiles.Add((actor, WorldState.FutureTime(2d)));
        }
    }

    public override void OnActorEAnim(Actor actor, uint state)
    {
        if (state == (uint)STATE.ThirdState && actor.OID == (uint)OID.WaterTile)
        {
            for (var i = _tiles.Count - 1; i >= 0; --i)
            {
                if (_tiles[i].Actor == actor)
                {
                    _tiles.RemoveAt(i);
                    break;
                }
            }
        }
    }
}

sealed class CrossCurrent(BossModule module) : Components.GenericAOEs(module, (uint)AID.CrossCurrent, "GTFO from bait!")
{
    private static readonly AOEShapeCross _cross = new(36f, 4f);
    private readonly List<AOEInstance> _aoes = [];
    private BitMask _targets;
    private DateTime _activation;

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (!_targets.Any())
        {
            return [];
        }
        _aoes.Clear();
        var party = Raid.WithSlot(false, true, true);
        var len = party.Length;
        for (var i = 0; i < len; ++i)
        {
            ref var p = ref party[i];
            if (_targets[p.Item1] && p.Item2 != actor)
            {
                _aoes.Add(new(_cross, C011DaryaTheSeaMaid.TileCenter(p.Item2.Position), default, _activation));
            }
        }
        return CollectionsMarshal.AsSpan(_aoes);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_targets[pcSlot])
        {
            _cross.Outline(Arena, C011DaryaTheSeaMaid.TileCenter(pc.Position), default, Colors.Danger);
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.CrossCurrent)
        {
            var slot = Raid.FindSlot(targetID);
            if (slot >= 0)
            {
                _targets.Set(slot);
                _activation = WorldState.FutureTime(6.1d);
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            ++NumCasts;
            _targets.Reset();
        }
    }
}
