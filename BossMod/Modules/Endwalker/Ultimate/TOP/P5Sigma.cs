namespace BossMod.Endwalker.Ultimate.TOP;

// Korean Sigma lineup, spreads and absolute-direction tower assignments.
sealed class P5Sigma(BossModule module) : BossComponent(module)
{
    public enum Glitch { Unknown, Mid, Remote }

    public struct PlayerState
    {
        public int Order;
        public int PartnerSlot;
        public bool WaveCannonTarget;
        public Angle SpreadAngle;
    }

    public Glitch ActiveGlitch;
    public PlayerState[] Players = Utils.MakeArray(PartyState.MaxPartySize, new PlayerState() { PartnerSlot = -1 });
    private WDir _waveCannonNorthDir;
    private int _numWaveCannonTargets;
    private bool _waveCannonsDone;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var ps = Players[slot];
        if (ps.Order > 0)
            hints.Add($"Order: {ps.Order}", false);
    }

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        if (ActiveGlitch != Glitch.Unknown)
            hints.Add($"Glitch: {ActiveGlitch}");
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var partner = Raid[Players[pcSlot].PartnerSlot];
        if (partner != null)
        {
            var distSq = (partner.Position - pc.Position).LengthSq();
            var range = DistanceRange;
            Arena.AddLine(pc.Position, partner.Position, distSq < range.min * range.min || distSq > range.max * range.max ? 0 : Colors.Safe);
        }

        foreach (var safeSpot in SafeSpotOffsets(pcSlot))
            Arena.ZoneCircleOutline(Arena.Center + safeSpot, 1, Colors.Safe);
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.PartySynergy)
        {
            var s1 = Raid.FindSlot(source.InstanceID);
            var s2 = Raid.FindSlot(tether.Target);
            if (s1 >= 0 && s2 >= 0)
            {
                Players[s1].PartnerSlot = s2;
                Players[s2].PartnerSlot = s1;
            }
        }
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        switch (status.ID)
        {
            case (uint)SID.MidGlitch:
                ActiveGlitch = Glitch.Mid;
                break;
            case (uint)SID.RemoteGlitch:
                ActiveGlitch = Glitch.Remote;
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.SigmaWaveCannonAOE)
            _waveCannonsDone = true;
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        var slot = Raid.FindSlot(actor.InstanceID);
        if (slot < 0)
            return;

        // West to east in the initial lineup: circle, triangle, square, cross.
        var order = iconID switch
        {
            (uint)IconID.PartySynergyCircle => 1,
            (uint)IconID.PartySynergyTriangle => 2,
            (uint)IconID.PartySynergySquare => 3,
            (uint)IconID.PartySynergyCross => 4,
            _ => 0
        };
        if (order > 0)
        {
            Players[slot].Order = order;
        }
        else if (iconID == (uint)IconID.SigmaWaveCannon)
        {
            Players[slot].WaveCannonTarget = true;
            if (++_numWaveCannonTargets == 6)
                InitSpreadPositions();
        }
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        switch (actor.OID)
        {
            case (uint)OID.RightArmUnit: // TODO: can it be left unit instead?..
                if (id == 0x1E43)
                    _waveCannonNorthDir -= actor.Position - Arena.Center;
                break;
            case (uint)OID.BossP5:
                if (id == 0x1E43)
                    _waveCannonNorthDir = actor.Position - Arena.Center; // just in case...
                break;
        }
    }

    private (float min, float max) DistanceRange => ActiveGlitch switch
    {
        Glitch.Mid => (20f, 26f),
        Glitch.Remote => (34f, 50f),
        _ => (0f, 50f)
    };

    private void InitSpreadPositions()
    {
        var northAngle = Angle.FromDirection(_waveCannonNorthDir);
        var waveCannonsPerPair = new BitMask[4];
        for (var i = 0; i < Players.Length; ++i)
        {
            var ps = Players[i];
            if (ps.WaveCannonTarget && ps.Order > 0)
                waveCannonsPerPair[ps.Order - 1].Set(i);
        }
        var nextSingle = 0;
        var nextDouble = 0;
        foreach (var mask in waveCannonsPerPair)
        {
            if (mask.NumSetBits() == 2)
            {
                var s1 = mask.LowestSetBit();
                var s2 = mask.HighestSetBit();
                var dir = (Raid[s2]?.Position ?? default) - (Raid[s1]?.Position ?? default); // s1 to s2
                if (_waveCannonNorthDir.Dot(dir) > 0)
                    Utils.Swap(ref s1, ref s2); // s1 was in the northern row (S4), s2 in the southern row (S7)
                if (nextSingle == 0)
                {
                    Players[s1].SpreadAngle = northAngle;
                    Players[s2].SpreadAngle = northAngle + 180f.Degrees();
                }
                else
                {
                    Players[s1].SpreadAngle = northAngle + 90f.Degrees();
                    Players[s2].SpreadAngle = northAngle - 90f.Degrees();
                }
                ++nextSingle;
            }
            else
            {
                var s1 = mask.LowestSetBit();
                var s2 = Players[s1].PartnerSlot;
                if (nextDouble == 0)
                {
                    Players[s1].SpreadAngle = northAngle + 135f.Degrees(); // marked SW
                    Players[s2].SpreadAngle = northAngle - 45f.Degrees(); // unmarked NE
                }
                else
                {
                    Players[s1].SpreadAngle = northAngle - 135f.Degrees(); // marked SE
                    Players[s2].SpreadAngle = northAngle + 45f.Degrees(); // unmarked NW
                }
                ++nextDouble;
            }
        }

        foreach (ref var p in Players.AsSpan())
            p.SpreadAngle = p.SpreadAngle.Normalized();
    }

    private List<WDir> SafeSpotOffsets(int slot)
    {
        var p = Players[slot];
        if (_waveCannonNorthDir == default)
            return []; // no safe spots yet

        if (_numWaveCannonTargets < 6)
        {
            var safespots = new List<WDir>(2);
            var dir = _waveCannonNorthDir.Normalized();
            var offset = (7.5f - 3f * p.Order) * dir.OrthoL();
            safespots.Add(offset - 4f * dir);
            safespots.Add(offset - 7f * dir);
            return safespots;
        }

        if (!_waveCannonsDone)
        {
            return [(ActiveGlitch == Glitch.Mid ? 11f : 19f) * p.SpreadAngle.ToDirection()];
        }
        return [];
    }
}

