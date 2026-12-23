using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace Joseon.Core.Tests
{
    public sealed class SuppliedArtPreservationTests
    {
        [Serializable] private sealed class Entry { public string path; public string sha256; }
        [Serializable] private sealed class Manifest { public Entry[] files; }
        [Test] public void AllSeventeenSuppliedPlayerAndPassivePngs_RemainByteIdentical()
        {
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText("Reports/Supplied_Art_Integrity_v1.8.json"));
            Assert.That(manifest.files.Length, Is.EqualTo(17));
            using (var hash = SHA256.Create())
                foreach (var entry in manifest.files)
                    Assert.That(BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(entry.path))).Replace("-", ""), Is.EqualTo(entry.sha256), entry.path);
        }
    }
}
