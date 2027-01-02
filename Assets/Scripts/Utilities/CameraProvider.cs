using UnityEngine;

namespace Utilities
{
    /// <summary>마지막으로 등록한 씬의 주 카메라와 해당 참조의 수명을 관리합니다.</summary>
    internal static class CameraProvider
    {
        // 씬 전환 중 뒤늦게 파괴된 이전 소유자가 새 참조를 지우지 않도록 구분합니다.
        private static Utility _owner;

        /// <summary>씬 초기화 시 찾은 주 카메라입니다.</summary>
        internal static Camera MainCamera { get; private set; }

        /// <summary>새 소유자가 등록되면 이전 씬의 카메라를 교체합니다.</summary>
        internal static void Register(Utility owner)
        {
            _owner = owner;
            MainCamera = Camera.main;
        }

        /// <summary>등록 시 카메라가 준비되지 않은 경우에만 다시 조회합니다.</summary>
        internal static void ResolveIfMissing(Utility owner)
        {
            if (_owner == owner && !MainCamera) MainCamera = Camera.main;
        }

        /// <summary>현재 소유자가 파괴된 경우에만 보관한 참조를 해제합니다.</summary>
        internal static void Release(Utility owner)
        {
            if (_owner != owner) return;
            _owner = null;
            MainCamera = null;
        }

        /// <summary>월드 위치를 주 카메라의 화면 픽셀 좌표로 변환합니다.</summary>
        internal static Vector3 WorldToScreenPoint(Vector3 position) => MainCamera.WorldToScreenPoint(position);
    }
}
