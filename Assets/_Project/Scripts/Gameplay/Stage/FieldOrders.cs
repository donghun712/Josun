using UnityEngine;
using Joseon.Gameplay.Persistence;

namespace Joseon.Gameplay.Stage
{
    public enum OrderKind { Breakthrough, Patrol, Hold, Dodge, Warmth }

    // Sampled only in active combat. An order never blocks stage progression.
    public sealed class FieldOrders
    {
        public int Sequence { get; private set; }
        public OrderKind Kind { get; private set; }
        public float Progress { get; private set; }
        public float Goal { get; private set; }
        public float Deadline { get; private set; }
        public float NoticeEnd { get; private set; }
        public bool Active { get; private set; }
        public bool Success => Goal > 0 && Progress >= Goal;
        public int Reward => Sequence == 1 ? 12 : 20;
        public Vector2 Anchor => anchor;
        public const float HoldRadius = 3f;
        private Vector2 previous, anchor;
        private int initialKills;
        private float priorHealth;
        private int chapter;
        private bool naval;
        public int Tick(int stage, float now, float dt, Vector2 position, int kills, float hp, bool cold, bool warming)
        {
            if (!TemporaryStageCatalog.IsCampaign(stage) || dt <= 0) return 0;
            if (!Active)
            {
                if (Sequence >= 2) return 0;
                var data = CampaignStageCatalog.Get(stage);
                var start = (Sequence == 0 ? 70 : 385) + 7 * (data.Number - 1);
                if (now < start) return 0;
                Sequence++;
                Deadline = start + 40;
                if (now >= Deadline) return 0;
                chapter = data.Chapter;
                naval = stage == 21;
                Kind = Sequence == 1 ? data.Profile switch {
                    CampaignCombatProfile.MobileRaid => OrderKind.Patrol,
                    CampaignCombatProfile.SpearLine => OrderKind.Hold,
                    CampaignCombatProfile.RangedPressure => OrderKind.Dodge,
                    _ => OrderKind.Breakthrough
                } : cold ? OrderKind.Warmth : naval ? OrderKind.Patrol :
                    (OrderKind)(((int)Kind + 1 + (chapter + data.Number) % 3) % 4);
                Goal = Kind switch {
                    OrderKind.Patrol => naval ? 38 : 52,
                    OrderKind.Hold => 12, OrderKind.Dodge => 9, OrderKind.Warmth => 5,
                    _ => naval ? 6 : 12 + data.Number * 2
                };
                previous = anchor = position;
                priorHealth = hp;
                initialKills = kills;
                Progress = 0;
                Active = true;
                return 0;
            }
            if (now <= Deadline)
            {
                switch (Kind)
                {
                    case OrderKind.Breakthrough: Progress = kills - initialKills; break;
                    case OrderKind.Patrol: Progress += Mathf.Min(Vector2.Distance(previous,position),dt * 10); break;
                    case OrderKind.Hold:
                        if ((position-anchor).sqrMagnitude > HoldRadius*HoldRadius) { anchor = position; Progress = 0; }
                        else Progress += dt;
                        break;
                    case OrderKind.Dodge: Progress = hp < priorHealth ? 0 : Progress + dt; break;
                    case OrderKind.Warmth: if (warming) Progress += dt; break;
                }
                priorHealth = hp;
                previous = position;
            }
            if (!Success && now < Deadline) return 0;
            Active = false;
            NoticeEnd = now + 3;
            return Success ? Reward : 0;
        }
        public string Title(bool en) => naval ? (en ? "Fleet orders" : "수군 군령") : chapter switch {
            1 => en ? "Retreat" : "회군 지원", 2 => en ? "Night watch" : "궁성 야경",
            3 => en ? "Guard duty" : "도성 수비", 4 => en ? "Relief" : "원군 지원",
            5 => en ? "Pursuit" : "퇴로 차단", _ => en ? "Fortress" : "산성 사수"
        };
        public string Instruction(bool en) => Kind switch {
            OrderKind.Hold => en ? "Stay nearby (3 m)" : "반경 3m 안에서 버티기",
            OrderKind.Dodge => en ? "Avoid damage" : "연속 무피해",
            OrderKind.Patrol => en ? "Travel" : naval ? "해역 순찰" : "정찰 이동",
            OrderKind.Warmth => en ? "Warm up by fires" : "횃불 곁에서 몸 녹이기",
            _ => naval ? (en ? "Sink ships" : "적선 격침") : en ? "Defeat troops" : "적 처치"
        };
    }
}
