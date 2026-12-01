using BossMod;
using BossMod.Endwalker.Ultimate.TOP;

static class Program
{
    private static int checks;
    private static readonly WPos Center = new(100,100);
    private static void Check(bool pass,string label)
    {
        ++checks;
        if (!pass) throw new Exception(label);
    }
    private static WPos At(WPos center,float angle,float radius)
        => center + new WDir(MathF.Sin(angle*MathF.PI/180),-MathF.Cos(angle*MathF.PI/180))*radius;
    private static void Near(WPos actual,WPos expected,string label)
        => Check(actual.AlmostEqual(expected,0.001f),$"{label}: {actual} != {expected}");

    public static void Main()
    {
        var config = Service.Config.Get<TOPConfig>();
        Check(config.P1ProgramLoopGlobalPriority && config.P1PantokratorGlobalPriority,"Existing global priority settings default to true");
        Check(config.P2PartySynergyGlobalPriority,"P2 uses global priority by default");
        Check(config.P2PartySynergyG2ReverseAll && !config.P2PartySynergyStackSwapSouth,"P2 reverses G2 and swaps northern stack by default");
        Groups(); Pantokrator(); Tethers(); WaveCannons(); PartySynergy();
        Console.WriteLine($"PASS: {checks} assertions; TOP P1/P2 priorities, P1 positions, P2 symbols/eye positions/northern stack swaps.");
    }

    private static void Groups()
    {
        var slots = Service.Config.Get<PartyRolesConfig>().Slots;
        // Every possible pairing/order assignment (8! permutations); party order differs from role order.
        int[] roles = [0,1,2,3,4,5,6,7];
        int[] priority = [2,0,1,4,5,6,7,3]; // H1, MT, OT, M1, M2, R1, R2, H2
        uint[] statuses = [(uint)SID.InLine1,(uint)SID.InLine2,(uint)SID.InLine3,(uint)SID.InLine4];
        uint[] icons = [(uint)IconID.PartySynergyCircle,(uint)IconID.PartySynergyTriangle,(uint)IconID.PartySynergySquare,(uint)IconID.PartySynergyCross];
        void Visit(int index)
        {
            if (index<8)
            {
                for(int i=index;i<8;++i)
                {
                    (roles[index],roles[i])=(roles[i],roles[index]);
                    Visit(index+1);
                    (roles[index],roles[i])=(roles[i],roles[index]);
                }
                return;
            }
            var module = new BossModule();
            CommonAssignments[] components = [new P1ProgramLoop(module),new P1Pantokrator(module),new P2PartySynergy(module)];
            foreach(var component in components)
            {
                for(int i=7;i>=0;--i)
                {
                    var status = new ActorStatus { ID=statuses[i/2] };
                    var actor = new Actor((ulong)slots[roles[i]]);
                    if (component is P2PartySynergy)
                    {
                        component.OnEventIcon(actor,icons[i/2],actor.InstanceID);
                        Check(component.PlayerStates[slots[roles[i]]].Order==i/2+1,"P2 icon order is circle/triangle/square/cross");
                    }
                    else
                        component.OnStatusGain(actor,ref status);
                }
                for(int i=0;i<8;i+=2)
                {
                    int first=roles[i],second=roles[i+1];
                    bool firstWins=Array.IndexOf(priority,first)<Array.IndexOf(priority,second);
                    Check(component.PlayerStates[slots[first]].Group==(firstWins?1:2),"Pair G1 follows KR priority");
                    Check(component.PlayerStates[slots[second]].Group==(firstWins?2:1),"Pair G2 follows KR priority");
                }
            }
        }
        Visit(0);
    }

    private static void Pantokrator()
    {
        float[] g1=[270,300,330,0,30,60];
        // Both casters, slightly imprecise directions, rotated boss.
        for(int axis=0;axis<6;++axis)for(int opposite=0;opposite<2;++opposite)
        foreach(float error in new[]{-0.01f,0f,0.01f})
        {
            var module=new BossModule(); module.PrimaryActor.Rotation=73f.Degrees();
            var panto=new P1Pantokrator(module);
            var flame=new P1FlameThrower(module) { _pantokrator=panto };
            flame.AOEs.Add(new AOEInstance { Rotation=(180-axis*30-opposite*180+error).Degrees() });
            for(int group=1;group<=2;++group)
            {
                panto.PlayerStates[0].Group=group;module.Arena.Drawn.Clear();
                flame.DrawArenaForeground(0,new Actor());
                Check(module.Arena.Drawn.Count==1,"One start guide per player");
                Near(module.Arena.Drawn[0],At(Center,g1[axis]+(group-1)*180,12),"World-space flame start");
            }
            flame.NumCasts=1;module.Arena.Drawn.Clear();flame.DrawArenaForeground(0,new Actor());
            Check(module.Arena.Drawn.Count==0,"No stale guide after flames start");
        }
    }