sealed class P5SigmaHyperPulse(BossModule module) : Components.BaitAwayTethers(module, new AOEShapeRect(100f, 3f), (uint)TetherID.SigmaHyperPulse, (uint)AID.SigmaHyperPulse)
{
    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var b in CurrentBaits)
            Arena.Actor(b.Source, Colors.Object, true);
        base.DrawArenaForeground(pcSlot, pc);
    }
}

sealed class P5SigmaWaveCannon(BossModule module) : Components.GenericBaitAway(module, (uint)AID.SigmaWaveCannonAOE)
{
    private BitMask _waveCannonTargets;

    private static readonly AOEShapeCone _shapeWaveCannon = new(100f, 22.5f.Degrees()); // TODO: verify angle

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.SigmaWaveCannon)
            foreach (var p in Raid.WithSlot(true, true, true).IncludedInMask(_waveCannonTargets).Actors())
                CurrentBaits.Add(new(caster, p, _shapeWaveCannon));
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.SigmaWaveCannon)
            _waveCannonTargets.Set(Raid.FindSlot(actor.InstanceID));
    }
}

sealed class P5SigmaTowers(BossModule module) : Components.GenericTowers(module)
{
    private int _soakerSum;
    private bool _assignmentsReady;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (pcSlot < 0 || pcSlot >= PartyState.MaxPartySize)
            return;

