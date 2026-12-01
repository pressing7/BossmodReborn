namespace BossMod.Endwalker.Ultimate.TOP;

sealed class P1BallisticImpact(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BallisticImpact, 5f);

sealed class P1FlameThrower(BossModule module) : Components.GenericAOEs(module)
{
    private readonly P1Pantokrator? _pantokrator = module.FindComponent<P1Pantokrator>();
    public readonly List<AOEInstance> AOEs = [];
    private readonly AOEShapeCone _shape = new(65f, 30f.Degrees());

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = AOEs.Count;
        if (count == 0)
            return [];

        var aoes = CollectionsMarshal.AsSpan(AOEs);
        var max = count > 2 ? 2 : count;
        var color = Colors.Danger;
        for (var i = 0; i < max; ++i)
        {
            ref var aoe = ref aoes[i];
            if (count > 2)
            {
                aoe.Color = color;
            }
            aoe.Risky = true;
        }
        return aoes;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (AOEs.Count == 0 || NumCasts > 0)
            return;

        var group = _pantokrator != null ? _pantokrator.PlayerStates[pcSlot].Group : 0;
        if (group > 0)
        {
            // Fixed N = 0, clockwise positive; opposite casts share the same axis.
            var flame1Dir = (180f.Degrees() - AOEs.Ref(0).Rotation).Normalized().Deg;
            var dir = flame1Dir switch
            {
                > 15f and < 45f or > -165f and < -135f => 300f,
                > 45f and < 75f or > -135f and < -105f => 330f,
                > 75f and < 105f or > -105f and < -75f => 0f,
                > 105f and < 135f or > -75f and < -45f => 30f,
                > 135f and < 165f or > -45f and < -15f => 60f,
                _ => 270f,
            };
            var offset = 12f * (180f - dir).Degrees().ToDirection();
            var pos = group == 1 ? Arena.Center + offset : Arena.Center - offset;
            Arena.ZoneCircleOutline(pos, 1f, Colors.Safe);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.FlameThrowerFirst or (uint)AID.FlameThrowerRest)
        {
            AOEs.Add(new(_shape, spell.LocXZ, spell.Rotation, Module.CastFinishAt(spell), risky: false));
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.FlameThrowerFirst or (uint)AID.FlameThrowerRest)
        {
            ++NumCasts;
            if (AOEs.Count != 0)
            {
                AOEs.RemoveAt(0);
            }
        }
    }
}

sealed class P1Pantokrator(BossModule module) : P1CommonAssignments(module)
{
    public int NumSpreadsDone;
    public int NumStacksDone;

    private const float _spreadRadius = 5f;
    private readonly AOEShapeRect _stackShape = new(50f, 3f);

    protected override (GroupAssignmentUnique assignment, bool global) Assignments()
    {
        var config = Service.Config.Get<TOPConfig>();
        return (config.P1PantokratorAssignments, config.P1PantokratorGlobalPriority);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);

        var ps = PlayerStates[slot];
        if (ps.Order == 0)
            return;

        var stackOrder = NextStackOrder();
        if (ps.Order == NextSpreadOrder())
        {
            hints.Add("Spread!", Raid.WithoutSlot(false, true, true).AnyInRadiusExcluding(actor, _spreadRadius));
        }
        else if (ps.Order != stackOrder)
        {
            var stackTargetSlot = Array.FindIndex(PlayerStates, s => s.Order == stackOrder && s.Group == ps.Group);
            var stackTarget = Raid[stackTargetSlot];
            if (stackTarget != null && !_stackShape.Check(actor.Position, Module.PrimaryActor.Position, Angle.FromDirection(stackTarget.Position - Module.PrimaryActor.Position)))
                hints.Add("Stack!");
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var spreadOrder = NextSpreadOrder();
        var stackOrder = NextStackOrder();

        foreach (var (i, p) in Raid.WithSlot(true, true, true))
        {
            var order = PlayerStates[i].Order;
            if (order == spreadOrder)
            {
                Arena.ZoneCircleOutline(p.Position, _spreadRadius, i == pcSlot ? Colors.Safe : Colors.Danger);
            }
            else if (order == stackOrder)
            {
                _stackShape.Outline(Arena, Module.PrimaryActor.Position, Angle.FromDirection(p.Position - Module.PrimaryActor.Position), i == pcSlot ? Colors.Safe : 0);
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.GuidedMissileKyrios:
                ++NumSpreadsDone;
                break;
            case (uint)AID.CondensedWaveCannonKyrios:
                ++NumStacksDone;
                break;
        }
    }

    private int NextSpreadOrder(int skip = 0)
    {
        var index = NumSpreadsDone + skip * 2;
        return index < 8 ? (index >> 1) + 1 : 0;
    }

    private int NextStackOrder(int skip = 0)
    {
        var index = NumStacksDone + skip * 2;
        return index < 8 ? (index >> 1) + (index < 4 ? 3 : -1) : 0;
    }
}

sealed class P1DiffuseWaveCannonKyrios : Components.GenericBaitAway
{
    private readonly AOEShape _shape = new AOEShapeCone(60f, 60f.Degrees()); // TODO: verify angle

    public P1DiffuseWaveCannonKyrios(BossModule module) : base(module, (uint)AID.DiffuseWaveCannonKyrios)
    {
        ForbiddenPlayers = Raid.WithSlot(false, true, true).WhereActor(a => a.Role != Role.Tank).Mask();
    }

    public override void Update()
    {
        CurrentBaits.Clear();
        var party = Raid.WithoutSlot(false, true, true);
        Array.Sort(party, (a, b) =>
            {
                var center = Arena.Center;
                var distA = (a.Position - center).LengthSq();
                var distB = (b.Position - center).LengthSq();
                return distA.CompareTo(distB);
            });
        var len = party.Length;
        for (var i = Math.Max(0, len - 2); i < len; ++i)
        {
            CurrentBaits.Add(new(Module.PrimaryActor, party[i], _shape));
        }
    }
}

sealed class P1WaveCannonKyrios(BossModule module) : Components.GenericBaitAway(module)
{
    private readonly AOEShapeRect _shape = new(50f, 3f);
    private readonly PartyRolesConfig _roles = Service.Config.Get<PartyRolesConfig>();

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (pcSlot < 0 || pcSlot >= PartyState.MaxPartySize)
            return;

        var roles = _roles.AssignmentsPerSlot(Raid);
        if (roles.Length == 0)
            return;

        var role = roles[pcSlot];
        // Fixed north; translate the assigned spot with the boss, without rotating it.
        var degrees = role switch
        {
            PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT => 0f,
            PartyRolesConfig.Assignment.R2 => 80f,
            PartyRolesConfig.Assignment.M2 => 120f,
            PartyRolesConfig.Assignment.H2 => 160f,
            PartyRolesConfig.Assignment.H1 => 200f,
            PartyRolesConfig.Assignment.M1 => 240f,
            PartyRolesConfig.Assignment.R1 => 280f,
            _ => -1f
        };
        if (degrees < 0f)
            return;

        var distance = role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT ? 15f : 11f;
        var spot = Module.PrimaryActor.Position + distance * (180f - degrees).Degrees().ToDirection();
        Arena.ZoneCircleOutline(spot, 1f, Colors.Safe);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.WaveCannonKyrios)
        {
            ++NumCasts;
            CurrentBaits.Clear();
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.WaveCannonKyrios)
            CurrentBaits.Add(new(Module.PrimaryActor, actor, _shape));
    }
}
