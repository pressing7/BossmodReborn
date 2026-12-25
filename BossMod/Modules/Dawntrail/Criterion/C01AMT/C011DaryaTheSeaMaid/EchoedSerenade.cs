namespace BossMod.Dawntrail.Criterion.C01AMT.C011DaryaTheSeaMaid;

static class Familiars
{
    public const uint VfxHorse = 2741u;
    public const uint VfxTurtle = 2743u;
    public const uint VfxCrab = 2744u;
    public const uint VfxBomb = 2745u;
    public const uint VfxBird = 2746u;

    public static readonly AOEShapeRect Rect = new(40f, 4f);
    public static readonly AOEShapeCone Bomb = new(20f, 90f.Degrees());
    public static readonly AOEShapeCone Bird = new(45f, 30f.Degrees());

    public static bool TryGet(uint vfxID, out uint oid, out AOEShape shape, out string name)
    {
        switch (vfxID)
        {
            case VfxHorse:
                (oid, shape, name) = ((uint)OID.SeabornSteed, Rect, "horse");
                return true;
            case VfxTurtle:
                (oid, shape, name) = ((uint)OID.SeabornSteward, Rect, "turtle");
                return true;
            case VfxCrab:
                (oid, shape, name) = ((uint)OID.SeabornSoldier, Rect, "crab");
                return true;
            case VfxBomb:
                (oid, shape, name) = ((uint)OID.SeabornServant, Bomb, "bomb");
                return true;
            case VfxBird:
                (oid, shape, name) = ((uint)OID.SeabornShrike, Bird, "bird");
                return true;
            default:
                (oid, shape, name) = (default, Rect, "");
                return false;
        }
    }

    public static bool IsWatersong(uint aid) => aid is (uint)AID.Watersong or (uint)AID.Watersong1 or (uint)AID.Watersong2 or (uint)AID.Watersong3 or (uint)AID.Watersong4;
}

class FamiliarCall(BossModule module, int numShown, bool highlightImminent) : Components.GenericAOEs(module)
{
    // Only the opening Serenade uses fixed quadrants. FamiliarCall2 shares the AOE queue.
    public FamiliarCall(BossModule module) : this(module, 2, true) => _positions = new(4);

    private readonly List<WPos?[]>? _positions;

