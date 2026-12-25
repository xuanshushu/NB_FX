using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NBShaderEditor
{
    [Serializable]
    public class StencilValues
    {
        public bool OverrideQueue = false;
        public int DefaultQueue = 3100;
        [BinaryInt(8, true, 2)] public int Ref = 0;
        public CompareFunction Comp = CompareFunction.Always;
        public StencilOp Pass = StencilOp.Keep;
        public StencilOp Fail = StencilOp.Keep;
        public StencilOp ZFail = StencilOp.Keep;
        [BinaryInt(8, true, 1)] public int ReadMask = 255;
        [BinaryInt(8, true, 1)] public int WriteMask = 255;
    }

    public static class StencilTestHelper
    {
        public const string DefaultConfigAssetPath =
            "Packages/com.xuanxuan.nb.fx/XuanXuanRenderUtility/Shader/StencilConfig.asset";

        public const string MaterialStencilKeyTag = "NBStencilKey";
        public const string MaterialStencilQueueLockedTag = "NBStencilQueueLocked";
        public const string MaterialStencilOwnerGroupTag = "NBStencilOwnerGroup";
        public const string ManualKey = "__NB_STENCIL_MANUAL__";

        public static class BuiltinKeys
        {
            public const string Default = "ParticleBaseDefault";
            public const string Disturbance = "Disturbance";
            public const string Portal = "ParticleBasePortal";
            public const string PortalMask = "ParticleBasePortalMask";
            public const string Decal = "ParticleBaseDecal";
            public const string WithoutPlayer = "ParticleWithoutPlayer";
        }

        public sealed class ResolvedStencilEntry
        {
            public string Key { get; }
            public StencilValues Values { get; }
            public StencilValuesConfig SourceConfig { get; }
            public bool IsBuiltin { get; }

            public ResolvedStencilEntry(
                string key,
                StencilValues values,
                StencilValuesConfig sourceConfig,
                bool isBuiltin)
            {
                Key = key;
                Values = values;
                SourceConfig = sourceConfig;
                IsBuiltin = isBuiltin;
            }
        }

        public sealed class DuplicateKeyConflict
        {
            public string Key { get; }
            public StencilValuesConfig IgnoredConfig { get; }
            public bool ShadowsBuiltin { get; }

            public DuplicateKeyConflict(string key, StencilValuesConfig ignoredConfig, bool shadowsBuiltin)
            {
                Key = key;
                IgnoredConfig = ignoredConfig;
                ShadowsBuiltin = shadowsBuiltin;
            }
        }

        public sealed class StencilOwnerRule
        {
            private readonly string _key;
            private readonly Func<string> _keyProvider;

            public string GroupId { get; }
            public Func<string> DisplayNameProvider { get; }
            public string Key => _keyProvider != null ? _keyProvider() : _key;
            public int Priority { get; }
            public Func<Material, bool> IsActive { get; }

            public string DisplayName => DisplayNameProvider != null ? DisplayNameProvider() : GroupId;

            public StencilOwnerRule(
                string groupId,
                Func<string> displayNameProvider,
                string key,
                int priority,
                Func<Material, bool> isActive)
            {
                GroupId = groupId;
                DisplayNameProvider = displayNameProvider;
                _key = key;
                Priority = priority;
                IsActive = isActive;
            }

            public StencilOwnerRule(
                string groupId,
                Func<string> displayNameProvider,
                Func<string> keyProvider,
                int priority,
                Func<Material, bool> isActive)
            {
                GroupId = groupId;
                DisplayNameProvider = displayNameProvider;
                _keyProvider = keyProvider;
                Priority = priority;
                IsActive = isActive;
            }
        }

        public sealed class StencilSyncResult
        {
            public StencilOwnerRule ActiveOwner { get; internal set; }
            public List<StencilOwnerRule> ActiveOwners { get; } = new List<StencilOwnerRule>();
            public bool IsManual { get; internal set; }
            public bool IsMissingKey { get; internal set; }
            public string AppliedKey { get; internal set; } = string.Empty;
            public StencilValuesConfig SourceConfig { get; internal set; }
            public bool QueueLocked { get; internal set; }
            public int LockedQueue { get; internal set; }
        }

        public class StencilPropertyNames
        {
            public string customStencilTest = "_CustomStencilTest";
            public string stencil = "_Stencil";
            public string stencilComp = "_StencilComp";
            public string stencilOp = "_StencilOp";
            public string stencilWriteMask = "_StencilWriteMask";
            public string stencilReadMask = "_StencilReadMask";
            public string stencilZFail = "_StencilZFail";
            public string stencilFail = "_StencilFail";

            public StencilPropertyNames()
            {
            }

            public StencilPropertyNames(
                string stencilName,
                string stencilCompName,
                string stencilOpName,
                string stencilWriteMaskName,
                string stencilReadMaskName,
                string stencilZFailName,
                string stencilFailName,
                string customStencilTestName = null)
            {
                if (!string.IsNullOrEmpty(stencilName)) stencil = stencilName;
                if (!string.IsNullOrEmpty(stencilCompName)) stencilComp = stencilCompName;
                if (!string.IsNullOrEmpty(stencilOpName)) stencilOp = stencilOpName;
                if (!string.IsNullOrEmpty(stencilWriteMaskName)) stencilWriteMask = stencilWriteMaskName;
                if (!string.IsNullOrEmpty(stencilReadMaskName)) stencilReadMask = stencilReadMaskName;
                if (!string.IsNullOrEmpty(stencilZFailName)) stencilZFail = stencilZFailName;
                if (!string.IsNullOrEmpty(stencilFailName)) stencilFail = stencilFailName;
                if (!string.IsNullOrEmpty(customStencilTestName)) customStencilTest = customStencilTestName;
            }
        }

        private static readonly StencilPropertyNames DefaultStencilPropertyNames = new StencilPropertyNames();
        private static readonly StencilValues SafeDefaultValues = new StencilValues
        {
            OverrideQueue = false,
            DefaultQueue = 3100,
            Ref = 0,
            Comp = CompareFunction.Always,
            Pass = StencilOp.Keep,
            Fail = StencilOp.Keep,
            ZFail = StencilOp.Keep,
            ReadMask = 255,
            WriteMask = 255
        };

        private static StencilValuesConfig s_DefaultConfig;
        private static bool s_LoggedMissingDefaultConfig;

        public static StencilValuesConfig DefaultConfig
        {
            get
            {
                if (s_DefaultConfig == null)
                {
                    s_DefaultConfig = AssetDatabase.LoadAssetAtPath<StencilValuesConfig>(DefaultConfigAssetPath);
                    if (s_DefaultConfig == null && !s_LoggedMissingDefaultConfig)
                    {
                        s_LoggedMissingDefaultConfig = true;
                        Debug.LogError("StencilTestHelper: 缺少 NB 默认模板配置资产: " + DefaultConfigAssetPath);
                    }
                    else if (s_DefaultConfig != null)
                    {
                        s_LoggedMissingDefaultConfig = false;
                    }
                }

                return s_DefaultConfig;
            }
        }

        public static StencilValuesConfig ProjectConfig => NBFXProjectSettings.ProjectStencilConfig;

        public static string GetStencilWithoutPlayerKey()
        {
            string configuredKey = NBFXProjectSettings.StencilWithoutPlayerKey;
            if (!string.IsNullOrEmpty(configuredKey) && TryGetEntry(configuredKey, out _))
            {
                return configuredKey;
            }

            return BuiltinKeys.WithoutPlayer;
        }

        public static void ClearCache()
        {
            s_DefaultConfig = null;
            s_LoggedMissingDefaultConfig = false;
        }

        public static List<ResolvedStencilEntry> GetAllEntries()
        {
            BuildMergedEntries(out List<ResolvedStencilEntry> entries, out _);
            return entries;
        }

        public static List<DuplicateKeyConflict> GetDuplicateKeyConflicts()
        {
            BuildMergedEntries(out _, out List<DuplicateKeyConflict> conflicts);
            return conflicts;
        }

        public static void GetMergedConfigData(
            out List<ResolvedStencilEntry> entries,
            out List<DuplicateKeyConflict> conflicts)
        {
            BuildMergedEntries(out entries, out conflicts);
        }

        public static bool TryGetEntry(string key, out ResolvedStencilEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            BuildMergedEntries(out List<ResolvedStencilEntry> entries, out _);
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].Key, key, StringComparison.Ordinal))
                {
                    entry = entries[i];
                    return true;
                }
            }

            return false;
        }

        public static string GetMaterialStencilKey(Material mat)
        {
            if (mat == null)
            {
                return string.Empty;
            }

            return mat.GetTag(MaterialStencilKeyTag, false, string.Empty);
        }

        public static void SetMaterialStencilKey(Material mat, string key, bool recordUndo = true)
        {
            if (mat == null)
            {
                return;
            }

            string normalizedKey = key ?? string.Empty;
            if (string.Equals(GetMaterialStencilKey(mat), normalizedKey, StringComparison.Ordinal))
            {
                return;
            }

            if (recordUndo)
            {
                Undo.RecordObject(mat, "Set Material Stencil Key");
            }

            mat.SetOverrideTag(MaterialStencilKeyTag, normalizedKey);
            EditorUtility.SetDirty(mat);
        }

        public static bool IsMaterialQueueLockedByStencil(Material mat)
        {
            if (mat == null)
            {
                return false;
            }

            return string.Equals(mat.GetTag(MaterialStencilQueueLockedTag, false, string.Empty), "1", StringComparison.Ordinal);
        }

        public static string GetMaterialStencilOwnerGroup(Material mat)
        {
            if (mat == null)
            {
                return string.Empty;
            }

            return mat.GetTag(MaterialStencilOwnerGroupTag, false, string.Empty);
        }

        public static void SetMaterialStencilOwnerGroup(Material mat, string ownerGroupId, bool recordUndo = true)
        {
            if (mat == null)
            {
                return;
            }

            string normalized = ownerGroupId ?? string.Empty;
            if (string.Equals(GetMaterialStencilOwnerGroup(mat), normalized, StringComparison.Ordinal))
            {
                return;
            }

            if (recordUndo)
            {
                Undo.RecordObject(mat, "Set Material Stencil Owner");
            }

            mat.SetOverrideTag(MaterialStencilOwnerGroupTag, normalized);
            EditorUtility.SetDirty(mat);
        }

        public static bool ApplyKey(
            Material mat,
            string key,
            out StencilValues appliedValues,
            out StencilValuesConfig sourceConfig,
            StencilPropertyNames propertyNames = null,
            bool recordUndo = true,
            Func<Material, int> fallbackQueueProvider = null)
        {
            bool applied = ApplyKeyInternal(mat, key, out appliedValues, out sourceConfig, propertyNames, recordUndo);
            if (applied && appliedValues != null && !appliedValues.OverrideQueue)
            {
                UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
            }

            return applied;
        }

        private static bool ApplyKeyInternal(
            Material mat,
            string key,
            out StencilValues appliedValues,
            out StencilValuesConfig sourceConfig,
            StencilPropertyNames propertyNames,
            bool recordUndo)
        {
            appliedValues = null;
            sourceConfig = null;
            if (mat == null)
            {
                return false;
            }

            propertyNames ??= DefaultStencilPropertyNames;

            if (TryGetEntry(key, out ResolvedStencilEntry entry))
            {
                appliedValues = entry.Values;
                sourceConfig = entry.SourceConfig;
                ApplyValuesToMaterial(mat, entry.Key, entry.Values, propertyNames, recordUndo);
                return true;
            }

            if (string.Equals(key, BuiltinKeys.Default, StringComparison.Ordinal))
            {
                appliedValues = SafeDefaultValues;
                sourceConfig = DefaultConfig;
                ApplyValuesToMaterial(mat, BuiltinKeys.Default, SafeDefaultValues, propertyNames, recordUndo);
                return true;
            }

            Debug.LogError($"StencilTestHelper: 无法为材质 {mat.name} 设置模板参数，找不到 Key \"{key}\"", mat);
            return false;
        }

        public static bool ApplyKey(
            Material mat,
            string key,
            StencilPropertyNames propertyNames = null,
            bool recordUndo = true)
        {
            return ApplyKey(mat, key, out _, out _, propertyNames, recordUndo);
        }

        public static StencilSyncResult EvaluateOwnership(
            Material mat,
            IReadOnlyList<StencilOwnerRule> rules,
            StencilPropertyNames propertyNames = null)
        {
            propertyNames ??= DefaultStencilPropertyNames;
            var result = new StencilSyncResult();
            if (mat == null)
            {
                return result;
            }

            if (rules != null)
            {
                for (int i = 0; i < rules.Count; i++)
                {
                    StencilOwnerRule rule = rules[i];
                    if (rule?.IsActive != null && rule.IsActive(mat))
                    {
                        result.ActiveOwners.Add(rule);
                        if (result.ActiveOwner == null || rule.Priority > result.ActiveOwner.Priority)
                        {
                            result.ActiveOwner = rule;
                        }
                    }
                }
            }

            if (result.ActiveOwner != null)
            {
                result.AppliedKey = result.ActiveOwner.Key;
                if (TryGetEntry(result.ActiveOwner.Key, out ResolvedStencilEntry entry))
                {
                    result.SourceConfig = entry.SourceConfig;
                    result.QueueLocked = entry.Values.OverrideQueue;
                    result.LockedQueue = entry.Values.DefaultQueue;
                }
                else
                {
                    result.IsMissingKey = true;
                }

                return result;
            }

            bool ownedByStaleFeature = !string.IsNullOrEmpty(GetMaterialStencilOwnerGroup(mat));
            bool customEnabled = !ownedByStaleFeature &&
                                 !string.IsNullOrEmpty(propertyNames.customStencilTest) &&
                                 mat.HasProperty(propertyNames.customStencilTest) &&
                                 mat.GetFloat(propertyNames.customStencilTest) > 0.5f;

            if (!customEnabled)
            {
                result.AppliedKey = BuiltinKeys.Default;
                if (TryGetEntry(BuiltinKeys.Default, out ResolvedStencilEntry defaultEntry))
                {
                    result.SourceConfig = defaultEntry.SourceConfig;
                    result.QueueLocked = defaultEntry.Values.OverrideQueue;
                    result.LockedQueue = defaultEntry.Values.DefaultQueue;
                }

                return result;
            }

            string savedKey = GetMaterialStencilKey(mat);
            if (string.IsNullOrEmpty(savedKey) ||
                string.Equals(savedKey, ManualKey, StringComparison.Ordinal))
            {
                result.IsManual = true;
                result.AppliedKey = ManualKey;
                return result;
            }

            if (!TryGetEntry(savedKey, out ResolvedStencilEntry savedEntry))
            {
                result.IsMissingKey = true;
                result.AppliedKey = savedKey;
                result.QueueLocked = IsMaterialQueueLockedByStencil(mat);
                result.LockedQueue = mat.renderQueue;
                return result;
            }

            result.AppliedKey = savedEntry.Key;
            result.SourceConfig = savedEntry.SourceConfig;
            result.QueueLocked = savedEntry.Values.OverrideQueue;
            result.LockedQueue = savedEntry.Values.DefaultQueue;
            return result;
        }

        public static StencilSyncResult SyncMaterial(
            Material mat,
            IReadOnlyList<StencilOwnerRule> rules,
            Func<Material, int> fallbackQueueProvider = null,
            StencilPropertyNames propertyNames = null,
            bool recordUndo = false)
        {
            propertyNames ??= DefaultStencilPropertyNames;
            StencilSyncResult result = EvaluateOwnership(mat, rules, propertyNames);
            if (mat == null)
            {
                return result;
            }

            if (result.ActiveOwner != null)
            {
                SetMaterialStencilOwnerGroup(mat, result.ActiveOwner.GroupId, recordUndo);
                SetFloatIfDifferent(mat, propertyNames.customStencilTest, 1f, recordUndo);
                if (ApplyKeyInternal(mat, result.ActiveOwner.Key, out StencilValues values, out StencilValuesConfig source, propertyNames, recordUndo))
                {
                    result.SourceConfig = source;
                    result.QueueLocked = values.OverrideQueue;
                    result.LockedQueue = values.DefaultQueue;
                    result.IsMissingKey = false;
                    if (!values.OverrideQueue)
                    {
                        UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
                    }
                }
                else
                {
                    result.QueueLocked = false;
                    result.IsMissingKey = true;
                    UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
                }

                return result;
            }

            if (!string.IsNullOrEmpty(GetMaterialStencilOwnerGroup(mat)))
            {
                SetMaterialStencilOwnerGroup(mat, string.Empty, recordUndo);
                SetFloatIfDifferent(mat, propertyNames.customStencilTest, 0f, recordUndo);
            }

            bool customEnabled = !string.IsNullOrEmpty(propertyNames.customStencilTest) &&
                                 mat.HasProperty(propertyNames.customStencilTest) &&
                                 mat.GetFloat(propertyNames.customStencilTest) > 0.5f;

            if (!customEnabled)
            {
                result.IsManual = false;
                result.IsMissingKey = false;
                result.AppliedKey = BuiltinKeys.Default;
                if (ApplyKeyInternal(mat, BuiltinKeys.Default, out StencilValues defaultValues, out StencilValuesConfig source, propertyNames, recordUndo))
                {
                    result.SourceConfig = source;
                    result.QueueLocked = defaultValues.OverrideQueue;
                    result.LockedQueue = defaultValues.DefaultQueue;
                    if (!defaultValues.OverrideQueue)
                    {
                        UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
                    }
                }
                else
                {
                    result.QueueLocked = false;
                    UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
                }

                return result;
            }

            if (result.IsMissingKey)
            {
                // Preserve missing project key during passive sync so temporary config swaps do not erase it.
                return result;
            }

            if (result.IsManual)
            {
                SetMaterialStencilKey(mat, ManualKey, recordUndo);
                result.QueueLocked = false;
                UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
                return result;
            }

            if (ApplyKeyInternal(mat, result.AppliedKey, out StencilValues customValues, out StencilValuesConfig customSource, propertyNames, recordUndo))
            {
                result.SourceConfig = customSource;
                result.QueueLocked = customValues.OverrideQueue;
                result.LockedQueue = customValues.DefaultQueue;
                if (!customValues.OverrideQueue)
                {
                    UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
                }
            }
            else
            {
                result.QueueLocked = false;
                UnlockQueueIfNeeded(mat, fallbackQueueProvider, recordUndo);
            }

            return result;
        }

        public static void SetMaterialStencil(
            Material mat,
            string stencilConfigKey,
            StencilValuesConfig stencilValuesConfig,
            out int defaultQueue,
            StencilPropertyNames stencilPropertyNames = null)
        {
            if (mat == null)
            {
                defaultQueue = 0;
                return;
            }

            stencilPropertyNames ??= DefaultStencilPropertyNames;

            if (stencilValuesConfig == null)
            {
                Debug.LogError(mat.name + ": 缺少模板预设,设置Stencil失败", mat);
                defaultQueue = mat.renderQueue;
                return;
            }

            if (stencilValuesConfig.TryGetStencilValues(stencilConfigKey, out StencilValues stencilValues))
            {
                ApplyValuesToMaterial(mat, stencilConfigKey, stencilValues, stencilPropertyNames, recordUndo: true);
                if (!stencilValues.OverrideQueue)
                {
                    UnlockQueueIfNeeded(mat, null, recordUndo: true);
                }
                defaultQueue = stencilValues.DefaultQueue;
            }
            else
            {
                Debug.LogError($"无法设置材质模板参数，因为没有配置模板值 Key \"{stencilConfigKey}\"", mat);
                defaultQueue = mat.renderQueue;
            }
        }

        private static void BuildMergedEntries(
            out List<ResolvedStencilEntry> entries,
            out List<DuplicateKeyConflict> conflicts)
        {
            entries = new List<ResolvedStencilEntry>();
            conflicts = new List<DuplicateKeyConflict>();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var builtinKeys = new HashSet<string>(StringComparer.Ordinal);

            StencilValuesConfig defaultConfig = DefaultConfig;
            if (defaultConfig != null && defaultConfig.Config != null)
            {
                for (int i = 0; i < defaultConfig.Config.Count; i++)
                {
                    StencilValuesConfig.KeyStencilValues item = defaultConfig.Config[i];
                    if (item == null || string.IsNullOrWhiteSpace(item.key) || item.Values == null)
                    {
                        continue;
                    }

                    if (!seenKeys.Add(item.key))
                    {
                        conflicts.Add(new DuplicateKeyConflict(item.key, defaultConfig, shadowsBuiltin: true));
                        continue;
                    }

                    builtinKeys.Add(item.key);
                    entries.Add(new ResolvedStencilEntry(item.key, item.Values, defaultConfig, isBuiltin: true));
                }
            }

            StencilValuesConfig projectConfig = ProjectConfig;
            if (projectConfig != null && projectConfig != defaultConfig && projectConfig.Config != null)
            {
                for (int i = 0; i < projectConfig.Config.Count; i++)
                {
                    StencilValuesConfig.KeyStencilValues item = projectConfig.Config[i];
                    if (item == null || string.IsNullOrWhiteSpace(item.key) || item.Values == null)
                    {
                        continue;
                    }

                    if (!seenKeys.Add(item.key))
                    {
                        conflicts.Add(new DuplicateKeyConflict(
                            item.key,
                            projectConfig,
                            shadowsBuiltin: builtinKeys.Contains(item.key)));
                        continue;
                    }

                    entries.Add(new ResolvedStencilEntry(item.key, item.Values, projectConfig, isBuiltin: false));
                }
            }
        }

        private static void ApplyValuesToMaterial(
            Material mat,
            string key,
            StencilValues stencilValues,
            StencilPropertyNames names,
            bool recordUndo)
        {
            bool changed =
                NeedsFloatChange(mat, names.stencil, stencilValues.Ref) ||
                NeedsFloatChange(mat, names.stencilComp, (float)stencilValues.Comp) ||
                NeedsFloatChange(mat, names.stencilOp, (float)stencilValues.Pass) ||
                NeedsFloatChange(mat, names.stencilWriteMask, stencilValues.WriteMask) ||
                NeedsFloatChange(mat, names.stencilReadMask, stencilValues.ReadMask) ||
                NeedsFloatChange(mat, names.stencilZFail, (float)stencilValues.ZFail) ||
                NeedsFloatChange(mat, names.stencilFail, (float)stencilValues.Fail) ||
                !string.Equals(GetMaterialStencilKey(mat), key ?? string.Empty, StringComparison.Ordinal) ||
                (stencilValues.OverrideQueue && (mat.renderQueue != stencilValues.DefaultQueue || !IsMaterialQueueLockedByStencil(mat)));

            if (!changed)
            {
                return;
            }

            if (recordUndo)
            {
                Undo.RecordObject(mat, "Apply Stencil Preset");
            }

            SetFloatRaw(mat, names.stencil, stencilValues.Ref);
            SetFloatRaw(mat, names.stencilComp, (float)stencilValues.Comp);
            SetFloatRaw(mat, names.stencilOp, (float)stencilValues.Pass);
            SetFloatRaw(mat, names.stencilWriteMask, stencilValues.WriteMask);
            SetFloatRaw(mat, names.stencilReadMask, stencilValues.ReadMask);
            SetFloatRaw(mat, names.stencilZFail, (float)stencilValues.ZFail);
            SetFloatRaw(mat, names.stencilFail, (float)stencilValues.Fail);
            mat.SetOverrideTag(MaterialStencilKeyTag, key ?? string.Empty);

            if (stencilValues.OverrideQueue)
            {
                mat.renderQueue = stencilValues.DefaultQueue;
                mat.SetOverrideTag(MaterialStencilQueueLockedTag, "1");
            }

            EditorUtility.SetDirty(mat);
        }

        private static void UnlockQueueIfNeeded(Material mat, Func<Material, int> fallbackQueueProvider, bool recordUndo)
        {
            if (!IsMaterialQueueLockedByStencil(mat))
            {
                return;
            }

            if (recordUndo)
            {
                Undo.RecordObject(mat, "Unlock Stencil Render Queue");
            }

            mat.SetOverrideTag(MaterialStencilQueueLockedTag, string.Empty);
            if (fallbackQueueProvider != null)
            {
                int restoredQueue = fallbackQueueProvider(mat);
                if (mat.renderQueue != restoredQueue)
                {
                    mat.renderQueue = restoredQueue;
                }
            }

            EditorUtility.SetDirty(mat);
        }

        private static bool NeedsFloatChange(Material mat, string propertyName, float value)
        {
            return !string.IsNullOrEmpty(propertyName) &&
                   mat.HasProperty(propertyName) &&
                   !Mathf.Approximately(mat.GetFloat(propertyName), value);
        }

        private static void SetFloatRaw(Material mat, string propertyName, float value)
        {
            if (!string.IsNullOrEmpty(propertyName) && mat.HasProperty(propertyName))
            {
                mat.SetFloat(propertyName, value);
            }
        }

        private static void SetFloatIfDifferent(Material mat, string propertyName, float value, bool recordUndo)
        {
            if (!NeedsFloatChange(mat, propertyName, value))
            {
                return;
            }

            if (recordUndo)
            {
                Undo.RecordObject(mat, "Set Stencil Property");
            }

            mat.SetFloat(propertyName, value);
            EditorUtility.SetDirty(mat);
        }
    }
}
