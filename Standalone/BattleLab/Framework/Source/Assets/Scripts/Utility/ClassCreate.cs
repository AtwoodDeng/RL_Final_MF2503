using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace Game.Hotfix
{
    [AttributeUsage(AttributeTargets.Class,AllowMultiple = false)]
    public abstract class TypeKeyAttribute : Attribute
    {
        /**映射Key 为空时，按标签对象Type名处理*/
        public string MapKey { get; protected set; }
        
        protected TypeKeyAttribute(string mapKey = null)
        {
            this.MapKey = mapKey;
        }
    }
    
    public static class AttributeTypeManager
    {
        static Dictionary<Type, Dictionary<string, Type>> AttributeTypeMap = new();
        public static Dictionary<string, Type> GetAttributeBindTypes(Type key)
        {
            if (AttributeTypeMap.TryGetValue(key, out var dict))
            {
                return dict;
            }
            return null;
        }

        /// <summary>
        /// 收集所有标签信息
        /// </summary>
        public static void LoadAttributeTypes()
        {
            if (AttributeTypeMap.Count > 0)
            {
                return;
            }

            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var assembly in assemblies)
            {
                var types = assembly.GetTypes();
                foreach (var type in types)
                {
                    //对有标签的的类进行标记 标签的MapKey作为映射Key
                    var att = type.GetCustomAttribute<TypeKeyAttribute>();
                    if (att != null)
                    {
                        var bindType = att.GetType();
                        if (!AttributeTypeMap.ContainsKey(bindType))
                        {
                            AttributeTypeMap.Add(bindType,new Dictionary<string, Type>());
                        }
                        var recordKey = att.MapKey ?? type.Name;
                        AttributeTypeMap[bindType].Add(recordKey,type);
                        // Debug.Log($"LoadAttributeTypes -> type {type.FullName} record as {recordKey}");
                    }
                }
            }
        }
    }
    
    /// <summary>
    /// 反射创建对象 并且进行缓存
    /// </summary>
    public static class ReflectionCreate
    {
        static Dictionary<Type, Func<object>> CreatorMap = new();

        public static object Create(Type type)
        {
            return Activator.CreateInstance(type);
            //下面的方法安卓打包后会显示平台不支持？
            /*
            if (CreatorMap.TryGetValue(type, out var emitCreator) == false)
            {
                //type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, (Binder) null, new Type[] { }, (ParameterModifier[]) null);
                ConstructorInfo cons = type.GetConstructor(new Type[] { });
                DynamicMethod dynMet = new DynamicMethod(
                    name: $"_{Guid.NewGuid():N}", returnType: type, parameterTypes: null);
                var gen = dynMet.GetILGenerator();
                gen.Emit(OpCodes.Newobj, cons);
                gen.Emit(OpCodes.Ret);
                emitCreator = dynMet.CreateDelegate(typeof(Func<object>)) as Func<object>;
                CreatorMap.Add(type, emitCreator);
            }
            return emitCreator.Invoke();
            */
        }
    }


    #region IParamInitByString

    public class TypeParamCreateAttribute : TypeKeyAttribute
    {
        public TypeParamCreateAttribute(string mapKey) : base(mapKey)
        {
            
        }
    }

    public class TypeParamCreator
    {
        public static TypeParamCreator Instance { get; private set; } = new();
        protected Dictionary<string, Type> TemplateTypeMap { get; private set; }
        public TypeParamCreator()
        {
            TemplateTypeMap = AttributeTypeManager.GetAttributeBindTypes(typeof(TypeParamCreateAttribute));
        }
        public object CreateInstance(string key, string param)
        {
            if (TemplateTypeMap.TryGetValue(key, out var realType))
            {
                var obj = ReflectionCreate.Create(realType);
                if (obj is IParamInitByStringReflect initByStringReflect)
                {
                    var fields = realType.GetFields(BindingFlags.Public);
                    var prr = param.Split("#");
                    for (int i = 0; i < fields.Length; i++)
                    {
                        var field = fields[i];
                        string stringParam = prr[i];
                        object value = null;
                        var fieldDeclaringType = field.DeclaringType;
                        if (fieldDeclaringType == typeof(float))
                        {
                            value = float.Parse(stringParam);
                        }
                        else if (fieldDeclaringType == typeof(int))
                        {
                            value = int.Parse(stringParam);
                        }
                        else if (fieldDeclaringType == typeof(string))
                        {
                            value = stringParam;
                        }else if (fieldDeclaringType == typeof(bool))
                        {
                            value = bool.Parse(stringParam);
                        }
                        else
                        {
                            Debug.LogError($"未支持的 {realType.Name}.{fieldDeclaringType} - {stringParam}");
                        }
                        field.SetValue(obj, value);
                    }
                }
                else if (obj is IParamInitByString initByString)
                {
                    initByString.ParamInitByString(param);
                }
                return obj;
            }
            else
            {
                Debug.LogError($"标签映射对象实例化失败 {key} {param}");
            }
            return null;
        }

        public T CreateInstance<T>(string key, string param) where T: class, IParamInitByString
        {
            return CreateInstance(key,param) as T;
        }
    }
    #endregion
    
}