using System.Collections.Generic;

namespace Joseon.Gameplay.Prototype
{
    // UI-only art. Held weapons, combat VFX and character animation sheets keep their own assets.
    // Art changes must follow ArtDirection/KoreanVisualReview.json: verify Korean references
    // before generation, then visually compare the output again before registering it here.
    public static class HistoricalItemIconCatalog
    {
        public const string ResourceRoot = "PrototypeArt/ItemIcons_v2/";
        public readonly struct Entry
        {
            public readonly string Id;
            public readonly string FileName;
            public readonly string Meaning;
            private readonly string resourcePath;
            public Entry(string id, string fileName, string meaning)
            { Id = id; FileName = fileName; Meaning = meaning; resourcePath = ResourceRoot + fileName; }
            public string ResourcePath => resourcePath;
        }

        private static readonly Entry[] entries = {
            new Entry("passive.projectile_speed", "Mapae_v1", "마패: 세 마리 말이 새겨진 원형 구리 신표 · 게임용 투사체 속도 상징"),
            new Entry("passive.phoenix", "Bonghwang_Gold_v2", "봉황: 한복 금사 자수 문양 · 부활은 판타지 설정"),
            new Entry("passive.regeneration", "Yakcheop_v1", "약첩: 한지에 싼 약재"),
            new Entry("weapon.singijeon", "Singijeon_v1", "신기전: 긴 화살대에 묶인 종이 약통"),
            new Entry("weapon.singijeon.evolved", "Hwacha_v1", "화차: 목제 수레·살바퀴 두 개·다연장 신기전 발사대"),
            new Entry("weapon.eobo", "Eobo_v1", "어보: 사각 인판과 거북 손잡이"),
            new Entry("weapon.eobo.evolved", "Eobo_v1", "왕명: 어보 계열의 임시 공유 아이콘 · 인장 공격은 판타지 설정"),
            new Entry("weapon.sword", "Hwando", "환도: 짧고 완만하게 굽은 외날 도검"),
            new Entry("weapon.spear", "Spear", "창: 가는 목제 자루와 작은 철제 촉"),
            new Entry("weapon.bow", "Bow", "활: 수수한 목제 활과 죽시"),
            new Entry("weapon.matchlock", "Matchlock_Joseon_v4", "조총: 조선 유물 신수8552 참고 · 가는 목제 몸체·철제 총열·화승 장치"),
            new Entry("weapon.coins", "SpiritFlame", "도깨비불: 청록색 불꽃"),
            new Entry("weapon.fire", "FireField", "화염 지대: 지면의 불길"),
            new Entry("weapon.explosive", "Bigyeokjincheolloe", "비격진천뢰: 뚜껑이 있는 무쇠 구형 탄환"),
            new Entry("weapon.shield", "Shield", "방패: 소박한 원형 목제 방패"),
            new Entry("weapon.sword.evolved", "Saingeom", "사인검: 곧은 양날·붉은 손잡이·별자리 상감"),
            new Entry("weapon.sword.long", "Ssangryonggeom", "쌍룡검: 한 자루의 길고 가는 장검"),
            new Entry("weapon.spear.evolved", "Trident", "진화 창: 당파 형태의 삼지창"),
            new Entry("weapon.bow.evolved", "Gakgung", "각궁: 짧은 복합궁·되굽은 활채·시위"),
            new Entry("weapon.jujakung", "Jujakung", "주작궁: 각궁 형태에 주작·불길 장식"),
            new Entry("weapon.matchlock.evolved", "LongMatchlock_Joseon_v4", "진화 조총: 조선 조총 구조의 게임적 장총열 변형"),
            new Entry("weapon.coins.evolved", "GreaterSpiritFlame", "진화 도깨비불: 세 갈래 청록 불꽃"),
            new Entry("weapon.fire.evolved", "Garlic", "마늘: 흰 통마늘·마늘쪽·옅은 보라색 기운"),
            new Entry("weapon.explosive.evolved", "GreaterBomb", "진화 비격진천뢰: 무쇠 탄환·강화 띠·폭발 기운"),
            new Entry("weapon.shield.evolved", "DokkaebiShield", "도깨비 방패: 청색 귀면 문양의 원형 방패"),
            new Entry("weapon.gonryongpo", "Gonryongpo_v1", "곤룡포: 붉은 단령·옥색 깃·원형 금사 용보"),
            new Entry("weapon.gonryongpo.evolved", "KingsAura_v1", "왕의 위엄: 곤룡포의 원형 용보와 은은한 빛의 고리"),
            new Entry("passive.attack_power", "AttackPower", "공격력: 교차한 도검"),
            new Entry("passive.attack_speed", "AttackSpeed", "공격 속도: 빠르게 나아가는 죽시 세 발"),
            new Entry("passive.area", "Area_Mokcheok_v3", "공격 범위: 조선시대 T자형 목척의 눈금과 길이"),
            new Entry("passive.move_speed", "Jipsin", "이동 속도: 볏짚을 엮은 짚신"),
            new Entry("passive.vitality", "Vitality", "최대 체력: 산삼의 뿌리·잎·붉은 열매"),
            new Entry("passive.defense", "Defense", "방어력: 조선식 찰갑 흉갑"),
            new Entry("passive.experience_gain", "Experience_Seonjang_v3", "경험치 획득: 오른쪽 다섯 구멍으로 제본한 선장본 서책"),
            new Entry("passive.magnetism", "Magnetism", "자력: 자철석·지남침"),
            new Entry("passive.currency_gain", "Currency_Sangpyeong_v3", "재화 획득: 네모난 구멍에 끈을 꿴 조선 엽전 꾸러미"),
            new Entry("passive.luck", "Luck_Gwijumeoni_v3", "행운: 각진 윗모서리와 둥근 밑부분의 한국 귀주머니"),
            new Entry("passive.duration", "Duration", "지속시간: 앙부일구 해시계"),
            new Entry("passive.move_speed.mounted", "Horse", "말 진화: 안장을 얹은 달리는 말")
        };

        public static IReadOnlyList<Entry> Entries { get; } = System.Array.AsReadOnly(entries);

        public static bool TryGetPath(string id, out string path)
        {
            if (id == "weapon.sword.saingeom") id = "weapon.sword.evolved";
            if (id == "weapon.shield.dokkaebi") id = "weapon.shield.evolved";
            foreach (var entry in entries)
                if (entry.Id == id) { path = entry.ResourcePath; return true; }
            path = null;
            return false;
        }
    }
}
