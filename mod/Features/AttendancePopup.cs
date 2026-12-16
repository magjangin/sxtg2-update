using System;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSixtarGate.ModeSelect;
using MelonLoader;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// config SkipAttendancePopup: the mode select screen no longer opens the daily attendance (출석 보상) popup by itself.
///
/// AttendanceController.Initialize starts WaitUpdateCheck: state 0-2 wait for the update check and load the attendance
/// table and today's reward into _attendanceTableData / _attendanceReward, state 3 clears _loadingAttendanceData and,
/// when the reward is receivable, logs "receivable attendance reward!!!" and opens AttendanceRewardPopup. Only state 3
/// is skipped, so the data stays loaded and the game's own OpenAttendancePopup still works. Nothing is sent to the
/// server: the reward is simply not claimed.
/// Resolved structurally via PatchResilience so state-machine ordinal changes (_d__6 -> _d__7) never break it.
/// </summary>
public static class AttendancePopup
{
    private static bool _logged;
    private static bool _errorLogged;
    private static bool _stateMissedWarned;

    [HarmonyPatch]
    public static class AttendanceController_WaitUpdateCheck_Patch
    {
        private static Func<Il2CppObjectBase, int>? _getState;
        private static Action<Il2CppObjectBase, int>? _setState;
        private static Func<Il2CppObjectBase, AttendanceController?>? _getOwner;

        public static MethodBase? TargetMethod()
        {
            var moveNext = PatchResilience.FindCoroutineMoveNext(
                typeof(AttendanceController), "_WaitUpdateCheck_d__", out _getState, out _setState);
            if (moveNext == null) return null;
            if (_getState == null || _setState == null)
            {
                LambdaTranslator.LogWarning("[Attendance] 상태 머신 상태 필드(__1__state) 접근자를 찾지 못해 출석 팝업 생략 패치를 건너뜀");
                return null;
            }
            if (moveNext.DeclaringType is Type smType)
            {
                _getOwner = PatchResilience.CreateGetter<AttendanceController>(smType, "__4__this", "<>4__this");
                if (_getOwner == null)
                    LambdaTranslator.LogWarning($"[Attendance] {smType.Name}에서 소유자(__4__this) 접근자를 찾지 못함 — 수동 출석 팝업 열기에 영향이 있을 수 있음");
            }
            return moveNext;
        }

        public static bool Prefix(Il2CppObjectBase __instance, ref bool __result)
        {
            if (__instance == null || _getState == null) return true;
            try
            {
                int state = _getState(__instance);
                if (state != 3) return true;
                ModConfig.ReloadIfChanged();
                if (!ModConfig.SkipAttendancePopup) return true;

                _setState?.Invoke(__instance, -1);
                var controller = _getOwner?.Invoke(__instance);
                if (controller != null)
                {
                    controller._loadingAttendanceData = null;
                    if (controller._attendanceReward == null)
                        Core.DebugLog("[Attendance] _attendanceReward가 비어 있는 상태에서 출석 팝업을 생략함");
                }
                __result = false;
                if (!_logged)
                {
                    _logged = true;
                    Melon<Core>.Logger.Msg("[Attendance] 출석 보상 팝업 자동 표시를 건너뜀 (SkipAttendancePopup=1)");
                }
                return false;
            }
            catch (Exception ex)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Melon<Core>.Logger.Warning($"[Attendance] 출석 팝업 생략 처리 실패(원본 실행으로 폴백): {ex.Message}");
                }
                return true;
            }
        }

        public static void Postfix(Il2CppObjectBase __instance, bool __result)
        {
            // 진단용 Postfix: 상태 읽기 예외가 게임 코루틴(MoveNext)으로 새지 않게 막는다(v2.6.6, Prefix와 같은 처리)
            try
            {
                if (__result || _logged || _stateMissedWarned || !ModConfig.SkipAttendancePopup || __instance is null || _getState == null) return;
                int state = _getState(__instance);
                if (state == -1)
                {
                    _stateMissedWarned = true;
                    // v2.11.50: 출석표가 없으면 게임 코루틴은 state 2에서 _loadingAttendanceData만 비우고 팝업 없이 끝난다
                    // (MoveNext 0x53EC40 역어셈블 확인: [this+0x30] == null → false 반환). BlockSave=1이면 OfflineBypass가
                    // GetAttendanceEventTable에 null 출석표를 주므로 게임을 켤 때마다 이 경로다. 전에는 이것도 "게임 업데이트로
                    // 상태 머신 번호가 바뀌었을 수 있음" 경고로 찍었다(오경보). 출석표가 있었는데도 state 3을 안 거쳤을 때만 경고한다.
                    var owner = _getOwner?.Invoke(__instance);
                    if (owner != null && owner._attendanceTableData == null)
                        Melon<Core>.Logger.Msg("[Attendance] 출석표가 없어 게임이 출석 확인을 팝업 없이 끝냄 (BlockSave=1이면 오프라인 차단으로 출석표가 비는 정상 동작)");
                    else
                        Melon<Core>.Logger.Warning("[Attendance] WaitUpdateCheck 코루틴이 출석표를 받고도 state 3을 거치지 않고 종료되었습니다 — 게임 업데이트로 상태 머신 번호가 바뀌었을 수 있음");
                }
            }
            catch (Exception ex)
            {
                _stateMissedWarned = true;
                Melon<Core>.Logger.Warning($"[Attendance] 출석 코루틴 종료 상태 확인 실패: {ex.Message}");
            }
        }
    }
}
