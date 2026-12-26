namespace BossMod.Dawntrail.Criterion.C01AMT.C012LoneSwordmaster;

sealed class SteelsbreathRelease(BossModule module) : Components.RaidwideCasts(module, [(uint)AID.SteelsbreathReleaseCast, (uint)AID.SteelsbreathReleaseLavaCast]);
sealed class LashOfLight(BossModule module) : Components.SimpleAOEs(module, (uint)AID.LashOfLight, new AOEShapeCone(40f, 45f.Degrees()), 2);
sealed class EchoingHush(BossModule module) : Components.SimpleAOEs(module, (uint)AID.EchoingHush, 8f);
sealed class EchoingEight(BossModule module) : Components.SimpleAOEs(module, (uint)AID.EchoingEightAOE, new AOEShapeCross(40f, 4f));
sealed class EchoingOrbit(BossModule module) : Components.SimpleAOEs(module, (uint)AID.EchoingOrbitAOE, new AOEShapeDonut(8f, 60f));
sealed class MawOfTheWolf(BossModule module) : Components.SimpleAOEs(module, (uint)AID.MawOfTheWolf, new AOEShapeRect(80f, 40f));
sealed class PlummetProximity(BossModule module) : Components.ProximityAOEs(module, (uint)AID.PlummetMeteor, 30f);
sealed class SteelsbreathBonds(BossModule module) : Components.Chains(module, (uint)TetherID.Chains, chainLength: 30f);
sealed class ResoundingSilencePuddle(BossModule module) : Components.VoidzoneAtCastTarget(module, 8f, (uint)AID.ResoundingSilenceSpread, static m => EventObjects.Active(m, (uint)OID.ResoundingSilencePuddle), 2d);
sealed class RockPuddle(BossModule module) : Components.Voidzone(module, 2.5f, static m => EventObjects.Active(m, (uint)OID.RockPuddle));

static class EventObjects
{
    public static Actor[] Active(BossModule module, uint oid)
    {
        var enemies = module.Enemies(oid);
        var count = enemies.Count;
        if (count == 0)
        {
            return [];
        }
        var result = new Actor[count];
        var index = 0;
        for (var i = 0; i < count; ++i)
        {
            var z = enemies[i];
            if (z.EventState != 7)
            {
                result[index++] = z;
            }
        }
        return index == count ? result : result[..index];
    }
}

sealed class WaitingWounds : Components.SimpleAOEs
{
    public WaitingWounds(BossModule module) : base(module, (uint)AID.WaitingWounds, 10f, 6)
    {
        MaxDangerColor = 3;
    }
}

sealed class FromHeaven(BossModule module) : Components.UniformStackSpread(module, 5f, 5f, 2, 2)
{
    private Actor? _target;
    private int _count;
    private BitMask _forbidden;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.NearToHeavenOneCast:
            case (uint)AID.FarFromHeavenOneCast:
                _count = 1;
                Init();
                break;
            case (uint)AID.NearToHeavenTwoCast:
            case (uint)AID.FarFromHeavenTwoCast:
                _count = 2;
                Init();
                break;
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        switch (iconID)
        {
            case (uint)IconID.Prey:
                _target = actor;
                Init();
                break;
            case (uint)IconID.FromHeaven1:
            case (uint)IconID.FromHeaven2:
                var slot = Raid.FindSlot(actor.InstanceID);
                if (slot >= 0)
                {
                    _forbidden.Set(slot);
                    Init();
                }
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.NearToHeavenOne or (uint)AID.NearToHeavenTwo or (uint)AID.FarFromHeavenOne or (uint)AID.FarFromHeavenTwo)
        {
            Stacks.Clear();
            Spreads.Clear();
        }
    }

    private void Init()
    {
        if (Active || _count == 0 || _target == null || _forbidden.NumSetBits() < 2)
        {
            return;
        }
        var activation = WorldState.FutureTime(5.2d);
        if (_count == 1)
        {
            AddSpread(_target, activation);
        }
        else
        {
            AddStack(_target, activation, _forbidden);
        }
    }
}

