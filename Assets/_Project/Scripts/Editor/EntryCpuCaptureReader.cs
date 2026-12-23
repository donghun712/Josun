using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditorInternal;
using UnityEngine;

namespace Joseon.Editor
{
    // Summarize long main-thread frames from the player binary profiler log.
    public static class EntryCpuCaptureReader
    {
        [Serializable] private sealed class Cost { public string marker; public float ms; }
        [Serializable] private sealed class Frame { public int index; public float ms; public Cost[] own; }
        [Serializable] private sealed class Summary { public List<Frame> frames = new List<Frame>(); }
        public static void Read()
        {
            var root = Path.Combine("Reports", "EntryRoundTrips");
            var capture = Path.Combine(root, "first-combat.raw");
            if (!ProfilerDriver.LoadProfile(capture, false)) throw new InvalidOperationException("Could not load " + capture);
            var report = new Summary();
            for (var f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex; f++)
            {
                using var data = ProfilerDriver.GetRawFrameDataView(f, 0);
                if (!data.valid || data.frameTimeMs < 45) continue;
                var costs = new Dictionary<string, float>();
                var path = new Stack<(int last, string name)>();
                for (var i = 0; i < data.sampleCount; i++)
                {
                    var own = data.GetSampleTimeMs(i);
                    var end = i + 1 + data.GetSampleChildrenCountRecursive(i);
                    for (var child = i + 1; child < end; child += 1 + data.GetSampleChildrenCountRecursive(child))
                        own -= data.GetSampleTimeMs(child);
                    var marker = data.GetSampleName(i);
                    while (path.Count > 0 && path.Peek().last <= i) path.Pop();
                    if (end > i + 1) path.Push((end, marker));
                    if (own < .01f) continue;
                    if (marker == "Font.CacheFontForText" && own > 10)
                        marker += " in " + string.Join(" > ", path.Select(p => p.name).Reverse());
                    costs.TryGetValue(marker, out var sum);
                    costs[marker] = sum + own;
                }
                report.frames.Add(new Frame { index = f, ms = data.frameTimeMs,
                    own = costs.OrderByDescending(p => p.Value).Take(7).Select(p => new Cost { marker=p.Key, ms=p.Value }).ToArray() });
            }
            File.WriteAllText(Path.Combine(root, "first-combat-cpu.json"), JsonUtility.ToJson(report, true));
        }
    }
}