        base.DrawArenaForeground(pcSlot, pc);
        if (AssignedSpot(pcSlot) is WPos spot)
            Arena.ZoneCircleOutline(spot, 0.5f, Colors.Safe);
    }

    private WPos? AssignedSpot(int slot)
    {
        var sigma = Module.FindComponent<P5Sigma>();
        if (!_assignmentsReady || sigma == null || sigma.ActiveGlitch == P5Sigma.Glitch.Unknown)
            return null;

        foreach (var tower in Towers)
        {
            if (tower.ForbiddenSoakers[slot])
                continue;
            if (sigma.ActiveGlitch == P5Sigma.Glitch.Mid)
                return tower.Position;

            var partnerSlot = sigma.Players[slot].PartnerSlot;
            if (partnerSlot < 0 || partnerSlot >= PartyState.MaxPartySize || partnerSlot == slot)
                return null;
            foreach (var partnerTower in Towers)
            {
                if (partnerTower.ForbiddenSoakers[partnerSlot])
                    continue;
                // Use assigned tower centers, so the guide does not chase moving players.
                var away = tower.Position - partnerTower.Position;
                return away.LengthSq() > 0.0001f ? tower.Position + 2f * away.Normalized() : null;
            }
            return null;
        }
        return null;
    }

    public override void OnActorCreated(Actor actor)
    {
        var numSoakers = actor.OID switch
        {
            (uint)OID.Tower2 => 1,
            (uint)OID.Tower3 => 2,
            _ => 0,
        };
        if (numSoakers == 0)
            return;

        Towers.Add(new(actor.Position, 3f, numSoakers, numSoakers));
        _soakerSum += numSoakers;
        if (_soakerSum == PartyState.MaxPartySize)
            InitAssignments();
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.StorageViolation1 or (uint)AID.StorageViolation2 or (uint)AID.StorageViolationObliteration)
        {
            ++NumCasts;
            Towers.Clear();
            _assignmentsReady = false;
        }
    }

    private void InitAssignments()
    {
        var sigma = Module.FindComponent<P5Sigma>();
        if (sigma == null)
            return;

        // Tower layout determines this axis, independently of boss/spread orientation.
        // The reference diagram's bottom points along this vector.
        WDir relNorth = default;
        foreach (var t in Towers)
            relNorth -= t.Position - Arena.Center;

        foreach (ref var tower in Towers.AsSpan())
        {
            var offset = tower.Position - Arena.Center;
            var left = relNorth.OrthoL().Dot(offset) > 0;
            if (Towers.Count == 5)
            {
                // Diagram: NW=A1, NE=B2, W=D, E=C, S=34.
                if (tower.MinSoakers == 1)
                    AssignPlayers(sigma, ref tower, (left ? 0f : -90f).Degrees()); // C/D
                else if (relNorth.Dot(offset) > 0)
                    AssignPlayers(sigma, ref tower, -45f.Degrees(), -135f.Degrees()); // 3/4
                else if (left)
                    AssignPlayers(sigma, ref tower, 90f.Degrees(), 45f.Degrees()); // B/2
                else
                    AssignPlayers(sigma, ref tower, 180f.Degrees(), 135f.Degrees()); // A/1
            }
            else
            {
                // Diagram: NW=A, NE=B, W=D1, E=C2, SW=3, SE=4.
                if (tower.MinSoakers == 2)
                    AssignPlayers(sigma, ref tower, (left ? 0f : -90f).Degrees(), (left ? 45f : 135f).Degrees()); // C2/D1
                else if (relNorth.Dot(offset) > 0)
                    AssignPlayers(sigma, ref tower, (left ? -135f : -45f).Degrees()); // 4/3
                else
                    AssignPlayers(sigma, ref tower, (left ? 90f : 180f).Degrees()); // B/A
            }
        }
        _assignmentsReady = true;
    }

    private static void AssignPlayers(P5Sigma sigma, ref Tower tower, params Angle[] angles)
    {
        // Compare absolute spread directions: N=A, then clockwise 1/B/2/C/3/D/4.
        var len = sigma.Players.Length;
        var len2 = angles.Length;
        for (var i = 0; i < len; ++i)
        {
            var found = false;
            ref readonly var sigmaP = ref sigma.Players[i].SpreadAngle;
            for (var j = 0; j < len2; ++j)
            {
                if (angles[j].AlmostEqual(sigmaP, 0.1f))
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                tower.ForbiddenSoakers[i] = true;
        }
    }
}

sealed class P5SigmaRearLasers(BossModule module) : Components.GenericRotatingAOE(module)
{
    private static readonly AOEShapeRect _shape = new(25f, 6f, 25f);
    public Angle StartingDir;
    public Angle Rotation;
    public bool Active => Sequences.Count != 0;

