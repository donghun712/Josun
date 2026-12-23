using System;

namespace Joseon.Gameplay.Persistence
{
    // Stable platform identifiers in CampaignHonours order. Never award currency here.
    public sealed class HonourSync
    {
        private static readonly string[] ids = {
            "JS_FIRST_CLEAR","JS_KILLS_250","JS_LEVEL_30","JS_CLEARS_5","JS_WEAPONS_10",
            "JS_TREASURES_50","JS_NAVAL_CLEAR","JS_CHAPTERS_6","JS_CAMPAIGN_30","JS_TREASURES_ALL"
        };
        public static string ApiName(int index) => ids[index];
        public static int Count => ids.Length;
        private int earned, confirmed, awaiting;
        public bool Pending => (earned & ~confirmed) != 0;
        public void Observe(ProfileSaveData profile)
        {
            for (int i=0;i<Count;i++)
                if (CampaignHonours.Progress(profile,i)>=CampaignHonours.Goal(i) || profile.HonourClaimed(i))
                    earned |= 1<<i;
        }

        // null means the platform could not supply this entry yet.
        public bool Submit(Func<string,bool?> read, Func<string,bool> unlock, Func<bool> store)
        {
            if (!Pending || awaiting!=0) return false;
            int batch=0;
            for (int i=0;i<Count;i++)
            {
                int flag=1<<i;
                if ((earned & ~confirmed & flag)==0) continue;
                bool? state=read(ids[i]);
                if (!state.HasValue) continue;
                if (state.Value && (dirty & flag)==0) confirmed|=flag;
                else if (state.Value || unlock(ids[i])) { dirty|=flag; batch|=flag; }
            }
            if (batch==0 || !store()) return false;
            awaiting=batch;
            return true;
        }
        private int dirty;
        public void Finish(bool success)
        {
            if(success) { confirmed|=awaiting; dirty&=~awaiting; }
            awaiting=0;
        }
    }
}
