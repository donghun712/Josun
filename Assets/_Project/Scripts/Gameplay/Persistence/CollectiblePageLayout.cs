using System;

namespace Joseon.Gameplay.Persistence
{
    public static class CollectiblePageLayout
    {
        public const int Columns = 4;
        public const int PageSize = 12;
        public static int PageCount(int count) => Math.Max(1, (count + PageSize - 1) / PageSize);
        public static int ClampPage(int page, int count) => Math.Clamp(page, 0, PageCount(count) - 1);
        public static int StartIndex(int page, int count) => ClampPage(page, count) * PageSize;
        public static int EndExclusive(int page, int count) => Math.Min(count, StartIndex(page, count) + PageSize);
    }
}
