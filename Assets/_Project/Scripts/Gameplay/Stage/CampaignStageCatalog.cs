using System;
using UnityEngine;
using Joseon.Gameplay.Persistence;

namespace Joseon.Gameplay.Stage
{
    public enum CampaignCombatProfile { InfantryLine, SpearLine, RangedPressure, MobileRaid, MixedSiege }

    public readonly struct CampaignChapter
    {
        public CampaignChapter(string name, string englishName, string era, string narration, string englishNarration,
            string outro, string englishOutro, string source)
        { Name = name; EnglishName = englishName; Era = era; Narration = narration; EnglishNarration = englishNarration;
            Outro = outro; EnglishOutro = englishOutro; Source = source; }
        public string Name { get; }
        public string EnglishName { get; }
        public string Era { get; }
        public string Narration { get; }
        public string EnglishNarration { get; }
        public string Outro { get; }
        public string EnglishOutro { get; }
        public string Source { get; }
    }

    public readonly struct CampaignStage
    {
        public CampaignStage(int index, string name, string englishName, string terrain, string englishTerrain,
            CampaignCombatProfile profile, string bossName, string englishBossName)
        { Index = index; Name = name; EnglishName = englishName; Terrain = terrain; EnglishTerrain = englishTerrain;
            Profile = profile; BossName = bossName; EnglishBossName = englishBossName; }
        public int Index { get; }
        public int Chapter => TemporaryStageCatalog.Chapter(Index);
        public int Number => TemporaryStageCatalog.StageNumber(Index);
        public string Id => TemporaryStageCatalog.Id(Index);
        public string Name { get; }
        public string EnglishName { get; }
        public string Terrain { get; }
        public string EnglishTerrain { get; }
        public CampaignCombatProfile Profile { get; }
        public string BossName { get; }
        public string EnglishBossName { get; }
        public string Title => $"{Chapter}-{Number} · {Name}";
        public string EnglishTitle => $"{Chapter}-{Number} · {EnglishName}";
        public string Description => $"{CampaignStageCatalog.GetChapter(Chapter).Name} · {Terrain}\n10분 생존 후 {BossName} 처치";
        public string EnglishDescription => $"{CampaignStageCatalog.GetChapter(Chapter).EnglishName} · {EnglishTerrain}\nSurvive 10 min, then defeat the {EnglishBossName}";
        public string NameKey => Id + ".name";
        public string DescriptionKey => Id + ".description";
    }