sealed class HeavensConfluence(BossModule module) : Components.GenericBaitAway(module, centerAtTarget: true)
{
    public bool ShowPositions;
    private readonly ResoundingSilencePuddle? _fire = module.FindComponent<ResoundingSilencePuddle>();
    private WPos? _preySpot = module.Arena.Center + EchoesBait.North;
    private WPos? _circleSpot = module.Arena.Center + new WDir(0f, 3f);
    private bool _centerSafe = true;
    private static readonly AOEShapeDonut _donut = new(8f, 60f);
    private static readonly AOEShapeCircle _circle = new(8f);
    private Actor? _first;
    private Actor? _second;
    private bool _orderKnown;
    private bool _nearFirst;
    private bool _initialized;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.FarFromHeavenOneCast:
            case (uint)AID.FarFromHeavenTwoCast:
                _orderKnown = true;
                _nearFirst = false;
                Init();
                break;
            case (uint)AID.NearToHeavenOneCast:
            case (uint)AID.NearToHeavenTwoCast:
                _orderKnown = true;
                _nearFirst = true;
                Init();
                break;
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        switch (iconID)
        {
            case (uint)IconID.FromHeaven1:
                _first = actor;
                Init();
                break;
            case (uint)IconID.FromHeaven2:
                _second = actor;
                Init();
                break;
        }
    }

    // Only the third From Heaven overlaps Silent Heat. Resolve once per frame for the whole party
    // until the first hit, then keep the numbered players in place for the second hit.
    public override void Update()
    {
        base.Update();
        if (_fire == null || !_initialized || NumCasts != 0 || _first == null)
        {
            return;
        }

        var fire = _fire.ActiveAOEs(Raid.FindSlot(_first.InstanceID), _first);
        var north = EchoesBait.North;
        _preySpot = OpenSpot(Waymark.A, north, fire) ?? OpenSpot(Waymark.D, north.OrthoL(), fire) ?? OpenSpot(Waymark.C, -north, fire);
        _centerSafe = ClearOfFire(Arena.Center, fire);
        _circleSpot = null;
        if (_preySpot is WPos prey)
        {
            var opposite = Arena.Center - (prey - Arena.Center).Normalized() * 3f;
            if (ClearOfFire(opposite, fire))
            {
                _circleSpot = opposite;
            }
        }
    }

    private WPos? OpenSpot(Waymark mark, WDir fallback, ReadOnlySpan<Components.GenericAOEs.AOEInstance> fire)
    {
        // WaymarkState supplies positions, not marker sizes. Use a one-yalm footprint.
        const float radius = 1f;
        var center = Arena.Center + fallback;
        if (WorldState.Waymarks[mark] is { } pos && new WPos(pos).InCircle(center, radius))
        {
            center = new WPos(pos);
        }
        if (ClearOfFire(center, fire))
        {
            return center;
        }

        // A covered center does not mean the whole mark is covered. Subtract all fire arcs.
        var rim = new ArcList(center, radius);
        foreach (ref readonly var puddle in fire)
        {
            if (puddle.Shape is not AOEShapeCircle circle)
            {
                continue;
            }
            if (center.InCircle(puddle.Origin, circle.Radius - radius))
            {
                return null;
            }
            rim.ForbidCircle(puddle.Origin, circle.Radius);
        }
        if (!center.InCircle(Arena.Center, _donut.InnerRadius - radius))
        {
            rim.ForbidInverseCircle(Arena.Center, _donut.InnerRadius);
        }

        WPos? best = null;
        var widest = 0f;
        foreach (var (start, end) in rim.Allowed(default))
        {
            var width = (end - start).Rad;
            var spot = center + ((start + end) * 0.5f).ToDirection() * radius;
            if (width > widest && ClearOfFire(spot, fire) && spot.InCircle(Arena.Center, _donut.InnerRadius))
            {
                widest = width;
                best = spot;
            }
        }
        return best;
    }

    private static bool ClearOfFire(WPos spot, ReadOnlySpan<Components.GenericAOEs.AOEInstance> fire)
    {
        foreach (ref readonly var puddle in fire)
        {
            if (puddle.Check(spot))
            {
                return false;
            }
        }
        return true;
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        base.DrawArenaBackground(pcSlot, pc);
        if (CurrentBaits.Count != 0)
        {
            ref var b = ref CurrentBaits.Ref(0);
            if (b.Target == pc && b.Shape == _donut)
            {
                _donut.Draw(Arena, pc.Position, default, Colors.AOE);
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (!ShowPositions || CurrentBaits.Count == 0 || pc.IsDead)
        {
            return;
        }

        // Keep both numbered players in place even after the first bait is removed.
        WPos? spot = _centerSafe ? Arena.Center : null;
        if (pc == _first || pc == _second)
        {
            if (pc == (_nearFirst ? _first : _second))
            {
                spot = _circleSpot;
            }
        }
        else
        {
            if (Module.FindComponent<FromHeaven>() is not { Active: true } fromHeaven)
            {
                return;
            }
            // Only two swords send the unmarked player to the same spot as Prey.
            if (fromHeaven.Stacks.Count != 0 || fromHeaven.IsSpreadTarget(pc))
            {
                spot = _preySpot;
            }
        }
        if (spot is WPos safe)
        {
            Arena.ZoneCircleOutline(safe, 0.7f, Colors.Safe, 2f);
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!EnableHints || CurrentBaits.Count == 0)
        {
            return;
        }
        ref var next = ref CurrentBaits.Ref(0);
        if (next.Target == actor)
        {
            if (PlayersClippedBy(ref next).Count != 0)
            {
                hints.Add(BaitAwayHint);
            }
        }
        else if (IsClippedBy(actor, ref next))
        {
            hints.Add("GTFO from baited aoe!");
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.HeavensConfluenceDonut or (uint)AID.HeavensConfluenceCircle)
        {
            ++NumCasts;
            if (CurrentBaits.Count != 0)
            {
                CurrentBaits.RemoveAt(0);
            }
        }
    }

    private void Init()
    {
        if (_initialized || !_orderKnown || _first == null || _second == null)
        {
            return;
        }
        var source = Module.PrimaryActor;
        CurrentBaits.Add(new(source, _first, _nearFirst ? _circle : _donut, WorldState.FutureTime(5.2d)));
        CurrentBaits.Add(new(source, _second, _nearFirst ? _donut : _circle, WorldState.FutureTime(7.3d)));
        _initialized = true;
    }
}

sealed class LavaRect(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeRect _rect = new(10f, 10f);
    private static readonly ArenaBoundsSquare _defaultBounds = new(20f);
    private static readonly WPos _center = new(170f, -815f);
    private static readonly ArenaBoundsCustom _lavaBounds = new(
    [
        new Rectangle(_center + new WDir(10f, -5f), 10f, 5f),
        new Rectangle(_center + new WDir(-10f, 5f), 10f, 5f),
        new Rectangle(_center + new WDir(-5f, -10f), 5f, 10f),
        new Rectangle(_center + new WDir(5f, 10f), 5f, 10f)
    ]);
    private readonly List<AOEInstance> _aoes = [];

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => CollectionsMarshal.AsSpan(_aoes);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.SteelsbreathReleaseLavaCast && _aoes.Count == 0)
        {
            var activation = Module.CastFinishAt(spell);
            _aoes.Add(new(_rect, _center + new WDir(10f, -10f), 180f.Degrees(), activation));
            _aoes.Add(new(_rect, _center + new WDir(10f, 10f), 90f.Degrees(), activation));
            _aoes.Add(new(_rect, _center + new WDir(-10f, 10f), default, activation));
            _aoes.Add(new(_rect, _center + new WDir(-10f, -10f), -90f.Degrees(), activation));
        }
    }

    public override void OnActorEAnim(Actor actor, uint state)
    {
        if (actor.OID != (uint)OID.LavaArena)
        {
            return;
        }
        if (state == 0x00010002u)
        {
            _aoes.Clear();
            Arena.Bounds = _lavaBounds;
            Arena.Center = _lavaBounds.Center;
        }
        else if (state == 0x00040008u)
        {
            _aoes.Clear();
            Arena.Bounds = _defaultBounds;
            Arena.Center = _center;
        }
    }
}

