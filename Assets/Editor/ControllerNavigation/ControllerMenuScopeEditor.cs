using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Unite.UI.ControllerNavigation;

namespace Unite.Editor.ControllerNavigation
{
    [CustomEditor(typeof(ControllerMenuScope))]
    public class ControllerMenuScopeEditor : UnityEditor.Editor
    {
        private bool showNavigationGizmos = true;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Editor Utilities", EditorStyles.boldLabel);

            var scope = (ControllerMenuScope)target;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Auto-Detect Back Button"))
            {
                AutoDetectBackButton(scope);
            }
            if (GUILayout.Button("Apply Custom Links"))
            {
                Undo.RecordObject(scope, "Apply Custom Navigation Links");
                scope.ApplyCustomNavigationLinks();
                EditorUtility.SetDirty(scope);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add X Shortcut"))
            {
                AddShortcut(scope, ControllerPromptButton.ActionX, "Action", 30);
            }
            if (GUILayout.Button("+ Add Y Shortcut"))
            {
                AddShortcut(scope, ControllerPromptButton.ActionY, "Action", 40);
            }
            if (GUILayout.Button("+ Add L/R Shortcuts"))
            {
                AddShortcut(scope, ControllerPromptButton.LeftBumper, "Prev", 60);
                AddShortcut(scope, ControllerPromptButton.RightBumper, "Next", 61);
            }
            EditorGUILayout.EndHorizontal();

            showNavigationGizmos = EditorGUILayout.ToggleLeft("Draw Navigation Flow Arrows in Scene View", showNavigationGizmos);

            DrawDynamicActionSources(scope);

            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawDynamicActionSources(ControllerMenuScope scope)
        {
            if (scope == null) return;

            var runtimeActions = scope.RuntimeActions;
            bool hasRuntime = runtimeActions != null && runtimeActions.Count > 0;

            var providers = scope.FocusRoot != null
                ? scope.FocusRoot.GetComponentsInChildren<MonoBehaviour>(true)
                : System.Array.Empty<MonoBehaviour>();

            int providerCount = 0;
            for (int i = 0; i < providers.Length; i++)
            {
                if (providers[i] is IControllerActionProvider) providerCount++;
            }

            if (!hasRuntime && providerCount == 0) return;

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Active Script / Runtime Action Sources", EditorStyles.boldLabel);

            if (hasRuntime)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    for (int i = 0; i < runtimeActions.Count; i++)
                    {
                        var act = runtimeActions[i];
                        if (act == null) continue;
                        string targetName = act.targetButton != null ? $" -> {act.targetButton.name}" : " (C# callback)";
                        EditorGUILayout.TextField($"[Runtime] {act.button}", $"{act.promptLabel}{targetName}");
                    }
                }
            }

            if (providerCount > 0 && scope.ShouldUseCodeFallbackActions())
            {
                string names = string.Empty;
                for (int i = 0; i < providers.Length; i++)
                {
                    if (providers[i] is IControllerActionProvider)
                    {
                        if (names.Length > 0) names += ", ";
                        names += providers[i].GetType().Name;
                    }
                }
                EditorGUILayout.HelpBox(
                    $"Fallback code actions active from: {names}. Add entries to Menu Actions (or uncheck Use Code Fallback Actions) to customize directly in the Inspector.",
                    MessageType.Info);
            }
        }

