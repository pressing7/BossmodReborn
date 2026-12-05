using BossMod;
using BossMod.Endwalker.Ultimate.TOP;

static partial class Program
{
    // Slots: inner green N/S, outer green N/S, inner blue N/S, outer blue N/S.
    private static (BossModule module,P5Delta delta) DeltaSetup(float eyeAngle,int fists,bool spawn=true)
    {
        var module=new BossModule();
        var delta=new P5Delta(module);
        var north=At(Center,eyeAngle,1)-Center;
        WPos Rel(float x,float z)=>Center+x*north.OrthoR()-z*north;
        float[] x=[9,9,13,13,-9,-9,-13,-13];
        for(int i=0;i<8;++i)module.Raid.Actors[i].Position=Rel(x[i],(i%2==0?-1:1)*(i<6?8:3));
        delta.OnActorPlayActionTimelineEvent(new Actor(100,Rel(-20,0)){OID=(uint)OID.BeetleHelper},0x1E43);
        for(int i=0;i<8;i+=2)
            delta.OnTethered(module.Raid.Actors[i],new ActorTetherInfo{ID=(uint)(i<4?TetherID.HWPrepLocalTether:TetherID.HWPrepRemoteTether),Target=(ulong)(i+1)});
        if(spawn)
            for(int i=7;i>=0;--i)
            {
                bool type1=((fists>>(i/2))&1)==i%2;
                delta.OnActorCreated(new Actor((ulong)(100+i),module.Raid.Actors[i].Position){OID=(uint)(type1?OID.RocketPunch1:OID.RocketPunch2)});
            }
        return(module,delta);
    }

    private static WPos[] DeltaSpots(BossModule module,P5Delta delta,int slot)
    {
        module.Arena.Drawn.Clear();delta.DrawArenaForeground(slot,module.Raid.Actors[slot]);
        return module.Arena.Drawn.ToArray();
    }

    private static void DeltaStatus(BossModule module,P5Delta delta,int slot,SID id)
    {
        var status=new ActorStatus{ID=(uint)id};
        module.Raid.Actors[slot].Statuses.Add(status);
        delta.OnStatusGain(module.Raid.Actors[slot],ref status);
    }

