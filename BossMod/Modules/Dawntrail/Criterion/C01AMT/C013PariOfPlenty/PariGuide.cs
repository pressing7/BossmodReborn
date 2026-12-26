namespace BossMod.Dawntrail.Criterion.C01AMT.C013PariOfPlenty;

static class PariGuide
{
    // D1 and D2 are positions, not party-list indices. With two of the same DPS type
    // only an explicit assignment distinguishes them.
    public static Role[] Roles(PartyState raid)
    {
        var config = Service.Config.Get<PartyRolesConfig>();
        var roles = config.EffectiveRolePerSlot(raid);
        var first = -1;
        for (var i = 0; i < roles.Length; ++i)
        {
            if (roles[i] is not (Role.Melee or Role.Ranged))
                continue;

            if (first < 0)
            {
                first = i;
                continue;
            }
            if (roles[first] == roles[i])
            {
                var a = Number(config[raid.Members[first].ContentId]);
                var b = Number(config[raid.Members[i].ContentId]);
                roles[first] = a != b ? a : Role.None;
                roles[i] = a != b ? b : Role.None;
            }
            break;
        }
        return roles;
    }

    private static Role Number(PartyRolesConfig.Assignment assignment) => assignment switch
    {
        PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.R1 => Role.Melee,
        PartyRolesConfig.Assignment.M2 or PartyRolesConfig.Assignment.R2 => Role.Ranged,
        _ => Role.None
    };

    public static Role At(Role[] roles, int slot) => (uint)slot < roles.Length ? roles[slot] : Role.None;

    public static bool Inner(Role role) => role is Role.Tank or Role.Melee;

    public static WDir Corner(Role role) => role switch
    {
        Role.Tank => new(-1f, -1f),
        Role.Melee => new(1f, -1f),
        Role.Ranged => new(1f, 1f),
        Role.Healer => new(-1f, 1f),
        _ => default
    };

    public static WDir SafeQuadrant(WPos center, float offset, ReadOnlySpan<Components.GenericAOEs.AOEInstance> aoes)
    {
        WDir result = default;
        for (var x = -1; x <= 1; x += 2)
        {
            for (var z = -1; z <= 1; z += 2)
            {
                var dir = new WDir(x, z);
                if (!Clear(center + dir * offset, aoes))
                    continue;
                if (result != default)
                    return default;
                result = dir;
            }
        }
        return result;
    }

    public static bool Clear(WPos spot, ReadOnlySpan<Components.GenericAOEs.AOEInstance> aoes)
    {
        foreach (ref readonly var aoe in aoes)
            if (aoe.Check(spot))
                return false;
        return true;
    }
}
