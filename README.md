# I Want to Become a Hero

카드를 눌러 이동하고, 몬스터를 처치하며 영웅으로 성장하는 **3x4 카드 택틱스** 게임입니다.

---

## 📅 개발 일지

<details>
<summary><b>Day 1</b> · 카드 보드 기본</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day1.gif" alt="Day 1 트레일러" width="320">

**🎨 비주얼**
- 플레이어·몬스터·카드 스프라이트
- 체력·공격 아이콘
- 팝 이펙트
- 꾸불림체 폰트

**⚙️ 기능**
- CSV 데이터 로딩
- 카드 이동·생성·제거
- 반응형 배치
- 카드 생성 확률 보정

</details>

<details>
<summary><b>Day 2</b> · 무기와 손 UI</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day2.gif" alt="Day 2 트레일러" width="320">

**🎨 비주얼**
- Resurrect 64 팔레트 통일
- 피격 표정
- 무기·장비 카드
- 손 UI

**⚙️ 기능**
- 공격·피격 애니메이션
- 무기 장착·공격·파괴
- 카드별 상호작용 구조

</details>

<details>
<summary><b>Day 3</b> · 방패, 경험치, 상자</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day3.gif" alt="Day 3 트레일러" width="320">

**🎨 비주얼**
- 오른손(방패) UI
- 경험치 바 (물결·젬 흡수)
- 커지며 떠오르는 팝업

**⚙️ 기능**
- 방패
- 경험치·레벨업
- 상자 (그 자리에 새 카드)
- 반응형 매니저

</details>

<details>
<summary><b>Day 4</b> · 포션, 버프, 수리</summary>

<table>
  <tr>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day4.gif" alt="Day 4 트레일러" width="320"></td>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day4-1.gif" alt="Day 4 트레일러 2" width="320"></td>
  </tr>
</table>

**🎨 비주얼**
- 아이템 카드
- 포션·모루·망치
- 버프 UI
- 회복 연출

**⚙️ 기능**
- 포션 4종 (즉시·지속 × 회복·독)
- 지속 효과
- 수리 아이템

</details>

<details>
<summary><b>Day 5</b> · 강화, 트랩, 턴</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day5.gif" alt="Day 5 트레일러" width="320">

**🎨 비주얼**
- 트랩 카드
- 황금 모루·망치
- 곰 덫·가시·화살 발사기·시한폭탄
- 화살

**⚙️ 기능**
- 확률 강화 (실패 시 파괴)
- 턴 시스템
- 트랩 3종 (턴제·회전·타이머)
- 모든 카드 피격

</details>

<details>
<summary><b>Day 6</b> · 코인, NPC, 첫 보스</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day6.gif" alt="Day 6 트레일러" width="320">

**🎨 비주얼**
- 코인·NPC·보스 카드
- 노란·빨간 코인과 보따리
- 코인 가방 UI
- 말풍선
- 인사 담당·면접관 골렘·질문 카드

**⚙️ 기능**
- 몬스터 처치 시 코인 카드
  - 한 줄이 노란 코인이면 빨간 코인 (×2)
  - 코인 가방으로 날아가는 연출
- 무적 NPC, 말풍선 대사
- 첫 보스 흐름: 인사 담당 → 면접관 골렘 (쿨타임 스킬: 질문 카드) → 시험 결과

</details>

<details>
<summary><b>Day 7</b> · 승진 시험, 색 팔레트</summary>

<table>
  <tr>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day7.gif" alt="Day 7 트레일러" width="320"></td>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day7_1.gif" alt="Day 7 트레일러 2" width="320"></td>
  </tr>
</table>

**🎨 비주얼**
- 사원 스프라이트
- 합격·불합격 도장 연출 (줌인·쾅·화면 흔들림·연기)
- 경험치 바 승진 확률 탭

**⚙️ 기능**
- 직급 (인턴 → 사원)과 승진 확률
- 합격 시 승진 + 체력 회복
- 보스 처치 시 질문 카드 정리
- 무기 피격 시 공격력 감소
- 색 팔레트 (`GameColors`) 통합

</details>

<details>
<summary><b>Day 8</b> · 게임 오버, 선택지 NPC</summary>

<table>
  <tr>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day8.gif" alt="Day 8 트레일러" width="320"></td>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day8_1.gif" alt="Day 8 트레일러 2" width="320"></td>
  </tr>
