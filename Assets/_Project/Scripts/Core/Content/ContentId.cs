using System;
using UnityEngine;

namespace Joseon.Core.Content
{
    /// <summary>
    /// Stable, save-safe identifier for content. IDs are lowercase dot-separated tokens,
    /// for example: weapon.sword or stage.chapter01.01.
    /// </summary>
    [Serializable]
    public struct ContentId : IEquatable<ContentId>
    {
        [SerializeField] private string value;

        public ContentId(string value)
        {
            if (!IsValid(value))
            {
                throw new ArgumentException($"Invalid content ID: '{value}'.", nameof(value));
            }

            this.value = value;
        }

        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);

        public static bool IsValid(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate) ||
                candidate[0] == '.' ||
                candidate[candidate.Length - 1] == '.')
            {
                return false;
            }

            var previousWasDot = false;
            for (var i = 0; i < candidate.Length; i++)
            {
                var character = candidate[i];
                var isDot = character == '.';
                var isAllowed = isDot || character == '_' ||
                                character >= 'a' && character <= 'z' ||
                                character >= '0' && character <= '9';

                if (!isAllowed || isDot && previousWasDot)
                {
                    return false;
                }

                previousWasDot = isDot;
            }

            return true;
        }

        public bool Equals(ContentId other) =>
            string.Equals(Value, other.Value, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is ContentId other && Equals(other);

        public override int GetHashCode() =>
            StringComparer.Ordinal.GetHashCode(Value);

        public override string ToString() => Value;

        public static bool operator ==(ContentId left, ContentId right) => left.Equals(right);
        public static bool operator !=(ContentId left, ContentId right) => !left.Equals(right);
    }
}

