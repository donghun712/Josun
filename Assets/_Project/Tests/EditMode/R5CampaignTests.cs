using NUnit.Framework;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Stage;
using Joseon.Gameplay.Run;
using UnityEngine;
using System.IO;

namespace Joseon.Core.Tests
{
    public class R5CampaignTests
    {
        [Test]
        public void TwoDifferentOrdersPerCampaignBattle()
        {
            for(int i=0;i<TemporaryStageCatalog.Count;i++)
            {
                var order = new FieldOrders();
                int earned=0;
                OrderKind first=default;
                for(int tick=0;tick<6000;tick++)
                {
                    earned+=order.Tick(i,tick*.1f,.1f, order.Kind==OrderKind.Patrol ? Vector2.right*tick*.4f : Vector2.zero,tick,100,i>=27,true);
                    if (order.Sequence==1) first=order.Kind;
                }
                Assert.AreEqual(i<2 ? 0 : 32,earned,"stage "+i);
                if (i>=2) Assert.AreNotEqual(first,order.Kind);
            }
        }
        [Test]
        public void NoRewardOnTimeoutOrPause()
        {
            var order=new FieldOrders();
            order.Tick(2,70,1,Vector2.zero,0,100,false,false);
            Assert.IsTrue(order.Active);
            Assert.Zero(order.Tick(2,75,0,Vector2.zero,100,100,false,false));
            Assert.Zero(order.Tick(2,111,1,Vector2.zero,100,100,false,false));
            Assert.IsFalse(order.Active);
            Assert.IsFalse(order.Success);
        }
        [Test]
        public void ClaimOldRecordsOnceAcrossReload()
        {
            var path=Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid()+".json");
            try
            {
                var service=new ProfileSaveService(path);
                var p=new ProfileSaveData();
                p.RecordRun(new RunResult(RunOutcome.Cleared,600,260,31),0);
                service.Save(p);
                var paid=service.ClaimHonours(out int coins);
                Assert.AreEqual(100,coins);
                Assert.IsTrue(paid.HonourClaimed(2));
                var again=new ProfileSaveService(path).ClaimHonours(out int next);
                Assert.Zero(next);
                Assert.AreEqual(coins,again.TemporaryCurrency);
            }
            finally { File.Delete(path); File.Delete(path+".bak"); }
        }
        [Test]
        public void HysteresisProtectsVisualBudget()
        {
            DecorativeLoad.Reset();
            try
            {
                DecorativeLoad.Sample(.5f);
                Assert.IsFalse(DecorativeLoad.Constrained);
                for(int i=0;i<60;i++) DecorativeLoad.Sample(1f/30);
                Assert.IsTrue(DecorativeLoad.Constrained);
                // A single slower frame every second must not permanently suppress detail.
                for(int i=0;i<385;i++) DecorativeLoad.Sample(i%60==0 ? 1f/30 : 1f/60);
                Assert.IsFalse(DecorativeLoad.Constrained);
            }
            finally { DecorativeLoad.Reset(); }
        }
    }
}