</table>

**🎨 비주얼**
- 게임 오버 연출 (줌인·흑백·퇴사 도장·퇴사 박스 들고 퇴장)
- 인사기록카드 패널
- NPC 3종 (탕비실 요정·청소부 슬라임·금꺼비 과장)
- O / X 선택 말풍선
- 오버 체력 (연두색 숫자)

**⚙️ 기능**
- 한 판 기록 집계 (근무 일수·처치 수·모은 코인·승진 횟수)
- 사망 원인별 퇴사 사유
- 재입사
- 선택지 NPC 공통 구조
  - 수제 커피 (회복·피해·오버 체력)
  - 필드 카드 교체
  - 코인 투자 (20% 확률로 두 배)

</details>

<details>
<summary><b>Day 9</b> · 스펙업(퍽트리)</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day9.gif" alt="Day 9 트레일러" width="320">

**🎨 비주얼**
- 스펙업 화면
  - 퍽 노드 3종 (일반·특별·대표)
  - 분기 아이콘 6종
  - 가운데 직급 배지
  - 연결선 (보유 실선·미보유 점선)
- 노트 상단바 (구인하기·통장 코인)와 분기 탭 하단바
- 노트가 올라오는 퍽 설명 팝업 (형광펜 효과·취득 체크)

**⚙️ 기능**
- `PerkManager` (통장·보유 퍽·효과·저장)
- 분기 6종
  - 처세술: 승진 확률
  - 재테크: 코인
  - 헬스: 최대 체력
  - 자격증: 장비 해금
  - 야근: 경험치
  - 인맥: NPC 확률
- CSV로 퍽 자동 배치
- 드래그·확대 이동
  - 선행 퍽을 사야 다음 퍽이 보이고 드래그 범위도 넓어짐
  - 돈이 모자라면 자물쇠 표시
- 한 판에 모은 코인을 통장에 입금
- 트랩·아이템 데이터를 종류별 CSV로 분리

</details>

<details>
<summary><b>Day 10</b> · 진급 시험, 퇴사 기록부</summary>

<table>
  <tr>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day10.gif" alt="Day 10 트레일러" width="320"></td>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day10_1.gif" alt="Day 10 트레일러 2" width="320"></td>
  </tr>
</table>

**🎨 비주얼**
- 별 아이콘 대신 사원증 (직급별 밴드 색·승진 팝·엔딩 보너스 뱃지)
- 게임 오버 순서 변경 (순직 도장 → 카드와 도장이 함께 흑백)
- 인사기록카드 퇴직금 칸
- 새 엔딩 영수증
- 퇴사 기록부 패널 (분류 탭·수집 요약·엔딩 카드)
- 퇴직 증명서

**⚙️ 기능**
- 레벨을 없애고 직급 (`Rank`)으로 통일
  - 경험치 바가 가득 차면 고정된 채 진급 시험
  - 직급별 필요 경험치·밴드 색·퇴직금은 Player.txt
  - 보스는 경험치 없음
- 퇴직금 입금 후 퍽트리로 이동
- `EndingManager` (엔딩 수집·저장·승진 확률 보너스)
  - 순직: 사망 원인 + 마지막으로 피해를 준 카드로 판정
  - 퇴사·특수: 횟수 조건
  - 보안 등급 (일반·대외비·극비)
  - Endings.csv로 엔딩 관리

</details>

<details>
<summary><b>Day 11</b> · 진급 엘리베이터, 던전</summary>

<table>
  <tr>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day11.gif" alt="Day 11 트레일러" width="320"></td>
    <td><img src="I%20want%20to%20become%20a%20hero/Trailer/Day11_1.gif" alt="Day 11 트레일러 2" width="320"></td>
  </tr>
</table>

**🎨 비주얼**
- 진급 합격 시 플레이어 카드가 엘리베이터로 변신
  - 문 닫힘·층 표시판·층마다 덜컹과 깜빡임
  - 판이 층마다 흘러가고 사이 층은 카드 실루엣으로 지나감
  - 새 층 카드는 실루엣으로 도착했다가 문이 열리며 드러남
  - 내려갈수록 바탕색이 던전 색으로 바뀜