    // Event names and chronology follow the GDD. Locations, enemy officers and encounters
    // below are gameplay abstractions, not a claim to reconstruct thirty historical battles.
    // A formation redirects the normal spawn stream. It never adds a second spawn timer.
    public readonly struct CampaignEncounter
    {
        public enum Shape { Line, Pincer, Sweep, Gap, Convoy, Cross }
        private readonly struct Plan
        {
            public readonly string Ko, En;
            public readonly Shape First, Late, Final;
            public readonly int Axis;
            public Plan(string ko,string en,int axis,Shape first,Shape late,Shape final)
            { Ko=ko; En=en; Axis=axis; First=first; Late=late; Final=final; }
        }
        private const Shape L=Shape.Line, P=Shape.Pincer, S=Shape.Sweep, G=Shape.Gap, V=Shape.Convoy, X=Shape.Cross;
        private static readonly Plan[] plans = {
            new Plan("둔영 집결","Camp muster",90,L,S,G),
            new Plan("빗속 전열","Rain ranks",45,L,P,V),
            new Plan("샛길 매복","Road ambush",180,S,X,P),
            new Plan("갈림길 기습","Fork raid",0,P,V,S),
            new Plan("성문 봉쇄","Gate siege",90,G,L,X),
            new Plan("금군 집결","Guard muster",270,L,X,V),
            new Plan("골목 급습","Lane raid",0,V,P,L),
            new Plan("전각 수비대","Hall guard",90,L,G,S),
            new Plan("궁도 복병","Court ambush",45,P,S,X),
            new Plan("궁문 협공","Gate pincer",0,X,L,P),
            new Plan("저택 야습","Night raid",225,V,S,G),
            new Plan("그늘 속 복병","Shadow raid",135,S,P,V),
            new Plan("관아 봉쇄","Court siege",90,G,X,L),
            new Plan("별동대 돌입","Vanguard",315,V,L,P),
            new Plan("새벽 포위","Dawn cordon",90,S,G,X),
            new Plan("해안 전열","Shore ranks",180,L,V,G),
            new Plan("상륙 부대","Landing",270,V,X,P),
            new Plan("진영 쟁탈","Camp clash",0,G,P,S),
            new Plan("보급로 습격","Supply raid",135,P,V,X),
            new Plan("협수로 봉쇄","Blockade",0,V,P,G),
            new Plan("남부 기습","South raid",315,S,V,P),
            new Plan("폐허 매복","Ruin ambush",180,G,S,L),
            new Plan("수송대 차단","Convoy raid",45,V,G,P),
            new Plan("해안 우회","Coast flank",270,P,X,S),
            new Plan("퇴로 봉쇄","Retreat cut",0,X,G,V),
            new Plan("초소 경계","Snow watch",90,L,P,G),
            new Plan("눈길 추격","Snow pursuit",225,V,S,P),
            new Plan("산길 매복","Pass ambush",135,S,X,G),
            new Plan("행궁 압박","Palace press",45,P,L,V),
            new Plan("산성 포위","Fort siege",90,G,X,S)
        };
        private readonly Plan plan;
        public readonly int Number;
        public readonly float Elapsed;
        public readonly Shape Formation;
        public bool Active => Number != 0 && Elapsed>=0;
        private CampaignEncounter(Plan p,int number,float elapsed)
        {
            plan=p; Number=number; Elapsed=elapsed;
            Formation=number==1?p.First:number==2?p.Late:p.Final;
        }
        public static CampaignEncounter At(int index,float seconds)
        {
            if(index<2 || index-2>=plans.Length || seconds<210 || seconds>=600) return default;
            int number=seconds<380?1:seconds<520?2:3;
            // All three windows include the next increase of the live enemy cap.
            int start=number==3?540:(number==1?224:462)+(index-2)%5*2;
            float elapsed=seconds-start;
            return elapsed>=-5 && elapsed<(number==3?30:24)
                ? new CampaignEncounter(plans[index-2],number,elapsed) : default;
        }
        public string Title(bool en) => en?plan.En:plan.Ko;
        public string Bearing(bool en)
        {
            int axis=(plan.Axis+(Number-1)*90)%360;
            if (Formation==P) return (axis%180) switch {
                0=>en?"E/W":"동서",90=>en?"N/S":"남북",45=>en?"NE/SW":"북동·남서",_=>en?"NW/SE":"북서·남동" };
            if (Formation==X) return en?"4 sides":"사방";
            var name=axis switch {
                0=>en?"E":"동",45=>en?"NE":"북동",90=>en?"N":"북",135=>en?"NW":"북서",
                180=>en?"W":"서",225=>en?"SW":"남서",270=>en?"S":"남",_=>en?"SE":"남동" };
            return Formation==G ? name+(en?" gap":"쪽 틈") : name;
        }
        // Spread a fraction of the last minute over the preceding two minutes.
        public static float LateInterval(int index,int wave,float interval,float finalInterval)
        {
            if(index<2 || index>31 || index==21 || wave<8 || wave>10) return interval;
            float share=plans[index-2].Final switch { G=>.07f,L=>.055f,P=>.045f,S=>.06f,V=>.035f,_=>.025f };
            if(wave==10) return interval/(1-share);
            return interval/(1+share*(wave==8?.46f:.54f)*interval/finalInterval);
        }
        public string Cue(bool en) => Formation switch {
            L=>en?"Line":"전열", P=>en?"Pincer":"양면 협공", S=>en?"Sweep":"측면 이동",
            G=>en?"Open flank":"포위망", V=>en?"Columns":"종대", _=>en?"Cross":"십자 진입"
        };
        public float Angle(int ordinal, float scatter)
        {
            var axis=plan.Axis+(Number-1)*90;
            var offset=Formation switch {
                L=>((ordinal%5)-2)*14f,
                P=>(ordinal%2)*180f+(ordinal/2%3-1)*14f,
                S=>Mathf.PingPong(Elapsed*10,160)-80,
                G=>60f+(ordinal*5%9)*30f,
                V=>((ordinal/4)%2)*90f+(ordinal%4-1.5f)*5,
                _=>ordinal%4*90f+Mathf.Floor(Elapsed/6)*15
            };
            return (axis+offset+(scatter-.5f)*7)*Mathf.Deg2Rad;
        }
        public Vector2 FleetCourse(Vector2 outward)
        {
            if(!Active) return Vector2.zero;
            // Hansan: turn in file, close from north/south, then leave the west open.
            if(Formation==V) return Vector2.Perpendicular(outward)*.55f;
            Vector2 goal=Formation==P ? (outward.y>=0?Vector2.up:Vector2.down) :
                new Vector2(.5f,outward.y>=0?.866f:-.866f);
            var tangent=Vector2.Perpendicular(outward);
            var turn=Vector2.Dot(tangent,goal);
            if(Mathf.Abs(turn)<.01f && Vector2.Dot(outward,goal)<0) turn=1;
            return tangent*Mathf.Clamp(turn*1.35f,-.75f,.75f);
        }
        public float IntervalFactor(int ordinal)
        {
            if(!Active) return 1;
            // Each complete group spends the same timer budget, with space after a rank.
            int group=Formation switch {L=>5,P=>2,V=>4,X=>4,_=>3};
            float compression=Formation==V?.32f:Formation==G?.10f:.20f;
            return ordinal%group==group-1?1+compression*(group-1):1-compression;
        }
    }

