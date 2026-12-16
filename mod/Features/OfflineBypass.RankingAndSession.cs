using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2Cpp;
using Il2CppRhythmGame.ModeSelect;
using Il2CppSixtarGate;
using Il2CppSixtarGate.ModeSelect;
using Il2CppSixtarGate.Session;
using Il2CppSixtarGate.Web;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

public static partial class OfflineBypass
{
    // =========================================================================
    // 4. Renewal BackEndShopService & BackEndRankingService
    // =========================================================================

    // RVA 0x57EDB0, ICF=1
    [HarmonyPatch(typeof(BackEndShopService), nameof(BackEndShopService.RequestItemPurchase))]
    public static class BackEndShopService_RequestItemPurchase_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> success)
        {
            if (!Core.BlockServerUpload) return true;
            success?.Invoke(true);
            return false;
        }
    }

    // RVA 0x561390, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.GetHighScoreList))]
    public static class BackEndRankingService_GetHighScoreList_Patch
    {
        public static bool Prefix(
            Il2CppSystem.Action<
                Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>,
                Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>> callback)
        {
            if (!Core.BlockServerUpload) return true;
            var empty1 = new Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>();
            var empty2 = new Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>();
            callback?.Invoke(empty1, empty2);
            return false;
        }
    }

    // RVA 0x561590, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.GetRankingList))]
    public static class BackEndRankingService_GetRankingList_Patch
    {
        private static bool _warned;
        public static bool Prefix(
            TravelRankingKey key,
            TravelRankingListKind kind,
            Il2CppSystem.Action<TravelRankingQueryResult> callback)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                var empty = new Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>();
                var queryResult = new TravelRankingQueryResult(
                    key,
                    kind,
                    TravelRankingQueryStatus.Success,
                    empty,
                    0,
                    true,
                    true,
                    "offline");
                callback?.Invoke(queryResult);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] GetRankingList 우회 실패", ex); }
            return false;
        }
    }

    // RVA 0x577840, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService.TravelRankingReadRequest), nameof(BackEndRankingService.TravelRankingReadRequest.Start))]
    public static class BackEndRankingService_TravelRankingReadRequest_Start_Patch
    {
        public static bool Prefix() => !Core.BlockServerUpload;
    }

    // RVA 0x5623E0, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.PostHighScoreData))]
    public static class BackEndRankingService_PostHighScoreData_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<int> getBestScore)
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] 최고 점수 업로드(PostHighScoreData) 차단 -> 1위로 처리");
            getBestScore?.Invoke(1);
            return false;
        }
    }

    // RVA 0x562730, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.SubmitTravelHighScore))]
    [CriticalPatch("리뉴얼 Travel 점수 BACKND 서버 업로드 차단")]
    public static class BackEndRankingService_SubmitTravelHighScore_Patch
    {
        private static bool _warned;
        public static bool Prefix(TravelRankingCandidate candidate, Il2CppSystem.Action<TravelRankingSubmitResult> callback)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                Core.DebugLog("[OfflineBypass] Travel 최고 점수 제출(SubmitTravelHighScore) 차단 -> 로컬 성공 처리");
                int score = candidate != null ? candidate.Score : 0;
                callback?.Invoke(new TravelRankingSubmitResult(TravelRankingSubmitStatus.Confirmed, score, "offline"));
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] SubmitTravelHighScore 우회 실패", ex); }
            return false;
        }
    }

    // RVA 0x585C50, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService.TravelHighScoreRequest), nameof(BackEndRankingService.TravelHighScoreRequest.Start))]
    [CriticalPatch("리뉴얼 TravelHighScoreRequest BACKND 서버 업로드 차단")]
    public static class BackEndRankingService_TravelHighScoreRequest_Start_Patch
    {
        public static bool Prefix()
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] TravelHighScoreRequest의 BACKND 서버 업로드 차단");
            return false;
        }
    }

    // RVA 0x561660, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.GetUserLicenseLevel))]
    public static class BackEndRankingService_GetUserLicenseLevel_Patch
    {
        private static bool _warned;
        public static bool Prefix(Il2CppSystem.Action<IRankingService.ILicenseLevel> callback)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                var level = new BackEndRankingService.LicenseLevel
                {
                    SolarLevel = DefaultLicenseLevel,
                    LunarLevel = DefaultLicenseLevel,
                };
                callback?.Invoke(level.Cast<IRankingService.ILicenseLevel>());
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] GetUserLicenseLevel 우회 실패", ex); }
            return false;
        }
    }

    // RVA 0x561C00, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.PostClearLicense))]
    public static class BackEndRankingService_PostClearLicense_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<long> getUpdatedTimeStamp)
        {
            if (!Core.BlockServerUpload) return true;
            getUpdatedTimeStamp?.Invoke(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            return false;
        }
    }

    // =========================================================================
    // 5. Renewal ModeSelect Version Check, Popups & UnitySession Guard
    // =========================================================================

    /// <summary>
    /// UpdateCheckController.Initialize (RVA 0x53F1A0, ICF=1):
    /// On ModeSelect entry, original sets VersionCheckPass = false and opens UpdateCheckPopup,
    /// which calls Web.Request.FetchServer and blocks ModeSelect with NeedClientUpdatePopup
    /// if the server is unreachable.
    /// </summary>
    [HarmonyPatch(typeof(UpdateCheckController), nameof(UpdateCheckController.Initialize))]
    [CriticalPatch("오프라인 모드 선택 진입 시 서버 버전 체크 팝업 차단")]
    public static class UpdateCheckController_Initialize_Patch
    {
        private static bool _warned;
        public static bool Prefix(UpdateCheckController __instance)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                UpdateCheckController._firstCheck = true;
                UpdateCheckController._passed = true;
                if (__instance != null) __instance.VersionCheckPass = true;
                Core.DebugLog("[OfflineBypass] 모드 선택 화면 버전 확인 건너뜀 (VersionCheckPass=true)");
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] UpdateCheckController 초기화 우회 실패", ex); }
            return false;
        }
    }

    // RVA 0x49A830, ICF=1
    [HarmonyPatch(typeof(UpdateCheckPopup), nameof(UpdateCheckPopup.OpenPopup))]
    public static class UpdateCheckPopup_OpenPopup_Patch
    {
        private static bool _warned;
        public static bool Prefix(UpdateCheckPopup __instance)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                UpdateCheckController._firstCheck = true;
                UpdateCheckController._passed = true;
                if (__instance != null)
                {
                    __instance.OnNeedUpdate?.Invoke(false);
                    __instance.Close();
                }
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] UpdateCheckPopup 차단 우회 실패", ex); }
            return false;
        }
    }

    // RVA 0x491C10, ICF=1
    [HarmonyPatch(typeof(ServerMaintenanceNotice), nameof(ServerMaintenanceNotice.Show), new Type[] { typeof(string) })]
    public static class ServerMaintenanceNotice_Show_Patch
    {
        public static bool Prefix(string language)
        {
            if (!Core.SuppressMaintenancePopup) return true;
            Melon<Core>.Logger.Msg($"[OfflineBypass] 서버 점검 안내 팝업 숨김 (언어: {language})");
            return false;
        }
    }

    // RVA 0x579BA0, ICF=1
    [HarmonyPatch(typeof(UnitySessionLegacyConnector), nameof(UnitySessionLegacyConnector.Connect))]
    public static class UnitySessionLegacyConnector_Connect_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> resultCallback)
        {
            if (!Core.BlockServerUpload) return true;
            resultCallback?.Invoke(false);
            return false;
        }
    }

    // RVA 0x57A510, ICF=1 (typo-tolerant: ReqeustSessionPlayingCount / RequestSessionPlayingCount)
    [HarmonyPatch]
    public static class UnitySessionLegacyConnector_ReqeustSessionPlayingCount_Patch
    {
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolveMethod(typeof(UnitySessionLegacyConnector), new[] { typeof(Il2CppSystem.Action<int>) }, "ReqeustSessionPlayingCount", "RequestSessionPlayingCount");

        public static bool Prefix(Il2CppSystem.Action<int> callback)
        {
            if (!Core.BlockServerUpload) return true;
            callback?.Invoke(0);
            return false;
        }
    }

    // ── UnitySession (멀티 세션) 커넥터 없음 대응 ─────────────────────────────
    // 오프라인 부팅은 BACKND 초기화를 건너뛰므로 Backend 내부 정적 상태가 null이고,
    // UnitySessionModule.<WaitInitialize>에서 BackEndChatServer.Initialize →
    // Backend.GetBackndChatSettings가 NRE로 죽는다. 그 뒤의 UnitySessionModule.Initialize
    // (IConnector 등 제공자 등록)가 실행되지 않아 GetProvider<IConnector>()가 null.

    /// <summary>
    /// BackEndChatServer.Initialize (RVA 0x55C9D0, ICF=1): BACKND ChatClient를 만드는 함수.
    /// 오프라인에서는 건너뛰어 UnitySessionModule.<WaitInitialize>가 다음 단계인
    /// UnitySessionModule.Initialize까지 가게 한다. 거기서 chatServer 자신이 IConnector로,
    /// BackEnd.* 제공자/송신자(생성자는 chatServer 참조만 저장)가 등록됨.
    /// _client/_lobbySession/_playSession이 null로 남아도 안전함(디스어셈블 확인):
    /// get_IsConnect = _lobbySession != null &amp;&amp; _useUnitySession → false, Update는 _client null 검사,
    /// ExitSessionSender.Exit는 _playSession null이면 아무것도 안 함.
    /// 이게 없으면 곡 종료 콜백 SixtarGlobal.&lt;&gt;c.&lt;GotoPlayScene&gt;b__54_2가
    /// UnitySessionModule.Instance.ExitSender(null)에서 NRE → 결과 화면으로 안 넘어감.
    /// </summary>
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.Initialize))]
    [CriticalPatch("오프라인에서 곡이 시작되지 않거나 결과 화면으로 넘어가지 않음 (UnitySession 커넥터 없음)")]
    public static class BackEndChatServer_Initialize_Patch
    {
        public static bool Prefix()
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] BACKND 채팅 서버 초기화 건너뜀 (세션 모듈은 미연결 상태로 등록)");
            return false;
        }
    }

    // UnitySession 로비/플레이 입장 시 _client가 null이면 BackEndChatServer.Connect*가 NRE를 일으키므로 차단한다.

    // RVA 0x55C640, ICF=1
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.Connect))]
    public static class BackEndChatServer_Connect_Patch
    {
        private static bool _warned;
        public static bool Prefix(BackEndChatServer? __instance)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                if (__instance != null && __instance._client != null) return true;
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] BackEndChatServer.Connect 확인 실패", ex); }
            Core.DebugLog("[OfflineBypass] BackEndChatServer._client 없음 — Connect 건너뜀");
            return false;
        }
    }

    // RVA 0x55C0F0, ICF=1
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.ConnectLobby))]
    public static class BackEndChatServer_ConnectLobby_Patch
    {
        private static bool _warned;
        public static bool Prefix(BackEndChatServer? __instance)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                if (__instance != null && __instance._client != null) return true;
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] BackEndChatServer.ConnectLobby 확인 실패", ex); }
            Core.DebugLog("[OfflineBypass] BackEndChatServer._client 없음 — ConnectLobby 건너뜀");
            return false;
        }
    }

    // RVA 0x55C370, ICF=1
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.ConnectPlay))]
    public static class BackEndChatServer_ConnectPlay_Patch
    {
        private static bool _warned;
        public static bool Prefix(BackEndChatServer? __instance)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                if (__instance != null && __instance._client != null) return true;
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] BackEndChatServer.ConnectPlay 확인 실패", ex); }
            Core.DebugLog("[OfflineBypass] BackEndChatServer._client 없음 — ConnectPlay 건너뜀");
            return false;
        }
    }

    // 아래 두 훅은 위 훅이 있으면 커넥터가 항상 있어 원본을 그대로 실행한다(안전망).

    /// <summary>
    /// UnitySessionModule.get_IsConnect (RVA 0x601820, ICF=1): 원본은
    /// <c>(_sessionConnector ??= GetProvider&lt;IConnector&gt;()).IsConnect</c>라 커넥터가 없으면 NRE.
    /// SixtarGlobal.GotoPlayScene과 TravelPatternPlayer.RegisterPlayModeProcessor(PlayManager.Start 안)가
    /// 이걸 불러서, 플레이 씬 초기화가 중간에 끊겨 곡이 시작되지 않았음. 커넥터가 없으면 false
    /// (= 원래 게임의 미연결 솔로 플레이 경로).
    /// </summary>
    [HarmonyPatch(typeof(Il2CppSixtarGate.UnitySession.UnitySessionModule), nameof(Il2CppSixtarGate.UnitySession.UnitySessionModule.IsConnect), MethodType.Getter)]
    public static class UnitySessionModule_IsConnect_Patch
    {
        private static bool _errorLogged;

        public static bool Prefix(Il2CppSixtarGate.UnitySession.UnitySessionModule __instance, ref bool __result)
        {
            try
            {
                if (__instance != null && __instance.Connector != null) return true;
            }
            catch (Exception ex)
            {
                // 커넥터 조회(GetProvider)가 던지면 원본도 같은 조회에서 던진다: 미연결 솔로 플레이로 답한다(v2.8.2).
                Core.WarnOnce(ref _errorLogged, "[OfflineBypass] 세션 커넥터 조회 실패(미연결로 처리)", ex);
            }
            __result = false;
            return false;
        }
    }

    /// <summary>
    /// Ingame.UnitySessionProcessor.InitailizeViewItem (RVA 0x622780, ICF=1): 원본은
    /// <c>if (module.Connector.IsConnect) { 세션 UI 구성 } else Destroy(gameObject)</c>.
    /// Renewal_Play 씬 로드 콜백에서 커넥터 null로 NRE → 커넥터가 없으면 미연결 분기와 같게 Destroy.
    /// </summary>
    [HarmonyPatch]
    public static class UnitySessionProcessor_InitailizeViewItem_Patch
    {
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolveMethod(typeof(Il2CppSixtarGate.UnitySession.Ingame.UnitySessionProcessor), new[] { typeof(Il2CppSixtarGate.UnitySession.UnitySessionModule) }, "InitailizeViewItem", "InitializeViewItem");

        private static bool _errorLogged;

        public static bool Prefix(Il2CppSixtarGate.UnitySession.Ingame.UnitySessionProcessor __instance, Il2CppSixtarGate.UnitySession.UnitySessionModule module)
        {
            try
            {
                if (module != null && module.Connector != null) return true;
                if (__instance != null) UnityEngine.Object.Destroy(__instance.gameObject);
                Core.DebugLog("[OfflineBypass] 세션 커넥터가 없어 인게임 세션 UI 제거 (솔로 플레이)");
            }
            catch (Exception ex)
            {
                // 원본은 커넥터가 없으면 NRE로 Renewal_Play 씬 로드 콜백을 끊는다: 예외가 나도 원본으로 넘기지 않는다(v2.8.2).
                Core.WarnOnce(ref _errorLogged, "[OfflineBypass] 인게임 세션 UI 정리 실패(솔로 플레이로 계속)", ex);
                // 커넥터 조회에서 던졌으면 미연결 분기처럼 UI를 지운다(남은 UI가 다음 프레임에 커넥터를 다시 찾지 않게).
                try { if (__instance != null) UnityEngine.Object.Destroy(__instance.gameObject); }
                catch (Exception destroyEx) { Core.DebugLog($"[OfflineBypass] 세션 UI 제거 재시도 실패: {destroyEx.Message}"); }
            }
            return false;
        }
    }
}
