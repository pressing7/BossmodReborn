namespace BossMod.Endwalker.Ultimate.TOP;

sealed class P5OmegaDoubleAOEs(BossModule module) : Components.GenericAOEs(module)
{
    private readonly AOEShape[] shapes = [new AOEShapeDonut(10f, 40f), new AOEShapeCircle(10f), new AOEShapeRect(40f, 40f, -4f), new AOEShapeCross(100f, 5f)];
    public readonly List<AOEInstance> AOEs = [];

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = AOEs.Count;
        if (count == 0)
            return [];

        int startIndex = 0, endIndex = count;
        var aoes = CollectionsMarshal.AsSpan(AOEs);
        ref var aoe0 = ref aoes[0];
        var midpoint = aoe0.Activation.AddSeconds(2d);

        if (NumCasts == 0)
        {
            for (var i = 0; i < count; ++i)
            {
                ref var aoe = ref aoes[i];
                if (aoe.Activation > midpoint)
                {
                    endIndex = i;
                    break;
                }
            }
        }
        else
        {
            for (var i = 0; i < count; ++i)
            {
                ref var aoe = ref aoes[i];
                if (aoe.Activation > midpoint)
                {
                    startIndex = i;
                    break;
                }
            }
        }
        return aoes[startIndex..endIndex];
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.BeyondStrength or (uint)AID.EfficientBladework or (uint)AID.SuperliminalSteel or (uint)AID.OptimizedBlizzard)
            ++NumCasts;
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if (id != 0x1E43)
            return;
        void AddAOE(AOEShape shape, Angle offset = default) => AOEs.Add(new(shape, actor.Position.Quantized(), actor.Rotation + offset, WorldState.FutureTime(13.2d)));
        switch (actor.OID)
        {
            case (uint)OID.OmegaMP5:
                if (actor.ModelState.ModelState == 4)
                {
                    AddAOE(shapes[0]);
                }
                else
                {
                    AddAOE(shapes[1]);
                }
                break;
            case (uint)OID.OmegaFP5:
                if (actor.ModelState.ModelState == 4)
                {
                    AddAOE(shapes[2], 90f.Degrees());
                    AddAOE(shapes[2], -90f.Degrees());
                }
                else
                {
                    AddAOE(shapes[3]);
                }
                break;
        }
    }
}

sealed class P5OmegaDiffuseWaveCannon(BossModule module) : Components.GenericAOEs(module)
{
    private readonly List<AOEInstance> _aoes = [];

    private readonly AOEShapeCone _shape = new(100f, 60f.Degrees());

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = _aoes.Count;
        if (count == 0)
            return [];
        var max = count > 2 ? 2 : count;
        return CollectionsMarshal.AsSpan(_aoes)[..max];
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.OmegaDiffuseWaveCannonFront or (uint)AID.OmegaDiffuseWaveCannonSides)
        {
            var first = spell.Rotation + (spell.Action.ID == (uint)AID.OmegaDiffuseWaveCannonFront ? default : 90f).Degrees();
            var pos = spell.LocXZ;
            var act1st = Module.CastFinishAt(spell, 1.1d);
            var act2nd = Module.CastFinishAt(spell, 5.2d);
            _aoes.Add(new(_shape, pos, first, act1st));
            _aoes.Add(new(_shape, pos, first + 180f.Degrees(), act1st));
            _aoes.Add(new(_shape, pos, first + 90f.Degrees(), act2nd));
            _aoes.Add(new(_shape, pos, first - 90f.Degrees(), act2nd));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.OmegaDiffuseWaveCannonAOE)
        {
            ++NumCasts;
            var aoes = CollectionsMarshal.AsSpan(_aoes);
            var len = aoes.Length;
            var rot = spell.Rotation;
            for (var i = 0; i < len; ++i)
            {
                if (aoes[i].Rotation.AlmostEqual(rot, 0.1f))
                {
                    _aoes.RemoveAt(i);
                    return;
                }
            }
            ReportError($"Failed to remove aoe");
        }
    }
}

sealed class P5OmegaNearDistantWorld(BossModule module) : NearDistantWorld(module)
{
    private BitMask _near;
    private BitMask _distant;
    private BitMask _first;
    private BitMask _second;
    private DateTime _firstActivation;
    private DateTime _secondActivation;

