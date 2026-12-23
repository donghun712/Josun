using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Prototype;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public class R4RulesTests
    {
        [Test] public void FormationScheduleWarnsThenEndsAndConservesCompleteGroups()
        {
            var names=new System.Collections.Generic.HashSet<string>();
            var layouts=new System.Collections.Generic.HashSet<string>();
            for (int stage=2; stage<32; stage++)
            {
                int n=0;
                var layout="";
                for(int t=0;t<=600;t++)
                {
                    var e=CampaignEncounter.At(stage,t);
                    if(!e.Active || e.Elapsed!=0) continue;
                    n++;
                    Assert.AreEqual(n,e.Number);
                    var expansion=n==1?240:n==2?480:540;
                    Assert.IsTrue(CampaignEncounter.At(stage,expansion).Active);
                    Assert.AreEqual(n,CampaignEncounter.At(stage,expansion).Number);
                    Assert.AreEqual(n,CampaignEncounter.At(stage,t-5).Number);
                    Assert.False(CampaignEncounter.At(stage,t-1).Active);
                    Assert.AreEqual(0,CampaignEncounter.At(stage,t-6).Number);
                    Assert.AreEqual(0,CampaignEncounter.At(stage,t+(n==3?30:24)).Number);
                    if(n==1) Assert.True(names.Add(e.Title(false)));
                    layout+=e.Formation.ToString()+e.Bearing(false);
                    float sum=0;
                    for(int i=0;i<60;i++)
                    {
                        sum+=e.IntervalFactor(i);
                        Assert.Greater(e.IntervalFactor(i),.6f);
                        Assert.Less(Mathf.Abs(e.Angle(i,.5f)),22);
                    }
                    Assert.That(sum, Is.EqualTo(60f).Within(.001f));
                }
                Assert.AreEqual(3,n);
                Assert.True(layouts.Add(layout),layout);
                var early=CampaignEncounter.LateInterval(stage,8,.66f,.38f);
                var a=CampaignEncounter.LateInterval(stage,9,.52f,.38f);
                var b=CampaignEncounter.LateInterval(stage,10,.38f,.38f);
                Assert.Less(b,a);
                Assert.Less(a,early);
                Assert.That(60/early+60/a+60/b,Is.EqualTo(60/.66f+60/.52f+60/.38f).Within(.001f));
                if(stage==21) Assert.AreEqual(.38f,b);
                else Assert.Greater(b,.38f);
            }
            foreach(int index in new[]{0,1,32})
                Assert.AreEqual(0,CampaignEncounter.At(index,230).Number);
        }

        [Test] public void HansanShipsMoveDuringEveryFormationWithoutChangingTheirRange()
        {
            var first=CampaignEncounter.At(21,240);
            var second=CampaignEncounter.At(21,480);
            var final=CampaignEncounter.At(21,540);
            Assert.Greater(first.FleetCourse(Vector2.right).y,0);
            Assert.Less(second.FleetCourse(new Vector2(.8f,-.6f)).y,0);
            Assert.Greater(final.FleetCourse(Vector2.up).x,0);
            foreach(var e in new[]{first,second,final})
            foreach(var axis in new[]{Vector2.left,Vector2.up,Vector2.down,Vector2.right})
            {
                Assert.Less(e.FleetCourse(axis).magnitude,1);
                Assert.AreEqual(0,Vector2.Dot(axis,e.FleetCourse(axis)),.0001);
            }
            Assert.AreEqual(Vector2.zero,CampaignEncounter.At(21,590).FleetCourse(Vector2.left));
        }

        [Test] public void BossDirectionsStayDistinctAcrossRepeatsAndThresholds()
        {
            foreach(BossPatternStyle style in System.Enum.GetValues(typeof(BossPatternStyle)))
            for(int phase=1;phase<=3;phase++)
            for(int sequence=1;sequence<=12;sequence++)
            {
                var v=new BossVolley(style,phase,sequence,Vector2.up);
                Assert.That(v.Count,Is.InRange(3,12));
                for(int i=0;i<v.Count;i++)
                for(int j=0;j<i;j++)
                    Assert.Greater(Vector2.Angle(v.Direction(i),v.Direction(j)),5);
            }
        }
        [Test]
        public void EightWayAlternationIsHalfASector()
        {
            var a=new BossVolley(BossPatternStyle.Cross,3,1,Vector2.right);
            var b=new BossVolley(BossPatternStyle.Cross,3,2,Vector2.right);
            Assert.AreEqual(8,a.Count);
            for(int i=0;i<a.Count;i++) for(int j=0;j<b.Count;j++)
                Assert.Greater(Vector2.Angle(a.Direction(i),b.Direction(j)),22.49f);
        }
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void SweepThreatensStationaryTargetAndMovesBetweenFlanks(int phase)
        {
            for(int seq=1;seq<=2;seq++)
            {
                var v=new BossVolley(BossPatternStyle.SweepingFan,phase,seq,Vector2.right);
                var nearest=180f;
                for(int i=0;i<v.Count;i++) nearest=Mathf.Min(nearest,Vector2.Angle(v.Direction(i),Vector2.right));
                Assert.Less(nearest,.1f);
                Assert.AreEqual(seq==1?-1:1,Mathf.Sign(v.Direction(v.Count/2).y));
            }
        }
        [TestCase(826,400)]
        [TestCase(960,540)]
        [TestCase(1600,900)]
        public void AutoMapLeavesRoomForEquipment(int w,int h)
        {
            var screen=new Vector2(w,h);
            var map=BossMinimap.PanelRect(screen);
            Assert.IsFalse(map.Overlaps(CombatPrototypeHud.LoadoutPanelRect(screen)));
            Assert.LessOrEqual(map.width*map.height/(w*h),.061f);
        }
    }
}
