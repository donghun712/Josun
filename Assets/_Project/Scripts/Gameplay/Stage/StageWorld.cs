using System.Collections.Generic;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Enemies;
using UnityEngine;

namespace Joseon.Gameplay.Stage
{
    [DefaultExecutionOrder(-50)]
    public sealed class StageWorld : MonoBehaviour
    {
        public static StageWorld Current { get; private set; }
        public StageTraversalMap Traversal { get; private set; }
        public StageNavigationField Navigation { get; private set; }
        public StageCrowdField Crowd { get; private set; }
        private readonly List<EnemyActor> actors = new List<EnemyActor>(128);
        public int RegisteredEnemyCount => actors.Count;
        private Transform target;
        public void Initialize(StageEnvironmentData environment)
        { Traversal = new StageTraversalMap(environment); Navigation = new StageNavigationField(Traversal); Crowd = new StageCrowdField(); Current = this; }
        public void SetTarget(Transform player) { target = player; Navigation.UpdateGoal(player.position); }
        public void RegisterEnemy(EnemyActor actor) { if (!actors.Contains(actor)) actors.Add(actor); }
        public void UnregisterEnemy(EnemyActor actor) => actors.Remove(actor);
        private void FixedUpdate()
        {
            if (target != null && Navigation != null) Navigation.UpdateGoal(target.position);
            if (Crowd == null) return;
            Crowd.Clear();
            for (var i = actors.Count - 1; i >= 0; i--)
            {
                var actor = actors[i];
                if (actor == null) { actors.RemoveAt(i); continue; }
                if (actor.isActiveAndEnabled && actor.Health != null && actor.Health.IsAlive)
                    Crowd.Add(actor.GetInstanceID(), actor.Position, actor.CollisionRadius);
            }
        }
        private void OnDestroy() { if (Current == this) Current = null; }
    }
}
