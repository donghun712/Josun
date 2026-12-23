using Joseon.Gameplay.Progression;
using UnityEngine;

namespace Joseon.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Joseon/Experience Curve", fileName = "ExperienceCurve_")]
    public sealed class ExperienceCurveData : ScriptableObject
    {
        [SerializeField] private int[] levelRequirements = { 6, 10, 15, 21, 28, 36, 45, 55, 66, 78 };
        [SerializeField, Min(0f)] private float quadraticGrowth = 4f;

        public int[] LevelRequirements => levelRequirements;

        public ExperienceCurve CreateRuntimeCurve()
        {
            return new ExperienceCurve(levelRequirements, quadraticGrowth);
        }
    }
}
