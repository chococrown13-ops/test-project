// 저장: 웹은 PlayerPrefs(브라우저 저장소), PC는 파일. 키 이름 handcity.save.v1은 바꾸지 않음 (옛 저장이 사라짐).
using System.IO;
using UnityEngine;

namespace HandCity
{
    public static class Persist
    {
        public const string Key = "handcity.save.v1";
        static string FilePath => Path.Combine(Application.persistentDataPath, Key + ".json");

        public static void Save(World w)
        {
            var json = w.ToJson();
#if UNITY_WEBGL && !UNITY_EDITOR
            PlayerPrefs.SetString(Key, json); PlayerPrefs.Save();
#else
            try { File.WriteAllText(FilePath + ".tmp", json); if (File.Exists(FilePath)) File.Delete(FilePath); File.Move(FilePath + ".tmp", FilePath); }
            catch (System.Exception e) { Debug.LogWarning("save failed " + e.Message); }
#endif
        }

        public static World Load()
        {
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                var json = PlayerPrefs.GetString(Key, "");
#else
                var json = File.Exists(FilePath) ? File.ReadAllText(FilePath) : "";
#endif
                return string.IsNullOrEmpty(json) ? null : World.FromJson(json);
            }
            catch (System.Exception e) { Debug.LogWarning("load failed " + e.Message); return null; }
        }
    }
}
