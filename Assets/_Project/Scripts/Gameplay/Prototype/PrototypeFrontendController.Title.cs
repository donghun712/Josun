using UnityEngine;
using UnityEngine.InputSystem;

namespace Joseon.Gameplay.Prototype
{
    public sealed partial class PrototypeFrontendController
    {
        private static bool titleSeen;
        private bool titleOpen;
        private int titleFocus;
        private Texture2D inkTitle, inkMap;
        private static readonly Vector2[] Pins = {new(.26f,.19f),new(.38f,.40f),new(.49f,.44f),new(.56f,.83f),new(.39f,.73f),new(.58f,.31f)};
        private static readonly string[] Years = {"1388","1398","1453","1592","1597","1636"};
        public void ShowTitle() { titleOpen=true; titleFocus=0; }
        private void OpenTitleChoice(int i)
        {
            if(i==2){GetComponent<PrototypeExitDialog>().Open();return;}
            titleSeen=true; titleOpen=false;
            SelectPage(i==1 ? FrontendPage.Settings : FrontendPage.Deploy);
        }
        private void TitleKeys(Keyboard k,Gamepad g)
        {
            if(k?.escapeKey.wasPressedThisFrame==true || g?.buttonEast.wasPressedThisFrame==true){OpenTitleChoice(2);return;}
            if(k?.upArrowKey.wasPressedThisFrame==true || g?.dpad.up.wasPressedThisFrame==true || g?.leftStick.up.wasPressedThisFrame==true) titleFocus=(titleFocus+2)%3;
            if(k?.downArrowKey.wasPressedThisFrame==true || g?.dpad.down.wasPressedThisFrame==true || g?.leftStick.down.wasPressedThisFrame==true) titleFocus=(titleFocus+1)%3;
            if(k?.enterKey.wasPressedThisFrame==true || k?.spaceKey.wasPressedThisFrame==true || g?.buttonSouth.wasPressedThisFrame==true) OpenTitleChoice(titleFocus);
        }
        private void DrawTitle()
        {
            inkTitle ??= Resources.Load<Texture2D>("Frontend/TitleInk");
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),inkTitle,ScaleMode.ScaleAndCrop);
            GUI.matrix=FrontendTheme.CanvasMatrix(Screen.width,Screen.height);
            GUI.skin=frontendTheme.Skin;
            FrontendTheme.OnPaper=true;
            frontendTheme.Text(new Rect(98,90,360,156),"조선",124,FrontendTheme.Soot,true,TextAnchor.MiddleLeft);
            FrontendTheme.Grain(new Rect(357,148,46,66),FrontendTheme.Stamp);
            FrontendTheme.Frame(new Rect(360,151,40,60),FrontendTheme.Gold);
            FrontendTheme.Sign(new Rect(363,164,34,34),10,FrontendTheme.Paper);
            frontendTheme.Text(new Rect(110,250,414,56),"Land of the Morning Calm",27,FrontendTheme.Brass,true,TextAnchor.MiddleLeft);
            FrontendTheme.Fill(new Rect(110,334,300,2),FrontendTheme.Rule);
            frontendTheme.Text(new Rect(110,345,350,32),"J O S E O N",17,FrontendTheme.Brass,true);
            for(int i=0;i<3;i++)
            {
                var r=new Rect(110,405+66*i,294,53);
                if(Event.current.type==EventType.MouseMove && r.Contains(Event.current.mousePosition)) titleFocus=i;
                if(frontendTheme.Button(r,i==0?T("게임 시작","Play"):i==1?T("환경 설정","Settings"):T("게임 종료","Quit"),primary:i==titleFocus,size:21)) OpenTitleChoice(i);
            }
            if(!profile.ReducedEffects && Event.current.type==EventType.Repaint)
                for(int i=0;i<21;i++)
                {
                    float t=Mathf.Repeat(Time.unscaledTime*.065f+i*.618f,1);
                    var c=new Color(.86f,.39f,.12f,.65f*Mathf.Sin(t*Mathf.PI));
                    FrontendTheme.Fill(new Rect(590+i*31+39*Mathf.Sin(i+6*t),712-390*t,3+i%4,2),c);
                }
        }
        private void DrawAtlas(Rect area,int preview)
        {
            inkMap ??= Resources.Load<Texture2D>("Frontend/AtlasInk");
            var map=new Rect(area.x,area.y,300,300);
            GUI.DrawTexture(map,inkMap);
            FrontendTheme.Frame(map,FrontendTheme.Rule);
            int chapter=preview<2?0:1+(preview-2)/5;
            for(int i=0;i<6;i++)
            {
                var pos=map.position+Pins[i]*map.width;
                var cell=new Rect(pos.x-14,pos.y-14,28,28);
                var first=2+i*5;
                var active=i+1==chapter;
                FrontendTheme.Fill(cell,active?FrontendTheme.Stamp:profile.HasStageCleared(first+4)?new Color(.12f,.33f,.28f):FrontendTheme.Indigo);
                FrontendTheme.Frame(cell,FrontendTheme.Gold);
                frontendTheme.Text(cell,(i+1).ToString(),16,Color.white,true,TextAnchor.MiddleCenter);
                if(GUI.Button(cell,GUIContent.none,GUIStyle.none)){stagePreviewIndex=first;stageListPage=first/8;}
            }
            for(int i=0;i<6;i++)
            {
                int first=i*5+2, cleared=0;
                for(int j=0;j<5;j++) if(profile.HasStageCleared(first+j)) cleared++;
                var r=new Rect(area.x+154*(i%2),area.y+310+54*(i/2),146,46);
                if(frontendTheme.Button(r,Years[i]+"  ·  "+cleared+"/5",selected:i+1==chapter,size:16))
                {stagePreviewIndex=first;stageListPage=first/8;}
            }
            frontendTheme.Text(new Rect(area.x,area.y+476,300,30),T("장별 연표  ·  지도는 대표 지역 표시","Timeline · illustrative locations"),15,FrontendTheme.Muted,true,TextAnchor.MiddleCenter);
            for(int slot=0;slot<8;slot++)
            {
                int id=stageListPage*8+slot;
                var r=new Rect(area.x+312,area.y+slot*56,258,51);
                bool active=id==preview;
                FrontendTheme.Box(r,active);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none))stagePreviewIndex=id;
                var badge=new Rect(r.x+7,r.y+11,29,29);
                FrontendTheme.Fill(badge,profile.HasStageCleared(id)?new Color(.12f,.33f,.28f):active?FrontendTheme.Stamp:FrontendTheme.Indigo);
                frontendTheme.Text(badge,(slot+1).ToString(),16,Color.white,true,TextAnchor.MiddleCenter);
                frontendTheme.Text(new Rect(r.x+43,r.y+2,212,25),GetStageTitle(id),16,null,true,TextAnchor.MiddleLeft,true);
                frontendTheme.Text(new Rect(r.x+43,r.y+26,210,22),profile.HasStageCleared(id)?T("정복","Cleared"):!profile.IsStageUnlocked(id)?T("잠김","Locked"):profile.SelectedStageIndex==id?T("선택 중","Selected"):T("도전 가능","Available"),14,FrontendTheme.Muted);
            }
            if(frontendTheme.Button(new Rect(area.x+312,area.y+457,64,46),"<",enabled:stageListPage>0))ChangeStagePage(-1);
            if(frontendTheme.Button(new Rect(area.x+506,area.y+457,64,46),">",enabled:stageListPage<3))ChangeStagePage(1);
            frontendTheme.Text(new Rect(area.x+377,area.y+457,128,46),(stageListPage+1)+" / 4",18,null,true,TextAnchor.MiddleCenter);
        }
    }
}
