using UnityEditor;

/// <summary>맵의 다른 설정은 그대로 노출하고 테스트 시작 설정만 플레이 전에 편집하도록 제한합니다.</summary>
[CustomEditor(typeof(PlayableCubemap)), CanEditMultipleObjects]
public sealed class PlayableCubemapEditor : Editor
{
    /// <summary>플레이 진입과 일시정지 중에도 테스트 설정을 잠그고 기본 직렬화와 Undo를 유지합니다.</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.UpdateIfRequiredOrScript();
        var field = serializedObject.GetIterator();
        bool enterChildren = true;
        while (field.NextVisible(enterChildren))
        {
            enterChildren = false;
            bool locked = field.propertyPath == "m_Script" ||
                (field.propertyPath == "_enableTestMode" && EditorApplication.isPlayingOrWillChangePlaymode);
            using (new EditorGUI.DisabledScope(locked))
                EditorGUILayout.PropertyField(field, true);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