    private readonly List<AOEInstance> _aoes = [];
    private readonly List<int> _groupSizes = [];
    private readonly List<string> _names = [];
    private readonly int _numShown = numShown;
    private readonly bool _highlightImminent = highlightImminent;
    private DateTime _lastActivation;
    private string _order = "";

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var groups = Math.Min(_groupSizes.Count, _numShown);
        var count = 0;
        for (var i = 0; i < groups; ++i)
        {
            count += _groupSizes[i];
        }
        return count == 0 ? [] : CollectionsMarshal.AsSpan(_aoes)[..count];
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_positions != null && NumCasts < _positions.Count && (uint)pcSlot < PartyState.MaxPartySize
            && _positions[NumCasts][pcSlot] is WPos pos)
        {
            Arena.ZoneCircleOutline(pos, 0.7f, Colors.Safe, 2f);
        }
    }

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        if (_order.Length != 0)
        {
            hints.Add(_order);
        }
    }

    public override void OnEventVFX(Actor actor, uint vfxID, ulong targetID)
    {
        if (actor.OID != (uint)OID.DaryaTheSeaMaid || !Familiars.TryGet(vfxID, out var oid, out var shape, out var name))
        {
            return;
        }
        var enemies = Module.Enemies(oid);
        var count = enemies.Count;
        if (count == 0)
        {
            return;
        }
        _lastActivation = _groupSizes.Count != 0 ? _lastActivation.AddSeconds(3d) : WorldState.FutureTime(11.6d);
        for (var i = 0; i < count; ++i)
        {
            var e = enemies[i];
            _aoes.Add(new(shape, e.Position, e.Rotation, _lastActivation, risky: false, actorID: e.InstanceID));
        }
        // Snapshot the whole wave before its individual casters start resolving.
        _positions?.Add(AssignPositions(CollectionsMarshal.AsSpan(_aoes)[^count..]));
        _groupSizes.Add(count);
        _names.Add(name);
        Refresh();
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (_groupSizes.Count == 0 || !Familiars.IsWatersong(spell.Action.ID))
        {
            return;
        }
        var first = _groupSizes[0];
        var id = caster.InstanceID;
        for (var i = 0; i < first; ++i)
        {
            if (_aoes[i].ActorID == id)
            {
                _aoes.RemoveAt(i);
                --first;
                break;
            }
        }
        if (first == 0)
        {
            ++NumCasts;
            _groupSizes.RemoveAt(0);
            _names.RemoveAt(0);
            Refresh();
        }
        else
        {
            _groupSizes[0] = first;
        }
    }

    private WPos?[] AssignPositions(ReadOnlySpan<AOEInstance> wave)
    {
        var config = Service.Config.Get<PartyRolesConfig>();
        var roles = config.EffectiveRolePerSlot(Raid);
        var positions = new WPos?[PartyState.MaxPartySize];
        for (var slot = 0; slot < roles.Length; ++slot)
        {
            var role = roles[slot];
            if (role is Role.Melee or Role.Ranged && Array.IndexOf(roles, role) != Array.LastIndexOf(roles, role))
            {
                // Two melee or two ranged: use the assigned DPS numbers instead of local party order.
                role = config[Raid.Members[slot].ContentId] switch
                {
                    PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.R1 => Role.Melee,
                    PartyRolesConfig.Assignment.M2 or PartyRolesConfig.Assignment.R2 => Role.Ranged,
                    _ => Role.None
                };
            }
            if (role != Role.None)
            {
                var x = role is Role.Tank or Role.Healer ? -1 : 1;
                var z = role is Role.Tank or Role.Melee ? -1 : 1;
                positions[slot] = FindPosition(wave, Arena.Center, x, z);
            }
        }
        return positions;
    }

    private static WPos? FindPosition(ReadOnlySpan<AOEInstance> wave, WPos center, int x, int z)
    {
        if (wave[0].Shape == Familiars.Rect)
        {
            // Locate the safe tile in the assigned quadrant using this wave's actual lanes.
            for (var dx = 16; dx >= 8; dx -= 8)
            {
                for (var dz = 16; dz >= 8; dz -= 8)
                {
                    var tile = center + new WDir(x * dx, z * dz);
                    if (IsClear(wave, tile))
                    {
                        // Aim 1y into that tile from the (12, 12) corner, checking the final spot too.
                        var spot = center + new WDir(x * (dx == 16 ? 13 : 11), z * (dz == 16 ? 13 : 11));
                        return IsClear(wave, spot) ? spot : tile;
                    }
                }
            }
        }
        else
        {
            // Birds and puffers: stay on the perpendicular edge, keeping spreads > 15 apart.
            var offset = wave[0].Origin - center;
            var eastWest = Math.Abs(offset.X) > Math.Abs(offset.Z);
            for (var along = 12; along >= 8; --along)
            {
                var edge = center + (eastWest ? new WDir(x * along, z * 19) : new WDir(x * 19, z * along));
                if (IsClear(wave, edge))
                {
                    return edge;
                }
            }
        }
        return null;
    }

    private static bool IsClear(ReadOnlySpan<AOEInstance> wave, WPos pos)
    {
        foreach (ref readonly var aoe in wave)
        {
            if (aoe.Check(pos))
            {
                return false;
            }
        }
        return true;
    }

    private void Refresh()
    {
        _order = _names.Count != 0 ? "Order: " + string.Join(", ", _names) : "";
        if (_groupSizes.Count == 0)
        {
            return;
        }
        var first = _groupSizes[0];
        var aoes = CollectionsMarshal.AsSpan(_aoes);
        var color = _highlightImminent ? Colors.Danger : default;
        for (var i = 0; i < first; ++i)
        {
            ref var aoe = ref aoes[i];
            aoe.Risky = true;
            aoe.Color = color;
        }
    }
}

sealed class FamiliarCall2(BossModule module) : FamiliarCall(module, 1, false);

sealed class EchoedReprise(BossModule module) : Components.GenericAOEs(module)
{
    private readonly List<(uint OID, DateTime Activation)> _order = [];
    private readonly List<AOEInstance> _aoes = [];
    private bool _active;

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (!_active || _order.Count == 0)
        {
            return [];
        }
        _aoes.Clear();
        var (oid, activation) = _order[0];
        if (oid != default)
        {
            var enemies = Module.Enemies(oid);
            var count = enemies.Count;
            for (var i = 0; i < count; ++i)
            {
                var e = enemies[i];
                _aoes.Add(new(Familiars.Rect, e.Position, e.Rotation, activation));
            }
        }
        return CollectionsMarshal.AsSpan(_aoes);
    }

    public void Activate()
    {
        _active = true;
        var count = _order.Count;
        for (var i = 0; i < count; ++i)
        {
            _order.Ref(i).Activation = WorldState.FutureTime(7.6d + 3.2d * i);
        }
    }

    public override void OnEventVFX(Actor actor, uint vfxID, ulong targetID)
    {
        if (!_active && actor.OID == (uint)OID.DaryaTheSeaMaid && Familiars.TryGet(vfxID, out var oid, out var shape, out _))
        {
            _order.Add((shape == Familiars.Rect ? oid : default, default));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (_active && _order.Count != 0 && spell.Action.ID is (uint)AID.Watersong1 or (uint)AID.Watersong2 or (uint)AID.Watersong4
            && Math.Abs((WorldState.CurrentTime - _order[0].Activation).TotalSeconds) < 1d)
        {
            ++NumCasts;
            _order.RemoveAt(0);
        }
    }
}
