using BossMod;
using BossMod.Endwalker.Ultimate.TOP;

static partial class Program
{
    private static WPos[] SigmaSpots(BossModule module,P5Sigma sigma,int slot)
    {
        module.Arena.Drawn.Clear();sigma.DrawArenaForeground(slot,module.Raid.Actors[slot]);
        return module.Arena.Drawn.ToArray();
    }

    private static void Sigma()
    {
        SigmaFinal();
        SigmaPlayerSigns();
        SigmaSetupSpots();
        // Pair members deliberately do not follow party-list order.
        int[] slots=[5,1,7,3,0,6,2,4];
        IconID[] icons=[IconID.PartySynergyCircle,IconID.PartySynergyTriangle,IconID.PartySynergySquare,IconID.PartySynergyCross];
        for(int bossSector=0;bossSector<8;++bossSector)
        for(int doubles=0;doubles<16;++doubles)
        {
            if(System.Numerics.BitOperations.PopCount((uint)doubles)!=2)continue;
            for(int marked=0;marked<4;++marked)for(int rows=0;rows<16;++rows)
            foreach(bool remote in new[]{false,true})
            {
                var module=new BossModule();var sigma=new P5Sigma(module);module.Components.Add(sigma);
                var north=At(Center,bossSector*45,1)-Center;
                var boss=new Actor(100,Center+20*north){OID=(uint)OID.BossP5};
                var arm=new Actor(101,Center-20*north){OID=(uint)OID.RightArmUnit};
                if((rows&1)==0){sigma.OnActorPlayActionTimelineEvent(boss,0x1E43);sigma.OnActorPlayActionTimelineEvent(arm,0x1E43);}
                else{sigma.OnActorPlayActionTimelineEvent(arm,0x1E43);sigma.OnActorPlayActionTimelineEvent(boss,0x1E43);}
                var glitch=new ActorStatus{ID=(uint)(remote?SID.RemoteGlitch:SID.MidGlitch)};
                sigma.OnStatusGain(module.Raid.Actors[0],ref glitch);
                int[] expected=new int[8];var markedSlots=new List<int>();
                int doubleOrder=0,singleOrder=0;
                for(int pair=0;pair<4;++pair)
                {
                    int a=slots[pair*2],b=slots[pair*2+1];
                    bool aUpper=(rows&(1<<pair))==0;
                    float x=-4.5f+3*pair;
                    module.Raid.Actors[a].Position=Center+x*north.OrthoR()-(aUpper?4:7)*north;
                    module.Raid.Actors[b].Position=Center+x*north.OrthoR()-(aUpper?7:4)*north;
                    sigma.OnTethered(module.Raid.Actors[a],new ActorTetherInfo{ID=(uint)TetherID.PartySynergy,Target=(ulong)b});
                    foreach(int slot in new[]{b,a})
                    {
                        sigma.OnEventIcon(module.Raid.Actors[slot],(uint)icons[pair],(ulong)slot);
                        Check(sigma.Players[slot].Order==pair+1,"Sigma circle/triangle/square/cross order");
                        var candidates=SigmaSpots(module,sigma,slot);
                        Check(candidates.Length==2,"Sigma initial lineup shows both row candidates");
                        Near(candidates[0],Center+x*north.OrthoR()-4*north,"Sigma upper row S4");
                        Near(candidates[1],Center+x*north.OrthoR()-7*north,"Sigma lower row S7");
                    }
                    if((doubles&(1<<pair))!=0)
                    {
                        markedSlots.Add(a);markedSlots.Add(b);
                        int upper=aUpper?a:b,lower=aUpper?b:a;
                        expected[upper]=doubleOrder==0?0:270;
                        expected[lower]=doubleOrder==0?180:90;
                        ++doubleOrder;
                    }
                    else
                    {
                        bool aMarked=(marked&(1<<singleOrder))==0;
                        int markedSlot=aMarked?a:b,unmarkedSlot=aMarked?b:a;
                        markedSlots.Add(markedSlot);
                        expected[markedSlot]=singleOrder==0?225:135;
                        expected[unmarkedSlot]=singleOrder==0?45:315;
                        ++singleOrder;
                    }
                }
                if((rows&2)!=0)markedSlots.Reverse();
                foreach(int slot in markedSlots)sigma.OnEventIcon(module.Raid.Actors[slot],(uint)IconID.SigmaWaveCannon,(ulong)slot);
                for(int slot=0;slot<8;++slot)
                {
                    var point=SigmaSpots(module,sigma,slot).Single();
                    Near(point,At(Center,bossSector*45+expected[slot],remote?19:11),"Sigma marked and unmarked spread assignment");
                    Near(Center+sigma.Players[slot].SpreadAngle.ToDirection(),At(Center,bossSector*45+expected[slot],1),"SpreadAngle stores absolute direction");
                    var partner=SigmaSpots(module,sigma,sigma.Players[slot].PartnerSlot).Single();
                    Check(MathF.Abs((point-partner).Length()-(remote?38:22))<0.001f,"Each symbol pair remains diametrically opposite at correct glitch distance");
                }
                Check(expected.Distinct().Count()==8,"Exactly one player per spread direction");
                sigma.OnEventCast(boss,new ActorCastEvent{Action=new(){ID=(uint)AID.SigmaWaveCannonAOE}});
                for(int slot=0;slot<8;++slot)
                {
                    Check(SigmaSpots(module,sigma,slot).Length==0,"Spread guides stop after actual wave resolution");
                    // Tower assignments must not depend on where people move after spreading.
                    module.Raid.Actors[slot].Position=Center;
                }
                if(rows==0&&marked==0)
                    for(int rotation=0;rotation<16;++rotation)
                        SigmaTowers(module,sigma,remote,rotation*22.5f);
            }
        }
    }

