using System;
using DreamCraft.Core;
using DreamCraft.Platform;
using DreamCraft.UI;
using DreamCraft.World;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DreamCraft.Game
{
    /// <summary>
    /// 앱의 중심. 씬에 아무것도 없어도 자동으로 만들어져요 (Bootstrap).
    /// 저장 데이터, 수면 규칙(SleepController), 잠금 서비스, 3D 월드, UI를 연결합니다.
    /// </summary>
    public class DreamCraftApp : MonoBehaviour
    {
        public static DreamCraftApp Instance { get; private set; }

        public PlayerData Data { get; private set; }
        public SleepController Sleep { get; private set; }
        public ILockService Lock { get; private set; }
        public ForestWorldView World { get; private set; }

        /// <summary>데이터가 바뀌면 UI가 다시 그려지도록 알림</summary>
        public event Action Changed;
        /// <summary>짧은 안내 메시지(토스트)</summary>
        public event Action<string> Toast;

        private ISaveStore _store;
        private float _tickTimer;
        private AppUI _ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<DreamCraftApp>() != null) return;
            new GameObject("DreamCraftApp").AddComponent<DreamCraftApp>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;

            _store = new LocalFileSaveStore();
            Data = _store.Load() ?? PlayerData.CreateNew(GameClock.Now);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GameClock.DebugOffset = TimeSpan.FromTicks(Data.debugOffsetTicks); // 테스트로 감은 시간 이어가기
#endif
            Sleep = new SleepController(Data);
            Lock = LockServiceFactory.Create();
            ApplySettings();

            var cam = SetupSceneBasics();
            World = new GameObject("ForestWorld").AddComponent<ForestWorldView>();
            World.Init(Data, ThemeIds.Forest, cam);
            World.OnChanged = () => { Save(); NotifyChanged(); };
            World.OnMessage = ShowToast;
            World.OnSelectionChanged = NotifyChanged;

            _ui = gameObject.AddComponent<AppUI>();
            _ui.Init(this);

            // 앱이 꺼져 있던 사이 잠금이 진행 중이었다면 잠금 서비스를 다시 켬
            if (Sleep.State == SleepState.Locked) Lock.BeginLock(Sleep.LockEnd);
            TickNow();
            GiveStarterIfNeeded();
        }

        private static Camera SetupSceneBasics()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            // 하늘색/별/달빛은 NightSky에서 설정

            if (FindFirstObjectByType<Light>() == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.1f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            return cam;
        }

        private void Update()
        {
            _tickTimer += Time.unscaledDeltaTime;
            if (_tickTimer >= 1f) TickNow();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
            else TickNow(); // 앱으로 돌아오면 바로 상태 확인
        }

        private void OnApplicationQuit() => Save();

        private void TickNow()
        {
            _tickTimer = 0f;
            var ev = Sleep.Tick(GameClock.Now);
            switch (ev)
            {
                case SleepController.TickEvent.LockStarted:
                    Lock.BeginLock(Sleep.LockEnd);
                    World.Rebuild(); // 놀러 온 동물은 돌아가요
                    Save(); NotifyChanged();
                    break;
                case SleepController.TickEvent.LockCancelled:
                    Lock.EndLock();
                    ShowToast("시계가 바뀌어서 이번 잠금은 취소됐어요");
                    Save(); NotifyChanged();
                    break;
                case SleepController.TickEvent.LockCompleted:
                    Lock.EndLock();
                    ShowToast(Sleep.HasPendingReward ? "잘 잤어요! 보상을 받아보세요" : "잠금 완료! (오늘 보상은 이미 받았어요)");
                    if (!string.IsNullOrEmpty(Data.visitorItemId)) { Data.visitorX = Data.visitorZ = 0; World.Rebuild(); }
                    Save(); NotifyChanged();
                    break;
            }
        }

        // ---- UI에서 부르는 동작들 ----

        public IPurchaseService Purchases { get; } = PurchaseServices.Create();

        public bool TrySetSchedule(SleepSchedule s)
        {
            if (!Sleep.TrySetSchedule(s, out var err)) { ShowToast(err); return false; }
            Save(); NotifyChanged();
            ShowToast($"저장했어요. 매일 {SleepSchedule.Format(s.BedHour, s.BedMinute)}에 자동으로 잠겨요");
            return true;
        }

        public void SetScheduleEnabled(bool on)
        {
            Data.scheduleEnabled = on;
            Save(); NotifyChanged();
        }

        public void GiveUpLock()
        {
            Sleep.GiveUp(GameClock.Now);
            Lock.EndLock();
            ShowToast("잠금을 포기했어요. 오늘은 재료를 받을 수 없어요");
            Save(); NotifyChanged();
        }

        /// <summary>상자 열기 연출이 끝난 뒤 조용히 받기 (가장 오래된 상자 하나)</summary>
        public void ClaimRewardQuiet()
        {
            if (!Sleep.ClaimReward()) return;
            Save(); NotifyChanged();
        }

        /// <summary>설정 적용 (지금은 소리 크기만 실제로 반영. 효과음/음악은 소리가 들어가면 각각 연결)</summary>
        public void ApplySettings()
        {
            var s = Data.settings;
            AudioListener.volume = (s.sfx || s.music) ? Mathf.Clamp01(s.volume) : 0f;
        }

        /// <summary>우편 하나 받기</summary>
        public void ClaimMail(string mailId)
        {
            var m = Data.mail.Find(x => x.id == mailId);
            if (m == null || !Mailbox.Claim(Data, mailId)) return;
            ShowToast(MailSummary(m) + " 받았어요");
            Save(); NotifyChanged();
        }

        /// <summary>우편 모두 받기</summary>
        public void ClaimAllMail()
        {
            int n = Mailbox.ClaimAll(Data);
            if (n == 0) return;
            ShowToast($"우편 {n}통을 모두 받았어요");
            Save(); NotifyChanged();
        }

        public static string MailSummary(MailItem m)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var e in m.materials) parts.Add($"{MaterialIds.DisplayName(e.id)} {e.count}");
            foreach (var e in m.items) parts.Add(CraftingDatabase.DisplayName(e.id));
            return string.Join(", ", parts);
        }

        /// <summary>"한번에 열기" 연출이 끝난 뒤 쌓인 상자 모두 받기</summary>
        public void ClaimAllQuiet()
        {
            if (Sleep.ClaimAll() == 0) return;
            Save(); NotifyChanged();
        }

        public void ClaimReward()
        {
            var box = Sleep.NextBox;
            if (box == null) return;
            var parts = new System.Collections.Generic.List<string>();
            foreach (var m in box.materials) parts.Add($"{MaterialIds.DisplayName(m.id)} +{m.count}");
            foreach (var it in box.items) parts.Add($"{CraftingDatabase.DisplayName(it.id)}!");
            if (!Sleep.ClaimReward()) return;
            ShowToast("받았어요! " + string.Join(", ", parts));
            Save(); NotifyChanged();
        }

        /// <summary>유료 아이템 구매 (지금은 테스트용 결제 → 바로 지급)</summary>
        public void Buy(string itemId)
        {
            Purchases.Buy(itemId, (ok, msg) =>
            {
                if (ok)
                {
                    Inventory.Add(Data.items, itemId, 1);
                    Save(); NotifyChanged();
                }
                ShowToast(msg);
            });
        }

        public void Craft(string itemId)
        {
            if (CraftingDatabase.TryCraft(Data, itemId))
            {
                ShowToast(CraftingDatabase.IsAnimal(itemId)
                    ? $"{CraftingDatabase.DisplayName(itemId)}{Josa(CraftingDatabase.DisplayName(itemId), "이", "가")} 숲에 찾아왔어요! '내 숲'에서 자리를 정해주세요"
                    : $"{CraftingDatabase.DisplayName(itemId)} 완성! '내 숲'에서 놓아보세요");
                Save(); NotifyChanged();
            }
            else ShowToast("재료가 부족해요");
        }

        /// <summary>받침 있으면 a, 없으면 b (이/가, 을/를)</summary>
        public static string Josa(string word, string withFinal, string withoutFinal)
        {
            if (string.IsNullOrEmpty(word)) return withoutFinal;
            char c = word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return withoutFinal;
            return (c - 0xAC00) % 28 != 0 ? withFinal : withoutFinal;
        }

        // ---- 테스트(디버그) 전용 ----

        public void DebugAdvance(TimeSpan t)
        {
            GameClock.DebugOffset += t;
            Data.debugOffsetTicks = GameClock.DebugOffset.Ticks;
            TickNow(); NotifyChanged();
        }

        public void DebugJumpToBedtime()
        {
            var now = GameClock.Now;
            var next = Data.Schedule.NextStartAfter(now);
            GameClock.DebugOffset += next - now;
            Data.debugOffsetTicks = GameClock.DebugOffset.Ticks;
            TickNow(); NotifyChanged();
        }

        /// <summary>처음 접속 선물: 동물 하나를 가방에 넣어줘요</summary>
        private void GiveStarterIfNeeded()
        {
            var id = Data.GiveStarterAnimal((int)(DateTime.Now.Ticks & 0x7fffffff), GameClock.Now.ToString("yyyy-MM-dd"));
            if (string.IsNullOrEmpty(id)) return;
            Save(); NotifyChanged();
            ShowToast("우편함에 환영 선물이 도착했어요");
        }

        /// <summary>테스트용: 보상 상자 하나 추가 (쌓인 상자 / 한번에 열기 확인용)</summary>
        public void DebugAddBox()
        {
            string key = "debug-" + DateTime.Now.Ticks;
            Data.rewardBoxes.Add(new PendingReward
            {
                day = "0000-debug-" + DateTime.Now.Ticks, // 실제 날짜보다 앞이라 "오늘 보상 받음" 기록에 영향 없음
                materials = RewardCalculator.Calculate(TimeSpan.FromHours(8), key),
                items = RewardCalculator.BoxItems(TimeSpan.FromHours(8), key),
                tableVersion = RewardCalculator.TableVersion,
                streak = Data.streak,
            });
            Save(); NotifyChanged();
        }

        public void DebugResetAll()
        {
            Lock.EndLock();
            GameClock.DebugOffset = TimeSpan.Zero;
            _store.Delete();
            Data = PlayerData.CreateNew(GameClock.Now);
            Sleep = new SleepController(Data);
            Destroy(World.gameObject);
            World = new GameObject("ForestWorld").AddComponent<ForestWorldView>();
            World.Init(Data, ThemeIds.Forest, Camera.main);
            World.OnChanged = () => { Save(); NotifyChanged(); };
            World.OnMessage = ShowToast;
            World.OnSelectionChanged = NotifyChanged;
            Save(); NotifyChanged();
            ShowToast("데이터를 초기화했어요");
            GiveStarterIfNeeded();
        }

        // ----

        public void Save() => _store.Save(Data);
        public void NotifyChanged() => Changed?.Invoke();
        public void ShowToast(string msg) => Toast?.Invoke(msg);
    }
}
