using System;
using UnityEngine;

// 编辑器相关命名空间仅在 Editor 程序集中可用
// #if UNITY_EDITOR 确保构建运行时包时完全剔除这些代码，避免打包报错
#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal; // ReorderableList 所在命名空间
#endif

#if UNITY_EDITOR
namespace BlackboardSystem
{
    /// <summary>
    /// BlackboardData 的自定义编辑器
    /// 将 entries 列表渲染为 Key | Type | Value 三列表格视图
    /// </summary>
    [CustomEditor(typeof(BlackboardData))]
    public class BlackboardDataEditor : Editor
    {
        // Unity 内置的可拖拽排序列表控件
        // 比默认的折叠数组 UI 更适合键值对配置场景
        private ReorderableList entryList;

        /// <summary>
        /// 编辑器启用时初始化列表
        /// OnEnable 在选中资产或域重载后调用，保证列表状态正确重建
        /// </summary>
        private void OnEnable()
        {
            // 参数：序列化对象, 目标属性, 可拖拽排序, 显示表头, 显示添加按钮, 显示删除按钮
            entryList = new ReorderableList(serializedObject, serializedObject.FindProperty("entries"), 
                true, true, true, true)
            {
                // ─── 表头绘制回调 ───
                drawHeaderCallback = rect =>
                {
                    // 将表头区域按 30% | 30% | 40% 比例划分为三列
                    // 注意：硬编码比例在窗口过窄时可能挤压，生产环境建议用 Mathf.Max 设置最小宽度
                    EditorGUI.LabelField(
                        new Rect(rect.x, rect.y, rect.width * 0.3f, EditorGUIUtility.singleLineHeight),
                        "Key");
                    EditorGUI.LabelField(
                        new Rect(rect.x + rect.width * 0.3f + 10, rect.y, rect.width * 0.3f,
                            EditorGUIUtility.singleLineHeight), "Type");
                    EditorGUI.LabelField(
                        new Rect(rect.x + rect.width * 0.6f + 5, rect.y, rect.width * 0.4f,
                            EditorGUIUtility.singleLineHeight), "Value");
                }
            };

            // ─── 每行元素绘制回调 ───
            entryList.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                var element = entryList.serializedProperty.GetArrayElementAtIndex(index);

                // y 偏移 2px，使内容在行内垂直居中，改善视觉对齐
                rect.y += 2;
                
                // 通过相对路径访问嵌套序列化字段
                // 这要求 BlackboardData.entries 的元素结构必须包含这三个确切字段名
                var keyName = element.FindPropertyRelative("keyName");
                var valueType = element.FindPropertyRelative("valueType");
                var value = element.FindPropertyRelative("value");

                // 计算三列的绘制区域，比例与表头一致
                var keyNameRect = new Rect(rect.x, rect.y, rect.width * 0.3f, EditorGUIUtility.singleLineHeight);
                var valueTypeRect = new Rect(rect.x + rect.width * 0.3f, rect.y, rect.width * 0.3f,
                    EditorGUIUtility.singleLineHeight);
                var valueRect = new Rect(rect.x + rect.width * 0.6f, rect.y, rect.width * 0.4f,
                    EditorGUIUtility.singleLineHeight);
                
                // GUIContent.none 隐藏字段标签，仅显示输入控件，最大化利用横向空间
                EditorGUI.PropertyField(keyNameRect, keyName, GUIContent.none);
                EditorGUI.PropertyField(valueTypeRect, valueType, GUIContent.none);

                // ─── 根据枚举类型动态渲染对应的值字段 ───
                // 这是整个编辑器的核心价值：用户切换 Type 后，Value 列自动变为对应类型的输入框
                // 避免了默认 UI 中需要手动展开 AnyValue 再找到正确子字段的繁琐操作
                switch ((AnyValue.ValueType)valueType.enumValueIndex)
                {
                    case AnyValue.ValueType.Int:
                        var intValue = value.FindPropertyRelative("intValue");
                        EditorGUI.PropertyField(valueRect, intValue, GUIContent.none);
                        break;
                    
                    case AnyValue.ValueType.Float:
                        var floatValue = value.FindPropertyRelative("floatValue");
                        EditorGUI.PropertyField(valueRect, floatValue, GUIContent.none);
                        break;
                        
                    case AnyValue.ValueType.Bool:
                        var boolValue = value.FindPropertyRelative("boolValue");
                        EditorGUI.PropertyField(valueRect, boolValue, GUIContent.none);
                        break;
                        
                    case AnyValue.ValueType.String:
                        var stringValue = value.FindPropertyRelative("stringValue");
                        EditorGUI.PropertyField(valueRect, stringValue, GUIContent.none);
                        break;
                        
                    case AnyValue.ValueType.Vector3:
                        var vector3Value = value.FindPropertyRelative("vector3Value");
                        EditorGUI.PropertyField(valueRect, vector3Value, GUIContent.none);
                        break;
                        
                    default:
                        // 新增枚举值但未更新 switch 时立即报错，而非静默忽略
                        // 这是防御性编程，防止编辑器扩展落后于数据结构演进
                        throw new ArgumentOutOfRangeException();
                }
            };
        }
        
        /// <summary>
        /// 重写检视面板绘制
        /// 完全替换默认 UI，仅显示自定义列表
        /// </summary>
        public override void OnInspectorGUI()
        {
            // 拉取最新序列化数据到内存缓存
            serializedObject.Update();
            
            // 绘制完整的可排序列表（含表头、元素、添加/删除按钮）
            entryList.DoLayoutList();
            
            // 将修改写回序列化对象，触发 Undo 记录和资产脏标记
            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif