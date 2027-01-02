// SingletonMonoBehaviour.cs

using UnityEngine;

namespace Utilities
{
    /// <summary>
    /// 현재 씬에서 같은 타입의 중복 인스턴스를 제거합니다.
    /// </summary>
    /// <typeparam name="T">이 클래스를 상속하는 구체 타입입니다.</typeparam>
    public class SingletonMonoBehaviour<T> : MonoBehaviour where T : SingletonMonoBehaviour<T>
    {
        /// <summary>최초로 등록된 인스턴스입니다. Awake에서 등록하기 전에는 null입니다.</summary>
        public static T Instance { get; private set; }

        /// <summary>
        /// 첫 인스턴스를 등록하고 중복 오브젝트를 제거합니다.
        /// 파생 클래스는 Awake와 Start 대신 OnAwake와 OnStart를 재정의합니다.
        /// </summary>
        private void Awake()
        {
            if (Instance == null)
            {
                Instance = (T)this;
                OnAwake();
            }
            else Destroy(gameObject);
        }

        /// <summary>등록된 인스턴스만 첫 프레임 전에 추가 초기화를 수행합니다.</summary>
        private void Start()
        {
            if (Instance == this) OnStart();
        }

        /// <summary>인스턴스 등록 직후 필요한 초기화를 파생 클래스에서 구현합니다.</summary>
        protected virtual void OnAwake() { }
        /// <summary>다른 컴포넌트의 Awake가 끝난 뒤 필요한 초기화를 구현합니다.</summary>
        protected virtual void OnStart() { }

        /// <summary>등록된 소유자만 정리하며 중복 객체의 파괴는 무시합니다.</summary>
        private void OnDestroy()
        {
            if (Instance != this) return;
            try
            {
                OnSingletonDestroy();
            }
            finally
            {
                Instance = null;
            }
        }

        /// <summary>정적 참조가 해제되기 전에 소유한 자원과 구독을 정리합니다.</summary>
        protected virtual void OnSingletonDestroy() { }
    }
}
