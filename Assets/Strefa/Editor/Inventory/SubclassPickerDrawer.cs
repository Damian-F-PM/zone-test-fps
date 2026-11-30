using System;
using System.Collections.Generic;
using Strefa.Inventory;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Inventory
{
    /// <summary>
    /// Pole [SerializeReference] z menu wyboru klasy (np. komponenty przedmiotu). Rysuje dzieci ręcznie,
    /// bo PropertyField na tym samym polu wywołałby ten drawer w kółko.
    /// </summary>
    [CustomPropertyDrawer(typeof(SubclassPickerAttribute))]
    public sealed class SubclassPickerDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float h = EditorGUIUtility.singleLineHeight;
            if (property.propertyType != SerializedPropertyType.ManagedReference || !property.isExpanded) return h;
            foreach (var child in Children(property))
                h += EditorGUIUtility.standardVerticalSpacing + EditorGUI.GetPropertyHeight(child, true);
            return h;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.ManagedReference)
            {
                EditorGUI.LabelField(position, label.text, "[SubclassPicker] wymaga [SerializeReference]");
                return;
            }

            EditorGUI.BeginProperty(position, label, property);
            float line = EditorGUIUtility.singleLineHeight;
            var buttonRect = new Rect(position.x + EditorGUIUtility.labelWidth, position.y, position.width - EditorGUIUtility.labelWidth, line);
            object value = property.managedReferenceValue;
            string current = value == null ? "(brak — wybierz typ)" : ObjectNames.NicifyVariableName(value.GetType().Name);
            if (EditorGUI.DropdownButton(buttonRect, new GUIContent(current), FocusType.Keyboard))
                ShowMenu(buttonRect, property);

            var foldRect = new Rect(position.x, position.y, EditorGUIUtility.labelWidth, line);
            if (value != null) property.isExpanded = EditorGUI.Foldout(foldRect, property.isExpanded, label, true);
            else EditorGUI.LabelField(foldRect, label);

            if (value != null && property.isExpanded)
            {
                EditorGUI.indentLevel++;
                float y = position.y + line;
                foreach (var child in Children(property))
                {
                    y += EditorGUIUtility.standardVerticalSpacing;
                    float h = EditorGUI.GetPropertyHeight(child, true);
                    EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), child, true);
                    y += h;
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }

        private static void ShowMenu(Rect rect, SerializedProperty property)
        {
            var serializedObject = property.serializedObject;
            string path = property.propertyPath;
            var baseType = FieldBaseType(property);
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("(brak)"), false, () => Assign(serializedObject, path, null));
            if (baseType != null)
            {
                var types = new List<Type>();
                foreach (var t in TypeCache.GetTypesDerivedFrom(baseType))
                    if (!t.IsAbstract && !t.IsGenericType && !typeof(UnityEngine.Object).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
                        types.Add(t);
                types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                foreach (var t in types)
                {
                    var type = t;
                    menu.AddItem(new GUIContent(ObjectNames.NicifyVariableName(type.Name)), false,
                        () => Assign(serializedObject, path, Activator.CreateInstance(type)));
                }
            }
            menu.DropDown(rect);
        }

        private static void Assign(SerializedObject serializedObject, string path, object value)
        {
            serializedObject.Update();
            var p = serializedObject.FindProperty(path);
            if (p == null) return;
            p.managedReferenceValue = value;
            p.isExpanded = value != null;
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>managedReferenceFieldTypename = "Assembly Namespace.Type".</summary>
        private static Type FieldBaseType(SerializedProperty property)
        {
            string full = property.managedReferenceFieldTypename;
            if (string.IsNullOrEmpty(full)) return null;
            int space = full.IndexOf(' ');
            if (space < 0) return null;
            return Type.GetType($"{full.Substring(space + 1)}, {full.Substring(0, space)}");
        }

        private static IEnumerable<SerializedProperty> Children(SerializedProperty property)
        {
            var it = property.Copy();
            var end = property.GetEndProperty();
            if (!it.NextVisible(true)) yield break;
            while (!SerializedProperty.EqualContents(it, end))
            {
                yield return it.Copy();
                if (!it.NextVisible(false)) break;
            }
        }
    }
}
