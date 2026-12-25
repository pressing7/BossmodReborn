namespace BossMod.Dawntrail.Criterion.C01AMT.C011DaryaTheSeaMaid;

sealed class SeaShackles(BossModule module) : Components.StretchTetherDuo(module, minimumDistance: 16f, activationDelay: 28d, tetherIDBad: (uint)TetherID.Far, tetherIDGood: (uint)TetherID.Safe)
{
    public bool Active => CurrentBaits.Count != 0;
    private bool _placing = true;
    private (BitMask Players, int Waymark) _correction;
    private DateTime _showAt;
    private readonly Dictionary<ulong, int> _startingCorners = [];
    private BitMask _cracked;

    public override void Update()
    {
        base.Update();
        var next = _placing && CurrentBaits.Count >= 2 ? CheckSides() : default;
        if (next != _correction)
        {
            _correction = next;
            // Let people pass through a side without flashing a swap. Clear old hints immediately.
            _showAt = WorldState.FutureTime(0.5d);
        }
    }

    public override void OnActorEAnim(Actor actor, uint state)
    {
        if (state != (uint)STATE.FirstState || actor.OID != (uint)OID.BlueSphere)
        {
            return;
        }
        if (_placing)
        {
            // Remember the chosen side before anyone starts moving to an intact orb.
            foreach (var player in Raid.WithoutSlot(false, true, true))
            {
                var start = Corner(player);
                if (start is 2 or 4)
                {
                    _startingCorners[player.InstanceID] = start;
                }
            }
            _placing = false;
        }
        var corner = Corner(actor);
        if (corner != 0)
        {
            _cracked.Set(corner);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.AquaBall1)
        {
            _placing = false; // Also stop if the first crack wasn't recorded.
            _startingCorners.Clear();
        }
    }

    private int Corner(Actor actor)
    {
        var offset = actor.Position - Arena.Center;
        return (offset.X, offset.Z) switch
        {
            (< -1f, < -1f) => 1,
            (> 1f, < -1f) => 2,
            (> 1f, > 1f) => 3,
            (< -1f, > 1f) => 4,
            _ => 0
        };
    }

    private WPos? UncrackedOrb(Actor player)
    {
        if (_cracked.NumSetBits() != 2 || player.IsDeadOrDestroyed || !_startingCorners.TryGetValue(player.InstanceID, out var corner))
        {
            return null;
        }
        if (_cracked[corner])
        {
            // Prefer clockwise when both neighboring orbs are intact (2 and 4 cracked).
            var clockwise = corner % 4 + 1;
            corner = _cracked[clockwise] ? corner - 1 : clockwise;
        }
        foreach (var orb in Module.Enemies((uint)OID.BlueSphere))
        {
            if (!orb.IsDestroyed && Corner(orb) == corner)
            {
                return orb.Position;
            }
        }
        return null;
    }

    // The two spreads must be on opposite sides. Either orientation is valid.
    private (BitMask Players, int Waymark) CheckSides()
    {
        BitMask all = default, atTwo = default, spreads = default, group = default;
        foreach (var bait in CurrentBaits)
        {
            var a = bait.Source;
            var b = bait.Target;
            var left = Raid.FindSlot(a.InstanceID);
            var right = Raid.FindSlot(b.InstanceID);
            if (left < 0 || right < 0 || left == right || a.IsDeadOrDestroyed || b.IsDeadOrDestroyed)
            {
                return default;
            }
            if (all[left] && all[right])
            {
                continue; // Both directions of the same tether.
            }
            if (all[left] || all[right] || !TrySide(a, out var aTwo) || !TrySide(b, out var bTwo))
            {
                return default;
            }

            var aSpread = a.FindStatus(SID.HydrobulletTarget) != null;
            var bSpread = b.FindStatus(SID.HydrobulletTarget) != null;
            // The status names describe the unsafe distance, not the required one.
            var together = a.FindStatus(SID.FarShoreShackles) != null || b.FindStatus(SID.FarShoreShackles) != null;
            var apart = a.FindStatus(SID.NearShoreShackles) != null || b.FindStatus(SID.NearShoreShackles) != null;
            if (aSpread == bSpread || together == apart)
            {
                return default;
            }

            var first = all.None();
            all.Set(left);
            all.Set(right);
            atTwo[left] = aTwo;
            atTwo[right] = bTwo;
            spreads.Set(aSpread ? left : right);
            group[aSpread ? left : right] = first;
            group[aSpread ? right : left] = first == together;
        }
        if (all.NumSetBits() != 4)
        {
            return default;
        }
        var wrong = group ^ atTwo;
        if (wrong.NumSetBits() == 3)
        {
            wrong ^= all;
        }
        if (wrong.NumSetBits() == 1)
        {
            return (wrong, (wrong & atTwo).Any() ? 4 : 2);
        }
        // No unique swap: warn overlapping spreads, but don't send both to the other side.
        return (spreads & atTwo).NumSetBits() == 1 ? default : (spreads, 0);
    }

