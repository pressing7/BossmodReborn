namespace BossMod.Dawntrail.Criterion.C01AMT.C013PariOfPlenty;

sealed class Doubling(BossModule module) : Components.CastTowers(module, (uint)AID.Explosion, 4f)
{
    private readonly Role[] _roles = PariGuide.Roles(module.Raid);
    private bool? _northGoesEast;
    private int _finished;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        base.OnCastStarted(caster, spell);
        if (caster.Position.Z > Arena.Center.Z - 18f)
            return;

        if (spell.Action.ID is (uint)AID.FableflightLeftFast or (uint)AID.FableflightLeftSlow)
            _northGoesEast = true;
        else if (spell.Action.ID is (uint)AID.FableflightRightFast or (uint)AID.FableflightRightSlow)
            _northGoesEast = false;
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        base.OnCastFinished(caster, spell);
        if (spell.Action.ID == WatchedAction)
            ++_finished;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var tethers = Module.FindComponent<FableflightTether>();
        if (Towers.Count == 0)
        {
            if (_finished != 0 || tethers?.Origin(pcSlot) != null)
                return;
            var dir = PariGuide.At(_roles, pcSlot) switch
            {
                Role.Tank => new WDir(0f, -1f),
                Role.Melee => new WDir(1f, 0f),
                Role.Ranged => new WDir(0f, 1f),
                Role.Healer => new WDir(-1f, 0f),
                _ => default
            };
            if (dir != default)
                Arena.ZoneCircleOutline(Arena.Center + dir * 5f, 0.7f, Colors.Safe, 2f);
            return;
        }

        // The second set starts casting before the first has finished.
        var wave = CollectionsMarshal.AsSpan(Towers)[..Math.Min(Towers.Count, 4 - _finished % 4)];
        var assigned = tethers == null ? -1 : AssignedTower(pcSlot, tethers, wave);
        for (var i = 0; i < wave.Length; ++i)
        {
            ref readonly var tower = ref wave[i];
            var color = assigned < 0 ? Colors.Object : i == assigned ? Colors.Safe : Colors.Danger;
            tower.Shape.Outline(Arena, tower.Position, tower.Rotation, color, 2f);
            if (i == assigned)
                Arena.ZoneCircleOutline(tower.Position, 0.7f, Colors.Safe, 2f);
        }
    }

    private bool East(WPos clone)
    {
        var dir = clone - Arena.Center;
        return Math.Abs(dir.X) > Math.Abs(dir.Z) ? dir.X > 0f : (dir.Z < 0f) == _northGoesEast;
    }

    private int AssignedTower(int slot, FableflightTether tethers, ReadOnlySpan<Tower> wave)
    {
        if (wave.Length != 4 || !_northGoesEast.HasValue || tethers.Origin(slot) is not { } source)
            return -1;

        // Match by the real tether, independent of the order of icons, casts and tethers.
        var east = East(source);
        var partner = -1;
        for (var i = 0; i < PartyState.MaxPartySize; ++i)
        {
            if (i != slot && tethers.Origin(i) is { } other && East(other) == east)
            {
                if (partner >= 0)
                    return -1;
                partner = i;
            }
        }
        if (partner < 0)
            return -1;

        var own = tethers.Resolve(slot);
        var otherTime = tethers.Resolve(partner);
        if (own == default || otherTime == default || Math.Abs((own - otherTime).TotalSeconds) < 3d)
            return -1;
        var bait = (own < otherTime) == (_finished < 4);
        var origin = bait ? source : tethers.Origin(partner)!.Value;

        // The active bait takes the tower nearest its clone, the partner takes the other.
        var a = -1;
        var b = -1;
        for (var i = 0; i < wave.Length; ++i)
        {
            if ((wave[i].Position.X > Arena.Center.X) != east)
                continue;
            if (a < 0)
                a = i;
            else if (b < 0)
                b = i;
            else
                return -1;
        }
        if (b < 0)
            return -1;
        var nearerA = (wave[a].Position - origin).LengthSq() < (wave[b].Position - origin).LengthSq();
        return bait == nearerA ? a : b;
    }
}

