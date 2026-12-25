namespace BossMod.Endwalker.Ultimate.TOP;

// Take a snapshot when a trio starts. Only changes since that point are
// assignments for this trio; an unchanged Delta/Sigma sign is not an order.
sealed class KoreanPlayerSigns
{
    private readonly WaymarkState _waymarks;
    private readonly ulong[] _targets = new ulong[(int)Sign.Count];
    private BitMask _changed;

    public KoreanPlayerSigns(WaymarkState waymarks)
    {
        _waymarks = waymarks;
        for (var i = 0; i < _targets.Length; ++i)
            _targets[i] = waymarks[(Sign)i];
    }

    public void Refresh()
    {
        for (var i = 0; i < _targets.Length; ++i)
        {
            var target = _waymarks[(Sign)i];
            if (target != _targets[i])
            {
                _targets[i] = target;
                _changed[i] = target != 0;
            }
        }
    }

    public Sign? For(Actor actor)
    {
        // Also refresh on draw: the final Sigma guide outlives the rotating laser.
        Refresh();
        if (actor.InstanceID == 0)
            return null;
        Sign? result = null;
        for (var i = 0; i < _targets.Length; ++i)
        {
            if (_changed[i] && _targets[i] == actor.InstanceID)
            {
                if (result != null)
                    return null; // Partial reassignment: keep the fallback candidates.
                result = (Sign)i;
            }
        }
        return result;
    }
}
