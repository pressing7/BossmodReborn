namespace BossMod.Dawntrail.Criterion.C01AMT.C013PariOfPlenty;

sealed class FourLongNightsSide(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCone _cone = new(40f, 90f.Degrees());
    private static readonly int[] _rotateL = [3, 0, 1, 2];
    private static readonly int[] _rotateR = [1, 2, 3, 0];
    private static readonly int[] _invert = [2, 3, 0, 1];
    private static readonly Angle[] _angles = [180f.Degrees(), 90f.Degrees(), default, -90f.Degrees()];
    private static readonly string[] _names = ["남", "서", "북", "동"];
    private readonly List<AOEInstance> _aoes = [];
    private readonly List<int> _sides = [];
    private string _hint = "";
    private int _prev;
    private DateTime _start;
    private readonly BurningGleamSlow? _gems = module.FindComponent<BurningGleamSlow>();
    public float WaitX { get; private set; }
    public float SafeZ => _sides.Count == 0 ? 0f : _sides[0] == 0 ? 1f : -1f;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        // Charmed Flight resolves one cleave and two crosses per wave.
        // Do not combine a leftover cross with one from the next wave.
        if (_gems == null || SafeZ == 0f || _gems.NumCasts != 2 * NumCasts)
            return;
        var crosses = _gems.ActiveAOEs(pcSlot, pc);
        if (crosses.Length != 2)
            return;

        var west = Arena.Center + new WDir(-2.75f, SafeZ * 2.75f);
        var east = Arena.Center + new WDir(2.75f, SafeZ * 2.75f);
        var westSafe = PariGuide.Clear(west, crosses);
        var eastSafe = PariGuide.Clear(east, crosses);
        if (westSafe != eastSafe)
            Arena.ZoneCircleOutline(westSafe ? west : east, 0.7f, Colors.Safe, 2f);
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes.Count != 0 ? CollectionsMarshal.AsSpan(_aoes)[..1] : [];

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        if (_hint.Length != 0)
        {
            hints.Add(_hint);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.FireflightFourLongNightsE:
            case (uint)AID.FireflightFourLongNightsW:
                WaitX = spell.Action.ID == (uint)AID.FireflightFourLongNightsE ? -1f : 1f;
                SetStart(Module.CastFinishAt(spell, 2.2d));
                break;
            case (uint)AID.CharmdFlightFourNightsE:
            case (uint)AID.CharmdFlightFourNightsW:
                SetStart(Module.CastFinishAt(spell, 2.1d));
                break;
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        switch (iconID)
        {
            case (uint)IconID.LeftToRight3Sec:
                AddSide(3, _rotateR);
                break;
            case (uint)IconID.RightToRight3Sec:
                AddSide(1, _rotateR);
                break;
            case (uint)IconID.LeftToLeft3Sec:
                AddSide(3, _rotateL);
                break;
            case (uint)IconID.RightToLeft3Sec:
                AddSide(1, _rotateL);
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.WheelOfFireflightLTRBack or (uint)AID.WheelOfFireflightLTRFront or (uint)AID.WheelOfFireflightRTLFront or (uint)AID.WheelOfFireflightRTLBack)
        {
            ++NumCasts;
            if (_aoes.Count != 0)
            {
                _aoes.RemoveAt(0);
                _sides.RemoveAt(0);
                UpdateHint();
            }
        }
    }

    private void SetStart(DateTime start)
    {
        _start = start;
        var aoes = CollectionsMarshal.AsSpan(_aoes);
        var len = aoes.Length;
        for (var i = 0; i < len; ++i)
        {
            aoes[i].Activation = start.AddSeconds(3d * i);
        }
    }

    private void AddSide(int initial, int[] rotation)
    {
        if (_aoes.Count == 0 && NumCasts == 0)
        {
            _prev = initial;
        }
        var side = rotation[_prev];
        _aoes.Add(new(_cone, Module.PrimaryActor.Position, _angles[side], _start.AddSeconds(3d * (_aoes.Count + NumCasts))));
        _sides.Add(side);
        _prev = _invert[_prev];
        UpdateHint();
    }

    private void UpdateHint()
    {
        var count = _sides.Count;
        if (count == 0)
        {
            _hint = "";
            return;
        }
        var sb = new StringBuilder("안전: ");
        for (var i = 0; i < count; ++i)
        {
            if (i != 0)
            {
                sb.Append(_sides[i - 1] == _sides[i] ? " → 유지 " : " → 이동 ");
            }
            sb.Append(_names[_sides[i]]);
        }
        _hint = sb.ToString();
    }
}

