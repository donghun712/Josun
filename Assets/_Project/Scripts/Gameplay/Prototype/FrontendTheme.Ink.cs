using UnityEngine;
namespace Joseon.Gameplay.Prototype
{
    public sealed partial class FrontendTheme
    {
        public static readonly Color Indigo = new Color(.081f,.143f,.193f);
        public static readonly Color Gold = new Color(.92f,.76f,.47f);
        public static readonly Color Rule = new Color(.28f,.17f,.085f,.30f);

        // Single-colour woodcut signs on the menu tabs. The grid is drawn at integer pixel locations.
        private static readonly int[][] cuts = {
            new[]{0x6000,0x7ff0,0x7ffe,0x7ffc,0x7ff8,0x7ffc,0x7ffe,0x7ff0,0x6000,0x6000,0x6000,0x6000,0x6000,0xf000},
            new[]{0,0,0x0400,0x0e00,0x1f10,0x3bb8,0x71fc,0x60ee,0xc044,0x8002,0,0x7ffe,0,0},
            new[]{0x0180,0x03c0,0x07e0,0x0ff0,0x1ff8,0x1ff8,0x7ffe,0xffff,0x1818,0x1818,0x1998,0x0ff0,0x07e0,0x0180},
            new[]{0x0180,0x03c0,0x07e0,0x0ff0,0x1998,0x318c,0x6186,0x0180,0x0180,0x0180,0,0x3ffc,0,0x3ffc},
            new[]{0,0x3ff8,0x4804,0x4804,0x49f4,0x4804,0x49f4,0x4804,0x4804,0x7ffc,0x4000,0x3ffc,0,0},
            new[]{0,0x0600,0x7ffe,0x0600,0,0x0030,0x7ffe,0x0030,0,0x0300,0x7ffe,0x0300,0,0},
            new[]{0x0810,0x1c38,0x366c,0x63c6,0xc183,0xc3c3,0x6666,0x2c34,0x0ff0,0x0ff0,0x0c30,0x1818,0x3ffc,0},
            new[]{0x07e0,0x1818,0x33cc,0x6426,0x4992,0xc993,0xc993,0x4992,0x6426,0x33cc,0x1818,0x07e0,0x0c30,0x1818},
            new[]{0,0x7ff8,0x6018,0x6018,0x6040,0x60e0,0x67f0,0x60e0,0x6040,0x6018,0x6018,0x7ff8,0,0},
            new[]{0x07e0,0x1818,0x300c,0x6006,0x43c2,0xc3c3,0xc3c3,0x43c2,0x6006,0x300c,0x1818,0x07e0,0,0},
            new[]{0x0180,0x03c0,0x07e0,0x1ff8,0x39fc,0x71fe,0x61fe,0x707e,0x387c,0x1ff8,0x07e0,0x03c0,0x0180,0}
        };
        private static Texture2D cutSheet;
        public static void Sign(Rect rect,int index,Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!cutSheet)
            {
                cutSheet = new Texture2D(16*cuts.Length,16,TextureFormat.RGBA32,false){
                    name="Menu woodcuts",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point};
                var p=new Color32[cutSheet.width*16];
                for(int i=0;i<cuts.Length;i++)
                    for(int y=0;y<cuts[i].Length;y++)
                        for(int x=0;x<16;x++)
                            if ((cuts[i][y] & (32768>>x))!=0) p[(14-y)*cutSheet.width+i*16+x]=Color.white;
                cutSheet.SetPixels32(p); cutSheet.Apply(false,true);
            }
            var prev=GUI.color;
            GUI.color*=color;
            GUI.DrawTextureWithTexCoords(rect,cutSheet,new Rect(index/(float)cuts.Length,0,1f/cuts.Length,1));
            GUI.color=prev;
        }

        // A narrow, repeating painted beam with alternating lotus petals and brass studs.
        private static Texture2D beam;
        internal static void Beam(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!beam)
            {
                beam = new Texture2D(64,12,TextureFormat.RGBA32,false)
                    { hideFlags=HideFlags.HideAndDontSave, filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat };
                var px=new Color32[64*12];
                for(int x=0;x<64;x++) for(int y=0;y<12;y++)
                {
                    int u=Mathf.Abs((x+16)%32-16),v=Mathf.Min(y,11-y),d=u+(5-v)*2;
                    Color32 c = new Color32(37,80,75,255);
                    if (d<11) c=new Color32(17,44,51,255);
                    if (d<9) c=new Color32(191,164,100,255);
                    if (d<7) c=new Color32(135,53,37,255);
                    if (d<3) c=new Color32(245,202,120,255);
                    if (u>11 && v>2) c=new Color32(97,143,130,255);
                    if (v==0) c=new Color32(42,24,17,255);
                    px[x+y*64]=c;
                }
                beam.SetPixels32(px); beam.Apply(false,true);
            }
            GUI.DrawTextureWithTexCoords(r,beam,new Rect(0,0,r.width/(r.height*5.333f),1));
        }
        private static Texture2D wash;
        public static void LandscapeShade(Rect rect)
        {
            if(Event.current.type!=EventType.Repaint) return;
            if (!wash)
            {
                wash=new Texture2D(128,64,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
                for(int y=0;y<64;y++) for(int x=0;x<128;x++)
                {
                    float side = Mathf.SmoothStep(0,1,Mathf.InverseLerp(23,82,x));
                    float foot = 1-Mathf.SmoothStep(0,1,y/34f);
                    wash.SetPixel(x,y,new Color(.025f,.072f,.107f,Mathf.Max(.13f+.82f*side,.92f*foot)));
                }
                wash.Apply(false,true);
            }
            GUI.DrawTexture(rect,wash);
        }
        public static void Lacquer(Rect r, bool focus=false)
        {
            Grain(r,focus ? new Color(.22f,.30f,.32f,.98f) : new Color(.105f,.18f,.215f,.94f));
            Frame(r,new Color(.025f,.038f,.05f,.9f));
            Frame(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),new Color(.87f,.7f,.42f,.47f));
        }
    }
}
