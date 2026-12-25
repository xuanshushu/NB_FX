using System;
using NBShader;
using UnityEditor;
using UnityEngine;

namespace NBShaderEditor
{
    internal sealed class PortalFeatureItem : FeatureToggleFoldOutItem
    {
        private readonly NBShaderRootItem _nbRootItem;
        private bool _isBlocked;
        private bool _isConflict;
        private string _noticeMessage = string.Empty;

        public PortalFeatureItem(NBShaderRootItem rootItem, ShaderGUIItem parentItem)
            : base(
                rootItem,
                parentItem,
                "_PortalBlockFoldOut",
                "_Portal_Toggle",
                "模板视差",
                onValueChanged: _ => rootItem.SyncService.ApplyPortalState(),
                isVisible: () => rootItem.Context.UIEffectEnabled != MixedBool.True)
        {
            _nbRootItem = rootItem;
            new StencilFeatureToggleItem(
                rootItem,
                this,
                "_Portal_MaskToggle",
                NBShaderSyncService.StencilGroupPortal,
                () => Content("模板视差蒙版"),
                _ =>
                {
                    if (PropertyInfo != null && PropertyInfo.Property.floatValue > 0.5f)
                    {
                        rootItem.SyncService.ApplyPortalState();
                    }
                },
                showConflictHelpBox: false);
            InitTriggerByChild();
        }

        public override void OnGUI()
        {
            if (_nbRootItem.Context.UIEffectEnabled == MixedBool.True)
            {
                return;
            }

            _nbRootItem.SyncService.TryGetStencilBlockerForFeature(
                NBShaderSyncService.StencilGroupPortal,
                out _isBlocked,
                out _noticeMessage,
                out _isConflict);

            base.OnGUI();

            if (_isConflict && !string.IsNullOrEmpty(_noticeMessage))
            {
                DrawLayoutHelpBox(_noticeMessage, MessageType.Warning);
            }
        }

        protected override bool IsControlDisabled()
        {
            return _isBlocked;
        }

        protected override void OnDisabledHeaderGUI(Rect disabledClickRect)
        {
            if (_isBlocked && !string.IsNullOrEmpty(_noticeMessage))
            {
                ShaderGUINoticePopup.HandleClick(disabledClickRect, _noticeMessage, MessageType.Warning);
            }
        }
    }
}
