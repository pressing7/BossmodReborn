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
            Near(Spots(1).Single(),At(Center,start+180,10),"Legacy Sigma far initial radius10 opposite laser start");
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
