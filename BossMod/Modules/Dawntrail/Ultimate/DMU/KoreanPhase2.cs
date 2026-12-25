namespace BossMod.Dawntrail.Ultimate.DMU;

sealed partial class ForsakenShapes
{
    private readonly ForsakenKoreanAssignments korean = new();
    public static bool UseKorean => dmuConfig.KoreanTowers;

    private void UpdateKorean(int[] slots)
    {
        if (!korean.Initialize(slots))
            return;
        pairsLocked = true;
        korean.Advance(currentTowerSet);
        if (currentTowerSet < 1 || currentTowerSet > 8)
            return;

        var group = ForsakenKoreanAssignments.ActiveGroup(currentTowerSet);
        foreach (var pair in pairs)
            pair.role = korean.Group(slots[(int)pair.player1Assignment]) == group ? TowerRole.Taker : TowerRole.Helper;

        var record = korean.Record(currentTowerSet);
        for (var slot = 0; slot < 8; ++slot)
        {
            if (korean.Group(slot) != group)
            {
                var role = korean.Assignment(slot);
                if (role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT or PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2)
                    supportHelpers.Set(slot);
                else
                    dpsHelpers.Set(slot);
            }
            else if (record != null)
            {
                // Round 8 deliberately permits either tower; the player reads their sign.
                if (record.Sides[slot] is ForsakenKoreanAssignments.Side.SW or ForsakenKoreanAssignments.Side.Either)
                    swSoakers.Set(slot);
                if (record.Sides[slot] is ForsakenKoreanAssignments.Side.SE or ForsakenKoreanAssignments.Side.Either)
                    seSoakers.Set(slot);
            }
        }
    }

    public void UpdateKoreanTowerRestrictions(PathOfLight towers, bool odd)
    {
        if (((currentTowerSet & 1) != 0) != odd || towers.Towers.Count != 2)
            return;
        towers.UpdateCurrentTowers();
        var record = korean.Record(currentTowerSet);
        var span = CollectionsMarshal.AsSpan(towers.Towers);
        var party = new BitMask(0xFF);
        for (var i = 0; i < span.Length; ++i)
        {
            // Do not flag everyone as forbidden while a batch of icons is still arriving.
            span[i].ForbiddenSoakers = record == null ? default : party & ~(i == towers.CurrentSW ? swSoakers : seSoakers);
        }
    }

    public void DrawKoreanPositions(int slot, PathOfLight towers, bool odd, uint colour)
    {
        if (slot < 0 || slot >= 8 || currentTowerSet < 1 || currentTowerSet > 8 ||
            ((currentTowerSet & 1) != 0) != odd || towers.Towers.Count != 2)
            return;
        var record = korean.Record(currentTowerSet);
        if (record == null)
            return;
        towers.UpdateCurrentTowers();
        var sw = towers.Towers[towers.CurrentSW].Position;
        var se = towers.Towers[towers.CurrentSE].Position;
        var midpoint = new WPos((sw.X + se.X) * 0.5f, (sw.Z + se.Z) * 0.5f);
        var south = (midpoint - Arena.Center).Normalized();
        var east = south.OrthoL();
        var side = record.Sides[slot];

        if (side != ForsakenKoreanAssignments.Side.None)
        {
            var shape = record.Shapes[slot];
            // Separate ifs are intentional: round 8 draws both candidates.
            if (side is ForsakenKoreanAssignments.Side.SW or ForsakenKoreanAssignments.Side.Either)
                Arena.ZoneCircleOutline(KoreanTowerPosition(Arena.Center, sw, true, odd, shape), odd ? 1.0f : 0.75f, colour, 2.0f);
            if (side is ForsakenKoreanAssignments.Side.SE or ForsakenKoreanAssignments.Side.Either)
                Arena.ZoneCircleOutline(KoreanTowerPosition(Arena.Center, se, false, odd, shape), odd ? 1.0f : 0.75f, colour, 2.0f);
            return;
        }

        var bossPosition = (Module as DMU)?.BossP2()?.Position ?? Arena.Center;
        var position = KoreanHelperPosition(Arena.Center, sw, south, east, bossPosition, korean.Assignment(slot), odd);
        Arena.ZoneCircleOutline(position, odd ? 1.0f : 0.75f, colour, 2.0f);
    }

