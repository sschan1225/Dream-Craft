# Firebase 연결 계획 (아직 연결 안 함)

지금은 기기 안 파일(`dreamcraft_save.json`)에 저장해요. Firebase 앱 등록 후 이렇게 붙일 예정이에요.

1. Firebase 콘솔 > 프로젝트 "Dream-Craft" > 앱 추가
   - iOS: 번들 ID `com.dreamcraft.app` → `GoogleService-Info.plist` 다운로드
   - Android: 패키지 이름 `com.dreamcraft.app` → `google-services.json` 다운로드
   - 두 파일을 `Assets/` 폴더에 넣기 (비밀번호 같은 건 아니지만 공개 저장소엔 올리지 않기)
2. Firebase Unity SDK에서 Auth, Firestore 패키지 설치
3. `ISaveStore`를 구현한 `FirebaseSaveStore` 만들기 (`Assets/DreamCraft/Scripts/Platform/SaveStore.cs` 참고)
   - 로그인: 익명 로그인 → 나중에 Apple/Google 로그인 연결
   - 저장: `users/{uid}` 문서에 PlayerData JSON
4. 보상 조작 방지: 보상 지급은 나중에 Cloud Functions(서버)에서 검증하도록 옮기기