    public static class CampaignStageCatalog
    {
        public const string FictionNotice = "전장 배치·병력·보스와 전투 결과는 게임 각색입니다. 역사적 배경과 구분해 주세요.";
        public const string EnglishFictionNotice = "Maps, troops, bosses and combat outcomes are fictionalized gameplay, not a historical reconstruction.";
        private static readonly CampaignChapter[] chapters =
        {
            new CampaignChapter("위화도 회군", "Wihwado Retreat", "1388",
                "1388년, 요동 원정을 위해 위화도에 머물던 고려군은 장마와 병력의 어려움에 직면했습니다. 이성계와 조민수는 군대를 돌려 개경으로 향했습니다.",
                "In 1388, the Goryeo army at Wihwado faced heavy rain and exhausted troops before a Liaodong expedition. Yi Seong-gye and Jo Min-su turned the army toward Gaegyeong.",
                "회군한 군대는 개경에서 정권을 장악했습니다. 위화도 회군은 고려 말 권력 재편의 중요한 전환점이 되었습니다.",
                "The returning army seized control in Gaegyeong. The retreat marked a major turning point in late Goryeo politics.",
                "https://contents.history.go.kr/mobile/nh/view.do?levelId=nh_019_0020_0030_0010_0030_0020"),
            new CampaignChapter("제1차 왕자의 난", "First Strife of Princes", "1398",
                "1398년, 왕위 계승과 군사권을 둘러싼 갈등 속에서 제1차 왕자의 난이 일어났습니다. 이방원 세력은 정도전 등 반대 세력을 제거하며 정국의 주도권을 장악했습니다.",
                "In 1398, disputes over royal succession and military authority led to the First Strife of Princes. Yi Bang-won's faction eliminated Jeong Do-jeon and other rivals and gained political control.",
                "정변 뒤 왕위 계승 구도는 다시 바뀌었습니다. 이 사건은 1400년에 일어난 제2차 왕자의 난과는 별개의 사건입니다.",
                "The coup changed the succession. This event is distinct from the Second Strife of Princes in 1400.",
                "https://contents.history.go.kr/mobile/kc/view.do?levelId=kc_i304500"),
            new CampaignChapter("계유정난", "Gyeyu Coup", "1453",
                "1453년, 수양대군은 김종서와 황보인 등 단종을 보필하던 대신들을 제거했습니다. 이후 인사권과 군사권을 장악하며 권력을 집중시켰습니다.",
                "In 1453, Grand Prince Suyang eliminated Kim Jong-seo, Hwangbo In and other officials supporting Danjong. He then consolidated personnel and military authority.",
                "정변 이후 단종의 정치적 기반은 약화되었습니다. 수양대군은 1455년 세조로 즉위했습니다. 전투 클리어는 이러한 역사적 결과를 바꾸지 않습니다.",
                "Danjong's political position weakened after the coup. Suyang became King Sejo in 1455; clearing this battle does not change that historical outcome.",
                "https://contents.history.go.kr/mobile/tg/view.do?levelId=tg_003_0880"),
            new CampaignChapter("임진왜란", "Imjin War", "1592–1593",
                "1592년 일본군의 침략으로 임진왜란이 시작되었습니다. 관군과 의병, 수군의 저항은 침략군의 진격과 보급에 맞서 전개되었습니다.",
                "The Japanese invasion of 1592 began the Imjin War. Government forces, volunteer armies and the navy resisted the invaders' advance and supply operations.",
                "육지의 저항과 수군의 활동은 전쟁의 흐름에 영향을 주었습니다. 전쟁은 여기서 끝나지 않았으며, 강화 교섭 뒤 1597년 재침으로 이어졌습니다.",
                "Resistance on land and naval operations influenced the war. It did not end here: failed peace negotiations were followed by a renewed invasion in 1597.",
                "https://contents.history.go.kr/mobile/kc/view.do?levelId=kc_i305620"),
            new CampaignChapter("정유재란", "Jeongyu War", "1597–1598",
                "1597년, 강화 교섭이 결렬된 뒤 일본군이 다시 침략했습니다. 남부 지역은 큰 피해를 입었고, 조선은 재정비한 전력으로 저항을 이어갔습니다.",
                "In 1597, Japan invaded again after peace negotiations failed. Southern regions suffered heavily while reorganized Joseon forces continued to resist.",
                "1598년 일본군의 철수로 전쟁은 끝났지만 피해는 오래 남았습니다. 이 전장은 해전을 재현하는 것이 아니라 육상 생존 전투로 각색한 구간입니다.",
                "Japanese withdrawal in 1598 ended the war, but its damage endured. This stage is a fictionalized land-survival battle, not a reconstruction of a naval engagement.",
                "https://contents.history.go.kr/mobile/kc/view.do?levelId=kc_i305620"),
            new CampaignChapter("병자호란", "Byeongja Horan", "1636–1637",
                "1636년 청군의 침략으로 병자호란이 일어났습니다. 인조와 조정은 남한산성에서 항전했으나 포위와 보급 부족으로 어려움을 겪었습니다.",
                "The Qing invasion of 1636 began Byeongja Horan. King Injo and his court resisted at Namhansanseong, struggling under siege and supply shortages.",
                "1637년 인조는 삼전도에서 항복했습니다. 이 게임의 생존·보스 처치는 국지적인 전투 목표이며, 조선이 전쟁에서 승리했다는 뜻은 아닙니다.",
                "In 1637, Injo surrendered at Samjeondo. Survival and defeating this boss are local gameplay goals, not a claim that Joseon won the war.",
                "https://contents.history.go.kr/mobile/ta/view.do?levelId=ta_m71_0060_0030_0030_0010")
        };
        private static readonly CampaignStage[] stages =
        {
            S(2, "압록강 둔영", "Yalu Encampment", "넓은 교차로·분산 둔영", "Open crossroads and scattered camps", CampaignCombatProfile.InfantryLine, "둔영 지휘관", "Camp Commander"),
            S(3, "장마 속 행군", "March in the Rain", "비탈길·창병 전열", "Diagonal roads and spear ranks", CampaignCombatProfile.SpearLine, "전열 대장", "Rank Captain"),
            S(4, "회군로", "Return Route", "주거지 우회·궁병 압박", "Courtyard detours and archers", CampaignCombatProfile.RangedPressure, "길목 궁장", "Road Bow Captain"),
            S(5, "개경 외곽", "Gaegyeong Outskirts", "두 갈래 길·돌격 병력", "Twin lanes and charging troops", CampaignCombatProfile.MobileRaid, "외곽 선봉장", "Outskirts Vanguard"),
            S(6, "개경 성문", "Gaegyeong Gate", "제한 전장·혼성 병력", "Bounded arena and mixed ranks", CampaignCombatProfile.MixedSiege, "성문 수비대장", "Gate Defense Commander"),
            S(7, "궁궐 밖 집결", "Muster outside the Palace", "궁궐 교차로·창병 전열", "Palace crossroads and spearmen", CampaignCombatProfile.SpearLine, "집결지 대장", "Muster Captain"),
            S(8, "골목의 충돌", "Clash in the Lanes", "저택 사이·기동 병력", "Manor lanes and mobile troops", CampaignCombatProfile.MobileRaid, "사병 선봉장", "Private Army Vanguard"),
            S(9, "전각 앞마당", "Hall Forecourt", "넓은 마당·보병 물량", "Open forecourt and infantry ranks", CampaignCombatProfile.InfantryLine, "전각 수비장", "Hall Guard Captain"),
            S(10, "궁문 접근로", "Palace Approach", "분기 통로·궁병 교차 사격", "Split paths and archer crossfire", CampaignCombatProfile.RangedPressure, "궁문 궁장", "Palace Bow Captain"),
            S(11, "정변의 궁문", "Palace Gate in Turmoil", "제한 전장·교차 탄막", "Bounded arena and crossing volleys", CampaignCombatProfile.MixedSiege, "궁문 지휘관", "Palace Gate Commander"),
            S(12, "한밤의 저택", "Manor at Midnight", "어두운 교차로·보병 압박", "Dark crossroads and infantry pressure", CampaignCombatProfile.InfantryLine, "야습 대장", "Night Raid Captain"),
            S(13, "그늘진 골목", "Shadowed Lanes", "우회 골목·궁병 매복", "Detours and archer ambushes", CampaignCombatProfile.RangedPressure, "매복 궁장", "Ambush Bow Captain"),
            S(14, "관아 앞마당", "Government Forecourt", "사각 마당·창병 전열", "Square court and spear ranks", CampaignCombatProfile.SpearLine, "관아 수비장", "Office Guard Captain"),
            S(15, "궁궐로 향하는 길", "Road to the Palace", "두 갈래 길·빠른 돌격", "Twin lanes and rapid charges", CampaignCombatProfile.MobileRaid, "정변 선봉장", "Coup Vanguard"),
            S(16, "새벽의 궁문", "Palace Gate at Dawn", "제한 전장·부채꼴 탄막", "Bounded arena and sweeping fans", CampaignCombatProfile.MixedSiege, "새벽 수비대장", "Dawn Defense Commander"),
            S(17, "해안 경계선", "Coastal Watch", "해안 둔영·창병 진격", "Coastal camps and spear advances", CampaignCombatProfile.SpearLine, "해안 선봉장", "Coastal Vanguard"),
            S(18, "상륙지 접근로", "Landing Approach", "막사 사이·원거리 압박", "Tent lanes and ranged pressure", CampaignCombatProfile.RangedPressure, "상륙지 궁장", "Landing Bow Captain"),
            S(19, "의병 집결지", "Volunteer Muster", "넓은 집결지·보병 전열", "Open muster ground and infantry", CampaignCombatProfile.InfantryLine, "진격 대장", "Advance Captain"),
            S(20, "수군 보급진", "Naval Supply Camp", "분기 보급로·돌격 병력", "Split supply lanes and chargers", CampaignCombatProfile.MobileRaid, "보급로 선봉장", "Supply Road Vanguard"),
            S(21, "한산도 해상전", "Hansan Naval Battle", "이순신 · 판옥선 · 반복 해역 · 해상 전용 무장", "Yi Sun-sin · Panokseon · repeating sea · naval armaments", CampaignCombatProfile.MixedSiege, "일본 함대 지휘선", "Japanese Fleet Flagship"),
            S(22, "남부 재침 전선", "Southern Invasion Front", "황폐한 교차로·기동 병력", "Ruined crossroads and mobile troops", CampaignCombatProfile.MobileRaid, "재침 선봉장", "Invasion Vanguard"),
            S(23, "불탄 마을", "Charred Village", "폐허 우회·보병 물량", "Ruined detours and infantry waves", CampaignCombatProfile.InfantryLine, "폐허 진격장", "Ruins Advance Captain"),
            S(24, "끊긴 보급로", "Severed Supply Route", "사각 공터·창병 압박", "Square clearing and spear pressure", CampaignCombatProfile.SpearLine, "보급로 대장", "Supply Road Captain"),
            S(25, "해안 재집결", "Coastal Regrouping", "분기 통로·궁병 교차 사격", "Split paths and archer crossfire", CampaignCombatProfile.RangedPressure, "철수로 궁장", "Withdrawal Bow Captain"),
            S(26, "철수로의 격전", "Clash on the Withdrawal Route", "제한 전장·확산 탄막", "Bounded arena and radial volleys", CampaignCombatProfile.MixedSiege, "후위 지휘관", "Rear Guard Commander"),
            S(27, "북방 초소", "Northern Outpost", "설원 교차로·보병 전열", "Snowy crossroads and infantry ranks", CampaignCombatProfile.InfantryLine, "초소 선봉장", "Outpost Vanguard"),
            S(28, "눈 덮인 길", "Snowbound Road", "설원 우회로·돌격 병력", "Snowy detours and chargers", CampaignCombatProfile.MobileRaid, "추격 대장", "Pursuit Captain"),
            S(29, "산성 외곽", "Mountain Fortress Outskirts", "사각 공터·궁병 압박", "Square clearing and archer pressure", CampaignCombatProfile.RangedPressure, "포위 궁장", "Siege Bow Captain"),
            S(30, "행궁 접근로", "Royal Lodge Approach", "두 갈래 길·창병 전열", "Twin lanes and spear ranks", CampaignCombatProfile.SpearLine, "포위 선봉장", "Siege Vanguard"),
            S(31, "산성 포위", "Mountain Fortress Siege", "제한 전장·혼합 탄막", "Bounded arena and mixed volleys", CampaignCombatProfile.MixedSiege, "포위군 지휘관", "Siege Commander")
        };
        private static CampaignStage S(int index, string name, string english, string terrain, string englishTerrain,
            CampaignCombatProfile profile, string boss, string englishBoss) => new CampaignStage(index, name, english, terrain, englishTerrain, profile, boss, englishBoss);
        public static CampaignStage Get(int index) => TemporaryStageCatalog.IsCampaign(index) ? stages[index - 2] : throw new ArgumentOutOfRangeException(nameof(index));
        public static CampaignChapter GetChapter(int chapter) => chapter >= 1 && chapter <= chapters.Length ? chapters[chapter - 1] : throw new ArgumentOutOfRangeException(nameof(chapter));
        public static string ChapterKey(int chapter, string suffix) => $"campaign.chapter{chapter:00}.{suffix}";
    }
}
