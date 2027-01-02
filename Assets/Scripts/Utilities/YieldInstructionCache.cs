using System.Collections.Generic;
using UnityEngine;

namespace Utilities
{
    /// <summary>고정된 대기 시간을 반복해서 사용하는 코루틴에 일반 대기 객체를 제공합니다.</summary>
    internal static class YieldInstructionCache
    {
        // 실시간 대기 객체는 각 코루틴의 종료 시점을 갖기 때문에 공유하지 않습니다.
        private static readonly Dictionary<float, WaitForSeconds> _waits = new();

        /// <summary>같은 초 단위 대기 요청에는 처음 만든 객체를 반환합니다.</summary>
        internal static WaitForSeconds GetWaitForSeconds(float seconds)
        {
            if (_waits.TryGetValue(seconds, out var wait)) return wait;
            wait = new WaitForSeconds(seconds);
            _waits.Add(seconds, wait);
            return wait;
        }
    }
}
