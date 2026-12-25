# 한섭 DMU·TOP 공략을 유지하는 원본 전체 동기화

## 2026-12-25 동기화 기준

한섭 pressing7/BossmodReborn:Korean (d709655c)과 원본 FFXIV-CombatReborn/BossmodReborn:main (bcd3087a)을 병합한다. 이전 공통 조상은 3014155f이다.

| 구간 | 한섭 안내 | 설정 |
| --- | --- | --- |
| DMU P2 탑 | 1·2·3·8 / 4·5·6·7, 이전 문양과 외곽 교대, 4탑 고정, 8탑 양쪽 후보, 마지막 과거·미래 모두 상대 남쪽 2 | WTFDIG 끄기, P2 Forsaken = Korean (Kroxy-based). 원본 NA Kroxy, South Adjust, LPDU는 별도 선택 |
| DMU P2 트라인 | 첫 외곽 삼각형 3개의 방향으로 분류. MT 20 / OT 16 / 본대 18 | Korean guides 켜기. 원본의 A·1 기준과 탱커 원근이 다름 |
| DMU P3 | 카오스 MT·H2·M1·M2, 물·불 개인 범위, 직군별 손 위치, 상태와 피격 횟수에 따른 블랙홀 후보, 중앙→대각선 12 얼음 유도 | Korean guides 켜기. 탱 교대 및 탑 좌우는 별도 설정 |
| DMU P5 | 평타 쉐어 8, 오케스트라 11→7→남쪽 11, 탱커 10/19, 무속성 두 명은 중복 속성의 시계 방향 두 번째 활성 탑, 마지막 SW→NW→NE→SE→SW 11 | Korean guides 켜기. WTFDIG를 켜면 원본 배정이 우선 |
| TOP P1–3 | 전역 우선순위 H1 MT OT M1 M2 R1 R2 H2, 줄 15, 고정 북 판토 및 평타 산개, 동세네엑과 북쪽 쉐어 교대, 한섭 모니터 자리·방향 | Use NAUR 끄기. 저장된 개인 우선순위와 그룹 설정은 유지 |
| TOP P5 | 델타 바깥 교대 및 각인 해제 대기, 시그마 실제 탑 배열과 개인 원, 오메가 첫 속박·원거리 두 후보, 둘째 숫자 양끝 후보 | 시그마·오메가마다 WorldState의 징을 새로 추적. 이전 기믹에서 그대로 남은 징은 무시 |

공용 사건 감지와 공격 예측 시각은 원본을 따른다. DMU 한섭 계산은 KoreanPhase2/3/5.cs, TOP 모니터와 징은 KoreanMonitors.cs와 KoreanPlayerSigns.cs에 분리했다. 시그마는 처음부터 징을 수집하므로 레이저 컴포넌트가 아닌 전반 P5Sigma 활성 여부로 Hyper Pulse 8.8초/6.8초를 구분한다. 오메가 공격 시각은 차례 표시가 아니라 실제 원근거리 디버프 만료 시각을 쓴다.

## 다음 동기화

1. Korean과 **원본** main을 각각 가져온다. 포크의 main은 원본이 아니다.
2. 별도 브랜치에서 원본 전체를 병합한다. 한쪽 파일만 선택하면 설정·타임라인과 기믹 본문이 어긋날 수 있다.
3. 아래 회귀 검사와 PR의 Windows 빌드·ZIP 검사를 통과시킨 뒤 GitHub **Create a merge commit**으로 합친다. Squash/Rebase는 원본 조상 이력을 잃게 한다.
4. 실제 리플레이에서 징 변경과 해제, 물·불 테두리, 탑 교대, 레이저 전후반을 확인한 뒤 별도 수동 Publish로 배포한다.

~~~sh
git fetch origin Korean
git fetch upstream main
git switch -c sync/korean-next origin/Korean
git merge --no-ff upstream/main
python tools/dmu_regression/run.py
python tools/top_regression/run.py
~~~

