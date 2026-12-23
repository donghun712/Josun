using Joseon.Gameplay.Data;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Weapons;
using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    // Bounded, scene-owned ground marks and quiet ambience. Rendering only: no physics,
    // random-state consumption, progression, or changes to music/cold-exposure rules.
    public sealed class QualityWorldAtmosphere : MonoBehaviour
    {
        public const int MarkCapacity = 64;
        private readonly SpriteRenderer[] marks = new SpriteRenderer[MarkCapacity];
        private readonly float[] born = new float[MarkCapacity];
        private readonly Color[] colors = new Color[MarkCapacity];
        private readonly AudioClip[] steps = new AudioClip[3];
        private readonly AudioClip[] hooves = new AudioClip[3];
        private Transform player;
        private MountedSoldierVisual mounted;
        private StageEnvironmentData environment;
        private AudioSource ambient, stride;
        private Vector2 previous;
        private float distance;
        private float nextMountCheck;
        private int next, step;
        private readonly Vector2[] drift=new Vector2[MarkCapacity];
        private float nextDust;
        private int mote;
        private void AmbientMark()
        {
            if(environment==null||naval||Time.time<nextDust||DecorativeLoad.Constrained||Persistence.PrototypeAccessibilitySettings.ReducedEffects)return;
            nextDust=Time.time+.23f;
            var theme=environment.Theme;
            if(theme==TemporaryEnvironmentTheme.WinterFort||environment.Weather!=StageWeatherKind.None)return;
            var p=(Vector2)player.position+new Vector2(Mathf.Repeat(++mote*7.31f,21)-10.5f,Mathf.Repeat(mote*3.87f,11)-5.5f);
            var mark=marks[next];
            bool cinder=theme==TemporaryEnvironmentTheme.CharredVillage;
            bool shore=theme==TemporaryEnvironmentTheme.CoastalCamp;
            bool dark=theme==TemporaryEnvironmentTheme.NightCourtyard;
            drift[next]=new Vector2(.38f+.07f*(mote%4),cinder?.8f:shore?.07f:-.49f);
            colors[next]=cinder?new Color(1,.46f,.12f,.7f):dark?new Color(.99f,.78f,.36f,.56f):
                shore?new Color(.94f,.78f,.56f,.26f):new Color(.9f,.63f,.21f,.65f);
            mark.transform.position=p;
            mark.transform.localScale=shore?new Vector3(.46f,.058f,1):new Vector3(.12f,.055f,1);
            mark.transform.rotation=Quaternion.Euler(0,0,shore?0:mote*57);
            born[next]=Time.time;mark.enabled=true;next=(next+1)%MarkCapacity;
        }
        private bool naval, wasPaused;
        public int EmittedMarks { get; private set; }
        public AudioSource AmbientSource => ambient;
        public static string Surface(StageEnvironmentData env) => env == null ? "grass" : env.Theme switch
        {
            TemporaryEnvironmentTheme.WinterFort => "snow",
            TemporaryEnvironmentTheme.PalaceCourtyard or TemporaryEnvironmentTheme.NightCourtyard => "concrete",
            TemporaryEnvironmentTheme.CoastalCamp => "wood",
            _ => "grass"
        };
        public static string Ambience(StageEnvironmentData env, bool sea) => sea ? "Sea" :
            env != null && env.Weather == StageWeatherKind.Rain ? "Rain" :
            env != null && env.Theme == TemporaryEnvironmentTheme.CharredVillage ? "Fire" : "Wind";
        public void Initialize(StageEnvironmentData env, Transform focus, bool sea)
        {
            environment = env; player = focus; naval = sea; previous = focus.position;
            if (QualityPresentationStyle.Baseline) { enabled = false; return; }
            ambient = gameObject.AddComponent<AudioSource>(); ambient.playOnAwake = false; ambient.loop = true;
            ambient.clip = QualityAudioCatalog.Ambient(Ambience(env, sea)); ambient.volume = (sea ? .085f : .045f) * LocalOptions.Effects * .1f;
            ambient.spatialBlend = 0; if (ambient.clip != null) ambient.Play();
            stride = gameObject.AddComponent<AudioSource>(); stride.playOnAwake = false; stride.spatialBlend = 0; stride.volume = .065f * LocalOptions.Effects * .1f;
            for (var i = 0; i < 3; i++) { steps[i] = QualityAudioCatalog.Step(Surface(env), i); hooves[i] = QualityAudioCatalog.Hoof(i); }
            for (var i = 0; i < marks.Length; i++)
            {
                var mark = new GameObject("Reusable ground mark " + i); mark.transform.SetParent(transform, false);
                marks[i] = mark.AddComponent<SpriteRenderer>(); marks[i].sprite = WeaponEffectVisual.DiscSprite;
                marks[i].sortingOrder = 710; marks[i].enabled = false;
            }
        }
        private void LateUpdate()
        {
            if (player == null) return;
            var paused = Time.timeScale <= 0;
            if (paused != wasPaused)
            {
                if (ambient != null) { if (paused) ambient.Pause(); else ambient.UnPause(); }
                if (stride != null) { if (paused) stride.Pause(); else stride.UnPause(); }
                wasPaused = paused;
            }
            if (paused) { previous = player.position; return; }
            if (mounted == null && Time.unscaledTime >= nextMountCheck)
            { mounted = player.GetComponent<MountedSoldierVisual>(); nextMountCheck = Time.unscaledTime + .4f; }
            var move = (Vector2)player.position - previous; previous = player.position;
            if (move.sqrMagnitude < 1f) distance += move.magnitude; else distance = 0;
            var riding = mounted != null && mounted.IsMounted;
            if (distance >= (naval ? .55f : riding ? .48f : .34f))
            {
                distance=0;
                // Thin decorative prints under load without changing stride audio or combat timing.
                if(naval || !DecorativeLoad.Constrained || (step & 2)==0) Emit(move.normalized,riding);
                if(naval && !DecorativeLoad.Constrained && !Persistence.PrototypeAccessibilitySettings.ReducedEffects)
                    Emit(move.normalized,riding,true);
                if (!naval && stride != null)
                { var clip = riding ? hooves[step % 3] : steps[step % 3]; if (clip != null) stride.PlayOneShot(clip); }
                step++;
            }
            AmbientMark();
            for (var i = 0; i < marks.Length; i++)
            {
                if (marks[i] == null || !marks[i].enabled) continue;
                if(drift[i]!=Vector2.zero){
                    marks[i].transform.position+=(Vector3)drift[i]*Time.deltaTime;
                    if(!naval && Mathf.Abs(drift[i].y)>.1f)marks[i].transform.Rotate(0,0,90*Time.deltaTime);
                }
                var life = Lifetime; var t = (Time.time - born[i]) / life;
                marks[i].enabled = t < 1;
                var c = colors[i]; c.a *= 1 - Mathf.SmoothStep(0, 1, t); marks[i].color = c;
                if (naval) marks[i].transform.localScale += new Vector3(.32f, .18f, 0) * Time.deltaTime;
            }
        }
        private float Lifetime => naval ? 2.2f : environment != null && environment.Theme == TemporaryEnvironmentTheme.WinterFort ? 7f : 1.6f;
        private void Emit(Vector2 direction, bool riding,bool opposite=false)
        {
            var mark = marks[next]; if (mark == null) return;
            var side = new Vector2(-direction.y, direction.x) * ((step % 2 == 0 ? -1 : 1) * (riding ? .14f : .075f));
            var position = (Vector2)player.position + Vector2.down * (naval ? .3f : riding ? .69f : .48f);
            drift[next]=Vector2.zero;
            if (naval){
                position-=direction*1.1f;
                side=Vector2.Perpendicular(direction)*(opposite?-1:1)*.35f;
                drift[next]=side*1.5f-direction*.18f;
            }
            mark.transform.position = position + side;
            mark.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - (naval ? (opposite?-22:22):90));
            mark.transform.localScale = naval ? new Vector3(.72f, .28f, 1) : new Vector3(riding ? .14f : .075f, riding ? .12f : .18f, 1);
            var snow = environment != null && environment.Theme == TemporaryEnvironmentTheme.WinterFort;
            colors[next] = naval ? new Color(.65f, .87f, .9f, .27f) : snow ? new Color(.25f, .35f, .43f, .19f) : new Color(.38f, .31f, .22f, .19f);
            born[next] = Time.time; mark.color = colors[next]; mark.enabled = true;
            next = (next + 1) % marks.Length; EmittedMarks++;
        }
        private void OnDisable()
        { if (ambient != null) ambient.Stop(); if (stride != null) stride.Stop(); foreach (var mark in marks) if (mark != null) mark.enabled = false; }
    }
}
