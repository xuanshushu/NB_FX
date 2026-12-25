using UnityEditor;
using UnityEngine;
using System;

namespace NBShaderEditor
{
    public class BinaryIntAttribute : PropertyAttribute
    {
        public int binaryBits;
        public bool showInputFiled;
        public int tabNums;

        public BinaryIntAttribute(int Bits = 32, bool showInput = false, int tab = 0)
        {
            binaryBits = Bits;
            showInputFiled = showInput;
            tabNums = tab;
        }
    }

    [CustomPropertyDrawer(typeof(BinaryIntAttribute))]
    public class BinaryIntDrawer : PropertyDrawer
    {
        private const float BitCellWidth = 9f;
        private const float FieldGap = 6f;
        private const float MinIntFieldWidth = 48f;
        private static GUIStyle s_BitCellStyle;

        private static GUIStyle BitCellStyle
        {
            get
            {
                if (s_BitCellStyle == null)
                {
                    s_BitCellStyle = new GUIStyle(EditorStyles.label)
                    {
                        alignment = TextAnchor.MiddleCenter
                    };
                }

                return s_BitCellStyle;
            }
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            BinaryIntAttribute binaryIntAttribute = (BinaryIntAttribute)attribute;
            EditorGUI.BeginProperty(position, label, property);

            Rect valueRect = EditorGUI.PrefixLabel(position, label);
            int previousIndent = EditorGUI.indentLevel;
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.indentLevel = 0;
            try
            {
                string binary = property.hasMultipleDifferentValues
                    ? new string('-', Mathf.Max(1, binaryIntAttribute.binaryBits))
                    : DrawBinaryInt(property.intValue, binaryIntAttribute.binaryBits);

                if (binaryIntAttribute.showInputFiled)
                {
                    float desiredBinaryWidth = binary.Length * BitCellWidth;
                    float maxBinaryWidth = Mathf.Max(0f, valueRect.width - MinIntFieldWidth - FieldGap);
                    float binaryWidth = Mathf.Min(desiredBinaryWidth, maxBinaryWidth);
                    Rect binaryRect = new Rect(valueRect.x, valueRect.y, binaryWidth, valueRect.height);
                    float intFieldX = binaryWidth > 0f ? binaryRect.xMax + FieldGap : valueRect.x;
                    Rect intRect = new Rect(intFieldX, valueRect.y, Mathf.Max(0f, valueRect.xMax - intFieldX), valueRect.height);

                    DrawAlignedBits(binaryRect, binary);

                    EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
                    EditorGUI.BeginChangeCheck();
                    int nextValue = EditorGUI.IntField(intRect, property.intValue);
                    if (EditorGUI.EndChangeCheck())
                    {
                        property.intValue = nextValue;
                    }
                }
                else
                {
                    DrawAlignedBits(valueRect, binary);
                }
            }
            finally
            {
                EditorGUI.showMixedValue = previousMixed;
                EditorGUI.indentLevel = previousIndent;
                EditorGUI.EndProperty();
            }
        }

        private static void DrawAlignedBits(Rect rect, string binary)
        {
            if (rect.width <= 0f || string.IsNullOrEmpty(binary))
            {
                return;
            }

            float cellWidth = Mathf.Min(BitCellWidth, rect.width / binary.Length);
            for (int i = 0; i < binary.Length; i++)
            {
                Rect cellRect = new Rect(rect.x + i * cellWidth, rect.y, cellWidth, rect.height);
                GUI.Label(cellRect, binary[i].ToString(), BitCellStyle);
            }
        }

        public static string DrawBinaryInt(int value, int binaryBits)
        {
            if (binaryBits <= 0)
            {
                return Convert.ToString(value, 2);
            }

            uint unsignedValue = unchecked((uint)value);
            uint mask = binaryBits >= 32 ? uint.MaxValue : ((1u << binaryBits) - 1u);
            string binary = Convert.ToString(unsignedValue & mask, 2);
            return binary.Length < binaryBits ? binary.PadLeft(binaryBits, '0') : binary;
        }
    }
}