    // Activated at Sigma's start: marks left over from an earlier mechanic are
    // ignored until their target changes (including removal and reapplication).
    private readonly ulong[] _lastSigns = Enumerable.Range(0, (int)Sign.Count).Select(i => module.WorldState.Waymarks[(Sign)i]).ToArray();
    private BitMask _sigmaSigns;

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
                _sigmaSigns[i] = target != 0;
            }
        }
    }

    public Sign? PlayerSign(Actor actor)
    {
        // The final guide keeps this component's reference after the rotating
        // laser AOEs stop, so refresh here as well as in Update().
        RefreshSigns();
        if (actor.InstanceID == 0)
            return null;
        Sign? result = null;
        for (var i = 0; i < _lastSigns.Length; ++i)
        {
            if (_sigmaSigns[i] && _lastSigns[i] == actor.InstanceID)
            {
                if (result != null)
                    return null; // Do not guess during an incomplete reassignment.
                result = (Sign)i;
            }
        }
        return result;
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (actor.OID != (uint)OID.RearPowerUnit)
            return;
        var rot = iconID switch
        {
            (uint)IconID.RotateCW => -9f.Degrees(),
            (uint)IconID.RotateCCW => 9f.Degrees(),
            _ => default
        };
        if (rot == default)
            return;
        StartingDir = actor.Rotation;
        Rotation = rot;
        Sequences.Add(new(_shape, actor.Position, actor.Rotation, rot, WorldState.FutureTime(10.1d), 0.6d, 14, 9));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.RearLasersFirst or (uint)AID.RearLasersRest)
            AdvanceSequence(0, WorldState.CurrentTime);
    }
}

sealed class P5SigmaDoubleAOEs(BossModule module) : Components.GenericAOEs(module)
{
    private readonly P5SigmaRearLasers? _lasers = module.FindComponent<P5SigmaRearLasers>();
    public bool Show;
    public List<AOEInstance> AOEs = [];
    private readonly AOEShape[] shapes = [new AOEShapeRect(40f, 40f, -4f), new AOEShapeCross(100f, 5f)];
    private bool _blades;
    private static readonly WDir[] _clearance = Enumerable.Range(0, 8).Select(i => 0.65f * (45f * i).Degrees().ToDirection()).ToArray();

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => Show ? CollectionsMarshal.AsSpan(AOEs) : [];

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        var sign = _lasers?.PlayerSign(actor);
        var side = actor.FindStatus(SID.HelloDistantWorld) != null ? "원거리: 오메가 F 쪽 또는 반대쪽" :
            actor.FindStatus(SID.HelloNearWorld) != null ? "근거리: 오메가 F 반대쪽" :
            sign is Sign.Bind1 or Sign.Bind2 or Sign.Bind3 && actor.FindStatus(SID.QuickeningDynamis) != null ? "속박: 오메가 F 쪽" :
            sign is Sign.Attack1 or Sign.Attack2 or Sign.Attack3 ? "숫자: 오메가 F 반대쪽" : null;
        if (side != null)
        {
            var movement = AOEs.Count == 0 ? "중앙 빔 회전 반대편에서 대기" :
                !_blades ? "지팡이: 맵 끝 대기점 유지" :
                CanEnterBladeLane() ? "칼날: 레이저가 지나간 앞/뒤 안전 통로로 이동" : "칼날: 레이저 옆 대기, 지나간 뒤 안전 통로로 이동";
            hints.Add($"{side}; {movement}", false);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        foreach (var position in SafeSpots(pcSlot, pc))
            Arena.ZoneCircleOutline(position, 0.5f, Colors.Safe);
    }

    // Outer waiting points hug the trailing edge of the initial 12-wide beam.
    // Entering the blade lane reduces the lateral offset, without cutting through center.
    private WDir SetupOffset(bool inside)
    {
        var south = _lasers!.StartingDir.ToDirection();
        var trailing = _lasers.Rotation.Rad < 0f ? south.OrthoL() : south.OrthoR();
        return MathF.Sqrt(19f * 19f - 6.75f * 6.75f) * south + (inside ? 2.5f : 6.75f) * trailing;
    }

