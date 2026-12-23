#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using NUnit.Framework;
using Joseon.Gameplay.Combat;
using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Enemies;
using Joseon.Gameplay.Weapons;

namespace Joseon.Gameplay.PlayModeTests
{
    public class R4BattleBench
    {
        const string Root = "Assets/_Project/Data/";
        class Sample
        {
            public string name;
            public float damage;
            public int hits, fired;
            public Transform mover;
            public Vector2 center;
            public RegeneratingShieldWeapon shield;
            public void Record(Health h, DamageResult result)
            {
                if(result.Applied) { hits++; damage+=result.Damage; }
            }
        }
        readonly List<Sample> rows = new List<Sample>();
        Transform root;
        GameObject Actor(Vector2 pos, CombatTeam team, float radius, Sample sink=null)
        {
            var g = new GameObject(team.ToString());
            g.transform.SetParent(root);
            g.transform.position=pos;
            var h=g.AddComponent<Health>(); h.Initialize(team,1000000);
            if(radius>0) g.AddComponent<CircleCollider2D>().radius=radius;
            if(sink!=null) h.Damaged+=sink.Record;
            return g;
        }
        Sample Add(string name)
        {
            int i=rows.Count;
            var row = new Sample{name=name,center=new Vector2((i%10)*80,(i/10)*80)};
            rows.Add(row);
            return row;
        }
        void Guns(string names,int count,bool sea,bool initial=false)
        {
            var sample=Add((initial?"start":"max")+","+names+","+count);
            var pos=sample.center;
            var hero=Actor(pos,CombatTeam.Player,0);
            hero.AddComponent<PlayerFacing>();
            if(sea) {var ship=hero.AddComponent<NavalShipVisual>(); ship.Configure(); ship.SetTurtle();ship.Face(Vector2.right);}
            var arsenal=hero.AddComponent<PlayerArsenal>();
            WeaponData Read(string key)=>AssetDatabase.LoadAssetAtPath<WeaponData>(Root+(sea?"Naval":"Prototype")+"/Weapon_"+key+".asset");
            var loadout=names=="Flame"?"Cannon+Archers+Scatter+Flame":names.Replace("boost:","");
            foreach(var key in loadout.Split('+'))
            {
                var fresh=key.EndsWith("@1");
                var target=Read(fresh?key.Substring(0,key.Length-2):key);
                var data=key=="YiSunSinLongSword"?Read("Sword"):key=="ShieldEvolved"?Read("Shield"):target;
                Assert.NotNull(data,key);
                if(arsenal.ActiveWeaponCount==0) arsenal.Initialize(data,new WeaponData[0],new WeaponEvolutionData[0]);
                else {arsenal.RegisterDefinition(data); Assert.IsTrue(arsenal.AcquireOrUpgrade(data.Id,true));}
                if(!initial && !fresh) for(int level=1;level<data.MaxLevel;level++) Assert.IsTrue(arsenal.AcquireOrUpgrade(data.Id,false),key);
                if(data!=target) {arsenal.RegisterDefinition(target);Assert.IsTrue(arsenal.Evolve(data.Id,target.Id));}
            }
            if(!initial && (names.Contains("Bow")||names.Contains("Jujakung"))) arsenal.MultiplyAllCooldown(1f/1.3f);
            if(!initial && names.StartsWith("boost:")) arsenal.MultiplyAllCooldown(1f/1.5f);
            sample.shield=hero.GetComponent<RegeneratingShieldWeapon>();
            for(int i=0;i<(count==4?1:count);i++)
            {
                float angle= i==0 ? 0 : 2*Mathf.PI*(i%12)/12+(i>=12?.25f:0);
                float dist=count==4?4f:(i>=12?2.35f:1.14f)*(sea?2.5f:1);
                Actor(pos+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*dist,CombatTeam.Enemy,count!=24?(sea?.77f:.72f):(sea?.6f:.35f),sample);
            }
        }
        void Boss(int chapter,int phase,bool dodge)
        {
            var row=Add("boss,"+chapter+"-"+phase+","+(dodge?"moving":"still"));
            bool sea=chapter==4;
            var data=AssetDatabase.LoadAssetAtPath<EnemyData>(Root+(sea?"Naval/Enemy_Flagship":$"Prototype/Enemy_Campaign{chapter:00}_05_Boss")+".asset");
            var player=Actor(row.center,CombatTeam.Player,sea?.75f:.45f,row);
            player.GetComponent<Health>().Initialize(CombatTeam.Player,1000000,.45f);
            if(dodge) row.mover=player.transform;
            var g=Actor(row.center+Vector2.right*(sea?6:4),CombatTeam.Enemy,sea?.77f:.72f);
            var rb=g.AddComponent<Rigidbody2D>();rb.bodyType=RigidbodyType2D.Kinematic;
            if(sea) {var ship=g.AddComponent<NavalShipVisual>();ship.Configure(true,true,4.5f);ship.Face(Vector2.left);}
            void Spawn(Vector2 o,Vector2 dir,float dmg,float speed,float life,float radius)
            {
                row.fired++;
                var shot=new GameObject("Benchmark",typeof(SpriteRenderer)).AddComponent<EnemyProjectile>();
                shot.transform.SetParent(root);
                shot.Launch(o,dir,dmg,speed,life,radius,p=>Object.Destroy(p.gameObject));
            }
            var boss=g.AddComponent<EnemyActor>();
            boss.Initialize(player.transform,data,1,1,1,1,false,true,Spawn,(a,o,d,h,s,l,r)=>Spawn(o,d,h,s,l,r));
            if(phase>1) boss.Health.TakeDamage(new DamageRequest(player,CombatTeam.Player,data.MaxHealth*.34f*(phase-1)));
            Assert.AreEqual(phase,boss.BossPhase);
        }
        [UnityTest,Timeout(240000)]
        public IEnumerator SixtySeconds()
        {
            var args=System.Environment.GetCommandLineArgs();
            int index=System.Array.IndexOf(args,"--bench-id");
            if(index<0) Assert.Ignore("Run using Run-ReleaseDenseQA -Mode Bench");
            var prior=Time.captureDeltaTime;var scale=Time.timeScale;var state=Random.state;
            rows.Clear(); root=new GameObject("Isolated trials").transform;
            try
            {
                Random.InitState(4821);Time.timeScale=1;Time.captureDeltaTime=1f/30;
                yield return null;
                foreach(int count in new[]{1,4,24})
                {
                    foreach(string folder in new[]{"Prototype","Naval"})
                    foreach(var path in Directory.GetFiles(Root+folder,"Weapon_*.asset").OrderBy(x=>x))
                    {
                        var key=Path.GetFileNameWithoutExtension(path).Substring(7);
                        Guns(key,count,folder=="Naval");
                        if(AssetDatabase.LoadAssetAtPath<WeaponData>(path).MaxLevel>1) Guns(key,count,folder=="Naval",true);
                    }
                    Guns("Cannon+Archers+Scatter",count,true);
                    foreach(string set in new[]{"boost:YiSunSinLongSword","boost:SwordEvolved","Bow+fire","BowEvolved+fire","Jujakung+Spear@1","Jujakung+Spear"}) Guns(set,count,false);
                }
                for(int chapter=1;chapter<=6;chapter++) for(int phase=1;phase<=3;phase++)
                { Boss(chapter,phase,false);Boss(chapter,phase,true); }
                Physics2D.SyncTransforms();
                float start=Time.time;
                for(int t=0;t<1800;t++)
                {
                    foreach(var r in rows)
                    {
                        if(r.mover) r.mover.position=r.center+Vector2.up*(Mathf.PingPong(2+t/10f,4)-2);
                        if(t%30==0 && r.shield) r.shield.TryBlock();
                    }
                    yield return null;
                }
                Assert.That(Time.time-start,Is.EqualTo(60).Within(.12));
                foreach(var f in rows.Where(x=>x.name.StartsWith("max,Flame,")))
                {
                    var reference=rows.Single(x=>x.name==f.name.Replace(",Flame,",",Cannon+Archers+Scatter,"));
                    f.damage-=reference.damage; f.hits-=reference.hits;
                }
                var csv=rows.Select(r=>System.FormattableString.Invariant($"{r.name},{r.damage:F1},{r.damage/60:F2},{r.hits},{r.fired},{(r.shield?r.shield.BlockCount:0)}")).ToList();
                csv.Insert(0,"group,key,scenario,damage,dps,hits,shots,blocks");
                File.WriteAllLines("Reports/ReleaseDenseTrips/Bench-"+args[index+1]+".csv",csv);
                foreach(var r in rows) if(r.name.StartsWith("boss,"))
                {
                    Assert.Greater(r.fired,0,r.name);
                    if(r.name.EndsWith(",still")) Assert.Greater(r.hits,0,r.name);
                }
                else if(r.shield) Assert.Greater(r.shield.BlockCount,0,r.name);
            }
            finally {Time.captureDeltaTime=prior;Time.timeScale=scale;Random.state=state;Object.Destroy(root.gameObject);}
        }
    }
}
#endif
