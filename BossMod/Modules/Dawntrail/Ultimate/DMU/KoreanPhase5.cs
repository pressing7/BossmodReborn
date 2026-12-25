namespace BossMod.Dawntrail.Ultimate.DMU;

static class KoreanP5Positions
{
    public static WPos At(WPos center, float degrees, float radius)
    {
        var radians = degrees * (MathF.PI / 180f);
        return center + new WDir(MathF.Sin(radians), -MathF.Cos(radians)) * radius;
    }

    public static WPos? AutoStack(WPos center, Role role) => role switch
    {
        Role.Tank => At(center, 0f, 8f),
        Role.Healer => At(center, 225f, 8f),
        Role.Melee or Role.Ranged => At(center, 135f, 8f),
        _ => null
    };

    public static float OrchestraAngle(PartyRolesConfig.Assignment assignment) => assignment switch
    {
        PartyRolesConfig.Assignment.OT => 22.5f,
        PartyRolesConfig.Assignment.R2 => 67.5f,
        PartyRolesConfig.Assignment.M2 => 112.5f,
        PartyRolesConfig.Assignment.H2 => 157.5f,
        PartyRolesConfig.Assignment.H1 => 202.5f,
        PartyRolesConfig.Assignment.M1 => 247.5f,
        PartyRolesConfig.Assignment.R1 => 292.5f,
        PartyRolesConfig.Assignment.MT => 337.5f,
        _ => float.NaN
    };

    public static WPos? TankDiffusion(WPos center, Actor actor)
    {
        if (actor.FindStatus((uint)SID.SurpriseFlare) != null)
            return At(center, 0f, 19f);
        if (actor.FindStatus((uint)SID.SurpriseHoly) != null)
            return At(center, 0f, 10f);
        return null;
    }
}

sealed partial class MaddeningOrchestra
{
    private bool tankStackResolved;

    private void DrawKoreanOrchestra(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (!active || pcSlot < 0 || pcSlot >= PartyState.MaxPartySize)
            return;

        WPos? position;
        if (pc.Role == Role.Tank && (firstWave || tankStackResolved))
            position = tankStackResolved ? KoreanP5Positions.TankDiffusion(Arena.Center, pc) : KoreanP5Positions.At(Arena.Center, 0f, 10f);
        else if (pc.Role != Role.Tank && NumCasts > 5)
            position = KoreanP5Positions.At(Arena.Center, 180f, 11f);
        else
        {
            if (partyConfig.SlotsPerAssignment(Raid).Length == 0)
                return;
            var angle = KoreanP5Positions.OrchestraAngle(partyConfig[Raid.Members[pcSlot].ContentId]);
            if (float.IsNaN(angle))
                return;
            // Wait for all three first-wave non-tank vulnerabilities to arrive.
            // This prevents briefly sending all six players inward between events.
            var vulnerable = 0;
            foreach (var (slot, player) in Raid.WithSlot(true, true, true))
                if (player.Role != Role.Tank && magicVulnerability[slot] > WorldState.CurrentTime)
                    ++vulnerable;
            var bait = firstWave && vulnerable == 3 && pc.Role != Role.Tank && magicVulnerability[pcSlot] <= WorldState.CurrentTime;
            position = KoreanP5Positions.At(Arena.Center, angle, bait ? 7f : 11f);
        }
        if (position is WPos safe)
            Arena.ZoneCircleOutline(safe, 1f, Colors.Safe, 2f);
    }

    private void AddKoreanOrchestraHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);

        if (active && NumCasts == 5 && !ForbiddenPlayers[slot] && firstWave)
        {
            if (IsBaitTarget(actor))
            {
                hints.Add("Bait!", false);
            }
            else
            {
                hints.Add("Bait!");
            }
        }
    }
}

sealed partial class Celestriad
{
    // Wave history must not change strategy while tower glows and explosions overlap.
    private readonly bool koreanTowers = Service.Config.Get<DMUConfig>().UseKorean;
    private readonly List<List<ulong>> waves = [];
    private readonly List<int> activeWaves = []; // Parallel to Towers.
    private readonly Dictionary<(int wave, ulong actorID), BitMask> assignments = [];
    private readonly HashSet<int> assignedWaves = [];
    private int numGlows;

    private float ClockwiseAngle(Actor actor)
    {
        var offset = actor.Position - Arena.Center;
        var angle = MathF.Atan2(offset.X, -offset.Z);
        return angle < 0f ? angle + 2f * MathF.PI : angle;
    }

