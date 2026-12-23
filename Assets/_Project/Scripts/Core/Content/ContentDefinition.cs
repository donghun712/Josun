using UnityEngine;

namespace Joseon.Core.Content
{
    /// <summary>
    /// Base class for static content definitions. Runtime state must never be stored here.
    /// </summary>
    public abstract class ContentDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string nameLocalizationKey;
        [SerializeField] private string descriptionLocalizationKey;

        public string RawId => id;
        public ContentId Id => new ContentId(id);
        public string NameLocalizationKey => nameLocalizationKey;
        public string DescriptionLocalizationKey => descriptionLocalizationKey;
    }
}