sealed class EchoesBait(BossModule module) : BossComponent(module)
{
    internal static readonly WDir North = new(0f, -7f); // A
    private DateTime _activation;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.EchoingEightCast:
            case (uint)AID.EchoingOrbitCast:
                _activation = Module.CastFinishAt(spell);
                break;
            case (uint)AID.EchoingHush:
                _activation = default;
                break;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_activation != default)
        {
            hints.AddForbiddenZone(new SDInvertedCircle(Arena.Center + North, 1f), _activation);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_activation != default)
        {
            Arena.ZoneCircleOutline(pc.Position, 8f, Colors.Danger);
            if (!pc.IsDead)
            {
                Arena.ZoneCircleOutline(Arena.Center + North, 0.7f, Colors.Safe, 2f);
            }
        }
    }
}

sealed class EchoPredict(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeDonut _donut = new(8f, 60f);
    private static readonly AOEShapeCross _cross = new(40f, 4f);
    private readonly List<AOEInstance> _predicted = [];
    private AOEShape? _next;
    private Components.SimpleAOEs? _actual;
    private bool _draw;

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => _draw ? CollectionsMarshal.AsSpan(_predicted) : [];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        ReadOnlySpan<AOEInstance> aoes = _actual != null ? _actual.ActiveCasters : CollectionsMarshal.AsSpan(_predicted);
        if (pc.IsDead || NumCasts != 0 || aoes.IsEmpty)
        {
            return;
        }

        // Wait at D until the circles resolve, then return to A or take the gap west of C.
        var offset = !_draw ? new WDir(-7f, 0f) : aoes[0].Shape is AOEShapeCross ? new WDir(-6f, 7f) : EchoesBait.North;
        var spot = Arena.Center + offset;
        foreach (ref readonly var aoe in aoes)
        {
            if (_draw ? aoe.Check(spot) : spot.InCircle(aoe.Origin, 8f))
            {
                return;
            }
        }
        Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe, 2f);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.EchoingEightCast:
                _next = _cross;
                break;
            case (uint)AID.EchoingOrbitCast:
                _next = _donut;
                break;
            case (uint)AID.EchoingEightAOE:
            case (uint)AID.EchoingOrbitAOE:
                _actual = spell.Action.ID == (uint)AID.EchoingEightAOE ? Module.FindComponent<EchoingEight>() : Module.FindComponent<EchoingOrbit>();
                _predicted.Clear();
                _next = null;
                break;
            case (uint)AID.EchoingHush:
                if (_next != null)
                {
                    var activation = Module.CastFinishAt(spell, 3d);
                    var pos = spell.LocXZ;
                    _predicted.Add(new(_next, pos, default, activation));
                    if (_next == _cross)
                    {
                        _predicted.Add(new(_next, pos, 45f.Degrees(), activation));
                    }
                }
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.EchoingHush:
                _draw = true;
                break;
            case (uint)AID.EchoingEightAOE:
            case (uint)AID.EchoingOrbitAOE:
                ++NumCasts;
                break;
        }
    }
}