    internal static WPos KoreanTowerPosition(WPos center, WPos tower, bool sw, bool odd, Shape shape)
    {
        var inward = (center - tower).Normalized();
        if (odd)
            return shape == Shape.Stack ? (sw ? tower : tower + inward * 2.0f + inward.OrthoL() * 0.5f) : tower - inward * 3.8f;
        var offset = inward.OrthoL() * (sw ? 2.0f : -2.0f);
        return shape == Shape.Cone ? tower + inward * 3.0f + offset : tower - inward * 3.0f - offset;
    }

    internal static WPos KoreanHelperPosition(WPos center, WPos sw, WDir south, WDir east, WPos boss, PartyRolesConfig.Assignment role, bool odd)
    {
        if (odd)
        {
            if (role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT)
                return sw + (boss - sw).Normalized().OrthoR() * 4.5f;
            if (role is PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2)
                return sw + (sw - center).Normalized() * 4.5f;
            return center + south * 5.0f + east * 0.5f;
        }
        if (role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT)
            return center + (-south - east).Normalized() * 6.0f;
        if (role is PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2)
            return center + (-south + east).Normalized() * 6.0f;
        return center + east * (role is PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2 ? -10.0f : 10.0f);
    }
}

sealed class ForsakenKoreanAssignments
{
    public enum Side { None, SW, SE, Either }

    public sealed class TowerRecord
    {
        public readonly ForsakenShapes.Shape[] Shapes = new ForsakenShapes.Shape[8];
        public readonly Side[] Sides = new Side[8];
    }

    private static readonly int[] slotsByIndex = [0, 1, 2, 3, 4, 5, 6, 7];
    private readonly List<ForsakenShapes.Shape>[] iconHistory = Utils.GenArray(8, static () => new List<ForsakenShapes.Shape>(4));
    private readonly TowerRecord?[] history = new TowerRecord?[9];
    private readonly int[] groups = new int[8];
    private PartyRolesConfig.Assignment[]? assignments;

    public bool GroupsReady => assignments != null;
    public int Group(int slot) => groups[slot];
    public PartyRolesConfig.Assignment Assignment(int slot) => assignments![slot];
    public TowerRecord? Record(int round) => round >= 1 && round <= 8 ? history[round] : null;
    public static int ActiveGroup(int round) => round is 1 or 2 or 3 or 8 ? 1 : 2;
    private static bool IsSupport(PartyRolesConfig.Assignment role) => role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT or PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2;

    public void ObserveIcon(int slot, ForsakenShapes.Shape shape)
    {
        if (slot >= 0 && slot < 8 && shape != ForsakenShapes.Shape.None && iconHistory[slot].Count < 4)
            iconHistory[slot].Add(shape);
    }

    public bool Initialize(int[] slots)
    {
        if (GroupsReady)
            return true;

        PartyRolesConfig.Assignment[] roles = [PartyRolesConfig.Assignment.MT, PartyRolesConfig.Assignment.OT,
            PartyRolesConfig.Assignment.H1, PartyRolesConfig.Assignment.H2, PartyRolesConfig.Assignment.M1,
            PartyRolesConfig.Assignment.M2, PartyRolesConfig.Assignment.R1, PartyRolesConfig.Assignment.R2];
        var bySlot = new PartyRolesConfig.Assignment[8];
        var seen = new bool[8];
        foreach (var role in roles)
        {
            if ((int)role >= slots.Length)
                return false;
            var slot = slots[(int)role];
            if (slot < 0 || slot >= 8 || seen[slot] || iconHistory[slot].Count == 0)
                return false;
            seen[slot] = true;
            bySlot[slot] = role;
        }

        // The initial support and DPS groups each have one stack and three
        // identical non-stack shapes; the two role groups have opposite shapes.
        var supports = Array.FindAll(slotsByIndex, s => IsSupport(bySlot[s]));
        var dps = Array.FindAll(slotsByIndex, s => !IsSupport(bySlot[s]));
        if (!ValidInitial(supports, out var supportShape) || !ValidInitial(dps, out var dpsShape) || supportShape == dpsShape)
            return false;

        (PartyRolesConfig.Assignment A, PartyRolesConfig.Assignment B)[] pairs = [
            (PartyRolesConfig.Assignment.MT, PartyRolesConfig.Assignment.H1),
            (PartyRolesConfig.Assignment.OT, PartyRolesConfig.Assignment.H2),
            (PartyRolesConfig.Assignment.M1, PartyRolesConfig.Assignment.R1),
            (PartyRolesConfig.Assignment.M2, PartyRolesConfig.Assignment.R2)];
        foreach (var pair in pairs)
        {
            var a = slots[(int)pair.A];
            var b = slots[(int)pair.B];
            groups[a] = groups[b] = iconHistory[a][0] == ForsakenShapes.Shape.Stack || iconHistory[b][0] == ForsakenShapes.Shape.Stack ? 1 : 2;
        }
        assignments = bySlot;
        return true;
    }