    // Track signs from Omega's opening cast, so unchanged Sigma marks cannot
    // silently assign players to the next mechanic. Polling also works in replay.
    private readonly ulong[] _lastSigns = Enumerable.Range(0, (int)Sign.Count).Select(i => module.WorldState.Waymarks[(Sign)i]).ToArray();
    private BitMask _omegaSigns;
    private BitMask _completed;

    public Actor? InitialNearWorld { get; private set; }
    public Actor? InitialDistantWorld { get; private set; }
    public bool HaveDebuffs => (_near | _distant | _first | _second).Any();
    public bool CanGuide(int slot) => slot >= 0 && slot < PartyState.MaxPartySize && !_completed[slot];

    public void ShowFirst() => Show(_first, _firstActivation);
    public void ShowSecond() => Show(_second, _secondActivation);

    private void Show(BitMask order, DateTime activation)
    {
        InitialNearWorld = Raid[(_near & order).LowestSetBit()];
        InitialDistantWorld = Raid[(_distant & order).LowestSetBit()];
        _completed.Reset();
        Reset(InitialNearWorld, InitialDistantWorld, activation);
    }

    public override void Update()
    {
        base.Update();
        RefreshSigns();
    }

    private void RefreshSigns()
    {
        for (var i = 0; i < _lastSigns.Length; ++i)
        {
            var target = WorldState.Waymarks[(Sign)i];
            if (target != _lastSigns[i])
            {
                _lastSigns[i] = target;
                _omegaSigns[i] = target != 0;
            }
        }
    }

    public Sign? PlayerSign(Actor actor)
    {
        RefreshSigns();
        if (actor.InstanceID == 0)
            return null;
        Sign? result = null;
        for (var i = 0; i < _lastSigns.Length; ++i)
        {
            if (_omegaSigns[i] && _lastSigns[i] == actor.InstanceID)
            {
                if (result != null)
                    return null; // A partial reassignment must not choose a side.
                result = (Sign)i;
            }
        }
        return result;
    }

    public Actor? SignPlayer(Sign sign)
    {
        var actor = Raid[Raid.FindSlot(WorldState.Waymarks[sign])];
        return actor != null && PlayerSign(actor) == sign ? actor : null;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID is (uint)AID.HelloNearWorld or (uint)AID.HelloNearWorldJump or (uint)AID.HelloDistantWorld or (uint)AID.HelloDistantWorldJump)
            _completed.Set(Raid.FindSlot(spell.MainTargetID));
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        switch (status.ID)
        {
            case (uint)SID.HelloNearWorld:
                _near.Set(Raid.FindSlot(actor.InstanceID));
                break;
            case (uint)SID.HelloDistantWorld:
                _distant.Set(Raid.FindSlot(actor.InstanceID));
                break;
            case (uint)SID.InLine1:
                _first.Set(Raid.FindSlot(actor.InstanceID));
                _firstActivation = status.ExpireAt;
                break;
            case (uint)SID.InLine2:
                _second.Set(Raid.FindSlot(actor.InstanceID));
                _secondActivation = status.ExpireAt;
                break;
        }
    }
}

sealed class P5OmegaOversampledWaveCannon(BossModule module) : Components.UniformStackSpread(module, default, 7f)
{
    private readonly P5OmegaNearDistantWorld? _ndw = module.FindComponent<P5OmegaNearDistantWorld>();
    private Actor? _boss;
    private Angle _bossAngle;

    private readonly AOEShapeRect _shape = new(50f, 50f);

    public bool IsActive => _boss != null;