static class SwordmasterCorners
{
    public static Role AssignedRole(PartyState raid, Role[] roles, int slot)
    {
        var role = roles[slot];
        if (role is Role.Melee or Role.Ranged && Array.IndexOf(roles, role) != Array.LastIndexOf(roles, role))
        {
            // For two melee or two ranged use the assigned DPS number, never party list order.
            role = Service.Config.Get<PartyRolesConfig>()[raid.Members[slot].ContentId] switch
            {
                PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.R1 => Role.Melee,
                PartyRolesConfig.Assignment.M2 or PartyRolesConfig.Assignment.R2 => Role.Ranged,
                _ => Role.None
            };
        }
        return role;
    }

    public static WPos Spot(WorldState ws, Waymark mark, WPos fallback)
        => ws.Waymarks[mark] is { } pos && new WPos(pos).InCircle(fallback, 3f) ? new WPos(pos) : fallback;
}

sealed class ResoundingSilence(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Spread, (uint)AID.ResoundingSilenceSpread, 8f, 5d)
{
    private Role[]? _roles;

    // Only Silent Eight uses the numbered corners, not the later lava spreads.
    public void AssignCorners() => _roles = Service.Config.Get<PartyRolesConfig>().EffectiveRolePerSlot(Raid);

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (_roles == null || (uint)pcSlot >= _roles.Length || pc.IsDead || NumFinishedSpreads != 0 || !IsSpreadTarget(pc))
        {
            return;
        }

