using BossMod;
using BossMod.Dawntrail.Ultimate.DMU;
using Shape=BossMod.Dawntrail.Ultimate.DMU.ForsakenShapes.Shape;
using Side=BossMod.Dawntrail.Ultimate.DMU.ForsakenKoreanAssignments.Side;
using Assignment=BossMod.PartyRolesConfig.Assignment;

static class Check
{
    public static int Count;
    public static void That(bool pass,string message){++Count;if(!pass)throw new Exception(message);}
    public static void Near(WPos a,WPos b,string message)=>That(a.AlmostEqual(b,0.001f),$"{message}: {a} != {b}");
}
class Program
{
    static WPos C = new(100,100);
    static WPos At(float degrees,float radius) { var a=degrees*MathF.PI/180;return C+new WDir(MathF.Sin(a),-MathF.Cos(a))*radius; }
    static void Main()
    {
        Check.That((int)DMUConfig.P2ForsakenStrategy.Meow_Markerless == 0, "Keep serialized Meow value");
        Check.That((int)DMUConfig.P2ForsakenStrategy.Meow_DN_ZENITH_Markers == 1, "Keep serialized marker value");
        Check.That((int)DMUConfig.P2ForsakenStrategy.Kroxy_Rinon_Melee_Flex == 2, "Keep serialized Korean/Kroxy value");
        Check.That((int)DMUConfig.P2ForsakenStrategy.ForsakenNone == 3, "None must not displace existing settings");
        Presets(); TowerHistory(); Trines(); Positions(); BlackHoles(); ElementTowers(); FinalForsaken(); NearestPlayers();
        Console.WriteLine($"PASS: {Check.Count} assertions; P2 wave history/transfers + 120 Trine permutations; P3 positions/10 tether rounds; P5 towers/interleaved events/final baits.");
    }
    static void Presets()
    {
        var config = Service.Config.Get<DMUConfig>();
        Check.That(config.UseKorean && config.KoreanTowers, "KR defaults");
        Check.That(!config.IsFieldEnabled(nameof(config.P2ForsakenFinalBait)), "KR final bait is fixed");
        config.UseNAUR = true;
        Check.That(!config.UseKorean && !config.KoreanTowers, "WTFDIG must not activate KR Kroxy");
        Check.That(config.Forsaken == DMUConfig.P2ForsakenStrategy.Kroxy_Rinon_Melee_Flex, "WTFDIG Kroxy selected");
        var m = new DMU();
        new P5ForsakenBait(m).DrawArenaForeground(0,new());
        Check.Near(m.Arena.Drawn.Single().Position, At(180,13.5f), "WTFDIG opening bait is south");
        config.UseNAUR = false;
        Check.That(config.KoreanTowers && config.UseKorean, "Removing the override restores KR settings");
        config.P2Forsaken = DMUConfig.P2ForsakenStrategy.NAKroxy;
        Check.That(!config.KoreanTowers && config.UseKorean && config.IsFieldEnabled(nameof(config.P2ForsakenFinalBait)), "Standalone NA Kroxy is independent of P3/P5");
        config.P2Forsaken = DMUConfig.P2ForsakenStrategy.Kroxy_Rinon_Melee_Flex;
        foreach (var (role,angle) in new[] { (Role.Tank,0), (Role.Healer,225), (Role.Melee,135), (Role.Ranged,135) })
            Check.Near(KoreanP5Positions.AutoStack(C,role)!.Value,At(angle,8),"P5 true-north role stacks");
    }
    static void TowerHistory()
    {
        // All 32 initial share-holder / symbol assignments, with a shuffled party slot map.
        int[] slots=[7,4,1,6,0,3,5,2];
        for(int support=0;support<4;++support)for(int dps=4;dps<8;++dps)for(int flip=0;flip<2;++flip)
        {
            var s=new ForsakenKoreanAssignments();
            for(int role=0;role<8;++role)s.ObserveIcon(slots[role],role==support||role==dps?Shape.Stack:(role<4) == (flip==0)?Shape.Cone:Shape.Spread);
            Check.That(s.Initialize(slots),"Initial groups");s.Advance(1);
            var r1=s.Record(1)!;Check.That(r1!=null,"Initial record");
            var g1=Enumerable.Range(0,8).Where(i=>s.Group(i)==1).ToArray();
            var g2=Enumerable.Range(0,8).Where(i=>s.Group(i)==2).ToArray();
            Check.That(g1.Length==4&&g2.Length==4,"Four members per group");
            Check.That(r1!.Sides[slots[support]]==Side.SW&&r1.Sides[slots[dps]]==Side.SE,"Role shares");
            // Same symbols on each old side: only both outer players exchange towers.
            foreach(int i in g1)s.ObserveIcon(i,r1.Sides[i]==Side.SW?Shape.Cone:Shape.Spread);
            s.Advance(2);var r2=s.Record(2)!;
            foreach(int i in g1)Check.That(r2.Sides[i]==(r1.Shapes[i]==Shape.Stack?r1.Sides[i]:r1.Sides[i]==Side.SW?Side.SE:Side.SW),"Outer-only even swap");
            // Both next shares start on SW; the former spread goes SE.
            int cone=g1.First(i=>r2.Sides[i]==Side.SE&&r2.Shapes[i]==Shape.Cone);
            foreach(int i in g1)s.ObserveIcon(i,r2.Sides[i]==Side.SW?Shape.Stack:i==cone?Shape.Cone:Shape.Spread);
            s.Advance(3);var r3=s.Record(3)!;
            Check.That(r3!=null,"Odd double-share swap");
            foreach(int i in g1.Where(i=>r2.Sides[i]==Side.SW))Check.That(r3!.Sides[i]==(r2.Shapes[i]==Shape.Spread?Side.SE:Side.SW),"Outer share exchanges");
            // Group 2's first symbols must survive until wave 4, without new icons.
            s.Advance(4);var r4=s.Record(4)!;
            foreach(int i in g2)Check.That(r4.Sides[i]==(s.Assignment(i) is Assignment.H1 or Assignment.H2 or Assignment.M1 or Assignment.M2?Side.SW:Side.SE),"Wave 4 fixed sides");
            for(int round=5;round<=7;++round)
            {
                var prev=s.Record(round-1)!;
                var sw=g2.Where(i=>prev.Sides[i]==Side.SW).ToArray();var se=g2.Where(i=>prev.Sides[i]==Side.SE).ToArray();
                if(round%2==1)
                {s.ObserveIcon(sw[0],Shape.Stack);s.ObserveIcon(sw[1],Shape.Cone);s.ObserveIcon(se[0],Shape.Stack);s.ObserveIcon(se[1],Shape.Spread);}
                else
                {foreach(int i in sw)s.ObserveIcon(i,Shape.Cone);foreach(int i in se)s.ObserveIcon(i,Shape.Spread);}
                s.Advance(round);Check.That(s.Record(round)!=null,$"Wave {round}");
            }
            // P2 group 1's fourth icon batch, possibly received long before wave 8.
            for(int n=0;n<4;++n)s.ObserveIcon(g1[n],n<2?Shape.Cone:Shape.Spread);
            s.Advance(8);var r8=s.Record(8)!;
            Check.That(g1.All(i=>r8.Sides[i]==Side.Either)&&g2.All(i=>r8.Sides[i]==Side.None),"Wave 8 both candidates, group 1 only");
            Check.That(ReferenceEquals(s.Record(1),r1)&&ReferenceEquals(s.Record(3),r3),"Published history remains immutable");
        }
        var incomplete=new ForsakenKoreanAssignments();
        Check.That(!incomplete.Initialize([0,1,2,3,4,5,6,7]),"Wait for initial icons");
    }
    static IEnumerable<int[]> Permutations(int[] values)
    {
        if(values.Length==0){yield return [];yield break;}
        for(int i=0;i<values.Length;++i)foreach(var tail in Permutations(values.Where((_,j)=>j!=i).ToArray()))yield return new[]{values[i]}.Concat(tail).ToArray();
    }
    static void Trines()
    {
        for(int a=0;a<4;++a)for(int b=a+1;b<5;++b)for(int c=b+1;c<6;++c)
        {
            int[] sectors=[a,b,c];float[] expected;
            var middle=sectors.Where(i=>sectors.Contains((i+5)%6)&&sectors.Contains((i+1)%6)).ToArray();
            if(middle.Length==1)expected=[middle[0]*60-60,middle[0]*60,middle[0]*60+60];
            else
            {
                var pair=sectors.Where(i=>sectors.Contains((i+1)%6)).ToArray();
                if(pair.Length==1)expected=[pair[0]*60,(pair[0]+1)*60,sectors.Single(i=>i!=pair[0]&&i!=(pair[0]+1)%6)*60];
                else expected=a==0?[240,0,120]:[300,180,60];
            }
            foreach(var order in Permutations(sectors))
            {
                var m=new DMU();var t=new Trine(m);
                t.OnActorCreated(new Actor(99,(uint)OID.YellowTriangle,C));
                foreach(int i in order)t.OnActorCreated(new Actor((ulong)i,(uint)OID.YellowTriangle,At(i*60,16)));
                t.DrawArenaForeground(0,new());Check.That(m.Arena.Drawn.Count==0,"Trine destination waits for first explosions");
                t.NumCasts=9;
                int[] roles=[0,1,2];float[] radii=[20,16,18];
                for(int i=0;i<3;++i){m.Arena.Drawn.Clear();t.DrawArenaForeground(roles[i],new());Check.Near(m.Arena.Drawn.Single().Position,At(expected[i],radii[i]),"Trine pattern/destination");}
            }
        }
    }
    static void Positions()
    {
        for(int rotation=0;rotation<360;rotation+=45)
        {
            var wind=At(rotation,1)-C;var water=At(rotation+90,1)-C;
            foreach(Assignment role in Enum.GetValues<Assignment>().Where(x=>x!=Assignment.Unassigned))
            {
                var expected=role switch {Assignment.MT or Assignment.OT or Assignment.H1 or Assignment.H2=>At(rotation,4),Assignment.M1 or Assignment.M2=>At(rotation-20,20),Assignment.R1=>At(rotation+110,20),_=>At(rotation+70,20)};
                Check.Near(KoreanP3Positions.Crystal(C,wind,water,role),expected,"P3 crystal role");
                var ice=KoreanP3Positions.Blizzard(C,-wind,role);
                bool support=role is Assignment.MT or Assignment.OT or Assignment.H1 or Assignment.H2;
                bool left=role is Assignment.MT or Assignment.H1 or Assignment.M1 or Assignment.R1;
                Check.Near(ice,At(rotation+(support?(left?-45:45):(left?-135:135)),12),"P3 ice pair");
            }
            Check.Near(KoreanP3Positions.Slap(C,-wind,true,Role.Tank),At(rotation-45,8),"Left hand tanks");
            Check.Near(KoreanP3Positions.Slap(C,-wind,true,Role.Healer),At(rotation-90,8),"Left hand healers");
            Check.Near(KoreanP3Positions.Slap(C,-wind,true,Role.Melee),At(rotation-135,8),"Left hand DPS");
            foreach(Role role in new[]{Role.Tank,Role.Healer,Role.Melee,Role.Ranged})Check.Near(KoreanP3Positions.Slap(C,-wind,false,role),At(rotation+90,8),"Right hand shared");
        }
        Assignment[] order=[Assignment.OT,Assignment.R2,Assignment.M2,Assignment.H2,Assignment.H1,Assignment.M1,Assignment.R1,Assignment.MT];
        for(int i=0;i<8;++i)Check.Near(KoreanP5Positions.At(C,KoreanP5Positions.OrchestraAngle(order[i]),11),At(22.5f+i*45,11),"P5 Orchestra order");
        var tank=new Actor();tank.Statuses.Add((uint)SID.SurpriseFlare);Check.Near(KoreanP5Positions.TankDiffusion(C,tank)!.Value,At(0,19),"Flare r19");
        tank.Statuses.Clear();tank.Statuses.Add((uint)SID.SurpriseHoly);Check.Near(KoreanP5Positions.TankDiffusion(C,tank)!.Value,At(0,10),"Holy r10");
    }
    static void BlackHoles()
    {
        int[][] targets=[[1],[0,0],[0,1,2],[3,1,2],[3,4,2],[3,4,5],[6,4,5],[6,7,5],[7,6],[7]];
        var s=new KoreanP3BlackHoleAssignments();int[] order=[1,1,1,2,2,2,3,3];Array.Copy(order,s.Order,8);
        int casts=0;
        for(int round=0;round<10;++round)
        {
            var candidates=s.Candidates(casts);Check.That(candidates.Length==targets[round].Length,"Black hole line count");
            for(int i=0;i<candidates.Length;++i)
            {
                var target=targets[round][i];Check.That((candidates[i]&(1<<target))!=0,"Actual marker holder remains candidate");
                if(round is 2 or 5 or 8 or 9)Check.That(candidates[i]==1<<target,"Hit count uniquely identifies required marker");
            }
            if(round==0)Check.That(candidates[0]==7,"Initial head markers must remain ambiguous");
            if(round==1)Check.That(candidates[0]==candidates[1]&&System.Numerics.BitOperations.PopCount((uint)candidates[0])==2,"Same candidate handles both lines, no guessed head marker");
            foreach(int target in targets[round])++s.Hits[target];casts+=targets[round].Length;
            if(round==2){s.Hits[0]=2;Check.That(s.Candidates(casts).Length==0,"Wait for completed Crust-loss batch");s.Hits[0]=3;}
        }
        Check.That(s.Hits.All(x=>x==3)&&s.Candidates(24).Length==0,"All black hole players completed");
    }
    static void ElementTowers()
    {
        // North-straddling elemental groups, all 3 duplicated-element choices and interleaved waves.
        for(int rotation=0;rotation<360;rotation+=40)for(int duplicate=0;duplicate<3;++duplicate)foreach(var permutation in Permutations([0,1,2]))
        {
            var m=new BossModule();var s=new Celestriad(m);
            uint[] elementIDs=[(uint)OID.IceTower,(uint)OID.FireTower,(uint)OID.ThunderTower];
            uint[] elements=permutation.Select(i=>elementIDs[i]).ToArray();
            var all=Enumerable.Range(0,9).Select(i=>new Actor((ulong)(100+i),elements[i/3],At(rotation+i*40,16))).ToArray();
            foreach(int i in new[]{8,1,6,3,0,7,4,2,5})s.OnActorCreated(all[i]);
            uint[] debuffs=[(uint)SID.IceResistanceDownII,(uint)SID.FireResistanceDownII,(uint)SID.LightningResistanceDownII];
            for(int i=0;i<6;++i){var status=new ActorStatus{ID=debuffs[i/2]};s.OnStatusGain(new Actor((ulong)i),ref status);}
            Actor[][] waves=new Actor[3][];
            for(int wave=0;wave<3;++wave)
            {
                int dupe=(duplicate+wave)%3;
                waves[wave]=Enumerable.Range(0,3).Select(e=>all[e*3]).Append(all[dupe*3+2]).ToArray();
                foreach(var a in waves[wave].Reverse())s.OnActorEAnim(a,(uint)Animations.TowerGlow);
                for(int i=s.Towers.Count-4;i<s.Towers.Count;++i)
                {
                    var tower=s.Towers[i];int idx=Array.FindIndex(all,a=>a.InstanceID==tower.ActorID);int element=idx/3;
                    bool second=idx==dupe*3+2;
                    var expected=Enumerable.Range(0,8).Where(slot=>slot>=6?second:!second&&element==(Array.IndexOf(elements,elementIDs[slot/2])+wave+1)%3).ToArray();
                    var actual=Enumerable.Range(0,8).Where(slot=>!tower.ForbiddenSoakers[slot]).ToArray();
                    Check.That(actual.SequenceEqual(expected),"Clockwise elemental tower + initial no-debuff pair");
                }
                if(wave>0)
                {
                    int before=s.Towers.Count;
                    foreach(var a in waves[wave-1])s.OnActorEAnim(a,(uint)Animations.TowerExplosion);
                    Check.That(s.Towers.Count==before-4,"Old explosions remove old activations only");
                    Check.That(s.Towers.Select(t=>t.ActorID).Order().SequenceEqual(waves[wave].Select(a=>a.InstanceID).Order()),"New wave survives reuse of same tower actors");
                }
            }
            foreach(var a in waves[2])s.OnActorEAnim(a,(uint)Animations.TowerExplosion);
            Check.That(s.NumCasts==12&&s.Towers.Count==0,"All tower waves clean up");
        }
    }
    static void FinalForsaken()
    {
        var m=new DMU();var s=new P5ForsakenBait(m);s.DrawArenaForeground(0,new());Check.Near(m.Arena.Drawn.Single().Position,At(225,11),"Final initial SW");
        for(int step=1;step<=4;++step)
        {
            var caster=new Actor((ulong)step,0,At(225+(step-1)*90,11));
            var spell=new ActorCastInfo {Action=new(){ID=(uint)AID.ForsakenAOEBait},RemainingTime=5};
            s.OnCastStarted(caster,spell);s.OnCastStarted(caster,spell); // duplicated notification must not advance twice
            m.Arena.Drawn.Clear();s.DrawArenaForeground(0,new());Check.Near(m.Arena.Drawn.Single().Position,At(225+step*90,11),"Move on telegraph, once");
            s.OnEventCast(caster,new(){Action=new(){ID=(uint)AID.ForsakenAOEBait}});
            Check.That(s.ActiveAOEs(0,new())[step-1].Activation==default,"Landed ground does not retain an upcoming damage time");
            Check.That(s.NumCasts==step&&s.ActiveAOEs(0,new()).Length==step,"Retain landed floor AOEs");
            s.OnEventCast(caster,new(){Action=new(){ID=(uint)AID.ForsakenBonds}});
        }
        m.Arena.Drawn.Clear();s.DrawArenaForeground(0,new());Check.That(m.Arena.Drawn.Count==0,"Stop guidance after fourth stack");
        s.OnMapEffect(0,0x00080004);Check.That(s.ActiveAOEs(0,new()).Length==0,"Map effect clears floor");
    }
    static void NearestPlayers()
    {
        var actors=new[]{new Actor(1,0,At(0,4)),new Actor(2,0,At(90,1)),new Actor(3,0,At(180,1)),new Actor(4,0,At(270,9))};
        var buffer=new List<Actor>();var actual=DMUHelpers.ClosestPlayers(actors,C,buffer,2);
        Check.That(actual.Select(x=>x.InstanceID).SequenceEqual(new ulong[]{2,3}),"Stable nearest ordering");
        Check.That(DMUHelpers.ClosestPlayers([],C,buffer,2).Count==0,"Empty party clears reused buffer");
    }
}
