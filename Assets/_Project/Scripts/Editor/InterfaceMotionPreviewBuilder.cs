using System.IO;
using System.Linq;
using Joseon.Gameplay.Persistence;
using Joseon.Gameplay.Player;
using Joseon.Gameplay.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Joseon.Editor
{
    public static class InterfaceMotionPreviewBuilder
    {
        public static void BuildFromCommandLine()
        {
            foreach(var name in new[]{"Sword","Spear","Bow","Rifle"})
                CombatPrototypeSceneBuilder.ConfigureWalkSheet("Assets/_Project/Resources/PrototypeArt/Player_"+name+"_WalkSheet_v1.png");
            SwordTasselUniformityBuilder.Configure();
            ProductionArtPreviewBuilder.BuildFromCommandLine();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject=new GameObject("Interface Preview Camera"); var camera=cameraObject.AddComponent<Camera>();
            camera.orthographic=true; camera.orthographicSize=2.1f; camera.transform.position=Vector3.back*10f;
            camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.08f,.11f,.15f);
            var board=new GameObject("Icon Contact Sheet");
            var names=PrototypeItemIcons.WeaponIds.Select(id=>"weapon."+id)
                .Concat(PrototypeItemIcons.WeaponIds.Select(id=>"weapon."+id+".evolved"))
                .Concat(PrototypeItemIcons.PassiveIds.Select(id=>"passive."+id)).ToArray();
            var spriteCopies=new System.Collections.Generic.List<Sprite>();
            try
            {
                for(var i=0;i<names.Length;i++)
                {
                    var texture=PrototypeItemIcons.Get(names[i]); var obj=new GameObject(names[i]); obj.transform.SetParent(board.transform);
                    var sprite=UnityEngine.Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),texture.height);
                    spriteCopies.Add(sprite); obj.AddComponent<SpriteRenderer>().sprite=sprite;
                    obj.transform.position=new Vector2(-4.6f+i%9*1.15f,1.35f-i/9*1.35f); obj.transform.localScale=Vector3.one*.85f;
                    var text=new GameObject("Icon Name"); text.transform.SetParent(board.transform);
                    var mesh=text.AddComponent<TextMesh>(); mesh.text=names[i].Replace("weapon.","").Replace("passive.","").Replace(".evolved"," +");
                    mesh.fontSize=26; mesh.characterSize=.055f; mesh.anchor=TextAnchor.MiddleCenter; mesh.color=Color.white;
                    text.transform.position=obj.transform.position+Vector3.down*.58f;
                }
                Capture(camera,1200,480,"Reports/Item_Icons_Preview_v1.13.png");
            }
            finally { Object.DestroyImmediate(board); foreach(var s in spriteCopies) Object.DestroyImmediate(s); }
            camera.orthographicSize=.78f;
            var player=new GameObject("Gait Preview"); player.AddComponent<SpriteRenderer>(); var facing=player.AddComponent<PlayerFacing>();
            var visualArt=player.AddComponent<PrototypeVisual>(); var gait=player.AddComponent<PlayerSpriteFacingVisual>();
            var actor=TemporaryCharacterCatalog.Get(0);
            visualArt.Initialize(Resources.Load<Sprite>(actor.SpriteResourcePath),Color.white,1.15f,10);
            gait.Initialize(Resources.LoadAll<Sprite>(actor.WalkSheetResourcePath));
            try
            {
                var strip=new Texture2D(1200,720,TextureFormat.RGB24,false);
                for(var direction=0;direction<3;direction++)
                {
                    facing.SetFromMovement(new[]{Vector2.down,Vector2.right,Vector2.up}[direction]);
                    for(var frame=0;frame<8;frame++)
                    {
                        gait.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance/8f,.125f); gait.ApplyFacing();
                        var target=Render(camera,150,240);
                        strip.SetPixels(frame*150,(2-direction)*240,150,240,target.GetPixels()); Object.DestroyImmediate(target);
                    }
                }
                strip.Apply(); File.WriteAllBytes("Reports/Continuous_Gait_Preview_v1.13.png",strip.EncodeToPNG()); Object.DestroyImmediate(strip);
                Directory.CreateDirectory("Reports/GaitFrames_v1.13"); facing.SetFromMovement(Vector2.right);
                for(var frame=0;frame<32;frame++)
                {
                    gait.AdvanceGait(PlayerSpriteFacingVisual.StrideDistance/32f,1f/64f); gait.ApplyFacing();
                    Capture(camera,240,320,$"Reports/GaitFrames_v1.13/frame_{frame:00}.png");
                }
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(cameraObject); }
            var shader=Resources.Load<Shader>("ProductionArt/AttackMotion");
            if(ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error))
                throw new System.InvalidOperationException("Gait shader compile failed.");
            Debug.Log("26 item icons and continuous front/side/back gait rendered without changing original PNGs.");
        }
        private static void Capture(Camera camera,int width,int height,string path)
        { var target=Render(camera,width,height); try { File.WriteAllBytes(path,target.EncodeToPNG()); } finally { Object.DestroyImmediate(target); } }
        private static Texture2D Render(Camera camera,int width,int height)
        {
            var previous=RenderTexture.active; var render=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var target=new Texture2D(width,height,TextureFormat.RGB24,false);
            try { camera.targetTexture=render; camera.aspect=width/(float)height; camera.Render(); RenderTexture.active=render; target.ReadPixels(new Rect(0,0,width,height),0,0); target.Apply(); return target; }
            finally { camera.targetTexture=null; RenderTexture.active=previous; RenderTexture.ReleaseTemporary(render); }
        }
    }
}
