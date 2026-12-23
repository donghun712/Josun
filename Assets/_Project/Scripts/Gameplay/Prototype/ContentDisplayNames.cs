using System.Text.RegularExpressions;

namespace Joseon.Gameplay.Prototype
{
    // Stable content IDs and save keys deliberately remain unchanged.
    public static class ContentDisplayNames
    {
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = text.Replace("임시 ", "").Replace("Temporary ", "").Replace("temporary ", "").Replace("Temp. ", "")
                .Replace("도검", "환도").Replace("폭발 투척", "비격진천뢰").Replace("이순신 장검", "쌍룡검");
            text = Regex.Replace(text, "\\bThrown Explosive\\b", "Bigyeokjincheolloe");
            text = Regex.Replace(text, "\\bSword\\b", "Hwando");
            return text switch
            {
                "진화 사인검" => "사인검",
                "Evolved Saingeom" => "Saingeom",
                "진화 창" => "삼지창",
                "Evolved Spear" => "Trident",
                _ => text
            };
        }
        public static bool IsSaingeom(string id, int level) => id == "weapon.sword.evolved";
        public static bool IsDokkaebiShield(string id, int level) => id == "weapon.shield.evolved";
        public static string Title(string id, int level, string fallback) => IsDokkaebiShield(id, level)
            ? PrototypeLocalization.Get("weapon.shield.evolved.name", "도깨비 방패") : IsSaingeom(id, level)
            ? PrototypeLocalization.Get("weapon.sword.evolved.name", "진화 사인검") : id == "weapon.fire.evolved"
                ? PrototypeLocalization.Get("weapon.fire.evolved.name", "마늘") : id == "passive.move_speed.mounted"
                ? PrototypeLocalization.Get("passive.move_speed.mounted.name", "말 (승마)") : Clean(fallback);
        public static string Icon(string id, int level) => IsDokkaebiShield(id, level) ? "weapon.shield.dokkaebi" : IsSaingeom(id, level) ? "weapon.sword.saingeom"
            : id;
    }
}