        var role = SwordmasterCorners.AssignedRole(Raid, _roles, pcSlot);
        var (mark, offset) = role switch
        {
            Role.Tank => (Waymark.N1, new WDir(-13f, -13f)),
            Role.Melee => (Waymark.N2, new WDir(13f, -13f)),
            Role.Ranged => (Waymark.N3, new WDir(13f, 13f)),
            Role.Healer => (Waymark.N4, new WDir(-13f, 13f)),
            _ => (Waymark.Count, default)
        };
        if (mark != Waymark.Count)
        {
            var spot = SwordmasterCorners.Spot(WorldState, mark, Arena.Center + offset);
            Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe, 2f);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (IsSpreadTarget(actor))
        {
            hints.ForbidDashes = true;
        }
    }
}

sealed class FangsOfTheUnderworld(BossModule module) : Components.LineStack(module, aidMarker: default, (uint)AID.FangsOfTheUnderworldStack, 5.2d, 60f, 5f, 2, 4, 3, false, (uint)IconID.Fangs)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == AidResolve && ++NumCasts >= 3)
        {
            CurrentBaits.Clear();
        }
    }
}

sealed class Plummet(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _tiny = new(3f), _small = new(5f), _large = new(10f);
    private readonly List<AOEInstance> _aoes = [];

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => CollectionsMarshal.AsSpan(_aoes);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        var shape = spell.Action.ID switch
        {
            (uint)AID.PlummetTiny => _tiny,
            (uint)AID.PlummetSmall => _small,
            (uint)AID.PlummetLarge => _large,
            _ => null
        };
        if (shape != null)
        {
            _aoes.Add(new(shape, spell.LocXZ, default, Module.CastFinishAt(spell), actorID: caster.InstanceID));
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.PlummetTiny or (uint)AID.PlummetSmall or (uint)AID.PlummetLarge)
        {
            ++NumCasts;
            var id = caster.InstanceID;
            for (var i = _aoes.Count - 1; i >= 0; --i)
            {
                if (_aoes[i].ActorID == id)
                {
                    _aoes.RemoveAt(i);
                    break;
                }
            }
        }
    }
}

sealed class SilentEightRock(BossModule module) : BossComponent(module)
{
    public const float RockRadius = 1.8f;
    private static readonly AOEShapeCross _cross = new(40f, 4f);
    private static readonly AOEShapeCross _crossExpanded = new(40f, 4f + RockRadius);
    private static readonly Angle _a45 = 45f.Degrees();
    private readonly List<Actor> _rocks = module.Enemies((uint)OID.Rock);
    private readonly Role[] _roles = Service.Config.Get<PartyRolesConfig>().EffectiveRolePerSlot(module.Raid);
    private bool? _swap;
    private bool _baited;
    private DateTime _activation;