    private bool TrySide(Actor actor, out bool atTwo)
    {
        var corner = Corner(actor);
        atTwo = corner == 2;
        return corner is 2 or 4;
    }

    private bool ShowCorrection(int slot) => _placing && _correction.Players[slot] && WorldState.CurrentTime >= _showAt;

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (!IsShackle(tether.ID) || WorldState.Actors.Find(tether.Target) is not Actor partner || Raid.FindSlot(source.InstanceID) < 0 || Raid.FindSlot(partner.InstanceID) < 0)
        {
            return;
        }

        var activation = default(DateTime);
        var count = ActivationDelayOnActor.Count;
        for (var i = 0; i < count; ++i)
        {
            if (ActivationDelayOnActor[i].Item1 == source)
            {
                activation = ActivationDelayOnActor[i].Item2;
                break;
            }
        }
        if (activation == default)
        {
            activation = WorldState.FutureTime(ActivationDelay);
            ActivationDelayOnActor.Add((source, activation));
        }

        CurrentBaits.Add(new(partner, source, Shape ?? new AOEShapeCircle(default), activation));
        TetherOnActor.Add((source, tether.ID));
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (!IsShackle(tether.ID))
        {
            return;
        }
        var partnerID = tether.Target;
        for (var i = CurrentBaits.Count - 1; i >= 0; --i)
        {
            var b = CurrentBaits[i];
            if (b.Target == source && b.Source.InstanceID == partnerID)
            {
                CurrentBaits.RemoveAt(i);
            }
        }
        var tetherID = tether.ID;
        for (var i = TetherOnActor.Count - 1; i >= 0; --i)
        {
            var t = TetherOnActor[i];
            if (t.Item1 == source && t.Item2 == tetherID)
            {
                TetherOnActor.RemoveAt(i);
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (UncrackedOrb(pc) is WPos orb)
        {
            Arena.ZoneCircleOutline(orb, 0.7f, Colors.Safe, 2f);
        }
        if (CurrentBaits.Count <= 1)
        {
            return;
        }
        base.DrawArenaForeground(pcSlot, pc);
        if (FindBait(pc, out var partner, out var tetherID))
        {
            Arena.AddLine(pc.Position, partner.Position, tetherID == (uint)TetherID.Safe ? Colors.Safe : Colors.Danger);
            if (ShowCorrection(pcSlot) && _correction.Waymark != 0)
            {
                var direction = _correction.Waymark == 2 ? new WDir(8f, -8f) : new WDir(-8f, 8f);
                Arena.ZoneCircleOutline(Arena.Center + direction, 0.7f, Colors.Safe, 2f);
            }
        }
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor)
    {
        if (CurrentBaits.Count <= 1)
        {
            return PlayerPriority.Irrelevant;
        }
        if (player == pc)
        {
            return PlayerPriority.Normal;
        }
        return FindBait(pc, out var partner, out _) && partner == player ? PlayerPriority.Interesting : PlayerPriority.Irrelevant;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (CurrentBaits.Count <= 1 || !FindBait(actor, out var partner, out var tetherID))
        {
            return;
        }
        if (ShowCorrection(slot))
        {
            hints.Add(_correction.Waymark switch
            {
                2 => "물 사슬: 2번 쪽으로 이동!",
                4 => "물 사슬: 4번 쪽으로 이동!",
                _ => "산개 대상이 같은 쪽! 2번과 4번에 한 명씩"
            });
            return;
        }
        if (_correction.Waymark != 0 && ShowCorrection(Raid.FindSlot(partner.InstanceID)))
        {
            return; // The other end is already being told to cross.
        }
        switch (tetherID)
        {
            case (uint)TetherID.Far:
                hints.Add("Move closer to tether partner!");
                break;
            case (uint)TetherID.Near:
                hints.Add("Move away from tether partner!");
                break;
        }
    }

    private static bool IsShackle(uint tetherID) => tetherID is (uint)TetherID.Safe or (uint)TetherID.Far or (uint)TetherID.Near;

    private bool FindBait(Actor actor, out Actor partner, out uint tetherID)
    {
        var count = CurrentBaits.Count;
        for (var i = 0; i < count; ++i)
        {
            var b = CurrentBaits[i];
            if (b.Source == actor || b.Target == actor)
            {
                partner = b.Target == actor ? b.Source : b.Target;
                tetherID = default;
                var tethers = TetherOnActor.Count;
                for (var j = 0; j < tethers; ++j)
                {
                    var t = TetherOnActor[j];
                    if (t.Item1 == b.Target || t.Item1 == b.Source)
                    {
                        tetherID = t.Item2;
                        break;
                    }
                }
                return true;
            }
        }
        partner = actor;
        tetherID = default;
        return false;
    }
}

// One marked player per side. Mixed tethers can put one player on one side and three on the other.
sealed class HydrobulletStack(BossModule module) : Components.UniformStackSpread(module, 15f, default, 1, 3)
{
    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.HydrobulletTarget)
        {
            AddStack(actor, status.ExpireAt);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Hydrobullet2)
        {
            Stacks.Clear();
        }
    }
}
