using System.Text;
using TMPro;
using UnityEngine;

namespace Utilities
{
    /// <summary>씬의 카메라 등록과 기존 스크립트에서 사용하는 공통 함수의 진입점을 유지합니다.</summary>
    public class Utility : MonoBehaviour
    {
        #region Public Properties

        /// <summary>현재 씬에서 좌표 변환에 사용할 주 카메라입니다.</summary>
        public static Camera MainCamera => CameraProvider.MainCamera;

        #endregion

        #region Public Methods

        /// <summary>기존 호출부가 사용하는 화면 픽셀 좌표를 반환합니다.</summary>
        public static Vector3 GetViewportPoint(Vector3 worldPosition) => CameraProvider.WorldToScreenPoint(worldPosition);

        /// <summary>게임 시간 기준으로 같은 길이의 대기를 반복할 때 객체를 재사용합니다.</summary>
        public static WaitForSeconds GetWaitForSeconds(float seconds) => YieldInstructionCache.GetWaitForSeconds(seconds);

        /// <summary>실시간 대기의 종료 시점이 다른 코루틴과 섞이지 않도록 별도 객체를 반환합니다.</summary>
        public static WaitForSecondsRealtime GetWaitForSecondsRealtime(float seconds) => new(seconds);

        /// <summary>
        /// 버퍼에 한 줄을 덧붙여 텍스트에 반영한 뒤 버퍼를 비웁니다.
        /// </summary>
        /// <param name="stringBuilder">표시 후 비울 작업 버퍼입니다.</param>
        /// <param name="text">결과를 표시할 UI 텍스트입니다.</param>
        /// <param name="line">버퍼 끝에 추가할 문자열입니다.</param>
        public static void AppendStringByStringBuilder(StringBuilder stringBuilder, TextMeshProUGUI text, string line)
        {
            stringBuilder.Append(line);
            text.SetText(stringBuilder);
            stringBuilder.Clear();
        }

        #endregion

        #region MonoBehaviour Methods

        /// <summary>씬 초기화 시 이 컴포넌트를 카메라 참조의 소유자로 등록합니다.</summary>
        private void Awake() => CameraProvider.Register(this);

        /// <summary>늦게 활성화된 카메라를 한 번 더 확인합니다.</summary>
        private void Start() => CameraProvider.ResolveIfMissing(this);

        /// <summary>다른 씬에서 등록한 카메라는 유지합니다.</summary>
        private void OnDestroy() => CameraProvider.Release(this);

        #endregion
    }
}
