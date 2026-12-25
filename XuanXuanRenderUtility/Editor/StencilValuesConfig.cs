using System;
using System.Collections.Generic;
using UnityEngine;

namespace NBShaderEditor
{
    [CreateAssetMenu(fileName = "ProjectStencilConfig", menuName = "NBShader/Stencil Values Config")]
    public class StencilValuesConfig : ScriptableObject
    {
        [Serializable]
        public class KeyStencilValues
        {
            public string key;
            public StencilValues Values = new StencilValues();
        }

        [SerializeField]
        public List<KeyStencilValues> Config = new List<KeyStencilValues>();

        public bool ContainsKey(string key)
        {
            return TryGetStencilValues(key, out _);
        }

        public bool TryGetStencilValues(string key, out StencilValues values)
        {
            values = null;
            if (string.IsNullOrEmpty(key) || Config == null)
            {
                return false;
            }

            for (int i = 0; i < Config.Count; i++)
            {
                KeyStencilValues item = Config[i];
                if (item != null && string.Equals(item.key, key, StringComparison.Ordinal))
                {
                    values = item.Values;
                    return values != null;
                }
            }

            return false;
        }

        public StencilValues GetStencilValues(string key)
        {
            if (TryGetStencilValues(key, out StencilValues values))
            {
                return values;
            }

            Debug.LogError("StencilValuesConfig: 不存在Key " + key, this);
            return null;
        }

        public int GetKeyIndex(string key)
        {
            if (string.IsNullOrEmpty(key) || Config == null)
            {
                return -1;
            }

            for (int i = 0; i < Config.Count; i++)
            {
                KeyStencilValues item = Config[i];
                if (item != null && string.Equals(item.key, key, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        public string GetKeyByIndex(int index)
        {
            if (Config == null || index < 0 || index >= Config.Count)
            {
                return string.Empty;
            }

            return Config[index] != null ? Config[index].key ?? string.Empty : string.Empty;
        }

        public StencilValues this[string key] => GetStencilValues(key);
    }
}
