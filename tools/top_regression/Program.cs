using BossMod;
using BossMod.Endwalker.Ultimate.TOP;

static partial class Program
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
        Presets(); Groups(); Pantokrator(); Tethers(); WaveCannons(); PartySynergy(); Monitors(); Delta(); Sigma(); Omega();
        Console.WriteLine($"PASS: {checks} assertions; TOP P1/P2 priorities and positions; P3 priorities, mirrored monitor positions, recipients and left/right facing; P5 Delta swaps, Ruin gating, clockwise layouts and near/far chains; Sigma lineup, spread and absolute-direction tower assignments; Omega mirrored 10-degree positions, AOE spacing, live/replay signs and two-set assignments.");
    }

    private static void Presets()
    {
        var config = Service.Config.Get<TOPConfig>();
        var module = new BossModule();
        var tether = new P1ProgramLoop(module);
        tether._towers.Add(new Actor(0,At(Center,0,13)));
        tether._towers.Add(new Actor(1,At(Center,180,13)));
        var guide = new P1WaveCannonKyrios(module);
        Check(!config.UseNAUR,"Korean setup is the default");
        config.UseNAUR = true;
        Near(tether.Drop(1)!.Value, At(Center,90,18),"NAUR keeps the original tether radius");
        Check(!config.PantokratorGlobalPriority && config.LastMonitorSouth && config.PantokratorNESW, "NAUR overrides ranks and sides");
        guide.DrawArenaForeground(0,module.Raid.Actors[0]);
        Check(module.Arena.Drawn.Count == 0,"NAUR uses its separate cannon component without the KR overlay");
        var synergy = new P2PartySynergy(module);
        synergy.OnEventIcon(module.Raid.Actors[1],(uint)IconID.PartySynergyCross,0);
        Check(synergy.PlayerStates[1].Order == 1,"NAUR keeps Cross first");
        config.UseNAUR = false;
        Near(tether.Drop(1)!.Value, At(Center,90,15),"Switching back restores KR tether radius");
        Check(config.PantokratorGlobalPriority && !config.LastMonitorSouth && !config.PantokratorNESW, "NAUR did not change saved ranks");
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

    private static T Private<T>(object instance,string name,params object[] args)
    {
        var method=instance.GetType().GetMethod(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,
            null,args.Select(a=>a.GetType()).ToArray(),null)!;
        return (T)method.Invoke(instance,args)!;
    }

    private static void Monitors()
    {
        var config=Service.Config.Get<TOPConfig>();
        var slots=Service.Config.Get<PartyRolesConfig>().Slots;
        int[] priority=[2,0,1,4,5,6,7,3];
        foreach(var assignment in new[]{config.P3IntermissionAssignments,config.P3MonitorsAssignments})
            Check(assignment.Resolve(new PartyState()).OrderBy(a=>a.group).Select(a=>a.slot).SequenceEqual(priority.Select(role=>slots[role])),"P3 priority uses ascending ranks, unlike P1/P2 global grouping");

        WDir[] monitorPositions=[new(7,-12),new(12,-4.5f),new(12,4.5f)];
        WDir[] plainPositions=[new(1,-18),new(-1,0),new(-13,0),new(1,8.5f),new(1,18)];
        var shape=new AOEShapeCone(40,90f.Degrees());
        // Every set of three roles, all left/right debuffs, both cleave sides and two boss facings.
        for(int a=0;a<6;++a)for(int b=a+1;b<7;++b)for(int c=b+1;c<8;++c)
        for(int mask=0;mask<8;++mask)for(int east=0;east<2;++east)for(int facing=0;facing<2;++facing)
        {
            var module=new BossModule();
            module.PrimaryActor.Rotation=(facing==0?180f:0f).Degrees();
            var comp=new P3OversampledWaveCannon(module);
            bool leftCast=(east==0)==(facing==0);
            var cast=new ActorCastInfo { Action=new ActionID { ID=(uint)(leftCast?AID.OversampledWaveCannonL:AID.OversampledWaveCannonR) } };
            if(facing==0)comp.OnCastStarted(module.PrimaryActor,cast);
            int[] monitorSlots=[slots[priority[a]],slots[priority[b]],slots[priority[c]]];
            var plainSlots=priority.Select(r=>slots[r]).Except(monitorSlots).ToArray();
            for(int index=2;index>=0;--index)
            {
                var status=new ActorStatus { ID=(uint)((mask&(1<<index))==0?SID.OversampledWaveCannonLoadingL:SID.OversampledWaveCannonLoadingR) };
                comp.OnStatusGain(module.Raid[monitorSlots[index]]!,ref status);
                if(index>0)
                    Check(Private<List<(WPos pos,bool assigned)>>(comp,"SafeSpots",monitorSlots[index]).Count==0,"No monitor positions until all debuffs arrive");
            }
            if(facing==1)comp.OnCastStarted(module.PrimaryActor,cast);
            for(int slot=0;slot<8;++slot)
            {
                int mi=Array.IndexOf(monitorSlots,slot),ni=Array.IndexOf(plainSlots,slot);
                var offset=mi>=0?monitorPositions[mi]:plainPositions[ni];
                if(east==1)offset=new(-offset.X,offset.Z);
                var spots=Private<List<(WPos pos,bool assigned)>>(comp,"SafeSpots",slot);
                Check(spots.Count(s=>s.assigned)==1,"Exactly one assigned position");
                Near(spots.Single(s=>s.assigned).pos,Center+offset,"P3 specified position/mirror");
                module.Raid[slot]!.Position=Center+offset;
                if(mi>=0)
                {
                    var emission=(mi==0?(east==0?90f:-90f):mi==1?180f:0f).Degrees();
                    var side=((mask&(1<<mi))==0?90f:-90f).Degrees();
                    module.Raid[slot]!.Rotation=emission-side;
                    var hints=new AIHints();comp.AddAIHints(slot,module.Raid[slot]!,default,hints);
                    Check(hints.ForbiddenDirections.Count==1,"Monitor has fixed facing guidance");
                    var forbidden=hints.ForbiddenDirections[0];
                    Near(new WPos(0,0)+(forbidden.center+180f.Degrees()).ToDirection(),new WPos(0,0)+(emission-side).ToDirection(),"Facing compensates the left/right debuff");
                    Check(MathF.Abs(forbidden.halfWidth.Deg-177)<0.001,"Facing has three-degree tolerance");
                }
                else
                {
                    var hints=new AIHints();comp.AddAIHints(slot,module.Raid[slot]!,default,hints);
                    Check(hints.ForbiddenDirections.Count==0,"No facing restriction on non-monitors");
                }
            }
            for(int slot=0;slot<8;++slot)
            {
                var actor=module.Raid[slot]!;
                var aoes=Private<(WPos origin,Angle rot,bool safe,bool source)[]>(comp,"AOEs",slot);
                var hits=aoes.Where(aoe=>!aoe.source&&shape.Check(actor.Position,aoe.origin,aoe.rot)).ToArray();
                Check(hits.Length==1&&hits[0].safe,"Each player gets exactly their assigned monitor");
                int mi=Array.IndexOf(monitorSlots,slot),ni=Array.IndexOf(plainSlots,slot);
                int sourceSlot=mi==0||ni==0?monitorSlots[1]:mi>0?monitorSlots[0]:ni is 1 or 2?-1:monitorSlots[2];
                Near(hits[0].origin,sourceSlot<0?module.PrimaryActor.Position:module.Raid[sourceSlot]!.Position,"Correct attack source per player");
                var hints=new TextHints();comp.AddHints(slot,actor,hints);
                Check(!hints.Entries.Any(h=>h.Warning),"Correct layout produces no hit-count warning");
                Check(hints.Entries.Any(h=>h.Text.StartsWith("Monitor:"))==(mi>=0),"Emission and facing are visible to monitor holders");
                for(int other=slot+1;other<8;++other)
                    Check((actor.Position-module.Raid[other]!.Position).Length()>7,"Specified positions keep radius-seven spreads separate");
            }
        }
        config.P3MonitorForbiddenDirections=false;
        var empty=new P3OversampledWaveCannon(new BossModule());
        var disabled=new AIHints();empty.AddAIHints(0,new Actor(),default,disabled);
        Check(disabled.ForbiddenDirections.Count==0,"Disabled orientation does not add a restriction");
        config.P3MonitorForbiddenDirections=true;
    }
}
