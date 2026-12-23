using Joseon.Gameplay.Data;
using UnityEngine;

namespace Joseon.Gameplay.Enemies
{
    [RequireComponent(typeof(SpriteRenderer))]
    [DefaultExecutionOrder(110)]
    public sealed class EnemySpriteAnimation : MonoBehaviour
    {
        private SpriteRenderer actor;
        private MeshRenderer visual;
        private MeshFilter filter;
        private MaterialPropertyBlock properties;
        private static Material material;
        private EnemyAnimationCatalog.Clip clip;
        private Vector2 facing = Vector2.down;
        private float elapsed, windup;
        private bool preparing;
        private Vector3 previousPosition;
        private float gaitPhase, stoppedSeconds;
        private Vector2 hitOffset;
        private float hitRemaining, hitDuration, poseHold;
        public const float StrideDistance = .9f;
        public bool HasWalkingFrames => clip != null && clip.HasWalk;
        public bool IsWalking { get; private set; }
        public int CurrentWalkFrame { get; private set; }
        public float GaitPhase => gaitPhase;
        public bool HasFrames => clip != null;
        public bool IsAttacking { get; private set; }
        public bool IsPreparing => IsAttacking && preparing;
        public int CurrentFrame { get; private set; }
        public int CurrentView { get; private set; }
        public bool IsFacingLeft => CurrentView == 1 && facing.x < 0;
        public float RenderedBodyHeight => clip == null ? 0 : clip.BodyHeight * Mathf.Abs(transform.lossyScale.y);
        public Mesh ActiveMesh => filter == null ? null : filter.sharedMesh;
        public float ContactOffset { get; private set; }

        public void ReactToHit(Vector2 travelDirection, bool heavy)
        {
            if (!HasFrames || !isActiveAndEnabled) return;
            hitDuration = hitRemaining = heavy ? .14f : .10f;
            hitOffset = travelDirection.normalized * (heavy ? .105f : .06f);
            poseHold = heavy && !IsAttacking ? .028f : 0f;
        }

