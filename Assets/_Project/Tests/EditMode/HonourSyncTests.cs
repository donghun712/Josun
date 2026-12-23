using System.Collections.Generic;
using NUnit.Framework;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Run;

public class HonourSyncTests
{
    [Test] public void ApiIdsMatchAllPersistedRows()
    {
        Assert.AreEqual(CampaignHonours.Count,HonourSync.Count);
        var names=new HashSet<string>();
        for(int i=0;i<HonourSync.Count;i++) Assert.IsTrue(names.Add(HonourSync.ApiName(i)));
    }

    [Test] public void ExistingSaveRetriesAndDoesNotPayCoins()
    {
        var p=new ProfileSaveData();
        var sync=new HonourSync();
        sync.Observe(p); Assert.IsFalse(sync.Pending);
        p.RecordRun(new RunResult(RunOutcome.Cleared,600,260,31),0);
        sync.Observe(p);
        var remote=new HashSet<string>{"JS_FIRST_CLEAR"};
        Assert.IsFalse(sync.Submit(id=>null,remote.Add,()=>true));
        Assert.IsFalse(sync.Submit(id=>remote.Contains(id),remote.Add,()=>false));
        Assert.AreEqual(3,remote.Count);
        Assert.IsTrue(sync.Submit(id=>remote.Contains(id),remote.Add,()=>true));
        Assert.IsFalse(sync.Submit(id=>false,remote.Add,()=>true));
        sync.Finish(false);
        Assert.IsTrue(sync.Submit(id=>remote.Contains(id),remote.Add,()=>true));
        sync.Finish(true);
        sync.Observe(p);
        Assert.IsFalse(sync.Pending);
        Assert.Zero(p.TemporaryCurrency);
        Assert.IsFalse(p.HonourClaimed(0));
    }
}
