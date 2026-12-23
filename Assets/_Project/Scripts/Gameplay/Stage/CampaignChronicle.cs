using System;
using System.Collections.Generic;
using Joseon.Gameplay.Persistence;
using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    [Serializable]
    public sealed class CampaignStory
    {
        public string id, arrival, arrivalEn, aftermath, aftermathEn;
        public string bossHint, bossHintEn, bossPattern, bossPatternEn;
    }

    public static class CampaignChronicle
    {
        [Serializable] private sealed class Book { public CampaignStory[] stages; }
        private static CampaignStory[] entries;

        public static CampaignStory For(int index)
        {
            if (!TemporaryStageCatalog.IsCampaign(index)) return null;
            if (entries == null)
            {
                var source = Resources.Load<TextAsset>("Presentation/CampaignStories");
                var stories = JsonUtility.FromJson<Book>(source.text);
                var byId = new Dictionary<string, CampaignStory>(StringComparer.Ordinal);
                foreach (var story in stories.stages) byId.Add(story.id, story);
                var ordered = new CampaignStory[TemporaryStageCatalog.Count];
                for (var i = 2; i < ordered.Length; i++) ordered[i] = byId[TemporaryStageCatalog.Id(i)];
                entries = ordered;
            }
            return entries[index];
        }
    }
}