두 검사는 Python 3.10 이상과 .NET 10 대상 SDK로 실제 설정·기믹 코드를 작은 호스트에 컴파일한다. 실게임 렌더링이나 실제 리플레이 파일 재생을 대신하지 않는다. PR 검사는 배포하지 않는다. 새 빌드의 필수 파일은 BossModRebornKR.dll/json, RebornMaterial.dll, RebornPresets.json이다.

## 이전 기록: 2026-12-01

2026-12-01 기준 원본 전체 업데이트를 병합했다. 공용 프레임워크, 다른 레이드 모듈, 자동 전투 및 의존성 변경도 포함한다. DMU의 한섭 공략과 한섭 전용 배포 설정을 유지한다.

- Korean 기준: `673c31e6e48dba0bd07bb17f06e737d8389539c8`
- 비교 공통 조상: `2087153c2be774e58e9aa724e9a41fd0c718d82c`
- 반영한 upstream 기준: `3014155f0cd118ad3ba30028bf768f142b5c2232`

## 유지한 한섭 동작

| 구간 | 유지 사항 |
| --- | --- |
| P2 Forsaken | 1·2·3·8탑/4·5·6·7탑 조 구분, 이전 문양 기록, 외곽 인원 교대, 4탑 고정 배정, 8탑 양쪽 후보 |
| P2 마지막 유도 | 과거·미래 모두 8탑 중간점에서 상대 남쪽 2 |
| P2 Trine | 첫 3개 외곽 삼각형의 배열로 분류, MT/OT/본대 거리 20/16/18 |
| P3 | 카오스 MT·H2·M1·M2, 한섭 크리스탈·Slap Happy·얼음 2회 자리, 피격 횟수 기반 줄 후보, 마지막 직선 회피 |
| P5 | 직군 쉐어 거리 8, Orchestra 개인 자리와 11→7→남쪽 11 이동, 탱커 10/19, 초기 무속성 2인과 시계방향 속성탑 배정 |
| P5 마지막 Forsaken | 실제 전조에 맞춰 SW→NW→NE→SE→SW, 거리 11, 마지막 쉐어 후 안내 종료 |

`P2Forsaken`의 기존 저장값 0=Meow, 1=Meow 마커, 2=Kroxy/한섭을 보존했다. 원본의 새 `None`은 3이다. UI의 Kroxy 항목은 `Korean (Kroxy-based)`로 표시한다. 기존 P1 표시 옵션의 기본값도 보존한다.

원본의 새 해외 공략 안내 중 한섭 배정과 충돌하는 P2 Trine, P3 크리스탈/줄, P5 자리 선택기는 가져오지 않았다. 실제 시전·공격 감지 개선은 별도로 통합했다. P3 Stomp-a-Mole 설정은 탑 좌우 배정에만 적용하며, 기본값은 기존 좌우 조와 같다.

## 함께 반영한 원본 개선

- P1 기믹별 타임라인·유도·공격 범위 및 설정 개선.
- P2 타워 중간점 저장을 화면 그리기 대신 Update에서 수행, Trine 진행 조건 및 중복 상태 ID 수정.
- P3 Thunder III 탱크버스터 시전 ID 수정, Limit Cut 징/구슬 이벤트 순서 보완, 실제 상태 기반 Firewall, 넉백 활성 시각 수정.
- P4 공격·문구 안내 개선.
- P5 두 탱커 공격 완료까지 대기, 속성탑 종료 시 컴포넌트 해제, 마지막 쉐어 4회와 전멸기 타임라인, 장판 해제 이벤트.
- 한섭 설치 ZIP에도 원본이 포함하는 `RebornMaterial.dll`을 필수로 포함하여 런타임 의존성 누락을 방지한다.
- DMU의 근접 대상 선택은 동일 거리에 파티 순서가 유지되는 안정 정렬을 사용한다. 공용 프레임워크 및 다른 모듈은 원본 전체 변경을 그대로 포함한다.