        private void AutoDetectBackButton(ControllerMenuScope scope)
        {
            var buttons = scope.GetComponentsInChildren<Button>(true);
            Button best = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                string n = buttons[i].name;
                if (n.IndexOf("back", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("close", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("exit", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    best = buttons[i];
                    break;
                }
            }

            if (best != null)
            {
                Undo.RecordObject(scope, "Auto-Detect Back Button");
                var prop = serializedObject.FindProperty("cancelTargetButton");
                prop.objectReferenceValue = best;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(scope);
                Debug.Log($"[ControllerMenuScope] Wired cancelTargetButton to '{best.name}'.", scope);
            }
            else
            {
                Debug.LogWarning($"[ControllerMenuScope] No Back/Close/Exit Button found under '{scope.name}'.", scope);
            }
        }

        private void AddShortcut(ControllerMenuScope scope, ControllerPromptButton button, string label, int order)
        {
            Undo.RecordObject(scope, "Add Controller Shortcut");
            var actionsProp = serializedObject.FindProperty("menuActions");
            int idx = actionsProp.arraySize;
            actionsProp.InsertArrayElementAtIndex(idx);
            var elem = actionsProp.GetArrayElementAtIndex(idx);
            elem.FindPropertyRelative("button").enumValueIndex = (int)button;
            elem.FindPropertyRelative("promptLabel").stringValue = label;
            elem.FindPropertyRelative("enabled").boolValue = true;
            elem.FindPropertyRelative("showInPromptBar").boolValue = true;
            elem.FindPropertyRelative("playConfirmSound").boolValue = true;
            elem.FindPropertyRelative("promptOrder").intValue = order;
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(scope);
        }

        private void OnSceneGUI()
        {
            if (!showNavigationGizmos) return;
            var scope = (ControllerMenuScope)target;
            if (scope == null || !scope.gameObject.activeInHierarchy) return;

            var root = scope.FocusRoot;
            var selectables = root.GetComponentsInChildren<Selectable>(false);
            for (int i = 0; i < selectables.Length; i++)
            {
                var sel = selectables[i];
                if (sel == null || sel.navigation.mode == Navigation.Mode.None) continue;

                var from = sel.transform.position;
                DrawNavArrow(from, sel.navigation.selectOnUp, new Color(0.3f, 0.9f, 1f, 0.85f));
                DrawNavArrow(from, sel.navigation.selectOnDown, new Color(1f, 0.7f, 0.2f, 0.85f));
                DrawNavArrow(from, sel.navigation.selectOnLeft, new Color(0.5f, 1f, 0.4f, 0.85f));
                DrawNavArrow(from, sel.navigation.selectOnRight, new Color(1f, 0.4f, 0.7f, 0.85f));
            }
        }

        private static void DrawNavArrow(Vector3 from, Selectable target, Color color)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return;
            var to = target.transform.position;
            if ((to - from).sqrMagnitude < 0.0001f) return;

            Handles.color = color;
            Handles.DrawAAPolyLine(2.5f, from, to);

            var dir = (to - from).normalized;
            var mid = Vector3.Lerp(from, to, 0.65f);
            float headSize = HandleUtility.GetHandleSize(mid) * 0.12f;
            var perp = new Vector3(-dir.y, dir.x, 0f) * headSize;
            Handles.DrawAAPolyLine(2.5f, mid, mid - dir * headSize + perp);
            Handles.DrawAAPolyLine(2.5f, mid, mid - dir * headSize - perp);
        }
    }

    [CustomEditor(typeof(ControllerFocusTarget))]
    public class ControllerFocusTargetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Quick NS Frame Presets", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Rounded Rect")) ApplyPreset(ControllerFocusFrameStyle.RoundedRect, new Vector4(4, 4, 4, 4), true);
            if (GUILayout.Button("Pill Tab")) ApplyPreset(ControllerFocusFrameStyle.Pill, new Vector4(4, 4, 4, 4), true);
            if (GUILayout.Button("Circle")) ApplyPreset(ControllerFocusFrameStyle.Circle, new Vector4(5, 5, 5, 5), true);
            if (GUILayout.Button("Custom Sprite")) ApplyPreset(ControllerFocusFrameStyle.CustomSprite, new Vector4(4, 4, 4, 4), true);
            if (GUILayout.Button("Arrow Only")) ApplyPreset(ControllerFocusFrameStyle.None, Vector4.zero, true);
            EditorGUILayout.EndHorizontal();

            serializedObject.ApplyModifiedProperties();
        }

        private void ApplyPreset(ControllerFocusFrameStyle style, Vector4 padding, bool showArrow)
        {
            serializedObject.FindProperty("frameStyle").enumValueIndex = (int)style;
            serializedObject.FindProperty("framePadding").vector4Value = padding;
            serializedObject.FindProperty("showArrow").boolValue = showArrow;
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }
    }
}
