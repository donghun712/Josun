using System;
using System.Collections.Generic;
using System.IO;
using Joseon.Gameplay.Weapons;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    // One token per scene/run, including revivals. Only new equipment emits acquisition events.
    public sealed class WeaponCollectionRunTracker : MonoBehaviour
    {
        private readonly HashSet<string> pending = new HashSet<string>();
        private readonly HashSet<string> recorded = new HashSet<string>();
        private PlayerArsenal arsenal;
        private ProfileSaveService service;
        private string runId;
        private float retryAt;
        public bool HasPending => pending.Count > 0;
        public event Action<ProfileSaveData, string, bool> Saved;

        public void Initialize(PlayerArsenal source, ProfileSaveService saves)
        {
            if (arsenal != null) arsenal.WeaponAcquired -= OnAcquired;
            arsenal = source; service = saves; runId = Guid.NewGuid().ToString("N");
            pending.Clear(); recorded.Clear();
            arsenal.WeaponAcquired += OnAcquired;
        }

        private void OnAcquired(string id)
        {
            if (WeaponCollectionRules.CharacterIndex(id) >= 0 || !WeaponCollectionCatalog.TryGetIndex(id, out _) || recorded.Contains(id)) return;
            if (!pending.Add(id)) return;
#if JOSEON_RELEASE_DIAGNOSTICS
            Prototype.EntryTiming.SaveStarted=Time.realtimeSinceStartupAsDouble;
#endif
            try
            {
                service.QueueWeapon(id, runId, (profile, collected, failure) =>
                {
                    if (failure != null) { Retry(failure); return; }
                    pending.Remove(id);
                    recorded.Add(id);
                    Saved?.Invoke(profile, id, collected);
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Retry(ex); }
#if JOSEON_RELEASE_DIAGNOSTICS
            Prototype.EntryTiming.SaveMs+=(Time.realtimeSinceStartupAsDouble-Prototype.EntryTiming.SaveStarted)*1000;
#endif
        }

        public bool Flush()
        {
            if (service == null || pending.Count == 0) return true;
            service.CompleteWeaponWrites(true);
            if (pending.Count == 0) return true;
            try
            {
                foreach (var id in new List<string>(pending))
                {
                    var profile = service.Load();
                    var before = profile.HasWeaponCollectible(id);
                    if (profile.RecordWeaponAcquisition(id,runId)) service.Save(profile);
                    pending.Remove(id); recorded.Add(id);
                    Saved?.Invoke(profile, id, !before && profile.HasWeaponCollectible(id));
                }
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Retry(exception);
                return false;
            }
        }

        private void Retry(Exception exception)
        {
            retryAt = Time.unscaledTime + 2f;
            Debug.LogWarning("Weapon collection progress could not be saved; retrying: " + exception.Message, this);
        }
        private void Update()
        {
            if (!HasPending) return;
            service.CompleteWeaponWrites(false);
            if (HasPending && retryAt > 0 && Time.unscaledTime >= retryAt)
            {
                retryAt = 0;
                Flush();
            }
        }
        private void OnApplicationQuit() => Flush();
        private void OnDestroy()
        {
            if (arsenal != null) arsenal.WeaponAcquired -= OnAcquired;
            Flush();
        }
    }
}
