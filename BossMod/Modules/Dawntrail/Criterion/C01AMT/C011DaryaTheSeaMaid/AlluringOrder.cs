namespace BossMod.Dawntrail.Criterion.C01AMT.C011DaryaTheSeaMaid;

sealed class AlluringOrder(BossModule module) : Components.RaidwideCast(module, (uint)AID.AlluringOrder);

sealed class AlluringOrderForcedMarch(BossModule module) : Components.StatusDrivenForcedMarch(module, 3f, (uint)SID.ForwardMarch, (uint)SID.AboutFace, (uint)SID.LeftFace, (uint)SID.RightFace)
{
    private const uint LandingYellow = 0xFF00FFFFu; // ABGR
    public bool EnableHints = true;

    public void DrawRoute(Actor pc, WPos start, WPos end, bool launched)
    {
        if (!State.TryGetValue(pc.InstanceID, out var state))
        {
            return;
        }
        Arena.ZoneCircleOutline(end, 0.7f, LandingYellow, 2f);
        if (!launched && state.PendingMoves.Count == 1)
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
    private Role[]? _roles;
    private Role[] Roles => _roles ??= Service.Config.Get<PartyRolesConfig>().EffectiveRolePerSlot(Raid);
    private bool? _resolvedSwap;

    private bool? Swap()
    {
        if (Stacks.Count != 2)
        {
            return _resolvedSwap;
        }
        var a = Raid.FindSlot(Stacks[0].Target.InstanceID);
        var b = Raid.FindSlot(Stacks[1].Target.InstanceID);
        var roles = Roles;
        if (a == b || (uint)a >= roles.Length || (uint)b >= roles.Length || roles[a] == Role.None || roles[b] == Role.None)
        {
            return null;
        }
        return (roles[a] is Role.Tank or Role.Healer) == (roles[b] is Role.Tank or Role.Healer);
    }

    public int Pair(int slot, bool initial = false)
    {
        var resolved = initial ? false : Swap();
        if ((uint)slot >= PartyState.MaxPartySize || resolved is not bool swap)
        {
            return -1;
        }

        // Only T and D1 swap if both stacks are on supports or both on DPS.
        var role = swap ? C011DaryaTheSeaMaid.AssignedRole(Raid, Roles, slot) : Roles[slot];
        return role switch
        {
            Role.Healer => 0,
            Role.Tank => swap ? 1 : 0,
            Role.Melee => swap ? 0 : 1,
            Role.Ranged => 1,
            _ => -1
        };
    }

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
            // Sunken Treasure still needs this assignment after the stack markers resolve.
            _resolvedSwap = Swap();
            Stacks.Clear();
        }
    }
}

sealed class SwimmingInTheAir(BossModule module) : Components.GenericAOEs(module, (uint)AID.Hydrofall)
{
    private static readonly AOEShapeCircle _shape = new(12f);
    private readonly List<AOEInstance> _aoes = [];
    private readonly AlluringOrderForcedMarch? _march = module.FindComponent<AlluringOrderForcedMarch>();
    private readonly Tidalspout? _stacks = module.FindComponent<Tidalspout>();
    private readonly (WPos Start, WPos End)[] _routes = new (WPos, WPos)[2];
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

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!_routesReady || NumCasts != 0 || _march == null || _stacks == null || _stacks.Stacks.Count != 2)
        {
            return;
        }
        var pair = _stacks.Pair(pcSlot);
        if (pair < 0)
        {
            return;
        }
        var (start, end) = _routes[pair];
        _march.DrawRoute(pc, start, end, Risky);
    }
}

