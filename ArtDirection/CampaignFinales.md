# 챕터 마지막 전장 편집

스테이지 선택창, 전투 진입, 클리어 화면에 쓰이는 전장 이야기는 `Assets/_Project/Resources/Presentation/CampaignStories.json`에서 수정한다. `id`는 기존 저장 데이터에 연결되므로 유지한다.

| 항목 | 게임에서 보이는 곳 |
| --- | --- |
| `arrival`, `arrivalEn` | 선택창의 현장 묘사, 전투 시작 안내 |
| `aftermath`, `aftermathEn` | 클리어 후의 짧은 장면 |
| `bossHint`, `bossHintEn` | 챕터 마지막 지휘관 등장 때 표시하는 공격 예고 |
| `bossPattern`, `bossPatternEn` | 공격 예고의 제목 |

짧은 장면과 지휘관은 전투를 위한 창작이다. 장별 실제 사건의 도입·후일담과 출처는 `CampaignStageCatalog.cs`에 있고, 게임에서 번역을 표시할 때는 `Prototype UI_ko`와 `Prototype UI_en` 테이블을 사용한다.

## 전장 배치

Project 창의 `Assets/_Project/Data/Prototype`에서 아래 환경 에셋을 선택한다.

| 전장 | 환경 에셋 | 이번 배치에서 눈에 띄는 지점 |
| --- | --- | --- |
| 1-5 개경 성문 | `Environment_06` | 수레 자국이 성문 앞에서 갈라지고 서쪽 망루로 이어진다. |
| 2-5 정변의 궁문 | `Environment_11` | 판석을 깐 월대와 양옆 행랑 사이에 통로가 있다. |
| 3-5 새벽의 궁문 | `Environment_16` | 젖은 돌길과 등불이 비스듬히 문루로 이어진다. |
| 4-5 한산도 해상전 | `Environment_21` | 반복 해역의 북서쪽 소나무섬이 좁은 수로를 알아보는 기준이 된다. |
| 5-5 철수로의 격전 | `Environment_26` | 그을린 창고 앞에서 수레길이 갈라진다. |
| 6-5 산성 포위 | `Environment_31` | 다져진 눈길이 동북쪽 치성으로 굽는다. |

`Ground Painting`은 육상 결전 맵의 바닥 그림이다. 값을 비우고 `Surface Placements`에 길과 바닥 재질을 배치할 수도 있다. 그림 속 길은 지형 표현이며, 실제 통행 가능 여부는 `Obstacle Placements`에서 결정한다.

`Obstacle Placements`의 `Center`와 `Size`를 편집하면 이동 경로·충돌·적 생성에 같은 발판이 반영된다. `Landmark`에 스프라이트를 지정하면 밑변이 발판 남쪽 경계에 맞춰진다. 장식과 등불은 `Scenery Placements`에서 옮긴다.

## 지휘관과 검수

전장 에셋의 `Wave`에서 중간 지휘관과 최종 지휘관 정의를 따라갈 수 있다. 육상 지휘관의 `Animation Resource`는 진영과 무기에 맞는 걷기·공격 시트를 가리킨다. 해상 지휘선은 선박 렌더러를 사용한다. 공격 패턴을 바꿀 때는 같은 전장의 `bossHint` 두 언어판도 함께 확인한다.

`CampaignCommanders.png`의 윗줄은 1~3장, 아랫줄은 4~6장 지휘관이다. 전장 전체 배치는 `Reports/Campaign_Finale_Preview.png`에서 같은 순서로 볼 수 있다.
