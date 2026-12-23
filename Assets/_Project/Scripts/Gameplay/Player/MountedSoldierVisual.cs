using System.Collections.Generic;
using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Player
{
    public sealed class MountedSoldierVisual : MonoBehaviour
    {
        public const float HeightRatio = 1.4f;
        public const float StrideDistance = 3.6f;
        private SpriteRenderer owner;
        private PlayerFacing facing;
        private MountedAnimationCatalog.Clip clips;
        private readonly List<Sprite> copies = new List<Sprite>();
        private readonly Dictionary<Sprite, Mesh> full = new Dictionary<Sprite, Mesh>();
        private readonly Dictionary<Sprite, Mesh> upper = new Dictionary<Sprite, Mesh>();
        private readonly Dictionary<Sprite, Mesh> lower = new Dictionary<Sprite, Mesh>();
        private readonly Dictionary<Sprite, Mesh> saingeomFull = new Dictionary<Sprite, Mesh>(), saingeomUpper = new Dictionary<Sprite, Mesh>();
        private readonly Dictionary<Mesh, Vector3[]> baseVertices = new Dictionary<Mesh, Vector3[]>(), tweenVertices = new Dictionary<Mesh, Vector3[]>();
        private SpriteRenderer heldSword;
        private bool usesSaingeom;
        private bool usesLongSword;
        private bool integratedSword;
        private MeshRenderer bodyRenderer, horseRenderer;
        private MeshFilter bodyFilter, horseFilter;
        private MaterialPropertyBlock properties;
        private Material material;
        private float phase, weight, stopped, elapsed, windup, ppu, referenceHeight;
        private bool attacking, preparing;
        private Vector2 attackForward;
        private int character;
        public bool IsMounted { get; private set; }
        public bool IsAttacking => attacking;
        public bool IsPreparing => attacking && preparing;
        public PlayerVisualDirection Direction { get; private set; }
        public bool FacingLeft { get; private set; }
        public float Phase => phase;
        public int WalkFrame { get; private set; }
        public int AttackFrame { get; private set; }
        public string HorseFrameName { get; private set; }
        public float HeadOffset => referenceHeight * (HeightRatio - .42f) * Mathf.Abs(transform.lossyScale.y) + .18f;
        public Sprite CurrentSprite { get; private set; }
        public bool HasHeldSaingeom => heldSword != null && heldSword.enabled;
        public SpriteRenderer HeldSword => heldSword;
        public bool UsesIntegratedSword => integratedSword;
        public int CachedMeshCount => full.Count + upper.Count + lower.Count + saingeomFull.Count + saingeomUpper.Count;

        public void Initialize(int index, float originalHeight, Material sharedMaterial, string atlasResource = null)
        {
            if (IsMounted) return;
            owner = GetComponent<SpriteRenderer>(); facing = GetComponent<PlayerFacing>(); character = index;
            referenceHeight = originalHeight; material = sharedMaterial; properties = new MaterialPropertyBlock();
            integratedSword = !string.IsNullOrEmpty(atlasResource);
            var source = integratedSword ? MountedAnimationCatalog.GetResource(atlasResource) : MountedAnimationCatalog.Get(index);
            ppu = source.Anchors.bodyHeight / (referenceHeight * HeightRatio);
            clips = new MountedAnimationCatalog.Clip { Anchors = source.Anchors };
            for (var direction = 0; direction < 3; direction++)
            {
                clips.Walk[direction] = Normalize(source.Walk[direction], direction);
                clips.Attack[direction] = Normalize(source.Attack[direction], direction + 3);
            }
            bodyRenderer = Renderer("Mounted rider", out bodyFilter);
            horseRenderer = Renderer("Mounted continuous horse gait", out horseFilter);
            IsMounted = true; Render();
        }
        private Sprite[] Normalize(Sprite[] source, int row)
        {
            var result = new Sprite[source.Length];
            var anchors = clips.Anchors;
            for (var i = 0; i < source.Length; i++)
            {
                var frame = source[i];
                var index = row * MountedAnimationCatalog.Frames + i;
                var pivot = new Vector2(anchors.center[index] / frame.rect.width,
                    (anchors.ground[index] + referenceHeight * .42f * ppu) / frame.rect.height);
                var sprite = Sprite.Create(frame.texture, frame.rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                sprite.name = frame.name; copies.Add(sprite); result[i] = sprite;
                var bounds = new Rect(-sprite.pivot / ppu, sprite.rect.size / ppu);
                full[sprite] = MountedAnimationCatalog.Silhouette(sprite, anchors);
                // Horse locomotion is kept underneath the independent rider attack.
                var split = (anchors.saddle[index] - sprite.pivot.y) / ppu;
                var region = Rect.MinMaxRect(bounds.xMin, bounds.yMin, bounds.xMax, split);
                lower[sprite] = MotionMeshSlice.Crop(full[sprite], region, true);
                foreach (var mesh in new[] { full[sprite], lower[sprite] })
                { PrepareTweenMesh(mesh); }
                upper[sprite] = MotionMeshSlice.Crop(full[sprite], region, false);
                if (character == 0 && !integratedSword && SaingeomSkinCatalog.Get(sprite) != null)
                {
                    saingeomFull[sprite] = SaingeomSkinCatalog.Body(sprite);
                    saingeomUpper[sprite] = MotionMeshSlice.Crop(saingeomFull[sprite], region, false);
                    PrepareTweenMesh(saingeomFull[sprite]);
                }
            }
            return result;
        }
        private void PrepareTweenMesh(Mesh mesh)
        {
            mesh.MarkDynamic(); baseVertices[mesh] = mesh.vertices; tweenVertices[mesh] = (Vector3[])baseVertices[mesh].Clone();
            // Conservative culling bounds include the hoof in-betweens without recalculating per frame.
            var bounds = mesh.bounds; bounds.Expand(referenceHeight * HeightRatio * .5f); mesh.bounds = bounds;
        }
        private MeshRenderer Renderer(string name, out MeshFilter filter)
        {
            var child = new GameObject(name); child.transform.SetParent(transform, false);
            filter = child.AddComponent<MeshFilter>(); var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false; return renderer;
        }
        public void Advance(float distance, float seconds)
        {
            if (!IsMounted || seconds <= 0f) return;
            distance = Mathf.Max(0f, distance);
            if (stopped >= .14f && distance >= .00001f) phase = 0f;
            stopped = distance < .00001f ? stopped + seconds : 0f;
            // Never accumulate phase while blocked, paused or teleported. Smooth start/stop weight.
            phase = Mathf.Repeat(phase + Mathf.Min(distance / StrideDistance, seconds * 3.5f), 1f);
            weight = Mathf.MoveTowards(weight, Mathf.Clamp01(distance / seconds / 2.5f), seconds * 7f);
            if (attacking)
            {
                elapsed += seconds;
                if (preparing)
                {
                    AttackFrame = Mathf.Min(2, Mathf.FloorToInt(elapsed / windup * 3f));
                    if (elapsed > windup + .5f) CancelAttack();
                }
                else
                {
                    var duration = usesLongSword ? .16f : integratedSword ? .24f : .32f;
                    AttackFrame = Mathf.Min(7, 3 + Mathf.FloorToInt(elapsed / duration * 5f));
                    if (elapsed >= duration) CancelAttack();
                }
            }
        }
        public bool PrepareAttack(float seconds, Vector2 direction)
        {
            if (!IsMounted || attacking) return false;
            attackForward = direction.sqrMagnitude > .001f ? direction.normalized : facing.Direction;
            attacking = preparing = true; elapsed = 0; windup = Mathf.Max(.01f, seconds); AttackFrame = 0; Render(); return true;
        }
        public bool CommitAttack(Vector2 direction)
        {
            if (!IsMounted || attacking && !preparing && (!usesLongSword || elapsed<.065f)) return false;
            attackForward = direction.sqrMagnitude > .001f ? direction.normalized : facing.Direction;
            attacking = true; preparing = false; elapsed = 0; AttackFrame = 3; Render(); return true;
        }
        public void CancelAttack() { attacking = preparing = false; }
        public void SetSwordSkin(bool awakened) { usesSaingeom = awakened && character == 0; if (IsMounted) Render(); }
        public void SetLongSwordSkin(bool active) { usesLongSword = active && character == 0 && !integratedSword; if (IsMounted) Render(); }
        public void Render()
        {
            if (!IsMounted) return;
            var forward = attacking ? attackForward : facing.Direction;
            Direction = PlayerVisualDirections.Resolve(forward, Direction);
            FacingLeft = Direction == PlayerVisualDirection.Side && forward.x < 0;
            var moving = stopped < .14f && weight > .01f;
            WalkFrame = moving ? Mathf.FloorToInt(phase * MountedAnimationCatalog.Frames) % MountedAnimationCatalog.Frames : 0;
            var walk = clips.Walk[(int)Direction][WalkFrame];
            // The old hero atlas has cross-cell blade spill in its third preparation
            // pose. Hold the reviewed second pose instead of displaying that fragment.
            // Logical phase/contact time and the five recovery poses are unchanged.
            var visualAttackFrame = integratedSword && preparing && AttackFrame == 2 ? 1 : AttackFrame;
            var attack = clips.Attack[(int)Direction][visualAttackFrame];
            var fraction = moving ? Mathf.Repeat(phase * MountedAnimationCatalog.Frames, 1f) : 0f;
            TweenHooves(full[walk], walk, fraction); TweenHooves(lower[walk], walk, fraction);
            if (saingeomFull.TryGetValue(walk, out var skinnedWalk)) TweenHooves(skinnedWalk, walk, fraction);
            if (integratedSword && attacking) TweenHooves(full[attack], attack, fraction, moving ? walk : null);
            CurrentSprite = attacking ? attack : walk; owner.sprite = CurrentSprite; owner.flipX = FacingLeft; owner.forceRenderingOff = true;
            properties.SetTexture("_MainTex", CurrentSprite.texture); properties.SetColor("_Color", owner.color);
            properties.SetVector("_RendererColor", Vector4.one); properties.SetVector("_Flip", Vector4.one);
            properties.SetVector("_Motion", Vector4.zero); properties.SetVector("_Gait", Vector4.zero); properties.SetFloat("_FrameBlend", 1f);
            var mirror = new Vector3(FacingLeft ? -1 : 1, 1, 1);
            bodyRenderer.transform.localScale = mirror; horseRenderer.transform.localScale = mirror;
            bodyRenderer.sortingLayerID = horseRenderer.sortingLayerID = owner.sortingLayerID;
            bodyRenderer.sortingOrder = owner.sortingOrder; horseRenderer.sortingOrder = owner.sortingOrder - 1;
            bodyRenderer.enabled = true;
            bodyFilter.sharedMesh = attacking
                ? integratedSword ? full[attack] : (usesSaingeom || usesLongSword) && saingeomUpper.TryGetValue(attack, out var attackMesh) ? attackMesh : upper[attack]
                : (usesSaingeom || usesLongSword) && saingeomFull.TryGetValue(walk, out var walkMesh) ? walkMesh : full[walk];
            bodyRenderer.SetPropertyBlock(properties);
            // The hero's authored full pose already has exactly one blade. Reusing a
            // travel layer would duplicate it; deform this pose's hooves to the live gait.
            horseRenderer.enabled = attacking && !integratedSword;
            if (horseRenderer.enabled)
            {
                horseFilter.sharedMesh = lower[walk];
                properties.SetTexture("_MainTex", walk.texture); horseRenderer.SetPropertyBlock(properties);
            }
            HorseFrameName = walk.name;
            PlaceSword();
        }
        private void TweenHooves(Mesh mesh, Sprite frame, float fraction, Sprite locomotion = null)
        {
            // Geometry-only in-betweens: never cross-fade doubled horse/rider silhouettes.
            var anchors = clips.Anchors; var index = System.Array.IndexOf(anchors.names, frame.name);
            var row = (int)Direction; var nextIndex = row * 8 + (WalkFrame + 1) % 8;
            var nextFrame = clips.Walk[row][(WalkFrame + 1) % 8];
            var maxOffset = referenceHeight * HeightRatio * .22f;
            var left = Vector2.ClampMagnitude(((anchors.leftHooves[nextIndex] - nextFrame.pivot) - (anchors.leftHooves[index] - frame.pivot)) / ppu, maxOffset);
            var right = Vector2.ClampMagnitude(((anchors.rightHooves[nextIndex] - nextFrame.pivot) - (anchors.rightHooves[index] - frame.pivot)) / ppu, maxOffset);
            if (locomotion != null)
            {
                var gaitIndex = System.Array.IndexOf(anchors.names, locomotion.name);
                var t = Mathf.SmoothStep(0, 1, fraction);
                left = Vector2.ClampMagnitude((Vector2.Lerp(anchors.leftHooves[gaitIndex] - locomotion.pivot,
                    anchors.leftHooves[nextIndex] - nextFrame.pivot, t) - (anchors.leftHooves[index] - frame.pivot)) / ppu, maxOffset);
                right = Vector2.ClampMagnitude((Vector2.Lerp(anchors.rightHooves[gaitIndex] - locomotion.pivot,
                    anchors.rightHooves[nextIndex] - nextFrame.pivot, t) - (anchors.rightHooves[index] - frame.pivot)) / ppu, maxOffset);
            }
            var original = baseVertices[mesh]; var result = tweenVertices[mesh];
            var ground = (anchors.ground[index] - frame.pivot.y) / ppu; var height = referenceHeight * HeightRatio;
            var blend = locomotion != null ? 1f : Mathf.SmoothStep(0f, 1f, fraction);
            for (var i = 0; i < original.Length; i++)
            {
                var point = original[i];
                var foot = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .44f, (point.y - ground) / height));
                var bank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-height * .06f, height * .06f, point.x));
                var offset = Vector2.Lerp(left, right, bank) * (blend * foot);
                result[i] = point + new Vector3(offset.x, offset.y, 0);
            }
            mesh.vertices = result; // Reuse buffers and topology; no per-frame sprite/mesh allocation.
        }
        private void PlaceSword()
        {
            var pose = usesSaingeom || usesLongSword ? SaingeomSkinCatalog.Get(CurrentSprite) : null;
            if (usesLongSword && (pose == null || pose.bladeLength <= 0))
            {
                // Existing travel art has the blade sheathed. Place one drawn long sword
                // in the riding hand without manufacturing a second rider or blade.
                var hand = Direction == PlayerVisualDirection.Side ? new Vector2(.16f, .34f)
                    : new Vector2(Direction == PlayerVisualDirection.Front ? -.16f : .16f, .34f);
                pose = new SaingeomSkinCatalog.Pose { guard = CurrentSprite.pivot + hand * (referenceHeight * ppu),
                    direction = Direction == PlayerVisualDirection.Side ? new Vector2(1f, -.65f).normalized
                        : new Vector2(Direction == PlayerVisualDirection.Front ? -.6f : .6f, -.8f),
                    bladeLength = clips.Anchors.bodyHeight * .4f };
            }
            if (pose == null || pose.bladeLength <= 0) { if (heldSword != null) heldSword.enabled = false; return; }
            if (heldSword == null)
            {
                heldSword = new GameObject("Mounted held Saingeom").AddComponent<SpriteRenderer>();
                heldSword.transform.SetParent(transform, false); heldSword.sprite = SaingeomSkinCatalog.Sword;
                Prototype.WorldInkMaterial.Apply(heldSword, true);
            }
            heldSword.sprite = usesLongSword ? PlayerSpriteFacingVisual.LongSwordSprite : SaingeomSkinCatalog.Sword;
            if (heldSword.sprite == null) return;
            heldSword.enabled = true; heldSword.color = owner.color;
            var mirror = FacingLeft ? -1 : 1;
            var point = (pose.guard - CurrentSprite.pivot) / ppu;
            heldSword.transform.localPosition = new Vector3(point.x * mirror, point.y, -.001f);
            heldSword.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(pose.direction.y, pose.direction.x * mirror) * Mathf.Rad2Deg - 90f);
            var scale = pose.bladeLength / ppu / (heldSword.sprite.rect.height * .75f / heldSword.sprite.pixelsPerUnit);
            if (usesLongSword && !integratedSword) scale *= PlayerSpriteFacingVisual.SsangryonggeomVisualLength;
            heldSword.transform.localScale = new Vector3(scale * (usesLongSword ? 1f : 1.5f), scale, 1);
            heldSword.sortingLayerID = owner.sortingLayerID;
            heldSword.sortingOrder = owner.sortingOrder + (usesLongSword && Direction == PlayerVisualDirection.Side ? 1 : -2);
        }
        public void Hide()
        {
            CancelAttack(); if (bodyRenderer != null) bodyRenderer.enabled = false; if (horseRenderer != null) horseRenderer.enabled = false;
            if (heldSword != null) heldSword.enabled = false;
        }
        private void OnDisable()
        {
            Hide();
        }
        private void OnDestroy()
        {
            foreach (var mesh in full.Values) Release(mesh); foreach (var mesh in upper.Values) Release(mesh); foreach (var mesh in lower.Values) Release(mesh);
            foreach (var sprite in copies) Release(sprite);
            foreach (var mesh in saingeomFull.Values) Release(mesh); foreach (var mesh in saingeomUpper.Values) Release(mesh);
        }
        private static void Release(Object value) { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
    }
}
