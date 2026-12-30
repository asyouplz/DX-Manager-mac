using System;

namespace DexManager.Models
{
    // The Mac app accepts any FPS up to 240, unlike the fixed Windows list.
    // At 120 or more the saved screen-off choice is kept but not applied.
    public static class FrameRateRules
    {
        public const int ExperimentalMaxFps = 120;
        public static bool IsSupported(int fps) { return fps >= 0 && fps <= 240; }
        public static bool RequiresScreenOn(int fps) { return fps >= ExperimentalMaxFps; }

        public static void RequireConsent(int fps, bool confirmed)
        {
            if (RequiresScreenOn(fps) && !confirmed)
                throw new InvalidOperationException(
                    "120 FPS or higher requires confirmation before every start. / " +
                    "120 FPS 이상은 시작할 때마다 확인이 필요합니다.");
        }
    }
}