- 퇴사 기록부 엔딩 카드 아이콘 / 퇴직 증명서 초상화 분리

**⚙️ 기능**
- 직급마다 던전 (Dungeons.txt: 이름·바탕색·층 번호)
- 진급하면 이전 던전 층에서 다음 던전 층까지 층 표시를 자동 생성 (오르내리기 모두 지원)
- 도착하면 판 전체를 새로 뽑음
- 감독관 축하 대사 뒤 엘리베이터 출발
- 엘리베이터 연출을 `ElevatorRide`로 분리, 사이 층 실루엣은 `ElevatorShaft`에서 재사용

</details>

<details>
<summary><b>Day 12</b> · 지하 창고, 안개, 파쇄기 보스</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day12.gif" alt="Day 12 트레일러" width="320">

**🎨 비주얼**
- 지하 창고 몬스터 3종 (먼지 뭉치·해골·쥐)
- 보스 파쇄기
- 안개
  - 십자 레이어 5장을 겹쳐 플레이어 칸과 상하좌우만 맑고, 멀어질수록 어두워짐
  - 레이어별 투명도, 따로 일렁임, 플레이어 칸을 부드럽게 따라감
  - 안개 색 = 던전 바탕색
  - 안개가 깔린 동안 보스 카드만 안개 위로
- 캐릭터 카드는 처음 생성될 때 플레이어 쪽을 바라봄

**⚙️ 기능**
- `FogOfWar` (시야 배율 0~3배)
- 파쇄기 스킬
  - 안개를 몇 턴 뿌림
  - 자기 상하좌우 카드를 무작위 새 카드로 파쇄
  - 쓰러지면 안개 걷힘
- 보스 데이터를 Bosses.csv로 (이름·체력·쿨타임·대사·스킬 수치, 보스별 인사담당 안내 대사)
- 던전마다 진급 시험 보스 지정
- 직급별 기본 승진 확률 (승진하면 NPC 보너스 초기화)
- 직급별 재시험 기회
  - 인턴 2회·사원 3회
  - 다 떨어지면 권고사직 엔딩으로 게임 오버
- 엔딩 판정을 탭 + 원인으로 일반화
- 피격 연출 정리 (`isCharacter`)
- Player·Dungeons 표를 csv로 바꿔 자동 불러오기

</details>

<details>
<summary><b>Day 13</b> · 구직 화면, 일간 용사일보</summary>

<img src="I%20want%20to%20become%20a%20hero/Trailer/Day13.gif" alt="Day 13 트레일러" width="320">

**🎨 비주얼**
- 책상 위에 신문 3장이 겹친 `일간 용사일보`
  - 호수·던전력 날짜·가격
  - 구인란: 큰 공고 1개 + 작은 공고 2개, 회사 로고 3종
  - 사진·캡션이 있는 기사
- 공고를 누르면 펜으로 동그라미 (큰 공고는 세로, 작은 공고는 가로 펜 자국)
- 비스듬히 내려찍는 도장
  - 지원 = 빨강 / 자격 미달 = 회색
  - 찍을 때 종이가 흔들림
- 다음 호 보기: 맨 위 신문이 오른쪽으로 날아갔다가 맨 아래로 돌아감
- 아래 가운데 지갑: 돈을 쓰면 코인이 튀어나와 화면 아래로 떨어짐 (풀링)

**⚙️ 기능**
- 공고 무작위 생성
  - 회사·연봉 배율·모집 직급·복지·지원 자격
  - Companies·Welfares·Requirements·Headlines·Articles CSV
- 복지 (장비 지급·포션·입사지원금)가 인게임 시작 시 적용
- 지원 자격 (못 채우면 빨간 글씨)
  - 경력 = 누적 근무 일수
  - 직급 = 최고 직급
  - 자격증 = 보유 퍽 수
  - 퇴직증명서 = 모은 엔딩 수
- 한 호에 최소 1개는 지원 가능한 공고 보장
- 다음 호 보기마다 하루가 지나고 가격이 오름 (1 → 5 → 10 → 20코인)
- 통장·누적 근무 일수·최고 직급을 `GameManager` (game.json)로 옮김
- 엔딩 기록과 용사 이름 정리 (이름은 "용사"로 고정)
- 퇴사 기록부 → 퇴직증명서로 이름 통일

</details>
