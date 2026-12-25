using UnityEditor;
using UnityEngine;

namespace NBShaderEditor
{
    public static class ShaderGUINoticePopup
    {
        public static void ShowAtMouse(string message, MessageType messageType = MessageType.Info)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            Vector2 mousePos = Event.current != null ? Event.current.mousePosition : Vector2.zero;
            PopupWindow.Show(new Rect(mousePos, Vector2.zero), new NoticePopupContent(message, messageType));
        }

        public static Rect GetToggleHitRect(Rect controlRect)
        {
            float size = Mathf.Min(controlRect.width, EditorGUIUtility.singleLineHeight);
            return new Rect(controlRect.x, controlRect.y, Mathf.Max(0f, size), controlRect.height);
        }

        public static bool HandleClick(Rect clickableRect, string message, MessageType messageType = MessageType.Info)
        {
            Event evt = Event.current;
            if (evt == null ||
                evt.type != EventType.MouseDown ||
                evt.button != 0 ||
                string.IsNullOrEmpty(message) ||
                !clickableRect.Contains(evt.mousePosition))
            {
                return false;
            }

            evt.Use();
            ShowAtMouse(message, messageType);
            return true;
        }

        private sealed class NoticePopupContent : PopupWindowContent
        {
            private const float Padding = 8f;
            private const float IconSize = 16f;
            private const float IconGap = 6f;
            private const float MaxTextWidth = 300f;

            private readonly GUIContent _textContent;
            private readonly Texture _icon;
            private readonly GUIStyle _textStyle;
            private readonly Vector2 _windowSize;

            public NoticePopupContent(string message, MessageType messageType)
            {
                _textContent = new GUIContent(message);
                _icon = GetIcon(messageType);
                _textStyle = new GUIStyle(EditorStyles.label)
                {
                    wordWrap = true
                };

                float rawWidth = _textStyle.CalcSize(_textContent).x;
                float textWidth = Mathf.Clamp(rawWidth, 80f, MaxTextWidth);
                float textHeight = _textStyle.CalcHeight(_textContent, textWidth);
                float iconExtra = _icon != null ? IconSize + IconGap : 0f;
                float contentHeight = Mathf.Max(IconSize, textHeight);
                _windowSize = new Vector2(
                    Padding * 2f + iconExtra + textWidth + 2f,
                    Padding * 2f + contentHeight);
            }

            public override Vector2 GetWindowSize()
            {
                return _windowSize;
            }

            public override void OnGUI(Rect rect)
            {
                float x = Padding;
                if (_icon != null)
                {
                    Rect iconRect = new Rect(x, Padding, IconSize, IconSize);
                    GUI.DrawTexture(iconRect, _icon, ScaleMode.ScaleToFit);
                    x += IconSize + IconGap;
                }

                Rect textRect = new Rect(
                    x,
                    Padding,
                    Mathf.Max(0f, rect.width - x - Padding),
                    Mathf.Max(0f, rect.height - Padding * 2f));
                EditorGUI.LabelField(textRect, _textContent, _textStyle);
            }

            private static Texture GetIcon(MessageType messageType)
            {
                switch (messageType)
                {
                    case MessageType.Warning:
                        return EditorGUIUtility.IconContent("console.warnicon.sml")?.image;
                    case MessageType.Error:
                        return EditorGUIUtility.IconContent("console.erroricon.sml")?.image;
                    case MessageType.Info:
                        return EditorGUIUtility.IconContent("console.infoicon.sml")?.image;
                    default:
                        return null;
                }
            }
        }
    }
}