sealed class FourLongNightsBait(BossModule module) : Components.UniformStackSpread(module, 3f, 3f, 3)
{
    private readonly FourLongNightsSide _side = module.FindComponent<FourLongNightsSide>()!;
    private readonly Role[] _roles = PariGuide.Roles(module.Raid);
    private readonly List<(bool Close, Role Assigned, DateTime Activation)> _baits = [];
    private int _close;
    private int _far;
    private string _hint = "";
    private DateTime _start;
    public int NumStacks;
    public int NumSpreads;

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        if (_hint.Length != 0)
        {
            hints.Add(_hint);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.FireflightFourLongNightsE or (uint)AID.FireflightFourLongNightsW)
        {
            _start = Module.CastFinishAt(spell, 2.2d);
        }
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.WitchHunt && status.Extra is 0x3F4 or 0x3F5)
        {
            var close = status.Extra == 0x3F4;
            var assigned = close ? (++_close == 1 ? Role.Tank : Role.Melee) : (++_far == 1 ? Role.Healer : Role.Ranged);
            _baits.Add((close, assigned, _start.AddSeconds(3d * (_baits.Count + NumSpreads))));
            UpdateHint();
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.FellFirework:
                ++NumSpreads;
                Advance();
                break;
            case (uint)AID.FireWell:
                ++NumStacks;
                Advance();
                break;
        }
    }

    public override void Update()
    {
        Stacks.Clear();
        Spreads.Clear();
        if (_baits.Count == 0)
        {
            return;
        }
        var party = Raid.WithoutSlot(false, true, true);
        var len = party.Length;
        if (len < 2)
        {
            return;
        }
        var origin = Module.PrimaryActor.Position;
        Actor closest = party[0], farthest = party[0];
        float minDist = float.MaxValue, maxDist = float.MinValue;
        for (var i = 0; i < len; ++i)
        {
            var p = party[i];
            var dist = (p.Position - origin).LengthSq();
            if (dist < minDist)
            {
                minDist = dist;
                closest = p;
            }
            if (dist > maxDist)
            {
                maxDist = dist;
                farthest = p;
            }
        }
        var (close, _, activation) = _baits[0];
        AddSpread(close ? closest : farthest, activation);
        AddStack(close ? farthest : closest, activation);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        var role = PariGuide.At(_roles, pcSlot);
        if (_side.WaitX == 0f || role == Role.None || NumSpreads != NumStacks || NumSpreads != _side.NumCasts || NumSpreads >= 4)
            return;

        var x = 6.25f;
        var z = _side.SafeZ * 1.5f;
        if (_baits.Count != 0 && _baits[0].Assigned == role && z != 0f)
            x = _baits[0].Close ? 0.75f : 11.5f;
        Arena.ZoneCircleOutline(Arena.Center + new WDir(_side.WaitX * x, z), 0.7f, Colors.Safe, 2f);
    }

    private void Advance()
    {
        if (NumStacks == NumSpreads && _baits.Count != 0)
        {
            _baits.RemoveAt(0);
            UpdateHint();
        }
    }

    private void UpdateHint()
    {
        var count = _baits.Count;
        if (count == 0)
        {
            _hint = "";
            return;
        }
        var sb = new StringBuilder("유도: ");
        for (var i = 0; i < count; ++i)
        {
            if (i != 0)
            {
                sb.Append(", ");
            }
            sb.Append(_baits[i].Assigned switch
            {
                Role.Tank => "가까이 탱커",
                Role.Melee => "가까이 D1",
                Role.Healer => "멀리 힐러",
                _ => "멀리 D2"
            });
        }
        _hint = sb.ToString();
    }
}