    private bool ValidInitial(int[] slots, out ForsakenShapes.Shape nonStack)
    {
        nonStack = ForsakenShapes.Shape.None;
        var stacks = 0;
        foreach (var slot in slots)
        {
            var shape = iconHistory[slot][0];
            if (shape == ForsakenShapes.Shape.Stack)
                ++stacks;
            else if (nonStack == ForsakenShapes.Shape.None)
                nonStack = shape;
            else if (shape != nonStack)
                return false;
        }
        return stacks == 1 && nonStack is ForsakenShapes.Shape.Cone or ForsakenShapes.Shape.Spread;
    }

    public void Advance(int currentRound)
    {
        if (!GroupsReady)
            return;
        for (var round = 1; round <= Math.Min(currentRound, 8); ++round)
        {
            if (history[round] == null && !TryBuild(round))
                break;
        }
    }

    private bool TryBuild(int round)
    {
        var active = Array.FindAll(slotsByIndex, s => groups[s] == ActiveGroup(round));
        // G1: rounds 1,2,3,8 use occurrences 0,1,2,3.
        // G2: rounds 4,5,6,7 use occurrences 0,1,2,3.
        var generation = round <= 3 ? round - 1 : round == 8 ? 3 : round - 4;
        if (Array.Exists(active, s => iconHistory[s].Count <= generation))
            return false;
        var record = new TowerRecord();
        int stackCount = 0, coneCount = 0, spreadCount = 0;
        foreach (var slot in active)
        {
            record.Shapes[slot] = iconHistory[slot][generation];
            switch (record.Shapes[slot])
            {
                case ForsakenShapes.Shape.Stack: ++stackCount; break;
                case ForsakenShapes.Shape.Cone: ++coneCount; break;
                case ForsakenShapes.Shape.Spread: ++spreadCount; break;
            }
        }
        var odd = (round & 1) != 0;
        if (stackCount != (odd ? 2 : 0) || coneCount != (odd ? 1 : 2) || spreadCount != (odd ? 1 : 2))
            return false;

        if (round == 8)
        {
            foreach (var slot in active)
                record.Sides[slot] = Side.Either;
        }
        else if (round == 4)
        {
            foreach (var slot in active)
                record.Sides[slot] = Assignment(slot) is PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2 or PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2 ? Side.SW : Side.SE;
        }
        else if (odd)
        {
            var previous = Record(round - 1);
            if (round != 1 && previous == null)
                return false;
            foreach (var slot in active)
            {
                record.Sides[slot] = record.Shapes[slot] switch
                {
                    ForsakenShapes.Shape.Cone => Side.SW,
                    ForsakenShapes.Shape.Spread => Side.SE,
                    _ => round == 1 ? (IsSupport(Assignment(slot)) ? Side.SW : Side.SE) : previous!.Sides[slot]
                };
            }
            var stacks = Array.FindAll(active, s => record.Shapes[s] == ForsakenShapes.Shape.Stack);
            if (record.Sides[stacks[0]] == record.Sides[stacks[1]])
            {
                if (previous == null)
                    return false;
                var outer = Array.FindAll(stacks, s => previous.Shapes[s] == ForsakenShapes.Shape.Spread);
                if (outer.Length != 1)
                    return false;
                record.Sides[outer[0]] = Opposite(record.Sides[outer[0]]);
            }
        }
        else // rounds 2 and 6: preserve the preceding odd round's sides
        {
            var previous = Record(round - 1);
            if (previous == null)
                return false;
            foreach (var slot in active)
                record.Sides[slot] = previous.Sides[slot];
            var sw = Array.FindAll(active, s => previous.Sides[s] == Side.SW);
            var se = Array.FindAll(active, s => previous.Sides[s] == Side.SE);
            if (sw.Length != 2 || se.Length != 2)
                return false;
            if (record.Shapes[sw[0]] == record.Shapes[sw[1]])
            {
                var outerSW = Array.FindAll(sw, s => previous.Shapes[s] is ForsakenShapes.Shape.Cone or ForsakenShapes.Shape.Spread);
                var outerSE = Array.FindAll(se, s => previous.Shapes[s] is ForsakenShapes.Shape.Cone or ForsakenShapes.Shape.Spread);
                if (outerSW.Length != 1 || outerSE.Length != 1)
                    return false;
                record.Sides[outerSW[0]] = Side.SE;
                record.Sides[outerSE[0]] = Side.SW;
            }
        }

        if (round != 8)
        {
            foreach (var side in new[] { Side.SW, Side.SE })
            {
                var occupants = Array.FindAll(active, s => record.Sides[s] == side);
                if (occupants.Length != 2)
                    return false;
                var expected = odd ? (side == Side.SW ? ForsakenShapes.Shape.Cone : ForsakenShapes.Shape.Spread) : ForsakenShapes.Shape.Cone;
                var other = odd ? ForsakenShapes.Shape.Stack : ForsakenShapes.Shape.Spread;
                if (!Array.Exists(occupants, s => record.Shapes[s] == expected) || !Array.Exists(occupants, s => record.Shapes[s] == other))
                    return false;
            }
        }
        // This object is never edited again after publication.
        history[round] = record;
        return true;
    }

