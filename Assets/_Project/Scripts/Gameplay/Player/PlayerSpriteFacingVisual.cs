using UnityEngine;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Data;

namespace Joseon.Gameplay.Player
{
    public enum PlayerVisualDirection
    {
        Front,
        Side,
        Back
    }

    [RequireComponent(typeof(PlayerFacing), typeof(SpriteRenderer))]
    [DefaultExecutionOrder(100)]
    public sealed class PlayerSpriteFacingVisual : MonoBehaviour
    {
        private const int FramesPerDirection = 4;
        private PlayerFacing facing;
        private SpriteRenderer spriteRenderer;
        private PlayerInputReader input;
        private readonly Sprite[] frontFrames = new Sprite[FramesPerDirection];
        private readonly Sprite[] sideFrames = new Sprite[FramesPerDirection];
        private readonly Sprite[] backFrames = new Sprite[FramesPerDirection];
        // Separate side cycle: currently enabled for the sword user's in-game art test.
        private Sprite[] reviewedSideFrames;
        private Sprite[] frontWalkFrames, backWalkFrames;
        private readonly System.Collections.Generic.Dictionary<WeaponBehaviourType, Sprite[][]> attackFrames = new System.Collections.Generic.Dictionary<WeaponBehaviourType, Sprite[][]>();
        private bool spriteAttacking, preparing;
        private float attackElapsed, attackWindup;
        private WeaponBehaviourType attackStyle;
        private PlayerVisualDirection attackDirection;
        private bool attackFlip;
        private Sprite[] activeWalk;
        public bool HasFrontBackWalk => frontWalkFrames != null && backWalkFrames != null;
        public bool IsSpriteAttacking => IsMounted ? mountedVisual.IsAttacking : spriteAttacking;
        public bool IsPreparingAttack => IsMounted ? mountedVisual.IsPreparing : spriteAttacking && preparing;
        public WeaponBehaviourType ActiveAttackStyle => IsMounted ? PrimaryAttackStyle ?? attackStyle : attackStyle;
        private MountedSoldierVisual mountedVisual;
        private int characterIndex;
        internal bool UseUnitPalette { get; set; }
        public bool IsMounted => mountedVisual != null && mountedVisual.IsMounted;
        public MountedSoldierVisual MountedVisual => mountedVisual;
        public float HealthBarOffset => IsMounted ? mountedVisual.HeadOffset : .78f;
        public void Mount(string atlasResource = null)
        {
            if (IsMounted) return;
            CancelSpriteAttack();
            mountedVisual = GetComponent<MountedSoldierVisual>();
            if (mountedVisual == null) mountedVisual = gameObject.AddComponent<MountedSoldierVisual>();
            mountedVisual.Initialize(characterIndex, referenceHeight, gaitMaterial, atlasResource);
            mountedVisual.SetSwordSkin(UsesSaingeom);
            mountedVisual.SetLongSwordSkin(UsesSsangryonggeom);
            ApplyFacing();
        }
        public WeaponBehaviourType? PrimaryAttackStyle { get; private set; }
        public bool AllowsAttackAnimation(WeaponBehaviourType style) => !PrimaryAttackStyle.HasValue || PrimaryAttackStyle.Value == style;
        public void ConfigurePrimaryAttack(WeaponBehaviourType style) { CancelSpriteAttack(); PrimaryAttackStyle = style; if (style != WeaponBehaviourType.SwordArc) { SetSwordSkin(false); SetLongSwordSkin(false); } }
        public int CurrentAttackFrame { get; private set; }
        private float referenceHeight;
        private float contactGround = float.NaN;
        public float ContactOffset { get; private set; }
        public bool HasReviewedSideWalk => reviewedSideFrames != null;
        public bool UsesReviewedSideWalk => HasReviewedSideWalk && CurrentDirection == PlayerVisualDirection.Side;
        private float gaitPhase;
        private float gaitWeight;
        private Vector3 previousPosition;
        private MaterialPropertyBlock frameProperties;
        private static Material gaitMaterial;
        private readonly System.Collections.Generic.List<Sprite> normalizedFrames = new System.Collections.Generic.List<Sprite>();
        private readonly System.Collections.Generic.Dictionary<Sprite, Mesh> silhouetteMeshes = new System.Collections.Generic.Dictionary<Sprite, Mesh>();
        private MeshRenderer motionRenderer;
        private MeshFilter motionFilter;
        private MeshRenderer legRenderer;
        private MeshFilter legFilter;
        private readonly System.Collections.Generic.Dictionary<Sprite, Mesh> upperAttackMeshes = new System.Collections.Generic.Dictionary<Sprite, Mesh>();
        private readonly System.Collections.Generic.Dictionary<Sprite, Mesh> walkingLegMeshes = new System.Collections.Generic.Dictionary<Sprite, Mesh>();
        private float stoppedTime;
        public bool UsesSaingeom { get; private set; }
        public bool UsesSsangryonggeom { get; private set; }
        private bool UsesReplacementSword => UsesSaingeom || UsesSsangryonggeom;
        public const float SsangryonggeomVisualLength = 1.2f;
        public static Sprite LongSwordSprite => Resources.Load<Sprite>("PrototypeArt/Weapon_Ssangryonggeom_Single_v1");
        public SpriteRenderer HeldSaingeom => heldSaingeom;
        private SpriteRenderer heldSaingeom;
        private readonly System.Collections.Generic.Dictionary<Sprite, Mesh> saingeomMeshes = new System.Collections.Generic.Dictionary<Sprite, Mesh>();
        public void SetLongSwordSkin(bool active)
        {
            active &= PrimaryAttackStyle == WeaponBehaviourType.SwordArc;
            if (UsesSsangryonggeom == active) return;
            UsesSsangryonggeom = active;
            if (IsMounted) mountedVisual.SetLongSwordSkin(active);
            foreach (var mesh in upperAttackMeshes.Values) Release(mesh);
            foreach (var mesh in walkingLegMeshes.Values) Release(mesh);
            upperAttackMeshes.Clear(); walkingLegMeshes.Clear();
            ApplyFacing();
        }
        public void SetSwordSkin(bool awakened)
        {
            awakened &= PrimaryAttackStyle == WeaponBehaviourType.SwordArc;
            if (UsesSaingeom == awakened) return;
            UsesSaingeom = awakened;
            if (IsMounted) mountedVisual.SetSwordSkin(awakened);
            if (awakened) foreach (var frame in normalizedFrames) BodyMesh(frame);
            foreach (var mesh in upperAttackMeshes.Values) Release(mesh);
            foreach (var mesh in walkingLegMeshes.Values) Release(mesh);
            upperAttackMeshes.Clear(); walkingLegMeshes.Clear();
            ApplyFacing();
        }
        private Mesh BodyMesh(Sprite sprite)
        {
            if (UsesReplacementSword && SaingeomSkinCatalog.Get(sprite) != null)
            {
                if (!saingeomMeshes.TryGetValue(sprite, out var mesh)) saingeomMeshes[sprite] = mesh = SaingeomSkinCatalog.Body(sprite);
                return mesh;
            }
            if (!silhouetteMeshes.TryGetValue(sprite, out var normal)) return null;
            if (normal == null) silhouetteMeshes[sprite] = normal = PlayerAnimationCatalog.CreateSilhouetteMesh(sprite, sprite);
            return normal;
        }
        private void PlaceSaingeom(Sprite frame)
        {
            var pose = UsesReplacementSword ? SaingeomSkinCatalog.Get(frame) : null;
            if (pose == null) { if (heldSaingeom != null) heldSaingeom.enabled = false; return; }
            if (heldSaingeom == null)
            {
                heldSaingeom = new GameObject("Held Saingeom").AddComponent<SpriteRenderer>();
                heldSaingeom.transform.SetParent(transform, false);
                Prototype.WorldInkMaterial.Apply(heldSaingeom, true);
            }
            heldSaingeom.sprite = UsesSsangryonggeom ? LongSwordSprite : SaingeomSkinCatalog.Sword;
            heldSaingeom.name = UsesSsangryonggeom ? "Held single Ssangryonggeom" : "Held Saingeom";
            var sword = heldSaingeom.sprite; if (sword == null) return;
            heldSaingeom.enabled = true; heldSaingeom.color = spriteRenderer.color;
            var flip = spriteRenderer.flipX ? -1f : 1f;
            var local = (pose.guard - frame.pivot) / frame.pixelsPerUnit;
            var direction = new Vector2(pose.direction.x * flip, pose.direction.y);
            heldSaingeom.transform.localPosition = new Vector3(local.x * flip, local.y, -.001f);
            heldSaingeom.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            var scale = pose.bladeLength / frame.pixelsPerUnit / (sword.rect.height * .75f / sword.pixelsPerUnit);
            if (UsesSsangryonggeom) scale *= SsangryonggeomVisualLength;
            heldSaingeom.transform.localScale = new Vector3(scale * (UsesSsangryonggeom ? 1f : 1.5f), scale, 1f);
            // Behind the hand/body layer: grip stays in the soldier's hand, not on top of it.
            heldSaingeom.sortingLayerID = spriteRenderer.sortingLayerID; heldSaingeom.sortingOrder = spriteRenderer.sortingOrder - 2;
        }
        private static void Release(Object value) { if (value == null) return; if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
        public bool UsesMovingAttackLegs => legRenderer != null && legRenderer.enabled;
        public string MovingLegFrameName { get; private set; }
        public int MotionGeometryVertexCount => motionRenderer != null && motionRenderer.enabled && motionFilter.sharedMesh != null ? motionFilter.sharedMesh.vertexCount : 0;
        // Weapon extents may grow above the head; the normalized actor body must not.
        public float RenderedBodyHeight => spriteRenderer == null || spriteRenderer.sprite == null ? 0f
            : silhouetteMeshes.ContainsKey(spriteRenderer.sprite)
                ? PlayerAnimationCatalog.BodyPixels(spriteRenderer.sprite) / spriteRenderer.sprite.pixelsPerUnit * Mathf.Abs(transform.lossyScale.y)
                : spriteRenderer.bounds.size.y;
        public float GaitPhase => gaitPhase;
        public float GaitWeight => gaitWeight;
        public const float StrideDistance = 2.4f;

        public bool IsFacingLeft => spriteRenderer != null && spriteRenderer.flipX;
        public PlayerVisualDirection CurrentDirection { get; private set; } = PlayerVisualDirection.Front;
        public int CurrentFrame { get; private set; }
        public bool HasDirectionalFrames { get; private set; }

        private void Awake()
        {
            facing = GetComponent<PlayerFacing>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            input = GetComponent<PlayerInputReader>();
            previousPosition = transform.position;
        }

        private void LateUpdate()
        {
            var distance = Vector2.Distance(transform.position, previousPosition);
            previousPosition = transform.position;
            // Use interpolated displacement, not held input: no walking into a blocked wall.
            if (input != null && input.Move.sqrMagnitude < .0001f || distance > 1f) distance = 0f;
            AdvanceGait(distance, Time.deltaTime);
            AdvanceSpriteAttack(Time.deltaTime);
            ApplyFacing();
        }

        public void AdvanceGait(float distance, float deltaTime)
        {
            if (deltaTime <= 0f) return; // Freeze on pause/selection; no catch-up phase on resume.
            distance = Mathf.Max(0f, distance);
            if (stoppedTime > .14f && distance >= .00001f && gaitWeight < .01f) gaitPhase = 0f;
            stoppedTime = distance < .00001f ? stoppedTime + deltaTime : 0f;
            gaitPhase = Mathf.Repeat(gaitPhase + Mathf.Min(distance / StrideDistance, deltaTime * 2.6f), 1f);
            var target = Mathf.Clamp01(distance / deltaTime / 2.5f);
            gaitWeight = Mathf.MoveTowards(gaitWeight, target, deltaTime * 8f);
            if (IsMounted) mountedVisual.Advance(distance, deltaTime);
        }

        public void ApplyFacing()
        {
            if (facing == null) facing = GetComponent<PlayerFacing>();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (IsMounted)
            {
                if (motionRenderer != null) motionRenderer.enabled = false;
                if (legRenderer != null) legRenderer.enabled = false;
                if (heldSaingeom != null) heldSaingeom.enabled = false;
                MovingLegFrameName = null;
                mountedVisual.Render(); CurrentDirection = mountedVisual.Direction; CurrentFrame = mountedVisual.WalkFrame;
                CurrentAttackFrame = mountedVisual.AttackFrame; return;
            }
            if (spriteAttacking)
            {
                CurrentDirection = attackDirection; spriteRenderer.flipX = attackFlip;
                ApplySprite(attackFrames[attackStyle][(int)attackDirection][CurrentAttackFrame], true);
                ApplyMovingAttackLegs();
                return;
            }
            var direction = facing.Direction;
            CurrentDirection = PlayerVisualDirections.Resolve(direction, CurrentDirection);
            spriteRenderer.flipX = CurrentDirection == PlayerVisualDirection.Side && direction.x < 0f;

            // All playable characters now have real side and front/back cycles.
            var realFrames = UsesReviewedSideWalk ? reviewedSideFrames : HasFrontBackWalk && CurrentDirection != PlayerVisualDirection.Side
                ? (CurrentDirection == PlayerVisualDirection.Front ? frontWalkFrames : backWalkFrames) : null;
            if (realFrames != null)
            {
                // A stopped actor holds its pose; pause does not advance the distance phase.
                if (gaitWeight > .001f || activeWalk != realFrames)
                    CurrentFrame = Mathf.FloorToInt(gaitPhase * realFrames.Length + .0001f) % realFrames.Length;
                // Settle onto a contact pose rather than freezing a foot in the air.
                if (HasFrontBackWalk && stoppedTime > .14f && gaitWeight < .01f) CurrentFrame = 0;
                CurrentFrame = Mathf.Clamp(CurrentFrame, 0, realFrames.Length - 1);
            }
            else CurrentFrame = 0;
            activeWalk = realFrames;
            var frames = realFrames ?? (CurrentDirection switch
            {
                PlayerVisualDirection.Side => sideFrames,
                PlayerVisualDirection.Back => backFrames,
                _ => frontFrames
            });
            if (HasDirectionalFrames && frames[CurrentFrame] != null)
                ApplySprite(frames[CurrentFrame], realFrames != null);
        }

        private void ApplySprite(Sprite next, bool actualFrames)
        {
            if (legRenderer != null) legRenderer.enabled = false;
            MovingLegFrameName = null;
            if (frameProperties == null) frameProperties = new MaterialPropertyBlock();
            spriteRenderer.GetPropertyBlock(frameProperties);
            spriteRenderer.sprite = next;
            frameProperties.SetFloat("_UniformRole", UseUnitPalette ? characterIndex : 0);
            frameProperties.SetFloat("_FrameBlend", 1f); // No doubled silhouettes from cross-fading.
            frameProperties.SetVector("_GaitRect", new Vector4(next.rect.x / next.texture.width, next.rect.y / next.texture.height, next.rect.width / next.texture.width, next.rect.height / next.texture.height));
            frameProperties.SetFloat("_GaitAspect", next.rect.height / next.rect.width);
            var center = next.pivot.x / next.rect.width;
            frameProperties.SetVector("_Gait", new Vector4(gaitPhase * Mathf.PI * 2f, actualFrames ? 0f : gaitWeight, center, CurrentDirection == PlayerVisualDirection.Side ? 1f : 0f));
            if (actualFrames) frameProperties.SetVector("_Motion", Vector4.zero);
            spriteRenderer.SetPropertyBlock(frameProperties);
            PlaceSaingeom(next);
            var mesh = BodyMesh(next);
            if (mesh != null)
            {
                if (motionRenderer == null)
                {
                    var child = new GameObject("Player Motion Silhouette"); child.transform.SetParent(transform, false);
                    motionFilter = child.AddComponent<MeshFilter>(); motionRenderer = child.AddComponent<MeshRenderer>();
                    motionRenderer.sharedMaterial = gaitMaterial;
                    motionRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; motionRenderer.receiveShadows = false;
                }
                spriteRenderer.forceRenderingOff = true; motionRenderer.enabled = true; motionFilter.sharedMesh = mesh;
                motionRenderer.transform.localScale = new Vector3(spriteRenderer.flipX ? -1f : 1f, 1f, 1f);
                ContactOffset = MotionContactAlignment.Offset(mesh, referenceHeight, contactGround);
                motionRenderer.transform.localPosition = Vector3.up * ContactOffset;
                if (heldSaingeom != null) heldSaingeom.transform.localPosition += Vector3.up * ContactOffset;
                motionRenderer.sortingLayerID = spriteRenderer.sortingLayerID; motionRenderer.sortingOrder = spriteRenderer.sortingOrder;
                frameProperties.SetTexture("_MainTex", next.texture); frameProperties.SetColor("_Color", spriteRenderer.color);
                frameProperties.SetVector("_RendererColor", Vector4.one); frameProperties.SetVector("_Flip", Vector4.one);
                SetBootTween(next, spriteAttacking ? null : activeWalk, mesh);
                motionRenderer.SetPropertyBlock(frameProperties);
            }
            else
            {
                spriteRenderer.forceRenderingOff = false;
                if (motionRenderer != null) motionRenderer.enabled = false;
            }
        }
        private void SetBootTween(Sprite frame, Sprite[] sequence, Mesh mesh)
        {
            var tween = Vector4.zero;
            if (sequence != null && sequence.Length > 1 && gaitWeight > .01f && stoppedTime < .1f)
            {
                var index = System.Array.IndexOf(sequence, frame);
                if (index >= 0) tween = MotionContactAlignment.Tween(mesh, BodyMesh(sequence[(index + 1) % sequence.Length]), referenceHeight, Mathf.Repeat(gaitPhase * sequence.Length, 1));
            }
            frameProperties.SetVector("_FootTween", tween); frameProperties.SetVector("_FootRegion", MotionContactAlignment.Region(mesh, referenceHeight));
        }

        private void ApplyMovingAttackLegs()
        {
            if (gaitWeight < .05f || stoppedTime > .06f || motionRenderer == null) return;
            var sequence = attackDirection == PlayerVisualDirection.Front ? frontWalkFrames
                : attackDirection == PlayerVisualDirection.Back ? backWalkFrames : reviewedSideFrames;
            if (sequence == null) return; // Preserve intact art until a real side cycle is available.
            var next = sequence[Mathf.FloorToInt(gaitPhase * sequence.Length + .0001f) % sequence.Length];
            // Only the boot/lower-leg region is replaced. Low sword/spear pixels outside
            // the central body region stay in the original attack mesh.
            var region = new Rect(-referenceHeight * .5f, -referenceHeight * .56f, referenceHeight, referenceHeight * .30f);
            var attack = spriteRenderer.sprite;
            if (!upperAttackMeshes.TryGetValue(attack, out var upper))
            {
                var outside = MotionMeshSlice.Crop(BodyMesh(attack), region, false);
                var details = UsesReplacementSword ? SaingeomSkinCatalog.Body(attack, true) : PlayerAnimationCatalog.CreateSilhouetteMesh(attack, attack, true);
                var preserved = MotionMeshSlice.Crop(details, region, true);
                upper = new Mesh { name = "Attack coat and upper body", hideFlags = HideFlags.DontSave,
                    indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                upper.CombineMeshes(new[] { new CombineInstance { mesh = outside }, new CombineInstance { mesh = preserved } }, true, false);
                upperAttackMeshes[attack] = upper;
                if (Application.isPlaying) { Destroy(outside); Destroy(details); Destroy(preserved); }
                else { DestroyImmediate(outside); DestroyImmediate(details); DestroyImmediate(preserved); }
            }
            if (!walkingLegMeshes.TryGetValue(next, out var lower))
                walkingLegMeshes[next] = lower = BodyMesh(next) is Mesh walkingMesh
                    ? MotionMeshSlice.Crop(walkingMesh, region, true) : MotionMeshSlice.FromSprite(next, region);
            if (legRenderer == null)
            {
                var child = new GameObject("Player Moving Attack Legs"); child.transform.SetParent(transform, false);
                legFilter = child.AddComponent<MeshFilter>(); legRenderer = child.AddComponent<MeshRenderer>();
                legRenderer.sharedMaterial = gaitMaterial; legRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                legRenderer.receiveShadows = false;
            }
            motionFilter.sharedMesh = upper; legFilter.sharedMesh = lower; legRenderer.enabled = true;
            legRenderer.transform.localScale = motionRenderer.transform.localScale;
            var previousContactOffset = ContactOffset;
            ContactOffset = MotionContactAlignment.Offset(BodyMesh(next), referenceHeight, contactGround);
            motionRenderer.transform.localPosition = legRenderer.transform.localPosition = Vector3.up * ContactOffset;
            if (heldSaingeom != null)
                heldSaingeom.transform.localPosition += Vector3.up * (ContactOffset - previousContactOffset);
            legRenderer.sortingLayerID = spriteRenderer.sortingLayerID; legRenderer.sortingOrder = spriteRenderer.sortingOrder - 1;
            frameProperties.SetTexture("_MainTex", next.texture); SetBootTween(next, sequence, BodyMesh(next)); legRenderer.SetPropertyBlock(frameProperties);
            MovingLegFrameName = next.name;
        }

        public void InitializeForCharacter(TemporaryCharacterDefinition definition)
        {
            var setup = PrepareCharacter(definition);
            while (setup.MoveNext()) { }
        }

        internal System.Collections.IEnumerator PrepareCharacter(TemporaryCharacterDefinition definition)
        {
            characterIndex = definition.Index;
            Initialize(Resources.LoadAll<Sprite>(definition.WalkSheetResourcePath));
            yield return null;
            if (!string.IsNullOrEmpty(definition.SideWalkResourcePath))
                InitializeReviewedSideWalk(Resources.LoadAll<Sprite>(definition.SideWalkResourcePath));
            yield return null;
            InitializeFrontBackWalk(PlayerAnimationCatalog.Walk(definition.Index));
            yield return null;
            var primary = (WeaponBehaviourType)definition.Index;
            ConfigurePrimaryAttack(primary);
            InitializeSpriteAttack(primary, PlayerAnimationCatalog.Attack(primary));
        }

        public void InitializeFrontBackWalk(Sprite[] frames)
        {
            var front = NormalizeSequence(frames, "walkfront_", PlayerAnimationCatalog.FramesPerClip);
            var back = NormalizeSequence(frames, "walkback_", PlayerAnimationCatalog.FramesPerClip);
            frontWalkFrames = front; backWalkFrames = back;
            contactGround = MotionContactAlignment.Ground(BodyMesh(front[0]), referenceHeight);
            ApplyFacing();
        }

        public void InitializeSpriteAttack(WeaponBehaviourType style, Sprite[] frames)
        {
            attackFrames[style] = new[] { NormalizeSequence(frames, "attackfront_", 6),
                NormalizeSequence(frames, "attackside_", 6), NormalizeSequence(frames, "attackback_", 6) };
        }

        private Sprite[] NormalizeSequence(Sprite[] frames, string prefix, int count)
        {
            var ordered = new Sprite[count];
            foreach (var sprite in frames) if (sprite != null) TryAssign(sprite, prefix, ordered);
            if (!AreComplete(ordered)) throw new System.ArgumentException("Incomplete animation clip: " + prefix);
            var result = new Sprite[count];
            for (var i = 0; i < count; i++)
            {
                // The editor records body-height metrics and torso anchors for each view.
                // Do not normalize using weapon extents: an overhead sword must not shrink the body.
                var source = ordered[i];
                result[i] = Sprite.Create(source.texture, source.rect, new Vector2(source.pivot.x / source.rect.width, source.pivot.y / source.rect.height),
                    PlayerAnimationCatalog.BodyPixels(source) / referenceHeight, 0, SpriteMeshType.FullRect);
                result[i].name = source.name; normalizedFrames.Add(result[i]);
                // The normalized sprite retains the atlas rect and frame name. Build
                // geometry once when this pose (or its gait neighbour) is displayed.
                silhouetteMeshes.Add(result[i], null);
            }
            return result;
        }

        public bool PrepareSpriteAttack(WeaponBehaviourType style, Vector2 direction, float windup)
        {
            if (IsMounted) return AllowsAttackAnimation(style) && mountedVisual.PrepareAttack(windup, direction);
            if (!AllowsAttackAnimation(style) || spriteAttacking || !attackFrames.ContainsKey(style)) return false;
            BeginSpriteAttack(style, direction); preparing = true;
            attackWindup = Mathf.Max(.01f, windup); CurrentAttackFrame = 0;
            ApplyFacing(); return true;
        }

        public bool CommitSpriteAttack(WeaponBehaviourType style, Vector2 direction)
        {
            if (IsMounted) return AllowsAttackAnimation(style) && mountedVisual.CommitAttack(direction);
            if (!AllowsAttackAnimation(style) || !attackFrames.ContainsKey(style)) return false;
            // Multiple weapon events never rewind an in-progress body pose.
            bool followUp=UsesSsangryonggeom && attackStyle==style && style==WeaponBehaviourType.SwordArc && attackElapsed>=.065f;
            if (spriteAttacking && (!preparing || attackStyle != style) && !followUp) return false;
            if (!spriteAttacking) BeginSpriteAttack(style, direction);
            SetAttackDirection(direction);
            preparing = false; attackElapsed = 0f; CurrentAttackFrame = 3;
            ApplyFacing(); return true;
        }

        private void BeginSpriteAttack(WeaponBehaviourType style, Vector2 direction)
        {
            spriteAttacking = true; attackStyle = style; attackElapsed = 0f;
            SetAttackDirection(direction);
        }

        private void SetAttackDirection(Vector2 direction)
        {
            attackDirection = PlayerVisualDirections.Resolve(direction, spriteAttacking ? CurrentDirection : attackDirection);
            attackFlip = attackDirection == PlayerVisualDirection.Side && direction.x < 0;
        }

        public void AdvanceSpriteAttack(float delta)
        {
            if (!spriteAttacking || delta <= 0f) return;
            attackElapsed += delta;
            if (preparing)
            {
                CurrentAttackFrame = Mathf.Min(2, Mathf.FloorToInt(attackElapsed / attackWindup * 3 + .0001f));
                // A cancelled preparation cannot leave the actor permanently stuck.
                if (attackElapsed > attackWindup + .5f) CancelSpriteAttack();
            }
            else
            {
                var recovery=UsesSsangryonggeom?.16f:.24f;
                CurrentAttackFrame = Mathf.Min(5, 3 + Mathf.FloorToInt(attackElapsed / recovery * 3 + .0001f));
                if (attackElapsed >= recovery) CancelSpriteAttack();
            }
        }

        public void CancelSpriteAttack() { spriteAttacking = false; preparing = false; activeWalk = null; if (IsMounted) mountedVisual.CancelAttack(); }
        private void OnDisable() { CancelSpriteAttack(); if (IsMounted) mountedVisual.Hide(); if (legRenderer != null) legRenderer.enabled = false; if (heldSaingeom != null) heldSaingeom.enabled = false; }

        public void Initialize(Sprite[] frames)
        {
            if (frames == null) return;
            if (spriteRenderer == null) Awake();
            if (gaitMaterial == null) gaitMaterial = new Material(Resources.Load<Shader>("ProductionArt/AttackMotion")) { name = "Shared Continuous Gait", hideFlags = HideFlags.DontSave };
            Prototype.QualityPresentationStyle.ApplyActorMaterial(gaitMaterial);
            spriteRenderer.sharedMaterial = gaitMaterial;
            // Normalize runtime copies, not actor scale or supplied image pixels.
            referenceHeight = Mathf.Max(.001f, spriteRenderer.sprite.bounds.size.y);
            for (var i = 0; i < frames.Length; i++)
            {
                var sprite = frames[i];
                if (sprite == null) continue;
                // Align torso/feet rather than the rectangle including the long weapon.
                var center = sprite.pivot.x / sprite.rect.width;
                var normalized = Sprite.Create(sprite.texture, sprite.rect, new Vector2(center, .5f), sprite.rect.height / referenceHeight,
                    0, SpriteMeshType.FullRect);
                normalized.name = sprite.name; normalizedFrames.Add(normalized); sprite = normalized;
                if (TryAssign(sprite, "front_", frontFrames)) continue;
                if (TryAssign(sprite, "side_", sideFrames)) continue;
                TryAssign(sprite, "back_", backFrames);
            }
            HasDirectionalFrames = AreComplete(frontFrames) && AreComplete(sideFrames) && AreComplete(backFrames);
            ApplyFacing();
        }

        public void InitializeReviewedSideWalk(Sprite[] frames)
        {
            if (!HasDirectionalFrames) throw new System.InvalidOperationException("Initialize directional fallback before reviewed animation.");
            if (frames == null || frames.Length != 8) throw new System.ArgumentException("A reviewed side walk requires exactly eight frames.", nameof(frames));
            // New side cycles use precomputed silhouette/body metrics instead of equal-grid
            // slicing; weapon tips may cross a nominal column without belonging to its neighbour.
            if (frames[0] != null && frames[0].texture.name.EndsWith("_SideWalk_v6", System.StringComparison.Ordinal))
            {
                reviewedSideFrames = NormalizeSequence(frames, "walkside_", 8);
                CurrentFrame = 0; ApplyFacing(); return;
            }
            var ordered = new Sprite[8];
            foreach (var frame in frames)
            {
                if (frame == null || !TryAssign(frame, "walkside_", ordered))
                    throw new System.ArgumentException("Expected uniquely named walkside_0 through walkside_7 frames.", nameof(frames));
            }
            if (!AreComplete(ordered)) throw new System.ArgumentException("Missing or duplicate side walk frame.", nameof(frames));
            for (var i = 1; i < ordered.Length; i++)
                if (Mathf.Abs(ordered[i].rect.height - ordered[0].rect.height) > .01f)
                    throw new System.ArgumentException("Frames require a shared canvas height to avoid size jitter.", nameof(frames));
            var normalized = new Sprite[8];
            for (var i = 0; i < ordered.Length; i++)
            {
                var source = ordered[i];
                normalized[i] = Sprite.Create(source.texture, source.rect,
                    new Vector2(source.pivot.x / source.rect.width, .5f), source.rect.height / referenceHeight,
                    0, SpriteMeshType.FullRect);
                normalized[i].name = source.name;
                normalizedFrames.Add(normalized[i]);
            }
            var previous = reviewedSideFrames;
            reviewedSideFrames = normalized;
            if (previous != null)
                foreach (var frame in previous)
                {
                    normalizedFrames.Remove(frame);
                    if (Application.isPlaying) Destroy(frame); else DestroyImmediate(frame);
                }
            CurrentFrame = 0;
            ApplyFacing();
        }

        private void OnDestroy()
        {
            foreach (var mesh in silhouetteMeshes.Values) MotionContactAlignment.Forget(mesh);
            foreach (var mesh in saingeomMeshes.Values) MotionContactAlignment.Forget(mesh);
            foreach (var mesh in saingeomMeshes.Values) Release(mesh);
            foreach (var mesh in upperAttackMeshes.Values) if (mesh != null)
            { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            foreach (var mesh in walkingLegMeshes.Values) if (mesh != null)
            { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            foreach (var mesh in silhouetteMeshes.Values) if (mesh != null)
            { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            foreach (var sprite in normalizedFrames) if (sprite != null)
            { if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite); }
        }

        private static bool TryAssign(Sprite sprite, string prefix, Sprite[] target)
        {
            if (!sprite.name.StartsWith(prefix, System.StringComparison.Ordinal)) return false;
            if (!int.TryParse(sprite.name.Substring(prefix.Length), out var index)) return false;
            if (index < 0 || index >= target.Length) return false;
            target[index] = sprite;
            return true;
        }

        private static bool AreComplete(Sprite[] frames)
        {
            for (var i = 0; i < frames.Length; i++) if (frames[i] == null) return false;
            return true;
        }
    }
}
