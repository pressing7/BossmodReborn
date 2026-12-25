using BossMod;
using BossMod.Endwalker.Ultimate.TOP;

static partial class Program
{
    private static void Omega()
    {
        // World and In Line statuses can arrive in either order with different deadlines.
        var timing = new BossModule();
        var worlds = new P5OmegaNearDistantWorld(timing);
        var firstNear = timing.Raid.Actors[1];
        var secondFar = timing.Raid.Actors[2];
        var world = new ActorStatus { ID=(uint)SID.HelloNearWorld, ExpireAt=timing.WorldState.FutureTime(35) };
        worlds.OnStatusGain(firstNear,ref world);
        OmegaStatus(worlds,firstNear,SID.InLine1);
        OmegaStatus(worlds,secondFar,SID.InLine2);
        var farStatus = new ActorStatus { ID=(uint)SID.HelloDistantWorld, ExpireAt=timing.WorldState.FutureTime(50) };
        worlds.OnStatusGain(secondFar,ref farStatus);
        worlds.ShowFirst();
        Check(worlds.Activation==world.ExpireAt, "First world uses its own expiration");
        worlds.ShowSecond();
        Check(worlds.Activation==farStatus.ExpireAt, "Second world falls back to distant expiration when near is pending");
        OmegaPlayerSigns();
        for(int heading=0;heading<16;++heading)foreach(bool right in new[]{false,true})
        for(int near=0;near<8;++near)for(int far=0;far<8;++far)
        {
            if(near==far)continue;
            var module=new BossModule();
            var ndw=new P5OmegaNearDistantWorld(module);
            OmegaWorlds(ndw,module.Raid.Actors[near],module.Raid.Actors[far],SID.InLine1);
            ndw.ShowFirst();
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
            var distantCandidates=Spots(far);
            Check(distantCandidates.Length==2,"First distant holder sees both north and south candidates");
            Near(distantCandidates[0],Point(350,10),"Northern distant initial candidate leans away from the monitor by 10 degrees");
            Near(distantCandidates[1],Point(190,10),"Southern distant initial candidate retains its 10-degree offset");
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
            foreach(var distant in distantCandidates)
            {
                WPos[] positions=[Spots(near).Single(),distant,..expected];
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
                int farFirst=Farthest(1);
                Check(farFirst is 2 or 5&&Farthest(farFirst)==(farFirst==2?5:2),"Either distant starting choice hits both numbered players in opposite order");
                var monitorDirection=Angle.FromDirection(Point(90,1)-Center).ToDirection();
                Check((distant-Center).Dot(monitorDirection)<-1,"Both distant guide circles clear the monitor half-plane");
            }
            guide.OnEventCast(boss,new ActorCastEvent{Action=new(){ID=(uint)AID.OversampledWaveCannonAOE}});
            Check(Spots(near).Length==0&&Spots(far).Length==0,"Actual monitor event removes completed guides");
        }
        var missingModule=new BossModule();
        var missing=new P5OmegaOversampledWaveCannon(missingModule);
        missing.OnCastStarted(missingModule.PrimaryActor,new ActorCastInfo{Action=new(){ID=(uint)AID.DeltaOversampledWaveCannonL}});
        missing.DrawArenaForeground(0,missingModule.Raid.Actors[0]);
        Check(missingModule.Arena.Drawn.Count==0,"No Omega candidate guide without near/far component");
    }

    private static void OmegaStatus(P5OmegaNearDistantWorld ndw,Actor actor,SID id,ushort extra=0)
    {
        var status=new ActorStatus{ID=(uint)id,Extra=extra,ExpireAt=new DateTime(2026,12,6).AddSeconds(60)};
        actor.Statuses.RemoveAll(s=>s.ID==(uint)id);
        actor.Statuses.Add(status);
        ndw.OnStatusGain(actor,ref status);
    }

    private static void OmegaWorlds(P5OmegaNearDistantWorld ndw,Actor near,Actor far,SID order)
    {
        OmegaStatus(ndw,near,SID.HelloNearWorld);OmegaStatus(ndw,near,order);
        OmegaStatus(ndw,far,SID.HelloDistantWorld);OmegaStatus(ndw,far,order);
    }