sealed class CarpetRideBaited(BossModule module) : Components.GenericAOEs(module)
{
    private readonly List<AOEInstance> _aoes = [];

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => CollectionsMarshal.AsSpan(_aoes);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        float side;
        switch (spell.Action.ID)
        {
            case (uint)AID.CarpetRideTetherRight:
                side = -90f;
                break;
            case (uint)AID.CarpetRideTetherLeft:
                side = 90f;
                break;
            default:
                return;
        }
        var from = caster.Position;
        var dir = spell.LocXZ - from;
        _aoes.Add(new(new AOEShapeRect(40f, dir.Length() * 0.5f), from + dir * 0.5f, dir.ToAngle() + side.Degrees(), Module.CastFinishAt(spell), actorID: caster.InstanceID));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.CarpetRideTetherRight or (uint)AID.CarpetRideTetherLeft)
        {
            ++NumCasts;
            var id = caster.InstanceID;
            for (var i = _aoes.Count - 1; i >= 0; --i)
            {
                if (_aoes[i].ActorID == id)
                {
                    _aoes.RemoveAt(i);
                }
            }
        }
    }
}

sealed class FableflightTether(BossModule module) : Components.GenericBaitAway(module)
{
    private static readonly AOEShapeCone _coneRight = new(50f, 90f.Degrees(), -90f.Degrees());
    private static readonly AOEShapeCone _coneLeft = new(50f, 90f.Degrees(), 90f.Degrees());
    private readonly Actor?[] _sources = new Actor?[PartyState.MaxPartySize];
    private readonly DateTime[] _resolve = new DateTime[PartyState.MaxPartySize];
    private readonly List<Bait> _futureBaits = [];
    private bool _initialized;

    // After the first dive the source actor is no longer at its starting wall.
    private readonly WPos?[] _origins = new WPos?[PartyState.MaxPartySize];
    public WPos? Origin(int slot) => (uint)slot < _origins.Length ? _origins[slot] : null;
    public DateTime Resolve(int slot) => _resolve[slot];

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Generic)
        {
            var slot = Raid.FindSlot(tether.Target);
            if ((uint)slot < PartyState.MaxPartySize)
            {
                _sources[slot] = source;
                _origins[slot] = source.Position;
                Init();
            }
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.CarpetRideTetherRight or (uint)AID.CarpetRideTetherLeft && CurrentBaits.Count != 0)
        {
            CurrentBaits.RemoveAt(0);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.Explosion or (uint)AID.UnmitigatedExplosion && CurrentBaits.Count == 0 && _futureBaits.Count != 0)
        {
            CurrentBaits.AddRange(_futureBaits);
            _futureBaits.Clear();
        }
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.Prey)
        {
            var slot = Raid.FindSlot(actor.InstanceID);
            if ((uint)slot < PartyState.MaxPartySize)
            {
                _resolve[slot] = status.ExpireAt;
                Init();
            }
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var count = CurrentBaits.Count;
        if (count == 0)
        {
            return;
        }
        var baits = CollectionsMarshal.AsSpan(CurrentBaits);
        Actor[]? party = null;
        for (var i = 0; i < count; ++i)
        {
            ref var b = ref baits[i];
            if (b.Target != actor)
            {
                hints.AddForbiddenZone(b.Shape, BaitOrigin(ref b), b.Rotation, b.Activation);
                continue;
            }
            party ??= Raid.WithoutSlot(false, true, true);
            var inverse = b.Shape == _coneRight ? _coneLeft : _coneRight;
            var origin = b.Source.Position;
            var len = party.Length;
            for (var j = 0; j < len; ++j)
            {
                var p = party[j];
                if (p != actor)
                {
                    hints.AddForbiddenZone(inverse, origin, b.Source.AngleTo(p), b.Activation);
                }
            }
        }
    }

    private void Init()
    {
        if (_initialized)
        {
            return;
        }
        var party = Raid.WithSlot(false, true, true);
        var len = party.Length;
        if (len == 0)
        {
            return;
        }
        for (var i = 0; i < len; ++i)
        {
            var slot = party[i].Item1;
            if (slot >= PartyState.MaxPartySize || _sources[slot] == null || _resolve[slot] == default)
            {
                return;
            }
        }
        _initialized = true;
        var threshold = WorldState.FutureTime(8d);
        for (var i = 0; i < len; ++i)
        {
            var (slot, player) = party[i];
            var src = _sources[slot]!;
            var res = _resolve[slot];
            var bait = new Bait(src, player, src.CastInfo?.Action.ID is (uint)AID.FableflightRightSlow or (uint)AID.FableflightRightFast ? _coneRight : _coneLeft, res);
            if (res > threshold)
            {
                _futureBaits.Add(bait);
            }
            else
            {
                CurrentBaits.Add(bait);
            }
        }
    }
}