    public bool RocksTargetable => _rocks.Exists(static rock => rock.IsTargetable);

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID != (uint)TetherID.Chains || _swap != null)
        {
            return;
        }
        var a = Raid.FindSlot(source.InstanceID);
        var b = Raid.FindSlot(tether.Target);
        if ((uint)a >= _roles.Length || (uint)b >= _roles.Length || a == b || _roles[a] == Role.None || _roles[b] == Role.None)
        {
            return;
        }
        // Either pair determines both groups. Keep the assignment after the chains break.
        _swap = (_roles[a] is Role.Tank or Role.Healer) == (_roles[b] is Role.Tank or Role.Healer);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.EchoingEightCast:
                _activation = Module.CastFinishAt(spell);
                break;
            case (uint)AID.EchoingHush:
                _baited = true;
                _activation = default;
                break;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!_baited && !pc.IsDead && (uint)pcSlot < _roles.Length && Spot(pcSlot) is WPos spot)
        {
            Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe, 2f);
        }
        if (_activation == default || pc.OID != default)
        {
            return;
        }
        _cross.Outline(Arena, pc.Position, default, Colors.Danger);
        _cross.Outline(Arena, pc.Position, _a45, Colors.Danger);

        var count = _rocks.Count;
        for (var i = 0; i < count; ++i)
        {
            Arena.ZoneCircleOutline(_rocks[i].Position, RockRadius, Colors.Object);
        }
    }

    private WPos? Spot(int slot)
    {
        var role = _roles[slot];
        if (role == Role.None)
        {
            return null;
        }
        var north = role is Role.Tank or Role.Healer;
        if (_swap == null)
        {
            return Arena.Center + EchoesBait.North * (north ? 0.5f : -0.5f);
        }
        if (_swap.Value)
        {
            role = SwordmasterCorners.AssignedRole(Raid, _roles, slot);
            if (role == Role.None)
            {
                return null;
            }
            north = role is Role.Healer or Role.Melee;
        }

        // The two rocks occupy one diagonal. Use the vacant corner in our half.
        foreach (var rock in _rocks)
        {
            var offset = rock.Position - Arena.Center;
            if (rock.IsDeadOrDestroyed || offset.X == 0f || offset.Z == 0f || (offset.Z < 0f) != north)
            {
                continue;
            }
            var east = offset.X < 0f;
            var mark = north ? (east ? Waymark.N2 : Waymark.N1) : (east ? Waymark.N3 : Waymark.N4);
            var fallback = Arena.Center + new WDir(east ? 13f : -13f, north ? -13f : 13f);
            var spot = SwordmasterCorners.Spot(WorldState, mark, fallback);
            if (HitsRock(spot))
            {
                return HitsRock(fallback) ? null : fallback;
            }
            return spot;
        }
        return null;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_activation == default || actor.OID != default)
        {
            return;
        }
        var count = _rocks.Count;
        for (var i = 0; i < count; ++i)
        {
            var pos = _rocks[i].Position;
            hints.AddForbiddenZone(_crossExpanded, pos, default, _activation);
            hints.AddForbiddenZone(_crossExpanded, pos, _a45, _activation);
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_activation == default || actor.OID != default)
        {
            return;
        }
        if (HitsRock(actor.Position))
        {
            hints.Add("Bait away from rocks!");
        }
    }

    private bool HitsRock(WPos pos)
    {
        foreach (var rock in _rocks)
        {
            if (_crossExpanded.Check(pos, rock.Position, default) || _crossExpanded.Check(pos, rock.Position, _a45))
            {
                return true;
            }
        }
        return false;
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, PrimaryActorOID = (uint)OID.LoneSwordmaster, Contributors = "LTS", Category = BossModuleInfo.Category.VariantCriterion, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 1079u, NameID = 14323u, PlanLevel = 100)]
public sealed class C012LoneSwordmaster(WorldState ws, Actor primary) : BossModule(ws, primary, new(170f, -815f), new ArenaBoundsSquare(20f));
