# Joseon — 실행·검증 안내

기준일: 2026-10-19. 현재 규칙은 `Joseon_Production_Design_v0.1.md`를 따른다. 수치가 다른 과거 작업 기록은 `Reports/Archive/UNITY_SETUP_before_20261019.md`에 그대로 보존했다. 이 파일은 현재 실행법만 정리한다.

## 실행

Windows 실행 파일은 `C:\josun\Build\Windows\JoseonPrototype.exe`다. 이전 실행 중인 게임을 종료하고 다시 시작한다. 실행 파일만 복사하지 말고 `Build\Windows` 폴더 전체를 함께 유지한다. EXE는 Unity의 공통 실행기이므로 최신 여부는 `_Data\Managed\Joseon.Gameplay.dll`, 리소스와 빌드 성공 로그로 확인한다.

에디터에서는 Unity Hub에서 기존 프로젝트 `C:\josun`을 추가하고 **6000.3.13f1**로 연다. `Assets/_Project/Scenes/Frontend_Prototype.unity`를 열고 Play를 누른 뒤 Game 창을 클릭한다. 게임 실행 시 Unity 계정 로그인은 매번 필요하지 않지만 에디터의 유효 라이선스는 유지해야 한다.

고정 환경은 Windows x86-64, Unity 6000.3.13f1, Input System 1.17.0, Localization 1.5.13, Test Framework 1.6.0이다. 버전은 `ProjectSettings/ProjectVersion.txt`와 `Packages/manifest.json`에서 확인한다. 현재 렌더링은 Built-in unlit sprite 방식이며 URP 패키지가 설치됐다는 이유만으로 URP 프로젝트라고 보지 않는다. Active Input Handling은 Both다. 패키지/렌더 파이프라인 변경은 별도 작업이다.

## 조작과 빠른 확인 순서

이동은 방향키/WASD/게임패드 스틱, 공격은 자동이다. Esc/P로 일시정지하고 레벨업은 마우스, 숫자키 또는 방향 선택 후 Enter로 고른다. 종료 버튼은 메뉴와 전투/일시정지 화면에서 사용할 수 있다. 전투 중 종료 확정은 현재 판을 정산하며 이어하기를 만들지 않는다.

1. 메인 화면 왼쪽의 `훈련장`에서 캐릭터와 육상/해상 모드를 고른다. 시작 경험치의 연속 선택으로 장비를 구성한다. 테스트 모드의 획득은 계정 무기 도감에 누적하지 않는다.
2. 1-1에서 네 방향 이동→벽 앞 정지→적 추격→공격 예고/타격→일시정지를 본다. 새 적 보행은 실제 이동 거리를 따르고 공격 중에는 공격 시트가 우선한다.
3. 각 무기의 소리, 피격 소리, 폭발·화염·보라색 마늘 장판 구분을 듣고 본다. 음량 0%와 효과 줄이기도 확인한다. 제공 BGM은 유지됐고 새 효과음은 녹음이 아닌 합성음이다.
4. 진화는 조건을 갖춘 다음 별도 카드로 선택한다. 처음 한 번 보장 후에는 무작위다. 일반 보유 장비는 가중치 1.5배이며 첫 칸 고정이 아니다. 상자는 진화를 제시하지 않는다.
5. 위화도는 명나라 추격 120초 뒤 명나라 병력/공격이 사라지고 고려 군사 100명 처치로 바뀐다. 미니맵의 M/B는 모든 스테이지에서 보스를 안내한다.
6. 4-5 해상전은 해상 패시브 5종 모두 Lv3 → 개조 선택 → 거북선·용머리 화염 Lv1을 확인한다. 불은 근접 적이 없어도 주기적으로 입에서 나오며 모든 배의 노는 보이지 않는다.
7. 정상 전투에서 새 무기를 얻은 뒤 도감 진행과 재시작 후 저장을 확인한다. 기본 4무기는 캐릭터 해금 때 등록, 나머지는 서로 다른 전투의 최초 획득/진화 5회다. 같은 판 강화는 집계하지 않는다.

이는 사용자 수동 QA 목록이다. 자동 검증이나 미리보기만으로 통과 처리하지 않는다. 2026-10-19 일반 난이도 1차에서는 **1-1 초반 기본 보병을 환도 한 번·궁수의 기본 화살 한 발로 처치**하도록 육상 29개 캠페인의 체력 곡선만 조정했다. 특수 병력·후반은 더 버티며 무기 피해·스폰·경험치·보스·해상전은 유지했다. 세부 수치와 자동 검증은 `Reports/Standard_Balance_Validation_20261019.json`을 확인한다.

