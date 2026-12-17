// CrazyGames SDK 연결. CrazyGames에서 열렸을 때만 SDK를 씀 (다른 사이트에서 부르면 7초 기다린 뒤 꺼지고, 부를 때마다 오류).
// 우리 사이트(github.io)와 시험 주소(localhost)는 지금처럼 브라우저 저장(PlayerPrefs). localhost에서 SDK를 시험하려면 주소에 crazy=1.
// 저장: 키(demonking.save.v1)와 JSON 형식은 그대로, 어디에 두는지만 다름. CrazyGames에서는 SDK Data(계정에 묶여 기기 사이로 옮겨짐).
using System;
using CrazyGames;
using UnityEngine;

namespace DemonKing.View
{
    public static class Portal
    {
        public static bool On { get; private set; }      // CrazyGames(또는 localhost + crazy=1)에서 열림
        public static bool Ready { get; private set; }   // SDK 초기화가 끝나 쓸 수 있음
        public static bool OnSite { get; private set; }  // 진짜 CrazyGames 주소 (시험 모드 crazy=1 말고)
        static bool playing;
        static bool dataBroken;   // SDK 저장이 꺼져 있음 (제출 화면에서 Data Module을 고르기 전 미리보기 등: SDK가 dataModuleDisabled 오류를 삼켜서, 써 보고 다시 읽어야 앎)
        static bool DataOn => Ready && !dataBroken;

        // 진단 (설정 화면, CrazyGames에서만): 켤 때 읽은 저장, 이번에 저장한 횟수
        static string loadInfo = "-", host = "-"; static int saves; static string lastSave = "-", env = "-";
        public static string Diag => $"{host} · {env} · start {loadInfo} · saves {saves} · last {lastSave}";

        /// <summary>설정 화면에 보여 줄 저장 위치.</summary>
        public static string SaveWhere => DataOn ? "CrazyGames" : "browser";

        public static void Decide(string url)
        {
            On = OnSite = false;
            if (Application.isEditor || Application.platform != RuntimePlatform.WebGLPlayer || string.IsNullOrEmpty(url)) return;
            try
            {
                var u = new Uri(url); host = u.Host.ToLowerInvariant() + (u.Query.Contains("debug=") ? " debug" : "");
                var h = u.Host.ToLowerInvariant(); bool local = h == "localhost" || h == "127.0.0.1";
                OnSite = h.EndsWith("crazygames.com") || h.EndsWith("dev-crazygames.be");
                On = OnSite || (local && url.Contains("crazy=1"));
            }
            catch (Exception) { On = OnSite = false; }
        }

        /// <summary>SDK를 켜고 done을 한 번 부름. CrazyGames가 아니면 바로 부름.</summary>
        public static void Init(Action done)
        {
            if (!On) { done(); return; }
            bool fired = false;
            void Finish() { if (fired) return; fired = true; done(); }
            try
            {
                CrazySDK.Init(() =>
                {
                    Ready = CrazySDK.IsInitialized && CrazySDK.Environment != "disabled";
                    try { env = CrazySDK.Environment; } catch (Exception) { }
                    Debug.Log("[Portal] CrazyGames SDK ready=" + Ready + " env=" + CrazySDK.Environment);
                    Finish();
                });
            }
            catch (Exception e) { Debug.LogWarning("[Portal] init failed: " + e.Message); On = false; Finish(); }
        }

        /// <summary>CrazyGames가 알려 주는 언어 ("en-US" 등). 없으면 빈 문자열.</summary>
        public static string Locale
        {
            get
            {
                if (!Ready) return "";
                try { return CrazySDK.User.SystemInfo?.locale ?? ""; } catch (Exception) { return ""; }
            }
        }

        public static string GetString(string key)
        {
            if (DataOn)
            {
                try { var v = CrazySDK.Data.GetString(key, ""); if (!string.IsNullOrEmpty(v)) { loadInfo = "sdk " + v.Length; Debug.Log("[Portal] load sdk " + v.Length); return v; } }
                catch (Exception e) { Debug.LogWarning("[Portal] data read failed: " + e.Message); }
            }
            var p = PlayerPrefs.GetString(key, ""); loadInfo = p.Length > 0 ? "prefs " + p.Length : "none"; Debug.Log("[Portal] load " + loadInfo);
            return p;   // CrazyGames 밖, 또는 SDK 저장이 아직 없을 때 (예전 브라우저 저장을 한 번 옮겨 감)
        }

        public static void SetString(string key, string value)
        {
            if (DataOn)
            {
                try
                {
                    CrazySDK.Data.SetString(key, value);
                    if (CrazySDK.Data.GetString(key, null) == value)   // 다시 읽어 확인 (꺼져 있으면 오류 없이 아무것도 안 남음)
                    {
                        saves++; lastSave = DateTime.Now.ToString("HH:mm:ss");
                        if (PlayerPrefs.HasKey(key)) { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }   // 옮겼으니 브라우저 쪽은 지움 (다른 계정에 섞이지 않게)
                        return;
                    }
                    dataBroken = true;
                    Debug.LogWarning("[Portal] SDK data did not keep the value, saving in the browser instead");
                }
                catch (Exception e) { dataBroken = true; Debug.LogWarning("[Portal] data write failed: " + e.Message); }
            }
            PlayerPrefs.SetString(key, value); PlayerPrefs.Save();
        }

        public static void DeleteKey(string key)
        {
            Debug.Log("[Portal] delete " + key + "\n" + Environment.StackTrace);
            if (DataOn) { try { CrazySDK.Data.DeleteKey(key); } catch (Exception e) { Debug.LogWarning("[Portal] data delete failed: " + e.Message); } }
            PlayerPrefs.DeleteKey(key); PlayerPrefs.Save();
        }

        /// <summary>전투 중이면 true. 바뀔 때만 GameplayStart / GameplayStop을 알림 (Basic Launch 지표).</summary>
        public static void Gameplay(bool now)
        {
            if (now == playing) return;
            playing = now;
            if (!Ready) return;
            try { if (now) CrazySDK.Game.GameplayStart(); else CrazySDK.Game.GameplayStop(); }
            catch (Exception e) { Debug.LogWarning("[Portal] gameplay event failed: " + e.Message); }
        }
    }
}
