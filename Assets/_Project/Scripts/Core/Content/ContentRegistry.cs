using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joseon.Core.Content
{
    [CreateAssetMenu(menuName = "Joseon/Content/Content Registry", fileName = "ContentRegistry")]
    public sealed class ContentRegistry : ScriptableObject
    {
        [SerializeField] private List<ContentDefinition> definitions = new List<ContentDefinition>();

        private Dictionary<ContentId, ContentDefinition> byId;

        public IReadOnlyList<ContentDefinition> Definitions => definitions;

        public void Rebuild()
        {
            byId = new Dictionary<ContentId, ContentDefinition>(definitions.Count);

            foreach (var definition in definitions)
            {
                if (definition == null)
                {
                    throw new InvalidOperationException($"{name} contains a null content definition.");
                }

                if (!ContentId.IsValid(definition.RawId))
                {
                    throw new InvalidOperationException(
                        $"{definition.name} has an invalid content ID: '{definition.RawId}'.");
                }

                if (!byId.TryAdd(definition.Id, definition))
                {
                    throw new InvalidOperationException(
                        $"Duplicate content ID '{definition.Id}' in {name}.");
                }
            }
        }

        public bool TryGet<T>(ContentId id, out T definition) where T : ContentDefinition
        {
            EnsureBuilt();

            if (byId.TryGetValue(id, out var found) && found is T typed)
            {
                definition = typed;
                return true;
            }

            definition = null;
            return false;
        }

        private void OnEnable() => Rebuild();

        private void EnsureBuilt()
        {
            if (byId == null)
            {
                Rebuild();
            }
        }
    }
}

