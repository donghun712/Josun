# 조선 (Land of the Morning Calm)

조선의 주요 역사적 사건을 배경으로 한 **2D 탑다운 서바이버라이크 / 액션 로그라이트** 게임입니다.  
수동 이동과 자동 공격으로 대규모 적 웨이브를 버티고, 경험치를 모아 무기를 강화·진화시키며 보스를 격파하는 구조로, 한국사 챕터 구성·한산도 해상전·국보 도감 수집 요소를 결합했습니다.

---

## 주요 특징

- **역사 테마 6챕터 × 5스테이지(총 30개 전장) + 튜토리얼**
  - 위화도 회군(튜토리얼/1장), 제1차 왕자의 난(2장), 계유정난(3장), 임진왜란(4장), 정유재란(5장), 병자호란(6장) 구성
  - 챕터별 진영(고려·조선·명·왜·청) 외형과 보행/공격 모션 구분
  - 눈/비 전장의 저체온증 및 횃불 온기 지형 등 환경 기믹
  - 역사적 배경과 게임적 각색을 구분해 전달하는 한국어/영어 짧은 나레이션
- **무기 강화·분기 진화·합성 시스템**
  - 육상 기본 무기 9종, 진화·합성 무기 11종, 패시브 11종
  - `환도` → `쌍룡검` / `사인검` 분기 진화, `활 + 화염 지대` → `주작궁` 합성 진화 등 조건부 레시피
  - 이동 속도 Lv5 이후 말 탑승(승마) 진화
  - 무기·패시브·계정/수집 보너스 계층별 배율 적용 및 데이터(`ScriptableObject`) 기반 구성
- **4-5 한산도 해상전 전용 모드**
  - 육상 장비와 완전히 분리된 해상 무장(`현자총통`, `갑판 궁수`, `조란환`) 및 선박 패시브 5종
  - 선박 패시브 5종 모두 Lv3 이상 달성 시 **판옥선 → 거북선** 진화 선택 및 고유무장 **용머리 화염** 지급
- **메타 성장 & 국보·무기 도감**
  - 국보 353종(번호·명칭·개별 도트 이미지·검색 및 출처 고지)과 육상 무기 20종 도감
  - 중복 보상, 계정 재화(`엽전`), 영구 강화, 외형 스킨, 해금 조건
  - 원자적 저장·백업 복구·재시도를 지원하는 `ProfileSaveService`(프로필 스키마 v11)
- **현지화 & UI/사운드**
  - Unity Localization 기반 한국어 / 영어 지원
  - 한지 질감·먹색·청록·주홍 인장 톤의 프론트엔드 및 직관적인 강화 선택 카드(이름 → 수치 변화 → 추천 패시브)
  - 26종 합성 효과음(음성 수·간격 제한 `CombatSoundBus`), 환경음 4종, BGM(해상·궁궐·설원·공통 전투)

---

## 기술 스택

- **Engine**: Unity `6000.3.13f1` (URP `17.3.0`)
- **Language**: C# (397개 파일, 약 48,000줄)
- **Packages**:
  - `com.unity.inputsystem` `1.17.0`
  - `com.unity.localization` `1.5.13`
  - `com.unity.render-pipelines.universal` `17.3.0`
  - `com.unity.test-framework` `1.6.0`
- **Target Platform**: Windows x64 (`Direct3D 11`)

---

## 프로젝트 구조

```text
Josun/
├── Assets/_Project/
│   ├── Data/               # 스테이지·무기·패시브·해상전 ScriptableObject 데이터
│   ├── Localization/       # 한국어 / 영어 String Table
│   ├── Resources/          # 캐릭터/적 모션, UI, BGM/효과음, 국보 도트 이미지
│   ├── Scenes/             # Frontend_Prototype, Sandbox_Combat
│   ├── Scripts/
│   │   ├── Core/           # Content, Flow, Stats 공통 로직
│   │   ├── Editor/         # 콘텐츠·씬·밸런스·로컬라이제이션 빌더
│   │   ├── Gameplay/       # Combat, Enemies, Pickups, Player, Pooling, Progression, Stage, Weapons
│   │   ├── Meta/           # 계정 성장·도감·저장 서비스
│   │   └── UI/             # HUD, 강화 카드, 프론트엔드 UI
│   └── Tests/              # EditMode / PlayMode 자동화 테스트
├── ArtDirection/           # 아트·모션·UI 검수 메타데이터
├── Packages/               # Unity 패키지 매니페스트
├── ProjectSettings/        # Unity 프로젝트 설정
├── Tools/                  # 빌드·검증·오디오·데이터 정리 스크립트 (PowerShell / Python)
├── Joseon_GDD_v0.1.md                  # 초기 기획 문서 (GDD)
├── Joseon_Production_Design_v0.1.md    # 현재 제작 설계서
├── Joseon_Naval_Stage_Design_v0.1.md   # 한산도 해상전 제작 설계서
└── UNITY_SETUP.md                      # Unity 환경 설정 안내
```

> 용량이 큰 로컬 빌드 산출물(`Build/`), Unity 캐시(`Library/`, `Logs/`, `UserSettings/`), 원본 작업 파일(`SourceArt/`, `ArtTemplates/`), 자동 QA 캡처/영상(`Reports/`), 번들된 `ffmpeg` 바이너리(`Tools/AudioReviewDependencies/`)는 `.gitignore`로 제외되어 있습니다.

---

## 실행 방법

1. **Unity Hub**에서 Unity `6000.3.13f1`을 설치합니다.
2. 이 저장소를 클론한 뒤 Unity Hub에서 프로젝트 폴더를 엽니다.
3. 최초 임포트가 끝나면 `Assets/_Project/Scenes/Frontend_Prototype.unity` 씬을 열어 실행합니다.
4. 추가 설정 및 빌더 메뉴는 [UNITY_SETUP.md](UNITY_SETUP.md)를 참고하세요.

---

## 검증 현황 (로컬 QA 기준)

- **EditMode 회귀 테스트**: 1,245건 통과 (피해/성장 계산, 스테이지 데이터, 도감/마이그레이션, 진화 조건 등)
- **PlayMode 테스트**: 128건 통과 / 16건 스킵 (30개 전장 로드, 충돌/지형 재사용, 보스 패턴, 해상전, 일시정지, 저장 흐름 등)
- **Windows x64 비개발 빌드(RC02)** 기준 프레임 측정 (`1280×720`, Intel Core Ultra 7 155H / Intel Arc 내장 그래픽): 후반 전투 구간 P99 약 `3.46~3.65ms`
- 자동 테스트와 실제 플레이 검증은 별도로 관리하고 있으며, 초반 진입 스파이크·저사양 실기 최소 사양 확정·장시간 밸런스 플레이테스트가 후속 과제입니다.

---

## 참고 문서

- [현재 제작 설계서](Joseon_Production_Design_v0.1.md)
- [한산도 해상전 제작 설계서](Joseon_Naval_Stage_Design_v0.1.md)
- [초기 기획서 (GDD)](Joseon_GDD_v0.1.md)
- [Unity 환경 설정](UNITY_SETUP.md)

---

## 고지 사항

- 본 프로젝트는 캐릭터, 배경, 아이콘, 일부 도감 그림, 음악 제작에 생성형 AI 도구를 활용했습니다.
- 국보 도감의 일부 이미지는 국가유산청 등 공공자료를 참고해 도트로 재해석한 것으로 실물과 차이가 있을 수 있습니다.
- 역사적 사건, 인물, 무기, 해전 연출은 게임 플레이를 위해 각색된 요소가 포함되어 있습니다.
