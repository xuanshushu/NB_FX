using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NBShaderEditor
{
    public class TABigBlockItem : BigBlockItem
    {
        private readonly NBShaderRootItem _nbRootItem;
        private readonly PropertyToggleBlockItem _zOffsetBlock;
        private readonly PropertyToggleBlockItem _overrideZBlock;
        private readonly RenderQueueItem _renderQueueItem;
        private readonly ShaderGUIBitMaskItem _rgbaMaskItem;
        private readonly CustomStencilBlockItem _customStencilBlock;
        private readonly BlockItem _keywordBlock;

        private static readonly string[] RgbaMaskOptions = { "R", "G", "B", "A" };

        public TABigBlockItem(NBShaderRootItem rootItem, ShaderGUIItem parentItem)
            : base(
                rootItem,
                parentItem,
                "_TABigBlockItemFoldOut",
                () => Content("block.ta", "TA Debug", "Technical artist debug and helper controls"))
        {
            _nbRootItem = rootItem;

            _zOffsetBlock = new PropertyToggleBlockItem(
                rootItem,
                this,
                "_ZOffsetBlockFoldOut",
                "_ZOffset_Toggle",
                () => Content("ta.zoffset", "Z Offset"),
                onValueChanged: OnZOffsetChanged,
                isVisible: () => rootItem.Context.UIEffectEnabled != MixedBool.True,
                bold: true);
            AddFloat(rootItem, _zOffsetBlock, "_offsetFactor", "Offset Factor");
            AddFloat(rootItem, _zOffsetBlock, "_offsetUnits", "Offset Units");

            _overrideZBlock = new PropertyToggleBlockItem(
                rootItem,
                this,
                "_OverrideZBlockFoldOut",
                "_OverrideZ_Toggle",
                () => Content("ta.overrideZ", "Override Z"),
                keyword: "_OVERRIDE_Z",
                isVisible: () => rootItem.Context.UIEffectEnabled != MixedBool.True,
                bold: true);
            AddFloat(rootItem, _overrideZBlock, "_OverrideZValue", "Override Z Value");

            _renderQueueItem = new NBShaderRenderQueueItem(
                rootItem,
                this,
                "_QueueBias",
                () => Content("ta.renderQueue", "Queue Bias >> Current"),
                NBShaderSyncService.GetBaseRenderQueue);

            _rgbaMaskItem = new ShaderGUIBitMaskItem(
                rootItem,
                this,
                "_ColorMask",
                () => Content("ta.property._ColorMask", "RGBA Mask"),
                () => NBShaderInspectorLocalization.GetInspectorOptions("ta.colorMask", RgbaMaskOptions))
            {
                ValidMask = 0xF
            };

            _customStencilBlock = new CustomStencilBlockItem(rootItem, this);

            _keywordBlock = new BlockItem(
                rootItem,
                this,
                "_ShaderKeywordFoldOut",
                () => Content("ta.keywords", "Enabled Keywords"));
            new KeywordListItem(rootItem, _keywordBlock, () => Content("ta.keywords.list", "Enabled Keywords"));

            InitTriggerByChild();
        }

        public override void DrawBlock()
        {
            _zOffsetBlock.OnGUI();
            _overrideZBlock.OnGUI();
            _renderQueueItem.OnGUI();
            _rgbaMaskItem.OnGUI();
            _customStencilBlock.OnGUI();
            if (_nbRootItem.Mats.Count == 1)
            {
                _keywordBlock.OnGUI();
            }
        }

        private void OnZOffsetChanged(bool enabled)
        {
            if (enabled)
            {
                return;
            }

            SetFloat("_offsetFactor", 0f);
            SetFloat("_offsetUnits", 0f);
        }

        private void SetFloat(string propertyName, float value)
        {
            for (int i = 0; i < _nbRootItem.Mats.Count; i++)
            {
                Material mat = _nbRootItem.Mats[i];
                if (mat != null && mat.HasProperty(propertyName))
                {
                    mat.SetFloat(propertyName, value);
                }
            }
        }

        private static void AddFloat(NBShaderRootItem rootItem, ShaderGUIItem parentItem, string propertyName, string label)
        {
            ShaderGUIFloatItem item = new ShaderGUIFloatItem(rootItem, parentItem)
            {
                PropertyName = propertyName,
                GuiContent = NBShaderInspectorLocalization.MakeInspectorContent("ta.property." + propertyName, label)
            };
            item.InitTriggerByChild();
        }

        private static void AddPopup(NBShaderRootItem rootItem, ShaderGUIItem parentItem, string propertyName, string label, string[] options)
        {
            ShaderGUIPopUpItem item = new ShaderGUIPopUpItem(rootItem, parentItem)
            {
                PropertyName = propertyName,
                GuiContent = NBShaderInspectorLocalization.MakeInspectorContent("ta.property." + propertyName, label),
                PopUpNames = options
            };
            item.InitTriggerByChild();
        }

        private static GUIContent Content(string key, string fallback, string tip = "")
        {
            return NBShaderInspectorLocalization.MakeInspectorContent(key, fallback, tip);
        }

        private sealed class CustomStencilBlockItem : PropertyToggleBlockItem
        {
            private readonly NBShaderRootItem _nbRootItem;
            private bool _hasActiveOwner;
            private string _activeOwnerName;
            private bool _hasConflict;
            private string _conflictNames;
            private bool _allManual;
            private bool _hasMissingKey;
            private string _missingKeyName;
            private bool _mixedKey;
            private string _currentKey;
            private bool _mixedSource;
            private StencilValuesConfig _sourceConfig;

            public CustomStencilBlockItem(NBShaderRootItem rootItem, ShaderGUIItem parentItem)
                : base(
                    rootItem,
                    parentItem,
                    "_CustomStencilTestFoldOut",
                    "_CustomStencilTest",
                    () => Content("ta.customStencil", "Custom Stencil Test"),
                    onValueChanged: rootItem.SyncService.ApplyCustomStencilToggle,
                    bold: true)
            {
                _nbRootItem = rootItem;

                AddFloat(rootItem, this, "_Stencil", "Stencil Value");
                AddPopup(rootItem, this, "_StencilComp", "Stencil Compare", Enum.GetNames(typeof(CompareFunction)));
                AddPopup(rootItem, this, "_StencilOp", "Stencil Operation", Enum.GetNames(typeof(StencilOp)));
                AddPopup(rootItem, this, "_StencilFail", "Stencil Fail", Enum.GetNames(typeof(StencilOp)));
                AddPopup(rootItem, this, "_StencilZFail", "Stencil ZFail", Enum.GetNames(typeof(StencilOp)));
                AddFloat(rootItem, this, "_StencilReadMask", "Stencil Read Mask");
                AddFloat(rootItem, this, "_StencilWriteMask", "Stencil Write Mask");

                InitTriggerByChild();
            }

            public override void OnGUI()
            {
                CollectSelectionState(
                    out _hasActiveOwner,
                    out _activeOwnerName,
                    out _hasConflict,
                    out _conflictNames,
                    out _allManual,
                    out _hasMissingKey,
                    out _missingKeyName,
                    out _mixedKey,
                    out _currentKey,
                    out _mixedSource,
                    out _sourceConfig);

                base.OnGUI();
            }

            protected override bool IsControlDisabled()
            {
                return _hasActiveOwner;
            }

            protected override bool GetDisplayedToggleValue(MaterialProperty property)
            {
                return _hasActiveOwner || property.floatValue > 0.5f;
            }

            protected override bool IsToggleMixedValue(MaterialProperty property, bool controlDisabled)
            {
                return !_hasActiveOwner && property.hasMixedValue;
            }

            protected override bool ShouldDisableChildren(MaterialProperty property, bool controlDisabled)
            {
                return false;
            }

            protected override void OnDisabledHeaderGUI(Rect disabledClickRect)
            {
                if (!_hasActiveOwner)
                {
                    return;
                }

                string ownerPopupMsg = NBShaderInspectorLocalization.GetInspectorText(
                    "ta.stencil.occupiedBy",
                    $"当前模板测试由【{_activeOwnerName}】占用，无法在此处关闭或修改。")
                    .Replace("{0}", _activeOwnerName);
                ShaderGUINoticePopup.HandleClick(disabledClickRect, ownerPopupMsg, MessageType.Warning);
            }

            public override void DrawBlock()
            {
                MaterialProperty property = PropertyInfo.Property;
                bool customEnabled = (_hasActiveOwner || property.floatValue > 0.5f) && !property.hasMixedValue;

                if (_hasConflict)
                {
                    string conflictMsg = NBShaderInspectorLocalization.GetInspectorText(
                        "ta.stencil.conflictOwner",
                        $"检测到多个占用模板测试的功能同时启用：{_conflictNames}。当前由【{_activeOwnerName}】生效，请关闭多余功能。")
                        .Replace("{0}", _conflictNames)
                        .Replace("{1}", _activeOwnerName);
                    DrawLayoutHelpBox(conflictMsg, MessageType.Warning);
                }
                else if (_hasActiveOwner)
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUI.TextField(
                            ApplyGlobalRectCompensation(LayoutRect()),
                            NBShaderInspectorLocalization.GetInspectorText("ta.stencil.occupiedByLabel", "当前占用功能"),
                            _activeOwnerName);
                    }
                }

                DrawPresetSelector(_hasActiveOwner, customEnabled, _mixedKey, _currentKey, _hasMissingKey);
                DrawConfigSourceReference(_mixedSource, _sourceConfig, _currentKey, _mixedKey);

                if (_hasMissingKey && !_hasActiveOwner)
                {
                    string missingKeyLabel = !string.IsNullOrEmpty(_missingKeyName) ? _missingKeyName : _currentKey;
                    string missingMsg = NBShaderInspectorLocalization.GetInspectorText(
                        "ta.stencil.missingKey",
                        $"模板配置 Key [{missingKeyLabel}] 未在当前配置中找到，已保留材质原有参数，请检查项目配置或重新选择。")
                        .Replace("{0}", missingKeyLabel);
                    DrawLayoutHelpBox(missingMsg, MessageType.Warning);
                }

                bool canEditRawParams = !_hasActiveOwner && customEnabled && _allManual;
                using (new InheritedControlDisabledScope(!canEditRawParams))
                {
                    base.DrawBlock();
                }
            }

            public override void ExecuteReset(bool isCallByParent = false)
            {
                if (AnyMaterialHasActiveOwner())
                {
                    return;
                }

                base.ExecuteReset(isCallByParent);
            }

            public override void CheckIsPropertyModified(bool isCallByChild = false)
            {
                if (AnyMaterialHasActiveOwner())
                {
                    PropertyIsDefaultValue = true;
                    HasModified = false;
                    ParentItem?.CheckIsPropertyModified(true);
                    return;
                }

                base.CheckIsPropertyModified(isCallByChild);
            }

            private void DrawPresetSelector(
                bool hasActiveOwner,
                bool customEnabled,
                bool mixedKey,
                string currentKey,
                bool hasMissingKey)
            {
                List<StencilTestHelper.ResolvedStencilEntry> entries = StencilTestHelper.GetAllEntries();
                string manualLabel = NBShaderInspectorLocalization.GetInspectorText("ta.stencil.manualOption", "Manual");

                var displayOptions = new List<string>(entries.Count + 2) { manualLabel };
                var optionKeys = new List<string>(entries.Count + 2) { StencilTestHelper.ManualKey };

                int selectedIndex = 0;
                bool foundCurrent = mixedKey || string.Equals(currentKey, StencilTestHelper.ManualKey, StringComparison.Ordinal);
                for (int i = 0; i < entries.Count; i++)
                {
                    StencilTestHelper.ResolvedStencilEntry entry = entries[i];
                    string sourceTag = entry.IsBuiltin ? "[NB]" : "[Project]";
                    displayOptions.Add($"{entry.Key} {sourceTag}");
                    optionKeys.Add(entry.Key);
                    if (!mixedKey && string.Equals(currentKey, entry.Key, StringComparison.Ordinal))
                    {
                        selectedIndex = optionKeys.Count - 1;
                        foundCurrent = true;
                    }
                }

                if (!mixedKey && hasMissingKey && !foundCurrent && !string.IsNullOrEmpty(currentKey))
                {
                    displayOptions.Add($"{currentKey} [Missing]");
                    optionKeys.Add(currentKey);
                    selectedIndex = optionKeys.Count - 1;
                }

                bool canChangePreset = !hasActiveOwner && customEnabled;
                using (new EditorGUI.DisabledScope(!canChangePreset))
                {
                    EditorGUI.showMixedValue = mixedKey;
                    EditorGUI.BeginChangeCheck();
                    int nextIndex = EditorGUI.Popup(
                        ApplyGlobalRectCompensation(LayoutRect()),
                        NBShaderInspectorLocalization.GetInspectorText("ta.stencil.currentConfig", "当前模板配置"),
                        selectedIndex,
                        displayOptions.ToArray());
                    EditorGUI.showMixedValue = false;
                    if (EditorGUI.EndChangeCheck() && nextIndex >= 0 && nextIndex < optionKeys.Count)
                    {
                        _nbRootItem.SyncService.ApplyStencilPreset(optionKeys[nextIndex]);
                        OnEndChange();
                    }
                }
            }

            private void DrawConfigSourceReference(
                bool mixedSource,
                StencilValuesConfig sourceConfig,
                string currentKey,
                bool mixedKey)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUI.showMixedValue = mixedSource;
                    EditorGUI.ObjectField(
                        ApplyGlobalRectCompensation(LayoutRect()),
                        NBShaderInspectorLocalization.GetInspectorText("ta.stencil.configAsset", "配置资产引用"),
                        sourceConfig,
                        typeof(StencilValuesConfig),
                        false);
                    EditorGUI.showMixedValue = false;

                    string displayKeyName = mixedKey
                        ? "-"
                        : string.Equals(currentKey, StencilTestHelper.ManualKey, StringComparison.Ordinal)
                            ? NBShaderInspectorLocalization.GetInspectorText("ta.stencil.manualOption", "Manual")
                            : currentKey;
                    EditorGUI.TextField(
                        ApplyGlobalRectCompensation(LayoutRect()),
                        NBShaderInspectorLocalization.GetInspectorText("ta.stencil.configKeyName", "当前 Config Key"),
                        displayKeyName);
                }
            }

            private bool AnyMaterialHasActiveOwner()
            {
                if (_nbRootItem?.Mats == null)
                {
                    return false;
                }

                for (int i = 0; i < _nbRootItem.Mats.Count; i++)
                {
                    Material mat = _nbRootItem.Mats[i];
                    if (mat != null && _nbRootItem.SyncService.EvaluateStencilState(mat).ActiveOwner != null)
                    {
                        return true;
                    }
                }

                return false;
            }

            private void CollectSelectionState(
                out bool hasActiveOwner,
                out string activeOwnerName,
                out bool hasConflict,
                out string conflictNames,
                out bool allManual,
                out bool hasMissingKey,
                out string missingKeyName,
                out bool mixedKey,
                out string currentKey,
                out bool mixedSource,
                out StencilValuesConfig sourceConfig)
            {
                hasActiveOwner = false;
                activeOwnerName = string.Empty;
                hasConflict = false;
                conflictNames = string.Empty;
                allManual = true;
                hasMissingKey = false;
                missingKeyName = string.Empty;
                mixedKey = false;
                currentKey = string.Empty;
                mixedSource = false;
                sourceConfig = null;

                if (_nbRootItem?.Mats == null || _nbRootItem.Mats.Count == 0)
                {
                    allManual = false;
                    return;
                }

                bool first = true;
                for (int i = 0; i < _nbRootItem.Mats.Count; i++)
                {
                    Material mat = _nbRootItem.Mats[i];
                    if (mat == null)
                    {
                        continue;
                    }

                    StencilTestHelper.StencilSyncResult state = _nbRootItem.SyncService.EvaluateStencilState(mat);
                    if (state.ActiveOwner != null)
                    {
                        hasActiveOwner = true;
                        if (string.IsNullOrEmpty(activeOwnerName))
                        {
                            activeOwnerName = state.ActiveOwner.DisplayName;
                        }
                    }

                    if (state.ActiveOwners.Count > 1 && !hasConflict)
                    {
                        hasConflict = true;
                        var names = new string[state.ActiveOwners.Count];
                        for (int r = 0; r < state.ActiveOwners.Count; r++)
                        {
                            names[r] = state.ActiveOwners[r].DisplayName;
                        }
                        conflictNames = string.Join(" / ", names);
                    }

                    if (!state.IsManual)
                    {
                        allManual = false;
                    }

                    if (state.IsMissingKey)
                    {
                        hasMissingKey = true;
                        if (string.IsNullOrEmpty(missingKeyName))
                        {
                            missingKeyName = state.AppliedKey;
                        }
                    }

                    if (first)
                    {
                        first = false;
                        currentKey = state.AppliedKey;
                        sourceConfig = state.SourceConfig;
                    }
                    else
                    {
                        if (!string.Equals(currentKey, state.AppliedKey, StringComparison.Ordinal))
                        {
                            mixedKey = true;
                        }

                        if (sourceConfig != state.SourceConfig)
                        {
                            mixedSource = true;
                        }
                    }
                }
            }
        }
    }
}