    private void RecordKoreanTower(Actor actor)
    {
        var element = actor.OID switch
        {
            (uint)OID.IceTower => Elements.ICE,
            (uint)OID.FireTower => Elements.FIRE,
            (uint)OID.ThunderTower => Elements.THUNDER,
            _ => Elements.NONE
        };
        if (element == Elements.NONE || allTowers.Exists(t => t.actor.InstanceID == actor.InstanceID))
            return;
        allTowers.Add((actor, element));
        if (allTowers.Count != 9)
            return;

        allTowers.Sort((a, b) => ClockwiseAngle(a.actor).CompareTo(ClockwiseAngle(b.actor)));
        // Start at an element boundary, so a group straddling north is not split.
        var start = allTowers.FindIndex(t => t.element != allTowers[8].element);
        if (start < 0)
            return;
        if (start > 0)
        {
            allTowers.AddRange(allTowers.GetRange(0, start));
            allTowers.RemoveRange(0, start);
        }
        towerOrder.Clear();
        for (var i = 0; i < 9; i += 3)
        {
            var elementAtStart = allTowers[i].element;
            if (allTowers[i + 1].element != elementAtStart || allTowers[i + 2].element != elementAtStart || towerOrder.Contains(elementAtStart))
            {
                towerOrder.Clear();
                return;
            }
            towerOrder.Add(elementAtStart);
        }
        UpdateKoreanTowers();
    }

    private void KoreanTowerEvent(Actor actor, uint state)
    {
        if (actor.OID is not ((uint)OID.IceTower) and not ((uint)OID.FireTower) and not ((uint)OID.ThunderTower))
            return;
        if (state == (uint)Animations.TowerGlow)
        {
            var wave = numGlows / 4;
            if (wave >= 3)
                return;
            if (waves.Count == wave)
                waves.Add([]);
            if (waves[wave].Contains(actor.InstanceID))
                return;
            waves[wave].Add(actor.InstanceID);
            ++numGlows;
            activeWaves.Add(wave);
            Towers.Add(new(actor.Position, 3f, 2, 2, forbiddenSoakers: new BitMask(0xFF), activation: WorldState.FutureTime(6.1d), actorID: actor.InstanceID));
            UpdateKoreanTowers();
        }
        else if (state == (uint)Animations.TowerExplosion)
        {
            // Remove the oldest activation of this actor, not a newly glowing tower.
            var index = Towers.FindIndex(t => t.ActorID == actor.InstanceID);
            if (index >= 0)
            {
                ++NumCasts;
                Towers.RemoveAt(index);
                activeWaves.RemoveAt(index);
            }
        }
    }

    private void UpdateKoreanTowers()
    {
        if (towerOrder.Count != 3 || towerOrder.Contains(Elements.NONE) || Array.IndexOf(debuffs, Elements.NONE) >= 0)
            return;
        for (var wave = 0; wave < waves.Count; ++wave)
        {
            if (assignedWaves.Contains(wave) || waves[wave].Count != 4)
                continue;
            // allTowers already follows clockwise order within every element group.
            var lit = allTowers.FindAll(t => waves[wave].Contains(t.actor.InstanceID));
            if (lit.Count != 4)
                continue;
            var elements = new BitMask();
            ulong secondTower = 0;
            foreach (var tower in lit)
            {
                var index = (int)tower.element;
                if (elements[index])
                    secondTower = tower.actor.InstanceID;
                elements.Set(index);
            }
            if (elements.NumSetBits() != 3)
                continue;
            foreach (var tower in lit)
            {
                BitMask forbidden = default;
                for (var slot = 0; slot < debuffs.Length; ++slot)
                {
                    var allowed = debuffs[slot] == Elements.NO_ELEMENT
                        ? tower.actor.InstanceID == secondTower
                        : tower.actor.InstanceID != secondTower && tower.element == towerOrder[(towerOrder.IndexOf(debuffs[slot]) + wave + 1) % 3];
                    if (!allowed)
                        forbidden.Set(slot);
                }
                assignments[(wave, tower.actor.InstanceID)] = forbidden;
            }
            assignedWaves.Add(wave);
        }
        for (var i = 0; i < Towers.Count; ++i)
        {
            var tower = Towers[i];
            if (assignments.TryGetValue((activeWaves[i], tower.ActorID), out var forbidden))
            {
                tower.ForbiddenSoakers = forbidden;
                Towers[i] = tower;
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (!koreanTowers || pcSlot < 0 || pcSlot >= PartyState.MaxPartySize || activeWaves.Count == 0)
            return;
        var wave = activeWaves[0]; // Activations are appended in wave order.
        for (var i = 0; i < Towers.Count; ++i)
            if (activeWaves[i] == wave && !Towers[i].ForbiddenSoakers[pcSlot])
                Arena.ZoneCircleOutline(Towers[i].Position, 1f, Colors.Safe, 2f);
    }
}

sealed partial class P5ForsakenBait
{
    private readonly HashSet<(ulong caster, DateTime finish)> seenCasts = [];
    private int step;
    private bool started;
    private bool finished;

    private void DrawKoreanBait(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (finished)
            return;
        // Suppress early guidance if this component is activated before the last auto attack finishes.
        var forces = Module.FindComponent<FellForces>();
        if (!started && forces != null && forces.active && forces.NumCasts < forces.expectedCasts)
            return;
        // SW -> NW -> NE -> SE -> SW; every point is 11 yalms from the center.
        Arena.ZoneCircleOutline(KoreanP5Positions.At(Arena.Center, 225f + step * 90f, 11f), 1f, Colors.Safe, 2f);
    }
}