    private static void SigmaFinal()
    {
        for(int heading=0;heading<16;++heading)foreach(bool clockwise in new[]{false,true})
        {
            var module=new BossModule();
            float start=heading*22.5f,sign=clockwise?1:-1;
            var lasers=new P5SigmaRearLasers(module) {
                StartingDir=Angle.FromDirection(At(Center,start,1)-Center),
                Rotation=(clockwise?-9f:9f).Degrees()
            };
            module.Components.Add(lasers);
            var guide=new P5SigmaNearDistantWorld(module) { NearWorld=module.Raid.Actors[0],DistantWorld=module.Raid.Actors[1] };
            WPos[] Spots(int slot)
            {
                module.Arena.Drawn.Clear();guide.DrawArenaForeground(slot,module.Raid.Actors[slot]);
                return module.Arena.Drawn.ToArray();
            }
            Near(Spots(0).Single(),At(Center,start+90*sign,19),"Legacy Sigma near initial radius19 at quarter turn");
            var far=Spots(1);
            Check(far.Length==2,"Far holder has two symmetric starting choices");
            Near(far[0],At(Center,start+180,10),"Original far initial radius10 opposite laser start");
            Near(far[1],At(Center,start,10),"Added far initial radius10 on the opposite side");
            WPos[] common=[At(Center,start,19),At(Center,start+54*sign,19),At(Center,start+36*sign,19)];
            WPos[] extra=[At(Center,start+180,19),At(Center,start+180+45*sign,19),At(Center,start+180-45*sign,19)];
            for(int slot=2;slot<8;++slot)
            {
                var candidates=Spots(slot);
                Check(candidates.Length==3,"No Dynamis gives three final candidates");
                for(int j=0;j<3;++j)Near(candidates[j],common[j],"Legacy common Sigma candidate");
                var status=new ActorStatus{ID=(uint)SID.QuickeningDynamis};
                guide.OnStatusGain(module.Raid.Actors[slot],ref status);
                candidates=Spots(slot);
                Check(candidates.Length==6,"Dynamis gives six final candidates");
                for(int j=0;j<3;++j)
                {
                    Near(candidates[j],common[j],"Dynamis preserves common candidates");
                    Near(candidates[j+3],extra[j],"Dynamis adds opposite-side candidates");
                }
            }
            var missingModule=new BossModule();
            var missing=new P5SigmaNearDistantWorld(missingModule);
            missing.DrawArenaForeground(0,missingModule.Raid.Actors[0]);
            Check(missingModule.Arena.Drawn.Count==0,"No final candidates without laser component");
        }
    }