## 자동 테스트·빌드

2026-10-19 선택 카드 품질 개정: 무기는 이름→수치 변화→추천: 패시브 이름만, 패시브는 이름→자체 보너스의 선택 전→후 수치만 표시한다. 설명문과 레시피 문장을 붙이지 않는다. 수치는 아이템 자체 기준이며 계정 합산 최종 스탯으로 해석하지 않는다. `Tools/Verify-ChoicePresentationPolish.ps1`은 새 조총 UI 2종 임포트→전체 EditMode/PlayMode→선택 화면의 통제된 native 캡처→Windows 빌드를 순서대로 검사한다. `ChoicePresentationPolishBuilder`는 게임플레이 데이터/씬을 재생성하지 않는다. 상세 결과는 `Reports/Choice_Polish_Validation_20261019.json`, 문구 목록과 음악 배치는 `Reports/Choice_Presentation_Snapshot_20261019.json`을 따른다. 캡처 검사를 통과해도 직접 조작이나 전체 스테이지 완주가 승인된 것은 아니다.

Unity Test Runner에서 모든 EditMode와 PlayMode를 실행한다. 배치 실행 예시는 다음과 같다. 프로젝트를 같은 에디터 인스턴스에서 중복 실행하지 않는다. PlayMode 배치 테스트에는 `-quit`을 붙이지 않는다.

```powershell
& 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe' -batchmode -projectPath C:\josun -runTests -testPlatform EditMode -testResults C:\josun\Reports\Motion_Sound_EditMode_Final.xml -logFile C:\josun\Reports\Motion_Sound_EditMode_Final.log
& 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe' -batchmode -projectPath C:\josun -runTests -testPlatform PlayMode -testResults C:\josun\Reports\Motion_Sound_PlayMode_Final.xml -logFile C:\josun\Reports\Motion_Sound_PlayMode_Final.log
& 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe' -batchmode -quit -projectPath C:\josun -executeMethod Joseon.Editor.MotionSoundPolishBuilder.BuildFromCommandLine -logFile C:\josun\Reports\Motion_Sound_Windows_Build.log
```

이번에 추가한 적 보행만 재임포트하고 렌더링하려면 `Joseon.Editor.MotionSoundPolishBuilder.ApplyFromCommandLine`을 사용한다. 이는 새 보행 20장·기존 적 모션 템플릿 8개만 갱신한다. 일반 스테이지나 무기 데이터를 재생성하지 않는다. 과거 전체 씬/캠페인 생성기를 현재 자산 위에 무심코 실행하면 안 된다.

최근 결과와 미실시 항목은 `Reports/Motion_Sound_Validation_20261019.json`을 본다. 배치 환경에서 실제 OS 입력이 필요한 UI 검사가 건너뛰어지면 누락을 명시하고 직접 확인한다. 모든 테스트는 격리된 임시 저장을 사용해야 한다.

일반 체력 곡선만 다시 적용하려면 `Joseon.Editor.StandardCampaignBalanceBuilder.ApplyFromCommandLine`을 사용한다. `Tools/Verify-StandardCampaignBalance.ps1`은 좁은 적용→전체 EditMode→전체 PlayMode→Windows 빌드를 순차 실행하고 실패 시 중단한다. 이번 검증 파일명은 `Reports/Standard_Balance_EditMode_Final.xml`, `Reports/Standard_Balance_PlayMode_Final.xml`, `Reports/Standard_Balance_Windows_Build.log`다. 이전 모션·사운드 검증 기록을 덮어쓰지 않는다.

## 저장·문제 보고

기본 저장/로그 폴더는 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\josun`이다. `profile-v1.json`은 파일명이며 현재 내부 스키마는 11이다. 이름을 이유로 저장을 삭제하지 않는다. 저장 실패는 결과/보상 화면에서 재시도하고 기존 백업 복구 경로를 유지한다.

문제 보고에는 캐릭터·스테이지·발생 시간·장비 레벨·캡처와 `Player.log`를 첨부한다. 후반 성능은 같은 폴더의 `last-run-metrics.json`도 확인한다. 사용자의 실제 저장, 원본 제공 이미지/음원은 테스트 준비나 새 빌드 때문에 초기화하지 않는다.

실제 키보드/게임패드 포커스, 모션 자연스러움, 스피커/헤드폰 음량, 후반 밀도에서의 가독성, 장시간 성능과 전 스테이지 완주는 별도 검증 대상이다. 현재 빌드는 개발용 프로토타입이며 최종 출시 승인을 뜻하지 않는다.
