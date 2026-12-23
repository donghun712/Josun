using UnityEngine;
using UnityEngine.InputSystem;
namespace Joseon.Gameplay.Prototype
{
    // Local device preferences, independent of campaign progress and profile migration.
    public static class LocalOptions
    {
        public static int Music {get;private set;}=Mathf.Clamp(PlayerPrefs.GetInt("Joseon.Music",10),0,10);
        public static int Effects {get;private set;}=Mathf.Clamp(PlayerPrefs.GetInt("Joseon.Effects",10),0,10);
        public static int Scale {get;private set;}=Mathf.Clamp(PlayerPrefs.GetInt("Joseon.Hud",100),85,130);
        public static readonly Key[] Move={Key.A,Key.D,Key.S,Key.W};
        static LocalOptions()
        {
            for(int i=0;i<4;i++){
                int key=PlayerPrefs.GetInt("Joseon.Move"+i,(int)Move[i]);
                if(key>=(int)Key.A && key<=(int)Key.Z) Move[i]=(Key)key;
            }
        }
        public static string MovementHint(string text)
        {
            if(string.IsNullOrEmpty(text)||!text.Contains("WASD"))return text;
            return text.Replace("WASD",Move[3].ToString()+Move[0]+Move[2]+Move[1]);
        }
        public static void Bind(int index,Key key)
        {
            int other=System.Array.IndexOf(Move,key);
            if(other>=0){Move[other]=Move[index];PlayerPrefs.SetInt("Joseon.Move"+other,(int)Move[index]);}
            Move[index]=key;PlayerPrefs.SetInt("Joseon.Move"+index,(int)key);PlayerPrefs.Save();
        }
        public static void Shift(int row,int delta)
        {
            if(row==3)PlayerPrefs.SetInt("Joseon.Hud",Scale=Mathf.Clamp(Scale+delta*15,85,130));
            if(row==8)PlayerPrefs.SetInt("Joseon.Music",Music=Mathf.Clamp(Music+delta,0,10));
            if(row==9)PlayerPrefs.SetInt("Joseon.Effects",Effects=Mathf.Clamp(Effects+delta,0,10));
            if(row==5){
                if(PlayerPrefs.HasKey("Joseon.SkipTitle")) PlayerPrefs.DeleteKey("Joseon.SkipTitle");
                else PlayerPrefs.SetInt("Joseon.SkipTitle",1);
            }
            PlayerPrefs.Save();
        }
    }
}
