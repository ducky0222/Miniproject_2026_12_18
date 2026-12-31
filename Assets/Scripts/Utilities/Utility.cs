using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace Utilities
{
    /// <summary>
    /// 유틸리티 함수 모음
    /// </summary>
    public class Utility : MonoBehaviour
    {
        #region Public Properties and Operators

        /// <summary>
        /// Scene의 Main Camera
        /// </summary>
        public static Camera MainCamera { get; private set; }

        #endregion


        #region Public Methods

        /// <summary>
        /// 월드좌표를 스크린 좌표로 변환
        /// </summary>
        /// <param name="worldPosition">월드좌표</param>
        /// <returns>스크린 좌표</returns>
        public static Vector3 GetViewportPoint(Vector3 worldPosition) => MainCamera.WorldToScreenPoint(worldPosition);

        /// <summary>
        /// WaitforSeconds도 클래스라 동일한 시간을 사용할 경우 똑같이 사용하는 객체를 남발해 GC를 유발할 수 있다.
        /// 이걸 사용해서 GC 사용을 줄이자.
        /// </summary>
        /// <param name="seconds">시간</param>
        /// <returns>WaitforSeconds 객체</returns>
        public static WaitForSeconds GetWaitForSeconds(float seconds)
        {
            if (_WaitForSeconds.TryGetValue(seconds, out var waitFor)) return waitFor;

            var newWaitFor = new WaitForSeconds(seconds);
            _WaitForSeconds.Add(seconds, newWaitFor);
            return newWaitFor;
        }

        /// <summary>시간 배율의 영향을 받지 않는 대기 객체를 재사용합니다. 같은 객체로 동시에 대기하지 마세요.</summary>
        /// <param name="seconds">실제 경과 시간 기준의 대기 초입니다.</param>
        /// <returns>같은 대기 시간에 공유하는 객체입니다.</returns>
        public static WaitForSecondsRealtime GetWaitForSecondsRealtime(float seconds)
        {
            if (_WaitForSecondsRealtime.TryGetValue(seconds, out var waitFor)) return waitFor;

            var newWaitFor = new WaitForSecondsRealtime(seconds);
            _WaitForSecondsRealtime.Add(seconds, newWaitFor);
            return newWaitFor;
        }

        /// <summary>
        /// 버퍼에 한 줄을 덧붙여 텍스트에 반영한 뒤 버퍼를 비웁니다.
        /// </summary>
        /// <param name="stringBuilder">표시 후 비울 작업 버퍼입니다.</param>
        /// <param name="text">결과를 표시할 UI 텍스트입니다.</param>
        /// <param name="line">버퍼 끝에 추가할 문자열입니다.</param>
        public static void AppendStringByStringBuilder(StringBuilder stringBuilder, TextMeshProUGUI text, string line)
        {
            stringBuilder.Append(line);
            // 꼭 SetText로 넣어야 한다.
            text.SetText(stringBuilder);
            stringBuilder.Clear();
        }

        #endregion

        #region Constants and Fields

        /// <summary>
        /// 만든 WaitforSeconds 객체 시간 별로 담는 딕셔너리
        /// </summary>
        private static readonly Dictionary<float, WaitForSeconds> _WaitForSeconds = new();

        // 실시간 대기 객체를 초 단위로 구분해 보관합니다.
        private static readonly Dictionary<float, WaitForSecondsRealtime> _WaitForSecondsRealtime = new();

        #endregion

        #region MonoBehaviour Methods

        // 다른 씬의 유틸리티가 등록한 카메라를 해제하지 않도록 소유자를 기억합니다.
        private static Utility _owner;

        /// <summary>씬 초기화 중 좌표 변환용 카메라를 등록합니다.</summary>
        private void Awake()
        {
            _owner = this;
            MainCamera = Camera.main;
        }

        /// <summary>초기화 순서상 늦게 활성화된 카메라를 한 번 더 확인합니다.</summary>
        private void Start()
        {
            if (_owner == this && !MainCamera) MainCamera = Camera.main;
        }

        /// <summary>씬이 종료되면 이 인스턴스가 등록한 참조만 정리합니다.</summary>
        private void OnDestroy()
        {
            if (_owner != this) return;
            _owner = null;
            MainCamera = null;
        }

        #endregion
    }
}