    private static void Delta()
    {
        var overlaps=new HashSet<string>();
        foreach(float eyeAngle in new[]{0f,45f,90f,135f,180f,225f,270f,315f,17f})
        {
            var north=At(Center,eyeAngle,1)-Center;
            WPos Rel(float x,float z)=>Center+x*north.OrthoR()-z*north;
            var (initialModule,initial)=DeltaSetup(eyeAngle,0,false);
            foreach(int slot in new[]{0,2})
            {
                var spots=DeltaSpots(initialModule,initial,slot);
                Check(spots.Length==4,"Delta green has four initial candidates");
                WPos[] expected=[Rel(9,-8),Rel(9,8),Rel(13,-8),Rel(13,8)];
                for(int i=0;i<4;++i)Near(spots[i],expected[i],"Only initial green N/S changes to 8");
            }
            var initialBlue=DeltaSpots(initialModule,initial,4);
            WPos[] blueExpected=[Rel(-9,-8),Rel(-9,8),Rel(-13,-3),Rel(-13,3)];
            for(int i=0;i<4;++i)Near(initialBlue[i],blueExpected[i],"Initial blue inner W9 N/S8, outer W13 N/S3");
            var hints=new TextHints();initial.AddHints(2,initialModule.Raid.Actors[2],hints);
            Check(hints.Entries.Count==0,"No premature break hint before final stage");

            for(int fists=0;fists<16;++fists)
            {
                var (module,delta)=DeltaSetup(eyeAngle,fists);
                for(int slot=0;slot<8;++slot)
                {
                    var p=delta.Players[slot];
                    bool outer=slot/2%2==1;
                    Check(p.PairAssignment==(outer?P5Delta.PairAssignment.Outer:P5Delta.PairAssignment.Inner),"Pair assignment stays based on initial radial position");
                    bool swap=outer&&(((fists>>(slot/2))&1)==((fists>>(slot/2-1))&1));
                    bool northSide=(slot%2==0)^swap;
                    Check(p.SideAssignment==(northSide?P5Delta.SideAssignment.North:P5Delta.SideAssignment.South),"Only matching outer fists swap");
                    if(slot<4)Near(DeltaSpots(module,delta,slot).Single(),Rel(9,northSide?-8:8),"Post-fist green wait E9 N/S8");
                    else Near(DeltaSpots(module,delta,slot).Single(),Rel(-9,(northSide?-1:1)*(outer?3:8)),"Post-fist blue waits W9 N/S8 inner, N/S3 outer");
                }
                delta.OnUntethered(module.Raid.Actors[4],new ActorTetherInfo{ID=(uint)TetherID.HWRemoteTether,Target=5});
                for(int slot=4;slot<8;++slot)
                    Near(DeltaSpots(module,delta,slot).Single(),Rel(-9,delta.Players[slot].SideAssignment==P5Delta.SideAssignment.North?-3:3),"After first blue tether breaks, all blue wait W9 N/S3");
                foreach(bool northSafe in new[]{true,false})foreach(bool monitorJump in new[]{false,true})
                {
                    var (mm,dd)=DeltaSetup(eyeAngle,fists);
                    dd.OnCastStarted(mm.PrimaryActor,new ActorCastInfo{Action=new(){ID=(uint)AID.DeltaExplosion}});
                    // Boss faces relative west; its right monitor hits N, left hits S.
                    dd.OnCastStarted(mm.PrimaryActor,new ActorCastInfo{Action=new(){ID=(uint)(northSafe?AID.DeltaOversampledWaveCannonL:AID.DeltaOversampledWaveCannonR)},Rotation=Angle.FromDirection(-north.OrthoR())});
                    dd.OnEventCast(mm.PrimaryActor,new ActorCastEvent{Action=new(){ID=(uint)AID.BeyondDefenseAOE},MainTargetID=4});
                    DeltaStatus(mm,dd,monitorJump?4:5,SID.OversampledWaveCannonLoadingL);
                    var jump=DeltaSpots(mm,dd,4);
                    Check(jump.Length==1,"Jump victim has exactly one west guide");
                    float sign=northSafe?-1:1;
                    Near(jump[0],Rel(-15,sign*(monitorJump?5:2.5f)),"Jump west preserves monitor-safe displacement");
                    var monitorPos=DeltaSpots(mm,dd,monitorJump?4:5).Single();
                    for(int i=0;i<4;++i)
                    {
                        var p=dd.Players[i];
                        var green=DeltaSpots(mm,dd,i).Single();
                        Near(green,Rel(p.PairAssignment==P5Delta.PairAssignment.Inner?-7:7,p.SideAssignment==P5Delta.SideAssignment.North?-13:13),"Monitor green remains N/S13");
                        bool intended=(p.SideAssignment==P5Delta.SideAssignment.North)==northSafe;
                        bool hit=(green-monitorPos).Dot(northSafe?north:-north)>0;
                        Check(hit==intended,"West monitor hits exactly the intended green side");
                        if(intended)Check((green-monitorPos).Length()>7,"Monitor holder outside recipient spread");
                    }
                    for(int i=4;i<8;++i)
                        if(i!=(monitorJump?4:5))
                        {
                            var position=DeltaSpots(mm,dd,i).Single();
                            Check((position-monitorPos).Dot(northSafe?north:-north)<=0.001f,"Player monitor excludes other blue players");
                        }
                }
            }

            foreach(bool northSafe in new[]{true,false})for(int fists=0;fists<16;++fists)
            for(int innerTarget=4;innerTarget<=5;++innerTarget)for(int outerTarget=6;outerTarget<=7;++outerTarget)
            foreach(bool nearOnInner in new[]{true,false})
            {
                var (module,delta)=DeltaSetup(eyeAngle,fists);
                int near=nearOnInner?innerTarget:outerTarget,far=nearOnInner?outerTarget:innerTarget;
                int near1=outerTarget^1,near2=innerTarget^1;
                DeltaStatus(module,delta,near,SID.HelloNearWorld);
                DeltaStatus(module,delta,far,SID.HelloDistantWorld);
                delta.OnCastStarted(module.PrimaryActor,new ActorCastInfo{Action=new(){ID=(uint)AID.DeltaExplosion}});
                delta.OnEventCast(module.PrimaryActor,new ActorCastEvent{Action=new(){ID=(uint)AID.BeyondDefenseAOE},MainTargetID=4});
                var safe=northSafe?north:-north;
                delta.OnCastStarted(module.PrimaryActor,new ActorCastInfo{Action=new(){ID=(uint)AID.SwivelCannonR},Rotation=Angle.FromDirection(-safe)});
                float safeSign=northSafe?1:-1;
                WPos Final(float x,float z)=>Rel(x,safeSign*z);
                // Keep the beetle/final axis fixed; the same inner-green players
                // take each far jump even when the cleave safe side changes.
                int far1=1,far2=0;
                var beetleDirection=Rel(-1,0)-Center;
                Check((DeltaSpots(module,delta,far1).Single()-Center).Dot(beetleDirection)>17.9f,"First far jump stays on actual beetle side for either cleave");
                Check((DeltaSpots(module,delta,near).Single()-Center).Dot(beetleDirection)>11.9f,"Near initial stays on actual beetle side for either cleave");
                Check((DeltaSpots(module,delta,far2).Single()-Center).Dot(beetleDirection)<-14.9f,"Second far jump stays on final side for either cleave");
                if(eyeAngle==270f&&!northSafe)
                    Near(DeltaSpots(module,delta,far1).Single(),new WPos(Center.X+2,Center.Z+18),"Screenshot case: beetle south, east safe -> first far E2 S18, not E2 N18");
                Near(DeltaSpots(module,delta,far1).Single(),Final(-18,-2),"Clockwise inner green first far jump");
                Near(DeltaSpots(module,delta,far2).Single(),Final(15,-11),"Clockwise inner green second far jump");
                Near(DeltaSpots(module,delta,far).Single(),Final(0,-6),"Far initial at safe6");
                Near(DeltaSpots(module,delta,near).Single(),Final(-12,-14),"Near initial W12 with safe-side offset14");
                Near(DeltaSpots(module,delta,near1).Single(),Final(-3,-18),"Outer blue first near jump");
                Near(DeltaSpots(module,delta,near2).Single(),Final(3,-18),"Inner blue second near jump");
                foreach(SID ruin in new[]{SID.TwiceComeRuin,SID.ThriceComeRuin,SID.ThriceComeRuin2})
                {
                    DeltaStatus(module,delta,2,ruin);DeltaStatus(module,delta,3,ruin);
                    for(int i=2;i<=3;++i)Check(DeltaSpots(module,delta,i).Length==0,"Both Ruin debuffs block meeting guide");
                    module.Raid.Actors[2].Statuses.Clear();
                    for(int i=2;i<=3;++i)Check(DeltaSpots(module,delta,i).Length==0,"One remaining partner Ruin blocks both guides");
                    var wait=new TextHints();delta.AddHints(2,module.Raid.Actors[2],wait);
                    Check(wait.Entries.Single().Text.Contains("Wait"),"Partner's Ruin produces wait hint");
                    module.Raid.Actors[3].Statuses.Clear();
                    for(int i=2;i<=3;++i)Near(DeltaSpots(module,delta,i).Single(),Final(8,-8),"Meeting only once both Ruins absent");
                }
                var ready=new TextHints();delta.AddHints(2,module.Raid.Actors[2],ready);
                Check(ready.Entries.Single().Text.Contains("Break"),"Ready hint after status removal");
                delta.OnUntethered(module.Raid.Actors[2],new ActorTetherInfo{ID=(uint)TetherID.HWLocalTether,Target=3});
                for(int i=2;i<=3;++i)Near(DeltaSpots(module,delta,i).Single(),Final(9,-15),"Actual untether event advances both partners to waiting point");
                var done=new TextHints();delta.AddHints(2,module.Raid.Actors[2],done);
                Check(done.Entries.Count==0,"No break hint after actual untether");

                var positions=Enumerable.Range(0,8).Select(i=>DeltaSpots(module,delta,i).Single()).ToArray();
                int Closest(int from)=>Enumerable.Range(0,8).Where(i=>i!=from).MinBy(i=>(positions[i]-positions[from]).LengthSq());
                int Farthest(int from)=>Enumerable.Range(0,8).Where(i=>i!=from).MaxBy(i=>(positions[i]-positions[from]).LengthSq());
                Check(Closest(near)==near1&&Closest(near1)==near2,"Actual distances give both intended near jumps");
                Check(Farthest(far)==far1&&Farthest(far1)==far2,"Actual distances give both intended far jumps");
                foreach(int source in new[]{near,far,near1,near2,far1,far2})
                {
                    float radius=source==near||source==far?8:4;
                    for(int i=0;i<8;++i)if(i!=source)
                    {
                        float distance=(positions[i]-positions[source]).Length();
                        if(distance<=radius)overlaps.Add($"source={source}, target={i}, distance={distance:F2}, radius={radius}");
                        else Check(true,"Initial and jump AOEs do not clip any other player");
                    }
                }
                DeltaStatus(module,delta,2,SID.ThriceComeRuin2);
                Near(DeltaSpots(module,delta,2).Single(),Final(9,-15),"Ruin after breaking cannot send player back to meeting");
            }
        }
        Check(overlaps.Count==0,"Delta AOE overlaps: "+string.Join("; ",overlaps));
    }
}
