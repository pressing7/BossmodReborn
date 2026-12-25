namespace BossMod.Dawntrail.Criterion.C01AMT.C011DaryaTheSeaMaid;

sealed class AlluringOrder(BossModule module) : Components.RaidwideCast(module, (uint)AID.AlluringOrder);

sealed class AlluringOrderForcedMarch(BossModule module) : Components.StatusDrivenForcedMarch(module, 3f, (uint)SID.ForwardMarch, (uint)SID.AboutFace, (uint)SID.LeftFace, (uint)SID.RightFace)
{
    public bool EnableHints = true;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (EnableHints)
        {
            base.AddHints(slot, actor, hints);
        }
    }
}

sealed class Tidalspout(BossModule module) : Components.UniformStackSpread(module, 6f, default, 2, 2)
{
    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.TidalspoutTarget)
        {
            AddStack(actor, status.ExpireAt);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Tidalspout)
        {
            Stacks.Clear();
        }
    }
}

sealed class SwimmingInTheAir(BossModule module) : Components.GenericAOEs(module, (uint)AID.Hydrofall)
{
    private const uint LandingYellow = 0xFF00FFFFu; // ABGR
    private static readonly AOEShapeCircle _shape = new(12f);
    private readonly List<AOEInstance> _aoes = [];
    private readonly AlluringOrderForcedMarch? _march = module.FindComponent<AlluringOrderForcedMarch>();
    private readonly Tidalspout? _stacks = module.FindComponent<Tidalspout>();
    private readonly (WPos Start, WPos End)[] _routes = new (WPos, WPos)[2];
    private readonly Role[] _roles = Service.Config.Get<PartyRolesConfig>().EffectiveRolePerSlot(module.Raid);
    private WDir _initialFacing;
    private bool _routesReady;
    private DateTime _activation;
    private bool _risky;

    public bool Risky
    {
        get => _risky;
        set
        {
            _risky = value;
            var aoes = CollectionsMarshal.AsSpan(_aoes);
            var len = aoes.Length;
            for (var i = 0; i < len; ++i)
            {
                aoes[i].Risky = value;
            }
        }
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => CollectionsMarshal.AsSpan(_aoes);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.SwimmingInTheAir)
        {
            _activation = WorldState.FutureTime(17.6d);
            _initialFacing = spell.Rotation.Round(90f).ToDirection().Rounded();
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.BlueOrb && _activation != default)
        {
            _aoes.Add(new(_shape, actor.Position, default, _activation, risky: _risky));
            _routesReady = FindRoutes();
        }
    }

    private bool FindRoutes()
    {
        if (_march == null)
        {
            return false;
        }
        // Check the four corners clockwise from the initial facing, not the boss's later rotation.
        var diagonal = _initialFacing + _initialFacing.OrthoR();
        var count = 0;
        for (var i = 0; i < 4; ++i, diagonal = diagonal.OrthoR())
        {
            var start = Arena.Center + diagonal * 4f;
            var end = start + diagonal.Normalized() * (_march.Duration * _march.MovementSpeed);
            if (!Arena.InBounds(end) || _aoes.Exists(aoe => aoe.Check(end)))
            {
                continue;
            }
            if (count == _routes.Length)
            {
                return false;
            }
            _routes[count++] = (start, end);
        }
        return count == _routes.Length;
    }

    private int Pair(int slot)
    {
        if (_stacks == null || _stacks.Stacks.Count != 2 || (uint)slot >= _roles.Length)
        {
            return -1;
        }
        var a = Raid.FindSlot(_stacks.Stacks[0].Target.InstanceID);
        var b = Raid.FindSlot(_stacks.Stacks[1].Target.InstanceID);
        if (a == b || (uint)a >= _roles.Length || (uint)b >= _roles.Length || _roles[a] == Role.None || _roles[b] == Role.None)
        {
            return -1;
        }

        // Only T and D1 swap if both stacks are on supports or both on DPS.
        var swap = (_roles[a] is Role.Tank or Role.Healer) == (_roles[b] is Role.Tank or Role.Healer);
        var role = _roles[slot];
        if (swap && role is Role.Melee or Role.Ranged && Array.IndexOf(_roles, role) != Array.LastIndexOf(_roles, role))
        {
            role = Service.Config.Get<PartyRolesConfig>()[Raid.Members[slot].ContentId] switch
            {
                PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.R1 => Role.Melee,
                PartyRolesConfig.Assignment.M2 or PartyRolesConfig.Assignment.R2 => Role.Ranged,
                _ => Role.None
            };
        }
        return role switch
        {
            Role.Healer => 0,
            Role.Tank => swap ? 1 : 0,
            Role.Melee => swap ? 0 : 1,
            Role.Ranged => 1,
            _ => -1
        };
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!_routesReady || NumCasts != 0 || _march == null || !_march.State.TryGetValue(pc.InstanceID, out var state))
        {
            return;
        }
        var pair = Pair(pcSlot);
        if (pair < 0)
        {
            return;
        }
        var (start, end) = _routes[pair];
        Arena.ZoneCircleOutline(end, 0.7f, LandingYellow, 2f);
        if (!Risky && state.PendingMoves.Count == 1)
        {
            Arena.ZoneCircleOutline(start, 0.7f, Colors.Safe, 2f);
            // The debuff turns the player at activation. Show the facing needed before that turn.
            var facing = ((end - start).ToAngle() - state.PendingMoves[0].dir).ToDirection();
            var tip = start + facing * 3f;
            var side = facing.OrthoR() * 0.6f;
            Arena.AddLine(start + facing * 0.7f, tip, Colors.Safe, 2f);
            Arena.AddLine(tip, tip - facing + side, Colors.Safe, 2f);
            Arena.AddLine(tip, tip - facing - side, Colors.Safe, 2f);
        }
    }
}

sealed class SunkenTreasure(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _circle = new(18f);
    private static readonly AOEShapeDonut _donut = new(4f, 20f);
    private readonly List<AOEInstance> _aoes = [];
    private bool _risky;

    public bool Risky
    {
        get => _risky;
        set
        {
            _risky = value;
            var aoes = CollectionsMarshal.AsSpan(_aoes);
            var len = aoes.Length;
            for (var i = 0; i < len; ++i)
            {
                aoes[i].Risky = value;
            }
        }
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var aoes = CollectionsMarshal.AsSpan(_aoes);
        var len = aoes.Length;
        if (len == 0)
        {
            return [];
        }
        var limit = aoes[0].Activation.AddSeconds(2d);
        var count = 1;
        while (count < len && aoes[count].Activation <= limit)
        {
            ++count;
        }
        return aoes[..count];
    }

    public override void OnActorEAnim(Actor actor, uint state)
    {
        if (state == (uint)STATE.FirstState)
        {
            AOEShape? shape = actor.OID switch
            {
                (uint)OID.BlueSphere => _circle,
                (uint)OID.DonutSphere => _donut,
                _ => null
            };
            if (shape != null)
            {
                _aoes.Add(new(shape, actor.Position, default, WorldState.FutureTime(10.2d), risky: _risky));
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.SphereShatter or (uint)AID.SphereShatter1)
        {
            ++NumCasts;
            var pos = caster.Position;
            for (var i = _aoes.Count - 1; i >= 0; --i)
            {
                if (_aoes[i].Origin.AlmostEqual(pos, 1f))
                {
                    _aoes.RemoveAt(i);
                }
            }
        }
    }
}