        public void Configure(EnemyBehaviourType type, bool boss, Sprite fallback, string resource = null)
        {
            if (actor == null) actor = GetComponent<SpriteRenderer>();
            Cancel(); facing = Vector2.down; CurrentView = 0;
            ResetLocomotion();
            if (fallback == null) { clip = null; RestoreRenderer(); return; }
            clip = EnemyAnimationCatalog.Get(type, boss, Mathf.Max(.001f, fallback.bounds.size.y), resource, true);
            if (material == null) material = new Material(Resources.Load<Shader>("ProductionArt/AttackMotion"))
                { name = "Shared Enemy Frame Motion", hideFlags = HideFlags.DontSave };
            Prototype.QualityPresentationStyle.ApplyActorMaterial(material);
            if (visual == null)
            {
                var child = new GameObject("Enemy Motion Silhouette"); child.transform.SetParent(transform, false);
                filter = child.AddComponent<MeshFilter>(); visual = child.AddComponent<MeshRenderer>();
                visual.sharedMaterial = material; visual.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                visual.receiveShadows = false; properties = new MaterialPropertyBlock();
            }
            Apply();
        }
        public void Face(Vector2 direction)
        {
            if (IsAttacking || direction.sqrMagnitude < .001f) return;
            SetDirection(direction);
        }
        public void Prepare(Vector2 direction, float seconds)
        {
            if (!HasFrames || IsAttacking) return;
            SetDirection(direction); preparing = true; IsAttacking = true; IsWalking = false; elapsed = 0;
            windup = Mathf.Max(.01f, seconds); CurrentFrame = 0; Apply();
        }
        public void Strike(Vector2 direction)
        {
            if (!HasFrames || IsAttacking && !preparing) return;
            SetDirection(direction); preparing = false; IsAttacking = true; IsWalking = false; elapsed = 0; CurrentFrame = 3; Apply();
        }
        private void SetDirection(Vector2 direction)
        {
            if (direction.sqrMagnitude < .001f) return;
            facing = direction.normalized;
            // Keep the same directional hysteresis across travel, anticipation and contact.
            // Updating the vector still allows the correct left/right mirror near diagonals.
            CurrentView = (int)Player.PlayerVisualDirections.Resolve(facing, (Player.PlayerVisualDirection)CurrentView);
        }
        public void Advance(float delta)
        {
            if (!IsAttacking || delta <= 0) return;
            elapsed += delta;
            CurrentFrame = preparing ? Mathf.Min(2, Mathf.FloorToInt(elapsed / windup * 3 + .0001f))
                : Mathf.Min(5, 3 + Mathf.FloorToInt(elapsed / .24f * 3 + .0001f));
            if (elapsed >= (preparing ? windup + .5f : .24f)) Cancel();
        }
        public void Cancel() { IsAttacking = false; preparing = false; elapsed = 0; CurrentFrame = 0; }
        public void AdvanceGait(float distance, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            distance = Mathf.Max(0f, distance);
            // Ignore pool respawns, warps and knockback-sized teleports, not normal interpolation.
            if (distance > Mathf.Max(1.25f, deltaTime * 12f)) { ResetLocomotion(); return; }
            stoppedSeconds = distance < .0001f ? stoppedSeconds + deltaTime : 0f;
            IsWalking = !IsAttacking && HasWalkingFrames && stoppedSeconds < .1f && (distance > .0001f || IsWalking);
            if (IsWalking)
                gaitPhase = Mathf.Repeat(gaitPhase + Mathf.Min(distance / StrideDistance, deltaTime * 2.8f), 1f);
            if (stoppedSeconds >= .1f) { IsWalking = false; gaitPhase = 0f; }
            CurrentWalkFrame = IsWalking ? Mathf.Min(5, Mathf.FloorToInt(gaitPhase * 6f)) : 0;
        }
        private void ResetLocomotion()
        {
            previousPosition = transform.position; gaitPhase = stoppedSeconds = 0f; IsWalking = false; CurrentWalkFrame = 0;
            hitRemaining = poseHold = 0f;
        }
        private static Camera gameplayCamera;
        private static int cameraFrame = -1;
        private static Vector2 focus, extent;
        private bool FarFromView()
        {
            if (cameraFrame != Time.frameCount)
            {
                cameraFrame = Time.frameCount;
                if (!gameplayCamera || !gameplayCamera.isActiveAndEnabled) gameplayCamera = Camera.main;
                if (!gameplayCamera || !gameplayCamera.orthographic) extent = Vector2.positiveInfinity;
                else
                {
                    focus = gameplayCamera.transform.position;
                    extent = new Vector2(gameplayCamera.aspect,1) * gameplayCamera.orthographicSize + Vector2.one*3;
                }
            }
            var d = (Vector2)transform.position - focus;
            return Mathf.Abs(d.x)>extent.x || Mathf.Abs(d.y)>extent.y;
        }
        private bool stablePose;
        private Sprite lastSprite;
        private Color lastColor;
        private bool lastFlip;
        private void LateUpdate()
        {
            var distance = Vector2.Distance(transform.position, previousPosition); previousPosition = transform.position;
            var delta = Time.deltaTime;
            if (delta > 0f)
            {
                hitRemaining = Mathf.Max(0f, hitRemaining - delta);
                var held = IsAttacking ? 0f : Mathf.Min(poseHold, delta);
                poseHold = Mathf.Max(0f, poseHold - delta);
                Advance(delta);
                AdvanceGait(distance * (1f - held / delta), delta - held);
            }
            // Advance the simulation every frame. Skip only redundant mesh uploads outside the camera.
            if (!(pennant && pennant.enabled) && !IsAttacking && hitRemaining <= 0 && FarFromView()) return;
            // Only skip identical idle poses. Keep the final hit recovery, tint,
            // sorting, officer outline and every gait interpolation sample live.
            if (stablePose && HasFrames && !IsWalking && !IsAttacking && hitRemaining<=0 &&
                !(pennant && pennant.enabled) && lastFlip==IsFacingLeft &&
                lastSprite==clip.Frames[CurrentView][CurrentFrame] && actor.sprite==lastSprite &&
                actor.color.Equals(lastColor) && visual.enabled && actor.forceRenderingOff &&
                actor.sortingOrder==visual.sortingOrder && actor.sortingLayerID==visual.sortingLayerID) return;
            Apply();
        }
        public void Apply()
        {
            if (!HasFrames || actor == null || visual == null) return;
            var walking = IsWalking && !IsAttacking && HasWalkingFrames;
            stablePose = !walking && !IsAttacking && hitRemaining<=0 && !(pennant && pennant.enabled);
            lastSprite = walking ? clip.WalkFrames[CurrentView][CurrentWalkFrame] : clip.Frames[CurrentView][CurrentFrame];
            lastFlip = IsFacingLeft;
            lastColor = actor.color;
            if (actor.sprite != lastSprite) actor.sprite = lastSprite;
            if (actor.flipX != lastFlip) actor.flipX = lastFlip;
            if (!actor.forceRenderingOff) actor.forceRenderingOff = true;
            if (!visual.enabled) visual.enabled = true;
            var mesh = clip.MeshFor(walking, CurrentView, walking ? CurrentWalkFrame : CurrentFrame);
            if (filter.sharedMesh != mesh) filter.sharedMesh = mesh;
            var size = new Vector3(lastFlip ? -1 : 1, 1, 1);
            if (visual.transform.localScale != size) visual.transform.localScale = size;
            if (visual.sortingLayerID != actor.sortingLayerID) visual.sortingLayerID = actor.sortingLayerID;
            if (visual.sortingOrder != actor.sortingOrder) visual.sortingOrder = actor.sortingOrder;
            properties.SetTexture("_MainTex", lastSprite.texture); properties.SetColor("_Color", lastColor);
            properties.SetVector("_RendererColor", Vector4.one); properties.SetVector("_Flip", Vector4.one);
            properties.SetFloat("_FrameBlend", 1); properties.SetVector("_Motion", Vector4.zero);
            var baseMesh = clip.MeshFor(clip.HasWalk, 0, 0);
            ContactOffset = Player.MotionContactAlignment.Offset(filter.sharedMesh, clip.BodyHeight, Player.MotionContactAlignment.Ground(baseMesh, clip.BodyHeight));
            var local = Vector3.up * ContactOffset;
            if (hitRemaining > 0f)
            {
                var weight = hitRemaining / hitDuration;
                local += transform.InverseTransformVector(hitOffset * (weight * weight));
            }
            if (visual.transform.localPosition != local) visual.transform.localPosition = local;
            var nextMesh = walking ? clip.MeshFor(true, CurrentView, (CurrentWalkFrame + 1) % 6) : filter.sharedMesh;
            properties.SetVector("_FootTween", walking ? Player.MotionContactAlignment.Tween(filter.sharedMesh, nextMesh, clip.BodyHeight, Mathf.Repeat(gaitPhase * 6, 1)) : Vector4.zero);
            properties.SetVector("_FootRegion", Player.MotionContactAlignment.Region(filter.sharedMesh, clip.BodyHeight));
            properties.SetVector("_Gait", Vector4.zero); visual.SetPropertyBlock(properties);
            if(pennant && pennant.enabled)
            {
                properties.SetColor("_Color",new Color(.07f,.04f,.05f,.92f));
                for(int i=0;i<4;i++)
                {
                    edgeMeshes[i].sharedMesh=filter.sharedMesh;
                    edging[i].enabled=visual.enabled; edging[i].sortingLayerID=visual.sortingLayerID;
                    edging[i].sortingOrder=visual.sortingOrder-1; edging[i].SetPropertyBlock(properties);
                }
            }
        }
        MeshRenderer[] edging;
        MeshFilter[] edgeMeshes;
        SpriteRenderer pennant;
        static Sprite standard;
        internal void MarkOfficer(bool main,bool mini)
        {
            if(pennant) pennant.enabled=false;
            if(edging!=null) foreach(var edge in edging) edge.enabled=false;
            if(!visual || !HasFrames || (!main && !mini)) return;
            if(!pennant)
            {
                if(!standard)
                {
                    string[] pixels={"..##..........",".#++#.........","..###########.","..#++++++++#..","..#+####++#...","..#+####+#....","..#+++++++#...","..##########..","..##..........","..##.........."};
                    var tex=new Texture2D(14,10,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                    for(int y=0;y<10;y++) for(int x=0;x<14;x++)
                    {
                        char c=pixels[9-y][x];
                        tex.SetPixel(x,y,c=='#'?new Color(.14f,.08f,.07f):c=='+'?Color.white:Color.clear);
                    }
                    tex.Apply(false,true);
                    standard=Sprite.Create(tex,new Rect(0,0,14,10),new Vector2(.5f,0),24,0,SpriteMeshType.FullRect);
                }
                var obj=new GameObject("Officer standard"); obj.transform.SetParent(transform,false);
                pennant=obj.AddComponent<SpriteRenderer>(); pennant.sprite=standard; pennant.sortingOrder=32000;
                edging=new MeshRenderer[4]; edgeMeshes=new MeshFilter[4];
                for(int i=0;i<4;i++)
                {
                    var edge=new GameObject("Officer outline"); edge.transform.SetParent(visual.transform,false);
                    edge.transform.localPosition=(i==0?Vector3.left:i==1?Vector3.up:i==2?Vector3.right:Vector3.down)*(.036f*clip.BodyHeight);
                    edgeMeshes[i]=edge.AddComponent<MeshFilter>();
                    edging[i]=edge.AddComponent<MeshRenderer>(); edging[i].sharedMaterial=material;
                }
            }
            pennant.transform.localScale=Vector3.one*(clip.BodyHeight*(main?.63f:.48f));
            pennant.transform.localPosition=Vector3.up*(clip.BodyHeight*.62f);
            pennant.color=main?new Color(1,.78f,.24f):new Color(.78f,.91f,1);
            pennant.enabled=true;
        }
        private void RestoreRenderer() { if (actor != null) actor.forceRenderingOff = false; if (visual != null) visual.enabled = false; }
        private void OnEnable() => ResetLocomotion();
        private void OnDisable() { MarkOfficer(false,false); Cancel(); ResetLocomotion(); RestoreRenderer(); }
    }
}
