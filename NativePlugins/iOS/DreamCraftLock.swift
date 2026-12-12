// Dream Craft - iOS Screen Time 잠금 (초안)
// 필요: 유료 Apple Developer 계정, Family Controls 권한(entitlement), iOS 16+
// Unity C#(IOSScreenTimeLockService)에서 DreamCraftLock_Start / DreamCraftLock_Stop 호출.

import Foundation
import FamilyControls
import ManagedSettings
import DeviceActivity

@available(iOS 16.0, *)
final class DreamCraftLockManager {
    static let shared = DreamCraftLockManager()
    private let store = ManagedSettingsStore(named: .init("dreamcraft.sleep"))

    func start(until end: Date) {
        Task {
            do {
                try await AuthorizationCenter.shared.requestAuthorization(for: .individual)
            } catch {
                NSLog("[DreamCraft] Screen Time 권한 거부: \(error)")
                return
            }
            // 모든 앱 카테고리를 막음. 전화는 iOS가 항상 허용.
            // 문자/시계는 FamilyActivityPicker로 사용자가 고른 토큰을 except에 넣어야 해요 (다음 단계).
            store.shield.applicationCategories = .all(except: Set())
            scheduleEnd(end)
        }
    }

    func stop() {
        store.clearAllSettings()
        DeviceActivityCenter().stopMonitoring([.init("dreamcraft.sleep")])
    }

    /// 앱이 꺼져 있어도 끝나는 시각에 풀리게 하려면 DeviceActivityMonitor 확장이 intervalDidEnd에서 clearAllSettings 해야 해요.
    private func scheduleEnd(_ end: Date) {
        let cal = Calendar.current
        let now = Date()
        let schedule = DeviceActivitySchedule(
            intervalStart: cal.dateComponents([.hour, .minute, .second], from: now),
            intervalEnd: cal.dateComponents([.hour, .minute, .second], from: end),
            repeats: false)
        try? DeviceActivityCenter().startMonitoring(.init("dreamcraft.sleep"), during: schedule)
    }
}

@_cdecl("DreamCraftLock_Start")
public func DreamCraftLock_Start(_ endUnixSeconds: Double) {
    if #available(iOS 16.0, *) {
        DreamCraftLockManager.shared.start(until: Date(timeIntervalSince1970: endUnixSeconds))
    }
}

@_cdecl("DreamCraftLock_Stop")
public func DreamCraftLock_Stop() {
    if #available(iOS 16.0, *) {
        DreamCraftLockManager.shared.stop()
    }
}