    private bool BeamClear(WDir offset)
    {
        // NumCasts advances on actual pulses. Check the NEXT pulse, not a timer
        // or the initial beam position that has already moved out of the way.
        var next = (_lasers!.StartingDir + _lasers.Rotation * _lasers.NumCasts).ToDirection();
        return MathF.Abs(offset.Dot(next.OrthoL())) > 6.75f - 0.001f;
    }

    private bool CanEnterBladeLane() => _lasers != null && _lasers.Rotation != default &&
        _lasers.NumCasts > 0 && BeamClear(SetupOffset(true));

    private bool ClearOfOmega(WPos position)
    {
        foreach (var aoe in AOEs)
        {
            if (aoe.Check(position))
                return false;
            // Keep the entire 0.5-radius guide clear, including quantization tolerance.
            foreach (var offset in _clearance)
                if (aoe.Check(position + offset))
                    return false;
        }
        return true;
    }

    private List<WPos> SafeSpots(int slot, Actor actor)
    {
        if (slot < 0 || slot >= PartyState.MaxPartySize || NumCasts != 0 ||
            _lasers == null || _lasers.Rotation == default || AOEs.Count == 0)
            return [];
        var sign = _lasers.PlayerSign(actor);
        var sides = actor.FindStatus(SID.HelloDistantWorld) != null ? 3 :
            actor.FindStatus(SID.HelloNearWorld) != null ? 2 :
            sign is Sign.Bind1 or Sign.Bind2 or Sign.Bind3 && actor.FindStatus(SID.QuickeningDynamis) != null ? 1 :
            sign is Sign.Attack1 or Sign.Attack2 or Sign.Attack3 ? 2 : 0;
        var inside = _blades && CanEnterBladeLane();
        var offset = SetupOffset(inside);
        if (!BeamClear(offset))
            return [];
        var result = new List<WPos>(2);
        for (var side = 1; side <= 2; ++side)
        {
            if ((sides & side) == 0)
                continue;
            var position = Arena.Center + (side == 1 ? -offset : offset);
            // Blade waiting points are deliberately temporary: enter the lane
            // as soon as the rotating laser clears it, before the cleaves resolve.
            if ((_blades && !inside) || ClearOfOmega(position))
                result.Add(position);
        }
        return result;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.SuperliminalSteel or (uint)AID.OptimizedBlizzard)
            ++NumCasts;
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if (id != 0x1E43 || actor.OID != (uint)OID.BossP5)
            return;
        var pos = actor.Position.Quantized();
        var rot = actor.Rotation;
        var act = WorldState.FutureTime(15.1d);
        _blades = actor.ModelState.ModelState == 4;
        if (_blades)
        {
            AOEs.Add(new(shapes[0], pos, rot + 90f.Degrees(), act));
            AOEs.Add(new(shapes[0], pos, rot - 90f.Degrees(), act));
        }
        else
        {
            AOEs.Add(new(shapes[1], pos, rot, act));
            Show = true; // cross can be shown from the start
        }
    }
}

