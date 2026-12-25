using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NBShaderEditor
{
    [InitializeOnLoad]
    internal static class NBFXStencilSettingsProvider
    {
        private const string SectionId = "NBFXStencilConfig";
        private const string LocalizationTableName = "NBShader";

        static NBFXStencilSettingsProvider()
        {
            NBFXProjectSettings.RegisterSettingsSection(
                SectionId,
                () => new GUIContent(Text("projectSettings.stencilSection", "模板测试配置", "Stencil Config")),
                OnGUI,
                new[]
                {
                    "Stencil",
                    "StencilConfig",
                    "WithoutPlayer",
                    "剔除主角色",
                    "模板",
                    "模板测试",
                    "Queue"
                },
                order: 20);
        }

        private static void OnGUI(string searchContext)
        {
            StencilValuesConfig defaultConfig = StencilTestHelper.DefaultConfig;
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    Content("projectSettings.stencil.defaultConfig", "NB 默认模板配置", "NB Default Stencil Config"),
                    defaultConfig,
                    typeof(StencilValuesConfig),
                    false);
            }

            if (defaultConfig == null)
            {
                EditorGUILayout.HelpBox(
                    Text(
                        "projectSettings.stencil.missingDefault",
                        "未找到 NB 默认模板配置资产：{0}",
                        "Missing NB default stencil config asset: {0}")
                        .Replace("{0}", StencilTestHelper.DefaultConfigAssetPath),
                    MessageType.Error);
            }

            StencilValuesConfig projectConfig = NBFXProjectSettings.ProjectStencilConfig;
            bool createRequested = false;
            bool invalidConfigSelected = false;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                StencilValuesConfig nextProjectConfig = (StencilValuesConfig)EditorGUILayout.ObjectField(
                    Content("projectSettings.stencil.projectConfig", "项目模板配置", "Project Stencil Config"),
                    projectConfig,
                    typeof(StencilValuesConfig),
                    false);
                if (EditorGUI.EndChangeCheck())
                {
                    if (nextProjectConfig != null && nextProjectConfig == defaultConfig)
                    {
                        invalidConfigSelected = true;
                    }
                    else
                    {
                        NBFXProjectSettings.SetProjectStencilConfig(nextProjectConfig);
                        projectConfig = nextProjectConfig;
                    }
                }

                if (GUILayout.Button(
                        Text("projectSettings.stencil.createProjectConfig", "新建", "Create"),
                        GUILayout.Width(64f)))
                {
                    createRequested = true;
                }
            }

            if (invalidConfigSelected)
            {
                EditorUtility.DisplayDialog(
                    Text("projectSettings.stencil.invalidProjectConfigTitle", "无效配置", "Invalid Config"),
                    Text(
                        "projectSettings.stencil.invalidProjectConfigMessage",
                        "不能将 NB 默认模板配置重复指定为项目模板配置，请在 Assets 目录下新建或选择项目自己的 StencilValuesConfig。",
                        "Cannot assign the NB default config as the project config. Create or pick a StencilValuesConfig asset under Assets."),
                    "OK");
                GUIUtility.ExitGUI();
            }

            if (createRequested)
            {
                CreateAndAssignProjectConfig();
                GUIUtility.ExitGUI();
            }

            StencilTestHelper.GetMergedConfigData(
                out List<StencilTestHelper.ResolvedStencilEntry> entries,
                out List<StencilTestHelper.DuplicateKeyConflict> conflicts);

            DrawStencilWithoutPlayerKeySelector(entries);

            if (conflicts.Count > 0)
            {
                for (int i = 0; i < conflicts.Count; i++)
                {
                    StencilTestHelper.DuplicateKeyConflict conflict = conflicts[i];
                    string sourceName = conflict.IgnoredConfig != null ? conflict.IgnoredConfig.name : "Unknown";
                    string msg = conflict.ShadowsBuiltin
                        ? Text(
                            "projectSettings.stencil.conflictBuiltin",
                            "Key [{0}] 与 NB 默认模板配置重名，已忽略来自 [{1}] 的定义（NB 内置 Key 为保留协议）。",
                            "Key [{0}] conflicts with NB built-in stencil config. Ignored definition from [{1}].")
                            .Replace("{0}", conflict.Key)
                            .Replace("{1}", sourceName)
                        : Text(
                            "projectSettings.stencil.conflictDuplicate",
                            "Key [{0}] 在 [{1}] 中重复定义，已忽略后续条目。",
                            "Key [{0}] is duplicated in [{1}]. Ignored duplicate entry.")
                            .Replace("{0}", conflict.Key)
                            .Replace("{1}", sourceName);
                    EditorGUILayout.HelpBox(msg, MessageType.Warning);
                }
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(
                Text("projectSettings.stencil.mergedList", "当前生效的模板 Key 列表", "Active Merged Stencil Keys"),
                EditorStyles.boldLabel);

            if (entries.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    Text("projectSettings.stencil.emptyList", "当前没有可用的模板配置项。", "No stencil entries available."),
                    MessageType.Info);
                return;
            }

            DrawEntriesTable(entries);
        }

        private static void DrawStencilWithoutPlayerKeySelector(List<StencilTestHelper.ResolvedStencilEntry> entries)
        {
            string configuredKey = NBFXProjectSettings.StencilWithoutPlayerKey ?? string.Empty;
            string defaultOptionLabel = Text(
                "projectSettings.stencil.withoutPlayerDefault",
                "默认 ({0})",
                "Default ({0})")
                .Replace("{0}", StencilTestHelper.BuiltinKeys.WithoutPlayer);

            var displayOptions = new List<string>(entries.Count + 1) { defaultOptionLabel };
            var optionValues = new List<string>(entries.Count + 1) { string.Empty };

            int selectedIndex = 0;
            bool configuredKeyFound = string.IsNullOrEmpty(configuredKey);

            for (int i = 0; i < entries.Count; i++)
            {
                StencilTestHelper.ResolvedStencilEntry entry = entries[i];
                if (string.Equals(entry.Key, StencilTestHelper.BuiltinKeys.WithoutPlayer, StringComparison.Ordinal))
                {
                    if (string.Equals(configuredKey, entry.Key, StringComparison.Ordinal))
                    {
                        configuredKeyFound = true;
                        selectedIndex = 0;
                    }
                    continue;
                }

                string sourceTag = entry.IsBuiltin ? "[NB]" : "[Project]";
                displayOptions.Add($"{entry.Key} {sourceTag}");
                optionValues.Add(entry.Key);

                if (string.Equals(configuredKey, entry.Key, StringComparison.Ordinal))
                {
                    selectedIndex = optionValues.Count - 1;
                    configuredKeyFound = true;
                }
            }

            if (!configuredKeyFound)
            {
                displayOptions.Add($"{configuredKey} [Missing]");
                optionValues.Add(configuredKey);
                selectedIndex = optionValues.Count - 1;
            }

            EditorGUI.BeginChangeCheck();
            int nextIndex = EditorGUILayout.Popup(
                Content(
                    "projectSettings.stencil.withoutPlayerKey",
                    "剔除主角色模板 Key",
                    "Stencil Without Player Key"),
                selectedIndex,
                displayOptions.ToArray());
            if (EditorGUI.EndChangeCheck() && nextIndex >= 0 && nextIndex < optionValues.Count)
            {
                NBFXProjectSettings.SetStencilWithoutPlayerKey(optionValues[nextIndex]);
            }

            if (!configuredKeyFound)
            {
                EditorGUILayout.HelpBox(
                    Text(
                        "projectSettings.stencil.withoutPlayerMissing",
                        "当前配置的剔除主角色 Key [{0}] 未在有效模板配置中找到，将自动回退使用 [{1}]。",
                        "Configured Stencil Without Player key [{0}] was not found. Falling back to [{1}].")
                        .Replace("{0}", configuredKey)
                        .Replace("{1}", StencilTestHelper.BuiltinKeys.WithoutPlayer),
                    MessageType.Warning);
            }
        }

        private static void DrawEntriesTable(List<StencilTestHelper.ResolvedStencilEntry> entries)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Key", EditorStyles.miniBoldLabel, GUILayout.Width(170f));
                    EditorGUILayout.LabelField(Text("projectSettings.stencil.col.source", "来源", "Source"), EditorStyles.miniBoldLabel, GUILayout.Width(70f));
                    EditorGUILayout.LabelField("Queue", EditorStyles.miniBoldLabel, GUILayout.Width(72f));
                    EditorGUILayout.LabelField("Ref", EditorStyles.miniBoldLabel, GUILayout.Width(36f));
                    EditorGUILayout.LabelField("Comp", EditorStyles.miniBoldLabel, GUILayout.Width(90f));
                    EditorGUILayout.LabelField("Pass", EditorStyles.miniBoldLabel, GUILayout.Width(72f));
                    EditorGUILayout.LabelField("Fail / ZFail", EditorStyles.miniBoldLabel, GUILayout.Width(100f));
                    EditorGUILayout.LabelField("R / W Mask", EditorStyles.miniBoldLabel, GUILayout.MinWidth(72f));
                }

                for (int i = 0; i < entries.Count; i++)
                {
                    StencilTestHelper.ResolvedStencilEntry entry = entries[i];
                    StencilValues v = entry.Values;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(entry.Key, GUILayout.Width(170f));
                        EditorGUILayout.LabelField(
                            entry.IsBuiltin
                                ? Text("projectSettings.stencil.source.builtin", "NB 默认", "NB Default")
                                : Text("projectSettings.stencil.source.project", "项目", "Project"),
                            GUILayout.Width(70f));
                        EditorGUILayout.LabelField(
                            v.OverrideQueue ? v.DefaultQueue.ToString() : "-",
                            GUILayout.Width(72f));
                        EditorGUILayout.LabelField(v.Ref.ToString(), GUILayout.Width(36f));
                        EditorGUILayout.LabelField(v.Comp.ToString(), GUILayout.Width(90f));
                        EditorGUILayout.LabelField(v.Pass.ToString(), GUILayout.Width(72f));
                        EditorGUILayout.LabelField($"{v.Fail} / {v.ZFail}", GUILayout.Width(100f));
                        EditorGUILayout.LabelField($"{v.ReadMask} / {v.WriteMask}", GUILayout.MinWidth(72f));
                    }
                }
            }
        }

        private static void CreateAndAssignProjectConfig()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                Text("projectSettings.stencil.createDialogTitle", "新建项目模板配置", "Create Project Stencil Config"),
                "ProjectStencilConfig",
                "asset",
                Text("projectSettings.stencil.createDialogMsg", "选择保存项目 StencilValuesConfig 的路径", "Choose a path to save the project StencilValuesConfig."));

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            StencilValuesConfig asset = ScriptableObject.CreateInstance<StencilValuesConfig>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            NBFXProjectSettings.SetProjectStencilConfig(asset);
            EditorGUIUtility.PingObject(asset);
            Selection.activeObject = asset;
        }

        private static GUIContent Content(string key, string zhFallback, string enFallback)
        {
            string text = Text(key, zhFallback, enFallback);
            return new GUIContent(text, text);
        }

        private static string Text(string key, string zhFallback, string enFallback)
        {
            string language = ShaderGUILocalization.GetEditorLanguageName();
            string fallback = string.Equals(language, ShaderGUILocalization.EnglishLanguage, StringComparison.OrdinalIgnoreCase)
                ? enFallback
                : zhFallback;
            return ShaderGUILocalization.GetInspectorText(LocalizationTableName, key, fallback, language);
        }
    }
}