    public override void Update()
    {
        Spreads.Clear();
        if (_boss != null)
            AddSpreads(Raid.WithoutSlot(false, true, true).InShape(_shape, _boss.Position, _boss.Rotation + _bossAngle));
        base.Update();
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (_boss != null)
            _shape.Draw(Arena, _boss.Position, _boss.Rotation + _bossAngle);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        foreach (var p in SafeSpots(pcSlot, pc))
            Arena.ZoneCircleOutline(p, 1f, Colors.Safe);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        var angle = spell.Action.ID switch
        {
            (uint)AID.DeltaOversampledWaveCannonL => 90f.Degrees(),
            (uint)AID.DeltaOversampledWaveCannonR => -90f.Degrees(),
            _ => default
        };
        if (angle == default)
            return;
        _boss = caster;
        _bossAngle = angle;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.OversampledWaveCannonAOE)
        {
            Spreads.Clear();
            _boss = null;
        }
    }

    private Sign? AssignedSign(Actor actor)
    {
        if (_ndw == null || actor == _ndw.InitialNearWorld || actor == _ndw.InitialDistantWorld)
            return null;
        var sign = _ndw.PlayerSign(actor);
        return sign is Sign.Attack1 or Sign.Attack2 ||
            (sign is Sign.Bind1 or Sign.Bind2 && actor.FindStatus(SID.QuickeningDynamis)?.Extra == 2) ? sign : null;
    }

    private bool HaveAssignments()
    {
        if (_ndw?.InitialNearWorld == null || _ndw.InitialDistantWorld == null)
            return false;
        foreach (var sign in new[] { Sign.Attack1, Sign.Attack2, Sign.Bind1, Sign.Bind2 })
        {
            var player = _ndw.SignPlayer(sign);
            if (player == null || AssignedSign(player) != sign)
                return false;
        }
        return true;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (_boss == null || _ndw == null || !_ndw.CanGuide(slot) || actor == _ndw.InitialNearWorld || actor == _ndw.InitialDistantWorld)
            return;
        var text = AssignedSign(actor) switch
        {
            Sign.Attack1 => "숫자 1: 보스 정면(북쪽) 원거리 전이",
            Sign.Attack2 => "숫자 2: 보스 후면(남쪽) 원거리 전이",
            Sign.Bind1 or Sign.Bind2 => "속박 1·2: 모니터 쪽 북·남 후보 중 한 곳",
            _ => HaveAssignments() ? "근거리 전이: 두 후보 중 한 곳" : null
        };
        if (text != null)
            hints.Add(text, false);
    }

    private List<WPos> SafeSpots(int slot, Actor actor)
    {
        if (_ndw == null || _boss == null || !_ndw.CanGuide(slot))
            return [];

        var center = Arena.Center;
        var rot = _boss.Rotation;
        var offset = (_bossAngle.Rad > 0f ? 10f : -10f).Degrees(); // mirror the 10-degree spacing with the monitor side
        if (actor == _ndw.InitialNearWorld)
        {
            return [center + 10f * (rot - _bossAngle).ToDirection()];
        }
        else if (actor == _ndw.InitialDistantWorld)
        {
            // Both choices lean away from the monitor, retaining the 10-degree offset.
            return [center + 10f * (rot - offset).ToDirection(), center + 10f * (rot + 2f * _bossAngle + offset).ToDirection()];
        }
        else
        {
            var sign = AssignedSign(actor);
            if (sign == Sign.Attack1)
                return [center + 19f * (rot - offset).ToDirection()];
            if (sign == Sign.Attack2)
                return [center + 19f * (rot - 2f * _bossAngle + offset).ToDirection()];
            if (sign is Sign.Bind1 or Sign.Bind2)
                return [center + 15f * (rot + 0.50f * _bossAngle).ToDirection(), center + 15f * (rot + 1.50f * _bossAngle).ToDirection()];
            if (HaveAssignments())
                return [center + 19f * (rot - _bossAngle + offset).ToDirection(), center + 19f * (rot - _bossAngle - offset).ToDirection()];
            // No complete current-mechanic assignment: retain the original candidates.
            return
            [
                center + 19f * (rot - offset).ToDirection(), // '1' in Korean - north distant candidate
                center + 19f * (rot - _bossAngle + offset).ToDirection(), // near candidate
                center + 19f * (rot - _bossAngle - offset).ToDirection(), // near candidate
                center + 19f * (rot - 2f * _bossAngle + offset).ToDirection(), // '2' in Korean - south distant candidate
                center + 15f * (rot + 0.50f * _bossAngle).ToDirection(), // first soaker
                center + 15f * (rot + 1.50f * _bossAngle).ToDirection(), // second soaker
            ];
        }
    }
}

