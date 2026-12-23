using UnityEngine;
using Joseon.Gameplay.Stage;
using System.Collections.Generic;
using Joseon.Gameplay.Data;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class PrototypeArenaPresentation
    {
        private Mesh details;
        private Material groundInk;

        private void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(details); Destroy(groundInk); }
            else { DestroyImmediate(details); DestroyImmediate(groundInk); }
        }

        // A single shared ground layer per district. No colliders or per-frame simulation.
        private void BuildGroundDetails(TemporaryEnvironmentTheme theme, int seed, StageObstacle[] obstacles)
        {
            var random = new System.Random(seed ^ 0x1392);
            float Rand(float extent) => (float)random.NextDouble()*extent;
            var points = new List<Vector3>(3000);
            var colors = new List<Color32>(3000);
            var indices = new List<int>(4500);
            void Mark(Vector2 start,Vector2 vector,float width,Color color,float taper=.25f)
            {
                var normal = Vector2.Perpendicular(vector).normalized*width*.5f;
                int p = points.Count;
                points.Add(start-normal); points.Add(start+normal);
                points.Add(start+vector+normal*taper); points.Add(start+vector-normal*taper);
                for(int j=0;j<4;j++) colors.Add(color);
                indices.Add(p); indices.Add(p+1); indices.Add(p+2);
                indices.Add(p); indices.Add(p+2); indices.Add(p+3);
            }
            var shade = new Color(.12f,.08f,.05f,.34f);
            for(int i=0;i<90;i++)
            {
                var q = new Vector2(Rand(44)-22,Rand(44)-22);
                var angle=Rand(6.283f);
                var u=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var v=Vector2.Perpendicular(u);
                switch(theme)
                {
                    case TemporaryEnvironmentTheme.RiversideField:
                        for(int j=-2;j<=2;j++)
                        {
                            var blade = new Vector2(j*.12f,.13f+Rand(.26f));
                            Mark(q,blade,.047f,new Color(.56f,.58f,.22f,.55f));
                            if (j==1) Mark(q+blade,blade*.35f,.052f,new Color(.86f,.7f,.39f,.6f));
                        }
                        break;
                    case TemporaryEnvironmentTheme.PalaceCourtyard:
                    case TemporaryEnvironmentTheme.NightCourtyard:
                        for(int j=0;j<4;j++)
                        {
                            var p=q+new Vector2(Rand(.9f),Rand(.57f));
                            var leaf = theme==TemporaryEnvironmentTheme.PalaceCourtyard ?
                                new Color(.87f,.59f,.13f,.61f) : new Color(.72f,.31f,.17f,.54f);
                            Mark(p,u*.14f,.015f,shade);
                            Mark(p+u*.04f,u*.1f+v*.024f,.024f,leaf,2.7f);
                            Mark(p+u*.04f,u*.1f-v*.024f,.024f,leaf,2.7f);
                        }
                        break;
                    case TemporaryEnvironmentTheme.WinterFort:
                        for(int j=0;j<6;j++)
                        {
                            var p=q+u*j*.32f+v*(j%2)*.14f;
                            var ice=new Color(.15f,.26f,.37f,.27f*(1-j*.1f));
                            Mark(p,u*.059f,.076f,ice,.94f);
                            Mark(p+u*.089f,u*.1f,.095f,ice,.85f);
                        }
                        break;
                    case TemporaryEnvironmentTheme.NavalSea:
                        for(int j=0;j<4;j++)
                            Mark(q+new Vector2(Rand(.6f),Rand(.29f)),new Vector2(.14f+Rand(.47f),-.05f),
                                .027f,new Color(.56f,.91f,.97f,.26f));
                        break;
                    case TemporaryEnvironmentTheme.CoastalCamp:
                        // Coils of mooring rope and a loose end.
                        if (i%3==0)
                        {
                            var rope=new Color(.72f,.53f,.29f,.62f);
                            Vector2 last=q;
                            for(int j=1;j<=26;j++)
                            {
                                float a=j*.52f;
                                var next=q+new Vector2(Mathf.Cos(a),.63f*Mathf.Sin(a))*(.009f*j);
                                Mark(last,next-last,.049f,shade,1);
                                Mark(last+Vector2.up*.021f,next-last,.034f,rope,1);
                                last=next;
                            }
                            Mark(last,u*.32f,.04f,rope);
                        }
                        else Mark(q,u*.28f,.078f,shade);
                        break;
                    case TemporaryEnvironmentTheme.CharredVillage:
                        for(int j=0;j<4;j++)
                        {
                            var p=q+v*Rand(.6f)+u*Rand(.37f);
                            Mark(p,u*(.15f+Rand(.31f)),.086f,new Color(.065f,.04f,.02f,.66f),.68f);
                            Mark(p,u*.09f,.027f,new Color(.82f,.28f,.06f,.57f));
                        }
                        break;
                }
            }
            // Anchor details to the masonry and shoreline instead of scattering props in traversal lanes.
            foreach (var obstacle in obstacles)
            {
                var b = obstacle.Footprint;
                var foot = new Vector2(b.center.x,b.yMin);
                var half = b.width*.5f;
                var side = Rand(1f) < .5f ? 1f : -1f;
                var corner = foot + Vector2.right*(side*half*.92f);
                if(theme == TemporaryEnvironmentTheme.NavalSea || obstacle.Kind == StageObstacleKind.WaterBasin)
                {
                    // Broken wavelets along the lower shore. Leave gaps between crests.
                    for(int band=0;band<2;band++)
                    {
                        float rx=half+.16f+band*.23f, ry=b.height*.5f+.09f+band*.16f;
                        Vector2 last=b.center+new Vector2(rx,0);
                        for(int j=1;j<=28;j++)
                        {
                            float a=j*Mathf.PI/28;
                            var next=b.center+new Vector2(rx*Mathf.Cos(a),-ry*Mathf.Sin(a)-Rand(.055f));
                            if (Rand(1f)>.23f+band*.18f)
                                Mark(last,next-last,.038f+Rand(.045f),new Color(.71f,.93f,.97f,.58f-band*.27f),.52f);
                            last=next;
                        }
                    }
                }
                else if(theme == TemporaryEnvironmentTheme.WinterFort)
                {
                    // Leeward drifts with a blue lower edge.
                    for(int j=0;j<12;j++)
                    {
                        var start=foot+new Vector2(half*(Rand(1.7f)-1f),.13f-Rand(.22f));
                        var drift=new Vector2(.26f+Rand(.58f),.035f);
                        Mark(start+Vector2.down*.045f,drift,.16f,new Color(.22f,.37f,.58f,.24f));
                        Mark(start,drift,.18f,new Color(.93f,.98f,1,.82f));
                    }
                }
                else if(theme == TemporaryEnvironmentTheme.CharredVillage)
                {
                    for(int j=0;j<8;j++)
                    {
                        var start=corner+new Vector2(Rand(.78f)-.39f,-Rand(.48f));
                        var grain=new Vector2(side*(.17f+Rand(.49f)),Rand(.44f)-.3f);
                        Mark(start,grain,.12f,new Color(.09f,.06f,.045f,.78f),.66f);
                        Mark(start+Vector2.up*.04f,grain*.75f,.027f,new Color(.65f,.36f,.19f,.57f));
                    }
                }
                else if((theme == TemporaryEnvironmentTheme.PalaceCourtyard || theme == TemporaryEnvironmentTheme.NightCourtyard)
                    && obstacle.Kind is StageObstacleKind.Hall or StageObstacleKind.GatePier or StageObstacleKind.GuardHut or StageObstacleKind.House)
                {
                    // A short, walkable stone threshold.
                    float span=Mathf.Min(half,.96f);
                    for(int row=0;row<3;row++)
                    {
                        var start=foot+new Vector2(-span,-.08f-row*.18f);
                        var across=Vector2.right*span*2;
                        Mark(start+Vector2.down*.045f,across,.18f,shade,1f);
                        Mark(start,across,.145f,new Color(.73f,.7f,.64f,.58f),1f);
                        Mark(start+Vector2.up*.055f,across,.032f,new Color(.96f,.92f,.76f,.52f),1f);
                        Mark(start+across*(row%2==0?.34f:.65f),Vector2.down*.09f,.03f,shade,1f);
                        span+=.07f;
                    }
                }
                else if(obstacle.Kind==StageObstacleKind.Cart || (theme==TemporaryEnvironmentTheme.CoastalCamp &&
                    obstacle.Kind is StageObstacleKind.SupplyStack or StageObstacleKind.Tent or StageObstacleKind.Warehouse))
                {
                    // Parallel, interrupted cart ruts at the loading apron.
                    for(int j=-1;j<=1;j+=2)
                    for(int n=0;n<5;n++)
                    {
                        var start=foot+new Vector2(j*.39f+side*n*.09f,-n*.28f);
                        Mark(start,new Vector2(side*.08f,-.16f-Rand(.1f)),.064f,shade,.75f);
                    }
                }
                else
                {
                    bool field=theme==TemporaryEnvironmentTheme.RiversideField;
                    for(int j=0;j<11;j++)
                    {
                        var start=corner+new Vector2(Rand(.69f)-.33f,-Rand(.16f));
                        var stem=new Vector2(side*(Rand(.32f)-.1f),.14f+Rand(field?.54f:.21f));
                        Mark(start,stem,.046f,new Color(.33f,.39f,.12f,.87f));
                        Mark(start+stem*.78f,stem*.39f,.057f,field?new Color(.93f,.74f,.4f,.89f):new Color(.65f,.52f,.23f,.7f));
                    }
                }
            }
            details = new Mesh {name = "District marks " + theme, hideFlags=HideFlags.DontSave};
            details.SetVertices(points); details.SetColors(colors); details.SetTriangles(indices,0);
            details.UploadMeshData(true);
            groundInk = new Material(Shader.Find("Sprites/Default")) {hideFlags=HideFlags.DontSave};
            var layer = new GameObject("Ground details " + theme);
            layer.transform.SetParent(tileRoot,false);
            layer.AddComponent<MeshFilter>().sharedMesh=details;
            var renderer=layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=groundInk;
            renderer.sortingOrder=-27;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }
    }
}
