using UnityEngine;
using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Weapons;

namespace Joseon.Gameplay.Enemies
{
    // Snapshot once at the start of anticipation, even when HP crosses a threshold mid-cast.
    public readonly struct BossVolley
    {
        public readonly int Count;
        public readonly Vector2 Aim;
        readonly float start, step;
        public BossVolley(BossPatternStyle style,int phase,int sequence,Vector2 aim)
        {
            Aim=aim.sqrMagnitude<.001f?Vector2.left:aim.normalized;
            bool even=sequence%2==0;
            Count=1+2*phase;
            step=12;
            start=-(Count-1)*step*.5f;
            switch(style)
            {
                case BossPatternStyle.Fan:
                    step=even?16:10; start=-(Count-1)*step*.5f;
                    break;
                case BossPatternStyle.Cross:
                    Count=phase==3?8:4; step=360f/Count; start=even?step*.5f:0;
                    break;
                case BossPatternStyle.SweepingFan:
                    // Keep a center lane covered while shifting pressure between the two flanks.
                    step=phase==3?14:12;
                    start=-(Count-1)*step*.5f+(even?1:-1)*step*Mathf.Min(2,phase);
                    break;
                case BossPatternStyle.RotatingRadial:
                    Count=6+2*phase; step=360f/Count;
                    start=Mathf.PingPong(sequence,3)*step*.45f;
                    break;
                case BossPatternStyle.Radial:
                    Count=6+2*phase;
                    // Omit one sector to leave a wider opening that advances each volley.
                    step=360f/(Count+(phase>1?1:0));
                    start=phase==1?0:step*(sequence*(phase==2?1:-1)+1);
                    break;
                case BossPatternStyle.Mixed:
                    if(phase>=2 && even) {Count=phase==2?8:12;step=360f/Count;start=sequence%4==0?step*.5f:0;}
                    break;
            }
        }
        public Vector2 Direction(int i) => Quaternion.Euler(0,0,start+step*i)*(Vector3)Aim;
    }

    public sealed partial class EnemyActor
    {
        BossVolley prepared;
        Vector2 preparedOrigin;
        LineRenderer[] rays;
        float rayLength;
        public Vector2 PreviewTip(int i) => rays[i].GetPosition(1);
        public BossVolley PreparedVolley => prepared;
        public Vector2 PreviewOrigin => preparedOrigin;
        public float PreviewLength => rayLength;
        public bool ShowingVolley => windingUp && prepared.Count>0;
        float previewStart;
        int warningStep;
        void AdvanceWarning()
        {
            int step=Mathf.FloorToInt(8*Mathf.InverseLerp(previewStart,attackAt,Time.time));
            if(step==warningStep) return;
            warningStep=step;
            var t=step/8f;
            for(int i=0;i<prepared.Count;i++)
            {
                var line=rays[i];
                line.startWidth=.06f+.045f*t;
                line.endWidth=.035f+.025f*t;
                line.startColor=new Color(1,.3f+.4f*t,.12f,.9f);
                line.endColor=new Color(1,.18f,.08f,.38f+.25f*t);
            }
        }
        void PreviewVolley()
        {
            previewStart=Time.time;
            warningStep=-1;
            prepared=new BossVolley(bossPatternStyle,BossPhase,bossAttackSequence+1,committedDirection);
            preparedOrigin=navalShip==null?(Vector2)transform.position:navalShip.BatterySocket(0);
            rayLength=Mathf.Min(attackRange,projectileSpeed*projectileLifetime);
            if(rays==null) rays=new LineRenderer[12];
            for(int i=0;i<prepared.Count;i++)
            {
                var line=rays[i];
                if(!line)
                {
                    var obj=new GameObject("Boss anticipation "+i); obj.transform.SetParent(transform,false);
                    line=rays[i]=obj.AddComponent<LineRenderer>();
                    line.sharedMaterial=WeaponEffectVisual.LineMaterial; line.useWorldSpace=true;line.positionCount=2;
                    line.sortingOrder=PrototypeAttackTelegraph.HostileWarningOrder;
                    line.startColor=new Color(1,.32f,.12f,.88f);line.endColor=new Color(1,.17f,.08f,.34f);
                    line.startWidth=.075f; line.endWidth=.045f;
                }
                var dir=prepared.Direction(i);
                var reach=rayLength;
                if(world!=null) reach*=world.Traversal.ProjectileTravelFraction(preparedOrigin,dir*rayLength,attackWidth*.5f);
                line.SetPosition(0,preparedOrigin+dir*Mathf.Min(.32f,reach));
                line.SetPosition(1,preparedOrigin+dir*reach);
                line.enabled=true;
            }
            AdvanceWarning();
        }
        void ClearVolley()
        {
            if(rays!=null) for(int i=0;i<prepared.Count;i++) if(rays[i]) rays[i].enabled=false;
            prepared=default;
        }

        void Maneuver(Vector2 delta,float distance)
        {
            if(!IsMainBoss || distance<.01f) return;
            var aim=delta/distance;
            var flank=Vector2.Perpendicular(aim)*(bossAttackSequence%2==0?1:-1);
            float remaining=nextAttackTime-Time.time;
            Vector2 course=Vector2.zero;
            switch(bossPatternStyle)
            {
                case BossPatternStyle.Fan: if(distance>3 && remaining>.7f) course=aim*.65f; break;
                case BossPatternStyle.Cross:
                    course=BossPhase==1?flank*.85f:flank*.65f+aim*Mathf.Clamp(distance-4,-.45f,.45f);
                    break;
                case BossPatternStyle.SweepingFan: course=flank*.8f+aim*Mathf.Clamp(distance-4,-.5f,.5f);break;
                case BossPatternStyle.RotatingRadial: course=Vector2.Perpendicular(aim)*.42f; break;
                case BossPatternStyle.Radial: course=aim*Mathf.Clamp(distance-4,-.7f,.7f);break;
                case BossPatternStyle.Mixed: course=BossPhase==1?aim*Mathf.Clamp01(distance-3)*.5f:
                    BossPhase==2?flank*.8f:flank*.68f+aim*Mathf.Clamp(distance-3,-.65f,.65f);break;
            }
            if(remaining>.12f && course.sqrMagnitude>.001f) MoveTo(body.position+course*(speed*SlowMultiplier*Time.fixedDeltaTime));
        }
    }
}