    private static void OmegaPlayerSigns()
    {
        for(int heading=0;heading<16;++heading)foreach(bool right in new[]{false,true})
        for(int permutation=0;permutation<8;++permutation)
        {
            var module=new BossModule();
            for(int i=0;i<8;++i)module.Raid.Actors[i].InstanceID=(ulong)(9000+37*i);
            int[] roles=Enumerable.Range(0,8).Select(i=>(3*i+permutation)%8).ToArray();
            Actor Player(int role)=>module.Raid.Actors[roles[role]];
            void Mark(Sign sign,int role) => module.WorldState.Execute(new WaymarkState.OpSignChange(sign,role<0?0:Player(role).InstanceID));
            Mark(Sign.Attack1,2); // Old Sigma sign must not silently become an Omega assignment.
            var ndw=new P5OmegaNearDistantWorld(module);module.Components.Add(ndw);
            OmegaWorlds(ndw,Player(0),Player(1),SID.InLine1);
            OmegaWorlds(ndw,Player(6),Player(7),SID.InLine2);
            OmegaStatus(ndw,Player(4),SID.QuickeningDynamis,2);
            OmegaStatus(ndw,Player(5),SID.QuickeningDynamis,2);
            ndw.ShowFirst();
            float north=heading*22.5f,mirror=right?1:-1;
            var boss=new Actor(100,Center){Rotation=Angle.FromDirection(At(Center,north,1)-Center)};
            var first=new P5OmegaOversampledWaveCannon(module);
            first.OnCastStarted(boss,new ActorCastInfo{Action=new(){ID=(uint)(right?AID.DeltaOversampledWaveCannonR:AID.DeltaOversampledWaveCannonL)}});
            WPos Point(float cw,float radius)=>At(Center,north+mirror*cw,radius);
            WPos[] Spots(BossComponent guide,int role)
            {
                module.Arena.Drawn.Clear();guide.DrawArenaForeground(roles[role],Player(role));
                return module.Arena.Drawn.ToArray();
            }
            Check(ndw.HaveDebuffs,"Omega order and world status callbacks populate assignments");
            Check(ndw.PlayerSign(Player(2))==null&&Spots(first,2).Length==6,"Unchanged previous-mechanic attack mark retains all original candidates");
            Mark(Sign.Attack2,3);
            Near(Spots(first,3).Single(),Point(190,19),"Attack2 gets southern far bait, preserving the 10-degree monitor offset");
            Check(Spots(first,6).Length==6,"Partial signs cannot infer an unmarked player's role");
            Mark(Sign.Bind1,4);Mark(Sign.Bind2,5);
            foreach(int role in new[]{4,5})
            {
                var points=Spots(first,role);
                Check(points.Length==2,"Both bind signs see both monitor-side candidates");
                Near(points[0],Point(45,15),"Northern monitor candidate is shared by both bind signs");
                Near(points[1],Point(135,15),"Southern monitor candidate is shared by both bind signs");
                var bindHints=new TextHints();first.AddHints(roles[role],Player(role),bindHints);
                Check(bindHints.Entries.Any(e=>e.Text.Contains("북·남 후보")),"Bind hint offers both sides instead of a fixed north/south assignment");
            }
            var initialFar=Spots(first,1);
            Check(initialFar.Length==2,"First distant holder retains both choices when player marks are present");
            Near(initialFar[0],Point(350,10),"First distant northern candidate with signs");
            Near(initialFar[1],Point(190,10),"First distant southern candidate with signs");
            Check(Spots(first,6).Length==6,"One stale sign prevents premature unmarked assignment");
            Mark(Sign.Attack1,-1);ndw.Update();Mark(Sign.Attack1,2);
            Near(Spots(first,2).Single(),Point(350,19),"Fresh attack1 gets northern far bait");
            foreach(int role in new[]{6,7})
            {
                var points=Spots(first,role);Check(points.Length==2,"Complete assignments leave two near candidates for unmarked players");
                Near(points[0],Point(280,19),"First near candidate retains 10-degree spacing");
                Near(points[1],Point(260,19),"Second near candidate retains 10-degree spacing");
            }
            var hints=new TextHints();first.AddHints(roles[2],Player(2),hints);
            Check(hints.Entries.Any(e=>e.Text.Contains("숫자 1")&&e.Text.Contains("북쪽")),"Attack1 has a matching personal hint");
            Mark(Sign.Attack1,6);
            Near(Spots(first,6).Single(),Point(350,19),"Sign transfer updates the new holder without restarting the mechanic");
            Check(Spots(first,2).Length==2,"Old sign holder reverts to the remaining near candidates");
            Mark(Sign.Attack1,2);Mark(Sign.Attack3,2);
            Check(ndw.PlayerSign(Player(2))==null&&Spots(first,2).Length==6,"Conflicting fresh signs do not arbitrarily choose one");
            Mark(Sign.Attack3,-1);
            Mark(Sign.Bind1,-1);
            Check(Spots(first,4).Length==6&&Spots(first,6).Length==6,"Removal restores the fallback for unresolved players");
            Mark(Sign.Attack6,4);
            Check(Spots(first,4).Length==6,"Attack6 is not interpreted as attack1 or a bind sign");
            Mark(Sign.Attack6,-1);Mark(Sign.Bind1,4);
            OmegaStatus(ndw,Player(4),SID.QuickeningDynamis,1);
            Check(Spots(first,4).Length==6&&Spots(first,6).Length==6,"Monitor assignment requires the diagram's two Dynamis stacks");
            OmegaStatus(ndw,Player(4),SID.QuickeningDynamis,2);
            Mark(Sign.Attack1,0);
            Near(Spots(first,0).Single(),Point(270,10),"Current near debuff takes precedence over a misplaced attack mark");
            Check(Spots(first,6).Length==6,"A sign on an initial world holder cannot complete the inferred assignment");
            Mark(Sign.Attack1,2);
            Check(ndw.PlayerSign(new Actor(0))==null,"Zero instance ID never matches an empty sign slot");
            module.Arena.Drawn.Clear();first.DrawArenaForeground(-1,Player(2));first.DrawArenaForeground(8,Player(2));
            Check(module.Arena.Drawn.Count==0,"Non-party viewpoints get no personal position");
            void Hit(AID id,int role)=>ndw.OnEventCast(boss,new ActorCastEvent{Action=new(){ID=(uint)id},MainTargetID=Player(role).InstanceID});
            Hit(AID.HelloNearWorld,0);Hit(AID.HelloNearWorldJump,6);
            Check(ndw.NearWorld==Player(6)&&ndw.InitialNearWorld==Player(0),"Initial assignment stays separate from the changing near-chain recipient");
            Check(Spots(first,0).Length==0&&Spots(first,6).Length==0,"Completed near players are not sent back to initial positions");
            Check(Spots(first,7).Length==2,"Unresolved near recipient retains both candidates");
            Hit(AID.HelloDistantWorld,1);Hit(AID.HelloDistantWorldJump,2);
            Check(Spots(first,1).Length==0&&Spots(first,2).Length==0,"Completed far players stop receiving position guides");
            Near(Spots(first,3).Single(),Point(190,19),"Unresolved second far remains assigned south after first jump");
            first.OnEventCast(boss,new ActorCastEvent{Action=new(){ID=(uint)AID.OversampledWaveCannonAOE}});
            Check(Spots(first,3).Length==0,"Monitor resolution ends first-set guides");

            ndw.ShowSecond();
            Check(ndw.NumNearJumpsDone==0&&ndw.NumDistantJumpsDone==0&&ndw.CanGuide(roles[2]),"Second set resets counters and completed-player flags");
            Check(ndw.InitialNearWorld==Player(6)&&ndw.InitialDistantWorld==Player(7),"Second set selects InLine2 holders from actual status events");
            var second=new P5OmegaBlaster(module);
            OmegaStatus(ndw,Player(4),SID.QuickeningDynamis,3);
            OmegaStatus(ndw,Player(5),SID.QuickeningDynamis,3);
            var eligible=new ActorStatus{ID=(uint)SID.QuickeningDynamis,Extra=3};
            second.OnStatusGain(Player(4),ref eligible);second.OnStatusGain(Player(5),ref eligible);
            Check(!second.ForbiddenPlayers[roles[4]]&&!second.ForbiddenPlayers[roles[5]],"Three-stack players remain eligible to take blaster tethers");
            Check(Spots(second,2).Length==0,"No guessed second-set orientation before tethers appear");
            var source=new Actor(200,At(Center,north,20));
            second.CurrentBaits.Add(new(source,Player(4))); // Other eligible player has not taken their tether yet.
            var forward=At(Center,north,1)-Center;var west=forward.OrthoL();var east=forward.OrthoR();
            WPos[] farEnds=[Center+19*west,Center+19*east];
            foreach(int role in new[]{2,3})
            {
                var points=Spots(second,role);Check(points.Length==2,"Both numbered players see BOTH far endpoints in the second set");
                Near(points[0],farEnds[0],"Second-set west far candidate");Near(points[1],farEnds[1],"Second-set east far candidate");
            }
            foreach(int role in new[]{4,5})
            {
                var points=Spots(second,role);Check(points.Length==2,"Both three-stack players see two tether candidates, including before taking the tether");
                Near(points[0],Center+16*forward+10*west,"Northwest blaster candidate");
                Near(points[1],Center+16*forward+10*east,"Northeast blaster candidate");
            }
            Near(Spots(second,6).Single(),Center-10*forward,"Second initial near holder remains south10");
            Check(Spots(second,7).Length==2,"Second initial distant holder retains both inner candidates");
            Near(Spots(second,7)[0],Center+10*west,"Second distant starts west10");
            Near(Spots(second,7)[1],Center+10*east,"Second distant starts east10");
            foreach(int role in new[]{0,1})
            {
                var points=Spots(second,role);Check(points.Length==2,"Other second-set players see only the two near candidates");
                Near(points[0],Center-18*forward+5*west,"Southwest near candidate");
                Near(points[1],Center-18*forward+5*east,"Southeast near candidate");
            }
            OmegaStatus(ndw,Player(5),SID.QuickeningDynamis,2);
            Check(Spots(second,0).Length==4,"Unmarked candidates stay broad until both tether baiters are identifiable");
            OmegaStatus(ndw,Player(5),SID.QuickeningDynamis,3);
            foreach(int farSide in new[]{-1,1})
            {
                WPos[] positions=[Center-10*forward,Center+farSide*10*west,
                    ..farEnds,Center-18*forward+5*west,Center-18*forward+5*east,
                    Center+16*forward+10*west,Center+16*forward+10*east];
                for(int from=0;from<8;++from)for(int target=0;target<8;++target)
                    if(from!=target)Check((positions[from]-positions[target]).Length()>(from<2?8:from<6?4:15),"Second-set world, jump and blaster circles do not clip other assigned players");
                int Farthest(int from)=>Enumerable.Range(0,8).Where(i=>i!=from).MaxBy(i=>(positions[i]-positions[from]).LengthSq());
                int distant=Farthest(1);
                Check(distant is 2 or 3&&Farthest(distant)==(distant==2?3:2),"Either initial distant choice transfers through both attack endpoints");
                // The original near-holder position is a pre-hit position: this
                // test does not assume that holder stays still during later jumps.
            }
            Mark(Sign.Attack2,-1);
            Check(Spots(second,3).Length==4&&Spots(second,0).Length==4,"Missing second-set assignment restores the original four choices");
            Check(Spots(second,2).Length==2,"Known attack1 still sees its two endpoints during partial reassignment");
            Mark(Sign.Attack2,3);
            second.CurrentBaits.Add(new(source,Player(2)));
            Near(Spots(second,2)[0],Center+16*forward+10*west,"Actual tether targeting takes precedence over a numeric mark");
            Check(Spots(second,0).Length==4,"A marked tether target is not counted as an assigned far baiter");
            second.CurrentBaits.RemoveAt(1);
            Mark(Sign.Attack1,6);
            Near(Spots(second,6).Single(),Center-10*forward,"Second-set initial debuff takes precedence over a sign");
            Mark(Sign.Attack1,2);
            Hit(AID.HelloDistantWorld,7);Hit(AID.HelloDistantWorldJump,2);
            Check(Spots(second,7).Length==0&&Spots(second,2).Length==0,"Second-set completed holders do not get replacement position guides");
            Check(Spots(second,3).Length==2,"The remaining numbered player still sees both ends");
            second.CurrentBaits.Clear();
            Check(Spots(second,3).Length==0,"No blaster guide after tether geometry disappears");
        }
        // Production WaymarkState commands exercise independent live/replay worlds.
        // This is reconstruction/isolation coverage, not a run of an in-game replay file.
        var live=new BossModule();var replay=new BossModule();
        for(int i=0;i<8;++i)live.Raid.Actors[i].InstanceID=replay.Raid.Actors[i].InstanceID=(ulong)(71000+19*i);
        live.WorldState.Execute(new WaymarkState.OpSignChange(Sign.Bind1,live.Raid.Actors[3].InstanceID));
        foreach(var operation in live.WorldState.Waymarks.CompareToInitial())replay.WorldState.Execute(operation);
        var liveOmega=new P5OmegaNearDistantWorld(live);var replayOmega=new P5OmegaNearDistantWorld(replay);
        WorldState.Operation[] changes=[new WaymarkState.OpSignChange(Sign.Bind1,0),new WaymarkState.OpSignChange(Sign.Bind1,live.Raid.Actors[4].InstanceID),new WaymarkState.OpSignChange(Sign.Attack1,live.Raid.Actors[2].InstanceID),new WaymarkState.OpSignChange(Sign.Attack8,live.Raid.Actors[6].InstanceID),new WaymarkState.OpSignChange(Sign.Attack1,0)];
        foreach(var operation in changes)
        {
            live.WorldState.Execute(operation);replay.WorldState.Execute(operation);
            for(int slot=0;slot<8;++slot)
                Check(liveOmega.PlayerSign(live.Raid.Actors[slot])==replayOmega.PlayerSign(replay.Raid.Actors[slot]),"Replayed sign operations produce the same per-actor assignment");
        }
        live.WorldState.Execute(new WaymarkState.OpSignChange(Sign.Attack2,live.Raid.Actors[5].InstanceID));
        Check(liveOmega.PlayerSign(live.Raid.Actors[5])==Sign.Attack2&&replayOmega.PlayerSign(replay.Raid.Actors[5])==null,"Replay cannot read the separate live world's signs");
    }

}
