// SingletonMonoBehaviour.cs

using UnityEngine;

namespace Utilities
{
    /// <summary>
    /// Unity Generic Singleton Pattern
    /// </summary>
    /// <typeparam name="T"></typeparam>
    public class SingletonMonoBehaviour<T> : MonoBehaviour where T : SingletonMonoBehaviour<T>
    {
        public static T Instance { get; private set; }

        /// <summary>
        /// 이걸 상속받은 모든 클래스들은 Awake나 Start 함수가 존재하면 안된다. 부모의 Awake가 무조건 호출되야 하기 때문
        /// 아니면 virtual로 만들어서 base.Awake()를 선언하고 만든다.
        /// 이 상황이 귀찮으므로 새로 가상 초기화 함수를 만들어서 필요하면 override해서 사용하자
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

        private void Start()
        {
            if (Instance == this) OnStart();
        }

        protected virtual void OnAwake() { }
        protected virtual void OnStart() { }
    }
}