    private static void SigmaPlayerSigns()
    {
        Sign[] signs=[Sign.Attack1,Sign.Attack2,Sign.Attack3,Sign.Bind1,Sign.Bind2,Sign.Bind3];
        for(int heading=0;heading<16;++heading)foreach(bool clockwise in new[]{false,true})
        {
            float north=heading*22.5f,rotation=clockwise?1:-1;
            var module=new BossModule();
            // IDs deliberately differ from party slots, including the viewed player's ID.
            for(int slot=0;slot<8;++slot)module.Raid.Actors[slot].InstanceID=(ulong)(1000+17*slot);
            void Mark(Sign sign,int slot) => module.WorldState.Execute(new WaymarkState.OpSignChange(sign,slot<0?0:module.Raid.Actors[slot].InstanceID));
            Mark(Sign.Attack1,2); // A leftover from the previous mechanic.
            var lasers=new P5SigmaRearLasers(module);
            module.Components.Add(lasers);
            var rear=new Actor(9000) { OID=(uint)OID.RearPowerUnit,Rotation=Angle.FromDirection(At(Center,north+180,1)-Center) };
            lasers.OnEventIcon(rear,(uint)(clockwise?IconID.RotateCW:IconID.RotateCCW),0);
            var guide=new P5SigmaNearDistantWorld(module);
            void Status(int slot,SID id)
            {
                var status=new ActorStatus { ID=(uint)id,ExpireAt=new DateTime(2026,12,6).AddSeconds(30) };
                module.Raid.Actors[slot].Statuses.Add(status);
                guide.OnStatusGain(module.Raid.Actors[slot],ref status);
            }
            Status(0,SID.HelloNearWorld);Status(1,SID.HelloDistantWorld);
            WPos[] Spots(int slot)
            {
                module.Arena.Drawn.Clear();guide.DrawArenaForeground(slot,module.Raid.Actors[slot]);
                return module.Arena.Drawn.ToArray();
            }
            Near(Spots(0).Single(),At(Center,north-90*rotation,19),"Near holder starts opposite beam rotation, relative to Omega F");
            Check(Spots(1).Length==2,"Distant holder gets both radius10 choices");
            Near(Spots(1)[0],At(Center,north,10),"Distant holder may start toward Omega F");
            Near(Spots(1)[1],At(Center,north+180,10),"Distant holder may start opposite Omega F");
            Check(Spots(2).Length==3,"Unchanged previous-mechanic attack mark does not assign Sigma");
            Mark(Sign.Attack1,-1);lasers.Update();Mark(Sign.Attack1,2);
            Near(Spots(2).Single(),At(Center,north+180,19),"Reapplied attack1 selects first far jump");
            Check(Spots(3).Length==3,"Sequential marking leaves other players' fallback intact");
            float[] angles=[north+180,north+180+54*rotation,north+180+36*rotation,north-45,north,north+45];
            for(int i=1;i<signs.Length;++i)Mark(signs[i],i+2);
            Check(Spots(5).Length==3,"Bind without Dynamis is rejected");
            for(int slot=5;slot<8;++slot)Status(slot,SID.QuickeningDynamis);
            for(int i=0;i<signs.Length;++i)
                Near(Spots(i+2).Single(),At(Center,angles[i],19),"Actual sign resolves exactly one personal point for both rotations");
            // These checks are independent of Rotation: Bind1 always stays to F's left.
            Check((Spots(5).Single()-Center).Dot((At(Center,north,1)-Center).OrthoL())>0,"Bind1 always on Omega F's left");
            Check((Spots(7).Single()-Center).Dot((At(Center,north,1)-Center).OrthoR())>0,"Bind3 always on Omega F's right");

            var setup=new P5SigmaDoubleAOEs(module);
            string Setup(int slot)
            {
                var hints=new TextHints();setup.AddHints(slot,module.Raid.Actors[slot],hints);
                return string.Join(" ",hints.Entries.Select(e=>e.Text));
            }
            Check(Setup(0).Contains("근거리: 오메가 F 반대쪽"),"Near setup goes away from F");
            Check(Setup(1).Contains("원거리: 오메가 F 쪽 또는 반대쪽"),"Distant setup allows either side");
            Check(Setup(2).Contains("숫자: 오메가 F 반대쪽"),"Attack setup goes away from F");
            Check(Setup(5).Contains("속박: 오메가 F 쪽"),"Bind setup goes toward F");
            Check(Setup(5).Contains("회전 반대편"),"Setup tells players to wait opposite beam rotation");

            Mark(Sign.Attack2,-1);
            Check(Spots(3).Length==3,"Removing a mark immediately restores original candidates");
            Mark(Sign.Attack2,4); // Incomplete move: player4 temporarily has two signs.
            Check(Spots(4).Length==3,"Two marks on one actor do not choose an arbitrary assignment");
            Mark(Sign.Attack3,-1);
            Near(Spots(4).Single(),At(Center,angles[1],19),"Moved marker follows InstanceID instead of original party slot");
            Mark(Sign.Attack3,3);
            Near(Spots(3).Single(),At(Center,angles[2],19),"Replacing signs updates both personal assignments");
            Mark(Sign.Attack3,-1);Mark(Sign.Attack2,-1);Mark(Sign.Attack2,3);Mark(Sign.Attack3,4);

            Mark(Sign.Bind1,-1);Mark(Sign.Attack6,5);
            Check(Spots(5).Length==6,"Attack6 is not confused with Bind1 or attack1");
            Mark(Sign.Attack6,-1);Mark(Sign.Bind1,5);
            Mark(Sign.Bind1,-1);Mark(Sign.Ignore1,5);
            Check(Spots(5).Length==6,"Unrelated mark preserves all original Dynamis candidates");
            Mark(Sign.Ignore1,-1);Mark(Sign.Bind1,5);
            Check(lasers.PlayerSign(new Actor(0))==null,"Empty actor ID cannot match missing marks");
            guide.DrawArenaForeground(-1,module.Raid.Actors[0]);
            guide.DrawArenaForeground(8,module.Raid.Actors[0]);
            var outside=new Actor(50000);var dynamicStatus=new ActorStatus{ID=(uint)SID.QuickeningDynamis};
            guide.OnStatusGain(outside,ref dynamicStatus);

            // The final state deactivates the laser component before the near/far hits.
            module.Components.Remove(lasers);
            Mark(Sign.Bind2,-1);
            Check(Spots(6).Length==6,"Marker removal still updates after laser component deactivation");
            Mark(Sign.Bind2,6);
            Near(Spots(6).Single(),At(Center,north,19),"Late marker still resolves after laser component deactivation");
            void Hit(AID id,int slot) => guide.OnEventCast(rear,new ActorCastEvent{Action=new(){ID=(uint)id},MainTargetID=module.Raid.Actors[slot].InstanceID});
            Hit(AID.HelloNearWorld,0);
            Check(Spots(0).Length==0,"Initial near holder guide ends on actual hit");
            Hit(AID.HelloNearWorldJump,3);
            Check(guide.NearWorld==module.Raid.Actors[3],"Production base tracks the first near recipient");
            Check(Spots(3).Length==0,"First near recipient is not sent back to initial holder's point");
            Near(Spots(4).Single(),At(Center,angles[2],19),"Unresolved second near recipient stays assigned");
            Hit(AID.HelloDistantWorld,1);Hit(AID.HelloDistantWorldJump,2);
            Check(Spots(1).Length==0&&Spots(2).Length==0,"Completed far players stop receiving stand guides");
            Near(Spots(6).Single(),At(Center,north,19),"Second far recipient remains at Omega F side");
        }
        // Separate worlds model the live/replay boundary using production sign operations.
        // This checks state isolation and reconstruction, not execution of a replay file.
        var live=new BossModule();var replay=new BossModule();
        for(int i=0;i<8;++i)live.Raid.Actors[i].InstanceID=replay.Raid.Actors[i].InstanceID=(ulong)(500+i);
        live.WorldState.Execute(new WaymarkState.OpSignChange(Sign.Bind2,503));
        foreach(var op in live.WorldState.Waymarks.CompareToInitial())replay.WorldState.Execute(op);
        var liveSigns=new P5SigmaRearLasers(live);var replaySigns=new P5SigmaRearLasers(replay);
        Check(liveSigns.PlayerSign(live.Raid.Actors[3])==null&&replaySigns.PlayerSign(replay.Raid.Actors[3])==null,"Both worlds reject the same initial leftover sign");
        WorldState.Operation[] changes=[new WaymarkState.OpSignChange(Sign.Bind2,0),new WaymarkState.OpSignChange(Sign.Bind2,504),new WaymarkState.OpSignChange(Sign.Attack8,505),new WaymarkState.OpSignChange(Sign.Bind2,0)];
        foreach(var op in changes)
        {
            live.WorldState.Execute(op);replay.WorldState.Execute(op);
            for(int i=0;i<8;++i)
                Check(liveSigns.PlayerSign(live.Raid.Actors[i])==replaySigns.PlayerSign(replay.Raid.Actors[i]),"Replayed sign operations produce identical actor-specific results");
        }
        live.WorldState.Execute(new WaymarkState.OpSignChange(Sign.Attack1,506));
        Check(liveSigns.PlayerSign(live.Raid.Actors[6])==Sign.Attack1&&replaySigns.PlayerSign(replay.Raid.Actors[6])==null,"Replay does not read live world's player signs");
        var emptyModule=new BossModule();var emptyLasers=new P5SigmaRearLasers(emptyModule);emptyModule.Components.Add(emptyLasers);
        var emptyGuide=new P5SigmaNearDistantWorld(emptyModule);
        emptyGuide.DrawArenaForeground(2,emptyModule.Raid.Actors[2]);
        Check(emptyModule.Arena.Drawn.Count==0,"Earlier tracking activation cannot show points before laser orientation arrives");
    }

