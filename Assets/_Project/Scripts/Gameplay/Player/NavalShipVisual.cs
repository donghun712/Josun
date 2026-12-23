using Joseon.Gameplay.Prototype;
using Joseon.Gameplay.Weapons;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    [DefaultExecutionOrder(10)]
    public sealed class NavalShipVisual : MonoBehaviour
    {
        public bool IsTurtle { get; private set; }
        public int DirectionIndex { get; private set; } = 1;
        public Vector2 BowDirection => DirectionIndex == 0 ? Vector2.down : DirectionIndex == 1 ? Vector2.right : DirectionIndex == 2 ? Vector2.up : Vector2.left;
        public Vector2 Mouth => Socket(MouthOffset(DirectionIndex, 1));
        public Vector2 Deck => Socket(BowDirection * .13f + Vector2.up * .05f);
        public int OarCount => 0;
        public float ProjectedHullArea => hull == null || hull.sprite == null ? 0 : NavalArtCatalog.Projection(hull.sprite).Area * hull.transform.localScale.x * hull.transform.localScale.y;
        public Bounds HullWorldBounds
        {
            get
            {
                if (hull == null || hull.sprite == null) return new Bounds(transform.position, Vector3.zero);
                var bounds = NavalArtCatalog.Projection(hull.sprite).Bounds;
                return new Bounds(hull.transform.TransformPoint(bounds.center), Vector3.Scale(bounds.size, hull.transform.lossyScale));
            }
        }
        private SpriteRenderer hull, wake, previousHull, standard;
        private static Sprite crescent;
        private Enemies.EnemyActor flagship;
        internal void SetFlagship(Enemies.EnemyActor owner)
        {
            flagship = owner;
            if (owner == null) { if (standard != null) standard.enabled = false; return; }
            if (standard == null) standard = Child("Command crescent",13);
            if (crescent == null)
            {
                const int size = 32;
                var tex = new Texture2D(size,size,TextureFormat.RGBA32,false)
                    { filterMode = FilterMode.Point, hideFlags=HideFlags.DontSave };
                var pixels = new Color[size*size];
                for (int y=0;y<size;y++)
                for (int x=0;x<size;x++)
                {
                    var dx=x-6; var dy=y-22;
                    var color=Color.clear;
                    if (x==4 || x==5) color=x==4 ? new Color(.16f,.08f,.06f) : new Color(.85f,.58f,.26f);
                    if(dx>=0 && Mathf.Abs(dy)<9 && dx<24-Mathf.Max(0,6-Mathf.Abs(dy)))
                    {
                        color=Mathf.Abs(dy)==8 ? new Color(1,.66f,.21f) : new Color(.61f,.07f,.05f);
                        if((dx-9)*(dx-9)+dy*dy<=36 && (dx-9)*(dx-9)+(dy-3)*(dy-3)>30) color=new Color(1,.84f,.36f);
                    }
                    pixels[y*size+x]=color;
                }
                tex.SetPixels(pixels);tex.Apply(false,true);
                crescent=Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.15f,0),26);
                crescent.hideFlags=HideFlags.DontSave;
            }
            standard.sprite=crescent; standard.enabled=true;
            RaiseStandard();
        }
        internal void RaiseStandard()
        {
            if (flagship == null || standard == null) return;
            standard.transform.position=HullWorldBounds.center + Vector3.up*HullWorldBounds.extents.y*.55f;
            var raised=flagship.IsWindingUp;
            standard.transform.localScale=new Vector3(BowDirection.x>0?-1:1,raised?1.23f:1,1);
            standard.color=raised ? Color.white : new Color(.89f,.84f,.83f);
            standard.transform.localRotation=Quaternion.Euler(0,0,raised || Persistence.PrototypeAccessibilitySettings.ReducedEffects ? 0 : 4*Mathf.Sin(Time.time*4));
        }
        private int renderedDirection = -1;
        private float turnBlendRemaining;
        private PlayerFacing playerFacing;
        private bool enemy, commander;
        private float worldLength = 2.8f;
        private Vector2 previousPosition;
        // Frontal dragon head is on the face of the bow, above the keel tip.
        public static Vector2 MouthOffset(int direction, float length) => direction == 0 ? new Vector2(0, -length * .13f) :
            direction == 1 ? new Vector2(length * .43f, length * .07f) : direction == 2 ? new Vector2(0, length * .38f) : new Vector2(-length * .43f, length * .07f);
        public Vector2 Port(bool left)
        {
            var perpendicular = new Vector2(-BowDirection.y, BowDirection.x);
            var offset = DirectionIndex == 1 || DirectionIndex == 3 ? .16f : .28f;
            return Socket(perpendicular * (left ? offset : -offset));
        }
        private Vector2 Socket(Vector2 local) => hull == null ? (Vector2)transform.position + local * worldLength : (Vector2)hull.transform.TransformPoint(local);
        // Battery order: bow, stern, port, starboard. Hull bounds exclude flags/oars.
        public Vector2 BatteryDirection(int bank) => bank == 0 ? BowDirection : bank == 1 ? -BowDirection :
            bank == 2 ? new Vector2(-BowDirection.y, BowDirection.x) : new Vector2(BowDirection.y, -BowDirection.x);
        public Vector2 BatterySocket(int bank)
        {
            var bounds = HullWorldBounds; var direction = BatteryDirection(bank);
            var reach = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.y) * bounds.extents.y;
            return (Vector2)bounds.center + direction * reach * .90f;
        }
        public void Configure(bool enemyShip = false, bool commandShip = false, float length = 2.8f)
        {
            renderedDirection = -1;
            turnBlendRemaining = 0;
            enemy = enemyShip; commander = commandShip; worldLength = length;
            transform.localScale = Vector3.one;
            var parentRenderer = GetComponent<SpriteRenderer>(); if (parentRenderer != null) parentRenderer.enabled = false;
            SpriteDepthVisual.Configure(gameObject, -.55f);
            playerFacing = GetComponent<PlayerFacing>(); previousPosition = transform.position;
            if (hull == null)
            {
                hull = Child("Ship hull", 10); previousHull = Child("Ship turn blend", 10); previousHull.enabled = false;
                WorldInkMaterial.Apply(hull); WorldInkMaterial.Apply(previousHull);
                wake = Child("Translucent stern wake", -2); wake.sprite = WeaponEffectVisual.DiscSprite;
            }
            // Pooled/editor-hot-reloaded ships may retain children from the old renderer.
            // Never hide weapon telegraphs: only retire the specifically named legacy oars.
            foreach (var line in GetComponentsInChildren<LineRenderer>(true))
                if (line.name.StartsWith("Physical oar ")) line.enabled = false;
            RenderPose(DirectionIndex, 0, false);
        }
        private SpriteRenderer Child(string name, int order)
        { var g = new GameObject(name); g.transform.SetParent(transform, false); var r = g.AddComponent<SpriteRenderer>(); r.sortingOrder = order; return r; }
        public void SetTurtle()
        {
            if (IsTurtle) return;
            var oldSprite = hull.sprite; var oldScale = hull.transform.localScale;
            var oldPosition = hull.transform.localPosition;
            IsTurtle = true; RenderPose(DirectionIndex, 0, false);
            if (Application.isPlaying)
            {
                previousHull.sprite = oldSprite; previousHull.transform.localScale = oldScale;
                previousHull.transform.localPosition = oldPosition;
                turnBlendRemaining = .14f; previousHull.enabled = true; previousHull.color = Color.white;
                hull.color = new Color(1, 1, 1, 0);
            }
        }
        public void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude < .001f) return;
            var next = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y) ? (direction.x >= 0 ? 1 : 3) : direction.y >= 0 ? 2 : 0;
            // Hysteresis suppresses diagonal direction flicker without making controls heavy.
            if (next != DirectionIndex && Vector2.Dot(direction.normalized, BowDirection) > .66f) return;
            DirectionIndex = next;
        }
        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f)
            {
                // Selection remains paused while the brief ship refit crossfade completes.
                if (turnBlendRemaining > 0) { turnBlendRemaining = Mathf.Max(0, turnBlendRemaining - Time.unscaledDeltaTime); RenderPose(DirectionIndex, 0, false); }
                return;
            }
            turnBlendRemaining = Mathf.Max(0, turnBlendRemaining - Time.deltaTime);
            var movement = (Vector2)transform.position - previousPosition; previousPosition = transform.position;
            if (playerFacing != null) Face(playerFacing.Direction); else if (!enemy) Face(movement);
            var moving = movement.sqrMagnitude > .000001f;
            if (enemy && renderedDirection == DirectionIndex && turnBlendRemaining <= 0 &&
                !previousHull.enabled && hull.sprite != null)
            {
                if (wake.enabled != moving) wake.enabled = moving;
            }
            else RenderPose(DirectionIndex, 0, moving);
            RaiseStandard();
        }
        public void RenderPose(int direction, float rowingPhase, bool moving)
        {
            if (hull == null) return;
            if (Application.isPlaying && renderedDirection >= 0 && renderedDirection != direction)
            {
                previousHull.sprite = hull.sprite; previousHull.transform.localScale = hull.transform.localScale;
                previousHull.transform.localPosition = hull.transform.localPosition;
                turnBlendRemaining = .14f;
            }
            renderedDirection = direction;
            DirectionIndex = direction;
            hull.sprite = enemy ? NavalArtCatalog.EnemyHull(commander, direction) : NavalArtCatalog.Hull(IsTurtle, direction);
            if (hull.sprite == null) return;
            var scale = NavalArtCatalog.HullScale(enemy, commander, IsTurtle, direction, worldLength);
            hull.transform.localScale = Vector3.one * scale;
            hull.transform.localPosition = -NavalArtCatalog.Projection(hull.sprite).Bounds.center * scale;
            var blend = turnBlendRemaining / .14f;
            previousHull.enabled = blend > 0; previousHull.color = new Color(1, 1, 1, blend); hull.color = new Color(1, 1, 1, 1 - blend);
            wake.enabled = moving;
            wake.transform.localPosition = -(Vector3)BowDirection * worldLength * .45f;
            wake.transform.localScale = new Vector3(worldLength * .40f, worldLength * .20f, 1);
            wake.color = new Color(.72f, .9f, 1f, .12f);
        }
    }
}
