using UnityEngine;

namespace FateRogue.UI
{
    internal static class ChineseUiFont
    {
        private static Font cached;

        public static Font Get()
        {
            if (!cached)
            {
                cached = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei" }, 14);
            }

            return cached;
        }
    }
}
