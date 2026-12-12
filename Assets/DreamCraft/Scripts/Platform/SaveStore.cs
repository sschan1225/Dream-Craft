using System;
using System.IO;
using DreamCraft.Core;
using UnityEngine;

namespace DreamCraft.Platform
{
    /// <summary>
    /// 저장소 인터페이스. 지금은 기기 안 파일에 저장하고,
    /// Firebase 앱 등록 후에는 FirebaseSaveStore를 만들어 갈아끼우면 돼요 (Docs/FIREBASE.md 참고).
    /// </summary>
    public interface ISaveStore
    {
        PlayerData Load();
        void Save(PlayerData data);
        void Delete();
    }

    public class LocalFileSaveStore : ISaveStore
    {
        private readonly string _path = Path.Combine(Application.persistentDataPath, "dreamcraft_save.json");

        public PlayerData Load()
        {
            try
            {
                if (!File.Exists(_path)) return null;
                var data = JsonUtility.FromJson<PlayerData>(File.ReadAllText(_path));
                data?.Sanitize();
                return data;
            }
            catch (Exception e)
            {
                Debug.LogError("[DreamCraft] 저장 파일을 읽지 못했어요: " + e);
                return null;
            }
        }

        public void Save(PlayerData data)
        {
            try
            {
                var tmp = _path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch (Exception e)
            {
                Debug.LogError("[DreamCraft] 저장 실패: " + e);
            }
        }

        public void Delete()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
    }
}