sealed class SunkenTreasure(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _circle = new(18f);
    private static readonly AOEShapeDonut _donut = new(4f, 20f);
    private readonly List<AOEInstance> _aoes = [];
    // Only the second Alluring Order has marches and pairs. Sea Shackles also uses these orbs.
    private readonly AlluringOrderForcedMarch? _march = module.FindComponent<AlluringOrderForcedMarch>();
    private readonly Tidalspout? _stacks = module.FindComponent<Tidalspout>();
    private readonly (WPos Start, WPos WideX, WPos WideZ)[] _routes = new (WPos, WPos, WPos)[2];
    private WDir _firstCircle;
    private bool _routesReady;
    private (DateTime Activation, bool NorthSouth)? _firstCones;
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

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (_march != null && spell.Action.ID == (uint)AID.SurgingCurrent1)
        {
            // Both pairs can be casting together. A late second telegraph must not change the landing.
            var activation = Module.CastFinishAt(spell);
            if (_firstCones == null || activation < _firstCones.Value.Activation)
            {
                var axis = spell.Rotation.ToDirection().Abs();
                _firstCones = (activation, axis.Z > axis.X);
            }
        }
    }

    private static WDir SupportSide(WDir circle) => Math.Abs(circle.Z) > Math.Abs(circle.X) ? new(-1, 0) : new(0, 1);

    private bool FindRoutes()
    {
        if (_march == null || _firstCircle == default)
        {
            return false;
        }

        // The unbroken circle is opposite the first one. Supports always start west or south.
        var left = SupportSide(_firstCircle);
        var distance = _march.Duration * _march.MovementSpeed;
        for (var pair = 0; pair < 2; ++pair)
        {
            var diagonal = (pair == 0 ? left : -left) - _firstCircle;
            var start = Arena.Center + diagonal;
            // Bias the 18y march to either side of the cone boundary, staying inside the same donut.
            var wideX = start + new WDir(9f * diagonal.X, 8f * diagonal.Z).Normalized() * distance;
            var wideZ = start + new WDir(8f * diagonal.X, 9f * diagonal.Z).Normalized() * distance;
            var inside = false;
            foreach (ref readonly var aoe in CollectionsMarshal.AsSpan(_aoes))
            {
                if (aoe.Check(wideX) || aoe.Check(wideZ))
                {
                    return false;
                }
                if (aoe.Shape == _donut && wideX.InCircle(aoe.Origin, _donut.InnerRadius) && wideZ.InCircle(aoe.Origin, _donut.InnerRadius))
                {
                    inside = true;
                }
            }
            if (!inside)
            {
                return false;
            }
            _routes[pair] = (start, wideX, wideZ);
        }
        return true;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_march == null || _stacks == null || NumCasts >= 6 || (uint)pcSlot >= PartyState.MaxPartySize)
        {
            return;
        }
        if (_firstCircle == default)
        {
            var circles = Module.Enemies((uint)OID.BlueSphere);
            var initial = _stacks.Pair(pcSlot, initial: true);
            if (circles.Count > 0 && initial >= 0)
            {
                var side = SupportSide(circles[0].Position - Arena.Center);
                Arena.ZoneCircleOutline(Arena.Center + side * (initial == 0 ? 6f : -6f), 0.7f, Colors.Safe, 2f);
            }
            return;
        }

        var cones = Module.FindComponent<SurgingCurrent>();
        if (NumCasts >= 5 && (cones == null || cones.NumCasts > 2))
        {
            Arena.ZoneCircleOutline(Arena.Center + _firstCircle * 10f, 0.7f, Colors.Safe, 2f);
            return;
        }
        var pair = _stacks.Pair(pcSlot);
        if (!_routesReady || pair < 0 || cones == null)
        {
            return;
        }
        var (start, wideX, wideZ) = _routes[pair];
        if (_firstCones == null)
        {
            if (!Risky)
            {
                Arena.ZoneCircleOutline(start, 0.7f, Colors.Safe, 2f);
            }
            return;
        }
        var (landing, dodge) = _firstCones.Value.NorthSouth ? (wideX, wideZ) : (wideZ, wideX);
        if (cones.NumCasts < 2 || NumCasts == 0)
        {
            _march.DrawRoute(pc, start, landing, Risky);
            return;
        }

        // After crossing the diagonal, get a head start on the last circle within the safe cone.
        var crossed = (pc.Position - Arena.Center).Dot((dodge - landing).Normalized()) > 0.5f;
        var spot = crossed ? dodge - (start - Arena.Center) * 6f : dodge;
        Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe, 2f);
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
                if (_march != null)
                {
                    if (shape == _circle && _firstCircle == default)
                    {
                        _firstCircle = (actor.Position - Arena.Center).Normalized().Rounded();
                    }
                    if (_aoes.Count == 5 && NumCasts == 0)
                    {
                        _routesReady = FindRoutes();
                    }
                }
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