    private static void SigmaSetupSpots()
    {
        for(int heading=0;heading<16;++heading)foreach(bool clockwise in new[]{false,true})
        foreach(bool blades in new[]{false,true})foreach(float bossRadius in new[]{0f,10f,12f})
        {
            float north=heading*22.5f,turn=clockwise?1:-1;
            var module=new BossModule();
            for(int slot=0;slot<8;++slot)module.Raid.Actors[slot].InstanceID=(ulong)(8000+slot*23);
            var lasers=new P5SigmaRearLasers(module);module.Components.Add(lasers);
            var setup=new P5SigmaDoubleAOEs(module);
            module.Raid.Actors[0].Statuses.Add(new(){ID=(uint)SID.HelloNearWorld});
            module.Raid.Actors[1].Statuses.Add(new(){ID=(uint)SID.HelloDistantWorld});
            Sign[] signs=[Sign.Attack1,Sign.Attack2,Sign.Attack3,Sign.Bind1,Sign.Bind2,Sign.Bind3];
            for(int i=0;i<signs.Length;++i)
            {
                module.WorldState.Execute(new WaymarkState.OpSignChange(signs[i],module.Raid.Actors[i+2].InstanceID));
                if(i>=3)module.Raid.Actors[i+2].Statuses.Add(new(){ID=(uint)SID.QuickeningDynamis});
            }
            WPos[] Spots(int slot)
            {
                module.Arena.Drawn.Clear();setup.DrawArenaForeground(slot,module.Raid.Actors[slot]);
                return module.Arena.Drawn.ToArray();
            }
            Check(Spots(1).Length==0,"No setup points before the laser and F geometry are known");
            var south=Angle.FromDirection(At(Center,north+180,1)-Center);
            var rear=new Actor(9000,Center){OID=(uint)OID.RearPowerUnit,Rotation=south};
            lasers.OnEventIcon(rear,(uint)(clockwise?IconID.RotateCW:IconID.RotateCCW),0);
            Check(Spots(1).Length==0,"No guessed setup points before Omega F appears");
            var omega=new Actor(9001,At(Center,north,bossRadius)) {
                OID=(uint)OID.BossP5,Rotation=south,ModelState=new(){ModelState=(byte)(blades?4:0)}
            };
            setup.OnActorPlayActionTimelineEvent(omega,0x1E43);
            var northDir=At(Center,north,1)-Center;
            var right=northDir.OrthoR();
            float along=MathF.Sqrt(19*19-6.75f*6.75f);
            var waitNorth=Center+along*northDir-turn*6.75f*right;
            var laneNorth=Center+along*northDir-turn*2.5f*right;
            var beam=new AOEShapeRect(25,6,25);
            for(int pulses=0;pulses<=5;++pulses)
            {
                if(pulses>0)lasers.OnEventCast(rear,new ActorCastEvent {Action=new(){ID=(uint)(pulses==1?AID.RearLasersFirst:AID.RearLasersRest)}});
                bool entered=blades&&pulses>=2;
                var expectedNorth=entered?laneNorth:waitNorth;
                var expectedSouth=Center-(expectedNorth-Center);
                var nextBeam=Angle.FromDirection(At(Center,north+180+9*turn*pulses,1)-Center);
                for(int slot=0;slot<8;++slot)
                {
                    var points=Spots(slot);
                    Check(points.Length==(slot==1?2:1),"Known Sigma roles get one setup point; far gets both");
                    if(slot==1)
                    {
                        Near(points[0],expectedNorth,"Far setup north candidate follows the weapon stage");
                        Near(points[1],expectedSouth,"Far setup south candidate is exactly symmetric");
                    }
                    else Near(points[0],slot>=5?expectedNorth:expectedSouth,"Bind goes F side, attack and near go opposite");
                    foreach(var point in points)
                    {
                        Check((point-Center).Length()<19.1f,"Setup point stays by the wall without leaving the arena");
                        if(pulses==0)Near(new WPos((point-Center).Length(),0),new WPos(19,0),"Initial setup is radius19");
                        for(int rim=0;rim<16;++rim)
                        {
                            var edge=point+(At(Center,rim*22.5f,0.5f)-Center);
                            Check(!beam.Check(edge,Center,nextBeam),"Entire guide circle clears the next rotating laser pulse");
                            if(!blades||entered)
                                foreach(var aoe in setup.AOEs)
                                    Check(!aoe.Check(edge),"Entire staff hold/blade entry circle clears actual Omega F AOEs");
                        }
                    }
                }
                var hints=new TextHints();setup.AddHints(5,module.Raid.Actors[5],hints);
                Check(hints.Entries.Any(e=>e.Text.Contains(!blades?"대기점 유지":entered?"안전 통로로 이동":"레이저 옆 대기")),"Text follows the displayed hold/enter stage");
                if(entered)
                {
                    for(int step=0;step<=12;++step)
                    {
                        var point=WPos.Lerp(waitNorth,laneNorth,step/12f);
                        Check(!beam.Check(point,Center,nextBeam),"Direct entry path does not cross the next laser pulse");
                    }
                }
            }
            setup.OnEventCast(omega,new ActorCastEvent {Action=new(){ID=(uint)(blades?AID.SuperliminalSteel:AID.OptimizedBlizzard)}});
            Check(Spots(1).Length==0,"Setup points stop on actual F attack resolution");
        }
        // Reversing the far starting point reverses the two recipients, without changing their places.
        foreach(float start in new[]{0f,180f})
        {
            WPos[] party=[At(Center,270,19),At(Center,start,10),At(Center,180,19),At(Center,234,19),At(Center,216,19),At(Center,315,19),At(Center,0,19),At(Center,45,19)];
            int first=Enumerable.Range(0,8).Where(i=>i!=1).MaxBy(i=>(party[i]-party[1]).LengthSq());
            int second=Enumerable.Range(0,8).Where(i=>i!=first).MaxBy(i=>(party[i]-party[first]).LengthSq());
            Check(first==(start==0?2:6)&&second==(start==0?6:2),"Both far starting candidates hit attack1 and bind2 in opposite orders");
        }
    }

