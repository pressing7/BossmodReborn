namespace BossMod.Dawntrail.Criterion.C01AMT.C011DaryaTheSeaMaid;

sealed class CeaselessCurrent(BossModule module) : Components.Exaflare(module, new AOEShapeRect(8f, 20f))
{
    private const int Tiles = 5;
    private readonly Role[] _roles = Service.Config.Get<PartyRolesConfig>().EffectiveRolePerSlot(module.Raid);
    private Line? _horizontal;
    private Line? _vertical;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.CeaselessCurrent1)
        {
            var dir = spell.Rotation.ToDirection();
            var line = new Line(spell.LocXZ, 8f * dir, Module.CastFinishAt(spell), 2.1d, Tiles, 2, dir.Rounded().ToAngle());
            Lines.Add(line);
            if (Math.Abs(dir.X) > Math.Abs(dir.Z))
            {
                _horizontal = line;
            }
            else
            {
                _vertical = line;
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if ((uint)pcSlot >= _roles.Length || NumCasts >= 2 * Tiles)
        {
            return;
        }
        var rank = C011DaryaTheSeaMaid.AssignedRole(Raid, _roles, pcSlot) switch
        {
            Role.Healer => 0,
            Role.Tank => 1,
            Role.Melee => 2,
            Role.Ranged => 3,
            _ => -1
        };
        if (rank >= 0 && Position(rank) is WPos spot)
        {
            Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe, 2f);
        }
    }

    private WPos? Position(int rank)
    {
        if (_horizontal == null || _vertical == null)
        {
            // Line up north to south until both wave directions are known.
            var z = rank switch { 0 => -12f, 1 => -5f, 2 => 5f, _ => 12f };
            return NumCasts == 0 ? Arena.Center + new WDir(0f, z) : null;
        }

        // Count from the corner the waves start at. Only cross once BOTH axes have hit that tile.
        var source = new WDir(-Math.Sign(_horizontal.Advance.X), -Math.Sign(_vertical.Advance.Z));
        var order = source.Z < 0 ? rank : 3 - rank;
        var cleared = Tiles - Math.Max(_horizontal.ExplosionsLeft, _vertical.ExplosionsLeft);
        var corner = Arena.Center + source * (12f - 8f * order);
        var step = cleared > order ? source : -source;
        var spot = corner + step;

        // Move another yalm into the SAME tile on the safe side of the current cone boundary.
        // SurgingCurrent activates after this component and sorts its casts by resolution time.
        var cones = Module.FindComponent<SurgingCurrent>();
        if (cones == null || cones.ActiveCasters.IsEmpty)
        {
            return spot;
        }
        var alongX = spot + new WDir(step.X, 0f);
        var alongZ = spot + new WDir(0f, step.Z);
        // Opposing cones share an axis. Use the earliest one, even between the two cast-finish events.
        ref readonly var cone = ref cones.ActiveCasters[0];
        var axis = cone.Rotation.ToDirection();
        var exposureX = Math.Abs((alongX - cone.Origin).Dot(axis));
        var exposureZ = Math.Abs((alongZ - cone.Origin).Dot(axis));
        return exposureX < exposureZ ? alongX : alongZ;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.CeaselessCurrent1 or (uint)AID.CeaselessCurrent2)
        {
            ++NumCasts;
            var count = Lines.Count;
            var rot = caster.Rotation;
            for (var i = 0; i < count; ++i)
            {
                var line = Lines[i];
                if (line.Rotation.AlmostEqual(rot, 0.1f))
                {
                    AdvanceLine(line, line.Next);
                    if (line.ExplosionsLeft == 0)
                    {
                        Lines.RemoveAt(i);
                    }
                    break;
                }
            }
        }
    }
}