    private static void Tethers()
    {
        for(int a=0;a<4;++a)for(int b=a+1;b<4;++b)
        {
            var loop=new P1ProgramLoop(new BossModule());
            loop._towers.Add(new Actor(0,At(Center,a*90,13)));
            loop._towers.Add(new Actor(1,At(Center,b*90,13)));
            var free=Enumerable.Range(0,4).Where(x=>x!=a&&x!=b).ToArray();
            Near(loop.Drop(1)!.Value,At(Center,free[0]*90,15),"G1 tether at 15");
            Near(loop.Drop(2)!.Value,At(Center,free[1]*90,15),"G2 tether at 15");
            Check(loop.Drop(0)==null,"No guide for unknown group");
            loop.NumTowersDone=2;
            Check(loop.Drop(1)==null,"Wait for next tower actors");
        }
    }

    private static void WaveCannons()
    {
        var module=new BossModule();
        module.PrimaryActor.Position=new(97,104); module.PrimaryActor.Rotation=37f.Degrees();
        var guide=new P1WaveCannonKyrios(module);
        var roles=Service.Config.Get<PartyRolesConfig>();
        float[] expected=[0,0,200,160,240,120,280,80];
        for(int role=0;role<8;++role)
        {
            module.Arena.Drawn.Clear();guide.DrawArenaForeground(roles.Slots[role],new Actor());
            Check(module.Arena.Drawn.Count==1,"One final role guide");
            Near(module.Arena.Drawn[0],At(module.PrimaryActor.Position,expected[role],role<2?15:11),"Final guide follows boss center, not facing");
        }
        var oldSlots=roles.Slots;roles.Slots=[];
        module.Arena.Drawn.Clear();guide.DrawArenaForeground(0,new Actor());
        Check(module.Arena.Drawn.Count==0,"Invalid roles have no final guide");roles.Slots=oldSlots;
        guide.DrawArenaForeground(-1,new Actor());guide.DrawArenaForeground(8,new Actor());
        Check(module.Arena.Drawn.Count==0,"Invalid viewer slots ignored");
    }

    private static void PartySynergy()
    {
        var module=new BossModule();
        var synergy=new P2PartySynergy(module);
        // Explicit slots isolate spatial ordering and stack swaps from role priority, tested above.
        for(int slot=0;slot<8;++slot)
            synergy.PlayerStates[slot]=new CommonAssignments.PlayerState { Order=slot%4+1, Group=slot/4+1 };
        foreach(var glitch in new[]{P2PartySynergy.Glitch.Mid,P2PartySynergy.Glitch.Remote})
        {
            synergy.ActiveGlitch=glitch;
            foreach(float eyeAngle in new[]{0f,90f,217f})
            {
                var laser=new P2PartySynergyOpticalLaser(module,synergy,new Actor(99,At(Center,eyeAngle,20)));
                for(int slot=0;slot<8;++slot)
                {
                    bool reverse=glitch==P2PartySynergy.Glitch.Remote && slot>=4;
                    int row=reverse?3-slot%4:slot%4;
                    float north=15-row*10;
                    float side=glitch==P2PartySynergy.Glitch.Remote && row is 1 or 2?17.5f:11f;
                    if(slot<4)side=-side;
                    var expected=At(Center,eyeAngle,north)+(At(Center,eyeAngle+90,side)-Center);
                    Near(laser.Position(slot),expected,"P2 laser position follows circle/triangle/square/cross rows and eye rotation");
                }
            }
            // Every pair of stack targets, in both icon arrival orders.
            for(int a=0;a<8;++a)for(int b=a+1;b<8;++b)for(int flip=0;flip<2;++flip)
            {
                var stacks=new P2PartySynergyEfficientBladework(module,synergy);
                stacks.OnEventIcon(new Actor((ulong)(flip==0?a:b)),(uint)IconID.Spotlight,0);
                stacks.OnEventIcon(new Actor((ulong)(flip==0?b:a)),(uint)IconID.Spotlight,0);
                int swappedOrder=0;
                if(a/4==b/4)
                {
                    bool reverse=glitch==P2PartySynergy.Glitch.Remote && a>=4;
                    swappedOrder=(reverse?b:a)%4+1;
                }
                for(int slot=0;slot<8;++slot)
                {
                    bool expected=(slot<4)^(slot%4+1==swappedOrder);
                    Check(stacks.InFirstGroup(slot)==expected,"Only the northern stack target and its symbol partner swap");
                }
            }
        }
    }

}