    private static void SigmaTowers(BossModule module,P5Sigma sigma,bool remote,float diagramRotation)
    {
        // Synthetic asymmetric layouts exercise the legacy centroid axis. These are
        // not a claim about exact in-game tower distances; the assignment uses signs only.
        (float x,float north,int count,int[] sectors)[] pattern=remote
            ? [(-6,9,2,[0,1]),(6,9,2,[2,3]),(-12,1,1,[6]),(12,1,1,[4]),(0,-12,2,[5,7])]
            : [(-6,9,1,[0]),(6,9,1,[2]),(-12,1,2,[6,1]),(12,1,2,[4,3]),(-6,-9,1,[5]),(6,-9,1,[7])];
        var diagramNorth=At(Center,diagramRotation,1)-Center;
        WPos Position(int i)=>Center+pattern[i].x*diagramNorth.OrthoR()+pattern[i].north*diagramNorth;
        var towers=new P5SigmaTowers(module);
        WPos[] Spots(int slot)
        {
            module.Arena.Drawn.Clear();towers.DrawArenaForeground(slot,module.Raid.Actors[0]);
            return module.Arena.Drawn.ToArray();
        }
        // Reverse/rotate spawn order, ensuring that no ordering in the actor list is required.
        int offset=(int)(diagramRotation/22.5f)%pattern.Length;
        for(int n=0;n<pattern.Length;++n)
        {
            int i=(offset+pattern.Length-1-n)%pattern.Length;
            towers.OnActorCreated(new Actor((ulong)(200+i),Position(i)){OID=(uint)(pattern[i].count==1?OID.Tower2:OID.Tower3)});
            if(n+1<pattern.Length)Check(Spots(0).Length==0,"No personal dot before all towers are assigned");
        }
        Check(towers.Towers.Count==pattern.Length,"All Sigma towers collected");
        int[] assignments=new int[8];
        for(int i=0;i<pattern.Length;++i)
        {
            var tower=towers.Towers.Single(t=>t.Position.AlmostEqual(Position(i),0.001f));
            int actualCount=0;
            for(int slot=0;slot<8;++slot)
            {
                var direction=sigma.Players[slot].SpreadAngle.ToDirection();
                int sector=Enumerable.Range(0,8).MinBy(s=>(direction-(At(Center,s*45,1)-Center)).LengthSq());
                bool wanted=pattern[i].sectors.Contains(sector);
                Check(!tower.ForbiddenSoakers[slot]==wanted,"Tower table follows absolute A1B2C3D4, independent of boss and tower rotation");
                if(!tower.ForbiddenSoakers[slot]){++actualCount;++assignments[slot];}
            }
            Check(actualCount==pattern[i].count,"Every tower has exactly its required one or two players");
        }
        Check(assignments.All(n=>n==1),"Every player has exactly one assigned tower");
        for(int slot=0;slot<8;++slot)
        {
            var own=towers.Towers.Single(t=>!t.ForbiddenSoakers[slot]);
            int partner=sigma.Players[slot].PartnerSlot;
            var other=towers.Towers.Single(t=>!t.ForbiddenSoakers[partner]);
            var spot=Spots(slot).Single();
            if(remote)
            {
                var delta=spot-own.Position;
                Check(MathF.Abs(delta.Length()-2f)<0.001f,"Remote personal spot is two units from tower center");
                var baseline=own.Position-other.Position;
                Check(delta.Dot(baseline)>0&&MathF.Abs(delta.X*baseline.Z-delta.Z*baseline.X)<0.001f,"Remote dot points directly away from partner tower");
                var otherSpot=Spots(partner).Single();
                Check(MathF.Abs((spot-otherSpot).Length()-baseline.Length()-4f)<0.001f,"Both remote offsets increase partner separation by four units");
                foreach(int roommate in Enumerable.Range(0,8).Where(s=>s!=slot&&!own.ForbiddenSoakers[s]))
                    Check((spot-Spots(roommate).Single()).Length()>0.1f,"Two-person tower has distinct remote personal dots");
                sigma.Players[slot].PartnerSlot=-1;
                Check(Spots(slot).Length==0,"Missing partner suppresses remote dot");
                sigma.Players[slot].PartnerSlot=partner;
            }
            else Near(spot,own.Position,"Mid glitch dot stays at tower center");
            Check((spot-own.Position).Length()+0.5f<own.Radius,"Entire personal circle fits inside assigned tower");
        }
        Check(Spots(-1).Length==0&&Spots(8).Length==0,"Invalid player slots do not draw personal dots");
        var glitch=sigma.ActiveGlitch;sigma.ActiveGlitch=P5Sigma.Glitch.Unknown;
        Check(Spots(0).Length==0,"Unknown glitch suppresses personal dot");
        sigma.ActiveGlitch=glitch;
        towers.OnEventCast(module.PrimaryActor,new ActorCastEvent{Action=new(){ID=(uint)AID.StorageViolation1}});
        Check(towers.Towers.Count==0&&towers.NumCasts==1,"Tower resolution removes completed guides");
        Check(Spots(0).Length==0,"Personal dot disappears on tower resolution");
    }
}
