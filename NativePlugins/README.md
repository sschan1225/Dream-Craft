# 진짜 폰 잠금 네이티브 코드 (초안, 아직 사용 안 함)

지금 베타는 **앱 안 잠금 화면**(SimulatedLockService)으로 동작해요.
이 폴더는 다음 단계에서 붙일 **시스템 수준 잠금** 코드 초안입니다.
`Assets` 밖에 있어서 Unity가 빌드에 넣지 않아요 (지금 빌드가 깨질 일 없음).

## 켜는 방법 (다음 단계)
1. 파일을 Unity 폴더로 옮기기
   - Android: `Android/` 내용을 `Assets/Plugins/Android/DreamCraftLock.androidlib/` 로
   - iOS: `iOS/DreamCraftLock.swift` 를 `Assets/Plugins/iOS/` 로
2. Unity → Project Settings → Player → Scripting Define Symbols 에 `DREAMCRAFT_NATIVE_LOCK` 추가
3. 실제 기기에서 테스트

## Android (오버레이 방식)
- 권한: 다른 앱 위에 표시(SYSTEM_ALERT_WINDOW), 사용 정보 접근(PACKAGE_USAGE_STATS), 포그라운드 서비스
- 잠금 중 화면 전체를 덮고, 전화/문자/알람 앱만 열 수 있게 해요.
- 1초마다 맨 앞 앱을 확인해서 허용되지 않은 앱이면 잠금 화면을 다시 띄워요.

## iOS (Screen Time API)
- **유료 Apple Developer 계정(연 129,000원 정도) + Family Controls 권한 신청**이 필요해요.
- 커스텀 잠금 화면(Shield)과 "앱이 꺼져 있어도 시간 되면 자동 잠금"은
  Xcode에서 앱 확장(DeviceActivityMonitor, ShieldConfiguration)을 따로 추가해야 해요.
- 이 초안은 앱이 실행 중일 때 잠금을 걸고 푸는 부분만 들어 있어요.
