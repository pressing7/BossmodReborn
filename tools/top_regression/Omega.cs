using BossMod;
using BossMod.Endwalker.Ultimate.TOP;

static partial class Program
{
    private static void Omega()
    {
        for(int heading=0;heading<16;++heading)foreach(bool right in new[]{false,true})
        for(int near=0;near<8;++near)for(int far=0;far<8;++far)
        {
            if(near==far)continue;
            var module=new BossModule();
            var ndw=new P5OmegaNearDistantWorld(module){NearWorld=module.Raid.Actors[near],DistantWorld=module.Raid.Actors[far]};
            module.Components.Add(ndw);
            var guide=new P5OmegaOversampledWaveCannon(module);
            float north=heading*22.5f,mirror=right?1:-1;
            var boss=new Actor(100,Center){Rotation=Angle.FromDirection(At(Center,north,1)-Center)};
            WPos[] Spots(int slot)
            {
                module.Arena.Drawn.Clear();guide.DrawArenaForeground(slot,module.Raid.Actors[slot]);
                return module.Arena.Drawn.ToArray();
            }
            Check(Spots(near).Length==0,"No Omega monitor guide before cast");
            guide.OnCastStarted(boss,new ActorCastInfo{Action=new(){ID=(uint)(right?AID.DeltaOversampledWaveCannonR:AID.DeltaOversampledWaveCannonL)}});
            WPos Point(float cw,float radius)=>At(Center,north+mirror*cw,radius);
            Near(Spots(near).Single(),Point(270,10),"Omega near initial position remains unchanged");
            Near(Spots(far).Single(),Point(190,10),"Omega distant initial offset is 10 degrees");
            WPos[] expected=[Point(350,19),Point(280,19),Point(260,19),Point(190,19),Point(45,15),Point(135,15)];
            foreach(int slot in Enumerable.Range(0,8).Where(s=>s!=near&&s!=far))
            {
                var candidates=Spots(slot);
                Check(candidates.Length==6,"Omega retains six candidates without automatic assignment");
                for(int i=0;i<6;++i)Near(candidates[i],expected[i],"All Omega candidates mirror with the boss and monitor side");
            }
            Check(MathF.Abs((expected[1]-expected[2]).Length()-6.59863f)<0.001f,"Near candidates have 20-degree total separation at radius19");

            // A complete example with one person on each candidate: two initial
            // explosions, four jumps and two monitor spreads must not clip others.
            WPos[] positions=[Spots(near).Single(),Spots(far).Single(),..expected];
            for(int source=0;source<8;++source)
            {
                float radius=source<2?8:source<6?4:7;
                for(int target=0;target<8;++target)
                    if(target!=source)Check((positions[target]-positions[source]).Length()>radius,"Omega initial/jump/monitor radii do not overlap other players");
            }
            int Closest(int from)=>Enumerable.Range(0,8).Where(i=>i!=from).MinBy(i=>(positions[i]-positions[from]).LengthSq());
            int Farthest(int from)=>Enumerable.Range(0,8).Where(i=>i!=from).MaxBy(i=>(positions[i]-positions[from]).LengthSq());
            int nearFirst=Closest(0);
            Check(nearFirst is 3 or 4,"Near initial selects one of the two near candidates");
            Check(Closest(nearFirst)==(nearFirst==3?4:3),"Near jump then selects the other near candidate");
            Check(Farthest(1)==2&&Farthest(2)==5,"Both distant jumps retain their intended order");
            guide.OnEventCast(boss,new ActorCastEvent{Action=new(){ID=(uint)AID.OversampledWaveCannonAOE}});
            Check(Spots(near).Length==0&&Spots(far).Length==0,"Actual monitor event removes completed guides");
        }
        var missingModule=new BossModule();
        var missing=new P5OmegaOversampledWaveCannon(missingModule);
        missing.OnCastStarted(missingModule.PrimaryActor,new ActorCastInfo{Action=new(){ID=(uint)AID.DeltaOversampledWaveCannonL}});
        missing.DrawArenaForeground(0,missingModule.Raid.Actors[0]);
        Check(missingModule.Arena.Drawn.Count==0,"No Omega candidate guide without near/far component");
    }
}
