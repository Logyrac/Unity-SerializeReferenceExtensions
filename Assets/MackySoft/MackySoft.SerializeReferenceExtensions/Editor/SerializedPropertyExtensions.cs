using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MackySoft.SerializeReferenceExtensions.Editor
{
    public static class SerializedPropertyExtensions
    {
        private const BindingFlags FieldFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
        public static IEnumerable<SerializedProperty> GetChildProperties (this SerializedProperty parent, int depth = 1)
        {
            parent = parent.Copy();

            int depthOfParent = parent.depth;
            var enumerator = parent.GetEnumerator();

            while (enumerator.MoveNext())
            {
                if (enumerator.Current is not SerializedProperty childProperty)
                {
                    continue;
                }
                if (childProperty.depth > (depthOfParent + depth))
                {
                    continue;
                }
                yield return childProperty.Copy();
            }
        }

        public static T GetAttribute<T> (this SerializedProperty property) where T : Attribute
        {
            FieldInfo fieldInfo = property.GetFieldInfo();
            return fieldInfo?.GetCustomAttribute<T>();
        }
        
        public static FieldInfo GetFieldInfo(this SerializedProperty property)
        {
            if (property == null)
            {
                throw new ArgumentNullException(nameof(property));
            }
            object currentObject = property.serializedObject.targetObject;
            Type currentType = currentObject.GetType();
            
            string[] pathSegments = property.propertyPath.Split('.');
            FieldInfo fieldInfo = null;

            string debug = $"querying path: '{property.propertyPath}' of {currentType.Name}\n";

            for (int i = 0; i < pathSegments.Length; i++)
            {
                string segment = pathSegments[i];

                // Handle array path format "Array.data[n]"
                if (segment == "Array" && i + 1 < pathSegments.Length && pathSegments[i + 1].StartsWith("data["))
                {
                    Type previousType = currentType;
                    string arrayIndexStr = pathSegments[i + 1].Substring("data[".Length).TrimEnd(']');
                    int arrayIndex = int.Parse(arrayIndexStr);
                    
                    if (currentObject is IList list)
                    {
                        currentObject = list[arrayIndex];
                        if (currentObject == null)
                        {
                            Debug.Log(debug);
                            return null;
                        }
                        currentType = currentObject.GetType();
                    }

                    debug += $"  Found array of type {currentType?.Name ?? "None"}. Next segment: '{(pathSegments.Length >= i + 3 ? pathSegments[i + 2] : "")}'";
                    
                    if (currentType == null)
                    {
                        throw new Exception($"Could not find array type for '{pathSegments[i - 1]}' of type {previousType}");
                    }
                    i++;
                    
                    continue;
                }
                
                fieldInfo = currentType.GetField(segment, FieldFlags);
            
                debug += $"  Found field of type {fieldInfo?.Name ?? "None"}. Next segment: '{(pathSegments.Length >= i + 2 ? pathSegments[i + 1] : "")}'";

                if (fieldInfo == null)
                {
                    Debug.Log(debug);
                    return null;
                }
                
                currentObject = fieldInfo.GetValue(currentObject);
                if (currentObject == null)
                {
                    if (i + 1 == pathSegments.Length) return fieldInfo;
                    return null;
                }
                currentType = currentObject.GetType();
            }

            if (fieldInfo == null)
            {
                Debug.Log(debug);
            }
            return fieldInfo;
        }
    }
}