sealed class P5OmegaBlaster : Components.BaitAwayTethers
{
    private readonly P5OmegaNearDistantWorld? _ndw;

    public P5OmegaBlaster(BossModule module) : base(module, 15f, (uint)TetherID.Blaster, (uint)AID.OmegaBlasterAOE)
    {
        ForbiddenPlayers = new(0xFF);
        _ndw = module.FindComponent<P5OmegaNearDistantWorld>();
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        foreach (var p in SafeSpots(pcSlot, pc))
            Arena.ZoneCircleOutline(p, 1f, Colors.Safe);
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.QuickeningDynamis && status.Extra >= 3)
            ForbiddenPlayers.Clear(Raid.FindSlot(actor.InstanceID));
    }

    private bool IsTetherBaiter(Actor actor) => IsBaitTarget(actor) || actor.FindStatus(SID.QuickeningDynamis)?.Extra >= 3;

    private bool IsDistantBaiter(Actor actor) => _ndw != null && actor != _ndw.InitialNearWorld && actor != _ndw.InitialDistantWorld &&
        !IsTetherBaiter(actor) && _ndw.PlayerSign(actor) is Sign.Attack1 or Sign.Attack2;

    private bool HaveDistantAssignments()
    {
        if (_ndw?.InitialNearWorld == null || _ndw.InitialDistantWorld == null)
            return false;
        var first = _ndw.SignPlayer(Sign.Attack1);
        var second = _ndw.SignPlayer(Sign.Attack2);
        if (first == null || second == null || first == second || !IsDistantBaiter(first) || !IsDistantBaiter(second))
            return false;
        var tetherBaiters = 0;
        foreach (var player in Raid.WithoutSlot(false, true, true))
            if (player != _ndw.InitialNearWorld && player != _ndw.InitialDistantWorld && IsTetherBaiter(player))
                ++tetherBaiters;
        return tetherBaiters == 2;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (_ndw == null || !_ndw.CanGuide(slot) || CurrentBaits.Count == 0 || actor == _ndw.InitialNearWorld || actor == _ndw.InitialDistantWorld)
            return;
        var text = IsTetherBaiter(actor) ? "줄 유도: 보스 쪽 두 후보 중 한 곳" :
            IsDistantBaiter(actor) ? "숫자 1·2: 좌우 끝 원거리 전이 후보 중 한 곳" :
            HaveDistantAssignments() ? "근거리 전이: 남쪽 두 후보 중 한 곳" : null;
        if (text != null)
            hints.Add(text, false);
    }

    private List<WPos> SafeSpots(int slot, Actor actor)
    {
        if (_ndw == null || CurrentBaits.Count == 0 || !_ndw.CanGuide(slot))
            return [];

        var center = Arena.Center;
        var toBoss = (CurrentBaits.Ref(0).Source.Position - center).Normalized();
        var toBossOrthoL = toBoss.OrthoL();
        var toBossOrthoR = toBoss.OrthoR();
        if (actor == _ndw.InitialNearWorld)
        {
            return [center - 10f * toBoss];
        }
        else if (actor == _ndw.InitialDistantWorld)
        {
            // TODO: select one of the spots...
            return [center + 10f * toBossOrthoL, center + 10f * toBossOrthoR];
        }
        else if (IsTetherBaiter(actor))
        {
            var p = Arena.Center + 16f * toBoss;
            return [p + 10f * toBossOrthoL, p + 10f * toBossOrthoR];
        }
        else
        {
            if (IsDistantBaiter(actor))
                return [center + 19f * toBossOrthoL, center + 19f * toBossOrthoR];
            if (HaveDistantAssignments())
                return [center - 18f * toBoss + 5f * toBossOrthoL, center - 18f * toBoss + 5f * toBossOrthoR];
            // Keep all four choices until the two distant baiters are known.
            return
            [
                center + 19f * toBossOrthoL, // distant candidate (either attack sign)
                center - 18f * toBoss + 5f * toBossOrthoL, // near candidate
                center - 18f * toBoss + 5f * toBossOrthoR, // near candidate
                center + 19f * toBossOrthoR // distant candidate (either attack sign)
            ];
        }
    }
}
