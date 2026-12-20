using System;

namespace TheCoinGameVR
{
    // Only the world-space copy of the game's cursor tips uses these labels.
    // The source may contain unresolved action names, keyboard keys or TMP sprites.
    internal sealed class MotionPromptLabels
    {
        private string lastPanel, lastSource, lastResult;
        private bool lastLeft;

        internal string ForDisplay(string panel, string source, bool motion, bool leftBindings)
        {
            if (!motion || string.IsNullOrEmpty(source)) return source;
            if (panel == lastPanel && source == lastSource && leftBindings == lastLeft)
                return lastResult;

            string result = Format(panel, source, leftBindings);
            lastPanel = panel;
            lastSource = source;
            lastLeft = leftBindings;
            lastResult = result;
            return result;
        }

        private static string Format(string panel, string source, bool left)
        {
            int rows;
            switch (panel)
            {
                case "Text_INTERACT_glyphSupported": rows = 1; break;
                case "Text_GRAB_glyphSupported": rows = 2; break;
                case "Text_EAT FOOD_glyphSupported":
                case "Text_DRINK_glyphSupported":
                case "Text_IGNITE_glyphSupported":
                case "Text_SCRATCH_glyphSupported":
                case "Text_USE_glyphSupported": rows = 3; break;
                default: return source;
            }

            // Sprite markup itself contains '=' (e.g. <sprite name="...">).
            // Preserve each localized caption and replace only its control prefix.
            string[] lines = source.Replace("<br>", "\n").Replace("<br/>", "\n")
                .Replace("<br />", "\n").Replace("\r\n", "\n").Split('\n');
            if (lines.Length != rows) return source;
            for (int i = 0; i < rows; i++)
            {
                int separator = lines[i].IndexOf(" = ", StringComparison.Ordinal);
                if (separator < 0) return source;
                string control = rows == 3 && i == 0 ? (left ? "LS" : "RS") :
                    rows > 1 && i == rows - 1 ? (left ? "LG" : "RG") :
                    (left ? "LT" : "RT");
                lines[i] = "<b>[" + control + "]</b>" + lines[i].Substring(separator);
            }
            return string.Join("<br>", lines);
        }
    }
}
