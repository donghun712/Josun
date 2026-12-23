#if JOSEON_STEAM && !JOSEON_STOVE && UNITY_STANDALONE_WIN && !UNITY_EDITOR && !DEVELOPMENT_BUILD && !JOSEON_RELEASE_DIAGNOSTICS
using UnityEngine;
using Steamworks;
using Joseon.Gameplay.Persistence;

// Optional Steamworks.NET host. Enable only for a configured Steam depot.
public sealed class SteamHonourBridge : MonoBehaviour
{
    readonly HonourSync sync = new HonourSync();
    Callback<UserStatsStored_t> stored;
    bool active;
    float retry, deadline;
    ulong user;
    uint app;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        var config=Resources.Load<TextAsset>("SteamAppId");
        if(!config || !uint.TryParse(config.text.Trim(),out var id) || id==0 || id==480) return;
        var go=new GameObject("Steam honours");
        DontDestroyOnLoad(go);
        go.AddComponent<SteamHonourBridge>().app=id;
    }
    void Start()
    {
        try
        {
            if(!SteamAPI.Init()){enabled=false;return;}
            active=true;
            if(SteamUtils.GetAppID().m_AppId!=app){StopService();return;}
            user=SteamUser.GetSteamID().m_SteamID;
            stored=Callback<UserStatsStored_t>.Create(Stored);
            ProfileSaveService.MainProfileCommitted+=Observe;
            Observe(ProfileSaveService.CreateDefault().Load());
        }
        catch(System.Exception e){Debug.LogWarning(e.Message);StopService();}
    }
    void Observe(ProfileSaveData p){sync.Observe(p);}
    void Stored(UserStatsStored_t result)
    {
        if(result.m_nGameID!=app || deadline==0)return;
        sync.Finish(result.m_eResult==EResult.k_EResultOK);
        deadline=0;
    }
    void Update()
    {
        try
        {
            SteamAPI.RunCallbacks();
            if(!SteamUser.BLoggedOn())return;
            if(SteamUser.GetSteamID().m_SteamID!=user){StopService();return;}
            float t=Time.realtimeSinceStartup;
            if(deadline>0 && t>=deadline){sync.Finish(false);deadline=0;}
            if(!sync.Pending || t<retry || deadline>0)return;
            retry=t+30;
            if(sync.Submit(id=>SteamUserStats.GetAchievement(id,out bool earned)?(bool?)earned:null,
                SteamUserStats.SetAchievement,SteamUserStats.StoreStats))deadline=t+20;
        }
        catch(System.Exception e){Debug.LogWarning(e.Message);StopService();}
    }
    void OnDestroy()=>StopService();
    void StopService()
    {
        enabled=false;
        ProfileSaveService.MainProfileCommitted-=Observe;
        stored?.Dispose(); stored=null;
        if(active){active=false;SteamAPI.Shutdown();}
    }
}
#endif