sealed class P5SigmaNearDistantWorld(BossModule module) : NearDistantWorld(module)
{
    private readonly P5SigmaRearLasers? _lasers = module.FindComponent<P5SigmaRearLasers>();
    private BitMask _dynamisStacks;
    private BitMask _completed;
    private Actor? _initialNearWorld;
    private Actor? _initialDistantWorld;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (slot < 0 || slot >= PartyState.MaxPartySize || _completed[slot] ||
            actor == (_initialNearWorld ?? NearWorld) || actor == (_initialDistantWorld ?? DistantWorld))
            return;
        var text = AssignedSign(slot, actor) switch
        {
            Sign.Attack1 => "숫자 1: 원거리 전이, 오메가 F 반대쪽",
            Sign.Attack2 => "숫자 2: 첫 번째 근거리 전이",
            Sign.Attack3 => "숫자 3: 두 번째 근거리 전이",
            Sign.Bind1 => "속박 1: 오메가 F 기준 왼쪽 레이저 유도",
            Sign.Bind2 => "속박 2: 원거리 전이, 오메가 F 쪽",
            Sign.Bind3 => "속박 3: 오메가 F 기준 오른쪽 레이저 유도",
            _ => null
        };
        if (text != null)
            hints.Add(text, false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        foreach (var p in SafeSpots(pcSlot, pc))
            Arena.ZoneCircleOutline(p, 1f, Colors.Safe);
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        base.OnStatusGain(actor, ref status);
        var slot = Raid.FindSlot(actor.InstanceID);
        if (slot < 0 || slot >= PartyState.MaxPartySize)
            return;
        if (status.ID == (uint)SID.QuickeningDynamis)
            _dynamisStacks[slot] = true;
        else if (status.ID == (uint)SID.HelloNearWorld)
            _initialNearWorld = actor;
        else if (status.ID == (uint)SID.HelloDistantWorld)
            _initialDistantWorld = actor;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        // The base component follows each jump's recipient. Stand positions use
        // the original debuff holders and stop once that player has been hit.
        _initialNearWorld ??= NearWorld;
        _initialDistantWorld ??= DistantWorld;
        base.OnEventCast(caster, spell);
        if (spell.Action.ID is (uint)AID.HelloNearWorld or (uint)AID.HelloNearWorldJump or
            (uint)AID.HelloDistantWorld or (uint)AID.HelloDistantWorldJump)
        {
            var slot = Raid.FindSlot(spell.MainTargetID);
            if (slot >= 0 && slot < PartyState.MaxPartySize)
                _completed.Set(slot);
        }
    }

    private Sign? AssignedSign(int slot, Actor actor)
    {
        var sign = _lasers?.PlayerSign(actor);
        return sign switch
        {
            Sign.Attack1 or Sign.Attack2 or Sign.Attack3 => sign,
            Sign.Bind1 or Sign.Bind2 or Sign.Bind3 when _dynamisStacks[slot] => sign,
            _ => null
        };
    }

    private List<WPos> SafeSpots(int slot, Actor actor)
    {
        if (slot < 0 || slot >= PartyState.MaxPartySize || _completed[slot] ||
            _lasers == null || _lasers.Rotation == default) // StartingDir is relative south; Rotation is +- 9 degrees.
            return [];
        var center = Arena.Center;
        var startdir = _lasers.StartingDir;
        var rot = _lasers.Rotation;
        _initialNearWorld ??= NearWorld;
        _initialDistantWorld ??= DistantWorld;
        if (actor == _initialNearWorld)
        {
            return [center + 19f * (startdir + 10f * rot).ToDirection()];
        }
        else if (actor == _initialDistantWorld)
        {
            var offset = 10f * startdir.ToDirection();
            return [center - offset, center + offset];
        }
        else
        {
            var assigned = AssignedSign(slot, actor) switch
            {
                Sign.Attack1 => center + 19f * startdir.ToDirection(),
                Sign.Attack2 => center + 19f * (startdir + 6f * rot).ToDirection(),
                Sign.Attack3 => center + 19f * (startdir + 4f * rot).ToDirection(),
                // Bind 1/3 stay on Omega F's left/right, regardless of rotation.
                Sign.Bind1 => center - 19f * (startdir + 45f.Degrees()).ToDirection(),
                Sign.Bind2 => center - 19f * startdir.ToDirection(),
                Sign.Bind3 => center - 19f * (startdir - 45f.Degrees()).ToDirection(),
                _ => (WPos?)null
            };
            if (assigned is WPos position)
                return [position];

            var safespots = new List<WPos>
            {
                // Preserve the original candidates when no valid Sigma sign is available.
                center + 19f * startdir.ToDirection(), // first far bait spot
                center + 19f * (startdir + 6f * rot).ToDirection(), // '2' - first near bait spot
                center + 19f * (startdir + 4f * rot).ToDirection() // '3' - second near bait spot
            };
            if (_dynamisStacks[slot])
            {
                safespots.Add(center - 19f * startdir.ToDirection()); // second far bait spot
                safespots.Add(center - 19f * (startdir + 5f * rot).ToDirection()); // first (far) laser bait spot
                safespots.Add(center - 19f * (startdir - 5f * rot).ToDirection()); // second (stay) laser bait spot
            }
            return safespots;
        }
    }
}
