using Joseon.Gameplay.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joseon.Gameplay.Prototype
{
    // Bounded, reused game-native flash/smoke/wood impacts. No persistent ocean fire.
    public sealed class NavalCombatEffects : MonoBehaviour
    {
        public const float CannonBallDiameter = .50f;
        public const int Capacity = 32;
        private static NavalCombatEffects current;
        public static NavalCombatEffects Current => current;
        private readonly Effect[] effects = new Effect[Capacity];
        private int next;
        public Vector2 LastSpawnPosition { get; private set; }
        public int ActiveCount { get { var count = 0; foreach (var effect in effects) if (effect != null && effect.active) count++; return count; } }
        private enum Kind { Muzzle, Impact, Splash, Ram }
        public static void Muzzle(Vector2 origin, Vector2 aim, bool hostile, GameObject owner = null, string weaponId = null) => Emit(origin, aim, Kind.Muzzle, hostile, owner, weaponId);
        public static void Impact(Vector2 position, Vector2 aim, GameObject owner = null, string weaponId = null) => Emit(position, aim, Kind.Impact, false, owner, weaponId);
        public static void Splash(Vector2 position, GameObject owner = null, string weaponId = null) => Emit(position, Vector2.right, Kind.Splash, false, owner, weaponId);
        public static void Ram(Vector2 position, Vector2 aim) => Emit(position, aim, Kind.Ram, true);
        private static void Emit(Vector2 position, Vector2 aim, Kind kind, bool hostile, GameObject owner = null, string weaponId = null)
        {
            CombatSoundBus.Emit(kind == Kind.Muzzle ? CombatSoundCue.Cannon : kind == Kind.Splash ? CombatSoundCue.Splash : CombatSoundCue.WoodImpact, position);
            if (Application.isPlaying && !hostile && !DecorativeLoad.InView(position)) return;
            if (current == null) current = new GameObject("Pooled naval combat effects").AddComponent<NavalCombatEffects>();
            var index = current.next++ % Capacity;
            current.LastSpawnPosition = position;
            if (current.effects[index] == null) current.effects[index] = new Effect(current.transform, index);
            current.effects[index].Show(position, aim, kind, hostile);
            Joseon.Gameplay.Player.PlayerCosmeticsController.BindWeapon(current.effects[index].VisualRoot, hostile ? null : owner, weaponId);
        }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        { if (seconds <= 0) return; foreach (var effect in effects) if (effect != null && effect.active) effect.Advance(seconds); }
        private void OnDisable() { foreach (var effect in effects) if (effect != null) effect.Hide(); }
        private void OnDestroy() { if (current == this) current = null; }
        private sealed class Effect
        {
            public bool active;
            private readonly Transform root;
            public GameObject VisualRoot => root.gameObject;
            private readonly SpriteRenderer core, flare;
            private readonly SpriteRenderer[] smoke = new SpriteRenderer[3];
            private readonly LineRenderer barrel, ring;
            private readonly LineRenderer[] fragments = new LineRenderer[6];
            private readonly SortingGroup group;
            private float elapsed, duration;
            private Kind kind;
            private bool simple;
            private static readonly Vector3[] circle = RingPoints(1f);
            private static readonly Vector3[] ellipse = RingPoints(.48f);
            private static Vector3[] RingPoints(float aspect)
            {
                var points = new Vector3[32];
                for (int i=0; i<points.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / points.Length;
                    points[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a)*aspect);
                }
                return points;
            }
            public Effect(Transform parent, int index)
            {
                root = new GameObject("Reusable naval effect " + index).transform; root.SetParent(parent, false);
                group = root.gameObject.AddComponent<SortingGroup>(); group.sortAtRoot = true;
                core = Sprite("Brief white core", 4); flare = Sprite("Gunpowder flash", 3); flare.sprite = WeaponEffectVisual.FlameSprite;
                for (var i = 0; i < smoke.Length; i++) smoke[i] = Sprite("Gunpowder smoke " + i, 1);
                barrel = Line("Short bronze cannon recoil", 2, 3); ring = Line("Impact/splash ring", 0, 32); ring.loop = true;
                for (var i = 0; i < fragments.Length; i++) fragments[i] = Line("Wood/iron fragment " + i, 2, 2);
                Hide();
            }
            private SpriteRenderer Sprite(string name, int order)
            { var g = new GameObject(name); g.transform.SetParent(root, false); var r = g.AddComponent<SpriteRenderer>(); r.sprite = WeaponEffectVisual.DiscSprite; r.sortingOrder = order; return r; }
            private LineRenderer Line(string name, int order, int count)
            {
                var g = new GameObject(name); g.transform.SetParent(root, false); var r = g.AddComponent<LineRenderer>();
                r.sharedMaterial = WeaponEffectVisual.LineMaterial; r.useWorldSpace = false; r.positionCount = count; r.sortingOrder = order; return r;
            }
            public void Show(Vector2 position, Vector2 aim, Kind type, bool hostile)
            {
                Hide(); kind = type; elapsed = 0; duration = type == Kind.Muzzle ? .42f : type == Kind.Splash ? .32f : .38f;
                root.position = position; root.right = aim.sqrMagnitude < .001f ? Vector2.right : aim.normalized;
                simple = DecorativeLoad.Constrained || Persistence.PrototypeAccessibilitySettings.ReducedEffects;
                ring.enabled = kind != Kind.Muzzle;
                if (ring.enabled) ring.SetPositions(kind == Kind.Splash ? ellipse : circle);
                for (int i=0; i<fragments.Length; i++)
                    fragments[i].enabled = ring.enabled && (!simple || i%2==0);
                group.sortingOrder = hostile ? 30005 : 30003; active = true; root.gameObject.SetActive(true); Draw();
            }
            public void Advance(float seconds) { elapsed += seconds; if (elapsed >= duration) Hide(); else Draw(); }
            private void Draw()
            {
                var phase = elapsed / duration; var muzzle = kind == Kind.Muzzle; var splash = kind == Kind.Splash;
                var ram = kind == Kind.Ram; var flash = Mathf.Clamp01(1 - elapsed / .12f);
                core.enabled = !splash && flash > 0;
                core.transform.localPosition = Vector3.right * (muzzle ? .20f : 0);
                core.transform.localScale = Vector3.one * (ram ? .40f : .65f) * (1 + phase);
                core.color = new Color(1, .94f, .75f, flash * .85f);
                flare.enabled = muzzle && flash > 0;
                flare.transform.localPosition = Vector3.right * .08f;
                flare.transform.up = root.right; flare.transform.localScale = new Vector3(.58f, .88f, 1);
                flare.color = new Color(1, .78f, .37f, flash * .85f);
                barrel.enabled = muzzle && elapsed < .16f;
                barrel.SetPosition(0, Vector3.left * (.26f + flash * .08f)); barrel.SetPosition(1, Vector3.right * .05f); barrel.SetPosition(2, Vector3.right * .13f);
                barrel.startWidth = .17f; barrel.endWidth = .21f; barrel.startColor = new Color(.46f, .35f, .17f); barrel.endColor = new Color(.24f, .20f, .13f);
                for (var i = 0; i < smoke.Length; i++)
                {
                    var puff = smoke[i]; puff.enabled = !splash && !ram && (!simple || i==1);
                    if (!puff.enabled) continue;
                    puff.transform.localPosition = new Vector3((muzzle ? .24f : 0) + phase * (.35f + i * .12f), (i - 1) * (.10f + phase * .20f));
                    puff.transform.localScale = Vector3.one * (.22f + phase * .52f);
                    puff.color = new Color(.70f, .67f, .59f, (1 - phase) * .28f);
                }
                if (muzzle) return;
                var radius = (ram ? .45f : splash ? .65f : .85f) * Mathf.Sqrt(phase + .08f);
                ring.transform.localScale = Vector3.one * radius;
                ring.startWidth = ring.endWidth = .045f * (1 - phase);
                ring.startColor = ring.endColor = splash ? new Color(.71f, .88f, .94f, (1 - phase) * .60f) : new Color(1, .88f, .63f, (1 - phase) * .55f);
                for (var i = 0; i < fragments.Length; i++)
                {
                    var r = fragments[i];
                    if (!r.enabled) continue;
                    if(splash){
                        float fan=(i-2.5f)*.22f;
                        float rise=(.58f+.22f*(i%3))*4*phase*(1-phase);
                        var tip=new Vector3(fan*phase*1.65f,rise);
                        r.SetPosition(0,tip);r.SetPosition(1,tip-new Vector3(.04f*fan,.08f));
                        r.startWidth=.046f;r.endWidth=.016f;
                        r.startColor=r.endColor=new Color(.78f,.95f,1,.78f*(1-phase));
                        continue;
                    }
                    var angle = i * Mathf.PI * 2 / fragments.Length + .17f;
                    var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)); var distance = radius * .80f;
                    r.SetPosition(0, direction * distance); r.SetPosition(1, direction * (distance + .12f));
                    r.startWidth = r.endWidth = .035f;
                    r.startColor = r.endColor = i % 2 == 0 ? new Color(.76f, .57f, .31f, 1 - phase) : new Color(1, .93f, .73f, 1 - phase);
                }
            }
            public void Hide() { active = false; root.gameObject.SetActive(false); }
        }
    }
}