    private static Side Opposite(Side side) => side == Side.SW ? Side.SE : Side.SW;
}

sealed partial class Trine
{
    private readonly List<int> firstWaveSectors = new(3);
    private (float MT, float OT, float Party)? directions;

    // Fixed north is 0 degrees; sectors increase clockwise in 60-degree steps.
    // Only the first three distinct outer positions determine the strategy.
    private void RecordFirstWave(WPos position)
    {
        if (directions != null)
            return;

        var offset = position - Arena.Center;
        if (offset.LengthSq() <= 1f) // The central triangle is not a pattern slot.
            return;

        var degrees = MathF.Atan2(offset.X, -offset.Z) * 180f / MathF.PI;
        var sector = (int)MathF.Round((degrees + 360f) / 60f) % 6;
        if (firstWaveSectors.Contains(sector))
            return;
        firstWaveSectors.Add(sector);
        if (firstWaveSectors.Count != 3)
            return;

        // Three adjacent triangles: the middle triangle defines relative north.
        foreach (var start in firstWaveSectors)
        {
            if (firstWaveSectors.Contains((start + 1) % 6) &&
                firstWaveSectors.Contains((start + 2) % 6))
            {
                var north = ((start + 1) % 6) * 60f;
                directions = (north - 60f, north, north + 60f);
                return;
            }
        }

        // One adjacent pair: its angular midpoint defines relative north.
        foreach (var start in firstWaveSectors)
        {
            var next = (start + 1) % 6;
            if (!firstWaveSectors.Contains(next))
                continue;

            var isolated = firstWaveSectors.Single(s => s != start && s != next);
            var north = start * 60f + 30f;
            directions = (north - 30f, north + 30f, isolated * 60f);
            return;
        }

        // Alternating triangles use the fixed north of the arena.
        directions = firstWaveSectors.Contains(0) ? (240f, 0f, 120f) : (300f, 180f, 60f);
    }

    private void DrawKoreanTrine(int pcSlot)
    {
        // Keep the existing timing: show destinations after the first explosions.
        if (NumCasts < 9 || directions is not { } positions || pcSlot < 0 || pcSlot >= 8)
            return;

        var slots = partyConfig.SlotsPerAssignment(Raid);
        if (slots.Length == 0)
            return;
        var assignment = partyConfig[Raid.Members[pcSlot].ContentId];
        var (degrees, distance) = assignment switch
        {
            PartyRolesConfig.Assignment.MT => (positions.MT, 20f),
            PartyRolesConfig.Assignment.OT => (positions.OT, 16f),
            _ => (positions.Party, 18f)
        };

        var radians = degrees * MathF.PI / 180f;
        var direction = new WDir(MathF.Sin(radians), -MathF.Cos(radians));
        Arena.ZoneCircleOutline(Arena.Center + direction * distance, 1f, Colors.Safe, 2f);
    }
}
