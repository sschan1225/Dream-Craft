# Dream Craft

자는 동안 폰을 잠그면 재료를 받고, 그 재료로 아이템을 만들어 나만의 3D 숲을 꾸미는 수면 앱.

## 열어보기
1. GitHub Desktop으로 이 저장소를 받기 (브랜치 선택)
2. Unity Hub > Add > Add project from disk > 이 폴더 선택 → Unity 6 로 열기
3. 처음 열면 자동으로 `Assets/Scenes/Main.unity` 가 만들어져요
4. 위쪽 ▶ (Play) 버튼으로 실행. Game 창 해상도를 세로(예: 1080x1920)로 두면 폰처럼 보여요

## 베타 규칙
- 정해둔 시각이 되면 자동 잠금 (중간에 앱을 켜도 남은 시간만큼 잠금)
- 최소 잠금 5시간, 최대 12시간
- 끝까지 지켜야 재료 지급 (실제 잠금 5시간 이상), 포기하면 그날은 없음
- 보상은 "보상 받기" 버튼으로, 하루 최대 1번
- 잠금 중 허용 앱: 전화, 문자, 알람

## 폴더
- `Assets/DreamCraft/Scripts/Core` : 수면/보상/제작 규칙 (Unity 없이 테스트 가능)
- `Assets/DreamCraft/Scripts/Game|UI|World|Platform` : 앱, 화면, 3D 숲, 잠금/저장
- `NativePlugins` : iOS/Android 진짜 잠금 코드 초안 (아직 미사용)
- `Tools/LogicTests` : 규칙 자동 테스트 (`dotnet run --project Tools/LogicTests`)
- `Docs` : Firebase 연결 계획

## 사용한 무료 에셋
- Kenney Nature Kit (CC0) – 버섯, 통나무, 꽃 (`Assets/DreamCraft/Resources/Models`, `Decor`)
- KayKit Forest Nature Pack by Kay Lousberg (CC0, www.kaylousberg.com) – 나무, 덤불, 바위, 풀 (`Resources/KayKit`, `Decor`, `Models`)
- 주아체 Jua (SIL OFL) – `Assets/DreamCraft/Resources/Fonts`
- 프리텐다드 Pretendard (SIL OFL) – `Assets/DreamCraft/Resources/Fonts`
