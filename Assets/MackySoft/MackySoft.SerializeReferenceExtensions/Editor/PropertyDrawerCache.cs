using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MackySoft.SerializeReferenceExtensions.Editor
{
    public static class PropertyDrawerCache
    {
        private static readonly FieldInfo AttributeField = typeof(PropertyDrawer).GetField("m_Attribute", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo FieldInfoField = typeof(PropertyDrawer).GetField("m_FieldInfo", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo PreferredLabelField = typeof(PropertyDrawer).GetField("m_PreferredLabel", BindingFlags.Instance | BindingFlags.NonPublic);
        
        private static readonly Dictionary<Type, PropertyDrawer> Caches = new Dictionary<Type, PropertyDrawer>();
        private static readonly Dictionary<Type, PropertyDrawer> CacheByAttribute = new Dictionary<Type, PropertyDrawer>();

        private static Type GetPropertyType (SerializedProperty property)
        {
            if (property.propertyType == SerializedPropertyType.ManagedReference)
            {
                return ManagedReferenceUtility.GetType(property.managedReferenceFullTypename);
            }

            FieldInfo propertyField = property.GetFieldInfo();
            return propertyField.FieldType;
        }
        
        public static bool TryGetPropertyDrawer (SerializedProperty property, out PropertyDrawer drawer)
        {
            Type type = GetPropertyType(property);
            if (type == null)
            {
                drawer = null;
                return false;
            }
            
            if (!Caches.TryGetValue(type, out drawer))
            {
                Type drawerType = GetCustomPropertyDrawerType(type);
                drawer = (drawerType != null) ? (PropertyDrawer)Activator.CreateInstance(drawerType) : null;

                if (drawer != null)
                {
                    InitPropertyDrawer(drawer, property.GetFieldInfo(), null, property);
                }

                Caches.Add(type, drawer);
            }
            return (drawer != null);
        }

        public static bool TryGetAttributeDrawer (SerializedProperty property, out PropertyDrawer drawer)
        {
            FieldInfo field = property.GetFieldInfo();
            
            IEnumerable<PropertyAttribute> attributes = field.GetCustomAttributes<PropertyAttribute>(true);

            foreach (PropertyAttribute attribute in attributes)
            {
                if (attribute is SubclassSelectorAttribute)
                {
                    // Don't consider SubclassSelector, or we could enter an infinite loop.
                    continue;
                }
                if (TryGetAttributeDrawerCached(property, attribute, out drawer))
                {
                    return true;
                }
            }
            drawer = null;
            return false;
        }

        private static bool TryGetAttributeDrawerCached (SerializedProperty property, PropertyAttribute attribute, out PropertyDrawer drawer)
        {
            Type attributeType = attribute.GetType();
            if (!CacheByAttribute.TryGetValue(attributeType, out drawer))
            {
                // Unity doesn't consider interfaces attached to attributes for rendering
                Type drawerType = GetCustomPropertyDrawerByTypeAndInterfaces(attributeType, Type.EmptyTypes);
                drawer = (drawerType != null) ? (PropertyDrawer) Activator.CreateInstance(drawerType) : null;

                if (drawer != null)
                {
                    InitPropertyDrawer(drawer, property.GetFieldInfo(), attribute, property);
                }
                
                CacheByAttribute.Add(attributeType, drawer);
            }
            return (drawer != null);
        }

        private static void InitPropertyDrawer (PropertyDrawer drawer, FieldInfo fieldInfo, PropertyAttribute attribute,
            SerializedProperty property)
        {
            FieldInfoField.SetValue(drawer, fieldInfo);
            AttributeField.SetValue(drawer, attribute);
            PreferredLabelField.SetValue(drawer, property.displayName);
        }
        
        private static Type GetCustomPropertyDrawerByTypeAndInterfaces (Type type, Type[] interfaceTypes)
        {
            var types = TypeCache.GetTypesWithAttribute<CustomPropertyDrawer>();
            foreach (Type drawerType in types)
            {
                var customPropertyDrawerAttributes = drawerType.GetCustomAttributes(typeof(CustomPropertyDrawer), true);
                foreach (CustomPropertyDrawer customPropertyDrawer in customPropertyDrawerAttributes)
                {
                    var field = customPropertyDrawer.GetType().GetField("m_Type", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (field != null)
                    {
                        var fieldType = field.GetValue(customPropertyDrawer) as Type;
                        if (fieldType != null)
                        {
                            if (fieldType == type)
                            {
                                return drawerType;
                            }

                            // If the property drawer also allows for being applied to child classes, check if they match
                            var useForChildrenField = customPropertyDrawer.GetType().GetField("m_UseForChildren", BindingFlags.NonPublic | BindingFlags.Instance);
                            if (useForChildrenField != null)
                            {
                                object useForChildrenValue = useForChildrenField.GetValue(customPropertyDrawer);
                                if (useForChildrenValue is bool && (bool)useForChildrenValue)
                                {
                                    // Check interfaces
                                    if (Array.Exists(interfaceTypes, interfaceType => interfaceType == fieldType))
                                    {
                                        return drawerType;
                                    }

                                    // Check derived types
                                    Type baseType = type.BaseType;
                                    while (baseType != null)
                                    {
                                        if (baseType == fieldType)
                                        {
                                            return drawerType;
                                        }

                                        baseType = baseType.BaseType;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return null;
        }
        
        private static Type GetCustomPropertyDrawerType (Type type)
            => GetCustomPropertyDrawerByTypeAndInterfaces(type, type.GetInterfaces());
    }
}