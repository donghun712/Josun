using UnityEngine;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class FrontendTheme
    {
        // Scope this to the logical canvas. Combat labels drawn over terrain stay light.
        internal static bool OnPaper;
        internal static readonly Color Soot = new Color(.15f,.106f,.067f);
        internal static readonly Color Stamp = new Color(.49f,.13f,.082f);
        private static readonly Color Walnut = new Color(.32f,.18f,.095f);
        private static Texture2D sheet;

        // One small, seamless fibre tile shared across scenes. Never consume combat RNG.
        private static Texture2D Fibre()
        {
            if (sheet != null) return sheet;
            const int n = 256;
            var rng = new System.Random(1392);
            var pixels = new Color32[n*n];
            for (int y=0;y<n;y++)
            for (int x=0;x<n;x++)
            {
                var wash = 7*Mathf.Sin(x*.0490874f + Mathf.Sin(y*.073631f)) + 4*Mathf.Sin(y*.0981748f + Mathf.Cos(x*.122718f));
                byte v = (byte)(237 + rng.Next(-4,5) + wash*.30f);
                pixels[y*n+x] = new Color32(v,v,v,255);
            }
            for (int i=0;i<640;i++)
            {
                int x=rng.Next(n), y=rng.Next(n), length=rng.Next(2,15);
                double angle=rng.NextDouble()*Mathf.PI;
                var v=(byte)(i%3==0?226:244);
                for(int j=0;j<length;j++)
                    pixels[((y+(int)(j*System.Math.Sin(angle)))&255)*n+((x+(int)(j*System.Math.Cos(angle)))&255)] = new Color32(v,v,v,255);
            }
            sheet = new Texture2D(n,n,TextureFormat.RGBA32,true) { name="Hanji fibre", hideFlags=HideFlags.HideAndDontSave, wrapMode=TextureWrapMode.Repeat };
            sheet.SetPixels32(pixels);
            sheet.Apply(true,true);
            return sheet;
        }

        internal static void Grain(Rect r, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r,Fibre(),new Rect(r.x/320,r.y/320,r.width/320,r.height/320));
            GUI.color = old;
        }

        private static Texture2D paperEdge;
        private static void Deckle(Rect r, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (paperEdge == null)
            {
                const int size = 128;
                paperEdge = new Texture2D(size,size,TextureFormat.RGBA32,false)
                    { name="Worn paper border",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp };
                var seed = new System.Random(1446);
                var a = new Color32[size*size];
                for (int j=0;j<size;j++)
                {
                    for (int side=0;side<4;side++)
                    {
                        int thickness = seed.Next(1,5) + (int)(1.8f*(1+Mathf.Sin(j*.35f+side)));
                        for (int k=0;k<thickness;k++)
                        {
                            int depth = side%2==0 ? 7-k : size-8+k;
                            int ix = side<2 ? depth*size+j : j*size+depth;
                            a[ix]=new Color32(255,255,255,(byte)seed.Next(100,225));
                        }
                    }
                }
                paperEdge.SetPixels32(a); paperEdge.Apply(false,true);
            }
            var old=GUI.color;
            GUI.color=tint;
            // Only sample the four fine margins, so the edge stays thin on large pages.
            const float uv=8f/128;
            for(int side=0;side<2;side++)
            {
                GUI.DrawTextureWithTexCoords(new Rect(r.x,side==0?r.y-3:r.yMax,r.width,3),paperEdge,new Rect(uv,side==0?1-uv:0,1-2*uv,uv));
                GUI.DrawTextureWithTexCoords(new Rect(side==0?r.x-3:r.xMax,r.y,3,r.height),paperEdge,new Rect(side==0?0:1-uv,uv,uv,1-2*uv));
            }
            GUI.color=old;
        }

        internal static void Leaf(Rect r, bool selected = false)
        {
            Fill(new Rect(r.x+1,r.y+2,r.width,r.height),new Color(.21f,.12f,.05f,.12f));
            Grain(r,selected ? new Color(1,.92f,.73f) : new Color(1,.973f,.885f));
            var edge = selected ? Stamp : Rule;
            Frame(r,edge,selected ? 2:1);
            if (r.height < 32 || r.width < 42) return;
            Fill(new Rect(r.x+2,r.y+2,r.width-4,1),new Color(1,1,.95f,.85f));
            if (selected) Fill(new Rect(r.x,r.y,5,r.height),Stamp);
        }

        internal static void Scroll(Rect r)
        {
            Leaf(r);
            Frame(new Rect(r.x+6,r.y+6,r.width-12,r.height-12),new Color(.4f,.22f,.08f,.52f));
            Corners(new Rect(r.x+6,r.y+6,r.width-12,r.height-12),Walnut);
            for (int side=0;side<2;side++)
            {
                var y=side==0?r.y-4:r.yMax-3;
                Grain(new Rect(r.x-6,y,r.width+12,8),Walnut);
                Fill(new Rect(r.x-5,y+2,r.width+10,1),Brass);
                for(int end=0;end<2;end++)
                    Fill(new Rect(end==0?r.x-7:r.xMax,y-1,7,10),Soot);
            }
        }
    }
}
